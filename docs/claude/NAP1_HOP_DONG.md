# NAP-1 – Hợp đồng giữa hai làn (NAP-1.0)

Người đọc: cửa sổ 2 (màn hình, đối chiếu, ghi đợt 4) và cửa sổ 1 (máy chủ). Nguồn yêu cầu: ROADMAP mục ★ NAP-1. Quyết định: **D-223** (số D-222 anh đã dùng cho "Xuất cho bếp: một lần xuất của ca").
Đổi hợp đồng → sửa tệp này trong commit riêng `NAP-1 doi hop dong`.

## 1. Tệp của từng làn

| Tệp | Làn |
|---|---|
| `Model/Option/MasterImportOptions.cs`, `Model/Request/Custom/MasterImportRequests.cs`, `Model/Model/MasterImportModels.cs`, `Services/Interface/IMasterImport.cs` | 1 (đổi = đổi hợp đồng) |
| `Services/Implement/MasterImport/MasterImportService*.cs`, `MasterImportReader*.cs`, `MasterImportWriters.*.cs`, `WebApi/Controllers/MasterImportController.cs` | 1 |
| `Services/Implement/MasterImport/MasterImportReconcileService.cs` (đang là khung rỗng) | **2** |
| `Services/Implement/MasterImport/MasterImportOpeningWriter.cs` (tạo mới, bảng 22 và 23) | **2** |
| `app-delicare-client/**` của `sys-import` | **2** |
| `ConstantHelper`, `appsettings*`, `ScreenMap`, CodeGen, seed menu, `PROGRESS.md` | 1. Làn 2 cần câu thông báo mới → đặt hằng trong tệp của mình |

Bộ ghi (`IMasterImportWriter`) tự đăng ký DI theo interface, không phải sửa module. Service phụ cần DI thì đặt tên đuôi `Service` và có interface.

## 2. API – `api/MasterImport/<Action>`

Mọi API trả `Result<T>` (`responseCode`, `responseMessage`, `data`) hoặc `Results<T>` (`listData`, `totalRecords`). Lỗi nghiệp vụ = HTTP 200 + `responseCode` 400 + câu báo tiếng Việt. Không có quyền = HTTP 403. POST gửi **form-data**.

| Action | Kiểu | Vào | Ra | Ai gọi được |
|---|---|---|---|---|
| `GetOverview` | GET | – | `MasterImportOverviewModel` | Có quyền Nhập ít nhất một bảng, hoặc quyền duyệt. Chỉ trả bảng người đó có quyền Nhập (người duyệt và người có Nhập `sys-import` thấy đủ) |
| `Check` | POST | `File` (.xlsx) | `MasterImportBatchModel` | Quyền Nhập `sys-import`, **hoặc** quyền Nhập ở màn của mọi bảng có dữ liệu trong tệp |
| `GetBatch` | GET | `batchId` | `MasterImportBatchModel` | Người tải tệp, người có Nhập `sys-import`, người duyệt |
| `GetRows` | GET | `batchId`, `group` = `ERROR`/`WARN`/`ADD`/`EDIT`, `table?`, `page`, `pageSize` (≤ 200) | `Results<MasterImportRowModel>` | như `GetBatch` |
| `Confirm` | POST | `BatchId`, `Key`, `Reason` (trống = bỏ xác nhận; ≥ 5 ký tự) | `MasterImportBatchModel` | như `Check`, chưa gửi duyệt |
| `Load` | POST | `BatchId`, `BackedUp=true` | `MasterImportLoadResultModel` | như `Check`; đợt 1, 2. Khi `InitialLoadEnabled = false` thì dùng cả cho món và khách của đợt 3 (không cần duyệt) |
| `Submit` | POST | `BatchId`, `Note?` | `MasterImportBatchModel` | như `Check`; chỉ đợt 3, 4, 0 lỗi, mọi số lạ có lý do |
| `Approve` | POST | `BatchId`, `BackedUp=true`, `Note?` | `MasterImportLoadResultModel` | Quyền Duyệt `#/wf-inbox?type=sys-import` (mặc định COO), **khác người tải tệp và người gửi** |
| `Return` | POST | `BatchId`, `Reason` | `MasterImportBatchModel` | như `Approve` |
| `Download` | GET | `batchId` | tệp .xlsx | như `GetBatch` |
| `GetTemplate` | GET | – | tệp .xlsx | như `GetOverview` |
| `GetReconcile` (**làn 2**) | GET | – | `MasterImportReconcileModel` | Nhập `sys-import` hoặc người duyệt |
| `SaveBookValue` (**làn 2**) | POST | `Amount`, `Note?` | `bool` | Nhập `sys-import` hoặc người duyệt |
| `GetHistory` (**làn 2**) | GET | – | `Results<MasterImportHistoryModel>` | như `GetOverview`; người của bộ phận chỉ thấy lần do mình tải |

Duyệt từ hộp Phê duyệt chung (`ApprovalRequest/Decide`) cũng chạy đúng bộ xử lý này, nhưng thiếu ô "Đã sao lưu" nên bị từ chối với câu hướng dẫn mở màn Nhập dữ liệu gốc. Ở hộp Phê duyệt chỉ cần nút mở `#/sys-import?batch=<id>`.

### Luồng màn

1. `GetOverview` → `currentWave`, `currentBatch`, `listWave[].state`.
2. `Check` → sang bước Kiểm tra với `batchId`. Tải lại trang: đọc `GetBatch` + `GetRows`.
3. Mỗi "Giữ số này" → `Confirm`; dùng `warnOpenCount` trả về để mở nút.
4. Đợt 1, 2: nút **Nạp** khi `canLoad`. Đợt 3, 4: nút **Gửi duyệt** khi `canSubmit`; người duyệt thấy khi `canDecide`.
5. `Load` / `Approve` trả `loaded=false` → không ghi dòng nào: hiện `responseMessage`, mở lại bước Kiểm tra bằng `GetBatch` (`status = RECHECK`).

`Load` và `Approve` chạy đồng bộ, có thể vài chục giây: đặt thời gian chờ phía web ≥ 180 giây, khóa nút khi đang chạy.

### Ví dụ JSON

`GetOverview`
```json
{ "responseCode": 200, "data": {
  "isLive": false, "environmentLabel": "Bản thử", "initialLoadEnabled": true, "canImport": true, "canApprove": false,
  "goLiveDate": "2026-12-28T00:00:00", "loadedTableCount": 13, "totalTableCount": 23, "maxFileMb": 20, "currentWave": 3,
  "currentBatch": { "batchId": "0b0e…", "wave": 3, "status": "CHECKED", "errorCount": 3, "warnCount": 4, "warnOpenCount": 4 },
  "listWave": [ { "wave": 1, "name": "Danh mục gốc", "need": "Nạp ngay được", "needsApproval": false, "state": "LOADED",
    "loadedAt": "2026-12-25T17:30:00", "loadedRows": 103,
    "listTable": [ { "code": "01", "name": "Đơn vị", "owner": "Nhân sự", "screenId": "adm-orgunit", "fileRows": 17, "loadedRows": 17, "errorCount": 0, "warnCount": 0 } ] } ] } }
```

`Check` / `GetBatch`
```json
{ "responseCode": 200, "data": {
  "batchId": "0b0e…", "wave": 3, "status": "CHECKED", "fileName": "DELICARE_Mau_nhap_du_lieu_that.xlsx",
  "uploadedAt": "2026-12-26T13:40:00", "uploadedByName": "Nguyễn Minh Anh (minhanh)", "totalRows": 1105,
  "errorCount": 3, "warnCount": 4, "warnOpenCount": 4, "addCount": 1096, "editCount": 2, "sameCount": 0,
  "canSubmit": false, "canLoad": false, "canDecide": false,
  "listNote": [ "Tệp có thêm 40 dòng của đợt 4 – chưa nạp, chờ đợt 3." ],
  "listTable": [ { "code": "16", "name": "Công thức", "fileRows": 512, "errorCount": 1, "warnCount": 1 } ] } }
```

`GetRows` – mỗi nhóm một dòng
```json
{ "responseCode": 200, "totalRecords": 4, "listData": [
 { "group": "ERROR", "table": "13", "tableName": "Bảng giá nhà cung cấp", "row": 88, "column": "Đơn giá chưa VAT (đ)", "subject": "NCC014 · TL-018", "rule": "NUMBER_TEXT", "value": "118.000", "message": "Giá đang là chữ, không phải số.", "fix": "Gõ lại 118000 dạng số." },
 { "group": "WARN", "table": "16", "row": 57, "subject": "MON031 · Sa tế", "rule": "PORTION_HIGH", "value": "100 Lọ / 100 suất", "message": "1 Lọ mỗi suất, mức thường tối đa 0,2.", "key": "16|MON031|SATE|PORTION_HIGH|100 LO", "reason": null },
 { "group": "ADD", "table": "17", "row": 6, "subject": "KH001", "message": "Công ty Mẫu A · Doanh nghiệp" },
 { "group": "EDIT", "table": "17", "row": 12, "subject": "KH007", "column": "Điện thoại *", "oldValue": "0900000011", "value": "0900000012" } ] }
```
`editCount` đếm theo **dòng**; `GetRows` nhóm `EDIT` trả theo **ô** (một dòng sửa hai ô ra hai mục), nên `totalRecords` có thể lớn hơn `editCount`.
`key` là chuỗi mờ, có phần băm của giá trị: gửi lại nguyên văn. Tải tệp mới mà dòng và giá trị không đổi thì lý do cũ được giữ.

`Load` / `Approve`
```json
{ "responseCode": 200, "data": { "batchId": "0b0e…", "wave": 3, "loaded": true, "loadedAt": "2026-12-26T14:36:00",
  "loadedByName": "Nguyễn Minh Anh (minhanh)", "approvedByName": "Trần Quốc Việt (tranviet)", "totalRows": 1105, "inserted": 1103, "updated": 2,
  "listTable": [ { "table": "16", "name": "Công thức", "fileRows": 512, "dbRows": 512, "match": true } ], "listNote": [] } }
```

## 3. Mã

**Trạng thái lần nạp** (`MasterImportStatus`): `CHECKED` · `PENDING` (Chờ duyệt) · `RETURNED` (Trả lại) · `RECHECK` (dữ liệu hệ thống đã đổi, kiểm lại) · `LOADED` (Đã nạp) · `REPLACED` (có tệp mới hơn).

**Trạng thái đợt** (`listWave[].state`): `LOADED` · `PENDING` · `CHECKING` · `READY` · `LOCKED` (Chờ đợt trước) · `OFF` (đã tắt nạp lần đầu).

**Mã quy tắc – lỗi:** `REQUIRED` · `NUMBER_TEXT` (số gõ dạng chữ, mơ hồ) · `NUMBER_INVALID` · `NUMBER_RANGE` · `DATE_INVALID` · `TIME_INVALID` · `CELL_ERROR` (#N/A…) · `NOT_IN_LIST` · `REF_MISSING` (mã chưa có) · `DUPLICATE` (trùng khóa trong tệp) · `CODE_FORMAT` · `UNIT_CONVERT` · `PORTION_BLOCK` · `EXPIRED` · `RULE` (luật khác của form).

**Mã quy tắc – cần xác nhận:** `PORTION_HIGH` · `PORTION_LOW` · `PRICE_DEVIATION` · `PRICE_LATE` · `CONTRACT_LATE` · `WASTE_SMALL` · `NAME_DUPLICATE` · `CONTRACT_MULTI` · `OPENING_COST_ZERO`.

**Khóa cấu hình** (`MasterImport:*`): `InitialLoadEnabled` (mặc định `false`) · `MaxFileMb` (20) · `EnvironmentLabel` (trống) · `PriceDeviationPct` (50) · `WasteSuspectBelowPct` (1) · `CheckCacheMinutes` (30). Ngưỡng định lượng dùng `BusinessRules:Recipe…PerPortionMax` sẵn có.

**Quyền:** Nhập `sys-import` (Quản trị hệ thống) · Duyệt mục mới `#/wf-inbox?type=sys-import` tên "Nhập dữ liệu gốc" (COO). `ApprovalRequest.BusinessType = MASTER_IMPORT`, `BusinessId = BatchId`.

## 4. Nơi lưu (không thêm bảng, GAP-NAP-1)

- Tệp: `DocumentFile`, `Id = BatchId`, khóa lưu trữ `MasterImport/<BatchId:N>/other/<sha256>.xlsx`, ngoài `wwwroot`. API tệp chung không trả loại này.
- Nhật ký: `AuditChange`, `EntityName = "MasterImport"`, `IdChange = BatchId`, chỉ ghi thêm. `Changes` là JSON một dòng. **Không chứa giá, SĐT, CCCD**, trừ lý do người dùng gõ.

| `Action` | Khi nào | `Changes` (JSON) |
|---|---|---|
| `Checked` | sau `Check`, và mỗi lần kiểm lại ra kết quả khác | `{wave, fileName, sha256, goLive, total, error, warn, add, edit, same, tables:[{code, rows, error, warn}]}` |
| `Confirmed` | mỗi lần `Confirm` | `{key, reason}`; `reason` null = bỏ |
| `Submitted` | gửi duyệt | `{wave, approvalRequestId}` |
| `Returned` | trả lại | `{reason}` |
| `Recheck` | duyệt / nạp nhưng dữ liệu đã đổi | `{reason, error}` |
| `Loaded` | nạp xong, cùng giao dịch với dữ liệu | `{wave, uploadedBy, approvedBy, backedUp, inserted, updated, tables:[{code, rows, db}]}` |
| `BookValue` | số kế toán (làn 2; `IdChange` = null) | `{amount, note}` |

Mọi dòng có thêm `seq` (tăng dần trong một lần nạp, dùng để xếp thứ tự vì nhiều dòng cùng giờ). `Checked` có thêm `initial` = tệp tải lên lúc đang bật nạp lần đầu; chỉ lần nạp có `initial = true` mới tính là đã nạp đợt. Đọc nhật ký bằng `MasterImportLog.ReadAsync(db, batchId?)`, không tự đọc JSON.

Lịch sử = gộp theo `IdChange`, trạng thái lấy từ dòng mới nhất (bỏ qua `Confirmed`).

## 5. Interface ghi từng bảng – `IMasterImportWriter`

- Gọi theo `Order` tăng dần, trong **một giao dịch** do `MasterImportService` mở. Trả câu lỗi hoặc ném lỗi → hoàn tác cả đợt.
- Gọi `Save` của service khác **được**: `UnitOfWork` của service con tự nhập giao dịch ngoài. Không gọi `OpenTransaction` trên `context.UnitOfWork`; dùng `context.Db` để đọc / ghi, ghi xong gọi `SaveChangesAsync` có kiểu lưu như code cũ (`CommitAsync(typeSave)`).
- Service con trả lỗi mà không ném → bộ ghi **phải** trả câu lỗi đó ra, không bỏ qua.
- Dòng vào đã qua kiểm tra. `row.Text("Mã kho")`, `row.Number("Số lượng")`, `row.Date("Hạn dùng")`, `row.Yes("…")`; tên cột = tiêu đề dòng 4 bỏ dấu `*`. Ô chọn (Loại kho, Dạng hàng, Loại khay / hộp, Bữa…) **đã đổi sang mã** ở cột mã của sheet DANH_MUC (`RAW`, `PREPPED`, `KHAY`…).
- Nạp lại dòng không đổi: `row.Change = "SAME"` → bộ ghi bỏ qua.

Thứ tự (`Order`): 01→10, 02→20, 05→30, 10→40, 11→50 · 06→110, 03→120, 04→130, 07→140, 08→150, 09→160, 12→170, 14→180 · 13→210, 15→220, 16→230, 17→240, 18→250, 19→260, 20→270, 21→280 · **22→310, 23→320 (làn 2)**.

### Việc làn 1 đã kiểm cho đợt 4 (làn 2 không kiểm lại)
Kho, nguyên liệu, NCC có thật; số lượng > 0; hạn dùng bắt buộc khi quản lý hạn và không trước `GoLiveDate`; giá vốn = 0 phải có lý do; trùng khóa kho + nguyên liệu + dạng hàng + NCC + ngày nhập + hạn dùng = lỗi; đợt 4 đã nạp thì chặn. Dạng `PREPPED`: nguyên liệu phải là hàng Cần sơ chế và đã có mã sơ chế.
Làn 2 lo: tìm mã sơ chế, tạo lô, bút toán, sổ khay, đường đi của hàng thô cần sơ chế.

- `context.Tables` = toàn bộ bảng của đợt đang ghi, dùng khi bộ ghi cần đọc bảng khác trong cùng tệp.
- Bảng 22 kiểm quyền Nhập ở màn `scm-inv-txn`, bảng 23 ở `log-packaging-ledger`.

## 6. Interface đối chiếu – `IMasterImportReconcileService`

- `CountAsync(context, rows)`: chạy trong giao dịch, ngay sau khi ghi. Đếm **từ DB** theo khóa trong `rows`, trả đủ mọi bảng của đợt. Lệch → làn 1 hoàn tác cả đợt.
- Trong lúc làn 2 chưa xong, danh sách trả về rỗng = bỏ qua bước so đếm.
- `GetReconcile`: 8 dòng đúng thứ tự mockup, mã ở `MasterImportReconcileRowModel.Code`.

## 7. Bảng ánh xạ 23 sheet

Cột "Hàm lõi" là chỗ giữ luật; NAP-1 không viết luật thứ hai. Mọi bảng ghi thêm `CompanyId`, `Status = Active` như form.

| Sheet | Cột mẫu → bảng.cột | Hàm lõi dùng lại | Luật chưa có ở lõi (kiểm ở bước Kiểm tra) |
|---|---|---|---|
| 01_DonVi | Mã→`OrganizationUnit.Code`; Tên→`Name`; Loại→`UnitType`; Thuộc đơn vị→`ParentId` | `OrganizationUnitService.Save` | Sắp cha trước con; vòng lặp trong tệp |
| 02_ChucVu | Mã→`Position.Code`; Tên→`Name` | `PositionService.Save` | – |
| 03_NhanVien | Mã→`Employee.Code` + `EmployeeCode`; Họ tên→`FullName`; Mã đơn vị→`OrganizationUnitId`; Mã chức vụ→`PositionId`; Điện thoại→`Phone`; Email; Giới tính→`Gender`; Ngày sinh→`DateOfBirth`; Ngày vào làm→`HireDate`; Địa chỉ→`Address`; Là trưởng đơn vị→`OrganizationUnit.ManagerId`; **Vai trên hệ thống→ không có cột ở Employee** (GAP-NAP-2) | `EmployeeService.Save`, `EmployeeRules`, đồng bộ `Person` D-82 | Một đơn vị một trưởng; SĐT trùng trong tệp |
| 04_Xe | Mã→`Vehicle.Code`; Biển số→`LicensePlate`; Loại xe→`VehicleType`; Tải trọng→`Capacity`; Tài xế→`DefaultDriverEmployeeId` | `VehicleService.Save` | Biển số trùng trong tệp |
| 05_DVT | Mã→`UnitMeasure.Code`; Tên→`Name`; Ký hiệu→`Symbol`; Số chữ số lẻ→`DecimalPrecision` | `UnitMeasureService.SaveWithConversion` (BASE) | Số lẻ 0 – 6, số nguyên |
| 06_QuyCach | Mã→`UnitMeasure.Code` (`UomType = PACK`); Loại bao gói→`UnitType`; Số lượng→`UomConversion.ConversionFactor`; ĐVT bên trong→`ToUnitId` | `UnitMeasureService.SaveWithConversion` (PACK) | Hai mã cùng kích cỡ; giữ đúng mã trong tệp |
| 07_Kho | Mã→`Warehouse.Code`; Tên; Loại→`WarehouseType`; Mã đơn vị→`OrganizationUnitId`; Địa chỉ→`Address` | `WarehouseService.Save` | – |
| 08_KhuKho | Mã kho→`StorageZone.WarehouseId`; Mã khu→`Code`; Tên; Nhiệt độ→`TemperatureMin` / `TemperatureMax` | `StorageZoneService.Save` | Thấp ≤ cao |
| 09_DayChuyen | Mã→`ProductionLine.Code`; Tên; Số suất / mẻ→`CapacityMealPerBatch`; Số phút / mẻ→`MinutesPerBatch`; Mã đơn vị→`OrganizationUnitId` | `ProductionLineService.Save` | – |
| 10_NhomNL | Tên→`IngredientCategorie.Name` | `IngredientCategoryService.Save` | Khóa = tên |
| 11_NCC | Mã→`Supplier.Code`; Tên; Loại→`SupplierType`; MST→`TaxCode`; Điện thoại→`Phone`; Email; Địa chỉ; Người liên hệ→`ContactName`; SĐT liên hệ→`ContactPhone` | `SupplierService.Save` | MST, SĐT đúng dạng |
| 12_NguyenLieu | Mã→`Ingredient.Code`; Tên; Nhóm→`IngredientCategoryId`; ĐVT kho→`BaseUnitId`; Kiểu bảo quản→`StorageType`; Cần sơ chế→`RequiresPrep`; Hao hụt sơ chế→`StandardWastePercent`; Quản lý hạn→`IsExpiryManaged`; Số ngày hạn→`ShelfLifeDays`; Tồn tối thiểu→`MinimumStock`; Tồn an toàn→`SafetyStock`; Giờ giữ→`KitchenHoldHours` | `IngredientService.Save`, `EnsureFormAsync` | Cần sơ chế = Có → bắt buộc hao hụt |
| 13_BangGia | NCC→`SupplierMaterial.SupplierId`; Nguyên liệu→`IngredientId`; Đơn giá→`UnitPrice`; ĐVT mua→`PurchaseUomId`; Từ / Đến→`EffectiveFrom` / `EffectiveTo`; NCC ưu tiên→`IsPreferred`; Đặt tối thiểu→`MinimumOrderQuantity`; Số ngày đặt trước→`LeadTimeDays`; Ngày giao→`DeliveryFrequency` | `SupplierMaterialService.SaveNewPrice` (luật B) | Mỗi nguyên liệu một NCC ưu tiên trong tệp |
| 14_NhomMon | Tên→`DishCategorie.Name`; Mã dây chuyền→`ProductionLineId` | `DishCategoryService.Save` | Khóa = tên |
| 15_Mon | Mã→`Dishe.Code`; Tên; Nhóm→`DishCategoryId`; Định lượng chín→`StandardPortion`; Mô tả→`Description` | `DishService.Save` | – |
| 16_CongThuc | Món→`Recipe.DishId`; Nguyên liệu→`RecipeLine.IngredientId`; Lượng tinh→`Quantity`; ĐVT→`UnitId`; Hao hụt sơ chế→`WastePercent`; Hao hụt chế biến→`ExpectedWasteRate`; Ghi chú sơ chế→`PreparationNote`; **Bếp trưởng xác nhận → chỉ hiện ở lý do, không lưu cột** | `RecipeLineService.Save`, `RecipePortionRules`, `RecipeService.LockCoreAsync` | Mã sơ chế khi `Prep` bật; hao hụt không tính hai lần |
| 17_KhachHang | Mã→`Customer.Code` + `CIF`; Loại→`CustomerType`; MST / CCCD→`TaxCode` / `IdentityNumber`; Tên→`Name`; Tên giao dịch→`DisplayName`; Điện thoại→`PhoneNumber`; Email; Địa chỉ; NV phụ trách→`UserAssignId` (**cần tài khoản**, chưa có → GAP-NAP-3) | `CustomerService.Save`, `CustomerRules` (D-205) | – |
| 18_LienHe | Mã khách; Họ tên→`CustomerContact.FullName`; Chức vụ→`Position`; Điện thoại; Email; 3 vai→`Roles`; Liên hệ chính→`IsPrimary` | `CustomerService.Save` (`ListContact`) | – |
| 19_DiemGiao | Mã→`CustomerDeliveryLocation.Code`; Tên; Địa chỉ; Người nhận→`ContactName`; SĐT→`ContactPhone`; Giờ→`DeliveryWindowFrom` / `To`; Tọa độ→`Latitude` / `Longitude`; Mặc định→`IsDefault` | `CustomerService.Save` (`ListLocation`) | Giữ đúng mã điểm giao |
| 20_HopDong | Số giấy→`Contract.Name` (**đúng số giấy, không thêm chữ**, vì hàm đếm lại tìm theo tên) + `Note` (thẻ `Số HĐ giấy: …`); Khách; Ngày ký→`SignedDate`; Hiệu lực→`EffectiveFrom` / `To`; Thời hạn thanh toán→`PaymentTerm`; Tính tiền theo→`ConfigJson` (BillingBasis); Chỉ dùng nguyên liệu chuẩn→`StandardIngredientOnly` | `ContractService.Create`, `ApproveFromEngineAsync` | Khóa = khách + số giấy |
| 21_GiaSuat | Số giấy→hợp đồng; Bữa→`ContractMeal.MealType`; Đơn giá→`UnitPrice` | `ContractService.Create` (`ListMeal`) | – |
| 22_TonDauKy | Kho; Nguyên liệu; Dạng hàng→mã thô / mã sơ chế; Số lượng→`InventoryTransaction.QuantityIn`; Giá vốn→`UnitCost`; NCC→`MaterialLot.SupplierId`; Ngày nhập→`ReceivedDate`; Hạn dùng→`ExpiryDate` | `InventoryLedgerService.PostAsync` | mục 5 |
| 23_KhayHop | Loại→`PackagingLedger.PackagingType`; Mã khách→`CustomerId`; Số lượng→`Quantity`; Ghi chú→`Note` | `PackagingRules` | – |

Cột tự hiện, tự tính và cột **Kiểm tra** trong Excel: không đọc.

## 8. Yêu cầu giữa hai làn

| # | Từ | Việc | Trạng thái |
|---|---|---|---|
| 1 | Làn 1 → 2 | Đổi `D-222` thành `D-223` trong chú thích ở các tệp làn 2: `MasterImportOpeningWriter.cs`, `MasterImportReconcileService.cs`, `InventoryOpeningRules.cs`, `OpeningPrepRules.cs`, `PrepOrderService.Opening.cs`, `approval.js`, `master-import.js`, `delicare-shell.component.ts`, `ImportExcelController.cs`, `MasterDataImportTests.cs`, `r1.1-admin-masterdata.http`. Chỉ là chú thích, không ảnh hưởng chạy | Chờ |
| 2 | Làn 2 → 1 | Tên menu bỏ "(Excel)"; COO xem được `sys-import`; `openLink` ở hộp duyệt; `Contract.Name` = số giấy (`NAP1_LAN2.md` mục 1) | Xong |
| 3 | Làn 1 → 2 | Hộp duyệt chung mở `#/sys-import?batch=<BatchId>` theo `summary.openLink` | Xong |
