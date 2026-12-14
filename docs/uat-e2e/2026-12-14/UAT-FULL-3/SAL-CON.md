# UAT-FULL-3 – SAL-CON (uat.sal-con) – 14/12/2026

**Kết luận vai:** Đạt (có vấn đề) – E01 tạo khách + HĐ + gửi duyệt; số bàn 11 số bị từ chối; dán URL Phê duyệt vẫn mở (G3-QY-1)

## Quét màn (3.Z)

- Đăng nhập form thật: 1272 ms
- Menu: 16 màn; mở chậm > 3 s: không có; bị chặn dù có trên menu: không có; chữ kỹ thuật (bộ lọc nhanh): không có.
- Trang đầu / Việc của tôi (1366 · 820 · 390): [001-sal-con-viec-cua-toi-1366](img/sal-con/001-sal-con-viec-cua-toi-1366.png), [002-sal-con-viec-cua-toi-820](img/sal-con/002-sal-con-viec-cua-toi-820.png), [003-sal-con-viec-cua-toi-390](img/sal-con/003-sal-con-viec-cua-toi-390.png) – chuông 1.

| Màn | Giờ mở (ms) | Ảnh |
|---|---|---|
| Việc của tôi (hr-my) | 1246 | [004-sal-con-hr-my-1366](img/sal-con/004-sal-con-hr-my-1366.png) |
| Khách hàng (crm-customer) | 1168 | [005-sal-con-crm-customer-1366](img/sal-con/005-sal-con-crm-customer-1366.png) |
| Hợp đồng (crm-contract) | 1161 | [006-sal-con-crm-contract-1366](img/sal-con/006-sal-con-crm-contract-1366.png) |
| Đăng ký suất tuần (crm-order-week) | 1378 | [007-sal-con-crm-order-week-1366](img/sal-con/007-sal-con-crm-order-week-1366.png) |
| Đơn hàng theo ngày (crm-order) | 1262 | [008-sal-con-crm-order-1366](img/sal-con/008-sal-con-crm-order-1366.png) |
| Đối soát suất ăn (crm-reconciliation) | 1599 | [009-sal-con-crm-reconciliation-1366](img/sal-con/009-sal-con-crm-reconciliation-1366.png) |
| Phản ánh khách hàng (log-complaint) | 1574 | [010-sal-con-log-complaint-1366](img/sal-con/010-sal-con-log-complaint-1366.png) |
| Bảng kê thanh toán (crm-billing) | 1194 | [011-sal-con-crm-billing-1366](img/sal-con/011-sal-con-crm-billing-1366.png) |
| Thực đơn tuần (menu-menu) | 1330 | [012-sal-con-menu-menu-1366](img/sal-con/012-sal-con-menu-menu-1366.png) |
| Món ăn (menu-dish) | 1204 | [013-sal-con-menu-dish-1366](img/sal-con/013-sal-con-menu-dish-1366.png) |
| Giao hàng hôm nay (log-route) | 1279 | [014-sal-con-log-route-1366](img/sal-con/014-sal-con-log-route-1366.png) |
| Sổ giao hàng (log-execution) | 1196 | [015-sal-con-log-execution-1366](img/sal-con/015-sal-con-log-execution-1366.png) |
| Khay hộp theo khách (log-packaging-ledger) | 1161 | [016-sal-con-log-packaging-ledger-1366](img/sal-con/016-sal-con-log-packaging-ledger-1366.png) |
| Loại hộp / khay (log-packaging-type) | 1218 | [017-sal-con-log-packaging-type-1366](img/sal-con/017-sal-con-log-packaging-type-1366.png) |
| Kho tri thức (knowledge) | 1190 | [018-sal-con-knowledge-1366](img/sal-con/018-sal-con-knowledge-1366.png) |
| Hướng dẫn sử dụng (user-guide) | 1188 | [019-sal-con-user-guide-1366](img/sal-con/019-sal-con-user-guide-1366.png) |

## Các bước đã chạy

| # | Bước | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|
| 1 | E01 SAL-CON: Khách hàng › Thêm khách hàng › Doanh nghiệp – [UAT-E2E] Thử Luồng 3 + điểm giao Nhà ăn A (10:30–11:15) | Mã khách chỉ đọc "(tự sinh khi lưu)"; ô Ngành / Quy mô / Nguồn là ô chọn; có "Thêm điểm giao ngay" | Đạt | [001-sal-con-e01-khach-moi-form-1366](img/flow/001-sal-con-e01-khach-moi-form-1366.png) |
| 2 | E01 SAL-CON: bấm Tạo mới khách | · #/quan-tri/crm-customer | KHÔNG ĐẠT – số bàn 11 số bị từ chối (SALCON3-E01-1), đổi số di động thì tạo được | [002-sal-con-e01-khach-moi-sau-tao-1366](img/flow/002-sal-con-e01-khach-moi-sau-tao-1366.png) |
| 3 | E01 SAL-CON: Điện thoại công ty số bàn Hà Nội 024 3888 8888 (11 số) | Không lưu được, báo "Số điện thoại: 0 + 9 số hoặc +84 + 9 số" – số máy bàn 024 + 8 số không nhập được | XEM | [003-sal-con-e01-sdt-ban-bi-chan-1366](img/flow/003-sal-con-e01-sdt-ban-bi-chan-1366.png) |
| 4 | E01 SAL-CON: đổi điện thoại sang 0988 777 666 → Tạo mới | Đã tạo khách hàng – mã KHB-00343 · 1 liên hệ chính · 1 điểm giao DP-00262 · #/quan-tri/crm-customer | Đạt | [004-sal-con-e01-khach-moi-sau-tao-1366](img/flow/004-sal-con-e01-khach-moi-sau-tao-1366.png) |
| 5 | E01 SAL-CON: Hợp đồng › Tạo hợp đồng – khách [UAT-E2E] Thử Luồng 3 (vừa tạo), hiệu lực 15/12/2026–31/12/2027, Trưa 35.000 + Tối 32.000 | Ô khách 32 mục, có khách mới; loại suất: — Chọn loại suất —, Sáng (SANG), Trưa (TRUA), Tối (TOI), Đêm (DEM) | Đạt | [005-sal-con-e01-hd-form-1366](img/flow/005-sal-con-e01-hd-form-1366.png) |
| 6 | E01 SAL-CON: bấm Tạo hợp đồng | Đã tạo hợp đồng HD-261214-016 (Nháp) · #/quan-tri/crm-contract | Đạt | [006-sal-con-e01-hd-sau-tao-1366](img/flow/006-sal-con-e01-hd-sau-tao-1366.png) |
| 7 | E01 SAL-CON: Gửi duyệt HD-261214-016 | Đã gửi duyệt hợp đồng HD-261214-016 · dòng: HD-261214-016 [UAT] HĐ suất ăn UAT-FULL-3 Thử Luồng 3 [UAT-E2E] Thử Luồng 3 từ 15/12/2026 đến 31/12/2027 Trưa, Tối Chờ duyệt · nút trên dòng: ⋯// | Đạt | [007-sal-con-e01-gui-duyet-1366](img/flow/007-sal-con-e01-gui-duyet-1366.png) |
| 8 | E02 SAL-CON: chuông sau khi CEO duyệt | {"n":"1","t":"Cảnh báo & công việc Tất cả Kết quả yêu cầu của bạn 1 yêu cầu bạn gửi đã được duyệt / từ chối trong 24 giờ Xử lý →","shots":["012-sal-con-chuong-1366.png"]} | Đạt | [013-sal-con-e02-salcon-chuong-1366](img/flow/013-sal-con-e02-salcon-chuong-1366.png) |
| 9 | 3.Z quyền âm: dán URL 12 màn nhạy cảm không có trong menu | MỞ ĐƯỢC: wf-inbox ("Phê duyệt?") | KHÔNG ĐẠT |  |
| 10 | SAL-CON 3.14 B1 Hợp đồng (crm-contract) | 1325 ms · nút: ? / Quét hợp đồng hết hạn / Xuất CSV / Tạo hợp đồng / ⋯ / Tất cả 104 / Chờ duyệt 0 / Nháp 1 / Sắp hết hạn 0 / Trạng thái ▾ / Khách hàng ▾ / Thời hạn ▾ / Thanh lý / ‹ / 1 / 2 / 6 / › · Trang chủ › Kinh doanh › Hợp đồng Hợp đồng? Quét hợp đồng hết hạn Xuất CSV Tạo hợp đồng ⋯ Tất cả 104 Chờ duyệt 0 Nháp 1 Sắp hết hạn 0 Trạng thái ▾ Khách hàng ▾ Thời hạn ▾ 104 hợp đồng Số hợp đồng Khách hàng Hiệu lực Loại suất Trạng thái HD-261214-016 [UAT] HĐ suất ăn UAT-FULL-3 Thử Luồng 3 [UAT-E2E] Thử Luồng 3 từ 15/12/2026 đến 31/12/2027 Trưa, Tối Hiệu lực Thanh lý HD-261214-015 [DEMO] HĐ suất ă | Đạt | [257-sal-con-sal-con-crm-contract-1366](img/flow/257-sal-con-sal-con-crm-contract-1366.png) |
| 11 | SAL-CON 3.14 B2 Đơn hàng tuần (crm-order-week) | 1328 ms · nút: ? / Gửi khách 20 điểm giao / Tải phiếu gửi khách / Tải phiếu khách gửi lại / Chưa có số 17 / Chưa gửi 20 / Khách sửa số 0 / Chờ khách 0 / Đã xác nhận 3 / Tất cả 40 / ‹ / › / Khách hàng ▾ / Buổi ▾ / Nhập số / Sửa / Gửi khách / Mở tất cả / Thu gọn · Trang chủ › Kinh doanh › Đăng ký suất tuần Đăng ký suất tuần? Chốt tuần sau 4 ngày 3 giờ Gửi khách 20 điểm giao Tải phiếu gửi khách Tải phiếu khách gửi lại Chưa có số 17 Chưa gửi 20 Khách sửa số 0 Chờ khách 0 Đã xác nhận 3 Tất cả 40 ‹ Tuần 21/12 – 27/12/2026 tuần sau › Khách hàng ▾ Buổi ▾ 97.752 suất tuần Khách hàng / điểm giao T2 21/1 | Đạt | [258-sal-con-sal-con-crm-order-week-1366](img/flow/258-sal-con-sal-con-crm-order-week-1366.png) |
| 12 | SAL-CON 3.14 B3 Đối soát (crm-reconciliation) | 1415 ms · nút: ? / 7 ngày / 30 ngày / Tháng này / ‹ / › / Bảng kê tháng / Xuất Excel / Theo số đặt 0 0 suất · 0 đơn / Đã chốt 0 – · vào bảng kê / Chờ chốt 0 0 đơn đã xác nhận / Còn treo 0 0 đơn chưa xác nhận / 0 ① Chờ xác nhận Điểm phát / bot "Đã phục vụ đủ" / 0 ② Có chênh lệch Nhận ≠ đặt hoặc lỗi Delicare – kiểm, chọn lý do / 0 ③ Chờ chốt Kế toán chốt · khớp số tự chốt sau 24 giờ / Chờ xác nhận 0 / Có chênh lệch 0 / Chờ chốt 0 / Đã chốt 0 / Tất cả 0 · Trang chủ › Kinh doanh › Đối soát suất ăn Đối soát suất ăn? 7 ngày 30 ngày Tháng này ‹ 08/12 – 14/12/2026 › Tất cả khách hàng [DEMO] Khách toàn | Đạt | [259-sal-con-sal-con-crm-reconciliation-1366](img/flow/259-sal-con-sal-con-crm-reconciliation-1366.png) |

## Vấn đề của vai (0)

Không có.
