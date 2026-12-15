# DMTC-4 – Các màn danh sách tiếp theo theo khuôn (D-174 b, h)

Khuôn: `list2` của `APP.genericList` (mẫu Món ăn / Nguyên liệu `group-panel.js`, Khách hàng / NCC – `DMTC-3.md`). Chỉ đổi giao diện, không thêm bảng / cột / API.

## 4.1 Hợp đồng – `crm-contract` (`modules/sales.js`, 10/12/2026)
- Bỏ 4 thẻ (Đang hiệu lực · Sắp hết hạn 30 ngày · Chờ duyệt · Nháp) → tab **Tất cả · Chờ duyệt · Nháp · Sắp hết hạn** (Status Active, EffectiveTo – hoặc EndDate – trong 0 … `CONTRACT_EXPIRING_DAYS` = 60 ngày, dùng chung với Khách hàng). Tên tab Chờ duyệt / Nháp lấy từ `UI.statusVi('Contract','Status')`.
- Lọc: Trạng thái · Khách hàng · Thời hạn (có / không). Tìm: số, tên hợp đồng, tên khách.
- Cột: Số hợp đồng (+ Name) · Khách hàng · Hiệu lực (từ – đến / không thời hạn, nhãn "còn n ngày") · Loại suất (ContractMeal đang dùng, thứ tự Sáng → Đêm) · Trạng thái.
- Giữ: nút dòng Gửi duyệt (Nháp) / Thanh lý (Đang hiệu lực) qua `APP.rowExtra`, Quét hợp đồng hết hạn, form tạo hợp đồng (`newContract`, nút đổi tên "Tạo hợp đồng"), trang chi tiết `crm-contract-detail` – thêm `nav: true` (‹ n / N › + phím ← →, Danh sách quay về đúng tab / lọc / trang).

## 4.2 Sản phẩm bán lẻ – `sal-retail-product` (`modules/retail.js`, 10/12/2026)
- Màn tự dựng (không genericList) → dùng thẳng `UI.table` với `list2` trong `.dl-card` + `.dl-tabs` (`tabsEl`). Tải 1 lần `RetailProduct/GetAll` (PageSize 500, không lọc máy chủ), gán `Id = id` cho `navKey`; lọc / tìm tại trình duyệt. Bỏ biến `sp` (chip trạng thái + ô tìm + chọn nhóm gửi máy chủ).
- Tab **Tất cả · Đang bán · Ngừng bán**; lọc **Nhóm · Bữa bán** (món không chọn bữa khớp mọi bữa) **· Nhãn** (có "Không có nhãn"); tìm mã, tên, mô tả.
- Cột: Mã · Tên món (+ ảnh, mô tả 1 dòng) · Nhóm · Giá bán (+ "/ đơn vị", bỏ cột Đơn vị) · Bữa bán · Nhãn · Thứ tự (mặc định sắp theo) · Trạng thái.
- Giữ: nút dòng Thêm / Đổi ảnh · Sửa · Ngừng bán / Bán lại (`cfg.actions`, chỉ khi quyền Sửa), form `productForm`, đầu trang Thêm sản phẩm. Lưu / ảnh / đổi trạng thái → tải lại dữ liệu rồi `tbl.render()` (giữ tab / lọc / trang). Không có trang chi tiết → không ‹ n / N ›.

## 4.3 Nhân viên – `adm-employee` (`modules/hr-employee.js` + khung `core/ui.js`, 10/12/2026)
- **Khung mới – chọn nhiều dòng (`UI.table` cfg.select, chỉ khi bật list2):** `select: { set, bar(ids) → html nút, wire(barEl, ids, clear) }` → cột ô tích đầu bảng (44 px) + ô "chọn cả trang" trên tiêu đề; thanh `.dl-bulk` "Đã chọn n <unit> · Chọn cả N <unit> đang lọc · [nút của màn] · Bỏ chọn" hiện trên bảng khi có dòng chọn; dòng chọn tô `.dl-on`; chọn giữ qua tab / lọc / trang; bấm ô tích không mở dòng. API trả thêm `selected()`, `clearSel()`. Điện thoại: thẻ của `respTable` (ô tích góc trái thẻ – sửa `grid-column:auto` cho ô chọn trong `.dl-card`). Màn không bật `select` không đổi.
- Lớp `.dl-multi` (CSS): ô nhiều phần (nhãn + chữ + nút) xuống dòng trong ô.
- Nhân viên: tải 1 lần `Employee/GetList` `status=ALL&pageSize=2000` → list2; bỏ 4 thẻ, chip trạng thái / tài khoản, cây đơn vị, bảng điện thoại riêng, gọi lại máy chủ khi lọc.
  - Tab **Tất cả · Chưa có tài khoản** (None + Pending) **· Chưa liên kết bot · Mới vào (≤ `EMP_NEW_DAYS` = 30 ngày)** – 3 tab việc chỉ đếm Active.
  - Lọc **Trạng thái** (mặc định Active qua `setMulti`, chỉ khi chưa có trạng thái nhớ) **· Đơn vị** (giá trị = đơn vị + mọi đơn vị cha → chọn cha gồm con) **· Chức vụ · Tài khoản**. Tìm: tên, mã, SĐT (chỉ số), tên đăng nhập.
  - Cột giữ như cũ; ô Tài khoản giữ nút Tạo tài khoản / Yêu cầu cấp tài khoản / Xem tài khoản ›. Thanh hàng loạt giữ đủ: Tạo tài khoản cho n người (IT) / Đề nghị cấp tài khoản (NS) · Tạo mã liên kết bot · Xuất Excel.
  - "Đối chiếu tài khoản · n" từ hàng tab → nút đầu trang (chỉ khi n > 0); `?tab=link` giữ nguyên. Bấm dòng → `adm-employee-360` (‹ n / N › navKey `adm-employee`).

## 4.4 Tài khoản – `adm-user` (`modules/admin-account.js` + khung `core/ui.js`, 10/12/2026)
- **Khung mới – tab liên kết:** phần tử `list2.tabs` dạng `{ k, label, go(), count, warn }` – hiện trong hàng tab với số `count` (màu cảnh báo khi > 0), bấm gọi `go()` (mở trang / khung khác), không lọc bảng, không bao giờ "đang chọn".
- Tải 1 lần `User/GetList` (không tham số) + `User/GetRoleConflicts` → list2 + `cfg.select` của 4.3 (chỉ khi quyền Sửa); bỏ 4 thẻ, chip loại / xung đột, 3 ô lọc, ô chọn đơn vị, bảng điện thoại riêng, gọi lại máy chủ khi lọc.
  - Tab **Tất cả · Chờ IT xử lý** (tab liên kết → `adm-user?tab=pending`, số = `pendingIt`) **· Đang khóa** (LOCKED) **· Đang dùng mật khẩu tạm** (MUST_CHANGE) **· Nghỉ việc còn mở** (RESIGNED_OPEN) **· Không đăng nhập N ngày** (`inactiveWarnDays`, đang mở + chưa đăng nhập / quá N ngày – như máy chủ).
  - Lọc **Loại · Trạng thái · Nhóm quyền** (theo tên, có "Chưa có nhóm") **· Đơn vị** (Employee.OrganizationUnitId của tài khoản nhân viên + mọi đơn vị cha) **· Kiêm nhiệm** (chỉ khi có xung đột). Tìm: tên đăng nhập, họ tên, mã NV.
  - Thẻ "Nghỉ việc nhưng còn mở → Khóa ngay" → nút đầu trang **Khóa ngay n tài khoản nghỉ việc** (danger, chỉ khi n > 0 và quyền Sửa) – `User/LockMany` như cũ.
  - Cột giữ; nút dòng **Thao tác ▾** (`ops`) giữ đủ mục D-123 / D-157 (không Sửa / Xóa). Thanh hàng loạt: Thêm nhóm quyền · Bỏ nhóm quyền · Khóa.
  - Trang `adm-user?tab=pending` giữ khung cũ (hàng tab Tài khoản | Chờ IT xử lý · n + thẻ yêu cầu). `adm-user-detail` thêm `nav: true` (‹ n / N ›, Danh sách về giữ lọc); Ctrl + bấm dòng vẫn mở tab mới.

## 4.5 Đơn mua – `scm-po` (`modules/scm.js` + `detail-scm.js`, 10/12/2026)
- Chế độ thật: `ingList` (genericList) bật `list2`, giữ khung "Lọc theo nguyên liệu" (MENU-4.7) qua `opt.top` – khi lọc thêm cột SL nguyên liệu như cũ. DEMO giữ cột cũ.
- Tab **Tất cả · Chờ duyệt** (`UI.statusVi` PendingApproval) **· Chờ nhận hàng** (`PO_OPEN` = Approved / Sent / PartiallyReceived) **· Quá hẹn giao** (PO_OPEN + `ExpectedDeliveryDate` < hôm nay).
- Lọc **Trạng thái · Nhà cung cấp · Ngày giao** (past / today / tmr / later / none) **· Loại đơn** (thường / bổ sung `[BO_SUNG:…]` / gộp "Gộp thêm" – chỉ khi có). Tìm: số PO, tên NCC. Mặc định sắp Giao dự kiến giảm dần.
- Cột: Số PO + nhãn Bổ sung / Gộp (vẽ trong `render`, bỏ chèn DOM ở `poLive`) · NCC · Ngày đặt · Giao dự kiến + "trễ n ngày" · Giá trị · Trạng thái · Đề nghị mua (`minor`). Nút dòng `poLive` giữ nguyên (In · Gửi duyệt · Gửi NCC · Nhận hàng · Đóng · Hủy). Đầu trang: Xuất CSV · Xuất Excel · Tạo đơn mua.
- `scm-po-detail` thêm `nav: true` (‹ n / N ›).

## 4.6 Đề nghị mua – `scm-pr` (`modules/scm.js` + `detail-scm.js`, 10/12/2026)
- Như 4.5: `ingList` bật `list2`, giữ lọc theo nguyên liệu; DEMO giữ cột cũ.
- Tab **Tất cả · Chờ duyệt** (PendingApproval) **· Đã duyệt chưa lập đơn** (Approved – đúng điều kiện nút Lập PO; Converted = đã lập đơn).
- Lọc **Trạng thái · Người đề nghị** (`__none` = "Chưa ghi người đề nghị") **· Ngày cần**. Tìm: số đề nghị, người đề nghị. Mặc định sắp Ngày giảm dần.
- Cột Số dòng / Giá trị ước tính tính 1 lần cho mọi đề nghị (chỉ mục giá NCC ưu tiên + dòng đề nghị) thay vì tìm lại mỗi ô. Nút dòng `prLive` giữ (Gửi duyệt · Lập PO · Hủy). Nút đầu trang "Tạo đề nghị mua". `scm-pr-detail` thêm `nav: true`.

## 4.7 Phản ánh – `log-complaint` (`modules/logistics.js` + `detail-sales.js`, 10/12/2026)
- Chế độ thật: genericList bật `list2` (DEMO giữ cũ + khung GAP-F-02). Bỏ khung "n phản ánh đã quá hạn" → tab **Quá hạn**.
- Tab **Tất cả · Mới · Đang xử lý** (`UI.statusVi`) **· Quá hạn** (chưa Resolved / Closed / Rejected và `isOverdue` của `CustomerComplaint/GetList` – hạn theo mức độ do máy chủ tính, BUSINESS_FLOW_MAP 7.1).
- Lọc **Trạng thái · Mức độ** (Cao / Trung bình / Thấp) **· Phân loại** (danh mục `ComplaintCategory`) **· Kênh tiếp nhận** (`ComplaintChannel`) **· Khách hàng**. Tìm: số, khách, nội dung. Sắp Tiếp nhận giảm dần.
- Cột giữ; Khách hàng thêm nội dung 1 dòng (≤ 260 px, cắt …); "Hạn SLA" → "Hạn xử lý". Nút dòng (→ bước tiếp, Tạo đơn bù) + Tạo phản ánh giữ. `log-complaint-detail` thêm `nav: true`.

## 4.8 Kiểm kê – `scm-stockcount` (`modules/scm.js` + `detail-stockcount.js`, 10/12/2026)
- Chế độ thật: genericList bật `list2` (DEMO giữ cũ). Tab **Tất cả · Đang kiểm** (Draft + Counting – đúng điều kiện nút Kiểm đếm) **· Chờ duyệt chênh lệch** (PendingApproval).
- Lọc **Trạng thái · Kho** (gộp theo tên kho – kho đã xóa chung 1 dòng) **· Loại** **· Phụ trách** (`__none` = "Chưa giao người"). Tìm: số phiếu, kho, người phụ trách. Sắp Ngày KK giảm dần.
- `COUNT_TYPE_VI` (ADHOC Đột xuất · DAILY Hằng ngày · WEEKLY Hằng tuần · MONTHLY Hằng tháng) dùng chung cho form Tạo phiếu, cột Loại, lọc Loại – cột trước đây in mã.
- Cột giữ; Giá trị chênh lệch tính 1 lần từ `StockCountLine`. Nút dòng (In · Kiểm đếm · Ghi sổ · Chờ duyệt →) + đầu trang Tạo phiếu kiểm kê giữ. `scm-stockcount-detail` thêm `nav: true`. Không đổi API.

## 4.9 Chuyển kho – `scm-transfer` (`modules/transfer.js`, 10/12/2026)
- Danh sách: bỏ chip trạng thái + ô chọn kho + tìm gọi lại máy chủ (50 phiếu / lần) → tải 1 lần `StockTransfer/GetList { page: 1, pageSize: 500 }` (máy chủ vẫn lọc phạm vi kho) → `UI.table` list2, `navKey: 'scm-transfer'`.
- Tab **Tất cả · Chờ nhận** (InTransit, cảnh báo) **· Nháp** (Draft). Lọc **Trạng thái · Kho đi · Kho đến** (theo tên) **· Loại** (Chuyển kho / Trả về Kho – chỉ khi có `kind = RETURN`). Tìm: số phiếu, mặt hàng (`itemSummary`), kho, ghi chú.
- Cột giữ (bỏ STT, Số phiếu dạng mã + nhãn Trả về Kho); nút dòng **Nhận / Nhận lại** khi `canReceive` (hộp `receive` cũ, xong tải lại giữ tab / lọc); "Xem" → bấm dòng. Đầu trang + Tạo phiếu chuyển giữ.
- Chi tiết vẫn vẽ trong màn (`st.id`, `?id=`): thêm ‹ n / N › (`APP.D360.navOf('scm-transfer', id)`, `APP._dpNav` cho phím ← →); ← Danh sách phiếu đặt `APP._restoreList` để bảng khôi phục tab / lọc / trang. Không đổi API.

## 4.10 Sự cố NCC – `qc-supplier-issue` (`modules/qc-issue.js`, 10/12/2026)
- Chế độ thật: bỏ 4 thẻ + chip trạng thái + ô tìm / chọn NCC / Loại / Mức độ / chip kỳ gọi lại máy chủ → tải 1 lần `SupplierIssue/GetList { Page: 1, PageSize: 500 }` (giữ thứ tự máy chủ: quá hạn lên đầu) → `UI.table` list2. DEMO giữ màn cũ.
- Tab **Tất cả · Mới · Đang xử lý · Quá hạn** (`isOverdue` máy chủ, trừ Resolved / Closed). Lọc **Trạng thái · Nhà cung cấp** (theo `supplierId`, có số) **· Loại · Mức độ · Thời gian báo** (`reportedAt`: 30 ngày / 31–90 / trước). `?supplier=` → `setMulti('sup', [id])` + form Lập sự cố chọn sẵn NCC.
- Cột giữ (Mô tả 1 dòng ≤ 200 px). Mô tả hiển thị qua `descOf` – bỏ thẻ máy cuối câu `[XXX:{json}]` (phiếu trả NCC ACC-5 lưu `[TRA_NCC:{…}]`), cả ngăn chi tiết; máy chủ không đổi.
- Nút dòng theo `allowedTransitions` (Nhận xử lý · Đã xử lý – hộp hướng xử lý D-114 · Đóng · Mở lại) + bấm dòng → ngăn chi tiết (Chi tiết · Lịch sử · Sửa) + Lập sự cố giữ; không xóa. Không có trang chi tiết → không ‹ ›. Không đổi API.
- Còn: GAP-DMTC-4.10 – số trong mô tả máy chủ tự ghi kiểu `628.7` (`PurchasingRules.Qty`).

## 4.11 – 4.25 Đợt 3 – 15 danh mục nhỏ (10/12/2026)
- **Đường chung:** `core/app.js` – `APP.CAT_L2` (log-packaging-type, scm-uom, scm-warehouse, scm-zone, scm-location, prod-line, prod-workstation, adm-position, hr-shift, log-vehicle, adm-admin-unit, kpi-definition, adm-document, int-channel, int-bot, int-identity, adm-job, adm-reference) + `APP.catL2(table, cols, item, rows)`: `genericList` ở chế độ thật tự bật `list2` cho các màn này (màn tự truyền `opt.list2` thì giữ của màn). Tab Tất cả · Đang hoạt động · Ngừng hoạt động khi có cột trạng thái (`Store.statusCol` hoặc `IsActive`; đang hoạt động = `Active` / true / 1); lọc Trạng thái + ≤ 3 cột tham chiếu / loại (…Type, …Kind, cột danh mục dùng chung; chỉ khi ≥ 2 giá trị, loại ≤ 12 giá trị). `opt.item` = tên đơn vị đếm (mặc định tên màn viết thường). Danh mục dùng chung về sau → `tbl.render()`.
- **Màn tự dựng → `UI.table` list2:** `acc.js` Loại hộp / khay (+ tab Chưa đặt phí), `uom.js` Đơn vị tính, `prod-menu.js` Dây chuyền (Bàn nấu dùng đường chung, `item: 'bàn nấu'`), `ghep.js` Job tự động (Kết quả qua `UI.STATUS_VI`), `admin.js` Danh mục dùng chung (bảng phẳng `list · code · label · used`, lọc Danh mục).
- **Sửa kèm:** `store.js` NAME_FIELDS + `FullNameVN`; `admin.js` hàm vẽ lấy `#refBody` hiện tại; `css/app.css` `.dl-card .dt tbody td .dl-multi .tag` xuống dòng + `.dl-card table.dt-card tr>td>div{flex:1 1 auto;min-width:0;overflow-wrap:anywhere}`.
- Không đổi API; không trang chi tiết mới.
