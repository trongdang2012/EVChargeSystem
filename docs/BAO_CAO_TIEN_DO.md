# Dàn ý báo cáo tiến độ cho giáo viên (khoảng 5–7 phút)

**1. Nhắc lại hệ thống (30 giây):** quản lý mạng lưới trạm sạc xe điện theo SOA, 11 dịch vụ, Gateway, JWT.

**2. Đã làm (nói đúng thực tế):**
- Chốt công nghệ: ASP.NET Core (.NET 10), YARP, EF Core, JWT, RabbitMQ (kế hoạch).
- Phân chia dịch vụ cho 4 thành viên theo báo cáo thiết kế; thống nhất quy ước API (đường dẫn, JSON, lỗi, JWT claim).
- Dựng repo GitHub (monorepo), quy trình nhánh/PR, bảng công việc.
- Bộ khung giải pháp: 1 Gateway + 11 dịch vụ + thư viện chung; **Auth chạy được thật** (đăng ký, đăng nhập, JWT, phân quyền theo vai trò).

**3. Demo (2 phút):** mở Scalar của Auth → đăng nhập → lấy token → gọi `secure-ping` của một dịch vụ khác **qua Gateway** (không token: 401; có token: 200; khách hàng gọi API quản trị: 403). Điểm nhấn: các dịch vụ độc lập nhưng dùng chung một token.

**4. Chưa làm / bước tiếp theo:** nghiệp vụ và CSDL từng dịch vụ, RabbitMQ, giao diện Blazor, nâng JWT lên RS256 như báo cáo. Nêu mốc thời gian.

**5. Khó khăn / cần hỗ trợ:** (điền theo thực tế sau họp, ví dụ phụ thuộc giữa các dịch vụ, cách tích hợp thanh toán giả lập).

> Nếu giáo viên hỏi "vì sao không làm một khối": trả lời bằng ý trong báo cáo mục 1.2 — tách dịch vụ để một dịch vụ lỗi/bảo trì (ví dụ Thanh toán) không làm sập việc tìm trạm.
