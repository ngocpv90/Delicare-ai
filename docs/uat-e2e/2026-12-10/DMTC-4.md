# DMTC-4 – Đóng vai các màn danh sách theo khuôn (10/12/2026)

UAT (API :5125, FE :4200, DB dev), Chrome headless 1024 px, tài khoản `uat.*` (không phải admin).

## 4.1 Hợp đồng – `crm-contract` · 7 / 7 bước đạt (mỗi vai trò)

| # | Vai trò | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|---|
| 1 | uat.sal-sales, uat.sal-head | Mở Hợp đồng | Không thẻ, 4 tab, chân bảng "1–20 / n hợp đồng" | Tất cả 38 · Chờ duyệt 0 · Nháp 1 · Sắp hết hạn 0 – khớp SQL (38 / 0 / 1 / 0) | Đạt |
| 2 | cả 2 | Bảng vừa 1024 px | Không tràn ngang | 987 / 987 px | Đạt |
| 3 | cả 2 | Tab Nháp | 1 hợp đồng, nút Gửi duyệt trên dòng | HD-261122-001 · ⋯ có Gửi duyệt, Sửa (+ Xóa với Trưởng KD) | Đạt |
| 4 | cả 2 | Lọc Khách hàng = Vin Cổ Loa | 1 hợp đồng | 1 / 38 | Đạt |
| 5 | cả 2 | Bấm dòng | Trang chi tiết có ‹ 1 / 1 › | crm-contract-detail · "1 / 1" | Đạt |
| 6 | cả 2 | Bấm Danh sách | Về giữ lọc | 1 / 38, thẻ lọc "Khách hàng: Vin Cổ Loa" | Đạt |
| 7 | uat.sal-head | Nút đầu trang | Tối đa 3 + ⋯ (D-172) | Quét hợp đồng hết hạn / Xuất CSV / Tạo hợp đồng / ⋯ | Đạt |

responsive-audit `crm-contract` × mọi vai trò × 390 / 820 / 1180 (gồm chi tiết dòng đầu): **57 lượt, 0 lỗi**.

## 4.2 Sản phẩm bán lẻ – `sal-retail-product` · 8 / 8 bước đạt

Vai trò: `uat.sal-head` (Trưởng kinh doanh – quyền đủ), `uat.fin-acc` (Kế toán – chỉ xem). DB dev: 1 sản phẩm (SPL-00001, Đang bán).

| # | Vai trò | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|---|
| 1 | cả 2 | Mở màn | Không thẻ, 3 tab, chân bảng "1–1 / 1 sản phẩm" | Tất cả 1 · Đang bán 1 · Ngừng bán 0 – khớp SQL (1 Active) | Đạt |
| 2 | cả 2 | Bảng 1024 px | Không tràn | 992 / 992 px | Đạt |
| 3 | uat.fin-acc | Quyền chỉ xem | Không nút Thêm sản phẩm, không nút dòng | Không có | Đạt |
| 4 | cả 2 | Nút lọc | Nhóm · Bữa bán · Nhãn có số | Cơm văn phòng 1 · Sáng 0 / Trưa 1 / Tối 0 / Đêm 0 · Không có nhãn 1 | Đạt |
| 5 | cả 2 | Lọc Bữa bán = Tối; tìm "com van" | 0 / 1; 1 | 0 / 1 sản phẩm; 1 sản phẩm | Đạt |
| 6 | uat.sal-head | Tab Đang bán → Ngừng bán trên dòng → xác nhận | Đếm tab đổi, vẫn ở tab Đang bán | Đang bán 0 (đang mở) · Ngừng bán 1 | Đạt |
| 7 | uat.sal-head | Tab Ngừng bán → Bán lại | Nút đổi "Bán lại", về Đang bán 1 | Đúng; ở lại tab Ngừng bán (0) | Đạt |
| 8 | uat.sal-head | Sửa trên dòng | Mở form có dữ liệu | Form "[UAT] Suất cơm trưa thử" | Đạt |

responsive-audit `sal-retail-product` × mọi vai trò × 390 / 820 / 1180: **27 lượt, 0 lỗi**; hồi quy `sal-retail-order` (cùng file) 1180: 11 lượt, 0 lỗi.
