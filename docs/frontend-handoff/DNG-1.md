# DNG-1 – Đơn hàng theo ngày: đổi số tại dòng + đầu màn gọn (D-170)

Màn: `crm-order` (engine `modules/sales.js` – `orderDay`, `odDraw`, `odExtra`, `odExport`); ngăn Đổi số dùng chung `APP.orderChange` (`modules/my-tasks.js`, cũng mở từ ô "Khách vừa gọi" ở `hr-my`). Khung API cũ, không thêm bảng / cột, không đổi quy tắc chốt.

## API

| Việc | API (khung cũ) | Ghi chú |
|---|---|---|
| Dữ liệu một ngày | `GET api/Order/GetDay?MealDate=&BranchId=` | thêm ở gốc: `changeWindow` (FREE / AFTER_CUTOFF / CLOSED – hàm mốc KD-1.1 `OrderService.ChangeWindowOf`), `closedAt` (00:00 ngày ăn), `lastWeekTotal`, `lastWeekDeviationPct` (đơn tuần không phát sinh, không hủy, cùng thứ tuần trước của các điểm đang hiện). Mỗi dòng: `lastWeek` (đơn tuần đầu tiên của điểm + điểm chưa có đơn), điểm chưa có đơn thêm `suggestion` (dự báo đã công bố của ngày = số gợi ý tuần D-169), `weekState` (UNSENT / WAIT / NEW – nhật ký tuần `ORDER_WEEK` SENT), `weekStateText`. Nhãn `DEVIATION` → "Lệch ±x% so tuần trước" (ngưỡng `ForecastVariancePctWarning` giữ). Giữ `forecast`, `forecastTotal`, `forecastDeviationPct` cho tương thích. |
| Đổi số trước giờ chốt | `PUT api/Order/UpdateLines` `[FromBody]` `{ id, listLine:[{ id, quantity }] }` | như KD-1.1 – máy chủ kiểm mốc, sau 20:00 trả lỗi "yêu cầu sửa sau giờ chốt" |
| Đổi số 20:00 – 23:59:59 | `POST api/Order/RequestChange` `[FromBody]` `{ id, reasonCode, reason?, listLine, listNewLine:[] }` | `reasonCode` KHACH_BAO_MUON / KD_QUEN_NHAP / SU_CO_KHACH / KHAC (Khác bắt buộc `reason`); từ 00:00 trả "Đã quá thời gian thay đổi" |
| Nhập số điểm chưa có đơn | `POST api/Order/SaveWeekTotals` `[FromBody]` `{ customerId, deliveryLocationId, weekStart, listDay:[{ mealDate, quantity }] }` | cùng đường màn Đăng ký suất tuần (chia theo buổi / lựa chọn); sau giờ chốt giao diện chuyển sang `Order/CreateExtra` (chọn sẵn khách + điểm giao) |
| Đơn phát sinh / chốt tay / xác nhận | `CreateExtra`, `LockByMealDate`, `Confirm` | giữ |

## Giao diện

- Đầu màn `#odHead` 2 dòng (CSS `.ow3-*` của DKT-1): chip Hôm nay / Ngày mai · ngày ‹ › · nhãn `#odCut` theo `changeWindow` + `dayState` (cam đếm ngược · xanh dương "Đã chốt 20:00 · sửa phải xin duyệt đến 23:59" · đỏ "Đã quá thời gian thay đổi" / "Quá giờ chốt – còn N đơn chưa chốt") · nút chính Thêm đơn phát sinh · ⋯ (Mở Đăng ký suất tuần · Xuất Excel · Chốt đơn theo ngày – quyền duyệt); dòng `#odStat` 4 số (suất · điểm có đơn · chưa VAT · So tuần trước).
- Bỏ: câu hướng dẫn, 4 thẻ bước, 4 thẻ chỉ số, dòng chú giải, ghi chú cuối, câu "sửa ở Đăng ký suất tuần".
- Bộ lọc `#odTabs` chip có số (Tất cả · Cần xử lý · Đơn phát sinh · Đã hủy) + ô tìm.
- Bảng `.od-table.no-card` (bỏ qua thẻ tự động RESP-1.3, tự làm thẻ ở < 768 px): cột cuối nút **Đổi số** (`data-odch` – dòng có đơn, chưa nấu / giao / hủy, quyền Sửa) / **Nhập số** (`data-odin` – điểm chưa có đơn, quyền Thêm + Sửa, chưa CLOSED). Điểm chưa có đơn: số gợi ý `.od-sug` (xám nghiêng) ở cột buổi chính + Tổng, dòng phụ `weekStateText`. "Chưa xác nhận" chỉ ở Cần chú ý (cột Tiến độ "—").
- `APP.orderChange({ title, mealDate, orderIds | customerId+locationId+suggestion+changeWindow, onDone, onExtra })`: `UI.drawer` 460 px (`.oc-drw`), dải màu theo đường (xanh / cam / đỏ), ô số + − / + (bước 10 khi ≥ 200), dòng Tổng cũ → mới + % (cam > 30 %), lý do bắt buộc sau 20:00, khóa từ 00:00.

## Kiểm

`OrderDayTests` (3 ca: gợi ý + trạng thái tuần + lệch so tuần trước; 15:00 / 21:00 / 00:10 qua màn ngày, số khớp `GetWeekOverview`, Nhập số qua SaveWeekTotals); đóng vai `uat.sal-sales` / `uat.sal-head` (PROGRESS DNG-1).
