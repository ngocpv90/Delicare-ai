# UAT-FULL-3 – OPS-WH (uat.ops-wh) – 14/12/2026

**Kết luận vai:** Đạt – E11 nhận + sự cố thiếu, E15 ghi sổ xuất Tối; Việc của tôi 48 thẻ cũ

## Quét màn (3.Z)

- Đăng nhập form thật: 1389 ms
- Menu: 18 màn; mở chậm > 3 s: không có; bị chặn dù có trên menu: không có; chữ kỹ thuật (bộ lọc nhanh): không có.
- Trang đầu / Việc của tôi (1366 · 820 · 390): [001-ops-wh-viec-cua-toi-1366](img/ops-wh/001-ops-wh-viec-cua-toi-1366.png), [002-ops-wh-viec-cua-toi-820](img/ops-wh/002-ops-wh-viec-cua-toi-820.png), [003-ops-wh-viec-cua-toi-390](img/ops-wh/003-ops-wh-viec-cua-toi-390.png) – chuông 4.

| Màn | Giờ mở (ms) | Ảnh |
|---|---|---|
| Việc của tôi (hr-my) | 1295 | [004-ops-wh-hr-my-1366](img/ops-wh/004-ops-wh-hr-my-1366.png) |
| Hao hụt & nhà cung cấp (dash-waste) | 1318 | [005-ops-wh-dash-waste-1366](img/ops-wh/005-ops-wh-dash-waste-1366.png) |
| Phê duyệt (wf-inbox) | 1200 | [006-ops-wh-wf-inbox-1366](img/ops-wh/006-ops-wh-wf-inbox-1366.png) |
| Trung tâm Agent (ai-agents) | 1738 | [007-ops-wh-ai-agents-1366](img/ops-wh/007-ops-wh-ai-agents-1366.png) |
| Đơn mua hàng (scm-po) | 1064 | [008-ops-wh-scm-po-1366](img/ops-wh/008-ops-wh-scm-po-1366.png) |
| Nhà cung cấp (scm-supplier) | 1113 | [009-ops-wh-scm-supplier-1366](img/ops-wh/009-ops-wh-scm-supplier-1366.png) |
| Nguyên liệu (scm-ingredient) | 1149 | [010-ops-wh-scm-ingredient-1366](img/ops-wh/010-ops-wh-scm-ingredient-1366.png) |
| Việc kho hôm nay (scm-today) | 2764 | [011-ops-wh-scm-today-1366](img/ops-wh/011-ops-wh-scm-today-1366.png) |
| Tình trạng kho (scm-inv-balance) | 1583 | [012-ops-wh-scm-inv-balance-1366](img/ops-wh/012-ops-wh-scm-inv-balance-1366.png) |
| Chứng từ kho (scm-docs) | 1686 | [013-ops-wh-scm-docs-1366](img/ops-wh/013-ops-wh-scm-docs-1366.png) |
| Kế hoạch sản xuất (prod-plan) | 1662 | [014-ops-wh-prod-plan-1366](img/ops-wh/014-ops-wh-prod-plan-1366.png) |
| Ghi ATTP hôm nay (qc-record) | 1289 | [015-ops-wh-qc-record-1366](img/ops-wh/015-ops-wh-qc-record-1366.png) |
| Sổ ATTP (qc-book) | 1469 | [016-ops-wh-qc-book-1366](img/ops-wh/016-ops-wh-qc-book-1366.png) |
| Định mức bao bì (log-packaging-norm) | 1231 | [017-ops-wh-log-packaging-norm-1366](img/ops-wh/017-ops-wh-log-packaging-norm-1366.png) |
| Tổng quan danh mục (sys-catalog) | 1082 | [018-ops-wh-sys-catalog-1366](img/ops-wh/018-ops-wh-sys-catalog-1366.png) |
| Kho & vị trí (scm-warehouse) | 1049 | [019-ops-wh-scm-warehouse-1366](img/ops-wh/019-ops-wh-scm-warehouse-1366.png) |
| Kho tri thức (knowledge) | 1322 | [020-ops-wh-knowledge-1366](img/ops-wh/020-ops-wh-knowledge-1366.png) |
| Hướng dẫn sử dụng (user-guide) | 1112 | [021-ops-wh-user-guide-1366](img/ops-wh/021-ops-wh-user-guide-1366.png) |

## Các bước đã chạy

| # | Bước | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|
| 1 | E11 OPS-WH: Việc của tôi 14/12 chiều | Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới. Chào [UAT] Vũ Thị Giang · Thứ Hai 14/12 · 15:47 Còn 48 việc cần làm Thứ Hai 14/12 · 15:47 Cần làm 48 Chờ người khác 0 Tin báo 0 Đã xong hôm nay 0 Mọi nhóm việc (48) Khắc phục ATTP (1) Kho (47) Sắp theo hạn – gấp lên đầu Việc Từ Hạn Ghi khắc phục – Cải ngồng 50 kg · CÔNG TY TNHH NÔNG TRẠI THỰC PHẨM HNH · PN-261214-0004 QA hậu kiểm không đạt: Cải ngồng nhận ở 6,5 °C, lá dập úng ~15% – không đạt cảm quan; đề nghị  | XEM | [064-ops-wh-e11-wh-viec-cua-toi-1366](img/flow/064-ops-wh-e11-wh-viec-cua-toi-1366.png), [065-ops-wh-e11-wh-viec-cua-toi-390](img/flow/065-ops-wh-e11-wh-viec-cua-toi-390.png) |
| 2 | E11 OPS-WH: Việc kho hôm nay | 2490 ms · Trang chủ › Quản lý Kho › Việc kho hôm nay Việc kho hôm nay? Nhận theo số đơn / hóa đơn… Tự in tem khi lưu NHẬP Nhận hàng 3 Sơ chế 1 Nhập kho 0 XUẤT Xuất cho bếp 7 Cuối ngày 1 Việc khác 2 Đã xong 95 Người làm: Nhân viên kho ‹ › Nhà cung cấp ▾ Tem ▾ 0/3 mặt hàng đã nhập kho Mặt hàng Số đặt Cân nhận Sau sơ chế Hao hụt Tem Tiến độ Cần chú ý ▾ CÔNG TY THỰC PHẨM SẠCH THANH HÀ 1 mặt hàng Quá giờ hẹn Nhận hàng Bánh mì Que 300g · không cần sơ chế PO-261210-0026 908 – – – – Chờ nhận ▾ CÔNG TY CỔ PHẦN THỰC PHẨM AVINA 1 mặt hàng Còn 1 mặt hàng chưa nhận Nhận hàng Quýt · không cần sơ chế PO-2612 | Đạt | [066-ops-wh-e11-viec-kho-hom-nay-1366](img/flow/066-ops-wh-e11-viec-kho-hom-nay-1366.png), [067-ops-wh-e11-viec-kho-hom-nay-390](img/flow/067-ops-wh-e11-viec-kho-hom-nay-390.png) |
| 3 | E11 OPS-WH: Nhận theo số đơn PO-261209-0040 (AVINA, hẹn 14/12) → Kho mát, 4 °C, HĐ-AVINA-1412; Quýt "Cân thật" (hệ thống chọn ngẫu nhiên) cân 12,5 / 13,16 kg (thiếu 0,66 kg = 5 %) | dòng: Quýt Hậu kiểm ưu tiên Hàng mát Cân thật 13,16 kg kg −0,66 kg thiếu 5% ⋯ | Đạt | [070-ops-wh-e11-go-so-1366](img/flow/070-ops-wh-e11-go-so-1366.png), [071-ops-wh-e11-go-so-390](img/flow/071-ops-wh-e11-go-so-390.png) |
| 4 | E11 OPS-WH: bấm Lưu (1 lần) | 20041 ms · · FORM VẪN MỞ: Đã cân đủ Gõ số · Enter sang dòng dưới Điền sẵn theo số đặt (chữ xám). Cân xong bấm “Đã cân – khớp”, chỉ gõ dòng lệch. Dòng “Cân thật” do hệ thống chọn ngẫu nhiên – bắt buộc gõ số cân. Mặt hàng Còn phải nhận Thực nhận Chênh lệch Quýt Hậu kiểm ưu tiên Hàng mát Cân thật 13,16 kg kg −0,66 kg thiếu 5% ⋯ | Đạt – 1 lần bấm hiện ngay hộp hỏi phần thiếu (WH2-E11-1 đóng) | [072-ops-wh-e11-sau-luu-1366](img/flow/072-ops-wh-e11-sau-luu-1366.png), [073-ops-wh-e11-sau-luu-390](img/flow/073-ops-wh-e11-sau-luu-390.png) |
| 5 | E11 OPS-WH: Lưu → hộp hỏi phần thiếu 0,66 kg | DELI-CARE 4 TG [UAT] Vũ Thị Giang Nhân viên kho · uat.ops-wh Việc của tôi Điều hành Mua hàng Quản lý Kho Việc kho hôm nay Tình trạng kho Chứng từ kho Sản xuất Chất lượng & ATTP Đóng gói & Giao hàng Danh mục hệ thống Tài liệu & Tri thức ‹ Thu gọn Trang chủ › Quản lý Kho › Việc kho hôm nay Việc kho hôm nay? Nhận theo số đơn / hóa đơn… Tự in tem khi lưu NHẬP Nhận hàng 3 Sơ chế 1 Nhập kho 0 XUẤT Xuất cho bếp 7 Cuối ngày 1 Việc khác 2 Đã xong 95 Người làm: Nhân viên kho ‹ › Nhà cung cấp ▾ Tem ▾ 0/3 m | Đạt | [075-ops-wh-e11-hop-thieu-1366](img/flow/075-ops-wh-e11-hop-thieu-1366.png) |
| 6 | E11 OPS-WH: chọn "Chờ NCC giao bù" | Đã lưu 1 mặt hàng · Đã lập 1 phiếu nhập: 1 đã ghi sổ Đã lập sự cố nhà cung cấp: Giao thiếu – PO-261209-0040 Quýt: chưa nhập hạn dùng – hệ thống tự tính = ngày nhận + hạn bảo quản Hoàn tác (9) | Đạt | [076-ops-wh-e11-sau-luu-1366](img/flow/076-ops-wh-e11-sau-luu-1366.png), [077-ops-wh-e11-sau-luu-390](img/flow/077-ops-wh-e11-sau-luu-390.png) |
| 7 | E15 OPS-WH: Việc kho hôm nay › Xuất cho bếp (14/12) | 1778 ms · Trang chủ › Quản lý Kho › Việc kho hôm nay Việc kho hôm nay? Lập phiếu xuất Tự in tem khi lưu NHẬP Nhận hàng 3 Sơ chế 1 Nhập kho 0 XUẤT Xuất cho bếp 7 Cuối ngày 1 Việc khác 2 Đã xong 96 Người làm: Kho bảo quản cấp trước · Nhân viên kho xuất phần thiếu Phiếu xuất bổ sung / khác hôm nay Số phiếu Loại Mẻ / lý do Hàng xuất Trạng thái PX-261214-0062 15:33 · Administrator (admin) Khác [DEMO] mẫu thử QC [DEMO] Rau cải DEMOKX7859RC (sơ chế) 0,5 [DEMO] kg KX7859 Nháp PX-261214-0061 15:33 · Administrator (admin) Bổ sung ME-280713-TRUA-02 [DEMO] Cơm trắng DEMOKX7859COM [DEMO] rơi vãi khi nấu [D | Đạt | [086-ops-wh-e15-xuat-cho-bep-1366](img/flow/086-ops-wh-e15-xuat-cho-bep-1366.png), [087-ops-wh-e15-xuat-cho-bep-390](img/flow/087-ops-wh-e15-xuat-cho-bep-390.png) |
| 8 | E15 OPS-WH: Xuất cho bếp › chọn ca Tối 14/12 | Nguyên liệu Cần cho mẻ ① Kho bảo quản cấp ② Kho xuất Bếp nhận ▾ ME-261214-TOI-05 Cơm trắng nấu 12:00 · LS-261213-0078 Gạo Nhật 229,76 kg Không có 229,76 PX-261213-0072 · phiếu ca chung 3 mẻ Lô LO-261213-NCCHHK-01 Nháp – chờ ghi sổ Chưa cân Quét lô ▾ ME-261214-TOI-06 Củ đậu nấu 12:00 · LS-261213-0079 ổi 159,56 kg Không có 159,56 PX-261213-0073 · phiếu ca chung 3 mẻ Lô LO-261209-TDK-14 Nháp – chờ ghi sổ Chưa cân Quét lô ▾ ME-261214-TOI-12 Cơm trắng nấu 13:00 · LS-261213-0078 Gạo Nhật 229,76 kg Không có 229,76 PX-261213-0072 · phiếu ca chung 3 mẻ Lô LO-261213-NCCHHK-01 Nháp – chờ ghi sổ Chưa cân  | XEM | [088-ops-wh-e15-ca-toi-1366](img/flow/088-ops-wh-e15-ca-toi-1366.png), [089-ops-wh-e15-ca-toi-390](img/flow/089-ops-wh-e15-ca-toi-390.png) |
| 9 | E15 OPS-WH: Ghi sổ xuất Tối (KS-261214: 2 phiếu nháp – Gạo Nhật 3 mẻ cơm, "ổi" cho 3 mẻ Củ đậu – chưa quét lô) | hộp: Ghi sổ xuất kho cả ca Ghi sổ 2 phiếu xuất Nháp của Tối (kế hoạch KS-261214)? Còn 2 dòng chưa quét lô – hệ thống xuất theo lô gợi ý. Tồn kho bị trừ, giữ chỗ giảm theo số xuất; ghi sổ xong không hoàn tác được. Hủy Ghi sổ · Đã ghi sổ 2 phiếu xuất của ca ‖ Nguyên liệu Cần cho mẻ ① Kho bảo quản cấp ② Kho xuất Bếp nhận ▾ ME-261214-TOI-05 Cơm trắng nấu 12:00 · LS-261213-0078 Gạo Nhật 229,76 kg Không có 229,76 PX-261213-0072 · phiếu ca chung 3 mẻ Lô LO-261213-NCCHHK-01 Đã ghi sổ Chưa cân ▾ ME-261214-TOI-06 Củ đậu nấu 12:00 · LS-261213-0079 ổi 159,56 kg Không có 159,56 PX-261213-0073 · phiếu ca ch | Đạt | [090-ops-wh-e15-hop-ghi-so-1366](img/flow/090-ops-wh-e15-hop-ghi-so-1366.png), [091-ops-wh-e15-sau-ghi-so-toi-1366](img/flow/091-ops-wh-e15-sau-ghi-so-toi-1366.png), [092-ops-wh-e15-sau-ghi-so-toi-390](img/flow/092-ops-wh-e15-sau-ghi-so-toi-390.png) |
| 10 | 3.Z quyền âm: dán URL 12 màn nhạy cảm không có trong menu | Tất cả bị chặn (adm-user:chặn, adm-usergroup:chặn, acc-voucher:chặn, crm-billing:chặn, scm-purchase:chặn, prod-kitchen-today:chặn, dash-exec:chặn, hr-attendance:chặn, crm-contract:chặn, qc-inspection:→qc-book, log-route:chặn, int-outbound:chặn) | Đạt |  |
| 11 | OPS-WH 3.1 A Trang đầu Việc kho hôm nay (scm-today) | 25986 ms · nút: · | Đạt | [199-ops-wh-ops-wh-scm-today-1366](img/flow/199-ops-wh-ops-wh-scm-today-1366.png), [200-ops-wh-ops-wh-scm-today-820](img/flow/200-ops-wh-ops-wh-scm-today-820.png), [201-ops-wh-ops-wh-scm-today-768](img/flow/201-ops-wh-ops-wh-scm-today-768.png) |
| 12 | OPS-WH 3.1 D Tình trạng kho (scm-inv-balance) | 25966 ms · nút: · | Đạt | [202-ops-wh-ops-wh-scm-inv-balance-1366](img/flow/202-ops-wh-ops-wh-scm-inv-balance-1366.png) |
| 13 | OPS-WH 3.1 D Chứng từ kho (scm-docs) | 25970 ms · nút: · | Đạt | [203-ops-wh-ops-wh-scm-docs-1366](img/flow/203-ops-wh-ops-wh-scm-docs-1366.png) |
| 14 | OPS-WH 3.1 B7 Nhật ký nhiệt độ kho (qc-temperature) | 26049 ms · nút: · | Đạt | [204-ops-wh-ops-wh-qc-temperature-1366](img/flow/204-ops-wh-ops-wh-qc-temperature-1366.png) |

## Vấn đề của vai (0)

Không có.
