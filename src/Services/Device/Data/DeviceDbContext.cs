using Microsoft.EntityFrameworkCore;

namespace EVCharge.Device.Data;

public class DeviceDbContext(DbContextOptions<DeviceDbContext> options) : DbContext(options)
{
    public DbSet<LoaiDauSac> LoaiDauSacs => Set<LoaiDauSac>();
    public DbSet<TrangThaiThietBi> TrangThaiThietBis => Set<TrangThaiThietBi>();
    public DbSet<NhatKyTrangThai> NhatKyTrangThais => Set<NhatKyTrangThai>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<LoaiDauSac>(e =>
        {
            e.ToTable("loai_dau_sac");
            e.HasKey(x => x.MaLoaiDauSac);
            e.Property(x => x.MaLoaiDauSac).HasColumnName("ma_loai_dau_sac");
            e.Property(x => x.TenLoai).HasColumnName("ten_loai").HasMaxLength(50).IsRequired();
            e.Property(x => x.MoTa).HasColumnName("mo_ta").HasMaxLength(255);
            e.HasIndex(x => x.TenLoai).IsUnique();
        });

        b.Entity<TrangThaiThietBi>(e =>
        {
            e.ToTable("trang_thai_thiet_bi");
            e.HasKey(x => x.MaTruSac);
            e.Property(x => x.MaTruSac).HasColumnName("ma_tru_sac").ValueGeneratedNever();
            e.Property(x => x.MaTram).HasColumnName("ma_tram");
            e.Property(x => x.TenTru).HasColumnName("ten_tru").HasMaxLength(100).IsRequired();
            e.Property(x => x.TrangThai).HasColumnName("trang_thai").HasMaxLength(30).IsRequired();
            e.Property(x => x.TrangThaiPhanCung).HasColumnName("trang_thai_phan_cung").HasMaxLength(30).IsRequired();
            e.Property(x => x.MaLoiHienTai).HasColumnName("ma_loi_hien_tai").HasMaxLength(50);
            e.Property(x => x.MoTaLoi).HasColumnName("mo_ta_loi").HasMaxLength(255);
            e.Property(x => x.DienApV).HasColumnName("dien_ap_v").HasPrecision(6, 1);
            e.Property(x => x.DongDienA).HasColumnName("dong_dien_a").HasPrecision(6, 1);
            e.Property(x => x.CongSuatKw).HasColumnName("cong_suat_kw").HasPrecision(6, 2);
            e.Property(x => x.NhietDoC).HasColumnName("nhiet_do_c").HasPrecision(5, 1);
            e.Property(x => x.LanCuoiNhanTin).HasColumnName("lan_cuoi_nhan_tin");
            e.Property(x => x.NgayCapNhat).HasColumnName("ngay_cap_nhat");
        });

        b.Entity<NhatKyTrangThai>(e =>
        {
            e.ToTable("nhat_ky_trang_thai");
            e.HasKey(x => x.MaNhatKy);
            e.Property(x => x.MaNhatKy).HasColumnName("ma_nhat_ky");
            e.Property(x => x.MaTruSac).HasColumnName("ma_tru_sac");
            e.Property(x => x.TrangThaiCu).HasColumnName("trang_thai_cu").HasMaxLength(30);
            e.Property(x => x.TrangThaiMoi).HasColumnName("trang_thai_moi").HasMaxLength(30).IsRequired();
            e.Property(x => x.NguonCapNhat).HasColumnName("nguon_cap_nhat").HasMaxLength(30).IsRequired();
            e.Property(x => x.MaLoi).HasColumnName("ma_loi").HasMaxLength(50);
            e.Property(x => x.GhiChu).HasColumnName("ghi_chu").HasMaxLength(255);
            e.Property(x => x.DaPhatCanhBao).HasColumnName("da_phat_canh_bao");
            e.Property(x => x.ThoiGian).HasColumnName("thoi_gian");
            e.HasIndex(x => x.MaTruSac);
        });
    }
}
