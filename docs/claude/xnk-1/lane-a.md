# XNK-1 – Làn A (Xuất kho): XNK-1.1 + XNK-1.2

Nhánh `feat/XNK-1a` (tách từ XNK-1.0 `7753ae21`), worktree `wt-xnk-a`.

## 1. Kế hoạch
1. Viết test tái hiện TRƯỚC khi sửa (4 tình huống D-218 c, d, k) – chạy trên code cũ, ghi kết quả.
2. `ReservationRules.ReserveAsync` thêm chế độ bù (top-up) để giữ chỗ phần còn thiếu, dùng lại đúng quy tắc giữ chỗ cũ.
3. Thân `ShiftIssueSyncService` (`OnStockArrivedAsync`, `SyncOpenShiftsAsync`, lập phiếu ca theo kho, giảm suất) + `ShiftNeedRules` (số cần theo hàm mẻ, nguồn còn thiếu).
4. `CreateShiftIssueDraftsAsync` dùng lập phiếu theo kho; `Supplement` ghi giảm suất; phiếu tách giữ loại / mẻ / lý do / người xin.
5. API mới (controller partial) + test bổ sung (song song, sửa tay, đã ghi sổ, giảm suất).
6. XNK-1.2: `GetKitchenOut` theo nguyên liệu cả ca + FE `kho-work.js`.
7. Build sln, test theo bộ lọc, commit, ghi tệp này.

## 2. Đã làm
| Mục | Tệp chính | Commit |
|---|---|---|
| XNK-1.1 | `ShiftIssueSyncService.cs` (viết lại, gồm `ShiftNeedRules`), `ReservationRules.cs` (top-up + `TopUpGate` / `TopUpLock` / `ReserveTopUp`), `ProductionPlanService.Issue.cs`, `ProductionPlanService.Supplement.cs`, `MaterialIssueService.cs` (ctor `Lazy<IShiftIssueSyncService>`, `SplitUnscannedFreshAsync`), `MaterialIssueService.Shift.cs` (PostShiftByWarehouse, SyncShiftIssues, ResolveShiftDecrease, XnkOrderNeedsAsync), `IShiftIssueSyncService.XnkA.cs`, `IMaterialIssueService.XnkA.cs`, `ConstantHelper.XnkA.cs`, `XnkShiftIssueModels.cs`, `MaterialIssueController.XnkA.cs` (+ `partial` ở `MaterialIssueController.cs`, `IShiftIssueSyncService.cs`, `IMaterialIssueService.cs` – mỗi tệp đổi 1 từ) | `5c3362d4` |
| XNK-1.2 | `WarehouseTodayService.KitchenOut.cs`, `WarehouseTodayService.KitchenOutShift.cs` (mới), `WarehouseKitchenOutModels.cs`, FE `modules/kho-work.js` | `5cd5642f` |

Tóm tắt hành vi:
- **Hàng vào kho → phiếu ca** (D-218 c): `OnStockArrivedAsync` / `SyncOpenShiftsAsync` lấy lệnh SX còn nấu (Phát hành / Đang SX, kế hoạch Đã duyệt / Phát hành, hôm nay + mai), sắp theo giờ mẻ sớm nhất → giữ chỗ bù phần còn thiếu (cần − đã xuất − kho bảo quản cấp − đang giữ) → chỉ phần **giữ chỗ mới tăng** được thêm vào phiếu ca Nháp của (lệnh, kho); phiếu ca đã ghi sổ → phiếu Nháp mới cùng kế hoạch × ca. Dòng thêm có ghi chú `Phiếu tự thêm vừa nhập kho (<số chứng từ>)`. Phần giữ được mà không đặt được lên phiếu (lô bị chặn / chỉ ở kho bảo quản) → trả giữ chỗ, lượt sau thử lại. Tắt bằng `BusinessRules:Issue:ShiftAutoTopUp`.
- **Phát hành** (D-218 d): mỗi lệnh × kho đang có hàng một phiếu Nháp (FEFO/FIFO theo kho); thiếu một món chỉ cảnh báo món đó (`XnkShiftNotPlaced`) – không còn "Không lập được phiếu xuất" làm mất cả phiếu.
- **Giảm suất sau chốt** (D-218 f): `Supplement` ghi `AuditChange` (EntityName `ProductionOrder`, Action `XnkPortionDecrease`, Changes "- Giảm suất sau chốt: n phần – đơn …") trên lệnh nhiều suất trước. Số cần giảm theo; màn kho hiện "bếp cần X, phiếu đang Y" → **Lấy số mới** (giảm dòng Nháp, phiếu ca trước, dòng mới trước; trả giữ chỗ về số bếp còn cần) / **Giữ số cũ** (ghi "Giữ số cũ khi giảm suất – giờ – người" vào ghi chú phiếu; banner hiện lại nếu có lần giảm mới sau giờ đó). Xuất dư đã ghi sổ → cột Còn thiếu ghi "Đã xuất dư X, nhận lại qua Giao dư".
- **Tách phiếu khi ghi sổ hàng tươi chưa quét** (D-218 k): phiếu tách giữ `IssueKind`, ghi chú gốc (số mẻ "Mẻ … – lệnh SX …" đầu ghi chú → `BatchOf` khớp, lý do, "Bếp xin xuất thêm"), + dòng "Tách từ phiếu …"; `CreatedBy` / `CreatedDate` = phiếu gốc (gán lại sau khi lưu vì DbContext tự ghi người tạo).
- **Xuất cho bếp** (D-218 e): mặc định **Theo nguyên liệu** – mỗi kho một khối (nút "Ghi sổ xuất n mặt hàng" → `PostShiftByWarehouse`), khối "Chưa có hàng trong kho" cho nguyên liệu chưa lên phiếu; cột Nguyên liệu · Cần cả ca · Đã xuất · Xuất lần này · Lô (Tự trừ lô cũ nhất / Quét tem = `APP.issueScan`, giữ D-197) · Còn thiếu + nhãn nguồn. **Theo mẻ** giữ bảng cũ (chân Ghi sổ xuất ca), cột "Cần cho mẻ" = cần của lệnh × tỷ lệ suất mẻ (không có công thức → như cũ phiếu + đã cấp), thêm dòng nguyên liệu công thức chưa có phiếu. Mở tab gọi `SyncShiftIssues` (1 lần / ngày đang xem, chỉ người có Sửa `scm-issue`, ngày ≥ hôm nay). Giữ `<div id="kwKdiff">` + `APP.khoKitchenDiff(...)`.

## 3. Test
Lớp mới `AppDelicare.Tests/Inventory/Xnk1AShiftIssueTests.cs` (10 test, xanh):

| Test | Trên code cũ (trước sửa) |
|---|---|
| ① `Chicken_received_in_the_morning_is_added_to_the_shift_issue_once` | **Đỏ** – `AddedLineCount = 0`: thân sync rỗng, gà không bao giờ vào phiếu |
| ② `Ingredients_in_two_warehouses_get_one_shift_issue_per_warehouse` | **Đỏ** – gạo kho A = 0: một phiếu/lệnh ở kho "nhiều tồn nhất", dòng ở kho khác làm `Create` lỗi cả phiếu |
| ③ `Missing_one_item_does_not_drop_the_whole_shift_issue` | **Đỏ** – gạo = 0: thiếu một món làm mất cả phiếu (lỗi thật, cùng gốc với ②) |
| ④ `Extra_issue_split_for_unscanned_fresh_keeps_kind_batch_reason_and_requester` | **Đỏ** – `BatchOf(split) = null`, mất lý do, người xin = người ghi sổ (lỗi thật) |
| `Two_concurrent_runs_never_reserve_more_than_stock_and_earlier_shift_first` | (mới) 3 lượt song song, gà 20: giữ đúng 20, ca Sáng 15 / Trưa 5 |
| `Hand_edited_draft_only_gets_the_new_shortfall` | (mới) Nháp 10 sửa 9, nhập thêm → 14 |
| `Posted_shift_issue_gets_a_new_draft_for_the_late_goods` | (mới) |
| `Portion_decrease_after_lock_offers_take_new_or_keep_old` | (mới) giảm qua Order/RequestChange + ApprovalRequest/Decide thật |
| `Kitchen_out_lists_whole_shift_by_ingredient_with_need_short_source_and_store_blocks` | (mới, XNK-1.2) |
| `Kitchen_out_shows_decrease_banner_until_resolved` | (mới, XNK-1.2) |

Hồi quy (`dotnet test --filter`, xanh hết): Kho5Today, Kbep1, MaterialIssue, Reservation, Lotx, LotScan, LotTag, IssueExtraXk1, IssueRebalance, ProductionPlan*, AutoPlanAfterLock, InventoryProduction, InventoryTests, ProductionTests, ProductionShift, BatchMaterialUi656, ProductionDayBoard, OrderDay, ContractForecast, Purchasing, Mh11, ApprovalMilestone, OrderWeekLock, ProductionBatchComplete, ProductionLineUi, ProductionPlanDays, Print, PermissionStandard, Permission, Menu5Permission, RouteCopyGh25, SqlServer2022Compatibility. `dotnet build AppDelicare.sln` xanh. `node --check kho-work.js` đạt.
`Kho5TodayTests` không phải đổi kỳ vọng: seed không có ảnh chụp công thức → "Cần cho mẻ" giữ cách cũ (phiếu + đã cấp); nghĩa mới D-218 kiểm ở 2 test Kitchen_out_*.

## 4. Quyết định tự chọn
Tiêu chí: đúng D-218 → không sai tồn / giá vốn → ít thao tác → ít sửa code.

1. **"Mỗi kho một phiếu cho ca"** – (a) **[chọn]** phiếu theo lệnh × kho, màn gom theo kho + Ghi sổ theo kho: giữ `MaterialIssue.ProductionOrderId` đúng (giá vốn CostingRules, truy xuất TraceRules, trừ giữ chỗ ConsumeAsync theo lệnh); nhược: một kho có thể có n phiếu (n lệnh) – người dùng thấy 1 khối / 1 nút. (b) một phiếu ca × kho, `ProductionOrderId` rỗng + lệnh trên dòng: đúng chữ nhưng phải sửa giá vốn / truy xuất / giữ chỗ ngoài làn. (c) `ProductionOrderId` = lệnh đầu: sai giá vốn lệnh khác.
2. **Không ghi đè sửa tay** – (a) **[chọn]** chỉ thêm phần giữ chỗ vừa tăng (delta trước/sau): số kho đã sửa giữ nguyên. (b) bù tới cần − đã xuất − Nháp: ghi đè số kho giảm tay. (c) đánh dấu dòng hệ thống trong ghi chú và chỉ chỉnh dòng đó: phức tạp, dễ sai khi kho sửa dòng hệ thống.
3. **Hai lượt cùng lúc** – (a) **[chọn]** `SemaphoreSlim` tĩnh (trong tiến trình, thử được InMemory) + `sp_getapplock` `Xnk:ShiftIssueTopUp` (qua tiến trình api / job, bỏ qua khi InMemory). (b) chỉ sp_getapplock: không thử được bằng test InMemory. (c) chỉ semaphore: hở khi Job chạy ở container khác.
4. **Lưu giảm suất** (không thêm cột) – (a) **[chọn]** dòng `AuditChange` `XnkPortionDecrease` trên lệnh (chỉ ghi thêm, không đổi kế hoạch bếp). (b) tự cắt suất mẻ Planned: đổi kế hoạch bếp, trái PROPOSED SALES3-E05-1 (giảm suất không cắt lệnh). (c) ghi vào Note lệnh: sửa chữ tự do, khó đọc lại.
5. **Giữ số cũ** – (a) **[chọn]** ghi "Giữ số cũ khi giảm suất – giờ – người" vào ghi chú phiếu Nháp; so giờ với lần giảm mới nhất. (b) AuditChange riêng: thêm loại vết, phải truy thêm. (c) chỉ ẩn ở trình duyệt: mất khi tải lại.
6. **Phần giữ được mà không đặt lên phiếu** – (a) **[chọn]** trả giữ chỗ (giữ chỗ luôn khớp phiếu, lượt sau thử lại). (b) giữ nguyên: tồn bị khóa mà không ai xuất. (c) đặt lên phiếu không lô: ghi sổ lỗi.
7. **Màn gọi chạy bù khi mở** – (a) **[chọn]** API POST riêng `SyncShiftIssues`, FE gọi trước `GetKitchenOut` (chỉ khi có quyền Sửa). (b) GET `GetKitchenOut` tự ghi: GET có ghi dữ liệu, người chỉ xem cũng gây ghi. (c) chỉ Job định kỳ: chậm, Job chưa có lịch.
8. **Số cần cho màn kho** – `WarehouseTodayService` (ctor không thuộc làn) lấy qua `IMaterialIssueService.XnkOrderNeedsAsync` → `ShiftNeedRules` (đúng `ReservationRules.OrderNeedsAsync` của mẻ / MRP). Phương án khác: thêm `IShiftIssueSyncService` vào ctor (sửa tệp làn khác); tính lại trong KitchenOut (hai nơi tính, dễ lệch).
9. **"Xuất lần này"** hiển thị chỉ đọc + nút Quét tem / sửa qua `APP.issueScan` (không sửa trong ô như mockup) – tránh lối ghi thứ hai cho dòng phiếu; rủi ro: khác mockup một chút.
10. **Người xem phạm vi một kho** vẫn chỉ thấy lệnh đã có phiếu ở kho mình; người xem mọi kho thấy cả lệnh chưa có phiếu nào.

## 5. Yêu cầu chéo
- **Làn C** (đã thống nhất XNK-1.0 §2.1): gọi `IShiftIssueSyncService.OnStockArrivedAsync(ingredientIds, StockArrivalSource.GoodsReceipt|PrepIntake, sourceId, sourceNumber)` **sau commit** nhận hàng khô / nhập kho sau sơ chế, bọc try/catch (lỗi chỉ cảnh báo). Mã nguyên liệu = mã vào tồn (mã sơ chế với hàng qua sơ chế).
- **ProductionPlanService.cs (Release, ngoài làn)**: giữ chỗ lúc phát hành chưa lấy `ReservationRules.TopUpGate` / `TopUpLock` → nên bọc đoạn `ReserveAsync` như sau để không chạy chen với chạy bù:
  ```csharp
  await ReservationRules.TopUpGate.WaitAsync();
  try { await DbLocks.AcquireAsync(db, ReservationRules.TopUpLock); /* ReserveAsync … CommitAsync … ReallocateAsync */ }
  finally { ReservationRules.TopUpGate.Release(); }
  ```
- **Làn B** – đã làm theo tin điều phối: (1) phiếu tách giữ `IssueKind`, số mẻ, lý do, `CreatedBy` (sửa ở `MaterialIssueService.cs › SplitUnscannedFreshAsync` – nhánh làn A hàm này nằm ở `MaterialIssueService.cs`, không ở `.Scan.cs`); test làn A ④ kiểm cùng điều kiện với `Xnk1BKitchenReceiveTests.Extra_split_on_post_keeps_kind_batch_reason_and_requester`. (2) `GetSetup.KitchenDeviationCount` và `Deviation` trên dòng Xuất cho bếp loại dòng có `AuditChange` EntityName `MaterialIssueLine` + Action `KitchenDiffResolved` (IdChange = dòng). Nhánh A chưa có hằng `MaterialIssueService.DiffEntity / DiffResolvedAction` (nằm ở `Receive.cs` nhánh B) nên dùng hằng chuỗi cục bộ `KitchenDiffEntity` / `KitchenDiffResolvedAction` trong `WarehouseTodayService.KitchenOut.cs` – sau khi gộp nên thay bằng hằng của làn B. Màn Bảng nguyên liệu (MaterialBoard, làn B) nên dùng cùng số cần `XnkOrderNeedsAsync` và giảm suất `ShiftNeedRules` để hai màn cùng số.
- **Làn D** (`MaterialIssue/GetDetail`, `Print`): dòng ghi chú "Phiếu tự thêm …" nằm ở `MaterialIssueLine.Note` – nên hiện trên chi tiết / bản in.

## 6. API mới (cho làn D / FE)
| Route | Quyền | Request (`[FromForm]`) | Response |
|---|---|---|---|
| `POST api/MaterialIssue/SyncShiftIssues` | `scm-issue` Sửa | `Date` (ngày, rỗng = hôm nay) | `Result<ShiftIssueSyncResult>` `{ addedLineCount, newDraftCount, listIssueNumber[], listWarning[] }` |
| `POST api/MaterialIssue/PostShiftByWarehouse` | `scm-issue` Sửa | `Tag` (khóa nhóm `[XUAT_CA:<số KH>\|<mã ca>]` – lấy từ `listStore[].tag`), `WarehouseId` | `Result<int>` số phiếu đã ghi sổ; thông báo như PostShift (kèm phiếu chờ quét tem) |
| `POST api/MaterialIssue/ResolveShiftDecrease` | `scm-issue` Sửa | `ProductionPlanId`, `ShiftCode`, `Keep` (true = Giữ số cũ, false = Lấy số mới) | `Result<int>` số nguyên liệu xử lý; 400 "Ca này không có phiếu xuất Nháp nhiều hơn số bếp cần…" khi không có gì |

`GET api/WarehouseToday/GetKitchenOut` thêm trường: `listItem[]` (`ingredientId, ingredientName, unitName, warehouseId?, warehouseName, needQuantity` (đã trừ kho bảo quản cấp)`, suppliedQuantity, issuedQuantity, draftQuantity, shortQuantity, overQuantity, unitMissing, lotNumber, lotConfirmed, partText, listDraftIssue[{id, issueNumber}], listWhere[{text, tone}]`), `listStore[]` (`warehouseId, warehouseName, tag, draftCount, draftLineCount, unconfirmedLineCount`), `listAutoAdded[{ingredientName, text}]`, `listDecrease[{ingredientName, unitName, needQuantity, onIssueQuantity}]`, `productionPlanId`, `decreasedPortions`. `listBatch[].listLine[].needQuantity` đổi nghĩa (cần theo công thức × tỷ lệ suất mẻ).

## 7. Chưa làm / còn rủi ro
- Chưa kiểm giao diện bằng trình duyệt / `responsive-audit.mjs` và chưa chạy API thật trên DB dev (chỉ test InMemory + `node --check`) – cần chạy khi gộp (DoD §4.6 điểm 2, 5, 9).
- Phát hành kế hoạch giữ chỗ ngoài `TopUpGate` (yêu cầu chéo ở trên) – hiếm khi chạy cùng lúc với chạy bù nhưng có thể.
- Lô cụ thể trên phiếu Nháp có thể trùng với giữ chỗ của lệnh khác (phân bổ FEFO theo lệnh); bước Ghi sổ đã có cân lại lô (Rebalance) xử lý.
- Nhãn "Chờ giao bù" suy từ đơn mua đã nhận một phần; làn C có thể có cờ riêng – nên dùng chung khi gộp.
- Người dùng chỉ xem một kho không thấy nguyên liệu của lệnh chưa có phiếu ở kho mình (xem QĐ 10).
- Giảm suất ghi theo nhu cầu món (đã gồm dự phòng của dòng) – chưa kiểm với đơn nhiều món / lựa chọn món.
- `Job` chưa có lịch gọi `SyncOpenShiftsAsync` định kỳ (màn mở mới chạy bù).
