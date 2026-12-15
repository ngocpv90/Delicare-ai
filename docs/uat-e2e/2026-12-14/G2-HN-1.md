# G2-HN-1 – Mua hàng mở chậm (UAT-FULL-2 G7: scm-purchase 3,6 – 4,2 s)

- Ngày: 14/12/2026, DB dev, API 5136 (nhánh `feat/G2-HN-1-mua-hang-cham`), FE 4211, vai `uat.ops-scm`.
- Cách đo: gọi `PurchasePlan/GetWeekPlan` 4 lần (1 lạnh + 3 nóng); tách log EF Core theo CorrelationId để đếm câu SQL và thời gian từng nhóm (script tạm `hn1-time.mjs`, `hn1-log.mjs`).

## Nguyên nhân (đo trước khi sửa)

| Nhóm | Số lần / 1 lần gọi | Thời gian | Nguồn |
|---|---:|---:|---|
| `Menu` (thực đơn chung) + `MenuLine DISTINCT MenuId` | 275 + 266 | ~320 ms | `HorizonDemandAsync` tra thực đơn cho **từng dòng dự báo** (`MenuAssignmentService.ResolveAsync`) – kết quả chỉ phụ thuộc buổi + ngày (D-90) |
| `GoodsReceipt ⋈ GoodsReceiptLine` | 146 | ~150 ms | `ComputeAsync` gọi `PurchasingRules.ReceiptTotalsAsync` **từng PO × từng ngày** |
| `Ingredient` RAW có mã sơ chế | 9 | ~550 ms | `InventoryLotRules.IntakeIngredientIdsAsync` – câu lồng `IN (OPENJSON danh sách dài)` ~60 ms / lần |
| `AuditChange` ForecastAdjust | 7 | ~560 ms | `ForecastAdjust.LoadAsync` đọc mỗi ngày, dữ liệu theo tuần (`EntityName` là `nvarchar(max)` → không đánh index được) |
| **Tổng** | **966 câu** | **~2,1 s SQL**, 2,5 – 2,7 s / lần gọi | |

## Đã sửa (kết quả không đổi)

1. Thực đơn chung tra **1 lần / buổi / ngày** trong `HorizonDemandAsync`.
2. `PurchasingRules.ReceiptTotalsAsync(db, IReadOnlyCollection<Guid>)` – 1 truy vấn cho mọi PO của lượt tính; `ComputeAsync` dùng bản gộp.
3. `IntakeIngredientIdsAsync`: 2 truy vấn đơn giản trên danh mục nguyên liệu + lọc trong bộ nhớ.
4. `ForecastAdjust.LoadAsync` đọc **1 lần / tuần** trong một lượt tính nhiều ngày.

## Sau khi sửa

| | Trước | Sau |
|---|---:|---:|
| Câu SQL / lần gọi `GetWeekPlan` | 966 | 339 |
| Thời gian SQL | ~2.070 ms | ~800 ms |
| `GetWeekPlan` (nóng) | 2,5 – 2,7 s | 1,4 s |
| Mở màn Mua hàng (`scm-purchase`, như dán URL, 3 lần) | 3,6 – 4,2 s (UAT-FULL-2) | 2,4 – 2,5 s (img/091) |
| Kích thước phản hồi | 136.355 byte | 136.355 byte (giống hệt) |

## Kiểm tra

- Test mới `Purchasing/G2Hn1BatchTotalsTests` (bản gộp số đã nhận = gọi từng PO; danh sách "Đang nhập – sơ chế" đúng như câu cũ) – đạt.
- `dotnet test`: 1.093 đạt ở lượt 4 luồng; 77 hết thời gian chờ HttpClient + 41 test SQL Server bị bỏ qua (LocalDB quá tải) → chạy lại riêng 98/98 và 41/41 đạt.
- full-flow 2028-07-12: 250/250.
- `responsive-audit` `scm-purchase` × ops-scm: 16 lượt, 0 lỗi (`G2-HN-1/RESP-scm-purchase-ops-scm.md`).

## Còn lại

- 3 lần quét `AuditChange` (ForecastAdjust × 2 tuần, PurchasePlanSplit) ~80 ms / lần: bảng 175 nghìn dòng, `EntityName` / `Action` là `nvarchar(max)` → muốn index phải đổi kiểu cột (cấm tự làm) – ghi cùng GAP-COL-1 (cấu hình đang lưu ở AuditChange).
- `PurchaseOrderLine` đọc lại mỗi ngày (9 × ~20 ms) – chưa gộp (ít lợi).
