# NLC – Bảng đối chiếu số lựa chọn (D-229, NLC-0, 27/12/2026)

Rà mọi chỗ đọc / ghi `MenuLine.SequenceNo` (số lựa chọn), `OrderLine.MenuOptionNo`, `MenuLine.SourceMenuId` trên `feat/KHT` (`wt-kht`).
Bỏ qua `SequenceNo` của bảng khác (DeliveryStop, DeliveryPlanStop, RecipeLine, PackagingNorm).

**Giữ** = đã đúng cho nhiều lựa chọn · **Sửa** = giả định một lựa chọn / xóa, đánh số lẫn lựa chọn tuần với menu riêng · **Kiểm** = tính số mua / nấu / giao / đối soát theo lựa chọn – chỉ kiểm bằng số tính tay.
Cột "NLC" = việc làm ở mục nào. Tuần cũ (không dấu `[Kiểu lập] LC`) giữ nguyên hành vi (D-229 o).

## Quy ước lưu (không thêm bảng / cột)

| Dữ liệu | Lưu ở | Ghi chú |
|---|---|---|
| Kiểu lập nhiều lựa chọn | `Menu.Note` dòng `[Kiểu lập] LC` | cùng cơ chế `[Kiểu lập] MON` |
| Lựa chọn đang có của từng bữa | `Menu.Note` dòng `[Lựa chọn] SANG:1,2,3 TRUA:1,2 …` | lựa chọn 0 món vẫn còn (D-229 f) |
| Số lựa chọn | `MenuLine.SequenceNo` 1–5 = của tuần; 6–9 = menu riêng của khách | `OrderLine.MenuOptionNo` cùng số |
| Dòng món (vị trí) | `MenuLine.SortOrder` = hạng bữa × 100 + số dòng | Sáng/Đêm: 1 món chính, 2 món kèm, 9 đồ uống; Trưa/Tối: 1 chính 1, 2 chính 2, 3 phụ, 4 rau, 5 canh, 6 cơm, 7 tráng miệng |
| Món menu phụ lấy theo menu chính | dòng chép, `MenuLine.Note = [Theo menu chính]` | sửa menu chính → đổi theo; dòng tự khai không đổi (D-229 c) |
| Đồ uống cả ngày | dòng chép ở mọi lựa chọn, `MenuLine.Note = [Đồ uống cả ngày]` | mua đồ uống = tổng suất bữa |

## Bảng theo tệp

### MenuService.CustomerSet.cs
| Dòng | Hàm | Đ/G | Hiện trạng | Loại | NLC |
|---|---|---|---|---|---|
| 89–103 | EnsureSetOptionAsync | Đ | mặc định = lựa chọn nhỏ nhất; dùng lại lựa chọn ≠ mặc định cùng SourceMenuId → có thể lấy nhầm lựa chọn tuần | Sửa | 1 |
| 105–117 | EnsureSetOptionAsync | G | số mới = lớn nhất + 1 (≤ 9) → lẫn 2–5 | Sửa | 1 |
| 129–150 | CleanupSetOptionsAsync | Đ/G | xóa mọi lựa chọn ≥ 2 có SourceMenuId về 0 suất → **mất lựa chọn tuần** | Sửa | 1 |
| 174–189 | GetWeekMargin | Đ | lựa chọn của dòng đơn, không có → nhỏ nhất | Giữ | – |

### MenuService.WeekSet.cs
| Dòng | Hàm | Đ/G | Hiện trạng | Loại | NLC |
|---|---|---|---|---|---|
| 165, 167, 236 | BuildSetWeek | Đ | ô chỉ xét LC1; `ExtraCount` đếm mọi lựa chọn ≥ 2 là "menu thêm theo khách" | Sửa | 1 |
| 185, 208 | BuildSetWeek | Đ | yêu cầu đổi món chỉ khớp LC1 | Sửa | 3 |
| 269–271 | RecentSetsAsync | Đ | chống lặp tính cả menu riêng 6–9 | Sửa | 2 |
| 287–300 | WeekExtrasAsync | Đ | tab "Menu thêm theo khách" = dòng đơn lựa chọn ≥ 2 | Sửa | 4 |
| 347–369 | ApplySetCellAsync | G | xóa LC1 **và mọi lựa chọn không có SourceMenuId** → **mất lựa chọn 2–5 tự nhập** | Sửa | 1 |
| 396, 456 | CheckCellSetAsync / GetCellSets | Đ | trùng ngày / đã dùng chỉ xét LC1 | Sửa | 2 |
| 541–551 | ApplySuggestionAsync | Đ/G | "ô trống" = LC1; gọi ApplySetCellAsync | Sửa | 2 |
| 613–616 | ClearWeek | G | ApplySetCellAsync(null) mọi ô | Sửa | 1 |

### MenuService.Week.cs / WeekDish.cs / WeekPlan.cs / WeekPrefetch.cs / cs / Excel.cs
| Dòng | Hàm | Đ/G | Hiện trạng | Loại | NLC |
|---|---|---|---|---|---|
| Week 25–31 | BlankTemplate | Đ | số lựa chọn khung trống (Sáng 3, khác 1) | Kiểm | 1 |
| Week 132, 148–156 | BuildWeekAsync | Đ | kiểu Từng món ép `options = [1]` | Sửa | 1 |
| Week 443 | SaveCell | Đ | kiểu Từng món ép LC1 | Sửa | 1 |
| Week 459, 482 | ApplyCellAsync | Đ/G | chỉ sửa đúng lựa chọn | Giữ | – |
| Week 543–547 | SuggestDish | Đ | "đã dùng trong tuần" tính cả menu riêng | Sửa | 2 |
| Week 687, cs 654–661 | AutoDraft COPY / Clone | G | chép cả menu riêng 6–9 sang tuần mới | Sửa | 1 |
| WeekDish 21, 40–46 | DishRows | Đ | Từng món một lựa chọn | Sửa (kiểu mới) | 1 |
| WeekDish 252–262, 306–311, 385–447 | ChangeWeekMode / SetNoServe / SuggestDishWeek | G | xóa mọi lựa chọn kể cả menu riêng; gợi ý ghi LC1 | Sửa | 1, 2 |
| WeekDish 480, 499 | FillWarningsAsync | Đ | "chưa có món" chỉ LC1 | Sửa | 2 |
| WeekPlan 42–44 | BuildMenuApprovalStateAsync | Đ | băm không có số lựa chọn, có cả menu riêng | Sửa | 6 |
| WeekPrefetch 115–129 | prefetch | Đ | lựa chọn ≥ 2 coi là menu riêng | Sửa | 4 |
| Excel 163 | ImportWeek | G | mọi ô LC1 | Sửa | 3 |
| cs 405–437, 709–751 | lịch / xuất Excel | Đ | theo lựa chọn | Giữ | – |

### MenuOptionRules, MenuLineService, MenuChange*
| Chỗ | Loại | Ghi chú |
|---|---|---|
| MenuOptionRules 18–69 | Giữ | gom theo lựa chọn, giá vốn theo lựa chọn |
| MenuLineService 163, 189, 210 | Giữ | 1..9 |
| MenuChangeScope, MenuChangeRequestService (+Cell, +Order) | Giữ / Kiểm | thẻ `[Bữa X/lựa chọn]`, duyệt thêm món / đổi menu theo lựa chọn |

### OrderService.*
| Chỗ | Loại | NLC | Ghi chú |
|---|---|---|---|
| cs 510–560, 1265–1283 (Create / AddLine / OptionOfLineAsync) | Giữ | – | lựa chọn trống → nhỏ nhất (= 1) |
| Week 132, 202–210 | Giữ | – | D-229 g: lựa chọn khác LC1 chỉ hiện khi điểm đã có suất |
| Week 478–481 (SaveWeek → dọn) | Sửa | 1 | dọn chỉ menu riêng 6–9 ở tuần mới |
| Week 598–642 (CopyPreviousWeek) | Sửa | 5 | chỉ đọc tuần −7 ngày |
| Week 699–729 (phiếu Excel) | Sửa | 4 | "Menu thêm" → tên lựa chọn |
| MenuSet 104–172, 222–257, 345–402 | Sửa | 1, 4, 5 | coi lựa chọn ≥ 2 là menu riêng; `CopyPreviousSets` không được chép lựa chọn 1–5 |
| MenuChange 167–176, 320–331, 411–417, 661–726 | Sửa | 4 | trần 9 / MaxSetsPerMeal; menu riêng tuần trước |
| WeekSend 324–346, MealSplitRules | Giữ | – | D-227 c giữ cho cả lựa chọn tuần (D-229 i) |
| Day, Notice, WeekOverview, WeekMeals, WeekLate | Giữ / Kiểm | – | theo lựa chọn |

### Số mua / nấu / giao / đối soát (chỉ kiểm)
| Chỗ | Loại |
|---|---|
| ProductionRules.LinePortions 53–83, LinesAfterChanges, DishDemandsFullAsync, OptionKey | Kiểm (NLC-6) |
| MaterialRequirementService 507–523 (MRP), Impact 97 | Kiểm |
| OrderReconciliationService 626–632, Board 110–113 | Kiểm |
| DeliveryRules | không đọc lựa chọn – tổng theo đơn / điểm dừng |
| ForecastService.Suggest 177–259 | Sửa (NLC-5): lùi tối đa 4 tuần → hàm chung |
| WeekPlanService 121–126, 196–210 | Sửa (NLC-6): ảnh chụp / so sánh không có lựa chọn |

### JS
| Chỗ | Loại | NLC |
|---|---|---|
| menu-week.js 386–480, 577–656 (`optionNo: 1`, `listOption[0]`) | Sửa | 3 |
| menu-week.js 263, 304, 362 (`extraCount`) | Sửa | 3 |
| orderweek.js 785–1038 (`isDefault` Mặc định / Menu thêm; saveSet) | Sửa | 4 |
| menu.js, menu-set.js, sales.js, detail-sales.js, my-tasks.js, detail360.js | Giữ | – |

## Món kèm bữa sáng trên DB dev (27/12)

Nhóm "Món ăn sáng" (31 món) chứa **cả** món chính (Xôi ruốc, Bánh mì Hữu Nghị, Phở xào thịt) **và** món kèm (Chả mỡ, Giò lụa, Xúc xích); món kèm khác nằm ở "Món phụ" (Chả mỡ rim tiêu, Trứng rán hành…). Đồ uống ở "Đồ uống" (13). → **Không phân biệt được món kèm theo nhóm món.**

| Cách | Ưu | Nhược |
|---|---|---|
| **1. Vị trí dòng (chọn)** – dòng món kèm cho chọn món nhóm Món ăn sáng / Món ăn đêm / Món phụ; gợi ý món kèm lấy từ món đã đứng ở dòng kèm của menu soạn sẵn / tuần trước, không có thì để trống (D-229 a cho phép) | không đổi cấu trúc, không sửa dữ liệu thật; đúng D-229 a | gợi ý món kèm ít lúc đầu |
| 2. Gắn dấu `[Món kèm]` vào `Dish.Note` | gợi ý chính xác | phải sửa danh mục món thật – ngoài giới hạn |
| 3. Đoán theo tên món (trứng, chả, giò…) | không cần dữ liệu | sai nhiều, khó bảo trì |

GAP-NLC-01 PROPOSED: nhóm món "Món kèm sáng" riêng nếu anh muốn gợi ý chính xác.
