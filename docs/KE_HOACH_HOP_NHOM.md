# Kế hoạch buổi họp nhóm — triển khai ASP.NET

Đề tài: Hệ thống quản lý mạng lưới trạm sạc xe điện (SOA) · 4 người: Trọng (nhóm trưởng), Chí, Khải, Phi.

## 1. Chốt công nghệ (báo cáo đã định hướng, cần xác nhận)
| Hạng mục | Đề xuất | Cần nhóm chốt |
|---|---|---|
| Nền tảng | ASP.NET Core Web API, .NET 10 | Cả nhóm cài cùng bản SDK |
| Kiểu viết API | Minimal API **hoặc** Controllers | Chọn 1 kiểu cho cả nhóm (Controllers quen hơn nếu đã học MVC) |
| Gateway | YARP | Đã có trong khung |
| CSDL | Mỗi dịch vụ 1 DB riêng; dev tạm SQLite | MySQL hay SQL Server khi chạy thật? |
| ORM | EF Core | Code-first + Migrations |
| Giao tiếp bất đồng bộ | RabbitMQ (+ MassTransit hoặc client thuần) | Làm từ mốc 2 |
| Giao diện | Blazor (báo cáo mục 4.2 đang trống) | Ai làm khung + trang nào |
| Xác thực | JWT (khung đang HS256; báo cáo ghi RS256) | Khi nào nâng RS256 |

## 2. Phân chia khối lượng (dựa trên báo cáo mục 2.3.1 và VI)
| Người | Dịch vụ | Ghi chú |
|---|---|---|
| **Trọng** | Auth, User & Vehicle, Report, Notification + Gateway + Shared + dựng repo | Nhiều nhất. Auth đã chạy được → ưu tiên User, Report/Notification chủ yếu nghe sự kiện nên nhẹ |
| **Chí** | Station & Search, Device Monitoring | Là nguồn dữ liệu trạm/trụ cho Reservation và Session → **cần xong sớm phần đọc dữ liệu** |
| **Khải** | Reservation, Charging Session | Phụ thuộc Station, Device; phát sự kiện `PhienSacKetThuc` |
| **Phi** | Tariff, Billing & Invoice, Payment | Chuỗi Tariff → Billing → Payment; Billing nghe `PhienSacKetThuc` |

Gợi ý cân tải để nhóm cân nhắc: chuyển **Notification** từ Trọng sang Chí (Chí hiện chỉ 2 dịch vụ, Trọng đang gánh thêm Gateway, Shared, Web shell). Giao diện Blazor: Trọng làm khung (layout, đăng nhập), mỗi người tự làm trang cho dịch vụ của mình.

## 3. Phụ thuộc giữa dịch vụ (để biết ai chờ ai)
- Auth → User: tạo hồ sơ sau đăng ký.
- Reservation, Session → Station/Device: kiểm tra trụ rảnh, đọc trạng thái.
- Session → (sự kiện `PhienSacKetThuc`) → Billing, Report.
- Billing → Tariff (lấy đơn giá); Payment → Billing (lấy hóa đơn).
- `DatChoDuocTao`, `ThanhToanThanhCong`, `ThietBiBaoLoi` → Notification, Report.

**Cách tránh chờ nhau:** mỗi người tự dựng dữ liệu giả (seed) cho dịch vụ của mình và để các dịch vụ khác gọi thử; thống nhất sớm hợp đồng JSON/sự kiện (file `Shared/Events/IntegrationEvents.cs` đang là bản nháp để cả nhóm sửa trong họp).

## 4. Quản lý mã nguồn
Xem `QUY_TRINH_GIT.md`. Tóm tắt: monorepo GitHub, `main` + `develop` + `feature/*`, PR có review, branch protection, GitHub Projects làm bảng Kanban, CODEOWNERS theo thư mục.

## 5. Mốc đề xuất (điều chỉnh theo hạn của giáo viên)
1. **Mốc 0 — Khung:** repo, Gateway, Shared, Auth chạy, mọi người clone và chạy được.
2. **Mốc 1 — Dữ liệu + API đọc:** mỗi dịch vụ có CSDL, entity theo mục 3.3, các API GET/POST chính.
3. **Mốc 2 — Liên kết:** gọi API giữa dịch vụ + RabbitMQ cho các sự kiện.
4. **Mốc 3 — Giao diện + hoàn thiện:** Blazor, kiểm thử luồng đặt chỗ → sạc → tính phí → thanh toán, viết mục 4.2/V cho báo cáo.

## 6. Việc ngay sau họp
- [ ] Trọng: tạo repo GitHub, push khung, mời 3 bạn, bật branch protection.
- [ ] Cả nhóm: cài .NET 10 SDK, clone, `dotnet build`, chạy `tests/smoke.http`.
- [ ] Mỗi người: tạo issue cho từng API trong phần mình (lấy từ bảng mục 4.1 báo cáo), gán vào bảng Kanban.
- [ ] Chí: ưu tiên API tìm trạm/trạng thái trụ để Khải dùng.
- [ ] Cả nhóm: chốt kiểu viết API, CSDL, hợp đồng sự kiện.
