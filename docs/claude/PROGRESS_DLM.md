# PROGRESS_DLM – nhật ký phiên 2 (DLM, D-230 phần A, r, x)

- **Điểm tách:** `ad955d2a` (feat/KHT, đã có NLC-3). Nhánh `feat/DLM`, worktree `D:\Duan\Delicare\wt-dlm`. Không sửa `wt-kht`.
- **DB thử riêng:** `AppDelicare_DLM` (chép COPY_ONLY từ DB dev), API thử cổng 5145, bản gốc trước khi sửa cổng 5146. Không đụng DB và cổng của phiên 1.
- **Công tắc:** `BusinessRules:DishPortionEnabled`, mặc định `false`.

## Trạng thái

| Mục | Trạng thái |
|---|---|
| DLM-0 | Xong phần rà, Excel; test tách số suất / số gam viết cùng DLM-2, DLM-5 |

## DLM-0 – Rà và bằng chứng (27/12/2026)

**Tệp cho bếp:** `docs/dlm/DLM0_BEP_XAC_NHAN_DINH_LUONG.xlsx` (tạo bằng `dotnet run tools/dlm/xuat-dinh-luong.cs -- <DB> <tệp>`, chỉ SELECT). Số đọc từ DB dev:
- 111 món đang bán có công thức đang dùng (579 món thật đang hoạt động; **464 món chưa có công thức đang dùng**, liệt kê ở tab 3).
- **Cả 111 món chưa khai định lượng 1 suất** (`Dish.StandardServingSize` trống), nên chưa có gì để so với tổng nguyên liệu.
- 21 món nghi ghi cân sống: thịt, cá để hao hụt nấu 0 % trong khi món khác khai 20 – 40 %; đồ khô chưa có tỷ lệ nở (Gạo Nhật 160 g / suất).
- 24 món theo cái. Phần còn lại có hao hụt nấu, nhiều khả năng đã ghi cân chín.
- Dữ liệu dev có món gắn sai nguyên liệu (VD "Gà chiên mắm tỏi" dùng cá rô). Không sửa; bếp xem luôn trong tệp.

**Nơi đọc, ghi số liệu định lượng** (đường dẫn trong `AppDelicare.Services/Implement`):

| Dữ liệu | Ghi | Đọc |
|---|---|---|
| `RecipeLine.Quantity` (cho `Recipe.StandardOutputQty` suất) | `RecipeLineService`, `RecipeService.CreateVersion`, `PackagingNormService`, `MasterDataImportService`, `MasterImport/MasterImportWriters.Linked` | `RecipeService.CalculateCostAsync` (giá thành chuẩn), `MaterialRequirementService.ComputeAsync` (mua), `ProductionRules.MaterialsAsync` (mẻ), `ReservationRules.OrderNeedsAsync` (giữ chỗ, phiếu xuất ca, chênh lệch tiêu hao), `Approval/*`, `MyTaskService`, `KnowledgeExportService`, `MasterImportChecker.Compare` |
| Ảnh chụp `Recipe.SnapshotJson` | `RecipeService.LockCoreAsync` | `ProductionRules.SelectRecipeAsync`, `MaterialRequirementService` |
| Ảnh chụp `ProductionOrder.RecipeSnapshotJson` | phát hành (`ProductionPlanService`, `.Supplement`), lệnh giả tính thiếu (`.Days`) | mẻ, giữ chỗ, xuất kho, chênh lệch: **đóng băng khi phát hành** |
| `Dish.StandardServingSize` | `DishService` (form), `MasterDataImportService`, `MasterImportWriters.Linked` | form Món ăn, chi tiết món, cột "Trọng lượng thành phẩm" khi xuất thực đơn (`MenuService`, phiên 1) |
| Hao hụt (`WastePercent`, `ExpectedWasteRate`) | như dòng công thức | một chỗ tính `WasteRules` / `PrepDemandRules.Need` |
| `RecipeLine.YieldPercent` | chỉ được chép khi tạo bản mới | **không nơi nào dùng khi tính**; DB dev 0 / 1.246 dòng có số → dùng làm tỷ lệ nở |

**Nơi dùng `LinePortions` (số suất – cấm nhân hệ số):** `DishDemandsFullAsync` (kế hoạch nấu, đóng gói, giao, giá vốn, bảng tuần), `SplitByShiftAsync` (chia ca), `MaterialRequirementService.ComputeAsync` (mua).

## Quyết định tự chọn

1. **Cách đưa gam vào nguyên liệu.** (A) nhân hệ số vào số suất: gọn nhưng 200 suất thành 233, trái D-230 (r). (B) tính riêng lượng nguyên liệu tăng cho phần suất có yêu cầu, số suất không đổi. (C) tách món thành món phụ 350 g: phải thêm món, lệch thực đơn. → **Chọn B.**
2. **Lưu định lượng theo bản công thức.** (A) giữ dòng công thức cũ, nhân hệ số lúc đọc: mọi nơi đọc phải sửa, dễ sót. (B) khi bếp đổi định lượng, máy chủ tính lại dòng công thức của bản nháp rồi lưu; nơi đọc giữ nguyên nên màn, giá thành, mua, nấu tự ra cùng số. → **Chọn B.**
3. **Tỷ lệ nở.** (A) cột mới: trái D-230 (y). (B) `RecipeLine.YieldPercent` sẵn có, 230 = nở 2,3 lần, chỉ nhận từ trên 100 đến 500. (C) ghi trong ghi chú: không tính được. → **Chọn B.**
4. **Phát hành rồi mới duyệt yêu cầu.** (A) vẫn duyệt, bếp nấu thiếu; (B) chặn duyệt và nói rõ ngày đó đã phát hành kế hoạch nấu; (C) tự sửa lệnh nấu: trái "đã phát hành không đổi". → **Chọn B.**
