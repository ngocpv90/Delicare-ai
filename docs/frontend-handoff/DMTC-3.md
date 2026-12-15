# DMTC-3 – Danh sách Khách hàng + Nhà cung cấp theo khuôn Món ăn / Nguyên liệu (D-174, 10/12/2026)

Chỉ đổi giao diện (engine `app-delicare-client/src/assets/delicare/js`). **Không thêm bảng / cột / API.** Mockup: `docs/frontend-handoff/assets/khach-hang-ncc/index.html`.

## 1. Khách hàng – `crm-customer` (`modules/sales.js`)
- `APP.genericList(…, { list2 })`: unit / item "khách hàng", ô tìm "Tìm tên, mã khách hàng…" (Code, DisplayName, Name, LegalName – không dấu).
- Bỏ 4 thẻ chỉ số (`customerCards` + gọi `Customer/GetSummary` trên danh sách). API `Customer/GetSummary` giữ nguyên; `APP.customerKpis` vẫn dùng ở trang 360.
- Tab: Tất cả · Sắp hết hợp đồng (≤ `CONTRACT_EXPIRING_DAYS` = 60) · Chưa có hợp đồng hiệu lực · Thiếu mã số thuế (CustomerType = BUSINESS, TaxCode trống). 3 tab việc chỉ đếm Status = Active.
- Hợp đồng hiệu lực = Contract.Status Active, EffectiveFrom ≤ hôm nay ≤ EffectiveTo (trống = không hạn); khách nhiều hợp đồng → lấy hạn xa nhất.
- Lọc: Trạng thái · Loại khách · Điểm giao (có / chưa) · Chi nhánh (chỉ khi > 1 BranchId).
- Cột: Mã · Khách hàng (DisplayName đậm + LegalName / Name nhỏ khi khác) · Loại · Hợp đồng hiệu lực · Điểm giao · Suất TB / ngày (7 ngày) · Trạng thái (nhãn theo từ điển trạng thái chung: Đang hoạt động / Ngừng hoạt động).
- Bấm dòng → `crm-customer-360` (ghi nhớ trạng thái bảng để ‹ Danh sách quay về đúng tab / lọc / trang). Ngăn xem nhanh `APP.openDetail('Customer')` giữ cho màn khác gọi.

## 2. Nhà cung cấp – `scm-supplier` (`modules/scm.js`)
- Thay `baseList` + nút "Tổng quan" (hàm `supplierOverview` – không nơi khác gọi – đã xóa) bằng `genericList` `list2`, unit "nhà cung cấp". API `Supplier/GetOverview` giữ (trang 360 dùng).
- Số liệu tính ở trình duyệt (đo UAT: số đúng sau ~0,5 giây → không cần thêm trường API):
  - Dòng giá hiệu lực: SupplierMaterial Status Active (hoặc trống), EffectiveFrom ≤ hôm nay, EffectiveTo trống hoặc ≥ hôm nay.
  - Mặt hàng có giá = số IngredientId khác nhau; ưu tiên = số có IsPreferred.
  - Nhóm hàng = IngredientCategoryId / CategoryId của nguyên liệu; "Nhóm hàng chính" = 2 nhóm nhiều dòng giá nhất; lọc Nhóm hàng theo mọi nhóm.
  - NL chỉ NCC này cấp = số nguyên liệu chỉ NCC này có dòng giá hiệu lực (nhãn cam ≥ 10).
  - Đơn mua đang mở = PurchaseOrder Approved / Sent / PartiallyReceived (cùng danh sách `supplier360.js`); Sự cố đang mở = SupplierIssue Open / InProgress.
  - Giá sắp hết hiệu lực = có dòng hiệu lực EffectiveTo ≤ hôm nay + 7.
- Tab: Tất cả · Chưa có bảng giá · Sự cố đang mở · Giá sắp hết hiệu lực. Lọc: Nhóm hàng · Trạng thái (Đang giao dịch / Ngừng giao dịch – như trang 360) · Đơn mua.

## 3. Trang hồ sơ 360 có ‹ n / N › – `APP.D360.headRow({ navKey })` (`modules/detail360.js`)
- `navKey` = màn danh sách: nút **‹ Danh sách** (`APP.D360.goBack` – quay lại đúng tab / lọc / trang / cuộn) + **‹ n / N ›** theo `UI._nav[navKey]` + phím ← →. Không có id trong danh sách đang lọc → ẩn ‹ ›.
- Dùng chung `navOf` / `goBack` / `remember` / bắt phím của `modules/detail-page.js` (xuất ra `APP.D360.navOf`, `goBack`, `rememberList`); nút bấm qua bắt sự kiện chung `[data-d360back]`, `[data-d360nav] [data-d360go]`.
- Truyền `navKey` từ `customer360.js` ('crm-customer'), `supplier360.js` ('scm-supplier'), `employee360.js` ('adm-employee' – danh sách Nhân viên chưa lưu `UI._nav` nên chỉ có ‹ Danh sách). Đường dẫn "Danh sách …" trên breadcrumb cũng dùng `goBack`.
- Điện thoại < 768 px: hàng đầu ‹ Danh sách … ‹ n / N ›, dưới là tên + nút.

## 4. Khung chung đổi nhỏ
- `core/ui.js` `respTable`: bảng khuôn (`.dl-card`) luôn thành thẻ trên điện thoại kể cả ≥ 4 cột số (trước: ≥ 4 cột số → giữ bảng vuốt ngang).
- `css/app.css`: `.dl-card .dt thead th.num` cho xuống dòng (bảng 8 cột của NCC vừa 1024 px); `.dl-one` (địa chỉ một dòng, cắt …); kiểu nút ‹ Danh sách / ‹ n / N › trên phần đầu 360.
