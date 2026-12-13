using System.Diagnostics;
using System.Threading.RateLimiting;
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

app.UseCors();
app.UseRateLimiter();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "gateway" }));

// Kiểm tra sức khỏe toàn bộ 11 dịch vụ SOA theo thời gian thực
app.MapGet("/health/services", async (IHttpClientFactory httpFactory) =>
{
    var targets = new[]
    {
        new { Key = "Auth", Name = "Xác thực & Phân quyền", Port = 5101, Owner = "Trọng", Url = "http://localhost:5101/health" },
        new { Key = "User", Name = "Người dùng & Phương tiện", Port = 5102, Owner = "Trọng", Url = "http://localhost:5102/health" },
        new { Key = "Station", Name = "Trạm sạc & Tìm kiếm", Port = 5103, Owner = "Chí", Url = "http://localhost:5103/health" },
        new { Key = "Device", Name = "Giám sát Thiết bị", Port = 5104, Owner = "Chí", Url = "http://localhost:5104/health" },
        new { Key = "Reservation", Name = "Đặt chỗ sạc", Port = 5105, Owner = "Khải", Url = "http://localhost:5105/health" },
        new { Key = "Session", Name = "Quản lý Phiên sạc", Port = 5106, Owner = "Khải", Url = "http://localhost:5106/health" },
        new { Key = "Tariff", Name = "Quản lý Đơn giá", Port = 5107, Owner = "Phi", Url = "http://localhost:5107/health" },
        new { Key = "Billing", Name = "Tính phí & Hóa đơn", Port = 5108, Owner = "Phi", Url = "http://localhost:5108/health" },
        new { Key = "Payment", Name = "Thanh toán & Giao dịch", Port = 5109, Owner = "Phi", Url = "http://localhost:5109/health" },
        new { Key = "Report", Name = "Thống kê & Báo cáo", Port = 5110, Owner = "Trọng", Url = "http://localhost:5110/health" },
        new { Key = "Notification", Name = "Thông báo & Cảnh báo", Port = 5111, Owner = "Trọng", Url = "http://localhost:5111/health" }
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
