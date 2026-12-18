using EVCharge.Shared;
using EVCharge.Shared.Security;
using EVCharge.Tariff;
using EVCharge.Tariff.Data;
using Microsoft.EntityFrameworkCore;

// Dịch vụ: Quản lý đơn giá sạc  |  Cổng: 5107  |  Người phụ trách: Phi
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

builder.Services.AddDbContext<TariffDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Tariff") ?? "Data Source=evcharge_tariff.db"));

var app = builder.Build();
var internalApiKey = app.Configuration["InternalAuth:ApiKey"] ?? "EVCHARGE_INTERNAL_DEV_KEY";

bool IsInternal(HttpContext ctx) =>
    ctx.Request.Headers.TryGetValue("X-Internal-Key", out var k) && k == internalApiKey;

bool IsInternalOrAuthenticated(HttpContext ctx) =>
    IsInternal(ctx) || ctx.User.Identity?.IsAuthenticated == true;

bool IsStaffOrAdmin(HttpContext ctx) =>
    ctx.User.Identity?.IsAuthenticated == true &&
    (ctx.User.IsInRole(Roles.QuanTri) || ctx.User.IsInRole(Roles.NhanVien));

static string NormalizeLoaiTru(string? loaiTru, decimal? congSuatKw = null)
{
    if (!string.IsNullOrWhiteSpace(loaiTru))
    {
        var v = loaiTru.Trim().ToUpperInvariant();
        if (v is "ALL" or "THUONG" or "NHANH" or "SIEU_NHANH")
            return v;
        if (v is "AC" or "NORMAL") return "THUONG";
        if (v is "DC" or "FAST") return "NHANH";
        if (v is "ULTRA" or "ULTRA_FAST" or "SUPER") return "SIEU_NHANH";
        return "";
    }

    if (congSuatKw.HasValue)
    {
        if (congSuatKw.Value >= 100m) return "SIEU_NHANH";
        if (congSuatKw.Value >= 40m) return "NHANH";
        return "THUONG";
    }

    return "ALL";
}

static string NormalizeKhungGio(string? khungGio)
{
    if (string.IsNullOrWhiteSpace(khungGio)) return "ALL";
    var v = khungGio.Trim().ToUpperInvariant();
    return v is "ALL" or "THAP_DIEM" or "BINH_THUONG" or "CAO_DIEM" ? v : "";
}

static bool TryParseTime(string? value, out TimeOnly? parsed)
{
    parsed = null;
    if (string.IsNullOrWhiteSpace(value)) return true;
    if (TimeOnly.TryParse(value.Trim(), out var t))
    {
        parsed = t;
        return true;
    }
    return false;
}

static bool IsTimeInRange(TimeOnly time, TimeOnly? start, TimeOnly? end)
{
    if (!start.HasValue || !end.HasValue) return true;
    if (start.Value <= end.Value)
        return time >= start.Value && time < end.Value;
    // Khung giờ qua đêm, ví dụ 22:00 -> 04:00
    return time >= start.Value || time < end.Value;
}

static string DetermineTimeSlot(TimeOnly localTime)
{
    // Giờ cao điểm: 09:30-11:30 và 17:00-21:00; Thấp điểm: 22:00-04:00; còn lại: Bình thường
    if (IsTimeInRange(localTime, new TimeOnly(17, 0), new TimeOnly(21, 0)) ||
        IsTimeInRange(localTime, new TimeOnly(9, 30), new TimeOnly(11, 30)))
        return "CAO_DIEM";
    if (IsTimeInRange(localTime, new TimeOnly(22, 0), new TimeOnly(4, 0)))
        return "THAP_DIEM";
    return "BINH_THUONG";
}

static TariffDto ToDto(DonGiaSac x) => new(
    x.MaDonGia,
    x.MaTram,
    x.TenDonGia,
    x.LoaiTru,
    x.KhungGio,
    x.GioBatDau?.ToString("HH:mm"),
    x.GioKetThuc?.ToString("HH:mm"),
    x.DonGiaKwh,
    x.PhiThoiGianMoiPhut,
    x.PhiDichVu,
    x.ApDungTu,
    x.ApDungDen,
    x.TrangThai,
    x.MoTa,
    x.NgayTao,
    x.NgayCapNhat
);

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TariffDbContext>();
    db.Database.EnsureCreated();
}

app.UseEvChargeDefaults();

var tariffs = app.MapGroup("/tariffs");

tariffs.MapGet("/ping", () => Results.Ok(new { service = "EVCharge.Tariff", owner = "Phi" })).AllowAnonymous();
tariffs.MapGet("/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
        Results.Ok(new { service = "EVCharge.Tariff", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
    .RequireAuthorization();

// 1. CreateTariff: POST /tariffs (QUAN_TRI, NHAN_VIEN)
tariffs.MapPost("/", async (HttpContext ctx, CreateTariffRequest req, TariffDbContext db) =>
{
    if (!IsStaffOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên hoặc nhân viên được tạo đơn giá");

    if (string.IsNullOrWhiteSpace(req.TenDonGia))
        return Results.Problem(statusCode: 400, title: "Tên đơn giá không được để trống");
    if (req.MaTram is <= 0)
        return Results.Problem(statusCode: 400, title: "maTram phải lớn hơn 0 hoặc null (mặc định toàn mạng lưới)");
    if (req.DonGiaKwh < 0 || req.PhiThoiGianMoiPhut is < 0 || req.PhiDichVu is < 0)
        return Results.Problem(statusCode: 400, title: "Đơn giá và phụ phí không được âm");

    var loaiTru = NormalizeLoaiTru(req.LoaiTru);
    if (string.IsNullOrEmpty(loaiTru))
        return Results.Problem(statusCode: 400, title: "loaiTru phải là ALL, THUONG, NHANH hoặc SIEU_NHANH");

    var khungGio = NormalizeKhungGio(req.KhungGio);
    if (string.IsNullOrEmpty(khungGio))
        return Results.Problem(statusCode: 400, title: "khungGio phải là ALL, THAP_DIEM, BINH_THUONG hoặc CAO_DIEM");

    if (!TryParseTime(req.GioBatDau, out var gioBatDau) || !TryParseTime(req.GioKetThuc, out var gioKetThuc))
        return Results.Problem(statusCode: 400, title: "gioBatDau / gioKetThuc phải đúng định dạng HH:mm");
    if (gioBatDau.HasValue != gioKetThuc.HasValue)
        return Results.Problem(statusCode: 400, title: "Cần truyền đủ cả gioBatDau và gioKetThuc hoặc để trống cả hai");

    var apDungTu = req.ApDungTu ?? DateTime.UtcNow;
    if (req.ApDungDen.HasValue && req.ApDungDen.Value <= apDungTu)
        return Results.Problem(statusCode: 400, title: "apDungDen phải sau apDungTu");

    var entity = new DonGiaSac
    {
        MaTram = req.MaTram,
        TenDonGia = req.TenDonGia.Trim(),
        LoaiTru = loaiTru,
        KhungGio = khungGio,
        GioBatDau = gioBatDau,
        GioKetThuc = gioKetThuc,
        DonGiaKwh = Math.Round(req.DonGiaKwh, 0),
        PhiThoiGianMoiPhut = Math.Round(req.PhiThoiGianMoiPhut ?? 0m, 0),
        PhiDichVu = Math.Round(req.PhiDichVu ?? 0m, 0),
        ApDungTu = apDungTu,
        ApDungDen = req.ApDungDen,
        TrangThai = "HOAT_DONG",
        MoTa = req.MoTa?.Trim(),
        NgayTao = DateTime.UtcNow,
        NgayCapNhat = DateTime.UtcNow
    };

    db.DonGiaSacs.Add(entity);
    await db.SaveChangesAsync();

    return Results.Created($"/tariffs/{entity.MaDonGia}", ToDto(entity));
}).RequireAuthorization();

// 2. UpdateTariff: PUT /tariffs/{maDonGia} (QUAN_TRI, NHAN_VIEN)
tariffs.MapPut("/{maDonGia:long}", async (HttpContext ctx, long maDonGia, UpdateTariffRequest req, TariffDbContext db) =>
{
    if (!IsStaffOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên hoặc nhân viên được cập nhật đơn giá");

    var entity = await db.DonGiaSacs.FirstOrDefaultAsync(x => x.MaDonGia == maDonGia);
    if (entity is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy đơn giá");

    if (string.IsNullOrWhiteSpace(req.TenDonGia))
        return Results.Problem(statusCode: 400, title: "Tên đơn giá không được để trống");
    if (req.MaTram is <= 0)
        return Results.Problem(statusCode: 400, title: "maTram phải lớn hơn 0 hoặc null");
    if (req.DonGiaKwh < 0 || req.PhiThoiGianMoiPhut is < 0 || req.PhiDichVu is < 0)
        return Results.Problem(statusCode: 400, title: "Đơn giá và phụ phí không được âm");

    var loaiTru = NormalizeLoaiTru(req.LoaiTru);
    if (string.IsNullOrEmpty(loaiTru))
        return Results.Problem(statusCode: 400, title: "loaiTru phải là ALL, THUONG, NHANH hoặc SIEU_NHANH");

    var khungGio = NormalizeKhungGio(req.KhungGio);
    if (string.IsNullOrEmpty(khungGio))
        return Results.Problem(statusCode: 400, title: "khungGio phải là ALL, THAP_DIEM, BINH_THUONG hoặc CAO_DIEM");

    if (!TryParseTime(req.GioBatDau, out var gioBatDau) || !TryParseTime(req.GioKetThuc, out var gioKetThuc))
        return Results.Problem(statusCode: 400, title: "gioBatDau / gioKetThuc phải đúng định dạng HH:mm");
    if (gioBatDau.HasValue != gioKetThuc.HasValue)
        return Results.Problem(statusCode: 400, title: "Cần truyền đủ cả gioBatDau và gioKetThuc hoặc để trống cả hai");

    var apDungTu = req.ApDungTu ?? entity.ApDungTu;
    if (req.ApDungDen.HasValue && req.ApDungDen.Value <= apDungTu)
        return Results.Problem(statusCode: 400, title: "apDungDen phải sau apDungTu");

    entity.MaTram = req.MaTram;
    entity.TenDonGia = req.TenDonGia.Trim();
    entity.LoaiTru = loaiTru;
    entity.KhungGio = khungGio;
    entity.GioBatDau = gioBatDau;
    entity.GioKetThuc = gioKetThuc;
    entity.DonGiaKwh = Math.Round(req.DonGiaKwh, 0);
    entity.PhiThoiGianMoiPhut = Math.Round(req.PhiThoiGianMoiPhut ?? 0m, 0);
    entity.PhiDichVu = Math.Round(req.PhiDichVu ?? 0m, 0);
    entity.ApDungTu = apDungTu;
    entity.ApDungDen = req.ApDungDen;
    entity.MoTa = req.MoTa?.Trim();
    entity.NgayCapNhat = DateTime.UtcNow;

    await db.SaveChangesAsync();
    return Results.Ok(ToDto(entity));
}).RequireAuthorization();

// 3. UpdateTariffStatus: PATCH /tariffs/{maDonGia}/status (QUAN_TRI, NHAN_VIEN)
tariffs.MapPatch("/{maDonGia:long}/status", async (HttpContext ctx, long maDonGia, UpdateTariffStatusRequest req, TariffDbContext db) =>
{
    if (!IsStaffOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên hoặc nhân viên được đổi trạng thái đơn giá");

    var status = (req.TrangThai ?? "").Trim().ToUpperInvariant();
    if (status is not ("HOAT_DONG" or "NGUNG_AP_DUNG"))
        return Results.Problem(statusCode: 400, title: "trangThai phải là HOAT_DONG hoặc NGUNG_AP_DUNG");

    var entity = await db.DonGiaSacs.FirstOrDefaultAsync(x => x.MaDonGia == maDonGia);
    if (entity is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy đơn giá");

    entity.TrangThai = status;
    entity.NgayCapNhat = DateTime.UtcNow;
    await db.SaveChangesAsync();

    return Results.Ok(ToDto(entity));
}).RequireAuthorization();

// 3b. DeleteTariff: DELETE /tariffs/{maDonGia} (QUAN_TRI, NHAN_VIEN)
tariffs.MapDelete("/{maDonGia:long}", async (HttpContext ctx, long maDonGia, TariffDbContext db) =>
{
    if (!IsStaffOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên hoặc nhân viên được xóa đơn giá");

    var entity = await db.DonGiaSacs.FirstOrDefaultAsync(x => x.MaDonGia == maDonGia);
    if (entity is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy đơn giá");

    db.DonGiaSacs.Remove(entity);
    await db.SaveChangesAsync();

    return Results.NoContent();
}).RequireAuthorization();

// 4. ListTariffs: GET /tariffs (Đã đăng nhập hoặc Nội bộ)
tariffs.MapGet("/", async (
    HttpContext ctx,
    long? maTram,
    string? loaiTru,
    string? khungGio,
    string? trangThai,
    string? tuKhoa,
    bool? chiMacDinh,
    int? page,
    int? pageSize,
    TariffDbContext db) =>
{
    if (!IsInternalOrAuthenticated(ctx))
        return Results.Unauthorized();

    var p = page is > 0 ? page.Value : 1;
    var ps = pageSize is > 0 and <= 100 ? pageSize.Value : 20;

    var q = db.DonGiaSacs.AsNoTracking().AsQueryable();

    if (chiMacDinh == true)
        q = q.Where(x => x.MaTram == null);
    else if (maTram.HasValue)
        q = q.Where(x => x.MaTram == maTram.Value);

    if (!string.IsNullOrWhiteSpace(loaiTru))
    {
        var lt = NormalizeLoaiTru(loaiTru);
        if (!string.IsNullOrEmpty(lt)) q = q.Where(x => x.LoaiTru == lt);
    }

    if (!string.IsNullOrWhiteSpace(khungGio))
    {
        var kg = NormalizeKhungGio(khungGio);
        if (!string.IsNullOrEmpty(kg)) q = q.Where(x => x.KhungGio == kg);
    }

    if (!string.IsNullOrWhiteSpace(trangThai))
    {
        var st = trangThai.Trim().ToUpperInvariant();
        q = q.Where(x => x.TrangThai == st);
    }

    if (!string.IsNullOrWhiteSpace(tuKhoa))
    {
        var kw = tuKhoa.Trim().ToLowerInvariant();
        q = q.Where(x => x.TenDonGia.ToLower().Contains(kw) || (x.MoTa != null && x.MoTa.ToLower().Contains(kw)));
    }

    var total = await q.CountAsync();
    var rows = await q
        .OrderByDescending(x => x.MaTram.HasValue)
        .ThenBy(x => x.MaTram)
        .ThenByDescending(x => x.MaDonGia)
        .Skip((p - 1) * ps)
        .Take(ps)
        .ToListAsync();

    return Results.Ok(new { items = rows.Select(ToDto).ToList(), page = p, pageSize = ps, total });
}).AllowAnonymous();

// 5. GetTariff (by ID): GET /tariffs/{maDonGia}
tariffs.MapGet("/{maDonGia:long}", async (HttpContext ctx, long maDonGia, TariffDbContext db) =>
{
    if (!IsInternalOrAuthenticated(ctx))
        return Results.Unauthorized();

    var entity = await db.DonGiaSacs.AsNoTracking().FirstOrDefaultAsync(x => x.MaDonGia == maDonGia);
    return entity is null
        ? Results.Problem(statusCode: 404, title: "Không tìm thấy đơn giá")
        : Results.Ok(ToDto(entity));
}).AllowAnonymous();

// 6. GetTariff (Applicable lookup): GET /tariffs/applicable?maTram=...&loaiTru=...&congSuatKw=...&thoiDiem=...
tariffs.MapGet("/applicable", async (
    HttpContext ctx,
    long? maTram,
    string? loaiTru,
    decimal? congSuatKw,
    string? khungGio,
    DateTime? thoiDiem,
    TariffDbContext db) =>
{
    if (!IsInternalOrAuthenticated(ctx))
        return Results.Unauthorized();

    var targetUtc = thoiDiem?.ToUniversalTime() ?? DateTime.UtcNow;
    // Quy đổi sang giờ Việt Nam (UTC+7) để đối chiếu khung giờ cao điểm / thấp điểm
    var localTime = TimeOnly.FromDateTime(targetUtc.AddHours(7));
    var targetKhungGio = !string.IsNullOrWhiteSpace(khungGio)
        ? NormalizeKhungGio(khungGio)
        : DetermineTimeSlot(localTime);
    if (string.IsNullOrEmpty(targetKhungGio)) targetKhungGio = "BINH_THUONG";

    var targetLoaiTru = NormalizeLoaiTru(loaiTru, congSuatKw);
    if (string.IsNullOrEmpty(targetLoaiTru)) targetLoaiTru = "ALL";

    var candidates = await db.DonGiaSacs.AsNoTracking()
        .Where(x => x.TrangThai == "HOAT_DONG" &&
                    x.ApDungTu <= targetUtc &&
                    (x.ApDungDen == null || x.ApDungDen >= targetUtc) &&
                    (x.MaTram == null || (maTram.HasValue && x.MaTram == maTram.Value)))
        .ToListAsync();

    var hasExplicitKhungGio = !string.IsNullOrWhiteSpace(khungGio);
    var matched = candidates
        .Where(x =>
            (x.LoaiTru == "ALL" || x.LoaiTru == targetLoaiTru) &&
            (x.KhungGio == "ALL" || x.KhungGio == targetKhungGio) &&
            (hasExplicitKhungGio && !thoiDiem.HasValue || IsTimeInRange(localTime, x.GioBatDau, x.GioKetThuc)))
        .OrderByDescending(x => maTram.HasValue && x.MaTram == maTram.Value ? 1 : 0) // Ưu tiên đơn giá riêng của trạm
        .ThenByDescending(x => x.LoaiTru == targetLoaiTru ? 2 : (x.LoaiTru == "ALL" ? 1 : 0)) // Ưu tiên đúng loại trụ
        .ThenByDescending(x => x.KhungGio == targetKhungGio ? 2 : (x.KhungGio == "ALL" ? 1 : 0)) // Ưu tiên đúng khung giờ
        .ThenByDescending(x => x.GioBatDau.HasValue ? 1 : 0)
        .ThenByDescending(x => x.ApDungTu)
        .ThenByDescending(x => x.MaDonGia)
        .FirstOrDefault();

    if (matched is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy đơn giá phù hợp đang hiệu lực");

    return Results.Ok(new
    {
        maDonGia = matched.MaDonGia,
        maTram = matched.MaTram,
        tenDonGia = matched.TenDonGia,
        loaiTruApDung = matched.LoaiTru,
        khungGioApDung = matched.KhungGio,
        khungGioThucTe = targetKhungGio,
        loaiTruThucTe = targetLoaiTru,
        thoiDiemTraCuuUtc = targetUtc,
        donGiaKwh = matched.DonGiaKwh,
        phiThoiGianMoiPhut = matched.PhiThoiGianMoiPhut,
        phiDichVu = matched.PhiDichVu,
        laDonGiaMacDinh = matched.MaTram is null
    });
}).AllowAnonymous();

app.Run();
