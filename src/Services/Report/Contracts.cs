namespace EVCharge.Report;

public record RecordEventRequest(
    string LoaiSuKien,
    long MaThamChieu,
    long MaTaiKhoan,
    long MaTram,
    long? MaTruSac,
    string? KhuVuc,
    decimal? SoTien,
    decimal? DienNangKwh,
    string TrangThai,
    DateTime? ThoiGian,
    DateTime? ThoiGianBatDau,
    DateTime? ThoiGianKetThuc,
    int? SoPhutSuDung
);
