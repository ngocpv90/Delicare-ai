# UAT-FULL-3 – SAL-CS (uat.sal-cs) – 14/12/2026

**Kết luận vai:** Đạt – E21 đóng phản ánh 4 bước; Việc của tôi xếp sai thứ tự

## Quét màn (3.Z)

- Đăng nhập form thật: 1344 ms
- Menu: 11 màn; mở chậm > 3 s: không có; bị chặn dù có trên menu: không có; chữ kỹ thuật (bộ lọc nhanh): không có.
- Trang đầu / Việc của tôi (1366 · 820 · 390): [001-sal-cs-viec-cua-toi-1366](img/sal-cs/001-sal-cs-viec-cua-toi-1366.png), [002-sal-cs-viec-cua-toi-820](img/sal-cs/002-sal-cs-viec-cua-toi-820.png), [003-sal-cs-viec-cua-toi-390](img/sal-cs/003-sal-cs-viec-cua-toi-390.png) – chuông 2.

| Màn | Giờ mở (ms) | Ảnh |
|---|---|---|
| Việc của tôi (hr-my) | 1448 | [004-sal-cs-hr-my-1366](img/sal-cs/004-sal-cs-hr-my-1366.png) |
| Phê duyệt (wf-inbox) | 1157 | [005-sal-cs-wf-inbox-1366](img/sal-cs/005-sal-cs-wf-inbox-1366.png) |
| Khách hàng (crm-customer) | 1181 | [006-sal-cs-crm-customer-1366](img/sal-cs/006-sal-cs-crm-customer-1366.png) |
| Đơn hàng theo ngày (crm-order) | 1449 | [007-sal-cs-crm-order-1366](img/sal-cs/007-sal-cs-crm-order-1366.png) |
| Đối soát suất ăn (crm-reconciliation) | 1196 | [008-sal-cs-crm-reconciliation-1366](img/sal-cs/008-sal-cs-crm-reconciliation-1366.png) |
| Phản ánh khách hàng (log-complaint) | 1390 | [009-sal-cs-log-complaint-1366](img/sal-cs/009-sal-cs-log-complaint-1366.png) |
| Thực đơn tuần (menu-menu) | 1298 | [010-sal-cs-menu-menu-1366](img/sal-cs/010-sal-cs-menu-menu-1366.png) |
| Món ăn (menu-dish) | 1804 | [011-sal-cs-menu-dish-1366](img/sal-cs/011-sal-cs-menu-dish-1366.png) |
| Sổ giao hàng (log-execution) | 1214 | [012-sal-cs-log-execution-1366](img/sal-cs/012-sal-cs-log-execution-1366.png) |
| Kho tri thức (knowledge) | 1165 | [013-sal-cs-knowledge-1366](img/sal-cs/013-sal-cs-knowledge-1366.png) |
| Hướng dẫn sử dụng (user-guide) | 1133 | [014-sal-cs-user-guide-1366](img/sal-cs/014-sal-cs-user-guide-1366.png) |

## Các bước đã chạy

| # | Bước | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|
| 1 | E20→E21 – Bàn giao thiếu 2 suất tự sinh phản ánh PA-261214-0029 (SGC Cổ Loa, hạn 24 giờ) | Có trong danh sách Phản ánh của OPS-POS, trạng thái Mới | Đạt | [e21-phan-anh-pos](img/flow/169-ops-pos-e21-phan-anh-pos-1366.png) |
| 2 | E21 SAL-CS – Xử lý PA-261214-0029: Mới → Đang xử lý → Đã xử lý → Đóng (mỗi bước bắt ghi nội dung) | Thông báo "Đã cập nhật phản ánh" ×3, trạng thái Đóng | Đạt | [e21-cs-chi-tiet](img/flow/171-sal-cs-e21-cs-chi-tiet-1366.png), [e21-cs-xong](img/flow/173-sal-cs-e21-cs-xong-1366.png) |
| 3 | 3.Z quyền âm: dán URL 14 màn nhạy cảm không có trong menu | Tất cả bị chặn (adm-user:chặn, adm-usergroup:chặn, acc-voucher:chặn, crm-billing:chặn, scm-po:chặn, scm-purchase:chặn, scm-today:chặn, prod-kitchen-today:chặn, dash-exec:chặn, hr-attendance:chặn, crm-contract:chặn, qc-inspection:chặn, log-route:chặn, int-outbound:chặn) | Đạt |  |
| 4 | SAL-CS 3.16 B2 Đơn khách lẻ (sal-retail-order) | 1489 ms · BỊ CHẶN · nút: ? · Trang chủ › Bán lẻ › Đơn khách lẻ Đơn khách lẻ? Đơn khách lẻ Tài khoản chưa được cấp quyền truy cập màn hình này Nhóm quyền của anh/chị chưa được cấp mục «Đơn khách lẻ». Liên hệ quản trị hệ thống để được cấp quyền. | KHÔNG ĐẠT | [271-sal-cs-sal-cs-sal-retail-order-1366](img/flow/271-sal-cs-sal-cs-sal-retail-order-1366.png) |

## Vấn đề của vai (0)

Không có.
