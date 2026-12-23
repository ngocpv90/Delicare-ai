# XNK-1 · Làn C – Nhập kho (XNK-1.5, XNK-1.6)

Nhánh `feat/XNK-1c` (cắt từ XNK-1.0 `7753ae21`). Căn cứ: D-218 b, c, i, l, m, n (+ D-182, D-186, D-192, D-217), hợp đồng `XNK-1.0.md` §2.1.

## 1. Kế hoạch

1. Rà code cũ: `GoodsReceiptService` (Create / CreateMany / Post / Undo), `ReceivingService` (OpenLinesAsync, GetReceivingBundle), `PrepOrderService` (CreateFromReceipt, Post), `WarehouseTodayService.Intake`, `MaterialLotService.Label*`, `LotLabelRenderer`, FE `receive.js`, `kho-today.js`, `label-queue.js`.
2. XNK-1.5 nhận hàng: loại hàng từng dòng, xử lý hàng tươi khai sai danh mục, hạn dùng, đơn vị mua khác đơn vị kho, giao thiếu theo từng món, gọi `OnStockArrivedAsync` sau commit, ghi người làm từng bước.
3. XNK-1.6: sửa số nhận bằng bút toán điều chỉnh (khóa khi đã cân hoặc đã xuất, khóa khi đã chuyển MISA), số tem bằng số kiện, chỉ ghi "Đã in" khi người dùng xác nhận.
4. Test `Xnk1C*Tests` và chạy lại bộ test liên quan. FE kiểm bằng `node --check`. Viết tài liệu này.

## 2. Đã làm

### XNK-1.5 – Nhận hàng

**Loại hàng từng dòng (D-218 b).** `ReceivingLineModel` có thêm `PrepKind` (`PREP` / `DRY`), `PrepKindName` ("Cần sơ chế" / "Không cần sơ chế") và `CatalogProblem`. FE (`receive.js`) gắn nhãn loại cho mọi dòng, cả hàng cân lẫn hàng đóng gói.

**Hàng tươi khai sai danh mục.** Hàm kiểm là `ReceivingCatalogRules.CheckAsync`. Một mã thô bị coi là khai sai khi rơi vào một trong ba trường hợp:
- có cờ Cần sơ chế nhưng chưa có mã đã sơ chế;
- đã có mã đã sơ chế nhưng chưa có cờ;
- nằm trong nhóm danh mục mà từ một nửa số mặt hàng trở lên có cờ, riêng mặt hàng này thì không.

Cách xử lý:
- Trên form nhận, dòng khai sai được xếp vào loại "Cần sơ chế" và có cảnh báo đỏ.
- Khi ghi sổ ở chế độ FULL:
  - lô chuyển sang `OnHold`, ghi chú có thẻ `[CHO_DANH_MUC]`. Lô không vào tồn dùng được và không được báo sang phiếu xuất ca;
  - hệ thống lập WorkTask cho người quản danh mục: mỗi mặt hàng một việc, khóa `CATALOG:PREP:<IngredientId:N>`, nhóm nhận việc lấy từ ma trận quyền (nhóm có quyền Sửa `#/scm-ingredient`);
  - khi danh mục đã khai đúng, việc tự đóng.
- Kho bấm **Gỡ giữ lô** (`ReleaseCatalogHold`). Nếu nay là hàng cần sơ chế thì lô được giao sơ chế; nếu không cần thì lô vào tồn và hệ thống gọi `OnStockArrivedAsync`.

**Hạn dùng.**
- Hạn dùng trước ngày nhận: chặn cứng ở máy chủ (`CreateCoreAsync`) và cả ở FE, thông báo "trả lại NCC".
- Còn dưới 30 ngày: chỉ cảnh báo. Bỏ qua mặt hàng có hạn dùng danh mục dưới 30 ngày (rau, thịt) để không cảnh báo thừa.

**Đơn vị mua khác đơn vị kho (`Ingredient.BaseUnitId`).**
- Phiếu nhận vẫn giữ đơn vị mua.
- Sổ kho, lô và dòng phiếu sơ chế ghi theo đơn vị kho, giữ đúng tổng tiền (đơn giá = giá mua ÷ hệ số).
- Đã khai quy đổi (`UomConversion`): hệ thống tự tính. Form hiện "1 thùng = 12 kg".
- Chưa khai quy đổi: bắt buộc nhập `stockQuantity` theo đơn vị kho. Số này ghi vào AuditChange (`GoodsReceiptLine` / `ReceiveStockQty`), xem GAP-XNK-C2.

**Giao thiếu.** Hộp thoại cho chọn từng món "Chờ NCC giao bù" / "Đóng phần thiếu", có nút "Đóng phần thiếu tất cả".
- Món đóng phần thiếu: dòng đơn mua có thẻ `[DONG_THIEU:x]` trong `Note`. `OpenLinesAsync` trừ phần này nên món đó không còn "còn phải nhận".
- Đơn chỉ đặt `ShortClosed` khi mọi dòng đều hết phải nhận và có ít nhất một món đã đóng phần thiếu. Khi đó `RefreshReceiptStatusAsync` đóng đơn.
- Lựa chọn chung của phiếu (`request.ShortDecision`) vẫn dùng được (bot / API cũ).

**Hàng vừa vào tồn → phiếu xuất ca (D-218 c).** Hệ thống gọi `IShiftIssueSyncService.OnStockArrivedAsync` sau khi commit, qua `ShiftStockArrival.NotifyAsync`. Có try/catch: lỗi chỉ thành cảnh báo "Chưa tự cập nhật được phiếu xuất ca…".
- Ghi sổ phiếu nhận (`GoodsReceiptService.Post`): gửi các dòng đạt, không phải hàng cần sơ chế ở chế độ FULL, không bị giữ. Nguồn `GOODS_RECEIPT`, kèm Id và số phiếu nhận.
- Nhập kho sau sơ chế (`PrepOrderService.Post`): gửi **mã đã sơ chế**. Nguồn `PREP_INTAKE`, kèm Id và số phiếu sơ chế.
- Sửa số nhận tăng (hàng khô): nguồn `OTHER`.
- Gỡ giữ lô khai sai (hàng khô): nguồn `GOODS_RECEIPT`.
- `CreateMany` trả thêm `listShiftIssueNumber` và `listCatalogProblem`.

**Người làm từng bước (D-218 i).** `XnkActors` lấy tên qua `CommonAccess.UserNamesAsync` và vai trò từ UserClaim → UserGroup, kèm giờ.
- `WarehouseIntakeRowModel` có thêm `ReceivedBy`, `AdjustedBy`, `WeighedBy`, `PostedBy` (`XnkActorModel`), `CanAdjust`, `CatalogHeld`.
- Người cân dùng chung quy tắc `PrepOrderService.WeighedAsync` (tách từ `WeigherAsync`, KHO-3).
- API `GoodsReceipt/GetLineActors` cho làn D dùng.
- FE "Kho hôm nay" hiện tên (vai trò) trên dòng thời gian.

### XNK-1.6 – Sửa số nhận + tem

**`GoodsReceipt/AdjustReceived`.**
- Điều kiện: lý do ít nhất 3 ký tự, số mới không âm và khác số cũ, phiếu đã ghi sổ, dòng không phải Không đạt.
- Chặn khi:
  - kỳ kế toán đã khóa;
  - chứng từ nhập mua đã tải hoặc đánh dấu đã lập ở MISA (`ReceiptAccountingLock`, cùng khóa MD5 `PURCHASE|<id:N>` với AccountingVoucherService);
  - hàng sơ chế mà bếp đã ghi số cân (phiếu sơ chế khác Nháp, hoặc đã có OutputQuantity);
  - hàng khô mà lô đã có bút toán khác (`UndoRules.HasLaterMovementAsync`). Thông báo nói rõ: dùng kiểm kê;
  - số giảm nhiều hơn tồn của lô.
- Sổ kho: một bút toán **ADJUSTMENT** theo đơn vị kho, đơn giá giữ nguyên, không xóa bút toán cũ.
- Dòng phiếu nhận: sửa `ReceivedQuantity`, `Quantity`, `AcceptedQuantity` qua `SaveChangesAsync` của DbContext, nên AuditChange tự động giữ số cũ → mới. Hệ thống ghi thêm AuditChange `Action = "ReceiveAdjust"` (số cũ → mới + lý do).
- Hàng sơ chế chưa cân: dòng và phiếu sơ chế tính lại số giao + tiền, nên giá vốn lô SC- sau đó đúng (có test).
- Đơn mua tính lại trạng thái: Đã nhận đủ ↔ Nhận một phần.
- Số tăng (hàng khô) → gọi `OnStockArrivedAsync`.
- FE: nút **Sửa số nhận** trên dòng "Kho hôm nay" (cần quyền Sửa `scm-gr`, dòng `canAdjust`).

**Tem (D-218 n).**
- Số tem = số kiện (`LotLabelRenderer.PackCount`: hàng đếm = số lượng; có `[KIEN:x]` thì chia theo cỡ kiện; hàng cân = 1). Số này điền sẵn vào `SuggestedCopies` của hàng chờ in, người dùng sửa được.
- `PrintLabels` nhận thêm `markPrinted` (`false` = chỉ tạo PDF; bỏ trống = như cũ).
- API mới `MaterialLot/ConfirmLabelsPrinted` ghi "Đã in" sau khi người dùng xác nhận tem đã ra đủ.
- FE: `APP.labelPrintAndConfirm`, dùng ở `kho-today.js` (có hộp sửa số tem) và `label-queue.js`. Tự in sau khi lưu (qua `APP.printLotIds`, `lot-tag.js` gọi) cũng đi qua bước xác nhận.

### Tệp chính
- Services:
  - mới: `GoodsReceiptService.Xnk.cs` (AdjustReceived, GetCatalogProblems, ReleaseCatalogHold, GetLineActors, `ShiftStockArrival`, `XnkActors`), `ReceivingXnkRules.cs`, `PrepOrderService.XnkC.cs`, `MaterialLotService.XnkC.cs`, `Interface/IGoodsReceiptService.XnkC.cs`, `Interface/IMaterialLotService.XnkC.cs`;
  - sửa: `GoodsReceiptService.cs` (CreateCoreAsync, Post), `.Many.cs`, `ReceivingService.cs`, `PrepOrderService.cs`, `.Work.cs`, `WarehouseTodayService.Intake.cs`, `MaterialLotService.Label.cs`, `MaterialLotService.LabelQueue.cs`, `LotLabelRenderer.cs`.
- Models: `XnkReceiveModels.cs` (mới), `ReceivingModels.cs`, `WarehouseIntakeModels.cs`, `LotTagModels.cs`, `Helper/ConstantHelper.XnkC.cs` (mới).
- WebApi: `GoodsReceiptController.XnkC.cs`, `MaterialLotController.XnkC.cs` (mới; lớp gốc chỉ thêm `partial`).
- FE: `modules/receive.js`, `modules/kho-today.js`, `modules/label-queue.js`.
- Tests: `Purchasing/Xnk1CTestKit.cs`, `Xnk1CReceiveTests.cs`, `Xnk1CAdjustTests.cs`. Hạ tầng test: `Integration/InMemoryApiFactory.cs` thêm `ConfigureTestContainer` (Action<ContainerBuilder>, mặc định null, không đổi hành vi test cũ). `WithWebHostBuilder(...ConfigureTestContainer)` không có tác dụng với host này, vì Startup.ConfigureContainer chạy sau; bản giả đăng ký bằng `RegisterDecorator`.

## 3. Test

- `dotnet build AppDelicare/AppDelicare.sln`: xanh.
- `Xnk1C*`: 13/13 xanh.
  - **Receive (7):** loại hàng + khai sai trên bundle; giữ lô + WorkTask + gỡ giữ + việc tự đóng; gọi đồng bộ sau commit và lỗi chỉ cảnh báo; nhập kho sau sơ chế gọi với mã đã sơ chế; hạn dùng chặn / cảnh báo; quy đổi và bắt buộc số kho, sổ theo kg; giao thiếu từng món, đơn đóng khi hết phải nhận.
  - **Adjust (6):** tăng (ADJUSTMENT, lịch sử, PO Đã nhận đủ, đồng bộ, người làm); giảm (xuất bớt, PO mở lại); chặn khi lô đã xuất / khi đã chuyển MISA; hàng sơ chế (phiếu sơ chế tính lại, chặn sau khi cân, giá vốn lô SC- đúng); quyền (người chỉ có quyền xem bị 403); tem (đề xuất 5 tem cho 5 gói, `markPrinted:false` không ghi đã in, xác nhận mới ghi).
- Bộ liên quan, filter `Xnk1C | GoodsReceipt | Receiving | Mh17 | Kho3 | Prep | LotLabel | LotTag | Label | Uom | PurchaseFlow | QcPostReview | Kho36 | Kho37 | WarehouseToday | Purchasing | InventoryLot`: **227/227 xanh** (gồm `Mh17ReceiveMergeSplitTests`, `ReceivingScb13Tests`, `Kho3IntakeTests`, `Kho36/37`). Chạy lại sau lần sửa cuối (xem mục 9).
- FE: `node --check` cho `receive.js`, `kho-today.js`, `label-queue.js`: OK.

## 4. Hàng tươi khai sai trên DB dev (chỉ đọc, `(localdb)\MSSQLLocalDB` / `AppDelicare`, 23/12/2026)

- **Theo quy tắc `ReceivingCatalogRules`: 0 mặt hàng.**
  - Thịt, gia cầm, hải sản, rau đều có `RequiresPrep = 1` và đã có mã đã sơ chế.
  - Không có mã đã sơ chế nào mà mã thô thiếu cờ.
  - Không có nhóm nào bị lệch theo quy tắc số đông.
- Cần lưu ý (không phải khai sai theo quy tắc, không sửa dữ liệu):
  - 52 mặt hàng `[DEMO] Nguyên liệu M15P…` không có nhóm danh mục và kiểu bảo quản → không phân loại được (dữ liệu demo).
  - Khoảng 57 mặt hàng RAW bảo quản mát không cần sơ chế là hàng ăn ngay: bún, phở tươi, bánh, xôi, xúc xích, sữa, giò chả, tráng miệng. Đã soát: đúng.
- Đơn vị: 0 dòng đơn mua, 0 mặt hàng, 0 dòng phiếu nhận có đơn vị khác `BaseUnitId`. Có 2 dòng `UomConversion` đang dùng.

## 5. Quyết định tự chọn

Thứ tự tiêu chí: đúng D-218 → không sai tồn / giá vốn → ít thao tác → ít sửa code.

1. **Thế nào là "hàng tươi khai sai".**
   - (a) theo kiểu bảo quản mát / đông;
   - (b) theo danh mục: cờ + mã đã sơ chế + nhóm số đông;
   - (c) chỉ theo cờ.

   → Chọn **(b)**. Phương án (a) báo sai hàng ăn ngay (bún, sữa…, khoảng 57 mã). Phương án (c) bỏ sót mã đã có SC- nhưng thiếu cờ.
2. **Việc cho người quản danh mục.**
   - (a) WorkTask nguồn AGENT qua `IWorkTaskService.SyncAgentAsync`: một việc mỗi mặt hàng, tự đóng khi danh mục đúng;
   - (b) thông báo nhóm (Notification);
   - (c) chỉ cảnh báo trên form.

   → Chọn **(a)**. Việc hiện ở "Việc của tôi", tự đóng, không trùng (D-201). Nhóm nhận việc lấy từ ma trận quyền màn `scm-ingredient`, không gõ tên nhóm cứng.
3. **Hàng khai sai khi ghi sổ.**
   - (a) giữ lô `OnHold` + thẻ `[CHO_DANH_MUC]`, gỡ giữ khi danh mục đúng;
   - (b) chặn lưu phiếu;
   - (c) cho vào tồn và chỉ cảnh báo.

   → Chọn **(a)**. Đúng "mặc định cho qua sơ chế, không lặng lẽ vào tồn" mà kho vẫn nhận được hàng. Chỉ áp ở chế độ FULL; OFF / MEASURE không có luồng sơ chế nên chỉ cảnh báo trên form.
4. **Đơn vị mua ≠ đơn vị kho.**
   - (a) phiếu giữ đơn vị mua, sổ / lô theo đơn vị kho (hệ số quy đổi hoặc số kho đã nhập);
   - (b) đổi cả phiếu nhận sang đơn vị kho;
   - (c) ghi sổ theo đơn vị mua như cũ.

   → Chọn **(a)**. Phiếu khớp hóa đơn NCC, tồn cộng đúng một đơn vị, giá vốn giữ tổng tiền.
5. **Đóng phần thiếu theo món** (không có cột theo dòng).
   - (a) thẻ `[DONG_THIEU:x]` trên `PurchaseOrderLine.Note` (cùng kiểu thẻ `[BAO_THEM:…]` của MH-1.5);
   - (b) đóng cả đơn như cũ;
   - (c) giảm `PurchaseOrderLine.Quantity`.

   → Chọn **(a)**. Phương án (b) sai D-218. Phương án (c) làm mất số đặt gốc và sai đối chiếu. Đề nghị cột thật: GAP-XNK-C1.
6. **Khóa đối chiếu công nợ NCC** (không có bảng đối chiếu – MISA lo công nợ).
   - (a) kỳ kế toán khóa + chứng từ nhập mua đã tải / đánh dấu đã lập MISA;
   - (b) chỉ kỳ kế toán;
   - (c) không chặn.

   → Chọn **(a)**. Sau khi chứng từ đã sang MISA, sửa số sẽ lệch công nợ.
7. **Tem "Đã in".**
   - (a) `markPrinted:false` + bước xác nhận riêng;
   - (b) hỏi trước khi in;
   - (c) giữ như cũ.

   → Chọn **(a)**. Chỉ ghi sau khi tem đã ra. Bot và API cũ không gửi cờ nên giữ hành vi cũ (xem yêu cầu chéo 3).
8. **Ngưỡng "sắp hết hạn" = 30 ngày.** Đặt hằng số `ReceivingCatalogRules.NearExpiryDays` (PROPOSED – BA/PO CONFIRM) vì không được sửa `BusinessRulesOptions.cs` → yêu cầu chéo 1.

## 6. Yêu cầu chéo

1. **Cấu hình (chủ BusinessRulesOptions):** thêm `BusinessRules:Receiving:NearExpiryWarnDays` (mặc định 30) vào `ReceivingRulesOptions`, rồi thay hằng `ReceivingCatalogRules.NearExpiryDays` bằng `_rules.Receiving.NearExpiryWarnDays` ở `GoodsReceiptService.CreateCoreAsync`.
2. **Mua hàng (PurchaseOrderService / MaterialRequirement – làn ngoài):** số "còn phải nhận / đang về" ở chi tiết đơn mua và MRP cần trừ `PurchaseLineShortClose.ClosedQuantity(line.Note)`. Hiển thị ghi chú dòng nên dùng `PurchaseLineShortClose.Strip(note)` để ẩn thẻ máy. `RefreshReceiptStatusAsync` có thể coi dòng `received + closed ≥ qty − tolerance` là đủ (hiện tại làn C đặt `ShortClosed` thay cho việc này).
3. **Tem (`lot-tag.js`, bot in tem):** dùng `APP.labelPrintAndConfirm(items, after, print)` (kho-today.js), hoặc gửi `markPrinted:false` rồi gọi `MaterialLot/ConfirmLabelsPrinted`. Hiện `lot-tag.js` vẫn ghi "đã in" ngay ở hộp "In tem lô"; riêng tự in sau khi nhận đã đi qua `APP.printLotIds`, có xác nhận.
4. **Làn D (chi tiết / in phiếu nhận):**
   - người làm từng dòng: `GET api/GoodsReceipt/GetLineActors?id=<GoodsReceiptId>`;
   - sửa số nhận: AuditChange tự động của `GoodsReceiptLine` (ReceivedQuantity) + AuditChange `EntityName = GoodsReceiptLine`, `Action = ReceiveAdjust`;
   - bút toán điều chỉnh: `InventoryTransaction.TransactionType = ADJUSTMENT`, **`ReferenceType = "GoodsReceipt"`** (`ReceivingCode.GoodsReceiptReference`, cùng tham chiếu với bút toán RECEIPT gốc), `ReferenceId = GoodsReceipt.Id`, `TransactionNumber = <số phiếu>-DC`, `Reason` = lý do. Không có ReferenceType riêng.
5. **Làn A (`ShiftIssueSyncService`):** làn C gọi theo hợp đồng §2.1 với các nguồn `GOODS_RECEIPT` (Id / số phiếu nhận), `PREP_INTAKE` (Id / số phiếu sơ chế, mã đã sơ chế) và `OTHER` (sửa số nhận tăng). Cảnh báo `ListWarning` và `ListIssueNumber` được hiện cho kho.
6. **Danh mục nguyên liệu (màn `scm-ingredient` – ngoài làn):** có thể hiện danh sách `GET api/GoodsReceipt/GetCatalogProblems` (khai thiếu + số lô đang giữ) ở đầu màn.

## 7. API (cho kịch bản UAT làn D)

| Route | Quyền | Vào | Ra |
|---|---|---|---|
| `POST api/GoodsReceipt/CreateMany` (cũ) | Thêm `scm-gr` | JSON. Mỗi dòng thêm `stockQuantity?` (số theo đơn vị kho khi chưa khai quy đổi) và `shortDecision?` (`TOP_UP` / `CLOSE` theo món) | thêm `listCatalogProblem[]`, `listShiftIssueNumber[]` |
| `GET api/PurchaseOrder/GetReceivingBundle` (cũ) | như cũ | – | dòng thêm `prepKind`, `prepKindName`, `catalogProblem`, `stockUnitId`, `stockUnitName`, `stockFactor`, `needsStockQuantity` |
| `POST api/GoodsReceipt/AdjustReceived` | Sửa `scm-gr` (hoặc `scm-today`) | form `GoodsReceiptLineId`, `NewQuantity`, `Reason` | `GoodsReceiptAdjustResultModel` (old / new / delta, `purchaseOrderStatus(+Name)`, `adjustedBy`, `listWarning`) |
| `GET api/GoodsReceipt/GetCatalogProblems` | Xem `scm-gr` / `scm-ingredient` / `scm-today` | – | `listData[]`: `CatalogPrepProblemModel` (mã, tên, nhóm, vấn đề, `heldLotCount`) |
| `POST api/GoodsReceipt/ReleaseCatalogHold` | Sửa `scm-gr` / `scm-today` | JSON `{ listMaterialLotId: [] }` (trống = mọi lô đang giữ) | `data` = số lô đã gỡ |
| `GET api/GoodsReceipt/GetLineActors?id=` | Xem `scm-gr` / `scm-today` | Id phiếu nhận | `listData[]`: `goodsReceiptLineId`, `receivedBy`, `adjustedBy`, `weighedBy`, `postedBy` (`{userId, fullName, roleName, date}`), `listAdjust[]` |
| `POST api/MaterialLot/PrintLabels` (cũ) | In `scm-inv-balance` / `scm-gr` / `scm-prep` / `scm-label` / `scm-today` / `scm-kstore` | thêm `markPrinted` (false = không ghi đã in) | PDF |
| `POST api/MaterialLot/ConfirmLabelsPrinted` | như PrintLabels | JSON `{ listItem: [{ materialLotId, copies }] }` | `data` = số tem đã ghi |
| `GET api/MaterialLot/GetLabelQueue` (cũ) | như cũ | – | `suggestedCopies` = số kiện |
| `GET api/WarehouseToday/GetIntake` (cũ) | như cũ | – | dòng thêm `receivedBy`, `adjustedBy`, `weighedBy`, `postedBy`, `canAdjust`, `catalogHeld` |

## 8. GAP PROPOSED – BA/PO CONFIRM

- **GAP-XNK-C1:** đóng phần thiếu theo dòng đơn mua chưa có cột riêng. Đề xuất `PurchaseOrderLine.ShortClosedQuantity decimal(18,3) NULL`. Tạm dùng thẻ `[DONG_THIEU:x]` trong `PurchaseOrderLine.Note`.
- **GAP-XNK-C2:** số theo đơn vị kho của dòng phiếu nhận khi chưa khai quy đổi chưa có cột riêng. Đề xuất `GoodsReceiptLine.StockQuantity decimal(18,3) NULL`, `GoodsReceiptLine.StockUnitId uniqueidentifier NULL`. Tạm dùng AuditChange `GoodsReceiptLine` / `ReceiveStockQty`.
- **GAP-XNK-C3:** trạng thái "chờ khai lại danh mục" của lô chưa có giá trị riêng. Tạm dùng `MaterialLot.Status = OnHold` + thẻ `[CHO_DANH_MUC]` trong Note. Đề xuất thêm giá trị trạng thái lô `CatalogHold` vào STATUS_CATALOG.
- Ngưỡng 30 ngày sắp hết hạn và quy tắc nhóm số đông (từ một nửa) của "khai sai danh mục": PROPOSED.

## 9. Chưa làm / còn rủi ro

- Chưa chạy API thật trên DB dev (cổng 5133) và chưa chụp màn hình / chạy `responsive-audit` cho `receive`, `kho-today`, `label-queue` (lượt này không chạy `ng build` / full-flow theo phân công). Hộp chọn từng món, hộp sửa số nhận và hộp xác nhận tem mới chỉ qua `node --check` → cần UAT giao diện.
- Ở chế độ OFF / MEASURE, hàng khai sai chỉ được cảnh báo trên form (không giữ lô, không lập việc).
- Hàng khô ghi sổ hệ số quy đổi theo nhật ký số kho: sau khi sửa số nhận, hệ thống ghi lại nhật ký theo hệ số cũ. Đổi quy đổi giữa chừng không tính lại lô đã nhận.
- `WarehouseIntakeRowModel.ReceivedQuantity` vẫn theo đơn vị mua trong khi `UnitName` là đơn vị kho (như cũ). DB dev không có trường hợp đơn vị khác nhau, nhưng nên hiện cả hai khi có.
- Người nhập kho của hàng khô = người lập dòng phiếu nhận (tự ghi sổ khi lưu). Phiếu ghi sổ tay sau QA chưa tách người ghi sổ riêng.
- `CanAdjust` trên "Kho hôm nay" không kiểm trước "lô đã xuất" (máy chủ kiểm lúc sửa và báo dùng kiểm kê).
- `lot-tag.js` (ngoài làn) vẫn ghi "đã in" ngay ở hộp In tem lô → yêu cầu chéo 3.
- Đã sửa hạ tầng test dùng chung `InMemoryApiFactory` (thêm hook, không đổi hành vi). Khi gộp các làn cần để ý xung đột nếu làn khác cũng sửa file này.
