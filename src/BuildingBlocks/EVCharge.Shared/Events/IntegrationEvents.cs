namespace EVCharge.Shared.Events;

// BẢN NHÁP hợp đồng sự kiện (RabbitMQ). Tên sự kiện lấy từ báo cáo mục 4.1.
// Cả nhóm cần chốt các trường này ở cuộc họp — đổi sau sẽ ảnh hưởng nhiều service.

public record DatChoDuocTao(long MaDatCho, long MaTaiKhoan, long MaTruSac, DateTime BatDauLuc);

public record PhienSacKetThuc(long MaPhienSac, long MaTaiKhoan, long MaTramSac, decimal DienNangKwh, DateTime KetThucLuc);

public record ThanhToanThanhCong(long MaGiaoDich, long MaHoaDon, long MaTaiKhoan, decimal SoTien, DateTime LucThanhToan);

public record ThietBiBaoLoi(long MaTruSac, string MaLoi, DateTime LucBaoLoi);
