# EVCharge — Hệ thống quản lý mạng lưới trạm sạc xe điện (SOA, ASP.NET Core)

Nhóm **Phát Triển Kiên Cường** — Học phần Kiến trúc hướng dịch vụ, ĐH Quy Nhơn.
Kiến trúc và thiết kế chi tiết: xem báo cáo cuối kỳ (11 dịch vụ, Gateway YARP, JWT, RabbitMQ).

## Yêu cầu
- .NET 10 SDK (`dotnet --version` ≥ 10.0)
- Git, (tùy chọn) Docker Desktop cho RabbitMQ/MySQL

## Chạy nhanh
```bash
dotnet restore EVCharge.slnx
dotnet build EVCharge.slnx

# Cách 1: chạy tất cả (nặng máy, mỗi dịch vụ 1 tiến trình)
./scripts/run-all.sh          # Linux/macOS/Git Bash
./scripts/run-all.ps1         # Windows PowerShell

# Cách 2 (khuyến nghị khi đang code): chỉ chạy Gateway + Auth + dịch vụ của mình
dotnet run --project src/Gateway/EVCharge.Gateway
dotnet run --project src/Services/Auth
dotnet run --project src/Services/Station
```
Kiểm tra bằng `tests/smoke.http`. Tài liệu API của từng dịch vụ: `http://localhost:<cổng>/scalar`.

## Bản đồ dịch vụ
| Dịch vụ | Thư mục | Cổng | Tiền tố qua Gateway | Phụ trách |
|---|---|---|---|---|
| Gateway (YARP) | `src/Gateway` | 5100 | `/api/v1/...` | Trọng |
| Auth | `src/Services/Auth` | 5101 | `/auth` | Trọng |
| User & Vehicle | `src/Services/User` | 5102 | `/users`, `/vehicles` | Trọng |
| Station & Search* | `src/Services/Station` | 5103 | `/stations` | Chí |
| Device Monitoring* | `src/Services/Device` | 5104 | `/devices` | Chí |
| Reservation | `src/Services/Reservation` | 5105 | `/reservations` | Khải |
| Charging Session | `src/Services/Session` | 5106 | `/charging-sessions` | Khải |
| Tariff* | `src/Services/Tariff` | 5107 | `/tariffs` | Phi |
| Billing & Invoice | `src/Services/Billing` | 5108 | `/billing` | Phi |
| Payment | `src/Services/Payment` | 5109 | `/payments` | Phi |
| Report | `src/Services/Report` | 5110 | `/reports` | Trọng |
| Notification | `src/Services/Notification` | 5111 | `/notifications` | Trọng |

\* Cổng/tiền tố của Station, Device, Tariff do nhóm đề xuất (báo cáo mục 4.1 chưa ghi) — chốt ở cuộc họp.

## Quy ước chung (lấy từ báo cáo mục 4.1)
- Đường dẫn ngoài: `/api/v1/<tiền tố>/<tài nguyên>`; Gateway bỏ `/api/v1` trước khi chuyển tới dịch vụ.
- JSON `camelCase` theo tên cột (`ma_tai_khoan` → `maTaiKhoan`); ngày giờ ISO 8601, UTC.
- Xác thực: `Authorization: Bearer <JWT>`; claim `sub` = `ma_tai_khoan`, `role` ∈ `KHACH_HANG | NHAN_VIEN | QUAN_TRI`.
- Lỗi: ProblemDetails (`application/problem+json`).
- Mỗi dịch vụ có CSDL riêng (`evcharge_<tên>`), **không** truy vấn chéo CSDL của dịch vụ khác — gọi API hoặc nghe sự kiện.
- Dùng chung code chỉ qua `EVCharge.Shared` (JWT, vai trò, hợp đồng sự kiện). Sửa Shared phải báo cả nhóm.

## Quy trình Git
Xem `docs/QUY_TRINH_GIT.md`.

## Trạng thái hiện tại
- Auth: register / login (JWT) / logout / me / admin-ping chạy được (SQLite tạm).
- Các dịch vụ còn lại: khung rỗng + `ping`, `secure-ping` để kiểm tra Gateway và JWT.
- Chưa làm: RabbitMQ, MySQL, giao diện Web (Blazor), RS256 (hiện dùng HS256 khi dev).
