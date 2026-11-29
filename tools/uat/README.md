# tools/uat – bộ tài khoản UAT theo vai trò (UAT-ROLE-1, D-146) + chạy ứng dụng cho UAT (UAT-RUN-1)

Mọi script đi **qua API** (không chèn SQL), **chỉ thử** nếu không có `--yes`, **chạy lại = 0 thay đổi**, **tự chặn môi trường Production** (đọc `/health`).
Mật khẩu lấy từ biến môi trường lúc chạy; nếu trống thì đọc **`tools/uat/uat.local.env`** (`UAT_PASSWORD=…` – mẫu `*.local.env` đã trong .gitignore, **không commit**, không chép đi nơi khác – UAT-PREP-1, D-147 b). Không in mật khẩu ra màn hình.

**Mã xác nhận đăng nhập (UAT-PREP-1, D-147 a):** máy chủ chỉ cho bỏ mã khi đồng thời môi trường Development + gọi từ localhost + `Auth:CaptchaEnabled = false` trong `AppDelicare.WebApi/appsettings.Development.local.json` (không commit). Trang đăng nhập hỏi `Authentication/GetLoginOptions` và ẩn ô Mã xác nhận khi `captchaRequired = false`; `login-check.mjs` tự gõ mã nếu ô còn hiện.

| Biến | Ý nghĩa |
|---|---|
| `UAT_API` | gốc server, mặc định `http://localhost:5125` |
| `DC_USER` / `DC_PASS` | tài khoản quản trị (mặc định `admin`) |
| `UAT_PASSWORD` | mật khẩu chung các tài khoản `uat.*` và khách lẻ (≥ 8 ký tự) |

```bash
DC_PASS=… UAT_PASSWORD=… node tools/uat/setup-roles.mjs --yes     # 19 nhân viên [UAT] + tài khoản uat.<mã nhóm> + trưởng đơn vị + ca 2 tuần + khách lẻ
DC_PASS=… UAT_PASSWORD=… node tools/uat/seed-pending.mjs --yes    # chứng từ [UAT] đang chờ đúng vai trò (5 luồng + nghỉ + tài khoản + khách lẻ)
DC_PASS=… UAT_PASSWORD=… node tools/uat/check-roles.mjs --doc     # kiểm 20 tài khoản + ghi docs/claude/UAT_ROLES.md
```

| Tệp | Việc |
|---|---|
| `roles.mjs` | 19 vai trò: nhóm, tên giả, đơn vị, chức vụ có sẵn, ca, đơn vị làm trưởng, SĐT giả `08990000NN` |
| `setup-roles.mjs` | nhân viên (khóa = SĐT; mã NV do máy chủ cấp) → tài khoản (dùng lại nếu có, đúng 1 nhóm) → gắn Person → mật khẩu UAT (tắt "đổi mật khẩu lần đầu") → trưởng đơn vị (chỉ khi trống) → ca HC / SANG_6H hôm nay → hết tuần sau → khóa `uat.*` lạ → khách lẻ |
| `seed-pending.mjs` | L1 đơn sau giờ chốt → SAL-HEAD · L2 kế hoạch D+3 bị giữ → COO · L3 đề nghị mua → OPS-SCM-HEAD, PO < 50 tr → COO, PO ≥ 50 tr → CEO · L4 PO chờ thủ kho nhận + phiếu nhận chờ QA · L5 chuyến D+1 chờ OPS-LOG · đơn nghỉ → FIN-HR · yêu cầu tài khoản → FIN-IT · đơn khách lẻ chờ xác nhận |
| `check-roles.mjs` | đăng nhập 20 tài khoản qua API, kiểm nhóm / nhân viên / menu / việc chờ / không thấy yêu cầu của chính mình |
| `login-check.mjs` | UAT-RUN-1: đăng nhập THẬT qua giao diện (Chrome headless gõ vào form, đọc mã xác nhận) 19 nhân viên + khách lẻ → vào trang chủ, 0 lỗi JS (`--json` ghi kết quả) |
| `start-uat.ps1` | UAT-RUN-1: chạy API `:5125` + FE `:4200` thành tiến trình độc lập (chạy tiếp khi đóng cửa sổ); `-NoBuild`, `-Stop`; log `%TEMP%\delicare-uat` |

Kiểm sidebar từng vai trò (ảnh 1440 + 390): `DC_USERS=<danh sách> DC_PASS=… node tools/ui-check/sidebar-child.mjs --shots <thư mục>`.

Địa chỉ (router dùng `#`): nhân viên `http://localhost:4200/#/dang-nhap` → `/#/quan-tri`; khách lẻ `http://localhost:4200/#/tai-khoan/dang-nhap` (bằng SĐT). Thông tin cho chat test: `docs/claude/UAT_ENV.local.md` (không commit).
