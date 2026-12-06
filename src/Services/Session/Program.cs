using EVCharge.Session;
using EVCharge.Session.Data;
using EVCharge.Session.Services;
using EVCharge.Shared;
using EVCharge.Shared.Security;
using Microsoft.EntityFrameworkCore;

// Dịch vụ: Quản lý phiên sạc  |  Cổng: 5106  |  Người phụ trách: Khải
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

builder.Services.AddDbContext<SessionDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Session") ?? "Data Source=evcharge_session.db"));

void AddServiceClient(string name, string configKey, string fallbackUrl)
{
    builder.Services.AddHttpClient(name, c =>
    {
        c.BaseAddress = new Uri(builder.Configuration[configKey] ?? fallbackUrl);
        c.Timeout = TimeSpan.FromSeconds(4);
    });
}

AddServiceClient("StationService", "Services:StationUrl", "http://localhost:5103");
AddServiceClient("DeviceService", "Services:DeviceUrl", "http://localhost:5104");
AddServiceClient("ReservationService", "Services:ReservationUrl", "http://localhost:5105");
AddServiceClient("BillingService", "Services:BillingUrl", "http://localhost:5108");
AddServiceClient("ReportService", "Services:ReportUrl", "http://localhost:5110");
AddServiceClient("NotificationService", "Services:NotificationUrl", "http://localhost:5111");

builder.Services.AddScoped<SessionIntegrationService>();

var app = builder.Build();
var internalApiKey = app.Configuration["InternalAuth:ApiKey"] ?? "EVCHARGE_INTERNAL_DEV_KEY";

bool IsInternal(HttpContext ctx) =>
    ctx.Request.Headers.TryGetValue("X-Internal-Key", out var k) && k == internalApiKey;

bool IsStaffOrAdmin(HttpContext ctx) =>
    ctx.User.Identity?.IsAuthenticated == true &&
    (ctx.User.IsInRole(Roles.QuanTri) || ctx.User.IsInRole(Roles.NhanVien));

bool CanAccessAccount(HttpContext ctx, long maTaiKhoan) =>
    IsInternal(ctx) ||
    IsStaffOrAdmin(ctx) ||
    (ctx.User.Identity?.IsAuthenticated == true && ctx.User.GetAccountId() == maTaiKhoan);

async Task<PhienSac> FinalizeSessionInternalAsync(
    PhienSac session,
    decimal? finalEnergyKwh,
    int? finalSoc,
    string reason,
    string? errorCode,
    string? faultDescription,
    bool unplugged,
    SessionDbContext db,
    SessionIntegrationService integration)
{
    var now = DateTime.UtcNow;
    var startUtc = SessionIntegrationService.EnsureUtc(session.ThoiGianBatDau);
    var resolvedEnergy = Math.Round(Math.Max(finalEnergyKwh ?? session.DienNangTichLuy, session.DienNangTichLuy), 3);
    var durationMinutes = Math.Max(1, (int)Math.Round((now - startUtc).TotalMinutes));

    var isFault = !string.IsNullOrWhiteSpace(errorCode) ||
                  string.Equals(reason, "LOI_THIET_BI", StringComparison.OrdinalIgnoreCase);

    session.DienNangTichLuy = resolvedEnergy;
    session.DienNangKwh = resolvedEnergy;
    session.CongSuatTucThoiKw = 0m;
    if (finalSoc.HasValue)
        session.PhanTramPinHienTai = Math.Clamp(finalSoc.Value, 0, 100);
    session.SoPhutSac = durationMinutes;
    session.TrangThai = isFault ? SessionStatuses.BiNgatLoi : SessionStatuses.HoanTat;
    session.LyDoKetThuc = reason;
    session.MaLoi = isFault ? (errorCode?.Trim() ?? "LOI_THIET_BI") : null;
    session.ThoiGianKetThuc = now;

    await db.SaveChangesAsync();

    // Trả trụ về trạng thái trống (AVAILABLE) hoặc FAULTED nếu gặp sự cố
    var nextOcppState = isFault ? "FAULTED" : (unplugged ? "AVAILABLE" : "FINISHING");
    await integration.TryUpdateDeviceStateAsync(session.MaTruSac, nextOcppState, session.MaLoi);

    // Gọi Billing tính phí & xuất hóa đơn tự động (idempotent)
    var billingResult = await integration.TryFinalizeBillingAsync(session);
    if (billingResult is not null)
    {
        session.MaHoaDon = billingResult.MaHoaDon;
        session.TongTienTamTinh = billingResult.TongTien;
        await db.SaveChangesAsync();
    }

    await integration.TryRecordReportAsync(session);
    await integration.TryNotifySessionEndedAsync(session, isFault, faultDescription);

    return session;
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<SessionDbContext>();
    db.Database.EnsureCreated();
}

app.UseEvChargeDefaults();

var sessions = app.MapGroup("/charging-sessions");

sessions.MapGet("/ping", () => Results.Ok(new { service = "EVCharge.Session", owner = "Khải" })).AllowAnonymous();
sessions.MapGet("/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
        Results.Ok(new { service = "EVCharge.Session", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
    .RequireAuthorization();

// 1. Mở phiên sạc mới: POST /charging-sessions (và alias /charging-sessions/start)
async Task<IResult> HandleStartSessionAsync(
    HttpContext ctx,
    StartSessionRequest req,
    SessionDbContext db,
    SessionIntegrationService integration)
{
    var callerId = ctx.User.GetAccountId();
    var targetAccountId = (IsInternal(ctx) || IsStaffOrAdmin(ctx)) && req.MaTaiKhoan is > 0
        ? req.MaTaiKhoan.Value
        : (callerId ?? 0);

    if (targetAccountId <= 0)
        return Results.Problem(statusCode: 401, title: "Không xác định được tài khoản chủ xe");

    // Xác nhận điều kiện vật lý: đã cắm dây & quét mã QR xác nhận trên app
    var plugged = req.DaCamDay ?? true;
    if (!plugged)
        return Results.Problem(statusCode: 400, title: "Chưa cắm súng sạc vào xe! Vui lòng cắm dây trước khi mở phiên sạc.");

    var hasQrInput = !string.IsNullOrWhiteSpace(req.QrCode);
    var qrVerified = req.DaXacThucQr ?? (hasQrInput || req.MaTruSac is > 0);
    if (!qrVerified)
        return Results.Problem(statusCode: 400, title: "Chưa quét mã QR xác thực trụ sạc trên ứng dụng.");

    var preset = SessionIntegrationService.FindPreset(req.MaTruSac, req.QrCode);
    var deviceLookup = await integration.TryLookupDeviceAsync(req.MaTruSac ?? preset?.MaTruSac, req.QrCode);

    if (deviceLookup is { Ok: false })
        return Results.Problem(statusCode: 409, title: deviceLookup.ErrorMessage);

    var resolvedChargerId = req.MaTruSac ?? deviceLookup?.MaTruSac ?? preset?.MaTruSac ?? 0;
    if (resolvedChargerId <= 0)
        return Results.Problem(statusCode: 400, title: "Thiếu mã trụ sạc (maTruSac) hoặc mã QR hợp lệ (ví dụ: EV-TRU-03).");

    if (hasQrInput && preset is not null && preset.MaTruSac != resolvedChargerId)
        return Results.Problem(statusCode: 400, title: $"Mã QR '{req.QrCode}' không khớp với trụ sạc #{resolvedChargerId}.");

    // Kiểm tra phiếu đặt chỗ (nếu có)
    if (req.MaDatCho is > 0)
    {
        var resCheck = await integration.TryVerifyAndCheckInReservationAsync(
            req.MaDatCho.Value, targetAccountId, resolvedChargerId, 0, checkInNow: false);
        if (!resCheck.Ok)
            return Results.Problem(statusCode: 409, title: resCheck.ErrorMessage);
    }

    // Không cho phép mở 2 phiên sạc đồng thời trên cùng 1 trụ
    var chargerBusy = await db.PhienSacs.AsNoTracking()
        .AnyAsync(x => x.MaTruSac == resolvedChargerId && x.TrangThai == SessionStatuses.DangSac);
    if (chargerBusy)
        return Results.Problem(statusCode: 409, title: $"Trụ sạc #{resolvedChargerId} đang phục vụ một phiên sạc khác.");

    // Không cho phép mở phiên trùng nếu cùng phương tiện đang sạc
    if (req.MaPhuongTien is > 0)
    {
        var vehicleBusy = await db.PhienSacs.AsNoTracking()
            .AnyAsync(x => x.MaPhuongTien == req.MaPhuongTien.Value && x.TrangThai == SessionStatuses.DangSac);
        if (vehicleBusy)
            return Results.Problem(statusCode: 409, title: "Phương tiện này đang có một phiên sạc chưa kết thúc.");
    }

    if (req.PhanTramPinBanDau is < 0 or > 100)
        return Results.Problem(statusCode: 400, title: "Phần trăm pin ban đầu phải từ 0 đến 100.");
    if (req.MucPinMucTieu is < 10 or > 100)
        return Results.Problem(statusCode: 400, title: "Mức pin mục tiêu phải từ 10 đến 100.");
    if (req.PhanTramPinBanDau.HasValue && req.MucPinMucTieu.HasValue && req.MucPinMucTieu <= req.PhanTramPinBanDau)
        return Results.Problem(statusCode: 400, title: "Mức pin mục tiêu phải lớn hơn mức pin ban đầu.");

    var resolvedStationId = req.MaTram ?? deviceLookup?.MaTram ?? preset?.MaTram ?? 1;
    var (stationName, stationArea) = await integration.TryLookupStationAsync(resolvedStationId);
    var resolvedPower = req.CongSuatKw ?? deviceLookup?.CongSuatKw ?? preset?.CongSuatKw ?? 60m;
    var resolvedChargerType = !string.IsNullOrWhiteSpace(req.LoaiTru)
        ? req.LoaiTru.Trim().ToUpperInvariant()
        : (deviceLookup?.LoaiTru ?? preset?.LoaiTru ?? SessionIntegrationService.InferChargerType(resolvedPower));

    var now = DateTime.UtcNow;
    var session = new PhienSac
    {
        MaTaiKhoan = targetAccountId,
        MaPhuongTien = req.MaPhuongTien,
        MaDatCho = req.MaDatCho,
        MaTram = resolvedStationId,
        TenTram = !string.IsNullOrWhiteSpace(req.TenTram) ? req.TenTram.Trim() : (stationName ?? preset?.TenTram ?? $"Trạm #{resolvedStationId}"),
        KhuVuc = !string.IsNullOrWhiteSpace(req.KhuVuc) ? req.KhuVuc.Trim() : (stationArea ?? preset?.KhuVuc),
        MaTruSac = resolvedChargerId,
        MaQrTru = !string.IsNullOrWhiteSpace(req.QrCode) ? req.QrCode.Trim().ToUpperInvariant() : (deviceLookup?.QrCode ?? preset?.QrCode),
        LoaiTru = resolvedChargerType,
        CongSuatKw = resolvedPower,
        CongSuatTucThoiKw = 0m,
        DaCamDay = true,
        DaXacThucQr = true,
        PhanTramPinBanDau = req.PhanTramPinBanDau,
        PhanTramPinHienTai = req.PhanTramPinBanDau,
        MucPinMucTieu = req.MucPinMucTieu ?? 100,
        DienNangTichLuy = 0m,
        TrangThai = SessionStatuses.DangSac,
        ThoiGianBatDau = now
    };
    db.PhienSacs.Add(session);
    await db.SaveChangesAsync();

    // Đánh dấu phiếu đặt chỗ đã nhận trụ & cập nhật trụ sang CHARGING
    if (req.MaDatCho is > 0)
        await integration.TryVerifyAndCheckInReservationAsync(req.MaDatCho.Value, targetAccountId, resolvedChargerId, session.MaPhienSac, checkInNow: true);

    await integration.TryUpdateDeviceStateAsync(resolvedChargerId, "CHARGING", null);

    return Results.Created($"/charging-sessions/{session.MaPhienSac}", SessionIntegrationService.ToDto(session));
}

sessions.MapPost("/", HandleStartSessionAsync).RequireAuthorization();
sessions.MapPost("/start", HandleStartSessionAsync).RequireAuthorization();

// 2. Danh sách phiên sạc: GET /charging-sessions
sessions.MapGet("/", async (
    HttpContext ctx,
    long? maTaiKhoan,
    long? maTram,
    long? maTruSac,
    string? trangThai,
    int? page,
    int? pageSize,
    SessionDbContext db) =>
{
    var callerId = ctx.User.GetAccountId();
    var isStaffOrAdmin = IsStaffOrAdmin(ctx);

    long? filterAccount = maTaiKhoan;
    if (!isStaffOrAdmin)
    {
        if (callerId is null) return Results.Unauthorized();
        if (filterAccount.HasValue && filterAccount.Value != callerId.Value)
            return Results.Problem(statusCode: 403, title: "Khách hàng chỉ được xem danh sách phiên sạc của chính mình");
        filterAccount = callerId.Value;
    }

    var p = page is > 0 ? page.Value : 1;
    var ps = pageSize is > 0 and <= 100 ? pageSize.Value : 20;

    var q = db.PhienSacs.AsNoTracking().AsQueryable();
    if (filterAccount.HasValue) q = q.Where(x => x.MaTaiKhoan == filterAccount.Value);
    if (maTram.HasValue) q = q.Where(x => x.MaTram == maTram.Value);
    if (maTruSac.HasValue) q = q.Where(x => x.MaTruSac == maTruSac.Value);
    if (!string.IsNullOrWhiteSpace(trangThai))
    {
        var st = trangThai.Trim().ToUpperInvariant();
        q = q.Where(x => x.TrangThai == st);
    }

    var total = await q.CountAsync();
    var items = await q
        .OrderByDescending(x => x.ThoiGianBatDau)
        .Skip((p - 1) * ps)
        .Take(ps)
        .ToListAsync();

    return Results.Ok(new
    {
        items = items.Select(SessionIntegrationService.ToDto),
        page = p,
        pageSize = ps,
        total
    });
}).RequireAuthorization();

// 3. Lấy các phiên đang sạc của người dùng hiện tại: GET /charging-sessions/active
sessions.MapGet("/active", async (HttpContext ctx, SessionDbContext db) =>
{
    var callerId = ctx.User.GetAccountId();
    if (callerId is null) return Results.Unauthorized();

    var q = db.PhienSacs.AsNoTracking().Where(x => x.TrangThai == SessionStatuses.DangSac);
    if (!IsStaffOrAdmin(ctx))
        q = q.Where(x => x.MaTaiKhoan == callerId.Value);

    var items = await q.OrderByDescending(x => x.ThoiGianBatDau).ToListAsync();
    return Results.Ok(items.Select(SessionIntegrationService.ToDto));
}).RequireAuthorization();

// 4. Chi tiết phiên sạc: GET /charging-sessions/{maPhienSac} (khớp hợp đồng Billing Service)
sessions.MapGet("/{maPhienSac:long}", async (HttpContext ctx, long maPhienSac, SessionDbContext db) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    var session = await db.PhienSacs.AsNoTracking().FirstOrDefaultAsync(x => x.MaPhienSac == maPhienSac);
    if (session is null)
        return Results.Problem(statusCode: 404, title: $"Không tìm thấy phiên sạc #{maPhienSac}");

    if (!CanAccessAccount(ctx, session.MaTaiKhoan))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền xem phiên sạc này");

    return Results.Ok(SessionIntegrationService.ToDto(session));
}).AllowAnonymous();

// 5. Ghi nhận dữ liệu telemetry trong quá trình sạc: POST /charging-sessions/{maPhienSac}/telemetry
sessions.MapPost("/{maPhienSac:long}/telemetry", async (
    HttpContext ctx,
    long maPhienSac,
    TelemetryRequest req,
    SessionDbContext db,
    SessionIntegrationService integration) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    var session = await db.PhienSacs.FirstOrDefaultAsync(x => x.MaPhienSac == maPhienSac);
    if (session is null)
        return Results.Problem(statusCode: 404, title: $"Không tìm thấy phiên sạc #{maPhienSac}");

    if (!CanAccessAccount(ctx, session.MaTaiKhoan))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền cập nhật dữ liệu phiên sạc này");

    if (session.TrangThai != SessionStatuses.DangSac)
        return Results.Problem(statusCode: 409, title: $"Phiên sạc #{maPhienSac} đã kết thúc ({session.TrangThai}), không thể nhận thêm telemetry.");

    if (req.CongSuatKw < 0 || req.DienNangTichLuy < 0)
        return Results.Problem(statusCode: 400, title: "Công suất và điện năng tích lũy không được âm.");
    if (req.DienNangTichLuy < session.DienNangTichLuy)
        return Results.Problem(statusCode: 400, title: $"Điện năng tích lũy ({req.DienNangTichLuy} kWh) không được nhỏ hơn giá trị hiện tại ({session.DienNangTichLuy} kWh).");
    if (req.PhanTramPin is < 0 or > 100)
        return Results.Problem(statusCode: 400, title: "Phần trăm pin phải nằm trong khoảng 0..100.");

    var now = DateTime.UtcNow;
    session.CongSuatTucThoiKw = Math.Round(req.CongSuatKw, 2);
    session.DienNangTichLuy = Math.Round(req.DienNangTichLuy, 3);
    if (req.PhanTramPin.HasValue)
        session.PhanTramPinHienTai = req.PhanTramPin.Value;

    var point = new DuLieuSac
    {
        MaPhienSac = session.MaPhienSac,
        CongSuatKw = session.CongSuatTucThoiKw,
        DienNangTichLuy = session.DienNangTichLuy,
        PhanTramPin = req.PhanTramPin,
        DienApV = req.DienApV,
        DongDienA = req.DongDienA,
        NhietDoPinC = req.NhietDoPinC,
        ThoiGianGhiNhan = now
    };
    db.DuLieuSacs.Add(point);
    await db.SaveChangesAsync();

    var reachedTarget = session.MucPinMucTieu.HasValue &&
                        req.PhanTramPin.HasValue &&
                        req.PhanTramPin.Value >= session.MucPinMucTieu.Value;

    if (reachedTarget && req.TuDongKetThucKhiDatMucPin == true)
    {
        var stopReason = req.PhanTramPin >= 100 ? "DAY_PIN" : "DAT_MUC_PIN_MONG_MUON";
        await FinalizeSessionInternalAsync(
            session, session.DienNangTichLuy, req.PhanTramPin, stopReason, null, null, unplugged: false, db, integration);
    }

    return Results.Ok(new
    {
        maPhienSac = session.MaPhienSac,
        trangThai = session.TrangThai,
        congSuatTucThoiKw = session.CongSuatTucThoiKw,
        dienNangTichLuy = session.DienNangTichLuy,
        phanTramPinHienTai = session.PhanTramPinHienTai,
        datMucPinMucTieu = reachedTarget,
        thoiGianGhiNhan = now
    });
}).AllowAnonymous();

// 6. Xem lịch sử telemetry của phiên sạc: GET /charging-sessions/{maPhienSac}/telemetry
sessions.MapGet("/{maPhienSac:long}/telemetry", async (
    HttpContext ctx,
    long maPhienSac,
    SessionDbContext db) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    var session = await db.PhienSacs.AsNoTracking().FirstOrDefaultAsync(x => x.MaPhienSac == maPhienSac);
    if (session is null)
        return Results.Problem(statusCode: 404, title: $"Không tìm thấy phiên sạc #{maPhienSac}");

    if (!CanAccessAccount(ctx, session.MaTaiKhoan))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền xem dữ liệu phiên sạc này");

    var points = await db.DuLieuSacs.AsNoTracking()
        .Where(x => x.MaPhienSac == maPhienSac)
        .OrderBy(x => x.ThoiGianGhiNhan)
        .Select(x => new TelemetryPointDto(
            x.MaDuLieu,
            x.MaPhienSac,
            x.CongSuatKw,
            x.DienNangTichLuy,
            x.PhanTramPin,
            x.DienApV,
            x.DongDienA,
            x.NhietDoPinC,
            SessionIntegrationService.EnsureUtc(x.ThoiGianGhiNhan)))
        .ToListAsync();

    return Results.Ok(points);
}).AllowAnonymous();

// 7. Kết thúc phiên sạc (khi rút dây / người dùng dừng / đầy pin): POST /charging-sessions/{maPhienSac}/stop (và /finish)
async Task<IResult> HandleStopSessionAsync(
    HttpContext ctx,
    long maPhienSac,
    StopSessionRequest? req,
    SessionDbContext db,
    SessionIntegrationService integration)
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    var session = await db.PhienSacs.FirstOrDefaultAsync(x => x.MaPhienSac == maPhienSac);
    if (session is null)
        return Results.Problem(statusCode: 404, title: $"Không tìm thấy phiên sạc #{maPhienSac}");

    if (!CanAccessAccount(ctx, session.MaTaiKhoan))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền kết thúc phiên sạc này");

    if (session.TrangThai != SessionStatuses.DangSac)
        return Results.Problem(statusCode: 409, title: $"Phiên sạc #{maPhienSac} đã ở trạng thái {session.TrangThai}.");

    if (req?.DienNangKwh is < 0)
        return Results.Problem(statusCode: 400, title: "dienNangKwh không được âm.");
    if (req?.PhanTramPinCuoi is < 0 or > 100)
        return Results.Problem(statusCode: 400, title: "phanTramPinCuoi phải nằm trong khoảng 0..100.");

    var reason = string.IsNullOrWhiteSpace(req?.LyDoKetThuc) ? "NGUOI_DUNG_DUNG" : req.LyDoKetThuc.Trim().ToUpperInvariant();
    var updated = await FinalizeSessionInternalAsync(
        session,
        req?.DienNangKwh,
        req?.PhanTramPinCuoi,
        reason,
        req?.MaLoi,
        null,
        req?.DaRutDay ?? true,
        db,
        integration);

    return Results.Ok(SessionIntegrationService.ToDto(updated));
}

sessions.MapPost("/{maPhienSac:long}/stop", HandleStopSessionAsync).AllowAnonymous();
sessions.MapPost("/{maPhienSac:long}/finish", HandleStopSessionAsync).AllowAnonymous();

// 8. Ngắt phiên sạc khẩn cấp do sự cố thiết bị: POST /charging-sessions/{maPhienSac}/fault
sessions.MapPost("/{maPhienSac:long}/fault", async (
    HttpContext ctx,
    long maPhienSac,
    FaultSessionRequest req,
    SessionDbContext db,
    SessionIntegrationService integration) =>
{
    if (!IsInternal(ctx) && !IsStaffOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ thiết bị nội bộ hoặc nhân viên/quản trị được phép báo ngắt sự cố phiên sạc");

    var session = await db.PhienSacs.FirstOrDefaultAsync(x => x.MaPhienSac == maPhienSac);
    if (session is null)
        return Results.Problem(statusCode: 404, title: $"Không tìm thấy phiên sạc #{maPhienSac}");

    if (session.TrangThai != SessionStatuses.DangSac)
        return Results.Problem(statusCode: 409, title: $"Phiên sạc #{maPhienSac} đã kết thúc ({session.TrangThai}).");

    if (string.IsNullOrWhiteSpace(req.MaLoi))
        return Results.Problem(statusCode: 400, title: "Thiếu mã lỗi thiết bị (maLoi).");

    var updated = await FinalizeSessionInternalAsync(
        session,
        req.DienNangKwh,
        req.PhanTramPinCuoi,
        "LOI_THIET_BI",
        req.MaLoi.Trim().ToUpperInvariant(),
        req.MoTaLoi,
        unplugged: false,
        db,
        integration);

    return Results.Ok(SessionIntegrationService.ToDto(updated));
}).AllowAnonymous();

app.Run();
