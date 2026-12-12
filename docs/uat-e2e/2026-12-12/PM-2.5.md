# Biên bản kiểm PM-2.5 – Sửa lỗi giao diện màn Mua hàng (D-189) · 12/12/2026

Nhánh `feat/PM-2.5-sua-giao-dien-mua-hang`. Chỉ sửa giao diện: không đổi máy chủ, dữ liệu, quyền hay luồng Mua hàng. DB dev, UAT chế độ mặc định.

## 1. Đã sửa
| # | Lỗi / yêu cầu | Sửa |
|---|---|---|
| 1 | `purchase-slip.js` slipsTab đặt `<tr class="row">` trùng `.row` của `assets/css/style.css` (flex-wrap, lề âm, con rộng 100 %) → mỗi ô thành một dòng, chữ lệch mép trái. Hỏng cả Phê duyệt › Phiếu mua (dùng chung slipsTab). | Lớp riêng `pm-row` (+ `clickable`) ở JS; bỏ CSS `.pm-tbl tr.row`. |
| 2 | Bảng danh sách Mua hàng là bảng riêng `.pm-tbl` (lề cột đầu 10 px, chân bảng riêng "‹ 1 / 4 ›"). | Phiếu mua, Phê duyệt › Phiếu mua, Gửi NCC (cần gửi + đã gửi), bảng dòng ở chi tiết phiếu và trang Lập phiếu mua → `table.dt pm-dt` trong `.dl-card` (cột đầu / cuối 16 px, dạng thẻ ở điện thoại như mọi danh sách). Chân bảng D-177: "1–20 / n phiếu · [20▾] dòng/trang" trái + nút trang phải, ≤ 10 dòng chỉ dòng đếm; đổi số dòng / trang gửi `PageSize` lên máy chủ. Tab Gửi NCC bỏ khung lồng khung (mỗi ngày giao là một khối trong khung chính) để cột đầu thẳng ô tìm. |
| 3 | Bảng lưới Kế hoạch mua tuần. | Giữ bảng riêng `.pm-grid`: cột đầu / cuối 16 px, cột Nguyên liệu (cả tiêu đề) cố định khi cuộn ngang, tên nhóm NCC cố định ở mép trái. |
| 4 | `purchase-plan.js` `.pp2-tbl` (màn Kế hoạch mua cũ – bản thật đã chuyển hướng về Mua hàng › Kế hoạch mua tuần, giữ mã cho link cũ). | Cột đầu / cuối 16 px; lưới ngày (`pp2-grid`) cố định cột Nguyên liệu khi cuộn ngang. |
| 5 | Khung ghi chú Gửi NCC / chi tiết phiếu: thiếu lớp màu → viền đen; chữ đậm `<b>` bị `.notice b{display:block}` ngắt thành dòng riêng (lỗi có từ trước, thấy khi chụp ảnh trước). | Thêm lớp `info` / `warn`; chữ nhấn mạnh dùng `<strong>`. |
| 6 | Rà mọi `modules/*.js` + `core/*.js` tìm lớp trùng giao diện nền (`row`, `col*`, `container`, `card-body`, `nav`, `form-control`…). | Chỉ còn `sales.js` thẻ kanban `<div class="row">` (chế độ demo của Đơn hàng, CSS phải gỡ lưới Bootstrap) → `kc-row`, bỏ 2 dòng CSS gỡ lưới. `class="table dc-table"` là dùng chủ ý kiểu bảng nền (có CSS riêng) – giữ. |
| 7 | Bước kiểm mới trong `tools/ui-check/responsive-audit.mjs`. | Luật **«Lớp trùng giao diện nền (D-189)»**: `tr` / `td` / `th` / `thead` / `tbody` hoặc phần tử trong `#content` có lớp `row` / `col` / `col-*` / `container(-fluid)` → báo lỗi. Chạy thử trên bản cũ: bắt đúng `tr.row «PM-261212-0022…»` ở tab Phiếu mua (2 lượt lỗi, 1366). |

## 2. Đo trên trình duyệt (Chrome headless, `uat.ops-scm` + `uat.ops-scm-head`)
"Dòng hiển thị / dòng bảng" = số hàng hiển thị của các ô trong một dòng (1 = đúng). "Chữ cột đầu" / "Ô tìm" = khoảng cách tới mép khung (16 px + 1 px viền).

| Màn | Trước (1366) | Sau (1366) |
|---|---|---|
| Mua hàng › Phiếu mua | **7 dòng / phiếu**, chữ cột đầu 11 px, ô tìm 17 px | 1 dòng / phiếu, chữ 17 px = ô tìm 17 px, chân "1–20 / 65 phiếu · [20▾] dòng/trang ‹ 1 2 … 4 ›" |
| Phê duyệt › Phiếu mua (`wf-inbox?type=scm-pm`) | **7 dòng / phiếu**, 11 px | 1 dòng / phiếu, 17 px = ô tìm, chân "1–3 / 3 phiếu" |
| Kế hoạch mua tuần (lưới) | 11 px | 17 px = ô tìm, cột Nguyên liệu cố định khi cuộn |
| Gửi NCC | 11 px, ô tìm 0 px (khung lồng khung) | 17 px = ô tìm 17 px |
| Chi tiết phiếu (Mua hàng xem · Trưởng mua hàng & kho) | 11 px | 17 px |

390: danh sách hiện dạng thẻ (`dt-card` – khuôn chung điện thoại), mỗi phiếu một thẻ, không tràn ngang (trang rộng 390). Lưới kế hoạch ở 390: cột đầu 16 px theo AC, thanh lọc dùng chung ở điện thoại có lề 12 px (khuôn chung – không đổi).

Ảnh trong `pm-2.5/` (trước `truoc-*`, sau `sau-*`, 1366 + 390): `*-ops-scm-plan-*`, `*-ops-scm-slips-*`, `*-ops-scm-send-*`, `*-ops-scm-detail-*`, `*-ops-scm-head-approve-*`, `*-ops-scm-head-approve-detail-*`. Bảng đo: `pm-2.5/pm25-truoc.md`, `pm-2.5/pm25-sau.md`.

Ghi nhận ngoài phạm vi (không phải lỗi giao diện): chi tiết phiếu PM-261212-0022 (350 triệu, do admin lập) báo "Bạn không có quyền duyệt loại yêu cầu này" với `uat.ops-scm-head` – thông báo của máy chủ theo ngưỡng duyệt; PM-2.5 không đổi quyền.

## 3. responsive-audit 7 cỡ (1366 · 1180 · 1024 · 900 · 820 · 768 · 390)
| Vai | Màn / biến thể | Lượt | Lỗi |
|---|---|---|---|
| `uat.ops-scm` | Mua hàng (3 tab + chi tiết) | 28 | 0 |
| `uat.ops-scm-head` | Mua hàng (3 tab + chi tiết) | 28 | 0 |
| `uat.ops-scm-head` | Phê duyệt › Phiếu mua (`wf-inbox?type=scm-pm`) | 14 | 0 |

Tổng **70 lượt · 0 lỗi**, gồm luật mới «Lớp trùng giao diện nền (D-189)», tràn ngang, chữ tiếng Anh / kỹ thuật, thẻ chỉ số.

## 4. Xanh toàn bộ
- FE `npm run build` đạt. Không đổi .NET / DB → không chạy lại `dotnet test` / full-flow (lần gần nhất trên `main`: 1090/1090 + 70/70, full-flow 226/226).
- Không lỗi JS / 500 khi mở các màn trên (kịch bản đo theo dõi `Runtime.exceptionThrown` + phản hồi ≥ 500).
