# Biên bản kiểm GAP-COL-1 – chuyển thẻ ghi chú sang cột thật (đợt P1, anh duyệt 12/12/2026)

DB dev (LocalDB AppDelicare), API UAT cổng 5125 + FE dev 4200 (`-KitchenStore -KitchenReceive`), tài khoản `uat.*` (không phải admin). Chưa kiểm SQL Server 2022 thật.

## 1. Chuyển dữ liệu (DB dev, chạy thật)

| Bước | Kết quả |
|---|---|
| Migration `20261212_01_note_tag_columns.sql` (lần 1) | Thêm cột + đổ từ thẻ: dòng phiếu NCC 76 · giá 76 · quyết định 76 (duyệt 71, từ chối 4) · đã lên phiếu 36; phiếu PLAN_AUTO 24 (2 có số đơn tuần) · SLIP 47; nguồn dòng PO 263; PO bổ sung 64 · tự duyệt 213; số HĐ NCC 3; xuất bếp: đã nhận 1 · xác nhận lô 5 · lệch FEFO 2; CHECK hao hụt có THAW |
| Migration lần 2 | 0 việc (22 × "0 rows affected") |
| `DB/scripts/GAPCOL1_strip_note_tags.sql` DryRun → chạy | DryRun khớp; gỡ thẻ 887 dòng; lần 2 = 0; còn 5 dòng PO giữ thẻ `[PR:]` nguồn phụ (GAP-COL-1b) |
| `CHECK_menu_permission.sql` | 0 |

## 2. Đóng vai – Mua hàng (chạy lại PM-1) · 18 / 18 đạt

Ngày giao 18/12/2026. NCC chính HỘ KINH DOANH VŨ THỊ HIỀN 92, NCC đổi HTX DV TỔNG HỢP ĐÔNG CAO, TRÁNG VIỆT. Ghi chú `[DEMO] GAP-COL-1`.

| # | Vai trò | Việc | Thực tế | Kết quả |
|---|---|---|---|---|
| 1 | uat.ops-scm | Lập phiếu A (Mướp đắng 5 kg, NCC chính) | PM-261212-0011 | Đạt |
| 2 | uat.ops-scm | Lập phiếu B: Trứng cút (NCC chính) + Mướp đắng đổi NCC khác | PM-261212-0012, 2 nhóm | Đạt |
| 3 | uat.ops-scm | Tự duyệt phiếu A | 400 "Bạn không có quyền duyệt loại yêu cầu này" | Đạt |
| 4 | uat.coo | Hộp duyệt Phiếu mua | Có A, B | Đạt |
| 5 | uat.coo | Duyệt cả phiếu A | Đã duyệt | Đạt |
| 6 | uat.coo | Từ chối nhóm NCC đổi không lý do | 400 "Từ chối phải ghi lý do" | Đạt |
| 7 | uat.coo | Từ chối có lý do | "Đã từ chối 1 phần … – còn 1 phần chờ duyệt" | Đạt |
| 8 | uat.coo | Duyệt phần NCC chính | B = Duyệt một phần; nhóm từ chối hiện lý do | Đạt |
| 9 | uat.ops-scm | Tab Gửi NCC | "Đơn mới" PO-261212-0914 gộp PM-…0011, 0012 | Đạt |
| 10 | uat.ops-scm | Ghi đã gửi (Email) | Đạt | Đạt |
| 11 | uat.ops-scm | Lập phiếu D sau khi đã gửi | PM-261212-0013, `sentAlready = true` | Đạt |
| 12 | uat.coo | Duyệt D | PO-261212-0917 **bổ sung của PO-261212-0914** (cột `SupplementOfId`, `SupplementOfNumber` trên danh sách) | Đạt |
| 13 | uat.ops-scm | Gửi đơn bổ sung (Zalo) | "Đơn bổ sung" · đã gửi | Đạt |
| 14 | uat.ops-wh | Nhận PO-261212-0914 (2 dòng) + số HĐ NCC | PN-261212-0019 | Đạt |
| 15 | uat.qa | Kết luận QC | Posted · số HĐ trên phiếu `[DEMO]HD-GC1-01` | Đạt |
| 16 | uat.ops-wh | Nhận đơn bổ sung | PN-261212-0020 | Đạt |
| 17 | uat.qa | Kết luận QC | Posted · số HĐ `[DEMO]HD-GC1-02` | Đạt |
| 18 | uat.ops-wh | Tìm theo số HĐ NCC: danh sách phiếu nhận (`HD-GC1-02`) + ô tìm màn Nhận hàng (`GetReceivingBundle`, khớp đủ) | 1 phiếu · `matchedBy = invoice` → đúng NCC | Đạt |

Ghi chú: lần chạy đầu bước 14 bị chặn "Không nhận hàng nhà cung cấp thẳng vào kho bảo quản" – do kịch bản chọn kho bảo quản (đúng luật), chạy lại với Kho hàng hóa. Ô tìm danh sách phiếu nhận gõ nguyên `[DEMO]HD…` không ra vì `[ ]` là ký tự đại diện của LIKE – có sẵn ở mọi ô tìm dùng SP, không do task này (số hóa đơn thật không có ngoặc vuông).

**Kiểm cột trong DB** (3 phiếu, 2 đơn, 2 phiếu nhận vừa tạo): `RequestKind = SLIP`; dòng phiếu có `SupplierId`, `UnitPrice`, `DecisionStatus` (APPROVED / REJECTED), `DecidedBy`, `DecidedDate`, `LineKind = INCREASE`, ghi chú dòng trống; dòng PO có `PurchaseRequestId` (PO-0914 có 2 dòng từ 2 phiếu); PO-0917 `SupplementOfId` = PO-0914, ghi chú "Đơn bổ sung cho PO-…" không còn thẻ `[BO_SUNG:]`; phiếu nhận có `SupplierInvoiceNo`, ghi chú không còn `[HĐ NCC]`. Dòng phiếu còn thẻ `[NCC:` / `[GIA:` / `[DUYET` trên toàn DB: 0.

## 3. Đóng vai – Bếp hôm nay (chạy lại SCB-2.3 bước 2–3)

| Vai trò | Việc | Thực tế | Kết quả |
|---|---|---|---|
| uat.ops-kit | Bếp hôm nay 11/12 (bước cân nhận bật) | 66 mẻ, 1 mẻ đã xuất chưa nhận | Đạt |
| uat.ops-kit | Nhận mẻ ME-261211-TRUA-04, Rau dền cân 95 % số Kho xuất | "Đã ghi nhận hàng … 1 dòng lệch" | Đạt |
| uat.ops-kit | Mở lại hộp nhận | Rau dền: xuất 36,71 · bếp nhận 34,88 (đọc từ cột) | Đạt |

DB: `MaterialIssueLine.ReceivedQuantity = 34.879`, ghi chú trống; thẻ `[NHAN:` / `[RD:` còn lại: 0. Rã đông (`ThawedQuantity`) không có dòng đông lạnh trong dữ liệu ngày này – kiểm bằng test `KitchenTodayTests`.

## 4. Giao diện

responsive-audit (390 / 820 / 1180 / 1440):
- `scm-po` (+ chi tiết), `scm-gr`, `scm-purchase` × `uat.ops-scm`, `uat.coo`, `uat.ops-wh`: **56 lượt, 0 lỗi**
- `prod-kitchen-today`, `scm-today` × `uat.ops-kit`, `uat.ops-wh`: **12 lượt, 0 lỗi**

## 5. Tự động

`dotnet test`: 1086 / 1086 + 70 / 70 (SqlServer | Schema) · `full-flow.http`: 226 / 226 · build FE đạt.
