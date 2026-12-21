using System.Net.Http.Json;
using EVCharge.Device.Data;
using Microsoft.EntityFrameworkCore;

namespace EVCharge.Device.Services;

public class DeviceSyncService(
    IHttpClientFactory httpFactory,
    IConfiguration config,
    ILogger<DeviceSyncService> logger)
{
    private readonly string _internalKey = config["InternalAuth:ApiKey"] ?? "EVCHARGE_INTERNAL_DEV_KEY";

    private static readonly StationChargerSummary[] DevChargerFallbacks =
    [
        new(3, 12, "Trụ DC 60kW #A1", DeviceStatuses.Trong, "EV-TRU-03", 60m),
        new(4, 12, "Trụ AC 22kW #A2", DeviceStatuses.Trong, "EV-TRU-04", 22m),
        new(7, 15, "Trụ Siêu nhanh 120kW #B1", DeviceStatuses.Trong, "EV-TRU-07", 120m),
        new(8, 16, "Trụ DC 50kW #DN1", DeviceStatuses.Trong, "EV-TRU-08", 50m),
        new(9, 16, "Trụ AC 11kW #DN2", DeviceStatuses.BaoTri, "EV-TRU-09", 11m)
    ];

    public async Task<StationChargerSummary?> TryGetStationChargerByIdAsync(long maTruSac)
    {
        try
        {
            var client = httpFactory.CreateClient("StationService");
            var info = await client.GetFromJsonAsync<StationChargerSummary>($"/stations/chargers/{maTruSac}");
            if (info is not null) return info;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không lấy được thông tin trụ #{Id} từ Station Service (:5103).", maTruSac);
        }

        return DevChargerFallbacks.FirstOrDefault(x => x.MaTruSac == maTruSac);
    }

    public async Task<StationChargerSummary?> TryGetStationChargerByQrAsync(string maQr)
    {
        var code = maQr.Trim().ToUpperInvariant();
        try
        {
            var client = httpFactory.CreateClient("StationService");
            var info = await client.GetFromJsonAsync<StationChargerSummary>($"/stations/chargers/by-qr/{Uri.EscapeDataString(code)}");
            if (info is not null) return info;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không tra cứu được trụ QR '{Qr}' từ Station Service (:5103).", code);
        }

        return DevChargerFallbacks.FirstOrDefault(x => string.Equals(x.MaQr, code, StringComparison.OrdinalIgnoreCase));
    }

    public static (string BusinessStatus, string HardwareStatus)? ParseHardwareOrBusinessState(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return raw.Trim().ToUpperInvariant() switch
        {
            "AVAILABLE" or "TRONG" => (DeviceStatuses.Trong, "AVAILABLE"),
            "PREPARING" => (DeviceStatuses.Trong, "PREPARING"),
            "RESERVED" or "DA_DAT" => (DeviceStatuses.DaDat, "RESERVED"),
            "CHARGING" or "DANG_SAC" => (DeviceStatuses.DangSac, "CHARGING"),
            "FINISHING" => (DeviceStatuses.Trong, "FINISHING"),
            "FAULTED" or "LOI" => (DeviceStatuses.Loi, "FAULTED"),
            "UNAVAILABLE" or "BAO_TRI" => (DeviceStatuses.BaoTri, "UNAVAILABLE"),
            "OFFLINE" or "MAT_KET_NOI" => (DeviceStatuses.MatKetNoi, "OFFLINE"),
            _ => null
        };
    }

    public static string MapToStationStatus(string deviceStatus) =>
        deviceStatus == DeviceStatuses.MatKetNoi ? DeviceStatuses.Loi : deviceStatus;

    public async Task<TrangThaiThietBi> EnsureDeviceTrackedAsync(DeviceDbContext db, long maTruSac)
    {
        var existing = await db.TrangThaiThietBis.FirstOrDefaultAsync(x => x.MaTruSac == maTruSac);
        if (existing is not null) return existing;

        long maTram = 0;
        string tenTru = $"Trụ sạc #{maTruSac}";
        string trangThai = DeviceStatuses.Trong;

        try
        {
            var client = httpFactory.CreateClient("StationService");
            var info = await client.GetFromJsonAsync<StationChargerSummary>($"/stations/chargers/{maTruSac}");
            if (info is not null)
            {
                maTram = info.MaTram;
                if (!string.IsNullOrWhiteSpace(info.TenTru)) tenTru = info.TenTru;
                if (!string.IsNullOrWhiteSpace(info.TrangThai) && DeviceStatuses.All.Contains(info.TrangThai))
                    trangThai = info.TrangThai;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không lấy được thông tin trụ #{Id} từ Station Service, tạo bản ghi theo dõi tạm.", maTruSac);
        }

        var created = new TrangThaiThietBi
        {
            MaTruSac = maTruSac,
            MaTram = maTram,
            TenTru = tenTru,
            TrangThai = trangThai,
            TrangThaiPhanCung = ParseHardwareOrBusinessState(trangThai)?.HardwareStatus ?? "AVAILABLE",
            LanCuoiNhanTin = DateTime.UtcNow,
            NgayCapNhat = DateTime.UtcNow
        };
        db.TrangThaiThietBis.Add(created);
        await db.SaveChangesAsync();
        return created;
    }

    public async Task SyncStatusToStationAsync(long maTruSac, string deviceStatus)
    {
        try
        {
            var client = httpFactory.CreateClient("StationService");
            using var msg = new HttpRequestMessage(HttpMethod.Patch, $"/stations/chargers/{maTruSac}/status")
            {
                Content = JsonContent.Create(new { trangThai = MapToStationStatus(deviceStatus) })
            };
            msg.Headers.Add("X-Internal-Key", _internalKey);
            await client.SendAsync(msg);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không đồng bộ được trạng thái trụ #{Id} sang Station Service (:5103).", maTruSac);
        }
    }

    public async Task<bool> SendAlertToNotificationAsync(long maTruSac, string moTaLoi)
    {
        try
        {
            var client = httpFactory.CreateClient("NotificationService");
            using var msg = new HttpRequestMessage(HttpMethod.Post, "/notifications/alerts")
            {
                Content = JsonContent.Create(new { maTruSac, moTaLoi })
            };
            msg.Headers.Add("X-Internal-Key", _internalKey);
            var resp = await client.SendAsync(msg);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không gửi được cảnh báo trụ #{Id} sang Notification Service (:5111).", maTruSac);
            return false;
        }
    }

    public async Task<List<TrangThaiThietBi>> ScanAndMarkOfflineAsync(DeviceDbContext db, int timeoutSeconds)
    {
        var cutoff = DateTime.UtcNow.AddSeconds(-Math.Max(5, timeoutSeconds));
        var staleDevices = await db.TrangThaiThietBis
            .Where(x => x.TrangThai != DeviceStatuses.MatKetNoi
                        && x.TrangThai != DeviceStatuses.BaoTri
                        && x.LanCuoiNhanTin < cutoff)
            .ToListAsync();

        foreach (var dev in staleDevices)
        {
            var oldStatus = dev.TrangThai;
            var desc = $"CONNECTION_LOST - Mất kết nối tín hiệu từ {dev.TenTru} (quá {timeoutSeconds} giây)";

            dev.TrangThai = DeviceStatuses.MatKetNoi;
            dev.TrangThaiPhanCung = "OFFLINE";
            dev.MaLoiHienTai = "CONNECTION_LOST";
            dev.MoTaLoi = desc;
            dev.CongSuatKw = 0m;
            dev.DongDienA = 0m;
            dev.NgayCapNhat = DateTime.UtcNow;

            var alerted = await SendAlertToNotificationAsync(dev.MaTruSac, desc);
            await SyncStatusToStationAsync(dev.MaTruSac, dev.TrangThai);

            db.NhatKyTrangThais.Add(new NhatKyTrangThai
            {
                MaTruSac = dev.MaTruSac,
                TrangThaiCu = oldStatus,
                TrangThaiMoi = dev.TrangThai,
                NguonCapNhat = "WATCHDOG",
                MaLoi = "CONNECTION_LOST",
                GhiChu = desc,
                DaPhatCanhBao = alerted,
                ThoiGian = DateTime.UtcNow
            });
        }

        if (staleDevices.Count > 0)
            await db.SaveChangesAsync();

        return staleDevices;
    }
}

public class OfflineWatchdogHostedService(
    IServiceScopeFactory scopeFactory,
    IConfiguration config,
    ILogger<OfflineWatchdogHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue("Monitoring:EnableBackgroundWatchdog", false))
            return;

        var timeoutSec = config.GetValue("Monitoring:OfflineTimeoutSeconds", 180);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<DeviceDbContext>();
                var sync = scope.ServiceProvider.GetRequiredService<DeviceSyncService>();
                var marked = await sync.ScanAndMarkOfflineAsync(db, timeoutSec);
                if (marked.Count > 0)
                    logger.LogWarning("Watchdog đã đánh dấu {Count} trụ mất kết nối.", marked.Count);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lỗi trong tiến trình nền kiểm tra mất kết nối thiết bị.");
            }
        }
    }
}
