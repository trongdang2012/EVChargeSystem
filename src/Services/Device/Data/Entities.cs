namespace EVCharge.Device.Data;

public static class DeviceStatuses
{
    public const string Trong = "TRONG";
    public const string DaDat = "DA_DAT";
    public const string DangSac = "DANG_SAC";
    public const string Loi = "LOI";
    public const string BaoTri = "BAO_TRI";
    public const string MatKetNoi = "MAT_KET_NOI";

    public static readonly HashSet<string> All = [Trong, DaDat, DangSac, Loi, BaoTri, MatKetNoi];
}

public class LoaiDauSac
{
    public int MaLoaiDauSac { get; set; }
    public string TenLoai { get; set; } = "";
    public string? MoTa { get; set; }
}

public class TrangThaiThietBi
{
    public long MaTruSac { get; set; }
    public long MaTram { get; set; }
    public string TenTru { get; set; } = "";
    public string TrangThai { get; set; } = DeviceStatuses.Trong;
    public string TrangThaiPhanCung { get; set; } = "AVAILABLE";
    public string? MaLoiHienTai { get; set; }
    public string? MoTaLoi { get; set; }
    public decimal? DienApV { get; set; }
    public decimal? DongDienA { get; set; }
    public decimal? CongSuatKw { get; set; }
    public decimal? NhietDoC { get; set; }
    public DateTime LanCuoiNhanTin { get; set; } = DateTime.UtcNow;
    public DateTime NgayCapNhat { get; set; } = DateTime.UtcNow;
}

public class NhatKyTrangThai
{
    public long MaNhatKy { get; set; }
    public long MaTruSac { get; set; }
    public string? TrangThaiCu { get; set; }
    public string TrangThaiMoi { get; set; } = "";
    public string NguonCapNhat { get; set; } = "HE_THONG";
    public string? MaLoi { get; set; }
    public string? GhiChu { get; set; }
    public bool DaPhatCanhBao { get; set; }
    public DateTime ThoiGian { get; set; } = DateTime.UtcNow;
}
