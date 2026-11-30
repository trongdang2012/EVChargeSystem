using Microsoft.EntityFrameworkCore;

namespace EVCharge.User.Data;

public class UserDbContext(DbContextOptions<UserDbContext> options) : DbContext(options)
{
    public DbSet<HoSoNguoiDung> HoSoNguoiDungs => Set<HoSoNguoiDung>();
    public DbSet<PhuongTien> PhuongTiens => Set<PhuongTien>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<HoSoNguoiDung>(e =>
        {
            e.ToTable("ho_so_nguoi_dung");
            e.HasKey(x => x.MaTaiKhoan);
            e.Property(x => x.MaTaiKhoan).HasColumnName("ma_tai_khoan").ValueGeneratedNever();
            e.Property(x => x.HoTen).HasColumnName("ho_ten").HasMaxLength(100).IsRequired();
            e.Property(x => x.SoDienThoai).HasColumnName("so_dien_thoai").HasMaxLength(15);
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(100).IsRequired();
            e.Property(x => x.DiaChi).HasColumnName("dia_chi").HasMaxLength(255);
            e.Property(x => x.NgaySinh).HasColumnName("ngay_sinh");
            e.Property(x => x.NgayCapNhat).HasColumnName("ngay_cap_nhat");
        });

        b.Entity<PhuongTien>(e =>
        {
            e.ToTable("phuong_tien");
            e.HasKey(x => x.MaPhuongTien);
            e.Property(x => x.MaPhuongTien).HasColumnName("ma_phuong_tien");
            e.Property(x => x.BienSo).HasColumnName("bien_so").HasMaxLength(15).IsRequired();
            e.Property(x => x.HangXe).HasColumnName("hang_xe").HasMaxLength(50).IsRequired();
            e.Property(x => x.DongXe).HasColumnName("dong_xe").HasMaxLength(50);
            e.Property(x => x.DungLuongPin).HasColumnName("dung_luong_pin").HasPrecision(5, 1);
            e.Property(x => x.NgayTao).HasColumnName("ngay_tao");
            e.Property(x => x.MaTaiKhoan).HasColumnName("ma_tai_khoan");
            e.Property(x => x.MaLoaiDauSac).HasColumnName("ma_loai_dau_sac");
            e.HasIndex(x => x.BienSo).IsUnique();
            e.HasOne<HoSoNguoiDung>().WithMany().HasForeignKey(x => x.MaTaiKhoan);
        });
    }
}
