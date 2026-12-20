using EVCharge.Shared.Security;
using Microsoft.EntityFrameworkCore;

namespace EVCharge.Auth.Data;

public class AuthDbContext(DbContextOptions<AuthDbContext> options) : DbContext(options)
{
    public DbSet<VaiTro> VaiTros => Set<VaiTro>();
    public DbSet<TaiKhoan> TaiKhoans => Set<TaiKhoan>();
    public DbSet<PhienDangNhap> PhienDangNhaps => Set<PhienDangNhap>();
    public DbSet<MaXacNhan> MaXacNhans => Set<MaXacNhan>();

    public const int RoleKhachHang = 1, RoleNhanVien = 2, RoleQuanTri = 3;

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<VaiTro>(e =>
        {
            e.ToTable("vai_tro");
            e.HasKey(x => x.MaVaiTro);
            e.Property(x => x.MaVaiTro).HasColumnName("ma_vai_tro");
            e.Property(x => x.TenVaiTro).HasColumnName("ten_vai_tro").HasMaxLength(30).IsRequired();
            e.Property(x => x.MoTa).HasColumnName("mo_ta").HasMaxLength(255);
            e.HasIndex(x => x.TenVaiTro).IsUnique();
            e.HasData(
                new VaiTro { MaVaiTro = RoleKhachHang, TenVaiTro = Roles.KhachHang, MoTa = "Khách hàng sử dụng dịch vụ sạc" },
                new VaiTro { MaVaiTro = RoleNhanVien, TenVaiTro = Roles.NhanVien, MoTa = "Nhân viên vận hành trạm" },
                new VaiTro { MaVaiTro = RoleQuanTri, TenVaiTro = Roles.QuanTri, MoTa = "Quản trị toàn hệ thống" });
        });

        b.Entity<TaiKhoan>(e =>
        {
            e.ToTable("tai_khoan");
            e.HasKey(x => x.MaTaiKhoan);
            e.Property(x => x.MaTaiKhoan).HasColumnName("ma_tai_khoan");
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(100).IsRequired();
            e.Property(x => x.SoDienThoai).HasColumnName("so_dien_thoai").HasMaxLength(15);
            e.Property(x => x.MatKhauBam).HasColumnName("mat_khau_bam").HasMaxLength(255).IsRequired();
            e.Property(x => x.TrangThai).HasColumnName("trang_thai").HasMaxLength(15).IsRequired();
            e.Property(x => x.DaXacThucEmail).HasColumnName("da_xac_thuc_email");
            e.Property(x => x.DaXacThucSdt).HasColumnName("da_xac_thuc_sdt");
            e.Property(x => x.SoLanDangNhapSai).HasColumnName("so_lan_dang_nhap_sai");
            e.Property(x => x.KhoaDenLuc).HasColumnName("khoa_den_luc");
            e.Property(x => x.NgayTao).HasColumnName("ngay_tao");
            e.Property(x => x.MaVaiTro).HasColumnName("ma_vai_tro");
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => x.SoDienThoai).IsUnique();
            e.HasOne(x => x.VaiTro).WithMany().HasForeignKey(x => x.MaVaiTro);
        });

        b.Entity<PhienDangNhap>(e =>
        {
            e.ToTable("phien_dang_nhap");
            e.HasKey(x => x.MaPhien);
            e.Property(x => x.MaPhien).HasColumnName("ma_phien");
            e.Property(x => x.RefreshToken).HasColumnName("refresh_token").HasMaxLength(500).IsRequired();
            e.Property(x => x.ThoiGianTao).HasColumnName("thoi_gian_tao");
            e.Property(x => x.ThoiHan).HasColumnName("thoi_han");
            e.Property(x => x.DaThuHoi).HasColumnName("da_thu_hoi");
            e.Property(x => x.MaTaiKhoan).HasColumnName("ma_tai_khoan");
            e.HasIndex(x => x.RefreshToken).IsUnique();
            e.HasOne<TaiKhoan>().WithMany().HasForeignKey(x => x.MaTaiKhoan);
        });

        b.Entity<MaXacNhan>(e =>
        {
            e.ToTable("ma_xac_nhan");
            e.HasKey(x => x.MaXacNhanId);
            e.Property(x => x.MaXacNhanId).HasColumnName("ma_xac_nhan");
            e.Property(x => x.MaOtp).HasColumnName("ma_otp").HasMaxLength(10).IsRequired();
            e.Property(x => x.MucDich).HasColumnName("muc_dich").HasMaxLength(20).IsRequired();
            e.Property(x => x.ThoiHan).HasColumnName("thoi_han");
            e.Property(x => x.DaSuDung).HasColumnName("da_su_dung");
            e.Property(x => x.MaTaiKhoan).HasColumnName("ma_tai_khoan");
            e.HasOne<TaiKhoan>().WithMany().HasForeignKey(x => x.MaTaiKhoan);
        });
    }
}
