# Biên bản UAT – CUST-1 Khách hàng: form mới + Nhập từ Excel (D-205) · 18/12/2026

- Nhánh `feature/customer-contacts-import` (worktree `wt-cust1`) – chưa push / merge.
- Môi trường: API `http://localhost:5201` (Development) + FE `http://localhost:4211`, DB dev `AppDelicare` (LocalDB, dùng chung). Trình duyệt: Chrome headless (CDP).
- Tài khoản: `uat.sal-sales` (Nhân viên kinh doanh – Thêm / Sửa khách), `uat.sal-head` (TP kinh doanh – Thêm / Sửa), `uat.fin-acc` (Nhân viên kế toán – **chỉ xem** màn Khách hàng).
- Ảnh: `docs/uat-e2e/2026-12-18/CUST-1/` · responsive-audit: `CUST-1/responsive-audit.md`.

## A. Form Tạo / Sửa khách hàng

| # | Bước | Vai trò | Kết quả | Bằng chứng |
|---|---|---|---|---|
| A1 | Mở Khách hàng → Thêm khách hàng, form trống | sal-sales | Đạt – nút Doanh nghiệp / Cá nhân, Thông tin chính 4 ô *, bảng Người liên hệ, bảng Điểm giao, Thông tin bổ sung gập | `02-form-trong-sal-sales-1366/390.png` |
| A2 | Nhập MST 5 số, SĐT "123", liên hệ thiếu vai trò → Lưu | sal-sales | Đạt – lỗi đỏ đúng ô / đúng dòng, không lưu | `03-loi-kiem-tai-o-sal-sales-1366.png` |
| A3 | Tạo DN 2 liên hệ (1 người 2 vai trò) + 2 điểm giao, người nhận mới → "+ Thêm vào người liên hệ" | sal-sales | Đạt – KHB-00363 "3 người liên hệ · 2 điểm giao" | `04-tao-DN-da-nhap`, `05-…them-nguoi-nhan-vao-lien-he`, `06-tao-DN-da-luu` (1366) |
| A4 | Tạo khách Cá nhân (CCCD 12 số) | sal-sales | Đạt – KHC-00006, không có bảng liên hệ | `07-tao-ca-nhan-1366/390` |
| A5 | Hồ sơ 360°: chip vai trò cạnh liên hệ, Đại diện PL từ liên hệ LEGAL_REP | sal-head | Đạt | `08-ho-so-360-chip-vai-tro-sal-head-1366/390` |
| A6 | Sửa khách đã chuyển dữ liệu (KHB-00097) | sal-head | Đạt – bảng liên hệ có vai trò từ script chuyển; điểm giao cũ thiếu địa chỉ → báo lỗi đúng luật mới (xem rủi ro) | `09-sua-khach-da-chuyen-du-lieu-sal-head-1366/390` |
| A7 | Vai chỉ xem | fin-acc | Đạt – không có nút Thêm / Sửa | `11-danh-sach-chi-xem-fin-acc-1366/390`, `12-ho-so-chi-xem`, `13-form-chi-doc` |

## B. Nhập khách hàng từ Excel

File thử: mẫu tải từ `Customer/ImportTemplate`, điền 4 khách (2 DN, 1 cá nhân, 1 DN sai MST + SĐT) + 1 liên hệ có mã tham chiếu không tồn tại (K9).

| # | Bước | Vai trò | Kết quả | Bằng chứng |
|---|---|---|---|---|
| B1 | Danh sách có nút **Nhập từ Excel** (đầu trang, trước Xuất CSV) | sal-sales, sal-head | Đạt (390: nút nằm trong ⋯ theo D-172) | `20-…-1366`, `26-…-1366/390` |
| B2 | Bước 1 – Tải file mẫu | sal-sales | Đạt – 3 bước đánh số, mô tả cách điền | `21-buoc1-sal-sales-1366/390` |
| B3 | Bước 2 – chọn file → kiểm tra | sal-sales | Đạt – thẻ Hợp lệ 3 · Có lỗi 1 · Đã có 0; bảng lỗi 3 dòng (MST, Điện thoại dòng 5; "Mã tham chiếu K9 không có ở sheet Khach_hang"); 3 khách hợp lệ nhãn *Khách mới* | `22-xem-truoc-sal-sales-1366` |
| B4 | Lọc lỗi theo sheet Nguoi_lien_he | sal-sales | Đạt – còn 1 dòng | `23-loc-loi-sheet-sal-sales-1366` |
| B5 | Nút Xác nhận khóa khi còn lỗi; đánh dấu "Chỉ nhập các khách hàng hợp lệ" → mở | sal-sales | Đạt (khóa trước = true, sau = false) | kịch bản `imp.mjs` |
| B6 | Xác nhận nhập | sal-sales | Đạt – Tạo mới 3 · Cập nhật 0 · Bỏ qua 1 · Không ghi được 0, trạng thái Hoàn tất | `24-ket-qua-sal-sales-1366` |
| B7 | Xem khách vừa nhập → danh sách lọc `?import=<id>` | sal-sales | Đạt – đúng 3 khách (KHB-00365, KHB-00366, KHC-…), dòng "Xem tất cả khách hàng" | `25-khach-vua-nhap-sal-sales-1366/390` |
| B8 | Kiểm cùng file ở 390 | sal-head | Đạt | `27-xem-truoc-sal-head-390` |
| B9 | Tab Lịch sử nhập (người nhập, file, kết quả, Xem khách) | sal-head | Đạt – thấy lần nhập của uat.sal-sales | `28-lich-su-sal-head-1366/390` |
| B10 | Vai chỉ xem | fin-acc | Đạt – không có nút Nhập từ Excel (máy chủ: ImportTemplate / Validate / Commit / History cần quyền Thêm) | `29-chi-xem-fin-acc-1366/390` |
| B11 | Xác nhận lần 2 cùng importId; mẫu sai phiên bản / thiếu cột; Bỏ qua / Cập nhật khách đã có; truy vết AuditChange | (test) | Đạt – `CustomerExcelImportTests` 3/3 | test |

## C. Kiểm tra chung
- `responsive-audit.mjs --screen crm-customer` 7 cỡ (390 / 768 / 820 / 900 / 1024 / 1180 / 1366) × 3 vai trò: **56 lượt · 0 lỗi** (gồm luật chữ kỹ thuật, thẻ chỉ số). Hộp thoại nhập không nằm trong biến thể của công cụ – kiểm bằng ảnh (không lỗi JS trong suốt kịch bản).
- full-flow `seed-demo --day 2027-01-08`: 255/255 đạt (sau Phần A).
- Dữ liệu tạo trên DB dev đều gắn `[UAT]` trong tên.

## D. Còn rủi ro
- Hàng đợi nền (> 200 khách) chưa chạy thử với file lớn thật – chỉ kiểm đường đồng bộ; tiến độ mất khi API khởi động lại (đúng Q3 anh duyệt).
- Bảng lỗi hiện tên sheet đúng như trong file (Khach_hang, Nguoi_lien_he, Diem_giao_hang) – là tên tab người dùng thấy trong Excel, không phải mã kỹ thuật.
- Chưa so ảnh cạnh mockup (mockup cần `support.js` không có trong thư mục); chưa kiểm SQL Server 2022 thật.

## E. Đề xuất sửa `docs/claude/BUSINESS_FLOW_MAP.md` (repo của anh – em không sửa)
- Mục 1.37 (Khách hàng): bỏ dấu ⏳ CUST-1; ghi "Form Tạo / Sửa một trang: người liên hệ nhiều vai trò (CustomerContact.Roles: LEGAL_REP / OWNER / CONTACT, SortOrder) + điểm giao (IsDefault, SortOrder) lưu trong 1 giao dịch; người đại diện PL / liên hệ chính đọc từ CustomerContact (không còn cột ContactPerson* / LegalRepresentativeName của Customer)".
- Thêm nhánh **Nhập khách hàng từ Excel** (crm-customer): mẫu 3 sheet → kiểm tra (chưa ghi) → xác nhận Bỏ qua / Cập nhật → mỗi khách 1 giao dịch qua `CustomerService.Save` (cùng luật form) → AuditChange `Imported` / `ImportUpdated` (importId) + 1 dòng `CustomerImport / ImportSummary` = Lịch sử nhập (tạm, GAP-CUST-IMPORT).
- **Ảnh hưởng chéo:** Hợp đồng / Đơn / Điểm giao gợi ý điểm mặc định (IsDefault); bot khách (liên hệ có UserId không bị xóa – chuyển Ngừng hoạt động); AMIS / bảng kê đọc tên pháp lý + MST (không đổi).
