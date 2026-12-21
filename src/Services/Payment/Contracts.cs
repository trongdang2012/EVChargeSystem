namespace EVCharge.Payment;

public record AddPaymentMethodRequest(
    string MaCode,
    string TenPhuongThuc,
    string LoaiPhuongThuc,
    string? MoTa
);

public record UpdatePaymentMethodRequest(
    string TenPhuongThuc,
    string LoaiPhuongThuc,
    string? MoTa
);

public record UpdatePaymentMethodStatusRequest(string TrangThai);

public record CreatePaymentRequest(
    long MaHoaDon,
    long MaPhuongThuc,
    string? GhiChu
);

public record CreateVnPayUrlRequest(
    long MaHoaDon,
    string? ReturnUrl,
    string? GhiChu
);

public record ProcessPaymentRequest(
    string? GiaLapKetQua,   // THANH_CONG (mặc định) | THAT_BAI
    string? MaTheHoacVi,    // Nếu kết thúc bằng "0000" -> mô phỏng thất bại (số dư không đủ)
    string? LyDoThatBai
);

public record PayInvoiceRequest(
    long MaHoaDon,
    long MaPhuongThuc,
    string? GhiChu,
    string? GiaLapKetQua,
    string? MaTheHoacVi,
    string? LyDoThatBai
);

public record UpdatePaymentStatusRequest(
    string TrangThai,
    string? MaThamChieuCong,
    string? GhiChuKetQua
);

public record BillingInvoiceResponse(
    long MaHoaDon,
    string SoHoaDon,
    long MaPhienSac,
    long MaTaiKhoan,
    long MaTram,
    string? KhuVuc,
    long? MaTruSac,
    decimal DienNangKwh,
    int SoPhutSac,
    decimal TongTien,
    string TrangThaiThanhToan,
    long? MaGiaoDichCuoi
);

public record PaymentMethodDto(
    long MaPhuongThuc,
    string MaCode,
    string TenPhuongThuc,
    string LoaiPhuongThuc,
    string? MoTa,
    string TrangThai,
    DateTime NgayTao,
    DateTime NgayCapNhat
);

public record PaymentDto(
    long MaGiaoDich,
    string MaThamChieuNoiBo,
    long MaHoaDon,
    string SoHoaDon,
    long MaPhienSac,
    long MaTaiKhoan,
    long MaTram,
    string? KhuVuc,
    long? MaTruSac,
    long MaPhuongThuc,
    string TenPhuongThuc,
    decimal SoTien,
    string TrangThai,
    string? MaThamChieuCong,
    string? NhaCungCapCong,
    string? MaNganHang,
    string? TenNganHang,
    string? QrPayload,
    string? CheckoutUrl,
    DateTime? HanThanhToan,
    string? GhiChu,
    string? GhiChuKetQua,
    DateTime ThoiGianTao,
    DateTime? ThoiGianGiaoDich
);
