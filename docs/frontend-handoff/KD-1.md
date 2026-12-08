# KD-1 – Nguồn việc "Việc của tôi" (D-165)

## KD-1.0 – `MyTask` (màn `hr-my`, quyền Xem "Việc của tôi")

| API | Mô tả |
|---|---|
| `GET api/MyTask/GetMine` | Việc của người đăng nhập. `data`: `now`, `mealDate` (ngày mai), `cutoffAt` (20:00 hôm nay), `listSource` (bộ cung cấp việc theo quyền: `SALES` · `SALES_HEAD` · `PURCHASE` · `WAREHOUSE`), `listTask` (đã xếp: độ gấp → hạn). |
| `GET api/MyTask/GetTeamProgress?mealDate=yyyy-MM-dd` | Tiến độ đội kinh doanh theo NV phụ trách (chỉ người có quyền **Phê duyệt › Đơn hàng**; người khác `responseCode = 400`). `listMember`: `userId`, `fullName`, `customerCount`, `pointCount`, `pointsWithOrder`, `orderCount`, `confirmedCount`, `attentionCount`. |

**Thẻ việc (`listTask[]`):** `kind`, `source`, `sourceName`, `title`, `description`, `urgency` (`HIGH` / `NORMAL` / `LOW`), `dueAt`, `objectType` / `objectId` / `objectNo`, `customerId` / `customerName`, `actionCode` (`INPUT` · `CONFIRM` · `APPROVE` · `SEND` · `OPEN`), `actionLabel`, `actionApi` + `actionParams` (gọi API khung cũ, vd `Order/Confirm` form `Id`, `ApprovalRequest/Decide` form `Id` + `Approve`), `link` (màn nghiệp vụ), `canAct` (false = chỉ xem / chờ người khác – không hiện nút làm).

| `kind` | Bộ | Khi nào |
|---|---|---|
| `ORDER_NO_NUMBER` | SALES | Điểm giao của khách mình chưa có số ngày mai (trước 20:00) – nút Nhập số |
| `ORDER_UNCONFIRMED` | SALES | Đơn ngày mai Nháp / Đã gửi – nút Khách xác nhận (`Order/Confirm`); sau 20:00 `canAct = false` |
| `ORDER_DEVIATION` | SALES | Lệch > ngưỡng so dự báo |
| `CHANGE_PENDING` | SALES | Yêu cầu sửa sau chốt đang chờ duyệt (`canAct = false`) |
| `CHANGE_EXPIRED` | SALES | Yêu cầu sửa sau chốt hết hạn duyệt (nhãn "Hết hạn duyệt") |
| `BOT_REFUSED` | SALES | Khách nhắn bot sau giờ chốt, bot đã từ chối (nhãn "Bot đã từ chối") |
| `BOT_PROPOSAL` | SALES | Khách gửi xác nhận / đổi số qua bot – chờ KD duyệt (`ApprovalRequest/Decide`) |
| `CHANGE_RESULT` | SALES | Kết quả yêu cầu sửa sau chốt mình gửi (hôm nay) |
| `WEEK_NOT_CLOSED` | SALES | Thứ 6: còn khách chưa có số tuần sau |
| `APPROVE_ORDER_CHANGE` | SALES_HEAD | Sửa sau chốt / lệch số chờ mình duyệt |
| `PO_TO_SEND` / `PO_SUPPLIER_CONFIRM` | PURCHASE | Đơn mua đã duyệt chờ gửi / đã gửi sắp tới giờ giao (gọi NCC xác nhận) |
| `STOCK_BELOW_MIN` | WAREHOUSE | Dưới tồn tối thiểu – chỉ xem (`canAct = false`) |
| `WH_<mã hành động>` | WAREHOUSE | Việc Kho hôm nay (KHO-2.2): `WH_RECEIVE`, `WH_PREP_POST`, `WH_SHIFT_POST`, `WH_RETURN_OPEN`, `WH_QUICK_COUNT` – cùng hàm `WarehouseTodayService.GetTasksAsync` |
| `WH_LABEL` | WAREHOUSE | KHO-2.3: "Còn N lô chưa in tem" – link `#/scm-label`, chỉ khi có quyền In ở Chờ in tem |
| `WH_DISPOSE` | WAREHOUSE | KHO-2.4b: "Đã duyệt hủy N mục – xác nhận đã hủy" – ActionCode `DISPOSE_CONFIRM` (mở danh sách Chờ hủy → `StockDisposal/Confirm`), link `#/scm-inv-balance?dispose=1`; chỉ khi có quyền Sửa Kiểm kê / Sổ kho |

**Cột "Cần chú ý" (`Order/GetDay.listAttention`)** thêm 2 mã: `APPROVAL_EXPIRED` ("Hết hạn duyệt") và `BOT_REFUSED` ("Bot đã từ chối", tô đỏ). `listCustomer[].userAssignId` = NV phụ trách. Thẻ việc SALES tính **bằng chính** `GetDay` (lọc khách mình phụ trách).

Giao diện `hr-my` theo mockup làm ở KD-1.5; Kho hôm nay (KHO-2.2) dùng cùng API.
