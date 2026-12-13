# PREP-2 – Toàn vẹn sơ chế & số lẻ khi nhận (D-194 gói 4)

## API mới (khung cũ)
| Action | Quyền | Dữ liệu | Ghi chú |
|---|---|---|---|
| `POST api/PrepOrder/RepairLines` `[FromForm] DryRun=true` | scm-prep · Sửa | `PrepRepairModel { dryRun, duplicateRemoved, dustRemoved, orderCancelled, skipped, listMessage[] }` | Chuyển đổi 1 lần cho quản trị: gỡ dòng nhập trùng / dòng số lẻ ở phiếu sơ chế Nháp. Chạy thử mặc định, `DryRun=false` để ghi; chạy lại = 0. Không có nút trên giao diện. |
| `POST api/PurchaseOrder/SettleRemainders` `[FromForm] DryRun=true` | scm-po · Sửa | `PurchaseOrderSettleModel { dryRun, orderClosed, listMessage[] }` | Đơn mua "Nhận một phần" mà mọi dòng chỉ còn thiếu số lẻ → Đã nhận đủ. Không có nút. |

## Hành vi đổi (API cũ)
- `PrepOrder/GiveLines`, `ScanLot`, `AddLine`, giao tự động khi nhận hàng: khóa chống trùng – một dòng phiếu nhận / một lô chỉ nằm ở 1 phiếu sơ chế chưa hủy (yêu cầu song song: 1 thành công, 1 báo *Lô … đã nằm trong phiếu sơ chế …*).
- `PrepOrder/Post` / `PostMany`: lô thiếu tồn → thông báo `PrepLotShort` (lô, còn, cần, đơn vị, lý do, cách gỡ).
- `PrepOrder/SetOutput`: `responseMessage` = *Đã ghi {số} {đơn vị} {tên} sau sơ chế – hao hụt {x} % (trung bình 30 ngày / định mức …)* – giao diện hiển thị nguyên văn + " – chờ Kho nhập kho".
- `WarehouseToday/GetIntake`: dòng đơn mua còn ≤ ngưỡng làm tròn không còn ở Chờ nhận; dòng nhận ≤ 0,001 không đi luồng sơ chế; `listAttention` cân kiểm: *Hao hụt lệch trung bình 30 ngày / lệch định mức / vượt ngưỡng chung {x} % – cân kiểm*.
- `GoodsReceipt/CreateMany`: sự cố "Giao thiếu" chỉ lập khi thiếu vượt ngưỡng `Receiving:ShortIncident*`.

## Giao diện
- `receive.js`: ô **Khắc phục chung cho cả xe** (`#rcvVca`) khi nhiệt độ thùng xe ở vùng có điều kiện, gửi vào `remark` từng dòng hàng mát / đông không có nhiệt độ riêng; Hoàn tác có thông báo, tem tự in chờ hết thời gian hoàn tác; tiêu đề "Đơn mua chờ nhận (hôm nay và sắp tới)"; ẩn kho tên bắt đầu `[DEMO]`.
- `kho-today.js`: hộp Cân kiểm nêu mốc so từ `listAttention`; tem nhập kho chờ hết hoàn tác, có thông báo hoàn tác.
- `prep.js`: thông báo cân sau lấy từ máy chủ; cột NCC gộp tên trùng.

## Cấu hình (PROPOSED – BA/PO CONFIRM)
`BusinessRules:Receiving:RoundingQuantity` 0,001 · `RoundingPercent` 0,1 · `ShortIncidentQuantity` 0,1 · `ShortIncidentPercent` 0,5 · `BusinessRules:Prep:NoHistoryMaxWastePercent` 25.

Tự kiểm: `DB/scripts/CHECK_prep_integrity.sql` (kỳ vọng 0 / 0 / 0).
