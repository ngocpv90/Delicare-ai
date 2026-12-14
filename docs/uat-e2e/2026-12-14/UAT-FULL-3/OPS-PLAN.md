# UAT-FULL-3 – OPS-PLAN (uat.ops-plan) – 14/12/2026

**Kết luận vai:** Đạt (có vấn đề) – KH 15/12 tự lập + phát hành lúc chốt, ngoại lệ thiếu NL có thẻ Mua hàng; số thiếu lệch giữa các màn (PLAN3-E06-1); tuần sau "Đã công bố" nhờ [DEMO]

## Quét màn (3.Z)

- Đăng nhập form thật: 1255 ms
- Menu: 24 màn; mở chậm > 3 s: không có; bị chặn dù có trên menu: không có; chữ kỹ thuật (bộ lọc nhanh): không có.
- Trang đầu / Việc của tôi (1366 · 820 · 390): [001-ops-plan-viec-cua-toi-1366](img/ops-plan/001-ops-plan-viec-cua-toi-1366.png), [002-ops-plan-viec-cua-toi-820](img/ops-plan/002-ops-plan-viec-cua-toi-820.png), [003-ops-plan-viec-cua-toi-390](img/ops-plan/003-ops-plan-viec-cua-toi-390.png) – chuông 6.

| Màn | Giờ mở (ms) | Ảnh |
|---|---|---|
| Việc của tôi (hr-my) | 1152 | [004-ops-plan-hr-my-1366](img/ops-plan/004-ops-plan-hr-my-1366.png) |
| Bảng điều hành (dash-exec) | 1271 | [005-ops-plan-dash-exec-1366](img/ops-plan/005-ops-plan-dash-exec-1366.png) |
| Hao hụt & nhà cung cấp (dash-waste) | 1123 | [006-ops-plan-dash-waste-1366](img/ops-plan/006-ops-plan-dash-waste-1366.png) |
| Phê duyệt (wf-inbox) | 1093 | [007-ops-plan-wf-inbox-1366](img/ops-plan/007-ops-plan-wf-inbox-1366.png) |
| Thực đơn tuần (menu-menu) | 1151 | [008-ops-plan-menu-menu-1366](img/ops-plan/008-ops-plan-menu-menu-1366.png) |
| Món ăn (menu-dish) | 1099 | [009-ops-plan-menu-dish-1366](img/ops-plan/009-ops-plan-menu-dish-1366.png) |
| Mua hàng (scm-purchase) | 2299 | [010-ops-plan-scm-purchase-1366](img/ops-plan/010-ops-plan-scm-purchase-1366.png) |
| Nguyên liệu (scm-ingredient) | 1079 | [011-ops-plan-scm-ingredient-1366](img/ops-plan/011-ops-plan-scm-ingredient-1366.png) |
| Bếp hôm nay (prod-kitchen-today) | 2992 | [012-ops-plan-prod-kitchen-today-1366](img/ops-plan/012-ops-plan-prod-kitchen-today-1366.png) |
| Kế hoạch sản xuất (prod-plan) | 1136 | [013-ops-plan-prod-plan-1366](img/ops-plan/013-ops-plan-prod-plan-1366.png) |
| Sổ sản xuất (prod-book) | 1200 | [014-ops-plan-prod-book-1366](img/ops-plan/014-ops-plan-prod-book-1366.png) |
| Định mức bao bì (log-packaging-norm) | 1063 | [015-ops-plan-log-packaging-norm-1366](img/ops-plan/015-ops-plan-log-packaging-norm-1366.png) |
| Tổng quan danh mục (sys-catalog) | 1222 | [016-ops-plan-sys-catalog-1366](img/ops-plan/016-ops-plan-sys-catalog-1366.png) |
| Dây chuyền & trạm bếp (prod-line) | 1244 | [017-ops-plan-prod-line-1366](img/ops-plan/017-ops-plan-prod-line-1366.png) |
| Khách hàng (crm-customer) | 1136 | [018-ops-plan-crm-customer-1366](img/ops-plan/018-ops-plan-crm-customer-1366.png) |
| Đăng ký suất tuần (crm-order-week) | 1260 | [019-ops-plan-crm-order-week-1366](img/ops-plan/019-ops-plan-crm-order-week-1366.png) |
| Đơn hàng theo ngày (crm-order) | 1231 | [020-ops-plan-crm-order-1366](img/ops-plan/020-ops-plan-crm-order-1366.png) |
| Tình trạng kho (scm-inv-balance) | 1276 | [021-ops-plan-scm-inv-balance-1366](img/ops-plan/021-ops-plan-scm-inv-balance-1366.png) |
| Ghi ATTP hôm nay (qc-record) | 1325 | [022-ops-plan-qc-record-1366](img/ops-plan/022-ops-plan-qc-record-1366.png) |
| Hậu kiểm QA (qc-review) | 1421 | [023-ops-plan-qc-review-1366](img/ops-plan/023-ops-plan-qc-review-1366.png) |
| Sự cố nhà cung cấp (qc-supplier-issue) | 1126 | [024-ops-plan-qc-supplier-issue-1366](img/ops-plan/024-ops-plan-qc-supplier-issue-1366.png) |
| Sổ ATTP (qc-book) | 1129 | [025-ops-plan-qc-book-1366](img/ops-plan/025-ops-plan-qc-book-1366.png) |
| Kho tri thức (knowledge) | 1320 | [026-ops-plan-knowledge-1366](img/ops-plan/026-ops-plan-knowledge-1366.png) |
| Hướng dẫn sử dụng (user-guide) | 1146 | [027-ops-plan-user-guide-1366](img/ops-plan/027-ops-plan-user-guide-1366.png) |

## Các bước đã chạy

| # | Bước | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|
| 1 | E07 OPS-PLAN: Việc của tôi 14/12 chiều | Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới. Chào [UAT] Phạm Thị Dung · Thứ Hai 14/12 · 15:43 Còn 1 việc cần làm Thứ Hai 14/12 · 15:43 Cần làm 1 Chờ người khác 0 Tin báo 0 Đã xong hôm nay 0 Việc Từ Hạn 2 nguyên liệu dưới tồn tối thiểu 2 nguyên liệu có tồn khả dụng dưới mức tối thiểu Kho – CỦA RIÊNG TÔI | XEM | [032-ops-plan-e07-plan-viec-cua-toi-1366](img/flow/032-ops-plan-e07-plan-viec-cua-toi-1366.png), [033-ops-plan-e07-plan-viec-cua-toi-390](img/flow/033-ops-plan-e07-plan-viec-cua-toi-390.png) |
| 2 | E07 OPS-PLAN: Thực đơn tuần – tuần này | 1371 ms · Trang chủ › Thực đơn & Món ăn › Thực đơn tuần Thực đơn tuần? Đã công bố Gửi phiếu đăng ký Xuất gửi khách Lịch tuần 133 cần xử lý Đổi món 0 chờ duyệt Duyệt & lịch sử ‹ Tuần 21/12 – 27/12 tuần sau › Buổi ▾ Cần xử lý · 133 ▾ ↓ FC TB 171,8% / ≤ 55% 1 suất FC vượt mục tiêu FC tuần 171,8% / mục tiêu ≤ 55% · cao nhất 171,8% (Trưa T2 21/12) – chỉ cảnh báo, vẫn gửi / duyệt được. Xem 1 suất vượt Chi tiết Buổi · lựa chọn · nhóm món T2 21/12 T3 22/12 T4 23/12 T5 24/12 T6 25/12 T7 26/12 CN 27/12 ▾ SÁNG · giá | XEM | [034-ops-plan-e07-thuc-don-tuan-nay-1366](img/flow/034-ops-plan-e07-thuc-don-tuan-nay-1366.png) |
| 3 | E07 OPS-PLAN: Thực đơn tuần › tuần sau 21–27/12 | Trang chủ › Thực đơn & Món ăn › Thực đơn tuần Thực đơn tuần? Chưa có thực đơn Công bố trước T5 24/12 Tạo thực đơn tuần Về tuần sau Lịch tuần Đổi món Duyệt & lịch sử ‹ Tuần 28/12 – 03/01 › Tuần này chưa có thực đơn chung. Bấm Tạo thực đơn tuần ở đầu trang. | XEM | [035-ops-plan-e07-thuc-don-tuan-sau-1366](img/flow/035-ops-plan-e07-thuc-don-tuan-sau-1366.png) |
| 4 | E07 OPS-PLAN: Kế hoạch sản xuất (14/12 chiều, trước giờ chốt 20:00 của ngày 15/12) | 1299 ms · Trang chủ › Sản xuất › Kế hoạch sản xuất Kế hoạch sản xuất? Hôm nay 14/12: 22 lệnh · 21 / 21 món 2 việc cần xử lý Chốt đơn 15/12 lúc 20:00 Tính lại ngày… Cần xử lý 2 7 ngày tới 7 Danh sách kế hoạch Nhật ký tự động ‹ 14/12 – 20/12 › Loại việc ▾ Ai xử lý ▾ 2 việc Ngày Việc Ai xử lý · hệ thống làm gì T2 14/12 Thiếu nguyên liệu 11 nguyên liệu chưa giữ đủ cho lệnh đã ra – lệnh vẫn chạy KS-261214 Mua hàng – Kho Đã có thẻ việc cho Mua hàng / Kho – lệnh vẫn chạy Xem thiếu T4 16/12 Thiếu nguyên liệu 24 nguyên liệu chưa giữ đủ cho lệnh đã ra – lệnh vẫn chạy KS-261216 Mua hàng – Kho Đã có thẻ v | XEM | [037-ops-plan-e07-ke-hoach-sx-1366](img/flow/037-ops-plan-e07-ke-hoach-sx-1366.png) |
| 5 | 3.Z quyền âm: dán URL 11 màn nhạy cảm không có trong menu | Tất cả bị chặn (adm-user:chặn, adm-usergroup:chặn, acc-voucher:chặn, crm-billing:chặn, scm-po:chặn, scm-today:chặn, hr-attendance:chặn, crm-contract:chặn, qc-inspection:→qc-book, log-route:chặn, int-outbound:chặn) | Đạt |  |
| 6 | OPS-PLAN 3.6 A Việc của tôi (hr-my) | 28513 ms · nút: ? / Cần làm 1 / Chờ người khác 0 / Tin báo 0 / Đã xong hôm nay 0 · Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới. Chào [UAT] Phạm Thị Dung · Thứ Hai 14/12 · 16:34 Còn 1 việc cần làm Thứ Hai 14/12 · 16:34 Cần làm 1 Chờ người khác 0 Tin báo 0 Đã xong hôm nay 0 Việc Từ Hạn 2 nguyên liệu dưới tồn tối thiểu 2 nguyên liệu có tồn khả | Đạt | [212-ops-plan-ops-plan-hr-my-1366](img/flow/212-ops-plan-ops-plan-hr-my-1366.png) |
| 7 | OPS-PLAN 3.6 B1 Thực đơn tuần (menu-menu) | 1301 ms · nút: ? / Gửi phiếu đăng ký / Xuất gửi khách / Lịch tuần 133 cần xử lý / Đổi món 0 chờ duyệt / Duyệt & lịch sử / ‹ / › / Buổi ▾ / Cần xử lý · 133 ▾ / ↓ / Xem 1 suất vượt / Chi tiết / + chọn món / [DEMO] Bò kho DEMOS4W9BOKHO / [DEMO] Cơm trắng DEMOS4W9COM · Trang chủ › Thực đơn & Món ăn › Thực đơn tuần Thực đơn tuần? Đã công bố Gửi phiếu đăng ký Xuất gửi khách Lịch tuần 133 cần xử lý Đổi món 0 chờ duyệt Duyệt & lịch sử ‹ Tuần 21/12 – 27/12 tuần sau › Buổi ▾ Cần xử lý · 133 ▾ ↓ FC TB 171,8% / ≤ 55% 1 suất FC vượt mục tiêu FC tuần 171,8% / mục tiêu ≤ 55% · cao nhất 171,8% (Trưa T2 21/12) | Đạt | [213-ops-plan-ops-plan-menu-menu-1366](img/flow/213-ops-plan-ops-plan-menu-menu-1366.png) |
| 8 | OPS-PLAN 3.6 B2 Kế hoạch sản xuất (prod-plan) | 1426 ms · nút: ? / 2 việc cần xử lý / Tính lại ngày… / Cần xử lý 2 / 7 ngày tới 7 / Danh sách kế hoạch / Nhật ký tự động / ‹ / › / Loại việc ▾ / Ai xử lý ▾ / Xem thiếu · Trang chủ › Sản xuất › Kế hoạch sản xuất Kế hoạch sản xuất? Hôm nay 14/12: 22 lệnh · 21 / 21 món 2 việc cần xử lý Chốt đơn 15/12 lúc 20:00 Tính lại ngày… Cần xử lý 2 7 ngày tới 7 Danh sách kế hoạch Nhật ký tự động ‹ 14/12 – 20/12 › Loại việc ▾ Ai xử lý ▾ 2 việc Ngày Việc Ai xử lý · hệ thống làm gì T2 14/12 Thiếu nguyên liệu 3 nguyên liệu chưa giữ đủ cho lệnh đã ra – lệnh vẫn chạy KS-261214 Mua hàn | Đạt | [214-ops-plan-ops-plan-prod-plan-1366](img/flow/214-ops-plan-ops-plan-prod-plan-1366.png) |
| 9 | E06 Hệ thống – Job tối PurchasePlanEvening / Mrp / IngredientsTonight | Lịch Job tự chạy: PurchasePlanEvening 20:15:02 "Lập 0 · cập nhật 0 đề nghị · 0 đơn mua · nhắc gửi NCC 0"; Mrp 20:30:10 Skipped "Kế hoạch KS-261215 đã ở trạng thái Đã phát hành – không tính lại nhu cầu"; IngredientsTonight 21:00:11 "0 dòng nhu cầu, thiếu 0, 0 tin". Chạy lại tay 21:06 ($TEMP/jobbin --run): kết quả y hệt; PurchasePlanEvening phát tin PURCHASE_DUE_NO_ORDER + SHORTAGE_MRP nhưng 0 người nhận liên kết bot. Kế hoạch 15/12 có món (30 lệnh: 25 lệnh từ chốt đơn + 5 lệnh bổ sung đơn phát sinh) → không có tin MENU_MISSING (không áp dụng). Bảng MaterialRequirement của KS-261214 / KS-261215  | ĐẠT (có vấn đề) |  |
| 10 | E07 OPS-PLAN – Kế hoạch sản xuất 15/12 (tối) | KS-261215 do job LockOrders tự lập 20:00:28 và tự phát hành 20:00:30 – không giữ ngày nào. "Cần xử lý 3": 14/12 thiếu 3 NL, 15/12 "20 nguyên liệu chưa giữ đủ cho lệnh đã ra – lệnh vẫn chạy", 16/12 thiếu 24 NL – đều "Đã có thẻ việc cho Mua hàng / Kho". Mở 1,7 s. Việc của tôi OPS-PLAN chỉ 1 thẻ (2 NL dưới tồn tối thiểu – Kho), không có thẻ kế hoạch (đúng – kế hoạch đã ra). | ĐẠT | [289-ops-plan-e07-toi-ke-hoach-sx-15-1366](img/flow/289-ops-plan-e07-toi-ke-hoach-sx-15-1366.png), [290-ops-plan-e07-toi-ke-hoach-sx-15-390](img/flow/290-ops-plan-e07-toi-ke-hoach-sx-15-390.png), [291-ops-plan-e07-toi-viec-cua-toi-1366](img/flow/291-ops-plan-e07-toi-viec-cua-toi-1366.png) |
| 11 | E07 COO – Việc của tôi (tối) | Không có thẻ "Chưa có kế hoạch" (đúng – KS-261215 đã phát hành). Dải "Không còn yêu cầu chờ duyệt Sửa số sau giờ chốt". Cần làm 4: duyệt 3 phiếu mua (1 phiếu giao 12/12 đã quá ngày – COO3-E09-2), quyết định tạm giữ Quýt PN-261212-0033, duyệt công thức Chả rim mắm MON-0423-V2; bảng tiến độ đội suất 15/12. Chuông: 4 yêu cầu chờ duyệt (2 quá hạn), 419 hậu kiểm QA, khay thiếu 14.092, 140 ca thiếu người. Mở 2,5 s. | ĐẠT | [293-coo-e07-toi-viec-cua-toi--1366](img/flow/293-coo-e07-toi-viec-cua-toi--1366.png), [294-coo-e07-toi-chuong-1366](img/flow/294-coo-e07-toi-chuong-1366.png) |
| 12 | E07 OPS-SCM – Việc của tôi (thiếu NL ngày mai) | Thẻ đầu "Ngày 15/12 thiếu 7 nguyên liệu sau giờ chốt – NCC Gạo Nhật 633,12 kg, Chuối 403,7 kg, Nem rán 199,46 Cái, Tôm size 180 182,34 kg – dùng tồn / thay thế hoặc mua ngoài"; 2 thẻ công thức đổi (Nem rán V3, Thạch V2); 9 thẻ gọi NCC xác nhận đơn giao 15/12 (đã gộp PO cùng NCC). Mở 2,7 s. | ĐẠT (có vấn đề) | [295-ops-scm-e07-toi-viec-cua-toi--1366](img/flow/295-ops-scm-e07-toi-viec-cua-toi--1366.png), [296-ops-scm-e07-toi-chuong-1366](img/flow/296-ops-scm-e07-toi-chuong-1366.png) |

## Vấn đề của vai (0)

Không có.
