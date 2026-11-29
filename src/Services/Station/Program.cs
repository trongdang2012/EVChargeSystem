using EVCharge.Shared;

// Dịch vụ: Trạm sạc và Tìm kiếm  |  Cổng: 5103  |  Người phụ trách: Chí
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

var app = builder.Build();
app.UseEvChargeDefaults();

// --- Điểm cuối mẫu để kiểm tra Gateway + JWT. Xóa khi bắt đầu viết nghiệp vụ thật. ---
app.MapGet("/stations/ping", () => Results.Ok(new { service = "EVCharge.Station", owner = "Chí" }))
   .AllowAnonymous();

app.MapGet("/stations/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
        Results.Ok(new { service = "EVCharge.Station", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
   .RequireAuthorization();

// TODO(Chí): thêm các thao tác theo báo cáo mục 4.1 (Controller hoặc Minimal API đều được, thống nhất trong nhóm).

app.Run();
