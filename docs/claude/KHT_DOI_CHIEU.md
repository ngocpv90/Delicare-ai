# KHT-0 – Bảng đối chiếu chức năng hai màn cũ → Kế hoạch tuần (D-228)

Bảng này kê **mọi** chức năng đang có của hai màn cũ **Thực đơn tuần** (`#/menu-menu`) và **Đăng ký suất tuần** (`#/crm-order-week`), cùng API máy chủ, việc tự động, thông báo và liên kết trỏ tới hai màn. Mỗi dòng ghi chỗ của nó trên màn mới **Kế hoạch tuần** (4 bước) để kiểm không mất chức năng khi gộp khung.
Quy ước cột "Ở Kế hoạch tuần": **B1** = bước 1 nhúng nguyên màn Thực đơn tuần · **B2** = bước 2 nhúng nguyên màn Đăng ký suất tuần · **B3** = "Khách hàng và món ăn" · **B4** = "Trình duyệt" (Tổng hợp · Theo khách hàng · Theo menu · Nguyên liệu · Lịch sử duyệt) · **Giữ riêng** = vẫn ở màn cũ / màn khác · **Giữ, máy chủ** = job / thông báo không đổi. Đường dẫn file tính từ gốc repo; FE = `app-delicare-client/src/assets/delicare/js/`.
Mã nguồn chụp tại nhánh `feat/KHT` (tách từ `feat/MKT`), ngày 26/12/2026. Cột "Kết quả" để trống ("chưa thử") – điền khi chạy nghiệm thu KHT-7.

---

## A. Thực đơn tuần (`menu-menu`) – FE `modules/menu-week.js` (+ `modules/menu.js:228`)

### A.1 Danh sách các tuần (không có `?week=`)

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| A1 | Vào màn: chế độ dữ liệu thật → `APP.menuWeekSet` (`menu.js:228-229`); chế độ demo → lịch cũ theo `Store.rows('Menu')` (`menu.js:230+`) | tham số | B1 (chỉ chế độ thật) | Mở B1 khi `Store.isLive` → thấy danh sách tuần | chưa thử |
| A2 | Không có `?week=` → danh sách tuần; có `?week=yyyy-MM-dd` → mở thẳng chi tiết tuần (`menu-week.js:157-160`) | tham số | B1 | Mở `?week=` một thứ Hai → vào chi tiết; bỏ `week` → danh sách | chưa thử |
| A3 | Nút đầu trang **Lập thực đơn** (quyền Thêm) → hộp Lập thực đơn (`menu-week.js:81,87`) | nút | B1 | Tài khoản có Thêm thấy nút; không có Thêm thì ẩn | chưa thử |
| A4 | Hàng chip tuần nóng (`listChip`): "Tuần sau dd/MM: nháp · còn n ô", chip cam khi Chờ duyệt, bấm → mở tuần (`menu-week.js:80,84`) | nút | B1 | Có tuần sau Nháp → chip hiện, bấm mở đúng tuần | chưa thử |
| A5 | Tải 2 nhịp: 20 tuần đầu (`Menu/GetWeeks PageSize=20`) rồi đủ 500 ở nền, dòng "Đang tải thêm n tuần… / Đang cập nhật số mới nhất…" (`menu-week.js:50-74,137-142`) | API | B1 | Danh sách hiện ngay, sau đó đủ số; quay lại danh sách làm mới nền | chưa thử |
| A6 | Tab danh sách: **Tất cả · Đang lập · Đang áp dụng · Đã qua** (số từ máy chủ khi đang tải dở) (`menu-week.js:108-112`) | tab | B1 | Số trên tab khớp số dòng khi lọc | chưa thử |
| A7 | Ô tìm "Tìm tuần có menu / món (vd Cá kho tộ) hoặc ngày" – tìm không dấu theo ngày, "tuần n", tên menu, tên món (`menu-week.js:116,120`) | lọc | B1 | Gõ tên món → chỉ còn tuần có món | chưa thử |
| A8 | Cột **Khớp tìm** chỉ hiện khi đang tìm (ô đầu tiên khớp "T3 Trưa: …") (`menu-week.js:41-46,106,144-152`) | lọc | B1 | Gõ tìm → cột hiện; xóa tìm (✕ / Xóa lọc) → cột mất | chưa thử |
| A9 | Bộ lọc **Năm** · **Trạng thái** (Nháp, Chờ duyệt, Bị trả lại, Đã duyệt, Đã công bố, Đã qua, Hết hiệu lực) · **Kiểu lập** (Theo menu / Chọn từng món) (`menu-week.js:117-119`) | lọc | B1 | Chọn từng lọc → số dòng đúng | chưa thử |
| A10 | Cột: Tuần (mã menu) · Kiểu lập · Trạng thái (+ Tuần này / Tuần sau) · Ô đã chọn n/28 (+ lặp n ô) · Cảnh báo · FC TB · Menu thêm theo khách (n điểm giao) · Đổi món · Suất đã đặt · Duyệt (người, ngày) · Tạo / cập nhật; mặc định sắp theo ngày tạo sớm nhất (`menu-week.js:92-105,115`) | lọc | B1 | Đối chiếu một tuần với chi tiết | chưa thử |
| A11 | Bấm dòng / nút 👁 **Mở tuần** → `#/menu-menu?week=` (nhớ vị trí danh sách `APP.D360.rememberList`) (`menu-week.js:75,122,126,130`) | nút | B1 (phải đổi đường dẫn sang màn Kế hoạch tuần) | Bấm dòng → vào chi tiết, ‹ Danh sách về đúng trang | chưa thử |
| A12 | Nút dòng ⬇ **Xuất Excel tuần (mã menu)** → `Menu/GetWeekTemplate` (`menu-week.js:123,131`) | nút | B1 | Tải được tệp `ThucDon_Tuan_yyyyMMdd.xlsx` | chưa thử |
| A13 | Nút dòng 🖨 **In thực đơn gửi khách** (tuần Đã duyệt / Đã công bố / Đã qua / Hết hiệu lực) → `Menu/ExportForCustomer?id=menuId` (`menu-week.js:124,132`) | nút | B1 + B4 (Tổng hợp) | Tuần đã công bố → tải tệp thực đơn gửi khách | chưa thử |
| A14 | Nút dòng ✓ **Đối chiếu với suất đã phục vụ** (tuần đã qua / tuần này, có quyền `crm-reconciliation`) → `#/crm-reconciliation?end=` (`menu-week.js:113,125,133`) | liên kết | B1 | Tài khoản có quyền Đối soát thấy nút, bấm mở đúng ngày cuối tuần | chưa thử |
| A15 | Danh sách nhớ trang / tab / lọc khi quay lại từ chi tiết (bảng chung `UI.table … navKey:'menu-menu'`) (`menu-week.js:115`) | tham số | B1 | Lọc trang 2 → mở tuần → ‹ Danh sách → vẫn trang 2 | chưa thử |

### A.2 Hộp "Lập thực đơn"

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| A16 | Chọn tuần bằng `UI.weekPick` (năm ‹ › · tháng / Cả năm · ô tuần ISO kể cả tuần 53; tuần đã qua khóa; tuần đã có nền xanh → bấm là mở) (`menu-week.js:682-692`) | nút | B1 | Bấm tuần đã có → đóng hộp, mở tuần | chưa thử |
| A17 | Báo "Tuần đang chạy: hôm nay và các ngày đã qua bị khóa" khi chọn tuần này (`menu-week.js:696`) | thông báo | B1 | Chọn tuần hiện tại → thấy dải cảnh báo | chưa thử |
| A18 | 4 cách lập: **Gợi ý cả tuần từ Menu món ăn** (SUGGEST) · **Khung trống theo menu** (BLANK) · **Nhân bản tuần khác** (COPY, chọn tuần nguồn không phải Nháp, 40 tuần gần nhất) · **Tự chọn từng món** (DISH) (`menu-week.js:694-701`) | nút | B1 | Mỗi cách tạo được tuần đúng kiểu | chưa thử |
| A19 | Nút **Tạo tuần dd/MM** → `Menu/CreateWeek` (form `WeekStart, Mode, SourceId`) rồi mở tuần (`menu-week.js:703-711`) | API | B1 | Tạo xong mở chi tiết, toast "Đã tạo bản nháp" | chưa thử |

### A.3 Chi tiết tuần – đầu trang, dải trạng thái, thông báo

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| A20 | **‹ Danh sách** + **‹ n / N ›** theo danh sách tuần đang lọc (`APP.D360.navOf('menu-menu')`) (`menu-week.js:231-238`) | nút | B1 (thay bằng chọn tuần chung của Kế hoạch tuần – phải giữ được) | Mở từ danh sách → có ‹ n/N ›; mở thẳng link → chỉ ‹ Danh sách | chưa thử |
| A21 | Đổi tuần **‹ ›** và **Về tuần sau** (mặc định tuần sau) (`menu-week.js:163,167,243,249`) | nút | B1 (đồng bộ với tuần của Kế hoạch tuần) | ‹ › đổi tuần, nhãn "tuần sau" | chưa thử |
| A22 | Nhãn trạng thái + mã menu cạnh tuần (`menu-week.js:244`) | thông báo | B1 | Nhãn đúng màu theo trạng thái | chưa thử |
| A23 | Nút **Lập thực đơn** khi tuần chưa có (`weekState NONE`, có Thêm, chưa qua) (`menu-week.js:177,508`) | nút | B1 | Tuần trống → nút mở hộp A16 với tuần đang xem | chưa thử |
| A24 | Nút **Gửi duyệt** / **Gửi duyệt lại** (Nháp / Bị trả lại, có Sửa, `editable`) → hộp "đã xem" (`menu-week.js:178-179,512`) | nút | B1 | Nháp → thấy nút; gửi xong khóa sửa | chưa thử |
| A25 | Nút **Hệ thống gợi ý menu / món** (Nháp) → hộp gợi ý (`menu-week.js:180,509`) | nút | B1 | Xem A51 | chưa thử |
| A26 | Nút **Đổi kiểu lập** (Nháp) → xác nhận xóa món ngày chưa khóa → `Menu/ChangeWeekMode` (`menu-week.js:181,510,675-679`) | nút | B1 | Đổi kiểu → lưới đổi sang kiểu kia | chưa thử |
| A27 | Nút **Duyệt & công bố** (Chờ duyệt, `Store.canApprove('menu-menu')`); khóa kèm lý do khi thiếu công thức khóa hoặc `actorCanApprove=false` (người lập tự duyệt / CEO duyệt thay trước 15:00 thứ Sáu) (`menu-week.js:183-185,513`) | nút | B1 + B4 (nút Trình duyệt) | COO thấy nút; người lập (không phải admin) thấy nút khóa + lý do | chưa thử |
| A28 | Nút **Trả lại…** (lý do bắt buộc) → `Menu/ReturnWeek` (`menu-week.js:186,515`) | nút | B1 + B4 | Trả lại không lý do → không cho; có lý do → Bị trả lại | chưa thử |
| A29 | Nút **Rút lại để sửa** (Chờ duyệt, có Sửa) → `Menu/RecallWeek` (`menu-week.js:188,514`) | nút | B1 + B4 | Rút lại → Nháp, thẻ duyệt COO mất | chưa thử |
| A30 | Nút **Mở Đăng ký suất tuần** (Đã công bố, có quyền `crm-order-week`) → `#/crm-order-week?week=` (`menu-week.js:189,516`) | liên kết | B1 → chuyển sang B2 cùng tuần | Bấm → sang bước 2 đúng tuần | chưa thử |
| A31 | Nút **Xuất thực đơn tuần (Excel)** → `Menu/GetWeekTemplate` (`menu-week.js:190,517`) | nút | B1 | Tải tệp | chưa thử |
| A32 | Nút **Nhập từ Excel (theo mã menu)** (kiểu Theo menu, Nháp, có Sửa) → chọn tệp → xem trước → ghi (`menu-week.js:191,518,717-727`) | nút | B1 | Xem A55 | chưa thử |
| A33 | Nút **Xóa trắng tuần** (Nháp, có Sửa) → xác nhận → `Menu/ClearWeek` (`menu-week.js:192,511`) | nút | B1 | Xóa → ô ngày chưa khóa trống | chưa thử |
| A34 | Nút **In thực đơn gửi khách** (Đã duyệt / Đã công bố) → `Menu/ExportForCustomer` (`menu-week.js:193,519`) | nút | B1 + B4 | Tải tệp | chưa thử |
| A35 | Nút **Mở Menu món ăn** (quyền `menu-set`) → `#/menu-set` (`menu-week.js:194,520`) | liên kết | B1 (Menu món ăn giữ riêng) | Bấm → màn Menu món ăn | chưa thử |
| A36 | Tối đa 3 nút đầu trang, còn lại vào ⋯ (`respHead`, D-172) – thứ tự = ưu tiên (`menu-week.js:176`) | nút | B1 | ≤ 3 nút + ⋯ ở 1440 và 390 | chưa thử |
| A37 | Dải bước **Nháp › Chờ COO duyệt › Đã công bố** · "Hạn duyệt T5 dd/MM" · nhãn kiểu lập · "n cảnh báo" · "n món chưa có công thức khóa" · FC TB / mục tiêu · "Người lập · COO duyệt" (`menu-week.js:198-209`) | thông báo | B1 + B4 (Tổng hợp) | Số khớp lưới | chưa thử |
| A38 | Thông báo đỏ **Cần xem ngay** (bữa có suất mà Không phục vụ / chưa có món – `listAttention`) (`menu-week.js:214`) | thông báo | B1 + B4 | Tạo đơn cho bữa Không phục vụ → thấy dải đỏ | chưa thử |
| A39 | Thông báo: tuần đang chạy khóa hôm nay + ngày đã qua (`menu-week.js:215`); lý do không duyệt được (`:216`); Đã gửi lúc… / ghi chú / FC vượt (`:217`); COO trả lại + lý do (`:218`); tuần đã qua chỉ xem (`:220`); đang áp dụng – đổi món qua tab Đổi món (`:221`); đã công bố – khách đăng ký theo menu mặc định (`:222`); có n ô lặp menu + link Menu món ăn (`:223`); bữa > `MaxSetsPerMeal` menu gồm menu thêm (`:225`); `lockNote` (`:226`) | thông báo | B1 (phần duyệt lặp lại ở B4) | Dựng từng trạng thái, thấy đúng câu | chưa thử |
| A40 | Tab chi tiết tuần: **Lịch tuần · Menu thêm theo khách (số) · Giá vốn & biên · Đổi món · Lịch sử**; tab ghi vào hash `&tab=` bằng `history.replaceState` (`menu-week.js:22,246,250`) | tab | B1 (Lịch tuần, Đổi món, Lịch sử) · B3 (Menu thêm theo khách) · B4 (Giá vốn & biên) | Đổi tab → hash đổi `tab=`; mở link có `tab=` → đúng tab | chưa thử |
| A41 | Tuần chưa có thực đơn → ô trống "Bấm Lập thực đơn – …" (`menu-week.js:255`) | thông báo | B1 | Tuần trống | chưa thử |

### A.4 Tab Lịch tuần – kiểu "Theo menu" (28 ô)

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| A42 | Thanh cảnh báo có lọc: **Bữa chưa có món · Món còn trống · Không phục vụ · Món trùng trong tuần · Bữa vượt FC n% · Thiếu công thức** – bấm lọc, ô khác mờ (`menu-week.js:524-537,286`) | lọc | B1 | Bấm "Bữa vượt FC" → chỉ ô vượt sáng | chưa thử |
| A43 | Lưới 7 ngày × 4 bữa (trần giá theo bữa / "chưa đặt giá chuẩn"); ô: tên menu · 3 món · giá · FC · nhãn lặp / món chính trùng / dùng tuần trước / thiếu công thức / đã đổi món / chờ duyệt đổi / chờ duyệt đổi menu / đã đổi menu · "+n menu thêm theo khách" (`menu-week.js:265-297`) | nút | B1 | So ô với `Menu/GetWeek` | chưa thử |
| A44 | ≤ 760 px: thẻ theo ngày (`menu-week.js:297`) | nút | B1 | Ảnh 390 | chưa thử |
| A45 | Bấm ô (Nháp, ngày chưa khóa) → hộp **Chọn menu** (menu gắn bữa, xếp lâu chưa dùng; vượt trần / đã dùng bữa khác trong ngày khóa; nhãn đã dùng / dùng tuần trước; tìm) → `Menu/GetCellSets` + `Menu/SetCell`; nút **Bỏ menu của ô** (`menu-week.js:306-329`) | nút | B1 | Chọn menu → ô đổi, FC tính lại | chưa thử |
| A46 | Liên kết **Không phục vụ / Phục vụ lại** dưới ô (Nháp, ngày chưa khóa); bữa có món → xác nhận bỏ món → `Menu/SetNoServe` (`menu-week.js:541-550,301`) | nút | B1 | Đặt Không phục vụ → ô xám, B2 khóa nhập suất bữa đó | chưa thử |
| A47 | Bấm ô (đã gửi / đã công bố / chỉ xem) → hộp xem món + công thức (đã khóa / chưa khóa), ghi chú đổi menu, "+n menu thêm theo khách" (`menu-week.js:332-344`) | nút | B1 | Bấm ô tuần đã công bố → thấy bảng món | chưa thử |
| A48 | Trong hộp xem (sau công bố, có Thêm, ngày chưa khóa): **Đổi món** từng món → hộp Đổi món ngày này: gợi ý món (`Menu/SuggestDish`), tìm, lý do bắt buộc (Thiếu nguyên liệu / Giá tăng / NCC giao lỗi / Chất lượng / Khác), ghi chú, xem ảnh hưởng (`MenuChangeRequest/GetCellPreview`: số khách / suất / đơn, FC, tự duyệt hay cần COO, phiếu mua đã gom NL món cũ) → `MenuChangeRequest/CreateForCell` (`menu-week.js:341,392-425`) | nút | B1 | Đổi món → yêu cầu tạo, tự duyệt hoặc chờ COO | chưa thử |
| A49 | **Đổi cả menu** của bữa (kiểu Theo menu, chưa có yêu cầu chờ) → chọn menu khác (`GetCellSets`), lý do, ghi chú, ảnh hưởng (`GetCellPreview RequestedSetId`) → `CreateForCell requestedSetId` (`menu-week.js:340,343,348-390`) | nút | B1 | Đổi menu bữa → nhãn "chờ duyệt đổi menu" | chưa thử |
| A50 | **+ Bổ sung món** vào bữa đã công bố (COO duyệt; sau giờ chốt 20:00 hôm trước → cảnh báo "Không kịp mua") → `SuggestDish` + `GetCellPreview AddDish` + `CreateForCell addDish` (`menu-week.js:340,342,428-461`) | nút | B1 | Bổ sung → yêu cầu chờ duyệt | chưa thử |

### A.5 Tab Lịch tuần – kiểu "Chọn từng món"

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| A51 | Lưới mỗi bữa một khối: dòng FC theo ngày / "Chưa có món" / Không phục vụ; dòng = nhóm món (đánh số 1, 2 cho Sáng / Đêm) (`menu-week.js:553-580`) | nút | B1 | Tuần kiểu MON hiển thị đủ khối | chưa thử |
| A52 | Nút **+** thêm dòng nhóm món (tối đa theo nhóm, chỉ ở giao diện `st.want`) · **−** bỏ dòng thêm (có món → xác nhận, xóa từng ngày bằng `Menu/SaveCell dishId=null`) (`menu-week.js:569-570,592-606`) | nút | B1 | + rồi − → dòng thêm mất, món bị xóa | chưa thử |
| A53 | Bấm ô (Nháp) → hộp chọn món (món chưa dùng trong tuần lên trước, nhãn "đã dùng T3 Trưa", FC cả bữa sau khi chọn, tìm, **Bỏ món**) → `Menu/SuggestDish Limit=80` + `Menu/SaveCell` (`menu-week.js:610-630`) | nút | B1 | Chọn món → ô đổi | chưa thử |
| A54 | Sau công bố: bấm ô có món → Đổi món (A48); ô trống → Bổ sung món (A50) (`menu-week.js:586-591`) | nút | B1 | Như A48 / A50 | chưa thử |

### A.6 Hộp thao tác chung

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| A55 | Hộp **Gửi COO duyệt / Duyệt & công bố**: thiếu công thức khóa → chặn, nêu tên món; liệt kê cảnh báo theo loại + "Có suất đặt nhưng không có món"; ô **Tôi đã xem (và chấp nhận) các cảnh báo trên** bắt buộc khi có cảnh báo; Gửi: ô ghi chú cho COO; Duyệt: hiện ghi chú người gửi → `Menu/SubmitWeek` / `Menu/ApprovePublish` (form `Id, Note, Seen=true`) (`menu-week.js:633-657`) | nút | B1 + B4 (Trình duyệt dùng lại đúng hộp này) | Có cảnh báo → nút khóa tới khi tích; duyệt xong "Đã duyệt và công bố" | chưa thử |
| A56 | Hộp **Hệ thống gợi ý**: **Chỉ điền ô trống** (mặc định) / **Gợi ý lại cả tuần** (trừ ngày khóa) + quy tắc → `Menu/SuggestWeek OnlyEmpty` (`menu-week.js:660-672`) | nút | B1 | Chỉ ô trống được điền | chưa thử |
| A57 | **Nhập từ Excel**: gửi `apply=false` xem trước (khớp n ô / lỗi n ô, bảng Bữa · Thứ · Trong tệp · Menu) → **Ghi n ô** `apply=true` → `Menu/ImportWeek` (multipart) (`menu-week.js:717-727`) | nút | B1 | Tệp mẫu A31 sửa rồi nhập → ô đổi | chưa thử |

### A.7 Các tab khác của chi tiết tuần

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| A58 | Tab **Menu thêm theo khách**: bảng Ngày · Bữa · Menu · Khách – điểm giao · Suất (từ `listExtra` của `Menu/GetWeek`), câu giải thích "không cần COO duyệt lại" (`menu-week.js:464-469`) | tab | **B3** (D-228: chuyển sang "Khách hàng và món ăn"; B1 giữ hoặc ẩn tab – phải còn một chỗ xem) | Thêm menu cho một khách ở B2/B3 → dòng hiện ở B3 | chưa thử |
| A59 | Tab **Giá vốn & biên**: 4 chỉ số gọn (Suất đặt · Doanh thu · Giá vốn NL · Biên/FC), bảng **Theo menu** và **Theo khách** → `Menu/GetWeekMargin` (đệm theo tuần `st.mg`) (`menu-week.js:470-486`) | tab | **B4** (Tổng hợp / Theo menu / Theo khách hàng) | Số B4 = số tab cũ cùng tuần | chưa thử |
| A60 | Tab **Đổi món** (chỉ sau công bố): bảng Số · Ngày ăn · Bữa ("Chưa rõ bữa") · Món cũ → mới · Phạm vi · Suất · Lý do · Trạng thái · Người duyệt → `MenuChangeRequest/GetWeekChanges` (`menu-week.js:487-496`) | tab | B1 | Tạo đổi món → dòng hiện | chưa thử |
| A61 | Tab **Lịch sử** (gửi / rút / trả / gợi ý / duyệt từ dấu `Menu.Note`): Lúc · Người · Việc · Ghi chú (`menu-week.js:497-501`; máy chủ `MenuService.WeekSet.cs:21-23,84`) | tab | B1 + B4 (Lịch sử duyệt) | Gửi → trả → gửi lại → duyệt: đủ 4 dòng | chưa thử |

---

## B. Đăng ký suất tuần (`crm-order-week`) – FE `modules/orderweek.js`

### B.1 Danh sách các tuần (không có `?week / ?loc / ?tab`)

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| B1 | Chế độ demo → thông báo "dùng dữ liệu API" (`orderweek.js:221`) | thông báo | B2 | Chỉ chế độ thật | chưa thử |
| B2 | Không có `week/loc/tab` → danh sách tuần (`orderweek.js:223`) | tham số | B2 | Mở trơn → danh sách | chưa thử |
| B3 | Nút **Lập tuần** (có Sửa) → hộp chọn tuần `UI.weekPick` (tuần đã có nền xanh → mở; "Chưa lưu gì cho tới khi sửa số hoặc gửi khách") (`orderweek.js:135,138,201-217`) | nút | B2 | Chọn tuần chưa có → mở trạng thái Chưa bắt đầu, DB không đổi | chưa thử |
| B4 | Không có Sửa → nút **Xem tuần sau** (`orderweek.js:135,137`) | nút | B2 | Tài khoản chỉ xem thấy nút | chưa thử |
| B5 | Nhãn đếm ngược "Chốt tuần sau: còn …" cạnh tiêu đề (`orderweek.js:139-140`) | thông báo | B2 | Trước thứ Sáu 20:00 thấy nhãn | chưa thử |
| B6 | Ô chọn **Khách phụ trách**: Mọi khách / Khách tôi phụ trách / KD: tên (lần đầu `Mine=true`; đổi → tải lại máy chủ `OwnerId`) (`orderweek.js:104,145-146,190`) | lọc | B2 | Đổi KD → số tuần đổi theo khách của KD đó | chưa thử |
| B7 | Tải 2 nhịp: 10 tuần (`Order/GetWeeks PageSize=10`, `BranchId`) rồi 500 ở nền (`orderweek.js:100-130,180-186`) | API | B2 | Hiện ngay, đủ sau | chưa thử |
| B8 | Tab **Tất cả · Đang lập (gồm Chưa bắt đầu) · Đã chốt · Đã qua** (`orderweek.js:159-162`) | tab | B2 | Số tab đúng | chưa thử |
| B9 | Ô tìm "Tìm khách, điểm giao, số tuần…" + cột **Khớp tìm** ("khách · n điểm giao · n suất") + lọc **Năm** (`orderweek.js:80-87,167-169,191-196`) | lọc | B2 | Gõ tên khách → cột Khớp tìm hiện | chưa thử |
| B10 | Cột: Tuần (Tuần này / Tuần sau) · Trạng thái (Chưa bắt đầu / Đang lập / Đã chốt / Đã qua) · Điểm giao (thanh tiến độ + n/N đã xác nhận) · Tổng suất (tiền, % so tuần trước, +n phát sinh) · Còn việc (nhãn) · Cập nhật gần nhất · Lập · Chốt tuần; mặc định cập nhật gần nhất trước, 10 dòng/trang (`orderweek.js:147-155,166`) | lọc | B2 | Đối chiếu một tuần | chưa thử |
| B11 | Bấm dòng / 👁 **Mở tuần** (`rememberList`) (`orderweek.js:131,171,173,176`) | nút | B2 (đường dẫn phải về Kế hoạch tuần) | Mở → chi tiết; ‹ Danh sách về đúng trang | chưa thử |
| B12 | ✓ **Đối soát suất ăn** (tuần qua / này, có quyền `crm-reconciliation`) (`orderweek.js:163,172,177`) | liên kết | B2 | Mở đối soát đúng ngày | chưa thử |

### B.2 Chi tiết tuần – đầu trang và nút

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| B13 | Tiêu đề "Tuần n · dd/MM – dd/MM/yyyy" + nhãn trạng thái tuần + nhãn chốt tuần ("Chốt tuần sau …" / "Đã chốt tuần · giờ") (`orderweek.js:248,252,401-407`) | thông báo | B2 | Nhãn đổi theo mốc thứ Sáu 20:00 | chưa thử |
| B14 | Nút chính đổi theo bước: **Gửi khách n điểm giao** → **Nhập số n điểm khách mới** → **Xem n điểm khách sửa số** → **Xem n điểm chờ khách** → "Đã xác nhận đủ cả tuần" (tắt) (`orderweek.js:306-325,408-410`) | nút | B2 | Mỗi trạng thái đúng nhãn; bấm "Xem…" mở tab tương ứng | chưa thử |
| B15 | Nút **Đơn hàng cả tuần** → `#/crm-order?mode=week&week=` (`orderweek.js:244,256`) | liên kết | B2 (Đơn hàng theo ngày giữ riêng) | Mở chế độ Tuần đúng tuần | chưa thử |
| B16 | Nút **Đơn hàng theo ngày** (tuần đã chốt / đã qua) → `#/crm-order?date=` (hôm nay nếu trong tuần, không thì thứ Hai) (`orderweek.js:243,255`) | liên kết | B2 (giữ riêng) | Mở đúng ngày | chưa thử |
| B17 | Nút **Tải phiếu gửi khách** → hộp chọn điểm (Chọn tất cả; chọn sẵn điểm đang tích hoặc Chưa gửi / Chờ khách) → mỗi điểm một tệp `Order/ExportWeekSlip`; thiếu quyền Xuất → khóa (`orderweek.js:245,259-284,300`) | nút | B2 | Tải 2 phiếu → toast "Đã tải 2 / 2" | chưa thử |
| B18 | Nút **Tải phiếu khách gửi lại** (nhiều tệp .xlsx/.xlsm) → `Order/ImportWeekSlips` → bảng kết quả (Đã lưu Nháp / Phiếu trống / Lỗi); thiếu Sửa hoặc Nhập → khóa (`orderweek.js:245,286-299`) | nút | B2 | Tải phiếu đã điền → số lưu Nháp | chưa thử |
| B19 | Nút **Đối soát suất ăn tuần này** (tuần đã qua) (`orderweek.js:246,257`) | liên kết | B2 | Tuần đã qua → nút | chưa thử |
| B20 | **‹ Danh sách** + **‹ n / N ›** tuần theo danh sách đang lọc (tự tải danh sách nếu chưa có) (`orderweek.js:367-375`) | nút | B2 (dùng chọn tuần chung) | Như A20 | chưa thử |
| B21 | Dải 4 chỉ số gọn: **Tổng suất · thành tiền** (+% so tuần trước) · **Lập · người** · **Cập nhật · người** (n người) · **Chốt tuần · thứ giờ** (còn n ngày) (`orderweek.js:377-392`) | thông báo | B2 + B4 (Tổng hợp) | Số khớp bảng | chưa thử |
| B22 | Thông báo: tuần đã qua (tự xác nhận n điểm, link Đối soát) · tuần Chưa bắt đầu (ô xám nghiêng = số gợi ý) · Đã chốt (sửa ở Đơn hàng theo ngày, cần duyệt) · có n suất phát sinh · tài khoản chỉ xem (`orderweek.js:393-399`) | thông báo | B2 | Dựng từng trạng thái | chưa thử |
| B23 | Dải **Hoàn tác** đổi menu cả khách (≤ 3 lần gần nhất chưa hoàn tác, có Sửa) → xác nhận → `Order/UndoChangeMenu` (`orderweek.js:971-985`) | nút | B2 + **B3** | Đổi menu cả khách → dải hiện → Hoàn tác trả lại số cũ | chưa thử |

### B.3 Chi tiết tuần – tab, bộ lọc, ma trận

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| B24 | Tab việc: **Chưa có số** (chỉ hiện khi có) · **Chưa gửi** · **Khách sửa số** · **Chờ khách** · **Đã xác nhận** · **Tất cả**, số theo lọc, tô cam khi > 0; tuần đã qua bỏ tab (`orderweek.js:26-27,581-585`) | tab | B2 | Số tab = số điểm theo trạng thái | chưa thử |
| B25 | Tab **Nguyên liệu** (+ số thiếu) – `APP.materialGap.table` (`PurchasePlan/GetMaterialShortage`) và dải "Thiếu n nguyên liệu" ở các tab khác, nút **Xem nguyên liệu** / **Lập phiếu mua** → `#/scm-purchase?view=new&src=week&from&to&cells=` (`orderweek.js:419-425,586-596`; `modules/material-gap.js:13-17,29,77-87`) | tab | **B4** (Nguyên liệu + Lập phiếu mua); duyệt phiếu mua giữ riêng | B4 thấy cùng số thiếu, Lập phiếu mua mở đúng phiếu | chưa thử |
| B26 | Ô tìm không dấu "Tìm khách, điểm giao…" (giữ con trỏ) (`orderweek.js:511,520-521`) | lọc | B2 | Gõ → lọc dòng | chưa thử |
| B27 | Lọc **Khách hàng** (chọn nhiều, tìm trong lọc khi > 8 khách, số điểm theo tab) (`orderweek.js:512,559-577`) | lọc | B2 | Chọn 2 khách → chỉ 2 khách | chưa thử |
| B28 | Lọc **Bữa** (chỉ khi tuần ≥ 2 bữa) – ẩn hàng bữa khác, tổng theo bữa chọn, vẫn sửa tại ô (`orderweek.js:44-50,513,544-558`) | lọc | B2 | Chọn Trưa → chỉ hàng Trưa | chưa thử |
| B29 | Lọc **Menu**: **Có menu thêm** · **Vượt FC theo giá khách** (chỉ khi có) (`orderweek.js:60-61,514,528-543`) | lọc | B2 + B3 | Lọc Có menu thêm → chỉ điểm có "+n menu" | chưa thử |
| B30 | Tổng bên phải "n suất · tiền" (title: chưa VAT, số điểm, không gồm phát sinh) (`orderweek.js:509-510,515`) | thông báo | B2 | Khớp dòng tổng | chưa thử |
| B31 | Ma trận theo khách → điểm giao → bữa: hàng khách (gập / mở, "khách mới", tổng ngày), hàng điểm in đậm = tổng ngày chỉ xem (nhiều bữa), hàng bữa (giá riêng) sửa tại ô; cột Cả tuần · Thành tiền · Xác nhận · nút; dòng tổng cuối (`orderweek.js:597-628`) | nút | B2 | So với `Order/GetWeekOverview` | chưa thử |
| B32 | Màu ô: xám nghiêng gợi ý · cam khác gợi ý (số gợi ý gạch dưới) · xanh đã xác nhận · ? khách mới · — ngoài hợp đồng · ⏳ chờ duyệt sửa sau chốt · +n phát sinh · tên menu khác mặc định (chữ cam, số suất) + chú giải chân bảng (`orderweek.js:447-475,604`) | thông báo | B2 | Ảnh có đủ chú giải | chưa thử |
| B33 | Nhãn điểm giao **+n menu** (rê: T2 Trưa: tên menu số suất) · **Vượt FC** (`orderweek.js:477-482`) | thông báo | B2 + B3 | Điểm có menu thêm thấy nhãn | chưa thử |
| B34 | Bấm số ô bữa × ngày (có Sửa, ô không khóa) → ô nhập, Enter lưu / Esc bỏ / rời ô lưu → `Order/SaveWeek` `listMealTotal` (chỉ bữa đó; Mặc định bù menu thêm) (`orderweek.js:650-678`) | nút | B2 | Sửa 1 ô → toast "Đã lưu … n suất", tổng đổi | chưa thử |
| B35 | Ô khóa (quá giờ chốt ngày / đơn đã chốt / chờ duyệt) bấm → `#/crm-order?date=&loc=` (`orderweek.js:459,651`) | liên kết | B2 | Ô khóa mở đúng ngày + điểm | chưa thử |
| B36 | Tiêu đề ngày (T2 dd/MM) bấm → `#/crm-order?date=` (`orderweek.js:608,652`) | liên kết | B2 | Mở đúng ngày | chưa thử |
| B37 | Cột **Xác nhận**: chấm màu + trạng thái + "Gửi Zalo/phiếu giờ" / "Khách mới…" / "Có số gợi ý tuần dd/MM" / người · kênh · giờ xác nhận + "Im lặng → tự xác nhận thứ giờ" (`orderweek.js:483-491`) | thông báo | B2 | Điểm Chờ khách thấy dòng tự xác nhận | chưa thử |
| B38 | Nút dòng theo tình huống: **Gửi khách** / **Xác nhận thay khách** (Chưa gửi; sau chốt tuần đổi thành Xác nhận thay) · **Nhập số** · **Xác nhận thay khách** (Chờ khách) · **Xem & xác nhận** (Khách sửa số) · **Sửa** (Đã xác nhận) / Xác nhận thay khách khi còn ngày trễ (`orderweek.js:493-504,680-688`) | nút | B2 | Mỗi trạng thái đúng nút | chưa thử |
| B39 | Tích điểm giao / **chọn cả bảng** → thanh thao tác: **Gửi khách n điểm** · **Xác nhận thay khách n điểm** · **Bỏ chọn** (`orderweek.js:601-607,637-641`) | nút | B2 | Tích 3 điểm → gửi một lần | chưa thử |
| B40 | Nút hàng khách **Đổi menu cả khách** (có Sửa, tuần chưa qua; cả bản điện thoại) (`orderweek.js:626,629,647`) | nút | B2 + **B3** | Bấm → hộp B52 | chưa thử |
| B41 | **Mở tất cả / Thu gọn** (khi > 1 khách); > 80 điểm giao thì gập sẵn (`orderweek.js:438,604,642-646`) | nút | B2 | > 80 điểm → gập sẵn | chưa thử |
| B42 | Bấm tên điểm giao → chi tiết `?week=&loc=` (`orderweek.js:70,612,648`) | nút | B2 (B3 cũng mở được) | Mở chi tiết điểm | chưa thử |
| B43 | Tuần đã qua: chỉ giữ điểm có đơn / giao / phát sinh; cột **Đã giao** · **Chênh** (Khớp / ±n suất / Chưa có biên bản) (`orderweek.js:434-436,609-610,622`) | thông báo | B2 | Tuần đã qua thấy cột Đã giao | chưa thử |
| B44 | Bản điện thoại: thẻ khách → điểm → bữa, ô số theo ngày (`orderweek.js:629`) | nút | B2 | Ảnh 390 | chưa thử |

### B.4 Hộp gửi / xác nhận

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| B45 | Hộp **Gửi khách số suất tuần** (liệt kê ≤ 8 khách, cách tính số gửi, Zalo / phiếu Excel, giờ tự xác nhận) → mỗi khách một lệnh `Order/SendWeek` (`weekStart, customerId, listDeliveryLocationId`) → toast "Đã gửi n điểm · n tin Zalo · n lỗi" + hộp lỗi (`orderweek.js:327-341`) | nút | B2 | Khách liên kết Zalo → có tin Zalo; khách khác → nhắc tải phiếu | chưa thử |
| B46 | Hộp **Xác nhận thay khách** / **Xem & xác nhận số khách sửa** (1 hoặc nhiều điểm; khách báo qua Điện thoại / Zalo / Email / Phiếu Excel; liệt kê ngày khách sửa; link "mở chi tiết điểm giao") → `Order/ConfirmWeekPoints` (`fillSuggestion` khi Chưa gửi / còn ngày trễ) → hộp lỗi / cảnh báo (`orderweek.js:343-364`) | nút | B2 | Xác nhận 2 điểm → Đã xác nhận, kênh ghi đúng | chưa thử |
| B47 | Ngày đã qua 20:00 hôm trước nhưng chưa 00:00, điểm chưa có đơn mà có gợi ý → xác nhận tạo đơn chờ lãnh đạo duyệt (DKT-LATE-4) (`orderweek.js:308-311,353`) | nút | B2 | Thử sau 20:00 → đơn chờ duyệt | chưa thử |

### B.5 Trang chi tiết điểm giao (`?week=&loc=`)

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| B48 | Đường dẫn trang (Trang chủ › nhóm › Đăng ký suất tuần › điểm) · **‹ Danh sách** (giữ tab / lọc / tuần; hỏi khi có số chưa lưu) · tiêu đề + "khách · tuần · trạng thái · n suất" · **‹ n / N ›** điểm theo danh sách đang lọc (`orderweek.js:691-698,713-722`) | nút | B2 (+ mở từ B3) | Có số chưa lưu → bấm ‹ → hỏi | chưa thử |
| B49 | Tab **Số theo menu** · **Lịch sử** (`orderweek.js:694,696,724`) | tab | B2 | Đổi tab | chưa thử |
| B50 | Nút đầu trang: **Xác nhận điểm này** · **Lưu nháp các ô đã điền** (khi có số chưa lưu) · **Chép số tuần trước** (`Order/CopyPreviousWeek`, chỉ điền ô trống) · **Lấy menu riêng tuần trước** · **Áp cho điểm khác** · **In phiếu** (`Order/ExportWeekSlip`) + nút tình huống của điểm (B38) (`orderweek.js:701-707,753,797-811`) | nút | B2; "Lấy menu riêng tuần trước", "Áp cho điểm khác" cũng ở **B3** | Mỗi nút chạy | chưa thử |
| B51 | **Xác nhận điểm này**: cả tuần 0 suất → hộp bắt chọn lý do (`Store.refList('OrderZeroWeekReason')`); còn lại xác nhận n suất → `Order/SaveWeek confirm=true` (`orderweek.js:812-820,786-796`) | nút | B2 | 0 suất không lý do → không cho | chưa thử |
| B52 | Lưới bữa / menu × 7 ngày: hàng bữa (giá/suất, trần FC, n menu, gập / mở) · dòng **Mặc định** / **Menu thêm** (tên menu) · ô nhập số (khóa ngày đã chốt) · FC% giá khách · tên menu + món · Không phục vụ / Chưa có món · ⚠ lệch > 30% TB 4 tuần · đầu cột số đơn (bấm → chi tiết đơn `APP.openDetail('Order')`) + ⏳ chờ duyệt · dòng Tổng suất / Thành tiền cập nhật khi gõ (`orderweek.js:749-780,822-834`) | nút | B2 (+ B3 xem theo khách) | Gõ số → tổng đổi ngay | chưa thử |
| B53 | Thông báo đỏ **Bữa chưa có món** (vẫn nhập được, báo bổ sung trước 18:00) (`orderweek.js:759`) | thông báo | B2 + B3 | Bữa trống món → dải đỏ | chưa thử |
| B54 | Rời ô = lưu Nháp: ô menu thêm (không còn ô khác chưa lưu) → `Order/SaveWeekSet` (Mặc định tự bù, 0 = bỏ menu); còn lại `Order/SaveWeek` cả ngày đó (`orderweek.js:836-842,851-860`) | API | B2 + B3 | Sửa ô menu thêm → Mặc định bù | chưa thử |
| B55 | **+ Thêm menu** ở hàng bữa (có Mặc định, còn ngày chưa khóa): hộp Ngày · Menu (`Order/GetWeekSetOptions`: đang là mặc định khóa, "đã có – cộng thêm suất", FC) · Số suất (≤ Mặc định còn) → `Order/SaveWeekSet setId` (tối đa `maxSetsPerMeal` = 3 menu / bữa) (`orderweek.js:763,821,1013-1051`) | nút | B2 + **B3** | Thêm menu 50 suất → Mặc định giảm 50 | chưa thử |
| B56 | **Lấy menu riêng tuần trước** (điểm đang xem): chặn khi còn ô chưa lưu → `Order/GetCopyPreviousSets` xem trước (Ngày · Bữa · Menu · Suất · Chép / Không chép + lý do) → **Chép n menu** `Order/CopyPreviousSets` (`orderweek.js:987-1012`) | nút | B2 + **B3** (D-228: thêm bản "cho tất cả khách" – hiện chỉ có theo 1 điểm) | Tuần trước có menu riêng → chép được | chưa thử |
| B57 | **Áp cho điểm khác**: lấy menu khác mặc định của điểm đang xem (bữa nhiều ô nhất) → mở hộp Đổi menu cả khách điền sẵn, bỏ tích điểm này (`orderweek.js:962-969`) | nút | B2 + **B3** | Điểm có menu riêng → hộp mở điền sẵn | chưa thử |
| B58 | Tab **Lịch sử** điểm giao: dòng thời gian từ `Common/GetHistory resource=Order` của từng đơn trong tuần (Tạo đơn / Gửi / Xác nhận / Chốt / Hủy / Thêm, Bỏ, Sửa số dòng; trạng thái, tổng suất, số dòng trước → sau, ghi chú, người, giờ) (`orderweek.js:1053-1086`) | tab | B2 | Sửa số → lịch sử có dòng mới | chưa thử |

### B.6 Hộp Đổi menu cả khách (MKT-3)

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| B59 | Bước 1: **Bữa** (nút theo bữa trong hợp đồng, mặc định Trưa) → `Order/PreviewChangeMenu` (chỉ `customerId, weekStart, mealType`) lấy thông tin (`orderweek.js:864-893,899,938`) | nút | B2 + **B3** | Đổi bữa → tải lại thông tin | chưa thử |
| B60 | **Menu từng ngày**: ô "Chọn một menu cho mọi ngày" + **Điền mọi ngày** · **Lấy menu tuần trước** (khóa khi tuần trước không có) · từng ngày: Giữ nguyên / Về menu mặc định / menu (FC, vượt mục tiêu); ngày có lý do khóa (`orderweek.js:894-901,939-942`) | nút | B2 + **B3** | Điền mọi ngày → mọi ngày đổi | chưa thử |
| B61 | **Số suất**: Toàn bộ suất của bữa / Một phần (nhập số cho từng điểm) · **Điểm giao** (tích; nhãn Đã xác nhận / Đã có menu riêng / lý do khóa; suất/ngày) · **Ghi đè cả điểm đã có menu riêng** (`orderweek.js:902-904,943-946`) | lọc | B2 + **B3** | Một phần không nhập số → nhắc | chưa thử |
| B62 | **Xem trước** → `Order/PreviewChangeMenu` (đủ thân) → bảng điểm × ngày (nhãn xanh n / tổng, "số gợi ý, lưu nháp", chữ xám lý do bỏ qua) + cảnh báo · **Quay lại** · **Áp dụng n ô** → `Order/ApplyChangeMenu` → toast + "Mở Đơn hàng cả tuần để xem lại" → dải Hoàn tác (B23) (`orderweek.js:908-916,925-935,949-957`) | nút | B2 + **B3** | Áp dụng → số menu đổi, tổng không đổi | chưa thử |

---

## C. API máy chủ (khung cũ `api/<Controller>/<Action>`)

Quyền: theo `PermissionConvention` (Get* → Xem, Insert / Create* → Thêm, Import* → Nhập, Export* → Xuất, còn lại → Sửa) trên màn của controller theo `ScreenMap` (`Menu` → `menu-menu`, `Order` → **`crm-order`**, `MenuChangeRequest` → con của `menu-menu`) trừ khi có `[Permission]` riêng. `Approve` = mục `#/wf-inbox?type=menu-menu` có Xem + Sửa. File: `AppDelicare/AppDelicare.WebApi/Controllers/*.cs`, dịch vụ `AppDelicare/AppDelicare.Services/Implement/*.cs`.

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| C1 | `GET Menu/GetWeeks` – danh sách tuần mọi trạng thái, đếm tab, chip (`MenuController.cs:252` → `MenuService.WeekList.cs:83`) – Xem `menu-menu` | API | B1 | Gọi bằng `uat.*` có Xem | chưa thử |
| C2 | `GET Menu/GetWeek` – chi tiết tuần (ô, cảnh báo, attention, extra, lịch sử, `actorCanApprove`) (`MenuController.cs:234` → `MenuService.Week.cs:75`; người duyệt `MenuService.WeekDish.cs:556-591`) – Xem | API | B1, B3, B4 | | chưa thử |
| C3 | `POST Menu/CreateWeek` (form `WeekStart, Mode SUGGEST/BLANK/COPY/DISH, SourceId`) (`MenuController.cs:527` → `MenuService.WeekDish.cs:154`) – Thêm | API | B1 | | chưa thử |
| C4 | `POST Menu/SetCell` (JSON) chọn menu ô · `GET Menu/GetCellSets` menu chọn được (`MenuController.cs:310,329` → `MenuService.WeekSet.cs:400,444`) – Sửa / Xem | API | B1 | | chưa thử |
| C5 | `POST Menu/SaveCell` (JSON) lưu món một ô kiểu MON (`MenuController.cs:291` → `MenuService.Week.cs:424`) – Sửa | API | B1 | | chưa thử |
| C6 | `GET Menu/SuggestDish` gợi ý món (`MenuController.cs:445` → `MenuService.Week.cs:490`) – Xem | API | B1 | | chưa thử |
| C7 | `POST Menu/SuggestWeek` (form `Id, OnlyEmpty`) (`MenuController.cs:348` → `MenuService.WeekSet.cs:567`) – Sửa | API | B1 | | chưa thử |
| C8 | `POST Menu/ClearWeek` (`MenuController.cs:367` → `MenuService.WeekSet.cs:598`) – Sửa | API | B1 | | chưa thử |
| C9 | `POST Menu/ChangeWeekMode` (form `Id, Mode, Confirm`) (`MenuController.cs:543` → `MenuService.WeekDish.cs:232`) – Sửa | API | B1 | | chưa thử |
| C10 | `POST Menu/SetNoServe` (form `Id, Day, MealType, NoServe`) (`MenuController.cs:562` → `MenuService.WeekDish.cs:280`) – Sửa | API | B1 | | chưa thử |
| C11 | `POST Menu/SubmitWeek` – gửi duyệt (form `Id, Note, Seen`; chặn thiếu công thức khóa, cần "đã xem"); báo nhóm **COO** (cứng trong mã) + Bếp (`Menu:KitchenNotifyGroups`) (`MenuController.cs:464` → `MenuService.Week.cs:578`, thông báo `:618-640`) – Sửa | API | B1 + B4 | | chưa thử |
| C12 | `POST Menu/RecallWeek` – rút lại về Nháp (`MenuController.cs:386` → `MenuService.WeekSet.cs:656`) – Sửa | API | B1 + B4 | | chưa thử |
| C13 | `POST Menu/ReturnWeek` – trả lại, `Note` bắt buộc (`MenuController.cs:404-406` → `MenuService.WeekSet.cs:671`) – **Duyệt** `menu-menu` | API | B1 + B4 | | chưa thử |
| C14 | `POST Menu/ApprovePublish` – duyệt & công bố một transaction (đủ ô, công thức khóa, "đã xem", `ApproveCheckAsync` gồm chặn tự duyệt / CEO trước mốc, `PublishCheckAsync`: gắn thực đơn cho dòng đơn trống `AttachOrderLinesAsync`, thông báo MENU_PUBLISHED) (`MenuController.cs:424-426` → `MenuService.WeekSet.cs:693`; `MenuService.cs:488-495,560-583`) – **Duyệt** | API | B1 + B4 | | chưa thử |
| C15 | `GET Menu/GetWeekTemplate` – Excel tuần (`MenuController.cs:483` → `MenuService.Excel.cs:42 ExportWeekTemplate`) – Xem | API | B1 | | chưa thử |
| C16 | `POST Menu/ImportWeek` (multipart `menuId, apply, picks, file`) (`MenuController.cs:503` → `MenuService.Excel.cs:108`) – Nhập | API | B1 | | chưa thử |
| C17 | `GET Menu/ExportForCustomer?id=` – "Thực đơn gửi khách" .xlsx (`MenuController.cs:213` → `MenuService.cs:680`) – Xuất | API | B1 + B4 | | chưa thử |
| C18 | `GET Menu/GetWeekMargin` – giá vốn / biên theo menu và khách (`MenuController.cs:272` → `MenuService.CustomerSet.cs:163`) – Xem | API | **B4** | | chưa thử |
| C19 | Cũ, FE tuần không gọi: `POST Menu/Approve` (Duyệt, `MenuController.cs:133-135`), `Publish` / `Expire` (Sửa, `:153-175`), `Clone` (Thêm, `:193-195`), `GetCalendar` (`:119`), `GetList` (`:581`) | API | Giữ riêng (không dùng ở Kế hoạch tuần) | Không gọi từ màn mới | chưa thử |
| C20 | `GET MenuChangeRequest/GetCellPreview` (`MenuChangeRequestController.cs:115` → `MenuChangeRequestService.Cell.cs:45 PreviewCell`) · `POST CreateForCell` (`:130` → `.Cell.cs:254`) · `GET GetWeekChanges` (`:149` → `.Cell.cs:358`) – Xem / Sửa | API | B1 | | chưa thử |
| C21 | `POST MenuChangeRequest/Approve` · `Reject` → `Decide` (`MenuChangeRequestController.cs:199,219` → `MenuChangeRequestService.cs:367`); đổi món đã duyệt mà kế hoạch SX đã phát hành → tin MENU_CHANGE_RELEASED (`MenuChangeRequestService.Order.cs:20-45`) | API | Giữ riêng (Phê duyệt) | | chưa thử |
| C22 | `GET Order/GetWeeks` (`OrderController.cs:550` → `OrderService.WeekList.cs:142`) – Xem `crm-order` | API | B2 | | chưa thử |
| C23 | `GET Order/GetWeekOverview` (`OrderController.cs:535` → `OrderService.WeekOverview.cs:104`) – Xem | API | B2, B3, B4 | | chưa thử |
| C24 | `POST Order/SendWeek` – gửi khách (Zalo khi có liên kết, không thì phiếu Excel; ghi `OrderWeekLog`) (`OrderController.cs:565` → `OrderService.WeekSend.cs:55`) – Sửa | API | B2 | | chưa thử |
| C25 | `POST Order/ConfirmWeekPoints` – xác nhận thay khách nhiều điểm (`OrderController.cs:801` → `OrderService.WeekOverview.cs:283`) – Sửa | API | B2 | | chưa thử |
| C26 | `GET Order/GetWeek` · `POST SaveWeek` (cả `listMealTotal`, `confirm`, `zeroReasonCode`) · `GET CopyPreviousWeek` (`OrderController.cs:339,358,377` → `OrderService.Week.cs:43,282,585`) | API | B2 (+ B3) | | chưa thử |
| C27 | `GET Order/ExportWeekSlip` (phiếu gửi khách 1 điểm) · `POST ImportWeekSlips` (nhiều phiếu) (`OrderController.cs:396,839` → `OrderService.Week.cs:650`, `OrderService.WeekOverview.cs:471`) | API | B2 | | chưa thử |
| C28 | `GET Order/GetWeekSetOptions` · `POST SaveWeekSet` (`OrderController.cs:603,625` → `OrderService.MenuSet.cs:24,61`) | API | B2 + **B3** | | chưa thử |
| C29 | `GET Order/GetCopyPreviousSets` · `POST CopyPreviousSets` (`OrderController.cs:763,782` → `OrderService.MenuSet.cs:196`, `apply` false/true) | API | B2 + **B3** | | chưa thử |
| C30 | `POST Order/PreviewChangeMenu` · `ApplyChangeMenu` · `UndoChangeMenu` (form `batchId`) · `GET GetChangeMenuLast` (`OrderController.cs:644,663,682,744` → `OrderService.MenuChange.cs:428,443,492,574`) | API | B2 + **B3** | | chưa thử |
| C31 | Không do 2 màn gọi nhưng liên quan: `POST Order/SaveWeekTotals` (Việc của tôi `my-tasks.js:62` → `OrderService.WeekSend.cs:381`), `GET FillWeekFromForecast` (`OrderController.cs:820` → `.WeekOverview.cs:378`), `POST ImportWeekSlip` 1 phiếu (`:869` → `.Week.cs:780`), `GET GetWeekMeals` / `ExportWeekMeals` (Đơn hàng cả tuần, `:702,721`) | API | Giữ riêng | | chưa thử |
| C32 | `GET PurchasePlan/GetMaterialShortage` (tab Nguyên liệu; quyền `crm-order-week` Xem hoặc `crm-order` / màn Mua hàng – `PurchasePlanController.cs:82`) | API | **B4** | | chưa thử |
| C33 | `GET Common/GetHistory?resource=Order&id=` (lịch sử điểm giao) | API | B2 | | chưa thử |
| C34 | Bot khách Zalo trả lời "ĐỒNG Ý" / "SỬA [mã điểm] T3 3000…" → `OrderService.ReplyWeek` (`OrderService.WeekSend.cs:181`; gọi từ `CustomerChannel/CustomerChannel.cs:280`) → điểm thành Đã xác nhận / Khách sửa số (`SaveWeek` ở `:274`) | API | Giữ, máy chủ (B2 hiện kết quả) | Gửi tin thử ở DB dev → tab Khách sửa số | chưa thử |
| C35 | Nơi gọi `SaveWeek` phía máy chủ: `OrderService.WeekSend.cs:48,274,408`, `OrderService.MenuSet.cs:158,303`, `OrderService.MenuChange.cs:688`, `OrderService.WeekOverview.cs:528` | API | Giữ, máy chủ | Không đổi | chưa thử |

---

## D. Việc tự động (job – `AppDelicare/AppDelicare.Services/Jobs/`)

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| D1 | `MenuAutoDraft` 06:00 thứ Hai – tự lập nháp thực đơn chung tuần sau + gợi ý 28 ô (`MenuWeekJobs.cs:12-29` → `MenuService.Week.cs:652 AutoDraft`) | job | Giữ, máy chủ | Chạy tay job ở DB dev → tuần sau có Nháp | chưa thử |
| D2 | `MenuDraftNotice` 08:00 thứ Hai – bot Điều hành báo người có quyền Thêm `#/menu-menu`: đã có nháp, n ô cần xem (`MenuWeekJobs.cs:31-57`) | job | Giữ, máy chủ (link `#/menu-menu`) | | chưa thử |
| D3 | `MenuWeekReminder` 09:00 thứ Tư – chưa có thực đơn chung Đã công bố tuần sau → người có Thêm `#/menu-menu` + COO (MENU_MISSING) (`WeeklyJobs.cs:46-80`) | job | Giữ, máy chủ | | chưa thử |
| D4 | `MenuWeekLockReminder` 09:00 ngày trước khóa + ngày khóa (thứ Năm / Sáu, `Menu:WeeklyLockTime` mặc định Friday 17:00) – còn Nháp / chưa có → người lập + COO (`MenuWeekLockJobs.cs:17-66`) | job | Giữ, máy chủ | | chưa thử |
| D5 | `MenuApproverReminder` thứ Sáu 09:00 (`Menu:ApproverRemindTime`) – Chờ duyệt → nhóm `Menu:ApproverGroups` (COO); Nháp / Bị trả lại / chưa có → người lập (`MenuWeekTdmJobs.cs:54-63`, chung `MenuApproveNotify :77-115`) | job | Giữ, máy chủ | | chưa thử |
| D6 | `MenuBackupApprove` thứ Sáu 15:00 (`Menu:BackupApproveTime`) – vẫn Chờ duyệt → báo nhóm `Menu:BackupApproverGroups` (mặc định **["CEO"]**) "được duyệt thay từ 15:00". **Không tự duyệt** – chỉ báo; quyền duyệt thay thực thi ở `ApproveBlockAsync` (`MenuService.WeekDish.cs:562-591`: người lập không tự duyệt; người thuộc nhóm duyệt thay mà không thuộc nhóm duyệt chính chỉ duyệt được từ mốc) (`MenuWeekTdmJobs.cs:66-75`) | job | Giữ, máy chủ – đối chiếu điểm "nhóm duyệt thay" của D-228 (mã hiện tại: duyệt chính = `Menu:ApproverGroups` ["COO"], duyệt thay = ["CEO"], không ghi chữ "duyệt thay" vào Lịch sử) | Đổi giờ máy dev qua mốc → CEO duyệt được | chưa thử |
| D7 | `MenuNoDishReminder` 18:00 – bữa ngày mai có suất mà chưa có món → người lập + COO (`MenuWeekTdmJobs.cs:18-48` → `OrderService.GetDay`) | job | Giữ, máy chủ | | chưa thử |
| D8 | `MenuExpiry` 00:30 – thực đơn Đã công bố quá hiệu lực → Hết hiệu lực (`WeeklyJobs.cs:17-44`) | job | Giữ, máy chủ | | chưa thử |
| D9 | `OrderWeekReminder` 16:00 thứ Sáu (`OrderWeekReminderWeekday`) – khách có hợp đồng chưa có đơn tuần sau → KD phụ trách; khách chưa gán KD → người có Thêm `#/crm-order-week` (ORDER_WEEK_MISSING) (`WeeklyJobs.cs:82-121`) | job | Giữ, máy chủ | | chưa thử |
| D10 | `OrderWeekClose` thứ Sáu 20:00 (`Order:WeeklyLockTime`) – nếu `OrderWeekAutoConfirm` = true: **tự xác nhận** điểm đã gửi mà khách im lặng (`OrderService.WeekSend.cs:507 AutoConfirmWeek`) → báo KD phụ trách (không gán → SAL-HEAD) bằng bot Điều hành (`ORDER_WEEK_AUTO:…`); ghi `IntegrationLog` ORDER_WEEK_CLOSED một lần / tuần; không khóa sửa (`OrderWeekJobs.cs:21-77`, gọi `:49`) | job | Giữ, máy chủ (B2 hiện "đã chốt / tự xác nhận n điểm") | Chạy job ở DB dev sau mốc → điểm Chờ khách thành Đã xác nhận | chưa thử |
| D11 | `ForecastAutoSuggest` 22:00 – số gợi ý = số đơn cùng thứ tuần gần nhất, 14 ngày tới (nguồn ô xám nghiêng ở B2) (`ForecastJobs.cs:39-44`) | job | Giữ, máy chủ | | chưa thử |
| D12 | `OrderMissingReminder` 18:00 (thẻ việc KD) · `OrderMissingAtCutoff` 20:05 (báo đỏ) · `LockOrders` 20:00 (khóa đơn D+1 → ô B2 khóa) (`OrderPointJobs.cs:29,99`; `DailyJobs.cs:14`) | job | Giữ, máy chủ | | chưa thử |
| D13 | `Mrp` 20:30 – đơn đã chốt mà kế hoạch 0 món → báo người có Thêm `#/menu-menu` + `#/prod-plan` + người duyệt `prod-plan` (`DailyJobs.cs:53,82-95`) | job | Giữ, máy chủ | | chưa thử |
| D14 | Đổi giá NCC → tính lại giá thành món; thực đơn vượt FC → báo người có Thêm `#/menu-menu` + COO (FOOD_COST_OVER) (`SupplierMaterialService.Cost.cs:40-53`) | job | Giữ, máy chủ | | chưa thử |
| D15 | Nhãn tên job trên màn Lịch chạy (`core/ui.js:87`: "Chốt lịch tuần sau", "Nhắc thực đơn chung tuần sau", "Mở quyền CEO duyệt thực đơn tuần sau", "Nhắc khách chưa đăng ký suất tuần sau"…) | thông báo | Giữ riêng | | chưa thử |

---

## E. Thông báo, Việc của tôi, Phê duyệt

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| E1 | Gửi duyệt → tin bot Điều hành cho nhóm COO (`MENU_SUBMIT:…`) + tin Bếp trưởng góp ý (`MENU_SUBMIT_KIT:…`) (`MenuService.Week.cs:618-640`) | thông báo | Giữ, máy chủ | | chưa thử |
| E2 | Công bố → MENU_PUBLISHED cho người có quyền `#/menu-menu`, `#/crm-order`, `#/prod-batch` (`MenuService.cs:580-583`) | thông báo | Giữ, máy chủ | | chưa thử |
| E3 | Chuông thông báo: mẫu `MENU_*` → `#/menu-menu`; khóa `MENU_SUBMIT` → `#/menu-menu`; `ORDER_WEEK_AUTO` → `#/crm-order-week`; `MENU_CHANGE_RELEASED` → `#/menu-change-request` (→ chuyển `menu-menu?week=&tab=chg`) (`modules/notify-box.js:14-19`; `menu.js:734-737`) | liên kết | Giữ (đích có thể chuyển sang Kế hoạch tuần khi công tắc bật) | Bấm tin → mở đúng màn | chưa thử |
| E4 | Việc của tôi **"Duyệt thực đơn chung tuần dd/MM"** (người có Duyệt `menu-menu`, tuần Chờ duyệt; cao khi trễ hạn / FC vượt; mô tả gửi lúc · FC vượt · ghi chú) → `#/menu-menu?week=` (`MyTaskService.Handoff.cs:50-55,323-351`) – ghi chú nói "?flag=FC" nhưng link **không** gắn flag, màn cũng không đọc `flag` | thông báo | Giữ (link → B4 khi bật) | COO thấy thẻ, bấm → đúng tuần | chưa thử |
| E5 | Việc của tôi **"Sửa thực đơn tuần dd/MM – COO trả lại"** + lý do (người có Sửa nhưng không có Duyệt `menu-menu`) → `#/menu-menu?week=` (`MyTaskService.cs:119-124`, `MyTaskService.MenuSet.cs:87-105`) | thông báo | Giữ (link → B1) | Trả lại → người lập thấy thẻ | chưa thử |
| E6 | Việc của tôi **"Menu vượt trần giá"** → `#/menu-set?over=1` (`MyTaskService.MenuSet.cs:15-37`) | thông báo | Giữ riêng | | chưa thử |
| E7 | Việc của tôi **"Báo lại khách …: đã đổi menu n ô"** sau Đổi menu cả khách → `#/crm-order-week?week=` (`MyTaskService.MenuSet.cs:45-83`) | thông báo | Giữ (link → B3 khi bật) | | chưa thử |
| E8 | Việc của tôi tuần sau theo trạng thái điểm khách mình: **Nhập số khách mới · Khách sửa số · Chưa gửi khách · Chờ khách** → `#/crm-order-week?week=&tab=NEED/EDIT/UNSENT/WAIT`, `CanAct` = Sửa `crm-order-week` (`MyTaskService.cs:305-337`) | thông báo | Giữ (link → B2 đúng tab) | Bấm thẻ → đúng tab | chưa thử |
| E9 | Việc của tôi / ngăn Đổi số: điểm nhiều bữa → mở `crm-order-week?week=&loc=` (`my-tasks.js:62-64`); chưa có số ngày mai → "Mở Đăng ký suất tuần" (`my-tasks.js:387`) | liên kết | Giữ | | chưa thử |
| E10 | Mục quyền **Phê duyệt › Thực đơn tuần** `#/wf-inbox?type=menu-menu` (Xem + Sửa = được Duyệt / Trả lại; CEO, COO có sẵn – `ConfigCheckSql.Generated.cs:29,295,577`, `PermissionStandard.Generated.cs:49,98,386`); `Store.canApprove` (`core/store.js:565-570`) | thông báo | Giữ (B4 dùng đúng quyền này) | `uat.coo` duyệt được, `uat.sales` không | chưa thử |
| E11 | Hộp duyệt: loại `MENU` / `MENU_VERSION` (ApprovalRequest) → màn `menu-menu` (`modules/hr.js:389`) – thực đơn chung tuần **không** qua ApprovalRequest (dấu `Menu.Note`) | thông báo | Giữ riêng | | chưa thử |
| E12 | Sửa số sau giờ chốt / ngày trễ → ApprovalRequest chờ Trưởng KD / COO (⏳ trên B2) – duyệt ở Phê duyệt (`OrderService.WeekLate.cs`, `orderweek.js:40,454`) | thông báo | Giữ riêng | | chưa thử |
| E13 | Tin Zalo gửi khách số tuần (`ORDER_WEEK_SEND:…`, `CustomerNotifier.EnqueueAsync`) (`OrderService.WeekSend.cs:116-128`) | thông báo | Giữ, máy chủ | | chưa thử |

---

## F. Liên kết từ màn khác / bot `quick.yaml` / chuyển hướng

| # | Chức năng | Loại | Ở Kế hoạch tuần | Cách kiểm | Kết quả |
|---|---|---|---|---|---|
| F1 | Menu trái nhóm "Kế hoạch kinh doanh": Món ăn · Menu món ăn · **Thực đơn tuần** · **Đăng ký suất tuần** · Đơn hàng theo ngày · Mua hàng… (`data/catalog.js` nhóm `#/group/03`; ObjectMenu `#/menu-menu` 303, `#/crm-order-week` 304 – `ConfigCheckSql.Generated.cs:87-88`) | liên kết | Giữ cả hai mục (không ẩn, không xóa) | Menu vẫn đủ 2 mục cũ | chưa thử |
| F2 | Biểu tượng màn (`core/util.js:113-114`), nhóm bố cục B (`core/app.js:56` `APP.NET_KIND`) | liên kết | Màn mới cần nhóm B riêng | | chưa thử |
| F3 | Chuyển hướng `#/crm-forecast` → `#/crm-order-week` (`core/app.js:592`) | liên kết | Giữ | | chưa thử |
| F4 | Chuyển hướng `#/menu-change-request` → `#/menu-menu?week=<tuần này>&tab=chg` (`modules/menu.js:734-737`) | liên kết | Giữ | | chưa thử |
| F5 | Chuyển hướng Mua hàng: `scm-requirement`, `scm-purchase?tab=plan` → `crm-order-week?week=&tab=nl` (không quyền → `crm-order?tab=nl` → Mua hàng); `crm-order-week?tab=nl` không quyền → `crm-order?tab=nl` (`modules/purchase-slip.js:343-349`); máy chủ `PurchaseSlipRules.NeedWeekLink` (`PurchaseSlipRules.cs:36`) | liên kết | Giữ (tab=nl ↔ B4 Nguyên liệu khi bật) | `#/scm-requirement` → tab Nguyên liệu | chưa thử |
| F6 | Đơn hàng theo ngày: nút **Mở Đăng ký suất tuần** → `crm-order-week?week=` (`modules/sales.js:197`); bấm tên điểm / "menu riêng" → `crm-order-week?week=&loc=` (`sales.js:395-396`) | liên kết | Giữ | | chưa thử |
| F7 | Đơn hàng cả tuần (chế độ Tuần) nút tuần → `crm-order-week?week=` (`modules/order-week-table.js:52`) | liên kết | Giữ | | chưa thử |
| F8 | Hao hụt: "kế hoạch mua" → `crm-order-week?tab=nl` (`modules/waste.js:282`) | liên kết | Giữ | | chưa thử |
| F9 | Hồ sơ khách 360 tab **Dự báo** (quyền `crm-order-week`) (`modules/customer360.js:384`); Bảng điều hành ô "Lệch gợi ý 4 tuần" (quyền `crm-order-week`) (`modules/dashboard.js:42`); ô tắt điện thoại `crm-order-week` (`modules/home-mobile.js:208`) | liên kết | Giữ | | chưa thử |
| F10 | Phân công thực đơn › Tra thực đơn áp dụng → `menu-menu?week=` (`modules/menu.js:727`); tìm mã chứng từ `TD-` → `menu-menu` (`modules/ai.js:537`) | liên kết | Giữ | | chưa thử |
| F11 | Bot `quick.yaml`: KITCHEN `#/menu-menu` (`app-delicare-agents/KITCHEN/quick.yaml:51`); PLAN `#/menu-menu` (`PLAN/quick.yaml:39,51`), `#/crm-order-week?tab=nl` (`PLAN/quick.yaml:62`); PROC `#/crm-order-week?tab=nl` (`PROC/quick.yaml:18,28,52`); VIVI `#/crm-order-week?tab=nl` (`VIVI/quick.yaml:76`) | liên kết | Giữ | Bấm nút nhanh bot → mở đúng | chưa thử |
| F12 | Agent dùng mã màn `menu-menu`: lệnh `propose_menu_change` (Sửa `menu-menu`, `OpenLink #/menu-menu` – `AgentCommands.Wave3.cs:76,128`), công cụ đọc `thuc_don_tuan` / `khach_thuc_don` (`AgentTools.Read.cs:181`, `AgentCommands.Customer.cs:297`), Trung tâm Agent (`AgentCenter.cs:250-251`) | liên kết | Giữ | | chưa thử |
| F13 | Tệp đính kèm / lịch sử chung: `Menu`, `MenuChangeRequest` quyền theo `menu-menu`; `Forecast` theo `crm-order-week` (`CommonRegistry.cs:43,55-58`); `ScreenMap.Parents.cs:18,41,82` | liên kết | Giữ | | chưa thử |

---

## Tổng số dòng
A: 61 · B: 62 · C: 35 · D: 15 · E: 13 · F: 13 → **199 dòng**.

## Ghi chú cho người làm

**1. Điểm vào công khai**
- `APP.SCREENS['menu-menu'](el, f)` = `modules/menu.js:228` – chế độ thật gọi `APP.menuWeekSet(el, f)`; chế độ demo vẽ lịch cũ.
- `APP.menuWeekSet(el, f, keep)` = `modules/menu-week.js:155-166`. `keep` falsy → đọc hash; `keep=true` (dùng nội bộ ở `go()` `:167`) → giữ `st.week`. `f` phải là `FN['menu-menu']` (đọc `f.id` cho `Store.perm(f.id)`, `Store.canApprove(f.id)` `:78,172,212,284,554`; `APP.header(f, …)` `:81,242`).
- `APP.SCREENS['crm-order-week'](el, f, params)` = `modules/orderweek.js:219-237`. `params` = object tham số hash do router truyền (`core/app.js:557-558,654`); `f` phải là `FN['crm-order-week']` (`Store.perm(f.id)` `:65,133,240,398`; `APP.header(f…)` `:136,248`; trang chi tiết dùng `f.grp`, `f.name` `:692`, `document.title` `:718`).
- `APP.screen(id)` = `core/app.js:61` trả `SCREENS[id]`. Router gán `APP.current = f.id; APP.params = params` trước khi gọi màn (`core/app.js:628,654`).

**2. Phụ thuộc `APP.current === '<mã màn>'`** (chỉ ở phần vẽ lại sau khi tải bất đồng bộ):
- `menu-week.js:88` – danh sách tuần: tải `Menu/GetWeeks` xong chỉ vẽ lại khi `APP.current === 'menu-menu' && !st.inDetail` → ở màn chủ khác, danh sách **kẹt "Đang tải danh sách tuần…"** ở lần vào đầu.
- `menu-week.js:140` – `lw.onFull` (nhịp 2, 500 tuần) bỏ vẽ lại → số / dòng không cập nhật.
- `orderweek.js:141` – danh sách tuần: tương tự, kẹt lần vào đầu (thêm điều kiện `st.inList`).
- `orderweek.js:184` – `lw.onFull` bỏ vẽ lại.
- `orderweek.js:424` – `gapLoad`: tải nguyên liệu xong chỉ vẽ lại khi `APP.current === 'crm-order-week'` → tab **Nguyên liệu** và dải "Thiếu n nguyên liệu" **không bao giờ hiện số**.
- Chi tiết tuần Thực đơn (`load().then(() => el.isConnected && draw(...))` `:165,168`) và `loadOv` của Đăng ký (`:431-443`) chỉ kiểm `el.isConnected` → chạy được trong khung khác.

**3. Trạng thái cấp mô-đun (sống qua các lần vẽ, dùng chung mọi nơi nhúng)**
- `menu-week.js:20` `st = { week, data, key, tab, chg, mg, flag, want, inDetail }`; `:34` `lw = { data, busy, q, partial, loadingAll, seq, stale, onMore, onFull }`.
- `orderweek.js:33` `st = { week, tab, ov, ovKey, closed, init, q, cus, meal, mf, sel, det, dtab, data, dataKey, qty, dirty, collapsed, hist, histKey, inList, lastParam, hdrState, gap, gapKey, gapRev, mk, mkKey, t }`; `:76` `lw = { data, busy, q, owner, key, partial, loadingAll, stale, onMore, onFull }`.
- Hai mô-đun **không chia sẻ tuần**: `menu-week st.week` và `orderweek st.week` độc lập → Kế hoạch tuần phải tự đặt tuần cho cả hai (qua hash `week=` khi vẽ). `orderweek` chỉ áp `params.week/tab` **một lần cho mỗi cặp giá trị** (`st.lastParam`, `:226-231`) – cùng `week|tab` lần hai bị bỏ qua.
- Nhúng hai màn trong cùng trang cùng lúc: id DOM khác tiền tố (`mws*/mwl*/mwc*/mwd*` vs `ow*/owl*/mk*`), nhưng `orderweek` tìm `.page-heading h1` trong `el` (`:139,252`) và `menu-week` dùng `.mws-desk/.mwd-wrap` trong `el` – mỗi màn phải có `el` riêng.

**4. Tham số hash mỗi màn đọc**
- Thực đơn tuần đọc **trực tiếp `location.hash`** (không dùng `params`): `menu-week.js:157` `week` (yyyy-MM-dd, quy về thứ Hai) và `:161` `tab` ∈ `grid|extra|margin|chg|hist`. Không đọc `flag` (dù `MyTaskService.Handoff.cs:325` nói `?flag=FC`).
- Đăng ký suất tuần đọc **`params`** do router truyền: `orderweek.js:223` (`week`, `loc`, `tab` – thiếu cả ba → danh sách), `:229` `week`, `:230` `tab` (bí danh `TAB_ALIAS` `:29`: `NL`, `NEW/NEED`, `UNSENT`, `EDIT`, `WAIT`, `OK/CONFIRMED`, `ALL`), `:233` `loc` (trang chi tiết điểm giao). Mua hàng chuyển hướng đọc thêm `tab=nl` (`purchase-slip.js:348`).
- Nhúng vào màn khác: `tab=` của Kế hoạch tuần (nếu dùng) sẽ bị Thực đơn tuần hiểu nhầm khi trùng `grid/extra/margin/chg/hist`; Đăng ký nhận `tab` lạ → `'all'`.

**5. Chỗ tự đổi hash / rời màn (phải đổi hoặc chặn khi nhúng)**
- Thực đơn tuần: `openWeek` `:75` (`menu-menu?week=&tab=`), `history.replaceState` khi đổi tab `:250`, ‹ Danh sách `APP.D360.goBack('menu-menu')` `:236`, ‹ n/N › `:237`, nút Mở Đăng ký `:516`, Menu món ăn `:520`, Đối chiếu `:133`. `navKey: 'menu-menu'` `:115`, `APP.D360.navOf('menu-menu')` `:232`.
- Đăng ký suất tuần: `openPoint` `:70`, `backToList` `:71`, `openWeek` `:131`, ‹ Danh sách / ‹ n/N › `:373-374`, các link `crm-order…` `:255-257,651-652`. `navKey: 'crm-order-week'` `:166`, `navOf('crm-order-week')` `:369`. `window.scrollTo(0,0)` khi đổi điểm `:234`.
- Mọi lệnh ghi qua `Store.act(… tables)` → `Store.reload` (`core/store.js:351-363,376`) chỉ tải lại bảng đã đọc; lỗi / tải bảng có thể kích `settle` vẽ lại **màn chủ** (`core/app.js:559-568`) → hàm vẽ của Kế hoạch tuần phải vẽ lại được nhiều lần (idempotent), giữ bước đang mở.

**6. Quyền máy chủ cần nhớ**
- Mọi `Order/*` của Đăng ký suất tuần kiểm quyền màn **`crm-order`** (ScreenMap `Order` → `crm-order`), còn giao diện kiểm `crm-order-week` → giữ nguyên khi nhúng.
- Duyệt thực đơn: `[Permission("menu-menu", Approve)]` trên `ReturnWeek`, `ApprovePublish`, `Approve`; duyệt thay CEO: `Menu:BackupApproverGroups` mặc định `["CEO"]`, mốc `Menu:BackupApproveTime` "Friday 15:00" (`BusinessRulesOptions.cs:724-731`); lịch sử duyệt hiện **không** ghi chữ "duyệt thay" (dấu `[Duyệt & công bố …]` chung – `MenuService.WeekSet.cs:21,732`). Gửi duyệt báo nhóm `"COO"` cứng trong `MenuService.Week.cs:618` (không đọc `ApproverGroups`).
