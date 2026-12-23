# XNK-1.0 – Nền chung (phiên điều phối, 23/12/2026)

Nguồn: D-218 (DECISIONS) · ROADMAP mục ★ XNK-1 · mockup `docs/frontend-handoff/assets/nhap-xuat-kho-theo-ca/index.html`. Mockup khác D-218 → D-218 thắng.
Gốc: `feat/XNK-1` từ `main` b2b46017 (đã có MH-1). Làn tách từ commit XNK-1.0 của `feat/XNK-1`.

## 1. Rà code sau MH-1 – Giữ / Sửa / Bỏ / Xung đột

| Chỗ | Hiện trạng (đọc code b2b46017) | Kết luận | Làn |
|---|---|---|---|
| `ProductionPlanService.Issue` `CreateShiftIssueDraftsAsync` | Phát hành lệnh → 1 phiếu Nháp **mỗi lệnh SX**, chỉ gồm giữ chỗ đang có; kho = kho nhiều tồn nhất của cả lệnh | **Sửa** (D-218 c, d): mỗi **kho** một phiếu cho ca; phần thiếu tự thêm khi hàng vào tồn | A |
| `MaterialIssueService.Shift` (`GetShiftGroups`, `PostShift`) | Nhóm theo kế hoạch × ca; ghi sổ cả ca; hàng tươi chưa quét giữ Nháp | **Giữ** API; sửa nhóm cho phiếu nhiều kho / phiếu Nháp mới sau khi đã ghi sổ | A |
| `ReservationRules` (`ReserveAsync`, `ReallocateAsync`, `AllocationAsync`) | Giữ chỗ theo (lệnh, nguyên liệu, đơn vị) không theo kho; phân bổ FEFO suy ra | **Giữ**; làn A dùng lại để "tự giữ chỗ phần thiếu" – không viết luật giữ chỗ thứ hai | A |
| `WarehouseTodayService.KitchenOut` | Cột "Cần" = `issue + supplied` (cộng từ phiếu) → kho **không thấy thiếu** (đúng nhận định D-218) | **Sửa** (D-218 e): Cần = công thức × suất bằng **hàm mẻ đang dùng** (`ReservationRules.OrderNeedsAsync` / định mức mẻ), trừ phần kho bảo quản cấp | A |
| MH-1.1 quy tắc "đang về" (`MaterialRequirementService`, `PurchasingRules`) | Đã sửa 4 sai số mua hàng | **Giữ**; làn A dùng lại cho cột "Còn thiếu + đang ở đâu" | A |
| `MaterialIssueService.Extra` / `IssueExtraRules` / `ProductionBatchService.Extra` | Xuất thêm (XK-1) – phiếu EXTRA gắn mẻ; tách phiếu khi có hàng tươi chưa quét (`PostOrKeepDraft`, Scan) | **Sửa** (D-218 k): phần tách giữ loại, số mẻ, lý do, người xin – test tái hiện trước | A (tách) · B (xin / từ chối) |
| `MaterialIssueService.Cancel` | Hủy Nháp / Đã xuất (đảo bút toán) – không kiểm bếp đã nhận / mẻ đã nấu | **Sửa** (D-218 j): bếp đã nhận / mẻ đã nấu → chặn; chưa nhận → về tồn + giữ chỗ lại | B |
| `ProductionBatchService.Kitchen` `GetKitchenReceive` / `KitchenReceive` (theo **mẻ**, cần `Prep:KitchenReceiveWeigh`) | Ghi `MaterialIssueLine.ReceivedQuantity / ThawedQuantity`, cảnh báo lệch `Prep:KitchenReceiveTolerancePercent` | **Bỏ** bước nhận theo mẻ ở giao diện (D-218 g); **giữ** phần rã đông ở bước Nấu; API cũ giữ cho tương thích tới khi FE bỏ hẳn | B |
| `GoodsReceiptService` (+ `.Many` MH-1.7 đơn gộp / tách, `.Undo`, `.QcRelease`), `ReceivingService`, `ReceivingEntry` | Hàng khô vào tồn khi lưu phiếu (RECEIPT); hàng sơ chế vào "Đang nhập – sơ chế" (KHO-6 FULL) | **Giữ** cách nhận đơn gộp / tách (D-217); **Sửa** (D-218 b, l): ghi rõ loại trên dòng, quá hạn chặn cứng, quy đổi, đóng từng món; sau commit gọi hợp đồng §2.1 | C |
| `PrepOrderService.Work / .Intake / .Kho3` | Nhập kho sau sơ chế ghi RECEIPT mã đã sơ chế | **Giữ** chuỗi D-182 / D-192; sau commit gọi §2.1 | C |
| `WarehouseTodayService.Intake`, `LotLabelRenderer` | Nhập kho / tem | **Sửa** (D-218 m, n): sửa số nhận bằng điều chỉnh; tem = số kiện, "Đã in" khi xác nhận | C |
| `detail-scm.js`, `kho-docs.js`, mẫu in | Không có người bếp nhận | **Sửa** (D-218 i): người nhận / xuất ở danh sách, chi tiết, bản in; phiếu cũ "–" | D |
| Quyền | NV kho `OPS-WH` + Quản lý kho `OPS-SCM-HEAD` có Sửa `scm-issue`; NV bếp `OPS-KIT` có Sửa `prod-kitchen-today`; **Bếp trưởng** `OPS-KIT-HEAD` là nhóm **cộng thêm** (người dùng giữ cả `OPS-KIT` – `AdditiveHeads`) → nhận được, **không cần sửa seed** | **Giữ** | – |
| **Xung đột** | (1) KitchenOut "Cần" cũ là số phiếu – đổi nghĩa ảnh hưởng `kho-work.js` + test `Kho5TodayTests` → làn A sửa test theo D-218, không xóa. (2) Bếp nhận theo mẻ ở `kitchen-today.js` ↔ nhận cả ca: làn B thay hẳn ở FE. (3) `kho-work.js` (A) chứa điểm gắn khối Bếp nhận lệch (B) – xem §3. | | |

## 2. Hợp đồng (đã có code, build xanh)

### 2.1 Hàng vừa vào tồn → cập nhật phiếu ca (A viết, C gọi)
- `Services/Interface/IShiftIssueSyncService.cs`, `Implement/ShiftIssueSyncService.cs` (bản rỗng – **làn A sở hữu**), model `Model/Model/XnkShiftIssueModels.cs` (A).
- `OnStockArrivedAsync(ingredientIds, sourceType = StockArrivalSource.*, sourceId, sourceNumber)` → `ShiftIssueSyncResult { AddedLineCount, NewDraftCount, ListIssueNumber, ListWarning }`.
- `SyncOpenShiftsAsync(date)` – chạy bù (màn Xuất cho bếp gọi khi mở; Job có thể gọi).
- **Làn C gọi sau khi giao dịch nhận / nhập kho đã commit**, bọc try/catch, lỗi chỉ thành cảnh báo (`ListWarning` nối vào kết quả). Truyền **mã đã sơ chế** khi nhập kho sau sơ chế. Làn C có thể inject `IShiftIssueSyncService` (Autofac tự đăng ký theo tên `*Service`).
- Làn A đảm bảo: gọi lại nhiều lần không cộng trùng; hai lượt cùng lúc không giữ chỗ quá tồn; phiếu Nháp kho đã sửa tay → chỉ cộng phần thiếu mới; dòng vết `ConstantHelper.Message.XnkShiftAutoAdded`.
- Cấu hình: `BusinessRules:Issue:ShiftAutoTopUp` (mặc định true).

### 2.2 Bếp nhận cả ca + xử lý lệch (B viết)
- Cột mới (GAP-XNK-01, migration `DB/migrations/20261223_01_material_issue_kitchen_receive.sql` – **đã chạy DB dev**, chạy lại = 0): `MaterialIssue.KitchenReceivedBy` (Guid?), `MaterialIssue.KitchenReceivedDate` (datetime?). Số nhận từng dòng: `MaterialIssueLine.ReceivedQuantity`.
- Model `Model/Model/XnkKitchenReceiveModels.cs` (**làn B sở hữu**): `KitchenShiftReceiveModel`, `KitchenShiftIssueModel`, `KitchenShiftLineModel`, `KitchenShiftReceiveRequest`, `KitchenShiftReceiveResultModel`, `KitchenIssueDiffModel`, `KitchenIssueDiffResolveRequest`, `KitchenDiffResolution` (WRONG_ISSUE / LOSS), `XnkActorModel` (tên, vai trò, giờ – dùng chung cho D).
- Interface `IMaterialIssueService`: `GetKitchenShifts(date)`, `KitchenReceiveShift(request)`, `GetKitchenDiffs(fromDate, onlyOpen)`, `ResolveKitchenDiff(request)`; thân hàm bản rỗng ở **`MaterialIssueService.Receive.cs` (làn B)**.
- Controller `MaterialIssueController` (đã thêm, phiên điều phối giữ):

| Action | Quyền |
|---|---|
| `GET MaterialIssue/GetKitchenShifts?date=` | Xem `prod-kitchen-today` hoặc Xem `scm-issue` |
| `POST MaterialIssue/KitchenReceiveShift` [FromBody] | Sửa `prod-kitchen-today` |
| `GET MaterialIssue/GetKitchenDiffs?fromDate=&onlyOpen=true` | Xem `scm-issue` |
| `POST MaterialIssue/ResolveKitchenDiff` [FromForm] | Sửa `scm-issue` |

- Ngưỡng lệch: dùng `BusinessRules:Prep:KitchenReceiveTolerancePercent` sẵn có (2). Nhóm báo lệch: `BusinessRules:Issue:KitchenDiffAlertGroups` (OPS-WH, OPS-SCM-HEAD).
- Không thêm cột lưu cách xử lý: ghi bằng bút toán điều chỉnh / AuditChange tham chiếu `MaterialIssueLine` (ReferenceType / ReferenceId / Reason sẵn có) – làn B chọn, nêu 3 phương án.

### 2.3 Thông báo dùng chung
`Model/Helper/ConstantHelper.Xnk.cs` (`ConstantHelper` và `Message` đã đổi thành `partial`). Làn cần thông báo riêng → **tạo tệp `ConstantHelper.Xnk<A|B|C|D>.cs`** của làn mình (partial `Message`), không sửa `ConstantHelper.cs` / `ConstantHelper.Xnk.cs`.

## 3. FE
- `modules/kho-kitchen-diff.js` (bản rỗng, **làn B**): `APP.khoKitchenDiff(host, { day, shift, reload })`; đã nạp trong `delicare-shell.component.ts` trước `kho-work.js`.
- `kho-work.js` (**làn A**) `drawOut` đã có điểm gắn `<div id="kwKdiff">` + gọi `APP.khoKitchenDiff` – **làn A giữ điểm gắn này** khi viết lại tab Xuất cho bếp.
- `core/*.js`, `app.css`, shell: chỉ phiên điều phối. Làn cần CSS → dùng lớp có sẵn, hoặc ghi yêu cầu chéo kèm đoạn CSS đề xuất.

## 4. Luật làn
- Worktree `D:\Duan\Delicare\wt-xnk-<a|b|c|d>`, nhánh `feat/XNK-1<a|b|c|d>` từ commit XNK-1.0. Mỗi mục ≥ 1 commit "XNK-1.x: …" + `Co-Authored-By`.
- Chỉ sửa tệp thuộc làn (bảng ROADMAP + §2, §3). Tệp mới của làn đặt tên có nghĩa, không đụng tệp làn khác.
- Ghi tiến độ vào **`docs/claude/xnk-1/lane-<a|b|c|d>.md`** trong worktree của làn (kế hoạch, đã làm, test, "Quyết định tự chọn" 3 phương án, "Yêu cầu chéo", "Chưa làm / còn rủi ro"). Phiên điều phối chép vào PROGRESS chính khi gộp. Không sửa PROGRESS / ROADMAP / DECISIONS ở thư mục chính.
- Test: chỉ chạy test của làn (`dotnet test --filter`); test dùng DB trong bộ nhớ nên chạy song song được. Bộ đầy đủ, full-flow, ng build đầy đủ: chỉ phiên điều phối. Cần chạy API thử trên DB dev: cổng A 5131 · B 5132 · C 5133 · D 5134, dữ liệu thử tiền tố XA / XB / XC / XD, không xóa dữ liệu làn khác.
- Luật cứng: không thêm bảng / cột (ngoài 2 cột trên); không push / gộp main; không in / commit khóa; DB dev duy nhất; test tồn, giá vốn, quyền đỏ không được ẩn / bỏ.
