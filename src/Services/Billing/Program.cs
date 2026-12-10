using System.Net;
using System.Net.Http.Json;
using EVCharge.Billing;
using EVCharge.Billing.Data;
using EVCharge.Shared;
using EVCharge.Shared.Security;
using Microsoft.EntityFrameworkCore;

// Dịch vụ: Tính phí và quản lý hóa đơn  |  Cổng: 5108  |  Người phụ trách: Phi
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

builder.Services.AddDbContext<BillingDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Billing") ?? "Data Source=evcharge_billing.db"));

builder.Services.AddHttpClient("TariffService", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:TariffUrl"] ?? "http://localhost:5107");
    c.Timeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddHttpClient("SessionService", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:SessionUrl"] ?? "http://localhost:5106");
    c.Timeout = TimeSpan.FromSeconds(5);
});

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

async Task<(SessionServiceResponse? Session, string? Error, int StatusCode)> TryFetchSessionAsync(
    IHttpClientFactory httpFactory, long maPhienSac)
{
    try
    {
        var client = httpFactory.CreateClient("SessionService");
        using var msg = new HttpRequestMessage(HttpMethod.Get, $"/charging-sessions/{maPhienSac}");
        msg.Headers.Add("X-Internal-Key", internalApiKey);
        var resp = await client.SendAsync(msg);
        if (resp.StatusCode == HttpStatusCode.NotFound)
            return (null, $"Không tìm thấy phiên sạc #{maPhienSac} bên Session Service", 404);
        if (!resp.IsSuccessStatusCode)
            return (null, $"Session Service trả về lỗi {(int)resp.StatusCode}", 502);

        var session = await resp.Content.ReadFromJsonAsync<SessionServiceResponse>();
        if (session is null)
            return (null, "Dữ liệu trả về từ Session Service không hợp lệ", 502);
        return (session, null, 200);
    }
    catch (Exception ex)
    {
        return (null, $"Không kết nối được Session Service: {ex.Message}", 503);
    }
}

async Task<(ApplicableTariffResponse? Tariff, string? Error, int StatusCode)> TryFetchTariffAsync(
    IHttpClientFactory httpFactory, long maTram, string? loaiTru, decimal? congSuatKw, DateTime thoiDiemUtc)
{
    try
    {
        var client = httpFactory.CreateClient("TariffService");
        var qs = $"maTram={maTram}&thoiDiem={Uri.EscapeDataString(thoiDiemUtc.ToString("O"))}";
        if (!string.IsNullOrWhiteSpace(loaiTru))
            qs += $"&loaiTru={Uri.EscapeDataString(loaiTru)}";
        if (congSuatKw.HasValue)
            qs += $"&congSuatKw={congSuatKw.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

        using var msg = new HttpRequestMessage(HttpMethod.Get, $"/tariffs/applicable?{qs}");
        msg.Headers.Add("X-Internal-Key", internalApiKey);
        var resp = await client.SendAsync(msg);
        if (resp.StatusCode == HttpStatusCode.NotFound)
            return (null, "Không tìm thấy đơn giá phù hợp từ Tariff Service", 404);
        if (!resp.IsSuccessStatusCode)
            return (null, $"Tariff Service trả về lỗi {(int)resp.StatusCode}", 502);

        var tariff = await resp.Content.ReadFromJsonAsync<ApplicableTariffResponse>();
        if (tariff is null)
            return (null, "Dữ liệu trả về từ Tariff Service không hợp lệ", 502);
        return (tariff, null, 200);
    }
    catch (Exception ex)
    {
        return (null, $"Không kết nối được Tariff Service: {ex.Message}", 503);
    }
}

static int ComputeMinutes(int? explicitMinutes, DateTime? start, DateTime? end)
{
    if (explicitMinutes is >= 0) return explicitMinutes.Value;
    if (start.HasValue && end.HasValue && end.Value > start.Value)
        return Math.Max(1, (int)Math.Round((end.Value - start.Value).TotalMinutes));
    return 0;
}

static InvoiceDto ToDto(HoaDon inv) => new(
    inv.MaHoaDon,
    inv.SoHoaDon,
    inv.MaPhienSac,
    inv.MaTaiKhoan,
    inv.MaTram,
    inv.KhuVuc,
    inv.MaTruSac,
    inv.DienNangKwh,
    inv.SoPhutSac,
    inv.TongTien,
    inv.TrangThaiThanhToan,
    inv.MaGiaoDichCuoi,
    inv.ThoiGianTao,
    inv.ThoiGianThanhToan,
    inv.BanGhiTinhPhi is null
        ? null
        : new BillingBreakdownDto(
            inv.BanGhiTinhPhi.MaBanGhiTinhPhi,
            inv.BanGhiTinhPhi.MaDonGia,
            inv.BanGhiTinhPhi.TenDonGia,
            inv.BanGhiTinhPhi.KhungGio,
            inv.BanGhiTinhPhi.LoaiTru,
            inv.BanGhiTinhPhi.DonGiaKwh,
            inv.BanGhiTinhPhi.PhiThoiGianMoiPhut,
            inv.BanGhiTinhPhi.TienDien,
            inv.BanGhiTinhPhi.TienThoiGian,
            inv.BanGhiTinhPhi.PhiDichVu,
            inv.BanGhiTinhPhi.TongChiPhi,
            inv.BanGhiTinhPhi.ThoiGianBatDau,
            inv.BanGhiTinhPhi.ThoiGianKetThuc)
);

async Task<(HoaDon? Invoice, bool Created, IResult? ErrorResult)> CreateOrGetInvoiceAsync(
    long maPhienSac,
    long? maTaiKhoan,
    long? maTram,
    string? khuVuc,
    long? maTruSac,
    string? loaiTru,
    decimal? congSuatKw,
    decimal? dienNangKwh,
    int? soPhutSac,
    DateTime? thoiGianBatDau,
    DateTime? thoiGianKetThuc,
    bool idempotentIfExists,
    HttpContext ctx,
    BillingDbContext db,
    IHttpClientFactory httpFactory)
{
    if (maPhienSac <= 0)
        return (null, false, Results.Problem(statusCode: 400, title: "maPhienSac phải lớn hơn 0"));

    var existing = await db.HoaDons.Include(x => x.BanGhiTinhPhi)
        .FirstOrDefaultAsync(x => x.MaPhienSac == maPhienSac);
    if (existing is not null)
    {
        if (!CanAccessAccount(ctx, existing.MaTaiKhoan))
            return (null, false, Results.Problem(statusCode: 403, title: "Không đủ quyền thao tác hóa đơn của tài khoản khác"));

        return idempotentIfExists
            ? (existing, false, null)
            : (null, false, Results.Problem(statusCode: 409, title: $"Phiên sạc #{maPhienSac} đã có hóa đơn ({existing.SoHoaDon})"));
    }

    long resolvedAccount = maTaiKhoan ?? 0;
    long resolvedStation = maTram ?? 0;
    string? resolvedArea = khuVuc;
    long? resolvedDevice = maTruSac;
    string? resolvedChargerType = loaiTru;
    decimal? resolvedPower = congSuatKw;
    decimal? resolvedEnergy = dienNangKwh;
    DateTime? resolvedStart = thoiGianBatDau;
    DateTime? resolvedEnd = thoiGianKetThuc;
    int? resolvedMinutes = soPhutSac;

    // Nếu thiếu dữ liệu phiên sạc, gọi Session Service để lấy dữ liệu thật (GetSessionData)
    if (resolvedAccount <= 0 || resolvedStation <= 0 || !resolvedEnergy.HasValue)
    {
        var (session, sessionErr, sessionCode) = await TryFetchSessionAsync(httpFactory, maPhienSac);
        if (session is null)
            return (null, false, Results.Problem(statusCode: sessionCode, title: sessionErr));

        if (resolvedAccount <= 0) resolvedAccount = session.MaTaiKhoan;
        if (resolvedStation <= 0) resolvedStation = session.MaTram;
        resolvedArea ??= session.KhuVuc;
        resolvedDevice ??= session.MaTruSac;
        resolvedChargerType ??= session.LoaiTru;
        resolvedPower ??= session.CongSuatKw;
        resolvedEnergy ??= session.DienNangKwh ?? session.DienNangTichLuy;
        resolvedStart ??= session.ThoiGianBatDau;
        resolvedEnd ??= session.ThoiGianKetThuc;
        resolvedMinutes ??= session.SoPhutSac;
    }

    if (resolvedAccount <= 0 || resolvedStation <= 0 || !resolvedEnergy.HasValue)
        return (null, false, Results.Problem(statusCode: 400, title: "Thiếu thông tin maTaiKhoan, maTram hoặc dienNangKwh của phiên sạc"));

    if (!CanAccessAccount(ctx, resolvedAccount))
        return (null, false, Results.Problem(statusCode: 403, title: "Không đủ quyền lập hóa đơn cho tài khoản khác"));

    if (resolvedEnergy.Value < 0)
        return (null, false, Results.Problem(statusCode: 400, title: "dienNangKwh không được âm"));

    var endTimeUtc = (resolvedEnd ?? DateTime.UtcNow).ToUniversalTime();
    var startTimeUtc = resolvedStart?.ToUniversalTime();
    var minutes = ComputeMinutes(resolvedMinutes, startTimeUtc, endTimeUtc);

    // Gọi Tariff Service lấy đơn giá áp dụng
    var (tariff, tariffErr, tariffCode) = await TryFetchTariffAsync(
        httpFactory, resolvedStation, resolvedChargerType, resolvedPower, startTimeUtc ?? endTimeUtc);
    if (tariff is null)
        return (null, false, Results.Problem(statusCode: tariffCode, title: tariffErr));

    var kwh = Math.Round(resolvedEnergy.Value, 3);
    var tienDien = Math.Round(kwh * tariff.DonGiaKwh, 0);
    var tienThoiGian = Math.Round(minutes * tariff.PhiThoiGianMoiPhut, 0);
    var phiDichVu = Math.Round(tariff.PhiDichVu, 0);
    var tongTien = tienDien + tienThoiGian + phiDichVu;

    var billingRecord = new BanGhiTinhPhi
    {
        MaPhienSac = maPhienSac,
        MaTaiKhoan = resolvedAccount,
        MaTram = resolvedStation,
        KhuVuc = resolvedArea?.Trim(),
        MaTruSac = resolvedDevice,
        LoaiTru = tariff.LoaiTruThucTe,
        CongSuatKw = resolvedPower,
        DienNangKwh = kwh,
        SoPhutSac = minutes,
        ThoiGianBatDau = startTimeUtc,
        ThoiGianKetThuc = endTimeUtc,
        MaDonGia = tariff.MaDonGia,
        TenDonGia = tariff.TenDonGia,
        KhungGio = tariff.KhungGioThucTe,
        DonGiaKwh = tariff.DonGiaKwh,
        PhiThoiGianMoiPhut = tariff.PhiThoiGianMoiPhut,
        TienDien = tienDien,
        TienThoiGian = tienThoiGian,
        PhiDichVu = phiDichVu,
        TongChiPhi = tongTien,
        NgayTao = DateTime.UtcNow
    };
    db.BanGhiTinhPhis.Add(billingRecord);
    await db.SaveChangesAsync();

    var now = DateTime.UtcNow;
    var invoice = new HoaDon
    {
        SoHoaDon = $"HD-{now:yyyyMMdd}-{maPhienSac}",
        MaBanGhiTinhPhi = billingRecord.MaBanGhiTinhPhi,
        MaPhienSac = maPhienSac,
        MaTaiKhoan = resolvedAccount,
        MaTram = resolvedStation,
        KhuVuc = resolvedArea?.Trim(),
        MaTruSac = resolvedDevice,
        DienNangKwh = kwh,
        SoPhutSac = minutes,
        TongTien = tongTien,
        TrangThaiThanhToan = "CHUA_THANH_TOAN",
        ThoiGianTao = now,
        BanGhiTinhPhi = billingRecord
    };
    db.HoaDons.Add(invoice);
    await db.SaveChangesAsync();

    invoice.SoHoaDon = $"HD-{now:yyyyMMdd}-{invoice.MaHoaDon:D6}";
    await db.SaveChangesAsync();

    return (invoice, true, null);
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
    db.Database.EnsureCreated();
}

app.UseEvChargeDefaults();

var billing = app.MapGroup("/billing");

billing.MapGet("/ping", () => Results.Ok(new { service = "EVCharge.Billing", owner = "Phi" })).AllowAnonymous();
billing.MapGet("/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
        Results.Ok(new { service = "EVCharge.Billing", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
    .RequireAuthorization();

// 1. CalculateFee: POST /billing/calculate (Ước tính / tính thử chi phí sạc trước hoặc sau phiên)
billing.MapPost("/calculate", async (
    HttpContext ctx,
    CalculateFeeRequest req,
    IHttpClientFactory httpFactory) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    long maTram = req.MaTram ?? 0;
    string? loaiTru = req.LoaiTru;
    decimal? congSuatKw = req.CongSuatKw;
    decimal? dienNangKwh = req.DienNangKwh;
    DateTime? batDau = req.ThoiGianBatDau;
    DateTime? ketThuc = req.ThoiGianKetThuc;
    int? soPhut = req.SoPhutSac;

    if (req.MaPhienSac is > 0 && (maTram <= 0 || !dienNangKwh.HasValue))
    {
        var (session, err, code) = await TryFetchSessionAsync(httpFactory, req.MaPhienSac.Value);
        if (session is null)
            return Results.Problem(statusCode: code, title: err);

        if (maTram <= 0) maTram = session.MaTram;
        loaiTru ??= session.LoaiTru;
        congSuatKw ??= session.CongSuatKw;
        dienNangKwh ??= session.DienNangKwh ?? session.DienNangTichLuy;
        batDau ??= session.ThoiGianBatDau;
        ketThuc ??= session.ThoiGianKetThuc;
        soPhut ??= session.SoPhutSac;
    }

    if (maTram <= 0 || !dienNangKwh.HasValue || dienNangKwh.Value < 0)
        return Results.Problem(statusCode: 400, title: "Cần cung cấp maTram (>0) và dienNangKwh (>=0), hoặc maPhienSac hợp lệ");

    var targetTime = (batDau ?? ketThuc ?? DateTime.UtcNow).ToUniversalTime();
    var (tariff, tariffErr, tariffCode) = await TryFetchTariffAsync(httpFactory, maTram, loaiTru, congSuatKw, targetTime);
    if (tariff is null)
        return Results.Problem(statusCode: tariffCode, title: tariffErr);

    var kwh = Math.Round(dienNangKwh.Value, 3);
    var minutes = ComputeMinutes(soPhut, batDau?.ToUniversalTime(), ketThuc?.ToUniversalTime());
    var tienDien = Math.Round(kwh * tariff.DonGiaKwh, 0);
    var tienThoiGian = Math.Round(minutes * tariff.PhiThoiGianMoiPhut, 0);
    var phiDichVu = Math.Round(tariff.PhiDichVu, 0);
    var tongChiPhi = tienDien + tienThoiGian + phiDichVu;

    return Results.Ok(new
    {
        maPhienSac = req.MaPhienSac,
        maTram,
        dienNangKwh = kwh,
        soPhutSac = minutes,
        maDonGia = tariff.MaDonGia,
        tenDonGia = tariff.TenDonGia,
        loaiTru = tariff.LoaiTruThucTe,
        khungGio = tariff.KhungGioThucTe,
        donGiaKwh = tariff.DonGiaKwh,
        phiThoiGianMoiPhut = tariff.PhiThoiGianMoiPhut,
        tienDien,
        tienThoiGian,
        phiDichVu,
        tongChiPhi
    });
}).AllowAnonymous();

// 2. SaveBilling + CreateInvoice: POST /billing/invoices
billing.MapPost("/invoices", async (
    HttpContext ctx,
    CreateInvoiceRequest req,
    BillingDbContext db,
    IHttpClientFactory httpFactory) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    var (invoice, _, error) = await CreateOrGetInvoiceAsync(
        req.MaPhienSac,
        req.MaTaiKhoan,
        req.MaTram,
        req.KhuVuc,
        req.MaTruSac,
        req.LoaiTru,
        req.CongSuatKw,
        req.DienNangKwh,
        req.SoPhutSac,
        req.ThoiGianBatDau,
        req.ThoiGianKetThuc,
        idempotentIfExists: false,
        ctx,
        db,
        httpFactory);

    if (error is not null) return error;
    return Results.Created($"/billing/invoices/{invoice!.MaHoaDon}", ToDto(invoice));
}).AllowAnonymous();

// 3. FinalizeSession (Auto-calculate + CreateInvoice idempotently when a charging session ends):
//    POST /billing/sessions/{maPhienSac}/finalize
billing.MapPost("/sessions/{maPhienSac:long}/finalize", async (
    HttpContext ctx,
    long maPhienSac,
    FinalizeSessionRequest? req,
    BillingDbContext db,
    IHttpClientFactory httpFactory) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    var (invoice, created, error) = await CreateOrGetInvoiceAsync(
        maPhienSac,
        req?.MaTaiKhoan,
        req?.MaTram,
        req?.KhuVuc,
        req?.MaTruSac,
        req?.LoaiTru,
        req?.CongSuatKw,
        req?.DienNangKwh,
        req?.SoPhutSac,
        req?.ThoiGianBatDau,
        req?.ThoiGianKetThuc,
        idempotentIfExists: true,
        ctx,
        db,
        httpFactory);

    if (error is not null) return error;
    var dto = ToDto(invoice!);
    return created ? Results.Created($"/billing/invoices/{invoice!.MaHoaDon}", dto) : Results.Ok(dto);
}).AllowAnonymous();

// 4. GetInvoice: GET /billing/invoices/{maHoaDon}
billing.MapGet("/invoices/{maHoaDon:long}", async (
    HttpContext ctx,
    long maHoaDon,
    BillingDbContext db) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    var invoice = await db.HoaDons.AsNoTracking().Include(x => x.BanGhiTinhPhi)
        .FirstOrDefaultAsync(x => x.MaHoaDon == maHoaDon);
    if (invoice is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy hóa đơn");

    if (!CanAccessAccount(ctx, invoice.MaTaiKhoan))
        return Results.Problem(statusCode: 403, title: "Không có quyền xem hóa đơn này");

    return Results.Ok(ToDto(invoice));
}).AllowAnonymous();

// 5. GetInvoiceBySession: GET /billing/sessions/{maPhienSac}/invoice
billing.MapGet("/sessions/{maPhienSac:long}/invoice", async (
    HttpContext ctx,
    long maPhienSac,
    BillingDbContext db) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    var invoice = await db.HoaDons.AsNoTracking().Include(x => x.BanGhiTinhPhi)
        .FirstOrDefaultAsync(x => x.MaPhienSac == maPhienSac);
    if (invoice is null)
        return Results.Problem(statusCode: 404, title: "Chưa có hóa đơn cho phiên sạc này");

    if (!CanAccessAccount(ctx, invoice.MaTaiKhoan))
        return Results.Problem(statusCode: 403, title: "Không có quyền xem hóa đơn này");

    return Results.Ok(ToDto(invoice));
}).AllowAnonymous();

// 6. ListInvoices: GET /billing/invoices (KHACH_HANG của mình; NHAN_VIEN / QUAN_TRI xem tất cả)
billing.MapGet("/invoices", async (
    HttpContext ctx,
    long? maTaiKhoan,
    long? maTram,
    string? trangThaiThanhToan,
    DateOnly? tuNgay,
    DateOnly? denNgay,
    int? page,
    int? pageSize,
    BillingDbContext db) =>
{
    var callerId = ctx.User.GetAccountId();
    var isStaffOrAdmin = IsStaffOrAdmin(ctx);

    long? targetAccount = maTaiKhoan;
    if (!isStaffOrAdmin)
    {
        if (callerId is null) return Results.Unauthorized();
        if (targetAccount.HasValue && targetAccount.Value != callerId.Value)
            return Results.Problem(statusCode: 403, title: "Khách hàng chỉ được xem hóa đơn của chính mình");
        targetAccount = callerId.Value;
    }

    var p = page is > 0 ? page.Value : 1;
    var ps = pageSize is > 0 and <= 100 ? pageSize.Value : 20;

    var q = db.HoaDons.AsNoTracking().Include(x => x.BanGhiTinhPhi).AsQueryable();
    if (targetAccount.HasValue) q = q.Where(x => x.MaTaiKhoan == targetAccount.Value);
    if (maTram.HasValue) q = q.Where(x => x.MaTram == maTram.Value);
    if (!string.IsNullOrWhiteSpace(trangThaiThanhToan))
    {
        var st = trangThaiThanhToan.Trim().ToUpperInvariant();
        q = q.Where(x => x.TrangThaiThanhToan == st);
    }
    if (tuNgay.HasValue)
    {
        var fromDt = tuNgay.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        q = q.Where(x => x.ThoiGianTao >= fromDt);
    }
    if (denNgay.HasValue)
    {
        var toDt = denNgay.Value.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
        q = q.Where(x => x.ThoiGianTao <= toDt);
    }

    var total = await q.CountAsync();
    var rows = await q
        .OrderByDescending(x => x.ThoiGianTao)
        .ThenByDescending(x => x.MaHoaDon)
        .Skip((p - 1) * ps)
        .Take(ps)
        .ToListAsync();

    return Results.Ok(new { items = rows.Select(ToDto).ToList(), page = p, pageSize = ps, total });
}).RequireAuthorization();

// 7. UpdateInvoicePaymentStatus: PATCH /billing/invoices/{maHoaDon}/payment-status (Nội bộ Payment / Admin / Nhân viên)
billing.MapPatch("/invoices/{maHoaDon:long}/payment-status", async (
    HttpContext ctx,
    long maHoaDon,
    UpdateInvoicePaymentStatusRequest req,
    BillingDbContext db) =>
{
    if (!IsInternal(ctx) && !IsStaffOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ dịch vụ Payment nội bộ, nhân viên hoặc quản trị viên được cập nhật trạng thái thanh toán hóa đơn");

    var status = (req.TrangThaiThanhToan ?? "").Trim().ToUpperInvariant();
    if (status is not ("CHUA_THANH_TOAN" or "DANG_XU_LY" or "DA_THANH_TOAN" or "THAT_BAI" or "DA_HUY"))
        return Results.Problem(statusCode: 400, title: "trangThaiThanhToan không hợp lệ");

    var invoice = await db.HoaDons.Include(x => x.BanGhiTinhPhi)
        .FirstOrDefaultAsync(x => x.MaHoaDon == maHoaDon);
    if (invoice is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy hóa đơn");

    if (invoice.TrangThaiThanhToan == "DA_THANH_TOAN" && status != "DA_THANH_TOAN")
        return Results.Problem(statusCode: 409, title: "Hóa đơn đã thanh toán thành công, không thể chuyển về trạng thái khác");

    invoice.TrangThaiThanhToan = status;
    if (req.MaGiaoDich.HasValue)
        invoice.MaGiaoDichCuoi = req.MaGiaoDich.Value;
    if (status == "DA_THANH_TOAN")
        invoice.ThoiGianThanhToan = req.ThoiGianThanhToan?.ToUniversalTime() ?? DateTime.UtcNow;

    await db.SaveChangesAsync();
    return Results.Ok(ToDto(invoice));
}).AllowAnonymous();

app.Run();
