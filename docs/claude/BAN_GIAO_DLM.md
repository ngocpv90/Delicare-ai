DLM XONG – mã commit: 9d47a861 (nhánh `feat/DLM`, tách từ `ad955d2a` của `feat/KHT`)

# Bàn giao DLM cho phiên làm YCD (D-230)

Mọi phần dưới đây chỉ chạy khi `BusinessRules:DishPortion:Enabled = true`. Mặc định `true` từ D-231; khi tắt để quay lui: API trả "chưa bật", số mua, giá thành, kế hoạch nấu, đóng gói như trước.

## 1. Gộp nhánh
1. Gộp `feat/DLM` vào `feat/KHT` (một chiều). `git diff --stat ad955d2a` của nhánh này không có tệp nào ở cột "Phiên 1".
2. Chạy migration `DB/migrations/20261227_01_dish_portion_size.sql` (đã chạy hai lần, quay lui, chạy lại trên DB thử riêng; **chưa chạy trên DB dev chung**). Quay lui: `DB/scripts/DLM1_portion_size_rollback.sql`, tự dừng nếu còn dữ liệu.
3. Tệp dùng chung đã thêm dòng: `ConstantHelper`, `BusinessRulesOptions`, `appsettings.json`, `CodeRules`, `net.css` (khối cuối tệp), `scripts.merged`, `*.Generated.cs`, `Seeds.cs` của CodeGen, `CONFIG_KEYS.md`, `BUSINESS_RULES.md` mục 19, `BUSINESS_FLOW_MAP.md` bước 3.1 và 5.4, `ROADMAP.md` mục DLM.
4. `ProductionRules.ApplyMenuChanges` và phần NLC-3 giữ nguyên. Định lượng riêng tính **sau** khi đã đổi món.

## 2. Dữ liệu mới (đúng một cột, một bảng – D-230 y)
- `Recipe.PortionSize`: thành phẩm đã nấu chín của 1 suất; gam, món theo cái thì số cái. Trống = món chưa khai.
- `MealSpecialRequest`: một dòng = một điểm giao × ngày × bữa × món (đổi định lượng) hoặc một điểm giao × ngày × bữa (đổi menu). Các dòng gửi cùng lúc chung `SubmissionId`.
- Tỷ lệ nở dùng cột có sẵn `RecipeLine.YieldPercent` (230 = nở 2,3 lần).

## 3. API yêu cầu riêng (`api/MealSpecialRequest`, ghi bằng JSON)

| API | Quyền | Vào | Ra |
|---|---|---|---|
| GET `GetList` | Xem `crm-order-week`, `week-plan` hoặc `week-plan-l2` | `WeekStart`, `CustomerId`, `Status` | Thẻ gộp khách × tuần × tình trạng: hạn, số suất, chi phí thêm, FC trước / sau, số tuần xin liên tiếp, ngày đã có phiếu mua |
| POST `Preview` | Xem `crm-order-week` | như `Submit` | Thẻ tính thử, không ghi |
| POST `Submit` | Sửa `crm-order-week` | `customerId`, `requestType` = `PORTION` / `MENU`, `reason`, `listItem[]` {`deliveryLocationId`, `mealDate`, `mealType`, `dishId`, `requestedSize`, `portions`, `targetMenuId`, `targetOptionNo`} | `submissionId`, số dòng, `listSkipped` |
| POST `Withdraw` | Sửa `crm-order-week` | `listId` hoặc `submissionId` | số dòng, `listSkipped` |
| POST `Decide` | Duyệt `week-plan-l2` (Tổng giám đốc) | `listId` hoặc `submissionId`, `approve`, `note` (bắt buộc khi không duyệt) | như trên |
| POST `Undo` | Duyệt `week-plan-l2` | `listId` hoặc `submissionId` | về Chờ duyệt |

- `portions` trống = toàn bộ suất của điểm giao trong bữa.
- Tình trạng: `PENDING` Chờ duyệt · `APPROVED` Đã duyệt · `REJECTED` Không duyệt · `EXPIRED` Hết hạn · `WITHDRAWN` Đã bỏ · `SUPERSEDED` đã thay bằng yêu cầu mới. Hai loại cuối không có trong `GetList` nếu không hỏi đích danh.
- Sửa yêu cầu = gọi `Submit` lại; máy chủ tự thay dòng đang chờ cùng điểm × ngày × bữa × món.
- Hết hạn 20:00 hôm trước: tác vụ nền `MealSpecialRequestHost` quét 5 phút một lần; `Decide` cũng tự kiểm hạn nên không phụ thuộc tác vụ nền.
- Không khóa gì trên đơn và không đổi số suất.

## 4. Việc của phiên YCD
1. **Đổi menu:** viết `MealMenuChangeExecutorService : IMealMenuChangeExecutor` (`ValidateAsync`, `ApplyAsync`, `RevertAsync`; chạy trong giao dịch đang mở, trả câu lỗi hoặc null). Tên lớp kết thúc bằng `Service` thì Autofac tự đăng ký. Chưa có lớp này, máy chủ từ chối yêu cầu loại `MENU`.
2. **Màn gửi yêu cầu** ở Đăng ký suất tuần và **màn duyệt** của Tổng giám đốc: gọi các API trên. Xem trước bằng `Preview`.
3. **Màn Phê duyệt và Việc của tôi:** nối vào `ApprovalRequestService`, `MyTaskService`. DLM không sửa hai tệp này.
4. **Thông báo:** `Submit`, `Decide`, `ExpireAsync` chưa gửi thông báo. `ExpireAsync` trả đúng các dòng vừa hết hạn để báo người gửi; gọi thông báo trong `MealSpecialRequestHost`.
5. **Xuất thực đơn, đơn tuần:** cột "Trọng lượng thành phẩm" trong `MenuService` đang đọc `Dish.StandardServingSize`. DLM giữ cột này đúng theo bản công thức đang áp dụng (cập nhật khi áp dụng và mỗi ngày một lần), nên không phải sửa. Muốn đúng theo từng ngày thì gọi `DishPortionRules.SizesAsync(db, dishIds, ngày)`.

## 5. Hàm dùng lại (không chép lại công thức)
- `Recipe/PreviewPortion`, `Recipe/GetPortion`: nguyên liệu, chi phí, FC của một món ở số gam bất kỳ.
- `IRecipeService.PortionCostsAsync(dishId, ngày, các cỡ)`: chi phí 1 suất theo từng cỡ.
- `SpecialPortions.LoadAsync(...)`: phần định lượng riêng đã duyệt của một ngày, đọc một lần cho mọi điểm giao.
- Giao diện: `APP.portionCfg()` trả lời công tắc đang bật hay tắt.

## 6. Kiểm lại sau khi gộp
- `tools/dlm/so-sanh.mjs`: so từng số giữa hai máy chủ (bản cũ, bản mới tắt công tắc), kèm đo thời gian.
- `tools/dlm/kiem-ac.mjs`, `ui-mon.mjs`, `ui-luong.mjs`: cần dữ liệu `tools/dlm/seed-demo-dlm.sql` (chỉ chạy được trên DB có tên chứa `_DLM`).
