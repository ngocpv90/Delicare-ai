# DKT-1 – Đăng ký suất tuần 4 bước: Gợi ý → Gửi khách → Xác nhận → Chốt tuần (D-169)

Màn: `crm-order-week` (engine `modules/orderweek.js`), `crm-forecast` (`modules/sales.js` – chỉ xem), `scm-requirement` (nhãn nguồn), `hr-my` (thẻ tuần sau). Khung API cũ, không thêm bảng / cột (nhật ký gửi / xác nhận tuần ghi `IntegrationLog`, Operation `ORDER_WEEK`).

## API

| Màn / việc | API (khung cũ) | Ghi chú |
|---|---|---|
| Tổng quan tuần | `GET api/Order/GetWeekOverview?WeekStart=&BranchId=` | thêm ở gốc: `suggestFrom`, `sentPoints`, `confirmedPoints`, `waitPoints`, `editPoints`, `unsentPoints`, `newPoints`; mỗi điểm (`listCustomer[].listPoint[]`): `confirmState` (CONFIRMED / EDIT / WAIT / UNSENT / NEW / NONE), `confirmText`, `confirmBy`, `confirmChannel`, `confirmAt`, `sentAt`, `sentChannel`, `hasSuggestion` |
| Gửi khách (1 khách, một / nhiều điểm) | `POST api/Order/SendWeek` `[FromBody]` `{ weekStart, customerId, listDeliveryLocationId[], channel? }` | tạo đơn Đã gửi theo số đã nhập, ngày trống lấy số gợi ý; kênh tự chọn ZALO (khách có người liên hệ đã liên kết) / EXCEL; trả `points, created, submitted, zaloMessages, listPoint, listWarning, listError` |
| Sửa tại ô (số cả ngày) | `POST api/Order/SaveWeekTotals` `[FromBody]` `{ customerId, deliveryLocationId, weekStart, listDay:[{ mealDate, quantity }] }` | máy chủ chia theo tỉ lệ buổi / lựa chọn hiện có (chưa có → dòng đầu); trả như `SaveWeek` (`listDay[].action/message`, `listWarning`) |
| Xác nhận thay khách / Xem & xác nhận | `POST api/Order/ConfirmWeekPoints` `{ weekStart, listDeliveryLocationId:[id], channel }` | `channel` = PHONE / ZALO / EMAIL / EXCEL – ghi nhật ký tuần (*KD xác nhận · qua …*) |
| Phiếu Excel / tải phiếu lên | `GET api/Order/ExportWeekSlip` · `POST api/Order/ImportWeekSlips` | giữ như UI-6.6 (menu ⋯) |
| Nhập số theo điểm / lịch sử | `GetWeek`, `SaveWeek`, `CopyPreviousWeek`, `Common/GetHistory` | giữ; **bỏ** nút "Lấy số dự báo" (`FillWeekFromForecast` vẫn dùng nội bộ trong `SendWeek`) |
| Khách trả lời bot | (máy chủ) `CustomerChannel` → `OrderService.ReplyWeek` | "đồng ý" / "sửa [mã điểm] T3 3000, T7 0"; sau 20:00 hôm trước từ chối |
| Tự xác nhận | job `OrderWeekClose` (20:00 Thứ 6) → `AutoConfirmWeek` | công tắc `BusinessRules:OrderWeekAutoConfirm` |
| Gợi ý | job `ForecastAutoSuggest` 22:00 → `ForecastService.SuggestAhead` (14 ngày tới, `ForecastSuggestAheadDays`) | bỏ job ForecastReadyNotice / PublishReminder / AutoPublish |
| Kế hoạch mua | `GET api/MaterialRequirement/GetHorizon` | ngày thêm `draftMeals`, `source` thêm `DRAFT`; `PurchasePlan/GetBoard` ô nguồn thêm `DRAFT_ORDER` ("◔ đơn chờ khách") |
| Việc của tôi | `GET api/MyTask/GetMine` | thẻ `WEEK_NEW` / `WEEK_EDIT` / `WEEK_UNSENT` / `WEEK_WAIT` (tới mốc chốt tuần, link `#/crm-order-week?week=`) thay `WEEK_NOT_CLOSED` |

## Giao diện `orderweek.js`

- Đầu màn 2 dòng: tuần ‹ › · nhãn đếm ngược chốt tuần · **1 nút chính** (`mainStep()`: gửi → khách mới → khách sửa → chờ khách → xong) · menu ⋯ (tải phiếu, tải phiếu lên, về tuần sau); tiến độ 4 bước + tổng suất (gồm gợi ý) + thành tiền (ô đã có đơn).
- Chip lọc theo `confirmState`; ô một số: `.ow3-v.sug` / `.chg` (+ `.ow3-old` số gợi ý gạch) / `.ok` / `.new` (?) / `.off` (—); bấm ô (`data-owe`) → ô nhập → `SaveWeekTotals`.
- Cột Xác nhận (`stateBox`) + nút dòng (`rowBtn`): Gửi khách · Nhập số · Xác nhận thay khách · Xem & xác nhận · Sửa.
- Điện thoại (< 768 px): thẻ theo khách, lưới 7 ô, nút ≥ 44 px. CSS `.ow3-*` ở cuối `css/app.css`.

## Menu / quyền

`crm-forecast` đổi tên **Độ chính xác dự báo** (Seeds.Menu5 `Menu5Renames` + catalog `name`), chỉ còn 2 tab Độ chính xác + Số gợi ý đã công bố; bỏ quyền SAL-SALES / SAL-CON, SAL-HEAD chỉ xem; `PermissionFilter.ReadAlsoScreens["Forecast"] = crm-customer` (tab Dự báo của Khách hàng 360).
