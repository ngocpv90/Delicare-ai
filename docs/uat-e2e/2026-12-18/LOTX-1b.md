# LOTX-1b – đóng việc còn lại của LOTX-1 (D-197) · UAT giao diện thật 18/12/2026

- Nhánh `feat/LOTX-1b-con-lai` (từ `main` 22dc9197) · API bản nhánh cổng **5198** (DB dev `AppDelicare`) · giao diện `ng serve` **4208** · Chrome headless qua CDP (máy không có Playwright – cùng cách `tools/ui-check/responsive-audit.mjs`).
- Tài khoản thao tác: **uat.ops-wh** (Nhân viên kho, không phải admin). Admin chỉ dùng để chạy `seed-demo` và tạo hàng gạo qua luồng mua hàng (API nghiệp vụ, không chèn SQL).
- Ảnh: `LOTX-1b/` – mỗi bước 1366 + 390. Script: `LOTX-1b/rice-buy.mjs` (tạo dữ liệu), `uat-lotx1b*.mjs` (thao tác giao diện), nhật ký `uat-log*.json`.
- Cấu hình: `Issue:FefoToleranceDaysDry = 30`, `FefoToleranceDaysFresh = 1`, `RequireScanFresh = true` (mặc định).

## Dữ liệu (tạo qua API nghiệp vụ – không SQL)

DB dev không còn gạo khả dụng (gạo [DEMO] cũ đã Ngừng hoạt động, Gạo Nhật đã giữ chỗ hết). Sau khi chạy `seed-demo` (bộ **DEMOSQ88WL**, ngày ăn 05/01/2027 – 255 / 255 đạt), admin mua thêm gạo của bộ đó:
phiếu mua **PM-261218-0010** (130 kg) → duyệt → **PO-261218-0010** gửi NCC → nhận 2 lần (mỗi lần QC hậu kiểm Đạt):

| Lô | Số nhận | HSD | Ghi chú |
|---|---|---|---|
| A `LO-261218-NC00321-05` | 80 kg | 27/01/2027 | lô FEFO (hạn sớm) |
| B `LO-261218-NC00321-06` | 50 kg | 11/02/2027 | muộn hơn A **15 ngày** (≤ 30 – hàng khô không hỏi lý do) |

Kho: `[DEMO] Kho hàng hóa DEMOSQ88WLK`.

## Kịch bản

| # | Kịch bản (AC) | Thao tác (uat.ops-wh) | Kết quả | Ảnh |
|---|---|---|---|---|
| 0 | Tem kiện lô B | In tem lô B, 2 tem › **Tải PDF** | Tải `tem-lo-LO-261218-NC00321-06-….pdf` (%PDF); lô ghi cỡ kiện 25 kg | 01 |
| 1 | Lập phiếu xuất gạo 70 kg | Chứng từ kho › Lập phiếu xuất: Khác, kho [DEMO], gạo 70, lý do › Lưu nháp | Gợi ý **LO-…-05 70** (FEFO) · phiếu **PX-261218-0016** Nháp | 02 |
| 2 | **Gạo 70 kg = 50 + 20 từ 2 lô** | Quét lô: ô **Số lấy từ lô này = 50** rồi quét **lô B**; sau đó quét **lô A** (trống = phần còn lại) | Quét B: "Lô LO-261218-NC00321-06: ghi nhận 50 kg – tách dòng, còn 20 kg chờ quét lô khác" – **không hỏi lý do** (lệch 15 ngày). Quét A: "Đúng lô … – đã xác nhận 1 dòng" → 2 dòng **A 20 · B 50**, cả 2 *Đã quét*, "Đã quét 2 / 2 · đủ" | 03–05 |
| 3 | Ghi sổ | Ghi sổ xuất kho › xác nhận | PX-261218-0016 **Đã xuất** (Issued): dòng A 20 + B 50, đều xác nhận lô; tồn A còn 60, B hết (không bao dở → không mời in tem bao dở – đúng) | 06 |
| 4 | Tem kiện lô A | In tem lô A, 4 tem › Xem tem › Tải PDF | Tem "~20 kg / kiện (lúc nhập)"; tải PDF; lô ghi cỡ kiện 20 | 07 |
| 5 | **Tem bao dở – Tải PDF** (điểm 5) | Lập phiếu xuất gạo 5 kg › **Lưu & ghi sổ** (hàng khô – trừ tự động lô A) | PX-261218-0017 ghi sổ; A còn 55 (không chia hết 20) → tự mở hộp **In tem bao dở** có 4 nút *Để sau · Xem tem · Tải PDF · In tem*; Xem tem: 1 tem cùng mã lô, "BAO DỞ – mở ngày 18/12", không ghi kg; **Tải PDF** → `tem-lo-LO-261218-NC00321-05-….pdf` (%PDF, 54 KB), hộp đóng | 08–12 |
| 6 | Lần sau lấy bao dở trước | Gợi ý xuất 5 kg | `[LO-…-05, 5, bao dở]`; tồn lô A 55 kg, cỡ kiện 20, **còn bao dở** | – |

Lỗi JS: 0 · API 4xx / 5xx: 0 (cả 3 lượt). Ở 390 bốn nút của hộp tem bao dở nằm gọn một hàng (ảnh 12).

## Kiểm khác

- **Điểm 4 – ngưỡng ưu tiên bao dở đọc cấu hình:** `InventoryLotRules.LoadAsync(…, issueRules)` – 12 chỗ gọi trong Services truyền `_rules.Issue`; test `LotxIssueTests.Open_pack_preference_reads_issue_tolerance_from_configuration` (mặc định 30 → không ưu tiên bao dở lệch 60 ngày; cấu hình 90 → ưu tiên; 10 → không).
- **Điểm 5 – máy chủ:** `PrintLabels` với `openPack = true` trả PDF (`%PDF`), không đổi cỡ kiện đã ghi (thêm vào test `Pack_size_is_recorded_on_print_open_pack_label_and_suggestion_takes_open_pack_first`).
- **Điểm 3 – full-flow thật:** `node tools/seed-demo/seed-demo.mjs --base http://localhost:5198 --password …` → **255 / 255 đạt** (bộ DEMOSQ88WL, ngày ăn 2027-01-05).
- **responsive-audit** uat.ops-wh × `scm-docs`, `scm-today`, `scm-inv-balance` × 7 cỡ (390 / 768 / 820 / 1024 / 1180 / 1366 / 1440): **33 lượt · 0 lỗi**.

## Dữ liệu để lại trên DB dev

Bộ seed-demo DEMOSQ88WL; PM-261218-0010 / PO-261218-0010 (gạo 130 kg, đã nhận đủ); lô A `LO-261218-NC00321-05` còn 55 kg (cỡ kiện 20, bao dở), lô B `LO-261218-NC00321-06` hết; PX-261218-0016 (70 kg = A 20 + B 50) và PX-261218-0017 (5 kg) đã xuất.
