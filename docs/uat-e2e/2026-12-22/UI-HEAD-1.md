# UI-HEAD-1 – nút thao tác đầu trang đồng nhất (anh yêu cầu 22/12/2026)

**Yêu cầu:** rà các màn có nút bố trí không đồng nhất – nút thao tác phải ở **đầu trang, bên phải, ngang tiêu đề** (CLAUDE.md §4.5 điểm 13, khuôn `heading-actions` / `c360-head`).

## Rà soát
| Cách rà | Kết quả |
|---|---|
| `responsive-audit.mjs --head-acts --sizes 1440` (luật mới: hàng chỉ gồm ≥ 2 nút nằm trong thân trang, ngoài đầu trang / bảng / bộ lọc / hộp thoại / chân form) – 20 vai, 62 màn, 104 lượt (màn + tab + chi tiết dòng đầu) | 4 lượt báo, đều là **nút của từng thẻ việc** (Phê duyệt: Xem chi tiết / Từ chối / Duyệt; Trung tâm Agent: Mở chứng từ / Hỏi agent; Chứng từ kế toán: Đối soát / Giao việc) – đúng khuôn, giữ |
| Tìm trong mã các hàng nút `row-flex` + `<h1>` tự dựng | Hộp thoại, nút ◀ ▶ đổi kỳ, nút căn phải đầu khung – đúng khuôn. Phiếu mua: thanh Duyệt / Từ chối **phần đã chọn** dưới bảng gắn với dòng chọn (§4.5 điểm 6) – giữ |
| **Lệch khuôn** | **Đăng ký suất tuần › chi tiết điểm giao**: Xác nhận điểm này / Chép số tuần trước / In phiếu nằm thành hàng trong thân tab; ‹ n / N › lơ lửng giữa (thiếu `.grow`) |

## Sửa
- `orderweek.js`: nút của tab Số theo menu lên `#owDAct` (đầu trang, lớp `heading-actions` → tối đa 3 nút + ⋯, điện thoại nút chính + ⋯); thứ tự ưu tiên Xác nhận điểm này → Lưu nháp các ô đã điền → Chép số tuần trước → In phiếu → nút theo tình huống. Tab Lịch sử chỉ còn nút theo tình huống.
- `app.css`: tiêu đề co lại (`flex:1 1 320px`), ‹ n / N › + nút luôn bám phải (xuống dòng vẫn bám phải).
- `responsive-audit.mjs`: thêm tùy chọn `--head-acts` để rà lại về sau.
- HDSD 02 mục 4.5b: vị trí nút.

## Kiểm
| Kiểm | Kết quả |
|---|---|
| `tools/uat/ui-head-1.mjs` – uat.sal-sales + uat.coo × 1366 / 390: nút không còn trong thân tab, ngang tiêu đề, sát phải, ‹ n / N › trước nút, đổi tab Lịch sử ↔ Số theo menu, 0 lỗi JS / 5xx | **20 / 20 đạt** |
| `responsive-audit` chi tiết điểm giao 7 cỡ (1366/1180/1024/900/820/768/390) × NV kinh doanh, Trưởng KD, COO (+ `--head-acts`) | 3 × 14 lượt, **0 lỗi** |
| Hồi quy `order-week-list.mjs` | đạt |
| Build FE | đạt |

Ảnh: `UI-HEAD-1/chi-tiet-diem-*.png`.
