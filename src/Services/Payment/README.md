# EVCharge.Payment

- Mô tả: Thanh toán và quản lý giao dịch (quản lý phương thức thanh toán, tích hợp cổng **VNPay Sandbox thật** chuẩn `2.1.0` ký `HMAC-SHA512` từ `WebMVC`, khóa cứng số tiền theo hóa đơn, tự chọn ngân hàng trên trang VNPay, xác thực callback `vnp_SecureHash`, cập nhật hóa đơn Billing, gửi doanh thu sang Report và gửi thông báo sang Notification)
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

### Cổng VNPay Sandbox thật (`sandbox.vnpaytest.vn`, chuẩn 2.1.0 HMAC-SHA512)
- `POST /payments/vnpay/create-url`: tạo giao dịch `CHO_XU_LY` với số tiền khóa cứng từ Billing và trả về `paymentUrl` trỏ sang `https://sandbox.vnpaytest.vn/paymentv2/vpcpay.html` (để trống `vnp_BankCode` cho người dùng tự chọn ngân hàng trên trang VNPay).
- `GET /payments/vnpay/callback`: nhận tham số `vnp_*` từ trang `/vnpay-return`, xác thực chữ ký `HMAC-SHA512` (`vnp_SecureHash`), kiểm tra khớp số tiền, xử lý idempotent và đồng bộ Billing + Report + Notification.

### Giao dịch thanh toán
- `POST /payments` (`CreatePayment` — tạo giao dịch `CHO_XU_LY` từ hóa đơn chưa thanh toán)
- `POST /payments/{maGiaoDich}/process` (`ProcessPayment` — xử lý thanh toán giả lập `THANH_CONG` hoặc `THAT_BAI`)
- `POST /payments/pay` (tạo và xử lý giao dịch trong 1 bước)
- `PATCH /payments/{maGiaoDich}/status` (`UpdatePaymentStatus` — `QUAN_TRI` / `NHAN_VIEN` / nội bộ)
- `GET /payments/{maGiaoDich}` (`GetPayment` — chi tiết giao dịch)
- `GET /payments` (`ListPayments` — lịch sử giao dịch của khách hàng hoặc tra cứu toàn hệ thống cho `NHAN_VIEN`/`QUAN_TRI`)
