# SCB-2 – Kho bảo quản hôm nay: nhận dư, cấp cho mẻ, hạn giữ, tỷ lệ chín (D-161 d, e; D-164 d, e, f, j, n)

Ngày: 2026-12-09 · Nhánh `feat/SCB-2-kitchen-store`

## Dữ liệu
- Migration `DB/migrations/20261209_02_kitchen_yield_log.sql` (GAP-SCB-04, anh duyệt): bảng **`KitchenYieldLog`** (ProductionBatchId → ProductionBatche, DishId → Dishe, IngredientId → Ingredient, InputQuantity / OutputQuantity decimal(18,4), MeasuredBy, MeasuredAt, Note) – số cân tỷ lệ chín theo mẻ. Không thêm bảng / cột khác.
- Hạn giữ = `MaterialLot.ExpiryDate` của lô trong kho loại `KITCHEN`. Hàng đã mở / thành phẩm → **lô mới** `LO-YYMMDD-BQ-NN` (hạn = giờ nhận + `Ingredient.KitchenHoldHours` → mã gốc → `Prep:DefaultHoldHoursPrepped/Cooked`, không quá hạn lô gốc); nguyên bao chưa mở → giữ lô gốc.
- Sổ kho (PROPOSED – BA/PO CONFIRM): `RETURN` / `ReferenceType = KitchenReturn` (trả dư), `RECEIPT` / `KitchenLeftover` (thành phẩm dư, mã Đã nấu), `ISSUE` / `KitchenSupply` (cấp cho mẻ); `ReferenceId = ProductionBatche.Id`. "Không có dư" = `AuditChange` (`EntityName = ProductionBatche`, `Action = KitchenNoLeftover`).

## Cấu hình (CONFIG_KEYS)
| Khóa | Mặc định | Ý nghĩa |
|---|---|---|
| `BusinessRules:KitchenStore:Enabled` | false | Cấp cho mẻ trừ dòng phiếu xuất Nháp của Kho (dòng về 0 → xóa mềm, ghi chú vào phiếu). |
| `BusinessRules:KitchenStore:SoonHours` | 4 | Ngưỡng "sắp hết hạn giữ". |
| `BusinessRules:KitchenStore:DefaultYieldRatio` | 1 | Hệ số chín khi chưa có số cân. |
| `BusinessRules:Leftover:Enabled` | false | Nhận thành phẩm dư đã nấu (tắt → dòng COOKED bị từ chối, không hiện gợi ý). |
| `BusinessRules:Roles:ConflictPairs` | + `OPS-KIT+OPS-KSTORE` | Bếp không kiêm Nhân viên kho bảo quản (D-164 n). |

## API (khung cũ – `KitchenStoreController`, màn `scm-kstore`)
| API | Quyền | Mô tả |
|---|---|---|
| `GET api/KitchenStore/GetToday?warehouseId=` | Xem `scm-kstore` | `{ date, now, fullName, plantName, warehouseId, listWarehouse, kitchenStoreEnabled, leftoverEnabled, canReceive, canSupply, canDispose, canCount, overdueCount, soonCount, soonHours, labelPendingCount, listStage[{code du/cap/han/bqend, name, description, done, total}], listNow (MyTaskModel), listHolding[{materialLotId, lotNumber, ingredientId, ingredientName, processState, kind COOKED/LEFTOVER, quantity, unitName, expiryDate, holdState OVERDUE/SOON/OK/LOT, holdText, disposalPending}], listReturn[{key, shiftName, at, done, listBatch[{productionBatchId, batchNumber, dishName, endTime, done, listLine[{ingredientId, ingredientName, kind RETURN/COOKED, unitId, unitName, issuedQuantity, sourceLotId, sourceLotNumber, holdHours}]}]}], listSupply[{productionBatchId, batchNumber, dishName, shiftName, at, done, doneText, listLine[{ingredientId, ingredientName, needQuantity, unitName, materialIssueNumber, listLot[{materialLotId, lotNumber, ingredientId, ingredientName, available, expiryDate, ratio, suggest, covers}]}]}] }` |
| `POST api/KitchenStore/ReceiveLeftover` (JSON) | Sửa `scm-kstore` | `{ warehouseId, listLine[{ productionBatchId, ingredientId, kind: RETURN/COOKED, quantity, unopened, sourceLotId, unitId }] }` → `data` = số chứng từ. Lỗi 400: kho không phải kho bảo quản, chưa nhập số, thành phẩm khi Leftover tắt. |
| `POST api/KitchenStore/MarkNoLeftover` (JSON) | Sửa `scm-kstore` | `{ listProductionBatchId: [] }` → số mẻ vừa ghi (mẻ đã nhận / đã ghi → bỏ qua, chạy lại = 0). |
| `POST api/KitchenStore/Supply` (JSON) | Sửa `scm-kstore` | `{ warehouseId, productionBatchId, listLine[{ materialLotId, quantity, forIngredientId }] }` – mẻ phải Kế hoạch / Đang nấu; lô quá hạn giữ, không đủ tồn → 400. |
| `POST api/KitchenStore/RecordYield` (JSON) | Sửa `prod-batch` | `{ productionBatchId, listLine[{ ingredientId, inputQuantity > 0, outputQuantity ≥ 0 }], note }` → KitchenYieldLog. |
| `GET api/MyTask/GetMine` | – | Người có Sửa `scm-kstore`: thêm thẻ nguồn Kho bảo quản `KS_RECEIVE`, `KS_SUPPLY`, `KS_OVERDUE`, `KS_SOON` (link `#/scm-kstore`). |
| `GET api/User/GetCurrent`, `Login` | – | `homeScreen` có thể là `scm-kstore` (vai trò chính được **Sửa** màn này). |

## Menu / quyền (Seeds.Menu5.cs → CodeGen)
- Quản lý Kho › **Kho bảo quản hôm nay** (`#/scm-kstore`, sau Kho hôm nay). OPS-KSTORE: Xem + Sửa; OPS-KIT, OPS-SCM-HEAD, CEO / COO / PMO: Xem.

## Giao diện (engine `assets/delicare/js`)
- `modules/kstore.js` (nạp sau `kho-today.js`): đầu màn (quá hạn / sắp hết / chờ in tem), chuỗi 4 chặng, Việc cần làm bây giờ (`APP.taskCard`), danh sách cả ngày theo chặng, bảng Đang giữ (Đề xuất hủy → `APP.disposalPropose`). Hộp **Nhận dư** theo ca (mẻ không nhập số = không có dư), hộp **Cấp cho mẻ** (số gợi ý điền sẵn, ghi hệ số chín), **Cuối ngày** (`StockCount/Create` DAILY → màn Kiểm kê).
- `core/app.js` `APP.home`: không có Kho hôm nay mà được Sửa `scm-kstore` → vào `scm-kstore`.

## Còn chờ
- ~~Màn cân tỷ lệ chín + xác nhận kg nhận phía bếp~~ → xong ở SCB-2.3 (mục dưới).
- SCB-2.4 (gộp 2 ô hao hụt ở công thức, nguyên liệu công thức chỉ dạng sơ chế, giá vốn theo chuỗi trừ trả dư) – làm ở bước sau.

## SCB-2.4 – Công thức trỏ dạng sơ chế + giá vốn theo chuỗi (D-161 b, D-163 #17)

| Màn | Thay đổi | API |
|---|---|---|
| `menu-recipe` (Thêm nguyên liệu) | Ô chọn dùng `APP.recipeIngredients()` (bỏ mã Đã nấu, bỏ mã thô đã có dạng sơ chế); chọn dạng sơ chế → ẩn ô Hao hụt sơ chế % | `RecipeLine/Insert` – bật sơ chế: mã thô Cần sơ chế / mã Đã nấu → 400 kèm hướng dẫn |
| `menu-dish-detail` tab Công thức | Tách 2 cột: **Hao hụt chế biến %** (sửa, ghi `ExpectedWasteRate`) · **Hao hụt sơ chế %** (chỉ đọc, từ máy chủ, "đo"); Lượng cần mua theo máy chủ + tên mã thô; lưu không còn ghi cùng số vào `WastePercent` (trước đây hao hụt bị tính 2 lần); dòng mới `WastePercent` trống (= chuẩn nguyên liệu) | `Recipe/CalculateCost` – dòng thêm `priceIngredientId`, `priceIngredientName`, `prepWasteSource` (MEASURED / LINE / INGREDIENT) |

Máy chủ dùng chung `PrepDemandRules` cho MRP / kế hoạch mua (quy về mã thô, tồn sơ chế quy ra thô), nguyên liệu của mẻ + nhu cầu lệnh SX (Prep FULL giữ mã sơ chế, chế độ khác quy về thô), giá vốn công thức. Giá thành mẻ (`CostingRules`) cộng KitchenSupply, trừ KitchenReturn / KitchenLeftover. Script `DB/scripts/SCB24_recipe_to_prepped.sql` (once.order) chuyển dòng công thức sang mã sơ chế đã có.

## SCB-2.3 / 2.4b – Màn "Bếp hôm nay" (`prod-kitchen-today`, 11/12/2026)

| Màn | Việc | API (`ProductionBatch/…`, quyền `prod-kitchen-today`) |
|---|---|---|
| `prod-kitchen-today` | Ngày + ca, cảnh báo đầu màn, chuỗi 4 bước, danh sách mẻ (bước: nhận / chờ kho / sẵn sàng / đang nấu / kết thúc / giao dư / xong) | `GetKitchenToday?date=&shift=` (GET) – `board` (= GetBoard của ca), `receiveWeigh`, `receiveTolerancePercent`, `listStep[]` (`linesTotal/Issued/Received/Deviation`, `leftover` NONE / DECLARED / DONE, `leftoverText`) |
| Hộp Nhận hàng | Điền sẵn SL Kho xuất, cột rã đông với hàng đông lạnh, tô cam dòng lệch > ngưỡng | `GetKitchenReceive?id=` (GET), `KitchenReceive` (POST JSON `{productionBatchId, listLine:[{materialIssueLineId, receivedQuantity, thawedQuantity?}]}`) → `{lines, deviations, listWarning}`; tắt `Prep:KitchenReceiveWeigh` → 400 |
| Hộp Kết thúc mẻ | Suất, nhiệt độ lõi, lưu mẫu, tỷ lệ chín NL chính, trả dư theo NL (nguyên bao), thành phẩm dư | `Complete` (cũ) → `RecordYield` (cũ, SCB-2.1) → `DeclareLeftover` (POST JSON `{productionBatchId, listLine:[{ingredientId, kind: RETURN/COOKED, quantity, unopened}], note}`; danh sách rỗng = không có dư) |
| `scm-kstore` hộp Nhận dư | Điền sẵn số bếp khai, chip *Giữ tại bếp* chọn sẵn với hàng nguyên bao, tiêu đề "bếp đã giao dư hh:mm" | `KitchenStore/GetToday` – mẻ thêm `declaredAt`, dòng thêm `declaredQuantity`, `declaredUnopened` |

Lưu trữ (GAP-SCB-11, không thêm cột): kg bếp cân / sau rã đông ghi thẻ `[NHAN:x][RD:y]` đầu `MaterialIssueLine.Note`; khai dư ghi `AuditChange` (`ProductionBatche` / `KitchenLeftoverDeclared` | `KitchenNoLeftover`, JSON dòng). Hao hụt rã đông = giai đoạn `THAW` tính từ thẻ (màn Hao hụt, cảnh báo), không có định mức duyệt.
Cấu hình: `Prep:KitchenReceiveWeigh` (mặc định tắt), `Prep:KitchenReceiveTolerancePercent` = 2, `Prep:KitchenReceiveAlertGroups` = `["OPS-WH"]`; báo kho bảo quản dùng `KitchenStore:AlertGroups`.
Tệp: `modules/kitchen-today.js` (nạp trước `prep.js`), `modules/kstore.js`.
