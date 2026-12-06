# EVCharge.Reservation

- Mô tả: Dịch vụ Đặt chỗ sạc (giữ chỗ trước, chống trùng khung giờ, tự động hủy quá hạn)
- Cổng: `5105`
- Tiền tố qua Gateway: `/api/v1/reservations`
- CSDL: SQLite `evcharge_reservation.db`
- Người phụ trách: Khải
- Chạy: `dotnet run --project src/Services/Reservation`
- Tài liệu API (khi chạy): `http://localhost:5105/scalar`

## API đã triển khai
- `GET /reservations/ping`, `GET /reservations/secure-ping`
- `POST /reservations` — Đặt giữ chỗ trụ sạc, kiểm tra trùng khung giờ (`409`), giữ chỗ trụ & gửi thông báo/báo cáo
- `GET /reservations` — Danh sách phiếu đặt chỗ (`KHACH_HANG` xem của mình; `NHAN_VIEN`/`QUAN_TRI` xem tất cả, có lọc & phân trang)
- `GET /reservations/{maDatCho}` — Chi tiết phiếu đặt chỗ (Chủ phiếu, `NHAN_VIEN`, `QUAN_TRI`, hoặc Nội bộ `X-Internal-Key`)
- `GET /reservations/chargers/{maTruSac}/active` — Danh sách đặt chỗ hiệu lực của trụ sạc
- `POST /reservations/{maDatCho}/cancel` (và `PATCH`) — Hủy phiếu đặt chỗ và giải phóng trụ
- `POST /reservations/{maDatCho}/check-in` — Đánh dấu đã nhận trụ / gắn `maPhienSac` khi bắt đầu sạc
- `POST /reservations/expire-overdue` — Quét và hủy các phiếu quá hạn check-in (ngoài tác vụ nền `ReservationExpiryWorker`)
