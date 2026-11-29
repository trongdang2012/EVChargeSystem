using EVCharge.Shared;

// Dịch vụ: Quản lý phiên sạc  |  Cổng: 5106  |  Người phụ trách: Khải
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

var app = builder.Build();
app.UseEvChargeDefaults();

// --- Điểm cuối mẫu để kiểm tra Gateway + JWT. Xóa khi bắt đầu viết nghiệp vụ thật. ---
app.MapGet("/charging-sessions/ping", () => Results.Ok(new { service = "EVCharge.Session", owner = "Khải" }))
   .AllowAnonymous();

app.MapGet("/charging-sessions/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
        Results.Ok(new { service = "EVCharge.Session", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
   .RequireAuthorization();

// TODO(Khải): thêm các thao tác theo báo cáo mục 4.1 (Controller hoặc Minimal API đều được, thống nhất trong nhóm).

app.Run();
