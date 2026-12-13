# EVCharge.Session

- Mô tả: Dịch vụ Quản lý Phiên sạc (mở phiên sau khi cắm dây + quét QR, ghi nhận telemetry tăng dần, kết thúc phiên bình thường/sự cố, trả trụ về trống và gọi Billing/Report/Notification)
- Cổng: `5106`
- Tiền tố qua Gateway: `/api/v1/charging-sessions`
- CSDL: SQLite `evcharge_session.db`
- Người phụ trách: Khải
- Chạy: `dotnet run --project src/Services/Session`
- Tài liệu API (khi chạy): `http://localhost:5106/scalar`

## API đã triển khai
- `GET /charging-sessions/ping`, `GET /charging-sessions/secure-ping`
- `POST /charging-sessions` (và `/start`) — Mở phiên sạc (kiểm tra cắm dây + QR, check-in phiếu đặt chỗ nếu có, chống mở trùng phiên trên cùng trụ/xe)
- `GET /charging-sessions` — Danh sách phiên sạc (`KHACH_HANG` xem của mình; `NHAN_VIEN`/`QUAN_TRI` xem tất cả, có lọc & phân trang)
- `GET /charging-sessions/active` — Danh sách phiên đang sạc
- `GET /charging-sessions/{maPhienSac}` — Chi tiết phiên sạc (khớp hợp đồng `Billing Service`)
- `POST /charging-sessions/{maPhienSac}/telemetry` — Cập nhật công suất, điện năng tích lũy tăng dần, phần trăm pin & lưu chuỗi `du_lieu_sac`
- `GET /charging-sessions/{maPhienSac}/telemetry` — Lịch sử telemetry của phiên sạc
- `POST /charging-sessions/{maPhienSac}/stop` (và `/finish`) — Kết thúc phiên khi dừng/đầy pin/rút dây, trả trụ về `AVAILABLE`, tự động gọi Billing/Report/Notification
- `POST /charging-sessions/{maPhienSac}/fault` — Ngắt phiên do sự cố thiết bị, chuyển trụ `FAULTED` và phát cảnh báo
