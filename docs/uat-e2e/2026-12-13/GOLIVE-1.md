# Biên bản GOLIVE-1 – Quyền, chữ, dữ liệu, tạm tắt Bán lẻ (D-194 gói 8)

- Ngày: 13/12/2026 · nhánh `feat/GOLIVE-1-golive` · DB dev `AppDelicare` (LocalDB)
- Người kiểm: Claude (Playwright có giao diện qua máy chủ thử 9555, tài khoản `uat.*`)
- Ảnh: `docs/uat-e2e/2026-12-13/GOLIVE-1/` (1366 + 390)

## 1. Kết quả tổng

| Hạng mục | Kết quả |
|---|---|
| `dotnet test` | **1181 / 1181 đạt** |
| full-flow (`tools/seed-demo`) | **243 / 243 đạt** |
| `ng build` | đạt |
| `CHECK_menu_permission.sql` | **0 dòng lệch** (sau khi tắt menu Bán lẻ ở nguồn CodeGen) |
| D79 ma trận quyền `DryRun=0` | lần 1 = 0, lần 2 = 0 |
| responsive-audit 7 cỡ – 10 màn × 8 vai | **140 lượt đo, 0 lượt lỗi** – [GOLIVE-1/RESP.md](GOLIVE-1/RESP.md) |

## 2. Script DB đã chạy thật trên DB dev

| Script | Khai báo | Lần 1 | Lần 2 |
|---|---|---|---|
| `GOLIVE1_retail_off.sql` – tắt 4 mục menu Bán lẻ, giữ quyền | once.order | 4 mục | 0 |
| `GOLIVE1_seed_notes.sql` – bỏ chữ "Seed T07 – ORG_STRUCTURE.md" ở Ghi chú | once.order | 1 công ty + 33 đơn vị | 0 |
| `GOLIVE1_issue_numbers.sql` – số trong mô tả sự cố NCC theo kiểu Việt Nam | once.order | 5 dòng | 0 |
| `GOLIVE1_demo_inactive.sql` – danh mục `[DEMO]` → Ngừng hoạt động (15 bảng) | scripts.merged (chạy tay) | 1.516 dòng | 0 |
| `CHECK_menu_dish_recipe.sql` – món trong thực đơn 7 ngày tới chưa có công thức duyệt (chỉ đọc) | scripts.merged | 1 món (MON-0568, 2 thực đơn) | – |

3 script once đã ghi nhận `DelicareOnce:` (ADOPT) để lần triển khai sau không chạy lại.

## 3. Đối chiếu mã vấn đề

| Mã | Kết quả | Bằng chứng |
|---|---|---|
| Tắt Bán lẻ (anh duyệt 13:10) | **Đóng** – cấu hình `BusinessRules:Retail:Enabled = false`; cổng `/` hiện "Tạm ngừng nhận đơn" + nút gọi điện; đặt đơn / đăng ký / nhận đơn trả lỗi; job hết hạn + chuông dừng; 4 mục menu ẩn (giữ quyền) | `portal-1366.png`, `portal-390.png`; test `Retail_disabled_portal_reports_paused_…`; `GET api/RetailPortal/GetStatus` → `enabled:false` |
| G7-1, G-TB-1 (mở app chậm, 403 / 400 nền) | **Đóng** – bỏ lượt dò quyền ~70 request `GetById?id=0` mỗi lần nạp (giữ `APP.probeAll()` để chẩn đoán tay) | đo trước: 83 request / lần nạp; sau: không còn `GetById` dò |
| G-QY-1 (acc-hr Công ty & đơn vị "không có quyền xem") | **Đóng** – ẩn tab / dòng Địa điểm chấm công khi không có quyền | uat.acc-hr `adm-orgunit`: 0 lượt 4xx, không còn chữ |
| G-QY-2 (sal-con Món ăn 403) | **Đóng** – không có quyền Công thức → không đọc Nhóm NL / Công thức / Dòng công thức; đổi khóa nhớ bảng theo màn | uat.sal-con `menu-dish`: trước 2 lượt 403, sau 0 |
| G-QY-3 (người chỉ gửi yêu cầu) | **Đóng** – mục menu đổi tên "Yêu cầu đã gửi" | `core/app.js` |
| PMO-3.12-1 (CEO-PMO thấy nút ghi Hợp đồng) | **Đóng** – ẩn Gửi duyệt / Thanh lý khi không có quyền Sửa (máy chủ đã chặn) | uat.ceo-pmo `crm-contract`: 0 nút "Thanh lý" / "Gửi duyệt" |
| IT-3.19-2 (sổ chỉ ghi thêm có "Tạo mới") | **Đóng** – Nhật ký thay đổi / Nhật ký tích hợp chỉ xem | uat.fin-it `adm-audit`, `int-log`: 0 "Tạo mới" |
| IT-3.19-1 / G8-1 (chip trạng thái tiếng Anh, trùng nhãn) | **Đóng** – thêm từ điển `SENT AUTO KD REFUSED CONFIRMED CLOSED AGREE EDIT` (FE + `StatusLabels.cs`); chip cùng nhãn gộp (Success + Succeeded → 1 chip "Thành công") | uat.fin-it `int-log`: 12 chip tiếng Việt, 1 chip "Thành công" |
| G8-2 (nút ? không theo HDSD) | **Đóng** – nút trợ giúp mở HDSD của màn | `core/app.js` |
| Chữ / số (Seed T07, "Mã Delicare", số 1.5 trong sự cố NCC, luật số Việt Nam ở audit) | **Đóng** | script mục 2; `acc.js`; `responsive-audit.mjs` (0,065 là thập phân VN) |
| G-UX-2 (ô chọn dài không có tìm) | **Đóng** – ô chọn > 16 mục trong form tự có ô tìm không dấu (dùng chung) | `core/ui.js` `UI.enhanceSelects` |
| POS-E20-1 (gắn phản ánh nhầm đơn tương lai) | **Đóng** – ô Đơn chỉ liệt kê đơn ngày ăn ≤ hôm nay, mới nhất trước, nhãn "(hôm nay)" / "(hôm qua)" | uat.ops-pos: "DH-261207-0009 · 12/12/2026 (hôm qua)"…; `opspos-complaint-1366.png` |
| SALES-E05-1 (nhãn tuần đã chốt còn sửa được) | **Đóng** – "Đã chốt tuần · sửa tới HH:mm" | `sales.js` |
| SCM-E10-1 (gửi NCC nhiều bước) | **Đóng** – "Sao chép & ghi đã gửi (Zalo)" theo phiếu và cả ngày | `purchase-slip.js` |
| HR-3.18-1 (duyệt nghỉ bỏ ca) | **Đóng** – cảnh báo ca bị bỏ, không tự mở Phân ca | `hr-request.js` |
| G-DL-1, WH-E15-2 (dữ liệu [DEMO] lẫn ô chọn) | **Đóng** – danh mục [DEMO] ngừng; mọi ô chọn khóa ngoại + ô chọn tự dựng (Khách, Nhân viên) bỏ mục Ngừng hoạt động (giữ mục đang chọn) | uat.ops-pos ô Khách 14 mục, không còn khách ngừng |
| PLAN-3.6-1 (món chưa có công thức) | **Đóng phần công cụ** – `CHECK_menu_dish_recipe.sql` liệt kê món trong thực đơn 7 ngày tới chưa có công thức Đã duyệt / Đã khóa; DB dev: 1 món | mục 2 |
| LOG-E19-2 | Đã đóng ở GH-1 | `GH-1.md` |
| WH-3.1-1 | Đã đóng ở QA-1.5 | `QA-1.md` |

## 4. Chưa làm / còn rủi ro
- Luật máy chủ "không gắn phản ánh vào đơn chưa tới ngày ăn" **không làm**: chặn cả luồng hợp lệ (khách Zalo phản ánh đơn ngày mai, 4 test luồng). Chỉ lọc ở ô chọn – ghi PROPOSED trong DECISIONS.
- Danh sách Món ăn vẫn hiện món [DEMO] Ngừng dùng ở đầu (sắp theo tên) – DB go-live không có [DEMO] (dọn bằng `DEMO_purge_customers.sql` / script trên).
- Bật lại Bán lẻ cần sửa nguồn CodeGen (`Seeds.Ui6HiddenLinks`) + cấu hình – không bật được chỉ bằng màn Quản trị (Z_Menu_sync giữ trạng thái ẩn).
- Chưa kiểm SQL Server 2022 thật (Docker) – không đổi cú pháp SQL ngoài script cập nhật dữ liệu dùng hàm có từ 2017.
- UAT-FULL-2 (E01 → E24) chạy sau khi gộp.
