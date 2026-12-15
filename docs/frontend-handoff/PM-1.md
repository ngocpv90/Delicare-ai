# PM-1 – Mua hàng: phiếu mua, một điểm duyệt, gửi NCC gộp (D-180)

Màn: `scm-purchase` (engine `modules/purchase-slip.js`, 3 tab: Kế hoạch mua tuần · Phiếu mua · Gửi NCC) + hộp duyệt `wf-inbox?type=scm-pm`. Khung API cũ, **không thêm bảng / cột** – phiếu mua = `PurchaseRequest` có thẻ `[PHIEU_MUA]`, số `PM-YYMMDD-NNNN`.

## API

| Màn / việc | API (khung cũ) | Quyền | Ghi chú |
|---|---|---|---|
| Kế hoạch mua tuần (lưới 9 ngày) | `GET api/PurchasePlan/GetWeekPlan?FromDate=&Days=&OrganizationUnitId=` | Xem `scm-purchase` | ô: `need / approved / pending / pendingDecrease / short / surplus / status` + `listRequest` (yêu cầu mua nguồn MRP / tồn tối thiểu / bao bì); đầu: `tomorrowGapCount`, `pendingSlipCount`, `toSendCount`, `cutoffTime` |
| Điền sẵn trang Lập phiếu | `POST api/PurchasePlan/GetSlipDraft` (JSON: `scope`, `listCellKey` …) | Thêm `scm-purchase` | gợi ý NCC theo bảng giá / tỷ lệ chia (1 dòng mỗi NCC khi chia), số làm tròn lên mức đặt tối thiểu NCC |
| Lập phiếu & gửi duyệt | `POST api/PurchaseRequest/CreateSlip` (JSON: `note`, `listLine[{ingredientId, requiredDate, quantity, unitId, supplierId}]`) | Thêm `scm-purchase` | số âm = giảm; trả chi tiết phiếu + `listWarning` (dưới mức tối thiểu); ⛔ 0 dòng, thiếu NCC, NCC chưa có giá, ngày đã qua, giao ngày mai sau 20:00 |
| Danh sách phiếu | `GET api/PurchaseRequest/GetSlips?SearchText=&Status=&DeliveryDate=&Page=` | Xem `scm-purchase` hoặc người duyệt `scm-pm` | `Status` ∈ PENDING / APPROVED / PARTIAL / REJECTED |
| Chi tiết phiếu | `GET api/PurchaseRequest/GetSlip?id=` | như trên | `listGroup[]` (key `<supplierId N>:<yyyy-MM-dd>`, amount, decision, reason, purchaseOrderNumber, sentAlready, listLine), `canDecide`, `decideBlockReason` |
| Duyệt / từ chối | `POST api/PurchaseRequest/DecideSlip` (JSON: `id`, `approve`, `listGroupKey` – rỗng = mọi phần còn chờ, `reason`) | Duyệt `wf-inbox?type=scm-pm` (Edit) | từ chối bắt buộc lý do; ⛔ người lập (D-163 K) |
| Bảng Gửi NCC | `GET api/PurchaseOrder/GetSendBoard` | Xem `scm-purchase` | `listToSend[]` / `listSent[]`: NCC × ngày, `kind` NEW / SUPPLEMENT / DECREASE, `listPurchaseOrderId`, `listSlipNumber`, `totalAmount`, `deadlineAt`, `isLate` |
| Tin nhắn gộp | `GET api/PurchaseOrder/GetGroupSendText?ids=` | Xem | |
| Excel mẫu gửi NCC | `GET api/PurchaseOrder/ExportGroup?ids=` | Xuất | tên `Dat_hang_<NCC>_<ddMMyyyy>.xlsx` |
| Ghi đã gửi (nhóm / cả ngày) | `POST api/PurchaseOrder/MarkSentGroup` (JSON: `listPurchaseOrderId`, `channel` ZALO / EMAIL / PHONE / OTHER, `note`) | Sửa | |
| NCC đã xác nhận | `POST api/PurchaseOrder/MarkSupplierConfirmed` | Sửa | như cũ |
| NCC báo thiếu | `POST api/PurchaseOrder/SupplierShort` | Sửa | phần thiếu hiện lại "thiếu" trên kế hoạch |
| Đổi / chia NCC trên dòng | `POST api/PurchasePlan/OverrideSplit` | Sửa | giữ D-166 |

## Đã chặn (máy chủ trả 400)

`PurchaseOrder/Insert`, `PurchaseOrder/Submit`, `PurchaseOrder/CreateFromPick`, `PurchaseOrder/UpdateLines`, `PurchaseRequest/Submit` (yêu cầu mua), `PurchaseRequest/ConvertToPurchaseOrder`, `PurchasePlan/LockWeek`. Màn `scm-po` chỉ xem.

## Link

Link cũ `#/scm-requirement`, `#/scm-pr`, 4 mục duyệt mua cũ (`wf-inbox?type=scm-pr-l1/l2`, `scm-po`, `scm-po-director`) chuyển về tab tương ứng (`core/app.js`). Thẻ việc / bot / agent mở `#/scm-purchase?tab=send&sup=<NCC>&day=yyyy-mm-dd`, `#/scm-purchase?pm=<id>`.


## GAP-COL-1 (12/12/2026) – trường mới, API không đổi nghĩa

- `PurchaseOrder/GetAll`: thêm `supplementOfId`, `supplementOfNumber` (đơn bổ sung của đơn gốc) – `APP.poSupplementOf(r)` đọc trường này, thẻ `[BO_SUNG:]` trong ghi chú chỉ còn dự phòng cho dữ liệu cũ.
- `GoodsReceipt/GetAll`: thêm `supplierInvoiceNo`; ô tìm khớp cả số hóa đơn NCC. `GoodsReceipt/Create` / `CreateMany`: số hóa đơn NCC lưu vào cột (không còn "[HĐ NCC]" trong ghi chú).
- Dòng giảm của phiếu mua vẫn trả `quantity` âm như cũ (máy chủ lưu `LineKind = DECREASE` + số dương).
