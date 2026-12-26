namespace EVCharge.Billing.Data;

/// <summary>Bản ghi tính phí chi tiết cho một phiên sạc điện.</summary>
public class BanGhiTinhPhi
{
    public long MaBanGhiTinhPhi { get; set; }
    public long MaPhienSac { get; set; }
    public long MaTaiKhoan { get; set; }
    public long MaTram { get; set; }
    public string? KhuVuc { get; set; }
    public long? MaTruSac { get; set; }
    public string LoaiTru { get; set; } = "NHANH";
    public decimal? CongSuatKw { get; set; }
    public decimal DienNangKwh { get; set; }
    public int SoPhutSac { get; set; }
    public int SoPhutChiemTruQuaHan { get; set; }
    public DateTime? ThoiGianBatDau { get; set; }
    public DateTime? ThoiGianKetThuc { get; set; }
    public long MaDonGia { get; set; }
    public string TenDonGia { get; set; } = "";
    public string KhungGio { get; set; } = "BINH_THUONG";
    public decimal DonGiaKwh { get; set; }
    public decimal PhiThoiGianMoiPhut { get; set; }
    public decimal TienDien { get; set; }
    public decimal TienThoiGian { get; set; }
    public decimal PhiDichVu { get; set; }
    public decimal TongChiPhi { get; set; }
    public DateTime NgayTao { get; set; } = DateTime.UtcNow;
}

/// <summary>Hóa đơn thanh toán tương ứng với bản ghi tính phí và phiên sạc.</summary>
public class HoaDon
{
    public long MaHoaDon { get; set; }
    public string SoHoaDon { get; set; } = "";
    public long MaBanGhiTinhPhi { get; set; }
    public long MaPhienSac { get; set; }
    public long MaTaiKhoan { get; set; }
    public long MaTram { get; set; }
    public string? KhuVuc { get; set; }
    public long? MaTruSac { get; set; }
    public decimal DienNangKwh { get; set; }
    public int SoPhutSac { get; set; }
    public int SoPhutChiemTruQuaHan { get; set; }
    public decimal TongTien { get; set; }
    public string TrangThaiThanhToan { get; set; } = "CHUA_THANH_TOAN"; // CHUA_THANH_TOAN | DANG_XU_LY | DA_THANH_TOAN | THAT_BAI | DA_HUY
    public long? MaGiaoDichCuoi { get; set; }
    public DateTime ThoiGianTao { get; set; } = DateTime.UtcNow;
    public DateTime? ThoiGianThanhToan { get; set; }

    public BanGhiTinhPhi? BanGhiTinhPhi { get; set; }
}
