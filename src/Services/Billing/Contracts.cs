namespace EVCharge.Billing;

public record CalculateFeeRequest(
    long? MaPhienSac,
    long? MaTram,
    string? LoaiTru,
    decimal? CongSuatKw,
    decimal? DienNangKwh,
    int? SoPhutSac,
    DateTime? ThoiGianBatDau,
    DateTime? ThoiGianKetThuc,
    int? SoPhutChiemTruQuaHan = null
);

public record CreateInvoiceRequest(
    long MaPhienSac,
    long? MaTaiKhoan,
    long? MaTram,
    string? KhuVuc,
    long? MaTruSac,
    string? LoaiTru,
    decimal? CongSuatKw,
    decimal? DienNangKwh,
    int? SoPhutSac,
    DateTime? ThoiGianBatDau,
    DateTime? ThoiGianKetThuc,
    int? SoPhutChiemTruQuaHan = null
);

public record FinalizeSessionRequest(
    long? MaTaiKhoan,
    long? MaTram,
    string? KhuVuc,
    long? MaTruSac,
    string? LoaiTru,
    decimal? CongSuatKw,
    decimal? DienNangKwh,
    int? SoPhutSac,
    DateTime? ThoiGianBatDau,
    DateTime? ThoiGianKetThuc,
    int? SoPhutChiemTruQuaHan = null
);

public record UpdateInvoicePaymentStatusRequest(
    string TrangThaiThanhToan,
    long? MaGiaoDich,
    DateTime? ThoiGianThanhToan
);

public record ApplicableTariffResponse(
    long MaDonGia,
    long? MaTram,
    string TenDonGia,
    string LoaiTruApDung,
    string KhungGioApDung,
    string KhungGioThucTe,
    string LoaiTruThucTe,
    DateTime ThoiDiemTraCuuUtc,
    decimal DonGiaKwh,
    decimal PhiThoiGianMoiPhut,
    decimal PhiDichVu,
    bool LaDonGiaMacDinh
);

public record SessionServiceResponse(
    long MaPhienSac,
    long MaTaiKhoan,
    long MaTram,
    string? KhuVuc,
    long? MaTruSac,
    string? LoaiTru,
    decimal? CongSuatKw,
    decimal DienNangTichLuy,
    decimal? DienNangKwh,
    int? SoPhutSac,
    DateTime? ThoiGianBatDau,
    DateTime? ThoiGianKetThuc,
    string? TrangThai
);

public record BillingBreakdownDto(
    long MaBanGhiTinhPhi,
    long MaDonGia,
    string TenDonGia,
    string KhungGio,
    string LoaiTru,
    decimal DonGiaKwh,
    decimal PhiThoiGianMoiPhut,
    decimal TienDien,
    decimal TienThoiGian,
    decimal PhiDichVu,
    decimal TongChiPhi,
    DateTime? ThoiGianBatDau,
    DateTime? ThoiGianKetThuc
);

public record InvoiceDto(
    long MaHoaDon,
    string SoHoaDon,
    long MaPhienSac,
    long MaTaiKhoan,
    long MaTram,
    string? KhuVuc,
    long? MaTruSac,
    decimal DienNangKwh,
    int SoPhutSac,
    int SoPhutChiemTruQuaHan,
    decimal TongTien,
    string TrangThaiThanhToan,
    long? MaGiaoDichCuoi,
    DateTime ThoiGianTao,
    DateTime? ThoiGianThanhToan,
    BillingBreakdownDto? ChiTietTinhPhi
);
