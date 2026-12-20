namespace EVCharge.Auth.Data;

/// <summary>Các thực thể của Dịch vụ Xác thực và Phân quyền (mục 3.3.1).</summary>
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
    public bool DaXacThucEmail { get; set; }
    public bool DaXacThucSdt { get; set; }
    public int SoLanDangNhapSai { get; set; }
    public DateTime? KhoaDenLuc { get; set; }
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

public class MaXacNhan
{
    public long MaXacNhanId { get; set; }
    public string MaOtp { get; set; } = "";
    public string MucDich { get; set; } = "KHOI_PHUC_MAT_KHAU"; // KHOI_PHUC_MAT_KHAU | XAC_THUC_EMAIL
    public DateTime ThoiHan { get; set; }
    public bool DaSuDung { get; set; }
    public long MaTaiKhoan { get; set; }
}
