# UAT-FULL-3 – SAL-SALES (uat.sal-sales) – 14/12/2026

**Kết luận vai:** Đạt (có vấn đề) – E03 đăng ký suất 2 tuần; chép tuần trước bỏ sót ô, mất ô chưa lưu; dán URL Phê duyệt vẫn mở (G3-QY-1)

## Quét màn (3.Z)

- Đăng nhập form thật: 1307 ms
- Menu: 11 màn; mở chậm > 3 s: không có; bị chặn dù có trên menu: không có; chữ kỹ thuật (bộ lọc nhanh): không có.
- Trang đầu / Việc của tôi (1366 · 820 · 390): [001-sal-sales-viec-cua-toi-1366](img/sal-sales/001-sal-sales-viec-cua-toi-1366.png), [002-sal-sales-viec-cua-toi-820](img/sal-sales/002-sal-sales-viec-cua-toi-820.png), [003-sal-sales-viec-cua-toi-390](img/sal-sales/003-sal-sales-viec-cua-toi-390.png) – chuông 1.

| Màn | Giờ mở (ms) | Ảnh |
|---|---|---|
| Việc của tôi (hr-my) | 1241 | [004-sal-sales-hr-my-1366](img/sal-sales/004-sal-sales-hr-my-1366.png) |
| Khách hàng (crm-customer) | 1076 | [005-sal-sales-crm-customer-1366](img/sal-sales/005-sal-sales-crm-customer-1366.png) |
| Hợp đồng (crm-contract) | 1090 | [006-sal-sales-crm-contract-1366](img/sal-sales/006-sal-sales-crm-contract-1366.png) |
| Đăng ký suất tuần (crm-order-week) | 1183 | [007-sal-sales-crm-order-week-1366](img/sal-sales/007-sal-sales-crm-order-week-1366.png) |
| Đơn hàng theo ngày (crm-order) | 1113 | [008-sal-sales-crm-order-1366](img/sal-sales/008-sal-sales-crm-order-1366.png) |
| Đối soát suất ăn (crm-reconciliation) | 1164 | [009-sal-sales-crm-reconciliation-1366](img/sal-sales/009-sal-sales-crm-reconciliation-1366.png) |
| Phản ánh khách hàng (log-complaint) | 1079 | [010-sal-sales-log-complaint-1366](img/sal-sales/010-sal-sales-log-complaint-1366.png) |
| Bảng kê thanh toán (crm-billing) | 1101 | [011-sal-sales-crm-billing-1366](img/sal-sales/011-sal-sales-crm-billing-1366.png) |
| Thực đơn tuần (menu-menu) | 2350 | [012-sal-sales-menu-menu-1366](img/sal-sales/012-sal-sales-menu-menu-1366.png) |
| Kho tri thức (knowledge) | 1616 | [013-sal-sales-knowledge-1366](img/sal-sales/013-sal-sales-knowledge-1366.png) |
| Hướng dẫn sử dụng (user-guide) | 1567 | [014-sal-sales-user-guide-1366](img/sal-sales/014-sal-sales-user-guide-1366.png) |

## Các bước đã chạy

| # | Bước | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|
| 1 | E03 SAL-SALES: Đăng ký suất tuần (tuần này 14–20/12) – tìm khách mới [UAT-E2E] Thử Luồng 3 | 1492 ms · fw-cus / ▾ [UAT-E2E] Thử Luồng 3 · 1 điểm khách mới – – – – – – – 0 {} ‖ fw-sub / [UAT-E2E] Thử Luồng 3 – Nhà ăn A ? ? ? ? ? ? ? 0 Chưa có số Khách mới – chưa có số tuần trước Nhập số {INPUT:on:{"ows":"50185ea9-a749-4752-d6e2-08df59bcf358"} ; SPAN:?:{"owe":"18/0"} ; SPAN:?:{"owe":"18/1"} ; SPAN:?:{"owe":"18/2"} ; SPAN:?:{"owe":"18/3"} ; SPAN:?:{"owe":"18/4"} ; SPAN:?:{"owe":"18/5"} ; SPAN:?:{"owe":"18/6"} ; BUTTON:Nhập số:{"owa":"pt/18"}} | Đạt | [014-sal-sales-e03-tuan-nay-1366](img/flow/014-sal-sales-e03-tuan-nay-1366.png) |
| 2 | E03 SAL-SALES: ‹ về tuần 14–20/12 – dòng khách mới [UAT-E2E] Thử Luồng 3 | Trang chủ › Kinh doanh › Đăng ký suất tuần Đăng ký suất tuần? Đã chốt tuần · 20:00 Thứ 6 11/12 Nhập số 18 điểm khách mới Tải phiếu gửi khách Tải phiếu khách gửi lại ⋯ Chưa có số 18 Chưa gửi 0 Khách sửa số 0 Chờ khách 0 Đã xác nhận 22 Tất cả 40 ‹ Tuần ‖ fw-cus / ▾ [UAT-E2E] Thử Luồng 3 · 1 điểm khách mới – – – – – – – 0 {} ‖ fw-sub / [UAT-E2E] Thử Luồng 3 – Nhà ăn A — ? ? ? ? ? ? 0 Chưa có số Khách mới – chưa có số tuần trước Nhập số {INPUT:on:{"ows":"50185ea9-a749-4752-d6e2-08df59bcf358"} ; SPAN:?:{"owe":"18/1"} ; SPAN:?:{"owe":"18/2"} ; SPAN:?:{"owe":"18/3"} ; SPAN:?:{"owe":"18/4"} ; SPAN:?:{ | XEM | [015-sal-sales-e03-tuan-14-12-1366](img/flow/015-sal-sales-e03-tuan-14-12-1366.png) |
| 3 | E03 SAL-SALES: tuần 14–20/12 (đã chốt tuần) – ô T3 15/12 khách mới gõ 120 + Enter | Đã lưu [UAT-E2E] Thử Luồng 3 – Nhà ăn A · T3: 120 suất · ô: 120 / Số mới (không có số gợi ý) – Nháp · dòng: ▾ [UAT-E2E] Thử Luồng 3 · 1 điểm – 120 – – – – – 120 ‖ [UAT-E2E] Thử Luồng 3 – Nhà ăn A — 120 — — — — — 120 Chưa gửi Đã nhập số – chưa gửi khách Nhập số | Đạt | [017-sal-sales-e03-nhap-120-1366](img/flow/017-sal-sales-e03-nhap-120-1366.png) |
| 4 | E03 SAL-SALES: điểm Nhà ăn A – nhập Tối 15/12 = 80, và 16–19/12 Trưa 120–125 / Tối 80, T7 Trưa 60 (gõ số rồi rời ô) | Đã lưu Nháp ‖ Đã lưu Nháp · Tổng suất 0 200 200 205 200 200 60 Thành tiền 0 6.760.000 6.760.000 6.935.000 6.760.000 6.760.000 2.100.000 Mỗi ô = số suất của l | Đạt | [021-sal-sales-e03-nhap-ca-tuan-1366](img/flow/021-sal-sales-e03-nhap-ca-tuan-1366.png) |
| 5 | E03 SAL-SALES: Xác nhận điểm này (1.065 suất cả tuần, khách mới) | Đã lưu tuần: tạo 0 đơn, sửa 0 đơn, xác nhận 6 đơn, bỏ qua 0 ngày · n 14/12 – 20/12/2026 · Đã xác nhận · 1.065 suất ‹ 19 / 40 › Số theo buổi / lựa chọn Lịch sử Chép số tuần trước In phiếu Xác nhận điểm này Buổi / lựa chọn T2 14/12 Khóa T3 15/12 DH-261214-0021 Đã xác nhận T4 16/12 DH-261214-0022 Đã xác nhận T5 17/12 DH-261214-0023 Đã xác nhận T6 18/12 DH-261214-0024 | Đạt | [023-sal-sales-e03-da-xac-nhan-diem-1366](img/flow/023-sal-sales-e03-da-xac-nhan-diem-1366.png) |
| 6 | E03 SAL-SALES: tuần 21–27/12 điểm Nhà ăn A – Chép số tuần trước | Chép tuần trước: điền 4 ô trống – bấm "Lưu nháp các ô đã điền" · Tổng suất 0 120 120 125 120 0 0 Thành tiền 0 4.200.000 4.200.000 4.375.000 4.200.000 0 0 | XEM | [024-sal-sales-e03-tuan-sau-chep-1366](img/flow/024-sal-sales-e03-tuan-sau-chep-1366.png) |
| 7 | E03 SAL-SALES: tự gõ 7 ô còn thiếu (Trưa T7 120, CN 60, Tối T3–T7 80) → Lưu nháp các ô đã điền | · Tổng suất 0 80 80 80 80 200 60 Thành tiền 0 2.560.000 2.560.000 2.560.000 2.560.000 6.760 | KHÔNG ĐẠT | [026-sal-sales-e03-tuan-sau-du-1366](img/flow/026-sal-sales-e03-tuan-sau-du-1366.png) |
| 8 | E03 SAL-SALES: gõ lại Trưa T3–T6 (120/120/125/120) – tuần 21/12 đủ như tuần trước | Tổng suất 0 200 200 205 200 200 60 Thành tiền 0 6.760.000 6.760.000 6.935.000 6.760.000 6 | Đạt | [028-sal-sales-e03-tuan-sau-du-1366](img/flow/028-sal-sales-e03-tuan-sau-du-1366.png) |
| 9 | E03 SAL-SALES: tuần 21/12 – Gửi khách điểm Nhà ăn A | trước: [UAT-E2E] Thử Luồng 3 – Nhà ăn A — 200 200 205 200 200 60 1.065 Chưa gửi Đã nhập số – chưa gửi khách Gửi khách · hộp: Gửi khách số suất tuần Gửi khách số suất tuần 21/12 – 27/12/2026 cho 1 điểm giao (1 khách): [UAT-E2E] Thử Luồng 3 · [UAT-E2E] Thử Luồng 3 – Nhà ăn A Số gửi = số đã nhập, ngày trống lấy số gợi ý (tuần gần nhất). Khách đã liên kết Zalo nhận tin ngay; k · Đã gửi 1 điểm giao · sau: [UAT-E2E] Thử Luồng 3 – Nhà ăn A — 200 200 205 200 200 60 1.065 Chờ khách Gửi phiếu Excel 15:42 14/12 Im lặng → tự xác nhận 20:00 T6 Xác nhận thay khách | Đạt | [030-sal-sales-e03-sau-gui-khach-1366](img/flow/030-sal-sales-e03-sau-gui-khach-1366.png) |
| 10 | E03 SAL-SALES: Xác nhận thay khách (khách báo qua điện thoại) | Đã xác nhận 6 đơn của 1 điểm giao (lỗi 0) · [UAT-E2E] Thử Luồng 3 – Nhà ăn A — 200 200 205 200 200 60 1.065 KD xác nhận [UAT] Lý Thị Ngọc (uat.sal-sales) · qua phiếu Excel · 15:42 14/12 Sửa | Đạt | [031-sal-sales-e03-xac-nhan-thay-khach-1366](img/flow/031-sal-sales-e03-xac-nhan-thay-khach-1366.png) |
| 11 | 3.Z quyền âm: dán URL 13 màn nhạy cảm không có trong menu | MỞ ĐƯỢC: wf-inbox ("Phê duyệt?") | KHÔNG ĐẠT |  |
| 12 | SAL-SALES 3.13 A Việc của tôi (hr-my) | 1935 ms · nút: ? / Cần làm 1 / Chờ người khác 0 / Tin báo 1 / Đã xong hôm nay 20 / Gửi khách · Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới. Chào [UAT] Lý Thị Ngọc · Thứ Hai 14/12 · 16:34 Còn 1 việc trước 20:00 Suất ngày mai, Thứ Ba 15/12: 450 suất · 2 khách của tôi 3:25 còn lại Điểm giao có số · 2/2 Đã báo khách · 2/2 Đã xác nhận · 2/2 Cần làm 1 Chờ ng | Đạt | [227-sal-sales-sal-sales-hr-my-1366](img/flow/227-sal-sales-sal-sales-hr-my-1366.png), [228-sal-sales-sal-sales-hr-my-390](img/flow/228-sal-sales-sal-sales-hr-my-390.png) |
| 13 | SAL-SALES 3.13 B1 Khách hàng (crm-customer) | 1157 ms · nút: ? / Thêm khách hàng / Tất cả 113 / Sắp hết hợp đồng 0 / Chưa có hợp đồng hiệu lực 1 / Thiếu mã số thuế 11 / Trạng thái ▾ / Loại khách ▾ / Điểm giao ▾ / ‹ / 1 / 2 / 6 / › · Trang chủ › Kinh doanh › Khách hàng Khách hàng? Thêm khách hàng Tất cả 113 Sắp hết hợp đồng 0 Chưa có hợp đồng hiệu lực 1 Thiếu mã số thuế 11 Trạng thái ▾ Loại khách ▾ Điểm giao ▾ 113 khách hàng Mã ▲ Khách hàng Loại Hợp đồng hiệu lực Điểm giao Suất TB / ngày (7 ngày) Trạng thái KH00001 Vin Ocean Park 1 Vincons – Vinhomes Ocean Park 1 Doanh nghiệp HD-261126-001 đến 30/06/2027 1 – Đang hoạt động KH0 | Đạt | [229-sal-sales-sal-sales-crm-customer-1366](img/flow/229-sal-sales-sal-sales-crm-customer-1366.png) |
| 14 | SAL-SALES 3.13 B5 Đơn khách lẻ (sal-retail-order) | 1165 ms · BỊ CHẶN · nút: ? · Trang chủ › Bán lẻ › Đơn khách lẻ Đơn khách lẻ? Đơn khách lẻ Tài khoản chưa được cấp quyền truy cập màn hình này Nhóm quyền của anh/chị chưa được cấp mục «Đơn khách lẻ». Liên hệ quản trị hệ thống để được cấp quyền. | KHÔNG ĐẠT | [230-sal-sales-sal-sales-sal-retail-order-1366](img/flow/230-sal-sales-sal-sales-sal-retail-order-1366.png) |

## Vấn đề của vai (0)

Không có.
