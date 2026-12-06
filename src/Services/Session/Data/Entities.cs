namespace EVCharge.Session.Data;

public static class SessionStatuses
{
    public const string DangSac = "DANG_SAC";
    public const string HoanTat = "HOAN_TAT";
    public const string BiNgatLoi = "BI_NGAT_LOI";
}

public class PhienSac
{
    public long MaPhienSac { get; set; }
    public long MaTaiKhoan { get; set; }
    public long? MaPhuongTien { get; set; }
    public long? MaDatCho { get; set; }
    public long MaTram { get; set; }
    public string? TenTram { get; set; }
    public string? KhuVuc { get; set; }
    public long MaTruSac { get; set; }
    public string? MaQrTru { get; set; }
    public string? LoaiTru { get; set; }
    public decimal? CongSuatKw { get; set; }
    public decimal CongSuatTucThoiKw { get; set; }
    public bool DaCamDay { get; set; }
    public bool DaXacThucQr { get; set; }
    public int? PhanTramPinBanDau { get; set; }
    public int? PhanTramPinHienTai { get; set; }
    public int? MucPinMucTieu { get; set; }
    public decimal DienNangTichLuy { get; set; }
    public decimal? DienNangKwh { get; set; }
    public int? SoPhutSac { get; set; }
    public string TrangThai { get; set; } = SessionStatuses.DangSac;
    public string? LyDoKetThuc { get; set; }
    public string? MaLoi { get; set; }
    public long? MaHoaDon { get; set; }
    public decimal? TongTienTamTinh { get; set; }
    public DateTime ThoiGianBatDau { get; set; } = DateTime.UtcNow;
    public DateTime? ThoiGianKetThuc { get; set; }

    public List<DuLieuSac> DuLieuSacs { get; set; } = [];
}

public class DuLieuSac
{
    public long MaDuLieu { get; set; }
    public long MaPhienSac { get; set; }
    public decimal CongSuatKw { get; set; }
    public decimal DienNangTichLuy { get; set; }
    public int? PhanTramPin { get; set; }
    public decimal? DienApV { get; set; }
    public decimal? DongDienA { get; set; }
    public decimal? NhietDoPinC { get; set; }
    public DateTime ThoiGianGhiNhan { get; set; } = DateTime.UtcNow;
}
