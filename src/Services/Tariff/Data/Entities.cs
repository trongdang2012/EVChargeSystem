namespace EVCharge.Tariff.Data;

/// <summary>Đơn giá sạc điện áp dụng theo trạm, loại trụ sạc và khung giờ.</summary>
public class DonGiaSac
{
    public long MaDonGia { get; set; }
    public long? MaTram { get; set; }                  // null = đơn giá mặc định toàn mạng lưới
    public string TenDonGia { get; set; } = "";
    public string LoaiTru { get; set; } = "ALL";       // ALL | THUONG | NHANH | SIEU_NHANH
    public string KhungGio { get; set; } = "ALL";      // ALL | THAP_DIEM | BINH_THUONG | CAO_DIEM
    public TimeOnly? GioBatDau { get; set; }           // null = áp dụng cả ngày
    public TimeOnly? GioKetThuc { get; set; }
    public decimal DonGiaKwh { get; set; }             // VND / kWh
    public decimal PhiThoiGianMoiPhut { get; set; }    // VND / phút (phí đỗ/chiếm trụ nếu có)
    public decimal PhiDichVu { get; set; }             // VND / lượt sạc
    public DateTime ApDungTu { get; set; }
    public DateTime? ApDungDen { get; set; }
    public string TrangThai { get; set; } = "HOAT_DONG"; // HOAT_DONG | NGUNG_AP_DUNG
    public string? MoTa { get; set; }
    public DateTime NgayTao { get; set; } = DateTime.UtcNow;
    public DateTime NgayCapNhat { get; set; } = DateTime.UtcNow;
}
