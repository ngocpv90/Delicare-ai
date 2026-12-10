# DMTC-4 – Các màn danh sách tiếp theo theo khuôn (D-174 b, h)

Khuôn: `list2` của `APP.genericList` (mẫu Món ăn / Nguyên liệu `group-panel.js`, Khách hàng / NCC – `DMTC-3.md`). Chỉ đổi giao diện, không thêm bảng / cột / API.

## 4.1 Hợp đồng – `crm-contract` (`modules/sales.js`, 10/12/2026)
- Bỏ 4 thẻ (Đang hiệu lực · Sắp hết hạn 30 ngày · Chờ duyệt · Nháp) → tab **Tất cả · Chờ duyệt · Nháp · Sắp hết hạn** (Status Active, EffectiveTo – hoặc EndDate – trong 0 … `CONTRACT_EXPIRING_DAYS` = 60 ngày, dùng chung với Khách hàng). Tên tab Chờ duyệt / Nháp lấy từ `UI.statusVi('Contract','Status')`.
- Lọc: Trạng thái · Khách hàng · Thời hạn (có / không). Tìm: số, tên hợp đồng, tên khách.
- Cột: Số hợp đồng (+ Name) · Khách hàng · Hiệu lực (từ – đến / không thời hạn, nhãn "còn n ngày") · Loại suất (ContractMeal đang dùng, thứ tự Sáng → Đêm) · Trạng thái.
- Giữ: nút dòng Gửi duyệt (Nháp) / Thanh lý (Đang hiệu lực) qua `APP.rowExtra`, Quét hợp đồng hết hạn, form tạo hợp đồng (`newContract`, nút đổi tên "Tạo hợp đồng"), trang chi tiết `crm-contract-detail` – thêm `nav: true` (‹ n / N › + phím ← →, Danh sách quay về đúng tab / lọc / trang).
