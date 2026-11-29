namespace EVCharge.Auth;

// JSON dùng camelCase mặc định (hoTen, matKhau, ...) — khớp báo cáo mục 4.1.1.
public record RegisterRequest(string HoTen, string Email, string? SoDienThoai, string MatKhau);
public record LoginRequest(string TenDangNhap, string MatKhau);
public record LogoutRequest(string RefreshToken);
