using EVCharge.Shared;

// Dịch vụ: Giám sát Thiết bị sạc  |  Cổng: 5104  |  Người phụ trách: Chí
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

var app = builder.Build();
app.UseEvChargeDefaults();

// --- Điểm cuối mẫu để kiểm tra Gateway + JWT. Xóa khi bắt đầu viết nghiệp vụ thật. ---
app.MapGet("/devices/ping", () => Results.Ok(new { service = "EVCharge.Device", owner = "Chí" }))
   .AllowAnonymous();

app.MapGet("/devices/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
        Results.Ok(new { service = "EVCharge.Device", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
   .RequireAuthorization();

// TODO(Chí): thêm các thao tác theo báo cáo mục 4.1 (Controller hoặc Minimal API đều được, thống nhất trong nhóm).

app.Run();
