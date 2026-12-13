namespace EVCharge.Station.Data;

public static class StationStatuses
{
    public const string HoatDong = "HOAT_DONG";
    public const string BaoTri = "BAO_TRI";
    public const string NgungHoatDong = "NGUNG_HOAT_DONG";

    public static readonly HashSet<string> All = [HoatDong, BaoTri, NgungHoatDong];
}

public static class ChargerStatuses
{
    public const string Trong = "TRONG";
    public const string DaDat = "DA_DAT";
    public const string DangSac = "DANG_SAC";
    public const string Loi = "LOI";
    public const string BaoTri = "BAO_TRI";

    public static readonly HashSet<string> All = [Trong, DaDat, DangSac, Loi, BaoTri];
}

public class TramSac
{
    public long MaTram { get; set; }
    public string TenTram { get; set; } = "";
    public string DiaChi { get; set; } = "";
    public string KhuVuc { get; set; } = "";
    public double? ViDo { get; set; }
    public double? KinhDo { get; set; }
    public string TrangThai { get; set; } = StationStatuses.HoatDong;
    public DateTime NgayTao { get; set; } = DateTime.UtcNow;
}

public class TruSac
{
    public long MaTruSac { get; set; }
    public long MaTram { get; set; }
    public string TenTru { get; set; } = "";
    public string MaQr { get; set; } = "";
    public decimal CongSuatKw { get; set; }
    public string TrangThai { get; set; } = ChargerStatuses.Trong;
    public DateTime NgayCapNhat { get; set; } = DateTime.UtcNow;
}

public class CongSac
{
    public long MaCongSac { get; set; }
    public long MaTruSac { get; set; }
    public string TenCong { get; set; } = "";
    public int MaLoaiDauSac { get; set; } // Khóa ngoại logic -> EVCharge.Device
    public string TrangThai { get; set; } = ChargerStatuses.Trong;
}
