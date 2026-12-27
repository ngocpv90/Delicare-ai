# PROGRESS_DLM – nhật ký phiên 2 (DLM, D-230 phần A, r, x)

- **Điểm tách:** `ad955d2a` (feat/KHT, đã có NLC-3). Nhánh `feat/DLM`, worktree `D:\Duan\Delicare\wt-dlm`. Không sửa `wt-kht`.
- **DB thử riêng:** `AppDelicare_DLM` (chép COPY_ONLY từ DB dev), API thử cổng 5145, bản gốc trước khi sửa cổng 5146. Không đụng DB và cổng của phiên 1.
- **Công tắc:** `BusinessRules:DishPortion:Enabled`, mặc định `false`.

## Trạng thái

| Mục | Trạng thái |
|---|---|
| DLM-0 → DLM-7 | Xong trên nhánh `feat/DLM`. Chưa gộp, chưa push, chưa triển khai, chưa chạy migration trên DB dev chung |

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
5. **Giao diện biết công tắc bằng cách nào.** (A) ghi cứng trong tệp cấu hình giao diện: dễ lệch máy chủ. (B) hỏi máy chủ một lần mỗi phiên (`Recipe/GetPortionConfig`). (C) đoán theo dữ liệu trả về: không chắc. → **Chọn B.**
6. **Bản nháp bỏ dở.** (A) để đó như cũ; (B) thêm nút Bỏ bản nháp, xóa mềm, chỉ khi món còn công thức đang áp dụng; (C) tự xóa sau vài ngày: mất việc của bếp. → **Chọn B.**
7. **Phân biệt hao hụt và nở trong một ô tính.** (A) dùng số % âm: % âm nhập sai trước đây bị bỏ qua, nay thành nở. (B) mã riêng dành cho tỷ lệ nở. (C) thêm tham số ở mọi hàm: sửa rộng. → **Chọn B** (test cũ `WasteRulesTests` phát hiện ra lỗi của A).
8. **Tốc độ.** (A) giữ, chấp nhận +5,5 % ở nhu cầu mua; (B) ngày không có yêu cầu riêng và không có món ăn hơn một phần / suất thì không đọc bảng đơn vị; (C) nhớ đệm toàn hệ thống: dễ trả số cũ. → **Chọn B.**
9. **`full-flow.http` gửi định lượng khi tạo món,** nên bị chặn khi bật công tắc. (A) nới chặn cho món mới: trái D-230 (g). (B) bỏ trường đó khỏi kịch bản, tắt hay bật đều chạy. (C) hai kịch bản riêng: tốn công giữ. → **Chọn B.**
10. **Chữ "100 suất" còn lại.** Giữ ở tên cột Excel "Lượng tinh / 100 suất" (đổi tên là hỏng tệp đang dùng) và định mức bao bì (không phải định lượng món).
11. **Hai lỗi cũ ở trang chi tiết món** (`detail-page.js` báo lỗi JS khi rời trang lúc đang tải; nút lọc tab Lịch sử chữ chìm vào nền, tràn 14 px ở 390). Sửa ba dòng, vì AC 10 đòi màn này sạch.

## DLM-3 – Bảng Giữ / Đổi / Thêm của tab Công thức (lập trước khi sửa)

Tắt công tắc: tab giữ nguyên như cũ, không đổi dòng nào. Bảng dưới là khi bật.

| Việc đang có trên tab | Khi bật | Ghi chú |
|---|---|---|
| Xem nguyên liệu, hao hụt, đơn giá, thành tiền của bản đang áp dụng | **Đổi** | Hiện thẳng, không phải mở dòng phiên bản; mọi số theo 1 suất thay cho 100 suất |
| Sửa lượng tinh, hao hụt nấu của bản nháp | **Đổi** | Sửa thẳng trên bản đang áp dụng, lưu thì hệ thống tự lập bản mới |
| Hao hụt sơ chế (chỉ xem) | **Đổi** | Sửa được; nguyên liệu dạng sơ chế hoặc có số cân thật thì vẫn chỉ xem |
| Thêm nguyên liệu, tạo nguyên liệu mới | **Giữ** | Nhập luôn lượng chín 1 suất khi thêm |
| Bỏ nguyên liệu | **Giữ** | |
| Nguyên liệu thay thế và phần trăm dùng tối đa | **Giữ** | |
| Lưu nháp, Gửi duyệt, Áp dụng ngay (chọn ngày, lý do, cảnh báo phiếu mua, cảnh báo định lượng khác thường) | **Giữ** | Chọn ngày ngay trên thanh lưu; hộp áp dụng cũ dùng lại nguyên vẹn |
| Duyệt cấp 1, Duyệt & áp dụng, Từ chối | **Giữ** | Đưa lên đầu tab, cạnh tình trạng |
| Hậu kiểm: Đồng ý, Hoàn tác | **Giữ** | Đưa lên đầu tab |
| So sánh với bản đang áp dụng (mới, bỏ, đổi) | **Giữ** | Luôn có ở bảng chính: số cũ gạch cạnh số mới, dòng mới, dòng đã bỏ |
| Danh sách phiên bản, mở tất cả, thu gọn, chép thành bản mới, "+ Phiên bản mới" | **Giữ** | Chuyển vào mục "Lịch sử công thức" gập ở cuối tab |
| Mở từ "Sửa công thức" của tab Tên lệch: đặt con trỏ ở nguyên liệu chính | **Giữ** | |
| Ô định lượng 1 suất với nút trừ, cộng | **Thêm** | Bước 10 g; món theo cái bước 1 |
| Tỷ lệ nở của đồ khô | **Thêm** | Chọn "lần nở" thay cho "% hao hụt" |
| Nguyên liệu sống cần, chi phí 1 suất, FC suất của ngày có món | **Thêm** | Số cũ gạch cạnh số mới, tính ngay khi gõ |
| Báo rõ khi món đang có bản nháp hoặc bản chờ duyệt | **Thêm** | Tab mở đúng bản đó |
| Bỏ bản nháp | **Thêm** | Trước đây phải để đó |

## Kết quả nghiệm thu (27/12/2026, DB thử riêng `AppDelicare_DLM`)

| AC | Kết quả | Bằng chứng |
|---|---|---|
| 1 – 7 | Đạt | `tools/dlm/kiem-ac.mjs` 40/40 trên SQL Server bằng tài khoản bếp, bếp trưởng, COO, Kinh doanh, Tổng giám đốc, kho, quản trị; `DishPortionDlmTests`, `MealSpecialRequestDlmTests` (có chặn Excel, chi phí tăng đúng khách) |
| 8 | Đạt | `so-sanh.mjs`, 14 ngày 10 – 23/12/2026, bản gốc so bản mới tắt công tắc: 285 lượt gọi, 48.582 số, khác 0 |
| 9 | Đạt | Bật so bản gốc: nhu cầu mua 1.444 → 1.447 ms (+0,2 %), kế hoạch nấu 119 → 117 ms; tuần có yêu cầu riêng khoảng +1 % (2 lần đo, 25 lượt mỗi lần). Yêu cầu riêng đọc một lần cho cả ngày, không theo điểm giao |
| 10 | Đạt, trừ 2 test đỏ có sẵn | `dotnet test`: 1.636 đạt, 2 đỏ, 7 bỏ qua. full-flow bật 260/260, tắt 260/260. `ng build` xanh. `responsive-audit` 16 lượt, 0 lỗi. `net-audit` 0 lỗi. 320, 1024, 1920 không tràn ngang. Ảnh: `docs/frontend-handoff/assets/dinh-luong-mon/thuc-te/` |
| 11 | Đạt | `git diff --stat ad955d2a` không có tệp nào ở cột Phiên 1 |

**Hai test đỏ có sẵn ở điểm tách** (không do DLM, tệp của phiên 1 / chỉ số DB): `NlcOptionsTests.Copy_after_kitchen_off_10_days_takes_each_weekday_from_the_latest_week_with_numbers`, `Menu4SqlServerTests.Document_lists_filter_by_ingredient_on_sql_server`.

## GAP (PROPOSED – BA/PO CONFIRM)
1. **Khối lượng mỗi cái theo từng nguyên liệu:** chỉ khai được theo đơn vị (bảng Quy đổi đơn vị), nên "1 quả" trứng và "1 quả" chanh cùng một số gam. Muốn riêng từng nguyên liệu phải thêm cột.
2. **Món theo cái, khách xin số cái khác:** phiếu chia ghi đúng số cái, còn ô "đã chia" ở tab Cần chia vẫn đếm phần món theo đơn.
3. **Khoảng 50 – 200 %** so với định lượng đang dùng là mức em tạm đặt, đổi được ở cấu hình.
4. **Món chưa khai định lượng** thì Kinh doanh chưa gửi được yêu cầu gam cho món đó. Hiện chưa món thật nào được khai.

## Chưa làm / còn rủi ro
- **Bếp chưa xác nhận** tệp Excel. Chưa nên bật công tắc trước khi bếp trả lời: 21 món nghi đang ghi cân sống, gạo và đồ khô chưa có tỷ lệ nở.
- Màn gửi và màn duyệt yêu cầu riêng, thông báo, đổi menu: việc của YCD, xem `BAN_GIAO_DLM.md`.
- Khi **tắt** công tắc, tab Công thức cũ thêm nguyên liệu gửi lượng 0 nên bị máy chủ từ chối. Lỗi có từ trước, giữ nguyên theo yêu cầu "tắt là y như cũ".
- `PackingOrder/GetBoard` chậm thêm khoảng 15 ms khi bật (48 → 63 ms) vì có phiếu chia.
- Chưa kiểm trên SQL Server 2022 bằng Docker (bắt buộc trước khi gộp `main`).
- Các tệp `docs/api-tests/be2.*.http`, `pilot-flow.http` còn gửi định lượng khi tạo món: chạy với công tắc bật sẽ bị chặn ở bước đó.

## Gộp vào `main` (2026-12-27)
- Gộp `main` (3ee03ab1) vào `feat/DLM` trước, không xung đột. `ProductionRules.MaterialsManyAsync` (PERF-WASTE-1) giữ đủ `CookPercent` và `StandardQuantity` của DLM.
- Kiểm bản ghép trên DB thử riêng: `dotnet test` còn 2 test đỏ có sẵn (`NlcOptionsTests.Copy_after_kitchen_off_10_days…` sửa ở NLC-5, chưa có trong lần gộp này; `Menu4SqlServerTests.Document_lists_filter_by_ingredient…`); full-flow bật 260/260 (18/08/2027), tắt 260/260 (01/09/2027); `ng build` đạt.
- Đi kèm theo điểm tách: KHT-FIX-1, NLC-0 → NLC-3. NLC-4 → NLC-6 vẫn ở `feat/KHT`.
- **Chưa kiểm trên SQL Server 2022 thật** (máy không có Docker). Migration `20261227_01_dish_portion_size.sql` chưa chạy trên DB dev chung.
