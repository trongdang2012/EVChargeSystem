namespace EVCharge.User.Data;

/// <summary>Các thực thể của Dịch vụ Người dùng và Phương tiện (mục 3.3.2).</summary>
public class HoSoNguoiDung
{
    public long MaTaiKhoan { get; set; }
    public string HoTen { get; set; } = "";
    public string? SoDienThoai { get; set; }
    public string Email { get; set; } = "";
    public string? DiaChi { get; set; }
    public DateOnly? NgaySinh { get; set; }
    public DateTime NgayCapNhat { get; set; } = DateTime.UtcNow;
}

public class PhuongTien
{
    public long MaPhuongTien { get; set; }
    public string BienSo { get; set; } = "";
    public string HangXe { get; set; } = "";
    public string? DongXe { get; set; }
    public decimal? DungLuongPin { get; set; }
    public DateTime NgayTao { get; set; } = DateTime.UtcNow;
    public long MaTaiKhoan { get; set; }
    public int MaLoaiDauSac { get; set; }   // Khóa ngoại logic -> Dịch vụ Giám sát Thiết bị
}
