# KHO-4.6 – Màn Tồn kho mới (D-187) – handoff

Màn `scm-inv-balance` viết lại ở `app-delicare-client/src/assets/delicare/js/modules/kho-stock.js` (nạp sau `kho-docs.js`, ghi đè đăng ký cũ trong `kho.js`). Trang chi tiết mới `scm-inv-detail` (`APP.D360.page`, không có mục menu – mở từ dòng danh sách, quyền theo `scm-inv-balance`).

## API

| Màn / thao tác | API (khung cũ) | Ghi chú |
|---|---|---|
| Tab Theo mặt hàng, chip "dưới tối thiểu" | `GET api/InventoryBalance/GetSummary?includeZero=` | Thêm trường: `warehouseType`, `categoryId`, `categoryName`, `processState`, `stockValue` (**null** nếu người gọi không có quyền Xem `scm-supplier-material`), `incomingQuantity`, `minimumIsGeneral` (kho không đặt mức riêng → mức chung `Ingredient.MinimumStock / SafetyStock`, trừ kho bảo quản) |
| Tab Theo lô, chip "lô quá / sắp hết hạn" | `GET api/InventoryBalance/GetByLot` | không đổi |
| Tab Đang nhập – sơ chế | `GET api/InventoryBalance/GetSummary?intake=true` + `GetByLot` (`isIntake`) | giai đoạn suy từ `inPrepQuantity` / `qcStatus` |
| Tab Sổ kho, tab Biến động | `GET api/InventoryTransaction/GetLedger` | Trả `InventoryLedgerViewModel` = `InventoryTransactionViewModel` + `createdBy`, `createdByName`; `referenceName` = số chứng từ (phiếu nhập / xuất / chuyển / kiểm kê / sơ chế / hủy hàng). SP `uspInventoryTransaction_GetLedger` thêm cột `CreatedBy` |
| Trang chi tiết | `GET api/InventoryBalance/GetItemOverview?id=<warehouseId>_<ingredientId>` (nhận cả `|`) | `{ item (InventorySummaryModel), canSeeValue, listLot (lô của kho, FEFO; `unitCost` null nếu không xem giá), listIncoming [{purchaseOrderId, purchaseOrderNumber, supplierName, expectedDate, status, ordered, remaining}], generalMinimumStock, generalSafetyStock, policyId, policyMinimumStock, policySafetyStock, policyReorderPoint, policyMaximumStock }` |
| Yêu cầu mua n / Lập phiếu mua n | `POST api/PurchaseRequest/Create` (JSON, `submit:false`) | Quyền: Thêm `scm-purchase` **hoặc** Thêm `scm-stockcount` (NV kho). Người không có Thêm `scm-purchase` → máy chủ bỏ cờ `submit` (yêu cầu Nháp chờ Mua hàng – D-180 i). Lập phiếu mua → mở `scm-purchase?view=new` |
| Kho hôm nay – cột Yêu cầu mua | `GET api/InventoryBalance/GetBelowMin` | `canCreatePurchaseRequest` theo cùng quyền trên |
| Định mức – Đặt / Sửa mức riêng | `POST api/InventoryPolicy/Insert` · `PUT Update` | có sẵn |
| Xuất Excel › Dưới tối thiểu | `GET api/InventoryBalance/ExportBelowMin` | có sẵn |
| Tính lại tồn (quản trị) | `POST api/InventoryBalance/RebuildBalance` | có sẵn |

## Dùng chung

- `APP.khoLotSelect(rows, reload, set)` (kho-docs.js): thanh chọn lô Chuyển kho / Đề xuất hủy / Kiểm kê / Trả NCC / In tem – dùng ở tab Theo lô và tab Lô (FEFO) của trang chi tiết.
- `APP.khoCountLots(s, done)`: lập phiếu kiểm kê đột xuất cho các lô.
- `D.headRow` (detail360.js): nút ⋯ chỉ vẽ khi menu có mục; chỉ có bản sao nút phụ → chỉ hiện trên điện thoại (`.mob-more`).
