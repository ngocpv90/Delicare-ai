# KD-1 – Nguồn việc "Việc của tôi" (D-165)

## KD-1.0 – `MyTask` (màn `hr-my`, quyền Xem "Việc của tôi")

| API | Mô tả |
|---|---|
| `GET api/MyTask/GetMine` | Việc của người đăng nhập. `data`: `now`, `mealDate` (ngày mai), `cutoffAt` (20:00 hôm nay), `listSource` (bộ cung cấp việc theo quyền: `SALES` · `SALES_HEAD` · `PURCHASE` · `WAREHOUSE`), `listTask` (đã xếp: độ gấp → hạn), **KD-1.5:** `sales` (`customerCount`, `pointCount`, `pointsWithNumber`, `noticedCount`, `confirmedCount`, `total` – thanh tiến độ khách mình phụ trách; null khi không có nguồn SALES), `listDone` (`at`, `title` – Đã xong hôm nay: báo suất, xác nhận đơn, quyết định duyệt; tối đa 20). |
| `GET api/MyTask/GetTeamProgress?mealDate=yyyy-MM-dd` | Tiến độ đội kinh doanh theo NV phụ trách (chỉ người có quyền **Phê duyệt › Đơn hàng**; người khác `responseCode = 400`). `listMember`: `userId`, `fullName`, `customerCount`, `pointCount`, `pointsWithOrder`, `orderCount`, `confirmedCount`, `attentionCount`, **KD-1.5** `noticedCount` (khách đã báo suất). |
| `GET api/Order/GetNotice?MealDate=yyyy-MM-dd&Mine=true&CustomerId=` | **KD-1.3 phiếu báo suất ngày mai.** `data`: `mealDate`, `cutoffAt`, `customerCount`, `withNumberCount`, `sentCount`, `confirmedCount`, `listCustomer` (`customerId`, `customerName`, `userAssignId`, `total`, `hasNumber`, `confirmed`, `text` – tin soạn sẵn, null khi chưa có số, `listOrderId`, `noticeAt`, `noticeByName`, `noticeChannel`, `noticeChannelName`). `Mine=true` = khách mình phụ trách. Quyền Xem Đơn hàng. |
| `POST api/Order/MarkNoticeSent` (JSON) | Sau khi KD sao chép tin: `{ mealDate, listCustomerId: [...], channel: "ZALO"|"PHONE"|"EMAIL"|"DIRECT" }` → ghi đã báo (người, giờ, kênh) cho mọi đơn còn hiệu lực của khách. Khách chưa có số bị bỏ qua (`listSkipped`); không khách nào hợp lệ → 400. Trả `customerCount`, `orderCount`, `noticeAt`. Quyền Sửa Đơn hàng. Sao chép cả loạt = nối `text` các khách bằng dòng `———` (mockup Việc của tôi). |

**Thẻ việc (`listTask[]`):** `kind`, `source`, `sourceName`, `title`, `description`, `urgency` (`HIGH` / `NORMAL` / `LOW`), `dueAt`, `objectType` / `objectId` / `objectNo`, `customerId` / `customerName`, `actionCode` (`INPUT` · `CONFIRM` · `APPROVE` · `SEND` · `OPEN`), `actionLabel`, `actionApi` + `actionParams` (gọi API khung cũ, vd `Order/Confirm` form `Id`, `ApprovalRequest/Decide` form `Id` + `Approve`), `link` (màn nghiệp vụ), `canAct` (false = chỉ xem / chờ người khác – không hiện nút làm).

| `kind` | Bộ | Khi nào |
|---|---|---|
| `ORDER_NO_NUMBER` | SALES | Điểm giao của khách mình chưa có số ngày mai (trước 20:00) – nút Nhập số |
| `ORDER_UNCONFIRMED` | SALES | Đơn ngày mai Nháp / Đã gửi – nút Khách xác nhận (`Order/Confirm`); sau 20:00 `canAct = false` |
| `ORDER_DEVIATION` | SALES | Lệch > ngưỡng so dự báo |
| `CHANGE_PENDING` | SALES | Yêu cầu sửa sau chốt đang chờ duyệt (`canAct = false`) |
| `CHANGE_EXPIRED` | SALES | Yêu cầu sửa sau chốt hết hạn duyệt (nhãn "Hết hạn duyệt") |
| `BOT_REFUSED` | SALES | Khách nhắn bot sau giờ chốt, bot đã từ chối (nhãn "Bot đã từ chối") |
| `PORTION_NOTICE` | SALES | Trước 20:00: khách mình có số ngày mai mà chưa báo – nút "Sao chép cả N" (`actionApi = Order/MarkNoticeSent`, `actionParams.MealDate`, `actionParams.ListCustomerId` – id cách nhau dấu phẩy; lấy `text` từ `Order/GetNotice`) |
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

## KD-1.5 – Giao diện `hr-my` (modules/my-tasks.js)

- Đầu màn: lời chào · tiêu đề theo vai trò (KD: "Còn N việc trước 20:00" / "Đã chốt 20:00 · N việc theo dõi" / "Suất ngày dd/MM đã khóa"; Trưởng KD: "N yêu cầu chờ bạn duyệt" / "Đội kinh doanh: theo dõi trước 20:00"; Mua hàng: "Còn N việc với nhà cung cấp") · vòng đếm ngược tới giờ chốt · thanh tiến độ 3 số (`sales`).
- Ô "Khách vừa gọi / nhắn?" tìm trong `Order/GetNotice?Mine=true` → bảng nhanh khách (`Customer/GetOverview`): Khách đổi số suất (ngăn Đổi số: `Order/GetDetail` từng đơn → trước giờ chốt `PUT Order/UpdateLines`, sau giờ chốt lý do bắt buộc → `Order/RequestChange`, từ 00:00 ngày ăn khóa) · Khách phản ánh (`CustomerComplaint/Create`, chỉ khi có quyền Thêm màn Phản ánh) · Tin báo suất · Mở hồ sơ (`#/crm-customer-360?id=`).
- Thẻ việc dùng chung `APP.taskCard` (thêm `acts` nhiều nút): APPROVE → `ApprovalRequest/Decide` (Từ chối / Duyệt) · CONFIRM → `Order/Confirm` · NOTICE → sao chép cả loạt (nối "———") rồi `Order/MarkNoticeSent` (trình duyệt chặn sao chép → hộp sao chép tay + Ghi đã báo), "Từng khách" mở danh sách Xem tin / Sao chép · BOT_REFUSED → Gửi duyệt (ngăn Đổi số) · còn lại mở `link`.
- ĐÃ XONG (`listDone`) · TIẾN ĐỘ ĐỘI (`GetTeamProgress`, Trưởng KD) · CỦA RIÊNG TÔI (chấm công, ca, đơn nghỉ / đổi ca, chuyến giao, Telegram – thu gọn; tài khoản không có nguồn việc thì mở sẵn).

## KD-1.8 – Nhắc + menu + quyền (D-165 j, m, n)

- **Job** `OrderMissingReminder` 18:00 = 1 thẻ việc Kinh doanh / NV KD phụ trách (mẫu `ORDERS_UNCONFIRMED`, nội dung từ `IMyTaskService.BuildFor` bộ SALES: tiến độ + tối đa 15 việc); khách chưa có NV phụ trách → người Thêm Đơn hàng theo ngày. Bỏ `RemindUnconfirmedOrders` 19:00. Giữ `OrderMissingAtCutoff` 20:05.
- **Job** `DayCard` 07:00: mọi người đã liên kết bot (DH / VH) có việc (Việc của tôi + chờ tôi duyệt) nhận thẻ ghim; người có `#/dash-exec` + bot DH nhận thêm cảnh báo, số liệu, nút như cũ.
- **Chuông** `Common/GetAlerts`: mã mới `SALES_TASKS` (route `#/hr-my`, mức HIGH) – chỉ người có Sửa `crm-order`, từ `Jobs:OrderMissingReminder:At` tới giờ chốt; số = `IMyTaskService.CountSalesAsync`. FE `app.js` ALERT_ICON thêm `SALES_TASKS: clipboard`.
- **Việc của tôi**: đề xuất `propose_order_change` của agent KD cũng thành thẻ `BOT_PROPOSAL` ("Agent KD đề xuất: …", nút Duyệt). Sửa đọc đề xuất trong `PayloadJson` bọc `{state, proposal}` (trước đây không ra thẻ bot khách).
- **Menu / quyền** (Seeds.Menu5 → `UserRole_seed.sql`, `D79_permission_matrix.sql`): SAL-SALES Xem + **Thêm** `log-complaint`; **Xuất** `crm-order-week`; bỏ `menu-dish`, giao vận (`log-delivery-order / log-execution / log-pod / log-packaging-ledger / log-packaging-type`), Bán lẻ. Tab Khách hàng 360 đọc `DeliveryOrder`, `PackagingLedger`, `ContainerReturn` bằng quyền Xem `crm-customer` (`PermissionFilter.ReadAlsoScreens`).
- **Sidebar** (`app.js` dbNav): người chỉ có quyền duyệt `wf-inbox?type=ai-agent-cmd` và có Sửa `crm-order` → không hiện mục **Phê duyệt** (quyền duyệt giữ; link trực tiếp vẫn mở).

## KD-1.6 – Gửi NCC kiểu sao chép (D-165 l, o; làm trong KHM-1)

| Màn | Chức năng | API (khung cũ) |
|---|---|---|
| `scm-po-detail`, `scm-po` (dòng), Đơn mua › Chờ gửi NCC, Việc của tôi | Hộp "Gửi đơn … cho NCC": tin soạn sẵn + liên hệ NCC + Tải PDF + kênh → **Sao chép & ghi đã gửi** | `GET PurchaseOrder/GetSendText?id=` → `PurchaseOrderSendTextModel { text, supplierPhone, supplierEmail, sentAt, sentChannelName, sentByName, supplierConfirmedAt }`; `POST PurchaseOrder/MarkSent` [FromForm] `Id, Channel (ZALO/PHONE/EMAIL/OTHER), Note` – Đã duyệt → Đã gửi NCC, đơn đã gửi chỉ ghi thêm lần gửi |
| `scm-po-detail`, Việc của tôi | **NCC đã xác nhận** | `POST PurchaseOrder/MarkSupplierConfirmed` [FromForm] `Id` (đơn Đã gửi NCC; bấm lại không ghi thêm) |
| Đơn mua › Chờ gửi NCC | **Ghi đã gửi tất cả đơn còn hạn** | `POST PurchaseOrder/SendMany` [FromBody] `{ listId, channel }` |

- Chi tiết đơn (`GetDetail` / `GetOverview.detail`) thêm `sentAt, sentChannel, sentChannelName, sentByName, supplierConfirmedAt, supplierConfirmedByName, supplierEmail`; `allowedActions`: Đã duyệt `copySend` (thay `send`), Đã gửi NCC `copySend` + `confirmSupplier` (khi chưa xác nhận).
- `PurchaseOrder/Send` giữ cho tương thích (= MarkSent kênh "Khác"); giao diện không dùng nữa.
- Thẻ Việc của tôi PURCHASE: `PO_TO_SEND` (ActionCode `SEND`, nút **Sao chép & gửi** mở hộp gửi), `PO_SUPPLIER_CONFIRM` (ActionCode `CONFIRM` → MarkSupplierConfirmed; đơn NCC đã xác nhận không còn thẻ).
- Job `PurchasePlanSend` (15:00) chỉ **nhắc gửi** (bot + thẻ việc); kênh `LOG` = "Giả lập gửi", không đổi trạng thái. Dấu gửi / xác nhận lưu ở `IntegrationLog` (GAP-PUR-13 PROPOSED).
- Hàm FE dùng chung: `APP.poCopySend(id, done)` (scm.js).

## KD-1.7 – Giờ chốt NCC 20:00, T−2, giảm SL, thiếu sau chốt (D-166; làm trong KHM-1)

| Màn | Chức năng | API (khung cũ) |
|---|---|---|
| Việc của tôi (Mua hàng) | Thẻ `PO_DECREASE` **Giảm SL đơn mua** (ActionCode `DECREASE`) – hỏi lý do rồi gọi | `POST PurchaseOrder/DecreaseLine` [FromForm] `Id` (dòng đơn mua), `Quantity` (SL mới, ≥ 0, < SL cũ), `Reason` – chỉ đơn Đã gửi NCC, dòng chưa nhận hàng |
| Việc của tôi (Mua hàng / Kế hoạch mua) | Thẻ `PURCHASE_LATE_SHORTAGE` **Thiếu nguyên liệu sau giờ chốt** (ActionCode `OPEN` → `#/scm-requirement`) | đọc từ lần chạy kế hoạch mua trong ngày |
| Việc của tôi | Thẻ `PO_TO_SEND` của đơn giao ngày mai: tiêu đề "… trước 20:00", hạn = giờ chốt | – |
| Hộp duyệt đổi đơn sau giờ khóa | Dòng thông tin **Nguyên liệu**: "Đủ từ tồn" / "Thiếu …" (cảnh báo khi thiếu) | `ApprovalRequest/GetSummary` (sẵn có) |

- Lịch job: `PurchasePlanSupplement` 19:30 (mới, "Rà bổ sung trước giờ chốt NCC"); `PurchasePlanEvening` 20:15 chỉ lập đề nghị cho ngày giao ≥ T+2; MRP 20:30 chỉ cảnh báo, không lập đề nghị mua.
- Cấu hình: `PurchasePlan:SupplierCutoffTime` (20:00), `PurchasePlan:DecreaseNotifyPct` (10), `PurchasePlan:RunTimes[2]` (19:30), `BusinessRules:ApprovalMilestone:SupplierSendTime` (20:00), `Types.PURCHASE_ORDER = SUPPLIER_SEND`.
- Không thêm bảng / cột: danh sách thiếu sau chốt / đề xuất giảm lưu trong bản ghi lần chạy `AuditChange` (`PurchasePlanRun`).
