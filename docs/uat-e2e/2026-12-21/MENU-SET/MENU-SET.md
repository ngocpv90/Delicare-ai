# Biên bản nghiệm thu MENU-SET (thực đơn theo menu – D-207)

Ngày: 21/12/2026 · DB dev `AppDelicare` · nhánh `feat/MENU-SET-thuc-don-theo-menu` (MENU-SET-1 `63e3b371` · 2 `85b37740` · 3+4 `f4088207` · 5 commit này) · chưa gộp main.
Tài khoản: NV kinh doanh `uat.sal-sales` · COO `uat.coo` · Bếp trưởng `uat.ops-kit-head` · quản trị (chốt đơn / MRP thay job).

## 1. Một tuần UAT trọn luồng – tuần 08/02/2027 (`node tools/uat/menu-set-week.mjs --week 2027-02-08 --md`)

**25 / 25 bước đạt.**

| Vai trò | Bước | Kết quả | Chi tiết |
|---|---|---|---|
| NV KD | Tạo thực đơn tuần (Gợi ý cả tuần) | ✓ | NU-270208-001, gợi ý 28/28 ô (buộc lặp 1 ô) |
| NV KD | Gửi COO duyệt | ✓ | đã báo người duyệt |
| NV KD | Sửa ô khi đã gửi | ✓ bị chặn | "Thực đơn đã gửi COO duyệt – khóa sửa. Muốn sửa: bấm Rút lại để sửa" |
| COO | Trả lại kèm lý do | ✓ | "[DEMO] đổi món Trưa T3 cho đa dạng" – NV KD thấy Bị trả lại + lý do |
| NV KD | Gửi duyệt lại | ✓ | |
| COO | Duyệt & công bố | ✓ | Đã công bố |
| NV KD | Đăng ký suất điểm [DEMO] Căng tin DEMODEMOGH2CCT – Trưa T2 80 suất mặc định "Gà rang gừng" | ✓ | đơn Nháp |
| NV KD | + Thêm menu "Cá chiên vừng" 20 suất (15 menu chọn được, FC 40,6 %) | ✓ | mặc định 60 + menu thêm 20 (LC2) – tổng bữa không đổi |
| NV KD | Xác nhận điểm này | ✓ | 1 đơn Đã xác nhận |
| NV KD | Danh sách tuần / Đơn hàng theo ngày | ✓ | "T2 Trưa: Cá chiên vừng 20" · "Trưa: Gà rang gừng 60 · Cá chiên vừng 20" |
| Quản trị | Chốt đơn (thay job 20:00 D-1) | ✓ | |
| Quản trị | Chi tiết đơn hiện tên menu | ✓ | 60 × Gà rang gừng: … · 20 × Cá chiên vừng: … |
| Quản trị | MRP + kế hoạch SX | ✓ | món "Cá chiên vừng" 20 phần, dự phòng 0 · "Gà rang gừng" 60 phần · không cảnh báo chia đều |
| COO | Thực đơn tuần – Menu thêm theo khách / Giá vốn & biên | ✓ | 1 dòng · 80 suất · biên 54,4 % · FC 45,6 % |

Các bước sau kế hoạch (nấu theo mẻ → chia suất → xếp xe "đủ thực đơn" → giao → đối soát) **không phụ thuộc cách chọn menu**: đọc cùng `ProductionRules.DishDemandsAsync` / dòng đơn đã tách theo menu – chạy đủ mỗi lần ở full-flow (`tools/seed-demo`, 255/255 ngày 14/01/2027). Tuần 01/02/2027: kịch bản sửa / bỏ menu thêm – `../../2026-12-20/MENU-SET-3/MENU-SET-3.md`.

## 2. Test tự động (`dotnet test` 1313/1313)
Set CRUD + trần (`Menu/MenuSetTests`), Gợi ý tuần 28 ô + báo ô buộc lặp khi thiếu menu · Gửi khóa / Rút lại / Trả lại / Duyệt & công bố · Excel theo mã menu (`Menu/MenuWeekSetTests`), Thêm menu + về 0 + trần 3 + giờ chốt, phiếu Excel theo mã menu, D-91 trần (`Menu/MenuSetOrderTests`), LinePortions LC1 + MRP (`Sales/OrderOptionTests`, `Purchasing/MrpTests`), chép tuần (`Sales/OrderOptionTests`). Số nhu cầu trước / sau tuần UAT 14/12: PROGRESS (phần món 555.613 → 553.202).

## 3. Responsive-audit 7 cỡ (390 · 768 · 900 · 1024 · 1180 · 1366 · 1440) × 3 vai trò
`menu-set` 49 · `menu-menu` 63 · `crm-order-week` 42 · `crm-order` 42 = **196 lượt, 0 lỗi** (`audit-*.md`; ảnh thô không lưu).

## 4. Màn thật cạnh mockup (`docs/frontend-handoff/assets/thuc-don-theo-menu`, bản 2)

**Khác mockup có chủ đích:** (a) Đơn hàng theo ngày – "Menu trong ngày" đặt dưới tên điểm giao (không thêm cột – bảng 8 cột đã sát ở 768–1180 px), lọc là nút **Menu** (Có menu thêm · Vượt FC) thay ô tích. (b) Chi tiết điểm giao – tổng bữa ở dòng bữa (khuôn D-177, không thêm dòng "Tổng Trưa" / cột Tuần); dòng menu thêm theo lựa chọn của ngày nên có thể khác menu theo ngày (nhãn "Menu thêm", hiện tên khi cả tuần một menu); bỏ menu = sửa số về 0 (không có link "bỏ"). (c) Bếp trưởng không có quyền Đăng ký suất / Đơn theo ngày (đúng ma trận quyền) – xem menu thêm ở Thực đơn tuần.
**Dữ liệu cần Kế hoạch rà:** vài menu FC rất cao (Gà rang lá chanh 456 %, Thịt quay xá xíu 448 %) – do giá nguyên liệu / định lượng công thức trên DB dev, không phải lỗi tính.

### 1. Danh sách menu

| Vai trò | Cỡ | Màn thật | Mockup |
|---|---|---|---|
| NV kinh doanh | 1366 | ![](1-danh-sach-menu-kd-that-1366.jpg) | ![](1-danh-sach-menu-kd-mockup-1366.jpg) |
| NV kinh doanh | 390 | ![](1-danh-sach-menu-kd-that-390.jpg) | ![](1-danh-sach-menu-kd-mockup-390.jpg) |
| COO | 1366 | ![](1-danh-sach-menu-coo-that-1366.jpg) | ![](1-danh-sach-menu-coo-mockup-1366.jpg) |
| COO | 390 | ![](1-danh-sach-menu-coo-that-390.jpg) | ![](1-danh-sach-menu-coo-mockup-390.jpg) |
| Bếp trưởng | 1366 | ![](1-danh-sach-menu-bep-that-1366.jpg) | ![](1-danh-sach-menu-bep-mockup-1366.jpg) |
| Bếp trưởng | 390 | ![](1-danh-sach-menu-bep-that-390.jpg) | ![](1-danh-sach-menu-bep-mockup-390.jpg) |

### 2. Thực đơn tuần (đã công bố)

| Vai trò | Cỡ | Màn thật | Mockup |
|---|---|---|---|
| NV kinh doanh | 1366 | ![](2-thuc-don-tuan-kd-that-1366.jpg) | ![](2-thuc-don-tuan-kd-mockup-1366.jpg) |
| NV kinh doanh | 390 | ![](2-thuc-don-tuan-kd-that-390.jpg) | ![](2-thuc-don-tuan-kd-mockup-390.jpg) |
| COO | 1366 | ![](2-thuc-don-tuan-coo-that-1366.jpg) | ![](2-thuc-don-tuan-coo-mockup-1366.jpg) |
| COO | 390 | ![](2-thuc-don-tuan-coo-that-390.jpg) | ![](2-thuc-don-tuan-coo-mockup-390.jpg) |
| Bếp trưởng | 1366 | ![](2-thuc-don-tuan-bep-that-1366.jpg) | ![](2-thuc-don-tuan-bep-mockup-1366.jpg) |
| Bếp trưởng | 390 | ![](2-thuc-don-tuan-bep-that-390.jpg) | ![](2-thuc-don-tuan-bep-mockup-390.jpg) |

### 3. Đăng ký suất – chi tiết điểm giao có menu thêm

| Vai trò | Cỡ | Màn thật | Mockup |
|---|---|---|---|
| NV kinh doanh | 1366 | ![](3-diem-giao-them-menu-kd-that-1366.jpg) | ![](3-diem-giao-them-menu-kd-mockup-1366.jpg) |
| NV kinh doanh | 390 | ![](3-diem-giao-them-menu-kd-that-390.jpg) | ![](3-diem-giao-them-menu-kd-mockup-390.jpg) |
| COO | 1366 | ![](3-diem-giao-them-menu-coo-that-1366.jpg) | ![](3-diem-giao-them-menu-coo-mockup-1366.jpg) |
| COO | 390 | ![](3-diem-giao-them-menu-coo-that-390.jpg) | ![](3-diem-giao-them-menu-coo-mockup-390.jpg) |
| Bếp trưởng (không có quyền – đúng) | 1366 | ![](3-diem-giao-them-menu-bep-that-1366.jpg) | ![](3-diem-giao-them-menu-bep-mockup-1366.jpg) |
| Bếp trưởng (không có quyền – đúng) | 390 | ![](3-diem-giao-them-menu-bep-that-390.jpg) | ![](3-diem-giao-them-menu-bep-mockup-390.jpg) |

### 4. Đơn hàng theo ngày

| Vai trò | Cỡ | Màn thật | Mockup |
|---|---|---|---|
| NV kinh doanh | 1366 | ![](4-don-theo-ngay-kd-that-1366.jpg) | ![](4-don-theo-ngay-kd-mockup-1366.jpg) |
| NV kinh doanh | 390 | ![](4-don-theo-ngay-kd-that-390.jpg) | ![](4-don-theo-ngay-kd-mockup-390.jpg) |
| COO | 1366 | ![](4-don-theo-ngay-coo-that-1366.jpg) | ![](4-don-theo-ngay-coo-mockup-1366.jpg) |
| COO | 390 | ![](4-don-theo-ngay-coo-that-390.jpg) | ![](4-don-theo-ngay-coo-mockup-390.jpg) |
| Bếp trưởng (không có quyền – đúng) | 1366 | ![](4-don-theo-ngay-bep-that-1366.jpg) | ![](4-don-theo-ngay-bep-mockup-1366.jpg) |
| Bếp trưởng (không có quyền – đúng) | 390 | ![](4-don-theo-ngay-bep-that-390.jpg) | ![](4-don-theo-ngay-bep-mockup-390.jpg) |
