namespace EVCharge.User;

public record UpdateProfileRequest(string HoTen, string? SoDienThoai, string? Email, string? DiaChi, DateOnly? NgaySinh);
public record UpsertVehicleRequest(string BienSo, string HangXe, string? DongXe, decimal? DungLuongPin, int MaLoaiDauSac);
public record SetUserStatusRequest(string TrangThai);

public record AuthAccountSummary(long MaTaiKhoan, string Email, string? SoDienThoai, string VaiTro, string TrangThai, DateTime NgayTao);
