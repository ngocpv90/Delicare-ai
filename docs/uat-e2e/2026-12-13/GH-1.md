# Biên bản nghiệm thu GH-1 – Giao hàng theo ca (D-194 gói 3)

- Ngày: 13/12/2026 · Nhánh `feat/GH-1-giao-hang-theo-ca` · DB dev · API http://localhost:5125 · FE http://localhost:4200
- Cách chạy: Playwright (Chrome), tài khoản `uat.ops-log` (Điều phối, đóng vai tài xế – không có tài khoản UAT tài xế riêng), `uat.ops-kit` (Bếp – chia suất, lưu mẫu), `uat.coo` (xem), `uat.ops-pos` – không dùng admin cho thao tác màn. Admin chỉ dùng để chạy chuyển đổi dữ liệu một lần + lập lại chuyến theo ca + gán `uat.ops-log` làm tài xế chuyến Sáng.
- Mockup đối chiếu: `docs/frontend-handoff/assets/giao-hang-theo-ca/index.html` (Ghi chú duyệt bảng A ① → ⑨ + bảng B 5.4 → 7.2).

## 0. Dữ liệu DB dev trước khi chạy
- Migration `20261213_01_delivery_order_shift.sql` (cột `DeliveryOrder.ShiftId` NULL được – anh duyệt) đã chạy, lần 2 = 0.
- `DeliveryRoute/ConvertToShifts` (chạy thử → thật → lần 2): 13/12 tách 17 đơn giao, đặt ca 3, chuyến gộp 1 (giữ ca Sáng, bỏ 3 điểm khác ca); 12/12 tách 17, đặt ca 7, chuyến gộp 1. Lần 2 = 0 việc.
- `DeliveryRoute/Plan` 13/12 (8 xe): **18 chuyến mới** – Trưa 8 · Tối 8 · Đêm 2 (xe XE-00107 / 00108 chạy 3 chuyến / ngày, xuất bến 09:00 / 15:00 / 21:30); chuyến Sáng CX-261213-XE00111-01 giữ nguyên.

## 1. Chạy lại bước UAT

| Bước | Vai | Kết quả | Ảnh thật · mockup |
|---|---|---|---|
| E18 Chia suất ca Sáng / Trưa | uat.ops-kit | **Đạt** – ma trận nhóm theo chuyến của ca + giờ xuất bến ("CX-261213-XE00103-01 · xuất bến 09:00 · 0/2 điểm đủ"); điểm Bãi Đúc 2 ca Sáng 21 suất = Bánh giò 5 + Bánh mì que 9 + Bánh tẻ 7 (mỗi suất 1 món chính) = Sữa 21 | [1366](GH-1/img/ops-kit-log-packing-order-1366.png) · [390](GH-1/img/ops-kit-log-packing-order-390.png) · [mockup](GH-1/img/mock-kit-pack-1366.png) |
| E19 Giao hàng hôm nay – chọn ca | uat.ops-log | **Đạt** – tiêu đề "Giao hàng hôm nay", ô ca Sáng / Trưa / Tối / Đêm; "Sáng: 17 / 17 điểm đủ thực đơn", Trưa "0 / 20 … 0 / 8 chuyến"; giờ giao ca Trưa 10:00 (bắt đầu ca 10:30 − 30′), xuất bến 09:00 | [Trưa 1366](GH-1/img/today-trua-1366.png) · [mockup](GH-1/img/mock-log-today-1366.png) · [390 mockup](GH-1/img/mock-log-today-390.png) |
| E19 Xe / tài xế… | uat.ops-log | **Đạt** – hộp Xe / tài xế (chuyến "Chưa có tài xế"), lưu → "Đã cập nhật xe / tài xế" | [1366](GH-1/img/e19-b1-taixe-1366.png) |
| E19 Xếp lên xe ca Sáng | uat.ops-log | **Đạt** – ca Sáng chia đủ → "Đã xếp CX-261213-XE00111-01 lên xe" **không chờ ca khác** (LOG-E19-1) | – |
| E19 Xuất bến < 60 °C | uat.ops-log | **Đạt** – nhập 55 → hiện ô khắc phục; bấm thiếu khắc phục → "Dưới 60 °C – ghi hành động khắc phục"; có khắc phục → máy chủ **chặn**: "Mẻ chưa lưu mẫu thức ăn: ME-261213-SANG6H-07; Nhiệt độ … 55 °C dưới ngưỡng" – chỉ xét mẻ **của ca Sáng** | [1366](GH-1/img/e19-b3-xuatben-1366.png) |
| E19 Trưa chưa đủ → xếp có điều kiện | uat.ops-log | **Đạt** – hộp "Chuyến … chưa đủ thực đơn của ca" liệt kê món ca Trưa còn thiếu + ô lý do | [1366](GH-1/img/e19-b4-codieukien-1366.png) |
| Lưu mẫu mẻ ca Sáng | uat.ops-kit | **Đạt** – `ProductionBatch/RecordSampleRetained` ME-261213-SANG6H-07 (QA không có quyền – đúng ma trận: Bếp lưu mẫu) | – |
| E19 Tài xế – Chuyến của tôi (390) | uat.ops-log (tài xế) | **Đạt** – nút ca Trưa / Sáng / Tối; thẻ chuyến "Đã xếp – chờ xuất bến", **Đo nhiệt độ & xuất bến** 72 °C → "Đã xuất bến"; **Đã đến** → "Đã đến điểm giao (máy không gửi được vị trí)"; **Bàn giao…** điểm 1 → Đã giao, khách nhận 230; **Giao thất bại** điểm 2 (Khách không nhận) → "Đã ghi giao thất bại – điều phối sẽ gán chuyến khác"; không tràn ngang ở 390 (G-RESP-1) | [chuyến](GH-1/img/drv-0-chuyen-390.png) · [bàn giao](GH-1/img/drv-2-bangiao-390.png) · [đã đến](GH-1/img/drv-3-daden-390.png) · [thất bại](GH-1/img/drv-4-thatbai-390.png) · [mockup](GH-1/img/mock-drv-mine-390.png) |
| E19 Đang giao / Cần giao lại | uat.ops-log | **Đạt** – Đang giao 1 chuyến, dải 17 điểm, nhiệt độ xuất bến **72 °C** (lần đo cuối – sửa lỗi cũ hiện lần đầu 55 °C), "Điểm n trễ (hẹn 06:00)" theo giờ ca Sáng; Cần giao lại 1 điểm (SGC Cổ Loa – KM12, lý do, từ chuyến) → "+ Lập chuyến" ca Sáng liệt kê điểm này | [Đang giao](GH-1/img/log-danggiao-1366.png) · [Giao lại](GH-1/img/log-giaolai-1366.png) · [Lập chuyến](GH-1/img/e19-lapchuyen-1366.png) |
| Sổ giao hàng | uat.ops-log · uat.coo | **Đạt** – tab Chuyến tuần 07/12 – 13/12, cột Ca ("Cả ngày" cho chuyến cũ), lọc Ca / Trạng thái; Sổ giao nhận; Bản đồ | [1366](GH-1/img/coo-log-execution-1366.png) · [390](GH-1/img/coo-log-execution-390.png) · [mockup](GH-1/img/mock-log-book-1366.png) |
| COO xem | uat.coo | **Đạt** – Giao hàng hôm nay chỉ xem (không có Lập chuyến / Xếp / Xuất bến) | [1366](GH-1/img/coo-log-route-1366.png) · [390](GH-1/img/coo-log-route-390.png) · [mockup](GH-1/img/mock-coo-today-1366.png) |
| E20 Đối soát | uat.ops-pos | **Một phần** – màn mở bình thường; đơn 13/12 mới giao 1 điểm ca Sáng nên chưa có đơn giao đủ các ca để ghi "thiếu 2" (số giao = tổng bàn giao các ca của đơn – không đổi cách tính) | [1366](GH-1/img/ops-pos-crm-reconciliation-1366.png) |

## 2. Mã vấn đề

| Mã | Kết quả |
|---|---|
| LOG-E19-1 🔴 | **Đóng** – mỗi đơn hàng × ca 1 đơn giao, chuyến chỉ một ca, "đủ thực đơn" theo món của ca; ca Sáng chia đủ xếp xe ngay; trễ theo giờ ca |
| LOG-E19-2 🟡 | **Đóng** – Giao hàng hôm nay mở quanh ngày hôm nay (‹ ›), Lập chuyến bắt buộc chọn Ca, ẩn xe Ngừng / [DEMO] |
| G-RESP-1 (Theo dõi giao hàng 390) | **Đóng** – tài xế dùng màn Chuyến của tôi; responsive-audit 7 cỡ 0 lỗi |
| KIT-E18-1 (phần phân bổ theo điểm) | **Đóng** – sau khi tách ca, phần mỗi điểm khớp suất của ca (ví dụ Bãi Đúc 2 ở trên) |

## 3. Đối chiếu bảng A (mockup)

| # | Mới | Bằng chứng |
|---|---|---|
| ① | 1 đơn giao / đơn hàng × ca | test `Plan_by_shift_…` (30 + 50 suất), DB dev 13/12 |
| ② | Đủ thực đơn theo món của ca | `PackingReadiness.MissingByDeliveryAsync`; E19 Sáng 17/17 vs Trưa 0/20 |
| ③ | Tự lập theo từng ca, xe dùng lại | Plan 13/12: 18 chuyến, XE-00107 3 chuyến |
| ④ | Giờ giao theo ca, `Delivery:ArriveBeforeShiftMinutes` = 30 | test `Shift_arrival_and_deadline_follow_shift_window`; Trưa 10:00 |
| ⑤ | Chuyển / gán chỉ cùng ca; Lập chuyến có Ca | test (MovePoint khác ca → 400 "cùng ca"); AssignRoute chặn `RouteShiftMismatch` |
| ⑥ | Xe bận chỉ khi trùng ca (Lập / Plan / Đổi xe) | test Plan không cảnh báo; test Reassign xe 2 sang chuyến ca khác không cảnh báo |
| ⑦ | Chặn xuất bến xét mẻ của ca, < 60 °C giữ | E19 xuất bến: chỉ nêu mẻ ME-261213-SANG6H-07 |
| ⑧ | Trễ so với giờ của ca | E19 "hẹn 06:00" ca Sáng; `RemindLateStops` dùng cùng WindowEnd |
| ⑨ | Chuyển đổi một lần, chạy thử trước | mục 0; test dry / thật / lần 2 = 0 |

Bảng B: 5.4 (E18), 6.1 / 6.1b / 6.2 / 6.3 / 6.3b / 6.3c (E19), 6.4 (bàn giao thu khay giữ nguyên), 7.2 (E20 – không đổi cách tính). Menu: Chia suất & đóng gói · Giao hàng hôm nay · Chuyến của tôi · Sổ giao hàng · Khay hộp theo khách.

## 4. Kiểm tra chung
- `dotnet test` 1168 / 1168 (lần chạy đầu 8 lỗi thời gian khi API vừa tắt – chạy lại xanh); nhóm Delivery / Track / Packing / FullFlow / Menu / D79 137 / 137 sau sửa cuối.
- full-flow.http **238 / 238**; `ng build` đạt.
- responsive-audit 7 cỡ (390 / 768 / 820 / 1024 / 1180 / 1366 / 1440) – log-route, log-my-trip, log-execution, log-packing-order × uat.ops-log / ops-kit / coo: **35 lượt, 0 lỗi**.
- `CHECK_menu_permission.sql` = 0 trên DB dev.

## 5. Chưa làm / còn rủi ro
- Chuyến cũ đã chuyển đổi giữ giờ hẹn cũ của điểm (vd. ca Sáng hẹn 10:30 trên thẻ tài xế, trong khi hạn trễ tính 06:00) – chỉ dữ liệu trước GH-1; chuyến lập mới đúng giờ ca.
- Thẻ "Việc của tôi" cho điều phối / tài xế theo ca → VCT-1.
- Không có tài khoản UAT tài xế riêng – `uat.ops-log` đóng vai.
- Chưa kiểm trên SQL Server 2022 thật (Docker).
