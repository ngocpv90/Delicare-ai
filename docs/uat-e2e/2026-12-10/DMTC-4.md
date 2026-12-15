# DMTC-4 – Đóng vai các màn danh sách theo khuôn (10/12/2026)

UAT (API :5125, FE :4200, DB dev), Chrome headless 1024 px, tài khoản `uat.*` (không phải admin).

## 4.1 Hợp đồng – `crm-contract` · 7 / 7 bước đạt (mỗi vai trò)

| # | Vai trò | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|---|
| 1 | uat.sal-sales, uat.sal-head | Mở Hợp đồng | Không thẻ, 4 tab, chân bảng "1–20 / n hợp đồng" | Tất cả 38 · Chờ duyệt 0 · Nháp 1 · Sắp hết hạn 0 – khớp SQL (38 / 0 / 1 / 0) | Đạt |
| 2 | cả 2 | Bảng vừa 1024 px | Không tràn ngang | 987 / 987 px | Đạt |
| 3 | cả 2 | Tab Nháp | 1 hợp đồng, nút Gửi duyệt trên dòng | HD-261122-001 · ⋯ có Gửi duyệt, Sửa (+ Xóa với Trưởng KD) | Đạt |
| 4 | cả 2 | Lọc Khách hàng = Vin Cổ Loa | 1 hợp đồng | 1 / 38 | Đạt |
| 5 | cả 2 | Bấm dòng | Trang chi tiết có ‹ 1 / 1 › | crm-contract-detail · "1 / 1" | Đạt |
| 6 | cả 2 | Bấm Danh sách | Về giữ lọc | 1 / 38, thẻ lọc "Khách hàng: Vin Cổ Loa" | Đạt |
| 7 | uat.sal-head | Nút đầu trang | Tối đa 3 + ⋯ (D-172) | Quét hợp đồng hết hạn / Xuất CSV / Tạo hợp đồng / ⋯ | Đạt |

responsive-audit `crm-contract` × mọi vai trò × 390 / 820 / 1180 (gồm chi tiết dòng đầu): **57 lượt, 0 lỗi**.

## 4.2 Sản phẩm bán lẻ – `sal-retail-product` · 8 / 8 bước đạt

Vai trò: `uat.sal-head` (Trưởng kinh doanh – quyền đủ), `uat.fin-acc` (Kế toán – chỉ xem). DB dev: 1 sản phẩm (SPL-00001, Đang bán).

| # | Vai trò | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|---|
| 1 | cả 2 | Mở màn | Không thẻ, 3 tab, chân bảng "1–1 / 1 sản phẩm" | Tất cả 1 · Đang bán 1 · Ngừng bán 0 – khớp SQL (1 Active) | Đạt |
| 2 | cả 2 | Bảng 1024 px | Không tràn | 992 / 992 px | Đạt |
| 3 | uat.fin-acc | Quyền chỉ xem | Không nút Thêm sản phẩm, không nút dòng | Không có | Đạt |
| 4 | cả 2 | Nút lọc | Nhóm · Bữa bán · Nhãn có số | Cơm văn phòng 1 · Sáng 0 / Trưa 1 / Tối 0 / Đêm 0 · Không có nhãn 1 | Đạt |
| 5 | cả 2 | Lọc Bữa bán = Tối; tìm "com van" | 0 / 1; 1 | 0 / 1 sản phẩm; 1 sản phẩm | Đạt |
| 6 | uat.sal-head | Tab Đang bán → Ngừng bán trên dòng → xác nhận | Đếm tab đổi, vẫn ở tab Đang bán | Đang bán 0 (đang mở) · Ngừng bán 1 | Đạt |
| 7 | uat.sal-head | Tab Ngừng bán → Bán lại | Nút đổi "Bán lại", về Đang bán 1 | Đúng; ở lại tab Ngừng bán (0) | Đạt |
| 8 | uat.sal-head | Sửa trên dòng | Mở form có dữ liệu | Form "[UAT] Suất cơm trưa thử" | Đạt |

responsive-audit `sal-retail-product` × mọi vai trò × 390 / 820 / 1180: **27 lượt, 0 lỗi**; hồi quy `sal-retail-order` (cùng file) 1180: 11 lượt, 0 lỗi.

## 4.3 Nhân viên – `adm-employee` · 11 / 11 bước đạt (mỗi vai trò)

Vai trò: `uat.fin-hr` (Nhân sự), `uat.fin-it` (Quản trị hệ thống – cấp tài khoản). DB dev: 209 người, cả 209 Đang làm việc. Số máy chủ (`Employee/GetList`): chưa có tài khoản 178, chưa liên kết bot 209, vào làm trong 30 ngày 51, chưa gắn 178.

| # | Vai trò | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|---|
| 1 | cả 2 | Mở màn | Không thẻ, 4 tab, mặc định lọc Đang làm việc | Tất cả 209 · Chưa có tài khoản 178 · Chưa liên kết bot 209 · Mới vào (≤ 30 ngày) 51 – khớp máy chủ; thẻ lọc "Trạng thái: Đang làm việc" | Đạt |
| 2 | cả 2 | Bảng 1024 px | Không tràn | 987 / 987 px | Đạt |
| 3 | cả 2 | Nút đầu trang | Theo quyền | NS: Đối chiếu tài khoản · 178 / Thêm nhân viên; IT: Đối chiếu tài khoản · 178 | Đạt |
| 4 | cả 2 | Tích 1 dòng | Thanh hàng loạt theo quyền | NS: Đề nghị cấp tài khoản · Tạo mã liên kết bot · Xuất Excel · Bỏ chọn; IT: Tạo tài khoản cho 0 người · Xuất Excel · Bỏ chọn | Đạt |
| 5 | cả 2 | Chọn cả trang | "Đã chọn 20" + "Chọn cả 209 người đang lọc" | Đúng (IT: Tạo tài khoản cho 6 người) | Đạt |
| 6 | cả 2 | Chọn cả 209 đang lọc → Bỏ chọn | 209 → thanh ẩn | Đúng (IT: Tạo tài khoản cho 177 người) | Đạt |
| 7 | cả 2 | Tab Chưa có tài khoản | 178, nút dòng theo quyền | NS: Yêu cầu cấp tài khoản; IT: Tạo tài khoản | Đạt |
| 8 | cả 2 | Lọc Đơn vị | Đơn vị cha đếm gồm con | Công ty 171 · Tổng giám đốc 169 · Khối Vận hành 141 · Bếp trung tâm 92 … | Đạt |
| 9 | cả 2 | Tìm "nguyen" → bấm dòng | Hồ sơ có ‹ 1 / 103 › | adm-employee-360 "1 / 103" | Đạt |
| 10 | cả 2 | Danh sách | Về giữ tìm + lọc | 103 / 209, "nguyen", Trạng thái: Đang làm việc | Đạt |
| 11 | uat.fin-hr | Đối chiếu tài khoản → Danh sách | Trang đối chiếu 178 dòng, quay lại danh sách | Đúng | Đạt |

Điện thoại 390: thẻ có ô tích góc trái, ô Tài khoản xuống dòng, không tràn (358 / 358). responsive-audit `adm-employee` × mọi vai trò × 390 / 820 / 1180: **36 lượt, 0 lỗi** (lần đầu 5 lỗi vùng chạm ô tích 40 px → sửa 44 px). Hồi quy khung list2: Món ăn, Khách hàng, NCC, Hợp đồng × 390 / 1180 – 16 lượt, 0 lỗi.

## 4.4 Tài khoản – `adm-user` · 10 / 10 bước đạt

Vai trò: `uat.fin-it` (Quản trị hệ thống, không phải admin). `uat.fin-hr` không có quyền màn (đúng – mở bị chặn). Số máy chủ (`User/GetList`): 56 tài khoản, chờ IT 1, khóa 2, phải đổi mật khẩu 10, nghỉ việc còn mở 0, không đăng nhập ≥ 60 ngày 27.

| # | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|
| 1 | Mở màn | Không thẻ, 6 tab có số | Tất cả 56 · Chờ IT xử lý 1 · Đang khóa 2 · Đang dùng mật khẩu tạm 10 · Nghỉ việc còn mở 0 · Không đăng nhập 60 ngày 27 – khớp máy chủ | Đạt |
| 2 | Bảng 1024 / 390 px | Không tràn | 987 / 987 · 358 / 358 | Đạt |
| 3 | Bấm 3 tab lọc | Đúng số | 2 / 56 · 10 / 56 · 27 / 56 | Đạt |
| 4 | Tích 1 dòng | Thanh hàng loạt | Đã chọn 1 tài khoản · Thêm nhóm quyền · Bỏ nhóm quyền · Khóa · Bỏ chọn | Đạt |
| 5 | Nút lọc Loại / Nhóm quyền | Có số | Nhân viên 31 · Hệ thống 22 · Khách hàng 3; Nhân viên kho 8 · Chưa có nhóm 5 … | Đạt |
| 6 | Lọc Loại = Hệ thống | 22 | 22 / 56 | Đạt |
| 7 | Thao tác ▾ (không phải quản trị) | Không Đặt lại / Đổi hộ mật khẩu | Xem quyền hiệu lực · Đổi nhóm quyền · Lịch sử truy cập · Khóa | Đạt |
| 8 | Bấm dòng | Trang chi tiết ‹ 1 / 22 › | adm-user-detail "1 / 22" | Đạt |
| 9 | Danh sách | Về giữ lọc | 22 / 56, "Loại: Hệ thống" | Đạt |
| 10 | Tab Chờ IT xử lý | Mở trang yêu cầu | `adm-user?tab=pending`, tab "Tài khoản \| Chờ IT xử lý · 1", 1 thẻ | Đạt |

responsive-audit `adm-user` × mọi vai trò có quyền × 390 / 820 / 1180 (gồm chi tiết dòng đầu): **9 lượt, 0 lỗi**; hồi quy Nhân viên, Món ăn × 390 / 1180: 8 lượt, 0 lỗi.

## 4.5 Đơn mua – `scm-po` · 9 / 9 bước đạt (mỗi vai trò)

Vai trò: `uat.ops-scm` (Thu mua), `uat.ops-scm-head` (Trưởng thu mua). SQL DB dev: 486 đơn – Nhận đủ 443 · Đã gửi NCC 11 · Nhận một phần 9 · Nháp 6 · Hủy 17; chờ nhận 20, trong đó hẹn giao trước 10/12: 11.

| # | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|
| 1 | Mở màn | 4 tab, không thẻ / chip | Tất cả 486 · Chờ duyệt 0 · Chờ nhận hàng 20 · Quá hẹn giao 11 – khớp SQL | Đạt |
| 2 | Bảng 1024 px | Không tràn | 987 / 987 | Đạt |
| 3 | Tab Chờ nhận hàng | Nút dòng giữ | ⋯ Nhận hàng · Hủy · In (Đã gửi NCC) / Nhận hàng · Đóng · In (Nhận một phần) | Đạt |
| 4 | Tab Quá hẹn giao | Nhãn trễ | PO-261208-0034 giao 09/12 "trễ 1 ngày" | Đạt |
| 5 | Lọc Ngày giao | Có số | Trước hôm nay 72 · Hôm nay 15 · Ngày mai 2 · Từ ngày kia 397 | Đạt |
| 6 | Lọc Loại đơn | Có số | Đơn thường 445 · Đơn bổ sung 39 · Đơn gộp 4 | Đạt |
| 7 | Lọc theo nguyên liệu (MENU-4.7) | Còn chạy, thêm cột SL | 2 đơn, cột "SL nguyên liệu" | Đạt |
| 8 | Bấm dòng (tab Chờ nhận hàng) | Chi tiết ‹ 1 / 20 › | scm-po-detail "1 / 20" | Đạt |
| 9 | Danh sách | Về tab Chờ nhận hàng | 20 / 486, tab đang chọn Chờ nhận hàng | Đạt |

responsive-audit `scm-po` × mọi vai trò × 390 / 820 / 1180: **54 lượt, 0 lỗi**; hồi quy Đề nghị mua (dùng chung `ingList`) 4 lượt 0 lỗi.

## 4.6 Đề nghị mua – `scm-pr` · 8 / 8 bước đạt (mỗi vai trò)

Vai trò: `uat.ops-scm-head` (duyệt), `uat.ops-scm`. SQL DB dev: 484 đề nghị – Đã lập đơn 450 · Nháp 17 · Hủy 13 · Chờ duyệt 2 · Đã duyệt 2.

| # | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|
| 1 | Mở màn | 3 tab | Tất cả 484 · Chờ duyệt 2 · Đã duyệt chưa lập đơn 2 – khớp SQL | Đạt |
| 2 | Bảng 1024 px | Không tràn | 987 / 987 | Đạt |
| 3 | Tab Đã duyệt chưa lập đơn | Nút Lập PO · Hủy | MH-261208-0012 (18 dòng, 390.634.759 ₫) · ⋯ Lập PO · Hủy | Đạt |
| 4 | Tab Chờ duyệt | 2, không nút ghi | MH-261209-0037 Chờ duyệt, không nút | Đạt |
| 5 | Lọc Ngày cần | Có số | Trước hôm nay 62 · Hôm nay 6 · Ngày mai 4 · Từ ngày kia 401 · Chưa có 11 | Đạt |
| 6 | Lọc theo nguyên liệu | Còn chạy | 2 đề nghị, cột SL nguyên liệu | Đạt |
| 7 | Bấm dòng | Chi tiết ‹ 1 / 2 › | scm-pr-detail "1 / 2" | Đạt |
| 8 | Danh sách | Về đúng tab | 2 / 484, tab Đã duyệt chưa lập đơn | Đạt |

Sửa sau đóng vai: lọc Người đề nghị thiếu đề nghị hệ thống sinh (chỉ 19 / 484 có người) → thêm "Chưa ghi người đề nghị". responsive-audit `scm-pr` × mọi vai trò × 390 / 820 / 1180: **48 lượt, 0 lỗi**.

## 4.7 Phản ánh – `log-complaint` · 8 / 8 bước đạt (mỗi vai trò)

Vai trò: `uat.sal-cs` (CSKH), `uat.qa` (QA). SQL DB dev: 51 phản ánh – Mới 26 (17 quá hạn theo SlaDueAt) · Đã đóng 25.

| # | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|
| 1 | Mở màn | 4 tab, không khung cảnh báo | Tất cả 51 · Mới 26 · Đang xử lý 0 · Quá hạn 17 – khớp SQL | Đạt |
| 2 | Bảng 1024 px | Không tràn | lần đầu 1075 / 987 (nội dung dài) → giới hạn dòng nội dung 260 px → 987 / 987 | Đạt |
| 3 | Tab Quá hạn | Hạn đỏ + nút dòng | PA-261209-0025 "Quá hạn 1 giờ" · ⋯ → Đang xử lý | Đạt |
| 4 | Lọc Mức độ (trong tab Quá hạn) | Có số | Cao 0 · Trung bình 17 · Thấp 0 | Đạt |
| 5 | Lọc Phân loại / Kênh | Chữ tiếng Việt | lần đầu hiện mã (SHORTAGE, POD) → lấy nhãn danh mục: Thiếu suất 15 · Chất lượng món 1 · Giao trễ 1; Biên bản giao nhận 15 · Trực tiếp 1 · Zalo 1 | Đạt |
| 6 | Nút đầu trang | Theo quyền | CSKH: Tạo phản ánh; QA: Tạo phản ánh · Xuất CSV · Xuất Excel | Đạt |
| 7 | Bấm dòng | Chi tiết ‹ 1 / 17 › | log-complaint-detail "1 / 17" | Đạt |
| 8 | Danh sách | Về tab Quá hạn | 17 / 51, tab Quá hạn | Đạt |

responsive-audit `log-complaint` × mọi vai trò × 390 / 820 / 1180: **75 lượt, 0 lỗi**.

## 4.8 Kiểm kê – `scm-stockcount` · 8 / 8 bước đạt

Vai trò: `uat.ops-wh` (Nhân viên kho). SQL DB dev: 7 phiếu – Nháp 1 · Đã ghi sổ 6, cả 7 loại ADHOC.

| # | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|
| 1 | Mở màn | 3 tab, không thẻ | Tất cả 7 · Đang kiểm 1 · Chờ duyệt chênh lệch 0 – khớp SQL | Đạt |
| 2 | Bảng 1024 px | Không tràn | 992 / 992 | Đạt |
| 3 | Nút dòng | Nháp: Kiểm đếm · In; Đã ghi sổ: In | KK-261126-0001 Kiểm đếm · In; PH-… In | Đạt |
| 4 | Tab Đang kiểm | 1 phiếu, nút Kiểm đếm | KK-261126-0001 | Đạt |
| 5 | Lọc Kho / Loại / Phụ trách | Tiếng Việt, không lặp | lần đầu Kho 6 dòng "(đã xóa)" + Loại hiện ADHOC → gộp theo tên, dịch loại: (đã xóa) 6 · Kho khô 1; Đột xuất 7; Chưa giao người 7 | Đạt |
| 6 | Tạo phiếu kiểm kê | Form mở, Loại tiếng Việt | Đột xuất · Hằng ngày · Hằng tuần · Hằng tháng | Đạt |
| 7 | Bấm dòng | Chi tiết ‹ 1 / 7 › | scm-stockcount-detail "1 / 7" | Đạt |
| 8 | Danh sách | Về danh sách | 7 phiếu kiểm kê | Đạt |

responsive-audit `scm-stockcount` × mọi vai trò × 390 / 820 / 1180: **72 lượt, 0 lỗi**.

## 4.9 Chuyển kho – `scm-transfer` · 8 / 8 bước đạt (mỗi vai trò)

Vai trò: `uat.ops-wh` (Nhân viên kho), `uat.ops-kstore` (Nhân viên kho bảo quản). SQL DB dev: 7 phiếu – Đã nhận 6 · Đã hủy 1 (2 phiếu Trả về Kho).

| # | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|
| 1 | Mở màn | 3 tab, không chip | Tất cả 7 · Chờ nhận 0 · Nháp 0 – khớp SQL | Đạt |
| 2 | Bảng 1024 px | Không tràn | 987 / 987 | Đạt |
| 3 | Lọc Trạng thái / Kho đi / Kho đến | Tiếng Việt, có số | Đang chuyển 0 · Nháp 0 · Đã nhận 6 · Đã hủy 1; Kho đi 2 kho; Kho đến 3 kho | Đạt |
| 4 | Tab Chờ nhận (giả lập 2 phiếu Đang chuyển trên trình duyệt, không ghi DB) | Số 2, nút Nhận / Nhận lại | Chờ nhận 2 · CK-FAKE-0001 Nhận · CK-FAKE-0002 (Trả về Kho) Nhận lại | Đạt |
| 5 | Nút đầu trang | + Tạo phiếu chuyển | Có (cả 2 vai trò) | Đạt |
| 6 | Bấm dòng | Chi tiết ‹ 1 / 7 › | "1 / 7" | Đạt |
| 7 | ← Danh sách phiếu | Về danh sách | 7 phiếu chuyển | Đạt |
| 8 | Tab Nháp → chi tiết → Danh sách | Về đúng tab Nháp | 0 / 7, tab Nháp đang chọn | Đạt |

responsive-audit `scm-transfer` × mọi vai trò × 390 / 820 / 1180: **32 lượt, 0 lỗi**.

## 4.10 Sự cố NCC – `qc-supplier-issue` · 8 / 8 bước đạt, audit còn 1 lỗi dữ liệu có sẵn (PARTIAL)

Vai trò: `uat.qa` (QA – xử lý), `uat.ops-scm` (Mua hàng – xem). SQL DB dev: 14 sự cố / 9 NCC – Mới 7 (6 quá hạn) · Đã xử lý 1 · Đóng 6.

| # | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|
| 1 | Mở màn | 4 tab, không thẻ | Tất cả 14 · Mới 7 · Đang xử lý 0 · Quá hạn 6 – khớp SQL / máy chủ | Đạt |
| 2 | Bảng 1024 px | Không tràn | QA lần đầu 1021 / 987 → mô tả 200 px → 987 / 987; Mua hàng 987 / 987 | Đạt |
| 3 | Nút dòng | QA: Nhận xử lý · Đã xử lý; Mua hàng: không | Đúng theo quyền | Đạt |
| 4 | Tab Quá hạn | 6, quá hạn lên đầu | 6 / 14, nhãn Quá hạn đỏ | Đạt |
| 5 | Lọc Trạng thái / NCC / Loại / Mức độ / Thời gian báo | Tiếng Việt, có số | Mới 7 · Đang xử lý 0 · Đã xử lý 1 · Đóng 6; 8+ NCC có số; Chất lượng 6 · Giao thiếu 3 · Nhiệt độ 2 · Trả hàng NCC 2 · Giao trễ 1; Cao 8 · Trung bình 6 · Thấp 0; 30 ngày qua 14 | Đạt |
| 6 | Mô tả phiếu trả NCC | Không hiện JSON / mã | lần đầu audit thấy mã GUID trong `[TRA_NCC:{…}]` → bỏ thẻ khi hiển thị | Đạt |
| 7 | Bấm dòng | Ngăn chi tiết | Chi tiết · Lịch sử, đủ chứng từ, hạn xử lý | Đạt |
| 8 | Mở từ hồ sơ NCC (`?supplier=`) | Lọc sẵn NCC | 4 / 14 sự cố | Đạt |

responsive-audit `qc-supplier-issue` × mọi vai trò × 390 / 820 / 1180: **48 lượt, 24 lượt còn 1 lỗi «628.7»** (mô tả máy chủ tự ghi – có sẵn ở bản cũ, GAP-DMTC-4.10).

## 4.11 – 4.25 Đợt 3 – 15 danh mục · 15 / 15 màn đạt (còn 2 lỗi có sẵn)

Vai trò: `uat.fin-it` (cả 15 màn), `uat.ops-scm-head`, `uat.fin-hr`, `uat.ops-log`, `uat.ops-plan` (nút sửa).

| # | Màn | Tab (khớp DB dev) | Lọc | Nút giữ | Kết quả |
|---|---|---|---|---|---|
| 4.11 | Loại hộp / khay | 3 · 3 · 0 · Chưa đặt phí 2 | Trạng thái · Phí thất thoát | Thêm loại · Sửa · Ngừng dùng | Đạt |
| 4.12 | Đơn vị tính | 60 · 60 · 0 | Trạng thái · Loại · Sử dụng · Quy đổi về | Thử quy đổi · Đơn vị gốc · Đơn vị đóng gói · bấm dòng sửa | Đạt |
| 4.13 | Kho & vị trí | 41 · 41 · 0 (tab Kho / Khu / Vị trí giữ) | Trạng thái · Loại kho | Tạo mới · Sơ đồ · Sửa · Xóa | Đạt (lỗi JS 390 có sẵn trên `main`) |
| 4.14 | Dây chuyền & bàn nấu | Dây chuyền 41 · 41 · 0; Bàn nấu 6 · 6 · 0 | Trạng thái · Nhóm món | Thêm dây chuyền · Sửa · Gán nhanh · QR chấm công | Đạt (390 lần đầu tràn 405 px → sửa) |
| 4.15 | Chức vụ | 53 · 53 · 0 | Trạng thái | Tạo mới · Sửa · Xóa · nhóm gợi ý | Đạt |
| 4.16 | Ca làm việc | 5 · 5 · 0 | Trạng thái | Tạo mới · Sửa · Xóa | Đạt |
| 4.17 | Xe giao hàng | 47 · 47 · 0 | Trạng thái · Tài xế mặc định · Loại xe | Tạo mới · Sửa · Xóa | Đạt |
| 4.18 | Địa giới hành chính | không tab | Cấp hành chính (lần đầu hiện mã → sửa nhãn) · Vùng | Xuất CSV · Tạo mới | Đạt |
| 4.19 | Danh mục chỉ số | 104 · 11 · 93 | Trạng thái | Xuất CSV · Tạo mới | Đạt |
| 4.20 | Kho tài liệu | không tab | (không cột ≥ 2 giá trị) | Tải tệp lên · Xuất CSV | Đạt |
| 4.21 | Kênh nhắn tin | 5 · 3 · 2 | Trạng thái | Xuất CSV · Tạo mới | Đạt (ghi chú seed ở chi tiết – có sẵn) |
| 4.22 | Bot | 17 · 15 · 2 | Trạng thái · Kênh nhắn tin | Xuất CSV · Tạo mới | Đạt (ghi chú seed ở chi tiết – có sẵn) |
| 4.23 | Liên kết tài khoản chat | 51 · 17 · 34 | Trạng thái · Tài khoản · Nhân viên · Kênh | Liên kết tay · Xuất CSV | Đạt |
| 4.24 | Job tự động | 69 · 69 · 0 | Cách chạy · Kết quả gần nhất (tiếng Việt) | Chạy ngay | Đạt |
| 4.25 | Danh mục dùng chung | không tab · 133 giá trị | Danh mục | chỉ xem | Đạt (lần đầu treo "Đang tải…" → sửa) |

responsive-audit 15 màn × mọi vai trò × 390 / 820 / 1180: 297 lượt – sau sửa còn 7 lượt lỗi có sẵn (Kho 390 lỗi JS; chữ "seed" trong ghi chú Kênh / Bot ở ngăn chi tiết); Dây chuyền + Loại hộp chạy lại 60 lượt 0 lỗi.
