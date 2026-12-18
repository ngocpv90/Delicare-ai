# UAT-FULL-3-FIX – sửa 5 lỗi 🟠 của UAT-FULL-3 (15/12/2026)

Nhánh `feat/UAT-FULL-3-FIX-loi-cam` (tách từ `feat/UAT-FULL-3-uat-toan-bo`, đã chứa main `9c5c8b59`). DB dev `AppDelicare`.
API nhánh sửa: cổng 5136 · giao diện: ng serve 4211 · tài khoản `uat.*` (không admin).

## Kết quả theo lỗi

| Mã | Lỗi | Đã sửa | Bằng chứng | Kết luận |
|---|---|---|---|---|
| G3-HN-1 🟠 | Chuông (Common/GetAlerts) quét toàn bảng AuditChange → 24 phiên cùng mở quá 30 s, lỗi 500 | Migration `20261215_01_auditchange_index.sql`: 2 chỉ mục không unique `IX_AuditChange_CreatedDate`, `IX_AuditChange_IdChange` (cột Action / EntityName là nvarchar(max) → để ở INCLUDE). Số đếm hậu kiểm QA đệm CHUNG mọi người (60 s, cùng thế hệ đệm chuông) | Chạy migration DB dev: chạy 1; lần 2: 0 việc. Đọc trang: đếm QA 45.015 → 945; lịch sử 1 bản ghi 45.015 → 3. Đo tải (bảng dưới) | **Đạt** |
| KIT3-E16-1 🟠 | Cá basa rim sa tế: Sa tế 100 Lọ / 100 suất (1 lọ / suất) | Luật bao gói: công thức ≥ 2 dòng, đơn vị Lọ / Chai / Gói / Hộp / Hũ / Bịch / Túi / Thùng / Can / Bình / Bao > 0,2 / suất → cảnh báo (`BusinessRules:RecipePackUnitCodes`, `RecipePackUnitPerPortionMax`, PROPOSED). Bao gói không áp ngưỡng dưới (1 lọ / 100 suất bình thường). Cảnh báo theo dòng ở bảng giá vốn + hồ sơ món (công thức đã khóa vẫn thấy) | Ảnh 310 / 311 (uat.ops-kit): "Định lượng bất thường: Sa tế 1 Lọ / suất – kiểm lại đơn vị". Dữ liệu DB dev qua luồng nghiệp vụ: uat.ops-kit lập MON-0087-V3 / MON-0108-V3 (Sa tế 1 Lọ / 100 suất), uat.coo duyệt → Đã khóa, áp dụng từ 15/12 (lần gửi đầu số chưa đổi → uat.coo từ chối XN-261215-001/002, sửa lại, duyệt XN-261215-003/004) | **Đạt** (số 1 lọ / 100 suất PROPOSED – bếp trưởng xác nhận) |
| KSTORE3-E17-1 🟠 | Bếp khai 6 kg cơm dư (nguyên liệu thô Gạo) → kho bảo quản không có dòng nhận | KitchenStoreService dựng dòng "thành phẩm đã nấu" cả cho nguyên liệu THÔ mà bếp đã khai thành phẩm dư (trước chỉ hàng sơ chế) | Test `KitchenTodayTests.Cooked_leftover_declared_for_raw_ingredient_reaches_kitchen_store` | **Đạt bằng test** – chưa chạy lại trên giao diện (mẻ hôm nay chưa ghi sổ xuất) |
| SALES3-E05-1 🟠 | Sau 20:00 đơn sang Đang sản xuất ngay → không xin sửa được (luật D-165 e tới 23:59 không dùng được) | Đơn Đang sản xuất được "Yêu cầu sửa sau chốt" tới 23:59; Đã chốt ↔ Đang sản xuất cùng giai đoạn duyệt. Duyệt: tăng → lệnh bổ sung CHỈ PHẦN TĂNG (nhãn 🔴 Tăng suất sau chốt), đơn giữ Đang sản xuất; giảm → ghi số mới (tiền đúng), lệnh giữ nguyên, báo Kế hoạch + Bếp giảm mẻ (PROPOSED). Màn Đơn hàng theo ngày hiện nút Đổi số cho dòng Đang nấu khi chưa quá hạn | Test `AutoPlanAfterLockTests.In_production_order_can_change_after_cutoff_and_only_delta_is_supplemented` (100 → 130: lệnh bổ sung 30, kế hoạch 130; 130 → 90: không sinh lệnh) | **Đạt** – test + giao diện thật lượt tối 15/12 (mục dưới) |
| PLAN3-E06-1 🟠 | Tin 21:00 cho kho báo "Cần 0 · ✅ Đủ" (MaterialRequirement rỗng khi kế hoạch tự phát hành) | Job IngredientsTonight: có lệnh SX → cùng nguồn màn Kế hoạch (giữ chỗ của lệnh đã ra: chưa giữ đủ), thêm "vẫn thiếu sau giờ chốt NCC" cùng nguồn Việc của tôi Mua hàng, nhãn rõ từng số; kế hoạch Nháp → MRP như cũ. Đơn vị đếm làm tròn lên (199,46 Cái → 200) | Test `AutoPlanAfterLockTests.Ingredients_tonight_reports_reservation_shortage_when_plan_released_at_cutoff` | **Đạt** – test + chạy job thật lượt tối 15/12 (mục dưới) |

## Đo tải chuông (G3-HN-1) – API nhánh sửa, DB dev

| Lượt | Phiên | Lượt gọi | Thời gian | Lỗi | GetAlerts max | GetMyPending max | MyTask/GetMine max |
|---|---|---|---|---|---|---|---|
| 24 vai – vòng 1 (đệm lạnh) | 24 | 96 | 5,3 s | 0 | 3.315 ms | 2.314 ms | 5.323 ms |
| 24 vai – vòng 2 / 3 | 24 | 96 | 3,0 s | 0 | 50 / 30 ms | 747 / 651 ms | 2.970 / 2.976 ms |
| 48 phiên – vòng 1 / 2 | 48 | 192 | 4,1 s | 0 | 108 / 84 ms | 1.486 / 1.417 ms | 4.066 / 4.059 ms |

UAT-FULL-3 (trước sửa): GetAlerts quá 30 s → 500 (3 lần), một lần 280 s; Việc của tôi 16–41 s.

## Lượt tối 15/12 (20:38–20:52) – giao diện thật SALES3-E05-1, PLAN3-E06-1

Môi trường: API nhánh sửa publish lại (cổng 5136, KitchenStore / Leftover bật, mã backend trùng 3aad9f18), ng serve 4211 trỏ 5136, DB dev. Không đụng Job PID 15796 / API 5125.
Lần thử đầu bị từ chối "chỉ xin sửa sau giờ chốt cho đơn Nháp / Đã gửi / Đã xác nhận / Đã chốt" vì ng 4211 (mở cho FLOW9) còn trỏ API 5125 code cũ – không ghi dữ liệu; đã chạy lại ng trỏ 5136, ảnh lần đầu đã xóa.

| Bước | Vai | Thao tác | Kết quả | Ảnh |
|---|---|---|---|---|
| 1 | uat.sal-sales | Đơn hàng theo ngày 16/12 (Tất cả 41) | 21 dòng Đang nấu có nút Đổi số; ngăn Đổi số báo "Đã qua giờ chốt – cần Trưởng KD hoặc COO duyệt trước 23:59" | 320 / 321 |
| 2 | uat.sal-sales | DH-261209-0026 Phenikaa trưa 11 → 14, lý do Khách báo muộn → Gửi duyệt | "Đã gửi yêu cầu sửa sau chốt – chờ duyệt"; dòng hiện "Sửa sau chốt – chờ duyệt" | 322 |
| 3 | uat.sal-head | Phê duyệt › Đơn hàng theo ngày: XN-261215-013 (3 cảnh báo: kế hoạch đã phát hành → sinh lệnh + mẻ bổ sung; thiếu nguyên liệu; +240.000 đ) → tích đã xem cảnh báo → Duyệt | "Đã duyệt DH-261209-0026". DB: dòng 14, đơn **giữ Đang sản xuất**; 7 lệnh bổ sung LS-261215-0003…0009 = 7 món × **3 suất** (chỉ phần tăng), mỗi lệnh 1 mẻ; tổng kế hoạch 16/12 78.609,2 → 78.630,2 (+21 phần món) | 323 / 324 / 325 |
| 4 | uat.ops-plan | Chi tiết lệnh LS-261215-0003 (Cải thảo xào) | Số suất 3, ghi chú "🔴 Tăng suất sau chốt – đơn DH-261209-0026 – ca TRUA – kế hoạch KS-261216 – duyệt sau giờ chốt XN-261215-013"; mẻ ME-261216-TRUA-24 "🔴 Bổ sung sau chốt" | 332 / 333 |
| 5 | uat.sal-sales → uat.coo | DH-261209-0019 Neoimplant 3 → 2 → Gửi duyệt; COO duyệt XN-261215-014 | Dòng 2, đơn giữ Đang sản xuất, **không sinh lệnh**, tổng kế hoạch giữ 78.630,2. Log API 20:47:49: tin PLAN_READY (Giảm suất sau chốt) dựng cho **36 người** có màn Kế hoạch SX / Mẻ – DB dev chưa ai liên kết bot nên 0 tin vào hàng đợi | 326 / 327 / 328 / 329 |
| 6 | uat.ops-plan | Kế hoạch sản xuất 16/12 | "24 nguyên liệu chưa giữ đủ cho lệnh đã ra – lệnh vẫn chạy KS-261216" | 330 / 331 |
| 7 | uat.fin-it | Job tự động › Nguyên liệu cho ngày mai → Chạy ngay (API nhánh sửa) | Thành công 20:50: "26 nguyên liệu, chưa giữ đủ / thiếu **24**, sau giờ chốt NCC thiếu **16**, 0 tin" (không có nhân viên kho liên kết bot) | 334 / 335 |
| 8 | uat.ops-scm | Việc của tôi | "Ngày 16/12 thiếu **16** nguyên liệu sau giờ chốt NCC" | 336 |

Kết luận: SALES3-E05-1 **Đạt** (tăng chỉ bổ sung phần tăng, đơn giữ Đang sản xuất; giảm không sinh lệnh, có tin cho Kế hoạch / Bếp). PLAN3-E06-1 **Đạt** (24 = màn Kế hoạch SX; 16 = Việc của tôi Mua hàng; hết "Cần 0 · ✅ Đủ").

Mới phát hiện (🟡, chưa sửa):
- SALES3-EV-1 🟡: ghi chú lệnh bổ sung in mã ca "TRUA" (nên "Trưa") – luật chữ D-88 c. → **đã sửa** (mục dưới).
- SALES3-EV-2 🟡: ngăn Đổi số ở 1440 – khung cảnh báo "Đã qua giờ chốt" xuống dòng vụn từng cụm chữ đậm (ảnh 320). → **đã sửa** (mục dưới).

## Sửa 2 🟡 lượt tối (nhánh `feat/UAT-FULL-3-FIX2-chu-ca-canh-bao`, 15/12 21:00)

| Mã | Đã sửa | Kiểm | Kết luận |
|---|---|---|---|
| SALES3-EV-1 🟡 | Chữ người đọc ở luồng sản xuất in **tên ca** thay mã ca: ghi chú lệnh bổ sung sau chốt, ghi chú lệnh khi phát hành kế hoạch, lỗi thiếu giờ xuất bếp, ghi chú phiếu xuất ca + tin "📦 Phiếu xuất ca" (ProductionPlanService / .Supplement / .Issue). Mã ca vẫn giữ ở cột ShiftCode, số mẻ và khóa chống gửi trùng | Test `AutoPlanAfterLockTests` thêm kiểm "ca Trưa AP9" (8/8 đạt; nhóm sản xuất 21/21). Giao diện thật: uat.sal-sales DH-261209-0026 14 → 15, uat.sal-head duyệt XN-261215-015 → 7 lệnh LS-261215-0010…0016 × 1 suất, ghi chú "– ca Trưa –" (ảnh 341 / 342). Lệnh cũ LS-261215-0003…0009 giữ chữ cũ (dữ liệu đã ghi, không sửa tay) | **Đạt** |
| SALES3-EV-2 🟡 | CSS chung `.notice`: chữ đậm trong đoạn nội dung (khối con) nằm cùng dòng; chỉ tiêu đề đậm đứng riêng (app.css) – áp mọi khung cảnh báo | Ngăn Đổi số 1440 / 390: câu chạy liền (ảnh 337 / 338). responsive-audit `crm-order` / uat.sal-sales 8 lượt 0 lỗi, `prod-plan` / uat.ops-plan 4 lượt 0 lỗi; ng build đạt | **Đạt** |

Ảnh ở `UAT-FULL-3-FIX2/img/flow/` (337–342).

## Kiểm chung
- `dotnet test` toàn bộ: 1.220 test – lượt chạy cả bộ có 34 test lỗi rải rác nhóm không liên quan (máy bận song song); chạy lại đúng 34 test đó: 34/34 đạt; nhóm liên quan (Menu 39, KitchenToday / KitchenStore 10, AutoPlanAfterLock 8, Job) đạt.
- Build FE (ng build) đạt; full-flow.http trên API nhánh sửa: 250/250 đạt (bộ DEMOUF3FX, ngày ăn 28/12).
- responsive-audit (ng 4211): `menu-dish` / uat.ops-kit 8 lượt 0 lỗi · `crm-order` / uat.sal-sales 8 lượt 0 lỗi (`menu-recipe` đã gộp vào Món ăn – không còn mục menu).
- Luật DB: chỉ thêm chỉ mục không unique; không bảng / cột / khóa ngoại; cú pháp 2022.

## Chưa làm / còn rủi ro
- Tin bot (bổ sung / giảm suất / 21:00) chưa xem được nội dung thật vì DB dev chưa có tài khoản liên kết bot – đã kiểm người nhận (log) và số liệu (kết quả job).
- 2 🟡 mới ở lượt tối (SALES3-EV-1, SALES3-EV-2) – đã sửa; lệnh / phiếu ghi trước khi sửa vẫn mang chữ mã ca cũ.
- KSTORE3-E17-1 chưa chạy lại cả luồng bếp khai dư → kho bảo quản nhận trên giao diện.
- Giảm suất sau chốt không tự cắt lệnh / mẻ / giữ chỗ / phiếu xuất Nháp đã phát hành – chỉ báo (PROPOSED – BA/PO CONFIRM). Dòng giảm về 0 chỉ báo số dòng, không tách theo món.
- Số giữ chỗ / phiếu xuất của đơn vị đếm vẫn có số lẻ (199,46 Cái) – mới làm tròn ở tin 21:00.
- Rà định mức còn 2 công thức đang dùng sai rõ (cảnh báo mới đã hiện): MON-0374-V2 Tỏi gà 4.400 Gói / 100 suất, MON-0574-V2 Xôi 5.500 Suất / 100 suất – chờ bếp trưởng xác nhận số đúng.
- Sa tế 1 lọ / 100 suất là số đề xuất (theo MON-0326) – bếp trưởng xác nhận.
