---
screens: [hr-my, crm-customer, crm-order, prod-plan, qc-temperature, log-packing-order, log-route, log-execution, log-packaging-ledger, log-vehicle, log-complaint]
roles: [OPS-LOG]
updated: 2026-11-28
---
# 09 – Giao vận (điều phối, tài xế, thu hồi khay)

## 1. Bạn là ai

- Nhóm quyền: **OPS-LOG** (1.4 Điều phối giao nhận – điều phối viên) · **OPS-DRV – Tài xế** (GH-2, D-198 f: chỉ Chuyến của tôi + Việc của tôi + Hướng dẫn; tài xế cũ thuộc OPS-LOG giữ nguyên quyền).
- Bot dùng: **Vận hành** (phân hệ 🚚 Giao vận) – **kênh chính của tài xế**; QR dán trên xe. Trưởng điều phối được cấp thêm bot **Điều hành**.
- Việc chính: lập đơn giao, lập chuyến nhiều xe theo khu vực, sắp điểm dừng, xếp hàng lên xe, xuất bến (đo nhiệt độ ≥ 60 °C), đến điểm, bàn giao + POD / giao thất bại, thu hồi khay hộp, sổ bao bì, phản ánh về giao hàng.

## 2. Màn hình được dùng

<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->
Quyền theo ma trận D-79 (đủ 20 nhóm: `docs/claude/MENU5_MATRIX.md`).

| Menu › Mục | screen-id | OPS-LOG | OPS-DRV |
|---|---|---|---|
| Trang chủ › Trang chủ | `home` | X | X |
| Trang chủ › Giao việc | `wf-task` | X + Thêm | X |
| Phê duyệt › Xếp xe chưa đủ hàng | `wf-inbox?type=log-load-short` | Duyệt | — |
| Phê duyệt › Lệnh của agent | `wf-inbox?type=ai-agent-cmd` | Duyệt | — |
| Phê duyệt › Duyệt SOP | `wf-inbox?type=kb-sop` | Duyệt | — |
| Điều hành › Giao việc | `ai-tasks` | S | — |
| Điều hành › Dùng bot Trợ lý | `ai-bot-tro-ly` | X | — |
| Kinh doanh › Khách hàng | `crm-customer` | X | — |
| Kinh doanh › Đăng ký suất tuần | `crm-order-week` | X | — |
| Kinh doanh › Đơn hàng theo ngày | `crm-order` | X | — |
| Kinh doanh › Đối soát suất ăn | `crm-reconciliation` | X | — |
| Kinh doanh › Phản ánh khách hàng | `log-complaint` | S | — |
| Thực đơn & Món ăn › Thực đơn tuần | `menu-menu` | X | — |
| Sản xuất › Chia suất & đóng gói | `log-packing-order` | X | — |
| Sản xuất › Kế hoạch sản xuất | `prod-plan` | X | — |
| Chất lượng & ATTP › Ghi ATTP hôm nay | `qc-record` | S | — |
| Chất lượng & ATTP › Sổ ATTP | `qc-book` | X (IX) | — |
| Chất lượng & ATTP › Kiểm tra theo ca / mẻ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-checklist-result` | S | — |
| Chất lượng & ATTP › Nhật ký nhiệt độ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-temperature` | S | — |
| Giao hàng › Giao hàng hôm nay | `log-route` | S | — |
| Giao hàng › Chuyến của tôi | `log-my-trip` | Sửa | S |
| Giao hàng › Sổ giao hàng | `log-execution` | S | — |
| Giao hàng › Khay hộp theo khách (tab của Sổ giao hàng, không lên menu) | `log-packaging-ledger` | S | — |
| Danh mục hệ thống › Danh mục | `sys-catalog` | X | — |
| Danh mục hệ thống › Xe giao hàng | `log-vehicle` | Q | — |
| Danh mục hệ thống › Loại hộp / khay | `log-packaging-type` | S | — |
| Danh mục hệ thống › Định mức bao bì | `log-packaging-norm` | X | — |
| Tài liệu & Tri thức › Kho tri thức | `knowledge` | X | X |
| Tài liệu & Tri thức › Hướng dẫn sử dụng | `user-guide` | X | X |
| Tài liệu & Tri thức › 20 Kinh doanh & Hợp đồng | `knowledge?folder=20` | X | — |
| Tài liệu & Tri thức › 45 ATTP | `knowledge?folder=45` | X | — |
| Tài liệu & Tri thức › 55 Giao vận | `knowledge?folder=55` | S | — |
| Tài liệu & Tri thức › 70 Nhân sự | `knowledge?folder=70` | X | X |
| Tài liệu & Tri thức › 80 Đào tạo | `knowledge?folder=80` | X | X |
| Tài liệu & Tri thức › 99 Mẫu | `knowledge?folder=99` | X | X |
| Tài liệu & Tri thức › 15 Họp & giao ban | `knowledge?folder=15` | X (IX) | — |
| Tài liệu & Tri thức › 80 › Hướng dẫn sử dụng | `knowledge?folder=80-hdsd` | X | X |
<!-- MENU5:END -->

## 3. Việc trong ngày

> **GH-1 (D-194, 13/12/2026): giao hàng theo ca.** Mỗi đơn hàng × ca = một đơn giao; **một chuyến chỉ chở một ca**. Ca nào chia đủ thực đơn thì xếp xe đi ngay, không chờ ca khác. Một xe chạy được nhiều chuyến trong ngày (mỗi ca một chuyến).

| Thời điểm | Việc | Màn |
|---|---|---|
| Sau giờ chốt đơn | Hệ thống **tự lập chuyến theo từng ca** (xe dùng lại cho ca sau); kiểm chuyến "Chưa có tài xế" → **Xe / tài xế…** | Giao hàng hôm nay |
| Bếp chia xong món của ca | Điểm giao "Đủ thực đơn" của ca → **Xếp lên xe** | Giao hàng hôm nay › Xếp xe |
| Giờ xuất bến của ca | **Xuất bến…** – đo nhiệt độ thùng ≥ 60 °C (dưới ngưỡng: ghi khắc phục, đo lại) | Giao hàng hôm nay / Chuyến của tôi |
| Trên đường | Tài xế: **Đã đến → Bàn giao…** hoặc **Giao thất bại** | Chuyến của tôi (điện thoại) |
| Có điểm thất bại | Giao lại bằng chuyến **cùng ca** hoặc lập chuyến mới của ca | Giao hàng hôm nay › Cần giao lại |
| Cuối ngày / tra cứu | Chuyến theo tuần, sổ giao nhận, bản đồ | Sổ giao hàng |

## 4. Thao tác từng bước

### 4.1 Giao hàng hôm nay – `log-route` (GH-1, gộp Điều phối giao hàng + phần điều phối của Theo dõi giao hàng)
1. Chọn **ngày** (‹ ›) và **ca** (Sáng / Trưa / Tối / Đêm; dữ liệu cũ chưa tách ca hiện "Chuyến cũ (cả ngày)"). Đầu trang: "x / y điểm đủ thực đơn" và "x / y chuyến đã xuất bến" **của ca đang chọn**.
2. 4 tab: **Xếp xe** · **Đang giao** · **Cần giao lại** · **Đã xong** (số trên tab là của ca đang chọn).
3. **Xếp xe** – nhóm theo chuyến của ca (xe, tài xế, giờ xuất bến, x/y điểm đủ): mỗi điểm giao có suất của ca, giờ giao, "Đủ thực đơn" hoặc "Còn thiếu" + món thiếu (chỉ tính **món của ca đó**).
   - **Xe / tài xế…** – đổi xe hoặc gán tài xế cho chuyến chưa xuất bến (chỉ cảnh báo xe bận khi xe đã có chuyến **cùng ca**).
   - **Chuyển xe…** – chuyển điểm giao sang chuyến khác **cùng ca** (khác ca bị chặn).
   - **Xếp lên xe** – đủ thực đơn của ca là xếp được. Chưa đủ → hộp liệt kê điểm / món thiếu; người có quyền **Phê duyệt › Xếp xe chưa đủ hàng** có thể **Xếp có điều kiện** (lý do bắt buộc).
   - **Xuất bến…** (sau khi xếp) – nhiệt độ thùng; dưới 60 °C bắt ghi hành động khắc phục. Máy chủ chặn khi mẻ **của ca chuyến** chưa đóng gói xong / chưa lưu mẫu, hoặc lần đo cuối dưới ngưỡng.
4. **+ Lập chuyến** – bắt buộc chọn **Ca**; chọn xe (ẩn xe Ngừng / [DEMO]), tài xế, giờ xuất bến (trống = giờ giao sớm nhất của ca − thời gian vận chuyển); danh sách điểm chưa gán / cần giao lại **của ca** (mặc định chọn hết).
   - **Lập chuyến giống lần trước…** (GH-2.5 – khách có lịch xe cố định): chọn **Ca** và **Chép từ** (mặc định cùng thứ tuần trước nếu hôm đó có chuyến của ca, không có thì lần giao gần nhất cùng ca; chọn được ngày khác trong danh sách) → hộp xem trước từng chuyến: xe, tài xế, giờ xuất bến, số suất, điểm giao theo thứ tự → **Lập n chuyến**.
   - Chép đúng **xe, tài xế, nhóm điểm giao, thứ tự điểm, giờ xuất bến / về** (vd 03:30) – nên mốc chia suất và dòng Việc của tôi của Bếp tính theo giờ xuất bến thật. Điểm lần trước không có đơn hôm nay → bỏ; điểm có đơn nhưng lần trước không có (điểm mới) → **Chưa gán chuyến** (gán tay bằng Gán chuyến… hoặc + Lập chuyến); xe lần trước đang Bảo trì / Ngừng hoặc đã có chuyến cùng ca → báo, điểm của xe đó để Chưa gán chuyến; tài xế nghỉ việc / trùng giờ → chuyến chưa có tài xế (gán ở Xe / tài xế…).
   - Ca chưa có chuyến nào vẫn hiện trên nút Ca kèm số đơn đã chốt chờ xếp.
   - Ca đã có chuyến **tự lập theo khu vực sau chốt đơn** (còn Kế hoạch, chưa xếp hàng, chưa giao) → hộp hiện ô **Thay n chuyến kế hoạch của ca (CX-…)**: tích → xem trước tính như đã thay, **Lập** sẽ xóa các chuyến đó và xếp lại điểm theo lần trước (chuyến đã xếp hàng / đã có sự kiện giao giữ nguyên). Không cần quyền Xóa chuyến (PROPOSED – anh xác nhận). Nơi xếp xe hoàn toàn theo lịch cố định có thể tắt tự lập chuyến sau chốt (`BusinessRules:DeliveryAutoPlanAfterLock = false`).
5. **Đang giao** – mỗi dòng một chuyến: dải điểm theo thứ tự (xám chờ, xanh dương đã đến, xanh lá đã giao, đỏ thất bại, cam trễ), nhiệt độ xuất bến (lần đo cuối trước khi xuất), "Điểm n trễ (hẹn HH:mm)". **Trễ tính theo giờ của ca**: khung nhận của điểm nếu nằm trong ca, không thì giờ bắt đầu ca.
6. **Cần giao lại** – điểm giao thất bại (lý do, từ chuyến nào): giao lại bằng chuyến cùng ca, hoặc **Lập chuyến** mới của ca.
7. **Đã xong** – chuyến hoàn thành: giờ xuất bến → về, điểm đã giao, nhiệt độ, khay thu.
- **Giờ giao của điểm theo ca:** khung nhận của điểm nếu nằm trong [giờ bắt đầu ca − 30′, giờ kết thúc ca]; không thì **giờ bắt đầu ca − `Delivery:ArriveBeforeShiftMinutes`** (mặc định 30 phút).
- **Tự lập chuyến:** chốt đơn xong hệ thống lập chuyến theo khu vực **cho từng ca** (mọi xe sẵn sàng); thiếu xe → điểm vào "Chưa gán chuyến" của ca + tin bot. Đơn chốt muộn / bổ sung nằm ở "Chưa gán chuyến" của ca, chỉ gán được vào chuyến cùng ca.
- **Bot:** "🚚 Chuyến … đủ hàng"; sắp trễ / đã trễ theo giờ của ca.

### 4.2 Chuyến của tôi – `log-my-trip` (tài xế, điện thoại)
Chỉ chuyến có mình là tài xế (nhóm **OPS-DRV – Tài xế** chỉ có màn này + Việc của tôi; điều phối OPS-LOG lái xe cũng dùng). Chuyến chưa xếp lên xe → thông báo "Chuyến chưa xếp lên xe" – chờ điều phối xếp khi đủ thực đơn của ca. Chọn ngày, **nút ca** (cao ≥ 44 px).
- Chuyến đã xếp → **Đo nhiệt độ & xuất bến** (như 4.1 bước 3).
- Đang giao → mỗi điểm một thẻ:
  - **Đã đến** – gửi tọa độ máy (không cho phép định vị vẫn ghi được, chờ tối đa vài giây).
  - **Bàn giao…** – Số suất giao, Khách nhận (≤ số giao), **Người nhận*** (điền sẵn), Điện thoại, Nhiệt độ (dưới 60 °C ghi khắc phục), Ghi chú, **Ảnh phiếu giao / suất ăn tại điểm** (tùy chọn – chụp bằng điện thoại; xem lại ở Sổ giao hàng › Giao nhận), **Thu khay kỳ trước** (điền sẵn số còn ở khách) → **Ghi bàn giao**: xác nhận giao + khay giao đi + khay thu về trong một lần ghi.
  - **Giao thất bại** – lý do theo danh mục + ghi chú → điểm vào tab **Cần giao lại** của Giao hàng hôm nay, điều phối nhận tin ngay.
  - **Chỉ đường** – mở bản đồ tới địa chỉ điểm.
- Khách nhận ít hơn số giao → ô **Lý do khách không nhận*** → hệ thống tự tạo phản ánh `PA-…` đúng phân loại.

### 4.3 Sổ giao hàng – `log-execution` (tra cứu, GH-2 – D-198 g)
Năm tab, theo tuần (‹ ›), tab hiện theo quyền; cạnh tên tab là **số dòng của tuần đang xem** (Khay hộp = số dòng khách × loại): **Chuyến · Giao nhận · Chia suất** (quyền Xem Sổ giao hàng – Bếp, Điều phối, Điểm phát, Kế toán, Điều hành) · **Khay hộp** (quyền Xem `log-packaging-ledger`) · **Bản đồ**.
- **Chuyến**: lọc **Ca** / **Trạng thái**; cột Ngày · Chuyến · Ca · Xe · tài xế · Điểm đã giao · Nhiệt độ xuất bến · Khay thu · Trạng thái; bấm dòng → trang chuyến.
- **Giao nhận**: các lần bàn giao – chỉ xem, **In** phiếu giao nhận; dòng có ảnh → **Xem ảnh** (xem ngay trong trang, nút **Tải về**).
- **Chia suất**: kết quả chia theo ngày · ca · điểm giao · món (phần, hỏng / thiếu + lý do, mẻ); chip "n hỏng / thiếu ›" ở Chia suất & đóng gói mở thẳng tab này đã lọc.
- **Khay hộp**: xem 4.4.
- **Bản đồ**: vị trí theo sự kiện có tọa độ (đến điểm, giao thất bại) – không phải định vị liên tục.
- Link cũ `#/log-execution?mode=driver` mở **Chuyến của tôi**; `?tab=board` mở tab Đang giao của Giao hàng hôm nay; `#/log-packaging-ledger` mở tab Khay hộp.

### 4.4 Khay hộp – tab của Sổ giao hàng (`log-packaging-ledger` ẩn khỏi menu, giữ quyền)
**Khay giao đi và thu về ghi tự động khi tài xế bàn giao** – không ghi tay.
1. **Khay tại bếp** (đầu tab): mỗi loại – sạch · đang vệ sinh · chờ kiểm · cần ngày mai (suất đã chốt × số khay mỗi suất **theo loại**: khay inox, hộp giữ nhiệt 1 / suất; thùng giữ nhiệt 1 / 50 suất – cấu hình `PackagingUnitsPerMealByType`) → **đủ / thiếu N**.
   - **Khai tồn / nhập khay mới…** (quyền Thêm): chọn loại (điền sẵn loại thiếu nhiều nhất) rồi chọn
     - **Đếm thực tế (khai tồn)** – mặc định: gõ số khay sạch đếm được; hệ thống ghi một dòng điều chỉnh để số "sạch" **bằng đúng số đếm** (khớp sổ → báo "Số khay đếm khớp sổ – không cần ghi").
     - **Nhập thêm khay mới** – cộng thêm số khay mua mới.
   - **Loại khay hỏng…**: loại (điền sẵn loại sạch nhiều nhất), số (không quá số sạch), lý do.
2. Bảng **khách × loại**: Đã giao, Đã thu, Hỏng, Thất thoát, **Còn ở khách**, **Quá hạn thu** (quá `ContainerReturnDueDays` = 3 ngày), Tỷ lệ thất thoát (đỏ khi vượt ngưỡng), Phí thất thoát / cái; lọc Loại / Quá hạn / Ngưỡng; chip đầu màn "n khách quá hạn thu" / "n vượt ngưỡng". Bấm dòng → sổ của khách × loại (chỉ xem; ‹ n / N › sang dòng khác).
3. **Ghi thất thoát** (quyền Thêm): chọn dòng → nút "Ghi thất thoát n dòng…" – số lượng + lý do (khách làm mất / hỏng không trả). Sổ không sửa / xóa.
- Bot nhắc điều phối khi khách có khay quá hạn thu (1 tin / khách / ngày).

### 4.7 Phản ánh – `log-complaint`
**Đơn bù (BIZ-3.1):** phản ánh loại **Thiếu suất / Hỏng – đổ vỡ / Không đạt nhiệt độ** có gắn đơn (kể cả phản ánh tự tạo khi khách từ chối suất lúc bàn giao) → nút **Tạo đơn bù** trên dòng: số suất (trống = số khách từ chối ở POD), tích **Khách đặt thêm – tính tiền** nếu không phải lỗi Delicare. Hệ thống tạo đơn **Đã chốt** cùng ngày ăn / điểm giao / loại suất (lựa chọn chia theo đơn gốc), **giá 0** khi lỗi Delicare, đơn bù gắn với phản ánh (hệ thống tự ghi); phản ánh → Đang xử lý; bot 🔴 báo Kế hoạch + điều phối **nấu ưu tiên, giao bù**. Mỗi phản ánh 1 đơn bù. Giao bù xong → bấm **Đã xử lý** phản ánh. Kế hoạch ngày đó đã phát hành → hệ thống **tự sinh lệnh + mẻ bổ sung** nhãn 🔴 *Đơn bù* (nấu ưu tiên) và phiếu xuất Nháp cho kho (D-78).

**Trang chi tiết phản ánh (UI-6):** bấm 1 dòng phản ánh (ở danh sách, hồ sơ khách 360 hoặc trang đơn hàng) → **trang riêng** `#/log-complaint-detail?id=…` (Ctrl / chuột giữa = tab mới; **← Phản ánh** quay lại đúng bộ lọc / trang / vị trí cuộn). Phần đầu: số phản ánh, trạng thái, mức độ, "Quá hạn xử lý"; khách · phân loại · giờ tiếp nhận · kênh · người xử lý; thanh bước **Mới → Đang xử lý → Đã xử lý → Đóng** (Từ chối tô đỏ). Nút (cần quyền Sửa): **→ bước tiếp theo** (nhập nội dung xử lý), **Tạo đơn bù** (như nút trên dòng; cần quyền Thêm phản ánh và Thêm đơn đặt suất, chỉ khi chưa có đơn bù), **Thêm ghi chú**, **Sửa**, ⋯ **Từ chối phản ánh**, **Hồ sơ khách hàng**. 4 thẻ: **Còn lại / Quá hạn / Đã xử lý trong** (giờ so với hạn SLA), **Diễn biến xử lý**, **Đơn bù**, **Phản ánh khác đang mở** của khách. Tab **Tổng quan** (thông tin – bấm khách / đơn / đơn giao để mở; nội dung; kết quả xử lý; 5 diễn biến gần nhất; đơn bù) · **Diễn biến xử lý** (đủ, kèm tên người ghi) · **Tài liệu** · **Lịch sử**.

Xem `10_DIEM_PHAT.md` mục 4.3 (cùng màn).

## 5. Trạng thái

| Chứng từ | Luồng |
|---|---|
| Chuyến xe | Kế hoạch → Đang xếp → Đang giao → Hoàn thành |
| Đơn giao | Kế hoạch → Đang giao → Đã giao / Thất bại; Hủy |
| Điểm dừng | Kế hoạch → Đã đến → Đã giao / Thất bại |
| Thực hiện giao | Chờ xếp hàng → Đã xếp → Đã xuất phát → Đã đến → Đã giao / Thất bại |
| Thu hồi khay | Chờ thu hồi → Đã thu hồi → Đã kiểm tra |

## 6. Lỗi / cảnh báo thường gặp

| Thông báo | Cách xử lý |
|---|---|
| Chuyến … chưa được xuất phát: … | Xem danh sách lý do: mẻ chưa đóng gói, mẻ chưa lưu mẫu, chưa xếp hàng, chưa đo nhiệt độ |
| Mẻ chưa đóng gói xong: … / Mẻ chưa lưu mẫu thức ăn (bắt buộc trước khi giao): … | Báo bếp / tổ đóng gói |
| Chưa xếp hàng lên xe (DeliveryRoute/Load): … | Bấm **Xếp hàng lên xe** |
| Nhiệt độ … °C dưới ngưỡng giao 60 °C – bắt buộc ghi hành động khắc phục | Hâm lại / thay suất, đo lại; ghi khắc phục |
| Nhiệt độ bàn giao … dưới ngưỡng … – không bàn giao được; báo điều phối giao bù | Ghi **Giao thất bại**, điều phối giao bù |
| Tổng … suất vượt tải xe … | Đổi xe / tách đơn giao |
| Xe … đã có chuyến khác chưa hoàn thành trong ngày / Tài xế đã có chuyến trùng khung giờ | Chọn xe / tài xế khác |
| Xe … đang ở trạng thái … – không xếp chuyến được | Xe bảo trì / ngừng |
| Không có chuyến nào còn ở trạng thái Kế hoạch trong ngày … | Lập chuyến mới |
| Đơn giao … đã xếp lên xe – không … được | Không tách / hủy sau khi xếp |
| Tổng các phần phải bằng … suất | Sửa số khi tách |
| Bắt buộc nhập người nhận / SL nhận không được lớn hơn SL giao | Sửa POD |
| Đơn giao chưa có điểm dừng (DeliveryStop) trên tuyến | Gán đơn giao vào chuyến trước |
| Chỉ ghi vị trí khi chuyến đang xếp hàng / đang giao | |
| Chưa cho phép trình duyệt dùng vị trí của thiết bị | Cho phép định vị trong trình duyệt |
| Khách … chỉ còn … – không thu hồi … | Số thu về vượt số còn ở khách |
| Khay hộp giao / thu ghi tự động khi tài xế bàn giao … chỉ ghi tay thất thoát | Thu khay trong form **Bàn giao**; ghi tay chỉ "Ghi thất thoát" |

## 7. Trên bot Telegram

Phân hệ **🚚 Giao vận** (bot Vận hành):
- 🚚 **Chuyến của tôi** (`/chuyen`) – tài xế: chuyến hôm nay (chỉ 1 chuyến thì mở thẳng thẻ chuyến; chuyến trễ lên đầu). Trong chuyến:
  - **🚀 Xuất phát** – chọn nhiệt độ thức ăn (nút 60 / 62 / 65 / 68 / 70 / 75 °C bấm 1 chạm; **Khác…** = màn số); dưới ngưỡng phải xử lý trên web.
  - Mỗi điểm **📍 #n**: **📍 Đã đến**, **✅ Giao đủ N · t°** – **1 chạm** (số suất đã xếp, nhiệt độ bàn giao = lần đo tại điểm, chưa đo thì lấy lần đo lúc xuất phát; người nhận điền sẵn người nhận gần nhất tại điểm hoặc "Đại diện <khách>" – **👤 Người nhận khác…** để gõ tên); **✏️ Giao số khác** (thiếu / thừa – màn số); **❌ Không giao được** (chọn lý do hay gặp, ✏️ Khác… mới gõ); **🔄 Làm mới**. Quay lại thẻ chuyến bằng **◀ Quay lại** (không còn nút ⬅️ Chuyến riêng). Giao đủ nhanh: **⭐ Chuyến của tôi → điểm → ✅ Giao đủ N** (3 chạm).
  - **Vị trí trực tiếp** (chia sẻ Live Location trong Telegram): bot tự ghi **xuất phát** khi xe rời bếp và **đã đến** khi vào bán kính 150 m của điểm giao.
- 🗺 **Giao vận hôm nay** (`/giaovan`) – điều phối: mọi chuyến hôm nay.
- 📥 **Nhận hộp về** (`/hop`) – chọn điểm đã giao → số hộp / khay nhận về trên **màn số** (điền sẵn số phải thu, −10 / −1 / +1 / +10, ✅ Xác nhận).
- **QR trên xe** (`?start=VEH_<mã xe>`): chuyến hôm nay của xe + **🚀 Xuất phát**.
- **QR trên phiếu giao / POD**: mở đúng phiếu.
- Thông báo: 🔴 xe chưa rời bếp quá giờ, 🔴 điểm trễ, 🔴 nhiệt độ giao < 60 °C, 🔴 báo thiếu suất; tài xế 🟡 được phân / đổi chuyến.
