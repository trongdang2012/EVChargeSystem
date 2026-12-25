using System.Net.Http.Json;

namespace EVCharge.Web.Services;

public record SimChargerPreset(long MaTruSac, string QrCode, long MaTram, string TenTram, string KhuVuc, string TenTru, string LoaiDauSac, decimal CongSuatKw, decimal DonGiaVnd);

public record SimLogEntry(DateTime TimeUtc, string Source, string Level, string Message);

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
        new(3, "EV-TRU-03", 12, "Trạm sạc Nguyễn Huệ", "Gia Lai", "Trụ DC 60kW #A1", "CCS2", 60m, 3500m),
        new(4, "EV-TRU-04", 12, "Trạm sạc Nguyễn Huệ", "Gia Lai", "Trụ AC 22kW #A2", "Type 2", 22m, 3200m),
        new(7, "EV-TRU-07", 15, "Quảng trường Quy Nhơn", "Gia Lai", "Trụ Siêu nhanh 120kW #B1", "CCS2", 120m, 3900m),
    ];

    // Trạng thái phần cứng & kết nối thực tế giữa 3 thiết bị (App - Xe - Trụ)
    public bool CablePlugged { get; private set; }
    public bool ConnectorLocked { get; private set; }
    public bool WaitingForPayment { get; private set; }
    public int OverdueIdleMinutes { get; private set; }
    public bool QrVerified { get; private set; }
    public bool IsCharging { get; private set; }
    public bool FullSoaMode { get; set; } = true;

    public string OcppStatus { get; private set; } = "AVAILABLE"; // AVAILABLE | PREPARING | CHARGING | FINISHING | FAULTED | UNAVAILABLE
    public string ChargingPhase { get; private set; } = "Sẵn sàng phục vụ";
    public string? ChargerAlert { get; private set; }
    public string? VehicleAlert { get; private set; }

    public long ActiveAccountId { get; private set; } = 1;
    public string ActiveCustomerName { get; private set; } = "Chủ xe EVCharge";
    public long ActiveSessionId { get; private set; }
    public string ActiveVehicleLabel { get; private set; } = "Xe điện EV-SUV S8 (87.7 kWh)";
    public decimal BatteryCapacityKwh { get; private set; } = 87.7m;
    public decimal VehicleMaxKw { get; private set; } = 110m;
    public decimal MaxRangeKm { get; private set; } = 420m;
    public decimal TargetSoc { get; set; } = 100m;
    public SimChargerPreset SelectedCharger { get; private set; } = new(3, "EV-TRU-03", 12, "Trạm sạc Nguyễn Huệ", "Gia Lai", "Trụ DC 60kW #A1", "CCS2", 60m, 3500m);

    public decimal CurrentSoc { get; private set; } = 24m;
    public decimal InstantPowerKw { get; private set; } = 0m;
    public decimal VoltageV { get; private set; } = 0m;
    public decimal CurrentA { get; private set; } = 0m;
    public decimal BatteryTempC { get; private set; } = 29.5m;
    public decimal EnergyDeliveredKwh { get; private set; } = 0m;
    public decimal EstimatedCostVnd { get; private set; } = 0m;
    public int SimulatedMinutes { get; private set; } = 0;
    public int TimeScale { get; set; } = 60;

    public decimal EstimatedRangeKm => Math.Round((CurrentSoc / 100m) * MaxRangeKm, 0);

    public List<SimLogEntry> Logs { get; } = [];
    public event Action? OnUpdated;
    public event Func<Task>? OnAlertOrCompleted;

    public void SelectCharger(long maTruSac)
    {
        if (IsCharging || CablePlugged) return;
        var found = Chargers.FirstOrDefault(x => x.MaTruSac == maTruSac);
        if (found is not null)
        {
            SelectedCharger = found;
            QrVerified = false;
            AddLog("TRỤ", "INFO", $"Đã chuyển sang {found.TenTru} (Mã QR: {found.QrCode}, {found.CongSuatKw} kW).");
            Notify();
        }
    }

    public void SelectVehicle(string label, decimal capacityKwh)
    {
        if (IsCharging) return;
        ActiveVehicleLabel = label;
        BatteryCapacityKwh = capacityKwh > 0 ? capacityKwh : 87.7m;
        AddLog("XE", "INFO", $"Xe đang đỗ tại ô sạc: {ActiveVehicleLabel}.");
        Notify();
    }

    public void SetInitialSoc(decimal soc)
    {
        if (IsCharging) return;
        CurrentSoc = Math.Clamp(soc, 5m, 95m);
        VehicleAlert = CurrentSoc <= 20m ? "Pin yếu (< 20%) — Vui lòng kết nối sạc ngay!" : null;
        Notify();
    }

    // Thao tác 1 (trên Trụ/Xe): Cắm súng sạc từ trụ vào cổng sạc xe
    public async Task PlugCableAsync()
    {
        if (IsCharging || CablePlugged) return;
        if (OcppStatus is "FAULTED" or "UNAVAILABLE")
        {
            ChargerAlert = $"Trụ #{SelectedCharger.MaTruSac} đang {OcppStatus}, không nhận kết nối súng sạc!";
            AddLog("TRỤ", "WARN", ChargerAlert);
            Notify();
            return;
        }
        CablePlugged = true;
        OcppStatus = "PREPARING";
        ChargingPhase = "Đã cắm dây — Chờ App quét QR xác thực";
        ChargerAlert = null;
        VehicleAlert = "Đã kết nối súng sạc với xe. Xe tự động khóa cần số ở chế độ P.";
        AddLog("TRỤ↔XE", "OK", $"Đã cắm súng sạc {SelectedCharger.LoaiDauSac} vào xe {ActiveVehicleLabel}. Đợi App quét mã QR ({SelectedCharger.QrCode}).");
        if (FullSoaMode) await TryPostIoTStatusAsync(SelectedCharger.MaTruSac, "PREPARING", null);
        Notify();
    }

    // Thao tác kiểm tra an toàn trên Xe: thử chuyển sang số D khi đang cắm dây
    public void TryShiftToDrive()
    {
        if (CablePlugged || IsCharging)
        {
            VehicleAlert = "CẢNH BÁO AN TOÀN: Đang cắm súng sạc! Không thể chuyển sang số D để di chuyển.";
            AddLog("XE", "ERROR", VehicleAlert);
        }
        else
        {
            VehicleAlert = "Xe ở trạng thái sẵn sàng di chuyển (Ready to Drive).";
            AddLog("XE", "OK", "Súng sạc đã rút an toàn — Cho phép chuyển số D.");
        }
        Notify();
    }

    // Thao tác 2 (trên App): Quét QR trụ sạc để xác thực
    public (bool Ok, string Message) VerifyQrFromApp(string qrInput)
    {
        var code = (qrInput ?? "").Trim().ToUpperInvariant();
        var match = Chargers.FirstOrDefault(x => x.QrCode.Equals(code, StringComparison.OrdinalIgnoreCase));
        if (match is null)
            return (false, $"Mã QR '{qrInput}' không tồn tại trong hệ thống.");

        if (!IsCharging && !CablePlugged)
            SelectedCharger = match;
        else if (match.MaTruSac != SelectedCharger.MaTruSac)
            return (false, $"Bạn đang cắm dây ở trụ {SelectedCharger.QrCode}, không khớp với mã {code}!");

        if (OcppStatus is "FAULTED" or "UNAVAILABLE")
            return (false, $"Trụ {match.TenTru} đang {OcppStatus}, không thể kích hoạt sạc.");

        QrVerified = true;
        AddLog("APP", "OK", $"App chủ xe đã quét QR {match.QrCode} thành công.");
        Notify();
        return (true, $"Đã nhận diện {match.TenTru} ({match.CongSuatKw} kW — {match.DonGiaVnd:N0} đ/kWh).");
    }

    // Thao tác 3: Bắt đầu cấp điện (từ App sau khi đã cắm dây + quét QR)
    public async Task<(bool Ok, string Message)> StartChargingAsync(long maTaiKhoan, string customerName, string? vehicleLabel = null, decimal? batteryKwh = null)
    {
        if (IsCharging) return (false, "Phiên sạc đang diễn ra.");
        if (!CablePlugged) return (false, "Chưa cắm súng sạc từ trụ vào xe! Hãy cắm dây trên màn hình Trụ/Xe trước.");
        if (!QrVerified) return (false, "Chưa quét mã QR trụ sạc để xác thực.");
        if (OcppStatus is "FAULTED" or "UNAVAILABLE") return (false, $"Trụ đang {OcppStatus}, không thể cấp điện.");

        ActiveAccountId = maTaiKhoan;
        ActiveCustomerName = customerName;
        if (!string.IsNullOrWhiteSpace(vehicleLabel)) ActiveVehicleLabel = vehicleLabel;
        if (batteryKwh is > 0) BatteryCapacityKwh = batteryKwh.Value;

        ConnectorLocked = true;
        WaitingForPayment = false;
        OverdueIdleMinutes = 0;
        EnergyDeliveredKwh = 0m;
        EstimatedCostVnd = 0m;
        SimulatedMinutes = 0;
        ActiveSessionId = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        IsCharging = true;
        OcppStatus = "CHARGING";
        ChargerAlert = null;
        VehicleAlert = "Đã khóa chốt súng sạc an toàn — Đang nhận điện từ trụ.";
        ChargingPhase = CurrentSoc < 80m ? "Pha sạc nhanh (CC < 80%)" : "Pha giảm dòng bảo vệ pin (CV ≥ 80%)";

        AddLog("OCPP", "OK", $"[RemoteStartTransaction] Phiên #{ActiveSessionId} bắt đầu cấp điện cho {ActiveCustomerName} ({ActiveVehicleLabel}).");
        Notify();

        if (FullSoaMode)
            await TryPostIoTStatusAsync(SelectedCharger.MaTruSac, "CHARGING", null);

        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        _ = RunLoopAsync(_cts.Token);
        return (true, $"Bắt đầu phiên sạc #{ActiveSessionId}!");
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
                decimal factor;
                if (CurrentSoc < 80m)
                {
                    ChargingPhase = "Pha sạc nhanh (CC < 80%)";
                    factor = 0.92m + (decimal)(_rng.NextDouble() * 0.04);
                }
                else
                {
                    ChargingPhase = "Pha giảm dòng bảo vệ pin (CV ≥ 80%)";
                    var ratio = (CurrentSoc - 80m) / 20m;
                    factor = Math.Max(0.28m, 0.92m - ratio * 0.64m);
                }

                var power = Math.Round(maxPower * factor, 2);
                var isDc = SelectedCharger.CongSuatKw >= 40m;
                VoltageV = isDc ? Math.Round(385m + (CurrentSoc * 0.45m), 1) : 230m;
                CurrentA = VoltageV > 0 ? Math.Round((power * 1000m) / VoltageV, 1) : 0m;
                BatteryTempC = Math.Round(Math.Min(43.5m, BatteryTempC + 0.15m), 1);

                var hoursDelta = (decimal)TimeScale / 3600m;
                var deltaKwh = Math.Round(power * hoursDelta, 3);
                var newSoc = CurrentSoc + (deltaKwh / BatteryCapacityKwh) * 100m;

                if (newSoc >= TargetSoc)
                {
                    var remainingKwh = ((TargetSoc - CurrentSoc) / 100m) * BatteryCapacityKwh;
                    EnergyDeliveredKwh = Math.Round(EnergyDeliveredKwh + Math.Max(0m, remainingKwh), 2);
                    CurrentSoc = TargetSoc;
                    InstantPowerKw = 0m;
                    CurrentA = 0m;
                    EstimatedCostVnd = Math.Round(EnergyDeliveredKwh * SelectedCharger.DonGiaVnd, 0);
                    SimulatedMinutes = Math.Max(1, SimulatedMinutes + (int)Math.Ceiling(TimeScale / 60.0));
                    await CompleteSessionInternalAsync(TargetSoc >= 100m ? "DAY_PIN" : "DAT_MUC_PIN_MONG_MUON", "FINISHING");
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
                    AddLog("TELEMETRY", "TELEMETRY", $"[MeterValues] {InstantPowerKw:0.0} kW ({VoltageV:0}V / {CurrentA:0}A) | +{EnergyDeliveredKwh:0.00} kWh | Pin: {CurrentSoc:0.0}% | {BatteryTempC:0.0}°C");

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
        await CompleteSessionInternalAsync(reason, CablePlugged ? "FINISHING" : "AVAILABLE");
    }

    // Thao tác 4: Rút dây sạc khỏi xe sau khi dừng sạc
    public async Task UnplugCableAsync()
    {
        if (IsCharging)
        {
            ChargerAlert = "Không thể rút súng khi đang cấp điện cao áp! Vui lòng Dừng sạc trước.";
            VehicleAlert = "Chốt súng sạc đang khóa an toàn khi đang sạc.";
            AddLog("TRỤ↔XE", "ERROR", ChargerAlert);
            Notify();
            return;
        }
        if (WaitingForPayment)
        {
            ChargerAlert = "Chưa thanh toán hóa đơn! Không thể rút súng sạc cho tới khi hoàn tất thanh toán VNPay.";
            VehicleAlert = "Chốt súng sạc đang khóa chờ thanh toán hóa đơn.";
            AddLog("TRỤ↔XE", "WARN", ChargerAlert);
            Notify();
            return;
        }
        CablePlugged = false;
        ConnectorLocked = false;
        QrVerified = false;
        if (OcppStatus is "FINISHING" or "PREPARING")
        {
            OcppStatus = "AVAILABLE";
            ChargingPhase = "Sẵn sàng phục vụ";
        }
        ChargerAlert = null;
        VehicleAlert = "Đã rút súng sạc và đóng nắp cổng sạc. Xe sẵn sàng di chuyển.";
        AddLog("TRỤ↔XE", "OK", "Đã rút súng sạc về giá đỡ trụ. Trụ sẵn sàng đón xe tiếp theo.");
        if (FullSoaMode && OcppStatus == "AVAILABLE")
            await TryPostIoTStatusAsync(SelectedCharger.MaTruSac, "AVAILABLE", null);
        Notify();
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
            ChargingPhase = $"NGẮT SỰ CỐ: {errorCode}";
        }

        ConnectorLocked = false;
        InstantPowerKw = 0m;
        CurrentA = 0m;
        ChargerAlert = $"LỖI TRỤ #{SelectedCharger.MaTruSac} [{errorCode}]: {description}. Rơ-le đã ngắt an toàn!";
        VehicleAlert = wasCharging
            ? $"CẢNH BÁO TRÊN XE: Sạc bị ngắt đột ngột do trụ báo lỗi ({errorCode}). Vui lòng kiểm tra và rút dây!"
            : $"Cổng sạc báo mất tín hiệu trụ ({errorCode}).";

        AddLog("OCPP", "ERROR", $"[StatusNotification: FAULTED] {ChargerAlert}");

        if (FullSoaMode)
            await TryPostIoTStatusAsync(SelectedCharger.MaTruSac, "FAULTED", errorCode);

        await SendAlertToNotificationAsync(SelectedCharger.MaTruSac, $"{errorCode} - {description}");
        Notify();
        if (OnAlertOrCompleted is not null) await OnAlertOrCompleted.Invoke();
    }

    public async Task SetMaintenanceAsync()
    {
        if (IsCharging)
        {
            AddLog("TRỤ", "WARN", "Không thể chuyển sang BẢO TRÌ khi trụ đang sạc!");
            Notify();
            return;
        }
        OcppStatus = "UNAVAILABLE";
        ChargingPhase = "ĐANG BẢO TRÌ (UNAVAILABLE)";
        ChargerAlert = "Trụ tạm ngừng phục vụ để kỹ thuật viên kiểm tra bảo trì.";
        AddLog("TRỤ", "WARN", $"Trụ #{SelectedCharger.MaTruSac} chuyển trạng thái bảo trì (UNAVAILABLE).");
        if (FullSoaMode) await TryPostIoTStatusAsync(SelectedCharger.MaTruSac, "UNAVAILABLE", null);
        Notify();
    }

    public async Task RecoverChargerAsync()
    {
        if (IsCharging) return;
        OcppStatus = CablePlugged ? "PREPARING" : "AVAILABLE";
        ChargingPhase = CablePlugged ? "Đã cắm dây — Chờ xác thực" : "Sẵn sàng phục vụ";
        ChargerAlert = null;
        VehicleAlert = CablePlugged ? "Trụ đã khôi phục, sẵn sàng quét QR để sạc lại." : null;
        AddLog("TRỤ", "OK", $"Trụ #{SelectedCharger.MaTruSac} đã khôi phục ({OcppStatus}).");
        if (FullSoaMode) await TryPostIoTStatusAsync(SelectedCharger.MaTruSac, OcppStatus, null);
        Notify();
    }

    private async Task CompleteSessionInternalAsync(string reason, string nextOcppStatus)
    {
        IsCharging = false;
        ConnectorLocked = true;
        WaitingForPayment = true;
        InstantPowerKw = 0m;
        CurrentA = 0m;
        OcppStatus = nextOcppStatus;
        ChargingPhase = reason is "DAY_PIN" or "DAT_MUC_PIN_MONG_MUON"
            ? $"Hoàn tất ({CurrentSoc:0}%) — Mời rút dây"
            : $"Đã dừng ({reason})";
        VehicleAlert = reason == "DAY_PIN"
            ? "Pin đã đầy 100%! Vui lòng thanh toán để mở khóa chốt súng sạc và rút dây."
            : $"Phiên sạc kết thúc ({reason}). Vui lòng thanh toán để mở khóa chốt súng sạc.";

        var kwh = Math.Max(0.10m, EnergyDeliveredKwh);
        var totalVnd = Math.Round(kwh * SelectedCharger.DonGiaVnd, 0);
        var durationMin = Math.Max(1, SimulatedMinutes);
        var endUtc = DateTime.UtcNow;
        var startUtc = endUtc.AddMinutes(-durationMin);

        AddLog("OCPP", "OK", $"[StopTransaction] Phiên #{ActiveSessionId} ({reason}): {kwh:0.00} kWh • {durationMin} phút • {totalVnd:N0} VND.");

        if (FullSoaMode)
            await TryPostIoTStatusAsync(SelectedCharger.MaTruSac, nextOcppStatus, null);

        await RecordToReportAndNotifyAsync(ActiveSessionId, ActiveAccountId, SelectedCharger, kwh, totalVnd, durationMin, startUtc, endUtc);
        Notify();
        if (OnAlertOrCompleted is not null) await OnAlertOrCompleted.Invoke();
    }

    private async Task RecordToReportAndNotifyAsync(long sessionId, long accountId, SimChargerPreset ch, decimal kwh, decimal totalVnd, int mins, DateTime startUtc, DateTime endUtc)
    {
        try
        {
            var client = _httpFactory.CreateClient("Gateway");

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

            AddLog("SOA", "INFO", "Đã ghi nhận doanh thu/lịch sử vào Report (:5110) và gửi thông báo Notification (:5111).");
        }
        catch (Exception ex)
        {
            AddLog("SOA", "WARN", $"Chưa kết nối được Report/Notification: {ex.Message}");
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
                AddLog("SOA", "INFO", "Notification (:5111) đã phát cảnh báo tới Quản trị viên & Nhân viên.");
        }
        catch (Exception ex)
        {
            AddLog("SOA", "WARN", $"Lỗi gửi cảnh báo: {ex.Message}");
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
        catch { }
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
        catch { }
    }

    public void SimulateIdleOverdue(int extraMinutes = 10)
    {
        if (IsCharging || !CablePlugged) return;
        OverdueIdleMinutes += Math.Max(1, extraMinutes);
        EstimatedCostVnd = Math.Round(EnergyDeliveredKwh * SelectedCharger.DonGiaVnd, 0) + (OverdueIdleMinutes * 1000m);
        ChargerAlert = $"CẢNH BÁO CHIẾM TRỤ: Đã cắm quá hạn {OverdueIdleMinutes} phút sau khi sạc xong (+{OverdueIdleMinutes * 1000m:N0} đ phí chiếm trụ).";
        AddLog("IDLE_FEE", "WARN", ChargerAlert);
        Notify();
    }

    public void UnlockAfterPayment()
    {
        WaitingForPayment = false;
        ConnectorLocked = false;
        ChargerAlert = null;
        VehicleAlert = "Đã thanh toán thành công! Chốt súng sạc đã mở khóa, mời bạn rút dây.";
        AddLog("OCPP", "OK", "[UnlockConnector] Đã nhận xác nhận thanh toán thành công — Mở khóa chốt súng sạc.");
        Notify();
    }

    private void AddLog(string source, string level, string msg)
    {
        lock (_lock)
        {
            Logs.Insert(0, new SimLogEntry(DateTime.UtcNow, source, level, msg));
            if (Logs.Count > 50) Logs.RemoveAt(Logs.Count - 1);
        }
    }

    private void Notify() => OnUpdated?.Invoke();

    public void Dispose() => _cts?.Cancel();
}
