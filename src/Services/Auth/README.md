# EVCharge.Auth

Dịch vụ Xác thực và Phân quyền — cổng `5101`, tiền tố `/auth`, CSDL SQLite `evcharge_auth.db`.

## API đã triển khai (mục 4.1.1)
- `POST /auth/register` — Đăng ký tài khoản `KHACH_HANG`, đồng bộ tạo hồ sơ sang `EVCharge.User`
- `POST /auth/login` — Đăng nhập, trả Access Token + Refresh Token
- `POST /auth/refresh` — Làm mới Access Token (xoay vòng Refresh Token)
- `POST /auth/logout` — Thu hồi Refresh Token
- `POST /auth/validate-token` — Kiểm tra token và trạng thái tài khoản (nội bộ)
- `PUT /auth/password` — Đổi mật khẩu và thu hồi các phiên đăng nhập
- `POST /auth/password/reset` — Khôi phục mật khẩu 2 bước bằng OTP (`ma_xac_nhan`), gửi qua `EVCharge.Notification`
- `PUT /auth/accounts/{maTaiKhoan}/role` — Phân quyền vai trò (`QUAN_TRI`)
- `PUT /auth/accounts/{maTaiKhoan}/status` — Khóa/mở khóa tài khoản (nội bộ / `QUAN_TRI`)
- `GET /auth/accounts`, `GET /auth/me`, `GET /auth/admin-ping`

## Tài khoản dev mặc định (Development)
- Quản trị viên: `admin@evcharge.local` / `Admin@12345`
- Nhân viên: `staff@evcharge.local` / `Staff@12345`
