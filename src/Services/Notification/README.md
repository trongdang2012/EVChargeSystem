# EVCharge.Notification

Dịch vụ Thông báo — cổng `5111`, tiền tố `/notifications`, CSDL SQLite `evcharge_notification.db`.

## API đã triển khai (mục 4.1.4)
- `POST /notifications/events` — Tạo thông báo từ mẫu `mau_thong_bao` theo sự kiện và lưu lịch sử gửi
- `POST /notifications/{maThongBao}/send` — Gửi thông báo qua kênh `APP | EMAIL | SMS`
- `POST /notifications/alerts` — Gửi cảnh báo `CANH_BAO_THIET_BI` tới tất cả tài khoản `QUAN_TRI` và `NHAN_VIEN`
- `GET /notifications` — Danh sách thông báo của người dùng đang đăng nhập (`chiChuaDoc`, `loaiSuKien`)
- `PATCH /notifications/{maThongBao}/read` — Đánh dấu đã đọc
- `GET /notifications/stream` — Luồng Server-Sent Events (SSE) đẩy thông báo thời gian thực
