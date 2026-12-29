# XNK-1 – Làn B: Bếp nhận (XNK-1.3, XNK-1.4)

Nhánh `feat/XNK-1b` (từ XNK-1.0 `7753ae21`). Căn cứ: D-218 (DECISIONS), `docs/claude/xnk-1/XNK-1.0.md`, mockup `docs/frontend-handoff/assets/nhap-xuat-kho-theo-ca/`.

## Kế hoạch
1. Viết thân 4 hàm hợp đồng ở `MaterialIssueService.Receive.cs`: `GetKitchenShifts`, `KitchenReceiveShift`, `GetKitchenDiffs`, `ResolveKitchenDiff`.
2. Chọn cách lưu kết quả xử lý lệch mà không thêm cột (3 phương án, mục Quyết định).
3. Thêm chặn khi hủy phiếu (`Cancel`): bếp đã nhận / mẻ đã nấu thì chặn; còn lại thì hủy, trả hàng về tồn và giữ chỗ lại cho ca.
4. Xin xuất thêm: test luồng tạo phiếu / từ chối, nhận riêng; test tái hiện phần tách khi ghi sổ.
5. Giao diện: khối "Nhận hàng cả ca" ở `kitchen-today.js` (bỏ bước nhận theo mẻ, giữ cân rã đông ở bước nấu), khối "Bếp nhận lệch" `kho-kitchen-diff.js`.
6. Viết test `Xnk1BKitchenReceiveTests`, sửa test cũ đổi nghĩa theo D-218, build, chạy test theo bộ lọc.

## Đã làm

### XNK-1.3 – Bếp nhận cả ca + xử lý lệch
- `AppDelicare.Services/Implement/MaterialIssueService.Receive.cs`:
  - `GetKitchenShifts(date)`: theo từng ca có mẻ trong ngày, trả phiếu kho đã ghi sổ (Issued) chưa nhận (`ListPending`) và đã nhận (`ListReceived`), kèm người xuất (bút toán ISSUE đầu tiên), người nhận (họ tên, vai trò, giờ) và dòng (đông lạnh, quá ngưỡng). Ca của phiếu là ca của lệnh sản xuất.
  - `KitchenReceiveShift`: khóa `KitchenShift:{ngày}:{ca}`. Nhận mọi phiếu chưa nhận của ca, hoặc chỉ các phiếu được gửi lên. Số nhận mặc định bằng số kho xuất; chỉ những dòng được gửi lên mới đổi số. Ghi `KitchenReceivedBy` = người đang đăng nhập (`ICurrentActor`) và `KitchenReceivedDate` lên từng phiếu, `ReceivedQuantity` lên từng dòng.
    - Người bấm sau nhận `XnkKitchenAlreadyReceived`, kèm tên người đã nhận và giờ nhận.
    - Phiếu xuất sau (xuất thêm, xuất tiếp) có `KitchenReceivedBy` trống, nên được nhận riêng ở lượt sau.
    - Dòng lệch quá `Prep:KitchenReceiveTolerancePercent` (2%) thì báo bot VH cho các nhóm `Issue:KitchenDiffAlertGroups`. Lệch từ 2% trở xuống chỉ ghi nhận.
  - `GetKitchenDiffs(fromDate, onlyOpen)`: liệt kê dòng lệch theo kho người dùng được xem, mặc định 7 ngày.
  - `ResolveKitchenDiff`:
    - **Kho xuất sai** (`WRONG_ISSUE`): ghi bút toán `ADJUSTMENT` số `<phiếu>-DC`, `ReferenceType=MaterialIssue`, `ReferenceId=<phiếu>`, cùng lô và giá vốn của bút toán ISSUE gốc. Bếp nhận thiếu thì ghi nhập lại tồn; bếp nhận thừa thì xuất thêm từ lô đó, thiếu tồn thì chặn. Sau đó sửa số xuất của dòng `MaterialIssueLine.Quantity` thành số bếp nhận, nên giá vốn mẻ (CostingRules) và bút toán kế toán đọc đúng; rồi tính lại giữ chỗ.
    - **Hao hụt** (`LOSS`): bắt buộc lý do (≥ 3 ký tự), tồn không đổi. Bếp nhận nhiều hơn số kho xuất thì không cho chọn Hao hụt.
    - Cả hai cách đều ghi một dòng `AuditChange` (`MaterialIssueLine` / `KitchenDiffResolved`, JSON gồm cách xử lý, lý do, số xuất và số nhận gốc). Dòng đã xử lý thì báo `XnkDiffAlreadyResolved`; dòng lệch trong ngưỡng thì báo `XnkBDiffWithinTolerance`. Kỳ kế toán đã khóa thì chặn.
  - `XnkActorRules` (public static) gồm `LoadAsync` và `Actor`, trả họ tên kèm vai trò của người dùng. Làn D dùng lại được.
- `ProductionBatchService.Kitchen.cs`:
  - `GetKitchenToday` trả thêm `FrozenLines` / `FrozenThawed` cho từng mẻ, để hiện nút "Cân sau rã đông" ở bước nấu.
  - Thêm `RequireActorUserId()` (khai báo ở `IProductionBatchService.XnkB.cs`; interface gốc chuyển thành `partial`).
- Model:
  - `XnkKitchenReceiveModels.cs` thêm `BatchNumber` (phiếu xuất thêm), `ShiftCode`, `WarehouseName` và `SmallDiffCount`.
  - `KitchenTodayModels.cs` thêm `FrozenLines` và `FrozenThawed`.
- Thông báo mới nằm ở `AppDelicare.Model/Helper/ConstantHelper.XnkB.cs`.
- FE `modules/kitchen-today.js`:
  - Bỏ bước "Nhận hàng cho mẻ".
  - Thêm tab **Nhận hàng cả ca**: gộp theo mặt hàng, số điền sẵn bằng số kho xuất, chỉ sửa dòng lệch (số sửa được chia lại theo tỷ lệ cho các dòng phiếu). Có **một nút** "Đã nhận đủ cả ca" hoặc "Xác nhận, n dòng lệch". Hiện người xuất, người nhận (họ tên, vai trò, giờ); phiếu cũ hiện "–". Phiếu xuất thêm có nhãn "Xuất thêm cho <mẻ>".
  - Thanh nhắc "Bếp chưa nhận hàng của ca này – vẫn nấu được…" kèm nút mở tab. Lời nhắc này cũng hiện khi bắt đầu nấu lúc chưa nhận.
  - Nút "Cân sau rã đông" ở mẻ có hàng đông lạnh, chạy khi bật `Prep:KitchenReceiveWeigh`. API nhận theo mẻ cũ (`ProductionBatch/KitchenReceive`) giữ nguyên để tương thích; FE chỉ dùng nó để ghi số sau rã đông.
- FE `modules/kho-kitchen-diff.js`: `APP.khoKitchenDiff(host,{day,shift,reload})` hiện khối "Bếp nhận lệch số kho xuất", dòng của ca đang xem xếp trước. Mỗi dòng có 2 nút: Kho xuất sai (ghi chú không bắt buộc) và Hao hụt (bắt buộc lý do).
- FE `modules/batch-material.js`: đổi chữ "Đã nhận đủ n / N" thành "Kho đã xuất đủ n / N", vì bếp không còn nhận theo mẻ.

### XNK-1.4 – Xin xuất thêm, hủy phiếu
- `MaterialIssueService.cs` chỉ sửa `Cancel`, phần còn lại nằm ở helper `MaterialIssueService.CancelXnk.cs`.
  - Phiếu đã ghi sổ mà bếp đã nhận (có `KitchenReceivedDate` hoặc có dòng đã có `ReceivedQuantity`) thì báo `XnkIssueCancelReceived`.
  - Mẻ đã bắt đầu nấu (Cooking / QCPending / Passed / Failed / Packed) thì báo `XnkIssueCancelCooked`. Với phiếu SHIFT, kiểm mọi mẻ của lệnh; với phiếu khác, kiểm mẻ ghi trong phiếu.
  - Trường hợp còn lại vẫn hủy như cũ: bút toán đảo đưa hàng về tồn. Sau khi commit, giữ chỗ được trả lại cho ca: `ReservedQuantity` tăng lên tới (cần − số còn xuất), trạng thái về Reserved / PartiallyIssued, rồi tính lại giữ chỗ. Thông báo: "Đã hủy phiếu xuất – hàng về tồn, giữ chỗ lại cho ca".
- Xin xuất thêm (`ProductionBatchService.Extra.cs`, `IssueExtraRules`): code cũ đã đúng D-218 i, nên không sửa; test xác nhận luồng ở mục Test.

## Test
`AppDelicare.Tests/Production/Xnk1BKitchenReceiveTests.cs` có 9 test: 8 đạt, 1 đỏ có chủ đích (tái hiện lỗi, xem Yêu cầu chéo).

| Test | Nội dung |
|---|---|
| `Kitchen_receives_whole_shift_once_with_prefilled_numbers_actor_and_second_click_is_told_already_received` | Một lần nhận ghi người nhận và giờ nhận lên từng phiếu, số nhận điền sẵn; người bấm sau nhận `XnkKitchenAlreadyReceived`; phiếu xuất sau nhận riêng |
| `Kitchen_head_with_additive_group_receives_and_view_only_or_storekeeper_cannot` | Bếp trưởng (OPS-KIT + OPS-KIT-HEAD) nhận được; người chỉ xem và thủ kho nhận 403 |
| `Over_tolerance_goes_to_warehouse_wrong_issue_fixes_stock_line_and_ledger_small_diff_is_only_recorded` | Lệch quá 2%: bút toán ADJUSTMENT, tồn L1 về đúng, dòng 8→7, AuditChange ghi một lần; lệch ≤ 2% chỉ ghi nhận; nhân viên bếp không xử lý được |
| `Loss_needs_reason_keeps_stock_and_kitchen_receiving_more_must_be_wrong_issue_which_issues_more` | Hao hụt bắt buộc lý do, tồn giữ nguyên; bếp nhận thừa thì phải chọn Kho xuất sai (xuất thêm 0,5) |
| `Cooking_without_receiving_is_allowed` | Chưa nhận vẫn bắt đầu nấu được |
| `Cancel_issued_before_kitchen_receives_returns_stock_and_re_reserves_for_the_shift` | Hủy trước khi nhận: tồn về, giữ chỗ lại 10 kg |
| `Cancel_is_blocked_after_kitchen_received_or_batch_cooking` | `XnkIssueCancelReceived` / `XnkIssueCancelCooked` |
| `Extra_request_is_issued_by_warehouse_and_received_separately_or_rejected_with_reason` | Từ chối bắt buộc lý do; phiếu xuất thêm có `BatchNumber`, nhận riêng |
| `Extra_split_on_post_keeps_kind_batch_reason_and_requester` | **ĐỎ (tái hiện)**: phần tách khi ghi sổ mất mẻ, lý do và người xin |

Sửa test cũ theo D-218 j (thay D-53 a): `InventoryProductionTests` trước đây chờ giữ chỗ ở trạng thái "Issued" sau khi hủy phiếu. Nay sau khi hủy, giữ chỗ phải về "Reserved"; khi đóng lệnh thì về "Released".

Lệnh đã chạy:
- `dotnet build AppDelicare/AppDelicare.sln`: đạt.
- `dotnet test --filter` (Xnk1B, KitchenToday, Kbep1, IssueExtraXk1, InventoryProduction, Kho5, WarehouseToday): 33 test, đạt 32, đỏ 1 (test tái hiện).
- `dotnet test --filter` (InventoryTests, ProductionShift, ProductionBookSx1, LotScan, Lotx, MaterialIssue, Xnk): 29 test, đạt 28, đỏ 1 (cùng test tái hiện).
- `node --check` đạt với kitchen-today.js, kho-kitchen-diff.js, batch-material.js.

## Quyết định tự chọn
Tiêu chí, xét theo thứ tự: đúng D-218, không sai tồn / giá vốn, ít thao tác, ít sửa code.

1. **Nơi lưu kết quả xử lý lệch (không thêm cột).**
   - (a) **Chọn.** Ghi một dòng `AuditChange` (`MaterialIssueLine` / `KitchenDiffResolved`, JSON) làm bản ghi duy nhất cho trạng thái "đã xử lý". Với Kho xuất sai, ghi thêm bút toán `ADJUSTMENT` `ReferenceType=MaterialIssue` và sửa `MaterialIssueLine.Quantity` thành số bếp nhận.
   - (b) Chỉ ghi bút toán `ReferenceType=MaterialIssueLine`. Bỏ vì giá vốn mẻ và kế toán (đọc theo `MaterialIssue`) không thấy bút toán này, và Hao hụt không để lại dấu vết gì.
   - (c) Ghi thẻ vào Note của dòng. Bỏ vì dễ vỡ, sửa tại chỗ, không có lịch sử.
   - Lý do chọn (a): cả hai sổ đều là chỉ ghi thêm. Tồn, giá vốn mẻ và bút toán kế toán khớp số bếp nhận thật. Hao hụt vẫn có lý do và người xử lý.
2. **Lấy người thao tác trong MaterialIssueService.**
   - **Chọn:** thêm `RequireActorUserId()` vào `IProductionBatchService` qua file interface partial; service đã inject sẵn `Lazy<IProductionBatchService>`.
   - Không sửa constructor dùng chung (sẽ chạm file / test của làn khác).
   - Không đọc user từ `ModifiedBy` (sai khi chạy job).
3. **Ca của phiếu xuất = ca của lệnh sản xuất** (`ProductionOrder.ShiftId`), áp cho mẻ có ngày bắt đầu là ngày đang xem. Lý do: phiếu không có cột ca; phiếu SHIFT, phiếu xuất thêm và phiếu nhận lẻ đều gắn theo lệnh.
4. **Chặn hủy phiếu khi bất kỳ dòng nào đã có `ReceivedQuantity`**, kể cả dòng do API nhận theo mẻ cũ ghi. Lý do: hàng đã sang bếp thì đưa về tồn sẽ sai tồn.
5. **Không cho xử lý dòng lệch trong ngưỡng**, và **không cho chọn Hao hụt khi bếp nhận thừa**. Lý do: D-218 h ghi dòng lệch trong ngưỡng chỉ ghi nhận; nhận thừa không phải hao hụt.

## Yêu cầu chéo
- **Làn A (MaterialIssueService.Scan.cs › `SplitUnscannedFreshAsync`).** Khi ghi sổ, phần hàng tươi chưa quét được tách sang phiếu mới với Note "Tách từ phiếu … khi ghi sổ…". Việc này làm mất thẻ "Mẻ <số>" và lý do xin thêm, và `CreatedBy` thành người ghi sổ, nên `ProductionRules.BatchOf` trả null: mẻ không thấy phần này, bếp không biết phiếu xuất thêm của mẻ nào. Đề nghị:
  1. Chép thẻ mẻ và lý do của phiếu gốc vào Note của phiếu tách.
  2. Giữ `IssueKind` của phiếu gốc.
  3. Giữ người xin (`CreatedBy`) của phiếu gốc.

  Test tái hiện: `Xnk1BKitchenReceiveTests.Extra_split_on_post_keeps_kind_batch_reason_and_requester`, hiện đỏ.
- **Làn A (WarehouseTodayService.KitchenOut.cs › `KitchenDeviationCount` / `Deviation`).** Hiện đếm mọi dòng lệch quá ngưỡng. Dòng Kho xuất sai sẽ tự hết lệch vì số xuất đã sửa, nhưng dòng Hao hụt vẫn bị đếm. Đề nghị loại các dòng đã có AuditChange `KitchenDiffResolved`, hoặc dùng `MaterialIssueService.GetKitchenDiffs(onlyOpen:true)`.
- **Làn D (UAT).** Dùng `XnkActorRules.LoadAsync / Actor` (MaterialIssueService.Receive.cs) nếu cần in người xuất / người nhận.

## API (cho kịch bản UAT làn D)
| Route | Quyền | Vào | Ra |
|---|---|---|---|
| `GET api/MaterialIssue/GetKitchenShifts?date=yyyy-MM-dd` | View `prod-kitchen-today` hoặc View `scm-issue` | `date` | `Results<KitchenShiftReceiveModel>`, mỗi ca gồm `shiftCode`, `shiftName`, `canReceive`, `allReceived`, `listPending[]`, `listReceived[]`. Mỗi phiếu gồm `materialIssueId`, `issueNumber`, `batchNumber`, `issuedBy`, `kitchenReceivedBy` (`{fullName, roleName, date}`), `listLine[]` (`materialIssueLineId`, `ingredientName`, `unitName`, `issuedQuantity`, `receivedQuantity`, `isFrozen`, `overTolerance`) |
| `POST api/MaterialIssue/KitchenReceiveShift` `[FromBody]` | Edit `prod-kitchen-today` | `{date, shiftCode, listMaterialIssueId?[], listLine?[{materialIssueLineId, receivedQuantity}]}`; danh sách phiếu trống thì nhận mọi phiếu chưa nhận của ca | `Result<KitchenShiftReceiveResultModel>` gồm `receivedIssueCount`, `smallDiffCount`, `listDiff[]`. Lỗi 400: `XnkKitchenAlreadyReceived`, `XnkKitchenNothingToReceive`, `XnkBKitchenIssueNotInShift`, `XnkBKitchenLineInvalid`, `XnkBKitchenQtyInvalid` |
| `GET api/MaterialIssue/GetKitchenDiffs?fromDate=&onlyOpen=true` | View `scm-issue` | `fromDate` (mặc định hôm nay − 7), `onlyOpen` | `Results<KitchenIssueDiffModel>` gồm số xuất, số nhận, `differenceQuantity`, `differencePercent`, `mustResolve`, `resolution`, `resolutionName`, `reason`, `issuedBy`, `kitchenReceivedBy`, `resolvedBy` |
| `POST api/MaterialIssue/ResolveKitchenDiff` `[FromForm]` | Edit `scm-issue` | `MaterialIssueLineId`, `Resolution` = `WRONG_ISSUE` hoặc `LOSS`, `Reason` (bắt buộc với LOSS) | `Result<string>`. Lỗi 400: `XnkDiffResolutionInvalid`, `XnkDiffReasonRequired`, `XnkDiffAlreadyResolved`, `XnkBDiffWithinTolerance`, `XnkBDiffLossNeedsShortage`, `XnkBDiffWrongIssueShort`, kỳ kế toán đã khóa |
| `POST api/MaterialIssue/Cancel` (đã có) | như cũ | như cũ | Thêm lỗi `XnkIssueCancelReceived` / `XnkIssueCancelCooked`; thành công với phiếu đã ghi sổ trả `XnkBIssueCancelled` |
| `ProductionBatch/RequestExtraIssue`, `ResolveExtraIssue` (đã có) | như cũ | như cũ | Không đổi |

## Chưa làm / còn rủi ro
- **Chưa chạy trên DB dev / trình duyệt.** Chưa chạy API 5132, chưa chụp ảnh, chưa chạy `responsive-audit.mjs`, chưa chạy full-flow (theo phạm vi làn B). Màn Bếp hôm nay và Việc kho hôm nay cần kiểm với tài khoản uat.ops-kit, uat.ops-kit-head, uat.ops-wh khi gộp.
- Test tái hiện phần tách vẫn đỏ cho tới khi làn A sửa `SplitUnscannedFreshAsync`.
- Kho xuất sai chỉ sửa giữ chỗ bằng `ReallocateAsync`, không ghi lại số đã tiêu thụ theo từng dòng giữ chỗ. Với lệnh đang chạy thì đủ, nhưng nên rà khi lệnh đã đóng.
- Hao hụt chưa đưa vào báo cáo hao hụt (`MealWasteRecord`). Hiện chỉ lưu ở AuditChange. Nếu cần đưa vào báo cáo thì phải mở task riêng.
- Lời nhắc "chưa nhận vẫn nấu" mới chỉ ở giao diện; máy chủ (`Start`) chưa trả lời nhắc này.
