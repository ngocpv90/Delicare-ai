# DKT-2 – Đăng ký suất tuần theo khuôn màn Nguyên liệu (D-177)

Màn `crm-order-week` (engine `app-delicare-client/src/assets/delicare/js/modules/orderweek.js` + CSS `.ow4-*` trong `css/app.css`). Mô phỏng đã duyệt: `docs/frontend-handoff/assets/dang-ky-suat-tuan-v4/index.html`.

## Bố cục
| Phần | Nội dung |
|---|---|
| Đầu trang | Tên màn + `?` + nhãn đếm ngược chốt tuần (`#owCut`). Nút: chính theo bước (`#owMain`) · Tải phiếu gửi khách · Tải phiếu khách gửi lại · Về tuần sau (ẩn khi đang ở tuần sau) – `respHead` tự gom nút thứ 4 vào ⋯ |
| Tab trong khung | Chưa có số (ẩn khi 0) · Chưa gửi · Khách sửa số · Chờ khách · Đã xác nhận · Tất cả – đếm theo ô tìm + lọc khách |
| Thanh công cụ | Ô tìm không dấu (`U.foldToks`) → Tuần ‹ › → Khách hàng (chọn nhiều, `.dl-dd` + `.dl-pop`) → tổng suất tuần (ẩn < 1180 px; chú thích: thành tiền + số điểm giao). Một hàng ở 1366 / 1180 / 1024 / 900 / 820 / 768 px |
| Chọn nhiều | Ô tích từng điểm + chọn cả bảng → `.dl-bulk`: Gửi khách n điểm · Xác nhận thay khách · Bỏ chọn |
| Bảng | Giữ ma trận DKT-1 (sửa tại ô, màu ô, cột Xác nhận, nút dòng, dòng Tổng); không phân trang; > 80 điểm giao thì khách mặc định thu gọn. Chân khung: chú giải + Mở tất cả / Thu gọn. < 760 px: thẻ `fw-mob` |
| Chi tiết điểm giao | `#/crm-order-week?week=YYYY-MM-DD&loc=<DeliveryLocationId>` – ‹ Danh sách (giữ tab / lọc / tuần) · ‹ n / N › theo danh sách đang lọc · nút theo tình huống · tab **Số theo buổi / lựa chọn** (lưới `Order/GetWeek` cũ) + **Lịch sử** (của chính điểm) |

## Tham số
- `?week=` – tuần (thứ Hai). `?tab=` – `NEED|UNSENT|EDIT|WAIT|CONFIRMED|all` (nhận cả `new`, `ok`). `?loc=` – mở trang chi tiết.
- Thẻ việc tuần của KD (`MyTaskService`, mã `WEEK_NEW / WEEK_EDIT / WEEK_UNSENT / WEEK_WAIT`) nay gắn `&tab=` đúng việc.

## API (không đổi)
`Order/GetWeekOverview` · `SendWeek` (mỗi khách 1 lệnh, danh sách điểm) · `ConfirmWeekPoints` (danh sách điểm + kênh – dùng cho xác nhận nhiều điểm) · `SaveWeekTotals` · `GetWeek` · `SaveWeek` · `CopyPreviousWeek` · `ImportWeekSlips` · `ExportWeekSlip` · `Common/GetHistory`.

## Chưa làm
- Nút lọc **Buổi** của mô phỏng: `GetWeekOverview` chỉ trả số cả ngày theo điểm giao, không theo buổi; D-177 (g) giữ API → chưa làm, xem số theo buổi ở trang chi tiết.
