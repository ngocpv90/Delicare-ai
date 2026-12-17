# GH-2.5 – Lập chuyến giống lần trước (D-199 j – T10)

- Ngày: 17/12/2026 · nhánh `feat/GH-2.5-lap-chuyen-giong-lan-truoc` · DB dev · API cổng 5137, giao diện cổng 4213 · tài khoản **uat.ops-log** (Điều phối giao hàng – không phải admin).
- Mockup: `docs/frontend-handoff/assets/phan-hoi-khach-thu-1/index.html`, vai Điều phối (OPS-LOG).
- Dữ liệu: ngày giao 18/12 (đơn đã chốt, 4 ca, mỗi ca 1 chuyến tự lập theo khu vực sau chốt). Ngày chép = 17/12 (lần gần nhất cùng ca; 11/12 cùng thứ tuần trước không có chuyến ca sáng).

## Ảnh thật cạnh mockup

| Bước | Mockup | Thật |
|---|---|---|
| Ca chưa có chuyến – nút "Lập chuyến giống lần trước…" (1366) | [mockup](GH-2.5/mockup-log-route-1366.png) | [ca Sáng](GH-2.5/that-sang-truoc-1366.png) |
| Ca chưa có chuyến (390) | [mockup](GH-2.5/mockup-log-route-390.png) | [ca Tối](GH-2.5/that-toi-truoc-390.png) |
| Hộp xem trước (1366) | [mockup](GH-2.5/mockup-log-copy-1366.png) | [ca Tối](GH-2.5/that-toi-copy-1366.png) |
| Hộp xem trước (390) | [mockup](GH-2.5/mockup-log-copy-390.png) | [ca Tối](GH-2.5/that-toi-copy-390.png) |
| Sau khi lập (1366) | [mockup](GH-2.5/mockup-log-sau-1366.png) | [ca Sáng](GH-2.5/that-sang-sau-1366.png) |
| Sau khi lập (390) | [mockup](GH-2.5/mockup-log-sau-390.png) | [ca Sáng](GH-2.5/that-sang-sau-390.png) · [ca Trưa](GH-2.5/that-trua-sau-390.png) · [ca Tối](GH-2.5/that-toi-sau-390.png) |
| Thay chuyến tự lập (thêm so với mockup) | – | [hộp](GH-2.5/that-dem-thay-1366.png) · [sau](GH-2.5/that-dem-thay-sau-1366.png) |

Khác mockup (chấp nhận): hộp xem trước liệt kê từng chuyến dạng khối (xe · tài xế · giờ xuất bến · suất + điểm theo thứ tự) thay cho 1 dòng tóm tắt – điện thoại đọc được hết danh sách điểm; thêm ô "Thay n chuyến kế hoạch của ca" khi ca đã có chuyến tự lập.

## Kết quả

| # | Bước | Kết quả |
|---|---|---|
| 1 | Ca Sáng 18/12: chuyến tự lập đã được dọn (admin – Điều phối không có quyền Xóa chuyến) → mở Giao hàng hôm nay | Đạt: nút Ca Sáng vẫn hiện kèm "17" đơn chờ (trước đây ca không có đơn giao thì mất nút Ca); dòng gợi ý "Sáng chưa có chuyến – 17 đơn đã chốt chờ xếp…" |
| 2 | Lập chuyến giống lần trước… | Đạt: Chép từ "Thứ Năm 17/12 – sáng (gần nhất) · 1 chuyến"; 1 chuyến · 17 điểm, xe XE-00111, tài xế, xuất bến 04:30, 4.254 suất; nút "Lập 1 chuyến" |
| 3 | Lập 1 chuyến | Đạt: CX-261218-XE00111-05, xuất bến 04:30, 17 / 17 điểm **cùng số thứ tự** với CX-261217-XE00111-01 (truy vấn DB); xem lại → 0 chuyến · 17 điểm đã có chuyến |
| 4 | Ca Trưa 18/12 ở 390 | Đạt: 1 chuyến · 22 điểm → lập; xem lại 22 điểm đã có chuyến |
| 5 | Ca Tối 18/12 ở 390 + 1366 | Đạt: 1 chuyến · 18 điểm; tên điểm không lặp tên khách |
| 6 | Ca Đêm 18/12 còn chuyến tự lập CX-261218-XE00111-04 – **Điều phối tự thay** | Đạt: hộp hiện "Thay 1 chuyến kế hoạch của ca (CX-261218-XE00111-04)…"; chưa tích = 0 chuyến; tích → 1 chuyến · 11 điểm → Lập → chuyến mới CX-261218-XE00111-08, xuất bến 21:30, chuyến cũ đã xóa |
| 7 | Lỗi JS | 0 |

Test tự động `Delivery/RouteCopyGh25Tests` (SQL Server dev, rollback): nguồn cùng thứ tuần trước / gần nhất / chọn ngày khác / ngày không có chuyến → 400 / ca chưa từng giao → 400; thứ tự điểm L2 → L1, giờ 03:30 → 06:00, tài xế; điểm mới + xe Ngừng → Chưa gán chuyến + cảnh báo; điểm lần trước không có đơn → bỏ; bảng điều phối hiện ca chưa có đơn giao kèm số đơn chờ; lần 2 → 400; thay chuyến: xem trước không ghi (savepoint, kể cả trong transaction ngoài), chuyến đã xếp hàng giữ nguyên.

## DB dev sau kiểm

Ngày 18/12: 4 chuyến tự lập (01 Sáng, 02 Trưa, 03 Tối, 04 Đêm) đã thay bằng chuyến chép từ 17/12: 05 Sáng 04:30 · 17 điểm, 06 Trưa 09:30 · 22, 07 Tối 15:00 · 18, 08 Đêm 21:30 · 11 (cùng xe, tài xế, thứ tự, giờ xuất bến) – trạng thái tương đương trước khi kiểm.
