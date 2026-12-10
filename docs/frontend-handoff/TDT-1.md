# TDT-1 – Thực đơn tuần theo khuôn màn Nguyên liệu + thanh công cụ một hàng (D-179)

Màn `menu-menu` chế độ API (engine `app-delicare-client/src/assets/delicare/js/modules/menu.js` – `menuWeek` / `mwHead` / `mwMainState` / `mwMain` / `mwDraw` / `mwTool` / `mwGrid`; CSS `.mw-cut`, `.mw-needg`, `.mw-hl`, `.mw2-card` + dùng chung `.ow4-*`, `.dl-*` trong `css/app.css`). Mô phỏng đã duyệt: `docs/frontend-handoff/assets/thuc-don-tuan-v2/index.html`. Chế độ demo (không API) giữ nguyên.

## Bố cục
| Phần | Nội dung |
|---|---|
| Đầu trang | Tên màn + `?` + `#mwCut`: nhãn trạng thái (Nháp · Đã duyệt · Đã công bố · Chưa có thực đơn) + nhãn hạn "Công bố trước T5 dd/mm · khóa sửa T6 dd/mm HH:mm" (đã khóa: "Đã khóa sửa – chỉ đổi món có duyệt", chú thích = `lockNote`). Bỏ notice giới thiệu, khung tuần, 4 thẻ bước, 4 thẻ chỉ số, thông báo khóa sửa |
| Nút đầu trang | `#mwMain` 1 nút chính theo bước + vai trò (`mwMainState`): Tạo thực đơn tuần · Gửi duyệt (còn n việc – mờ khi `!canSubmit`) · Duyệt (người duyệt) · Công bố · Gửi phiếu đăng ký (→ `crm-order-week?week=`). Nút phụ: Tải mẫu Excel · Tải Excel lên (Nháp + quyền sửa) · Xuất gửi khách (`Menu/ExportForCustomer`, đã duyệt / công bố) · Về tuần sau – `respHead` gom vào ⋯ |
| Tab trong khung | Lịch tuần · n cần xử lý (ô trống + thiếu công thức + FC vượt + trùng) · Đổi món · n chờ duyệt (ô `changePending`) · Duyệt & lịch sử |
| Thanh công cụ (Lịch tuần, một hàng) | Tìm món trong tuần (`#mwFind`, không dấu; ô khớp `.mw-hl` vàng, ẩn hàng không khớp) → Tuần ‹ › → Buổi (chọn nhiều) → Cần xử lý · n (chọn loại, số theo `emptyCells / missingRecipe / fcOver / duplicateMain`) + ↓ gắn liền (đến ô tiếp theo của loại đang lọc) → FC TB / mục tiêu (ẩn < 1180 px; chú thích: số khách áp dụng). Tab khác chỉ còn Tuần ‹ › + FC TB |
| Lưới | Giữ nguyên (D-179 e). Lọc chỉ ẩn hàng; chỉ số ô `data-mwc` giữ nguyên. Chú giải màu + hướng dẫn xuống chân khung `.ow4-foot` |

## Tham số
`?week=YYYY-MM-DD` (tuần chứa ngày) · `?tab=cal|chg|hist` · `?flag=need` (mọi loại) hoặc `EMPTY,NO_RECIPE,FC,DUPLICATE` – dành cho thẻ việc / bot nhắc. Đổi tab ghi `history.replaceState`.

## API (không đổi)
`Menu/GetWeek` · `SuggestDish` · `SaveCell` · `FillRow` · `CopyDay` · `SubmitWeek` · `Approve` · `Publish` · `CreateWeek` · `GetWeekTemplate` · `ImportWeek` · `ExportForCustomer` · `MenuChangeRequest/GetWeekChanges` · `Common/GetHistory`.

## Chưa làm / lưu ý
- "Nhân bản từ tuần khác" của mô phỏng: chỉ có khi tuần chưa có thực đơn (hộp Tạo thực đơn tuần) – `CreateWeek` không ghi đè thực đơn đã có.
- "In phiếu đăng ký": phiếu theo khách / điểm giao nằm ở Đăng ký suất tuần (nút Gửi phiếu đăng ký mở đúng tuần).
- Hiện chưa có thẻ việc / tin bot nào mở `menu-menu` bằng liên kết (các chuỗi `#/menu-menu` ở máy chủ là khóa quyền menu) – tham số `?flag=need` sẵn sàng khi thêm.
