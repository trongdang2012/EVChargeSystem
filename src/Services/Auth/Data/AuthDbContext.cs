using EVCharge.Shared.Security;
using Microsoft.EntityFrameworkCore;

namespace EVCharge.Auth.Data;

public class AuthDbContext(DbContextOptions<AuthDbContext> options) : DbContext(options)
{
    public DbSet<VaiTro> VaiTros => Set<VaiTro>();
    public DbSet<TaiKhoan> TaiKhoans => Set<TaiKhoan>();
    public DbSet<PhienDangNhap> PhienDangNhaps => Set<PhienDangNhap>();

    public const int RoleKhachHang = 1, RoleNhanVien = 2, RoleQuanTri = 3;

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<VaiTro>(e =>
        {
            e.ToTable("vai_tro");
            e.HasKey(x => x.MaVaiTro);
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
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => x.SoDienThoai).IsUnique();
            e.HasOne(x => x.VaiTro).WithMany().HasForeignKey(x => x.MaVaiTro);
        });

        b.Entity<PhienDangNhap>(e =>
        {
            e.ToTable("phien_dang_nhap");
            e.HasKey(x => x.MaPhien);
            e.HasIndex(x => x.RefreshToken).IsUnique();
        });
    }
}
