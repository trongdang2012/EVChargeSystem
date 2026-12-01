using System.Net.Http.Json;

namespace EVCharge.Web.Services;

public record SimChargerPreset(long MaTruSac, long MaTram, string TenTram, string KhuVuc, string TenTru, string LoaiDauSac, decimal CongSuatKw, decimal DonGiaVnd);

public record SimLogEntry(DateTime TimeUtc, string Level, string Message);

public class SimulatorService : IDisposable
{
    private const string InternalKey = "EVCHARGE_INTERNAL_DEV_KEY";
    private readonly IHttpClientFactory _httpFactory;
    private readonly Random _rng = new();
    private CancellationTokenSource? _cts;
    private readonly object _lock = new();

    public SimulatorService(IHttpClientFactory httpFactory) => _httpFactory = httpFactory;

    public List<SimChargerPreset> Chargers { get; } =
    [
        new(3, 12, "Trạm sạc Nguyễn Huệ", "Gia Lai", "Trụ A1 - Đầu 1 (DC 60kW)", "CCS2", 60m, 3500m),
        new(4, 12, "Trạm sạc Nguyễn Huệ", "Gia Lai", "Trụ A1 - Đầu 2 (AC 22kW)", "Type 2", 22m, 3200m),
        new(7, 15, "Trạm sạc Quy Nhơn Center", "Gia Lai", "Trụ B2 - Siêu nhanh DC 120kW", "CCS2", 120m, 3900m),
    ];

    // Trạng thái phiên mô phỏng hiện tại
    public bool IsCharging { get; private set; }
    public bool FullSoaMode { get; set; } = false;
    public string OcppStatus { get; private set; } = "AVAILABLE"; // AVAILABLE | CHARGING | FAULTED | UNAVAILABLE
    public string ChargingPhase { get; private set; } = "CHỜ SẠC";
    public long ActiveAccountId { get; private set; } = 1;
    public long ActiveSessionId { get; private set; }
    public string ActiveVehicleLabel { get; private set; } = "VinFast VF 8 (87.7 kWh)";
    public decimal BatteryCapacityKwh { get; private set; } = 87.7m;
    public decimal VehicleMaxKw { get; private set; } = 100m;
    public SimChargerPreset SelectedCharger { get; private set; } = new(3, 12, "Trạm sạc Nguyễn Huệ", "Gia Lai", "Trụ A1 - Đầu 1 (DC 60kW)", "CCS2", 60m, 3500m);

    public decimal CurrentSoc { get; private set; } = 25m;
    public decimal InstantPowerKw { get; private set; } = 0m;
    public decimal EnergyDeliveredKwh { get; private set; } = 0m;
    public decimal EstimatedCostVnd { get; private set; } = 0m;
    public int SimulatedMinutes { get; private set; } = 0;
    public int TimeScale { get; set; } = 60; // 1 giây thật = 60 giây (1 phút) sạc

    public List<SimLogEntry> Logs { get; } = [];
    public event Action? OnUpdated;
    public event Func<Task>? OnAlertOrCompleted;

    public void SelectCharger(long maTruSac)
    {
        if (IsCharging) return;
        var found = Chargers.FirstOrDefault(x => x.MaTruSac == maTruSac);
        if (found is not null)
        {
            SelectedCharger = found;
            AddLog("INFO", $"Đã chọn {found.TenTru} tại {found.TenTram} ({found.CongSuatKw} kW, {found.DonGiaVnd:N0} đ/kWh).");
            Notify();
        }
    }

    public void SetInitialSoc(decimal soc)
    {
        if (IsCharging) return;
        CurrentSoc = Math.Clamp(soc, 5m, 95m);
        Notify();
    }

    public async Task StartChargingAsync(long maTaiKhoan, string vehicleLabel, decimal batteryKwh, decimal initialSoc, SimChargerPreset charger)
    {
        if (IsCharging) return;
        if (OcppStatus is "FAULTED" or "UNAVAILABLE")
        {
            AddLog("WARN", $"Trụ #{charger.MaTruSac} đang ở trạng thái {OcppStatus}, không thể bắt đầu sạc!");
            Notify();
            return;
        }

        SelectedCharger = charger;
        ActiveAccountId = maTaiKhoan;
        ActiveVehicleLabel = vehicleLabel;
        BatteryCapacityKwh = batteryKwh > 0 ? batteryKwh : 75m;
        CurrentSoc = Math.Clamp(initialSoc, 5m, 95m);
        EnergyDeliveredKwh = 0m;
        EstimatedCostVnd = 0m;
        SimulatedMinutes = 0;
        ActiveSessionId = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        IsCharging = true;
        OcppStatus = "CHARGING";
        ChargingPhase = CurrentSoc < 80m ? "Pha sạc nhanh (CC)" : "Pha giảm dòng bảo vệ pin (CV)";

        AddLog("OK", $"[OCPP StartTransaction] Phiên #{ActiveSessionId} bắt đầu cho {vehicleLabel} tại {charger.TenTru} (Pin ban đầu {CurrentSoc:0.0}%).");
        Notify();

        if (FullSoaMode)
            await TryPostIoTStatusAsync(charger.MaTruSac, "CHARGING", null);

        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        _ = RunLoopAsync(_cts.Token);
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
            while (await timer.WaitForNextTickAsync(ct))
            {
                if (!IsCharging) break;

                var maxPower = Math.Min(SelectedCharger.CongSuatKw, VehicleMaxKw);
                // Đường cong 2 pha: CC (<80%) giữ ~94% đỉnh; CV (>=80%) giảm dần về 28% đỉnh
                decimal factor;
                if (CurrentSoc < 80m)
                {
                    ChargingPhase = "Pha sạc nhanh dòng ổn định (CC < 80%)";
                    factor = 0.92m + (decimal)(_rng.NextDouble() * 0.04);
                }
                else
                {
                    ChargingPhase = "Pha giảm dòng bảo vệ pin (CV ≥ 80%)";
                    var ratio = (CurrentSoc - 80m) / 20m; // 0 -> 1
                    factor = Math.Max(0.28m, 0.92m - ratio * 0.64m);
                }

                var power = Math.Round(maxPower * factor, 2);
                // 1 giây thực tế * TimeScale -> giờ
                var hoursDelta = (decimal)TimeScale / 3600m;
                var deltaKwh = Math.Round(power * hoursDelta, 3);
                var newSoc = CurrentSoc + (deltaKwh / BatteryCapacityKwh) * 100m;

                if (newSoc >= 100m)
                {
                    var remainingKwh = ((100m - CurrentSoc) / 100m) * BatteryCapacityKwh;
                    EnergyDeliveredKwh = Math.Round(EnergyDeliveredKwh + remainingKwh, 2);
                    CurrentSoc = 100m;
                    InstantPowerKw = 0m;
                    EstimatedCostVnd = Math.Round(EnergyDeliveredKwh * SelectedCharger.DonGiaVnd, 0);
                    SimulatedMinutes = Math.Max(1, SimulatedMinutes + (int)Math.Ceiling(TimeScale / 60.0));
                    await CompleteSessionInternalAsync("DAY_PIN", "AVAILABLE");
                    break;
                }
                else
                {
                    CurrentSoc = Math.Round(newSoc, 2);
                    InstantPowerKw = power;
                    EnergyDeliveredKwh = Math.Round(EnergyDeliveredKwh + deltaKwh, 2);
                    EstimatedCostVnd = Math.Round(EnergyDeliveredKwh * SelectedCharger.DonGiaVnd, 0);
                    SimulatedMinutes += Math.Max(1, (int)Math.Round(TimeScale / 60.0));
                }

                if (SimulatedMinutes % 3 == 0)
                    AddLog("TELEMETRY", $"[MeterValues] Công suất: {InstantPowerKw:0.0} kW | Đã nạp: {EnergyDeliveredKwh:0.00} kWh | Pin: {CurrentSoc:0.0}%");

                if (FullSoaMode)
                    await TryPostTelemetryAsync(ActiveSessionId, InstantPowerKw, EnergyDeliveredKwh, (int)Math.Round(CurrentSoc));

                Notify();
            }
        }
        catch (OperationCanceledException) { }
    }

    public async Task StopChargingAsync(string reason = "NGUOI_DUNG_DUNG")
    {
        if (!IsCharging) return;
        _cts?.Cancel();
        await CompleteSessionInternalAsync(reason, "AVAILABLE");
    }

    public async Task InjectFaultAsync(string errorCode, string description)
    {
        _cts?.Cancel();
        var wasCharging = IsCharging;
        if (IsCharging)
            await CompleteSessionInternalAsync("LOI_THIET_BI", "FAULTED");
        else
        {
            OcppStatus = "FAULTED";
            ChargingPhase = $"LỖI: {errorCode}";
        }

        AddLog("ERROR", $"[OCPP StatusNotification: FAULTED] Trụ #{SelectedCharger.MaTruSac} báo lỗi {errorCode}: {description}" +
                        (wasCharging ? " (Phiên sạc đã ngắt an toàn)." : "."));

        if (FullSoaMode)
            await TryPostIoTStatusAsync(SelectedCharger.MaTruSac, "FAULTED", errorCode);

        // Gửi cảnh báo thật vào Notification Service qua Gateway
        await SendAlertToNotificationAsync(SelectedCharger.MaTruSac, $"{errorCode} - {description}");
        Notify();
        if (OnAlertOrCompleted is not null) await OnAlertOrCompleted.Invoke();
    }

    public async Task SetMaintenanceAsync()
    {
        if (IsCharging)
        {
            AddLog("WARN", "Không thể chuyển sang BAO_TRI khi trụ đang sạc!");
            Notify();
            return;
        }
        OcppStatus = "UNAVAILABLE";
        ChargingPhase = "ĐANG BẢO TRÌ (UNAVAILABLE)";
        AddLog("WARN", $"Trụ #{SelectedCharger.MaTruSac} đã chuyển sang trạng thái bảo trì (UNAVAILABLE).");
        if (FullSoaMode) await TryPostIoTStatusAsync(SelectedCharger.MaTruSac, "UNAVAILABLE", null);
        Notify();
    }

    public async Task RecoverChargerAsync()
    {
        if (IsCharging) return;
        OcppStatus = "AVAILABLE";
        ChargingPhase = "SẴN SÀNG (AVAILABLE)";
        AddLog("OK", $"Trụ #{SelectedCharger.MaTruSac} đã khắc phục xong và sẵn sàng phục vụ (AVAILABLE).");
        if (FullSoaMode) await TryPostIoTStatusAsync(SelectedCharger.MaTruSac, "AVAILABLE", null);
        Notify();
    }

    private async Task CompleteSessionInternalAsync(string reason, string nextOcppStatus)
    {
        IsCharging = false;
        InstantPowerKw = 0m;
        OcppStatus = nextOcppStatus;
        ChargingPhase = reason == "DAY_PIN" ? "ĐÃ SẠC ĐẦY (100%)" : $"ĐÃ DỪNG ({reason})";

        var kwh = Math.Max(0.10m, EnergyDeliveredKwh);
        var totalVnd = Math.Round(kwh * SelectedCharger.DonGiaVnd, 0);
        var durationMin = Math.Max(1, SimulatedMinutes);
        var endUtc = DateTime.UtcNow;
        var startUtc = endUtc.AddMinutes(-durationMin);

        AddLog("OK", $"[OCPP StopTransaction] Kết thúc phiên #{ActiveSessionId} ({reason}): {kwh:0.00} kWh, {durationMin} phút, tổng tiền {totalVnd:N0} VND.");

        if (FullSoaMode)
            await TryPostIoTStatusAsync(SelectedCharger.MaTruSac, nextOcppStatus, null);

        // Đẩy sự kiện hoàn tất sang Report & Notification của Trọng
        await RecordToReportAndNotifyAsync(ActiveSessionId, ActiveAccountId, SelectedCharger, kwh, totalVnd, durationMin, startUtc, endUtc);
        Notify();
        if (OnAlertOrCompleted is not null) await OnAlertOrCompleted.Invoke();
    }

    private async Task RecordToReportAndNotifyAsync(long sessionId, long accountId, SimChargerPreset ch, decimal kwh, decimal totalVnd, int mins, DateTime startUtc, DateTime endUtc)
    {
        try
        {
            var client = _httpFactory.CreateClient("Gateway");

            // 1. Ghi sự kiện PHIEN_SAC sang Report Service
            using var msg1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/reports/events")
            {
                Content = JsonContent.Create(new
                {
                    loaiSuKien = "PHIEN_SAC",
                    maThamChieu = sessionId,
                    maTaiKhoan = accountId,
                    maTram = ch.MaTram,
                    khuVuc = ch.KhuVuc,
                    maTruSac = ch.MaTruSac,
                    dienNangKwh = kwh,
                    trangThai = "HOAN_TAT",
                    thoiGianBatDau = startUtc,
                    thoiGianKetThuc = endUtc,
                    soPhutSuDung = mins,
                    thoiGian = endUtc
                })
            };
            msg1.Headers.Add("X-Internal-Key", InternalKey);
            await client.SendAsync(msg1);

            // 2. Ghi sự kiện THANH_TOAN sang Report Service (giả lập đã thanh toán để dashboard có doanh thu)
            var txId = sessionId + 100000;
            using var msg2 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/reports/events")
            {
                Content = JsonContent.Create(new
                {
                    loaiSuKien = "THANH_TOAN",
                    maThamChieu = txId,
                    maTaiKhoan = accountId,
                    maTram = ch.MaTram,
                    khuVuc = ch.KhuVuc,
                    maTruSac = ch.MaTruSac,
                    soTien = totalVnd,
                    trangThai = "THANH_CONG",
                    thoiGian = endUtc
                })
            };
            msg2.Headers.Add("X-Internal-Key", InternalKey);
            await client.SendAsync(msg2);

            // 3. Gửi thông báo KET_THUC_SAC sang Notification Service
            using var msg3 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/notifications/events")
            {
                Content = JsonContent.Create(new
                {
                    loaiSuKien = "KET_THUC_SAC",
                    maNguoiNhan = accountId,
                    maThamChieu = sessionId,
                    thamSo = new Dictionary<string, string>
                    {
                        ["maPhienSac"] = sessionId.ToString(),
                        ["dienNangKwh"] = kwh.ToString("0.00")
                    }
                })
            };
            msg3.Headers.Add("X-Internal-Key", InternalKey);
            await client.SendAsync(msg3);

            AddLog("INFO", "Đã đồng bộ dữ liệu phiên sạc sang Report Service và Notification Service.");
        }
        catch (Exception ex)
        {
            AddLog("WARN", $"Không thể đồng bộ sang Report/Notification: {ex.Message}");
        }
    }

    private async Task SendAlertToNotificationAsync(long maTruSac, string moTaLoi)
    {
        try
        {
            var client = _httpFactory.CreateClient("Gateway");
            using var msg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/notifications/alerts")
            {
                Content = JsonContent.Create(new { maTruSac, moTaLoi })
            };
            msg.Headers.Add("X-Internal-Key", InternalKey);
            var resp = await client.SendAsync(msg);
            if (resp.IsSuccessStatusCode)
                AddLog("INFO", "Đã đẩy cảnh báo thiết bị sang Notification Service cho Quản trị viên & Nhân viên.");
        }
        catch (Exception ex)
        {
            AddLog("WARN", $"Lỗi gửi cảnh báo sang Notification: {ex.Message}");
        }
    }

    private async Task TryPostIoTStatusAsync(long maTruSac, string ocppState, string? errorCode)
    {
        try
        {
            var client = _httpFactory.CreateClient("Gateway");
            using var msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/devices/{maTruSac}/iot-status")
            {
                Content = JsonContent.Create(new { maTrangThaiPhanCung = ocppState, maLoi = errorCode, thoiGianNhanTin = DateTime.UtcNow })
            };
            msg.Headers.Add("X-Internal-Key", InternalKey);
            await client.SendAsync(msg);
        }
        catch { /* Device service có thể chưa chạy */ }
    }

    private async Task TryPostTelemetryAsync(long sessionId, decimal powerKw, decimal energyKwh, int soc)
    {
        try
        {
            var client = _httpFactory.CreateClient("Gateway");
            using var msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/charging-sessions/{sessionId}/telemetry")
            {
                Content = JsonContent.Create(new { congSuatKw = powerKw, dienNangTichLuy = energyKwh, phanTramPin = soc })
            };
            msg.Headers.Add("X-Internal-Key", InternalKey);
            await client.SendAsync(msg);
        }
        catch { /* Session service có thể chưa chạy */ }
    }

    private void AddLog(string level, string msg)
    {
        lock (_lock)
        {
            Logs.Insert(0, new SimLogEntry(DateTime.UtcNow, level, msg));
            if (Logs.Count > 40) Logs.RemoveAt(Logs.Count - 1);
        }
    }

    private void Notify() => OnUpdated?.Invoke();

    public void Dispose() => _cts?.Cancel();
}
