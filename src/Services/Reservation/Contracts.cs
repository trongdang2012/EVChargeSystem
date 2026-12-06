namespace EVCharge.Reservation;

public record CreateReservationRequest(
    long MaTram,
    long MaTruSac,
    long? MaPhuongTien,
    DateTime? ThoiGianBatDau,
    DateTime? ThoiGianKetThucDuKien,
    int? ThoiLuongPhut,
    string? TenTram,
    string? KhuVuc,
    string? TenTru,
    string? LoaiDauSac,
    string? GhiChu,
    long? MaTaiKhoan
);

public record CancelReservationRequest(string? LyDo);

public record CheckInReservationRequest(long? MaPhienSac);

public record ReservationDto(
    long MaDatCho,
    string MaCode,
    long MaTaiKhoan,
    long? MaPhuongTien,
    long MaTram,
    string? TenTram,
    string? KhuVuc,
    long MaTruSac,
    string? TenTru,
    string? LoaiDauSac,
    DateTime ThoiGianBatDau,
    DateTime ThoiGianKetThucDuKien,
    DateTime HanCheckIn,
    string TrangThai,
    long? MaPhienSac,
    string? GhiChu,
    string? LyDoHuy,
    DateTime ThoiGianTao,
    DateTime ThoiGianCapNhat
);
