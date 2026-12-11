# KHO-4 – Bắt đầu việc từ Tồn kho · "Việc khác" · một màn "Chứng từ kho" (D-185)

Mockup: `docs/frontend-handoff/assets/chung-tu-kho/index.html` (bản 6). Engine: `modules/kho-docs.js` (mới), `modules/kho.js` (Tồn kho), `modules/kho-today.js`, `modules/kstore.js`. **Không thêm bảng / cột, không API ghi mới** – chỉ thêm 3 trường đọc ở `InventoryBalance/GetByLot`.

## 1. Menu Quản lý Kho: 11 → 6 mục

Kho hôm nay · Kho bảo quản hôm nay · Sơ chế hôm nay · Tồn kho · **Chứng từ kho** (`#/scm-docs`, mới) · Tình trạng kho.

- 6 mã cũ `scm-gr`, `scm-issue`, `scm-transfer`, `scm-stockcount`, `scm-supplier-return`, `scm-disposal` **giữ IsActive = 1 và nguyên UserRole** (quyền vẫn kiểm theo từng mã), chỉ thành **tab** của Chứng từ kho:
  máy chủ `MenuTabs.ParentOf` → `("#/scm-docs","Chứng từ kho")`; FE `core/app.js CHILD` (ẩn khỏi menu) + `core/store.js TAB_OF`.
- Quyền mục `scm-docs` sinh từ 6 mã (`Seeds.Menu5.KhoDocTabs`): vai trò có Xem ≥ 1 trong 6 mã → `scm-docs` Xem (+ In / Xuất nếu có ở mã nào đó), không Thêm / Sửa / Xóa. FE dự phòng: `Store.perm('scm-docs')` = `{access:true, tabsOnly:true}` khi có Xem 1 mã tab.
- Route cũ: `#/scm-gr` … `#/scm-disposal` **không có `id`** → `#/scm-docs?tab=<loại>`; có `id` (và `scm-issue?tab=res`, `scm-supplier-return?find=`) → trang / hộp chi tiết đang có. Thẻ việc + Việc của tôi trỏ link cũ vẫn mở đúng.

## 2. Chứng từ kho `#/scm-docs`

| Tab (hiện khi có Xem) | Nguồn | Bấm dòng |
|---|---|---|
| Nhận hàng (`gr`) | `GET GoodsReceipt/GetAll` (giai đoạn `APP.grStage`) | `#/scm-gr-detail?id=` |
| Xuất kho (`issue`) | dữ liệu `MaterialIssue` / `MaterialIssueLine` | hộp chi tiết phiếu xuất |
| Chuyển kho (`transfer`) | `GET StockTransfer/GetList` | `#/scm-transfer?id=` |
| Kiểm kê (`count`) | dữ liệu `StockCount` | `#/scm-stockcount-detail?id=` |
| Trả NCC (`return`) | `GET SupplierReturn/GetList` | `APP.srDetail` (hộp chi tiết ACC-5) |
| Hủy hàng (`disposal`) | `GET StockDisposal/GetList` | hộp chi tiết: Duyệt / Từ chối (`ApprovalRequest/Decide`, người có quyền duyệt `scm-disposal`) · Rút đề xuất (`ApprovalRequest/Cancel`) · Xác nhận đã hủy (`StockDisposal/Confirm`) |

- Cột: Số chứng từ · Lúc · cột 3 theo loại (NCC / nơi nhận / tuyến / loại kiểm / lý do) · Kho · Nội dung · Trạng thái. Số trên tab = chứng từ **đang dở**.
- Thanh công cụ: ô tìm "Tìm số chứng từ, NCC, mặt hàng…" → Kho (Kho hàng hóa / Kho bảo quản + tên kho) → Trạng thái (Đang dở / Đã xong + trạng thái cụ thể) → Ngày (Hôm nay / 7 ngày / Tháng này / Cũ hơn).
- Nút đầu trang "Xuất Excel" theo tab (cần quyền Xuất của mã tab). Tham số: `?tab=gr|issue|transfer|count|return|disposal`, `?st=open`.
- Trang chi tiết mở từ danh sách đặt `APP._back` → nút quay lại về đúng tab / vị trí cuộn; ‹ n / N › theo `UI._nav[<mã tab>]`.

## 3. Tồn kho › Lô & hạn dùng = chỗ bắt đầu việc

`GET InventoryBalance/GetByLot?includeZero=false` – thêm trường đọc **`warehouseType`**, **`supplierId`**, **`supplierName`** (`InventoryLotBalanceModel`).

- Cột: Lô · Mặt hàng · Kho · Tồn · Hạn dùng (nhãn "< 48 giờ" / "Quá hạn") · Nhà cung cấp · Tem (Đã in / Chưa in).
- Lọc: Kho (Kho hàng hóa / Kho bảo quản), Hạn dùng "Sắp / quá hạn (< 48 giờ)", Nhà cung cấp.
- Ô chọn từng dòng + chọn cả trang; lô **Đang nhập – sơ chế không chọn được** (`select.can` / `select.why` mới của `UI.table`).
- Thanh chọn (nút theo quyền từng mã):

| Nút | API | Quy tắc |
|---|---|---|
| Chuyển kho n | `POST StockTransfer/Create` JSON `{ fromWarehouseId, toWarehouseId, ship: true, listLine:[{ingredientId, lotId, quantity, unitId}] }` | Luôn **2 bước** (Xuất chuyển → bên nhận Nhận chuyển); lô khác kho → "Chọn lô của cùng một kho đi."; số > 0 và ≤ tồn lô |
| Đề xuất hủy n | `POST StockDisposal/Propose` từng lô (+ ảnh) | Gửi duyệt, chưa trừ tồn |
| Kiểm kê n | `POST StockCount/Create` (ADHOC, `ListIngredientId`) → `GetDetail` → `PUT RecordCounts` → `POST Submit` | Cùng 1 kho ("Kiểm kê từng kho – chọn lô của cùng một kho."); dòng không chọn ghi = số hệ thống; lỗi → mở hộp đếm có sẵn |
| Trả NCC n | `POST SupplierReturn/Create` từng lô (lý do từ `SupplierReturn/GetList.listReason`) | Chỉ khi các lô cùng 1 NCC ("Chỉ lô cùng 1 NCC, chưa nấu") |
| In tem n | `APP.lotLabels` | |

- Nút đầu trang "Kiểm kê…" (quyền Thêm `scm-stockcount`) → hộp tạo phiếu kiểm kê định kỳ có sẵn (`APP.scmStockCount.create`).
- Điều chỉnh / chuyển trực tiếp `InventoryBalance/Transfer|Adjust` không mở cho nhân viên (giữ 403).

## 4. "Việc khác"

`APP.khoOtherWork(box, { kitchen, done })` – gom 4 loại việc dở theo loại kho:

| Loại | Nguồn | Nút |
|---|---|---|
| Nhận chuyển / Nhận lại | `StockTransfer/GetList` (Đang chuyển, `canReceive`) | `APP.transferReceive` |
| Kiểm kê đang đếm | `StockCount` Draft / Counting | "Đếm tiếp" → `APP.scmStockCount.countModal` |
| Chờ hủy | `StockDisposal/GetList` (đã duyệt, `canConfirm`) | "Xác nhận đã hủy" |
| Trả NCC | `SupplierReturn/GetList` (`RETURN_AGREED`, `canPost`) | "NCC đã nhận" → hộp chi tiết Trả NCC (`APP.srDetail`) để ghi xuất trả |

- Kho hôm nay: tab "Việc khác" (số việc), `?tab=other` mở thẳng.
- Kho bảo quản hôm nay: khối "Việc khác" riêng, chỉ hiện khi có việc.
