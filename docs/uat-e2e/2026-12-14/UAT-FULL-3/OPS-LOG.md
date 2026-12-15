# UAT-FULL-3 – OPS-LOG (uat.ops-log) – 14/12/2026

**Kết luận vai:** Đạt (có vấn đề) – E19 xếp / xuất bến, E20 giao đủ chuyến Sáng; cho chở quá tải; ngăn kéo không đóng khi mở trang chuyến

## Quét màn (3.Z)

- Đăng nhập form thật: 1348 ms
- Menu: 19 màn; mở chậm > 3 s: không có; bị chặn dù có trên menu: không có; chữ kỹ thuật (bộ lọc nhanh): không có.
- Trang đầu / Việc của tôi (1366 · 820 · 390): [001-ops-log-viec-cua-toi-1366](img/ops-log/001-ops-log-viec-cua-toi-1366.png), [002-ops-log-viec-cua-toi-820](img/ops-log/002-ops-log-viec-cua-toi-820.png), [003-ops-log-viec-cua-toi-390](img/ops-log/003-ops-log-viec-cua-toi-390.png) – chuông 2.

| Màn | Giờ mở (ms) | Ảnh |
|---|---|---|
| Việc của tôi (hr-my) | 1289 | [004-ops-log-hr-my-1366](img/ops-log/004-ops-log-hr-my-1366.png) |
| Phê duyệt (wf-inbox) | 1128 | [005-ops-log-wf-inbox-1366](img/ops-log/005-ops-log-wf-inbox-1366.png) |
| Trung tâm Agent (ai-agents) | 1410 | [006-ops-log-ai-agents-1366](img/ops-log/006-ops-log-ai-agents-1366.png) |
| Khách hàng (crm-customer) | 1103 | [007-ops-log-crm-customer-1366](img/ops-log/007-ops-log-crm-customer-1366.png) |
| Đơn hàng theo ngày (crm-order) | 1131 | [008-ops-log-crm-order-1366](img/ops-log/008-ops-log-crm-order-1366.png) |
| Kế hoạch sản xuất (prod-plan) | 1168 | [009-ops-log-prod-plan-1366](img/ops-log/009-ops-log-prod-plan-1366.png) |
| Ghi ATTP hôm nay (qc-record) | 1183 | [010-ops-log-qc-record-1366](img/ops-log/010-ops-log-qc-record-1366.png) |
| Sổ ATTP (qc-book) | 1371 | [011-ops-log-qc-book-1366](img/ops-log/011-ops-log-qc-book-1366.png) |
| Chia suất & đóng gói (log-packing-order) | 1178 | [012-ops-log-log-packing-order-1366](img/ops-log/012-ops-log-log-packing-order-1366.png) |
| Giao hàng hôm nay (log-route) | 1176 | [013-ops-log-log-route-1366](img/ops-log/013-ops-log-log-route-1366.png) |
| Chuyến của tôi (log-my-trip) | 1140 | [014-ops-log-log-my-trip-1366](img/ops-log/014-ops-log-log-my-trip-1366.png) |
| Sổ giao hàng (log-execution) | 1146 | [015-ops-log-log-execution-1366](img/ops-log/015-ops-log-log-execution-1366.png) |
| Khay hộp theo khách (log-packaging-ledger) | 1122 | [016-ops-log-log-packaging-ledger-1366](img/ops-log/016-ops-log-log-packaging-ledger-1366.png) |
| Loại hộp / khay (log-packaging-type) | 1104 | [017-ops-log-log-packaging-type-1366](img/ops-log/017-ops-log-log-packaging-type-1366.png) |
| Định mức bao bì (log-packaging-norm) | 1088 | [018-ops-log-log-packaging-norm-1366](img/ops-log/018-ops-log-log-packaging-norm-1366.png) |
| Tổng quan danh mục (sys-catalog) | 1100 | [019-ops-log-sys-catalog-1366](img/ops-log/019-ops-log-sys-catalog-1366.png) |
| Xe giao hàng (log-vehicle) | 1041 | [020-ops-log-log-vehicle-1366](img/ops-log/020-ops-log-log-vehicle-1366.png) |
| Kho tri thức (knowledge) | 1094 | [021-ops-log-knowledge-1366](img/ops-log/021-ops-log-knowledge-1366.png) |
| Hướng dẫn sử dụng (user-guide) | 1100 | [022-ops-log-user-guide-1366](img/ops-log/022-ops-log-user-guide-1366.png) |

## Các bước đã chạy

| # | Bước | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|
| 1 | E19 OPS-LOG: Việc của tôi (16:10 14/12) | Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới. Chào [UAT] Đỗ Văn Khánh · Thứ Hai 14/12 · 16:03 Còn 2 việc cần làm Thứ Hai 14/12 · 16:03 Cần làm 2 Chờ người khác 0 Tin báo 2 Đã xong hôm nay 0 Việc Từ Hạn 48 đơn giao hôm nay chưa xếp chuyến Xếp chuyến theo ca (Lập chuyến / kéo điểm vào chuyến) Điều phối giao hàng 10:00 Mở Giao hàng hôm nay Chuyến CX-261214-XE00108-01 đủ hàng – xếp lên xe CX-261214-XE00108-01 (15:00) Điều phối giao hàng 15:00 Mở Giao hàng hôm  | Đạt | [128-ops-log-e19-log-viec-cua-toi-1366](img/flow/128-ops-log-e19-log-viec-cua-toi-1366.png), [129-ops-log-e19-log-viec-cua-toi-390](img/flow/129-ops-log-e19-log-viec-cua-toi-390.png) |
| 2 | E19 OPS-LOG: Giao hàng hôm nay › ca Tối | 1616 ms · Trang chủ › Đóng gói & Giao hàng › Giao hàng hôm nay Giao hàng hôm nay? Tối: 17 / 17 điểm đủ thực đơn 0 / 1 chuyến đã xuất bến Lập chuyến Xếp xe 2 Đang giao 0 Cần giao lại 0 Đã xong 0 ‹ Hôm nay 14/12 › Sáng Trưa Tối Đêm 17 điểm giao Chuyến · điểm giao Suất ca Giờ giao Thực đơn của ca CX-261214-XE00108-01 30B-48197 · xe tải thùng kín - xe mát · Chu Văn Lợi Xe / tài xế… xuất bến 15:00 · 1.531 suất · 2/2 điểm đủ Đủ hàng Xếp lên xe SGC Km17 SGC Thuận Thành – Bãi Đúc 1A · GH-261214-0050 44 16:00 Đủ thực đơn Vin Ocean Park 1 Vincons Gia Lâm – KTX · GH-261214-0069 1.487 16:00 Đủ thực đơn Ch | Đạt | [130-ops-log-e19-ca-toi-1366](img/flow/130-ops-log-e19-ca-toi-1366.png), [131-ops-log-e19-ca-toi-390](img/flow/131-ops-log-e19-ca-toi-390.png) |
| 3 | E19 OPS-LOG: Lập chuyến ca Tối – xe 30B-09031 · xe tải thùng kín - xe mát · 1.060 suất, tài xế Nguyễn Văn Đức, tích cả 15 điểm chưa gán (2.776 suất > sức chở 1.060) | mặc định tích: 15/15 · Đã lập chuyến CX-261214-XE00107-02 – Tổng 2776 suất vượt tải xe XE-00107 (1060 suất) | XEM | [134-ops-log-e19-lap-chuyen-ca-15-diem-1366](img/flow/134-ops-log-e19-lap-chuyen-ca-15-diem-1366.png), [135-ops-log-e19-lap-chuyen-ca-15-diem-390](img/flow/135-ops-log-e19-lap-chuyen-ca-15-diem-390.png), [136-ops-log-e19-lap-chuyen-ket-qua-1366](img/flow/136-ops-log-e19-lap-chuyen-ket-qua-1366.png) |
| 4 | E19 OPS-LOG: Xếp lên xe 2 chuyến ca Tối | Đã xếp CX-261214-XE00107-02 lên xe ‖ Đã xếp CX-261214-XE00108-01 lên xe ‖ n 0 / 2 chuyến đã xuất bến Lập chuyến Xếp xe 2 Đang giao 0 Cần giao lại 0 Đã xong 0 ‹ Hôm nay 14/12 › Sáng Trưa Tối Đêm 17 điểm giao Chuyến · điểm giao Suất ca Giờ giao Thực đơn của ca CX-261214-XE00107-02 30B-09031 · xe tải thùng kín - xe mát · Nguyễn Văn Đức Xe / tài xế… xuất bến 15:00 · 2.776 suấ | Đạt | [137-ops-log-e19-sau-xep-1366](img/flow/137-ops-log-e19-sau-xep-1366.png), [138-ops-log-e19-sau-xep-390](img/flow/138-ops-log-e19-sau-xep-390.png) |
| 5 | E19 OPS-LOG: Xuất bến… 2 chuyến ca Tối (nhiệt độ thùng 66 °C) | hộp: Xuất bến CX-261214-XE00107-02 Nhiệt độ thùng lúc xuất (°C) * Hủy Xuất bến · ô: ltdT:number: → Đã xuất bến ‖ hộp: Xuất bến CX-261214-XE00108-01 Nhiệt độ thùng lúc xuất (°C) * Hủy Xuất bến · ô: ltdT:number: → Đã xuất bến ‖ Trang chủ › Đóng gói & Giao hàng › Giao hàng hôm nay Giao hàng hôm nay? Tối: 17 / 17 điểm đủ thực đơn 2 / 2 chuyến đã xuất bến Lập chuyến Xếp xe 0 Đang giao 2 Cần giao lại 0 Đã xong 0 ‹ Hôm nay 14/12 › Sáng Trưa Tối Đêm 0 điểm giao Chuyến · điểm giao Suất ca Giờ giao Thực đơn của ca Tối không còn ch | Đạt | [141-ops-log-e19-sau-xuat-ben-1366](img/flow/141-ops-log-e19-sau-xuat-ben-1366.png), [142-ops-log-e19-sau-xuat-ben-390](img/flow/142-ops-log-e19-sau-xuat-ben-390.png) |
| 6 | OPS-LOG mở trang chuyến CX-261214-XE00108-01 | Giao hàng hôm nay / CX-261214-XE00108-01 CX Chuyến CX-261214-XE00108-01 Đang giao Chuyến TOI 14/12 – xe XE-00108 · Ngày giao 14/12/2026 · Ca Tối · 30B-48197 · Tài xế Chu Văn Lợi Ghi vị trí hiện tại In phiếu giao (PDF) Biên bản giao hàng ⋯ ✓ Kế hoạch ✓ Đang xếp 3 Đang giao 4 Hoàn thành Điểm đã giao 0 | Đạt | [e20-trang-chuyen](img/flow/150-ops-log-e20-trang-chuyen-1366.png) |
| 7 | E20 – Bàn giao / POD ca Tối 14/12 | Trang chuyến của điều phối chỉ xem (không có nút ghi POD); POD do tài xế ghi ở "Chuyến của tôi" – 2 tài xế (Nguyễn Văn Đức, Chu Văn Lợi) không có tài khoản uat.* → CHƯA CHẠY ĐƯỢC (giống UAT-FULL-2). | CHƯA CHẠY ĐƯỢC – tài xế không có tài khoản | [e20-pod-tab](img/flow/152-ops-log-e20-pod-tab-1366.png) |
| 8 | E20 – OPS-LOG (tài xế chuyến Sáng CX-261214-XE00111-01) bàn giao điểm SGC Cổ Loa – KM12: giao 230, khách nhận 228 (trả 2), 62 °C, thu 230 khay | "" / 2SGC Cổ Loa Đã giao SGC Cổ Loa – KM12 · Cổ Loa, Đông Anh, Hà Nội 230 suất · khách nhận 228 · thu 230 khay 3SGC Cổ Loa Hẹn 10:30 · trễ SGC Cổ | Đạt | [e20-ban-giao-dien](img/flow/158-ops-log-e20-ban-giao-dien-1366.png), [e20-ban-giao-xong](img/flow/159-ops-log-e20-ban-giao-xong-1366.png) |
| 9 | E20 – Tài xế bàn giao nốt 15 điểm còn lại chuyến Sáng CX-261214-XE00111-01 (mỗi điểm 1 lần bấm, số điền sẵn) | Trang chủ › Đóng gói & Giao hàng › Chuyến của tôi Chuyến của tôi? ‹ Hôm nay 14/12 › Sáng CX-261214-XE00111-01 Đã xong 30M-67145 · xuất bến 11:57 · 17 điểm · 4.254 suất 1SGC Cổ Loa Đã giao SGC Cổ Loa – Công trường · Cổ Loa, Đông Anh, Hà Nội 230 suất · khách nhậ | Đạt | [e20-chuyen-sang-xong](img/flow/165-ops-log-e20-chuyen-sang-xong-1366.png) |
| 10 | 3.Z quyền âm: dán URL 13 màn nhạy cảm không có trong menu | Tất cả bị chặn (adm-user:chặn, adm-usergroup:chặn, acc-voucher:chặn, crm-billing:chặn, scm-po:chặn, scm-purchase:chặn, scm-today:chặn, prod-kitchen-today:chặn, dash-exec:chặn, hr-attendance:chặn, crm-contract:chặn, qc-inspection:→qc-book, int-outbound:chặn) | Đạt |  |
| 11 | OPS-LOG 3.7 A Việc của tôi (hr-my) | 1863 ms · nút: ? / Cần làm 1 / Chờ người khác 0 / Tin báo 2 / Đã xong hôm nay 0 / Mở Giao hàng hôm nay · Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới. Chào [UAT] Đỗ Văn Khánh · Thứ Hai 14/12 · 16:37 Còn 1 việc cần làm Thứ Hai 14/12 · 16:37 Cần làm 1 Chờ người khác 0 Tin báo 2 Đã xong hôm nay 0 Việc Từ Hạn 33 đơn giao hôm nay chưa xếp chuyến Xếp chuyến theo ca (Lậ | Đạt | [252-ops-log-ops-log-hr-my-390](img/flow/252-ops-log-ops-log-hr-my-390.png) |
| 12 | OPS-LOG 3.7 E Theo dõi giao hàng (tài xế) (log-execution) | 1589 ms · nút: ? / Chuyến / Sổ giao nhận / Bản đồ / ‹ / › / Ca ▾ / Trạng thái ▾ · Trang chủ › Đóng gói & Giao hàng › Sổ giao hàng Sổ giao hàng? Chuyến Sổ giao nhận Bản đồ ‹ 14/12 – 20/12 › Ca ▾ Trạng thái ▾ 4 chuyến Ngày Chuyến Ca Xe Tài xế Điểm Nhiệt độ xuất bến Trạng thái 14/12 CX-261214-XE00107-01 Trưa 30B-09031 Cao Đình Nghĩa 0/3 66 °C Đang giao 14/12 CX-261214-XE00111-01 Sáng 30M-67145 [UAT] Đỗ Văn Khánh 17/17 65 °C Hoàn thành 14/12 CX-261214-XE00107-02 Tối 30B-09031 Nguyễ | Đạt | [253-ops-log-ops-log-log-execution-390](img/flow/253-ops-log-ops-log-log-execution-390.png) |

## Vấn đề của vai (0)

Không có.
