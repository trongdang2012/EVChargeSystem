using Microsoft.EntityFrameworkCore;

namespace EVCharge.Station.Data;

public class StationDbContext(DbContextOptions<StationDbContext> options) : DbContext(options)
{
    public DbSet<TramSac> TramSacs => Set<TramSac>();
    public DbSet<TruSac> TruSacs => Set<TruSac>();
    public DbSet<CongSac> CongSacs => Set<CongSac>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<TramSac>(e =>
        {
            e.ToTable("tram_sac");
            e.HasKey(x => x.MaTram);
            e.Property(x => x.MaTram).HasColumnName("ma_tram");
            e.Property(x => x.TenTram).HasColumnName("ten_tram").HasMaxLength(150).IsRequired();
            e.Property(x => x.DiaChi).HasColumnName("dia_chi").HasMaxLength(255).IsRequired();
            e.Property(x => x.KhuVuc).HasColumnName("khu_vuc").HasMaxLength(100).IsRequired();
            e.Property(x => x.ViDo).HasColumnName("vi_do");
            e.Property(x => x.KinhDo).HasColumnName("kinh_do");
            e.Property(x => x.TrangThai).HasColumnName("trang_thai").HasMaxLength(30).IsRequired();
            e.Property(x => x.NgayTao).HasColumnName("ngay_tao");
        });

        b.Entity<TruSac>(e =>
        {
            e.ToTable("tru_sac");
            e.HasKey(x => x.MaTruSac);
            e.Property(x => x.MaTruSac).HasColumnName("ma_tru_sac");
            e.Property(x => x.MaTram).HasColumnName("ma_tram");
            e.Property(x => x.TenTru).HasColumnName("ten_tru").HasMaxLength(100).IsRequired();
            e.Property(x => x.MaQr).HasColumnName("ma_qr").HasMaxLength(50).IsRequired();
            e.Property(x => x.CongSuatKw).HasColumnName("cong_suat_kw").HasPrecision(6, 2);
            e.Property(x => x.TrangThai).HasColumnName("trang_thai").HasMaxLength(30).IsRequired();
            e.Property(x => x.NgayCapNhat).HasColumnName("ngay_cap_nhat");
            e.HasIndex(x => x.MaQr).IsUnique();
            e.HasOne<TramSac>().WithMany().HasForeignKey(x => x.MaTram).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CongSac>(e =>
        {
            e.ToTable("cong_sac");
            e.HasKey(x => x.MaCongSac);
            e.Property(x => x.MaCongSac).HasColumnName("ma_cong_sac");
            e.Property(x => x.MaTruSac).HasColumnName("ma_tru_sac");
            e.Property(x => x.TenCong).HasColumnName("ten_cong").HasMaxLength(50).IsRequired();
            e.Property(x => x.MaLoaiDauSac).HasColumnName("ma_loai_dau_sac");
            e.Property(x => x.TrangThai).HasColumnName("trang_thai").HasMaxLength(30).IsRequired();
            e.HasOne<TruSac>().WithMany().HasForeignKey(x => x.MaTruSac).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
