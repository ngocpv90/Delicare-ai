# DNG-2 – Đơn hàng theo ngày theo khuôn màn Nguyên liệu (D-178)

Màn `crm-order` (engine `app-delicare-client/src/assets/delicare/js/modules/sales.js` – khối `orderDay` / `odTool` / `odDraw`; CSS `.od2-*` + dùng chung `.ow4-*` trong `css/app.css`). Chi tiết đơn `crm-order-detail` (`detail-sales.js`). Mô phỏng đã duyệt: `docs/frontend-handoff/assets/don-hang-theo-ngay-v3/index.html`.

## Bố cục
| Phần | Nội dung |
|---|---|
| Đầu trang | Tên màn + `?` + nhãn giờ chốt `#odCut` (cạnh tên màn). Nút: **Thêm đơn phát sinh** (chính) · Mở Đăng ký suất tuần · Xuất Excel · Chốt đơn theo ngày (chỉ quyền Sửa + duyệt KD) – `respHead` gom nút thứ 4 vào ⋯. Bỏ dòng mô tả (`noSub`) và khung `#odHead` cũ |
| Tab trong khung | Cần xử lý · Chờ duyệt (dòng có nhãn `PENDING_APPROVAL`) · Đơn phát sinh · Đã hủy · Tất cả – có số đếm (`.dl-c.w` khi còn việc) |
| Thanh công cụ (một hàng) | Ô tìm không dấu `#odQ` (khách, điểm giao, số đơn) → **‹ 📅 ngày ›** (nhãn `label.od2-day` mở `input type=date` qua `showPicker`) → Khách hàng (chọn nhiều) → Tiến độ (Chưa có đơn · Chưa xác nhận · 5 bước) → tổng suất ngày `.ow4-res` (ẩn < 1180 px; chú thích: điểm có đơn · thành tiền · so tuần trước). Một hàng ở 1366 / 1180 / 1024 / 900 / 820 / 768 px |
| Chọn nhiều | Ô tích dòng có đơn chưa hủy + chọn cả bảng → `.ow4-bulk`: **Xác nhận n đơn chưa xác nhận** (một hộp xác nhận, lặp `Order/Confirm`, hộp báo các đơn lỗi) · Xuất Excel dòng đã chọn · Bỏ chọn |
| Bảng | Giữ bảng DNG-1 (nhóm khách, cột tiến độ, nút dòng, dòng tổng). Đang lọc → dòng tổng "Tổng n dòng đang lọc". Đã quá thời gian thay đổi → không có Đổi số |
| Chi tiết đơn | `D.page({ nav: true })` – ‹ n / N › theo `UI._nav['crm-order']` (đơn đang hiện, đúng thứ tự); ‹ Danh sách về đúng ngày + tab |

## Tham số
- Mở từ menu (không tham số) = **hôm nay**, tab Tất cả (không nhớ ngày lần trước).
- `?date=YYYY-MM-DD` hoặc `?date=tomorrow` · `?tab=need|appr|extra|cancel|all` · `?customer=<CustomerId>` (hồ sơ khách → Tạo đơn: lọc sẵn khách; giữ khi đổi ngày, bỏ khi mở lại từ menu) · `?id=<OrderId>` (mở chi tiết, như cũ).
- Đổi ngày = đổi `location.hash`; đổi tab = `history.replaceState` (không thêm lịch sử).
- Thẻ việc KD (`MyTaskService`): việc đơn ngày + "chưa có số" nay gắn `&tab=need`.

## API (không đổi)
`Order/GetDay` (như DNG-1) · `Order/Confirm` (xác nhận từng đơn, lặp cho chọn nhiều) · các action dòng DNG-1 (Đổi số `Order/UpdateLines`, Nhập số / Thêm đơn phát sinh `Order/Create` · `CreateExtra`, Duyệt / Từ chối qua hộp duyệt) · `Order/LockByMealDate`.

## Chưa làm / lưu ý
- Xác nhận nhiều đơn và tab Chờ duyệt được kiểm bằng dữ liệu giả lập trên trình duyệt (DB dev hiện không có đơn chưa xác nhận / chờ duyệt); thao tác thật vẫn là `Order/Confirm` / duyệt sẵn có đã test ở DNG-1.
