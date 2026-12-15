# SX-1 – Sản xuất "luôn ra lệnh" (D-191, D-194 gói 2) – màn hình ↔ API

Mockup: `assets/san-xuat/index.html`. Menu Sản xuất: **Bếp hôm nay** · **Kế hoạch sản xuất** · **Sổ sản xuất** (`prod-batch`, `prod-waste` ẩn, giữ mã quyền).

| Màn (screen-id) | Chức năng | API (khung cũ) | Quyền |
|---|---|---|---|
| Bếp hôm nay `prod-kitchen-today` | Tab Theo giờ / Nhận hàng cho mẻ / Nấu / Giao dư / Đã xong; lọc ngày · ca · dây chuyền | `GET ProductionBatch/GetKitchenToday?ProductionDate=&ShiftId=` (mới: `listWaitRecipe` – `{dishId, dishName, shiftId, meals}` món trong kế hoạch ngày chưa có lệnh vì chưa có công thức khóa) | Xem `prod-kitchen-today` |
| | Bắt đầu cả n mẻ | `POST ProductionBatch/StartMany` (có sẵn) | Sửa `prod-batch` |
| | Xong mẻ / Giao dư | `ProductionBatch/Complete`, `RecordYield`, `DeclareLeftover` (có sẵn) | Sửa `prod-batch` |
| Kế hoạch sản xuất `prod-plan` | Cần xử lý · 7 ngày tới · Danh sách · Nhật ký | `GET ProductionPlan/GetDays` (`listTodo`), `POST ProductionPlan/Publish`, `Recalculate`, `GET GetShortage` | Xem / Sửa `prod-plan` |
| Bảng sản xuất ngày `prod-plan-detail` | Đầu trang suất ăn + phần món | `GET ProductionPlan/GetOverview` (mới: `mealCount` = suất ăn đơn đã chốt của ngày ăn) | Xem `prod-plan` |
| Sổ sản xuất `prod-book` | 4 tab Mẻ · Sản lượng · Hao hụt suất · Lệnh SX theo kỳ (≤ 62 ngày) + ca | `GET ProductionBatch/GetBook?From=&To=&ShiftId=` → `{from, to, listShift, listBatch, listOutput, listWaste, listOrder}` | Xem `prod-book` |
| | Xuất Excel | `GET ProductionBatch/ExportBook?From=&To=&ShiftId=` → `So_san_xuat_yyyyMMdd.xlsx` (4 sheet) | Xuất `prod-book` |
| | + Ghi hao hụt | `POST ProductionBatch/RecordWaste` (có sẵn) | Sửa `prod-batch` |

**Link cũ:** `#/prod-batch` → `prod-kitchen-today?tab=time` (`?date=` giữ ngày, `?id=` → `prod-batch-detail`); `#/prod-waste` → `prod-book?tab=waste` (`core/app.js` `KHO_OLD`).

**Quyền mục ẩn:** máy chủ vẫn tính quyền `#/prod-batch`, `#/prod-waste` dù `IsActive = 0` (`IPermissionService.HiddenKeepRights`); giao diện (listMenu không có 2 mục này) gộp: Xem = Xem `prod-book` hoặc `prod-kitchen-today`, Thêm / Sửa = Bếp hôm nay (`core/store.js` `perm`).

**Hiển thị số:** lượng nguyên liệu dùng `U.qty` (≥ 1 → tối đa 2 số lẻ, < 1 → 3 số lẻ); cảnh báo giữ chỗ từ máy chủ đã định dạng kiểu Việt.
