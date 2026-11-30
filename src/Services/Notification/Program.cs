using System.Net.Http.Json;
using System.Text.Json;
using EVCharge.Notification;
using EVCharge.Notification.Data;
using EVCharge.Notification.Services;
using EVCharge.Shared;
using EVCharge.Shared.Security;
using Microsoft.EntityFrameworkCore;

// Dịch vụ: Thông báo  |  Cổng: 5111  |  Người phụ trách: Trọng
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

builder.Services.AddDbContext<NotificationDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Notification") ?? "Data Source=evcharge_notification.db"));
builder.Services.AddSingleton<NotificationStreamHub>();
builder.Services.AddHttpClient("AuthService", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:AuthUrl"] ?? "http://localhost:5101");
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

static string RenderTemplate(string template, Dictionary<string, string>? thamSo, long? maThamChieu)
{
    var result = template;
    if (thamSo is not null)
    {
        foreach (var (k, v) in thamSo)
            result = result.Replace($"{{{k}}}", v, StringComparison.OrdinalIgnoreCase);
    }
    if (maThamChieu.HasValue)
    {
        result = result.Replace("{maThamChieu}", maThamChieu.Value.ToString(), StringComparison.OrdinalIgnoreCase);
    }
    return result;
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
    db.Database.EnsureCreated();
}

app.UseEvChargeDefaults();

var notifications = app.MapGroup("/notifications");

notifications.MapGet("/ping", () => Results.Ok(new { service = "EVCharge.Notification", owner = "Trọng" })).AllowAnonymous();
notifications.MapGet("/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
    Results.Ok(new { service = "EVCharge.Notification", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
    .RequireAuthorization();

// 1. PushEvent: POST /notifications/events (Nội bộ / Admin)
notifications.MapPost("/events", async (
    HttpContext ctx,
    PushEventRequest req,
    NotificationDbContext db,
    NotificationStreamHub hub) =>
{
    if (!IsInternalOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Chỉ dịch vụ nội bộ hoặc quản trị viên được phép gửi sự kiện thông báo");

    var eventType = (req.LoaiSuKien ?? "").Trim().ToUpperInvariant();
    if (string.IsNullOrEmpty(eventType) || req.MaNguoiNhan <= 0)
        return Results.Problem(statusCode: 400, title: "Thiếu loaiSuKien hoặc maNguoiNhan");

    var tpl = await db.MauThongBaos.AsNoTracking().FirstOrDefaultAsync(x => x.LoaiSuKien == eventType);
    var title = tpl is not null
        ? RenderTemplate(tpl.TieuDeMau, req.ThamSo, req.MaThamChieu)
        : $"Thông báo {eventType}";
    var body = tpl is not null
        ? RenderTemplate(tpl.NoiDungMau, req.ThamSo, req.MaThamChieu)
        : (req.ThamSo is not null && req.ThamSo.TryGetValue("noiDung", out var custom) ? custom : $"Sự kiện {eventType}");

    var entity = new ThongBao
    {
        MaNguoiNhan = req.MaNguoiNhan,
        LoaiSuKien = eventType,
        TieuDe = title.Length > 150 ? title[..150] : title,
        NoiDung = body.Length > 500 ? body[..500] : body,
        MaThamChieu = req.MaThamChieu,
        DaDoc = false,
        ThoiGianTao = DateTime.UtcNow,
        MaMau = tpl?.MaMau
    };
    db.ThongBaos.Add(entity);
    await db.SaveChangesAsync();

    db.GuiThongBaos.Add(new GuiThongBao
    {
        KenhGui = "APP",
        TrangThaiGui = "DA_GUI",
        SoLanThu = 1,
        ThoiGianGui = DateTime.UtcNow,
        MaThongBao = entity.MaThongBao
    });
    await db.SaveChangesAsync();

    hub.Publish(entity.MaNguoiNhan, new NotificationPushPayload(
        entity.MaThongBao, entity.LoaiSuKien, entity.TieuDe, entity.NoiDung, entity.MaThamChieu, entity.ThoiGianTao));

    return Results.Accepted(value: new { maThongBao = entity.MaThongBao });
}).AllowAnonymous();

// 2. SendNotification: POST /notifications/{maThongBao}/send (Nội bộ / Admin)
notifications.MapPost("/{maThongBao:long}/send", async (
    HttpContext ctx,
    long maThongBao,
    SendNotificationRequest req,
    NotificationDbContext db,
    ILoggerFactory loggerFactory) =>
{
    if (!IsInternalOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền");

    var kenh = (req.KenhGui ?? "").Trim().ToUpperInvariant();
    if (kenh is not ("APP" or "EMAIL" or "SMS"))
        return Results.Problem(statusCode: 400, title: "kenhGui phải là APP, EMAIL hoặc SMS");

    var tb = await db.ThongBaos.AsNoTracking().FirstOrDefaultAsync(x => x.MaThongBao == maThongBao);
    if (tb is null) return Results.Problem(statusCode: 404, title: "Không tìm thấy thông báo");

    var delivery = await db.GuiThongBaos.FirstOrDefaultAsync(x => x.MaThongBao == maThongBao && x.KenhGui == kenh);
    if (delivery is null)
    {
        delivery = new GuiThongBao
        {
            KenhGui = kenh,
            MaThongBao = maThongBao
        };
        db.GuiThongBaos.Add(delivery);
    }

    delivery.SoLanThu += 1;
    delivery.TrangThaiGui = "DA_GUI";
    delivery.ThoiGianGui = DateTime.UtcNow;
    delivery.GhiChuLoi = null;
    await db.SaveChangesAsync();

    loggerFactory.CreateLogger("Notification")
        .LogInformation("Đã gửi thông báo #{Id} tới tài khoản #{User} qua kênh {Channel}: {Title}",
            tb.MaThongBao, tb.MaNguoiNhan, kenh, tb.TieuDe);

    return Results.Accepted(value: new { trangThaiGui = delivery.TrangThaiGui });
}).AllowAnonymous();

// 3. SendAlert: POST /notifications/alerts (Nội bộ / Admin — cảnh báo thiết bị tới QUAN_TRI và NHAN_VIEN)
notifications.MapPost("/alerts", async (
    HttpContext ctx,
    SendAlertRequest req,
    NotificationDbContext db,
    IHttpClientFactory httpFactory,
    NotificationStreamHub hub,
    ILoggerFactory loggerFactory) =>
{
    if (!IsInternalOrAdmin(ctx))
        return Results.Problem(statusCode: 403, title: "Không đủ quyền");
    if (req.MaTruSac <= 0 || string.IsNullOrWhiteSpace(req.MoTaLoi))
        return Results.Problem(statusCode: 400, title: "Thiếu maTruSac hoặc moTaLoi");

    List<long> recipientIds = [];
    try
    {
        var client = httpFactory.CreateClient("AuthService");
        using var msg = new HttpRequestMessage(HttpMethod.Get, "/auth/accounts?vaiTro=QUAN_TRI,NHAN_VIEN&trangThai=HOAT_DONG");
        msg.Headers.Add("X-Internal-Key", internalApiKey);
        var resp = await client.SendAsync(msg);
        if (resp.IsSuccessStatusCode)
        {
            var staff = await resp.Content.ReadFromJsonAsync<List<AuthStaffAccount>>() ?? [];
            recipientIds.AddRange(staff.Select(x => x.MaTaiKhoan));
        }
    }
    catch (Exception ex)
    {
        loggerFactory.CreateLogger("Notification").LogWarning(ex, "Không lấy được danh sách QUAN_TRI/NHAN_VIEN từ Auth Service");
    }

    if (recipientIds.Count == 0)
        recipientIds.AddRange([1L, 2L]); // Fallback dev seed (Admin=1, Staff=2)

    var tpl = await db.MauThongBaos.AsNoTracking().FirstOrDefaultAsync(x => x.LoaiSuKien == "CANH_BAO_THIET_BI");
    var thamSo = new Dictionary<string, string>
    {
        ["maTruSac"] = req.MaTruSac.ToString(),
        ["moTaLoi"] = req.MoTaLoi.Trim()
    };

    var title = tpl is not null ? RenderTemplate(tpl.TieuDeMau, thamSo, req.MaTruSac) : $"Trụ sạc #{req.MaTruSac} gặp lỗi";
    var body = tpl is not null ? RenderTemplate(tpl.NoiDungMau, thamSo, req.MaTruSac) : req.MoTaLoi.Trim();

    var created = new List<ThongBao>();
    foreach (var uid in recipientIds.Distinct())
    {
        var entity = new ThongBao
        {
            MaNguoiNhan = uid,
            LoaiSuKien = "CANH_BAO_THIET_BI",
            TieuDe = title.Length > 150 ? title[..150] : title,
            NoiDung = body.Length > 500 ? body[..500] : body,
            MaThamChieu = req.MaTruSac,
            DaDoc = false,
            ThoiGianTao = DateTime.UtcNow,
            MaMau = tpl?.MaMau
        };
        db.ThongBaos.Add(entity);
        created.Add(entity);
    }
    await db.SaveChangesAsync();

    foreach (var tb in created)
    {
        db.GuiThongBaos.Add(new GuiThongBao
        {
            KenhGui = "APP",
            TrangThaiGui = "DA_GUI",
            SoLanThu = 1,
            ThoiGianGui = DateTime.UtcNow,
            MaThongBao = tb.MaThongBao
        });
        hub.Publish(tb.MaNguoiNhan, new NotificationPushPayload(
            tb.MaThongBao, tb.LoaiSuKien, tb.TieuDe, tb.NoiDung, tb.MaThamChieu, tb.ThoiGianTao));
    }
    await db.SaveChangesAsync();

    return Results.Accepted(value: new { maThongBao = created[0].MaThongBao, soNguoiNhan = created.Count });
}).AllowAnonymous();

// 4. ListNotifications: GET /notifications (Đã đăng nhập, chỉ của chính mình)
notifications.MapGet("/", async (
    System.Security.Claims.ClaimsPrincipal user,
    bool? chiChuaDoc,
    string? loaiSuKien,
    int? page,
    int? pageSize,
    NotificationDbContext db) =>
{
    var uid = user.GetAccountId();
    if (uid is null) return Results.Unauthorized();

    var p = page is > 0 ? page.Value : 1;
    var ps = pageSize is > 0 and <= 100 ? pageSize.Value : 20;

    var q = db.ThongBaos.AsNoTracking().Where(x => x.MaNguoiNhan == uid.Value);
    if (chiChuaDoc == true)
        q = q.Where(x => !x.DaDoc);
    if (!string.IsNullOrWhiteSpace(loaiSuKien))
    {
        var type = loaiSuKien.Trim().ToUpperInvariant();
        q = q.Where(x => x.LoaiSuKien == type);
    }

    var total = await q.CountAsync();
    var items = await q
        .OrderByDescending(x => x.ThoiGianTao)
        .Skip((p - 1) * ps)
        .Take(ps)
        .Select(x => new
        {
            maThongBao = x.MaThongBao,
            loaiSuKien = x.LoaiSuKien,
            tieuDe = x.TieuDe,
            noiDung = x.NoiDung,
            maThamChieu = x.MaThamChieu,
            daDoc = x.DaDoc,
            thoiGianTao = x.ThoiGianTao
        })
        .ToListAsync();

    return Results.Ok(new { items, page = p, pageSize = ps, total });
}).RequireAuthorization();

// 5. MarkAsRead: PATCH /notifications/{maThongBao}/read (Đã đăng nhập, của chính mình)
notifications.MapPatch("/{maThongBao:long}/read", async (
    long maThongBao,
    System.Security.Claims.ClaimsPrincipal user,
    NotificationDbContext db) =>
{
    var uid = user.GetAccountId();
    if (uid is null) return Results.Unauthorized();

    var tb = await db.ThongBaos.FirstOrDefaultAsync(x => x.MaThongBao == maThongBao);
    if (tb is null) return Results.Problem(statusCode: 404, title: "Không tìm thấy thông báo");
    if (tb.MaNguoiNhan != uid.Value) return Results.Problem(statusCode: 403, title: "Không có quyền thao tác thông báo này");

    tb.DaDoc = true;
    await db.SaveChangesAsync();
    return Results.NoContent();
}).RequireAuthorization();

// 6. Real-time SSE stream: GET /notifications/stream (của chính mình)
notifications.MapGet("/stream", async (
    HttpContext ctx,
    System.Security.Claims.ClaimsPrincipal user,
    NotificationStreamHub hub,
    CancellationToken ct) =>
{
    var uid = user.GetAccountId();
    if (uid is null) return Results.Unauthorized();

    ctx.Response.Headers.ContentType = "text/event-stream";
    ctx.Response.Headers.CacheControl = "no-cache";

    var (subId, reader) = hub.Subscribe(uid.Value);
    try
    {
        await ctx.Response.WriteAsync($"event: connected\ndata: {{\"maTaiKhoan\":{uid.Value}}}\n\n", ct);
        await ctx.Response.Body.FlushAsync(ct);

        await foreach (var payload in reader.ReadAllAsync(ct))
        {
            var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            await ctx.Response.WriteAsync($"event: notification\ndata: {json}\n\n", ct);
            await ctx.Response.Body.FlushAsync(ct);
        }
    }
    catch (OperationCanceledException) { }
    finally
    {
        hub.Unsubscribe(uid.Value, subId);
    }
    return Results.Empty;
}).RequireAuthorization();

app.Run();
