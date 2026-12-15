# UAT-FULL-3 – OPS-SCM (uat.ops-scm) – 14/12/2026

**Kết luận vai:** Đạt – E08 lập PM, E10 gửi 6 NCC một lần; dòng mua quá nhỏ; Việc của tôi chậm 6,5 s

## Quét màn (3.Z)

- Đăng nhập form thật: 1455 ms
- Menu: 23 màn; mở chậm > 3 s: không có; bị chặn dù có trên menu: không có; chữ kỹ thuật (bộ lọc nhanh): không có.
- Trang đầu / Việc của tôi (1366 · 820 · 390): [001-ops-scm-viec-cua-toi-1366](img/ops-scm/001-ops-scm-viec-cua-toi-1366.png), [002-ops-scm-viec-cua-toi-820](img/ops-scm/002-ops-scm-viec-cua-toi-820.png), [003-ops-scm-viec-cua-toi-390](img/ops-scm/003-ops-scm-viec-cua-toi-390.png) – chuông 5.

| Màn | Giờ mở (ms) | Ảnh |
|---|---|---|
| Việc của tôi (hr-my) | 2404 | [004-ops-scm-hr-my-1366](img/ops-scm/004-ops-scm-hr-my-1366.png) |
| Hao hụt & nhà cung cấp (dash-waste) | 1140 | [005-ops-scm-dash-waste-1366](img/ops-scm/005-ops-scm-dash-waste-1366.png) |
| Phê duyệt (wf-inbox) | 1117 | [006-ops-scm-wf-inbox-1366](img/ops-scm/006-ops-scm-wf-inbox-1366.png) |
| Trung tâm Agent (ai-agents) | 1386 | [007-ops-scm-ai-agents-1366](img/ops-scm/007-ops-scm-ai-agents-1366.png) |
| Thực đơn tuần (menu-menu) | 1060 | [008-ops-scm-menu-menu-1366](img/ops-scm/008-ops-scm-menu-menu-1366.png) |
| Món ăn (menu-dish) | 1054 | [009-ops-scm-menu-dish-1366](img/ops-scm/009-ops-scm-menu-dish-1366.png) |
| Mua hàng (scm-purchase) | 2190 | [010-ops-scm-scm-purchase-1366](img/ops-scm/010-ops-scm-scm-purchase-1366.png) |
| Đơn mua hàng (scm-po) | 1217 | [011-ops-scm-scm-po-1366](img/ops-scm/011-ops-scm-scm-po-1366.png) |
| Nhà cung cấp (scm-supplier) | 1063 | [012-ops-scm-scm-supplier-1366](img/ops-scm/012-ops-scm-scm-supplier-1366.png) |
| Nguyên liệu (scm-ingredient) | 1111 | [013-ops-scm-scm-ingredient-1366](img/ops-scm/013-ops-scm-scm-ingredient-1366.png) |
| Việc kho hôm nay (scm-today) | 1262 | [014-ops-scm-scm-today-1366](img/ops-scm/014-ops-scm-scm-today-1366.png) |
| Tình trạng kho (scm-inv-balance) | 1147 | [015-ops-scm-scm-inv-balance-1366](img/ops-scm/015-ops-scm-scm-inv-balance-1366.png) |
| Chứng từ kho (scm-docs) | 1444 | [016-ops-scm-scm-docs-1366](img/ops-scm/016-ops-scm-scm-docs-1366.png) |
| Kế hoạch sản xuất (prod-plan) | 1355 | [017-ops-scm-prod-plan-1366](img/ops-scm/017-ops-scm-prod-plan-1366.png) |
| Hậu kiểm QA (qc-review) | 1443 | [018-ops-scm-qc-review-1366](img/ops-scm/018-ops-scm-qc-review-1366.png) |
| Sự cố nhà cung cấp (qc-supplier-issue) | 1069 | [019-ops-scm-qc-supplier-issue-1366](img/ops-scm/019-ops-scm-qc-supplier-issue-1366.png) |
| Sổ ATTP (qc-book) | 1062 | [020-ops-scm-qc-book-1366](img/ops-scm/020-ops-scm-qc-book-1366.png) |
| Định mức bao bì (log-packaging-norm) | 1055 | [021-ops-scm-log-packaging-norm-1366](img/ops-scm/021-ops-scm-log-packaging-norm-1366.png) |
| Tổng quan danh mục (sys-catalog) | 1086 | [022-ops-scm-sys-catalog-1366](img/ops-scm/022-ops-scm-sys-catalog-1366.png) |
| Đơn vị tính (scm-uom) | 1261 | [023-ops-scm-scm-uom-1366](img/ops-scm/023-ops-scm-scm-uom-1366.png) |
| Kho & vị trí (scm-warehouse) | 1069 | [024-ops-scm-scm-warehouse-1366](img/ops-scm/024-ops-scm-scm-warehouse-1366.png) |
| Kho tri thức (knowledge) | 1066 | [025-ops-scm-knowledge-1366](img/ops-scm/025-ops-scm-knowledge-1366.png) |
| Hướng dẫn sử dụng (user-guide) | 1058 | [026-ops-scm-user-guide-1366](img/ops-scm/026-ops-scm-user-guide-1366.png) |

## Các bước đã chạy

| # | Bước | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|
| 1 | E08 OPS-SCM: Việc của tôi + chuông (14/12 chiều) | chuông 5 · Cảnh báo & công việc Tất cả Chờ QA hậu kiểm 395 bản ghi vận hành chờ hậu kiểm, 322 quá hạn Xử lý → Nguyên liệu dưới tồn tối thiểu 2 nguyên liệu có tồn khả dụng dưới mức tối thiểu Xử lý → Lô sắp hết hạn 46 lô còn tồn hết hạn trong 2 ngày tới Xử lý → Lô nguyên liệu đang tạm giữ 2 lô còn tồn đang tạm giữ / QC HOLD – chưa được xuất dùng Xử lý → Kết quả yêu cầu của bạn 1 yêu cầu bạn gửi đã được duyệt / ‖ Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới.  | XEM | [039-ops-scm-e08-viec-cua-toi-1366](img/flow/039-ops-scm-e08-viec-cua-toi-1366.png), [040-ops-scm-e08-viec-cua-toi-390](img/flow/040-ops-scm-e08-viec-cua-toi-390.png), [038-ops-scm-chuong-1366](img/flow/038-ops-scm-chuong-1366.png) |
| 2 | E08 OPS-SCM: thẻ "Ngày mai còn thiếu 13 nguyên liệu" › Lập phiếu mua | #/quan-tri/scm-purchase?view=new&scope=TOMORROW · ‹ Kế hoạch mua tuần Lập phiếu mua Hệ thống điền sẵn phần còn thiếu / dư Ngày giao: T3 15/12 T4 16/12 T5 17/12 T6 18/12 T7 19/12 CN 20/12 T2 21/12 T3 22/12 T4 23/12 Ngày mai Tuần tới Tất cả còn thiếu Nhà cung cấp: tất cả CÔNG TY CỔ PHẦN CHẾ BIẾN THỰC PHẨM DABACO CÔNG TY CỔ PHẦN SỮA BA VÌ CÔNG TY CỔ PHẦN THƯƠNG MẠI VÀ ĐẦU TƯ AMICO CÔNG TY THỰC PHẨM SẠCH THANH HÀ CÔNG TY TNHH CHẾ BIẾN THỰC PHẨM QUỐC KHÁNH VIỆT NAM CÔNG TY TNHH KINH DOANH VÀ THƯƠNG MẠI HHK VIỆT NAM CÔNG TY TNHH NÔNG TRẠI THỰC PHẨM HNH CÔNG TY TNHH SẢN XUẤT ĐẦU TƯ PHÁT TRIỂN NÔNG NG | XEM | [041-ops-scm-e08-lap-phieu-tu-the-1366](img/flow/041-ops-scm-e08-lap-phieu-tu-the-1366.png), [042-ops-scm-e08-lap-phieu-tu-the-390](img/flow/042-ops-scm-e08-lap-phieu-tu-the-390.png) |
| 3 | E08 OPS-SCM: Lập phiếu mua – Ngày mai 15/12: hệ thống điền sẵn 13 dòng thiếu, NCC gợi ý, 4.301.360 đ | T3 15/12 / Tôm size 180 / 228,48 / 27,94 / [5.6] / [Công ty CP Thủy hải sản BNA (gợi ý)] / 112.000 / 627.200 ‖ T3 15/12 / Gạo Nhật / 1.485,28 / 764,16 / [32] / [CÔNG TY TNHH KINH DOANH VÀ THƯƠNG MẠI HHK VIỆT NAM (gợi ý)] / 16.000 / 512.000 ‖ T3 15/12 / Chuối / 489,6 / 46,9 / [12] / [CÔNG TY TNHH THỰC PHẨM DUYÊN HẢI (gợi ý)] / 14.000 / 168.000 ‖ T3 15/12 / má đùi gà file / 542,33 / 33,24 / [13.29] / [CÔNG TY TNHH THỰC PHẨM THÀNH HUÂN (gợi ý)] / 108.000 / 1.435.320 ‖ T3 15/12 / Bí xanh / 113,42 / 111,36 / [113.43] / [HỘ KINH DOANH VŨ THỊ HIỀN 92] / 9.000 / 1.020.870 | Đạt | [043-ops-scm-e08-form-lap-phieu-1366](img/flow/043-ops-scm-e08-form-lap-phieu-1366.png) |
| 4 | E08 OPS-SCM: Lập phiếu & gửi duyệt | · #/quan-tri/scm-purchase?pm=6257b2ad-6c80-4eed-b527-d62d1abb1fb0 · ‹ Phiếu mua Phiếu mua PM-261214-0041 Chờ duyệt Lập 14/12 15:44 · [UAT] Hoàng Văn Em (uat.ops-scm) Tổng tiền phiếu 4.301.360 đ NCC × ngày giao 6 6 phần chờ duyệt Dòng hàng 13 Giao sớm nhất 15/12 hạn gửi 20:00 14/12 Phiếu mua – 1 ngày giao, 6 NCC Nhà cung cấp Ngày giao Dòng Thành tiền (đ) Ghi chú Quyế | Đạt | [044-ops-scm-e08-sau-gui-duyet-1366](img/flow/044-ops-scm-e08-sau-gui-duyet-1366.png) |
| 5 | E10 OPS-SCM: sau khi COO duyệt – Việc của tôi / chuông | chuông 5 · Cảnh báo & công việc Tất cả Chờ QA hậu kiểm 395 bản ghi vận hành chờ hậu kiểm, 322 quá hạn Xử lý → Nguyên liệu dưới tồn tối thiểu 2 nguyên liệu có tồn khả dụng dưới mức tối thiểu Xử lý → Lô sắp hết hạn 46 lô còn tồn hết hạn trong 2 ngày tới Xử lý → Lô nguyên liệu đang tạm giữ 2 lô còn tồn đang tạm g ‖ Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới. Chào [UAT] Hoàng Văn Em · Thứ Hai 14/12 · 15:46 Còn 17 việc với nhà cung cấp · 1 việc khác Hàng giao | Đạt | [057-ops-scm-e10-viec-cua-toi-1366](img/flow/057-ops-scm-e10-viec-cua-toi-1366.png), [058-ops-scm-e10-viec-cua-toi-390](img/flow/058-ops-scm-e10-viec-cua-toi-390.png), [056-ops-scm-chuong-1366](img/flow/056-ops-scm-chuong-1366.png) |
| 6 | E10 OPS-SCM: Mua hàng › tab Gửi NCC | Trang chủ › Mua hàng › Mua hàng Mua hàng? Lập phiếu mua (122) Tải lại Kế hoạch mua tuần 122 ô thiếu Phiếu mua 3 chờ duyệt Gửi NCC 6 cần gửi 3 phiếu mua còn chờ duyệt – phần đó chưa hiện ở đây. Mỗi dòng = 1 nhà cung cấp × 1 ngày giao, gộp mọi phần đã duyệt chưa gửi từ các phiếu → nhà cung cấp nhận 1 tin. Đã gửi rồi thì phần duyệt sau là Đơn bổ sung / Báo giảm. Xếp theo hạn gửi. Giao T3 15/12 Hạn gửi 20:00 14/12 (hôm nay) 6 NCC · 4.301.360 đ Sao chép cả ngày & ghi đã gửi Ghi đã gửi cả ngày Nhà cung cấp Loại Gộp từ phiếu Dòng Tổng (đ) ▸Công ty CP Thủy hải sản BNA Đơn bổ sung PM-261214-0041 PO-261 | Đạt | [059-ops-scm-e10-tab-gui-ncc-1366](img/flow/059-ops-scm-e10-tab-gui-ncc-1366.png), [060-ops-scm-e10-tab-gui-ncc-390](img/flow/060-ops-scm-e10-tab-gui-ncc-390.png) |
| 7 | E10 OPS-SCM: Gửi NCC › Giao 15/12 › Sao chép cả ngày & ghi đã gửi (6 NCC, đơn bổ sung) | Đã sao chép tin và ghi đã gửi qua Zalo: 6 / 6 nhà cung cấp – dán vào Zalo để gửi · tin: Kính gửi Công ty CP Thủy hải sản BNA, DELI-CARE đặt BỔ SUNG theo đơn PO-261214-0050 – giao Thứ Ba 15/12/2026: 1. Tôm size 180: 5,6 kg × 112.000 = 627.200 đ Tổng: 627.200 đ chưa VAT Nhờ anh/chị xác nhận lại giúp DELI-CARE. Cảm ơn! ──────── Kính gửi CÔNG TY TNHH KINH DOANH VÀ THƯƠNG MẠI HHK VIỆT NAM, DELI-CARE đặt BỔ SUNG theo đơn PO-261214-0051 – giao Thứ Ba 15/12/2026: 1. Gạo Nhật: 32 kg × 16.000 | Đạt | [061-ops-scm-e10-sau-gui-ca-ngay-1366](img/flow/061-ops-scm-e10-sau-gui-ca-ngay-1366.png), [062-ops-scm-e10-sau-gui-ca-ngay-390](img/flow/062-ops-scm-e10-sau-gui-ca-ngay-390.png) |
| 8 | E10 OPS-SCM: Việc của tôi sau khi gửi | Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới. Chào [UAT] Hoàng Văn Em · Thứ Hai 14/12 · 15:47 Còn 11 việc với nhà cung cấp · 1 việc khác Hàng giao Thứ Ba 15/12 Cần làm 12 Chờ người khác 3 Tin báo 2 Đã xong hôm nay 0 Mọi nhóm việc (12) Mua hàng (11) Kho (1) Sắp theo hạn – gấp lên đầu Việc Từ Hạn Công thức món Nem rán đổi từ 14/12 – 1 nguyên liệu MON-0292-V3 thay MON-0292-V2 – kế hoạch mua đã tính theo bản mới; lập phiếu mua bổ sung / báo NCC giảm nếu cần Mu | XEM | [063-ops-scm-e10-viec-cua-toi-sau-1366](img/flow/063-ops-scm-e10-viec-cua-toi-sau-1366.png) |
| 9 | 3.Z quyền âm: dán URL 11 màn nhạy cảm không có trong menu | Tất cả bị chặn (adm-user:chặn, adm-usergroup:chặn, acc-voucher:chặn, crm-billing:chặn, prod-kitchen-today:chặn, dash-exec:chặn, hr-attendance:chặn, crm-contract:chặn, qc-inspection:→qc-book, log-route:chặn, int-outbound:chặn) | Đạt |  |
| 10 | OPS-SCM 3.3 A Việc của tôi (hr-my) | 40940 ms · nút: · | Đạt | [209-ops-scm-ops-scm-hr-my-1366](img/flow/209-ops-scm-ops-scm-hr-my-1366.png) |
| 11 | OPS-SCM 3.3 D Đơn mua hàng (scm-po) | 25877 ms · nút: · | Đạt | [210-ops-scm-ops-scm-scm-po-1366](img/flow/210-ops-scm-ops-scm-scm-po-1366.png) |
| 12 | OPS-SCM 3.3 B5 Nhà cung cấp (bảng giá) (scm-supplier) | 25868 ms · nút: · | Đạt | [211-ops-scm-ops-scm-scm-supplier-1366](img/flow/211-ops-scm-ops-scm-scm-supplier-1366.png) |

## Vấn đề của vai (0)

Không có.
