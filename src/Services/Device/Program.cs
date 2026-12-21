using EVCharge.Device;
using EVCharge.Device.Data;
using EVCharge.Device.Services;
using EVCharge.Shared;
using EVCharge.Shared.Security;
using Microsoft.EntityFrameworkCore;

// Dịch vụ: Giám sát Thiết bị sạc  |  Cổng: 5104  |  Người phụ trách: Chí
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

builder.Services.AddDbContext<DeviceDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Device") ?? "Data Source=evcharge_device.db"));

builder.Services.AddHttpClient("StationService", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:StationUrl"] ?? "http://localhost:5103");
    c.Timeout = TimeSpan.FromSeconds(5);
});
builder.Services.AddHttpClient("NotificationService", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:NotificationUrl"] ?? "http://localhost:5111");
    c.Timeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddScoped<DeviceSyncService>();
builder.Services.AddHostedService<OfflineWatchdogHostedService>();

var app = builder.Build();
var internalApiKey = app.Configuration["InternalAuth:ApiKey"] ?? "EVCHARGE_INTERNAL_DEV_KEY";

bool IsInternal(HttpContext ctx) =>
    ctx.Request.Headers.TryGetValue("X-Internal-Key", out var k) && k == internalApiKey;

bool IsAdmin(HttpContext ctx) =>
    ctx.User.Identity?.IsAuthenticated == true && ctx.User.IsInRole(Roles.QuanTri);

bool IsStaffOrAdminOrInternal(HttpContext ctx) =>
    IsInternal(ctx) ||
    (ctx.User.Identity?.IsAuthenticated == true &&
     (ctx.User.IsInRole(Roles.NhanVien) || ctx.User.IsInRole(Roles.QuanTri)));

static object MapDevice(TrangThaiThietBi d) => new
{
    maTruSac = d.MaTruSac,
    maTram = d.MaTram,
    tenTru = d.TenTru,
    trangThai = d.TrangThai,
    trangThaiPhanCung = d.TrangThaiPhanCung,
    maLoi = d.MaLoiHienTai,
    maLoiHienTai = d.MaLoiHienTai,
    moTaLoi = d.MoTaLoi,
    dienApV = d.DienApV,
    dongDienA = d.DongDienA,
    congSuatKw = d.CongSuatKw,
    nhietDoC = d.NhietDoC,
    lanCuoiNhanTin = d.LanCuoiNhanTin,
    ngayCapNhat = d.NgayCapNhat
};

static async Task<object> BuildDeviceDetailAsync(TrangThaiThietBi dev, StationChargerSummary? stationInfo, DeviceDbContext db)
{
    var logs = await db.NhatKyTrangThais.AsNoTracking()
        .Where(x => x.MaTruSac == dev.MaTruSac)
        .OrderByDescending(x => x.ThoiGian)
        .Take(20)
        .Select(x => new
        {
            maNhatKy = x.MaNhatKy,
            trangThaiCu = x.TrangThaiCu,
            trangThaiMoi = x.TrangThaiMoi,
            nguonCapNhat = x.NguonCapNhat,
            maLoi = x.MaLoi,
            ghiChu = x.GhiChu,
            daPhatCanhBao = x.DaPhatCanhBao,
            thoiGian = x.ThoiGian
        })
        .ToListAsync();

    return new
    {
        maTruSac = dev.MaTruSac,
        maTram = dev.MaTram,
        tenTru = dev.TenTru,
        maQr = stationInfo?.MaQr,
        congSuatKw = stationInfo?.CongSuatKw ?? dev.CongSuatKw,
        congSuatToiDaKw = stationInfo?.CongSuatKw,
        trangThai = dev.TrangThai,
        trangThaiPhanCung = dev.TrangThaiPhanCung,
        maLoi = dev.MaLoiHienTai,
        maLoiHienTai = dev.MaLoiHienTai,
        moTaLoi = dev.MoTaLoi,
        dienApV = dev.DienApV,
        dongDienA = dev.DongDienA,
        nhietDoC = dev.NhietDoC,
        lanCuoiNhanTin = dev.LanCuoiNhanTin,
        ngayCapNhat = dev.NgayCapNhat,
        thietBi = MapDevice(dev),
        nhatKyGanDay = logs
    };
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<DeviceDbContext>();
    db.Database.EnsureCreated();

    if (!db.LoaiDauSacs.Any())
    {
        db.LoaiDauSacs.AddRange(
            new LoaiDauSac { MaLoaiDauSac = 1, TenLoai = "CCS2", MoTa = "Sạc nhanh DC chuẩn châu Âu / Phổ biến" },
            new LoaiDauSac { MaLoaiDauSac = 2, TenLoai = "CHAdeMO", MoTa = "Sạc nhanh DC chuẩn Nhật Bản" },
            new LoaiDauSac { MaLoaiDauSac = 3, TenLoai = "Type 2", MoTa = "Sạc AC phổ thông" },
            new LoaiDauSac { MaLoaiDauSac = 4, TenLoai = "GB/T", MoTa = "Chuẩn sạc Trung Quốc" });
        db.SaveChanges();
    }

    if (app.Environment.IsDevelopment() && !db.TrangThaiThietBis.Any())
    {
        var now = DateTime.UtcNow;
        db.TrangThaiThietBis.AddRange(
            new TrangThaiThietBi
            {
                MaTruSac = 3,
                MaTram = 12,
                TenTru = "Trụ DC 60kW #A1",
                TrangThai = DeviceStatuses.Trong,
                TrangThaiPhanCung = "AVAILABLE",
                DienApV = 400m,
                DongDienA = 0m,
                CongSuatKw = 0m,
                NhietDoC = 29.5m,
                LanCuoiNhanTin = now,
                NgayCapNhat = now
            },
            new TrangThaiThietBi
            {
                MaTruSac = 4,
                MaTram = 12,
                TenTru = "Trụ AC 22kW #A2",
                TrangThai = DeviceStatuses.Trong,
                TrangThaiPhanCung = "AVAILABLE",
                DienApV = 230m,
                DongDienA = 0m,
                CongSuatKw = 0m,
                NhietDoC = 28.0m,
                LanCuoiNhanTin = now,
                NgayCapNhat = now
            },
            new TrangThaiThietBi
            {
                MaTruSac = 7,
                MaTram = 15,
                TenTru = "Trụ Siêu nhanh 120kW #B1",
                TrangThai = DeviceStatuses.Trong,
                TrangThaiPhanCung = "AVAILABLE",
                DienApV = 405m,
                DongDienA = 0m,
                CongSuatKw = 0m,
                NhietDoC = 30.0m,
                LanCuoiNhanTin = now,
                NgayCapNhat = now
            },
            new TrangThaiThietBi
            {
                MaTruSac = 8,
                MaTram = 16,
                TenTru = "Trụ DC 50kW #DN1",
                TrangThai = DeviceStatuses.Trong,
                TrangThaiPhanCung = "AVAILABLE",
                DienApV = 395m,
                DongDienA = 0m,
                CongSuatKw = 0m,
                NhietDoC = 29.0m,
                LanCuoiNhanTin = now,
                NgayCapNhat = now
            },
            new TrangThaiThietBi
            {
                MaTruSac = 9,
                MaTram = 16,
                TenTru = "Trụ AC 11kW #DN2",
                TrangThai = DeviceStatuses.BaoTri,
                TrangThaiPhanCung = "UNAVAILABLE",
                DienApV = 0m,
                DongDienA = 0m,
                CongSuatKw = 0m,
                NhietDoC = 27.5m,
                LanCuoiNhanTin = now,
                NgayCapNhat = now
            });
        db.SaveChanges();
    }
}

app.UseEvChargeDefaults();

var devices = app.MapGroup("/devices");

// Điểm cuối kiểm tra Gateway + JWT
devices.MapGet("/ping", () => Results.Ok(new { service = "EVCharge.Device", owner = "Chí" })).AllowAnonymous();
devices.MapGet("/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
        Results.Ok(new { service = "EVCharge.Device", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
    .RequireAuthorization();

// 1. Danh mục loại đầu sạc (Công khai — EvChargeApiClient gọi trực tiếp)
devices.MapGet("/connector-types", async (DeviceDbContext db) =>
{
    var list = await db.LoaiDauSacs.AsNoTracking()
        .OrderBy(x => x.MaLoaiDauSac)
        .Select(x => new
        {
            maLoaiDauSac = x.MaLoaiDauSac,
            tenLoai = x.TenLoai,
            moTa = x.MoTa
        })
        .ToListAsync();
    return Results.Ok(list);
}).AllowAnonymous();

// 2. Thêm / Cập nhật loại đầu sạc (QUAN_TRI)
devices.MapPost("/connector-types", async (HttpContext ctx, UpsertConnectorTypeRequest req, DeviceDbContext db) =>
{
    if (!IsAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên mới được thêm loại đầu sạc");
    if (string.IsNullOrWhiteSpace(req.TenLoai))
        return Results.Problem(statusCode: 400, title: "Tên loại đầu sạc không được để trống");

    var name = req.TenLoai.Trim();
    if (await db.LoaiDauSacs.AnyAsync(x => x.TenLoai == name))
        return Results.Problem(statusCode: 409, title: "Loại đầu sạc đã tồn tại");

    var entity = new LoaiDauSac { TenLoai = name, MoTa = req.MoTa?.Trim() };
    db.LoaiDauSacs.Add(entity);
    await db.SaveChangesAsync();

    return Results.Created($"/devices/connector-types/{entity.MaLoaiDauSac}", new
    {
        maLoaiDauSac = entity.MaLoaiDauSac,
        tenLoai = entity.TenLoai,
        moTa = entity.MoTa
    });
}).RequireAuthorization();

devices.MapPut("/connector-types/{maLoaiDauSac:int}", async (HttpContext ctx, int maLoaiDauSac, UpsertConnectorTypeRequest req, DeviceDbContext db) =>
{
    if (!IsAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên mới được cập nhật loại đầu sạc");
    if (string.IsNullOrWhiteSpace(req.TenLoai))
        return Results.Problem(statusCode: 400, title: "Tên loại đầu sạc không được để trống");

    var entity = await db.LoaiDauSacs.FirstOrDefaultAsync(x => x.MaLoaiDauSac == maLoaiDauSac);
    if (entity is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy loại đầu sạc");

    var name = req.TenLoai.Trim();
    if (await db.LoaiDauSacs.AnyAsync(x => x.TenLoai == name && x.MaLoaiDauSac != maLoaiDauSac))
        return Results.Problem(statusCode: 409, title: "Tên loại đầu sạc đã tồn tại");

    entity.TenLoai = name;
    entity.MoTa = req.MoTa?.Trim();
    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        maLoaiDauSac = entity.MaLoaiDauSac,
        tenLoai = entity.TenLoai,
        moTa = entity.MoTa
    });
}).RequireAuthorization();

// 3. Danh sách giám sát trạng thái thời gian thực của các trụ (Công khai)
devices.MapGet("/", async (
    DeviceDbContext db,
    long? maTram,
    string? trangThai,
    bool? chiDangLoi) =>
{
    var all = await db.TrangThaiThietBis.AsNoTracking().OrderBy(x => x.MaTruSac).ToListAsync();
    var filtered = all.AsEnumerable();

    if (maTram.HasValue)
        filtered = filtered.Where(x => x.MaTram == maTram.Value);
    if (!string.IsNullOrWhiteSpace(trangThai))
    {
        var st = trangThai.Trim().ToUpperInvariant();
        filtered = filtered.Where(x => x.TrangThai == st);
    }
    if (chiDangLoi == true)
        filtered = filtered.Where(x => x.TrangThai is DeviceStatuses.Loi or DeviceStatuses.MatKetNoi);

    var list = filtered.ToList();
    return Results.Ok(new
    {
        items = list.Select(MapDevice).ToList(),
        thongKe = new
        {
            tongSoTru = all.Count,
            dangTrong = all.Count(x => x.TrangThai == DeviceStatuses.Trong),
            daDat = all.Count(x => x.TrangThai == DeviceStatuses.DaDat),
            dangSac = all.Count(x => x.TrangThai == DeviceStatuses.DangSac),
            dangLoi = all.Count(x => x.TrangThai == DeviceStatuses.Loi),
            baoTri = all.Count(x => x.TrangThai == DeviceStatuses.BaoTri),
            matKetNoi = all.Count(x => x.TrangThai == DeviceStatuses.MatKetNoi)
        }
    });
}).AllowAnonymous();

// 4. Trạng thái chi tiết & nhật ký gần đây của 1 trụ (Công khai — tương thích Reservation & Session)
devices.MapGet("/{maTruSac:long}", async (long maTruSac, DeviceDbContext db, DeviceSyncService sync) =>
{
    var dev = await db.TrangThaiThietBis.AsNoTracking().FirstOrDefaultAsync(x => x.MaTruSac == maTruSac);
    if (dev is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy thiết bị trụ sạc trong hệ thống giám sát");

    var stationInfo = await sync.TryGetStationChargerByIdAsync(maTruSac);
    return Results.Ok(await BuildDeviceDetailAsync(dev, stationInfo, db));
}).AllowAnonymous();

// 4b. Tra cứu trạng thái thiết bị theo mã QR (Công khai — hỗ trợ Session khi quét QR)
devices.MapGet("/by-qr/{maQr}", async (string maQr, DeviceDbContext db, DeviceSyncService sync) =>
{
    var stationInfo = await sync.TryGetStationChargerByQrAsync(maQr);
    if (stationInfo is null)
        return Results.Problem(statusCode: 404, title: $"Không tìm thấy trụ sạc với mã QR '{maQr.Trim().ToUpperInvariant()}'");

    var dev = await sync.EnsureDeviceTrackedAsync(db, stationInfo.MaTruSac);
    return Results.Ok(await BuildDeviceDetailAsync(dev, stationInfo, db));
}).AllowAnonymous();

// 5. Lịch sử sự cố / nhật ký trạng thái của 1 trụ (NHAN_VIEN / QUAN_TRI / Nội bộ)
devices.MapGet("/{maTruSac:long}/logs", async (HttpContext ctx, long maTruSac, DeviceDbContext db) =>
{
    if (!IsStaffOrAdminOrInternal(ctx))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền xem nhật ký thiết bị");

    var logs = await db.NhatKyTrangThais.AsNoTracking()
        .Where(x => x.MaTruSac == maTruSac)
        .OrderByDescending(x => x.ThoiGian)
        .Take(50)
        .Select(x => new
        {
            maNhatKy = x.MaNhatKy,
            maTruSac = x.MaTruSac,
            trangThaiCu = x.TrangThaiCu,
            trangThaiMoi = x.TrangThaiMoi,
            nguonCapNhat = x.NguonCapNhat,
            maLoi = x.MaLoi,
            ghiChu = x.GhiChu,
            daPhatCanhBao = x.DaPhatCanhBao,
            thoiGian = x.ThoiGian
        })
        .ToListAsync();

    return Results.Ok(logs);
}).AllowAnonymous();

// 6. Đăng ký thiết bị trụ mới vào hệ thống giám sát (QUAN_TRI / Nội bộ)
devices.MapPost("/", async (HttpContext ctx, RegisterDeviceRequest req, DeviceDbContext db) =>
{
    if (!IsInternal(ctx) && !IsAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền đăng ký thiết bị giám sát");

    if (req.MaTruSac <= 0 || string.IsNullOrWhiteSpace(req.TenTru))
        return Results.Problem(statusCode: 400, title: "Mã trụ sạc và tên trụ không hợp lệ");

    var parsed = DeviceSyncService.ParseHardwareOrBusinessState(req.TrangThai ?? DeviceStatuses.Trong);
    if (parsed is null)
        return Results.Problem(statusCode: 400, title: "Trạng thái thiết bị không hợp lệ");

    var dev = await db.TrangThaiThietBis.FirstOrDefaultAsync(x => x.MaTruSac == req.MaTruSac);
    if (dev is null)
    {
        dev = new TrangThaiThietBi
        {
            MaTruSac = req.MaTruSac,
            MaTram = req.MaTram,
            TenTru = req.TenTru.Trim(),
            TrangThai = parsed.Value.BusinessStatus,
            TrangThaiPhanCung = parsed.Value.HardwareStatus,
            LanCuoiNhanTin = DateTime.UtcNow,
            NgayCapNhat = DateTime.UtcNow
        };
        db.TrangThaiThietBis.Add(dev);
    }
    else
    {
        dev.MaTram = req.MaTram;
        dev.TenTru = req.TenTru.Trim();
        dev.TrangThai = parsed.Value.BusinessStatus;
        dev.TrangThaiPhanCung = parsed.Value.HardwareStatus;
        dev.NgayCapNhat = DateTime.UtcNow;
    }

    await db.SaveChangesAsync();
    return Results.Ok(MapDevice(dev));
}).AllowAnonymous();

// 7. Cập nhật trạng thái vận hành trụ (NHAN_VIEN / QUAN_TRI / Nội bộ — trang Alerts gọi nút "Bảo trì trụ")
devices.MapPatch("/{maTruSac:long}/status", async (
    HttpContext ctx,
    long maTruSac,
    UpdateDeviceStatusRequest req,
    DeviceDbContext db,
    DeviceSyncService sync) =>
{
    if (!IsStaffOrAdminOrInternal(ctx))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền cập nhật trạng thái thiết bị");

    var parsed = DeviceSyncService.ParseHardwareOrBusinessState(req.TrangThai);
    if (parsed is null)
        return Results.Problem(statusCode: 400, title: "Trạng thái không hợp lệ (TRONG, DA_DAT, DANG_SAC, LOI, BAO_TRI, MAT_KET_NOI)");

    var dev = await sync.EnsureDeviceTrackedAsync(db, maTruSac);
    var oldStatus = dev.TrangThai;
    var newStatus = parsed.Value.BusinessStatus;

    dev.TrangThai = newStatus;
    dev.TrangThaiPhanCung = parsed.Value.HardwareStatus;
    dev.NgayCapNhat = DateTime.UtcNow;

    if (newStatus is DeviceStatuses.Loi or DeviceStatuses.MatKetNoi)
    {
        dev.MaLoiHienTai = string.IsNullOrWhiteSpace(req.MaLoi) ? "MANUAL_FAULT" : req.MaLoi.Trim().ToUpperInvariant();
        dev.MoTaLoi = string.IsNullOrWhiteSpace(req.LyDo) ? $"Trụ #{maTruSac} chuyển trạng thái {newStatus}" : req.LyDo.Trim();
        dev.CongSuatKw = 0m;
        dev.DongDienA = 0m;
    }
    else
    {
        dev.MaLoiHienTai = null;
        dev.MoTaLoi = null;
        if (newStatus != DeviceStatuses.DangSac)
        {
            dev.CongSuatKw = 0m;
            dev.DongDienA = 0m;
        }
    }

    var alerted = false;
    if (newStatus is DeviceStatuses.Loi or DeviceStatuses.MatKetNoi && oldStatus != newStatus)
    {
        alerted = await sync.SendAlertToNotificationAsync(maTruSac, $"{dev.MaLoiHienTai} - {dev.MoTaLoi}");
    }

    await sync.SyncStatusToStationAsync(maTruSac, newStatus);

    db.NhatKyTrangThais.Add(new NhatKyTrangThai
    {
        MaTruSac = maTruSac,
        TrangThaiCu = oldStatus,
        TrangThaiMoi = newStatus,
        NguonCapNhat = string.IsNullOrWhiteSpace(req.NguonCapNhat) ? "NHAN_VIEN" : req.NguonCapNhat.Trim().ToUpperInvariant(),
        MaLoi = dev.MaLoiHienTai,
        GhiChu = req.LyDo?.Trim(),
        DaPhatCanhBao = alerted,
        ThoiGian = DateTime.UtcNow
    });

    await db.SaveChangesAsync();
    return Results.NoContent();
}).AllowAnonymous();

// 8. Nhận tín hiệu IoT / OCPP từ trụ sạc gửi lên & tự phát cảnh báo sự cố (Simulator / Trụ IoT)
devices.MapPost("/{maTruSac:long}/iot-status", async (
    HttpContext ctx,
    long maTruSac,
    IoTStatusRequest req,
    DeviceDbContext db,
    DeviceSyncService sync) =>
{
    if (!IsStaffOrAdminOrInternal(ctx))
        return Results.Problem(statusCode: 403, title: "Thiếu khóa xác thực thiết bị/nội bộ (X-Internal-Key) hoặc quyền vận hành");

    var parsed = DeviceSyncService.ParseHardwareOrBusinessState(req.MaTrangThaiPhanCung);
    if (parsed is null)
        return Results.Problem(statusCode: 400, title: "Mã trạng thái phần cứng không hợp lệ (AVAILABLE, PREPARING, CHARGING, FINISHING, FAULTED, UNAVAILABLE, OFFLINE)");

    var dev = await sync.EnsureDeviceTrackedAsync(db, maTruSac);
    var oldStatus = dev.TrangThai;
    var oldError = dev.MaLoiHienTai;
    var newStatus = parsed.Value.BusinessStatus;
    var now = DateTime.UtcNow;

    dev.TrangThai = newStatus;
    dev.TrangThaiPhanCung = parsed.Value.HardwareStatus;
    dev.LanCuoiNhanTin = req.ThoiGianNhanTin ?? now;
    dev.NgayCapNhat = now;

    if (req.DienApV.HasValue) dev.DienApV = req.DienApV;
    if (req.DongDienA.HasValue) dev.DongDienA = req.DongDienA;
    if (req.CongSuatKw.HasValue) dev.CongSuatKw = req.CongSuatKw;
    if (req.NhietDoC.HasValue) dev.NhietDoC = req.NhietDoC;

    var alerted = false;
    if (newStatus is DeviceStatuses.Loi or DeviceStatuses.MatKetNoi)
    {
        var errCode = string.IsNullOrWhiteSpace(req.MaLoi)
            ? (newStatus == DeviceStatuses.MatKetNoi ? "CONNECTION_LOST" : "HARDWARE_FAULT")
            : req.MaLoi.Trim().ToUpperInvariant();
        var errDesc = string.IsNullOrWhiteSpace(req.MoTaLoi)
            ? (newStatus == DeviceStatuses.MatKetNoi
                ? $"Mất kết nối tín hiệu từ {dev.TenTru}"
                : $"Sự cố phần cứng trên {dev.TenTru} (Mã lỗi: {errCode})")
            : req.MoTaLoi.Trim();

        dev.MaLoiHienTai = errCode;
        dev.MoTaLoi = errDesc;
        dev.CongSuatKw = 0m;
        dev.DongDienA = 0m;

        // Chỉ phát cảnh báo mới khi vừa chuyển sang lỗi hoặc đổi sang mã lỗi mới (tránh spam lặp)
        if (oldStatus != newStatus || !string.Equals(oldError, errCode, StringComparison.OrdinalIgnoreCase))
        {
            alerted = await sync.SendAlertToNotificationAsync(maTruSac, $"{errCode} - {errDesc}");
        }
    }
    else
    {
        dev.MaLoiHienTai = null;
        dev.MoTaLoi = null;
        if (newStatus != DeviceStatuses.DangSac)
        {
            dev.CongSuatKw = 0m;
            dev.DongDienA = 0m;
        }
    }

    await sync.SyncStatusToStationAsync(maTruSac, newStatus);

    db.NhatKyTrangThais.Add(new NhatKyTrangThai
    {
        MaTruSac = maTruSac,
        TrangThaiCu = oldStatus,
        TrangThaiMoi = newStatus,
        NguonCapNhat = "IOT",
        MaLoi = dev.MaLoiHienTai,
        GhiChu = dev.MoTaLoi ?? $"Tín hiệu OCPP: {dev.TrangThaiPhanCung}",
        DaPhatCanhBao = alerted,
        ThoiGian = now
    });

    await db.SaveChangesAsync();
    return Results.Ok(new
    {
        thietBi = MapDevice(dev),
        daPhatCanhBao = alerted
    });
}).AllowAnonymous();

// 9. Nhận tín hiệu Heartbeat định kỳ từ trụ sạc (tự khôi phục nếu trước đó bị mất kết nối)
devices.MapPost("/{maTruSac:long}/heartbeat", async (
    HttpContext ctx,
    long maTruSac,
    DeviceDbContext db,
    DeviceSyncService sync) =>
{
    if (!IsStaffOrAdminOrInternal(ctx))
        return Results.Problem(statusCode: 403, title: "Thiếu khóa xác thực thiết bị (X-Internal-Key) hoặc quyền vận hành");

    HeartbeatRequest? req = null;
    if (ctx.Request.ContentLength is > 0 && ctx.Request.HasJsonContentType())
    {
        try { req = await ctx.Request.ReadFromJsonAsync<HeartbeatRequest>(); } catch { }
    }

    var dev = await sync.EnsureDeviceTrackedAsync(db, maTruSac);
    var now = DateTime.UtcNow;
    dev.LanCuoiNhanTin = now;
    dev.NgayCapNhat = now;

    if (req is not null)
    {
        if (req.DienApV.HasValue) dev.DienApV = req.DienApV;
        if (req.DongDienA.HasValue) dev.DongDienA = req.DongDienA;
        if (req.CongSuatKw.HasValue) dev.CongSuatKw = req.CongSuatKw;
        if (req.NhietDoC.HasValue) dev.NhietDoC = req.NhietDoC;
    }

    var recovered = false;
    if (dev.TrangThai == DeviceStatuses.MatKetNoi)
    {
        dev.TrangThai = DeviceStatuses.Trong;
        dev.TrangThaiPhanCung = "AVAILABLE";
        dev.MaLoiHienTai = null;
        dev.MoTaLoi = null;
        recovered = true;

        await sync.SyncStatusToStationAsync(maTruSac, dev.TrangThai);
        db.NhatKyTrangThais.Add(new NhatKyTrangThai
        {
            MaTruSac = maTruSac,
            TrangThaiCu = DeviceStatuses.MatKetNoi,
            TrangThaiMoi = DeviceStatuses.Trong,
            NguonCapNhat = "HEARTBEAT",
            GhiChu = "Trụ sạc đã kết nối lại và sẵn sàng hoạt động",
            DaPhatCanhBao = false,
            ThoiGian = now
        });
    }

    await db.SaveChangesAsync();
    return Results.Ok(new
    {
        maTruSac = dev.MaTruSac,
        trangThai = dev.TrangThai,
        lanCuoiNhanTin = dev.LanCuoiNhanTin,
        daKhoiPhucKetNoi = recovered
    });
}).AllowAnonymous();

// 10. Quét các trụ quá hạn heartbeat -> đánh dấu MAT_KET_NOI và phát cảnh báo sang Notification
devices.MapPost("/check-offline", async (
    HttpContext ctx,
    int? timeoutSeconds,
    IConfiguration config,
    DeviceDbContext db,
    DeviceSyncService sync) =>
{
    if (!IsStaffOrAdminOrInternal(ctx))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền thực hiện quét kết nối thiết bị");

    var timeout = timeoutSeconds ?? config.GetValue("Monitoring:OfflineTimeoutSeconds", 180);
    var marked = await sync.ScanAndMarkOfflineAsync(db, timeout);

    return Results.Ok(new
    {
        soTruMatKetNoiMoi = marked.Count,
        nguongGiay = timeout,
        danhSachTru = marked.Select(MapDevice).ToList()
    });
}).AllowAnonymous();

app.Run();
