# UAT-FULL-3 – OPS-POS (uat.ops-pos) – 14/12/2026

**Kết luận vai:** Một phần – Phản ánh thấy PA tự sinh; Đối soát trống (chưa có đơn Đã giao)

## Quét màn (3.Z)

- Đăng nhập form thật: 1252 ms
- Menu: 13 màn; mở chậm > 3 s: không có; bị chặn dù có trên menu: không có; chữ kỹ thuật (bộ lọc nhanh): không có.
- Trang đầu / Việc của tôi (1366 · 820 · 390): [001-ops-pos-viec-cua-toi-1366](img/ops-pos/001-ops-pos-viec-cua-toi-1366.png), [002-ops-pos-viec-cua-toi-820](img/ops-pos/002-ops-pos-viec-cua-toi-820.png), [003-ops-pos-viec-cua-toi-390](img/ops-pos/003-ops-pos-viec-cua-toi-390.png) – chuông 2.

| Màn | Giờ mở (ms) | Ảnh |
|---|---|---|
| Việc của tôi (hr-my) | 1331 | [004-ops-pos-hr-my-1366](img/ops-pos/004-ops-pos-hr-my-1366.png) |
| Phê duyệt (wf-inbox) | 1192 | [005-ops-pos-wf-inbox-1366](img/ops-pos/005-ops-pos-wf-inbox-1366.png) |
| Khách hàng (crm-customer) | 1129 | [006-ops-pos-crm-customer-1366](img/ops-pos/006-ops-pos-crm-customer-1366.png) |
| Đăng ký suất tuần (crm-order-week) | 1157 | [007-ops-pos-crm-order-week-1366](img/ops-pos/007-ops-pos-crm-order-week-1366.png) |
| Đơn hàng theo ngày (crm-order) | 1112 | [008-ops-pos-crm-order-1366](img/ops-pos/008-ops-pos-crm-order-1366.png) |
| Đối soát suất ăn (crm-reconciliation) | 1224 | [009-ops-pos-crm-reconciliation-1366](img/ops-pos/009-ops-pos-crm-reconciliation-1366.png) |
| Phản ánh khách hàng (log-complaint) | 1067 | [010-ops-pos-log-complaint-1366](img/ops-pos/010-ops-pos-log-complaint-1366.png) |
| Thực đơn tuần (menu-menu) | 1185 | [011-ops-pos-menu-menu-1366](img/ops-pos/011-ops-pos-menu-menu-1366.png) |
| Sổ giao hàng (log-execution) | 1325 | [012-ops-pos-log-execution-1366](img/ops-pos/012-ops-pos-log-execution-1366.png) |
| Khay hộp theo khách (log-packaging-ledger) | 1115 | [013-ops-pos-log-packaging-ledger-1366](img/ops-pos/013-ops-pos-log-packaging-ledger-1366.png) |
| Loại hộp / khay (log-packaging-type) | 1044 | [014-ops-pos-log-packaging-type-1366](img/ops-pos/014-ops-pos-log-packaging-type-1366.png) |
| Kho tri thức (knowledge) | 1083 | [015-ops-pos-knowledge-1366](img/ops-pos/015-ops-pos-knowledge-1366.png) |
| Hướng dẫn sử dụng (user-guide) | 1103 | [016-ops-pos-user-guide-1366](img/ops-pos/016-ops-pos-user-guide-1366.png) |

## Các bước đã chạy

| # | Bước | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|
| 1 | E20 OPS-POS: Việc của tôi (16:10) | Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới. Chào [UAT] Ngô Thị Lan · Thứ Hai 14/12 · 16:05 Còn 6 việc cần làm Thứ Hai 14/12 · 16:05 Cần làm 6 Chờ người khác 0 Tin báo 0 Đã xong hôm nay 0 Việc Từ Hạn Còn 80 phản ánh mới chưa ai nhận PA-261213-0037 – [DEMO] Khách toàn luồng DEMOK5PZZI, PA-261213-0039 – [DEMO] Khách toàn luồng DEMOKJZSVU, PA-261214-0001 – [DEMO] Khách toàn luồng DEMOKKVA13 … Phản ánh Khách hàng 22:15 Mở Phản ánh Phản ánh mới PA-261213-0027  | XEM | [144-ops-pos-e20-pos-viec-cua-toi-1366](img/flow/144-ops-pos-e20-pos-viec-cua-toi-1366.png), [145-ops-pos-e20-pos-viec-cua-toi-390](img/flow/145-ops-pos-e20-pos-viec-cua-toi-390.png) |
| 2 | E20 – Đối soát suất (OPS-POS) kỳ 08–14/12 | Trống "Chưa có đơn giao trong kỳ": đơn chỉ chuyển Đã giao khi mọi ca của đơn giao xong; chuyến Trưa/Tối do tài xế không có tài khoản uat.* → chưa đối soát được. 93 đơn 08–13/12 vẫn "Đã khóa". | CHƯA CHẠY ĐƯỢC – chưa có đơn Đã giao | [e20-doi-soat-pos-sau](img/flow/167-ops-pos-e20-doi-soat-pos-sau-1366.png) |
| 3 | 3.Z quyền âm: dán URL 14 màn nhạy cảm không có trong menu | Tất cả bị chặn (adm-user:chặn, adm-usergroup:chặn, acc-voucher:chặn, crm-billing:chặn, scm-po:chặn, scm-purchase:chặn, scm-today:chặn, prod-kitchen-today:chặn, dash-exec:chặn, hr-attendance:chặn, crm-contract:chặn, qc-inspection:chặn, log-route:chặn, int-outbound:chặn) | Đạt |  |
| 4 | OPS-POS 3.8 A Việc của tôi (hr-my) | 1662 ms · nút: ? / Cần làm 6 / Chờ người khác 0 / Tin báo 0 / Đã xong hôm nay 0 / Mở Phản ánh / Xem / Nhận xử lý · Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới. Chào [UAT] Ngô Thị Lan · Thứ Hai 14/12 · 16:36 Còn 6 việc cần làm Thứ Hai 14/12 · 16:36 Cần làm 6 Chờ người khác 0 Tin báo 0 Đã xong hôm nay 0 Việc Từ Hạn Còn 80 phản ánh mới chưa ai nhận PA-261213-0037 – [DEMO] Kh | Đạt | [249-ops-pos-ops-pos-hr-my-390](img/flow/249-ops-pos-ops-pos-hr-my-390.png) |
| 5 | OPS-POS 3.8 B1 Theo dõi giao hàng (log-execution) | 1433 ms · nút: ? / Chuyến / Sổ giao nhận / Bản đồ / ‹ / › / Ca ▾ / Trạng thái ▾ · Trang chủ › Đóng gói & Giao hàng › Sổ giao hàng Sổ giao hàng? Chuyến Sổ giao nhận Bản đồ ‹ 14/12 – 20/12 › Ca ▾ Trạng thái ▾ 4 chuyến Ngày Chuyến Ca Xe Tài xế Điểm Nhiệt độ xuất bến Trạng thái 14/12 CX-261214-XE00107-01 Trưa 30B-09031 Cao Đình Nghĩa 0/3 66 °C Đang giao 14/12 CX-261214-XE00111-01 Sáng 30M-67145 [UAT] Đỗ Văn Khánh 17/17 65 °C Hoàn thành 14/12 CX-261214-XE00107-02 Tối 30B-09031 Nguyễ | Đạt | [250-ops-pos-ops-pos-log-execution-390](img/flow/250-ops-pos-ops-pos-log-execution-390.png) |
| 6 | OPS-POS 3.8 B2 Đối soát (crm-reconciliation) | 1396 ms · nút: ? / 7 ngày / 30 ngày / Tháng này / ‹ / › / Xuất Excel / Xác nhận 0 đơn khớp số / 0 ① Chờ xác nhận Điểm phát / bot "Đã phục vụ đủ" / 0 ② Có chênh lệch Nhận ≠ đặt hoặc lỗi Delicare – kiểm, chọn lý do / 0 ③ Chờ chốt Kế toán chốt · khớp số tự chốt sau 24 giờ / Theo số đặt 0 0 suất · 0 đơn / Đã chốt 0 – · vào bảng kê / Chờ chốt 0 0 đơn đã xác nhận / Còn treo 0 0 đơn chưa xác nhận / Chờ xác nhận 0 / Có chênh lệch 0 / Chờ chốt 0 / Đã chốt 0 / Tất cả 0 · Trang chủ › Kinh doanh › Đối soát suất ăn Đối soát suất ăn? 7 ngày 30 ngày Tháng này ‹ 08/12 – 14/12/2026 › Tất cả khách hàng [DEMO] K | Đạt | [251-ops-pos-ops-pos-crm-reconciliation-390](img/flow/251-ops-pos-ops-pos-crm-reconciliation-390.png) |

## Vấn đề của vai (0)

Không có.
