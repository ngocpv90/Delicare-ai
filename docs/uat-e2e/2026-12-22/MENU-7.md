# Biên bản UAT – MENU-7: menu 12 nhóm theo mảng việc (D-212) · 22/12/2026

Môi trường: DB dev `AppDelicare` (LocalDB), API :5125 + FE ng serve :4200 chạy từ nhánh `feat/MENU-7-menu-12-nhom`. Tài khoản thử `uat.*` (19 vai ROLE-2), không dùng admin. Mockup đối chiếu: `docs/frontend-handoff/assets/menu-12-nhom/index.html` (bản anh duyệt 22/12 11:32).

## 1. Menu thật so với mockup – 19 vai (`tools/uat/menu-7.mjs`)

Cách kiểm: đăng nhập qua form thật → đọc menu trái (nhóm, mục, 👁 chỉ xem, nhãn "Tra cứu") → so với dữ liệu mockup đã áp quy tắc `split()` của mockup. Ảnh 1366 + 390 của từng vai nằm trong thư mục `MENU-7/` cạnh biên bản này.

| Vai | Số mục (thật / mockup) | Kết quả |
|---|---|---|
| CEO | 39 / 39 | Khớp |
| CEO-PMO | 38 / 38 | Khớp (Phê duyệt có 👁 – chỉ xem hộp duyệt) |
| COO | 39 / 39 | Khớp |
| FIN-HR-HEAD | 7 / 7 | Khớp |
| FIN-HR | 7 / 7 | Khớp |
| FIN-ACC-HEAD | 21 / 21 | Khớp |
| FIN-ACC | 20 / 20 | Khớp |
| SAL-HEAD | 31 / 31 | Khớp |
| SAL-SALES | 30 / 30 | Khớp |
| QA | 21 / 21 | Khớp |
| OPS-KIT-HEAD | 19 / 19 | Khớp |
| OPS-KIT | 18 / 18 | Khớp |
| OPS-SCM-HEAD | 19 / 19 | Khớp |
| OPS-WH | 14 / 14 | Khớp |
| OPS-LOG | 16 / 16 | Khớp |
| OPS-DRV | 2 / 2 | Khớp |
| SEC-HEAD | 1 / 1 | Khớp |
| SEC | 1 / 1 | Khớp |
| FIN-IT | 49 / 49 | Khớp về nhóm và mục. **Khác mockup có chủ đích:** mockup ghi IT "được làm" ở mọi mục, còn ma trận quyền (D-212 không đổi) cho IT chỉ xem nghiệp vụ → app hiện 👁 ở 38 mục và đưa nhóm chỉ xem xuống "Tra cứu" (theo quyền thật – DECISIONS D-212 m) |

**19 / 19 vai khớp.** Không có lỗi JS, không có lỗi máy chủ 5xx.

Lỗi tìm thấy trong lúc UAT và đã sửa:
- **"Danh mục" hiện với vai không có quyền** (QA, lái xe, bảo vệ): FE chèn tạm mục `sys-catalog` cho DB cũ. Đã sửa: chỉ chèn khi có quyền xem.
- **Khối "Công của tôi" bị bóp tiêu đề thành chữ dọc** (1366): nút "Xin nghỉ / đổi ca" chiếm chỗ ở đầu khối. Đã sửa: nút chuyển xuống thân khối.
- **👁 không hiện trên điện thoại**: luật ẩn 👁 khi thu gọn menu đã áp cả cho ngăn menu điện thoại. Đã sửa: luật chỉ áp từ 992px trở lên.
- **Thứ tự "Tra cứu" khác mockup**: Ban điều hành chỉ xem vẫn đứng trên. Đã sửa theo `split()` của mockup – chỉ Phê duyệt giữ trên cùng.

## 2. Điều hướng

| Kiểm | Kết quả |
|---|---|
| ⌂ đầu đường dẫn (mọi vai) → Trang chủ; màn Trang chủ hiện ⌂ + "Trang chủ" không link | Đạt 19 / 19 |
| Trang chủ không còn trên menu; logo về Trang chủ | Đạt |
| Phê duyệt là mục đầu, chỉ với vai có quyền duyệt / xem hộp duyệt | Đạt |
| Link cũ `#/crm-order`, `#/scm-po` → mở đúng màn, menu mở nhóm **Kế hoạch kinh doanh** | Đạt (9 + 10 vai có quyền) |
| Link cũ `#/acc-amis-code` → mở Chốt sổ tháng (tab Mã AMIS), menu mở nhóm **Kế toán** | Đạt (6 vai có quyền) |
| Link cũ `#/wf-task` → mở màn Giao việc (không còn mục trên menu nên không có mục được tô) | Đạt 19 / 19 |

## 3. Quyền thay đổi (API thật, tài khoản uat.*)

| Kiểm | Kết quả |
|---|---|
| NV kinh doanh / TP kinh doanh: `Dish/Insert`, `Dish/Update` qua kiểm quyền | Đạt (không 403) |
| NV kinh doanh: `Recipe/Insert`, `Recipe/Submit` | Bị chặn 403 – đúng (công thức giữ Bếp trưởng) |
| Bếp trưởng: `Recipe/Insert` | Qua kiểm quyền – đúng |
| CEO / CEO-PMO / COO không thấy "Chuyến của tôi"; CEO / COO không thấy "Kênh tin nhắn" | Đạt (menu khớp mockup) |
| NV kho, NV kinh doanh, bảo vệ: nộp đơn nghỉ **của mình** (`LeaveRequest/Create`) | Đạt 3 / 3; tự hủy được đơn của mình |
| Cùng 3 vai: nộp đơn cho người khác | Bị chặn: "Không có quyền lập đơn nghỉ cho nhân viên khác (cần quyền Thêm trên màn "Đơn xin nghỉ")" |
| Nút "Xin nghỉ / đổi ca" ở Trang chủ › Công của tôi: mở form, không có ô chọn nhân viên khác | Đạt 19 / 19 |

Đơn thử ghi lý do `[UAT] MENU-7 …` và đã hủy hết.

## 4. Kiểm khác

- `check-roles` 22 / 22 đạt (UAT_ROLES sinh lại theo menu thật sau MENU-7).
- full-flow (`tools/seed-demo`) 255 / 255 đạt.
- DB dev: `Z_Menu_sync` sửa 87 mục, chạy lần 2 = 0; `D79_permission_matrix` sửa 7 ô quyền, chạy lần 2 = 0; `CHECK_menu_permission` = 0.
- responsive-audit: xem mục 5.

## 5. responsive-audit (7 cỡ × mọi vai, các màn đã sửa)

Lệnh: `responsive-audit.mjs --screen home,acc-period,sys-catalog,wf-inbox,hr-leave,menu-dish,crm-order-week,knowledge --all-users --sizes 390,768,820,900,1024,1180,1366`.

**749 lượt đo:** 0 lỗi JS, 0 tràn ngang, 0 chữ bị cắt, 0 chữ tiếng Anh / mã, 0 chữ kỹ thuật.

Còn **2 lượt "lớp nổi che nút"**:
- Phê duyệt, cỡ 1024: nút trợ lý nổi (góc phải dưới) che nút Duyệt ở dòng cuối đang hiện.
- Đăng ký suất tuần (chi tiết), cỡ 1180: nút trợ lý nổi che nút Gửi khách.

Hai lỗi này có từ trước và phụ thuộc dữ liệu: chỉ xảy ra khi dòng cuối rơi đúng góc. MENU-7 không sửa hai màn này. Đã ghi vào "Chưa làm / còn rủi ro" trong PROGRESS để làm task riêng.

## 6. Test tự động

- `dotnet test`: các nhóm Menu / D79 / CatalogSummary / Role2Matrix / MenuGap **115 / 115**.
- Cả bộ 1205: chỉ còn lỗi HttpClient timeout do máy quá tải (stack UAT chạy cùng). Chạy lại riêng các lớp đó: xanh.
- `Menu7Tests` mới kiểm:
  - 12 nhóm và thứ tự trong `Z_Menu_sync`;
  - 4 điểm quyền;
  - Mã AMIS chỉ còn là tab;
  - đơn nghỉ: lập cho chính mình được, lập hộ người khác bị chặn.
