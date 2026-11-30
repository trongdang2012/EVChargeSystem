namespace EVCharge.Report.Data;

/// <summary>Các thực thể của Dịch vụ Báo cáo và Thống kê (mục 3.3.3).</summary>
public class LichSuHoatDong
{
    public long MaBanGhi { get; set; }
    public string LoaiSuKien { get; set; } = ""; // DAT_CHO | PHIEN_SAC | THANH_TOAN
    public long MaThamChieu { get; set; }
    public long MaTaiKhoan { get; set; }
    public long MaTram { get; set; }
    public string? KhuVuc { get; set; }
    public long? MaTruSac { get; set; }
    public decimal? SoTien { get; set; }
    public decimal? DienNangKwh { get; set; }
    public string TrangThai { get; set; } = "";
    public DateTime? ThoiGianBatDau { get; set; }
    public DateTime? ThoiGianKetThuc { get; set; }
    public DateTime ThoiDiemGhiNhan { get; set; } = DateTime.UtcNow;
}

public class ThongKeNgay
{
    public long MaThongKe { get; set; }
    public DateOnly Ngay { get; set; }
    public long MaTram { get; set; }
    public string? KhuVuc { get; set; }
    public decimal TongDoanhThu { get; set; }
    public int SoGiaoDich { get; set; }
    public int SoLuotDatCho { get; set; }
    public int SoPhienSac { get; set; }
    public decimal TongDienNangKwh { get; set; }
    public int TongPhutSuDung { get; set; }
    public DateTime NgayCapNhat { get; set; } = DateTime.UtcNow;
}
