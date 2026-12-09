# SCB-3 – Đơn mua tuần + đơn phát sinh + báo giá tháng + khóa thực đơn (D-161 f, g; D-162 h, i; D-166 e)

Ngày: 2026-12-09 · Nhánh `feat/SCB-3-weekly-po`

## Dữ liệu
- Migration `DB/migrations/20261209_03_purchase_order_weekly.sql` (GAP-SCB-06, anh duyệt): `PurchaseOrder.WeeklyOrderNo varchar(30) NULL` + `PurchaseOrder.OrderKind varchar(20) NOT NULL DEFAULT 'DAILY'` (CHECK `DAILY` / `WEEKLY` / `ADHOC`, index lọc theo WeeklyOrderNo). PO cũ = DAILY.
- Số đơn tuần **`DT-YYMMDD-NNN`** (ngày thứ Hai, G1 – `DocumentKind.WeeklyPurchaseOrder`, BUSINESS_RULES §11): một số cho cả tuần, mọi NCC (SCB-3-Q1 PROPOSED). Đề nghị mua của tuần mang thẻ `[ĐƠN TUẦN DT-…]` trong ghi chú; PO lập / gộp từ đó → `OrderKind = WEEKLY`. PO mới lập cho tuần đã chốt (khách tăng suất) → `ADHOC` + ghi chú "Đơn phát sinh của đơn tuần DT-… – Khách X +30 suất".
- Không thêm bảng (GAP-SCB-10 PROPOSED) – `AuditChange`:
  - chốt đơn tuần `PurchaseWeeklyOrder` / `LOCK yyyy-MM-dd` (số DT, giờ, ảnh số suất từng khách);
  - điều chỉnh % theo khách × tuần `ForecastAdjust` / `ADJ yyyy-MM-dd` (IdChange = khách);
  - chốt / mở khóa báo giá tháng `SupplierPriceMonth` / `LOCK|UNLOCK yyyy-MM`.

## Cấu hình
| Khóa | Mặc định | Ý nghĩa |
|---|---|---|
| `BusinessRules:Purchase:WeeklyOrder` | false | Bật đặt hàng theo tuần. Tắt → kế hoạch mua cuốn chiếu theo ngày như cũ, tab Đơn tuần ẩn, PO luôn DAILY. |
| `BusinessRules:Purchase:WeeklyCutoff` | `Saturday 17:00` | Giờ job `PurchaseWeeklyOrder` chốt đơn tuần sau. Trước mốc: job 14:00 / 15:00 / 20:30 bỏ qua ô của tuần sau (để đơn tuần lập một lần). |
| `BusinessRules:Purchase:MonthlyQuoteReminderDay` | 25 | Ngày nhắc NCC gửi báo giá tháng sau (job `SupplierQuoteMonthReminder` 09:00 ngày này + ngày cuối tháng). |
| `BusinessRules:Menu:WeeklyLockEnabled` / `WeeklyLockTime` | false / `Friday 17:00` | Khóa sửa thực đơn tuần sau theo giờ (job `MenuWeekLockReminder` 09:00 hôm trước + ngày khóa). Sau khóa: không sửa ô / chép ngày / nhập Excel, chỉ "Đổi món ngày này" có duyệt. |

## API (khung cũ)
| API | Quyền | Mô tả |
|---|---|---|
| `GET api/PurchasePlan/GetBoard` | Xem `scm-requirement` | `head.weeklyOrder` (bool) → hiện tab **Đơn tuần**. |
| `GET api/PurchasePlan/GetWeeklyOrder?WeekStart=&OrganizationUnitId=` | Xem `scm-requirement` | `{ enabled, weekStart, weekEnd, listDay[7], weeklyOrderNo, locked, lockedAt, cutoffAt, menuLocked, menuLockAt, avgPortionsPerDay, totalAmount, toSendCount, pendingCount, sentCount, quoteLocked, quoteMonthLabel, listSupplier[{supplierId, supplierName, totalAmount, listPurchaseOrder[{id, purchaseOrderNumber, deliveryDate, status, statusName, totalAmount}], listLine[{ingredientId, ingredientName, unitName, stock, unitPrice, listQuantity[7], total, amount, explain}]}], listAdhoc[{purchaseOrderId, purchaseOrderNumber, supplierName, deliveryDate, status, statusName, totalAmount, reason, lineSummary, isDecrease}], listAdjust[{customerId, customerName, portions, forecastPortions, pct, reason, byName, at}], listWarning[] }`. WeekStart trống = tuần sau. Chưa chốt → bản xem trước (tính như job, không ghi). |
| `POST api/PurchasePlan/LockWeek` (form `WeekStart`, `OrganizationUnitId`) | Thêm `scm-requirement` | Chốt ngay (không chờ job). Đã chốt / tuần đã qua / quá xa / công tắc tắt → 400. Thực đơn hoặc báo giá tháng chưa khóa → vẫn chốt, kèm cảnh báo. |
| `POST api/PurchasePlan/MarkWeekSent` (form `WeekStart`, `SupplierId?`, `Channel` ZALO/PHONE/EMAIL/OTHER, `Note`) | Sửa `scm-requirement` | Ghi đã gửi NCC cho mọi PO đã duyệt của đơn tuần (hoặc 1 NCC). |
| `POST api/PurchasePlan/SetForecastAdjust` (form `WeekStart`, `CustomerId`, `Pct` −100…100, `Reason`) | Sửa `scm-requirement` | Lý do bắt buộc khi Pct ≠ 0; 0 = bỏ. Áp lên số suất **gợi ý** (dự báo), không đổi đơn khách đã xác nhận. |
| `GET api/PurchasePlan/ExportWeek?WeekStart=` | Xuất `scm-requirement` | Excel `Don-mua-tuan-<tuần>.xlsx`, mỗi NCC một sheet. |
| `GET api/SupplierMaterial/GetQuoteMonth?Month=&SupplierId=` | Xem `scm-supplier-material` | `{ month, label, locked, lockedAt, lockedByName, lockNote, reminderDay, total, up, down, same, missing, new, listRow[{supplierId, supplierName, ingredientId, ingredientName, unitName, prevPrice, price, changePct, change UP/DOWN/SAME/NEW/MISSING, effectiveFrom}] }`. Month trống = tháng sau nếu đã qua ngày nhắc, ngược lại tháng này. |
| `POST api/SupplierMaterial/LockQuoteMonth` / `UnlockQuoteMonth` (form `Month`, `Note`) | Sửa `scm-supplier-material` | Chốt / mở khóa (lý do bắt buộc khi mở). Tháng đã chốt → lưu / sửa giá có hiệu lực chạm tháng đó bị chặn (400). |
| `GET api/Menu/GetWeek` | Xem màn thực đơn tuần | + `lockAt`, `lockNote`; khóa → `editable = false`. |

## Giao diện
- `modules/purchase-weekly.js` (mới, nạp sau `purchase-plan.js` trong `delicare-shell.component.ts`): `APP.purchaseWeekly(el, week, fresh)` – tab **Đơn tuần** trong Kế hoạch mua (D-166 e: không màn riêng). Link thông báo: `#/scm-requirement?tab=weekly&week=yyyy-MM-dd`.
- `purchase-plan.js`: tab thứ 3 chỉ khi `head.weeklyOrder`; trên điện thoại vẫn hiện (tab Toàn cảnh 7 ngày ẩn như cũ).
- `supplier-price.js`: nút **Báo giá tháng** (hộp: tháng ◀ ▶, chip Tăng / Giảm / Giữ giá / Mới / Chưa báo giá, Chốt / Mở khóa) – `APP.quoteMonth()`.
- `menu.js` (Thực đơn tuần): dòng báo "khóa sửa lúc …" / "đã khóa …".

## Job mới (AppDelicare.Job)
`PurchaseWeeklyOrder` (giờ = phần giờ của WeeklyCutoff, chỉ chạy đúng thứ), `MenuWeekLockReminder` (09:00), `SupplierQuoteMonthReminder` (09:00).
