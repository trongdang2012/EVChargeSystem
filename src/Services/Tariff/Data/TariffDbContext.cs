using Microsoft.EntityFrameworkCore;

namespace EVCharge.Tariff.Data;

public class TariffDbContext(DbContextOptions<TariffDbContext> options) : DbContext(options)
{
    public DbSet<DonGiaSac> DonGiaSacs => Set<DonGiaSac>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<DonGiaSac>(e =>
        {
            e.ToTable("don_gia_sac");
            e.HasKey(x => x.MaDonGia);
            e.Property(x => x.MaDonGia).HasColumnName("ma_don_gia");
            e.Property(x => x.MaTram).HasColumnName("ma_tram");
            e.Property(x => x.TenDonGia).HasColumnName("ten_don_gia").HasMaxLength(150).IsRequired();
            e.Property(x => x.LoaiTru).HasColumnName("loai_tru").HasMaxLength(20).IsRequired();
            e.Property(x => x.KhungGio).HasColumnName("khung_gio").HasMaxLength(20).IsRequired();
            e.Property(x => x.GioBatDau).HasColumnName("gio_bat_dau");
            e.Property(x => x.GioKetThuc).HasColumnName("gio_ket_thuc");
            e.Property(x => x.DonGiaKwh).HasColumnName("don_gia_kwh").HasPrecision(10, 0);
            e.Property(x => x.PhiThoiGianMoiPhut).HasColumnName("phi_thoi_gian_moi_phut").HasPrecision(10, 0);
            e.Property(x => x.PhiDichVu).HasColumnName("phi_dich_vu").HasPrecision(10, 0);
            e.Property(x => x.ApDungTu).HasColumnName("ap_dung_tu");
            e.Property(x => x.ApDungDen).HasColumnName("ap_dung_den");
            e.Property(x => x.TrangThai).HasColumnName("trang_thai").HasMaxLength(20).IsRequired();
            e.Property(x => x.MoTa).HasColumnName("mo_ta").HasMaxLength(300);
            e.Property(x => x.NgayTao).HasColumnName("ngay_tao");
            e.Property(x => x.NgayCapNhat).HasColumnName("ngay_cap_nhat");

            e.HasIndex(x => new { x.MaTram, x.LoaiTru, x.KhungGio, x.TrangThai });

            var seedStart = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            e.HasData(
                new DonGiaSac
                {
                    MaDonGia = 1,
                    MaTram = null,
                    TenDonGia = "Đơn giá mặc định Sạc thường AC (Giờ bình thường)",
                    LoaiTru = "THUONG",
                    KhungGio = "BINH_THUONG",
                    GioBatDau = null,
                    GioKetThuc = null,
                    DonGiaKwh = 3200m,
                    PhiThoiGianMoiPhut = 0m,
                    PhiDichVu = 0m,
                    ApDungTu = seedStart,
                    TrangThai = "HOAT_DONG",
                    MoTa = "Áp dụng mặc định toàn mạng lưới cho trụ AC <= 22 kW",
                    NgayTao = seedStart,
                    NgayCapNhat = seedStart
                },
                new DonGiaSac
                {
                    MaDonGia = 2,
                    MaTram = null,
                    TenDonGia = "Đơn giá mặc định Sạc nhanh DC (Giờ bình thường)",
                    LoaiTru = "NHANH",
                    KhungGio = "BINH_THUONG",
                    GioBatDau = null,
                    GioKetThuc = null,
                    DonGiaKwh = 3500m,
                    PhiThoiGianMoiPhut = 0m,
                    PhiDichVu = 0m,
                    ApDungTu = seedStart,
                    TrangThai = "HOAT_DONG",
                    MoTa = "Áp dụng mặc định toàn mạng lưới cho trụ DC 40-99 kW",
                    NgayTao = seedStart,
                    NgayCapNhat = seedStart
                },
                new DonGiaSac
                {
                    MaDonGia = 3,
                    MaTram = null,
                    TenDonGia = "Đơn giá mặc định Sạc siêu nhanh DC (Giờ bình thường)",
                    LoaiTru = "SIEU_NHANH",
                    KhungGio = "BINH_THUONG",
                    GioBatDau = null,
                    GioKetThuc = null,
                    DonGiaKwh = 3900m,
                    PhiThoiGianMoiPhut = 0m,
                    PhiDichVu = 0m,
                    ApDungTu = seedStart,
                    TrangThai = "HOAT_DONG",
                    MoTa = "Áp dụng mặc định toàn mạng lưới cho trụ DC >= 100 kW",
                    NgayTao = seedStart,
                    NgayCapNhat = seedStart
                },
                new DonGiaSac
                {
                    MaDonGia = 4,
                    MaTram = null,
                    TenDonGia = "Đơn giá Sạc nhanh DC - Giờ cao điểm tối (17:00 - 21:00)",
                    LoaiTru = "NHANH",
                    KhungGio = "CAO_DIEM",
                    GioBatDau = new TimeOnly(17, 0),
                    GioKetThuc = new TimeOnly(21, 0),
                    DonGiaKwh = 4200m,
                    PhiThoiGianMoiPhut = 0m,
                    PhiDichVu = 0m,
                    ApDungTu = seedStart,
                    TrangThai = "HOAT_DONG",
                    MoTa = "Khung giờ cao điểm buổi tối theo giờ địa phương (UTC+7)",
                    NgayTao = seedStart,
                    NgayCapNhat = seedStart
                },
                new DonGiaSac
                {
                    MaDonGia = 5,
                    MaTram = null,
                    TenDonGia = "Đơn giá Sạc siêu nhanh DC - Giờ cao điểm tối (17:00 - 21:00)",
                    LoaiTru = "SIEU_NHANH",
                    KhungGio = "CAO_DIEM",
                    GioBatDau = new TimeOnly(17, 0),
                    GioKetThuc = new TimeOnly(21, 0),
                    DonGiaKwh = 4600m,
                    PhiThoiGianMoiPhut = 0m,
                    PhiDichVu = 0m,
                    ApDungTu = seedStart,
                    TrangThai = "HOAT_DONG",
                    MoTa = "Khung giờ cao điểm buổi tối cho trụ >= 100 kW",
                    NgayTao = seedStart,
                    NgayCapNhat = seedStart
                },
                new DonGiaSac
                {
                    MaDonGia = 6,
                    MaTram = null,
                    TenDonGia = "Đơn giá Sạc nhanh DC - Giờ thấp điểm đêm (22:00 - 04:00)",
                    LoaiTru = "NHANH",
                    KhungGio = "THAP_DIEM",
                    GioBatDau = new TimeOnly(22, 0),
                    GioKetThuc = new TimeOnly(4, 0),
                    DonGiaKwh = 2800m,
                    PhiThoiGianMoiPhut = 0m,
                    PhiDichVu = 0m,
                    ApDungTu = seedStart,
                    TrangThai = "HOAT_DONG",
                    MoTa = "Khuyến khích sạc vào ban đêm (22:00 - 04:00 giờ địa phương)",
                    NgayTao = seedStart,
                    NgayCapNhat = seedStart
                },
                new DonGiaSac
                {
                    MaDonGia = 7,
                    MaTram = 12,
                    TenDonGia = "Trạm Nguyễn Huệ - Trụ DC 60kW",
                    LoaiTru = "NHANH",
                    KhungGio = "ALL",
                    GioBatDau = null,
                    GioKetThuc = null,
                    DonGiaKwh = 3500m,
                    PhiThoiGianMoiPhut = 1000m,
                    PhiDichVu = 0m,
                    ApDungTu = seedStart,
                    TrangThai = "HOAT_DONG",
                    MoTa = "Áp dụng áp dụng riêng tại Trạm sạc Nguyễn Huệ (Trụ 60kW, phí chiếm trụ quá hạn 1.000đ/phút)",
                    NgayTao = seedStart,
                    NgayCapNhat = seedStart
                },
                new DonGiaSac
                {
                    MaDonGia = 8,
                    MaTram = 15,
                    TenDonGia = "Trạm Quảng trường Quy Nhơn - Trụ Siêu nhanh 120kW",
                    LoaiTru = "SIEU_NHANH",
                    KhungGio = "ALL",
                    GioBatDau = null,
                    GioKetThuc = null,
                    DonGiaKwh = 3900m,
                    PhiThoiGianMoiPhut = 0m,
                    PhiDichVu = 0m,
                    ApDungTu = seedStart,
                    TrangThai = "HOAT_DONG",
                    MoTa = "Đơn giá áp dụng riêng tại Trạm Quảng trường Quy Nhơn (120kW)",
                    NgayTao = seedStart,
                    NgayCapNhat = seedStart
                }
            );
        });
    }
}
