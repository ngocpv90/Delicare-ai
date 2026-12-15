# DMTC-1 – Danh mục Món ăn + Nguyên liệu kiểu danh sách → chi tiết (D-168)

Ngày: 2026-12-10 · Nhánh `feat/DMTC-1-danh-muc` · Mockup đã duyệt: `docs/frontend-handoff/assets/danh-muc-tra-cuu/index.html` (bản 2)

**Chỉ sửa giao diện.** Không thêm bảng, cột, API hay SP. Dữ liệu đọc từ API đã có: `Dishe` / `Recipe` / `RecipeLine` / `Ingredient` / `IngredientCategorie` / `SupplierMaterial` / `Supplier` (GetAllData), `Dish/GetOverview`, `Ingredient/GetOverview`.

## 1. Khung chung (áp cho mọi màn)
| Thành phần | Tệp | Nội dung |
|---|---|---|
| Hàm gấp dấu | `core/util.js` | `UTIL.fold(s)` (bỏ dấu, đ → d, chữ thường, giữ độ dài), `UTIL.foldToks(q)`, `UTIL.markIn(root, toks)` (tô `<mark>` chữ khớp, bỏ qua nút / ô nhập). |
| Tìm không dấu | `core/ui.js` `UI.table` | **Mọi bảng** dựng bằng `UI.table` / `APP.genericList` tìm theo từng từ, không cần dấu ("ca chim kho" ra "Cá chim kho…"); chữ khớp tô vàng. |
| Danh sách kiểu mới (`list2`) | `core/ui.js`, `core/app.js` `genericList` | Bật theo từng màn qua `opt.list2 = { item, placeholder, tabs:[{k,label,pred,warn}], filters:[{k,label,get,order,fmt,foot,onFoot}], searchText }`:<br>• ô tìm 300 px + nút lọc thả xuống chọn nhiều (số đếm theo các lọc khác, ô tìm khi > 8 lựa chọn, "Bỏ chọn");<br>• thẻ lọc có ✕ + "Xóa tất cả"; tab lọc nhanh có số, thay thẻ chỉ số;<br>• số kết quả; 25 / 50 / 100 dòng (mặc định 50);<br>• nhớ tìm / lọc / tab / trang khi quay lại;<br>• `UI._nav[màn]` = danh sách Id đang lọc và sắp xếp, dùng cho ‹ ›. |
| Trang chi tiết | `modules/detail-page.js` `D.page`, `detail360.js` `D.buildTabs` | Tùy chọn mới:<br>• `nav: true`: "Danh sách" · ‹ n / N › · phím ← →, theo danh sách vừa lọc;<br>• `alerts: d => [{ text, tone, btn: { label, tab } }]`: nút mở tab theo nhãn;<br>• `side: d => D.side([{ title, rows } \| { title, stats }])`: cột trái 1/3, tab ở cột phải 2/3;<br>• `noOverview`.<br>Trang **giữ tab đang mở** khi vẽ lại (bảng đệm tải xong). |
| Ô gợi ý tìm không dấu | `core/ui.js` `UI.suggest(input, items)` | Thay `<datalist>` của trình duyệt (không khớp "suon" với "Sườn"). ↑ ↓ Enter chọn, Esc đóng. Chọn thì ghi `value` và phát sự kiện `change`, nên mã cũ giữ nguyên. |
| Menu trái | `core/app.js` | Nút "‹ Thu gọn" ở chân menu (chỉ máy tính ≥ 1200 px). Trạng thái thu gọn nhớ ở `localStorage['dc.sideCollapsed']`. Ngăn kéo < 1200 px không đổi. |

## 2. Màn Nguyên liệu (`scm-ingredient`, `modules/group-panel.js`)
- **Bỏ** cột nhóm bên trái, thẻ chỉ số, khung ghi chú. **"Quản lý nhóm"** mở hộp thoại (`APP.groupsModal`) dùng lại `UI.groupPanel` (đổi tên / ngừng / thêm nhóm).
- **Tab:** Tất cả · Chưa có giá NCC · Chưa dùng trong công thức · Chỉ 1 NCC.
- **Lọc:** Nhóm (chân: "Quản lý nhóm…") · Bảo quản · Nhà cung cấp (tên đầy đủ) · Dạng · Trạng thái.
- **Cột:** Mã · Tên (+ nhãn Cần sơ chế / Đã sơ chế) · Nhóm · ĐVT · Bảo quản · NCC ưu tiên (+n) · Đơn giá / ĐVT · Dùng trong.
- Giá chỉ tính bảng giá **đang hiệu lực**. NCC ưu tiên = dòng có cờ Ưu tiên, không có thì lấy NCC rẻ nhất.
- **Quyền:** cột giá / NCC chỉ hiện khi có quyền xem `scm-supplier-material`; "Dùng trong" chỉ hiện khi có quyền xem `menu-recipe`.
- **Trang chi tiết** `scm-ingredient-detail`:
  - Cột trái: Thông tin chung + Chỉ số (giá NCC ưu tiên, số NCC có giá, chênh rẻ – đắt, tồn khả dụng, giá mua gần nhất).
  - Cảnh báo:
    - chưa có giá (dạng sơ chế thì báo giá tính theo dạng thô);
    - NCC ưu tiên đắt hơn NCC rẻ nhất.
  - Tab:
    - **Giá nhà cung cấp** (rẻ → đắt, thanh so sánh, giá hết hiệu lực, lịch sử giá mua, nút Bảng giá NCC);
    - **Dùng trong món** (tính ở trình duyệt từ công thức đang áp dụng, liên kết sang trang món nếu có quyền xem `menu-dish`);
    - **Tồn kho** (theo kho, lô còn tồn, giao dịch gần đây nếu có quyền);
    - Dạng & sơ chế · Lô · Chứng từ liên quan · Tài liệu · Lịch sử.

## 3. Màn Món ăn (`menu-dish`, `modules/group-panel.js`)
- **Tab:** Tất cả · Chưa có công thức · Tên lệch công thức · Thiếu giá NCC (chỉ người có quyền xem giá).
- **Lọc:** Nhóm món (chân: "Quản lý nhóm…", gán dây chuyền) · Nguyên liệu chính · Công thức · Trạng thái.
- **Cột:** Mã · Tên · Nhóm món · Nguyên liệu chính (+ nhãn "lệch tên") · Công thức (n nguyên liệu / Chưa có) · CP NVL / suất (chỉ khi có quyền giá – `APP.canCost`).
- **Nguyên liệu chính** (`APP.dishMainBuilder`, PROPOSED – BA/PO CONFIRM):
  - Lấy dòng nặng nhất của công thức đang áp dụng mà nguyên liệu thuộc nhóm đạm (theo nhóm nguyên liệu; nguyên liệu chưa có nhóm thì xét theo tên).
  - Không có dòng như vậy thì suy ra từ tên món.
  - "Lệch tên" = tên món gợi ý một loại đạm khác với loại đạm của công thức. Dữ liệu dev có **11 món**.
  - Các nhãn: Gà, vịt · Lợn · Bò · Cá, hải sản · Trứng · Đậu, nấm · Rau củ · Khác.
- **Trang chi tiết** `menu-dish-detail`:
  - Cột trái: Thông tin chung (kèm nguyên liệu chính) + Chỉ số (giá vốn chỉ khi có quyền giá).
  - Cảnh báo:
    - chưa có công thức (nút **Lập công thức** mở tab Công thức);
    - lệch tên (nút Xem công thức);
    - thiếu giá.
  - Tab:
    - **Công thức** (sửa tại chỗ như cũ);
    - **Định mức & giá** (liên kết sang trang nguyên liệu; giá chỉ khi có quyền);
    - **Thực đơn đã dùng** · **Lịch sử nấu**;
    - các tab chuẩn.
- **Ô thêm nguyên liệu vào công thức** (bảng công thức nháp + hộp thoại thêm dòng, `menu.js`): đổi sang `UI.suggest`, tìm không dấu.

## 4. Kiểm tra (2026-12-10, DB dev)
- **uat.ops-kit, Món ăn:**
  - "ca chim kho" ra 6 món, tô vàng.
  - Lọc Nhóm món ra thẻ lọc.
  - Lọc Gà, vịt + tab Chưa có công thức ra 73 món. Mở món đầu: ‹ 1 / 73 ›, bấm › sang 2 / 73. "Danh sách" quay lại vẫn giữ lọc + tab.
  - Tab Tên lệch công thức ra 11 món. Nút trong cảnh báo mở đúng tab Công thức.
- **uat.ops-scm, Nguyên liệu:**
  - "suon" ra 7 nguyên liệu.
  - Nhóm Thịt lợn + tab Chưa có giá NCC ra 5 nguyên liệu.
  - NCC Sơn Lâm ra 28 nguyên liệu.
  - Gừng (sơ chế): Dùng trong món ra 7 món.
  - Phím → sang bản ghi kế tiếp.
- Ô thêm nguyên liệu (công thức nháp MON-0040): "suon heo" gợi ý "Sườn heo…", Esc đóng.
- Menu trái: thu gọn → tải lại trang vẫn thu gọn; 390 px vẫn là ngăn kéo; về 1440 px vẫn thu gọn.
- `responsive-audit`: `menu-dish` (uat.ops-kit) 8 lượt · `scm-ingredient` (uat.ops-scm) 12 lượt, đều **0 lỗi**.
- **Hồi quy tìm không dấu:**
  - NCC "son lam" ra 1;
  - Đơn mua ra 4;
  - Phiếu nhập ra 2 (chip "Còn hiệu lực" giữ nguyên);
  - Khách hàng "cong ty" ra 6.

## 5. Chưa làm
- **Nhân viên (`adm-employee`)** tìm phía máy chủ (`#emQ` → API), chưa tìm không dấu. D-168 ghi Khách hàng / NCC / Nhân viên "bật sau". Muốn làm cần sửa SP (`COLLATE … _AI` không gấp đ → d).
- Khách hàng / NCC / Nhân viên chưa bật `list2` (thanh lọc thả xuống). Hiện mới có tìm không dấu.

## D-173 / DMTC-2 (10/12/2026) – đầu màn danh sách gọn
- Màn `genericList` có `list2.tabs` và **không** truyền `headSub` → `APP.header(..., { noSub: true })`: không vẽ dòng phụ dưới tiêu đề (số lượng nằm ở tab + bên phải thanh công cụ; mô tả màn đưa vào nút "?").
- CSS: `.dl-tabs{margin:0 0 8px}`; `.dc-body .page-heading:has(+ .dl-tabs){margin-bottom:6px}` + ≥ 768 px `align-items:center` (điện thoại giữ xếp dọc căn trái). Áp cho mọi màn áp khuôn sau này; màn không có tab theo khuôn không đổi.

## D-173 e, f / DMTC-2.4 (10/12/2026) – chân bảng khuôn + khoảng trống dưới bảng
- `UI.table` khi có `list2`: chân bảng trái `<b>from–to</b> / total + list2.unit` (Món ăn "món", Nguyên liệu "nguyên liệu"; không có `unit` thì bỏ đơn vị); phải cụm "Số dòng" [10 | 20 | 50 | 100] + nút trang, cách 16 px. Mặc định **20** (thay 50 của D-168 b). Nhớ số dòng theo màn: localStorage `dl.size.<navKey>` (navKey = screen-id); đổi số dòng → trang 1; tổng ≤ 10 chỉ hiện dòng đếm. Dưới 760 px: hàng trên đếm + Số dòng, hàng dưới nút trang căn giữa.
- `.dc-body .dl-card{margin-bottom:72px}` – chân bảng nổi trên nút trợ lý nổi (`.as-fab`). Bảng cũ (không `list2`) giữ phân trang 5 / 10 / 20 / 50, mặc định 10.

## D-173 e2 / DMTC-2.5 (10/12/2026) – ô số dòng sang trái
- Chân bảng `list2`: trái một khối `<b>from–to</b> / total + unit · [10 | 20 | 50 | 100] dòng/trang` (cùng kiểu chữ bảng cũ, bỏ chữ "Số dòng"); phải chỉ nút trang. Dưới 760 px: hàng trên khối trái, hàng dưới nút trang căn giữa. Logic (mặc định 20, nhớ theo màn `dl.size.<navKey>`, đổi số dòng → trang 1, ≤ 10 dòng chỉ hiện dòng đếm, khoảng trống 72 px) giữ như DMTC-2.4.

## D-173 b2 / DMTC-2.6 (10/12/2026) – tab nằm trong khung bảng (thay mục CSS của D-173 / DMTC-2 ở trên)
- Mẫu: mockup `assets/tab-trong-khung/index.html` phương án B. Thứ tự trong khung trắng: **hàng tab → thông báo `aboveTable` → thanh công cụ → bảng → chân bảng**.
- `genericList` (nhánh list2): `<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" data-dltabs></div><div class="dl-above">…aboveTable…</div><div id="gt"></div></div>` (`dl-in` chỉ khi có tab; `dl-above` chỉ khi có aboveTable).
- Màn tự dựng khung (Loại hộp, Tài khoản, Job, Nhân viên, Dây chuyền, Sự cố NCC, Sản phẩm bán lẻ, Chuyển kho, Đơn vị tính) đổi giống hệt: `<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" data-dltabs></div><div id="…Body">`. **Màn mới áp khuôn: dùng đúng mẫu này** (tab không đặt ngoài khung nữa).
- CSS: `.dl-card.dl-in{padding-top:6px}`; `.dl-in>.dl-tabs{margin:0 16px}` (< 760 px: `0 8px`); tab `12px 14px` (điện thoại `8px 10px`); `.dl-tabs` không còn khe 8 px dưới; `.dc-body .page-heading:has(+ .dl-in){margin-bottom:8px}` (+ ≥ 768 px căn giữa dọc); thông báo trong khung `.dl-above .notice{margin:10px 16px}` (điện thoại 8 px). Bỏ luật cũ `page-heading:has(+ .dl-tabs)`.
