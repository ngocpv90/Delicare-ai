---
screens: [hr-my, dash-exec, kpi-daily, cost-meal, crm-customer, crm-order-week, crm-order, sal-retail-order, menu-menu, menu-recipe, menu-dish, scm-purchase, scm-ingredient, scm-inv-balance, prod-plan, prod-batch, prod-waste, qc-inspection, qc-checklist-result, qc-temperature, qc-cleaning, qc-supplier-issue, qc-checklist, log-packaging-norm, prod-line, knowledge, knowledge?folder=30, knowledge?folder=40, knowledge?folder=50, knowledge?folder=70, knowledge?folder=80, knowledge?folder=99, knowledge?folder=80-hdsd, cost-standard, cost-actual]
roles: [OPS-PLAN]
updated: 2026-11-28
---
# 03 – Kế hoạch vận hành & Cost (món, công thức, thực đơn, kế hoạch sản xuất, giá thành)

## 1. Bạn là ai

- Nhóm quyền: **OPS-PLAN** (1.1 Kế hoạch vận hành và Cost).
- Bot: đã ngừng (D-208) – làm việc trên web (mở được trên điện thoại), tin nhận qua thông báo (mục 7).
- Việc chính: món + công thức có phiên bản, giá thành chuẩn, thực đơn tuần (một thực đơn chung cho mọi khách – D-90), đổi món, **lập kế hoạch sản xuất ngày mai**, theo dõi hao hụt và giá thành.

## 2. Màn hình được dùng

<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->
Quyền theo ma trận D-79 (đủ 20 nhóm: `docs/claude/MENU5_MATRIX.md`).

| Menu › Mục | screen-id | OPS-PLAN |
|---|---|---|
| Trang chủ › Trang chủ | `home` | X |
| Trang chủ › Giao việc | `wf-task` | X |
| Trang chủ › Trợ lý | `ai-bot-tro-ly` | X |
| Ban điều hành › Bảng điều hành | `dash-exec` | X |
| Ban điều hành › Hao hụt & nhà cung cấp | `dash-waste` | X |
| Ban điều hành › Chỉ số kinh doanh | `kpi-daily` | X |
| Ban điều hành › Giá vốn & lãi gộp | `cost-meal` | X (IX) |
| Ban điều hành › Bản tin kho buổi sáng | `ai-ban-tin-kho` | X |
| Khách hàng & NCC › Khách hàng | `crm-customer` | X |
| Khách hàng & NCC › Nguyên liệu | `scm-ingredient` | S |
| Kế hoạch kinh doanh › Món ăn | `menu-dish` | Q |
| Kế hoạch kinh doanh › Thực đơn tuần | `menu-menu` | Q |
| Kế hoạch kinh doanh › Đăng ký suất tuần | `crm-order-week` | X |
| Kế hoạch kinh doanh › Đơn hàng theo ngày | `crm-order` | X |
| Kế hoạch kinh doanh › Mua hàng | `scm-purchase` | X |
| Kế hoạch kinh doanh › Kế hoạch tuần | `week-plan` | X |
| Kế hoạch kinh doanh › Công thức chế biến | `menu-recipe` | X |
| Kho › Tình trạng kho | `scm-inv-balance` | X |
| Sản xuất › Kế hoạch sản xuất | `prod-plan` | S |
| Sản xuất › Bếp hôm nay | `prod-kitchen-today` | X |
| Sản xuất › Sổ sản xuất | `prod-book` | X (IX) |
| Chất lượng & ATTP › Ghi ATTP hôm nay | `qc-record` | X |
| Chất lượng & ATTP › Hậu kiểm QA | `qc-review` | X |
| Chất lượng & ATTP › Sự cố nhà cung cấp | `qc-supplier-issue` | X |
| Chất lượng & ATTP › Sổ ATTP | `qc-book` | X (IX) |
| Chất lượng & ATTP › Bộ kiểm tra ATTP | `qc-checklist` | X |
| Chất lượng & ATTP › Sổ kiểm tra hàng nhập (tab của Sổ ATTP, không lên menu) | `qc-inspection` | X |
| Chất lượng & ATTP › Kiểm tra theo ca / mẻ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-checklist-result` | X |
| Chất lượng & ATTP › Nhật ký nhiệt độ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-temperature` | X |
| Chất lượng & ATTP › Vệ sinh khay hộp (tab của Ghi ATTP hôm nay, không lên menu) | `qc-cleaning` | X |
| Danh mục & tài liệu › Danh mục | `sys-catalog` | X |
| Danh mục & tài liệu › Kho tri thức | `knowledge` | X |
| Danh mục & tài liệu › Dây chuyền & trạm bếp | `prod-line` | Q |
| Danh mục & tài liệu › Định mức bao bì | `log-packaging-norm` | S |
| Danh mục & tài liệu › Hướng dẫn sử dụng | `user-guide` | X |
| Danh mục & tài liệu › 30 Thực đơn & Công thức | `knowledge?folder=30` | X |
| Danh mục & tài liệu › 40 Kho & Truy xuất | `knowledge?folder=40` | X |
| Danh mục & tài liệu › 50 Sản xuất | `knowledge?folder=50` | X |
| Danh mục & tài liệu › 70 Nhân sự | `knowledge?folder=70` | X |
| Danh mục & tài liệu › 80 Đào tạo | `knowledge?folder=80` | X |
| Danh mục & tài liệu › 99 Mẫu | `knowledge?folder=99` | X |
| Danh mục & tài liệu › 80 › Hướng dẫn sử dụng | `knowledge?folder=80-hdsd` | X |
<!-- MENU5:END -->

Mặc định **không có quyền duyệt**: duyệt công thức, **Khóa & áp dụng** công thức, **duyệt thực đơn**, **duyệt kế hoạch sản xuất** do COO / CEO (mục "Phê duyệt › …"). Bấm các nút này khi chưa được cấp → *"Bạn không có quyền …"*.

## 3. Việc theo thứ tự

| Khi nào | Việc | Màn |
|---|---|---|
| Khi có món mới / đổi định lượng | **Bếp trưởng** tạo phiên bản công thức → gửi duyệt → (COO) khóa & áp dụng; Kế hoạch **chỉ xem** công thức để lập kế hoạch (FIX-E2E-1.7, D-163 i – màn không hiện nút Tạo phiên bản / Gửi duyệt và không hiện giá NCC khi không có quyền xem giá, FIX-E2E-1.8) | `menu-recipe` |
| Khi giá NCC đổi | Tính lại giá thành chuẩn | `cost-standard` |
| Hằng tuần | Lập / nhân bản thực đơn tuần → duyệt → công bố → xuất gửi khách | `menu-menu` |
| Khi khách xin đổi | Tạo yêu cầu đổi món | `menu-change-request` |
| Sau 20:00 (đơn đã chốt) | Lập kế hoạch sản xuất ngày mai từ đơn → COO duyệt → **Ra lệnh SX** | `prod-plan` |
| Sau sản xuất | Theo dõi hao hụt, giá thành lệnh, giá vốn suất | `prod-waste`, `cost-actual`, `cost-meal` |

## 4. Thao tác từng bước

### 4.1 Món ăn – `menu-dish`
**Danh sách (DMTC-1, D-168):** Mã · Tên món · Nhóm món · **Nguyên liệu chính** (Gà, vịt · Lợn · Bò · Cá, hải sản · Trứng · Đậu, nấm · Rau củ · Khác – theo nguyên liệu đạm nặng nhất của công thức đang dùng; chưa có công thức thì đoán theo tên món; nhãn **lệch tên** khi tên món gợi ý loại khác công thức) · Công thức (N nguyên liệu / Chưa có) · CP NVL / suất (chỉ người có quyền xem giá). Tab: **Tất cả · Chưa có công thức · Tên lệch công thức · Thiếu giá NCC** (quyền giá). **Sửa món lệch tên trong 2 bấm (KH-TEST-1, D-199):** dòng lệch tên có nút **Sửa công thức** (quyền Thêm công thức) – món đã có bản Nháp / Chờ duyệt thì mở bản đó, chưa có thì tạo bản Nháp sao chép bản đang dùng → mở tab Công thức, tô và đặt con trỏ ở nguyên liệu chính để đổi ngay. Lọc: Nhóm món · Nguyên liệu chính · Công thức · Trạng thái.

**Cách tìm và lọc (DMTC-1, D-168 – mọi danh sách):** ô tìm **không cần gõ dấu**, gõ nhiều từ bất kỳ thứ tự ("ca chim kho" ra "Cá chim kho …"; "suon" ra "Sườn …"), chữ khớp tô vàng. Nút lọc thả xuống chọn được **nhiều giá trị** (số bên cạnh = số dòng còn lại theo các lọc khác; > 8 lựa chọn có ô tìm; "Bỏ chọn"); lọc đang dùng hiện thành **thẻ có ✕** + "Xóa tất cả". Tab dưới tiêu đề là **việc cần xử lý** (có số). Mỗi trang 50 dòng (đổi 25 / 100 ở chân bảng). Bấm một dòng → trang chi tiết: nút **‹ n / N ›** (hoặc phím ← →) đi qua đúng các dòng **đang lọc**, **Danh sách** quay lại giữ nguyên tìm / lọc / tab / trang. Menu trái: nút **‹ Thu gọn** ở chân menu, hệ thống nhớ cho lần sau (máy tính).

**Quản lý nhóm món (thay cột nhóm bên trái – D-168):** nút **Quản lý nhóm** trên đầu trang (hoặc "Quản lý nhóm…" ở chân lọc Nhóm món) mở hộp thoại: danh sách nhóm + số món, **+ Thêm nhóm**, ⋯ Đổi tên / Ngừng dùng (khóa khi còn món đang dùng) / Dùng lại, gán dây chuyền; bấm một nhóm = lọc danh sách theo nhóm đó. Mục menu "Nhóm món ăn" vẫn ẩn.

**Form Món ăn (UI-6.17, D-98) – 5 ô:** **Tên món*** · **Nhóm món*** (chọn trong danh mục; link **+ Thêm nhóm món** cho người có quyền Thêm Nhóm món ăn – thêm xong tự chọn) · **Định lượng 1 suất** (số + đơn vị g / ml / cái…) · **Mô tả** · **Trạng thái** (Đang dùng / Ngừng dùng). Mã món hệ thống tự sinh (chỉ đọc). **Giá thành chuẩn chỉ đọc** – hệ thống tự tính khi công thức được duyệt. Phân loại và khẩu phần cũ không còn trên form (máy chủ tự ghi theo nhóm món / định lượng).

**Thêm món ăn – mục Công thức chế biến** (chọn 1): (1) **Chép từ món có sẵn** (mặc định) – chọn món nguồn (tìm theo tên / mã, cùng nhóm xếp đầu; mỗi món ghi "Vn đang dùng · N nguyên liệu"); (2) **Nhập mới** – bản nháp trống; (3) **Để sau** – món mang nhãn "Chưa có công thức hiệu lực" (Thực đơn tuần chưa chọn được món này). Nút **Lưu và mở công thức** (1, 2): tạo món → tạo phiên bản **V1 Nháp** (chép định lượng khi chọn 1) → mở trang món, tab **Công thức**. Lựa chọn 3: nút **Lưu**.

**Tab Công thức trên trang món (UI-6.17):** ô chọn phiên bản (Nháp / Chờ duyệt / Đang dùng / bản cũ); bản **Nháp** sửa ngay trên bảng: Nguyên liệu · **Định lượng tinh / 100 suất** · ĐVT · **Hao hụt chế biến %** (sửa được) · **Hao hụt sơ chế %** (chỉ xem – theo số cân phiếu sơ chế, chữ "đo"; chưa có số cân thì theo % chuẩn của nguyên liệu, sửa ở màn Nguyên liệu) · Lượng cần mua (tự tính; dòng dạng sơ chế ghi thêm tên nguyên liệu thô được mua) · Giá NCC ưu tiên · Thành tiền / 100 suất · ✕ xóa dòng; dòng cuối **+ Gõ tên nguyên liệu để thêm** (gõ không dấu, chọn trong danh sách gợi ý bằng ↑ ↓ Enter) (không có → **+ Tạo nguyên liệu mới** nếu có quyền); Enter xuống dòng cùng cột. 4 thẻ: Giá vốn NL / suất · Số nguyên liệu · Thành phẩm / suất · So với bản đang dùng (± %); dòng tự kiểm tra (đủ giá NCC, đơn vị, hướng dẫn chế biến – không bắt buộc). Nút: **Lưu nháp · Gửi duyệt** (Nháp); **Duyệt / Từ chối** (người duyệt Công thức, không tự duyệt bản mình gửi); **Khóa** (bản Đã duyệt); **Tạo phiên bản mới** (chép bản đang xem → Nháp). Dùng chung dữ liệu với màn Công thức chế biến (sửa ở đâu nơi kia thấy ngay; màn Công thức có link **Mở trang món**). Nút **Công thức** ở phần đầu trang món chuyển sang tab này.

**Định lượng 1 suất và nhắc khai hao nấu, độ nở (D-230, D-231):** định lượng 1 suất luôn là **cân chín sau khi nấu**, cho mọi món. Hệ thống tính ngược ra số cần mua bằng hao hụt nấu (thịt, cá) và tỷ lệ nở (đồ khô như gạo, miến). Dòng chưa có số này hiện chữ đỏ **chưa khai hao hụt nấu** hoặc **chưa khai tỷ lệ nở**. Đây chỉ là nhắc: vẫn lưu, duyệt và nấu được, nhưng số mua tính như không hao, không nở nên có thể thiếu hàng. Danh sách **Món ăn** có tab **Chưa khai hao nấu, nở** lọc ra các món này; Bếp trưởng khai dần, hệ thống không tự điền số.

**Trang chi tiết (UI-6, DMTC-1):** bấm 1 món → trang `#/menu-dish-detail?id=…`: phần đầu (tên, mã, nhóm, trạng thái; nút **Sửa**, **Công thức**) + **Danh sách · ‹ n / N ›**. Dải **cảnh báo**: món chưa có công thức (nút **Lập công thức** mở tab Công thức) · tên món lệch nguyên liệu chính của công thức (nút **Xem công thức**) · thiếu giá NCC. Cột trái: **Thông tin chung** (mã, nhóm, định lượng 1 suất, nguyên liệu chính, công thức đang dùng, hiệu lực) + **Chỉ số** (Giá vốn NVL / suất – chỉ người có quyền xem giá, số nguyên liệu, số thực đơn có món, % mẻ đạt kiểm tra chất lượng). Cột phải là các tab: **Công thức** (sửa tại chỗ như trên) · **Định mức & giá** (dòng định mức – bấm tên nguyên liệu mở trang nguyên liệu; các phiên bản) · **Thực đơn đã dùng** · **Lịch sử nấu** (bấm mẻ → trang mẻ) · Chứng từ liên quan · Tài liệu · Tri thức · Lịch sử. Ctrl + bấm hoặc chuột giữa → mở tab mới. Quyền = quyền xem màn danh sách. Chế độ DEMO vẫn mở ngăn chi tiết.

### 4.2 Công thức – tab **Công thức** của trang món (CT-1, D-181; mục quyền `menu-recipe`)
> **CT-1 (D-181):** bỏ màn *Công thức chế biến* khỏi menu – mọi việc công thức làm ở **Món ăn › trang món › tab Công thức** (bảng cây theo phiên bản). Link cũ `#/menu-recipe?id=…` (thông báo, đánh dấu trang) tự mở đúng món, đúng tab. Quyền vẫn theo mục `menu-recipe` trên ma trận (mục quyền không lên menu). Các bước dưới đây giữ nguyên, nút nằm trên dòng phiên bản.
- **Nguyên liệu thay thế (UI-6.51, D-137 e):** ở phiên bản Nháp, bấm **+ Thêm nguyên liệu thay thế** cạnh nguyên liệu chuẩn → chọn nguyên liệu cùng đơn vị cơ sở (hoặc quy đổi được) và **Dùng tối đa %** (50 = trộn tối đa một nửa, 100 = thay hẳn). Dòng thay thế hiện ⇄ ngay dưới, định lượng 0. Công thức có thay thế vẫn gửi duyệt / khóa như thường. Kế hoạch mua tự chọn tỷ lệ theo giá trên 1 kg dùng được (rẻ hơn ≥ 5 % mới thay); kế hoạch sản xuất, lệnh sản xuất và phiếu xuất kho của ngày dùng **đúng tỷ lệ đã mua** (vd "vai 60 kg + mông 60 kg"); bếp trưởng nhận thông báo ngày có thay thế. Giá vốn suất ăn tính theo thực tế.
Bảng cây: mỗi dòng in đậm là 1 phiên bản (mã, số nguyên liệu, ngày lập / áp dụng · nhãn trạng thái + *Chờ COO hậu kiểm* · hiệu lực · tóm tắt so với bản đang áp dụng · giá vốn / suất ± %) – bấm để mở / gập nguyên liệu; **Mở tất cả / Thu gọn**; công tắc **So sánh với bản đang áp dụng**.

**Tạo phiên bản mới**
1. **+ Phiên bản mới** → chọn **Chép từ** (bản đang áp dụng / bản cũ / trống) và **Cách lưu**: *Nháp* (gửi duyệt) hoặc *Áp dụng ngay* (bếp trưởng / COO) → bản **Nháp** mới.
   - **Định lượng khác thường (MUA-01):** khi **Gửi duyệt** / **Áp dụng**, nếu có dòng vượt mức thường dùng (vd *Sa tế 1 lọ / suất, thường ≤ 0,2*), hệ thống hỏi lại. Nhầm đơn vị → **Hủy** và sửa; đúng → ghi lý do, người duyệt sẽ thấy. Vượt quá xa (gấp 3 lần mức tối đa) thì bị chặn hẳn.
   - *Món đang có bản công thức nháp / chờ duyệt – hoàn tất bản đó trước*.
2. Trên bản Nháp:
   - Sửa **Định lượng tinh / 100 suất** (lượng sau chế biến) trực tiếp trong bảng (lưu ngay). Bảng hiện thêm **Sau sơ chế** = tinh ÷ (1 − hao hụt chế biến %) và **Lượng mua (trước sơ chế)** = sau sơ chế ÷ (1 − hao hụt sơ chế %) – giống file định lượng (vd. 70 g, 35 %, 5 % → 107,7 g → 113,4 g). Nhu cầu nguyên liệu, phiếu xuất và giá vốn đều tính theo lượng mua.
   - **Thêm nguyên liệu**: chọn Nguyên liệu, Định lượng, ĐVT, **Hao hụt chế biến %**, **Hao hụt sơ chế %** (để trống = hao hụt chuẩn của nguyên liệu; chọn **dạng sơ chế** thì ô này ẩn), Thứ tự, Ghi chú sơ chế → **Tạo mới**.
   - **Dạng sơ chế (SCB-2.4):** ô chọn nguyên liệu không có mã **Đã nấu** (hàng dư) và không có mã thô đã có dạng sơ chế – chọn "… (sơ chế)". Khi bật sơ chế, chọn mã thô **Cần sơ chế** bị báo "cần sơ chế – chọn dạng … (sơ chế)" (chưa có mã sơ chế: màn Nguyên liệu › **Tạo mã sơ chế**). Dòng dạng sơ chế: định lượng là **khối lượng sau sơ chế**; lượng mua = sau sơ chế ÷ (1 − **hao hụt sơ chế đo** bình quân 30 ngày trên phiếu sơ chế; chưa có số cân → % cũ của dòng / % chuẩn của nguyên liệu thô); **giá vốn lấy giá NCC của nguyên liệu thô**. Kế hoạch mua tính nhu cầu theo nguyên liệu thô (tồn dạng sơ chế quy ra thô để trừ); phiếu xuất cho mẻ: chế độ sơ chế **Đầy đủ** xuất lô sơ chế, chế độ khác Kho xuất hàng thô.
   - 🗑 trên dòng để bỏ nguyên liệu.
   - *Định lượng phải lớn hơn 0*, *Hao hụt phải trong khoảng [0, 100)*, *Chưa có quy đổi giữa 2 đơn vị này*.
3. **Gửi duyệt** → xác nhận → **Chờ duyệt** (không sửa được định lượng tới khi có kết quả). *Công thức phải có ít nhất 1 nguyên liệu*.
4. Người duyệt duyệt ở **Yêu cầu phê duyệt** → bản thành **Đã duyệt**; từ chối → về **Nháp**.
5. **Một lần duyệt (BIZ-2.3):** khi **Gửi duyệt** chọn **Áp dụng từ ngày*** (mặc định ngày mai). **Duyệt cấp cuối = khóa & áp dụng ngay** từ ngày đó (ngày đã qua → ngày duyệt): phiên bản đang dùng chuyển **Hết dùng** từ ngày trước đó, giá thành chuẩn của món tính lại; sau khi khóa không sửa được. Bản *Đã duyệt* chưa khóa còn sót từ trước có nút **Áp dụng** (dùng một lần để dọn).
6. **Áp dụng ngay (CT-1, D-181 d, e):** bếp trưởng (Phê duyệt › Công thức – cấp 1) hoặc COO bấm **Áp dụng ngay** / **Lưu & áp dụng** trên bản Nháp hoặc Đã duyệt → chọn **Áp dụng từ ngày** (sớm nhất = ngày sau ngày cuối đã có kế hoạch sản xuất phát hành; ngày đã qua bị chặn) → hộp báo nguyên liệu lệch trên các ngày đã có đơn mua đã duyệt / đã gửi NCC → **Lý do** (bắt buộc khi có lệch hoặc khi bếp trưởng áp dụng) → khóa ngay, bản đang áp dụng hết hiệu lực từ ngày trước đó, giá thành chuẩn tính lại. Món đang có bản *Chờ duyệt* thì hoàn tất bản đó trước.
7. **COO hậu kiểm:** bếp trưởng áp dụng ngay → COO nhận việc *Hậu kiểm công thức* (Việc của tôi, chuông, thông báo; Phê duyệt › Công thức) → **Đồng ý** (giữ) hoặc **Hoàn tác về bản trước** (ghi lý do): bản trước dùng lại từ ngày áp dụng của bản mới (nếu ngày đó đã có kế hoạch sản xuất phát hành thì từ ngày sớm nhất hợp lệ), bản mới thành *Hết hiệu lực* với ghi chú "Hoàn tác bởi COO".
8. **Duyệt cấp cuối** của đường Gửi duyệt cũng không áp dụng vào ngày đã có kế hoạch sản xuất phát hành: ngày áp dụng tự lùi tới ngày sớm nhất hợp lệ (PROPOSED – BA/PO CONFIRM).

**Tính giá vốn** (mọi phiên bản): nhập **Số suất cần tính** (mặc định 100) → **Tính** → giá vốn NVL / suất, tổng, bảng từng nguyên liệu (định lượng, đơn giá NCC ưu tiên, thành tiền). Cảnh báo *"Có nguyên liệu chưa tính được chi phí – giá vốn đang thấp hơn thực tế"* = thiếu giá NCC hoặc thiếu quy đổi đơn vị.

### 4.3 Giá thành tiêu chuẩn – `cost-standard`
**Tự tính lại khi giá NCC đổi (BIZ-3.3):** thêm / sửa / đổi ưu tiên / xóa dòng bảng giá NCC → hệ thống tự tính lại giá thành chuẩn các món có công thức khóa dùng nguyên liệu đó (thông báo khi lưu) và kiểm FC % các thực đơn Đã duyệt / Đã công bố còn hiệu lực có món này (giá bán = đơn giá suất thấp nhất trong hợp đồng hiệu lực). Vượt ngưỡng 55 % → thông báo 🔴 Kế hoạch + COO kèm thực đơn / lựa chọn / thứ vượt.
- **Tính lại giá thành** (đầu trang): tính lại mọi món có công thức đang áp dụng theo giá NCC hiện hành → bản đang dùng ngừng hiệu lực, thay bằng bản mới.
- **Tính lại** trên từng dòng Đang dùng: chỉ món đó.
- Kết quả: "Đã tính lại giá thành chuẩn cho N món" / "Không có món nào có công thức đang áp dụng để tính lại".

### 4.3b Menu món ăn – `menu-set` (MENU-SET-1, D-207 a, b)
**Menu** = bộ món cho **một bữa** (vd Cơm gà rang gừng: món chính · món phụ · rau · canh · cơm · tráng miệng), gắn **một hoặc nhiều bữa** (Sáng · Trưa · Tối · Đêm). Thực đơn tuần chọn menu theo ô, NV kinh doanh thêm menu theo khách ở Đăng ký suất tuần.
- Danh sách: tab **Đang dùng · Ngừng · Tất cả** (số trên tab); ô tìm tên / mã / món; lọc **Bữa**; thẻ chỉ số **Menu đang dùng · Menu Trưa + Tối · Menu Sáng + Đêm · FC theo bữa**. Cột: menu (mã `MS-NNNNN` máy cấp), bữa gắn, món, **Giá NL / suất** (= Σ giá thành chuẩn món × số phần), FC so với trần, **Dùng gần nhất**, trạng thái.
- **+ Tạo menu** (NV kinh doanh / TP kinh doanh): tên* → bữa gắn* → **Thêm món** (chỉ món có **công thức đã khóa**; dòng gợi ý nhóm món theo bữa chỉ là nhãn) → số phần / suất (trống = 1) → xem Giá NL / suất và FC ngay → **Lưu menu**. Không cần duyệt.
- **Trần của bữa** = giá suất chuẩn × FC mục tiêu 55 %. Vượt trần → không lưu được ở trạng thái **Đang dùng** (nhãn **Vượt trần**). Giá suất chuẩn 4 bữa **chưa đặt** → chỉ hiện Giá NL / suất, không chặn.
- Trên dòng / trong chi tiết: **Sửa**, **Sao chép thành menu mới**, **Ngừng dùng / Dùng lại**. Sửa menu **không đổi** các ô đã chọn ở Thực đơn tuần (ô giữ món tại lúc chọn) – muốn cập nhật: chọn lại menu cho ô (tuần chưa gửi duyệt) hoặc Đổi món (tuần đã công bố).
- Quyền: NV kinh doanh, TP kinh doanh sửa; Bếp trưởng, COO, QA chỉ xem.

### 4.4 Thực đơn tuần – `menu-menu` (MENU-SET-2, D-207 – thay lưới theo món UI-6.11 / TDT-1; danh sách tuần MENU-SET-6, D-209; **lập tuần bất kỳ + hai kiểu lập TDM, D-224**)
> **Từ D-224 (TDM, 26/12/2026) – đọc trước, thay các chỗ khác bên dưới nếu lệch:**
> - **+ Lập thực đơn** mở hộp chọn: năm ‹ › + tháng (hoặc cả năm) → ô tuần (tuần đã qua khóa, tuần đã có → mở tuần đó) → **cách lập**: Gợi ý từ menu · Khung trống theo menu · Nhân bản tuần · **Tự chọn từng món**. Lập tuần nào trước cũng được. Tuần đang chạy: hôm nay và ngày đã qua khóa.
> - **Mỗi tuần một kiểu.** Danh sách tuần có cột **Kiểu lập**. Đổi kiểu chỉ khi còn Nháp (⋯ › Đổi kiểu lập) – hệ thống hỏi trước khi xóa món đã chọn.
> - **Kiểu Chọn từng món:** lưới **nhóm món × 7 ngày** cho từng bữa. Bấm ô → hộp chọn món (món chưa dùng trong tuần lên trước, nhãn "đã dùng T3 Trưa", FC cả bữa sau khi chọn). Nút **+** thêm dòng cùng nhóm (Sáng tối đa 5; chính, phụ, rau tối đa 3; Đêm 4; canh, cơm, tráng miệng không thêm), dòng thêm có nút **−** đỏ, để trống không báo thiếu. **Mọi dòng là một suất** – khách ăn đủ các món của bữa; khách muốn món khác dùng **+ Thêm menu** ở Đăng ký suất tuần. Đồ uống (nhóm món "Đồ uống") nằm chung dòng Món ăn sáng / Món ăn đêm và **không tính trùng**.
> - **Hệ thống gợi ý:** chỉ ô trống hoặc cả tuần – không trùng món trong ngày, trong tuần (cơm, đồ uống được lặp); thiếu món thì xoay đều và cảnh báo.
> - **Không phục vụ:** bấm "Không phục vụ" dưới ô của bữa → bữa đó khóa nhập suất ở mọi nơi. Bữa **chưa có món** vẫn gửi duyệt và nhận suất được (cảnh báo đỏ).
> - **Thanh cảnh báo** (Ô trống · Không phục vụ · Trùng món · Thiếu công thức · FC > 65 % · …) bấm để lọc ô. **Gửi duyệt** chỉ bị chặn khi còn **món chưa có công thức khóa** (hộp "Chưa gửi được" nêu tên món); còn cảnh báo thì phải tích **Tôi đã xem các cảnh báo** – COO cũng tích khi Duyệt & công bố; Lịch sử ghi lại.
> - Người lập **không tự duyệt**. Thứ Sáu tuần trước 09:00 hệ thống nhắc COO; từ 15:00 **CEO duyệt thay** được.
> - Sau công bố: **Đổi món**, **+ Bổ sung món**, **Đổi cả menu** – mục 4.6.

**Mở màn = danh sách các tuần** (mỗi dòng một tuần; mặc định xếp theo **ngày tạo sớm nhất lên trước**, cùng ngày tạo thì ngày cập nhật sớm nhất – cột **Tạo / cập nhật**, bấm tiêu đề cột để đảo). Tab **Tất cả · Đang lập · Đang áp dụng · Đã qua** (kèm số tuần); ô **Tìm** theo tên / mã menu hoặc **tên món** (gõ không dấu được) – khi tìm có thêm cột **Khớp tìm** cho biết ô nào dùng (vd "T3 Trưa: Cá kho tộ"); lọc **Năm**, **Trạng thái**. Cột: Tuần · Trạng thái · Ô đã chọn (n/28) · FC TB · Menu thêm theo khách (số điểm giao) · Đổi món · Suất đã đặt · Duyệt (người · ngày). Dải chip đầu bảng nhắc tuần sau / tuần đang lập cần làm. Nút **+ Lập tuần dd/MM** (quyền Thêm) tạo tuần trống kế tiếp. Trên dòng: **Xem** · **Tải Excel** · **In cho khách** (tuần đã duyệt) · **Đối soát** (tuần đã qua / tuần này, mở Đối soát suất ăn đến Chủ nhật tuần đó).
- Bấm dòng → **chi tiết tuần** (bên dưới) có **‹ Danh sách** (quay lại đúng tab / ô tìm / trang) và **‹ n/N ›** sang tuần kế trong danh sách. Link cũ `#/menu-menu?week=yyyy-mm-dd` vẫn mở thẳng chi tiết.
- **Tuần đã qua – chỉ xem để tra soát:** mở được cả thực đơn đã **Hết hiệu lực** (đủ 28 ô như lúc áp dụng); không sửa ô, không đổi món, không gửi / duyệt. Ô có nhãn **đã đổi món** là món thực tế đã thay so với bản công bố. Gợi ý cả tuần của tuần mới vẫn **tránh menu tuần trước**.

Mỗi tuần **một thực đơn chung**. Mỗi ô **bữa × ngày** (4 bữa Sáng / Trưa / Tối / Đêm × 7 ngày = **28 ô**) chọn **một menu** từ **Menu món ăn** (`menu-set`) – không chọn từng món. Menu đặt ở ô là **menu mặc định (LC1)**; menu thêm theo khách làm ở Đăng ký suất tuần (MENU-SET-3).

**Vòng tuần:** Nháp → **Chờ COO duyệt** → **Đã công bố** (COO duyệt và công bố **một bước**); COO có thể **Trả lại** (bắt buộc lý do) → về Nháp có nhãn **Bị trả lại**. Hạn duyệt: thứ Năm tuần trước. Hết Chủ nhật thực đơn tự hết hiệu lực.
1. Thứ Hai 06:00 hệ thống tự tạo bản Nháp tuần sau và **gợi ý cả 28 ô** từ Menu món ăn (như nút Gợi ý cả tuần).
2. NV kinh doanh / kế hoạch xem, đổi ô nếu cần → **Gửi duyệt** (cần đủ 28 ô và mọi món có công thức khóa; FC vượt mục tiêu **chỉ cảnh báo**). Đã gửi thì **khóa sửa**; muốn sửa bấm **Rút lại để sửa**.
3. COO nhận việc **Duyệt thực đơn chung tuần dd/mm** ở Việc của tôi → **Duyệt & công bố** hoặc **Trả lại…**. Bị trả lại: người lập thấy việc **Sửa thực đơn tuần dd/mm – COO trả lại** kèm lý do.
4. Đã công bố → nút **Mở Đăng ký suất tuần**. Đổi món sau công bố: mục 4.6.

**Đầu trang:** nút theo trạng thái và quyền (tối đa 3 nút, còn lại trong **⋯**): Tạo thực đơn tuần · Gửi duyệt · Gợi ý cả tuần · Duyệt & công bố · Trả lại… · Rút lại để sửa · Mở Đăng ký suất tuần · Xuất thực đơn tuần (Excel) · Nhập từ Excel (theo mã menu) · Xóa trắng tuần · Mở Menu món ăn.

**Dải trạng thái:** tuần ‹ › (mặc định tuần sau; **Về tuần sau**) · nhãn trạng thái · số thực đơn · các bước Nháp › Chờ COO duyệt › Đã công bố · hạn duyệt · nhãn **Đủ 28 ô / n ô trống** · **n ô lặp menu** · **n ô món chính trùng** · **FC TB** (trung bình 28 ô / mục tiêu ≤ 55 %) · người lập.

**Tạo thực đơn tuần** (tuần chưa có): **Gợi ý cả tuần từ Menu món ăn** (mặc định) · **Khung trống** · **Nhân bản tuần chọn**.

**Gợi ý cả tuần:** điền 28 ô, mỗi ngày Trưa và Tối khác menu, ưu tiên menu chưa dùng trong tuần và lâu chưa dùng nhất; chỉ lấy menu **Đang hoạt động**, gắn đúng bữa, mọi món có công thức khóa và còn hoạt động. Menu món ăn không đủ cho 1 tuần không lặp → ô **lặp menu** tô vàng + thông báo "tạo thêm menu ở Menu món ăn hoặc chọn tay".

**Tab Lịch tuần:** bảng 4 bữa × 7 ngày (điện thoại: thẻ theo ngày). Mỗi ô: tên menu · các món · giá NL / suất · FC % · nhãn (lặp menu, món chính trùng, chờ duyệt đổi, đã đổi). Cột bữa ghi giá suất chuẩn (chưa đặt: "chưa đặt giá chuẩn" – FC tính theo giá bình quân hợp đồng).
- **Nháp, có quyền Sửa:** bấm ô → hộp **Chọn menu** (tìm theo mã / tên; mỗi dòng: giá NL, FC %, lần dùng gần nhất; xếp menu chưa dùng lên trước; menu vượt giới hạn / đã dùng ở bữa khác cùng ngày bị chặn có lý do) → chọn là lưu. Có nút **Bỏ menu của ô**.
- **Đã gửi / công bố / chỉ xem:** bấm ô → xem các món; thực đơn đã công bố có nút **Đổi món** từng món (mục 4.6).

**Tab Menu thêm theo khách:** danh sách menu LC2 trở lên khách đã đăng ký trong tuần (chỉ xem – thêm ở Đăng ký suất tuần). Bữa có **hơn 3 menu** (mặc định + menu thêm của các khách) hiện cảnh báo vàng đầu màn – bếp nấu nhiều loại. **Tab Giá vốn & biên (MENU-SET-4, D-207 j):** 4 thẻ Suất đặt · Doanh thu (suất × đơn giá dòng đơn, chưa VAT) · Giá vốn NL (giá nguyên liệu chuẩn của menu) · Biên (+ FC); bảng **Theo menu** và **Theo khách** (suất, doanh thu, giá vốn, biên, FC – đỏ khi vượt mục tiêu). Đơn chưa chọn menu tính theo menu mặc định. **Tab Đổi món:** mục 4.6. **Tab Lịch sử:** gợi ý, gửi duyệt, rút lại, trả lại (lý do), duyệt & công bố – ai, lúc nào.

**Excel (theo mã menu):** **Xuất thực đơn tuần (Excel)** = mẫu sheet "1. Menu" (Bữa · Mã bữa · T2…CN, mỗi ô "MS-xxxxx · Tên menu") + sheet "2. Menu món ăn" (menu dùng được). **Nhập từ Excel** → hộp xem trước: ô khớp mã (hoặc đúng tên duy nhất) màu xanh; lỗi đỏ có lý do (không tìm thấy / không dùng được / không gắn bữa / vượt giới hạn / trùng menu trong ngày) → **Ghi n ô** chỉ ghi ô hợp lệ. Mẫu cũ theo từng món bị từ chối ("mẫu cũ – tải mẫu mới").

**Quyền:** Sửa màn Thực đơn tuần (NV kinh doanh, Bếp trưởng, COO, CEO) lập / sửa / gửi / rút lại; **Duyệt** (COO; CEO từ 15:00 Thứ 6 tuần trước) duyệt & công bố / trả lại; người lập không tự duyệt; các vai trò khác chỉ xem (máy chủ chặn).

### 4.4a Thực đơn tuần nhiều lựa chọn (NLC, D-229 – tuần lập mới khi quản trị bật Kế hoạch tuần)
Mọi tuần lập mới, kể cả tuần nhân bản, dùng **bảng nhiều lựa chọn**; không còn chọn kiểu Theo menu / Từng món. Tuần cũ còn Nháp được chuyển sang bảng này (không mất món, không mất suất). Tuần đã gửi duyệt, đã công bố, đang chạy hoặc đã qua giữ cách cũ để tra soát.
- **Sáng, Đêm:** dòng **Đồ uống cả ngày** + các lựa chọn. Mở sẵn **Sáng 3, Đêm 2**; bấm **+ Thêm lựa chọn** tới tối đa 5, mỗi lựa chọn 2 dòng *Món chính*, *Món kèm*. Lựa chọn chỉ có món chính + đồ uống **không báo thiếu món**.
- **Trưa, Tối:** **Menu chính** (7 dòng) + **Menu phụ 1, 2 …** (tổng tối đa 5). Ô menu phụ chưa khai hiện chữ mờ *Như menu chính* – menu phụ **tự theo menu chính** (sửa món ở menu chính thì menu phụ đổi theo); chỉ khai dòng khác (vd món chính). Ô đã khai riêng thì không đổi theo.
- Dòng đầu mỗi lựa chọn: **giá thành · FC** từng ngày, tính riêng từng lựa chọn. Món chưa có giá: ghi **thiếu giá n món** và chưa hiện FC.
- **Chép tuần trước** (nút **⋯**): lấy món của tuần liền trước cho các ngày chưa khóa. Hệ thống hỏi lại trước khi thay. Ngày đã khóa, ngày Không phục vụ, menu riêng của khách và lựa chọn đang có khách đăng ký được giữ nguyên.
- **+ Thêm lựa chọn / menu phụ**; nút **−** bỏ lựa chọn (có suất → hỏi lần hai, suất về menu chính). Lựa chọn về 0 suất **vẫn còn** trong thực đơn.
- **Gợi ý:** cả tuần hoặc một bữa (bữa khác không đổi), chỉ điền ô trống hoặc gợi ý lại; sáng / đêm không trùng món chính giữa các lựa chọn trong ngày.
- **Excel:** *Tải mẫu* / *Nhập Excel* theo dạng tệp thực đơn – mỗi bữa một sheet, cột Thứ · Món · Lựa chọn 1 … 5.
- **Sau công bố:** Đổi món / Đổi cả menu / Bổ sung món theo **đúng lựa chọn** của ô. Đổi món ở menu chính → suất menu phụ đang theo menu chính cũng đổi theo.
- **Duyệt:** bảng so sánh ở bước Trình duyệt ghi rõ lựa chọn bị đổi, vd **"Menu phụ 2, Trưa T4"**.
- **Mua, nấu:** mỗi món tính đúng số suất của các lựa chọn có món đó (vd 100 suất menu chính + 20 suất menu phụ 1: món chính menu chính 100, món chính menu phụ 20, canh / rau / cơm 120); đồ uống cả ngày = tổng suất của bữa.

### 4.5 Thực đơn riêng cho khách – đã bỏ (UI-6.12, D-90)
- **Không còn thực đơn riêng theo khách**: mọi khách dùng **thực đơn chung Đã công bố** của tuần. Mục menu "Thực đơn riêng cho khách" đã ẩn; dữ liệu phân công cũ giữ lại nhưng không dùng.
- Khách cần đổi món cho một đơn / ngày / ca: dùng **Yêu cầu đổi món** (4.6).

### 4.6 Đổi món – trên màn Thực đơn tuần (UI-6.13, D-91)
Mục menu "Yêu cầu đổi món" **đã ẩn**; link cũ mở màn **Thực đơn tuần**, tab **Đổi món**.

**Khóa thực đơn tuần sau (SCB-3.3b, D-162 h – khi công ty bật):** Thứ 6 17:00 (cấu hình) thực đơn tuần sau **khóa sửa** để Mua hàng chốt đơn mua tuần (Thứ 7 17:00). Màn Thực đơn tuần hiện dòng "khóa sửa lúc …" trước mốc và "đã khóa …" sau mốc; hệ thống nhắc 9:00 hôm trước và ngày khóa. Sau khóa không đổi menu ở ô / nhập Excel – chỉ **Đổi món ngày này** (có duyệt).

**Đổi cho mọi khách (3 thao tác):** thực đơn **Đã công bố / Đã duyệt** → bấm ô món → hộp **Đổi món ngày này** ngay dưới ô (ô ở cuối màn thì hộp mở lên trên; hộp luôn nằm trong màn, danh sách dài cuộn trong hộp, nút Hủy / Gửi ghim đáy hộp; chạm mở hộp không tự bật bàn phím – chạm ô tìm khi cần gõ; RESP-1.5):
1. **Chọn món thay:** 5 gợi ý (cùng nhóm → có công thức khóa → chưa dùng 14 ngày → giữ FC; hiện giá vốn + FC% mới), gõ để tìm món khác.
2. **Lý do*:** Thiếu nguyên liệu / Giá tăng / NCC giao lỗi / Chất lượng nguyên liệu / Khác + ghi chú.
3. **Gửi.**

Hệ thống tự xác định ngày, buổi, lựa chọn và **mọi đơn của mọi khách** dùng thực đơn đó. Trước khi gửi hiện **"Ảnh hưởng N khách · M suất"**; không chọn đơn, không nhập số suất.

**Tự duyệt** khi đủ cả 4 điều kiện:
- món thay **cùng nhóm món**;
- **có công thức khóa**;
- **FC% suất không vượt mục tiêu**;
- **trước giờ chốt** (20:00 hôm trước).

Đủ điều kiện → ghi "Hệ thống tự duyệt", áp ngay. Thiếu điều kiện → hộp ghi rõ lý do, yêu cầu **Chờ duyệt** ở **Phê duyệt › Yêu cầu đổi món** (COO).

**Sau khi duyệt:**
- ô thực đơn hiện **món mới + nhãn "đã đổi"** (rê chuột: món cũ, số yêu cầu, lý do); ô đang chờ có nhãn "chờ duyệt đổi";
- kế hoạch sản xuất ngày đó còn Nháp → tự chuyển món trong kế hoạch, mọi lần tính lại nhu cầu dùng món mới;
- kế hoạch đã phát hành → bếp xử lý tay theo chi tiết yêu cầu.

**Khách xin đổi riêng (KD, trên trang chi tiết đơn):** nút **Đổi món** → chọn **món cần đổi** (món của đơn theo buổi / lựa chọn) → chọn **món thay** (5 gợi ý) → **số suất** (mặc định cả lựa chọn; sửa nếu đổi một phần) → **nguồn** (Điện thoại / Email / Zalo / Trực tiếp) + ghi chú → tùy chọn **Áp cho các đơn của khách từ … đến …** (hệ thống tìm mọi đơn còn mở của khách có món đó, mỗi đơn sửa được món thay) → **Gửi**. Mỗi đơn một yêu cầu; tự duyệt từng ô theo 4 điều kiện trên, còn lại COO duyệt. Quyền: Sửa màn Đơn đặt suất.

**Từ D-224 (TDM):**
- Đổi món áp **đúng bữa và đúng lựa chọn** của ô (món có ở cả Trưa và Tối: đổi ở Tối không đổi Trưa), cho **mọi suất kể cả suất tăng sau khi đổi**. FC mục tiêu **65 %** (vượt → COO duyệt). Nguyên liệu món cũ đã có **phiếu mua** cho ngày đó → hộp đổi hiện số phiếu để báo Mua hàng điều chỉnh. Báo suất cho khách lấy món **sau khi đổi**.
- **+ Bổ sung món** (ô đã công bố, kể cả bữa chưa có món): chọn món → xem ảnh hưởng → **Gửi duyệt** – luôn **COO duyệt**; duyệt xong món thêm cho mọi suất của bữa, nhu cầu mua / sản xuất tính lại. Sau 20:00 hôm trước hộp báo **"Không kịp mua"** (chỉ dùng hàng tồn – COO quyết).
- **Đổi cả menu** (chỉ tuần **Theo menu**): bấm ô → **Đổi cả menu** → chọn menu mới (giá vốn, FC, nhãn vượt trần) → bảng *Menu đang có ↔ Menu mới* + ảnh hưởng + tự duyệt / "Cần COO duyệt: …" + phiếu mua đã gom → Lý do → **Gửi**. Một yêu cầu cho cả bữa, chỉ ngày đó; cùng luật tự duyệt như đổi món (đủ công thức khóa, FC, trần, trước giờ chốt). Ô hiện "chờ duyệt đổi menu" / "đã đổi menu".
- Hôm nay và ngày đã qua: không đổi / bổ sung được.

**Tab Đổi món:** mọi yêu cầu có ngày ăn trong tuần (kể cả yêu cầu cũ theo đơn): số, ngày ăn, món cũ → món mới, phạm vi (Mọi khách / Khách X), số suất, lý do, trạng thái, người duyệt ("Hệ thống tự duyệt").

**Quyền:** người có quyền Thêm ở màn Thực đơn tuần (NV kinh doanh, Bếp trưởng, COO, CEO); duyệt: COO.

### 4.7 Kế hoạch sản xuất – `prod-plan`
**SX-1 (D-191, 13/12/2026) – luôn ra lệnh phần làm được (thay phần "Bị giữ lại / Xem lý do / Vẫn duyệt" bên dưới):**
- Job sau chốt đơn (20:00) tự lập → duyệt → **ra lệnh theo (ca × món)**. Món chưa có công thức khóa **chỉ món đó chờ** (Bếp trưởng khóa công thức → hệ thống tự ra lệnh món đó); thiếu nguyên liệu / thiếu quy đổi đơn vị → **vẫn ra lệnh** + cảnh báo + thẻ việc Mua hàng / Kho; giờ ca đã qua → vẫn ra lệnh, mẻ đánh dấu trễ. Không còn giữ cả ngày chờ COO.
- Đầu màn: chỉ số gọn *Hôm nay dd/MM: n lệnh · x / y món* · *n việc cần xử lý* · *Chốt đơn dd/MM lúc HH:mm*; nút **Tính lại ngày…** (quyền Sửa).
- Tab **Cần xử lý** (mở mặc định khi có việc): mỗi dòng một việc – **Món chờ** (nút *Mở công thức* – Bếp trưởng) · **Thiếu NL** (nút *Xem thiếu* – bảng nguyên liệu cần / đã giữ / thiếu, số kiểu Việt 486,68 kg) · **Chưa phát hành / Sửa tay** (nút *Phát hành*) · **Chưa có kế hoạch** (đơn đã chốt nhưng ngày chưa có thực đơn – kiểm thực đơn rồi *Lập lại*). Lọc *Loại việc*, *Ai xử lý*. Việc cũng hiện ở **Việc của tôi** của Kế hoạch / Bếp trưởng.
- Tab **7 ngày tới**: bảng ca × ngày – ô xanh = đã ra lệnh (suất đã chốt), cam = ra lệnh một phần, xám = số dự kiến (đơn chưa tới giờ chốt – bình thường); dòng *Trạng thái* + *Tổng suất*; bấm ngày → Bảng sản xuất ngày.
- Tab **Danh sách kế hoạch** (trạng thái "Ra lệnh một phần (x/y món)") · **Nhật ký tự động** (14 ngày).
- **Bảng sản xuất ngày** (trang chi tiết): đầu trang ghi **suất ăn đã chốt** (cùng số màn 7 ngày) và phụ "n phần món" (tổng suất từng món – một suất ăn gồm nhiều món); sau **Duyệt / Ra lệnh** trang giữ nguyên + thông báo.

**(Cách cũ trước SX-1 – tham khảo)**
**Tự lập, tự phát hành (BIZ-2.4):** chốt đơn (job 20:00 hoặc nút **Chốt đơn theo ngày**) → hệ thống tự **lập kế hoạch → duyệt → phát hành** mọi ca có nhu cầu (lịch ngược, mẻ, giữ chỗ như phát hành tay) và tạo **phiếu xuất Nháp theo ca** cho kho (BIZ-2.5). **Không tự phát hành** (kế hoạch giữ Nháp, thông báo 🔴 Kế hoạch + COO kèm lý do) khi: kế hoạch đã **sửa tay**, món **chưa có công thức khóa**, **thiếu nguyên liệu** sau giữ chỗ, mẻ **không kịp giờ xuất bếp**. Kế hoạch đã duyệt / phát hành tay trước đó → hệ thống không lập lại. Ghi chú kế hoạch có dòng "Hệ thống tự …".
**Đơn chốt muộn (D-78):** đơn được duyệt sửa / thêm sau giờ chốt hoặc đơn bù khi kế hoạch đã phát hành → hệ thống tự sinh **lệnh + mẻ bổ sung** gắn kế hoạch đó (nhãn 🔴 *Bổ sung sau chốt* / *Đơn bù*, xếp đầu ô trên bảng điều độ, không kịp lịch → bắt đầu ngay), giữ chỗ nguyên liệu và tạo phiếu xuất Nháp; thông báo Kế hoạch, bếp, điều phối.

**Màn "7 ngày tới" (UI-6.23, D-104) – mở mặc định.** **Một kế hoạch mỗi ngày sản xuất** (không tách theo đơn vị – trước đây chọn Đơn vị sinh kế hoạch thứ 2 → nấu gấp đôi). Hệ thống tự lập, tự duyệt và ra lệnh sau chốt đơn; màn này chỉ cho thấy **ngày nào cần người bấm**.
- Đầu màn: kỳ 7 ngày từ hôm nay, ◀ ▶ đổi 7 ngày, nút **7 ngày tới** quay về. Dải 4 bước **Chốt đơn → Lập kế hoạch → Duyệt → Ra lệnh SX theo ca**, mỗi bước ghi số việc và có nút cho ngày sớm nhất cần xử lý. 4 chỉ số: Suất đã chốt (7 ngày) · Suất chưa chốt · Ngày cần xử lý · Ca đã ra lệnh SX (x / y).
- Bảng **ngày × dòng**: tiêu đề cột = ngày + nhãn (Đã ra lệnh · Đã duyệt · Nháp · Bị giữ lại · Chưa có kế hoạch · Chưa chốt đơn). Dòng **Việc cần làm** – mỗi ngày đúng 1 việc:

  | Ngày đang… | Nút | Khi nào phải bấm |
  |---|---|---|
  | Bị giữ lại (hệ thống không tự duyệt) | **Xem lý do** | Luôn – xem nguyên liệu thiếu / món thiếu công thức khóa, rồi xử lý hoặc **Vẫn duyệt** |
  | Nháp | **Tính lại** (chữ nhỏ "+N suất chốt sau lần lập") | Khi có đơn chốt thêm sau lần lập, hoặc kế hoạch lập trước giờ chốt |
  | Đã duyệt, còn ca chưa ra lệnh | **Ra lệnh n ca** | Khi sẵn sàng nấu (thường sau khi hàng về) |
  | Chưa có kế hoạch nhưng đã có đơn chốt | **Lập trước** (chữ nhỏ "Còn N suất chưa chốt") | Chỉ khi cần mua / chuẩn bị sớm hơn giờ chốt |
  | Đã ra lệnh đủ ca | **Xem** | Không cần làm gì |
  | Chưa có đơn chốt | chữ "Tự lập sau chốt 20:00" | Không cần làm gì |

  Nhóm dòng mở / gập: **Đơn hàng (suất)** – Đã chốt / Chưa chốt; **Kế hoạch theo ca (suất)** – mỗi ca một dòng, màu theo trạng thái ca (chú thích màu trên bảng); **Món · lệnh sản xuất** – số món, số lệnh SX. Cột cuối **Cả 7 ngày**. **Ô không sửa trực tiếp** (sửa tay làm hệ thống không tự ra lệnh – sửa ở trang chi tiết kế hoạch); bấm ô → **hộp chi tiết ngày** (số kế hoạch, suất, món, bảng ca; ngày bị giữ lại có lý do + bảng nguyên liệu thiếu: Cần · Giữ được · Thiếu · **Đang về** (đơn mua đang mở, ngày giao dự kiến) và nút **Mở tính nhu cầu nguyên liệu** · **Mở kế hoạch** · **Vẫn duyệt**).
- **Lập / Tính lại:** máy chủ tự quyết – mọi đơn của ngày đã chốt → chạy đúng luồng tự động sau chốt (đủ công thức và nguyên liệu thì tự duyệt + ra lệnh; không đủ thì giữ Nháp kèm lý do); ngày còn đơn chưa chốt → chỉ lập **Nháp** (kế hoạch tự tính lại khi chốt 20:00). Còn Nháp → mở trang chi tiết kế hoạch.
- **Vẫn duyệt** (quyền Duyệt "Phê duyệt › Kế hoạch sản xuất", mặc định COO / CEO): duyệt khi thiếu nguyên liệu – lệnh SX vẫn ra, phần thiếu kho giữ chỗ bổ sung khi hàng về.
- Quyền: Xem màn = xem 7 ngày tới + hộp chi tiết; **Lập / Tính lại**, **Ra lệnh** cần quyền Sửa `prod-plan` (OPS-PLAN); **Vẫn duyệt** cần quyền Duyệt (COO). Bếp (OPS-KIT) chỉ xem.
- Điện thoại: bảng cuộn ngang, cột tên dòng đứng yên.

**Tab Danh sách kế hoạch:** Số kế hoạch, Ngày SX, Số món, Tổng suất, Số lệnh SX, Trạng thái. **Không có nút Tạo mới / Lập từ đơn hàng** (kế hoạch do hệ thống lập, mỗi ngày một bản – lập sớm bằng **Lập trước** ở 7 ngày tới). Dòng Nháp có **Duyệt** (người có quyền Duyệt); dòng **Đã duyệt** (còn ca chưa ra lệnh) có **Ra lệnh SX** → hệ thống sinh **lệnh sản xuất** + **mẻ nấu** theo ca và dây chuyền (lịch ngược từ giờ xuất bếp), chụp định lượng công thức và **giữ chỗ nguyên liệu**. Đơn hàng của ngày → **Đang sản xuất**.

**Tab Nhật ký tự động:** các lần hệ thống tự lập / tự duyệt / ra lệnh / giữ lại trong 14 ngày (7 ngày trước + kỳ đang xem) – ngày, kế hoạch, trạng thái, việc hệ thống đã làm.

**Xuất phiếu sản xuất:** nút xuất trên mỗi dòng → tải phiếu sản xuất.

**Bảng sản xuất ngày (UI-6.24, D-105)** – trang chi tiết kế hoạch (mở từ màn 7 ngày tới / danh sách kế hoạch / nút **Bảng sản xuất ngày** ở Mẻ nấu): theo dõi một mạch **Kế hoạch → lệnh → mẻ** của cả ngày.
- Đầu trang: số kế hoạch, ngày, nhãn trạng thái; nút theo việc được phép: **Duyệt kế hoạch** · **Ra lệnh n ca** · **Phiếu sản xuất**. 4 chỉ số: Suất kế hoạch · Mẻ xong / tổng · Mẻ chờ QC / bị loại · Lệnh đã đóng / tổng.
- **Ma trận Món × Ca** (nhóm theo nhóm món, mở / gập, có dòng tổng; cột cuối Cả ngày): mỗi ô = số suất của món trong ca, chữ nhỏ "x/y mẻ xong"; màu: xám gạch = kế hoạch chưa ra lệnh · xanh dương = chờ nấu · cam = đang nấu · vàng = chờ QC · xanh lá = đạt / đã đóng gói · đỏ = có mẻ loại hoặc tạm giữ. Rê chuột: số lệnh, dây chuyền, giờ bắt đầu – xong dự kiến. **Ô không sửa trực tiếp.**
- Bấm ô → **hộp chi tiết lệnh** (món × ca): bảng mẻ (bấm số mẻ mở trang mẻ), giữ chỗ nguyên liệu (cần · đã giữ · thiếu), phiếu xuất, chênh lệch tiêu hao + giá thành khi lệnh đã đóng; nút **Giữ chỗ bổ sung** · **Tính giá thành** · **Hủy lệnh** (lý do) · **Mở trang lệnh**.
- Tab **Nguyên liệu & giữ chỗ** (gộp theo nguyên liệu cả ngày) · **Chênh lệch & giá thành** (theo lệnh) · Chứng từ liên quan · Tài liệu · Lịch sử.
- **Không tạo lệnh sản xuất tay:** lệnh + mẻ chỉ sinh khi **Ra lệnh** kế hoạch (mỗi món × ca = 1 lệnh); ngoại lệ có sẵn: đơn chốt muộn → lệnh bổ sung, **Nấu thêm** ở mẻ.
- **Lệnh tự đóng:** mẻ cuối của lệnh đóng gói / loại → lệnh Hoàn thành → hệ thống **tự Đóng** (chênh lệch tiêu hao, giá thành thực tế, trả nguyên liệu giữ chỗ dư). Lỗi khi tự đóng không làm hỏng thao tác mẻ – job **"Đóng lệnh sản xuất đã xong"** 22:00 đóng lại các lệnh còn sót và gửi **1 tin** chênh lệch vượt ngưỡng của ngày cho Bếp trưởng + COO. Tắt tự động (cấu hình `ProductionAutoCloseOrder`) thì dùng nút **Đóng lệnh** ở trang lệnh.

**Trang chi tiết (UI-6):** bấm 1 kế hoạch → trang `#/prod-plan-detail?id=…`: thanh bước Nháp → Đã duyệt → Đã phát hành → Hoàn thành; nút **Duyệt kế hoạch** (Nháp, người có quyền Duyệt), **Ra lệnh SX** (Đã duyệt), **Phiếu sản xuất**; 4 chỉ số Tổng suất, Ca đã phát hành, Lệnh SX (mẻ đạt), Giữ chỗ thiếu. Tổng quan có khối **Theo ca** và **Món & suất**; tab **Lệnh sản xuất**, **Mẻ** (bấm dòng → trang lệnh / mẻ), **Giữ chỗ nguyên liệu**. Kế hoạch hệ thống giữ Nháp *chờ COO duyệt* có tag **Chờ COO duyệt**, lý do, và tab **Duyệt**. "← Danh sách" quay lại đúng bộ lọc / trang / vị trí cuộn; Ctrl + bấm hoặc chuột giữa → mở tab mới; tab chung **Chứng từ liên quan / Tài liệu / Lịch sử**. Quyền = quyền xem màn danh sách. Chế độ DEMO vẫn mở ngăn chi tiết.

### 4.8 Lệnh sản xuất – trang lệnh (mục menu đã ẩn – UI-6.24)
Không còn mục menu riêng: mở lệnh từ **Bảng sản xuất ngày** (bấm ô → Mở trang lệnh), từ mẻ hoặc tìm kiếm; link cũ `#/prod-order?id=` mở trang lệnh, `#/prod-order` mở Kế hoạch sản xuất. Không có nút Tạo mới / Sửa chung – chỉ **Người phụ trách** và **Ghi chú** sửa tại chỗ (link **Sửa** cạnh 2 ô này, ô chọn nhân viên có tìm). Trang lệnh:
- Tab **Mẻ & nguyên liệu**: mẻ (số, kế hoạch, thực tế, bắt đầu, trạng thái, QC), định lượng lúc phát hành, giữ chỗ nguyên liệu (cần / đã giữ / thiếu), phiếu xuất.
- Tab **Giá thành & chênh lệch**: NVL, nhân công, chi phí chung, hao hụt, khác, tổng, giá thành / phần so với chuẩn; chênh lệch tiêu hao từng nguyên liệu.
- Nút:
  - **Tính giá thành** (lệnh Đang SX / Hoàn thành / Đóng) – ghi đè lần tính trước.
  - **Đóng lệnh** (lệnh Hoàn thành – chỉ khi tắt tự đóng hoặc tự đóng lỗi) – tính chênh lệch tiêu hao, giá thành, giải phóng giữ chỗ dư; không mở lại được. Bình thường hệ thống **tự đóng** khi mẻ cuối xong.
  - **Hủy lệnh** (Kế hoạch / Phát hành, chưa mẻ nào bắt đầu) – bắt buộc lý do ≥ 3 ký tự; mẻ + phiếu xuất nháp bị hủy, giữ chỗ được giải phóng.
- Lỗi: *Lệnh … đã có mẻ bắt đầu nấu – không hủy được (mẻ không đạt thì dùng Loại mẻ)*, *Lệnh … đã xuất kho – hủy phiếu xuất trước khi hủy lệnh*.

**Trang chi tiết (UI-6):** chế độ dữ liệu thật, bấm 1 lệnh → trang `#/prod-order-detail?id=…` thay ngăn chi tiết: thanh bước Kế hoạch → Phát hành → Đang SX → Hoàn thành → Đóng; cùng 3 nút trên; 4 chỉ số Mẻ đạt, Suất đạt, Giữ chỗ thiếu, Giá thành / phần (đỏ khi cao hơn chuẩn); Tổng quan có bảng mẻ (bấm → trang mẻ); 2 tab như trên. "← Danh sách" quay lại đúng bộ lọc / trang / vị trí cuộn; Ctrl + bấm hoặc chuột giữa → mở tab mới; tab chung **Chứng từ liên quan / Tài liệu / Lịch sử**. Quyền = quyền xem màn danh sách. Chế độ DEMO vẫn mở ngăn chi tiết.

### 4.9 Hao hụt – `prod-waste` (mục menu đã ẩn – SX-1.4: xem / ghi / xuất Excel ở **Sản xuất › Sổ sản xuất › Hao hụt suất**, HDSD 07 mục 4.00)
- Lọc **Kỳ** từ – đến (mặc định 30 ngày), **Loại hao hụt**; tổng suất / kg + top loại.
- Khối **Tổng hợp hao hụt 30 ngày**: chip **Theo loại / Theo món / Theo ca / Theo ngày** + biểu đồ.
- **Tạo mới** → hộp **Ghi hao hụt**: Mẻ / Lệnh / Món (chọn ít nhất 1), Ca, **Loại hao hụt*** (Nấu dư, QC loại, Hư hỏng, Hao hụt sơ chế, Khách trả lại, Hỏng / loại khi đóng gói), Số suất và / hoặc Khối lượng (kg), Lý do, Cách xử lý → **Ghi hao hụt**.
- *Nhập số suất hoặc khối lượng hao hụt (lớn hơn 0)*, *Chọn mẻ, lệnh sản xuất hoặc món bị hao hụt*.

### 4.10 Giá thành thực tế – `cost-actual`
- Lọc ngày sản xuất, món. Biểu đồ cơ cấu (NVL / nhân công / chung / hao hụt / khác), so với giá thành chuẩn.
- **Tính giá thành lệnh**: chọn lệnh (Đang SX / Hoàn thành / Đóng) → **Tính giá thành**. **Tính lại** trên từng dòng.
- Giá thực tế / phần đỏ = cao hơn chuẩn.

### 4.11 Giá vốn suất & lãi gộp – `cost-meal`
- Lọc ngày ăn (≤ 92 ngày). Thẻ: số đơn đã tính, giá vốn / suất, doanh thu, lãi gộp.
- **Tính giá vốn cho đơn**: chọn đơn **Đã giao / Đã đối soát** → **Tính giá vốn**. **Tính lại** / 🔍 xem chi tiết trên dòng (từng bữa, từng món, nguồn giá: thực tế / chuẩn / chưa có).
- Cảnh báo: *Đơn chưa đối soát – suất nhận lấy theo POD*, *Món … dùng giá thành chuẩn*, *không có giá thành – giá vốn tính 0*.

## 5. Trạng thái

| Chứng từ | Luồng |
|---|---|
| Công thức | Nháp → Chờ duyệt → Đã duyệt → Đã khóa (đang áp dụng) → Hết dùng |
| Thực đơn | Nháp → Đã duyệt → Đã công bố → Hết hiệu lực |
| Yêu cầu đổi món | Chờ duyệt → Đã duyệt / Từ chối / Đã hủy |
| Kế hoạch SX | Nháp → Đã duyệt → Đã phát hành → Hoàn thành |
| Lệnh SX | Kế hoạch → Phát hành → Đang SX → Hoàn thành → Đóng; Hủy |
| Giá thành chuẩn | Đang dùng → (tính lại) ngừng hiệu lực |

## 6. Lỗi / cảnh báo thường gặp

| Thông báo | Cách xử lý |
|---|---|
| Không có đơn Đã xác nhận / Đã chốt nào của ngày … có thực đơn cho ngày đó | KD chưa xác nhận đơn hoặc khách chưa được gán thực đơn |
| Kế hoạch … đang … – không sinh lại được | Kế hoạch đã duyệt – không lập lại |
| Kế hoạch … đã tính nhu cầu nguyên liệu – tính lại bằng MaterialRequirement/Calculate | Kế hoạch mua tự tính lại (job 20:15 / 20:30); cần ngay → Mua hàng bấm **⋯ › Tính lại ngay** hoặc **Tính bổ sung** ở khung ngày sản xuất (màn Kế hoạch mua) |
| Kế hoạch chưa có dòng món có số phần lớn hơn 0 | Không có suất – không duyệt được |
| Món chưa có công thức đã khóa / đã duyệt – không phát hành được: … | Hoàn tất công thức cho món |
| Cảnh báo: món … dùng công thức Đã duyệt chưa khóa | Nên khóa công thức trước khi ra lệnh |
| Ca … của kế hoạch đã phát hành / Mọi ca có nhu cầu của kế hoạch đã phát hành | Đã ra lệnh rồi |
| Không xác định được giờ xuất bếp… | Điểm giao chưa có giờ giao, ca chưa có giờ bắt đầu – bổ sung danh mục |
| Bạn không có quyền … (duyệt kế hoạch / thực đơn / khóa công thức) | Việc của COO / CEO |

## 7. Trên điện thoại (bot Telegram đã ngừng từ 21/12/2026 – D-208)

- Mở web trên điện thoại (giao diện co giãn): việc hôm nay ở **Trang chủ** và **Việc của tôi**; thao tác làm trên các màn ở mục 2 – 4.
- Kế hoạch ngày mai, thực đơn đang áp dụng, hao hụt 7 ngày, giá thành suất: xem trên các màn ở mục 2.
- Thông báo (qua thông báo web (`00_CHUNG.md` mục **Thông báo sau khi bỏ bot**)): thiếu nguyên liệu sau MRP, thực đơn công bố, kết quả duyệt.
