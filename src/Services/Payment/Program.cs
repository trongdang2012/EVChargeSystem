using EVCharge.Shared;

// Dịch vụ: Thanh toán và quản lý giao dịch  |  Cổng: 5109  |  Người phụ trách: Phi
var builder = WebApplication.CreateBuilder(args);
builder.AddEvChargeDefaults();

var app = builder.Build();
app.UseEvChargeDefaults();

// --- Điểm cuối mẫu để kiểm tra Gateway + JWT. Xóa khi bắt đầu viết nghiệp vụ thật. ---
app.MapGet("/payments/ping", () => Results.Ok(new { service = "EVCharge.Payment", owner = "Phi" }))
   .AllowAnonymous();

app.MapGet("/payments/secure-ping", (System.Security.Claims.ClaimsPrincipal user) =>
        Results.Ok(new { service = "EVCharge.Payment", maTaiKhoan = user.GetAccountId(), vaiTro = user.FindFirst("role")?.Value }))
   .RequireAuthorization();

// TODO(Phi): thêm các thao tác theo báo cáo mục 4.1 (Controller hoặc Minimal API đều được, thống nhất trong nhóm).

app.Run();
