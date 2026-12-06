using System.Net.Http.Json;
using System.Text.Json;
using EVCharge.Reservation.Data;
using Microsoft.EntityFrameworkCore;

namespace EVCharge.Reservation.Services;

public record ChargerInfo(long MaTruSac, long? MaTram, string? TenTru, string? LoaiDauSac, string? TrangThai);
public record StationInfo(long MaTram, string? TenTram, string? KhuVuc);

public sealed class ReservationIntegrationService
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<ReservationIntegrationService> _logger;

    public ReservationIntegrationService(
        IHttpClientFactory httpFactory,
        IConfiguration config,
        ILogger<ReservationIntegrationService> logger)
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

    public static ReservationDto ToDto(DatCho x) => new(
        x.MaDatCho,
        x.MaCode,
        x.MaTaiKhoan,
        x.MaPhuongTien,
        x.MaTram,
        x.TenTram,
        x.KhuVuc,
        x.MaTruSac,
        x.TenTru,
        x.LoaiDauSac,
        EnsureUtc(x.ThoiGianBatDau),
        EnsureUtc(x.ThoiGianKetThucDuKien),
        EnsureUtc(x.HanCheckIn),
        x.TrangThai,
        x.MaPhienSac,
        x.GhiChu,
        x.LyDoHuy,
        EnsureUtc(x.ThoiGianTao),
        EnsureUtc(x.ThoiGianCapNhat)
    );

    public async Task<int> ExpireOverdueAsync(ReservationDbContext db, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var overdue = await db.DatChos
            .Where(x => x.TrangThai == ReservationStatuses.DaXacNhan && x.HanCheckIn < now)
            .ToListAsync(ct);

        if (overdue.Count == 0) return 0;

        foreach (var item in overdue)
        {
            item.TrangThai = ReservationStatuses.QuaHan;
            item.LyDoHuy = "Tự động hủy giữ chỗ do quá giờ hẹn mà chủ xe chưa tới trạm";
            item.ThoiGianCapNhat = now;
        }
        await db.SaveChangesAsync(ct);

        foreach (var item in overdue)
        {
            await TryUpdateDeviceStatusAsync(item.MaTruSac, "AVAILABLE", "Hết hạn giữ chỗ tự động", ct);
            await TryPushNotificationAsync(
                "HUY_DAT_CHO_QUA_HAN",
                item.MaTaiKhoan,
                item.MaDatCho,
                new Dictionary<string, string>
                {
                    ["maDatCho"] = item.MaCode,
                    ["noiDung"] = $"Phiếu đặt chỗ {item.MaCode} tại trụ #{item.MaTruSac} đã tự động hủy do quá hạn check-in."
                },
                ct);
        }

        _logger.LogInformation("Đã tự động hủy {Count} phiếu đặt chỗ quá hạn.", overdue.Count);
        return overdue.Count;
    }

    public async Task<(bool Ok, string? ErrorMessage, ChargerInfo? Info)> CheckChargerAsync(long maTruSac, CancellationToken ct = default)
    {
        try
        {
            var client = _httpFactory.CreateClient("DeviceService");
            using var msg = new HttpRequestMessage(HttpMethod.Get, $"/devices/{maTruSac}");
            msg.Headers.Add("X-Internal-Key", InternalApiKey);
            var resp = await client.SendAsync(msg, ct);
            if (!resp.IsSuccessStatusCode)
                return (true, null, null); // Device service chưa chạy hoặc chưa có route -> fallback an toàn

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            var status = ReadString(root, "trangThai") ?? ReadString(root, "maTrangThaiPhanCung");
            var normalized = (status ?? "").Trim().ToUpperInvariant();
            if (normalized is "FAULTED" or "LOI" or "UNAVAILABLE" or "BAO_TRI" or "MAT_KET_NOI")
                return (false, $"Trụ sạc #{maTruSac} đang ở trạng thái {normalized}, không thể đặt chỗ.", null);

            long? stationId = root.TryGetProperty("maTram", out var stProp) && stProp.TryGetInt64(out var sid) ? sid : null;
            var info = new ChargerInfo(
                maTruSac,
                stationId,
                ReadString(root, "tenTru"),
                ReadString(root, "loaiDauSac") ?? ReadString(root, "tenLoaiDauSac"),
                normalized);
            return (true, null, info);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Không kết nối được Device Service khi kiểm tra trụ #{MaTruSac}, dùng chế độ fallback.", maTruSac);
            return (true, null, null);
        }
    }

    public async Task<StationInfo?> TryGetStationAsync(long maTram, CancellationToken ct = default)
    {
        try
        {
            var client = _httpFactory.CreateClient("StationService");
            using var msg = new HttpRequestMessage(HttpMethod.Get, $"/stations/{maTram}");
            msg.Headers.Add("X-Internal-Key", InternalApiKey);
            var resp = await client.SendAsync(msg, ct);
            if (!resp.IsSuccessStatusCode) return null;

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            return new StationInfo(maTram, ReadString(root, "tenTram"), ReadString(root, "khuVuc") ?? ReadString(root, "tinhThanh"));
        }
        catch
        {
            return null;
        }
    }

    public async Task<bool?> VerifyVehicleOwnerAsync(long maTaiKhoan, long maPhuongTien, CancellationToken ct = default)
    {
        try
        {
            var client = _httpFactory.CreateClient("UserService");
            using var msg = new HttpRequestMessage(HttpMethod.Get, $"/users/{maTaiKhoan}/vehicles");
            msg.Headers.Add("X-Internal-Key", InternalApiKey);
            var resp = await client.SendAsync(msg, ct);
            if (!resp.IsSuccessStatusCode) return null;

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.TryGetProperty("maPhuongTien", out var idProp) && idProp.TryGetInt64(out var id) && id == maPhuongTien)
                    return true;
            }
            return false;
        }
        catch
        {
            return null;
        }
    }

    public async Task TryUpdateDeviceStatusAsync(long maTruSac, string trangThai, string? lyDo, CancellationToken ct = default)
    {
        try
        {
            var client = _httpFactory.CreateClient("DeviceService");
            using var msg = new HttpRequestMessage(HttpMethod.Patch, $"/devices/{maTruSac}/status")
            {
                Content = JsonContent.Create(new { trangThai, nguonCapNhat = "DAT_CHO", lyDo })
            };
            msg.Headers.Add("X-Internal-Key", InternalApiKey);
            await client.SendAsync(msg, ct);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Không cập nhật được trạng thái trụ #{MaTruSac} sang {Status}.", maTruSac, trangThai);
        }
    }

    public async Task TryPushNotificationAsync(
        string loaiSuKien,
        long maNguoiNhan,
        long maThamChieu,
        Dictionary<string, string> thamSo,
        CancellationToken ct = default)
    {
        try
        {
            var client = _httpFactory.CreateClient("NotificationService");
            using var msg = new HttpRequestMessage(HttpMethod.Post, "/notifications/events")
            {
                Content = JsonContent.Create(new { loaiSuKien, maNguoiNhan, maThamChieu, thamSo })
            };
            msg.Headers.Add("X-Internal-Key", InternalApiKey);
            await client.SendAsync(msg, ct);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Không gửi được thông báo {Event} tới Notification Service.", loaiSuKien);
        }
    }

    public async Task TryRecordReportAsync(DatCho r, CancellationToken ct = default)
    {
        try
        {
            var client = _httpFactory.CreateClient("ReportService");
            using var msg = new HttpRequestMessage(HttpMethod.Post, "/reports/events")
            {
                Content = JsonContent.Create(new
                {
                    loaiSuKien = "DAT_CHO",
                    maThamChieu = r.MaDatCho,
                    maTaiKhoan = r.MaTaiKhoan,
                    maTram = r.MaTram,
                    maTruSac = r.MaTruSac,
                    khuVuc = r.KhuVuc,
                    trangThai = r.TrangThai,
                    thoiGian = r.ThoiGianTao,
                    thoiGianBatDau = r.ThoiGianBatDau,
                    thoiGianKetThuc = r.ThoiGianKetThucDuKien
                })
            };
            msg.Headers.Add("X-Internal-Key", InternalApiKey);
            await client.SendAsync(msg, ct);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Không ghi nhận được sự kiện đặt chỗ #{MaDatCho} sang Report Service.", r.MaDatCho);
        }
    }

    private static string? ReadString(JsonElement root, string propName)
        => root.TryGetProperty(propName, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
}
