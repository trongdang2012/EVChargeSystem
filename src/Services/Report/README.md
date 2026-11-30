# EVCharge.Report

Dịch vụ Báo cáo và Thống kê — cổng `5110`, tiền tố `/reports`, CSDL SQLite `evcharge_report.db`.

## API đã triển khai (mục 4.1.3)
- `POST /reports/events` — Ghi nhận sự kiện `DAT_CHO | PHIEN_SAC | THANH_TOAN` (idempotent theo `(loaiSuKien, maThamChieu)`), tự động cộng dồn vào `thong_ke_ngay`
- `GET /reports/history` — Tra cứu lịch sử đặt chỗ, phiên sạc, thanh toán (`KHACH_HANG` chỉ xem của mình; `NHAN_VIEN`/`QUAN_TRI` xem toàn bộ)
- `GET /reports/revenue` — Thống kê doanh thu theo kỳ, trạm và khu vực (`QUAN_TRI`)
- `GET /reports/usage` — Thống kê tần suất sử dụng theo trạm hoặc từng trụ sạc (`QUAN_TRI`)
