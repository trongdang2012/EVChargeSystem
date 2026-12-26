using System.Net;
using System.Net.Http.Json;
using EVCharge.Payment;
using EVCharge.Payment.Data;
using EVCharge.Payment.Services;
using EVCharge.Shared;
using EVCharge.Shared.Security;
using Microsoft.EntityFrameworkCore;

// Dịch vụ: Thanh toán và quản lý giao dịch  |  Cổng: 5109  |  Người phụ trách: Phi
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

builder.Services.AddDbContext<PaymentDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Payment") ?? "Data Source=evcharge_payment.db"));

builder.Services.AddHttpClient("BillingService", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:BillingUrl"] ?? "http://localhost:5108");
    c.Timeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddHttpClient("ReportService", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:ReportUrl"] ?? "http://localhost:5110");
    c.Timeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddHttpClient("NotificationService", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:NotificationUrl"] ?? "http://localhost:5111");
    c.Timeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddScoped<IVnPayService, VnPayService>();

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

static string NormalizeMethodType(string? loai)
{
    var v = (loai ?? "").Trim().ToUpperInvariant();
    return v is "VI_DIEN_TU" or "CHUYEN_KHOAN_QR" or "THE_NGAN_HANG" or "TIEN_MAT" ? v : "";
}

static PaymentMethodDto ToMethodDto(PhuongThucThanhToan x) => new(
    x.MaPhuongThuc,
    x.MaCode,
    x.TenPhuongThuc,
    x.LoaiPhuongThuc,
    x.MoTa,
    x.TrangThai,
    x.NgayTao,
    x.NgayCapNhat
);

static PaymentDto ToPaymentDto(GiaoDichThanhToan x) => new(
    x.MaGiaoDich,
    x.MaThamChieuNoiBo,
    x.MaHoaDon,
    x.SoHoaDon,
    x.MaPhienSac,
    x.MaTaiKhoan,
    x.MaTram,
    x.KhuVuc,
    x.MaTruSac,
    x.MaPhuongThuc,
    x.TenPhuongThuc,
    x.SoTien,
    x.TrangThai,
    x.MaThamChieuCong,
    x.NhaCungCapCong,
    x.MaNganHang,
    x.TenNganHang,
    x.QrPayload,
    x.CheckoutUrl,
    x.HanThanhToan,
    x.GhiChu,
    x.GhiChuKetQua,
    x.ThoiGianTao,
    x.ThoiGianGiaoDich
);

async Task<(BillingInvoiceResponse? Invoice, string? Error, int StatusCode)> FetchInvoiceAsync(
    IHttpClientFactory httpFactory, long maHoaDon)
{
    try
    {
        var client = httpFactory.CreateClient("BillingService");
        using var msg = new HttpRequestMessage(HttpMethod.Get, $"/billing/invoices/{maHoaDon}");
        msg.Headers.Add("X-Internal-Key", internalApiKey);
        var resp = await client.SendAsync(msg);
        if (resp.StatusCode == HttpStatusCode.NotFound)
            return (null, $"Không tìm thấy hóa đơn #{maHoaDon}", 404);
        if (!resp.IsSuccessStatusCode)
            return (null, $"Billing Service trả về lỗi {(int)resp.StatusCode}", 502);

        var inv = await resp.Content.ReadFromJsonAsync<BillingInvoiceResponse>();
        if (inv is null)
            return (null, "Dữ liệu hóa đơn từ Billing Service không hợp lệ", 502);
        return (inv, null, 200);
    }
    catch (Exception ex)
    {
        return (null, $"Không kết nối được Billing Service: {ex.Message}", 503);
    }
}

async Task<bool> TryUpdateBillingInvoiceStatusAsync(
    IHttpClientFactory httpFactory,
    long maHoaDon,
    string trangThaiThanhToan,
    long maGiaoDich,
    DateTime? thoiGianThanhToan,
    ILogger logger)
{
    try
    {
        var client = httpFactory.CreateClient("BillingService");
        using var msg = new HttpRequestMessage(HttpMethod.Patch, $"/billing/invoices/{maHoaDon}/payment-status")
        {
            Content = JsonContent.Create(new
            {
                trangThaiThanhToan,
                maGiaoDich,
                thoiGianThanhToan
            })
        };
        msg.Headers.Add("X-Internal-Key", internalApiKey);
        var resp = await client.SendAsync(msg);
        if (!resp.IsSuccessStatusCode)
            logger.LogWarning("Cập nhật trạng thái hóa đơn #{MaHoaDon} sang {Status} trả về HTTP {Code}",
                maHoaDon, trangThaiThanhToan, (int)resp.StatusCode);
        return resp.IsSuccessStatusCode;
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Không cập nhật được trạng thái hóa đơn #{MaHoaDon} bên Billing Service", maHoaDon);
        return false;
    }
}

async Task<bool> TrySyncReportPaymentAsync(
    IHttpClientFactory httpFactory, GiaoDichThanhToan tx, bool isSuccess, ILogger logger)
{
    try
    {
        var client = httpFactory.CreateClient("ReportService");
        using var msg = new HttpRequestMessage(HttpMethod.Post, "/reports/events")
        {
            Content = JsonContent.Create(new
            {
                loaiSuKien = "THANH_TOAN",
                maThamChieu = tx.MaGiaoDich,
                maTaiKhoan = tx.MaTaiKhoan,
                maTram = tx.MaTram,
                khuVuc = tx.KhuVuc,
                maTruSac = tx.MaTruSac,
                soTien = tx.SoTien,
                trangThai = isSuccess ? "THANH_CONG" : "THAT_BAI",
                thoiGian = tx.ThoiGianGiaoDich ?? DateTime.UtcNow
            })
        };
        msg.Headers.Add("X-Internal-Key", internalApiKey);
        var resp = await client.SendAsync(msg);
        if (!resp.IsSuccessStatusCode)
            logger.LogWarning("Report Service trả về HTTP {Code} khi ghi nhận giao dịch #{TxId}",
                (int)resp.StatusCode, tx.MaGiaoDich);
        return resp.IsSuccessStatusCode;
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Không gửi được doanh thu giao dịch #{TxId} sang Report Service", tx.MaGiaoDich);
        return false;
    }
}

async Task<bool> TryNotifyPaymentResultAsync(
    IHttpClientFactory httpFactory, GiaoDichThanhToan tx, bool isSuccess, ILogger logger)
{
    try
    {
        var client = httpFactory.CreateClient("NotificationService");
        object payload = isSuccess
            ? new
            {
                loaiSuKien = "KET_QUA_THANH_TOAN",
                maNguoiNhan = tx.MaTaiKhoan,
                maThamChieu = tx.MaHoaDon,
                thamSo = new Dictionary<string, string>
                {
                    ["maHoaDon"] = tx.MaHoaDon.ToString(),
                    ["maGiaoDich"] = tx.MaGiaoDich.ToString(),
                    ["soTien"] = tx.SoTien.ToString("N0")
                }
            }
            : new
            {
                loaiSuKien = "THANH_TOAN_THAT_BAI",
                maNguoiNhan = tx.MaTaiKhoan,
                maThamChieu = tx.MaHoaDon,
                thamSo = new Dictionary<string, string>
                {
                    ["noiDung"] = $"Thanh toán hóa đơn #{tx.MaHoaDon} ({tx.SoTien:N0} VND) thất bại: {tx.GhiChuKetQua}. Vui lòng thử lại."
                }
            };

        using var msg = new HttpRequestMessage(HttpMethod.Post, "/notifications/events")
        {
            Content = JsonContent.Create(payload)
        };
        msg.Headers.Add("X-Internal-Key", internalApiKey);
        var resp = await client.SendAsync(msg);
        if (!resp.IsSuccessStatusCode)
            logger.LogWarning("Notification Service trả về HTTP {Code} khi thông báo giao dịch #{TxId}",
                (int)resp.StatusCode, tx.MaGiaoDich);
        return resp.IsSuccessStatusCode;
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Không gửi được thông báo giao dịch #{TxId} sang Notification Service", tx.MaGiaoDich);
        return false;
    }
}

async Task<(bool BillingOk, bool ReportOk, bool NotifyOk)> SyncSoaAfterOutcomeAsync(
    GiaoDichThanhToan tx,
    bool isSuccess,
    IHttpClientFactory httpFactory,
    ILogger logger)
{
    if (isSuccess)
    {
        var billingOk = await TryUpdateBillingInvoiceStatusAsync(
            httpFactory, tx.MaHoaDon, "DA_THANH_TOAN", tx.MaGiaoDich, tx.ThoiGianGiaoDich, logger);
        var reportOk = await TrySyncReportPaymentAsync(httpFactory, tx, isSuccess: true, logger);
        var notifyOk = await TryNotifyPaymentResultAsync(httpFactory, tx, isSuccess: true, logger);
        return (billingOk, reportOk, notifyOk);
    }
    else
    {
        var billingOk = await TryUpdateBillingInvoiceStatusAsync(
            httpFactory, tx.MaHoaDon, "THAT_BAI", tx.MaGiaoDich, null, logger);
        var reportOk = await TrySyncReportPaymentAsync(httpFactory, tx, isSuccess: false, logger);
        var notifyOk = await TryNotifyPaymentResultAsync(httpFactory, tx, isSuccess: false, logger);
        return (billingOk, reportOk, notifyOk);
    }
}

async Task<(GiaoDichThanhToan? Tx, IResult? Error)> CreateTransactionInternalAsync(
    CreatePaymentRequest req,
    HttpContext ctx,
    PaymentDbContext db,
    IHttpClientFactory httpFactory)
{
    if (req.MaHoaDon <= 0 || req.MaPhuongThuc <= 0)
        return (null, Results.Problem(statusCode: 400, title: "maHoaDon và maPhuongThuc phải lớn hơn 0"));

    var method = await db.PhuongThucThanhToans.AsNoTracking()
        .FirstOrDefaultAsync(x => x.MaPhuongThuc == req.MaPhuongThuc);
    if (method is null)
        return (null, Results.Problem(statusCode: 404, title: "Không tìm thấy phương thức thanh toán"));
    if (method.TrangThai != "HOAT_DONG")
        return (null, Results.Problem(statusCode: 400, title: $"Phương thức '{method.TenPhuongThuc}' hiện đang ngừng sử dụng"));

    var (invoice, err, code) = await FetchInvoiceAsync(httpFactory, req.MaHoaDon);
    if (invoice is null)
        return (null, Results.Problem(statusCode: code, title: err));

    if (!CanAccessAccount(ctx, invoice.MaTaiKhoan))
        return (null, Results.Problem(statusCode: 403, title: "Không có quyền thanh toán hóa đơn của tài khoản khác"));

    if (invoice.TrangThaiThanhToan == "DA_THANH_TOAN")
        return (null, Results.Problem(statusCode: 409, title: $"Hóa đơn {invoice.SoHoaDon} đã được thanh toán"));
    if (invoice.TrangThaiThanhToan == "DA_HUY")
        return (null, Results.Problem(statusCode: 409, title: $"Hóa đơn {invoice.SoHoaDon} đã bị hủy"));

    var now = DateTime.UtcNow;

    // Đóng các giao dịch CHO_XU_LY cũ của cùng hóa đơn để tránh tạo nhiều giao dịch treo song song
    var stalePending = await db.GiaoDichThanhToans
        .Where(x => x.MaHoaDon == invoice.MaHoaDon && x.TrangThai == "CHO_XU_LY")
        .ToListAsync();
    foreach (var oldTx in stalePending)
    {
        oldTx.TrangThai = oldTx.HanThanhToan.HasValue && oldTx.HanThanhToan.Value < now ? "HET_HAN" : "DA_HUY";
        oldTx.GhiChuKetQua ??= oldTx.TrangThai == "HET_HAN"
            ? "Giao dịch quá hạn thanh toán"
            : "Đã hủy do khách hàng tạo giao dịch thanh toán mới";
        oldTx.ThoiGianGiaoDich ??= now;
    }
    var tx = new GiaoDichThanhToan
    {
        MaThamChieuNoiBo = $"TX-{now:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
        MaHoaDon = invoice.MaHoaDon,
        SoHoaDon = invoice.SoHoaDon,
        MaPhienSac = invoice.MaPhienSac,
        MaTaiKhoan = invoice.MaTaiKhoan,
        MaTram = invoice.MaTram,
        KhuVuc = invoice.KhuVuc,
        MaTruSac = invoice.MaTruSac,
        MaPhuongThuc = method.MaPhuongThuc,
        TenPhuongThuc = method.TenPhuongThuc,
        SoTien = invoice.TongTien, // Khóa cứng theo hóa đơn từ Billing, không nhận từ client
        TrangThai = "CHO_XU_LY",
        GhiChu = req.GhiChu?.Trim(),
        ThoiGianTao = now
    };
    db.GiaoDichThanhToans.Add(tx);
    await db.SaveChangesAsync();

    tx.MaThamChieuNoiBo = $"TX-{now:yyyyMMdd}-{tx.MaGiaoDich:D6}";
    await db.SaveChangesAsync();

    return (tx, null);
}

async Task<(object ResultPayload, bool IsSuccess)> ExecuteProcessTransactionAsync(
    GiaoDichThanhToan tx,
    ProcessPaymentRequest? req,
    PaymentDbContext db,
    IHttpClientFactory httpFactory,
    ILogger logger)
{
    var requestedOutcome = (req?.GiaLapKetQua ?? "").Trim().ToUpperInvariant();
    var cardOrWallet = (req?.MaTheHoacVi ?? "").Trim();

    var shouldFail = requestedOutcome == "THAT_BAI" || cardOrWallet.EndsWith("0000", StringComparison.Ordinal);
    var now = DateTime.UtcNow;

    if (shouldFail)
    {
        tx.TrangThai = "THAT_BAI";
        tx.MaThamChieuCong = $"GW-FAIL-{now:yyyyMMddHHmmss}-{tx.MaGiaoDich}";
        tx.GhiChuKetQua = string.IsNullOrWhiteSpace(req?.LyDoThatBai)
            ? "Cổng thanh toán từ chối giao dịch (tài khoản/thẻ không đủ số dư hoặc bị từ chối)"
            : req.LyDoThatBai.Trim();
        tx.ThoiGianGiaoDich = now;
        await db.SaveChangesAsync();

        var (billingOk, reportOk, notifyOk) = await SyncSoaAfterOutcomeAsync(tx, isSuccess: false, httpFactory, logger);
        return (new
        {
            giaoDich = ToPaymentDto(tx),
            daCapNhatHoaDon = billingOk,
            daDongBoBaoCao = reportOk,
            daGuiThongBao = notifyOk
        }, false);
    }

    tx.TrangThai = "THANH_CONG";
    tx.MaThamChieuCong = $"GW-{now:yyyyMMddHHmmss}-{tx.MaGiaoDich:D6}";
    tx.GhiChuKetQua = "Thanh toán thành công qua cổng thanh toán";
    tx.ThoiGianGiaoDich = now;
    await db.SaveChangesAsync();

    var syncOk = await SyncSoaAfterOutcomeAsync(tx, isSuccess: true, httpFactory, logger);
    return (new
    {
        giaoDich = ToPaymentDto(tx),
        daCapNhatHoaDon = syncOk.BillingOk,
        daDongBoBaoCao = syncOk.ReportOk,
        daGuiThongBao = syncOk.NotifyOk
    }, true);
}

static void EnsurePaymentSchemaUpToDate(PaymentDbContext db)
{
    var conn = db.Database.GetDbConnection();
    conn.Open();
    try
    {
        var existingCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA table_info('giao_dich_thanh_toan');";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                existingCols.Add(reader.GetString(1));
        }

        (string Name, string SqlType)[] needed =
        [
            ("nha_cung_cap_cong", "TEXT"),
            ("ma_ngan_hang", "TEXT"),
            ("ten_ngan_hang", "TEXT"),
            ("qr_payload", "TEXT"),
            ("checkout_url", "TEXT"),
            ("han_thanh_toan", "TEXT")
        ];

        foreach (var (col, sqlType) in needed)
        {
            if (existingCols.Contains(col)) continue;
            using var alter = conn.CreateCommand();
            alter.CommandText = $"ALTER TABLE giao_dich_thanh_toan ADD COLUMN {col} {sqlType};";
            alter.ExecuteNonQuery();
        }
    }
    finally
    {
        conn.Close();
    }
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
    db.Database.EnsureCreated();
    EnsurePaymentSchemaUpToDate(db);
}

app.UseEvChargeDefaults();

var payments = app.MapGroup("/payments");

payments.MapGet("/ping", () => Results.Ok(new { service = "EVCharge.Payment", owner = "Phi" })).AllowAnonymous();
payments.MapGet("/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
        Results.Ok(new { service = "EVCharge.Payment", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
    .RequireAuthorization();

// ================= PHƯƠNG THỨC THANH TOÁN =================

// 1. AddPaymentMethod: POST /payments/methods (QUAN_TRI, NHAN_VIEN)
payments.MapPost("/methods", async (HttpContext ctx, AddPaymentMethodRequest req, PaymentDbContext db) =>
{
    if (!IsStaffOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên hoặc nhân viên được thêm phương thức thanh toán");

    var maCode = (req.MaCode ?? "").Trim().ToUpperInvariant();
    if (string.IsNullOrWhiteSpace(maCode) || string.IsNullOrWhiteSpace(req.TenPhuongThuc))
        return Results.Problem(statusCode: 400, title: "maCode và tenPhuongThuc không được để trống");

    var loai = NormalizeMethodType(req.LoaiPhuongThuc);
    if (string.IsNullOrEmpty(loai))
        return Results.Problem(statusCode: 400, title: "loaiPhuongThuc phải là VI_DIEN_TU, CHUYEN_KHOAN_QR, THE_NGAN_HANG hoặc TIEN_MAT");

    if (await db.PhuongThucThanhToans.AnyAsync(x => x.MaCode == maCode))
        return Results.Problem(statusCode: 409, title: $"Mã phương thức '{maCode}' đã tồn tại");

    var now = DateTime.UtcNow;
    var entity = new PhuongThucThanhToan
    {
        MaCode = maCode,
        TenPhuongThuc = req.TenPhuongThuc.Trim(),
        LoaiPhuongThuc = loai,
        MoTa = req.MoTa?.Trim(),
        TrangThai = "HOAT_DONG",
        NgayTao = now,
        NgayCapNhat = now
    };
    db.PhuongThucThanhToans.Add(entity);
    await db.SaveChangesAsync();

    return Results.Created($"/payments/methods/{entity.MaPhuongThuc}", ToMethodDto(entity));
}).RequireAuthorization();

// 2. UpdatePaymentMethod: PUT /payments/methods/{maPhuongThuc} (QUAN_TRI, NHAN_VIEN)
payments.MapPut("/methods/{maPhuongThuc:long}", async (
    HttpContext ctx, long maPhuongThuc, UpdatePaymentMethodRequest req, PaymentDbContext db) =>
{
    if (!IsStaffOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên hoặc nhân viên được cập nhật phương thức thanh toán");

    var entity = await db.PhuongThucThanhToans.FirstOrDefaultAsync(x => x.MaPhuongThuc == maPhuongThuc);
    if (entity is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy phương thức thanh toán");

    if (string.IsNullOrWhiteSpace(req.TenPhuongThuc))
        return Results.Problem(statusCode: 400, title: "tenPhuongThuc không được để trống");

    var loai = NormalizeMethodType(req.LoaiPhuongThuc);
    if (string.IsNullOrEmpty(loai))
        return Results.Problem(statusCode: 400, title: "loaiPhuongThuc phải là VI_DIEN_TU, CHUYEN_KHOAN_QR, THE_NGAN_HANG hoặc TIEN_MAT");

    entity.TenPhuongThuc = req.TenPhuongThuc.Trim();
    entity.LoaiPhuongThuc = loai;
    entity.MoTa = req.MoTa?.Trim();
    entity.NgayCapNhat = DateTime.UtcNow;

    await db.SaveChangesAsync();
    return Results.Ok(ToMethodDto(entity));
}).RequireAuthorization();

// 3. UpdatePaymentMethodStatus: PATCH /payments/methods/{maPhuongThuc}/status (QUAN_TRI, NHAN_VIEN)
payments.MapPatch("/methods/{maPhuongThuc:long}/status", async (
    HttpContext ctx, long maPhuongThuc, UpdatePaymentMethodStatusRequest req, PaymentDbContext db) =>
{
    if (!IsStaffOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên hoặc nhân viên được đổi trạng thái phương thức thanh toán");

    var status = (req.TrangThai ?? "").Trim().ToUpperInvariant();
    if (status is not ("HOAT_DONG" or "NGUNG_SU_DUNG"))
        return Results.Problem(statusCode: 400, title: "trangThai phải là HOAT_DONG hoặc NGUNG_SU_DUNG");

    var entity = await db.PhuongThucThanhToans.FirstOrDefaultAsync(x => x.MaPhuongThuc == maPhuongThuc);
    if (entity is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy phương thức thanh toán");

    entity.TrangThai = status;
    entity.NgayCapNhat = DateTime.UtcNow;
    await db.SaveChangesAsync();

    return Results.Ok(ToMethodDto(entity));
}).RequireAuthorization();

// 4. ListPaymentMethods: GET /payments/methods (Đã đăng nhập)
payments.MapGet("/methods", async (
    HttpContext ctx, string? trangThai, bool? tatCa, PaymentDbContext db) =>
{
    var q = db.PhuongThucThanhToans.AsNoTracking().AsQueryable();

    if (!IsStaffOrAdmin(ctx))
    {
        q = q.Where(x => x.TrangThai == "HOAT_DONG");
    }
    else if (tatCa != true)
    {
        if (!string.IsNullOrWhiteSpace(trangThai))
        {
            var st = trangThai.Trim().ToUpperInvariant();
            q = q.Where(x => x.TrangThai == st);
        }
    }

    var rows = await q.OrderBy(x => x.MaPhuongThuc).ToListAsync();
    return Results.Ok(rows.Select(ToMethodDto).ToList());
}).RequireAuthorization();

// 5. GetPaymentMethod: GET /payments/methods/{maPhuongThuc} (Đã đăng nhập)
payments.MapGet("/methods/{maPhuongThuc:long}", async (long maPhuongThuc, PaymentDbContext db) =>
{
    var entity = await db.PhuongThucThanhToans.AsNoTracking()
        .FirstOrDefaultAsync(x => x.MaPhuongThuc == maPhuongThuc);
    return entity is null
        ? Results.Problem(statusCode: 404, title: "Không tìm thấy phương thức thanh toán")
        : Results.Ok(ToMethodDto(entity));
}).RequireAuthorization();

// ================= CỔNG THANH TOÁN VNPAY SANDBOX THẬT (CHUẨN 2.1.0 TỪ WEBMVC) =================

// A. Tạo URL redirect sang cổng VNPay Sandbox (https://sandbox.vnpaytest.vn/paymentv2/vpcpay.html)
//    Số tiền khóa cứng theo hóa đơn Billing; bỏ trống vnp_BankCode để người dùng tự chọn ngân hàng trên trang VNPay.
//    POST /payments/vnpay/create-url
payments.MapPost("/vnpay/create-url", async (
    HttpContext ctx,
    CreateVnPayUrlRequest req,
    PaymentDbContext db,
    IHttpClientFactory httpFactory,
    IVnPayService vnPay,
    IConfiguration config,
    CancellationToken ct) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    if (req.MaHoaDon <= 0)
        return Results.Problem(statusCode: 400, title: "maHoaDon phải lớn hơn 0");

    var tmnCode = config["VnPay:TmnCode"];
    var hashSecret = config["VnPay:HashSecret"];
    if (string.IsNullOrWhiteSpace(tmnCode) || string.IsNullOrWhiteSpace(hashSecret))
        return Results.Problem(statusCode: 500, title: "Chưa cấu hình VnPay:TmnCode / VnPay:HashSecret trong appsettings.json");

    var vnpayMethod = await db.PhuongThucThanhToans.AsNoTracking()
        .FirstOrDefaultAsync(x => x.MaCode == "VNPAY_QR", ct);
    if (vnpayMethod is null)
        return Results.Problem(statusCode: 404, title: "Chưa cấu hình phương thức VNPAY_QR trong hệ thống");
    if (vnpayMethod.TrangThai != "HOAT_DONG")
        return Results.Problem(statusCode: 400, title: "Phương thức VNPAY_QR hiện đang ngừng sử dụng");

    var (tx, err) = await CreateTransactionInternalAsync(
        new CreatePaymentRequest(req.MaHoaDon, vnpayMethod.MaPhuongThuc, req.GhiChu),
        ctx, db, httpFactory);
    if (err is not null) return err;

    var returnUrl = string.IsNullOrWhiteSpace(req.ReturnUrl)
        ? (config["VnPay:DefaultReturnUrl"] ?? "http://localhost:5200/vnpay-return")
        : req.ReturnUrl.Trim();

    var paymentUrl = vnPay.CreatePaymentUrl(
        tx!.MaThamChieuNoiBo,
        $"Thanh toan hoa don {tx.SoHoaDon}",
        tx.SoTien,
        ctx,
        returnUrl);

    tx.NhaCungCapCong = "VNPAY_SANDBOX";
    tx.CheckoutUrl = paymentUrl;
    tx.HanThanhToan = DateTime.UtcNow.AddMinutes(15);
    tx.GhiChuKetQua = "Đã tạo liên kết thanh toán VNPay Sandbox, chờ khách hàng chọn ngân hàng & xác nhận trên cổng VNPay";
    await db.SaveChangesAsync(ct);

    return Results.Created($"/payments/{tx.MaGiaoDich}", new
    {
        giaoDich = ToPaymentDto(tx),
        paymentUrl,
        soTienKhoaCung = true
    });
}).AllowAnonymous();

// B. Xử lý kết quả trả về từ VNPay Sandbox (kiểm tra chữ ký HMAC-SHA512 vnp_SecureHash)
//    GET /payments/vnpay/callback?vnp_...
payments.MapGet("/vnpay/callback", async (
    HttpContext ctx,
    PaymentDbContext db,
    IVnPayService vnPay,
    IHttpClientFactory httpFactory,
    ILoggerFactory loggerFactory,
    CancellationToken ct) =>
{
    var cb = vnPay.ProcessCallback(ctx.Request.Query);
    if (!cb.IsValidSignature)
    {
        return Results.Json(new
        {
            isValidSignature = false,
            isSuccess = false,
            daXuLyTruocDo = false,
            responseCode = cb.ResponseCode,
            transactionId = cb.TransactionId,
            message = cb.Message,
            giaoDich = (PaymentDto?)null,
            daCapNhatHoaDon = false,
            daDongBoBaoCao = false,
            daGuiThongBao = false
        }, statusCode: 400);
    }

    if (string.IsNullOrWhiteSpace(cb.TxnRef))
        return Results.Problem(statusCode: 400, title: "Thiếu vnp_TxnRef trong dữ liệu trả về từ VNPay");

    var tx = await db.GiaoDichThanhToans.FirstOrDefaultAsync(x => x.MaThamChieuNoiBo == cb.TxnRef, ct);
    if (tx is null)
        return Results.Problem(statusCode: 404, title: $"Không tìm thấy giao dịch '{cb.TxnRef}'");

    var expectedAmountTimes100 = (long)decimal.Truncate(tx.SoTien * 100);
    if (cb.AmountVndTimes100.HasValue && cb.AmountVndTimes100.Value != expectedAmountTimes100)
        return Results.Problem(statusCode: 400, title: "Số tiền VNPay trả về không khớp với hóa đơn đã khóa cứng");

    // Idempotency: nếu người dùng F5 trang ReturnUrl hoặc callback gọi lại khi đã THANH_CONG thì không cộng trùng
    if (tx.TrangThai == "THANH_CONG")
    {
        return Results.Ok(new
        {
            isValidSignature = true,
            isSuccess = true,
            daXuLyTruocDo = true,
            responseCode = cb.ResponseCode,
            transactionId = tx.MaThamChieuCong ?? cb.TransactionId,
            message = "Giao dịch đã được thanh toán thành công trước đó.",
            giaoDich = ToPaymentDto(tx),
            daCapNhatHoaDon = true,
            daDongBoBaoCao = true,
            daGuiThongBao = true
        });
    }

    var logger = loggerFactory.CreateLogger("Payment.VnPayCallback");
    tx.TrangThai = cb.IsSuccess ? "THANH_CONG" : "THAT_BAI";
    if (!string.IsNullOrWhiteSpace(cb.TransactionId))
        tx.MaThamChieuCong = cb.TransactionId;
    if (!string.IsNullOrWhiteSpace(cb.BankCode))
        tx.MaNganHang = cb.BankCode;
    tx.GhiChuKetQua = cb.Message;
    tx.ThoiGianGiaoDich = DateTime.UtcNow;
    await db.SaveChangesAsync(ct);

    var (billingOk, reportOk, notifyOk) = await SyncSoaAfterOutcomeAsync(tx, cb.IsSuccess, httpFactory, logger);

    return Results.Ok(new
    {
        isValidSignature = true,
        isSuccess = cb.IsSuccess,
        daXuLyTruocDo = false,
        responseCode = cb.ResponseCode,
        transactionId = cb.TransactionId,
        message = cb.Message,
        giaoDich = ToPaymentDto(tx),
        daCapNhatHoaDon = billingOk,
        daDongBoBaoCao = reportOk,
        daGuiThongBao = notifyOk
    });
}).AllowAnonymous();

// ================= GIAO DỊCH THANH TOÁN =================

// 6. CreatePayment: POST /payments
payments.MapPost("/", async (
    HttpContext ctx,
    CreatePaymentRequest req,
    PaymentDbContext db,
    IHttpClientFactory httpFactory) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    var (tx, err) = await CreateTransactionInternalAsync(req, ctx, db, httpFactory);
    if (err is not null) return err;

    return Results.Created($"/payments/{tx!.MaGiaoDich}", ToPaymentDto(tx));
}).AllowAnonymous();

// 7. ProcessPayment: POST /payments/{maGiaoDich}/process
payments.MapPost("/{maGiaoDich:long}/process", async (
    HttpContext ctx,
    long maGiaoDich,
    ProcessPaymentRequest? req,
    PaymentDbContext db,
    IHttpClientFactory httpFactory,
    ILoggerFactory loggerFactory) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    var tx = await db.GiaoDichThanhToans.FirstOrDefaultAsync(x => x.MaGiaoDich == maGiaoDich);
    if (tx is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy giao dịch");

    if (!CanAccessAccount(ctx, tx.MaTaiKhoan))
        return Results.Problem(statusCode: 403, title: "Không có quyền xử lý giao dịch của tài khoản khác");

    if (tx.TrangThai != "CHO_XU_LY")
        return Results.Problem(statusCode: 409, title: $"Giao dịch #{maGiaoDich} đã được xử lý với trạng thái {tx.TrangThai}");

    var logger = loggerFactory.CreateLogger("Payment");
    var (payload, _) = await ExecuteProcessTransactionAsync(tx, req, db, httpFactory, logger);
    return Results.Ok(payload);
}).AllowAnonymous();

// 8. PayInvoice (Tạo giao dịch + xử lý thanh toán ngay trong 1 bước): POST /payments/pay
payments.MapPost("/pay", async (
    HttpContext ctx,
    PayInvoiceRequest req,
    PaymentDbContext db,
    IHttpClientFactory httpFactory,
    ILoggerFactory loggerFactory) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    var (tx, err) = await CreateTransactionInternalAsync(
        new CreatePaymentRequest(req.MaHoaDon, req.MaPhuongThuc, req.GhiChu),
        ctx, db, httpFactory);
    if (err is not null) return err;

    var logger = loggerFactory.CreateLogger("Payment");
    var (payload, _) = await ExecuteProcessTransactionAsync(
        tx!,
        new ProcessPaymentRequest(req.GiaLapKetQua, req.MaTheHoacVi, req.LyDoThatBai),
        db, httpFactory, logger);

    return Results.Ok(payload);
}).AllowAnonymous();

// 9. UpdatePaymentStatus: PATCH /payments/{maGiaoDich}/status (Nội bộ / Admin / Nhân viên)
payments.MapPatch("/{maGiaoDich:long}/status", async (
    HttpContext ctx,
    long maGiaoDich,
    UpdatePaymentStatusRequest req,
    PaymentDbContext db,
    IHttpClientFactory httpFactory,
    ILoggerFactory loggerFactory) =>
{
    if (!IsInternal(ctx) && !IsStaffOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ nội bộ, nhân viên hoặc quản trị viên được cập nhật trạng thái giao dịch");

    var status = (req.TrangThai ?? "").Trim().ToUpperInvariant();
    if (status is not ("CHO_XU_LY" or "THANH_CONG" or "THAT_BAI" or "DA_HOAN_TIEN"))
        return Results.Problem(statusCode: 400, title: "trangThai phải là CHO_XU_LY, THANH_CONG, THAT_BAI hoặc DA_HOAN_TIEN");

    var tx = await db.GiaoDichThanhToans.FirstOrDefaultAsync(x => x.MaGiaoDich == maGiaoDich);
    if (tx is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy giao dịch");

    var prevStatus = tx.TrangThai;
    tx.TrangThai = status;
    if (!string.IsNullOrWhiteSpace(req.MaThamChieuCong))
        tx.MaThamChieuCong = req.MaThamChieuCong.Trim();
    if (!string.IsNullOrWhiteSpace(req.GhiChuKetQua))
        tx.GhiChuKetQua = req.GhiChuKetQua.Trim();
    if (status is "THANH_CONG" or "THAT_BAI")
        tx.ThoiGianGiaoDich ??= DateTime.UtcNow;

    await db.SaveChangesAsync();

    var logger = loggerFactory.CreateLogger("Payment");
    if (status == "THANH_CONG" && prevStatus != "THANH_CONG")
    {
        await SyncSoaAfterOutcomeAsync(tx, isSuccess: true, httpFactory, logger);
    }
    else if (status == "THAT_BAI" && prevStatus != "THAT_BAI")
    {
        await SyncSoaAfterOutcomeAsync(tx, isSuccess: false, httpFactory, logger);
    }

    return Results.Ok(ToPaymentDto(tx));
}).AllowAnonymous();

// 10. GetPayment: GET /payments/{maGiaoDich}
payments.MapGet("/{maGiaoDich:long}", async (
    HttpContext ctx, long maGiaoDich, PaymentDbContext db) =>
{
    if (!IsInternal(ctx) && ctx.User.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    var tx = await db.GiaoDichThanhToans.AsNoTracking()
        .FirstOrDefaultAsync(x => x.MaGiaoDich == maGiaoDich);
    if (tx is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy giao dịch");

    if (!CanAccessAccount(ctx, tx.MaTaiKhoan))
        return Results.Problem(statusCode: 403, title: "Không có quyền xem giao dịch của tài khoản khác");

    return Results.Ok(ToPaymentDto(tx));
}).AllowAnonymous();

// 11. ListPayments: GET /payments (Khách hàng xem của mình; Nhân viên / Quản trị viên tra cứu toàn bộ)
payments.MapGet("/", async (
    HttpContext ctx,
    long? maTaiKhoan,
    long? maHoaDon,
    long? maTram,
    string? trangThai,
    DateOnly? tuNgay,
    DateOnly? denNgay,
    int? page,
    int? pageSize,
    PaymentDbContext db) =>
{
    var callerId = ctx.User.GetAccountId();
    var isStaffOrAdmin = IsStaffOrAdmin(ctx);

    long? targetAccount = maTaiKhoan;
    if (!isStaffOrAdmin)
    {
        if (callerId is null) return Results.Unauthorized();
        if (targetAccount.HasValue && targetAccount.Value != callerId.Value)
            return Results.Problem(statusCode: 403, title: "Khách hàng chỉ được xem giao dịch của chính mình");
        targetAccount = callerId.Value;
    }

    var p = page is > 0 ? page.Value : 1;
    var ps = pageSize is > 0 and <= 100 ? pageSize.Value : 20;

    var q = db.GiaoDichThanhToans.AsNoTracking().AsQueryable();
    if (targetAccount.HasValue) q = q.Where(x => x.MaTaiKhoan == targetAccount.Value);
    if (maHoaDon.HasValue) q = q.Where(x => x.MaHoaDon == maHoaDon.Value);
    if (maTram.HasValue) q = q.Where(x => x.MaTram == maTram.Value);
    if (!string.IsNullOrWhiteSpace(trangThai))
    {
        var st = trangThai.Trim().ToUpperInvariant();
        q = q.Where(x => x.TrangThai == st);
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
        .ThenByDescending(x => x.MaGiaoDich)
        .Skip((p - 1) * ps)
        .Take(ps)
        .ToListAsync();

    return Results.Ok(new { items = rows.Select(ToPaymentDto).ToList(), page = p, pageSize = ps, total });
}).RequireAuthorization();

app.Run();
