# UAT-FULL-3 – SAL-HEAD (uat.sal-head) – 14/12/2026

**Kết luận vai:** Đạt – E05 duyệt Đơn phát sinh sau chốt có cảnh báo (bắt tích đã xem); quét màn + quyền âm đạt

## Quét màn (3.Z)

- Đăng nhập form thật: 1308 ms
- Menu: 19 màn; mở chậm > 3 s: không có; bị chặn dù có trên menu: không có; chữ kỹ thuật (bộ lọc nhanh): không có.
- Trang đầu / Việc của tôi (1366 · 820 · 390): [001-sal-head-viec-cua-toi-1366](img/sal-head/001-sal-head-viec-cua-toi-1366.png), [002-sal-head-viec-cua-toi-820](img/sal-head/002-sal-head-viec-cua-toi-820.png), [003-sal-head-viec-cua-toi-390](img/sal-head/003-sal-head-viec-cua-toi-390.png) – chuông 2.

| Màn | Giờ mở (ms) | Ảnh |
|---|---|---|
| Việc của tôi (hr-my) | 1652 | [004-sal-head-hr-my-1366](img/sal-head/004-sal-head-hr-my-1366.png) |
| Bảng điều hành (dash-exec) | 1439 | [005-sal-head-dash-exec-1366](img/sal-head/005-sal-head-dash-exec-1366.png) |
| Phê duyệt (wf-inbox) | 1136 | [006-sal-head-wf-inbox-1366](img/sal-head/006-sal-head-wf-inbox-1366.png) |
| Trung tâm Agent (ai-agents) | 1488 | [007-sal-head-ai-agents-1366](img/sal-head/007-sal-head-ai-agents-1366.png) |
| Khách hàng (crm-customer) | 1179 | [008-sal-head-crm-customer-1366](img/sal-head/008-sal-head-crm-customer-1366.png) |
| Hợp đồng (crm-contract) | 1120 | [009-sal-head-crm-contract-1366](img/sal-head/009-sal-head-crm-contract-1366.png) |
| Đăng ký suất tuần (crm-order-week) | 1241 | [010-sal-head-crm-order-week-1366](img/sal-head/010-sal-head-crm-order-week-1366.png) |
| Đơn hàng theo ngày (crm-order) | 1241 | [011-sal-head-crm-order-1366](img/sal-head/011-sal-head-crm-order-1366.png) |
| Đối soát suất ăn (crm-reconciliation) | 1218 | [012-sal-head-crm-reconciliation-1366](img/sal-head/012-sal-head-crm-reconciliation-1366.png) |
| Phản ánh khách hàng (log-complaint) | 1629 | [013-sal-head-log-complaint-1366](img/sal-head/013-sal-head-log-complaint-1366.png) |
| Bảng kê thanh toán (crm-billing) | 1837 | [014-sal-head-crm-billing-1366](img/sal-head/014-sal-head-crm-billing-1366.png) |
| Thực đơn tuần (menu-menu) | 1767 | [015-sal-head-menu-menu-1366](img/sal-head/015-sal-head-menu-menu-1366.png) |
| Món ăn (menu-dish) | 1283 | [016-sal-head-menu-dish-1366](img/sal-head/016-sal-head-menu-dish-1366.png) |
| Giao hàng hôm nay (log-route) | 1360 | [017-sal-head-log-route-1366](img/sal-head/017-sal-head-log-route-1366.png) |
| Sổ giao hàng (log-execution) | 1876 | [018-sal-head-log-execution-1366](img/sal-head/018-sal-head-log-execution-1366.png) |
| Khay hộp theo khách (log-packaging-ledger) | 1665 | [019-sal-head-log-packaging-ledger-1366](img/sal-head/019-sal-head-log-packaging-ledger-1366.png) |
| Loại hộp / khay (log-packaging-type) | 1401 | [020-sal-head-log-packaging-type-1366](img/sal-head/020-sal-head-log-packaging-type-1366.png) |
| Kho tri thức (knowledge) | 1343 | [021-sal-head-knowledge-1366](img/sal-head/021-sal-head-knowledge-1366.png) |
| Hướng dẫn sử dụng (user-guide) | 1181 | [022-sal-head-user-guide-1366](img/sal-head/022-sal-head-user-guide-1366.png) |

## Các bước đã chạy

| # | Bước | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|
| 1 | 3.Z quyền âm: dán URL 10 màn nhạy cảm không có trong menu | Tất cả bị chặn (adm-user:chặn, adm-usergroup:chặn, acc-voucher:chặn, scm-po:chặn, scm-purchase:chặn, scm-today:chặn, prod-kitchen-today:chặn, hr-attendance:chặn, qc-inspection:chặn, int-outbound:chặn) | Đạt |  |
| 2 | SAL-HEAD 3.15 A Việc của tôi (hr-my) | 1851 ms · nút: ? / Cần làm 6 / Chờ người khác 0 / Tin báo 0 / Đã xong hôm nay 0 / Mở Phản ánh / Xem / Nhận xử lý · Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới. Chào [UAT] Mai Thị Quỳnh · Thứ Hai 14/12 · 16:35 Đội kinh doanh: theo dõi trước 20:00 Suất ngày mai, Thứ Ba 15/12 · sửa số sau 20:00 phải qua bạn duyệt 3:25 còn lại Cần làm 6 Chờ người khác 0 Tin báo 0 Đã xong hôm | Đạt | [231-sal-head-sal-head-hr-my-1366](img/flow/231-sal-head-sal-head-hr-my-1366.png) |
| 3 | SAL-HEAD 3.15 B1 Phê duyệt (wf-inbox) | 1532 ms · nút: ? / Chờ tôi duyệt (0) / Tôi đã gửi (0) / Tôi đã duyệt / Tất cả 0 · Trang chủ › Điều hành › Phê duyệt Phê duyệt? Duyệt ngay trên dòng, chọn nhiều để duyệt một lần. Bấm "Xem chi tiết" khi cần đọc kỹ · [UAT] Mai Thị Quỳnh · cập nhật 16:35 Chờ tôi duyệt 0 Quá hạn 0 Hết hạn trong 8 giờ 0 Tôi gửi đang chờ 0 Chờ tôi duyệt (0) Tôi đã gửi (0) Tôi đã duyệt Tất cả 0 Không còn yêu cầu nào chờ bạn duyệt | Đạt | [232-sal-head-sal-head-wf-inbox-1366](img/flow/232-sal-head-sal-head-wf-inbox-1366.png) |
| 4 | SAL-HEAD 3.15 B3 Khách hàng 360 (crm-customer) | 1264 ms · nút: ? / Xuất CSV / Xuất Excel / Thêm khách hàng / Tất cả 113 / Sắp hết hợp đồng 0 / Chưa có hợp đồng hiệu lực 1 / Thiếu mã số thuế 11 / Trạng thái ▾ / Loại khách ▾ / Điểm giao ▾ / ‹ / 1 / 2 / 6 / › · Trang chủ › Kinh doanh › Khách hàng Khách hàng? Xuất CSV Xuất Excel Thêm khách hàng Tất cả 113 Sắp hết hợp đồng 0 Chưa có hợp đồng hiệu lực 1 Thiếu mã số thuế 11 Trạng thái ▾ Loại khách ▾ Điểm giao ▾ 113 khách hàng Mã ▲ Khách hàng Loại Hợp đồng hiệu lực Điểm giao Suất TB / ngày (7 ngày) Trạng thái KH00001 Vin Ocean Park 1 Vincons – Vinhomes Ocean Park 1 Doanh nghiệp HD-261126-001 đến 30 | Đạt | [233-sal-head-sal-head-crm-customer-1366](img/flow/233-sal-head-sal-head-crm-customer-1366.png) |
| 5 | SAL-HEAD 3.15 B4 Phản ánh (log-complaint) | 1527 ms · nút: ? / Tạo phản ánh / Tất cả 177 / Mới 85 / Đang xử lý 1 / Quá hạn 66 / Trạng thái ▾ / Mức độ ▾ / Phân loại ▾ / Kênh tiếp nhận ▾ / Khách hàng ▾ / → Đang xử lý / Tạo đơn bù / ‹ / 1 / 2 / 9 / › · Trang chủ › Kinh doanh › Phản ánh khách hàng Phản ánh khách hàng? Tạo phản ánh Tất cả 177 Mới 85 Đang xử lý 1 Quá hạn 66 Trạng thái ▾ Mức độ ▾ Phân loại ▾ Kênh tiếp nhận ▾ Khách hàng ▾ 177 phản ánh Số phản ánh Khách hàng Phân loại Mức độ Tiếp nhận ▼ Hạn xử lý Trạng thái PA-261214-0029 SGC Cổ Loa Bàn giao GH-261214-0006 (chuyến CX-261214-XE00111-01): khách từ chối 2 / 230 suất – Khách trả lại | Đạt | [234-sal-head-sal-head-log-complaint-1366](img/flow/234-sal-head-sal-head-log-complaint-1366.png) |

## Vấn đề của vai (0)

Không có.
