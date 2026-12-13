namespace EVCharge.Session;

public record StartSessionRequest(
    long? MaTram,
    long? MaTruSac,
    string? QrCode,
    long? MaDatCho,
    long? MaPhuongTien,
    bool? DaCamDay,
    bool? DaXacThucQr,
    int? PhanTramPinBanDau,
    int? MucPinMucTieu,
    string? TenTram,
    string? KhuVuc,
    string? LoaiTru,
    decimal? CongSuatKw,
    long? MaTaiKhoan
);

public record TelemetryRequest(
    decimal CongSuatKw,
    decimal DienNangTichLuy,
    int? PhanTramPin,
    decimal? DienApV,
    decimal? DongDienA,
    decimal? NhietDoPinC,
    bool? TuDongKetThucKhiDatMucPin
);

public record StopSessionRequest(
    decimal? DienNangKwh,
    int? PhanTramPinCuoi,
    string? LyDoKetThuc,
    string? MaLoi,
    bool? DaRutDay
);

public record FaultSessionRequest(
    string MaLoi,
    string? MoTaLoi,
    decimal? DienNangKwh,
    int? PhanTramPinCuoi
);

public record SessionDto(
    long MaPhienSac,
    long MaTaiKhoan,
    long? MaPhuongTien,
    long? MaDatCho,
    long MaTram,
    string? TenTram,
    string? KhuVuc,
    long MaTruSac,
    string? MaQrTru,
    string? LoaiTru,
    decimal? CongSuatKw,
    decimal CongSuatTucThoiKw,
    bool DaCamDay,
    bool DaXacThucQr,
    int? PhanTramPinBanDau,
    int? PhanTramPinHienTai,
    int? MucPinMucTieu,
    decimal DienNangTichLuy,
    decimal? DienNangKwh,
    int? SoPhutSac,
    string TrangThai,
    string? LyDoKetThuc,
    string? MaLoi,
    long? MaHoaDon,
    decimal? TongTienTamTinh,
    DateTime ThoiGianBatDau,
    DateTime? ThoiGianKetThuc
);

public record TelemetryPointDto(
    long MaDuLieu,
    long MaPhienSac,
    decimal CongSuatKw,
    decimal DienNangTichLuy,
    int? PhanTramPin,
    decimal? DienApV,
    decimal? DongDienA,
    decimal? NhietDoPinC,
    DateTime ThoiGianGhiNhan
);
