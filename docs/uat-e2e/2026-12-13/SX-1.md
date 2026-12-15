# Biên bản nghiệm thu SX-1 – Sản xuất "luôn ra lệnh phần làm được" (D-191, D-194 gói 2)

- Ngày: 13/12/2026 · Nhánh `feat/SX-1-san-xuat-luon-ra-lenh` · DB dev · API http://localhost:5125 · FE http://localhost:4200
- Cách chạy: Playwright có giao diện (Chrome), tài khoản `uat.ops-kit` (Bếp trưởng), `uat.ops-plan` (Kế hoạch), `uat.coo` (COO), `uat.qa`, `uat.ops-kstore` – không dùng admin.
- Mockup đối chiếu: `docs/frontend-handoff/assets/san-xuat/index.html` (Ghi chú duyệt bảng A + B + mục C).

## 1. Chạy lại bước UAT

| Bước | Vai | Kết quả | Ảnh thật · mockup |
|---|---|---|---|
| E06 Kế hoạch 13/12 sau chốt | uat.coo | **Đạt** – KS-261213-2 "Đã phát hành", đầu trang "13.432 suất ăn · 74.283 phần món · 21 món", thẻ "Suất ăn đã chốt 13.432" (cùng số màn 7 ngày). Duyệt kế hoạch nháp KS-261202 → trang giữ nguyên + "Đã duyệt kế hoạch KS-261202 – bấm "Ra lệnh" để phát hành cho bếp" | [1366](SX-1/img/e06-coo-chi-tiet-ke-hoach-1366.png) · [390](SX-1/img/e06-coo-chi-tiet-ke-hoach-390.png) |
| E07 Kế hoạch sản xuất | uat.ops-plan | **Đạt** – chỉ số "Hôm nay 13/12: 22 lệnh · 21 / 21 món", "3 việc cần xử lý", "Chốt đơn 14/12 lúc 20:00"; Cần xử lý: Thiếu NL 13/12 (Xem thiếu – bảng số kiểu Việt), Chưa có kế hoạch 14/12 + 16/12 ("Đơn đã chốt 185 suất (2 đơn) nhưng chưa có kế hoạch…"); 7 ngày tới: ô xanh 13/12 "21 / 21 món đã ra lệnh", 14/12 + 16/12 "Chưa có kế hoạch" cam | [Cần xử lý 1366](SX-1/img/e07-ops-plan-ke-hoach-can-xu-ly-1366.png) · [390](SX-1/img/e07-ops-plan-ke-hoach-can-xu-ly-390.png) · [7 ngày 1366](SX-1/img/e07-ops-plan-ke-hoach-7-ngay-1366.png) · [390](SX-1/img/e07-ops-plan-ke-hoach-7-ngay-390.png) · [mockup](SX-1/img/mockup-plan-1366.png) |
| E16 Bếp hôm nay ca Trưa | uat.ops-kit | **Đạt** – tab Theo giờ 21 · Nấu 19 · Giao dư 0 · Đã xong 2; chỉ số "Trưa: 2 / 21 mẻ xong", "19 mẻ trễ"; nút **Bắt đầu cả 19 mẻ chờ**; Theo giờ vẽ thanh mẻ theo dây chuyền + vạch | [Theo giờ 1366](SX-1/img/e16-ops-kit-bep-hom-nay-theo-gio-1366.png) · [390](SX-1/img/e16-ops-kit-bep-hom-nay-theo-gio-390.png) · [Nấu 1366](SX-1/img/e16-ops-kit-bep-hom-nay-nau-1366.png) · [390](SX-1/img/e16-ops-kit-bep-hom-nay-nau-390.png) · [mockup](SX-1/img/mockup-kitchen-1366.png) |
| E16 Theo giờ (Kế hoạch / COO) | uat.ops-plan · uat.coo | **Đạt** – Kế hoạch được cấp Xem Bếp hôm nay (trước xem tiến độ ở Mẻ nấu – nay ẩn); không có nút thao tác | [Kế hoạch 1366](SX-1/img/e16-ops-plan-bep-hom-nay-theo-gio-1366.png) · [390](SX-1/img/e16-ops-plan-bep-hom-nay-theo-gio-390.png) · [COO 1366](SX-1/img/e16-coo-bep-hom-nay-theo-gio-1366.png) · [390](SX-1/img/e16-coo-bep-hom-nay-theo-gio-390.png) |
| E19 Sổ sản xuất | uat.ops-kit | **Đạt** – 4 tab Mẻ 133 · Sản lượng 56 · Hao hụt suất · Lệnh SX 72; **+ Ghi hao hụt** (ME-261213-SANG6H-01, Hư hỏng, 3 suất, "[UAT SX-1] rơi khay khi chia") → "Đã ghi hao hụt", dòng hiện người ghi; **Xuất Excel** → `So_san_xuat_20261213.xlsx` 4 sheet Mẻ / Sản lượng / Hao hụt suất / Lệnh SX | [Hao hụt 1366](SX-1/img/e19-ops-kit-so-san-xuat-hao-hut-1366.png) · [390](SX-1/img/e19-ops-kit-so-san-xuat-hao-hut-390.png) · [mockup](SX-1/img/mockup-book-1366.png) |
| E19 Sổ sản xuất (vai xem) | uat.ops-plan · uat.qa · uat.coo · uat.ops-kstore | **Đạt** – xem 4 tab + Xuất Excel, không có nút Ghi hao hụt; bấm dòng → trang chi tiết mẻ mở được (QA vẫn xem mẻ dù Mẻ nấu ẩn menu) | [Kế hoạch 1366](SX-1/img/e19-ops-plan-so-san-xuat-me-1366.png) · [390](SX-1/img/e19-ops-plan-so-san-xuat-me-390.png) |
| Link cũ | uat.ops-kit | **Đạt** – `#/prod-batch` → `#/prod-kitchen-today?tab=time`; `#/prod-waste` → `#/prod-book?tab=waste`; `#/prod-batch?id=` → trang chi tiết mẻ | – |

## 2. Mã vấn đề (biên bản UAT-FULL 13/12)

| Mã | Kết quả |
|---|---|
| PLAN-E06-1 🔴 | **Đóng** – không còn giữ cả ngày; job phát hành từng (ca × món), thiếu NL vẫn ra lệnh + việc "Thiếu NL" (SX-1.1, test `AutoPlanAfterLockTests`) |
| COO-E06-1 🔴 | **Đóng** – không còn kế hoạch "chờ COO duyệt"; món chờ công thức → tin cho Bếp trưởng + COO, việc ở Việc của tôi (SX-1.1) |
| COO-E06-2 🟠 | **Đóng** – đầu trang + thẻ dùng suất ăn đã chốt (13.432), phụ "74.283 phần món" |
| COO-E06-3 🟡 | **Đóng** – sau Duyệt / Ra lệnh giữ trang chi tiết (`APP.refresh`) + thông báo kèm số kế hoạch |
| PLAN-E07-1 🟡 | **Đóng** – cảnh báo giữ chỗ dùng số kiểu Việt, tối đa 2 số lẻ (`ReservationRules.Num`); hộp Xem thiếu là bảng |
| PLAN-E07-2 | **Đóng** – đơn chốt mà chưa có kế hoạch → dòng "Chưa có kế hoạch" ở Cần xử lý + Việc của tôi Kế hoạch + Bếp trưởng |
| KIT-E16-7 🟡 | **Đóng** – nút "Bắt đầu cả n mẻ chờ" (một lý do chung khi thiếu NL) |
| KIT-E18-1 🟡 | **Giải thích tổng + chuyển phần còn lại sang GH-1** – ca Sáng 13/12 là **4.254 suất** (không phải 932 – 932 là Bánh giò); 12.762 phần = 3 phần / suất (món chính giò / mì que / bánh tẻ + sữa + trứng / chả) → tổng đúng. Phần chia theo **điểm giao** lệch (điểm 5 suất nhận 9 bánh mì que) là phân bổ của Chia suất & đóng gói → xử lý ở GH-1 (giao hàng theo ca) |

## 3. Đối chiếu Ghi chú duyệt (mockup san-xuat)

| Mục | Kết quả |
|---|---|
| A1 món thiếu công thức → chỉ món đó chờ; khóa công thức → tự ra lệnh | ✓ SX-1.1 + Bếp hôm nay › Nấu "Món chờ công thức" (test `Kitchen_today_lists_planned_dishes_waiting_for_a_recipe`) |
| A2 thiếu NL / quy đổi → vẫn ra lệnh + việc | ✓ |
| A3 giờ ca đã qua → vẫn ra lệnh, mẻ trễ | ✓ (19 mẻ trễ ca Trưa) |
| A4 sửa tay → Cần xử lý + Phát hành; quá 20:00 tự phát hành | ✓ SX-1.1 |
| A5 lỗi khác → ra phần không lỗi | ✓ SX-1.1 (phát hành từng ca) |
| A6 Chờ QC | ✓ D-190 / QA-1.1 |
| A7 giải phóng giữ chỗ 22:00 | ✓ có sẵn `ProductionAutoCloseJob` |
| B 3.1 → 5.4, Theo dõi ca, Tra cứu | ✓ theo bảng mục 1 |
| C Menu Sản xuất 4 → 3 | ✓ Bếp hôm nay · Kế hoạch sản xuất · Sổ sản xuất; Mẻ nấu / Hao hụt ẩn **giữ quyền** |

## 4. Kiểm tra kỹ thuật

- `dotnet test` toàn bộ: **1165 / 1166** – 1 lỗi `AgentEventsAi4Tests.Hermes_down_or_disabled_does_not_block_business` do thời gian khi chạy chung, chạy riêng **đạt**. Test mới `ProductionBookSx1Tests` (3).
- full-flow (FULL): **238 / 238**; `ng build` đạt.
- responsive-audit 7 cỡ (390 · 768 · 820 · 1024 · 1180 · 1366 · 1440) × `prod-kitchen-today`, `prod-plan`, `prod-book` × `uat.ops-kit`, `uat.ops-plan`, `uat.coo`: **35 lượt, 0 lỗi** (sửa trong lúc nghiệm thu: thanh Theo giờ chồng nhau trên máy cảm ứng; số lượng "162,225 kg" → tối đa 2 số lẻ khi ≥ 1).
- DB dev: `ObjectMenu_seed`, `UserRole_seed`, `Z_Menu_sync` (lần 2 = 0), `D79_permission_matrix` DryRun=0 (lần 2 = 0), `CHECK_menu_permission` = 0.

## 5. Phát hiện trong lúc nghiệm thu (đã sửa)

- **Ẩn menu làm mất quyền máy chủ:** quyền chỉ tính trên mục menu đang bật (MENU-4.3) → ẩn Mẻ nấu làm bếp bị 403 khi Ghi hao hụt. Sửa: `IPermissionService.HiddenKeepRights` (`#/prod-batch`, `#/prod-waste`) – mục ẩn này vẫn tính quyền; giao diện gộp quyền Bếp hôm nay / Sổ sản xuất cho 2 mã này. Mục ẩn khác giữ nguyên quy tắc cũ (test).
- Kế hoạch (OPS-PLAN) mất xem tiến độ mẻ khi Mẻ nấu ẩn → cấp Xem Bếp hôm nay (mockup mục C).
