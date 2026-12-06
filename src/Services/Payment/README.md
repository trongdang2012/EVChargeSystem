# EVCharge.Payment

- Mô tả: Thanh toán và quản lý giao dịch (quản lý phương thức thanh toán, tạo/xử lý giao dịch thành công hoặc thất bại, cập nhật hóa đơn Billing, gửi doanh thu sang Report và gửi thông báo sang Notification)
- Cổng: 5109
- Tiền tố qua Gateway: `/api/v1/payments`
- Người phụ trách: Phi
- Chạy: `dotnet run --project src/Services/Payment`
- Tài liệu API (khi chạy): http://localhost:5109/scalar

## Điểm cuối đã triển khai
### Phương thức thanh toán
- `GET /payments/methods` (`ListPaymentMethods`)
- `GET /payments/methods/{maPhuongThuc}` (`GetPaymentMethod`)
- `POST /payments/methods` (`AddPaymentMethod` — `QUAN_TRI` / `NHAN_VIEN`)
- `PUT /payments/methods/{maPhuongThuc}` (`UpdatePaymentMethod` — `QUAN_TRI` / `NHAN_VIEN`)
- `PATCH /payments/methods/{maPhuongThuc}/status` (`UpdatePaymentMethodStatus` — `QUAN_TRI` / `NHAN_VIEN`)

### Giao dịch thanh toán
- `POST /payments` (`CreatePayment` — tạo giao dịch `CHO_XU_LY` từ hóa đơn chưa thanh toán)
- `POST /payments/{maGiaoDich}/process` (`ProcessPayment` — xử lý thanh toán qua cổng giả lập, hỗ trợ mô phỏng `THANH_CONG` hoặc `THAT_BAI`)
- `POST /payments/pay` (tạo và xử lý giao dịch trong 1 bước)
- `PATCH /payments/{maGiaoDich}/status` (`UpdatePaymentStatus` — `QUAN_TRI` / `NHAN_VIEN` / nội bộ)
- `GET /payments/{maGiaoDich}` (`GetPayment` — chi tiết giao dịch)
- `GET /payments` (`ListPayments` — lịch sử giao dịch của khách hàng hoặc tra cứu toàn hệ thống cho `NHAN_VIEN`/`QUAN_TRI`)
