---
screens: [hr-my, crm-customer, crm-order-week, crm-order, crm-reconciliation, log-complaint, sal-retail-order, sal-retail-product, menu-menu, log-execution, log-packaging-ledger, log-packaging-type, knowledge, knowledge?folder=70, knowledge?folder=80, knowledge?folder=99, knowledge?folder=80-hdsd]
roles: [OPS-POS]
updated: 2026-11-28
---
# 10 – Điểm phát / CSKH (nhận hàng, đối soát suất, phản ánh)

## 1. Bạn là ai
> **BIZ-2.9 – Đối soát tự động:** bàn giao xong đơn (Đã giao) → hệ thống **tự tạo đối soát** với suất phục vụ = suất khách nhận (nhân viên điểm sửa nếu khác, ghi suất lỗi Delicare như BIZ-1.4). Đối soát **Khớp**, đơn không còn phản ánh mở, quá **24 giờ** → **tự Chốt** ("Hệ thống tự chốt" – chạy lúc 20:00 và khi mở màn đối soát). Chốt (tay / tự) → **tự tính giá vốn suất**.


- Nhóm quyền: **OPS-POS** (1.5 Vận hành điểm phát – quản lý / nhân viên điểm phát tại công trường / nhà máy) và **SAL-CS** (2.3 Chăm sóc khách hàng).
- Bot: đã ngừng (D-208) – làm việc trên web (mở được trên điện thoại), tin nhận qua thông báo (mục 7).
- Việc chính: theo dõi xe đến, đối chiếu số suất nhận / phục vụ thực tế, ghi phản ánh khách hàng và xử lý trong hạn (SLA).

## 2. Màn hình được dùng

<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->
Quyền theo ma trận D-79 (đủ 20 nhóm: `docs/claude/MENU5_MATRIX.md`).

| Menu › Mục | screen-id | OPS-POS |
|---|---|---|
| Trang chủ › Trang chủ | `home` | X |
| Trang chủ › Giao việc | `wf-task` | X |
| Khách hàng & NCC › Khách hàng | `crm-customer` | X |
| Khách hàng & NCC › Phản ánh khách hàng | `log-complaint` | S |
| Kế hoạch kinh doanh › Thực đơn tuần | `menu-menu` | X |
| Kế hoạch kinh doanh › Đăng ký suất tuần | `crm-order-week` | X |
| Kế hoạch kinh doanh › Đơn hàng theo ngày | `crm-order` | X |
| Kế hoạch kinh doanh › Kế hoạch tuần | `week-plan` | X |
| Giao vận › Sổ giao hàng | `log-execution` | S |
| Giao vận › Khay hộp theo khách (tab của Sổ giao hàng, không lên menu) | `log-packaging-ledger` | S |
| Kế toán › Đối soát suất ăn | `crm-reconciliation` | S |
| Danh mục & tài liệu › Danh mục | `sys-catalog` | X |
| Danh mục & tài liệu › Kho tri thức | `knowledge` | X |
| Danh mục & tài liệu › Loại hộp / khay | `log-packaging-type` | X |
| Danh mục & tài liệu › Hướng dẫn sử dụng | `user-guide` | X |
| Danh mục & tài liệu › 70 Nhân sự | `knowledge?folder=70` | X |
| Danh mục & tài liệu › 80 Đào tạo | `knowledge?folder=80` | X |
| Danh mục & tài liệu › 99 Mẫu | `knowledge?folder=99` | X |
| Danh mục & tài liệu › 80 › Hướng dẫn sử dụng | `knowledge?folder=80-hdsd` | X |
<!-- MENU5:END -->

## 3. Việc trong ngày

| Thời điểm | Việc | Ở đâu |
|---|---|---|
| Trước bữa | Xem xe đến hôm nay (giờ dự kiến, số suất) | `log-execution` |
| Xe đến | Tài xế ghi bàn giao (POD); điểm phát kiểm số suất, nhiệt độ, người nhận | `log-execution` |
| Sau bữa | **Ghi suất phục vụ thực tế** (phục vụ / trả về / hủy) | `crm-reconciliation` |
| Có vấn đề | **Ghi phản ánh** (thiếu suất, chất lượng, giờ giao…) | `log-complaint` |
| Trong hạn SLA | CSKH nhận xử lý → đã xử lý → đóng | `log-complaint` |
| Cuối ngày | Kế toán / KD **Chốt** đối soát | `crm-reconciliation` |

## 4. Thao tác từng bước

### 4.1 Nhận hàng tại điểm – `log-execution`
- Tìm đơn giao của điểm mình (ngày giao) → khi xe tới, tài xế bấm **Giao suất** (GV-1); điểm phát đọc **số suất xe chở tới**, xác nhận **số khách nhận** (khác kế hoạch phải có lý do), tên **Người nhận**, nhiệt độ khi giao; tài xế chụp **ảnh biên bản** (bắt buộc). Khay thu lúc nào cũng được, một phần hoặc nhiều lần.
- Từ chối bớt suất (SL nhận < SL giao) → hệ thống **tự lập phản ánh thiếu suất** `PA-…`.
- Xem / in: **Sự kiện**, **In phiếu**, **In POD**. Chi tiết nút xem `09_GIAO_VAN.md` mục 4.3.

### 4.2 Đối soát suất – `crm-reconciliation` (DSX-1, D-176 – bảng điều khiển đối soát)
Màn trả lời: kỳ này thu được bao nhiêu, đã chốt / còn treo bao nhiêu, ngày nào – khâu nào – điểm giao nào hụt, vì lý do gì; và còn việc gì phải làm. Đơn giao xong tự có đối soát (phục vụ = khách nhận); khớp số thì tự chốt sau 24 giờ. Bấm **?** cạnh tên màn để xem hướng dẫn này.

1. **Đầu trang:** **7 ngày / 30 ngày / Tháng này** + ‹ › và **Khách hàng** – áp cho cả số liệu, biểu đồ lẫn bảng; **Bảng kê tháng** (người có quyền xem Bảng kê thanh toán); **Xuất Excel** (các đơn đang lọc trong bảng).
2. **Việc đối soát** (với Điểm phát đứng **trước** khối tiền): 3 thẻ **① Chờ xác nhận · ② Có chênh lệch · ③ Chờ chốt** (số, nền cam khi còn việc; bấm → bảng sang đúng tab) + nút chính theo quyền: Điểm phát **Xác nhận N đơn khớp số** (khách nhận = đặt, không lỗi – từ GV-1 (D-213 q) đơn khớp số đã có biên bản giao **tự sang ③ Chờ chốt**, chỉ dòng lệch cần xác nhận; nút này còn dùng cho đơn cũ chưa có bản đối soát); Kế toán **Chốt N đơn – số tiền**; người chỉ xem không có nút. Dòng nhắc: "Bảng kê tháng chỉ lấy đơn đã chốt – còn N đơn chưa chốt".
3. **Doanh thu đối soát trong kỳ:** Theo số đặt · **Đã chốt** (% – vào bảng kê) · **Chờ chốt** · **Còn treo** (chờ xác nhận + chênh lệch) + thanh chia (thêm phần khách nhận ít hơn đặt và giảm trừ lỗi Delicare – tiền + suất). Bấm một số → bảng sang đúng tab.
4. **Hai biểu đồ (giữ như cũ, thêm chỉ dẫn):**
   - **Đặt – Giao – Nhận theo ngày ăn:** số % trên cột = khách nhận so với đặt (đỏ khi thiếu); **chấm cam** dưới cột = ngày còn đơn chưa chốt; rê chuột xem Nhận − Đặt, lỗi Delicare, số đơn chưa chốt; **bấm cột → bảng lọc đơn ngày đó**.
   - **Chuỗi Đặt → Sản xuất → Đóng gói → Giao → Nhận:** số hụt / dư giữa từng khâu (số, %; "nấu dư" khi sản xuất nhiều hơn đặt); bấm thanh **Giao** / **Khách nhận** hoặc ô **Đóng gói → Giao**, **Giao → Khách nhận** → bảng lọc đơn hụt ở khâu đó (khâu sản xuất chỉ có số tổng).
5. **Điểm giao hụt nhiều nhất** (6 điểm, suất khách nhận − lỗi Delicare so với đặt, %, số đơn) và **Giảm trừ do lỗi Delicare theo lý do** (tiền, suất, số đơn; "Chưa chọn lý do" tô cam) – bấm một dòng → bảng lọc theo điểm giao / lý do. Các thẻ lọc hiện trên bảng, bấm ✕ để bỏ.
6. **Bảng "Đơn đối soát"** – tab **Chờ xác nhận · Có chênh lệch · Chờ chốt · Đã chốt · Tất cả** (mở màn: Kế toán vào *Có chênh lệch*, Điểm phát vào *Chờ xác nhận*, người chỉ xem vào *Tất cả*; quay lại màn giữ kỳ, khách, tab). Ô tìm số đơn / khách / điểm giao (gõ không dấu được).
   - Cột: chọn · Đơn · ngày ăn (▸ xem theo buổi / lựa chọn) · Khách / điểm giao · Đặt · **Giao** (đỏ khi khác đặt) · **Khách nhận** (đỏ khi khác giao; **n ảnh** = ảnh biên bản giao suất / thu khay / sửa số tài xế chụp – xem ngay) · **Phục vụ** (mặc định = khách nhận, chữ mờ, không cần nhập) · Trả về · **Lỗi do Delicare** (> 0 bắt buộc chọn **Lý do lỗi**) · **Tính tiền** = nhận − lỗi · Thành tiền (giá cố định lúc chốt đơn) · **Trạng thái** + nguồn (bàn giao / bot điểm phát – chỉ dữ liệu trước 21/12/2026 / nhập web / tự chốt). Dòng **Tổng** cuối bảng theo bộ lọc; chân bảng chọn 10 / 20 / 50 / 100 dòng/trang. Trên điện thoại bảng cuộn ngang.
   - Sửa ô → dòng tô vàng, **tự được chọn**, tiền và các khối phía trên tự tính lại; **Enter xuống dòng dưới cùng cột**. Đơn theo lựa chọn: bấm **▸** để ghi phục vụ từng lựa chọn (tổng tự cộng).
   - Chọn dòng → thanh thao tác **Xác nhận N đơn** (chặn dòng có lỗi chưa chọn lý do) · **Bỏ chọn**. Dòng không lưu được hiện riêng trong hộp kết quả, các dòng khác vẫn lưu. Ràng buộc như cũ: phục vụ + trả về + hủy ≤ số khách nhận; lỗi ≤ số khách nhận.
   - Dòng **Đã chốt**: chỉ xem, nút **In** biên bản đối soát (PDF). Tính tiền (BIZ-1.4, D-77 d): theo số khách ký nhận trừ suất lỗi Delicare; khách không dùng hết không giảm tiền; phục vụ chỉ để dự báo.
7. **Nhắc đối soát (D-86 c):** 2 giờ sau khi bạn ký nhận bàn giao (cấu hình `BusinessRules:ReconcilePromptMinutes`), hệ thống gửi thông báo "đã phục vụ đủ chưa?" → mở **Đối soát suất** (`crm-reconciliation`) xác nhận (cột Phục vụ điền sẵn = khách nhận) hoặc sửa số. Nút trả lời 1 chạm trên bot đã bỏ (D-208).

**Quyền:** Điểm phát (OPS-POS), Trưởng KD, **Kế toán** (FIN-ACC – chốt phần còn lại) sửa / xác nhận / chốt; NV KD, CSKH chỉ xem.

### 4.3 Phản ánh khách hàng – `log-complaint`
**Tạo phản ánh** (đầu trang):
1. **Khách hàng***, **Đơn hàng liên quan** (hoặc "Không gắn đơn hàng"), **Kênh tiếp nhận** (gợi ý theo dữ liệu cũ), **Phân loại** (vd thiếu suất, chất lượng, giờ giao), **Mức độ** (Cao / Trung bình / Thấp), **Nội dung phản ánh***.
2. **Tạo phản ánh** → số `PA-…`, **hạn xử lý** tính theo mức độ: Cao 4 giờ · Trung bình 24 giờ · Thấp 72 giờ.

**Danh sách (DMTC-4.7, 10/12/2026 – khuôn danh sách gọn):** tab **Tất cả · Mới · Đang xử lý · Quá hạn** (phản ánh chưa xong đã qua hạn xử lý – hạn theo mức độ: Cao 4 giờ · Trung bình 24 giờ · Thấp 72 giờ; thay dòng thông báo "N phản ánh đã quá hạn"); nút lọc **Trạng thái · Mức độ · Phân loại · Kênh tiếp nhận · Khách hàng**; ô tìm số phản ánh, khách, nội dung. Cột: Số phản ánh · Khách hàng (+ nội dung 1 dòng) · Phân loại · Mức độ · Tiếp nhận · **Hạn xử lý** (đỏ "Quá hạn N giờ" / "Còn N giờ") · Trạng thái. Nút trên dòng giữ (→ bước tiếp theo, **Tạo đơn bù**); **Từ chối** ở trang chi tiết. Trang chi tiết có **‹ n / N ›** theo danh sách đang lọc; **Danh sách** quay về đúng tab / lọc.

**Xử lý:** mỗi dòng có nút **→ {trạng thái kế}**; bấm → nhập ý kiến / cách xử lý → xác nhận:

| Từ | Nút | Đến |
|---|---|---|
| Mới | → Đang xử lý | Đang xử lý (bạn nhận xử lý) |
| Đang xử lý | → Đã xử lý | Đã xử lý (ghi cách xử lý) |
| Đã xử lý | → Đóng | Đóng |

Lịch sử thay đổi ở tab **Lịch sử xử lý** của ngăn chi tiết.

### 4.4 Khay hộp
Ghi số khay / hộp khách trả và xem số còn ở khách: `09_GIAO_VAN.md` mục 4.5–4.6.

## 5. Trạng thái

| Chứng từ | Luồng |
|---|---|
| Đối soát | Mở → Khớp / Chênh lệch → Đóng |
| Đơn hàng | … Đã giao → Đã đối soát |
| Phản ánh | Mới → Đang xử lý → Đã xử lý → Đóng; Từ chối |

## 6. Lỗi / cảnh báo thường gặp

| Thông báo | Cách xử lý |
|---|---|
| Không có đơn Đã giao nào đang chờ đối soát | Đơn chưa bàn giao xong – kiểm `log-execution` |
| Nhập số suất phục vụ thực tế (≥ 0) / Suất trả về / hủy không được âm | Sửa số |
| Phục vụ + trả về + hủy không được vượt số suất khách nhận (N) | Giảm số |
| Chênh lệch …% vượt ngưỡng 1% – phải ghi chú khi đóng đối soát | Nhập ghi chú khi **Chốt** |
| Đối soát của đơn … đã đóng | Đã chốt – không sửa được |
| Đơn … chưa có biên bản giao nhận (POD) | Tài xế chưa ghi bàn giao |
| Đối soát của đơn … còn Mở – chốt đối soát rồi mới in biên bản | **Chốt** trước khi **In** |
| Nhập nội dung phản ánh | Điền nội dung |
| Không chuyển … sang … | Bước chuyển không hợp lệ |

## 7. Trên điện thoại (bot Telegram đã ngừng từ 21/12/2026 – D-208)

- Mở web trên điện thoại (giao diện co giãn): việc hôm nay ở **Trang chủ** và **Việc của tôi**; thao tác làm trên các màn ở mục 2 – 4.
- **Điểm phát:** xe đến hôm nay (`log-execution`), đối soát suất (`crm-reconciliation`), ghi phản ánh tại điểm (`log-complaint`).
- **CSKH:** phản ánh đang mở / sắp quá hạn, nhận xử lý → đã xử lý, ghi phản ánh – làm trên màn **Phản ánh** (`log-complaint`).
- Mã QR in trước đây để mở bot (kệ / vị trí, dây chuyền, xe, phiếu in) không còn mở bot – tra trên web bằng ô tìm kiếm đầu trang hoặc màn tương ứng. QR chấm công (trang `/cc`) và tem lô vẫn dùng.
- Thông báo (qua thông báo web (`00_CHUNG.md` mục **Thông báo sau khi bỏ bot**)): 🟡 phản ánh mới, 🔴 phản ánh sắp / quá hạn SLA, 🔴 báo thiếu suất (leo thang COO 15′, CEO 45′).
