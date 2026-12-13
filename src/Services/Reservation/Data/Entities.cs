namespace EVCharge.Reservation.Data;

public static class ReservationStatuses
{
    public const string DaXacNhan = "DA_XAC_NHAN";
    public const string DaSuDung = "DA_SU_DUNG";
    public const string DaHuy = "DA_HUY";
    public const string QuaHan = "QUA_HAN";
}

public class DatCho
{
    public long MaDatCho { get; set; }
    public string MaCode { get; set; } = string.Empty;
    public long MaTaiKhoan { get; set; }
    public long? MaPhuongTien { get; set; }
    public long MaTram { get; set; }
    public string? TenTram { get; set; }
    public string? KhuVuc { get; set; }
    public long MaTruSac { get; set; }
    public string? TenTru { get; set; }
    public string? LoaiDauSac { get; set; }
    public DateTime ThoiGianBatDau { get; set; }
    public DateTime ThoiGianKetThucDuKien { get; set; }
    public DateTime HanCheckIn { get; set; }
    public string TrangThai { get; set; } = ReservationStatuses.DaXacNhan;
    public long? MaPhienSac { get; set; }
    public string? GhiChu { get; set; }
    public string? LyDoHuy { get; set; }
    public DateTime ThoiGianTao { get; set; } = DateTime.UtcNow;
    public DateTime ThoiGianCapNhat { get; set; } = DateTime.UtcNow;
}
