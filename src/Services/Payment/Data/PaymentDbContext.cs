using Microsoft.EntityFrameworkCore;

namespace EVCharge.Payment.Data;

public class PaymentDbContext(DbContextOptions<PaymentDbContext> options) : DbContext(options)
{
    public DbSet<PhuongThucThanhToan> PhuongThucThanhToans => Set<PhuongThucThanhToan>();
    public DbSet<GiaoDichThanhToan> GiaoDichThanhToans => Set<GiaoDichThanhToan>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<PhuongThucThanhToan>(e =>
        {
            e.ToTable("phuong_thuc_thanh_toan");
            e.HasKey(x => x.MaPhuongThuc);
            e.Property(x => x.MaPhuongThuc).HasColumnName("ma_phuong_thuc");
            e.Property(x => x.MaCode).HasColumnName("ma_code").HasMaxLength(40).IsRequired();
            e.Property(x => x.TenPhuongThuc).HasColumnName("ten_phuong_thuc").HasMaxLength(100).IsRequired();
            e.Property(x => x.LoaiPhuongThuc).HasColumnName("loai_phuong_thuc").HasMaxLength(30).IsRequired();
            e.Property(x => x.MoTa).HasColumnName("mo_ta").HasMaxLength(255);
            e.Property(x => x.TrangThai).HasColumnName("trang_thai").HasMaxLength(20).IsRequired();
            e.Property(x => x.NgayTao).HasColumnName("ngay_tao");
            e.Property(x => x.NgayCapNhat).HasColumnName("ngay_cap_nhat");
            e.HasIndex(x => x.MaCode).IsUnique();

            var seedDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            e.HasData(
                new PhuongThucThanhToan
                {
                    MaPhuongThuc = 1,
                    MaCode = "VI_MOMO",
                    TenPhuongThuc = "Ví điện tử MoMo",
                    LoaiPhuongThuc = "VI_DIEN_TU",
                    MoTa = "Thanh toán nhanh qua ví điện tử MoMo",
                    TrangThai = "HOAT_DONG",
                    NgayTao = seedDate,
                    NgayCapNhat = seedDate
                },
                new PhuongThucThanhToan
                {
                    MaPhuongThuc = 2,
                    MaCode = "VNPAY_QR",
                    TenPhuongThuc = "Chuyển khoản VNPay / VietQR",
                    LoaiPhuongThuc = "CHUYEN_KHOAN_QR",
                    MoTa = "Quét mã QR ngân hàng qua cổng VNPay / VietQR",
                    TrangThai = "HOAT_DONG",
                    NgayTao = seedDate,
                    NgayCapNhat = seedDate
                },
                new PhuongThucThanhToan
                {
                    MaPhuongThuc = 3,
                    MaCode = "THE_NGAN_HANG",
                    TenPhuongThuc = "Thẻ ATM / Visa / Mastercard",
                    LoaiPhuongThuc = "THE_NGAN_HANG",
                    MoTa = "Thanh toán bằng thẻ nội địa hoặc quốc tế",
                    TrangThai = "HOAT_DONG",
                    NgayTao = seedDate,
                    NgayCapNhat = seedDate
                },
                new PhuongThucThanhToan
                {
                    MaPhuongThuc = 4,
                    MaCode = "TIEN_MAT",
                    TenPhuongThuc = "Tiền mặt tại quầy trạm sạc",
                    LoaiPhuongThuc = "TIEN_MAT",
                    MoTa = "Nhân viên trạm thu tiền mặt và xác nhận giao dịch",
                    TrangThai = "HOAT_DONG",
                    NgayTao = seedDate,
                    NgayCapNhat = seedDate
                }
            );
        });

        b.Entity<GiaoDichThanhToan>(e =>
        {
            e.ToTable("giao_dich_thanh_toan");
            e.HasKey(x => x.MaGiaoDich);
            e.Property(x => x.MaGiaoDich).HasColumnName("ma_giao_dich");
            e.Property(x => x.MaThamChieuNoiBo).HasColumnName("ma_tham_chieu_noi_bo").HasMaxLength(50).IsRequired();
            e.Property(x => x.MaHoaDon).HasColumnName("ma_hoa_don");
            e.Property(x => x.SoHoaDon).HasColumnName("so_hoa_don").HasMaxLength(40).IsRequired();
            e.Property(x => x.MaPhienSac).HasColumnName("ma_phien_sac");
            e.Property(x => x.MaTaiKhoan).HasColumnName("ma_tai_khoan");
            e.Property(x => x.MaTram).HasColumnName("ma_tram");
            e.Property(x => x.KhuVuc).HasColumnName("khu_vuc").HasMaxLength(100);
            e.Property(x => x.MaTruSac).HasColumnName("ma_tru_sac");
            e.Property(x => x.MaPhuongThuc).HasColumnName("ma_phuong_thuc");
            e.Property(x => x.TenPhuongThuc).HasColumnName("ten_phuong_thuc").HasMaxLength(100).IsRequired();
            e.Property(x => x.SoTien).HasColumnName("so_tien").HasPrecision(12, 0);
            e.Property(x => x.TrangThai).HasColumnName("trang_thai").HasMaxLength(20).IsRequired();
            e.Property(x => x.MaThamChieuCong).HasColumnName("ma_tham_chieu_cong").HasMaxLength(80);
            e.Property(x => x.NhaCungCapCong).HasColumnName("nha_cung_cap_cong").HasMaxLength(40);
            e.Property(x => x.MaNganHang).HasColumnName("ma_ngan_hang").HasMaxLength(20);
            e.Property(x => x.TenNganHang).HasColumnName("ten_ngan_hang").HasMaxLength(100);
            e.Property(x => x.QrPayload).HasColumnName("qr_payload").HasMaxLength(600);
            e.Property(x => x.CheckoutUrl).HasColumnName("checkout_url").HasMaxLength(300);
            e.Property(x => x.HanThanhToan).HasColumnName("han_thanh_toan");
            e.Property(x => x.GhiChu).HasColumnName("ghi_chu").HasMaxLength(255);
            e.Property(x => x.GhiChuKetQua).HasColumnName("ghi_chu_ket_qua").HasMaxLength(255);
            e.Property(x => x.ThoiGianTao).HasColumnName("thoi_gian_tao");
            e.Property(x => x.ThoiGianGiaoDich).HasColumnName("thoi_gian_giao_dich");

            e.HasIndex(x => x.MaThamChieuNoiBo).IsUnique();
            e.HasIndex(x => x.MaHoaDon);
            e.HasIndex(x => new { x.MaTaiKhoan, x.TrangThai });
            e.HasOne(x => x.PhuongThuc).WithMany().HasForeignKey(x => x.MaPhuongThuc);
        });
    }
}
