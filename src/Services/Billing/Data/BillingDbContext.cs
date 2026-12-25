using Microsoft.EntityFrameworkCore;

namespace EVCharge.Billing.Data;

public class BillingDbContext(DbContextOptions<BillingDbContext> options) : DbContext(options)
{
    public DbSet<BanGhiTinhPhi> BanGhiTinhPhis => Set<BanGhiTinhPhi>();
    public DbSet<HoaDon> HoaDons => Set<HoaDon>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<BanGhiTinhPhi>(e =>
        {
            e.ToTable("ban_ghi_tinh_phi");
            e.HasKey(x => x.MaBanGhiTinhPhi);
            e.Property(x => x.MaBanGhiTinhPhi).HasColumnName("ma_ban_ghi_tinh_phi");
            e.Property(x => x.MaPhienSac).HasColumnName("ma_phien_sac");
            e.Property(x => x.MaTaiKhoan).HasColumnName("ma_tai_khoan");
            e.Property(x => x.MaTram).HasColumnName("ma_tram");
            e.Property(x => x.KhuVuc).HasColumnName("khu_vuc").HasMaxLength(100);
            e.Property(x => x.MaTruSac).HasColumnName("ma_tru_sac");
            e.Property(x => x.LoaiTru).HasColumnName("loai_tru").HasMaxLength(20).IsRequired();
            e.Property(x => x.CongSuatKw).HasColumnName("cong_suat_kw").HasPrecision(8, 2);
            e.Property(x => x.DienNangKwh).HasColumnName("dien_nang_kwh").HasPrecision(10, 3);
            e.Property(x => x.SoPhutSac).HasColumnName("so_phut_sac");
            e.Property(x => x.SoPhutChiemTruQuaHan).HasColumnName("so_phut_chiem_tru_qua_han");
            e.Property(x => x.ThoiGianBatDau).HasColumnName("thoi_gian_bat_dau");
            e.Property(x => x.ThoiGianKetThuc).HasColumnName("thoi_gian_ket_thuc");
            e.Property(x => x.MaDonGia).HasColumnName("ma_don_gia");
            e.Property(x => x.TenDonGia).HasColumnName("ten_don_gia").HasMaxLength(150).IsRequired();
            e.Property(x => x.KhungGio).HasColumnName("khung_gio").HasMaxLength(20).IsRequired();
            e.Property(x => x.DonGiaKwh).HasColumnName("don_gia_kwh").HasPrecision(10, 0);
            e.Property(x => x.PhiThoiGianMoiPhut).HasColumnName("phi_thoi_gian_moi_phut").HasPrecision(10, 0);
            e.Property(x => x.TienDien).HasColumnName("tien_dien").HasPrecision(12, 0);
            e.Property(x => x.TienThoiGian).HasColumnName("tien_thoi_gian").HasPrecision(12, 0);
            e.Property(x => x.PhiDichVu).HasColumnName("phi_dich_vu").HasPrecision(12, 0);
            e.Property(x => x.TongChiPhi).HasColumnName("tong_chi_phi").HasPrecision(12, 0);
            e.Property(x => x.NgayTao).HasColumnName("ngay_tao");
            e.HasIndex(x => x.MaPhienSac).IsUnique();
        });

        b.Entity<HoaDon>(e =>
        {
            e.ToTable("hoa_don");
            e.HasKey(x => x.MaHoaDon);
            e.Property(x => x.MaHoaDon).HasColumnName("ma_hoa_don");
            e.Property(x => x.SoHoaDon).HasColumnName("so_hoa_don").HasMaxLength(40).IsRequired();
            e.Property(x => x.MaBanGhiTinhPhi).HasColumnName("ma_ban_ghi_tinh_phi");
            e.Property(x => x.MaPhienSac).HasColumnName("ma_phien_sac");
            e.Property(x => x.MaTaiKhoan).HasColumnName("ma_tai_khoan");
            e.Property(x => x.MaTram).HasColumnName("ma_tram");
            e.Property(x => x.KhuVuc).HasColumnName("khu_vuc").HasMaxLength(100);
            e.Property(x => x.MaTruSac).HasColumnName("ma_tru_sac");
            e.Property(x => x.DienNangKwh).HasColumnName("dien_nang_kwh").HasPrecision(10, 3);
            e.Property(x => x.SoPhutSac).HasColumnName("so_phut_sac");
            e.Property(x => x.SoPhutChiemTruQuaHan).HasColumnName("so_phut_chiem_tru_qua_han");
            e.Property(x => x.TongTien).HasColumnName("tong_tien").HasPrecision(12, 0);
            e.Property(x => x.TrangThaiThanhToan).HasColumnName("trang_thai_thanh_toan").HasMaxLength(25).IsRequired();
            e.Property(x => x.MaGiaoDichCuoi).HasColumnName("ma_giao_dich_cuoi");
            e.Property(x => x.ThoiGianTao).HasColumnName("thoi_gian_tao");
            e.Property(x => x.ThoiGianThanhToan).HasColumnName("thoi_gian_thanh_toan");
            e.HasIndex(x => x.SoHoaDon).IsUnique();
            e.HasIndex(x => x.MaPhienSac).IsUnique();
            e.HasOne(x => x.BanGhiTinhPhi).WithOne().HasForeignKey<HoaDon>(x => x.MaBanGhiTinhPhi);
        });
    }
}
