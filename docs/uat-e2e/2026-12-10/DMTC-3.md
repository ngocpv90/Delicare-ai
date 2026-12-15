# DMTC-3 – Đóng vai danh sách Khách hàng + Nhà cung cấp theo khuôn (10/12/2026)

Theo phần **Ghi chú duyệt** của mockup `docs/frontend-handoff/assets/khach-hang-ncc/index.html` (D-174). Chạy trên UAT (API :5125, FE :4200, DB dev), Chrome headless 1024 px, tài khoản `uat.*` (không phải admin). Số trên UAT có thêm bản ghi [DEMO] nên khác số REAL-1 trong mockup.

**Kết quả: 16 / 16 bước đạt.**

| # | Vai trò | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|---|
| 1 | uat.sal-sales | Mở Khách hàng | Không thẻ chỉ số, không dòng phụ; 4 tab; chân bảng "1–20 / n khách hàng" | Tab Tất cả 49 · Sắp hết hợp đồng 0 · Chưa có hợp đồng hiệu lực 0 · Thiếu mã số thuế 11; 0 thẻ; "1–20 / 49 khách hàng"; nút Thêm khách hàng | Đạt |
| 2 | uat.sal-sales | Gõ "co loa" (không dấu) | Ra khách Cổ Loa | 3 / 49: Vin Cổ Loa, SGC Cổ Loa, Vinalpha Cổ Loa | Đạt |
| 3 | uat.sal-sales | Gõ "vin" | Các khách Vin… | 7 / 49 (giống mockup) | Đạt |
| 4 | uat.sal-sales | Tab Thiếu mã số thuế | Khách DN đang hoạt động chưa có MST | 11 / 49 – khớp SQL (11) | Đạt |
| 5 | uat.sal-sales | Bấm dòng đầu | Hồ sơ 360, có ‹ Danh sách + ‹ 1 / 11 › | Vin Ocean Park 1 · "1 / 11" · có ‹ Danh sách | Đạt |
| 6 | uat.sal-sales | Bấm › | Sang khách sau trong danh sách đang lọc | Vin Cổ Loa · "2 / 11" | Đạt |
| 7 | uat.sal-sales | Phím ← | Về khách trước | Vin Ocean Park 1 · "1 / 11" | Đạt |
| 8 | uat.sal-sales | Bấm ‹ Danh sách | Về đúng tab đang lọc | Tab Thiếu mã số thuế đang chọn, "11 / 49 khách hàng" | Đạt |
| 9 | uat.sal-head | Lọc Trạng thái = Ngừng hoạt động | Danh sách khách cũ | 12 / 49 – khớp SQL (12); thẻ lọc "Trạng thái: Ngừng hoạt động ✕" | Đạt |
| 10 | uat.sal-head | Tab Sắp hết hợp đồng | 0 (mọi hợp đồng hết hạn 30/06/2027) | 0 – khớp SQL | Đạt |
| 11 | uat.ops-scm | Mở Nhà cung cấp | 4 tab, cột theo nghiệp vụ mua, không nút Tổng quan | Tất cả 66 · Chưa có bảng giá 2 · Sự cố đang mở 3 · Giá sắp hết hiệu lực 0 – khớp SQL (2 / 3 / 0); số đúng sau ~0,5 giây | Đạt |
| 12 | uat.ops-scm | Tab Chưa có bảng giá | Fresh Foods, Hải Châu | NCC-FRESHFOODS, NCC-HAICHAU | Đạt |
| 13 | uat.ops-scm | Lọc Nhóm hàng = Thịt lợn | Có Sơn Lâm, Thành Huân | 4 NCC: HNH, Quốc Khánh, Sơn Lâm, Thành Huân (lọc theo mọi nhóm trong bảng giá hiệu lực – D-174 d) | Đạt |
| 14 | uat.ops-scm | Cột NL chỉ NCC này cấp | Amico 39 (nhãn cam), Sơn Lâm 12 | Khớp SQL: Amico 39, Sơn Lâm 12, Vũ Thị Hiền 24 | Đạt |
| 15 | uat.ops-scm | Số dòng 10 | 7 trang (66 NCC trên UAT) | "1–10 / 66 nhà cung cấp", nút ‹ 1 2 … 7 › | Đạt |
| 16 | uat.ops-scm | Bấm dòng đầu | Hồ sơ NCC 360 có ‹ 1 / 66 › | "1 / 66", ‹ Danh sách | Đạt |

**Điện thoại 390 px:** 2 danh sách thành thẻ (NCC 4 cột số – khuôn list2 được miễn luật "≥ 4 cột số giữ bảng"), chân bảng 2 hàng; hồ sơ 360: hàng đầu ‹ Danh sách … ‹ 1 / 49 ›, dưới là tên + nút.

**responsive-audit** `crm-customer, scm-supplier` × mọi vai trò có quyền × 390 / 820 / 1180 (gồm "chi tiết dòng đầu" = trang 360): **141 lượt, 0 lỗi**. Hồi quy `menu-dish, scm-ingredient, adm-employee`: 15 lượt, 0 lỗi.
