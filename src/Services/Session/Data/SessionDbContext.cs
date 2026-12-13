using Microsoft.EntityFrameworkCore;

namespace EVCharge.Session.Data;

public class SessionDbContext(DbContextOptions<SessionDbContext> options) : DbContext(options)
{
    public DbSet<PhienSac> PhienSacs => Set<PhienSac>();
    public DbSet<DuLieuSac> DuLieuSacs => Set<DuLieuSac>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<PhienSac>(e =>
        {
            e.ToTable("phien_sac");
            e.HasKey(x => x.MaPhienSac);
            e.Property(x => x.MaPhienSac).HasColumnName("ma_phien_sac");
            e.Property(x => x.MaTaiKhoan).HasColumnName("ma_tai_khoan").IsRequired();
            e.Property(x => x.MaPhuongTien).HasColumnName("ma_phuong_tien");
            e.Property(x => x.MaDatCho).HasColumnName("ma_dat_cho");
            e.Property(x => x.MaTram).HasColumnName("ma_tram").IsRequired();
            e.Property(x => x.TenTram).HasColumnName("ten_tram").HasMaxLength(150);
            e.Property(x => x.KhuVuc).HasColumnName("khu_vuc").HasMaxLength(100);
            e.Property(x => x.MaTruSac).HasColumnName("ma_tru_sac").IsRequired();
            e.Property(x => x.MaQrTru).HasColumnName("ma_qr_tru").HasMaxLength(50);
            e.Property(x => x.LoaiTru).HasColumnName("loai_tru").HasMaxLength(20);
            e.Property(x => x.CongSuatKw).HasColumnName("cong_suat_kw").HasPrecision(10, 2);
            e.Property(x => x.CongSuatTucThoiKw).HasColumnName("cong_suat_tuc_thoi_kw").HasPrecision(10, 2);
            e.Property(x => x.DaCamDay).HasColumnName("da_cam_day");
            e.Property(x => x.DaXacThucQr).HasColumnName("da_xac_thuc_qr");
            e.Property(x => x.PhanTramPinBanDau).HasColumnName("phan_tram_pin_ban_dau");
            e.Property(x => x.PhanTramPinHienTai).HasColumnName("phan_tram_pin_hien_tai");
            e.Property(x => x.MucPinMucTieu).HasColumnName("muc_pin_muc_tieu");
            e.Property(x => x.DienNangTichLuy).HasColumnName("dien_nang_tich_luy").HasPrecision(12, 3);
            e.Property(x => x.DienNangKwh).HasColumnName("dien_nang_kwh").HasPrecision(12, 3);
            e.Property(x => x.SoPhutSac).HasColumnName("so_phut_sac");
            e.Property(x => x.TrangThai).HasColumnName("trang_thai").HasMaxLength(20).IsRequired();
            e.Property(x => x.LyDoKetThuc).HasColumnName("ly_do_ket_thuc").HasMaxLength(150);
            e.Property(x => x.MaLoi).HasColumnName("ma_loi").HasMaxLength(50);
            e.Property(x => x.MaHoaDon).HasColumnName("ma_hoa_don");
            e.Property(x => x.TongTienTamTinh).HasColumnName("tong_tien_tam_tinh").HasPrecision(14, 0);
            e.Property(x => x.ThoiGianBatDau).HasColumnName("thoi_gian_bat_dau").IsRequired();
            e.Property(x => x.ThoiGianKetThuc).HasColumnName("thoi_gian_ket_thuc");

            e.HasIndex(x => new { x.MaTruSac, x.TrangThai });
            e.HasIndex(x => new { x.MaTaiKhoan, x.TrangThai });
            e.HasIndex(x => x.ThoiGianBatDau);
        });

        b.Entity<DuLieuSac>(e =>
        {
            e.ToTable("du_lieu_sac");
            e.HasKey(x => x.MaDuLieu);
            e.Property(x => x.MaDuLieu).HasColumnName("ma_du_lieu");
            e.Property(x => x.MaPhienSac).HasColumnName("ma_phien_sac").IsRequired();
            e.Property(x => x.CongSuatKw).HasColumnName("cong_suat_kw").HasPrecision(10, 2);
            e.Property(x => x.DienNangTichLuy).HasColumnName("dien_nang_tich_luy").HasPrecision(12, 3);
            e.Property(x => x.PhanTramPin).HasColumnName("phan_tram_pin");
            e.Property(x => x.DienApV).HasColumnName("dien_ap_v").HasPrecision(8, 2);
            e.Property(x => x.DongDienA).HasColumnName("dong_dien_a").HasPrecision(8, 2);
            e.Property(x => x.NhietDoPinC).HasColumnName("nhiet_do_pin_c").HasPrecision(6, 2);
            e.Property(x => x.ThoiGianGhiNhan).HasColumnName("thoi_gian_ghi_nhan").IsRequired();

            e.HasOne<PhienSac>()
                .WithMany(x => x.DuLieuSacs)
                .HasForeignKey(x => x.MaPhienSac)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.MaPhienSac, x.ThoiGianGhiNhan });
        });
    }
}
