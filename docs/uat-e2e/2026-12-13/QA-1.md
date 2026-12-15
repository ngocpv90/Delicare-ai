# Biên bản nghiệm thu QA-1.2 → 1.7 – QA là hậu kiểm (13/12/2026)

Nhánh `feat/QA-1.2-hau-kiem` (tách từ main `374814cd`). DB dev localdb `AppDelicare`, tài khoản `uat.qa`, `uat.ops-kit`, `uat.ops-wh`, `uat.coo`. Chạy bằng Playwright có giao diện. Mockup: `docs/frontend-handoff/assets/qa-hau-kiem/index.html`.

## 1. Kết quả chung

| Kiểm | Kết quả |
|---|---|
| `dotnet test` (4 luồng) | **1178 / 1178 đạt** |
| `full-flow.http` | **241 / 241 đạt** (thêm mục 19: bảng hậu kiểm, Không đạt thiếu hành động → 400, quyết định tạm giữ sai → 400) |
| Build FE (`ng build`) | đạt |
| responsive-audit 7 cỡ (390 / 768 / 820 / 1024 / 1180 / 1366 / 1440) – 5 màn × 4 vai | **56 lượt đo, 0 lượt lỗi** (gồm luật chữ tiếng Anh / mã, chữ kỹ thuật, thẻ chỉ số) – [QA-1/RESP.md](QA-1/RESP.md) |
| Script dữ liệu | `FoodSafetyQa_seed.sql` (bỏ "(QA 4.x)" trong tên bộ kiểm tra) chạy 2 lần: lần 2 = 0 tên cũ. CodeGen `--layers security` + D79 (`DryRun=0`, 2 lần) + `CHECK_menu_permission.sql` = 0 (QA-1.5) |

## 2. Bảng B – việc QA / vận hành (đối chiếu mockup)

| # | Việc | Vai | Kết quả | Bằng chứng |
|---|---|---|---|---|
| 1 | QA vào thẳng "Hậu kiểm QA" từ trang đầu | uat.qa | Đạt – `APP.home` QA → `qc-review`; 4 tab (Chờ hậu kiểm · Không đạt / tạm giữ · Sự cố NCC · Đã hậu kiểm), chỉ số cạnh tên | [01 1366](QA-1/img/01-qa-hau-kiem-1366.png) · [01 390](QA-1/img/01-qa-hau-kiem-390.png) ↔ [mockup](QA-1/img/m01-qa-hau-kiem-1366.png) |
| 2 | Thấy đủ 8 loại (Hàng nhập, Sơ chế, Mẻ, Lưu mẫu, Kiểm tra ca, Nhiệt độ, Khay, Giao) xếp theo ưu tiên, quá hạn | uat.qa | Đạt – 303 dòng chờ trên DB dev, lọc theo loại | 01 |
| 3 | Đạt nhiều dòng một lần + Hoàn tác | uat.qa | Đạt – chọn 2 → "Đạt 2" → thông báo có Hoàn tác → hoàn tác trả 2 dòng về Chờ | [05](QA-1/img/05-qa-chon-nhieu-1366.png) · [06](QA-1/img/06-qa-dat-hoan-tac-1366.png) · [09 Đã hậu kiểm](QA-1/img/09-qa-da-hau-kiem-1366.png) |
| 4 | Không tự hậu kiểm việc mình ghi | uat.qa | Đạt – máy chủ bỏ qua dòng do chính người hậu kiểm ghi (test `QcReviewQa1Tests`) | test |
| 5 | Không đạt: lý do + hành động (sự cố / trả NCC · giao việc khắc phục · tạm giữ khẩn cấp) | uat.qa | Đạt – hộp Không đạt; không chọn hành động → máy chủ trả 400 "Chọn ít nhất một hành động…" | [07 1366](QA-1/img/07-qa-khong-dat-hop-1366.png) · [07 390](QA-1/img/07-qa-khong-dat-hop-390.png) |
| 6 | Không đạt hàng nhập đã dùng → lô còn lại Tạm giữ + sự cố NCC + phiếu trả NCC | uat.qa (API) | Đạt – lô LO-261212-NCCAVINA-02 tạm giữ, sự cố NCC AVINA, phiếu trả Nháp (lý do DAMAGED), ghi chú dòng = lý do QA | `qa_gr.mjs` |
| 7 | Giao việc khắc phục → khu Bếp thấy ở Việc của tôi, ghi khắc phục → QA được báo | uat.qa → uat.ops-kit | Đạt – thẻ "Khắc phục ATTP" → Ghi khắc phục (bắt buộc ghi chú) → "Đã ghi khắc phục – QA được báo", thẻ biến mất | [10 1366](QA-1/img/10-bep-viec-khac-phuc-1366.png) · [10 390](QA-1/img/10-bep-viec-khac-phuc-390.png) · [11](QA-1/img/11-bep-ghi-khac-phuc-1366.png) |
| 8 | Tạm giữ khẩn cấp → COO Thả / Đề xuất hủy | uat.coo | Đạt – tab Không đạt / tạm giữ có nút Thả / Đề xuất hủy; Thả lô ổi → "Đã thả" | [08 1366](QA-1/img/08-coo-su-co-1366.png) · [08 390](QA-1/img/08-coo-su-co-390.png) ↔ [mockup](QA-1/img/m08-coo-su-co-1366.png) |
| 9 | Nhắc quá hạn hậu kiểm / quá hạn quyết định tạm giữ | job | Đạt – `BotWatchService` + chuông `QcReviewOverdue` (theo quyền, tối đa 1 tin / 4 giờ), quá `Qc:HoldDecideHours` báo COO + CEO | test + NotificationCatalog |
| 10 | Vận hành ghi ATTP ở một màn, chỉ thấy khu mình | uat.ops-kit / uat.ops-wh | Đạt – "Ghi ATTP hôm nay": Bếp 3 tab (Kiểm tra theo ca · Nhiệt độ · Vệ sinh khay), Kho 2 tab, lọc theo khu (`APP.qcAreaOk`) | [02 Bếp](QA-1/img/02-bep-ghi-attp-1366.png) · [02 390](QA-1/img/02-bep-ghi-attp-390.png) ↔ [mockup](QA-1/img/m02-bep-ghi-attp-1366.png); [04 Kho](QA-1/img/04-kho-ghi-attp-1366.png) · [04 390](QA-1/img/04-kho-ghi-attp-390.png) ↔ [mockup](QA-1/img/m04-kho-ghi-attp-1366.png) |
| 11 | Bếp hôm nay / Việc kho hôm nay có chỉ số "n lượt ATTP đến hạn"; bỏ nhóm "Chờ QA" | uat.ops-kit / uat.ops-wh | Đạt – "21 lượt ATTP đến hạn" / "1 lượt ATTP đến hạn"; không còn chữ "Chờ QA" | [12](QA-1/img/12-bep-chi-so-attp-1366.png) · [12 390](QA-1/img/12-bep-chi-so-attp-390.png) · [13](QA-1/img/13-kho-chi-so-attp-1366.png) · [13 390](QA-1/img/13-kho-chi-so-attp-390.png) |
| 12 | Sổ ATTP 6 tab, In / Xuất | uat.qa | Đạt – Hàng nhập · Kiểm tra ca / mẻ · Nhiệt độ · Vệ sinh khay · Lưu mẫu · Hậu kiểm QA | [03 1366](QA-1/img/03-qa-so-attp-1366.png) · [03 390](QA-1/img/03-qa-so-attp-390.png) ↔ [mockup](QA-1/img/m03-qa-so-attp-1366.png) |
| 13 | Route cũ về đúng tab mới | mọi vai | Đạt – `#/qc-temperature` → `qc-record?tab=temp`; `qc-inspection` → `qc-book?tab=gr`… (`APP.qcOldRoute`) | Playwright |
| 14 | Menu Chất lượng 6 → 5; 3 mục Phê duyệt QA thành quyền ẩn, không ai mất quyền | – | Đạt – `HiddenKeepRights`, `D79MatrixSqlTests`, `CHECK_menu_permission` = 0 | test |

## 3. Mã vấn đề UAT-FULL-1 đã đóng

| Mã | Nội dung | Đóng bằng | Bằng chứng |
|---|---|---|---|
| QA-E14-1 🟠 | QA không có màn hậu kiểm, hàng ưu tiên ghi "Tự đạt" | Màn `qc-review` + API `QcReview/*` | Bảng B 1 → 9 |
| QA-E14-2 🟡 | Lô Tạm giữ vẫn "Khả dụng 450" | Khả dụng = 0 khi lô bị chặn (`ScmOverviewRules.BalancesAsync`, `MaterialLotService.GetList`) | Lô Quýt LO-261212-NCCAVINA-03 tạm giữ: "Tồn thực 1,89 kg · Khả dụng 0" – [14](QA-1/img/14-lo-tam-giu-kha-dung-1366.png); test `QcReviewQa1Tests` |
| QA-E14-3 🟡 | Sự cố cũ lên trước; sự cố "Giao thiếu" số lẻ | Xếp Mới / quá hạn trước, rồi mới nhất; ngưỡng `Receiving.IsShortIncident` (PREP-2) | test thứ tự sự cố; tab Sự cố NCC |
| QA-E14-4 🟡 | Lập sự cố phải chọn lại NCC + chứng từ | Nút "Lập sự cố NCC" trên trang lô / phiếu nhập điền sẵn NCC + phiếu nhập + mô tả lô; ô tìm NCC khi lập từ danh sách | [15 1366](QA-1/img/15-lap-su-co-dien-san-1366.png) · [15 390](QA-1/img/15-lap-su-co-dien-san-390.png) – NCC AVINA, Phiếu nhập PN-261212-0033, "Lô LO-261212-NCCAVINA-03 – Quýt: " |

## 4. Dữ liệu DB dev đổi do kiểm thử
Thêm dấu hậu kiểm (AuditChange `QaReview / QaFixTask / QaFixDone / QaHold / QaHoldDecide`); lô ổi tạm giữ rồi thả; lô Quýt LO-261212-NCCAVINA-03 còn tạm giữ khẩn cấp (chờ COO); 1 sự cố NCC AVINA + 1 phiếu trả NCC Nháp; tên 2 bộ kiểm tra bỏ "(QA 4.x)".

## 5. Chưa làm / còn rủi ro
- **GAP-QA-01** (DECISIONS, PROPOSED): kho chưa có bộ kiểm tra khu WAREHOUSE → tab "Kiểm tra theo ca" của Kho đang trống; cần anh duyệt danh mục câu kiểm tra kho (dữ liệu cấu hình, không thêm bảng).
- `uat.ops-log` (giao < 60 °C → khắc phục) chỉ kiểm qua test / API, chưa bấm tay trên giao diện lượt này; chạy lại ở UAT-FULL-2 (E-giao hàng).
- HDSD Kho / Bếp / COO mới thêm mục QA chung (06_QC_ATTP mục 3b), chưa viết lại từng tài liệu theo vai; UAT_ROLES chưa cập nhật.
- BUSINESS_FLOW_MAP đã sửa local (không commit theo quy ước).
- Catalog API (`DELICARE_API_Catalog.xlsx`) chưa cập nhật dòng QA – máy chưa có openpyxl; ghi lại để cập nhật cùng GOLIVE-1.
