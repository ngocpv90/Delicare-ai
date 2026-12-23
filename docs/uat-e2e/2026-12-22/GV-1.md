# UAT-E2E GV-1 – Tài xế nhận suất · giao suất · thu khay linh hoạt (D-213) – 22/12/2026

Nhánh `feat/GV-1-tai-xe-khay` (từ main `65720975`, sau MENU-7). **Chưa gộp main.** Máy dev: API :5125 + FE :4200 + Job chạy từ worktree nhánh (`tools/uat/start-uat.ps1`), DB dev AppDelicare.

## 1. Kết quả tổng

| Kiểm | Kết quả |
|---|---|
| `dotnet test` (toàn bộ) | **1218 / 1218 đạt** (gồm 13 test mới `Delivery/Gv1DeliveryTests` – mỗi dòng D-213 (m) một test, (n) đủ các chặn) |
| `full-flow.http` (seed-demo, ngày 20/01/2027) | **260 / 260 đạt** – có bước mới: chặn xuất bến khi chưa nhận suất, Nhận suất, tải ảnh biên bản, chặn giao thiếu ảnh, chặn khách nhận ≠ kế hoạch không lý do |
| Đóng vai trên giao diện thật (`tools/uat/gv-1.mjs`, chuyến CX-270407-XE00313-01) | **25 / 25 đạt** (bảng mục 2) |
| `responsive-audit` 7 cỡ (390 / 768 / 820 / 900 / 1024 / 1180 / 1366) – `log-my-trip`, `log-route`, `log-execution`, `crm-reconciliation`, mọi vai có màn | **280 lượt đo · 0 lỗi** (`GV-1/resp-audit.md`) |
| Build FE (`npm run build`) | Xanh |

## 2. Các bước đóng vai (OPS-DRV → OPS-LOG → OPS-DRV → COO, SAL-SALES, OPS-KIT, QA, FIN-ACC)

| # | Kết quả | Bước | Ghi chú |
|---|---|---|---|
| 1 | Đạt | Gán tài xế Tô Văn Yên (uat.ops-drv) cho chuyến CX-270407-XE00313-01 (đã Xếp lên xe) |  |
| 2 | Đạt | Tài xế: Việc bây giờ = "Đếm và nhận suất" |  |
| 3 | Đạt | Nhận suất: đếm thiếu 1 → hiện số từng điểm + lý do lệch |  |
| 4 | Đạt | Nhận đủ 1000 suất → Việc bây giờ = "Đo nhiệt độ và xuất bến" | Đã nhận 1.000 suất lên xe |
| 5 | Đạt | Xuất bến 65 °C → đang giao, điểm có nút Giao suất / Thu khay như nhau | Đã xuất bến |
| 6 | Đạt | Giao suất thiếu ảnh → chặn "Chụp ảnh biên bản…" |  |
| 7 | Đạt | Giao suất có ảnh → điểm "Đã xác nhận suất", chờ khay | Đã giao suất |
| 8 | Đạt | Không lỗi JS / 500 (tài xế) |  |
| 9 | Đạt | Thu 500/1000 khay → hỏi "để ngỏ / để lượt sau" |  |
| 10 | Đạt | Thu một phần → điểm còn khay, thu tiếp được | Đã ghi khay thu về |
| 11 | Đạt | Giao hết suất → chuyến Đã xong (không chờ khay); khay còn lại vẫn thu được, sang Khay cần lấy |  |
| 12 | Đạt | Tab Khay cần lấy có điểm còn khay |  |
| 13 | Đạt | Không lỗi JS / 500 (tài xế – sau giao) |  |
| 14 | Đạt | Điều phối: Khay chờ thu có điểm của chuyến (tìm theo số chuyến) |  |
| 15 | Đạt | Giao tài xế lấy khay → cột Tài xế lấy = Tô Văn Yên | Đã giao tài xế lấy khay |
| 16 | Đạt | Sổ giao hàng › Giao nhận có Kế hoạch / Nhận đi / Lý do lệch / ảnh |  |
| 17 | Đạt | Sổ giao hàng › Khay hộp: xem theo điểm giao |  |
| 18 | Đạt | Không lỗi JS / 500 (điều phối) |  |
| 19 | Đạt | Tài xế: Khay cần lấy gắn nhãn "Giao cho tôi" |  |
| 20–25 | Đạt | COO (log-route, log-execution), SAL-SALES (crm-reconciliation), OPS-KIT, QA (log-execution), FIN-ACC (crm-reconciliation) mở màn không lỗi |  |

Kết thúc chuyến khi **còn điểm chưa giao** không đi qua giao diện ở lượt này (chuyến thử chỉ 1 điểm – giao xong chuyến tự Đã xong); đã có test `M_finishing_a_trip_with_open_points_and_trays`.

## 3. Ảnh – màn thật cạnh mockup (`GV-1/`, mỗi ảnh 1366 + 390)

| Vai | Màn thật | Mockup |
|---|---|---|
| OPS-DRV | `01-tai-xe-da-xep` → `02-nhan-suat-lech` → `03-da-nhan-suat` → `04-dang-giao` → `05-giao-suat-form` → `06-da-giao-cho-khay` → `07-thu-khay-mot-phan` → `08-sau-thu-mot-phan` → `10-chuyen-da-xong` → `11-khay-can-lay` → `12-khay-giao-cho-toi` | `mockup/mockup-ops-drv-trip` |
| OPS-LOG | `20-dieu-phoi-khay-cho-thu`, `21-dieu-phoi-da-giao-tai-xe`, `22…24-so-giao-hang-*`, `25-trang-chuyen` | `mockup/mockup-ops-log-today`, `mockup/mockup-ops-log-book` |
| COO | `30-coo-log-route`, `30-coo-log-execution` | `mockup/mockup-coo-today` |
| SAL-SALES · FIN-ACC | `30-sal-sales-crm-reconciliation`, `30-fin-acc-crm-reconciliation` | `mockup/mockup-sal-sales-recon` |
| OPS-KIT · QA | `30-ops-kit-log-execution`, `30-qa-log-execution` | – |

Khác mockup có chủ đích: tab "Lịch tuần" của tài xế và kế hoạch xe theo tuần thuộc **GV-2** (chờ GAP-GV-01) – chưa làm.

## 4. Lỗi tìm thấy khi đóng vai – đã sửa trong nhánh
1. Ô tìm ở tab Khay chờ thu không tìm theo số chuyến → thêm.
2. Gõ tìm làm mất dấu "đang mở" của tab Giao hàng hôm nay (lỗi có sẵn ở hàm bảng chung với tab liên kết) → sửa ở `core/ui.js` (cờ `active`).
3. Ô chọn ảnh hiện chữ gốc của trình duyệt → nút "Chụp ảnh biên bản".
4. Từ điển trạng thái máy chủ thiếu 5 mã sự kiện mới (test StatusLabels) → thêm.

## 5. Chưa làm / còn rủi ro
- **GV-1.6, GV-1.7, GV-2, GV-3.1–3.3**: bỏ qua theo lệnh (chờ duyệt).
- Anh chốt theo đề xuất (22/12): **GAP-GV-06** (xung đột (f) / (n) – giữ chặn xuất bến khi chưa nhận suất, OPS-LOG nhận thay), **GAP-GV-07** (lệnh agent giao suất cần ảnh + lý do – giữ chặn, bổ sung ở đợt AI), **GAP-GV-08** (đối soát: dòng khớp số tự sang Chờ chốt – đồng ý). Mã cũ ghi nhầm GAP-GV-03/04/05 trùng D-213 (p).
- DB dev có ~120 điểm [DEMO] cũ còn khay (từ các lượt full-flow trước) → tab Khay chờ thu / Khay cần lấy dài; không phải lỗi, nhưng UAT trên DB sạch sẽ ngắn hơn.
- Chưa kiểm trên SQL Server 2022 thật (máy chưa chạy Docker cho lượt này) – test `SqlServer2022CompatibilityTests` xanh.
