// API Gateway (YARP): điểm vào duy nhất cho Web/Mobile.
// Đường dẫn ngoài: /api/v1/<tiền-tố>/...  ->  bỏ "/api/v1"  ->  chuyển tới dịch vụ tương ứng.
// Gateway KHÔNG kiểm tra JWT: nó chuyển nguyên header Authorization, mỗi dịch vụ tự xác thực.
var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod())); // dev

var app = builder.Build();

app.UseCors();
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "gateway" }));
app.MapReverseProxy();

app.Run();
