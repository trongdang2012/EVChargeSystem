using System.Net.Http.Json;
using EVCharge.Shared;
using EVCharge.Shared.Security;
using EVCharge.User;
using EVCharge.User.Data;
using Microsoft.EntityFrameworkCore;

// Dịch vụ: Người dùng và Phương tiện  |  Cổng: 5102  |  Người phụ trách: Trọng
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

builder.Services.AddDbContext<UserDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("User") ?? "Data Source=evcharge_user.db"));
builder.Services.AddHttpClient("AuthService", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:AuthUrl"] ?? "http://localhost:5101");
    c.Timeout = TimeSpan.FromSeconds(5);
});

var app = builder.Build();
var internalApiKey = app.Configuration["InternalAuth:ApiKey"] ?? "EVCHARGE_INTERNAL_DEV_KEY";

bool IsInternal(HttpContext ctx) =>
    ctx.Request.Headers.TryGetValue("X-Internal-Key", out var k) && k == internalApiKey;

bool IsOwnerOrAdmin(HttpContext ctx, long maTaiKhoan) =>
    IsInternal(ctx) ||
    (ctx.User.Identity?.IsAuthenticated == true &&
     (ctx.User.GetAccountId() == maTaiKhoan || ctx.User.IsInRole(Roles.QuanTri)));

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<UserDbContext>();
    db.Database.EnsureCreated();

    if (app.Environment.IsDevelopment())
    {
        if (!db.HoSoNguoiDungs.Any(x => x.MaTaiKhoan == 1))
        {
            db.HoSoNguoiDungs.Add(new HoSoNguoiDung
            {
                MaTaiKhoan = 1,
                HoTen = "Quản trị viên EVCharge",
                SoDienThoai = "0900000001",
                Email = "admin@evcharge.local",
                DiaChi = "Quy Nhơn, Gia Lai"
            });
        }
        if (!db.HoSoNguoiDungs.Any(x => x.MaTaiKhoan == 2))
        {
            db.HoSoNguoiDungs.Add(new HoSoNguoiDung
            {
                MaTaiKhoan = 2,
                HoTen = "Nhân viên vận hành",
                SoDienThoai = "0900000002",
                Email = "staff@evcharge.local",
                DiaChi = "Quy Nhơn, Gia Lai"
            });
        }
        if (!db.HoSoNguoiDungs.Any(x => x.MaTaiKhoan == 3))
        {
            db.HoSoNguoiDungs.Add(new HoSoNguoiDung
            {
                MaTaiKhoan = 3,
                HoTen = "Chủ xe Mẫu (Minh Anh)",
                SoDienThoai = "0900000003",
                Email = "customer@evcharge.local",
                DiaChi = "Quy Nhơn, Gia Lai"
            });
        }
        if (!db.PhuongTiens.Any(x => x.MaTaiKhoan == 3))
        {
            db.PhuongTiens.Add(new PhuongTien
            {
                BienSo = "81A-686.86",
                HangXe = "EV Motors",
                DongXe = "EV-8",
                DungLuongPin = 87.7m,
                MaTaiKhoan = 3,
                MaLoaiDauSac = 1
            });
        }
        db.SaveChanges();
    }
}

app.UseEvChargeDefaults();

var users = app.MapGroup("/users");
var vehicles = app.MapGroup("/vehicles");

// Điểm cuối kiểm tra Gateway + JWT
users.MapGet("/ping", () => Results.Ok(new { service = "EVCharge.User", owner = "Trọng" })).AllowAnonymous();
users.MapGet("/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
    Results.Ok(new { service = "EVCharge.User", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
    .RequireAuthorization();

// 1. GetProfile: GET /users/{maTaiKhoan}/profile (Chủ tài khoản, QUAN_TRI)
users.MapGet("/{maTaiKhoan:long}/profile", async (HttpContext ctx, long maTaiKhoan, UserDbContext db) =>
{
    if (!IsOwnerOrAdmin(ctx, maTaiKhoan))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền xem hồ sơ người dùng này");

    var profile = await db.HoSoNguoiDungs.AsNoTracking().FirstOrDefaultAsync(x => x.MaTaiKhoan == maTaiKhoan);
    if (profile is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy hồ sơ người dùng");

    return Results.Ok(new
    {
        maTaiKhoan = profile.MaTaiKhoan,
        hoTen = profile.HoTen,
        soDienThoai = profile.SoDienThoai,
        email = profile.Email,
        diaChi = profile.DiaChi,
        ngaySinh = profile.NgaySinh,
        ngayCapNhat = profile.NgayCapNhat
    });
}).RequireAuthorization();

// 2. UpdateProfile: PUT /users/{maTaiKhoan}/profile (Chủ tài khoản, QUAN_TRI, Nội bộ)
users.MapPut("/{maTaiKhoan:long}/profile", async (HttpContext ctx, long maTaiKhoan, UpdateProfileRequest req, UserDbContext db) =>
{
    var isInternal = IsInternal(ctx);
    if (!isInternal && !IsOwnerOrAdmin(ctx, maTaiKhoan))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền cập nhật hồ sơ này");

    if (string.IsNullOrWhiteSpace(req.HoTen))
        return Results.Problem(statusCode: 400, title: "Họ tên không được để trống");

    var profile = await db.HoSoNguoiDungs.FirstOrDefaultAsync(x => x.MaTaiKhoan == maTaiKhoan);
    if (profile is null)
    {
        profile = new HoSoNguoiDung
        {
            MaTaiKhoan = maTaiKhoan,
            HoTen = req.HoTen.Trim(),
            SoDienThoai = string.IsNullOrWhiteSpace(req.SoDienThoai) ? null : req.SoDienThoai.Trim(),
            Email = string.IsNullOrWhiteSpace(req.Email) ? $"user{maTaiKhoan}@evcharge.local" : req.Email.Trim().ToLowerInvariant(),
            DiaChi = req.DiaChi?.Trim(),
            NgaySinh = req.NgaySinh,
            NgayCapNhat = DateTime.UtcNow
        };
        db.HoSoNguoiDungs.Add(profile);
    }
    else
    {
        profile.HoTen = req.HoTen.Trim();
        profile.SoDienThoai = string.IsNullOrWhiteSpace(req.SoDienThoai) ? profile.SoDienThoai : req.SoDienThoai.Trim();
        // Email đăng nhập chỉ đọc đối với người dùng; chỉ nội bộ Auth đồng bộ nếu cần
        if (isInternal && !string.IsNullOrWhiteSpace(req.Email))
            profile.Email = req.Email.Trim().ToLowerInvariant();
        profile.DiaChi = req.DiaChi?.Trim();
        profile.NgaySinh = req.NgaySinh;
        profile.NgayCapNhat = DateTime.UtcNow;
    }

    await db.SaveChangesAsync();
    return Results.Ok(new
    {
        maTaiKhoan = profile.MaTaiKhoan,
        hoTen = profile.HoTen,
        soDienThoai = profile.SoDienThoai,
        email = profile.Email,
        diaChi = profile.DiaChi,
        ngaySinh = profile.NgaySinh,
        ngayCapNhat = profile.NgayCapNhat
    });
}).AllowAnonymous(); // Cho phép Nội bộ (X-Internal-Key) hoặc JWT hợp lệ qua kiểm tra IsOwnerOrAdmin bên trên

// 3. AddVehicle: POST /users/{maTaiKhoan}/vehicles (Chủ tài khoản)
users.MapPost("/{maTaiKhoan:long}/vehicles", async (HttpContext ctx, long maTaiKhoan, UpsertVehicleRequest req, UserDbContext db) =>
{
    var callerId = ctx.User.GetAccountId();
    if (callerId != maTaiKhoan)
        return Results.Problem(statusCode: 403, title: "Chỉ chủ tài khoản mới được thêm phương tiện");

    if (string.IsNullOrWhiteSpace(req.BienSo) || string.IsNullOrWhiteSpace(req.HangXe) || req.MaLoaiDauSac <= 0)
        return Results.Problem(statusCode: 400, title: "Thông tin phương tiện không hợp lệ");
    if (req.DungLuongPin is <= 0)
        return Results.Problem(statusCode: 400, title: "Dung lượng pin phải lớn hơn 0");

    var plate = req.BienSo.Trim().ToUpperInvariant();
    if (await db.PhuongTiens.AnyAsync(x => x.BienSo == plate))
        return Results.Problem(statusCode: 409, title: "Biển số xe đã tồn tại trong hệ thống");

    // Đảm bảo hồ sơ tồn tại để thỏa khóa ngoại bảng ho_so_nguoi_dung
    if (!await db.HoSoNguoiDungs.AnyAsync(x => x.MaTaiKhoan == maTaiKhoan))
    {
        db.HoSoNguoiDungs.Add(new HoSoNguoiDung
        {
            MaTaiKhoan = maTaiKhoan,
            HoTen = $"Khách hàng #{maTaiKhoan}",
            Email = $"user{maTaiKhoan}@evcharge.local"
        });
    }

    var v = new PhuongTien
    {
        BienSo = plate,
        HangXe = req.HangXe.Trim(),
        DongXe = req.DongXe?.Trim(),
        DungLuongPin = req.DungLuongPin,
        MaTaiKhoan = maTaiKhoan,
        MaLoaiDauSac = req.MaLoaiDauSac,
        NgayTao = DateTime.UtcNow
    };
    db.PhuongTiens.Add(v);
    await db.SaveChangesAsync();

    return Results.Created($"/vehicles/{v.MaPhuongTien}", new
    {
        maPhuongTien = v.MaPhuongTien,
        bienSo = v.BienSo,
        ngayTao = v.NgayTao
    });
}).RequireAuthorization();

// 4. UpdateVehicle: PUT /vehicles/{maPhuongTien} (Chủ phương tiện)
vehicles.MapPut("/{maPhuongTien:long}", async (HttpContext ctx, long maPhuongTien, UpsertVehicleRequest req, UserDbContext db) =>
{
    var callerId = ctx.User.GetAccountId();
    var v = await db.PhuongTiens.FirstOrDefaultAsync(x => x.MaPhuongTien == maPhuongTien);
    if (v is null) return Results.Problem(statusCode: 404, title: "Không tìm thấy phương tiện");
    if (v.MaTaiKhoan != callerId) return Results.Problem(statusCode: 403, title: "Không có quyền sửa phương tiện này");

    if (string.IsNullOrWhiteSpace(req.BienSo) || string.IsNullOrWhiteSpace(req.HangXe) || req.MaLoaiDauSac <= 0)
        return Results.Problem(statusCode: 400, title: "Thông tin phương tiện không hợp lệ");
    if (req.DungLuongPin is <= 0)
        return Results.Problem(statusCode: 400, title: "Dung lượng pin phải lớn hơn 0");

    var plate = req.BienSo.Trim().ToUpperInvariant();
    if (await db.PhuongTiens.AnyAsync(x => x.BienSo == plate && x.MaPhuongTien != maPhuongTien))
        return Results.Problem(statusCode: 409, title: "Biển số xe đã tồn tại");

    v.BienSo = plate;
    v.HangXe = req.HangXe.Trim();
    v.DongXe = req.DongXe?.Trim();
    v.DungLuongPin = req.DungLuongPin;
    v.MaLoaiDauSac = req.MaLoaiDauSac;
    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        maPhuongTien = v.MaPhuongTien,
        bienSo = v.BienSo,
        hangXe = v.HangXe,
        dongXe = v.DongXe,
        dungLuongPin = v.DungLuongPin,
        maLoaiDauSac = v.MaLoaiDauSac,
        ngayTao = v.NgayTao
    });
}).RequireAuthorization();

// 5. DeleteVehicle: DELETE /vehicles/{maPhuongTien} (Chủ phương tiện)
vehicles.MapDelete("/{maPhuongTien:long}", async (HttpContext ctx, long maPhuongTien, UserDbContext db) =>
{
    var callerId = ctx.User.GetAccountId();
    var v = await db.PhuongTiens.FirstOrDefaultAsync(x => x.MaPhuongTien == maPhuongTien);
    if (v is null) return Results.Problem(statusCode: 404, title: "Không tìm thấy phương tiện");
    if (v.MaTaiKhoan != callerId) return Results.Problem(statusCode: 403, title: "Không có quyền xóa phương tiện này");

    db.PhuongTiens.Remove(v);
    await db.SaveChangesAsync();
    return Results.NoContent();
}).RequireAuthorization();

// 6. ListVehicles: GET /users/{maTaiKhoan}/vehicles (Chủ tài khoản, Nội bộ, QUAN_TRI)
users.MapGet("/{maTaiKhoan:long}/vehicles", async (HttpContext ctx, long maTaiKhoan, UserDbContext db) =>
{
    if (!IsOwnerOrAdmin(ctx, maTaiKhoan))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền xem danh sách phương tiện");

    var items = await db.PhuongTiens.AsNoTracking()
        .Where(x => x.MaTaiKhoan == maTaiKhoan)
        .OrderByDescending(x => x.NgayTao)
        .Select(x => new
        {
            maPhuongTien = x.MaPhuongTien,
            bienSo = x.BienSo,
            hangXe = x.HangXe,
            dongXe = x.DongXe,
            dungLuongPin = x.DungLuongPin,
            maLoaiDauSac = x.MaLoaiDauSac,
            ngayTao = x.NgayTao
        })
        .ToListAsync();

    return Results.Ok(items);
}).AllowAnonymous();

// 7. ListUsers: GET /users (QUAN_TRI) — ghép hồ sơ với vai trò và trạng thái từ Auth Service
users.MapGet("/", async (
    string? keyword,
    string? vaiTro,
    string? trangThai,
    int? page,
    int? pageSize,
    UserDbContext db,
    IHttpClientFactory httpFactory,
    ILoggerFactory loggerFactory) =>
{
    var p = page is > 0 ? page.Value : 1;
    var ps = pageSize is > 0 and <= 100 ? pageSize.Value : 20;

    var profiles = await db.HoSoNguoiDungs.AsNoTracking().ToDictionaryAsync(x => x.MaTaiKhoan);
    List<AuthAccountSummary> accounts = [];

    try
    {
        var client = httpFactory.CreateClient("AuthService");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/auth/accounts");
        req.Headers.Add("X-Internal-Key", internalApiKey);
        var resp = await client.SendAsync(req);
        if (resp.IsSuccessStatusCode)
            accounts = await resp.Content.ReadFromJsonAsync<List<AuthAccountSummary>>() ?? [];
    }
    catch (Exception ex)
    {
        loggerFactory.CreateLogger("User").LogWarning(ex, "Không lấy được danh sách tài khoản từ Auth Service");
    }

    // Nếu Auth Service chưa chạy thì fallback từ bảng hồ sơ cục bộ
    IEnumerable<(long MaTaiKhoan, string HoTen, string Email, string? SoDienThoai, string VaiTro, string TrangThai)> merged =
        accounts.Count > 0
            ? accounts.Select(a =>
            {
                profiles.TryGetValue(a.MaTaiKhoan, out var p);
                return (
                    a.MaTaiKhoan,
                    p?.HoTen ?? a.Email.Split('@')[0],
                    p?.Email ?? a.Email,
                    p?.SoDienThoai ?? a.SoDienThoai,
                    a.VaiTro,
                    a.TrangThai
                );
            })
            : profiles.Values.Select(p => (p.MaTaiKhoan, p.HoTen, p.Email, p.SoDienThoai, Roles.KhachHang, "HOAT_DONG"));

    if (!string.IsNullOrWhiteSpace(keyword))
    {
        var kw = keyword.Trim().ToLowerInvariant();
        merged = merged.Where(x =>
            x.HoTen.ToLowerInvariant().Contains(kw) ||
            x.Email.ToLowerInvariant().Contains(kw) ||
            (x.SoDienThoai != null && x.SoDienThoai.Contains(kw)));
    }
    if (!string.IsNullOrWhiteSpace(vaiTro))
    {
        var r = vaiTro.Trim().ToUpperInvariant();
        merged = merged.Where(x => x.VaiTro == r);
    }
    if (!string.IsNullOrWhiteSpace(trangThai))
    {
        var st = trangThai.Trim().ToUpperInvariant();
        merged = merged.Where(x => x.TrangThai == st);
    }

    var list = merged.OrderBy(x => x.MaTaiKhoan).ToList();
    var total = list.Count;
    var paged = list.Skip((p - 1) * ps).Take(ps).Select(x => new
    {
        maTaiKhoan = x.MaTaiKhoan,
        hoTen = x.HoTen,
        email = x.Email,
        soDienThoai = x.SoDienThoai,
        vaiTro = x.VaiTro,
        trangThai = x.TrangThai
    });

    return Results.Ok(new { items = paged, page = p, pageSize = ps, total });
}).RequireAuthorization(p => p.RequireRole(Roles.QuanTri));

// 8. SetUserStatus: PATCH /users/{maTaiKhoan}/status (QUAN_TRI)
users.MapPatch("/{maTaiKhoan:long}/status", async (
    long maTaiKhoan,
    SetUserStatusRequest req,
    IHttpClientFactory httpFactory) =>
{
    var status = (req.TrangThai ?? "").Trim().ToUpperInvariant();
    if (status is not ("HOAT_DONG" or "BI_KHOA"))
        return Results.Problem(statusCode: 400, title: "Trạng thái phải là HOAT_DONG hoặc BI_KHOA");

    var client = httpFactory.CreateClient("AuthService");
    using var msg = new HttpRequestMessage(HttpMethod.Put, $"/auth/accounts/{maTaiKhoan}/status")
    {
        Content = JsonContent.Create(new { trangThai = status })
    };
    msg.Headers.Add("X-Internal-Key", internalApiKey);

    var resp = await client.SendAsync(msg);
    if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy tài khoản");
    if (!resp.IsSuccessStatusCode)
        return Results.Problem(statusCode: (int)resp.StatusCode, title: "Không thể cập nhật trạng thái tài khoản");

    return Results.NoContent();
}).RequireAuthorization(p => p.RequireRole(Roles.QuanTri));

app.Run();
