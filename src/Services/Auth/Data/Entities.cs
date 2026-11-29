namespace EVCharge.Auth.Data;

// Khớp báo cáo mục 3.3.1. (Bảng ma_xac_nhan — OTP — sẽ thêm khi làm ResetPassword.)

public class VaiTro
{
    public int MaVaiTro { get; set; }
    public string TenVaiTro { get; set; } = "";
    public string? MoTa { get; set; }
}

public class TaiKhoan
{
    public long MaTaiKhoan { get; set; }
    public string Email { get; set; } = "";
    public string? SoDienThoai { get; set; }
    public string MatKhauBam { get; set; } = "";
    public string TrangThai { get; set; } = "HOAT_DONG";   // HOAT_DONG | BI_KHOA
    public DateTime NgayTao { get; set; } = DateTime.UtcNow;
    public int MaVaiTro { get; set; }
    public VaiTro? VaiTro { get; set; }
}

public class PhienDangNhap
{
    public long MaPhien { get; set; }
    public string RefreshToken { get; set; } = "";
    public DateTime ThoiGianTao { get; set; }
    public DateTime ThoiHan { get; set; }
    public bool DaThuHoi { get; set; }
    public long MaTaiKhoan { get; set; }
}
