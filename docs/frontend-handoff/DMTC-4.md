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
