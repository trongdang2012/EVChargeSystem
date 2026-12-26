using System.Diagnostics;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

// API Gateway (YARP): điểm vào duy nhất cho Web/Mobile.
// Đường dẫn ngoài: /api/v1/<tiền-tố>/...  ->  bỏ "/api/v1"  ->  chuyển tới dịch vụ tương ứng.
// Gateway KHÔNG kiểm tra JWT: nó chuyển nguyên header Authorization, mỗi dịch vụ tự xác thực.
var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddHttpClient("HealthProbe", c =>
{
    c.Timeout = TimeSpan.FromMilliseconds(1500);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseProxy = false });

// Rate Limiting chống spam đăng nhập / dò OTP và bảo vệ API Gateway
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (ctx, ct) =>
    {
        ctx.HttpContext.Response.ContentType = "application/problem+json";
        await ctx.HttpContext.Response.WriteAsJsonAsync(new
        {
            type = "https://httpstatuses.com/429",
            title = "Quá nhiều yêu cầu",
            status = 429,
            detail = "Bạn thao tác quá nhanh, vui lòng thử lại sau ít phút."
        }, ct);
    };

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
    {
        var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "local";
        var isAuth = ctx.Request.Path.StartsWithSegments("/api/v1/auth");
        var key = $"{ip}:{(isAuth ? "auth" : "api")}";
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = isAuth ? 30 : 300,
            Window = TimeSpan.FromMinutes(1),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 0
        });
    });
});

builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod())); // dev

var app = builder.Build();

var fwdOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
fwdOptions.KnownIPNetworks.Clear();
fwdOptions.KnownProxies.Clear();
app.UseForwardedHeaders(fwdOptions);

app.UseCors();
app.UseRateLimiter();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "gateway" }));

string ClusterHealth(string cluster, string fallbackBase) =>
    (app.Configuration[$"ReverseProxy:Clusters:{cluster}:Destinations:d1:Address"] ?? fallbackBase).TrimEnd('/') + "/health";

// Kiểm tra sức khỏe toàn bộ 11 dịch vụ SOA theo thời gian thực
app.MapGet("/health/services", async (IHttpClientFactory httpFactory) =>
{
    var targets = new[]
    {
        new { Key = "Auth", Name = "Xác thực & Phân quyền", Port = 5101, Owner = "Trọng", Url = ClusterHealth("auth", "http://localhost:5101") },
        new { Key = "User", Name = "Người dùng & Phương tiện", Port = 5102, Owner = "Trọng", Url = ClusterHealth("user", "http://localhost:5102") },
        new { Key = "Station", Name = "Trạm sạc & Tìm kiếm", Port = 5103, Owner = "Chí", Url = ClusterHealth("station", "http://localhost:5103") },
        new { Key = "Device", Name = "Giám sát Thiết bị", Port = 5104, Owner = "Chí", Url = ClusterHealth("device", "http://localhost:5104") },
        new { Key = "Reservation", Name = "Đặt chỗ sạc", Port = 5105, Owner = "Khải", Url = ClusterHealth("reservation", "http://localhost:5105") },
        new { Key = "Session", Name = "Quản lý Phiên sạc", Port = 5106, Owner = "Khải", Url = ClusterHealth("session", "http://localhost:5106") },
        new { Key = "Tariff", Name = "Quản lý Đơn giá", Port = 5107, Owner = "Phi", Url = ClusterHealth("tariff", "http://localhost:5107") },
        new { Key = "Billing", Name = "Tính phí & Hóa đơn", Port = 5108, Owner = "Phi", Url = ClusterHealth("billing", "http://localhost:5108") },
        new { Key = "Payment", Name = "Thanh toán & Giao dịch", Port = 5109, Owner = "Phi", Url = ClusterHealth("payment", "http://localhost:5109") },
        new { Key = "Report", Name = "Thống kê & Báo cáo", Port = 5110, Owner = "Trọng", Url = ClusterHealth("report", "http://localhost:5110") },
        new { Key = "Notification", Name = "Thông báo & Cảnh báo", Port = 5111, Owner = "Trọng", Url = ClusterHealth("notification", "http://localhost:5111") }
    };

    var client = httpFactory.CreateClient("HealthProbe");
    var tasks = targets.Select(async t =>
    {
        var sw = Stopwatch.StartNew();
        bool online = false;
        try
        {
            using var resp = await client.GetAsync(t.Url);
            online = resp.IsSuccessStatusCode;
        }
        catch { online = false; }
        sw.Stop();
        return new
        {
            key = t.Key,
            name = t.Name,
            port = t.Port,
            owner = t.Owner,
            online,
            latencyMs = sw.ElapsedMilliseconds
        };
    });

    var services = await Task.WhenAll(tasks);
    return Results.Ok(new
    {
        checkedAtUtc = DateTime.UtcNow,
        total = services.Length,
        onlineCount = services.Count(x => x.online),
        services
    });
});

app.MapReverseProxy();

app.Run();
