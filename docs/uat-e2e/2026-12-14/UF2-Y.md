# UF2-Y – Sửa vấn đề 🟡 của UAT-FULL-2 (14/12/2026)

Nhánh `feat/UF2-Y-van-de-vang`. Kiểm trên DB dev bằng tài khoản `uat.*` (không phải admin), API 5136 + FE 4211.

## Kết quả từng vấn đề

| Mã | Vấn đề | Sửa | Bằng chứng |
|---|---|---|---|
| G2-QY-2 | Sổ ATTP của OPS-LOG / OPS-WH gọi `FoodSafetyChecklist/GetAllData` → 403 | `PermissionFilter`: quan hệ tra cứu bộ kiểm tra / mục kiểm tra cho màn ghi / sổ ATTP (ReferenceMap chưa có `ChecklistId`). Sổ ATTP không in JSON tổ / người làm của kết quả kiểm công đoạn | API: OPS-WH, OPS-LOG `GetAllData` 200, `GetAll` vẫn 403; test `Lookup_lists_needed_by_role_screens…`; responsive qc-book OPS-WH + QA 0 lỗi |
| ACC2-E23-1 | FIN-ACC không xem được mẻ / giá thành mẻ | Seed (CodeGen `Seeds.Menu5.cs`) FIN-ACC Xem `prod-batch`, `prod-output`; máy chủ: Xem mẻ / sản lượng / hao hụt mở bằng quyền Xem Sổ sản xuất hoặc Bếp hôm nay (cùng quy tắc giao diện SX-1.4 – menu ẩn không được D79 cập nhật) | API FIN-ACC `ProductionBatch/GetAll`, `GetOverview` 200; responsive prod-book FIN-ACC 8 lượt 0 lỗi; D79 DryRun=0 chạy 2 lần = 0 đổi |
| SCM2-E08-1 | Thẻ "Ngày mai còn thiếu" in số kiểu máy | Số trong chữ thẻ Việc của tôi viết kiểu Việt Nam (`Vn` → `NumVi`) | API: "Bí xanh 111,35 kg, Hành lá 4,91 kg" |
| CS2-E21-1 | Phản ánh mới nằm trong dòng gộp | Phản ánh mới còn trong hạn lên trước (sắp hết hạn trước), quá hạn sau (mới nhận trước) | Test `New_complaints_in_sla_come_before_long_overdue_ones`; API SAL-CS 5 thẻ = phản ánh hạn 14/12 |
| COO2-E19-2 | Nhãn lọc in mã `log-load-short` / `crm-contract` | Hàm chung `APP.aprTypeName` (menu → tên màn → nhãn riêng → "Loại duyệt khác") cho cả 3 chỗ | Ảnh [075](UF2-Y/img/075-coo-uf2y-coo-dang-loc-1366.png): "Xếp xe chưa đủ hàng", "Hợp đồng", "Loại duyệt khác" (COO, OPS-SCM-HEAD) |
| KSTORE2-E17-1 | Bếp khai thành phẩm dư khi kho bảo quản chưa nhận | Ẩn ô Thành phẩm dư khi `Leftover` tắt; máy chủ từ chối khai thành phẩm dư khi tắt; câu báo lỗi tiếng Việt (bỏ tên cấu hình) | Test Kitchen*; build |
| WH2-E11-1 | Lần bấm Lưu đầu bị nuốt | Ô khắc phục chung không vẽ lại cả form khi rời ô | Playwright: nút Lưu giữ nguyên sau khi rời ô ([072](UF2-Y/img/072-ops-wh-uf2y-wh-e11-khac-phuc-1366.png)) |
| WH2-E11-2 | Thiếu Cải ngồng không lập sự cố | Không phải lỗi: đơn hẹn 15/12, nhận 14/12 (giao sớm một phần) – SCB-1.3 chỉ lập "Giao thiếu" cho phần đã tới hẹn. Dòng nay ghi "chưa tới hẹn giao – chưa lập sự cố" | Ảnh [073](UF2-Y/img/073-ops-wh-uf2y-wh-e11-chua-toi-hen-1366.png), [074](UF2-Y/img/074-ops-wh-uf2y-wh-e11-chua-toi-hen-390.png) |
| LOG2-3.7-1 | Việc của tôi OPS-LOG không có thẻ | Thẻ "Chuyến … tới giờ xuất bến chưa đủ hàng" (≤ 2 giờ hoặc quá giờ), "Chuyến gộp điểm của nhiều ca – tách theo ca"; sửa liên kết thẻ `#/log-today` (không tồn tại) → `#/log-route?tab=run`; mục duyệt Xếp xe chưa đủ hàng mở đúng màn | API OPS-LOG: DISPATCH_UNROUTED + DISPATCH_WAITING (CX-261214-XE00108-01) |
| KSTORE2-E15-1 | Việc của tôi OPS-KSTORE trống | Thẻ có sẵn (SCB-2.2); thêm tên kho vào tiêu đề khi phụ trách nhiều kho | API OPS-KSTORE có thẻ; số thẻ lớn do ~55 kho [DEMO] của full-flow (tài khoản UAT chưa gắn nhà máy – dữ liệu thử, cùng gốc KSTORE2-E17-2) |
| KSTORE2-E17-3 | HSD hiểu hai cách | Kho bảo quản: HSD dạng ngày (00:00) của lô gốc = dùng được hết ngày (như FEFO / job LotExpiry); hạn giữ lô -BQ- giữ thời điểm thật; tin nhắc quá hạn cùng quy ước | Test KitchenStore*; build |
| WH2-E15-2 | Xuất cho bếp lẫn phiếu [DEMO] 17/11 | Phiếu đã ghi sổ quá 3 ngày trước ngày xem không hiện | Test WarehouseToday*; responsive scm-today 0 lỗi |
| SCM2-E10-1 | Phiếu mua / tin NCC giữ số lẻ | Đơn vị đếm (DecimalPrecision = 0) làm tròn lên số nguyên khi lập phiếu (cả sau quy đổi sang đơn vị mua); thành tiền dòng đơn mua làm tròn đồng | Test `Count_unit_quantity_rounds_up_and_line_amount_rounds_to_whole_dong` (3.261,4 → 3.262) |
| CEO2-E24-1 | 3 số tiến độ không khớp | Tiến độ theo ca dùng cùng định nghĩa ô Tiến độ sản xuất (phần đạt ÷ phần kế hoạch của ca, kể cả món chưa tạo mẻ); ghi cách tính ở mô tả khung | API 14/12: ngày 60 %, Sáng 100 %, Trưa 100 %, Tối 0 % (0/30.149) – khớp nhau; responsive dash-exec 24 lượt 0 lỗi |
| G2-HN-1 | Mua hàng mở 3,6–4,2 s | **Đã sửa sau (G2-HN-1.md)** – 966 → 339 câu SQL, GetWeekPlan 1,4 s, màn mở 2,4 – 2,5 s. Đo ban đầu: `PurchasePlan/GetWeekPlan` 2,9 s (các API khác < 0,1 s), chủ yếu tính nhu cầu kỳ (MRP). Cần đo từng bước trước khi cache | – |

## Kiểm chung
- `dotnet test`: 1206/1208 khi giới hạn 4 luồng song song; 2 test còn lại (IoT giới hạn tần suất, Hermes tắt) xanh khi chạy riêng. Chạy song song tối đa trên máy đang mở API + ng + Chrome: ~100 test hết thời gian chờ 100 s (cùng test xanh khi chạy riêng – quá tải máy, không phải lỗi logic).
- full-flow 2028-07-10: 250/250.
- `ng build` đạt.
- responsive-audit màn đã sửa (12 biên bản trong [UF2-Y/](UF2-Y/)): hr-my (OPS-LOG, SAL-CS, OPS-KSTORE, OPS-SCM), wf-inbox (COO), prod-kitchen-today (OPS-KIT), dash-exec (CEO), prod-book (FIN-ACC), qc-book (OPS-WH, QA), scm-today (OPS-WH), scm-purchase (OPS-SCM) – **0 lỗi**.
- D79_permission_matrix DryRun=0: chạy 2 lần = 0 đổi (dòng quyền menu ẩn không đổi – xử lý ở máy chủ như trên).

## Ghi chú dữ liệu DB dev
- Một lần chạy full-flow lỗi tham số ngày (113/250) đã tạo thêm ít dữ liệu [DEMO]; chạy lại đúng ngày 2028-07-10 đạt 250/250.
