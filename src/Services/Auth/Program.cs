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

var app = builder.Build();

// Giai đoạn bộ khung: tự tạo CSDL + dữ liệu mẫu. Sau này đổi sang EF Migrations / MySQL.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
    db.Database.EnsureCreated();

    if (app.Environment.IsDevelopment() && !db.TaiKhoans.Any(x => x.MaVaiTro == AuthDbContext.RoleQuanTri))
    {
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<TaiKhoan>>();
        var admin = new TaiKhoan { Email = "admin@evcharge.local", MaVaiTro = AuthDbContext.RoleQuanTri };
        admin.MatKhauBam = hasher.HashPassword(admin, "Admin@12345");   // CHỈ DÙNG DEV
        db.TaiKhoans.Add(admin);
        db.SaveChanges();
    }
}

app.UseEvChargeDefaults();

var auth = app.MapGroup("/auth");

// POST /auth/register
auth.MapPost("/register", async (RegisterRequest req, AuthDbContext db, IPasswordHasher<TaiKhoan> hasher) =>
{
    if (string.IsNullOrWhiteSpace(req.Email) || !req.Email.Contains('@'))
        return Results.Problem(statusCode: 400, title: "Email không hợp lệ");
    if (string.IsNullOrWhiteSpace(req.MatKhau) || req.MatKhau.Length < 8)
        return Results.Problem(statusCode: 400, title: "Mật khẩu tối thiểu 8 ký tự");

    var email = req.Email.Trim().ToLowerInvariant();
    if (await db.TaiKhoans.AnyAsync(x => x.Email == email))
        return Results.Problem(statusCode: 409, title: "Email đã được đăng ký");

    var acc = new TaiKhoan
    {
        Email = email,
        SoDienThoai = string.IsNullOrWhiteSpace(req.SoDienThoai) ? null : req.SoDienThoai.Trim(),
        MaVaiTro = AuthDbContext.RoleKhachHang
    };
    acc.MatKhauBam = hasher.HashPassword(acc, req.MatKhau);
    db.TaiKhoans.Add(acc);
    await db.SaveChangesAsync();

    // TODO(Trọng): gọi User Service PUT /api/v1/users/{maTaiKhoan}/profile để tạo hồ sơ (hoTen).
    return Results.Created($"/auth/accounts/{acc.MaTaiKhoan}", new { maTaiKhoan = acc.MaTaiKhoan, vaiTro = Roles.KhachHang });
}).AllowAnonymous();

// POST /auth/login
auth.MapPost("/login", async (LoginRequest req, AuthDbContext db, IPasswordHasher<TaiKhoan> hasher,
                              TokenService tokens, IOptions<JwtOptions> jwt) =>
{
    var key = (req.TenDangNhap ?? "").Trim().ToLowerInvariant();
    var acc = await db.TaiKhoans.Include(x => x.VaiTro)
        .FirstOrDefaultAsync(x => x.Email == key || x.SoDienThoai == req.TenDangNhap);

    if (acc is null || hasher.VerifyHashedPassword(acc, acc.MatKhauBam, req.MatKhau ?? "") == PasswordVerificationResult.Failed)
        return Results.Problem(statusCode: 401, title: "Sai tên đăng nhập hoặc mật khẩu");
    if (acc.TrangThai == "BI_KHOA")
        return Results.Problem(statusCode: 403, title: "Tài khoản đã bị khóa");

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

// POST /auth/logout  (thu hồi refresh token)
auth.MapPost("/logout", async (LogoutRequest req, AuthDbContext db) =>
{
    var s = await db.PhienDangNhaps.FirstOrDefaultAsync(x => x.RefreshToken == req.RefreshToken);
    if (s is not null) { s.DaThuHoi = true; await db.SaveChangesAsync(); }
    return Results.NoContent();
}).RequireAuthorization();

// GET /auth/me  (điểm cuối phụ để demo đọc claim từ token)
auth.MapGet("/me", (System.Security.Claims.ClaimsPrincipal user) =>
    Results.Ok(new { maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
    .RequireAuthorization();

// Demo phân quyền theo vai trò
auth.MapGet("/admin-ping", () => Results.Ok(new { ok = true, message = "Chỉ QUAN_TRI vào được" }))
    .RequireAuthorization(p => p.RequireRole(Roles.QuanTri));

// TODO(Trọng): ValidateToken, ChangePassword, ResetPassword (OTP), AssignRole, SetAccountStatus, refresh token — báo cáo mục 4.1.1.

app.Run();
