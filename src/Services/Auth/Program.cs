using System.Net.Http.Json;
using EVCharge.Auth;
using EVCharge.Auth.Data;
using EVCharge.Auth.Services;
using EVCharge.Shared;
using EVCharge.Shared.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

// Dịch vụ: Xác thực và Phân quyền  |  Cổng: 5101  |  Người phụ trách: Trọng
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

builder.Services.AddDbContext<AuthDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Auth") ?? "Data Source=evcharge_auth.db"));
builder.Services.AddSingleton<TokenService>();
builder.Services.AddScoped<IPasswordHasher<TaiKhoan>, PasswordHasher<TaiKhoan>>();
builder.Services.AddHttpClient("UserService", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:UserUrl"] ?? "http://localhost:5102");
    c.Timeout = TimeSpan.FromSeconds(5);
});
builder.Services.AddHttpClient("NotificationService", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:NotificationUrl"] ?? "http://localhost:5111");
    c.Timeout = TimeSpan.FromSeconds(5);
});

var app = builder.Build();

var internalApiKey = app.Configuration["InternalAuth:ApiKey"] ?? "EVCHARGE_INTERNAL_DEV_KEY";

bool IsInternalOrAdmin(HttpContext ctx)
{
    if (ctx.Request.Headers.TryGetValue("X-Internal-Key", out var k) && k == internalApiKey)
        return true;
    return ctx.User.Identity?.IsAuthenticated == true && ctx.User.IsInRole(Roles.QuanTri);
}

// Khởi tạo CSDL & dữ liệu mẫu cho môi trường phát triển.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
    db.Database.EnsureCreated();
    // Bổ sung bảng ma_xac_nhan nếu chạy trên file .db cũ từ bản khung trước đó
    db.Database.ExecuteSqlRaw("""
        CREATE TABLE IF NOT EXISTS ma_xac_nhan (
            ma_xac_nhan INTEGER PRIMARY KEY AUTOINCREMENT,
            ma_otp TEXT NOT NULL,
            muc_dich TEXT NOT NULL,
            thoi_han TEXT NOT NULL,
            da_su_dung INTEGER NOT NULL DEFAULT 0,
            ma_tai_khoan INTEGER NOT NULL,
            FOREIGN KEY (ma_tai_khoan) REFERENCES tai_khoan(ma_tai_khoan)
        );
        """);

    if (app.Environment.IsDevelopment())
    {
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<TaiKhoan>>();
        if (!db.TaiKhoans.Any(x => x.MaVaiTro == AuthDbContext.RoleQuanTri))
        {
            var admin = new TaiKhoan { Email = "admin@evcharge.local", SoDienThoai = "0900000001", MaVaiTro = AuthDbContext.RoleQuanTri };
            admin.MatKhauBam = hasher.HashPassword(admin, "Admin@12345");
            db.TaiKhoans.Add(admin);
        }
        if (!db.TaiKhoans.Any(x => x.MaVaiTro == AuthDbContext.RoleNhanVien))
        {
            var staff = new TaiKhoan { Email = "staff@evcharge.local", SoDienThoai = "0900000002", MaVaiTro = AuthDbContext.RoleNhanVien };
            staff.MatKhauBam = hasher.HashPassword(staff, "Staff@12345");
            db.TaiKhoans.Add(staff);
        }
        if (!db.TaiKhoans.Any(x => x.Email == "customer@evcharge.local"))
        {
            var customer = new TaiKhoan { Email = "customer@evcharge.local", SoDienThoai = "0900000003", MaVaiTro = AuthDbContext.RoleKhachHang };
            customer.MatKhauBam = hasher.HashPassword(customer, "Customer@12345");
            db.TaiKhoans.Add(customer);
        }
        db.SaveChanges();
    }
}

app.UseEvChargeDefaults();

var auth = app.MapGroup("/auth");

// 1. POST /auth/register (Ẩn danh)
auth.MapPost("/register", async (
    RegisterRequest req,
    AuthDbContext db,
    IPasswordHasher<TaiKhoan> hasher,
    IHttpClientFactory httpFactory,
    ILoggerFactory loggerFactory) =>
{
    if (string.IsNullOrWhiteSpace(req.HoTen))
        return Results.Problem(statusCode: 400, title: "Họ tên không được để trống");
    if (string.IsNullOrWhiteSpace(req.Email) || !req.Email.Contains('@'))
        return Results.Problem(statusCode: 400, title: "Email không hợp lệ");
    if (string.IsNullOrWhiteSpace(req.MatKhau) || req.MatKhau.Length < 8)
        return Results.Problem(statusCode: 400, title: "Mật khẩu tối thiểu 8 ký tự");

    var email = req.Email.Trim().ToLowerInvariant();
    var phone = string.IsNullOrWhiteSpace(req.SoDienThoai) ? null : req.SoDienThoai.Trim();

    if (await db.TaiKhoans.AnyAsync(x => x.Email == email || (phone != null && x.SoDienThoai == phone)))
        return Results.Problem(statusCode: 409, title: "Email hoặc số điện thoại đã tồn tại");

    var acc = new TaiKhoan
    {
        Email = email,
        SoDienThoai = phone,
        MaVaiTro = AuthDbContext.RoleKhachHang
    };
    acc.MatKhauBam = hasher.HashPassword(acc, req.MatKhau);
    db.TaiKhoans.Add(acc);
    await db.SaveChangesAsync();

    // Đồng bộ tạo hồ sơ ban đầu sang Dịch vụ Người dùng và Phương tiện (best-effort)
    try
    {
        var client = httpFactory.CreateClient("UserService");
        using var msg = new HttpRequestMessage(HttpMethod.Put, $"/users/{acc.MaTaiKhoan}/profile")
        {
            Content = JsonContent.Create(new
            {
                hoTen = req.HoTen.Trim(),
                email = acc.Email,
                soDienThoai = acc.SoDienThoai
            })
        };
        msg.Headers.Add("X-Internal-Key", internalApiKey);
        await client.SendAsync(msg);
    }
    catch (Exception ex)
    {
        loggerFactory.CreateLogger("Auth").LogWarning(ex, "Không thể đồng bộ tạo hồ sơ sang User Service cho tài khoản {Id}", acc.MaTaiKhoan);
    }

    return Results.Created($"/auth/accounts/{acc.MaTaiKhoan}", new { maTaiKhoan = acc.MaTaiKhoan, vaiTro = Roles.KhachHang });
}).AllowAnonymous();

// 2. POST /auth/login (Ẩn danh)
auth.MapPost("/login", async (
    LoginRequest req,
    AuthDbContext db,
    IPasswordHasher<TaiKhoan> hasher,
    TokenService tokens,
    IOptions<JwtOptions> jwt) =>
{
    var raw = (req.TenDangNhap ?? "").Trim();
    var key = raw.ToLowerInvariant();
    var acc = await db.TaiKhoans.Include(x => x.VaiTro)
        .FirstOrDefaultAsync(x => x.Email == key || (raw != "" && x.SoDienThoai == raw));

    if (acc is null || hasher.VerifyHashedPassword(acc, acc.MatKhauBam, req.MatKhau ?? "") == PasswordVerificationResult.Failed)
        return Results.Problem(statusCode: 401, title: "Sai tên đăng nhập hoặc mật khẩu");
    if (acc.TrangThai == "BI_KHOA")
        return Results.Problem(statusCode: 403, title: "Tài khoản bị khóa", detail: "Tài khoản đã bị khóa, vui lòng liên hệ quản trị viên.");

    var role = acc.VaiTro!.TenVaiTro;
    var (access, expires) = tokens.CreateAccessToken(acc.MaTaiKhoan, role);
    var refresh = TokenService.NewRefreshToken();

    db.PhienDangNhaps.Add(new PhienDangNhap
    {
        RefreshToken = refresh,
        ThoiGianTao = DateTime.UtcNow,
        ThoiHan = DateTime.UtcNow.AddDays(jwt.Value.RefreshDays),
        MaTaiKhoan = acc.MaTaiKhoan
    });
    await db.SaveChangesAsync();

    return Results.Ok(new { accessToken = access, refreshToken = refresh, hetHanLuc = expires, vaiTro = role });
}).AllowAnonymous();

// POST /auth/refresh (Ẩn danh — làm mới token có xoay vòng refresh token)
auth.MapPost("/refresh", async (
    RefreshTokenRequest req,
    AuthDbContext db,
    TokenService tokens,
    IOptions<JwtOptions> jwt) =>
{
    var session = await db.PhienDangNhaps.FirstOrDefaultAsync(x => x.RefreshToken == req.RefreshToken);
    if (session is null || session.DaThuHoi || session.ThoiHan <= DateTime.UtcNow)
        return Results.Problem(statusCode: 401, title: "Refresh token không hợp lệ hoặc đã hết hạn");

    var acc = await db.TaiKhoans.Include(x => x.VaiTro).FirstOrDefaultAsync(x => x.MaTaiKhoan == session.MaTaiKhoan);
    if (acc is null || acc.TrangThai == "BI_KHOA")
        return Results.Problem(statusCode: 403, title: "Tài khoản bị khóa hoặc không tồn tại");

    session.DaThuHoi = true;
    var role = acc.VaiTro!.TenVaiTro;
    var (access, expires) = tokens.CreateAccessToken(acc.MaTaiKhoan, role);
    var newRefresh = TokenService.NewRefreshToken();

    db.PhienDangNhaps.Add(new PhienDangNhap
    {
        RefreshToken = newRefresh,
        ThoiGianTao = DateTime.UtcNow,
        ThoiHan = DateTime.UtcNow.AddDays(jwt.Value.RefreshDays),
        MaTaiKhoan = acc.MaTaiKhoan
    });
    await db.SaveChangesAsync();

    return Results.Ok(new { accessToken = access, refreshToken = newRefresh, hetHanLuc = expires, vaiTro = role });
}).AllowAnonymous();

// 3. POST /auth/logout (Đã đăng nhập)
auth.MapPost("/logout", async (LogoutRequest req, AuthDbContext db, System.Security.Claims.ClaimsPrincipal user) =>
{
    var uid = user.GetAccountId();
    var s = await db.PhienDangNhaps.FirstOrDefaultAsync(x => x.RefreshToken == req.RefreshToken && (uid == null || x.MaTaiKhoan == uid));
    if (s is not null)
    {
        s.DaThuHoi = true;
        await db.SaveChangesAsync();
    }
    return Results.NoContent();
}).RequireAuthorization();

// 4. POST /auth/validate-token (Nội bộ)
auth.MapPost("/validate-token", async (HttpContext ctx, ValidateTokenRequest req, TokenService tokens, AuthDbContext db) =>
{
    if (!IsInternalOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ dịch vụ nội bộ hoặc quản trị viên được phép kiểm tra");

    var (valid, maTaiKhoan, vaiTro) = await tokens.ValidateAccessTokenAsync(req.Token);
    if (!valid || maTaiKhoan is null)
        return Results.Ok(new { hopLe = false, maTaiKhoan = (long?)null, vaiTro = (string?)null });

    var acc = await db.TaiKhoans.Include(x => x.VaiTro).FirstOrDefaultAsync(x => x.MaTaiKhoan == maTaiKhoan.Value);
    if (acc is null || acc.TrangThai == "BI_KHOA")
        return Results.Ok(new { hopLe = false, maTaiKhoan = (long?)null, vaiTro = (string?)null });

    return Results.Ok(new { hopLe = true, maTaiKhoan = acc.MaTaiKhoan, vaiTro = acc.VaiTro?.TenVaiTro ?? vaiTro });
}).AllowAnonymous();

// 5. PUT /auth/password (Đã đăng nhập — đổi mật khẩu & thu hồi mọi phiên)
auth.MapPut("/password", async (
    ChangePasswordRequest req,
    System.Security.Claims.ClaimsPrincipal user,
    AuthDbContext db,
    IPasswordHasher<TaiKhoan> hasher) =>
{
    var uid = user.GetAccountId();
    if (uid is null) return Results.Unauthorized();

    if (string.IsNullOrWhiteSpace(req.MatKhauMoi) || req.MatKhauMoi.Length < 8)
        return Results.Problem(statusCode: 400, title: "Mật khẩu mới tối thiểu 8 ký tự");

    var acc = await db.TaiKhoans.FirstOrDefaultAsync(x => x.MaTaiKhoan == uid.Value);
    if (acc is null) return Results.NotFound();

    if (hasher.VerifyHashedPassword(acc, acc.MatKhauBam, req.MatKhauCu ?? "") == PasswordVerificationResult.Failed)
        return Results.Problem(statusCode: 401, title: "Mật khẩu hiện tại không đúng");

    acc.MatKhauBam = hasher.HashPassword(acc, req.MatKhauMoi);

    var sessions = await db.PhienDangNhaps.Where(x => x.MaTaiKhoan == acc.MaTaiKhoan && !x.DaThuHoi).ToListAsync();
    foreach (var s in sessions) s.DaThuHoi = true;

    await db.SaveChangesAsync();
    return Results.NoContent();
}).RequireAuthorization();

// 6. POST /auth/password/reset (Ẩn danh — 2 bước trên cùng đường dẫn)
auth.MapPost("/password/reset", async (
    ResetPasswordRequest req,
    AuthDbContext db,
    IPasswordHasher<TaiKhoan> hasher,
    IHttpClientFactory httpFactory,
    IWebHostEnvironment env,
    ILoggerFactory loggerFactory) =>
{
    var raw = (req.TenDangNhap ?? "").Trim();
    var key = raw.ToLowerInvariant();
    if (string.IsNullOrEmpty(raw))
        return Results.Problem(statusCode: 400, title: "Vui lòng nhập email hoặc số điện thoại");

    var acc = await db.TaiKhoans.FirstOrDefaultAsync(x => x.Email == key || x.SoDienThoai == raw);

    // Bước 1: chưa có maXacNhan -> sinh mã OTP và gửi qua Notification Service
    if (string.IsNullOrWhiteSpace(req.MaXacNhan))
    {
        string? devOtp = null;
        if (acc is not null)
        {
            var otp = TokenService.NewOtpCode();
            devOtp = otp;
            db.MaXacNhans.Add(new MaXacNhan
            {
                MaOtp = otp,
                MucDich = "KHOI_PHUC_MAT_KHAU",
                ThoiHan = DateTime.UtcNow.AddMinutes(10),
                DaSuDung = false,
                MaTaiKhoan = acc.MaTaiKhoan
            });
            await db.SaveChangesAsync();

            try
            {
                var client = httpFactory.CreateClient("NotificationService");
                using var msg = new HttpRequestMessage(HttpMethod.Post, "/notifications/events")
                {
                    Content = JsonContent.Create(new
                    {
                        loaiSuKien = "KHOI_PHUC_MAT_KHAU",
                        maNguoiNhan = acc.MaTaiKhoan,
                        maThamChieu = acc.MaTaiKhoan,
                        thamSo = new Dictionary<string, string> { ["maOtp"] = otp }
                    })
                };
                msg.Headers.Add("X-Internal-Key", internalApiKey);
                await client.SendAsync(msg);
            }
            catch (Exception ex)
            {
                loggerFactory.CreateLogger("Auth").LogWarning(ex, "Không gửi được sự kiện OTP sang Notification Service");
            }
        }

        // Trong Development trả kèm devOtp để nhóm kiểm thử thuận tiện khi chưa cấu hình SMTP/SMS
        return env.IsDevelopment()
            ? Results.Accepted(value: new { daGuiMa = true, devOtp })
            : Results.Accepted(value: new { daGuiMa = true });
    }

    // Bước 2: xác nhận OTP và đặt lại mật khẩu
    if (acc is null)
        return Results.Problem(statusCode: 400, title: "Mã xác nhận không hợp lệ hoặc đã hết hạn");
    if (string.IsNullOrWhiteSpace(req.MatKhauMoi) || req.MatKhauMoi.Length < 8)
        return Results.Problem(statusCode: 400, title: "Mật khẩu mới tối thiểu 8 ký tự");

    var otpRecord = await db.MaXacNhans
        .Where(x => x.MaTaiKhoan == acc.MaTaiKhoan && x.MucDich == "KHOI_PHUC_MAT_KHAU" && !x.DaSuDung && x.MaOtp == req.MaXacNhan.Trim())
        .OrderByDescending(x => x.MaXacNhanId)
        .FirstOrDefaultAsync();

    if (otpRecord is null || otpRecord.ThoiHan <= DateTime.UtcNow)
        return Results.Problem(statusCode: 400, title: "Mã xác nhận không hợp lệ hoặc đã hết hạn");

    otpRecord.DaSuDung = true;
    acc.MatKhauBam = hasher.HashPassword(acc, req.MatKhauMoi);

    var sessions = await db.PhienDangNhaps.Where(x => x.MaTaiKhoan == acc.MaTaiKhoan && !x.DaThuHoi).ToListAsync();
    foreach (var s in sessions) s.DaThuHoi = true;

    await db.SaveChangesAsync();
    return Results.NoContent();
}).AllowAnonymous();

// 7. PUT /auth/accounts/{maTaiKhoan}/role (QUAN_TRI)
auth.MapPut("/accounts/{maTaiKhoan:long}/role", async (long maTaiKhoan, AssignRoleRequest req, AuthDbContext db) =>
{
    var acc = await db.TaiKhoans.FirstOrDefaultAsync(x => x.MaTaiKhoan == maTaiKhoan);
    if (acc is null) return Results.Problem(statusCode: 404, title: "Không tìm thấy tài khoản");

    VaiTro? role = null;
    if (req.MaVaiTro.HasValue)
        role = await db.VaiTros.FirstOrDefaultAsync(x => x.MaVaiTro == req.MaVaiTro.Value);
    else if (!string.IsNullOrWhiteSpace(req.VaiTro))
        role = await db.VaiTros.FirstOrDefaultAsync(x => x.TenVaiTro == req.VaiTro.Trim().ToUpperInvariant());

    if (role is null)
        return Results.Problem(statusCode: 400, title: "Vai trò không hợp lệ");

    acc.MaVaiTro = role.MaVaiTro;
    await db.SaveChangesAsync();
    return Results.NoContent();
}).RequireAuthorization(p => p.RequireRole(Roles.QuanTri));

// 8. PUT /auth/accounts/{maTaiKhoan}/status (Nội bộ / QUAN_TRI — SetAccountStatus)
auth.MapPut("/accounts/{maTaiKhoan:long}/status", async (HttpContext ctx, long maTaiKhoan, SetAccountStatusRequest req, AuthDbContext db) =>
{
    if (!IsInternalOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền");

    var status = (req.TrangThai ?? "").Trim().ToUpperInvariant();
    if (status is not ("HOAT_DONG" or "BI_KHOA"))
        return Results.Problem(statusCode: 400, title: "Trạng thái phải là HOAT_DONG hoặc BI_KHOA");

    var acc = await db.TaiKhoans.FirstOrDefaultAsync(x => x.MaTaiKhoan == maTaiKhoan);
    if (acc is null) return Results.Problem(statusCode: 404, title: "Không tìm thấy tài khoản");

    acc.TrangThai = status;
    if (status == "BI_KHOA")
    {
        var sessions = await db.PhienDangNhaps.Where(x => x.MaTaiKhoan == acc.MaTaiKhoan && !x.DaThuHoi).ToListAsync();
        foreach (var s in sessions) s.DaThuHoi = true;
    }
    await db.SaveChangesAsync();
    return Results.NoContent();
}).AllowAnonymous();

// Điểm cuối nội bộ hỗ trợ User Service & Notification Service tra cứu vai trò/trạng thái tài khoản
auth.MapGet("/accounts", async (HttpContext ctx, string? vaiTro, string? trangThai, AuthDbContext db) =>
{
    if (!IsInternalOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền");

    var q = db.TaiKhoans.Include(x => x.VaiTro).AsNoTracking().AsQueryable();
    if (!string.IsNullOrWhiteSpace(vaiTro))
    {
        var roles = vaiTro.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                          .Select(r => r.ToUpperInvariant()).ToArray();
        q = q.Where(x => x.VaiTro != null && roles.Contains(x.VaiTro.TenVaiTro));
    }
    if (!string.IsNullOrWhiteSpace(trangThai))
    {
        var st = trangThai.Trim().ToUpperInvariant();
        q = q.Where(x => x.TrangThai == st);
    }

    var items = await q.OrderBy(x => x.MaTaiKhoan)
        .Select(x => new
        {
            maTaiKhoan = x.MaTaiKhoan,
            email = x.Email,
            soDienThoai = x.SoDienThoai,
            vaiTro = x.VaiTro != null ? x.VaiTro.TenVaiTro : Roles.KhachHang,
            trangThai = x.TrangThai,
            ngayTao = x.NgayTao
        })
        .ToListAsync();

    return Results.Ok(items);
}).AllowAnonymous();

// GET /auth/me (lấy claim từ token đang đăng nhập)
auth.MapGet("/me", (System.Security.Claims.ClaimsPrincipal user) =>
    Results.Ok(new { maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
    .RequireAuthorization();

// Demo phân quyền theo vai trò
auth.MapGet("/admin-ping", () => Results.Ok(new { ok = true, message = "Chỉ QUAN_TRI vào được" }))
    .RequireAuthorization(p => p.RequireRole(Roles.QuanTri));

app.Run();
