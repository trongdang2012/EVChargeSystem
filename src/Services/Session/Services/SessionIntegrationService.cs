using System.Net.Http.Json;
using System.Text.Json;
using EVCharge.Session.Data;

namespace EVCharge.Session.Services;

public record ChargerPreset(long MaTruSac, string QrCode, long MaTram, string TenTram, string KhuVuc, string LoaiTru, decimal CongSuatKw);
public record DeviceLookupResult(bool Ok, string? ErrorMessage, long MaTruSac, long? MaTram, string? QrCode, string? LoaiTru, decimal? CongSuatKw, string? TrangThai);
public record ReservationCheckResult(bool Ok, string? ErrorMessage, long? MaTaiKhoan, long? MaTram, long? MaTruSac);
public record BillingFinalizeResult(long? MaHoaDon, decimal? TongTien);

public sealed class SessionIntegrationService
{
    private static readonly Dictionary<string, ChargerPreset> FallbackByQr = new(StringComparer.OrdinalIgnoreCase)
    {
        ["EV-TRU-03"] = new(3, "EV-TRU-03", 12, "Trạm sạc Nguyễn Huệ", "Gia Lai", "NHANH", 60m),
        ["EV-TRU-04"] = new(4, "EV-TRU-04", 12, "Trạm sạc Nguyễn Huệ", "Gia Lai", "THUONG", 22m),
        ["EV-TRU-07"] = new(7, "EV-TRU-07", 15, "Quảng trường Quy Nhơn", "Gia Lai", "SIEU_NHANH", 120m)
    };

    private static readonly Dictionary<long, ChargerPreset> FallbackById =
        FallbackByQr.Values.ToDictionary(x => x.MaTruSac);

    private readonly IHttpClientFactory _httpFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<SessionIntegrationService> _logger;

    public SessionIntegrationService(
        IHttpClientFactory httpFactory,
        IConfiguration config,
        ILogger<SessionIntegrationService> logger)
    {
        _httpFactory = httpFactory;
        _config = config;
        _logger = logger;
    }

    private string InternalApiKey => _config["InternalAuth:ApiKey"] ?? "EVCHARGE_INTERNAL_DEV_KEY";

    public static DateTime EnsureUtc(DateTime dt) => dt.Kind switch
    {
        DateTimeKind.Utc => dt,
        DateTimeKind.Local => dt.ToUniversalTime(),
        _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
    };

    public static SessionDto ToDto(PhienSac x) => new(
        x.MaPhienSac,
        x.MaTaiKhoan,
        x.MaPhuongTien,
        x.MaDatCho,
        x.MaTram,
        x.TenTram,
        x.KhuVuc,
        x.MaTruSac,
        x.MaQrTru,
        x.LoaiTru,
        x.CongSuatKw,
        x.CongSuatTucThoiKw,
        x.DaCamDay,
        x.DaXacThucQr,
        x.PhanTramPinBanDau,
        x.PhanTramPinHienTai,
        x.MucPinMucTieu,
        x.DienNangTichLuy,
        x.DienNangKwh,
        x.SoPhutSac,
        x.TrangThai,
        x.LyDoKetThuc,
        x.MaLoi,
        x.MaHoaDon,
        x.TongTienTamTinh,
        EnsureUtc(x.ThoiGianBatDau),
        x.ThoiGianKetThuc.HasValue ? EnsureUtc(x.ThoiGianKetThuc.Value) : null
    );

    public static ChargerPreset? FindPreset(long? maTruSac, string? qrCode)
    {
        if (!string.IsNullOrWhiteSpace(qrCode) && FallbackByQr.TryGetValue(qrCode.Trim(), out var byQr))
            return byQr;
        if (maTruSac.HasValue && FallbackById.TryGetValue(maTruSac.Value, out var byId))
            return byId;
        return null;
    }

    public async Task<DeviceLookupResult?> TryLookupDeviceAsync(long? maTruSac, string? qrCode, CancellationToken ct = default)
    {
        try
        {
            var client = _httpFactory.CreateClient("DeviceService");
            var path = maTruSac is > 0
                ? $"/devices/{maTruSac.Value}"
                : (!string.IsNullOrWhiteSpace(qrCode) ? $"/devices/by-qr/{Uri.EscapeDataString(qrCode.Trim())}" : null);
            if (path is null) return null;

            using var msg = new HttpRequestMessage(HttpMethod.Get, path);
            msg.Headers.Add("X-Internal-Key", InternalApiKey);
            var resp = await client.SendAsync(msg, ct);
            if (!resp.IsSuccessStatusCode) return null;

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            var id = ReadLong(root, "maTruSac") ?? maTruSac ?? 0;
            if (id <= 0) return null;

            var status = (ReadString(root, "trangThai") ?? ReadString(root, "maTrangThaiPhanCung") ?? "").Trim().ToUpperInvariant();
            if (status is "FAULTED" or "LOI" or "UNAVAILABLE" or "BAO_TRI" or "MAT_KET_NOI")
                return new DeviceLookupResult(false, $"Trụ sạc #{id} đang ở trạng thái {status}, không thể bật sạc.", id, null, null, null, null, status);

            var power = ReadDecimal(root, "congSuatKw") ?? ReadDecimal(root, "congSuatToiDaKw");
            var loaiTru = ReadString(root, "loaiTru") ?? InferChargerType(power);
            return new DeviceLookupResult(
                true,
                null,
                id,
                ReadLong(root, "maTram"),
                ReadString(root, "maQr") ?? ReadString(root, "qrCode"),
                loaiTru,
                power,
                status);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Không kết nối được Device Service khi tra cứu trụ.");
            return null;
        }
    }

    public async Task<(string? TenTram, string? KhuVuc)> TryLookupStationAsync(long maTram, CancellationToken ct = default)
    {
        try
        {
            var client = _httpFactory.CreateClient("StationService");
            using var msg = new HttpRequestMessage(HttpMethod.Get, $"/stations/{maTram}");
            msg.Headers.Add("X-Internal-Key", InternalApiKey);
            var resp = await client.SendAsync(msg, ct);
            if (!resp.IsSuccessStatusCode) return (null, null);

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            return (ReadString(root, "tenTram"), ReadString(root, "khuVuc") ?? ReadString(root, "tinhThanh"));
        }
        catch
        {
            return (null, null);
        }
    }

    public async Task<ReservationCheckResult> TryVerifyAndCheckInReservationAsync(
        long maDatCho,
        long maTaiKhoan,
        long maTruSac,
        long maPhienSac,
        bool checkInNow,
        CancellationToken ct = default)
    {
        try
        {
            var client = _httpFactory.CreateClient("ReservationService");
            if (!checkInNow)
            {
                using var getMsg = new HttpRequestMessage(HttpMethod.Get, $"/reservations/{maDatCho}");
                getMsg.Headers.Add("X-Internal-Key", InternalApiKey);
                var resp = await client.SendAsync(getMsg, ct);
                if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
                    return new(false, $"Không tìm thấy phiếu đặt chỗ #{maDatCho}.", null, null, null);
                if (!resp.IsSuccessStatusCode)
                    return new(true, null, null, null, null);

                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
                var root = doc.RootElement;
                var ownerId = ReadLong(root, "maTaiKhoan");
                var status = ReadString(root, "trangThai");
                var chargerId = ReadLong(root, "maTruSac");
                var stationId = ReadLong(root, "maTram");

                if (ownerId.HasValue && ownerId.Value != maTaiKhoan)
                    return new(false, "Phiếu đặt chỗ không thuộc tài khoản đang mở phiên sạc.", ownerId, stationId, chargerId);
                if (chargerId.HasValue && maTruSac > 0 && chargerId.Value != maTruSac)
                    return new(false, $"Phiếu đặt chỗ #{maDatCho} dành cho trụ #{chargerId.Value}, không khớp trụ #{maTruSac}.", ownerId, stationId, chargerId);
                if (!string.Equals(status, "DA_XAC_NHAN", StringComparison.OrdinalIgnoreCase))
                    return new(false, $"Phiếu đặt chỗ #{maDatCho} đang ở trạng thái {status}, không thể dùng để mở phiên sạc.", ownerId, stationId, chargerId);

                return new(true, null, ownerId, stationId, chargerId);
            }
            else
            {
                using var postMsg = new HttpRequestMessage(HttpMethod.Post, $"/reservations/{maDatCho}/check-in")
                {
                    Content = JsonContent.Create(new { maPhienSac })
                };
                postMsg.Headers.Add("X-Internal-Key", InternalApiKey);
                await client.SendAsync(postMsg, ct);
                return new(true, null, maTaiKhoan, null, maTruSac);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Không kết nối được Reservation Service cho phiếu #{MaDatCho}.", maDatCho);
            return new(true, null, null, null, null);
        }
    }

    public async Task TryUpdateDeviceStateAsync(long maTruSac, string ocppState, string? errorCode, CancellationToken ct = default)
    {
        try
        {
            var client = _httpFactory.CreateClient("DeviceService");
            using var iotMsg = new HttpRequestMessage(HttpMethod.Post, $"/devices/{maTruSac}/iot-status")
            {
                Content = JsonContent.Create(new { maTrangThaiPhanCung = ocppState, maLoi = errorCode, thoiGianNhanTin = DateTime.UtcNow })
            };
            iotMsg.Headers.Add("X-Internal-Key", InternalApiKey);
            var resp = await client.SendAsync(iotMsg, ct);
            if (!resp.IsSuccessStatusCode)
            {
                using var patchMsg = new HttpRequestMessage(HttpMethod.Patch, $"/devices/{maTruSac}/status")
                {
                    Content = JsonContent.Create(new { trangThai = ocppState, nguonCapNhat = "PHIEN_SAC", lyDo = errorCode })
                };
                patchMsg.Headers.Add("X-Internal-Key", InternalApiKey);
                await client.SendAsync(patchMsg, ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Không cập nhật được trạng thái trụ #{MaTruSac} sang {State}.", maTruSac, ocppState);
        }
    }

    public async Task<BillingFinalizeResult?> TryFinalizeBillingAsync(PhienSac s, CancellationToken ct = default)
    {
        try
        {
            var client = _httpFactory.CreateClient("BillingService");
            using var msg = new HttpRequestMessage(HttpMethod.Post, $"/billing/sessions/{s.MaPhienSac}/finalize")
            {
                Content = JsonContent.Create(new
                {
                    maTaiKhoan = s.MaTaiKhoan,
                    maTram = s.MaTram,
                    khuVuc = s.KhuVuc,
                    maTruSac = s.MaTruSac,
                    loaiTru = s.LoaiTru ?? InferChargerType(s.CongSuatKw),
                    congSuatKw = s.CongSuatKw,
                    dienNangKwh = s.DienNangKwh ?? s.DienNangTichLuy,
                    soPhutSac = s.SoPhutSac ?? 1,
                    thoiGianBatDau = EnsureUtc(s.ThoiGianBatDau),
                    thoiGianKetThuc = EnsureUtc(s.ThoiGianKetThuc ?? DateTime.UtcNow)
                })
            };
            msg.Headers.Add("X-Internal-Key", InternalApiKey);
            var resp = await client.SendAsync(msg, ct);
            if (!resp.IsSuccessStatusCode) return null;

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            return new BillingFinalizeResult(ReadLong(root, "maHoaDon"), ReadDecimal(root, "tongTien"));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Không gọi được Billing Service khi kết thúc phiên #{MaPhienSac}.", s.MaPhienSac);
            return null;
        }
    }

    public async Task TryRecordReportAsync(PhienSac s, CancellationToken ct = default)
    {
        try
        {
            var client = _httpFactory.CreateClient("ReportService");
            var endUtc = EnsureUtc(s.ThoiGianKetThuc ?? DateTime.UtcNow);
            using var msg = new HttpRequestMessage(HttpMethod.Post, "/reports/events")
            {
                Content = JsonContent.Create(new
                {
                    loaiSuKien = "PHIEN_SAC",
                    maThamChieu = s.MaPhienSac,
                    maTaiKhoan = s.MaTaiKhoan,
                    maTram = s.MaTram,
                    maTruSac = s.MaTruSac,
                    khuVuc = s.KhuVuc,
                    dienNangKwh = s.DienNangKwh ?? s.DienNangTichLuy,
                    trangThai = s.TrangThai == SessionStatuses.BiNgatLoi ? "BI_NGAT_LOI" : "HOAN_TAT",
                    thoiGian = endUtc,
                    thoiGianBatDau = EnsureUtc(s.ThoiGianBatDau),
                    thoiGianKetThuc = endUtc,
                    soPhutSuDung = s.SoPhutSac ?? 1
                })
            };
            msg.Headers.Add("X-Internal-Key", InternalApiKey);
            await client.SendAsync(msg, ct);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Không ghi được lịch sử phiên #{MaPhienSac} sang Report Service.", s.MaPhienSac);
        }
    }

    public async Task TryNotifySessionEndedAsync(PhienSac s, bool isFault, string? faultDescription, CancellationToken ct = default)
    {
        try
        {
            var client = _httpFactory.CreateClient("NotificationService");
            using var msg = new HttpRequestMessage(HttpMethod.Post, "/notifications/events")
            {
                Content = JsonContent.Create(new
                {
                    loaiSuKien = "KET_THUC_SAC",
                    maNguoiNhan = s.MaTaiKhoan,
                    maThamChieu = s.MaPhienSac,
                    thamSo = new Dictionary<string, string>
                    {
                        ["maPhienSac"] = s.MaPhienSac.ToString(),
                        ["dienNangKwh"] = (s.DienNangKwh ?? s.DienNangTichLuy).ToString("0.00")
                    }
                })
            };
            msg.Headers.Add("X-Internal-Key", InternalApiKey);
            await client.SendAsync(msg, ct);

            if (isFault)
            {
                using var alertMsg = new HttpRequestMessage(HttpMethod.Post, "/notifications/alerts")
                {
                    Content = JsonContent.Create(new
                    {
                        maTruSac = s.MaTruSac,
                        moTaLoi = string.IsNullOrWhiteSpace(faultDescription)
                            ? $"Phiên sạc #{s.MaPhienSac} bị ngắt do sự cố ({s.MaLoi ?? "LOI_THIET_BI"})"
                            : $"{s.MaLoi ?? "LOI_THIET_BI"} - {faultDescription}"
                    })
                };
                alertMsg.Headers.Add("X-Internal-Key", InternalApiKey);
                await client.SendAsync(alertMsg, ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Không gửi được thông báo kết thúc phiên #{MaPhienSac}.", s.MaPhienSac);
        }
    }

    public static string InferChargerType(decimal? powerKw) => powerKw switch
    {
        >= 100m => "SIEU_NHANH",
        >= 40m => "NHANH",
        _ => "THUONG"
    };

    private static string? ReadString(JsonElement root, string propName)
        => root.TryGetProperty(propName, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static long? ReadLong(JsonElement root, string propName)
        => root.TryGetProperty(propName, out var p) && p.TryGetInt64(out var val) ? val : null;

    private static decimal? ReadDecimal(JsonElement root, string propName)
        => root.TryGetProperty(propName, out var p) && p.TryGetDecimal(out var val) ? val : null;
}
