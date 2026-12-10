# EVCharge.Billing

- Mô tả: Tính phí và quản lý hóa đơn (lấy dữ liệu phiên sạc từ Session Service, lấy đơn giá từ Tariff Service, tính tiền điện/thời gian/dịch vụ và xuất hóa đơn)
- Cổng: 5108
- Tiền tố qua Gateway: `/api/v1/billing`
- Người phụ trách: Phi
- Chạy: `dotnet run --project src/Services/Billing`
- Tài liệu API (khi chạy): http://localhost:5108/scalar

## Điểm cuối đã triển khai
- `GET /billing/ping`, `GET /billing/secure-ping`
- `POST /billing/calculate` (`CalculateFee` — tính thử/ước tính chi phí sạc)
- `POST /billing/invoices` (`SaveBilling` + `CreateInvoice` — lưu bản ghi tính phí & tạo hóa đơn)
- `POST /billing/sessions/{maPhienSac}/finalize` (tự động tính phí & xuất hóa đơn idempotent khi phiên sạc kết thúc)
- `GET /billing/invoices` (`ListInvoices` — khách hàng xem của mình; nhân viên/quản trị xem tất cả)
- `GET /billing/invoices/{maHoaDon}` (`GetInvoice` — chi tiết hóa đơn + bảng tính phí)
- `GET /billing/sessions/{maPhienSac}/invoice` (`GetInvoiceBySession` — tra cứu hóa đơn theo phiên sạc)
- `PATCH /billing/invoices/{maHoaDon}/payment-status` (`UpdateInvoicePaymentStatus` — cập nhật trạng thái thanh toán từ Payment Service)
