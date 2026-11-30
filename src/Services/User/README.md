# EVCharge.User

Dịch vụ Người dùng và Phương tiện — cổng `5102`, tiền tố `/users` & `/vehicles`, CSDL SQLite `evcharge_user.db`.

## API đã triển khai (mục 4.1.2)
- `GET /users/{maTaiKhoan}/profile` — Xem hồ sơ cá nhân (`Chủ tài khoản`, `QUAN_TRI`)
- `PUT /users/{maTaiKhoan}/profile` — Cập nhật hồ sơ (không cho tự đổi email đăng nhập)
- `POST /users/{maTaiKhoan}/vehicles` — Thêm phương tiện (`409` nếu trùng biển số; `maLoaiDauSac` tham chiếu `EVCharge.Device`)
- `PUT /vehicles/{maPhuongTien}` — Cập nhật phương tiện của chính chủ
- `DELETE /vehicles/{maPhuongTien}` — Xóa phương tiện của chính chủ
- `GET /users/{maTaiKhoan}/vehicles` — Danh sách phương tiện của người dùng
- `GET /users` — Danh sách & lọc người dùng (`QUAN_TRI`), ghép `vaiTro`/`trangThai` từ `EVCharge.Auth`
- `PATCH /users/{maTaiKhoan}/status` — Khóa/mở khóa người dùng (`QUAN_TRI`, gọi sang `EVCharge.Auth`)
