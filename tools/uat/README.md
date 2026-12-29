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
UAT_PASSWORD=… node tools/uat/prepare-uat.mjs --yes                # FIX-E2E-1.1: chạy TRƯỚC MỖI ĐỢT UAT (không cần admin) – ca 2 tuần, tồn đầu kỳ [DEMO], AMIS mẫu, dọn khách thử, kiểm NCC lệch ngành
```

| Tệp | Việc |
|---|---|
| `roles.mjs` | 19 vai trò: nhóm, tên giả, đơn vị, chức vụ có sẵn, ca, đơn vị làm trưởng, SĐT giả `08990000NN` |
| `setup-roles.mjs` | nhân viên (khóa = SĐT; mã NV do máy chủ cấp) → tài khoản (dùng lại nếu có, đúng 1 nhóm) → gắn Person → mật khẩu UAT (tắt "đổi mật khẩu lần đầu") → trưởng đơn vị (chỉ khi trống) → ca HC / SANG_6H hôm nay → hết tuần sau → khóa `uat.*` lạ → khách lẻ |
| `seed-pending.mjs` | L1 đơn sau giờ chốt → SAL-HEAD · L2 kế hoạch D+3 bị giữ → COO · L3 đề nghị mua → OPS-SCM-HEAD, PO < 50 tr → COO, PO ≥ 50 tr → CEO · L4 PO chờ nhân viên kho nhận + phiếu nhận chờ QA · L5 chuyến D+1 chờ OPS-LOG · đơn nghỉ → FIN-HR · yêu cầu tài khoản → FIN-IT · đơn khách lẻ chờ xác nhận |
| `check-roles.mjs` | đăng nhập 20 tài khoản qua API, kiểm nhóm / nhân viên / menu / việc chờ / không thấy yêu cầu của chính mình |
| `login-check.mjs` | UAT-RUN-1: đăng nhập THẬT qua giao diện (Chrome headless gõ vào form, đọc mã xác nhận) 19 nhân viên + khách lẻ → vào trang chủ, 0 lỗi JS (`--json` ghi kết quả) |
| `prepare-uat.mjs` | FIX-E2E-1.1 (D-163 h): chuẩn bị DB dev trước mỗi đợt UAT bằng tài khoản `uat.*` (không admin), chạy lại = 0 thay đổi: (1) ca hôm nay → hết tuần sau cho 19 nhân viên [UAT] (bỏ ngày nghỉ phép đã duyệt) – `uat.fin-hr`; (2) **tồn đầu kỳ [DEMO]** cho nguyên liệu kế hoạch hôm nay + ngày mai còn thiếu: lô tay `LO-…-TDK-NN` + điều chỉnh tồn lý do [DEMO] (`uat.ops-wh` lập, `uat.coo` duyệt), +10 % dự phòng, đã bù trong ngày → bỏ qua; (3) **danh mục AMIS mẫu [DEMO]** (vật tư, ĐVT, khách, NCC) dựng từ chính mã Delicare – chỉ loại chưa từng nhận danh mục, không đè danh mục thật – `uat.fin-acc`; (4) đếm chi nhánh (0 – 1 → giao diện ẩn ô chi nhánh); (5) khách đang hoạt động tên không dấu kiểu thử → Ngừng hoạt động, ghi chú [DEMO] – `uat.sal-head`; (6) liệt kê NCC tên ngoài ngành thực phẩm đang bán nguyên liệu (không sửa) |
| `kd-day.mjs` | KD-1.9: đóng vai **một ngày Kinh doanh – Mua hàng** theo 4 mốc giờ (trước 20:00 · sau 20:00 · 00:10 ngày D · Thứ 6 20:00) – tự chạy API :5299 + ToolGateway :5130 riêng mỗi mốc với cấu hình mốc thử (`OrderCutoffHourPreviousDay`, `Order:WeeklyLockTime`), tạm bật bot Zalo khách qua API quản trị rồi trả lại, khóa bot / agent sinh ngẫu nhiên. Cần `DC_PASS` (admin) + `UAT_PASSWORD`, đã build WebApi + ToolGateway. Kết quả `docs/uat-e2e/<ngày>/KD-1.9_day.json` |
| `nap-day.mjs` | NAP-1.9: một ngày 28/12 chỉ dùng dữ liệu vừa nạp bằng tệp mẫu [DEMO] (DB riêng). `--roles` = mỗi bước bằng tài khoản `uat.*` đúng vai |
| `nap-ui.mjs` | NAP-1.9: bấm thật màn Nhập dữ liệu gốc trên DB trống, đủ 4 đợt (Quản trị tải tệp, COO duyệt), ảnh 390 / 820 / 1366 |
| `kho-day.mjs` | KHO-2.6: đóng vai **một ngày Kho + Kho bảo quản** qua API đúng lệnh giao diện gọi – `uat.ops-wh` nhận 2 NCC → `uat.qa` kết luận → giao sơ chế → `uat.ops-kit` cân sau → Nhập Kho → in tem cả loạt → `uat.ops-wh` cấp cho mẻ → xuất ca → nhận dư (đã mở + nguyên bao trả về Kho) → Kho nhận lại → đề xuất hủy → `uat.coo` duyệt → xác nhận hủy → dưới tồn tối thiểu (chuông) → `uat.sal-sales` lập đề nghị mua. `--only=A,B…` chạy từng chặng; kết quả `docs/uat-e2e/<ngày>/KHO-2.6_day.json`. Cần chạy `start-uat.ps1 -PrepMode FULL -KitchenStore` trước |
| `week-full.mjs` + `week-full.seed.sql` | KHT-FINAL: **trọn một tuần, đúng vai, đối chiếu số tính tay** – lập thực đơn → COO → Tổng giám đốc duyệt → đăng ký suất → đổi menu → tăng định lượng → duyệt kế hoạch → mua → nấu → chia suất → giao → đối soát, kèm các trường hợp phải bị chặn. Chạy tệp seed trên **DB thử** (dữ liệu `UAT-WF-*` [DEMO]), rồi 4 chặng `--phase plan`, `buy`, `lock`, `day`; mỗi chặng khởi động lại API với `BusinessRules__TestClockNow` ghi ở đầu tệp. Không đặt công tắc nào. Bỏ `--yes` thì chỉ thử |
| `day-prep.mjs` | KHT-FINAL: dựng đơn mua (có hàng cần sơ chế) và khóa đơn để `kho-day.mjs` chạy **đủ mọi bước**, đúng vai, qua API. Chuỗi đã chạy trên DB tuần thử (`UAT_TODAY` = ngày thử, `KHO_SUPPLIERS` = 2 NCC thử, `PREP_INGREDIENT` phải là nguyên liệu đã khai dạng sơ chế; mỗi mốc chạy lại API với `BusinessRules__TestClockNow`): sau `week-full --phase plan, buy, lock` → hôm trước 08:00 `--step buy` (ngày mai thêm `--base`) → 05:00 `kho-day --yes` → 20:30 `--step lock` cho ngày mai → 04:30 hôm sau `kho-day --yes --only=A` rồi `--only=S` (cấp hàng dư cho mẻ). |
| `start-uat.ps1` | UAT-RUN-1: chạy API `:5125` + **AppDelicare.Job** (FIX-E2E-1.1 – job hẹn giờ: khóa đơn 20:00, nguyên liệu 21:00, KPI, hết hạn…; khởi động muộn → chạy bù job lỡ giờ trong ngày) + FE `:4200` thành tiến trình độc lập (chạy tiếp khi đóng cửa sổ); `-NoBuild`, `-Stop`, `-NoJob`, `-PrepMode`; log `%TEMP%\delicare-uat` (api / job / fe). Bot chỉ gửi qua container messaging – máy dev không chạy nên không tới người thật |

Kiểm sidebar từng vai trò (ảnh 1440 + 390): `DC_USERS=<danh sách> DC_PASS=… node tools/ui-check/sidebar-child.mjs --shots <thư mục>`.

Địa chỉ (router dùng `#`): nhân viên `http://localhost:4200/#/dang-nhap` → `/#/quan-tri`; khách lẻ `http://localhost:4200/#/tai-khoan/dang-nhap` (bằng SĐT). Thông tin cho chat test: `docs/claude/UAT_ENV.local.md` (không commit).
