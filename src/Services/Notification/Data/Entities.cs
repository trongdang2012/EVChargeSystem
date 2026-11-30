namespace EVCharge.Notification.Data;

/// <summary>Các thực thể của Dịch vụ Thông báo (mục 3.3.4).</summary>
public class MauThongBao
{
    public int MaMau { get; set; }
    public string LoaiSuKien { get; set; } = "";
    public string TieuDeMau { get; set; } = "";
    public string NoiDungMau { get; set; } = "";
}

public class ThongBao
{
    public long MaThongBao { get; set; }
    public long MaNguoiNhan { get; set; }
    public string LoaiSuKien { get; set; } = "";
    public string TieuDe { get; set; } = "";
    public string NoiDung { get; set; } = "";
    public long? MaThamChieu { get; set; }
    public bool DaDoc { get; set; }
    public DateTime ThoiGianTao { get; set; } = DateTime.UtcNow;
    public int? MaMau { get; set; }
}

public class GuiThongBao
{
    public long MaGui { get; set; }
    public string KenhGui { get; set; } = "APP";           // APP | EMAIL | SMS
    public string TrangThaiGui { get; set; } = "CHO_GUI";  // CHO_GUI | DA_GUI | THAT_BAI
    public int SoLanThu { get; set; }
    public DateTime? ThoiGianGui { get; set; }
    public string? GhiChuLoi { get; set; }
    public long MaThongBao { get; set; }
}
