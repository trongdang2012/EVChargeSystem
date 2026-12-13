using EVCharge.Shared;
using EVCharge.Shared.Security;
using EVCharge.Station;
using EVCharge.Station.Data;
using Microsoft.EntityFrameworkCore;

// Dịch vụ: Trạm sạc và Tìm kiếm  |  Cổng: 5103  |  Người phụ trách: Chí
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

builder.Services.AddDbContext<StationDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Station") ?? "Data Source=evcharge_station.db"));

var app = builder.Build();
var internalApiKey = app.Configuration["InternalAuth:ApiKey"] ?? "EVCHARGE_INTERNAL_DEV_KEY";

bool IsInternal(HttpContext ctx) =>
    ctx.Request.Headers.TryGetValue("X-Internal-Key", out var k) && k == internalApiKey;

bool IsAdmin(HttpContext ctx) =>
    ctx.User.Identity?.IsAuthenticated == true && ctx.User.IsInRole(Roles.QuanTri);

bool CanManageDeviceStatus(HttpContext ctx) =>
    IsInternal(ctx) ||
    (ctx.User.Identity?.IsAuthenticated == true &&
     (ctx.User.IsInRole(Roles.NhanVien) || ctx.User.IsInRole(Roles.QuanTri)));

static string NormalizeStatus(string? value, string fallback) =>
    string.IsNullOrWhiteSpace(value) ? fallback : value.Trim().ToUpperInvariant();

static object MapPort(CongSac p) => new
{
    maCongSac = p.MaCongSac,
    maTruSac = p.MaTruSac,
    tenCong = p.TenCong,
    maLoaiDauSac = p.MaLoaiDauSac,
    trangThai = p.TrangThai
};

static object MapCharger(TruSac c, IEnumerable<CongSac> ports) => new
{
    maTruSac = c.MaTruSac,
    maTram = c.MaTram,
    tenTru = c.TenTru,
    maQr = c.MaQr,
    congSuatKw = c.CongSuatKw,
    trangThai = c.TrangThai,
    ngayCapNhat = c.NgayCapNhat,
    congSacs = ports.Select(MapPort).ToList()
};

static object MapChargerDetail(TruSac c, TramSac? st, IEnumerable<CongSac> ports) => new
{
    maTruSac = c.MaTruSac,
    maTram = c.MaTram,
    tenTram = st?.TenTram,
    khuVuc = st?.KhuVuc,
    tenTru = c.TenTru,
    maQr = c.MaQr,
    congSuatKw = c.CongSuatKw,
    trangThai = c.TrangThai,
    ngayCapNhat = c.NgayCapNhat,
    congSacs = ports.Select(MapPort).ToList()
};

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<StationDbContext>();
    db.Database.EnsureCreated();

    if (app.Environment.IsDevelopment() && !db.TramSacs.Any())
    {
        // Dữ liệu mẫu khớp ID trạm (12, 15) và trụ (3, 4, 7) trong SimulatorService
        db.TramSacs.AddRange(
            new TramSac
            {
                MaTram = 12,
                TenTram = "Trạm sạc Nguyễn Huệ",
                DiaChi = "120 Nguyễn Huệ, TP. Pleiku",
                KhuVuc = "Gia Lai",
                ViDo = 13.9833,
                KinhDo = 108.0000,
                TrangThai = StationStatuses.HoatDong
            },
            new TramSac
            {
                MaTram = 15,
                TenTram = "Quảng trường Quy Nhơn",
                DiaChi = "01 Nguyễn Tất Thành, TP. Quy Nhơn",
                KhuVuc = "Gia Lai",
                ViDo = 13.7704,
                KinhDo = 109.2255,
                TrangThai = StationStatuses.HoatDong
            },
            new TramSac
            {
                MaTram = 16,
                TenTram = "Trạm sạc Bạch Đằng",
                DiaChi = "50 Bạch Đằng, Hải Châu",
                KhuVuc = "Đà Nẵng",
                ViDo = 16.0678,
                KinhDo = 108.2244,
                TrangThai = StationStatuses.HoatDong
            });

        db.TruSacs.AddRange(
            new TruSac
            {
                MaTruSac = 3,
                MaTram = 12,
                TenTru = "Trụ DC 60kW #A1",
                MaQr = "EV-TRU-03",
                CongSuatKw = 60m,
                TrangThai = ChargerStatuses.Trong
            },
            new TruSac
            {
                MaTruSac = 4,
                MaTram = 12,
                TenTru = "Trụ AC 22kW #A2",
                MaQr = "EV-TRU-04",
                CongSuatKw = 22m,
                TrangThai = ChargerStatuses.Trong
            },
            new TruSac
            {
                MaTruSac = 7,
                MaTram = 15,
                TenTru = "Trụ Siêu nhanh 120kW #B1",
                MaQr = "EV-TRU-07",
                CongSuatKw = 120m,
                TrangThai = ChargerStatuses.Trong
            },
            new TruSac
            {
                MaTruSac = 8,
                MaTram = 16,
                TenTru = "Trụ DC 50kW #DN1",
                MaQr = "EV-TRU-08",
                CongSuatKw = 50m,
                TrangThai = ChargerStatuses.Trong
            },
            new TruSac
            {
                MaTruSac = 9,
                MaTram = 16,
                TenTru = "Trụ AC 11kW #DN2",
                MaQr = "EV-TRU-09",
                CongSuatKw = 11m,
                TrangThai = ChargerStatuses.BaoTri
            });

        db.CongSacs.AddRange(
            new CongSac { MaCongSac = 1, MaTruSac = 3, TenCong = "Cổng 1 - CCS2", MaLoaiDauSac = 1, TrangThai = ChargerStatuses.Trong },
            new CongSac { MaCongSac = 2, MaTruSac = 4, TenCong = "Cổng 1 - Type 2", MaLoaiDauSac = 3, TrangThai = ChargerStatuses.Trong },
            new CongSac { MaCongSac = 3, MaTruSac = 7, TenCong = "Cổng 1 - CCS2", MaLoaiDauSac = 1, TrangThai = ChargerStatuses.Trong },
            new CongSac { MaCongSac = 4, MaTruSac = 8, TenCong = "Cổng 1 - CHAdeMO", MaLoaiDauSac = 2, TrangThai = ChargerStatuses.Trong },
            new CongSac { MaCongSac = 5, MaTruSac = 9, TenCong = "Cổng 1 - GB/T", MaLoaiDauSac = 4, TrangThai = ChargerStatuses.BaoTri });

        db.SaveChanges();
    }
}

app.UseEvChargeDefaults();

var stations = app.MapGroup("/stations");

// Điểm cuối kiểm tra Gateway + JWT
stations.MapGet("/ping", () => Results.Ok(new { service = "EVCharge.Station", owner = "Chí" })).AllowAnonymous();
stations.MapGet("/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
        Results.Ok(new { service = "EVCharge.Station", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
    .RequireAuthorization();

// 1. Tìm kiếm & lọc trạm sạc (Công khai)
stations.MapGet("/", async (
    StationDbContext db,
    string? keyword,
    string? khuVuc,
    int? maLoaiDauSac,
    bool? chiConTrong,
    string? trangThai,
    int? page,
    int? pageSize) =>
{
    var currentPage = Math.Max(1, page ?? 1);
    var currentPageSize = Math.Clamp(pageSize ?? 20, 1, 100);

    var allStations = await db.TramSacs.AsNoTracking().OrderBy(x => x.MaTram).ToListAsync();
    var allChargers = await db.TruSacs.AsNoTracking().ToListAsync();
    var allPorts = await db.CongSacs.AsNoTracking().ToListAsync();

    var portsByCharger = allPorts.GroupBy(x => x.MaTruSac).ToDictionary(g => g.Key, g => g.ToList());
    var chargersByStation = allChargers.GroupBy(x => x.MaTram).ToDictionary(g => g.Key, g => g.ToList());

    var kw = keyword?.Trim();
    var area = khuVuc?.Trim();
    var stFilter = string.IsNullOrWhiteSpace(trangThai) ? null : trangThai.Trim().ToUpperInvariant();

    var filtered = allStations.Where(st =>
    {
        if (stFilter is not null && !st.TrangThai.Equals(stFilter, StringComparison.OrdinalIgnoreCase))
            return false;

        if (!string.IsNullOrEmpty(area) && !st.KhuVuc.Contains(area, StringComparison.OrdinalIgnoreCase))
            return false;

        if (!string.IsNullOrEmpty(kw) &&
            !st.TenTram.Contains(kw, StringComparison.OrdinalIgnoreCase) &&
            !st.DiaChi.Contains(kw, StringComparison.OrdinalIgnoreCase) &&
            !st.KhuVuc.Contains(kw, StringComparison.OrdinalIgnoreCase))
            return false;

        var stChargers = chargersByStation.GetValueOrDefault(st.MaTram) ?? [];

        if (chiConTrong == true)
        {
            if (st.TrangThai != StationStatuses.HoatDong ||
                !stChargers.Any(c => c.TrangThai == ChargerStatuses.Trong))
                return false;
        }

        if (maLoaiDauSac.HasValue)
        {
            var hasConnector = stChargers.Any(c =>
                (portsByCharger.GetValueOrDefault(c.MaTruSac) ?? []).Any(p => p.MaLoaiDauSac == maLoaiDauSac.Value));
            if (!hasConnector) return false;
        }

        return true;
    }).ToList();

    var total = filtered.Count;
    var items = filtered.Skip((currentPage - 1) * currentPageSize).Take(currentPageSize).Select(st =>
    {
        var stChargers = chargersByStation.GetValueOrDefault(st.MaTram) ?? [];
        var connectorIds = stChargers
            .SelectMany(c => portsByCharger.GetValueOrDefault(c.MaTruSac) ?? [])
            .Select(p => p.MaLoaiDauSac)
            .Distinct()
            .OrderBy(x => x)
            .ToList();

        return new
        {
            maTram = st.MaTram,
            tenTram = st.TenTram,
            diaChi = st.DiaChi,
            khuVuc = st.KhuVuc,
            viDo = st.ViDo,
            kinhDo = st.KinhDo,
            trangThai = st.TrangThai,
            tongSoTru = stChargers.Count,
            soTruTrong = stChargers.Count(c => c.TrangThai == ChargerStatuses.Trong),
            loaiDauSacHoTro = connectorIds,
            ngayTao = st.NgayTao
        };
    }).ToList();

    return Results.Ok(new { items, page = currentPage, pageSize = currentPageSize, total });
}).AllowAnonymous();

// 2. Chi tiết 1 trạm kèm danh sách trụ và cổng sạc (Công khai)
stations.MapGet("/{maTram:long}", async (long maTram, StationDbContext db) =>
{
    var st = await db.TramSacs.AsNoTracking().FirstOrDefaultAsync(x => x.MaTram == maTram);
    if (st is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy trạm sạc");

    var chargers = await db.TruSacs.AsNoTracking().Where(x => x.MaTram == maTram).OrderBy(x => x.MaTruSac).ToListAsync();
    var chargerIds = chargers.Select(x => x.MaTruSac).ToList();
    var ports = await db.CongSacs.AsNoTracking().Where(x => chargerIds.Contains(x.MaTruSac)).OrderBy(x => x.MaCongSac).ToListAsync();
    var portsByCharger = ports.GroupBy(x => x.MaTruSac).ToDictionary(g => g.Key, g => g.AsEnumerable());

    return Results.Ok(new
    {
        maTram = st.MaTram,
        tenTram = st.TenTram,
        diaChi = st.DiaChi,
        khuVuc = st.KhuVuc,
        viDo = st.ViDo,
        kinhDo = st.KinhDo,
        trangThai = st.TrangThai,
        ngayTao = st.NgayTao,
        truSacs = chargers.Select(c => MapCharger(c, portsByCharger.GetValueOrDefault(c.MaTruSac) ?? [])).ToList()
    });
}).AllowAnonymous();

// 3. Thêm trạm sạc mới (QUAN_TRI)
stations.MapPost("/", async (HttpContext ctx, CreateStationRequest req, StationDbContext db) =>
{
    if (!IsAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên mới được thêm trạm sạc");

    if (string.IsNullOrWhiteSpace(req.TenTram) || string.IsNullOrWhiteSpace(req.DiaChi) || string.IsNullOrWhiteSpace(req.KhuVuc))
        return Results.Problem(statusCode: 400, title: "Tên trạm, địa chỉ và khu vực không được để trống");

    var status = NormalizeStatus(req.TrangThai, StationStatuses.HoatDong);
    if (!StationStatuses.All.Contains(status))
        return Results.Problem(statusCode: 400, title: "Trạng thái trạm không hợp lệ (HOAT_DONG, BAO_TRI, NGUNG_HOAT_DONG)");

    var st = new TramSac
    {
        TenTram = req.TenTram.Trim(),
        DiaChi = req.DiaChi.Trim(),
        KhuVuc = req.KhuVuc.Trim(),
        ViDo = req.ViDo,
        KinhDo = req.KinhDo,
        TrangThai = status,
        NgayTao = DateTime.UtcNow
    };
    db.TramSacs.Add(st);
    await db.SaveChangesAsync();

    return Results.Created($"/stations/{st.MaTram}", new
    {
        maTram = st.MaTram,
        tenTram = st.TenTram,
        diaChi = st.DiaChi,
        khuVuc = st.KhuVuc,
        viDo = st.ViDo,
        kinhDo = st.KinhDo,
        trangThai = st.TrangThai,
        ngayTao = st.NgayTao
    });
}).RequireAuthorization();

// 4. Cập nhật trạm sạc (QUAN_TRI)
stations.MapPut("/{maTram:long}", async (HttpContext ctx, long maTram, UpdateStationRequest req, StationDbContext db) =>
{
    if (!IsAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên mới được cập nhật trạm sạc");

    var st = await db.TramSacs.FirstOrDefaultAsync(x => x.MaTram == maTram);
    if (st is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy trạm sạc");

    if (string.IsNullOrWhiteSpace(req.TenTram) || string.IsNullOrWhiteSpace(req.DiaChi) || string.IsNullOrWhiteSpace(req.KhuVuc))
        return Results.Problem(statusCode: 400, title: "Tên trạm, địa chỉ và khu vực không được để trống");

    var status = NormalizeStatus(req.TrangThai, st.TrangThai);
    if (!StationStatuses.All.Contains(status))
        return Results.Problem(statusCode: 400, title: "Trạng thái trạm không hợp lệ");

    st.TenTram = req.TenTram.Trim();
    st.DiaChi = req.DiaChi.Trim();
    st.KhuVuc = req.KhuVuc.Trim();
    st.ViDo = req.ViDo;
    st.KinhDo = req.KinhDo;
    st.TrangThai = status;
    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        maTram = st.MaTram,
        tenTram = st.TenTram,
        diaChi = st.DiaChi,
        khuVuc = st.KhuVuc,
        viDo = st.ViDo,
        kinhDo = st.KinhDo,
        trangThai = st.TrangThai,
        ngayTao = st.NgayTao
    });
}).RequireAuthorization();

// 5. Xóa trạm sạc (QUAN_TRI)
stations.MapDelete("/{maTram:long}", async (HttpContext ctx, long maTram, StationDbContext db) =>
{
    if (!IsAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên mới được xóa trạm sạc");

    var st = await db.TramSacs.FirstOrDefaultAsync(x => x.MaTram == maTram);
    if (st is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy trạm sạc");

    var hasActiveCharger = await db.TruSacs.AnyAsync(x => x.MaTram == maTram && x.TrangThai == ChargerStatuses.DangSac);
    if (hasActiveCharger)
        return Results.Problem(statusCode: 409, title: "Không thể xóa trạm khi đang có trụ đang sạc");

    db.TramSacs.Remove(st);
    await db.SaveChangesAsync();
    return Results.NoContent();
}).RequireAuthorization();

// 6. Danh sách trụ và cổng sạc của một trạm (Công khai)
stations.MapGet("/{maTram:long}/chargers", async (long maTram, StationDbContext db) =>
{
    if (!await db.TramSacs.AnyAsync(x => x.MaTram == maTram))
        return Results.Problem(statusCode: 404, title: "Không tìm thấy trạm sạc");

    var chargers = await db.TruSacs.AsNoTracking().Where(x => x.MaTram == maTram).OrderBy(x => x.MaTruSac).ToListAsync();
    var chargerIds = chargers.Select(x => x.MaTruSac).ToList();
    var ports = await db.CongSacs.AsNoTracking().Where(x => chargerIds.Contains(x.MaTruSac)).OrderBy(x => x.MaCongSac).ToListAsync();
    var portsByCharger = ports.GroupBy(x => x.MaTruSac).ToDictionary(g => g.Key, g => g.AsEnumerable());

    return Results.Ok(chargers.Select(c => MapCharger(c, portsByCharger.GetValueOrDefault(c.MaTruSac) ?? [])).ToList());
}).AllowAnonymous();

// 7. Chi tiết 1 trụ sạc theo ID hoặc mã QR (Công khai — hỗ trợ App/Reservation/Session)
stations.MapGet("/chargers/{maTruSac:long}", async (long maTruSac, StationDbContext db) =>
{
    var c = await db.TruSacs.AsNoTracking().FirstOrDefaultAsync(x => x.MaTruSac == maTruSac);
    if (c is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy trụ sạc");

    var st = await db.TramSacs.AsNoTracking().FirstOrDefaultAsync(x => x.MaTram == c.MaTram);
    var ports = await db.CongSacs.AsNoTracking().Where(x => x.MaTruSac == c.MaTruSac).OrderBy(x => x.MaCongSac).ToListAsync();

    return Results.Ok(MapChargerDetail(c, st, ports));
}).AllowAnonymous();

stations.MapGet("/chargers/by-qr/{maQr}", async (string maQr, StationDbContext db) =>
{
    var code = maQr.Trim().ToUpperInvariant();
    var c = await db.TruSacs.AsNoTracking().FirstOrDefaultAsync(x => x.MaQr == code);
    if (c is null)
        return Results.Problem(statusCode: 404, title: $"Không tìm thấy trụ sạc với mã QR '{code}'");

    var st = await db.TramSacs.AsNoTracking().FirstOrDefaultAsync(x => x.MaTram == c.MaTram);
    var ports = await db.CongSacs.AsNoTracking().Where(x => x.MaTruSac == c.MaTruSac).OrderBy(x => x.MaCongSac).ToListAsync();

    return Results.Ok(MapChargerDetail(c, st, ports));
}).AllowAnonymous();

// 8. Thêm trụ sạc vào trạm (QUAN_TRI)
stations.MapPost("/{maTram:long}/chargers", async (HttpContext ctx, long maTram, CreateChargerRequest req, StationDbContext db) =>
{
    if (!IsAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên mới được thêm trụ sạc");

    if (!await db.TramSacs.AnyAsync(x => x.MaTram == maTram))
        return Results.Problem(statusCode: 404, title: "Không tìm thấy trạm sạc");

    if (string.IsNullOrWhiteSpace(req.TenTru) || string.IsNullOrWhiteSpace(req.MaQr) || req.CongSuatKw <= 0)
        return Results.Problem(statusCode: 400, title: "Tên trụ, mã QR và công suất (> 0) không hợp lệ");

    var qr = req.MaQr.Trim().ToUpperInvariant();
    if (await db.TruSacs.AnyAsync(x => x.MaQr == qr))
        return Results.Problem(statusCode: 409, title: "Mã QR trụ sạc đã tồn tại");

    var status = NormalizeStatus(req.TrangThai, ChargerStatuses.Trong);
    if (!ChargerStatuses.All.Contains(status))
        return Results.Problem(statusCode: 400, title: "Trạng thái trụ không hợp lệ");

    var charger = new TruSac
    {
        MaTram = maTram,
        TenTru = req.TenTru.Trim(),
        MaQr = qr,
        CongSuatKw = req.CongSuatKw,
        TrangThai = status,
        NgayCapNhat = DateTime.UtcNow
    };
    db.TruSacs.Add(charger);
    await db.SaveChangesAsync();

    var portRequests = req.CongSacs is { Count: > 0 }
        ? req.CongSacs
        : [new CreatePortRequest("Cổng 1 - CCS2", 1, status)];

    var createdPorts = new List<CongSac>();
    foreach (var p in portRequests)
    {
        if (string.IsNullOrWhiteSpace(p.TenCong) || p.MaLoaiDauSac <= 0)
            continue;
        var portStatus = NormalizeStatus(p.TrangThai, status);
        if (!ChargerStatuses.All.Contains(portStatus)) portStatus = status;

        var entity = new CongSac
        {
            MaTruSac = charger.MaTruSac,
            TenCong = p.TenCong.Trim(),
            MaLoaiDauSac = p.MaLoaiDauSac,
            TrangThai = portStatus
        };
        createdPorts.Add(entity);
    }

    if (createdPorts.Count > 0)
    {
        db.CongSacs.AddRange(createdPorts);
        await db.SaveChangesAsync();
    }

    return Results.Created($"/stations/chargers/{charger.MaTruSac}", MapCharger(charger, createdPorts));
}).RequireAuthorization();

// 9. Cập nhật thông tin trụ sạc (QUAN_TRI)
stations.MapPut("/chargers/{maTruSac:long}", async (HttpContext ctx, long maTruSac, UpdateChargerRequest req, StationDbContext db) =>
{
    if (!IsAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên mới được cập nhật trụ sạc");

    var charger = await db.TruSacs.FirstOrDefaultAsync(x => x.MaTruSac == maTruSac);
    if (charger is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy trụ sạc");

    if (string.IsNullOrWhiteSpace(req.TenTru) || string.IsNullOrWhiteSpace(req.MaQr) || req.CongSuatKw <= 0)
        return Results.Problem(statusCode: 400, title: "Thông tin trụ sạc không hợp lệ");

    var qr = req.MaQr.Trim().ToUpperInvariant();
    if (await db.TruSacs.AnyAsync(x => x.MaQr == qr && x.MaTruSac != maTruSac))
        return Results.Problem(statusCode: 409, title: "Mã QR trụ sạc đã tồn tại");

    var status = NormalizeStatus(req.TrangThai, charger.TrangThai);
    if (!ChargerStatuses.All.Contains(status))
        return Results.Problem(statusCode: 400, title: "Trạng thái trụ không hợp lệ");

    charger.TenTru = req.TenTru.Trim();
    charger.MaQr = qr;
    charger.CongSuatKw = req.CongSuatKw;
    charger.TrangThai = status;
    charger.NgayCapNhat = DateTime.UtcNow;
    await db.SaveChangesAsync();

    var ports = await db.CongSacs.AsNoTracking().Where(x => x.MaTruSac == maTruSac).ToListAsync();
    return Results.Ok(MapCharger(charger, ports));
}).RequireAuthorization();

// 10. Thêm cổng sạc vào trụ (QUAN_TRI)
stations.MapPost("/chargers/{maTruSac:long}/ports", async (HttpContext ctx, long maTruSac, CreatePortRequest req, StationDbContext db) =>
{
    if (!IsAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ quản trị viên mới được thêm cổng sạc");

    var charger = await db.TruSacs.AsNoTracking().FirstOrDefaultAsync(x => x.MaTruSac == maTruSac);
    if (charger is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy trụ sạc");

    if (string.IsNullOrWhiteSpace(req.TenCong) || req.MaLoaiDauSac <= 0)
        return Results.Problem(statusCode: 400, title: "Tên cổng và mã loại đầu sạc không hợp lệ");

    var status = NormalizeStatus(req.TrangThai, charger.TrangThai);
    if (!ChargerStatuses.All.Contains(status))
        return Results.Problem(statusCode: 400, title: "Trạng thái cổng sạc không hợp lệ");

    var port = new CongSac
    {
        MaTruSac = maTruSac,
        TenCong = req.TenCong.Trim(),
        MaLoaiDauSac = req.MaLoaiDauSac,
        TrangThai = status
    };
    db.CongSacs.Add(port);
    await db.SaveChangesAsync();

    return Results.Created($"/stations/ports/{port.MaCongSac}", MapPort(port));
}).RequireAuthorization();

// 11. Cập nhật trạng thái trụ (NHAN_VIEN / QUAN_TRI / Nội bộ Device-Reservation-Session)
stations.MapPatch("/chargers/{maTruSac:long}/status", async (HttpContext ctx, long maTruSac, UpdateStatusRequest req, StationDbContext db) =>
{
    if (!CanManageDeviceStatus(ctx))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền cập nhật trạng thái trụ sạc");

    var charger = await db.TruSacs.FirstOrDefaultAsync(x => x.MaTruSac == maTruSac);
    if (charger is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy trụ sạc");

    var status = NormalizeStatus(req.TrangThai, "");
    if (!ChargerStatuses.All.Contains(status))
        return Results.Problem(statusCode: 400, title: "Trạng thái không hợp lệ (TRONG, DA_DAT, DANG_SAC, LOI, BAO_TRI)");

    charger.TrangThai = status;
    charger.NgayCapNhat = DateTime.UtcNow;

    var ports = await db.CongSacs.Where(x => x.MaTruSac == maTruSac).ToListAsync();
    foreach (var p in ports)
        p.TrangThai = status;

    await db.SaveChangesAsync();
    return Results.Ok(new
    {
        maTruSac = charger.MaTruSac,
        trangThai = charger.TrangThai,
        ngayCapNhat = charger.NgayCapNhat
    });
}).AllowAnonymous();

// 12. Cập nhật trạng thái cổng sạc (NHAN_VIEN / QUAN_TRI / Nội bộ)
stations.MapPatch("/ports/{maCongSac:long}/status", async (HttpContext ctx, long maCongSac, UpdateStatusRequest req, StationDbContext db) =>
{
    if (!CanManageDeviceStatus(ctx))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền cập nhật trạng thái cổng sạc");

    var port = await db.CongSacs.FirstOrDefaultAsync(x => x.MaCongSac == maCongSac);
    if (port is null)
        return Results.Problem(statusCode: 404, title: "Không tìm thấy cổng sạc");

    var status = NormalizeStatus(req.TrangThai, "");
    if (!ChargerStatuses.All.Contains(status))
        return Results.Problem(statusCode: 400, title: "Trạng thái không hợp lệ (TRONG, DA_DAT, DANG_SAC, LOI, BAO_TRI)");

    port.TrangThai = status;
    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        maCongSac = port.MaCongSac,
        maTruSac = port.MaTruSac,
        trangThai = port.TrangThai
    });
}).AllowAnonymous();

app.Run();
