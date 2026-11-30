using Microsoft.EntityFrameworkCore;

namespace EVCharge.Notification.Data;

public class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : DbContext(options)
{
    public DbSet<MauThongBao> MauThongBaos => Set<MauThongBao>();
    public DbSet<ThongBao> ThongBaos => Set<ThongBao>();
    public DbSet<GuiThongBao> GuiThongBaos => Set<GuiThongBao>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<MauThongBao>(e =>
        {
            e.ToTable("mau_thong_bao");
            e.HasKey(x => x.MaMau);
            e.Property(x => x.MaMau).HasColumnName("ma_mau");
            e.Property(x => x.LoaiSuKien).HasColumnName("loai_su_kien").HasMaxLength(30).IsRequired();
            e.Property(x => x.TieuDeMau).HasColumnName("tieu_de_mau").HasMaxLength(150).IsRequired();
            e.Property(x => x.NoiDungMau).HasColumnName("noi_dung_mau").HasMaxLength(500).IsRequired();
            e.HasIndex(x => x.LoaiSuKien).IsUnique();
            e.HasData(
                new MauThongBao
                {
                    MaMau = 1,
                    LoaiSuKien = "XAC_NHAN_DAT_CHO",
                    TieuDeMau = "Xác nhận đặt chỗ #{maDatCho}",
                    NoiDungMau = "Phiếu đặt chỗ #{maDatCho} tại trạm {tenTram} đã được xác nhận."
                },
                new MauThongBao
                {
                    MaMau = 2,
                    LoaiSuKien = "NHAC_LICH",
                    TieuDeMau = "Nhắc lịch sạc sắp tới (#{maDatCho})",
                    NoiDungMau = "Lịch đặt chỗ #{maDatCho} của bạn sắp bắt đầu. Vui lòng di chuyển tới trụ sạc."
                },
                new MauThongBao
                {
                    MaMau = 3,
                    LoaiSuKien = "KET_THUC_SAC",
                    TieuDeMau = "Phiên sạc #{maPhienSac} đã hoàn tất",
                    NoiDungMau = "Phiên sạc #{maPhienSac} đã kết thúc với sản lượng {dienNangKwh} kWh."
                },
                new MauThongBao
                {
                    MaMau = 4,
                    LoaiSuKien = "KET_QUA_THANH_TOAN",
                    TieuDeMau = "Thanh toán hóa đơn #{maHoaDon}",
                    NoiDungMau = "Giao dịch #{maGiaoDich} với số tiền {soTien} VND đã được xử lý."
                },
                new MauThongBao
                {
                    MaMau = 5,
                    LoaiSuKien = "CANH_BAO_THIET_BI",
                    TieuDeMau = "Trụ sạc #{maTruSac} gặp lỗi",
                    NoiDungMau = "Cảnh báo thiết bị tại trụ sạc #{maTruSac}: {moTaLoi}."
                },
                new MauThongBao
                {
                    MaMau = 6,
                    LoaiSuKien = "KHOI_PHUC_MAT_KHAU",
                    TieuDeMau = "Mã khôi phục mật khẩu EVCharge",
                    NoiDungMau = "Mã xác nhận OTP của bạn là {maOtp}. Mã có hiệu lực trong 10 phút."
                }
            );
        });

        b.Entity<ThongBao>(e =>
        {
            e.ToTable("thong_bao");
            e.HasKey(x => x.MaThongBao);
            e.Property(x => x.MaThongBao).HasColumnName("ma_thong_bao");
            e.Property(x => x.MaNguoiNhan).HasColumnName("ma_nguoi_nhan");
            e.Property(x => x.LoaiSuKien).HasColumnName("loai_su_kien").HasMaxLength(30).IsRequired();
            e.Property(x => x.TieuDe).HasColumnName("tieu_de").HasMaxLength(150).IsRequired();
            e.Property(x => x.NoiDung).HasColumnName("noi_dung").HasMaxLength(500).IsRequired();
            e.Property(x => x.MaThamChieu).HasColumnName("ma_tham_chieu");
            e.Property(x => x.DaDoc).HasColumnName("da_doc");
            e.Property(x => x.ThoiGianTao).HasColumnName("thoi_gian_tao");
            e.Property(x => x.MaMau).HasColumnName("ma_mau");
            e.HasOne<MauThongBao>().WithMany().HasForeignKey(x => x.MaMau);
        });

        b.Entity<GuiThongBao>(e =>
        {
            e.ToTable("gui_thong_bao");
            e.HasKey(x => x.MaGui);
            e.Property(x => x.MaGui).HasColumnName("ma_gui");
            e.Property(x => x.KenhGui).HasColumnName("kenh_gui").HasMaxLength(15).IsRequired();
            e.Property(x => x.TrangThaiGui).HasColumnName("trang_thai_gui").HasMaxLength(15).IsRequired();
            e.Property(x => x.SoLanThu).HasColumnName("so_lan_thu");
            e.Property(x => x.ThoiGianGui).HasColumnName("thoi_gian_gui");
            e.Property(x => x.GhiChuLoi).HasColumnName("ghi_chu_loi").HasMaxLength(255);
            e.Property(x => x.MaThongBao).HasColumnName("ma_thong_bao");
            e.HasOne<ThongBao>().WithMany().HasForeignKey(x => x.MaThongBao);
        });
    }
}
