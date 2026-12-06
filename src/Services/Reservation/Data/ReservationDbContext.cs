using Microsoft.EntityFrameworkCore;

namespace EVCharge.Reservation.Data;

public class ReservationDbContext(DbContextOptions<ReservationDbContext> options) : DbContext(options)
{
    public DbSet<DatCho> DatChos => Set<DatCho>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<DatCho>(e =>
        {
            e.ToTable("dat_cho");
            e.HasKey(x => x.MaDatCho);
            e.Property(x => x.MaDatCho).HasColumnName("ma_dat_cho");
            e.Property(x => x.MaCode).HasColumnName("ma_code").HasMaxLength(32).IsRequired();
            e.Property(x => x.MaTaiKhoan).HasColumnName("ma_tai_khoan").IsRequired();
            e.Property(x => x.MaPhuongTien).HasColumnName("ma_phuong_tien");
            e.Property(x => x.MaTram).HasColumnName("ma_tram").IsRequired();
            e.Property(x => x.TenTram).HasColumnName("ten_tram").HasMaxLength(150);
            e.Property(x => x.KhuVuc).HasColumnName("khu_vuc").HasMaxLength(100);
            e.Property(x => x.MaTruSac).HasColumnName("ma_tru_sac").IsRequired();
            e.Property(x => x.TenTru).HasColumnName("ten_tru").HasMaxLength(100);
            e.Property(x => x.LoaiDauSac).HasColumnName("loai_dau_sac").HasMaxLength(30);
            e.Property(x => x.ThoiGianBatDau).HasColumnName("thoi_gian_bat_dau").IsRequired();
            e.Property(x => x.ThoiGianKetThucDuKien).HasColumnName("thoi_gian_ket_thuc_du_kien").IsRequired();
            e.Property(x => x.HanCheckIn).HasColumnName("han_check_in").IsRequired();
            e.Property(x => x.TrangThai).HasColumnName("trang_thai").HasMaxLength(20).IsRequired();
            e.Property(x => x.MaPhienSac).HasColumnName("ma_phien_sac");
            e.Property(x => x.GhiChu).HasColumnName("ghi_chu").HasMaxLength(255);
            e.Property(x => x.LyDoHuy).HasColumnName("ly_do_huy").HasMaxLength(255);
            e.Property(x => x.ThoiGianTao).HasColumnName("thoi_gian_tao").IsRequired();
            e.Property(x => x.ThoiGianCapNhat).HasColumnName("thoi_gian_cap_nhat").IsRequired();

            e.HasIndex(x => x.MaCode).IsUnique();
            e.HasIndex(x => new { x.MaTruSac, x.TrangThai, x.ThoiGianBatDau });
            e.HasIndex(x => new { x.MaTaiKhoan, x.TrangThai });
        });
    }
}
