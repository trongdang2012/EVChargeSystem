using EVCharge.Report;
using EVCharge.Report.Data;
using EVCharge.Shared;
using EVCharge.Shared.Security;
using Microsoft.EntityFrameworkCore;

// Dịch vụ: Báo cáo và Thống kê  |  Cổng: 5110  |  Người phụ trách: Trọng
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

builder.Services.AddDbContext<ReportDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Report") ?? "Data Source=evcharge_report.db"));

var app = builder.Build();
var internalApiKey = app.Configuration["InternalAuth:ApiKey"] ?? "EVCHARGE_INTERNAL_DEV_KEY";

bool IsInternalOrAdmin(HttpContext ctx)
{
    if (ctx.Request.Headers.TryGetValue("X-Internal-Key", out var k) && k == internalApiKey)
        return true;
    return ctx.User.Identity?.IsAuthenticated == true && ctx.User.IsInRole(Roles.QuanTri);
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ReportDbContext>();
    db.Database.EnsureCreated();
}

app.UseEvChargeDefaults();

var reports = app.MapGroup("/reports");

reports.MapGet("/ping", () => Results.Ok(new { service = "EVCharge.Report", owner = "Trọng" })).AllowAnonymous();
reports.MapGet("/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
    Results.Ok(new { service = "EVCharge.Report", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
    .RequireAuthorization();

// 1. RecordEvent: POST /reports/events (Nội bộ / Admin kiểm thử — idempotent)
reports.MapPost("/events", async (HttpContext ctx, RecordEventRequest req, ReportDbContext db) =>
{
    if (!IsInternalOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ dịch vụ nội bộ hoặc quản trị viên được phép ghi nhận sự kiện");

    var eventType = (req.LoaiSuKien ?? "").Trim().ToUpperInvariant();
    if (eventType is not ("DAT_CHO" or "PHIEN_SAC" or "THANH_TOAN"))
        return Results.Problem(statusCode: 400, title: "loaiSuKien phải là DAT_CHO, PHIEN_SAC hoặc THANH_TOAN");
    if (req.MaThamChieu <= 0 || req.MaTaiKhoan <= 0 || req.MaTram <= 0 || string.IsNullOrWhiteSpace(req.TrangThai))
        return Results.Problem(statusCode: 400, title: "Thiếu mã tham chiếu, tài khoản, trạm hoặc trạng thái");
    if (req.SoTien is < 0)
        return Results.Problem(statusCode: 400, title: "Số tiền không được âm");

    // Idempotency: không ghi trùng cặp (loai_su_kien, ma_tham_chieu)
    var exists = await db.LichSuHoatDongs.AnyAsync(x => x.LoaiSuKien == eventType && x.MaThamChieu == req.MaThamChieu);
    if (exists)
        return Results.Accepted(value: new { daGhiNhan = true });

    var eventTime = req.ThoiGian ?? req.ThoiGianKetThuc ?? req.ThoiGianBatDau ?? DateTime.UtcNow;
    var status = req.TrangThai.Trim().ToUpperInvariant();

    var start = req.ThoiGianBatDau ?? (eventType == "PHIEN_SAC" && req.SoPhutSuDung is > 0
        ? eventTime.AddMinutes(-req.SoPhutSuDung.Value)
        : req.ThoiGian);
    var end = req.ThoiGianKetThuc ?? req.ThoiGian;

    var history = new LichSuHoatDong
    {
        LoaiSuKien = eventType,
        MaThamChieu = req.MaThamChieu,
        MaTaiKhoan = req.MaTaiKhoan,
        MaTram = req.MaTram,
        KhuVuc = req.KhuVuc?.Trim(),
        MaTruSac = req.MaTruSac,
        SoTien = req.SoTien,
        DienNangKwh = req.DienNangKwh,
        TrangThai = status,
        ThoiGianBatDau = start,
        ThoiGianKetThuc = end,
        ThoiDiemGhiNhan = DateTime.UtcNow
    };
    db.LichSuHoatDongs.Add(history);

    var day = DateOnly.FromDateTime(eventTime);
    var stat = await db.ThongKeNgays.FirstOrDefaultAsync(x => x.Ngay == day && x.MaTram == req.MaTram);
    if (stat is null)
    {
        stat = new ThongKeNgay
        {
            Ngay = day,
            MaTram = req.MaTram,
            KhuVuc = req.KhuVuc?.Trim(),
            NgayCapNhat = DateTime.UtcNow
        };
        db.ThongKeNgays.Add(stat);
    }
    else if (!string.IsNullOrWhiteSpace(req.KhuVuc) && string.IsNullOrWhiteSpace(stat.KhuVuc))
    {
        stat.KhuVuc = req.KhuVuc.Trim();
    }

    if (eventType == "THANH_TOAN" && status == "THANH_CONG")
    {
        stat.TongDoanhThu += req.SoTien ?? 0;
        stat.SoGiaoDich += 1;
    }
    else if (eventType == "DAT_CHO")
    {
        stat.SoLuotDatCho += 1;
    }
    else if (eventType == "PHIEN_SAC" && status is "HOAN_TAT" or "HOAN_THANH")
    {
        stat.SoPhienSac += 1;
        stat.TongDienNangKwh += req.DienNangKwh ?? 0;
        var minutes = req.SoPhutSuDung ?? (start.HasValue && end.HasValue && end > start
            ? (int)Math.Round((end.Value - start.Value).TotalMinutes)
            : 0);
        stat.TongPhutSuDung += Math.Max(0, minutes);
    }
    stat.NgayCapNhat = DateTime.UtcNow;

    await db.SaveChangesAsync();
    return Results.Accepted(value: new { daGhiNhan = true });
}).AllowAnonymous();

// 2. GetChargingHistory: GET /reports/history (KHACH_HANG của mình, NHAN_VIEN, QUAN_TRI)
reports.MapGet("/history", async (
    HttpContext ctx,
    long? maTaiKhoan,
    string? loai,
    DateOnly? tuNgay,
    DateOnly? denNgay,
    int? page,
    int? pageSize,
    ReportDbContext db) =>
{
    var callerId = ctx.User.GetAccountId();
    var isStaffOrAdmin = ctx.User.IsInRole(Roles.NhanVien) || ctx.User.IsInRole(Roles.QuanTri);

    long? targetAccount = maTaiKhoan;
    if (!isStaffOrAdmin)
    {
        if (callerId is null) return Results.Unauthorized();
        if (targetAccount.HasValue && targetAccount.Value != callerId.Value)
            return Results.Problem(statusCode: 403, title: "Khách hàng chỉ được xem lịch sử của chính mình");
        targetAccount = callerId.Value;
    }

    var p = page is > 0 ? page.Value : 1;
    var ps = pageSize is > 0 and <= 100 ? pageSize.Value : 20;

    var q = db.LichSuHoatDongs.AsNoTracking().AsQueryable();
    if (targetAccount.HasValue) q = q.Where(x => x.MaTaiKhoan == targetAccount.Value);
    if (!string.IsNullOrWhiteSpace(loai))
    {
        var type = loai.Trim().ToUpperInvariant();
        q = q.Where(x => x.LoaiSuKien == type);
    }
    if (tuNgay.HasValue)
    {
        var fromDt = tuNgay.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        q = q.Where(x => (x.ThoiGianKetThuc ?? x.ThoiGianBatDau ?? x.ThoiDiemGhiNhan) >= fromDt);
    }
    if (denNgay.HasValue)
    {
        var toDt = denNgay.Value.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
        q = q.Where(x => (x.ThoiGianKetThuc ?? x.ThoiGianBatDau ?? x.ThoiDiemGhiNhan) <= toDt);
    }

    var total = await q.CountAsync();
    var items = await q
        .OrderByDescending(x => x.ThoiDiemGhiNhan)
        .Skip((p - 1) * ps)
        .Take(ps)
        .Select(x => new
        {
            maBanGhi = x.MaBanGhi,
            loaiSuKien = x.LoaiSuKien,
            maThamChieu = x.MaThamChieu,
            maTaiKhoan = x.MaTaiKhoan,
            maTram = x.MaTram,
            khuVuc = x.KhuVuc,
            maTruSac = x.MaTruSac,
            soTien = x.SoTien,
            dienNangKwh = x.DienNangKwh,
            trangThai = x.TrangThai,
            thoiGianBatDau = x.ThoiGianBatDau,
            thoiGianKetThuc = x.ThoiGianKetThuc,
            thoiDiemGhiNhan = x.ThoiDiemGhiNhan
        })
        .ToListAsync();

    return Results.Ok(new { items, page = p, pageSize = ps, total });
}).RequireAuthorization();

// 3. GetRevenueReport: GET /reports/revenue (QUAN_TRI)
reports.MapGet("/revenue", async (
    DateOnly? tuNgay,
    DateOnly? denNgay,
    long? maTram,
    string? khuVuc,
    ReportDbContext db) =>
{
    var from = tuNgay ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
    var to = denNgay ?? DateOnly.FromDateTime(DateTime.UtcNow);

    var q = db.ThongKeNgays.AsNoTracking().Where(x => x.Ngay >= from && x.Ngay <= to);
    if (maTram.HasValue) q = q.Where(x => x.MaTram == maTram.Value);
    if (!string.IsNullOrWhiteSpace(khuVuc))
    {
        var kv = khuVuc.Trim().ToLowerInvariant();
        q = q.Where(x => x.KhuVuc != null && x.KhuVuc.ToLower() == kv);
    }

    var rows = await q.ToListAsync();
    var chiTiet = rows
        .GroupBy(x => x.Ngay)
        .OrderBy(g => g.Key)
        .Select(g => new
        {
            ngay = g.Key.ToString("yyyy-MM-dd"),
            doanhThu = g.Sum(x => x.TongDoanhThu),
            soGiaoDich = g.Sum(x => x.SoGiaoDich)
        })
        .ToList();

    return Results.Ok(new
    {
        tuNgay = from.ToString("yyyy-MM-dd"),
        denNgay = to.ToString("yyyy-MM-dd"),
        tongDoanhThu = chiTiet.Sum(x => x.doanhThu),
        soGiaoDich = chiTiet.Sum(x => x.soGiaoDich),
        chiTiet
    });
}).RequireAuthorization(p => p.RequireRole(Roles.QuanTri));

// 4. GetUsageReport: GET /reports/usage (QUAN_TRI)
reports.MapGet("/usage", async (
    DateOnly? tuNgay,
    DateOnly? denNgay,
    long? maTram,
    long? maTruSac,
    ReportDbContext db) =>
{
    var from = tuNgay ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
    var to = denNgay ?? DateOnly.FromDateTime(DateTime.UtcNow);

    if (maTruSac.HasValue)
    {
        var fromDt = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var toDt = to.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);

        var qh = db.LichSuHoatDongs.AsNoTracking()
            .Where(x => x.MaTruSac == maTruSac.Value &&
                        (x.ThoiGianKetThuc ?? x.ThoiGianBatDau ?? x.ThoiDiemGhiNhan) >= fromDt &&
                        (x.ThoiGianKetThuc ?? x.ThoiGianBatDau ?? x.ThoiDiemGhiNhan) <= toDt);
        if (maTram.HasValue) qh = qh.Where(x => x.MaTram == maTram.Value);

        var events = await qh.ToListAsync();
        var byDay = events
            .GroupBy(x => DateOnly.FromDateTime(x.ThoiGianKetThuc ?? x.ThoiGianBatDau ?? x.ThoiDiemGhiNhan))
            .OrderBy(g => g.Key)
            .Select(g => new
            {
                ngay = g.Key.ToString("yyyy-MM-dd"),
                soLuotDatCho = g.Count(x => x.LoaiSuKien == "DAT_CHO"),
                soPhienSac = g.Count(x => x.LoaiSuKien == "PHIEN_SAC" && x.TrangThai is "HOAN_TAT" or "HOAN_THANH"),
                tongDienNangKwh = g.Where(x => x.LoaiSuKien == "PHIEN_SAC").Sum(x => x.DienNangKwh ?? 0),
                tongPhutSuDung = g.Where(x => x.LoaiSuKien == "PHIEN_SAC" && x.ThoiGianBatDau.HasValue && x.ThoiGianKetThuc.HasValue)
                    .Sum(x => Math.Max(0, (int)Math.Round((x.ThoiGianKetThuc!.Value - x.ThoiGianBatDau!.Value).TotalMinutes)))
            })
            .ToList();

        return Results.Ok(new
        {
            tuNgay = from.ToString("yyyy-MM-dd"),
            denNgay = to.ToString("yyyy-MM-dd"),
            soLuotDatCho = byDay.Sum(x => x.soLuotDatCho),
            soPhienSac = byDay.Sum(x => x.soPhienSac),
            tongPhutSuDung = byDay.Sum(x => x.tongPhutSuDung),
            tongDienNangKwh = byDay.Sum(x => x.tongDienNangKwh),
            chiTiet = byDay
        });
    }

    var q = db.ThongKeNgays.AsNoTracking().Where(x => x.Ngay >= from && x.Ngay <= to);
    if (maTram.HasValue) q = q.Where(x => x.MaTram == maTram.Value);

    var rows = await q.ToListAsync();
    var chiTiet = rows
        .GroupBy(x => x.Ngay)
        .OrderBy(g => g.Key)
        .Select(g => new
        {
            ngay = g.Key.ToString("yyyy-MM-dd"),
            soLuotDatCho = g.Sum(x => x.SoLuotDatCho),
            soPhienSac = g.Sum(x => x.SoPhienSac),
            tongDienNangKwh = g.Sum(x => x.TongDienNangKwh),
            tongPhutSuDung = g.Sum(x => x.TongPhutSuDung)
        })
        .ToList();

    return Results.Ok(new
    {
        tuNgay = from.ToString("yyyy-MM-dd"),
        denNgay = to.ToString("yyyy-MM-dd"),
        soLuotDatCho = chiTiet.Sum(x => x.soLuotDatCho),
        soPhienSac = chiTiet.Sum(x => x.soPhienSac),
        tongPhutSuDung = chiTiet.Sum(x => x.tongPhutSuDung),
        tongDienNangKwh = chiTiet.Sum(x => x.tongDienNangKwh),
        chiTiet
    });
}).RequireAuthorization(p => p.RequireRole(Roles.QuanTri));

// 5. GetMySpending: GET /reports/my-spending (Thống kê chi tiêu sạc của chính khách hàng)
reports.MapGet("/my-spending", async (
    HttpContext ctx,
    string? cheDo,
    DateOnly? tuNgay,
    DateOnly? denNgay,
    int? soNgay,
    ReportDbContext db) =>
{
    var callerId = ctx.User.GetAccountId();
    if (callerId is null) return Results.Unauthorized();

    var mode = (cheDo ?? "NGAY").Trim().ToUpperInvariant();
    var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

    DateOnly from;
    DateOnly to = denNgay ?? today;

    if (mode == "TUY_CHON")
    {
        if (tuNgay.HasValue)
        {
            from = tuNgay.Value;
        }
        else
        {
            var days = Math.Clamp(soNgay ?? 7, 1, 3650);
            from = to.AddDays(-(days - 1));
        }
    }
    else if (mode == "THANG")
    {
        from = tuNgay ?? new DateOnly(to.Year, 1, 1);
    }
    else if (mode == "NAM")
    {
        from = tuNgay ?? new DateOnly(Math.Max(2020, to.Year - 4), 1, 1);
    }
    else // NGAY
    {
        mode = "NGAY";
        from = tuNgay ?? to.AddDays(-13);
    }

    if (from > to) (from, to) = (to, from);

    var fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
    var toUtc = to.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc).AddHours(-7);

    var rows = await db.LichSuHoatDongs.AsNoTracking()
        .Where(x => x.MaTaiKhoan == callerId.Value
                    && (x.LoaiSuKien == "THANH_TOAN" || x.LoaiSuKien == "PHIEN_SAC")
                    && (x.ThoiGianKetThuc ?? x.ThoiGianBatDau ?? x.ThoiDiemGhiNhan) >= fromUtc
                    && (x.ThoiGianKetThuc ?? x.ThoiGianBatDau ?? x.ThoiDiemGhiNhan) <= toUtc)
        .ToListAsync();

    static DateTime ToVnTime(LichSuHoatDong r) =>
        DateTime.SpecifyKind(r.ThoiGianKetThuc ?? r.ThoiGianBatDau ?? r.ThoiDiemGhiNhan, DateTimeKind.Utc).AddHours(7);

    var payments = rows.Where(x => x.LoaiSuKien == "THANH_TOAN" && x.TrangThai == "THANH_CONG").ToList();
    var sessions = rows.Where(x => x.LoaiSuKien == "PHIEN_SAC" && x.TrangThai is "HOAN_TAT" or "HOAN_THANH").ToList();

    string GetKey(DateTime dt) => mode switch
    {
        "THANG" => dt.ToString("yyyy-MM"),
        "NAM" => dt.ToString("yyyy"),
        _ => dt.ToString("yyyy-MM-dd")
    };

    string FormatLabel(string key) => mode switch
    {
        "THANG" => DateTime.TryParseExact(key + "-01", "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var m)
            ? m.ToString("MM/yyyy") : key,
        "NAM" => key,
        _ => DateTime.TryParseExact(key, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var d)
            ? d.ToString("dd/MM/yyyy") : key
    };

    var allKeys = new HashSet<string>(
        payments.Select(p => GetKey(ToVnTime(p)))
        .Concat(sessions.Select(s => GetKey(ToVnTime(s)))));

    var chiTiet = allKeys
        .OrderBy(k => k, StringComparer.Ordinal)
        .Select(k =>
        {
            var dayPay = payments.Where(p => GetKey(ToVnTime(p)) == k).ToList();
            var daySes = sessions.Where(s => GetKey(ToVnTime(s)) == k).ToList();
            return new
            {
                khoa = k,
                nhan = FormatLabel(k),
                tongTien = dayPay.Sum(x => x.SoTien ?? 0m),
                soGiaoDich = dayPay.Count,
                soPhienSac = daySes.Count,
                dienNangKwh = daySes.Sum(x => x.DienNangKwh ?? 0m)
            };
        })
        .ToList();

    return Results.Ok(new
    {
        cheDo = mode,
        tuNgay = from.ToString("yyyy-MM-dd"),
        denNgay = to.ToString("yyyy-MM-dd"),
        tongTienDaSac = payments.Sum(x => x.SoTien ?? 0m),
        soGiaoDich = payments.Count,
        soPhienSac = sessions.Count,
        tongDienNangKwh = sessions.Sum(x => x.DienNangKwh ?? 0m),
        chiTiet
    });
}).RequireAuthorization();

app.Run();
