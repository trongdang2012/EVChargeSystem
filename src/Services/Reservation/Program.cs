using EVCharge.Reservation;
using EVCharge.Reservation.Data;
using EVCharge.Reservation.Services;
using EVCharge.Shared;
using EVCharge.Shared.Security;
using Microsoft.EntityFrameworkCore;

// Dịch vụ: Đặt chỗ sạc  |  Cổng: 5105  |  Người phụ trách: Khải
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

builder.Services.AddDbContext<ReservationDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Reservation") ?? "Data Source=evcharge_reservation.db"));

void AddServiceClient(string name, string configKey, string fallbackUrl)
{
    builder.Services.AddHttpClient(name, c =>
    {
        c.BaseAddress = new Uri(builder.Configuration[configKey] ?? fallbackUrl);
        c.Timeout = TimeSpan.FromSeconds(4);
    });
}

AddServiceClient("UserService", "Services:UserUrl", "http://localhost:5102");
AddServiceClient("StationService", "Services:StationUrl", "http://localhost:5103");
AddServiceClient("DeviceService", "Services:DeviceUrl", "http://localhost:5104");
AddServiceClient("ReportService", "Services:ReportUrl", "http://localhost:5110");
AddServiceClient("NotificationService", "Services:NotificationUrl", "http://localhost:5111");

builder.Services.AddScoped<ReservationIntegrationService>();
builder.Services.AddHostedService<ReservationExpiryWorker>();

var app = builder.Build();
var internalApiKey = app.Configuration["InternalAuth:ApiKey"] ?? "EVCHARGE_INTERNAL_DEV_KEY";
var defaultDurationMinutes = app.Configuration.GetValue<int?>("Reservation:DefaultDurationMinutes") ?? 60;
var gracePeriodMinutes = app.Configuration.GetValue<int?>("Reservation:GracePeriodMinutes") ?? 15;

bool IsInternal(HttpContext ctx) =>
    ctx.Request.Headers.TryGetValue("X-Internal-Key", out var k) && k == internalApiKey;

bool IsStaffOrAdmin(HttpContext ctx) =>
    ctx.User.Identity?.IsAuthenticated == true &&
    (ctx.User.IsInRole(Roles.QuanTri) || ctx.User.IsInRole(Roles.NhanVien));

bool CanAccessAccount(HttpContext ctx, long maTaiKhoan) =>
    IsInternal(ctx) ||
    IsStaffOrAdmin(ctx) ||
    (ctx.User.Identity?.IsAuthenticated == true && ctx.User.GetAccountId() == maTaiKhoan);

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ReservationDbContext>();
    db.Database.EnsureCreated();
}

app.UseEvChargeDefaults();

var reservations = app.MapGroup("/reservations");

reservations.MapGet("/ping", () => Results.Ok(new { service = "EVCharge.Reservation", owner = "Khải" })).AllowAnonymous();
reservations.MapGet("/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
        Results.Ok(new { service = "EVCharge.Reservation", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
    .RequireAuthorization();

// 1. Tạo phiếu đặt chỗ trước: POST /reservations
reservations.MapPost("/", async (
    HttpContext ctx,
    CreateReservationRequest req,
    ReservationDbContext db,
    ReservationIntegrationService integration) =>
{
    var callerId = ctx.User.GetAccountId();
    var targetAccountId = (IsStaffOrAdmin(ctx) && req.MaTaiKhoan is > 0)
        ? req.MaTaiKhoan.Value
        : (callerId ?? 0);

    if (targetAccountId <= 0)
        return Results.Problem(statusCode: 401, title: "Không xác định được tài khoản người đặt chỗ");
    if (req.MaTram <= 0 || req.MaTruSac <= 0)
        return Results.Problem(statusCode: 400, title: "maTram và maTruSac phải lớn hơn 0");

    // Tự động xử lý các phiếu đã quá hạn trước khi kiểm tra trùng giờ
    await integration.ExpireOverdueAsync(db);

    var now = DateTime.UtcNow;
    var startUtc = req.ThoiGianBatDau.HasValue
        ? ReservationIntegrationService.EnsureUtc(req.ThoiGianBatDau.Value)
        : now;

    if (startUtc < now.AddMinutes(-5))
        return Results.Problem(statusCode: 400, title: "Thời gian bắt đầu đặt chỗ không được nằm trong quá khứ");

    var durationMins = req.ThoiLuongPhut is > 0 ? req.ThoiLuongPhut.Value : defaultDurationMinutes;
    if (durationMins is < 15 or > 720)
        return Results.Problem(statusCode: 400, title: "Thời lượng đặt chỗ phải từ 15 đến 720 phút");

    var endUtc = req.ThoiGianKetThucDuKien.HasValue
        ? ReservationIntegrationService.EnsureUtc(req.ThoiGianKetThucDuKien.Value)
        : startUtc.AddMinutes(durationMins);

    if (endUtc <= startUtc.AddMinutes(10))
        return Results.Problem(statusCode: 400, title: "Thời gian kết thúc dự kiến phải lớn hơn thời gian bắt đầu ít nhất 10 phút");
    if ((endUtc - startUtc).TotalHours > 12)
        return Results.Problem(statusCode: 400, title: "Không thể đặt giữ chỗ vượt quá 12 giờ liên tục");

    // Kiểm tra phương tiện thuộc tài khoản (nếu User Service đang chạy)
    if (req.MaPhuongTien is > 0)
    {
        var ownsVehicle = await integration.VerifyVehicleOwnerAsync(targetAccountId, req.MaPhuongTien.Value);
        if (ownsVehicle == false)
            return Results.Problem(statusCode: 403, title: "Phương tiện không thuộc tài khoản đang đặt chỗ");
    }

    // Kiểm tra trạng thái trụ từ Device Service (nếu đang chạy)
    var (chargerOk, chargerErr, chargerInfo) = await integration.CheckChargerAsync(req.MaTruSac);
    if (!chargerOk)
        return Results.Problem(statusCode: 409, title: chargerErr);

    if (chargerInfo?.MaTram is > 0 && chargerInfo.MaTram.Value != req.MaTram)
        return Results.Problem(statusCode: 400, title: $"Trụ sạc #{req.MaTruSac} không thuộc trạm #{req.MaTram}");

    // Kiểm tra trùng khung giờ trên cùng trụ sạc
    var chargerConflict = await db.DatChos.AsNoTracking()
        .Where(x => x.MaTruSac == req.MaTruSac && x.TrangThai == ReservationStatuses.DaXacNhan)
        .AnyAsync(x => x.ThoiGianBatDau < endUtc && x.ThoiGianKetThucDuKien > startUtc);

    if (chargerConflict)
        return Results.Problem(statusCode: 409, title: $"Trụ sạc #{req.MaTruSac} đã có người đặt trùng trong khung giờ này");

    // Kiểm tra tài khoản đã có lịch đặt trùng giờ ở trụ khác chưa
    var userConflict = await db.DatChos.AsNoTracking()
        .Where(x => x.MaTaiKhoan == targetAccountId && x.TrangThai == ReservationStatuses.DaXacNhan)
        .AnyAsync(x => x.ThoiGianBatDau < endUtc && x.ThoiGianKetThucDuKien > startUtc);

    if (userConflict)
        return Results.Problem(statusCode: 409, title: "Bạn đã có một phiếu đặt chỗ khác trùng khung giờ này");

    var stationInfo = await integration.TryGetStationAsync(req.MaTram);
    var resolvedStationName = !string.IsNullOrWhiteSpace(req.TenTram)
        ? req.TenTram.Trim()
        : (stationInfo?.TenTram ?? $"Trạm #{req.MaTram}");
    var resolvedArea = !string.IsNullOrWhiteSpace(req.KhuVuc)
        ? req.KhuVuc.Trim()
        : stationInfo?.KhuVuc;
    var resolvedChargerName = !string.IsNullOrWhiteSpace(req.TenTru)
        ? req.TenTru.Trim()
        : (chargerInfo?.TenTru ?? $"Trụ #{req.MaTruSac}");
    var resolvedConnector = !string.IsNullOrWhiteSpace(req.LoaiDauSac)
        ? req.LoaiDauSac.Trim()
        : chargerInfo?.LoaiDauSac;

    var entity = new DatCho
    {
        MaCode = $"DC-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
        MaTaiKhoan = targetAccountId,
        MaPhuongTien = req.MaPhuongTien,
        MaTram = req.MaTram,
        TenTram = resolvedStationName,
        KhuVuc = resolvedArea,
        MaTruSac = req.MaTruSac,
        TenTru = resolvedChargerName,
        LoaiDauSac = resolvedConnector,
        ThoiGianBatDau = startUtc,
        ThoiGianKetThucDuKien = endUtc,
        HanCheckIn = startUtc.AddMinutes(gracePeriodMinutes),
        TrangThai = ReservationStatuses.DaXacNhan,
        GhiChu = req.GhiChu?.Trim(),
        ThoiGianTao = now,
        ThoiGianCapNhat = now
    };
    db.DatChos.Add(entity);
    await db.SaveChangesAsync();

    entity.MaCode = $"DC-{now:yyyyMMdd}-{entity.MaDatCho:D4}";
    await db.SaveChangesAsync();

    // Giữ chỗ trụ nếu sắp tới giờ hẹn (trong vòng 15 phút)
    if (startUtc <= now.AddMinutes(15))
        await integration.TryUpdateDeviceStatusAsync(entity.MaTruSac, "RESERVED", $"Giữ chỗ theo phiếu {entity.MaCode}");

    await integration.TryPushNotificationAsync(
        "XAC_NHAN_DAT_CHO",
        entity.MaTaiKhoan,
        entity.MaDatCho,
        new Dictionary<string, string>
        {
            ["maDatCho"] = entity.MaCode,
            ["tenTram"] = resolvedStationName
        });
    await integration.TryRecordReportAsync(entity);

    return Results.Created($"/reservations/{entity.MaDatCho}", ReservationIntegrationService.ToDto(entity));
}).RequireAuthorization();

// 2. Danh sách phiếu đặt chỗ: GET /reservations
reservations.MapGet("/", async (
    HttpContext ctx,
    long? maTaiKhoan,
    long? maTram,
    long? maTruSac,
    string? trangThai,
    DateOnly? tuNgay,
    DateOnly? denNgay,
    int? page,
    int? pageSize,
    ReservationDbContext db,
    ReservationIntegrationService integration) =>
{
    var callerId = ctx.User.GetAccountId();
    var isStaffOrAdmin = IsStaffOrAdmin(ctx);

    long? filterAccount = maTaiKhoan;
    if (!isStaffOrAdmin)
    {
        if (callerId is null) return Results.Unauthorized();
        if (filterAccount.HasValue && filterAccount.Value != callerId.Value)
            return Results.Problem(statusCode: 403, title: "Khách hàng chỉ được xem danh sách đặt chỗ của chính mình");
        filterAccount = callerId.Value;
    }

    await integration.ExpireOverdueAsync(db);

    var p = page is > 0 ? page.Value : 1;
    var ps = pageSize is > 0 and <= 100 ? pageSize.Value : 20;

    var q = db.DatChos.AsNoTracking().AsQueryable();
    if (filterAccount.HasValue) q = q.Where(x => x.MaTaiKhoan == filterAccount.Value);
    if (maTram.HasValue) q = q.Where(x => x.MaTram == maTram.Value);
    if (maTruSac.HasValue) q = q.Where(x => x.MaTruSac == maTruSac.Value);
    if (!string.IsNullOrWhiteSpace(trangThai))
    {
        var st = trangThai.Trim().ToUpperInvariant();
        q = q.Where(x => x.TrangThai == st);
    }
    if (tuNgay.HasValue)
    {
        var fromUtc = tuNgay.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        q = q.Where(x => x.ThoiGianBatDau >= fromUtc);
    }
    if (denNgay.HasValue)
    {
        var toUtc = denNgay.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        q = q.Where(x => x.ThoiGianBatDau < toUtc);
    }

    var total = await q.CountAsync();
    var items = await q
        .OrderByDescending(x => x.ThoiGianBatDau)
        .Skip((p - 1) * ps)
        .Take(ps)
        .ToListAsync();

    return Results.Ok(new
    {
        items = items.Select(ReservationIntegrationService.ToDto),
        page = p,
        pageSize = ps,
        total
    });
}).RequireAuthorization();

// 3. Chi tiết đặt chỗ: GET /reservations/{maDatCho} (Chủ phiếu, Nhân viên/Quản trị hoặc Nội bộ)
reservations.MapGet("/{maDatCho:long}", async (
    HttpContext ctx,
    long maDatCho,
    ReservationDbContext db,
    ReservationIntegrationService integration) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    await integration.ExpireOverdueAsync(db);

    var item = await db.DatChos.AsNoTracking().FirstOrDefaultAsync(x => x.MaDatCho == maDatCho);
    if (item is null)
        return Results.Problem(statusCode: 404, title: $"Không tìm thấy phiếu đặt chỗ #{maDatCho}");

    if (!CanAccessAccount(ctx, item.MaTaiKhoan))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền xem phiếu đặt chỗ này");

    return Results.Ok(ReservationIntegrationService.ToDto(item));
}).AllowAnonymous();

// 4. Lịch đặt chỗ còn hiệu lực của một trụ sạc: GET /reservations/chargers/{maTruSac}/active
reservations.MapGet("/chargers/{maTruSac:long}/active", async (
    HttpContext ctx,
    long maTruSac,
    ReservationDbContext db,
    ReservationIntegrationService integration) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    await integration.ExpireOverdueAsync(db);

    var now = DateTime.UtcNow;
    var items = await db.DatChos.AsNoTracking()
        .Where(x => x.MaTruSac == maTruSac && x.TrangThai == ReservationStatuses.DaXacNhan && x.ThoiGianKetThucDuKien >= now)
        .OrderBy(x => x.ThoiGianBatDau)
        .ToListAsync();

    return Results.Ok(items.Select(ReservationIntegrationService.ToDto));
}).AllowAnonymous();

// 5. Hủy đặt chỗ: POST|PATCH /reservations/{maDatCho}/cancel
async Task<IResult> HandleCancelAsync(
    HttpContext ctx,
    long maDatCho,
    CancelReservationRequest? req,
    ReservationDbContext db,
    ReservationIntegrationService integration)
{
    await integration.ExpireOverdueAsync(db);

    var item = await db.DatChos.FirstOrDefaultAsync(x => x.MaDatCho == maDatCho);
    if (item is null)
        return Results.Problem(statusCode: 404, title: $"Không tìm thấy phiếu đặt chỗ #{maDatCho}");

    if (!CanAccessAccount(ctx, item.MaTaiKhoan))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền hủy phiếu đặt chỗ này");

    if (item.TrangThai != ReservationStatuses.DaXacNhan)
        return Results.Problem(statusCode: 409, title: $"Không thể hủy phiếu đang ở trạng thái {item.TrangThai}");

    item.TrangThai = ReservationStatuses.DaHuy;
    item.LyDoHuy = string.IsNullOrWhiteSpace(req?.LyDo) ? "Chủ xe hủy đặt chỗ" : req.LyDo.Trim();
    item.ThoiGianCapNhat = DateTime.UtcNow;
    await db.SaveChangesAsync();

    await integration.TryUpdateDeviceStatusAsync(item.MaTruSac, "AVAILABLE", $"Hủy đặt chỗ {item.MaCode}");

    return Results.Ok(ReservationIntegrationService.ToDto(item));
}

reservations.MapPost("/{maDatCho:long}/cancel", HandleCancelAsync).RequireAuthorization();
reservations.MapPatch("/{maDatCho:long}/cancel", HandleCancelAsync).RequireAuthorization();

// 6. Check-in / chuyển sang đang sử dụng khi bắt đầu phiên sạc: POST /reservations/{maDatCho}/check-in
reservations.MapPost("/{maDatCho:long}/check-in", async (
    HttpContext ctx,
    long maDatCho,
    CheckInReservationRequest? req,
    ReservationDbContext db,
    ReservationIntegrationService integration) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    await integration.ExpireOverdueAsync(db);

    var item = await db.DatChos.FirstOrDefaultAsync(x => x.MaDatCho == maDatCho);
    if (item is null)
        return Results.Problem(statusCode: 404, title: $"Không tìm thấy phiếu đặt chỗ #{maDatCho}");

    if (!CanAccessAccount(ctx, item.MaTaiKhoan))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền check-in phiếu đặt chỗ này");

    if (item.TrangThai == ReservationStatuses.QuaHan)
        return Results.Problem(statusCode: 409, title: "Phiếu đặt chỗ đã quá hạn giữ chỗ");
    if (item.TrangThai != ReservationStatuses.DaXacNhan)
        return Results.Problem(statusCode: 409, title: $"Phiếu đặt chỗ đang ở trạng thái {item.TrangThai}, không thể check-in");

    var now = DateTime.UtcNow;
    if (now < ReservationIntegrationService.EnsureUtc(item.ThoiGianBatDau).AddMinutes(-30))
        return Results.Problem(statusCode: 409, title: "Chưa tới khung giờ cho phép nhận trụ (chỉ mở trước 30 phút)");

    item.TrangThai = ReservationStatuses.DaSuDung;
    if (req?.MaPhienSac is > 0)
        item.MaPhienSac = req.MaPhienSac.Value;
    item.ThoiGianCapNhat = now;
    await db.SaveChangesAsync();

    return Results.Ok(ReservationIntegrationService.ToDto(item));
}).AllowAnonymous();

// 7. Kích hoạt quét quá hạn thủ công (Nội bộ / Nhân viên / Quản trị — tiện cho demo & kiểm thử)
reservations.MapPost("/expire-overdue", async (
    HttpContext ctx,
    ReservationDbContext db,
    ReservationIntegrationService integration) =>
{
    if (!IsInternal(ctx) && !IsStaffOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ nhân viên, quản trị viên hoặc nội bộ được phép chạy tác vụ quét quá hạn");

    var expiredCount = await integration.ExpireOverdueAsync(db);
    return Results.Ok(new { daHuyQuaHan = expiredCount, thoiDiemUtc = DateTime.UtcNow });
}).AllowAnonymous();

app.Run();
