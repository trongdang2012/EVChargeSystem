namespace EVCharge.Payment.Data;

/// <summary>Phương thức thanh toán được hệ thống hỗ trợ.</summary>
public class PhuongThucThanhToan
{
    public long MaPhuongThuc { get; set; }
    public string MaCode { get; set; } = "";             // VI_MOMO | VNPAY_QR | THE_NGAN_HANG | TIEN_MAT
    public string TenPhuongThuc { get; set; } = "";
    public string LoaiPhuongThuc { get; set; } = "";     // VI_DIEN_TU | CHUYEN_KHOAN_QR | THE_NGAN_HANG | TIEN_MAT
    public string? MoTa { get; set; }
    public string TrangThai { get; set; } = "HOAT_DONG"; // HOAT_DONG | NGUNG_SU_DUNG
    public DateTime NgayTao { get; set; } = DateTime.UtcNow;
    public DateTime NgayCapNhat { get; set; } = DateTime.UtcNow;
}

/// <summary>Giao dịch thanh toán cho hóa đơn sạc xe điện.</summary>
public class GiaoDichThanhToan
{
    public long MaGiaoDich { get; set; }
    public string MaThamChieuNoiBo { get; set; } = "";
    public long MaHoaDon { get; set; }
    public string SoHoaDon { get; set; } = "";
    public long MaPhienSac { get; set; }
    public long MaTaiKhoan { get; set; }
    public long MaTram { get; set; }
    public string? KhuVuc { get; set; }
    public long? MaTruSac { get; set; }
    public long MaPhuongThuc { get; set; }
    public string TenPhuongThuc { get; set; } = "";
    public decimal SoTien { get; set; }
    public string TrangThai { get; set; } = "CHO_XU_LY"; // CHO_XU_LY | THANH_CONG | THAT_BAI | DA_HOAN_TIEN
    public string? MaThamChieuCong { get; set; }
    public string? NhaCungCapCong { get; set; }          // VNPAY_SANDBOX | ...
    public string? MaNganHang { get; set; }              // VCB | TCB | BIDV | VTB | MB | ACB | VPB | TPB
    public string? TenNganHang { get; set; }
    public string? QrPayload { get; set; }               // Chuỗi dữ liệu mã QR thanh toán
    public string? CheckoutUrl { get; set; }             // URL cổng thanh toán ngoài giả lập
    public DateTime? HanThanhToan { get; set; }
    public string? GhiChu { get; set; }
    public string? GhiChuKetQua { get; set; }
    public DateTime ThoiGianTao { get; set; } = DateTime.UtcNow;
    public DateTime? ThoiGianGiaoDich { get; set; }

    public PhuongThucThanhToan? PhuongThuc { get; set; }
}
