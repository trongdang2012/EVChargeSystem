# EVCharge.Tariff

- Mô tả: Quản lý đơn giá sạc (phân biệt theo trạm, loại trụ thường/nhanh/siêu nhanh và khung giờ cao điểm/bình thường/thấp điểm)
- Cổng: 5107
- Tiền tố qua Gateway: `/api/v1/tariffs`
- Người phụ trách: Phi
- Chạy: `dotnet run --project src/Services/Tariff`
- Tài liệu API (khi chạy): http://localhost:5107/scalar

## Điểm cuối đã triển khai
- `GET /tariffs/ping`, `GET /tariffs/secure-ping`
- `GET /tariffs` (`ListTariffs` — lọc theo trạm, loại trụ, khung giờ, trạng thái, từ khóa)
- `GET /tariffs/{maDonGia}` (`GetTariff` theo mã đơn giá)
- `GET /tariffs/applicable` (`GetTariff` tra cứu đơn giá áp dụng theo `maTram`, `loaiTru`/`congSuatKw`, `thoiDiem`/`khungGio`)
- `POST /tariffs` (`CreateTariff` — `QUAN_TRI` / `NHAN_VIEN`)
- `PUT /tariffs/{maDonGia}` (`UpdateTariff` — `QUAN_TRI` / `NHAN_VIEN`)
- `PATCH /tariffs/{maDonGia}/status` (`UpdateTariffStatus` — `QUAN_TRI` / `NHAN_VIEN`)
- `DELETE /tariffs/{maDonGia}` (`DeleteTariff` — `QUAN_TRI` / `NHAN_VIEN`)
