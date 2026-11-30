using Microsoft.EntityFrameworkCore;

namespace EVCharge.Report.Data;

public class ReportDbContext(DbContextOptions<ReportDbContext> options) : DbContext(options)
{
    public DbSet<LichSuHoatDong> LichSuHoatDongs => Set<LichSuHoatDong>();
    public DbSet<ThongKeNgay> ThongKeNgays => Set<ThongKeNgay>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<LichSuHoatDong>(e =>
        {
            e.ToTable("lich_su_hoat_dong");
            e.HasKey(x => x.MaBanGhi);
            e.Property(x => x.MaBanGhi).HasColumnName("ma_ban_ghi");
            e.Property(x => x.LoaiSuKien).HasColumnName("loai_su_kien").HasMaxLength(20).IsRequired();
            e.Property(x => x.MaThamChieu).HasColumnName("ma_tham_chieu");
            e.Property(x => x.MaTaiKhoan).HasColumnName("ma_tai_khoan");
            e.Property(x => x.MaTram).HasColumnName("ma_tram");
            e.Property(x => x.KhuVuc).HasColumnName("khu_vuc").HasMaxLength(100);
            e.Property(x => x.MaTruSac).HasColumnName("ma_tru_sac");
            e.Property(x => x.SoTien).HasColumnName("so_tien").HasPrecision(12, 0);
            e.Property(x => x.DienNangKwh).HasColumnName("dien_nang_kwh").HasPrecision(8, 2);
            e.Property(x => x.TrangThai).HasColumnName("trang_thai").HasMaxLength(20).IsRequired();
            e.Property(x => x.ThoiGianBatDau).HasColumnName("thoi_gian_bat_dau");
            e.Property(x => x.ThoiGianKetThuc).HasColumnName("thoi_gian_ket_thuc");
            e.Property(x => x.ThoiDiemGhiNhan).HasColumnName("thoi_diem_ghi_nhan");
            e.HasIndex(x => new { x.LoaiSuKien, x.MaThamChieu }).IsUnique();
        });

        b.Entity<ThongKeNgay>(e =>
        {
            e.ToTable("thong_ke_ngay");
            e.HasKey(x => x.MaThongKe);
            e.Property(x => x.MaThongKe).HasColumnName("ma_thong_ke");
            e.Property(x => x.Ngay).HasColumnName("ngay");
            e.Property(x => x.MaTram).HasColumnName("ma_tram");
            e.Property(x => x.KhuVuc).HasColumnName("khu_vuc").HasMaxLength(100);
            e.Property(x => x.TongDoanhThu).HasColumnName("tong_doanh_thu").HasPrecision(14, 0);
            e.Property(x => x.SoGiaoDich).HasColumnName("so_giao_dich");
            e.Property(x => x.SoLuotDatCho).HasColumnName("so_luot_dat_cho");
            e.Property(x => x.SoPhienSac).HasColumnName("so_phien_sac");
            e.Property(x => x.TongDienNangKwh).HasColumnName("tong_dien_nang_kwh").HasPrecision(10, 2);
            e.Property(x => x.TongPhutSuDung).HasColumnName("tong_phut_su_dung");
            e.Property(x => x.NgayCapNhat).HasColumnName("ngay_cap_nhat");
            e.HasIndex(x => new { x.Ngay, x.MaTram }).IsUnique();
        });
    }
}
