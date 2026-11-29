using EVCharge.Shared;

// Dịch vụ: Quản lý đơn giá sạc  |  Cổng: 5107  |  Người phụ trách: Phi
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

var app = builder.Build();
app.UseEvChargeDefaults();

// --- Điểm cuối mẫu để kiểm tra Gateway + JWT. Xóa khi bắt đầu viết nghiệp vụ thật. ---
app.MapGet("/tariffs/ping", () => Results.Ok(new { service = "EVCharge.Tariff", owner = "Phi" }))
   .AllowAnonymous();

app.MapGet("/tariffs/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
        Results.Ok(new { service = "EVCharge.Tariff", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
   .RequireAuthorization();

// TODO(Phi): thêm các thao tác theo báo cáo mục 4.1 (Controller hoặc Minimal API đều được, thống nhất trong nhóm).

app.Run();
