# YCD-0 – Bảng đối chiếu bước 2, 3, 4 và các đường ghi `MenuOptionNo`

Ngày lập: 27/12/2026. Nhánh: `feat/KHT`, commit 9bb9cd9c. Tài liệu này **chỉ đối chiếu**, chưa sửa code.

**Trạng thái:** đã đóng ngày 30/12/2026 ở KHT-FIX-3 (nhánh `feat/KHT-FIX-3`, mã `305ed161`). Cột cuối ghi kết quả từng dòng; số ảnh là mã ảnh trong `KHT_FIX_3_DOI_CHIEU.md`. Cột "Code hiện tại" giữ nguyên như lúc rà ngày 27/12/2026.

## Nguồn

**Ba mockup đối chiếu:**

| Ký hiệu | Mockup | Quyết định | Phạm vi vẽ |
|---|---|---|---|
| A | `docs/frontend-handoff/assets/ke-hoach-tuan/index.html` | D-228 | Bước 2, 3, 4 |
| B | `docs/frontend-handoff/assets/thuc-don-nhieu-lua-chon/index.html` | D-229 | Chỉ bước 1, 2. Bước 3, 4 ghi "không đổi" |
| C | `docs/frontend-handoff/assets/dinh-luong-mon/index.html` | D-230 | Bước 3 (yêu cầu), màn TGĐ duyệt, bước 4, phiếu chia suất. Bước 2 ghi "giữ như bản đã duyệt" |

**Code đã rà:**
- Giao diện: `week-plan.js`, `orderweek.js`, `menu-week.js`, `material-gap.js`.
- Máy chủ: `WeekPlanService.cs`, `OrderService.MenuChange.cs`, `OrderService.WeekSend.cs`, `OrderService.Week.cs`, `OrderService.MenuSet.cs`.

**Luật phân xử khi các nguồn lệch nhau:**
- Quyết định sau chỉ thay phần mà nó nói rõ.
- Mockup lệch lời quyết định thì theo lời quyết định.
- Bước 4 giữ thiết kế A. Chỉ thêm 4 điểm của D-230 (w), đánh dấu **[w1] … [w4]** trong bảng.

**⚠ Bản D-230 dùng để đối chiếu:** trong nhánh này D-230 mới chép tới mục (n). Mục (o) → (y) và Phần C (u, v, w) đối chiếu theo bản đầy đủ ở repo chính (chưa commit). Khi gộp DLM phải chép nốt phần đó vào nhánh. Ba mockup ở nhánh và ở repo chính giống hệt nhau (md5 khớp).

Ý nghĩa các chữ trong cột **Kết luận**:
- **Giữ:** giữ như code hiện có.
- **Thêm:** code chưa có, phải làm.
- **Đổi:** code có nhưng phải sửa.
- **Bỏ:** không làm. Bảng ghi kèm lý do.
- **Chờ anh:** chưa có lời quyết định nào. Em ghi đề xuất, chờ anh chốt.

## 1. Bảng đối chiếu từng phần tử

### Phần chung (đầu trang, thanh 4 bước)

| # | Phần tử | A / B / C | Code hiện tại | Kết luận | Đóng (KHT-FIX-3) |
|---|---|---|---|---|---|
| 1 | Tên màn | A: "Kế hoạch tuần 1" + ngày · B, C: "Kế hoạch tuần" | `APP.header` + `wp-title` (week-plan.js:171-174) | **Giữ** (D-228 q) | Đạt · ảnh 02 |
| 2 | Nút "‹ Danh sách" | Chỉ A có | Thay bằng "Xem danh sách tuần" trong ô chọn tuần (week-plan.js:135) | **Bỏ** (D-228 p, q) | Không làm: D-228 p, q |
| 3 | Ô chọn tuần ‹ Tuần n · ngày ▾ › | B, C | week-plan.js:127-136 | **Giữ** | Đạt · ảnh 02 |
| 4 | Nhãn tình trạng + hạn | A thêm nhãn "bản n" | `stateTag` (week-plan.js:122-126) | **Giữ**; **Bỏ** nhãn "bản n" (D-228 p: một nhãn) | Đạt · ảnh 02 |
| 5 | Cụm nút đầu trang | A có thêm nút "Tiếp: <bước sau>" | `stepButtons` (week-plan.js:146-154) | **Giữ**. Nút "Tiếp" chưa có; không quyết định nào bắt buộc → **Chờ anh** | Không làm: KHT_FIX_3 mục 3: đầu trang theo mockup `ke-hoach-tuan-gon`, mockup này không có nút "Tiếp"; chuyển bước bằng thanh 4 bước |
| 6 | Tên bước 2 "Đăng ký suất" | A, B, C | week-plan.js:113; WeekPlanService.cs:718 | **Giữ** | Đạt · ảnh 04 |
| 7 | Tên bước 3 | A, C: "Khách hàng và món ăn" · B: "Menu riêng của khách" | "Menu riêng của khách" (week-plan.js:113; WeekPlanService.cs:720) | **Đổi** thành "Khách hàng và món ăn" (D-230 u), sửa cả giao diện và máy chủ | Đạt · ảnh 04 |
| 8 | Tên bước 4 | A: "Trình duyệt" · B, C: "Duyệt kế hoạch" | "Duyệt kế hoạch" | **Chờ anh** (xem Mục 3). Em đề xuất giữ "Duyệt kế hoạch" | Đạt · ảnh 04 |
| 9 | Chữ phụ bước 2 | A: "x/y điểm đã chốt" | "x/y điểm giao đã chốt · n suất" (WeekPlanService.cs:719) | **Giữ** | Đạt · ảnh 04 |
| 10 | Chữ phụ bước 3 | A: "n chỗ FC vượt 65 %", "n bữa có menu riêng" · C: "n chờ", "n yêu cầu", "Theo chuẩn" | "Chờ bước 1" / "Thêm / đổi menu cho từng khách" (WeekPlanService.cs:722) | **Đổi** theo C (D-230 u, v) + **Thêm** "n chỗ FC vượt" | Đạt · ảnh 04 |
| 11 | Chữ phụ bước 4 | Tình trạng kế hoạch | WeekPlanService.cs:726 | **Giữ** | Đạt · ảnh 04 |
| 12 | Dấu ✓, ổ khóa, câu lý do khóa | A, C | week-plan.js:137-159 | **Giữ** (D-228 b, r) | Đạt · ảnh 02 |
| 13 | Thông báo dưới đầu trang: Bị trả lại, Đang điều chỉnh, Đang chờ duyệt, Đã duyệt | A | Chỉ có `backNote` ở bước 4 (week-plan.js:161-165) | **Thêm** 3 thông báo còn thiếu (D-228 g, i). Hiện đủ lý do trả lại (D-228 t) | Đạt · ảnh 24, 25, 26, 27 |

### Bước 2 – Đăng ký suất

Bước 2 nhúng nguyên màn Đăng ký suất tuần (`orderweek.js`), theo D-228 d.

| # | Phần tử | A / B / C | Code hiện tại | Kết luận | Đóng (KHT-FIX-3) |
|---|---|---|---|---|---|
| 14 | Câu giải thích đầu bước | A | Không có | **Bỏ** (luật không thêm dòng mô tả dưới tiêu đề) | Không làm: luật không thêm dòng mô tả |
| 15 | Cảnh báo "Thực đơn chưa duyệt nên chưa gửi khách được" | A | Máy chủ chặn (WeekSend.cs:59-60); nút không mờ, không ghi lý do | **Thêm**: nút Gửi khách mờ, ghi lý do cạnh nút (D-228 b, d) | Đạt · ảnh 06 |
| 16 | Nút chép số cấp tuần | A: "Chép tuần trước ▾" · B: "Chép số tuần gần nhất" | Chỉ có ở trang từng điểm (`#owCopy`, orderweek.js:780, 837). Số gợi ý đã cùng quy tắc (NLC-5) | **Thêm** nút ở cấp tuần (D-229 k). Không chép yêu cầu đặc biệt (D-230 l) | Đạt · ảnh 04 |
| 17 | Nút Gửi khách xác nhận | A | "Gửi khách n điểm giao" … (orderweek.js:243, 318-326) | **Giữ** + làm mờ như #15 | Đạt · ảnh 04 |
| 18 | Đơn hàng cả tuần, Tải phiếu gửi khách, Tải phiếu khách gửi lại | – | orderweek.js:244-247 | **Giữ** | Đạt · ảnh 04 |
| 19 | Dòng thông tin cạnh tab (suất · tiền · Lập · Sửa · Chốt tuần · ⓘ) | – | `band` (orderweek.js:407-420) | **Giữ** (D-228 s) | Đạt · ảnh 04 |
| 20 | Tab theo bữa ở bước 2 | Chỉ B có | Ô lọc "Bữa" khi tuần có ≥ 2 bữa (orderweek.js:536) | **Chờ anh**. Em đề xuất giữ ô lọc (D-229 g không bắt). Tab bữa bắt buộc ở bước 3 | Đạt · ảnh 05 |
| 21 | Chữ "Mặc định mọi khách ăn menu chính" | B | Chỉ có ở chữ rê chuột (orderweek.js:637) | **Thêm** một dòng nhỏ (D-229 g) | Đạt · ảnh 04 |
| 22 | Tab trạng thái (Chưa có số … Tất cả) | – | orderweek.js:26-27, 608 | **Giữ** | Đạt · ảnh 04 |
| 23 | Tab Nguyên liệu, dải "Thiếu n", Lập phiếu mua | – | orderweek.js:611-617; material-gap.js:29-49 | **Giữ** | Đạt · ảnh 04 |
| 24 | Bộ lọc "Có đổi menu" | B: chip | Ô lọc Menu (orderweek.js:540, 555) | **Giữ** (đủ D-229 h) | Đạt, giữ nguyên |
| 25 | Ô tìm, lọc khách hàng | – | orderweek.js:533-534 | **Giữ** | Đạt · ảnh 04 |
| 26 | Cột bảng | A, B: Khách · 7 ngày · Cả tuần | Có thêm Thành tiền, Xác nhận, ô chọn (orderweek.js:631, 648-649) | **Giữ** | Đạt · ảnh 04 |
| 27 | Dấu "Đã chốt" ở tiêu đề ngày | A | Khóa theo ô (orderweek.js:481-484) | **Giữ** code | Đạt, giữ nguyên |
| 28 | Dòng khách: tên + tổng | A, B | orderweek.js:652 | **Giữ** | Đạt · ảnh 04 |
| 29 | Nút "Đổi cả khách" (khách ≥ 2 điểm) | B | orderweek.js:652, 655 | **Giữ**. Trưa, Tối thành gửi yêu cầu (D-230 m) – xem #40 | Đạt · ảnh 04 |
| 30 | Nút "Đổi menu" từng điểm | B | `mkPt` (orderweek.js:636-638) | **Giữ** | Đạt · ảnh 04 |
| 31 | Nhãn "Khách đã chốt" bấm để đổi | A | Cột Xác nhận (orderweek.js:504-512; WeekSend.cs:473-499) | **Giữ** code; **Bỏ** kiểu bấm nhãn của A, vì đã có nút "Xác nhận thay khách" (D-169) | Đạt · ảnh 04 |
| 32 | Dòng bữa "Sáng · giá" | A | orderweek.js:471, 642-643 | **Giữ** | Đạt · ảnh 04 |
| 33 | Ô số suất | A, B | orderweek.js:476-491 | **Giữ** | Đạt · ảnh 04 |
| 34 | Chữ cam "Phụ 1" dưới số | B | `ow-nx` (orderweek.js:489-490) | **Giữ** | Đạt · ảnh 04 |
| 35 | Dòng "Menu phụ 1: T2 đến T6" dưới tên điểm | B | Nhãn "Có đổi menu" + chữ rê chuột (orderweek.js:500) | **Chờ anh**. Em đề xuất giữ code; không lời quyết định nào bắt | Không làm: KHT_FIX_3 mục 3: bước 2 theo mockup `buoc-2-chia-suat`, mockup này không có dòng "Menu phụ 1: T2 đến T6"; điểm có đổi hiện nhãn "Có đổi menu", rê chuột thấy từng ngày |
| 36 | Nhãn Vượt FC, ⏳ chờ duyệt, +n phát sinh | – | orderweek.js:474-475, 501 | **Giữ** | Đạt · ảnh 04 |
| 37 | Chân bảng "Bếp nấu menu chính / phụ k" | B | "Tổng n điểm giao" (orderweek.js:653) | **Thêm** (ưu tiên thấp) | Đạt · ảnh 05 |
| 38 | Thanh chọn nhiều (Gửi khách · Xác nhận thay · Bỏ chọn) | – | orderweek.js:626 | **Giữ**. "Không ô tích" của D-230 u chỉ áp cho bước 3 | Không làm: D-232 (g) thay: bỏ ô tích và thanh chọn nhiều |
| 39 | Chú giải cuối bảng | – | orderweek.js:627 | **Giữ** | Đạt · ảnh 04 |
| 40 | Hộp Đổi menu | A, B | `mkDialog` (orderweek.js:899-1011); gửi / áp tách ở `mkSend` / `mkApplied` (984-995) | **Giữ** khung. **Thêm** ô Lý do bắt buộc và nút "Gửi duyệt" khi Trưa, Tối đổi sang menu phụ hoặc menu ngoài thực đơn. Sáng, Đêm dùng ngay. "Về menu chính" không cần duyệt (D-230 k, m, n). Máy chủ chưa có | Đạt · ảnh 07 |
| 41 | Dải "Đã đổi n ô … Hoàn tác" | B | `drawMk` (orderweek.js:1025-1034) | **Giữ**. Yêu cầu đang chờ duyệt thì lùi lại bằng **Bỏ yêu cầu** | Đạt, giữ nguyên |
| 42 | Lấy menu riêng tuần trước (một điểm), Áp cho điểm khác | – | orderweek.js:780, 838, 1037+ | **Giữ**. Kết quả thành yêu cầu chờ duyệt (D-230 l) | Đạt, giữ nguyên |

### Bước 3 – Khách hàng và món ăn

Hiện bước 3 là bảng **chỉ xem** "Menu thêm theo khách" (menu-week.js:493-497, gọi ở week-plan.js:384).

| # | Phần tử | A / B / C | Code hiện tại | Kết luận | Đóng (KHT-FIX-3) |
|---|---|---|---|---|---|
| 43 | Khung bước: bảng khách × ngày | A, C | Bảng chỉ xem, cột Ngày · Bữa · Menu · Khách · Suất | **Đổi**: làm lại theo C (D-230 u) | Đạt · ảnh 08 |
| 44 | Thông báo "… không cần COO duyệt lại" | – | menu-week.js:495 | **Bỏ** (sai với D-230) | Không làm: D-230 |
| 45 | Câu ngắn cạnh tab | A, C | Không | **Thêm** câu của C | Đạt · ảnh 08 |
| 46 | Cảnh báo thực đơn chưa duyệt | A | Bước khóa + `lockNote` | **Giữ** | Đạt · ảnh 09 |
| 47 | Lấy menu riêng tuần trước (cho tất cả khách) | A, C | week-plan.js:150, 217-234 | **Giữ** + **Đổi**: kết quả thành yêu cầu, nút "Gửi duyệt" (D-230 l) | Đạt · ảnh 08 |
| 48 | + Thêm menu | A, C | Chưa có ở bước 3 | **Thêm** (D-228 e, D-230 u) | Đạt · ảnh 09 |
| 49 | Tab 4 bữa | C | Không | **Thêm** (D-230 u) | Đạt · ảnh 08 |
| 50 | Chip Tất cả · Có yêu cầu riêng n · Chờ TGĐ duyệt n | C | Không | **Thêm** | Đạt · ảnh 08 |
| 51 | Ô tìm khách hàng, điểm giao | C | Không | **Thêm** | Đạt · ảnh 08 |
| 52 | Cột: Khách · đủ 7 ngày · Suất | A, C | Không | **Thêm** đủ 7 ngày (D-230 u) | Đạt · ảnh 08 |
| 53 | Dòng khách: tổng suất từng ngày | A, C | Không | **Thêm** | Đạt · ảnh 08 |
| 54 | Nút chữ "Đổi menu cả khách" | A | Không | **Bỏ**, thay bằng icon (#55) | Không làm: D-230 (u): thay bằng icon #55 |
| 55 | Icon Đổi menu cả khách (có chữ rê chuột, `aria-label`) | C | Không | **Thêm** (D-230 u) | Đạt · ảnh 09 |
| 56 | Icon Tăng định lượng cả khách | C | Không | **Thêm** (D-230 u) | Đạt · ảnh 10 |
| 57 | Dòng điểm giao: "n suất · giá" | A, C | Không | **Thêm** | Đạt · ảnh 08 |
| 58 | Nhãn "Khách đã chốt suất" / "Khách chưa chốt suất" | C (A ghi chữ khác) | Không | **Thêm** đúng chữ D-230 (v) | Đạt · ảnh 08 |
| 59 | Nhãn "Chờ TGĐ duyệt" / "TGĐ đã duyệt" / "TGĐ không duyệt" + câu trả lời | C | Không | **Thêm**, chỉ hiện ở điểm có yêu cầu (D-230 v) | Đạt · ảnh 08 |
| 60 | Ô chọn menu trong ô (Mặc định · Menu phụ k · Menu khác…) | C (A liệt kê đủ món) | Không | **Thêm** theo C; **Bỏ** danh sách đủ món của A | Đạt · ảnh 08 |
| 61 | Tên món + số gam bấm được ("n cái" với món đếm theo cái) | C | Không | **Thêm** (D-230 e, u) | Đạt · ảnh 08 |
| 62 | "n suất ăn <menu>" khi đổi một phần | C | Không | **Thêm** (D-230 k) | Đạt · ảnh 09 |
| 63 | FC từng ô (đỏ khi > 65 %) | A, C | Không | **Thêm** | Đạt · ảnh 08 |
| 64 | Màu đã đổi / màu chờ duyệt | A, C | Không | **Thêm** | Đạt · ảnh 08 |
| 65 | Sáng / Đêm: chọn lựa chọn 1–5, dùng ngay + Hoàn tác | C | Không | **Thêm** (D-230 m) | Đạt · ảnh 09 |
| 66 | Chọn "Mặc định": dùng ngay, không duyệt | C | Không | **Thêm** (D-230 m) | Đạt · ảnh 09 |
| 67 | Ô tích chọn | – | – | **Không dùng** (D-230 u) | Đạt · ảnh 09 |
| 68 | Hộp yêu cầu: tiêu đề + bữa, tuần | C | Không | **Thêm** | Đạt · ảnh 10 |
| 69 | Hộp yêu cầu: chip điểm giao, cảnh báo "đã có yêu cầu loại này" | C | Không | **Thêm** (D-230 n) | Đạt · ảnh 10 |
| 70 | Hộp yêu cầu: "Tuần trước điểm này xin … [Điền như tuần trước]" | C | Không | **Thêm** (D-230 l) | Đạt · ảnh 33 |
| 71 | Hộp tăng định lượng: hàng Cả tuần ± và lưới từng ngày | C | Không | **Thêm** (D-230 c, e, k) | Đạt · ảnh 10 |
| 72 | Hộp đổi menu (chip menu, ngày cũ → mới, toàn bộ / một phần) | C | Phần tương tự ở `mkDialog` (orderweek.js:941-945) | **Dùng chung** `mkDialog`; không viết hộp thứ hai | Đạt, giữ nguyên |
| 73 | Lý do: 4 chip + ô ghi khác, bắt buộc | C | Không | **Thêm** (D-230 k) | Đạt · ảnh 10 |
| 74 | Chân hộp: chi phí thêm, Bỏ yêu cầu, Hủy, Gửi duyệt | C | Không | **Thêm** (D-230 n, r, t) | Đạt · ảnh 10 |
| 75 | Hoàn tác ở bước 3 | A, C | Chỉ có ở bước 2 | **Thêm** | Đạt · ảnh 08 |
| 76 | Màn TGĐ duyệt (thẻ yêu cầu, "Duyệt cả n", Duyệt / Không duyệt, câu trả lời có sẵn, "Đã quyết trong tuần") | C | Không | **Thêm** (D-230 n). Nằm trong Phê duyệt, không phải bước 2–4 | Đạt · ảnh 34 |
| 77 | Phiếu chia suất bếp (dòng riêng nền cam) | C | Không | **Thêm** ở màn bếp (D-230 x). Không thuộc bước 2–4 | Đạt · ảnh 35 |

### Bước 4 – Duyệt kế hoạch

Bước 4 giữ thiết kế A (D-228 f), chỉ thêm **[w1] … [w4]** của D-230 (w).

| # | Phần tử | A / B / C | Code hiện tại | Kết luận | Đóng (KHT-FIX-3) |
|---|---|---|---|---|---|
| 78 | Dải tiến độ Kinh doanh trình › COO › TGĐ | A, C | Chỉ có chữ trong hộp Trình (week-plan.js:305) | **Thêm** | Đạt · ảnh 11 |
| 79 | Thực đơn chưa công bố: bảng số suất tạm tính, bữa × ngày | A | Chỉ có thông báo + ô Suất (week-plan.js:273, 278) | **Thêm** (D-228 f) | Đạt · ảnh 23 |
| 80 | Thông báo "Thực đơn có sửa sau khi duyệt bước 1" | A | Nằm trong bảng thay đổi, loại "Thực đơn" (WeekPlanService.cs:223) | **Giữ** code | Đạt, giữ nguyên |
| 81 | Khung "Thay đổi so với bản đã duyệt (n)" | A | week-plan.js:281-284 | **Giữ** | Đạt · ảnh 25 |
| 82 | Bảng thay đổi Loại · Ở đâu · Trước · Sau | A (tối đa 12 dòng) | Đủ cột, không giới hạn dòng (week-plan.js:288-291) | **Giữ**. Giới hạn 12 dòng để tùy chọn | Đạt · ảnh 25 |
| 83 | Đổi món nêu rõ lựa chọn nào | D-229 n | Có (WeekPlanService.cs:122, 200 – NLC-6) | **Giữ** | Đạt, giữ nguyên |
| 84 | Dòng "Lãi a → b · FC a → b · Suất a → b" | A | Chưa có | **Thêm** | Đạt · ảnh 25, 38 |
| 85 | Thẻ Tổng suất + so tuần trước | A, C | "Suất cả tuần", không so (week-plan.js:273) | **Đổi**: thêm so tuần trước | Đạt · ảnh 11 |
| 86 | Thẻ Doanh thu + so tuần trước | A, C | Không so (week-plan.js:274) | **Đổi**. Chỉ hiện cho người có quyền xem tiền (D-228 l) | Đạt · ảnh 11 |
| 87 | Thẻ Nguyên liệu + so tuần trước | A, C | week-plan.js:275 | **Đổi** | Đạt · ảnh 11 |
| 88 | **[w2]** "gồm ± x tr yêu cầu đặc biệt" trong thẻ Nguyên liệu | C | Chưa có | **Thêm** | Đạt · ảnh 21 |
| 89 | Thẻ FC cả tuần riêng (ngưỡng 65 %, so tuần trước) | A, C | FC gộp trong nhãn thẻ Nguyên liệu | **Thêm**. Thành 5 thẻ, thẻ thứ 5 xuống hàng (CLAUDE 4.5 mục 2) | Đạt · ảnh 11 |
| 90 | Thẻ Lãi sau nguyên liệu + so tuần trước | A, C | Không so (week-plan.js:276) | **Đổi** | Đạt · ảnh 11 |
| 91 | "Khách đã chốt n % số suất. Tiền chưa gồm n suất chưa có món." | A, C | "x/y điểm đã chốt" | **Thêm** | Đạt · ảnh 11 |
| 92 | Tab Tổng hợp · Theo khách · Theo menu · Nguyên liệu · Lịch sử duyệt | A, C | `T4` (week-plan.js:17) | **Giữ** | Đạt · ảnh 11 |
| 93 | **[w1]** Tab "Yêu cầu đặc biệt n", đứng trước Lịch sử duyệt | C | Chưa có | **Thêm** | Đạt · ảnh 20 |
| 94 | Nội dung tab Yêu cầu đặc biệt (Điểm · Yêu cầu · Chi phí · FC a → b · Lý do · Kết quả; câu khi trống) | C | Chưa có | **Thêm** (w1). Nhãn kết quả ghi "TGĐ đã duyệt", không ghi "Đã duyệt" (D-230 v) | Đạt · ảnh 20 |
| 95 | Biểu đồ doanh thu và nguyên liệu từng ngày, nhãn FC | A, C | Chưa có | **Thêm** bằng `UI.chart` | Đạt · ảnh 11 |
| 96 | Cần chú ý: "n suất chưa có món" | A | Có 4 loại câu (WeekPlanService.cs:687-708), chưa có câu này | **Thêm** | Đạt · ảnh 13 |
| 97 | Cần chú ý: các chỗ FC vượt (tối đa 4 + "Còn n mục") | A, C | Chỉ có câu FC bình quân | **Thêm** | Đạt · ảnh 11 |
| 98 | **[w4a]** Số gam cạnh món trong Cần chú ý | C | Chưa có | **Thêm** | Đạt · ảnh 21 |
| 99 | **[w4b]** "n yêu cầu đặc biệt chưa quyết, đang tính theo chuẩn [Xem]" | C | Chưa có | **Thêm** (D-230 o, q) | Đạt · ảnh 36 |
| 100 | Các câu cảnh báo đang có | – | WeekPlanService.cs:687-708 | **Giữ** | Đạt · ảnh 11 |
| 101 | Bảng Kế hoạch cả tuần (dòng bữa, các menu, Tổng suất, DT, NL, FC, Lãi; 7 ngày + Cả tuần) | A, C | Chưa có | **Thêm** | Đạt · ảnh 11 |
| 102 | **[w3]** Dòng riêng cho định lượng khác chuẩn ("Cá kho 350 g · n") | C | Chưa có | **Thêm** | Đạt · ảnh 21 |
| 103 | Ô nhân công và chi phí chung mỗi suất | A, C | "Chi phí khác mỗi suất (thử tính, không lưu)" (week-plan.js:247, 279) | **Giữ** + đổi chữ theo A + thêm dòng lãi theo ngày | Đạt · ảnh 11 |
| 104 | Hộp xem menu (món · định lượng · giá thành) | A | Chưa có | **Thêm** | Đạt · ảnh 14 |
| 105 | Hộp chi tiết ô | A | Chưa có | **Thêm**. Nhãn chốt dùng chữ D-230 (v) | Đạt · ảnh 15 |
| 106 | Tab Theo khách hàng | A: bảng riêng | Nhúng tab cũ "Giá vốn & biên" (menu-week.js:499-517) | **Giữ** nhúng, theo lời D-228 m. Phần lệch với A ghi lại để anh xem | Đạt · ảnh 17 |
| 107 | Tab Theo menu | A, C | Hiện **cùng nội dung** với #106 (week-plan.js:385) | **Đổi**: mỗi tab chỉ hiện phần của nó | Đạt · ảnh 18 |
| 108 | Tab Nguyên liệu | A, C | Nhúng tab NL của Đăng ký suất tuần (week-plan.js:256, 386; material-gap.js) | **Giữ** (D-228 m). Lượng sống tính theo định lượng đã duyệt (D-230 b, r) là việc của DLM / YCD | Đạt · ảnh 19 |
| 109 | Tab Lịch sử duyệt | A, C | week-plan.js:293-297; WeekPlanService.cs:735-758 | **Giữ** + ghi thêm quyết định yêu cầu đặc biệt | Đạt · ảnh 22 |
| 110 | Nút Trình duyệt / Trình lại, nút mờ kèm lý do | A | week-plan.js:259-266 | **Giữ** | Đạt · ảnh 28 |
| 111 | Hộp Trình duyệt (cảnh báo + "Tôi đã xem" + ghi chú) | – | week-plan.js:302-311 | **Giữ** | Đạt · ảnh 28 |
| 112 | Nút Rút lại để sửa | A | week-plan.js:264, 312 | **Giữ** | Đạt · ảnh 26 |
| 113 | Nút "Điều chỉnh kế hoạch" | A | Không có; sửa thẳng thì máy chủ tự chuyển "Đang điều chỉnh" (WeekPlanService.cs:328) | **Bỏ** (D-228 h: không có bản nháp riêng) | Không làm: D-228 (h) |
| 114 | Nút Duyệt / Trả lại | A, C | week-plan.js:261 | **Giữ** | Đạt · ảnh 29 |
| 115 | Câu tóm tắt trong hộp Duyệt | A | Chưa có | **Thêm** | Đạt · ảnh 29 |
| 116 | Ô tích "Tôi đã xem …" | A, C | week-plan.js:317 | **Giữ**. Nội dung lấy thêm từ #96–#99 | Đạt · ảnh 29 |
| 117 | Hộp Duyệt: "Còn n yêu cầu đặc biệt chưa quyết …" (không chặn duyệt) | C | Chưa có | **Thêm** (D-230 o, q) | Đạt · ảnh 36 |
| 118 | Hộp Trả lại: lý do bắt buộc | A, C | week-plan.js:318, 325 | **Giữ** | Đạt · ảnh 30 |
| 119 | Yêu cầu TGĐ đã duyệt không bắt kế hoạch trình lại | D-230 q | `Diff` chưa phân biệt (WeekPlanService.cs:223-241) | **Thêm** ở máy chủ | Đạt · ảnh 37 |
| 120 | Dòng khóa "🔒 lý do" | – | week-plan.js:271 | **Giữ** | Đạt · ảnh 23 |

### Tóm tắt phần lệch

**Bỏ (8 phần tử, đã ghi lý do):** #2, #4 (nhãn "bản n"), #14, #31 (bấm nhãn để đổi), #44, #54, #60 (danh sách đủ món của A), #113.

**Giữ code dù lệch mockup A, vì lời D-228 m thắng:** #106, #108. #107 giữ cách nhúng nhưng phải tách nội dung hai tab.

**Chờ anh xem (cũ):** #5, #8, #20, #35 – đã đóng theo mockup chỉ định ở mục 3 của `KHT_FIX_3.md`: không làm nút "Tiếp" (#5) và dòng menu phụ dưới tên điểm (#35), giữ tên "Duyệt kế hoạch" (#8), giữ ô lọc Bữa (#20).

**D-230 (v) – chữ của hai loại nhãn:**
- Khách chốt suất: "Khách đã chốt suất" / "Khách chưa chốt suất".
- Yêu cầu đặc biệt: "Chờ TGĐ duyệt" / "TGĐ đã duyệt" / "TGĐ không duyệt".
- Không dùng chữ "Đã duyệt" đứng một mình, kể cả nơi mockup C có ghi.
- Nhãn "Đã xác nhận" ở bước 2 (D-169) là trạng thái khác, giữ nguyên.

## 2. Mọi đường ghi `OrderLine.MenuOptionNo`

Rà ngày 27/12/2026 trên commit 9bb9cd9c.

YCD-1 phải chặn **mọi** đường dưới đây khi tuần nhiều lựa chọn ghi lựa chọn ≥ 2 cho bữa Trưa hoặc Tối. Trường hợp đó thành yêu cầu chờ Tổng giám đốc duyệt (D-230). Bữa Sáng và Đêm dùng ngay.

| # | Điểm vào (màn / kênh) | Hàm ghi | Tệp:dòng | Ghi gì | YCD-1 cần |
|---|---|---|---|---|---|
| W1 | Đăng ký suất tuần: lưu ô, Lưu nháp, Xác nhận (`Order/SaveWeek`, `SaveWeekManual`) | `SaveWeek` → `SaveWeekDayAsync` → `BuildNewLineAsync` / `Create` | OrderService.Week.cs:302, 418, 436, 558–560 | Số lựa chọn của ô | Kiểm ở `SaveWeek`, cửa chung của W2 – W9 |
| W2 | Nhập tổng bữa / ngày (`Order/SaveWeekTotals`) | `SaveWeekTotals` → `MealTotalToCells` | OrderService.WeekSend.cs:324–376, 386–418 | Giữ lựa chọn đang có | Qua W1 |
| W3 | Khách trả lời số (bot / web, `ReplyWeek`) | `ReplyWeek` → `SaveWeek` | OrderService.WeekSend.cs:186–279 | Giữ lựa chọn đang có | Qua W1 |
| W4 | Gửi khách / xác nhận thay: điền số gợi ý cho ngày trống | `FillEmptyDaysAsync` → `SaveWeek` | OrderService.WeekSend.cs:35–48 (gọi từ :85 và WeekOverview.cs:304) | Lựa chọn của dòng tuần | Qua W1 |
| W5 | Nhập phiếu Excel một điểm (`Order/ImportWeekSlip`) | `ImportWeekSlip` → `SaveWeek` | OrderService.Week.cs:823–924 | Lựa chọn theo cột phiếu | Tổng vào menu chính; phần menu phụ thành yêu cầu chờ duyệt, báo rõ cho người nhập |
| W6 | Nhập nhiều phiếu Excel (`Order/ImportWeekSlips`) | `ImportWeekSlips` → `SaveWeek` | OrderService.WeekOverview.cs:473–538 | Như W5 | Như W5 |
| W7 | Thêm menu / sửa ô menu ở trang điểm giao (`Order/SaveWeekSet`) | `SaveWeekSet` → `SaveWeek` | OrderService.MenuSet.cs:87–228 | Lựa chọn 2 – 5 hoặc menu riêng 6 – 9 | Trưa / Tối ≥ 2 thành yêu cầu |
| W8 | Lấy menu riêng tuần trước (`Order/CopyPreviousSets`, `WeekPlan/CopyAllSets`) | `CopyPreviousSets` → `SaveWeek` | OrderService.MenuSet.cs:260–373 | Menu riêng 6 – 9 | Menu riêng Trưa / Tối thành yêu cầu |
| W9 | Hộp Đổi menu, Đổi cả khách, Hoàn tác (`Order/ApplyChangeMenu`, `UndoChangeMenu`) | `ApplyChangeMenu` → `SubmitChangeMenuAsync` → **[chỗ chèn YCD-1]** → `ApplyMenuChangePlanAsync` → `WriteMenuTargetsAsync` → `SaveWeek` | OrderService.MenuChange.cs:539, 616, 693–760 | Lựa chọn tuần / menu riêng | Phần gửi và phần áp đã tách ở NLC-4; chèn bước duyệt vào giữa |
| W10 | Đơn theo ngày: tạo đơn (`Order/Insert`), đơn phát sinh (`CreateExtra`) | `CreateCoreAsync` → `BuildOrderAsync` | OrderService.cs:370–379, 422–529; OrderService.Day.cs:329 | Lựa chọn của dòng gửi lên | Kiểm ở `BuildOrderAsync` |
| W11 | Sửa đơn sau giờ chốt: xin (`Order/RequestChange`, trợ lý `AgentCommands.Customer.cs:141`, `.Ops.cs:352`) và áp khi duyệt (`ApplyChangeAfterCutoffAsync`) | `BuildNewLineAsync` | OrderService.cs:1243–1283, 1292–1329, 1394–1411 | Lựa chọn của dòng | Giữ cách duyệt riêng (D-228). Không áp lựa chọn Trưa / Tối mới khi yêu cầu chưa được duyệt |
| W12 | Ngày quá giờ chốt trong lượt xác nhận tuần | `RequestAfterCutoffDaysAsync` → `Create` | OrderService.WeekLate.cs:16–44 | Lựa chọn của dòng tuần | Như W11 |
| W13 | Bỏ một lựa chọn ở Thực đơn tuần (`Menu/RemoveOption`) | `RemoveOption` | MenuService.Options.cs:409–463 | Đưa suất về lựa chọn **1** | Giữ (về menu chính không cần duyệt) |
| W14 | Suất bù phản ánh (`CustomerComplaint/CreateCompensationOrder`) | `CreateCompensationOrder` | CustomerComplaintService.Compensation.cs:25–86 | Chép lựa chọn của dòng gốc | Giữ (đơn bù, không đổi menu) |

**Chỉ đọc hoặc chép trong bộ nhớ, không ghi DB:**
- MaterialRequirementService.Impact.cs:97
- OrderReconciliationService.cs:631
- OrderReconciliationService.Board.cs:113
- OrderService.cs:1206 (xem chi tiết)
- OrderService.Week.cs:132 (dựng bảng)

**Kết luận cho YCD-1:** đặt một hàm kiểm chung ở máy chủ và gọi ở 3 chỗ:
1. `SaveWeek` – phủ W1 – W9.
2. `BuildOrderAsync` – phủ W10.
3. Bước áp sau giờ chốt – phủ W11, W12.

Nhờ vậy quy tắc được kiểm ở máy chủ cho mọi đường nhập, kể cả Excel và API (D-230 s).

## 3. Chờ anh chốt (đề xuất của em)

| # | Vấn đề | Đề xuất (em chọn) | Phương án khác |
|---|---|---|---|
| #8 | Tên bước 4: D-228 b ghi "Trình duyệt"; mockup B, C và code ghi "Duyệt kế hoạch" | Giữ "Duyệt kế hoạch", vì hai mockup anh duyệt sau đều dùng tên này | Đổi về "Trình duyệt" đúng chữ D-228 b |
| #20 | Tab bữa ở bước 2 (chỉ mockup B có) | Giữ ô lọc Bữa, vì D-229 g không bắt | Thêm tab bữa như B (sửa nhiều ở `orderweek.js`) |
| #35 | Dòng "Menu phụ 1: T2 đến T6" dưới tên điểm (mockup B) | Giữ nhãn "Có đổi menu" + chữ rê chuột | Thêm dòng nhỏ như B |
| #5 | Nút "Tiếp: <bước sau>" (mockup A) | Chưa làm; thanh 4 bước đã bấm được | Thêm nút |
