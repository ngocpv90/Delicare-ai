# KHO-2.5 – Chuyển kho 2 bước (D-164 f, l – GAP-SCB-08)

Màn `#/scm-transfer` (Quản lý Kho › Chuyển kho) – engine `modules/transfer.js`. Quyền: OPS-WH / OPS-SCM-HEAD Thêm + Sửa + Xuất, OPS-KSTORE Thêm + Sửa, CEO / COO / FIN-ACC xem (Seeds.Menu5).

| Chức năng | API (khung cũ) | Ghi chú |
|---|---|---|
| Danh sách phiếu | `GET StockTransfer/GetList?status=&warehouseId=&searchText=&fromDate=&toDate=&page=&pageSize=` | Phạm vi nhà máy (kho đi hoặc đến); Đang chuyển → Nháp → mới nhất; `kind` = RETURN (kho bảo quản trả về Kho) / TRANSFER; `canEdit`, `canReceive`, `lossValue` |
| Chi tiết | `GET StockTransfer/GetDetail?id=` | `listLine` (lô, hạn, số xuất / nhận, `lossQuantity`; Nháp kèm `availableQuantity` ở kho đi) |
| Ô chọn kho | `GET StockTransfer/GetWarehouses` | `inScope` = kho đi chọn được; kho đến = mọi kho đang dùng |
| Tạo phiếu | `POST StockTransfer/Create` (JSON) | `{ fromWarehouseId, toWarehouseId, note, ship, listLine: [{ ingredientId, lotId?, quantity, unitId? }] }` – `ship = true` xuất luôn |
| Thêm / sửa dòng | `POST StockTransfer/SaveLine` (form) | `id` + `code` (quét tem – số = toàn bộ khả dụng của lô) hoặc `ingredientId` [+ `lotId`] + `quantity`; `lineId` + `quantity` = sửa số; quét lại cùng lô không cộng dồn |
| Bỏ dòng | `POST StockTransfer/RemoveLine` (form `lineId`) | Chỉ phiếu Nháp |
| Xuất chuyển | `POST StockTransfer/Ship` (form `id`) | TRANSFER_OUT theo lô / vị trí; dòng không lô chia FEFO (tách dòng) |
| Nhận chuyển / Nhận lại | `POST StockTransfer/Receive` (JSON `{ id, note, listLine: [{ lineId, receivedQuantity }] }`) | Dòng không gửi = nhận đủ; nhận > xuất → 400; thiếu → WASTE "Hao hụt vận chuyển" |
| Hủy | `POST StockTransfer/Cancel` (form `id`, `reason`) | Nháp: hủy luôn; Đang chuyển: lý do ≥ 3 ký tự, hàng về lại kho đi |

- CRUD chung `StockTransfer/Insert`, `StockTransferLine/Insert|Update|Delete` trả 400 "chỉ tạo / sửa bằng các nút…".
- Kho bảo quản Nhận dư: dòng có `sourceLotId` gửi thêm `unopened` + `returnToMain` (`KitchenStore/ReceiveLeftover`) – nút 3 lựa chọn Đã mở / Nguyên bao – giữ tại bếp / Nguyên bao – trả về Kho.
- Thẻ việc `WH_TRANSFER_BACK` / `WH_TRANSFER_IN` (Kho hôm nay, Kho bảo quản hôm nay, Việc của tôi): `actionParams.id`, `link = #/scm-transfer?id=` → FE mở thẳng hộp nhận (`APP.transferReceive`).
