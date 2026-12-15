# UAT-FULL-3 – OPS-KIT (uat.ops-kit) – 14/12/2026

**Kết luận vai:** Đạt (có vấn đề) – E16–E18 chạy thông; giao dư phải bấm từng mẻ; định mức Sa tế sai

## Quét màn (3.Z)

- Đăng nhập form thật: 1471 ms
- Menu: 25 màn; mở chậm > 3 s: prod-kitchen-today 3504 ms; bị chặn dù có trên menu: không có; chữ kỹ thuật (bộ lọc nhanh): không có.
- Trang đầu / Việc của tôi (1366 · 820 · 390): [001-ops-kit-viec-cua-toi-1366](img/ops-kit/001-ops-kit-viec-cua-toi-1366.png), [002-ops-kit-viec-cua-toi-820](img/ops-kit/002-ops-kit-viec-cua-toi-820.png), [003-ops-kit-viec-cua-toi-390](img/ops-kit/003-ops-kit-viec-cua-toi-390.png) – chuông 6.

| Màn | Giờ mở (ms) | Ảnh |
|---|---|---|
| Việc của tôi (hr-my) | 2491 | [004-ops-kit-hr-my-1366](img/ops-kit/004-ops-kit-hr-my-1366.png) |
| Hao hụt & nhà cung cấp (dash-waste) | 1583 | [005-ops-kit-dash-waste-1366](img/ops-kit/005-ops-kit-dash-waste-1366.png) |
| Phê duyệt (wf-inbox) | 1083 | [006-ops-kit-wf-inbox-1366](img/ops-kit/006-ops-kit-wf-inbox-1366.png) |
| Trung tâm Agent (ai-agents) | 1992 | [007-ops-kit-ai-agents-1366](img/ops-kit/007-ops-kit-ai-agents-1366.png) |
| Thực đơn tuần (menu-menu) | 1361 | [008-ops-kit-menu-menu-1366](img/ops-kit/008-ops-kit-menu-menu-1366.png) |
| Món ăn (menu-dish) | 1076 | [009-ops-kit-menu-dish-1366](img/ops-kit/009-ops-kit-menu-dish-1366.png) |
| Việc kho hôm nay (scm-today) | 1242 | [010-ops-kit-scm-today-1366](img/ops-kit/010-ops-kit-scm-today-1366.png) |
| Tình trạng kho (scm-inv-balance) | 1122 | [011-ops-kit-scm-inv-balance-1366](img/ops-kit/011-ops-kit-scm-inv-balance-1366.png) |
| Chứng từ kho (scm-docs) | 1047 | [012-ops-kit-scm-docs-1366](img/ops-kit/012-ops-kit-scm-docs-1366.png) |
| Bếp hôm nay (prod-kitchen-today) | 3504 | [013-ops-kit-prod-kitchen-today-1366](img/ops-kit/013-ops-kit-prod-kitchen-today-1366.png) |
| Kế hoạch sản xuất (prod-plan) | 1254 | [014-ops-kit-prod-plan-1366](img/ops-kit/014-ops-kit-prod-plan-1366.png) |
| Sổ sản xuất (prod-book) | 1250 | [015-ops-kit-prod-book-1366](img/ops-kit/015-ops-kit-prod-book-1366.png) |
| Ghi ATTP hôm nay (qc-record) | 1231 | [016-ops-kit-qc-record-1366](img/ops-kit/016-ops-kit-qc-record-1366.png) |
| Sổ ATTP (qc-book) | 1765 | [017-ops-kit-qc-book-1366](img/ops-kit/017-ops-kit-qc-book-1366.png) |
| Chia suất & đóng gói (log-packing-order) | 1282 | [018-ops-kit-log-packing-order-1366](img/ops-kit/018-ops-kit-log-packing-order-1366.png) |
| Loại hộp / khay (log-packaging-type) | 1161 | [019-ops-kit-log-packaging-type-1366](img/ops-kit/019-ops-kit-log-packaging-type-1366.png) |
| Định mức bao bì (log-packaging-norm) | 1091 | [020-ops-kit-log-packaging-norm-1366](img/ops-kit/020-ops-kit-log-packaging-norm-1366.png) |
| Phân ca (hr-shift-assign) | 1270 | [021-ops-kit-hr-shift-assign-1366](img/ops-kit/021-ops-kit-hr-shift-assign-1366.png) |
| Chấm công (hr-attendance) | 1214 | [022-ops-kit-hr-attendance-1366](img/ops-kit/022-ops-kit-hr-attendance-1366.png) |
| Nghỉ & đổi ca (hr-leave) | 1118 | [023-ops-kit-hr-leave-1366](img/ops-kit/023-ops-kit-hr-leave-1366.png) |
| Tổng quan danh mục (sys-catalog) | 1074 | [024-ops-kit-sys-catalog-1366](img/ops-kit/024-ops-kit-sys-catalog-1366.png) |
| Ca làm việc (hr-shift) | 1072 | [025-ops-kit-hr-shift-1366](img/ops-kit/025-ops-kit-hr-shift-1366.png) |
| Dây chuyền & trạm bếp (prod-line) | 1067 | [026-ops-kit-prod-line-1366](img/ops-kit/026-ops-kit-prod-line-1366.png) |
| Kho tri thức (knowledge) | 1825 | [027-ops-kit-knowledge-1366](img/ops-kit/027-ops-kit-knowledge-1366.png) |
| Hướng dẫn sử dụng (user-guide) | 1166 | [028-ops-kit-user-guide-1366](img/ops-kit/028-ops-kit-user-guide-1366.png) |

## Các bước đã chạy

| # | Bước | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|
| 1 | E16 OPS-KIT: Bếp hôm nay (16:00 14/12) | 4965 ms · Trang chủ › Sản xuất › Bếp hôm nay Bếp hôm nay? Tối: 0 / 21 mẻ xong 21 mẻ trễ 17 lượt ATTP đến hạn Bắt đầu cả 21 mẻ chờ Theo giờ 21 Nấu 21 Giao dư 0 Đã xong 0 Chờ nấu Đang nấu Chờ QC Đạt / đóng gói Không đạt Viền đỏ: trễ · viền đứt: nấu thêm 12:00 13:00 14:00 15:00 Dây chuyền Rau – Canh Bắp cải luộc Canh bầu Bắp cải luộc Canh bầu Bắp cải luộc Canh bầu Dây chuyền Nấu món chính Bò kho củ cải Cá basa rim sa tế Cơm trắng Bò kho củ cải Cá basa rim sa tế Cơm trắng Bò kho củ cải Cá basa rim sa tế Cơm trắng Dây chuyền Món phụ – Tráng miệng Củ đậu Trứng đúc hành Củ đậu Trứng đúc hành Củ đậu T | Đạt | [093-ops-kit-e16-bep-hom-nay-1366](img/flow/093-ops-kit-e16-bep-hom-nay-1366.png), [094-ops-kit-e16-bep-hom-nay-390](img/flow/094-ops-kit-e16-bep-hom-nay-390.png) |
| 2 | E16 OPS-KIT: Bắt đầu cả 21 mẻ chờ (ca Tối) → hộp hỏi lý do vì 15 mẻ chưa xuất đủ nguyên liệu | liệt kê từng mẻ thiếu, vd "ME-261214-TOI-03: Cá basa thiếu 227,937 kg, Hành tàu bóc 1,512 kg, Riềng 1,596 kg, Sa tế thiếu 1.436 Lọ"; số viết kiểu Việt Nam | Đạt | [e16-hop-bat-dau-1366](img/flow/095-ops-kit-e16-hop-bat-dau-1366.png) |
| 3 | E16 OPS-KIT: ghi lý do → Vẫn bắt đầu nấu | Đã bắt đầu 15 mẻ, 0 mẻ không bắt đầu được · Trang chủ › Sản xuất › Bếp hôm nay Bếp hôm nay? Tối: 0 / 21 mẻ xong 21 mẻ trễ 17 lượt ATTP đến hạn Theo giờ 21 Nấu 21 Giao dư 0 Đã xong 0 Chờ nấu Đang nấu Chờ QC Đạt / đóng gói Không đạt Viền đỏ: trễ · viền đứt: nấu thêm 12:00 13:00 14:00 15:00 Dây chuyền Rau – Canh Bắp cải luộc Canh bầu Bắp cải luộ | Đạt | [097-ops-kit-e16-sau-bat-dau-1366](img/flow/097-ops-kit-e16-sau-bat-dau-1366.png), [098-ops-kit-e16-sau-bat-dau-390](img/flow/098-ops-kit-e16-sau-bat-dau-390.png) |
| 4 | E16 OPS-KIT: Xong mẻ… lần lượt 21 mẻ ca Tối (lõi 75 °C, đã lưu mẫu, suất ra điền sẵn 1.436 – số nguyên) | 21/21 "hệ thống tự Đạt, chia suất ngay"; đầu trang "Tối: 21 / 21 mẻ xong" | Đạt | [102-ops-kit-e16-xong-ca-toi-1440](img/flow/102-ops-kit-e16-xong-ca-toi-1440.png) |
| 5 | E17 OPS-KIT: Giao dư mẻ ME-261214-TOI-05 Cơm trắng – tỷ lệ chín 229,76 kg gạo → 540 kg cơm; trả 10 kg gạo nguyên bao chưa mở; thành phẩm dư 6 kg cơm | Tỷ lệ Gạo Nhật sống = đã nhận − trả dư 2,35 Không bắt buộc – tỷ lệ chín dùng quy đổi thành phẩm dư và để kho bảo quản cấp đúng số cho mẻ sau. Trả dư nguyên liệu Nguyên liệu Đã nhận Trả dư Gạo Nhật ngu · Đã giao dư mẻ ME-261214-TOI-05: 2 mặt hàng – chờ kho bảo quản cân và nhận | Đạt | [108-ops-kit-e17-giao-du-dien-1366](img/flow/108-ops-kit-e17-giao-du-dien-1366.png), [109-ops-kit-e17-giao-du-dien-390](img/flow/109-ops-kit-e17-giao-du-dien-390.png), [110-ops-kit-e17-sau-giao-du-1366](img/flow/110-ops-kit-e17-sau-giao-du-1366.png) |
| 6 | E17 OPS-KIT: bấm "Không có dư" cho 19 mẻ còn lại – từng mẻ một (không có nút cả ca) | 2 lượt bấm · Đã ghi mẻ ME-261214-TOI-01 không có dư / Đã ghi mẻ ME-261214-TOI-01 không có dư ‖ Đã ghi mẻ ME-261214-TOI-02 không có dư · Trang chủ › Sản xuất › Bếp hôm nay Bếp hôm nay? Tối: 21 / 21 mẻ xong 17 lượt ATTP đến hạn Theo giờ 21 Nấu 0 Giao dư 20 Đã xong 21 Đang tải… Yêu cầu xin xuất thêm của tôi (24 giờ) Mẻ Xin thêm Lý do Kho Trạng thái ME-261214-TRUA-03 Cá chiên vừng · 10:36 Cá rô ph | Đạt | [111-ops-kit-e17-khong-du-ca-toi-1366](img/flow/111-ops-kit-e17-khong-du-ca-toi-1366.png) |
| 7 | E17 OPS-KIT: bấm "Không có dư" cho các mẻ còn lại – từng mẻ một (không có nút cả ca) | 18 lượt bấm · Đã ghi mẻ ME-261214-TOI-19 không có dư ‖ Đã ghi mẻ ME-261214-TOI-20 không có dư / Đã ghi mẻ ME-261214-TOI-20 không có dư ‖ Đã ghi mẻ ME-261214-TOI-21 không có dư · Trang chủ › Sản xuất › Bếp hôm nay Bếp hôm nay? Tối: 21 / 21 mẻ xong 17 lượt ATTP đến hạn Theo giờ 21 Nấu 0 Giao dư 1 Đã xong 21 ‹ Hôm nay 14/12 › Sáng · 9 mẻ Trưa · 21 mẻ Tối · 21 mẻ Đêm · 2 mẻ Mọi dây chuyền Dây chuyền Ăn sáng – Ăn đêm Dây chuyền Món phụ – T | Đạt | [112-ops-kit-e17-khong-du-ca-toi-1366](img/flow/112-ops-kit-e17-khong-du-ca-toi-1366.png) |
| 8 | E18 OPS-KIT: Chia suất & đóng gói › ca Tối 14/12 | Món đã chia 0 / 7 7 sẵn sàng chia Điểm giao đủ thực đơn 0 / 17 Phần đã chia 0% 0 / 30.149 phần Hỏng / thiếu khi chia 0 Điểm giao (nhóm theo chuyến của ca) Bắp cải luộc 3/3 mẻ đạt Xong món này Bò kho củ cải 3/3 mẻ đạt Xong món này Cá basa rim sa tế 3/3 mẻ đạt Xong món này Canh bầu 3/3 mẻ đạt Xong món này Cơm trắng 3/3 mẻ đạt Xong món này Củ đậu 3/3 mẻ đạt Xong món này Trứng đúc hành 3/3 mẻ đạt Xong món này Điểm giao CX-261214-XE00108-01 · xuất bến 15:00 0/2 điểm giao đủ thực đơn SGC Km17 · SGC Thuận Thành – Bãi Đúc 1A DH-261209-0087 44 44 44 44 44 44 44 0/7 món Xong điểm giao Vin Ocean Park 1 · | Đạt | [124-ops-kit-e18-chia-suat-toi-1366](img/flow/124-ops-kit-e18-chia-suat-toi-1366.png), [125-ops-kit-e18-chia-suat-toi-390](img/flow/125-ops-kit-e18-chia-suat-toi-390.png) |
| 9 | E18 OPS-KIT: ca Tối – "Xong món này" 7 món (mỗi món 1 hộp xác nhận "Ghi đủ số cho mọi điểm giao…") | Món đã chia 7 / 7 · Điểm giao đủ thực đơn 17 / 17 · số ô là số nguyên (44, 235, 1.487…) – KIT2-E18-1 đã hết; hệ thống tự đóng 7 lệnh LS-261213-0074…0080 | Đạt | [126-ops-kit-e18-chia-xong-toi-1440](img/flow/126-ops-kit-e18-chia-xong-toi-1440.png), [127-ops-kit-e18-chia-xong-toi-390](img/flow/127-ops-kit-e18-chia-xong-toi-390.png) |
| 10 | 3.Z quyền âm: dán URL 11 màn nhạy cảm không có trong menu | Tất cả bị chặn (adm-user:chặn, adm-usergroup:chặn, acc-voucher:chặn, crm-billing:chặn, scm-po:chặn, scm-purchase:chặn, dash-exec:chặn, crm-contract:chặn, qc-inspection:→qc-book, log-route:chặn, int-outbound:chặn) | Đạt |  |
| 11 | OPS-KIT 3.4 B5 Món ăn / công thức (menu-dish) | 1768 ms · nút: ? / Tất cả 777 / Chưa có công thức 464 / Tên lệch công thức 11 / Nhóm món ▾ / Nguyên liệu chính ▾ / Công thức ▾ / Trạng thái ▾ / ‹ / 1 / 2 / 39 / › · Trang chủ › Thực đơn & Món ăn › Món ăn Món ăn? Tất cả 777 Chưa có công thức 464 Tên lệch công thức 11 Nhóm món ▾ Nguyên liệu chính ▾ Công thức ▾ Trạng thái ▾ 777 món Mã Tên món ▲ Nhóm món Nguyên liệu chính Công thức MA-00376 [DEMO] Bò kho DEMODEMODKT16BOKHO Ngừng dùng [DEMO] Nhóm món DEMODEMODKT16 Bò 1 nguyên liệu MA-00378 [DEMO] Bò kho DEMODEMODNG1BOKHO Ngừng dùng [DEMO] Nhóm món DEMODEMODNG1 Bò | Đạt | [260-ops-kit-ops-kit-menu-dish-1366](img/flow/260-ops-kit-ops-kit-menu-dish-1366.png) |
| 12 | OPS-KIT 3.4 B6 Vệ sinh khay (qc-cleaning) | 1634 ms · nút: ? / Sổ ATTP / Kiểm tra theo ca / Nhiệt độ / Vệ sinh khay / ◀ / ▶ / Kiểm tra · Trang chủ › Chất lượng & ATTP › Ghi ATTP hôm nay Ghi ATTP hôm nay? Sổ ATTP Kiểm tra theo ca Nhiệt độ Vệ sinh khay Khay / hộp thu hồi → kiểm tra → vệ sinh 6 bước → sẵn sàng dùng lại. Mẻ vệ sinh tự lập khi kiểm tra xong; mỗi lần ghi là một dòng mới (hồ sơ ATTP). ◀ ▶ Khay sạch cho ngày mai 0 sẵn sàng / cần 14.082 – thiếu 14.082 · đang vệ sinh 0 · chờ kiểm tra 2.013 Chờ kiểm tra 10 Đang vệ sinh 0 0 kh | Đạt | [261-ops-kit-ops-kit-qc-cleaning-1366](img/flow/261-ops-kit-ops-kit-qc-cleaning-1366.png) |
| 13 | OPS-KIT 3.4 B7 Nghỉ & đổi ca (hr-leave) | 1320 ms · nút: ? / Tạo đơn / Đơn / Lịch nghỉ / Chờ duyệt / Đã duyệt / Từ chối / hủy / Tất cả / Mọi loại / Xin nghỉ / Đổi ca / Nhường ca · Trang chủ › Nhân sự › Nghỉ & đổi ca Nghỉ & đổi ca? Nghỉ & đổi ca Tạo đơn Chờ duyệt 0 0 nghỉ · 0 đổi ca Nghỉ hôm nay 0 Nghỉ 7 ngày tới 1 người 2 ngày công Ca trống do nghỉ 2 Đơn Lịch nghỉ Chờ duyệt Đã duyệt Từ chối / hủy Tất cả · Mọi loại Xin nghỉ Đổi ca Nhường ca Không có đơn. | Đạt | [262-ops-kit-ops-kit-hr-leave-1366](img/flow/262-ops-kit-ops-kit-hr-leave-1366.png) |
| 14 | OPS-KIT 3.4 E Bếp hôm nay máy tính bảng (prod-kitchen-today) | 4816 ms · nút: ? / 19 lượt ATTP đến hạn / Theo giờ 2 / Nấu 2 / Giao dư 0 / Đã xong 0 · Trang chủ › Sản xuất › Bếp hôm nay Bếp hôm nay? Đêm: 0 / 2 mẻ xong 19 lượt ATTP đến hạn Theo giờ 2 Nấu 2 Giao dư 0 Đã xong 0 Chờ nấu Đang nấu Chờ QC Đạt / đóng gói Không đạt Viền đỏ: trễ · viền đứt: nấu thêm 21:00 Dây chuyền Ăn sáng – Ăn đêm Bánh mỳ kẹp trứng, chả Sữa Ba Vì hương cam Hạn xong nấu Yêu cầu xin xuất thêm của tôi (24 giờ) Mẻ Xin thêm Lý do Kho Trạng thái ME-261214-TRUA-03 Cá chiên vừn | Đạt | [263-ops-kit-ops-kit-prod-kitchen-today-820](img/flow/263-ops-kit-ops-kit-prod-kitchen-today-820.png), [264-ops-kit-ops-kit-prod-kitchen-today-768](img/flow/264-ops-kit-ops-kit-prod-kitchen-today-768.png) |

## Vấn đề của vai (0)

Không có.
