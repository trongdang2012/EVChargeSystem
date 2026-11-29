# Quy trình Git cho nhóm 4 người

## Mô hình
- **1 repo duy nhất (monorepo)** trên GitHub, mỗi dịch vụ một thư mục → mỗi người sửa thư mục riêng, hiếm khi xung đột.
- Nhánh:
  - `main`: luôn chạy được, dùng để nộp/báo cáo. **Bật branch protection**: cấm push thẳng, bắt buộc PR.
  - `develop`: nhánh tích hợp hằng ngày.
  - `feature/<dịch-vụ>-<việc>`: ví dụ `feature/station-search`, `feature/billing-calc`. Tạo từ `develop`.
  - `fix/<mô-tả>` cho sửa lỗi.
- Hợp nhất: feature → `develop` bằng Pull Request (≥ 1 người review); cuối mỗi mốc `develop` → `main`.

## Commit
Theo mẫu `loại(phạm-vi): mô tả ngắn`, ví dụ:
`feat(station): tìm trạm theo bán kính`, `fix(auth): trả 403 khi tài khoản bị khóa`, `docs: cập nhật README`, `chore: nâng package`.

## Hằng ngày
```bash
git switch develop && git pull
git switch -c feature/station-search
# ... code, commit nhỏ, thường xuyên ...
git fetch origin && git rebase origin/develop     # hoặc merge, nhưng cả nhóm thống nhất 1 kiểu
git push -u origin feature/station-search
# mở Pull Request trên GitHub -> chọn reviewer -> merge (squash) khi được duyệt
```

## Quy tắc vàng
1. Chỉ sửa thư mục dịch vụ của mình. Cần sửa `Shared` hoặc `Gateway` → nhắn nhóm / tạo PR riêng.
2. Không commit: mật khẩu, khóa bí mật, `*.db`, `bin/`, `obj/` (đã có `.gitignore`).
3. Trước khi mở PR: `dotnet build EVCharge.slnx` phải xanh.
4. Đổi hợp đồng giữa dịch vụ (API, sự kiện) → mở Issue/thông báo trước khi sửa.
5. Dùng **GitHub Issues + Projects (Kanban)**: mỗi việc 1 issue, gán người, cột *To do / Doing / Review / Done*.

## Thiết lập ban đầu (Trọng làm, một lần)
```bash
cd EVCharge
git init -b main
git add .
git commit -m "chore: khung giải pháp ban đầu"
git remote add origin https://github.com/<tài-khoản>/<tên-repo>.git
git push -u origin main
git switch -c develop && git push -u origin develop
```
Sau đó trên GitHub: Settings → Collaborators (mời 3 bạn) → Branches → thêm rule bảo vệ `main` (và `develop`) → sửa `.github/CODEOWNERS` bằng username thật.
