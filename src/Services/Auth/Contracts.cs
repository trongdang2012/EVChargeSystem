namespace EVCharge.Auth;

// JSON dùng camelCase mặc định — khớp báo cáo mục 4.1.1.
public record RegisterRequest(string HoTen, string Email, string? SoDienThoai, string MatKhau);
public record LoginRequest(string TenDangNhap, string MatKhau);
public record RefreshTokenRequest(string RefreshToken);
public record LogoutRequest(string RefreshToken);
public record ValidateTokenRequest(string Token);
public record ChangePasswordRequest(string MatKhauCu, string MatKhauMoi);
public record ResetPasswordRequest(string TenDangNhap, string? MaXacNhan, string? MatKhauMoi);
public record AssignRoleRequest(int? MaVaiTro, string? VaiTro);
public record SetAccountStatusRequest(string TrangThai);
public record SendVerificationOtpRequest(string TenDangNhap, string Kenh); // Kenh: EMAIL | SDT
public record ConfirmVerificationOtpRequest(string TenDangNhap, string Kenh, string MaOtp);
