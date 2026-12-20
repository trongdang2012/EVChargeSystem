using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;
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

    // Bổ sung cột xác thực Email/SĐT và khóa tạm sai mật khẩu trên file .db cũ nếu chưa có
    var existingCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var conn = db.Database.GetDbConnection();
    if (conn.State != System.Data.ConnectionState.Open) conn.Open();
    using (var cmd = conn.CreateCommand())
    {
        cmd.CommandText = "PRAGMA table_info(tai_khoan);";
        using var rdr = cmd.ExecuteReader();
        while (rdr.Read()) existingCols.Add(rdr.GetString(1));
    }
    if (!existingCols.Contains("da_xac_thuc_email"))
        db.Database.ExecuteSqlRaw("ALTER TABLE tai_khoan ADD COLUMN da_xac_thuc_email INTEGER NOT NULL DEFAULT 0;");
    if (!existingCols.Contains("da_xac_thuc_sdt"))
        db.Database.ExecuteSqlRaw("ALTER TABLE tai_khoan ADD COLUMN da_xac_thuc_sdt INTEGER NOT NULL DEFAULT 0;");
    if (!existingCols.Contains("so_lan_dang_nhap_sai"))
        db.Database.ExecuteSqlRaw("ALTER TABLE tai_khoan ADD COLUMN so_lan_dang_nhap_sai INTEGER NOT NULL DEFAULT 0;");
    if (!existingCols.Contains("khoa_den_luc"))
        db.Database.ExecuteSqlRaw("ALTER TABLE tai_khoan ADD COLUMN khoa_den_luc TEXT NULL;");

    if (app.Environment.IsDevelopment())
    {
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<TaiKhoan>>();
        if (!db.TaiKhoans.Any(x => x.MaVaiTro == AuthDbContext.RoleQuanTri))
        {
            var admin = new TaiKhoan { Email = "admin@evcharge.local", SoDienThoai = "0900000001", MaVaiTro = AuthDbContext.RoleQuanTri, DaXacThucEmail = true, DaXacThucSdt = true };
            admin.MatKhauBam = hasher.HashPassword(admin, "Admin@12345");
            db.TaiKhoans.Add(admin);
        }
        if (!db.TaiKhoans.Any(x => x.MaVaiTro == AuthDbContext.RoleNhanVien))
        {
            var staff = new TaiKhoan { Email = "staff@evcharge.local", SoDienThoai = "0900000002", MaVaiTro = AuthDbContext.RoleNhanVien, DaXacThucEmail = true, DaXacThucSdt = true };
            staff.MatKhauBam = hasher.HashPassword(staff, "Staff@12345");
            db.TaiKhoans.Add(staff);
        }
        if (!db.TaiKhoans.Any(x => x.Email == "customer@evcharge.local"))
        {
            var customer = new TaiKhoan { Email = "customer@evcharge.local", SoDienThoai = "0900000003", MaVaiTro = AuthDbContext.RoleKhachHang, DaXacThucEmail = true, DaXacThucSdt = true };
            customer.MatKhauBam = hasher.HashPassword(customer, "Customer@12345");
            db.TaiKhoans.Add(customer);
        }
        db.SaveChanges();
        // Đảm bảo 3 tài khoản demo có sẵn luôn ở trạng thái đã xác thực
        db.Database.ExecuteSqlRaw("""
            UPDATE tai_khoan
            SET da_xac_thuc_email = 1, da_xac_thuc_sdt = 1
            WHERE email IN ('admin@evcharge.local', 'staff@evcharge.local', 'customer@evcharge.local');
            """);
    }
}

static string? ValidateStrongPassword(string? password)
{
    if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
        return "Mật khẩu tối thiểu 8 ký tự";
    if (!password.Any(char.IsUpper) || !password.Any(char.IsLower) || !password.Any(c => char.IsDigit(c) || !char.IsLetterOrDigit(c)))
        return "Mật khẩu cần có ít nhất 1 chữ hoa, 1 chữ thường và 1 chữ số hoặc ký tự đặc biệt";
    return null;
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
    if (ValidateStrongPassword(req.MatKhau) is { } pwdErr)
        return Results.Problem(statusCode: 400, title: pwdErr);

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

    if (acc is null)
        return Results.Problem(statusCode: 401, title: "Sai tên đăng nhập hoặc mật khẩu");
    if (acc.TrangThai == "BI_KHOA")
        return Results.Problem(statusCode: 403, title: "Tài khoản bị khóa", detail: "Tài khoản đã bị khóa, vui lòng liên hệ quản trị viên.");
    if (acc.KhoaDenLuc.HasValue && acc.KhoaDenLuc.Value > DateTime.UtcNow)
    {
        var minsLeft = Math.Max(1, (int)Math.Ceiling((acc.KhoaDenLuc.Value - DateTime.UtcNow).TotalMinutes));
        return Results.Problem(statusCode: 423, title: "Tài khoản tạm khóa bảo mật", detail: $"Bạn đã nhập sai mật khẩu quá 5 lần. Vui lòng thử lại sau {minsLeft} phút.");
    }

    if (hasher.VerifyHashedPassword(acc, acc.MatKhauBam, req.MatKhau ?? "") == PasswordVerificationResult.Failed)
    {
        acc.SoLanDangNhapSai += 1;
        if (acc.SoLanDangNhapSai >= 5)
        {
            acc.KhoaDenLuc = DateTime.UtcNow.AddMinutes(15);
            await db.SaveChangesAsync();
            return Results.Problem(statusCode: 423, title: "Tài khoản tạm khóa 15 phút", detail: "Đã nhập sai mật khẩu 5 lần liên tiếp. Tài khoản tạm khóa 15 phút để bảo vệ an toàn.");
        }
        await db.SaveChangesAsync();
        return Results.Problem(statusCode: 401, title: "Sai tên đăng nhập hoặc mật khẩu", detail: $"Sai mật khẩu ({acc.SoLanDangNhapSai}/5 lần trước khi tạm khóa).");
    }

    acc.SoLanDangNhapSai = 0;
    acc.KhoaDenLuc = null;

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

    if (ValidateStrongPassword(req.MatKhauMoi) is { } pwdErr)
        return Results.Problem(statusCode: 400, title: pwdErr);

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
    if (ValidateStrongPassword(req.MatKhauMoi) is { } pwdErr)
        return Results.Problem(statusCode: 400, title: pwdErr);

    var otpRecord = await db.MaXacNhans
        .Where(x => x.MaTaiKhoan == acc.MaTaiKhoan && x.MucDich == "KHOI_PHUC_MAT_KHAU" && !x.DaSuDung && x.MaOtp == req.MaXacNhan.Trim())
        .OrderByDescending(x => x.MaXacNhanId)
        .FirstOrDefaultAsync();

    if (otpRecord is null || otpRecord.ThoiHan <= DateTime.UtcNow)
        return Results.Problem(statusCode: 400, title: "Mã xác nhận không hợp lệ hoặc đã hết hạn");

    otpRecord.DaSuDung = true;
    acc.MatKhauBam = hasher.HashPassword(acc, req.MatKhauMoi!);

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

// 11. Gửi mã OTP xác thực tài khoản qua Gmail (EMAIL) hoặc Số điện thoại (SDT)
auth.MapPost("/verify/send", async (
    SendVerificationOtpRequest req,
    AuthDbContext db,
    IConfiguration config,
    IHttpClientFactory httpFactory,
    IWebHostEnvironment env,
    ILoggerFactory loggerFactory) =>
{
    var raw = (req.TenDangNhap ?? "").Trim();
    var key = raw.ToLowerInvariant();
    var kenh = (req.Kenh ?? "EMAIL").Trim().ToUpperInvariant();
    if (kenh is not ("EMAIL" or "SDT"))
        return Results.Problem(statusCode: 400, title: "Kênh xác thực chỉ hỗ trợ EMAIL hoặc SDT");

    var acc = await db.TaiKhoans.FirstOrDefaultAsync(x => x.Email == key || (raw != "" && x.SoDienThoai == raw));
    if (acc is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy tài khoản cần xác thực");

    if (kenh == "SDT" && string.IsNullOrWhiteSpace(acc.SoDienThoai))
        return Results.Problem(statusCode: 400, title: "Tài khoản chưa có số điện thoại để gửi OTP");

    var mucDich = kenh == "SDT" ? "XAC_THUC_SDT" : "XAC_THUC_EMAIL";
    var otp = TokenService.NewOtpCode();
    db.MaXacNhans.Add(new MaXacNhan
    {
        MaOtp = otp,
        MucDich = mucDich,
        ThoiHan = DateTime.UtcNow.AddMinutes(10),
        DaSuDung = false,
        MaTaiKhoan = acc.MaTaiKhoan
    });
    await db.SaveChangesAsync();

    var sentViaSmtp = false;
    var smtpHost = config["Smtp:Host"];
    var smtpUser = config["Smtp:User"];
    var smtpPass = config["Smtp:Pass"];
    if (kenh == "EMAIL" && !string.IsNullOrWhiteSpace(smtpHost) && !string.IsNullOrWhiteSpace(smtpUser) && !string.IsNullOrWhiteSpace(smtpPass))
    {
        try
        {
            var port = config.GetValue("Smtp:Port", 587);
            using var smtp = new SmtpClient(smtpHost, port)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(smtpUser, smtpPass)
            };
            using var mail = new MailMessage(smtpUser, acc.Email)
            {
                Subject = "[EVCharge SOA] Mã OTP xác thực tài khoản",
                Body = $"Mã xác thực tài khoản EVCharge của bạn là: {otp}. Mã có hiệu lực trong 10 phút."
            };
            await smtp.SendMailAsync(mail);
            sentViaSmtp = true;
        }
        catch (Exception ex)
        {
            loggerFactory.CreateLogger("Auth").LogWarning(ex, "Gửi email SMTP thất bại, chuyển sang thông báo nội bộ");
        }
    }

    try
    {
        var client = httpFactory.CreateClient("NotificationService");
        using var msg = new HttpRequestMessage(HttpMethod.Post, "/notifications/events")
        {
            Content = JsonContent.Create(new
            {
                loaiSuKien = mucDich,
                maNguoiNhan = acc.MaTaiKhoan,
                maThamChieu = acc.MaTaiKhoan,
                thamSo = new Dictionary<string, string>
                {
                    ["maOtp"] = otp,
                    ["kenh"] = kenh == "SDT" ? $"SĐT {acc.SoDienThoai}" : $"Email {acc.Email}"
                }
            })
        };
        msg.Headers.Add("X-Internal-Key", internalApiKey);
        await client.SendAsync(msg);
    }
    catch { }

    var dich = kenh == "SDT" ? acc.SoDienThoai : acc.Email;
    return env.IsDevelopment()
        ? Results.Ok(new { daGuiMa = true, kenh, dich, sentViaSmtp, devOtp = otp })
        : Results.Ok(new { daGuiMa = true, kenh, dich, sentViaSmtp });
}).AllowAnonymous();

// 12. Xác nhận mã OTP cho Email/Gmail hoặc Số điện thoại
auth.MapPost("/verify/confirm", async (ConfirmVerificationOtpRequest req, AuthDbContext db) =>
{
    var raw = (req.TenDangNhap ?? "").Trim();
    var key = raw.ToLowerInvariant();
    var kenh = (req.Kenh ?? "EMAIL").Trim().ToUpperInvariant();
    var mucDich = kenh == "SDT" ? "XAC_THUC_SDT" : "XAC_THUC_EMAIL";

    var acc = await db.TaiKhoans.FirstOrDefaultAsync(x => x.Email == key || (raw != "" && x.SoDienThoai == raw));
    if (acc is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy tài khoản");

    var otpRecord = await db.MaXacNhans
        .Where(x => x.MaTaiKhoan == acc.MaTaiKhoan && x.MucDich == mucDich && !x.DaSuDung && x.MaOtp == (req.MaOtp ?? "").Trim())
        .OrderByDescending(x => x.MaXacNhanId)
        .FirstOrDefaultAsync();

    if (otpRecord is null || otpRecord.ThoiHan <= DateTime.UtcNow)
        return Results.Problem(statusCode: 400, title: "Mã OTP không đúng hoặc đã hết hạn");

    otpRecord.DaSuDung = true;
    if (kenh == "SDT") acc.DaXacThucSdt = true;
    else acc.DaXacThucEmail = true;

    await db.SaveChangesAsync();
    return Results.Ok(new
    {
        xacThucThanhCong = true,
        daXacThucEmail = acc.DaXacThucEmail,
        daXacThucSdt = acc.DaXacThucSdt
    });
}).AllowAnonymous();

// 13. Trạng thái bảo mật tài khoản (Đã đăng nhập)
auth.MapGet("/security-status", async (System.Security.Claims.ClaimsPrincipal user, AuthDbContext db) =>
{
    var uid = user.GetAccountId();
    if (uid is null) return Results.Unauthorized();
    var acc = await db.TaiKhoans.AsNoTracking().FirstOrDefaultAsync(x => x.MaTaiKhoan == uid.Value);
    if (acc is null) return Results.NotFound();

    var activeSessions = await db.PhienDangNhaps.CountAsync(x => x.MaTaiKhoan == uid.Value && !x.DaThuHoi && x.ThoiHan > DateTime.UtcNow);
    return Results.Ok(new
    {
        maTaiKhoan = acc.MaTaiKhoan,
        email = acc.Email,
        soDienThoai = acc.SoDienThoai,
        daXacThucEmail = acc.DaXacThucEmail,
        daXacThucSdt = acc.DaXacThucSdt,
        soPhienDangHoatDong = activeSessions,
        soLanDangNhapSai = acc.SoLanDangNhapSai,
        khoaDenLuc = acc.KhoaDenLuc
    });
}).RequireAuthorization();

// 14. Thu hồi toàn bộ phiên đăng nhập trên mọi thiết bị
auth.MapPost("/sessions/revoke-all", async (System.Security.Claims.ClaimsPrincipal user, AuthDbContext db) =>
{
    var uid = user.GetAccountId();
    if (uid is null) return Results.Unauthorized();
    var sessions = await db.PhienDangNhaps.Where(x => x.MaTaiKhoan == uid.Value && !x.DaThuHoi).ToListAsync();
    foreach (var s in sessions) s.DaThuHoi = true;
    await db.SaveChangesAsync();
    return Results.Ok(new { daThuHoi = sessions.Count });
}).RequireAuthorization();

app.Run();
