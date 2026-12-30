---
screens: [dash-exec, kpi-daily, cost-meal, dash-pl, ai-agents, ai-tasks, ai-schedule, crm-customer, crm-contract, crm-order, crm-reconciliation, acc-voucher, crm-billing, acc-amis-code, acc-amis-recon, acc-period, sal-retail-order, sal-retail-product, scm-po, scm-gr, scm-supplier-return, scm-issue, scm-inv-balance, scm-stockcount, prod-waste, log-execution, log-packaging-ledger, log-packaging-type, log-packaging-norm, hr-attendance, knowledge?folder=10, knowledge?folder=60, knowledge?folder=80, knowledge?folder=bod, knowledge?folder=05, knowledge?folder=15, knowledge?folder=20-hd, knowledge?folder=40-hd, knowledge?folder=60-ct, knowledge?folder=70-hs, kpi-monthly, flow-e2e, cost-actual, dash-exec?tab=pl]
roles: [CEO, CEO-PMO, COO, FIN-ACC]
updated: 2026-12-04
---
# 13 – Ban điều hành (CEO, COO, PMO, Kế toán)

## 1. Bạn là ai

- Nhóm quyền: **CEO**, **CEO-PMO**, **COO**, **FIN-ACC** (Kế toán). Theo seed hiện tại các nhóm này **chỉ xem** màn nghiệp vụ (không sửa), CEO / COO có quyền **Duyệt** (`12_QUAN_LY_DUYET.md`), FIN-ACC duyệt kiểm kê cấp 2.
- Bot: đã ngừng (D-208) – tổng quan, KPI, tiến độ, giao vận, tồn, truy xuất xem trên web (mục 7); cảnh báo 🔴 liên phòng ban và leo thang nhận qua thông báo.
- Việc chính: theo dõi số liệu ngày / ca, duyệt, xử lý sự cố leo thang, xem Chỉ số theo ngày / tháng, giá thành suất.

## 2. Màn hình được dùng

> **Menu lãnh đạo (FIX-E2E-1.7, D-163 j):** trên cùng là **Việc của tôi** và **Điều hành** (Bảng điều hành, Hao hụt & NCC, Phê duyệt, Trung tâm Agent…); các nhóm nghiệp vụ mà anh / chị **chỉ có quyền xem** được xếp xuống dưới tiêu đề **Tra cứu** (Kinh doanh, Kho, Sản xuất…). Đây chỉ là cách hiện – quyền không đổi; nhóm nào có quyền ghi vẫn nằm ở trên.

<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->
Xem mọi màn nghiệp vụ; bảng dưới chỉ liệt kê mục có quyền hơn **Xem** (đủ ma trận: `docs/claude/MENU5_MATRIX.md`).

| Menu › Mục | screen-id | CEO | CEO-PMO | COO | FIN-ACC |
|---|---|---|---|---|---|
| Trang chủ › Giao việc | `wf-task` | X + Thêm | X + Thêm | X + Thêm | X |
| Phê duyệt › Hợp đồng | `wf-inbox?type=crm-contract` | Duyệt | — | — | — |
| Phê duyệt › Chính sách giá | `wf-inbox?type=crm-price-policy` | Duyệt | — | — | — |
| Phê duyệt › Đơn đặt suất (sửa sau chốt) | `wf-inbox?type=crm-order` | — | — | Duyệt | — |
| Phê duyệt › Công thức chế biến | `wf-inbox?type=menu-recipe` | — | — | Duyệt | — |
| Phê duyệt › Thực đơn tuần | `wf-inbox?type=menu-menu` | Duyệt | — | Duyệt | — |
| Phê duyệt › Yêu cầu đổi món | `wf-inbox?type=menu-change-request` | — | — | Duyệt | — |
| Phê duyệt › Thực đơn tuần – cấp COO | `wf-inbox?type=week-plan-menu-l1` | — | — | Duyệt | — |
| Phê duyệt › Thực đơn tuần – cấp Tổng giám đốc | `wf-inbox?type=week-plan-menu-l2` | Duyệt | — | — | — |
| Phê duyệt › Kế hoạch tuần – cấp COO | `wf-inbox?type=week-plan-l1` | — | — | Duyệt | — |
| Phê duyệt › Kế hoạch tuần – cấp Tổng giám đốc | `wf-inbox?type=week-plan-l2` | Duyệt | — | — | — |
| Phê duyệt › Phiếu mua | `wf-inbox?type=scm-pm` | Duyệt | — | — | — |
| Phê duyệt › Phiếu kiểm kê – cấp 1 | `wf-inbox?type=scm-stockcount` | — | — | Duyệt | — |
| Phê duyệt › Phiếu điều chỉnh tồn | `wf-inbox?type=scm-adjustment` | — | — | Duyệt | — |
| Phê duyệt › Kế hoạch sản xuất | `wf-inbox?type=prod-plan` | — | — | Duyệt | — |
| Phê duyệt › Nghỉ & đổi ca | `wf-inbox?type=hr-leave` | — | — | Duyệt | — |
| Phê duyệt › Xếp xe chưa đủ hàng | `wf-inbox?type=log-load-short` | — | — | Duyệt | — |
| Phê duyệt › Kế hoạch giao vận | `wf-inbox?type=log-plan` | — | — | Duyệt | — |
| Phê duyệt › Mở lại đối soát | `wf-inbox?type=crm-recon-reopen` | — | — | Duyệt | — |
| Phê duyệt › Mở khóa kỳ | `wf-inbox?type=acc-period-unlock` | — | — | Duyệt | — |
| Phê duyệt › Nhập dữ liệu gốc | `wf-inbox?type=sys-import` | — | — | Duyệt | — |
| Phê duyệt › Đề xuất hủy hàng | `wf-inbox?type=scm-disposal` | — | — | Duyệt | — |
| Phê duyệt › Chuẩn hao hụt | `wf-inbox?type=dash-waste-std` | Duyệt | — | Duyệt | — |
| Phê duyệt › Lệnh của agent | `wf-inbox?type=ai-agent-cmd` | — | — | Duyệt | — |
| Phê duyệt › Duyệt SOP | `wf-inbox?type=kb-sop` | Duyệt | — | Duyệt | — |
| Phê duyệt › Bài viết trang khách | `wf-inbox?type=sal-portal-article` | — | — | Duyệt | — |
| Ban điều hành › Bảng điều hành | `dash-exec` | X (IX) | X (IX) | X (IX) | X |
| Ban điều hành › Hao hụt & nhà cung cấp | `dash-waste` | X (IX) | X | X | X (IX) |
| Ban điều hành › Chỉ số kinh doanh | `kpi-daily` | X (IX) | X (IX) | X (IX) | X (IX) |
| Ban điều hành › Giá vốn & lãi gộp | `cost-meal` | X (IX) | X | X | X (IX) |
| Ban điều hành › Kết quả kinh doanh | `dash-pl` | X (IX) | — | X (IX) | Sửa (IX) |
| Khách hàng & NCC › Khách hàng | `crm-customer` | X | X | X | X (IX) |
| Khách hàng & NCC › Hợp đồng | `crm-contract` | X | X | X | X (IX) |
| Kế hoạch kinh doanh › Thực đơn tuần | `menu-menu` | S | X | S | — |
| Kế hoạch kinh doanh › Đơn hàng theo ngày | `crm-order` | X | X | X | X (IX) |
| Kế hoạch kinh doanh › Đơn mua hàng (tab của Mua hàng, không lên menu) | `scm-po` | X | X | X | X (IX) |
| Kho › Tình trạng kho | `scm-inv-balance` | X | X | X | X (IX) |
| Kho › Chứng từ kho | `scm-docs` | X | X | X | X (IX) |
| Kho › Nhận hàng (tab của Chứng từ kho, không lên menu) | `scm-gr` | X | X | X | X (IX) |
| Kho › Xuất kho (tab của Chứng từ kho, không lên menu) | `scm-issue` | X | X | X | X (IX) |
| Kho › Chuyển kho (tab của Chứng từ kho, không lên menu) | `scm-transfer` | X | X | X | X (IX) |
| Kho › Kiểm kê (tab của Chứng từ kho, không lên menu) | `scm-stockcount` | X | X | X | X (IX) |
| Kho › Trả hàng NCC (tab của Chứng từ kho, không lên menu) | `scm-supplier-return` | X | X | X | X (IX) |
| Sản xuất › Sổ sản xuất | `prod-book` | X (IX) | X (IX) | X (IX) | X (IX) |
| Chất lượng & ATTP › Sổ ATTP | `qc-book` | X (IX) | X (IX) | X (IX) | — |
| Giao vận › Sổ giao hàng | `log-execution` | X | X | X | X (IX) |
| Giao vận › Khay hộp theo khách (tab của Sổ giao hàng, không lên menu) | `log-packaging-ledger` | X | X | X | X + Thêm (IX) |
| Kế toán › Đối soát suất ăn | `crm-reconciliation` | X | X | X | S (IX) |
| Kế toán › Bảng kê thanh toán | `crm-billing` | X (IX) | X | X (IX) | Q (IX) |
| Kế toán › Chứng từ kế toán | `acc-voucher` | X (IX) | X | X (IX) | Q (IX) |
| Kế toán › Chốt sổ tháng | `acc-period` | X (IX) | X | X (IX) | X (IX) |
| Kế toán › Khớp mã AMIS (tab của Chốt sổ tháng, không lên menu) | `acc-amis-code` | X (IX) | X | X (IX) | Q (IX) |
| Kế toán › Đối chiếu với AMIS (tab của Chốt sổ tháng, không lên menu) | `acc-amis-recon` | X (IX) | X | X (IX) | Q (IX) |
| Nhân sự › Chấm công | `hr-attendance` | X | X | X | X (IX) |
| Danh mục & tài liệu › Loại hộp / khay | `log-packaging-type` | X | X | X | Sửa (Xuất) |
| Danh mục & tài liệu › Định mức bao bì | `log-packaging-norm` | X | X | X | X (IX) |
| Danh mục & tài liệu › 10 Ban GĐ | `knowledge?folder=10` | S | X | S | — |
| Danh mục & tài liệu › 60 Kế toán | `knowledge?folder=60` | X | X | X | S |
| Danh mục & tài liệu › 80 Đào tạo | `knowledge?folder=80` | X | X | S | X |
| Danh mục & tài liệu › BOD Bảo mật | `knowledge?folder=bod` | S | X | X | — |
| Danh mục & tài liệu › 05 Công văn đến / đi | `knowledge?folder=05` | X (IX) | S (IX) | X (IX) | — |
| Danh mục & tài liệu › 15 Họp & giao ban | `knowledge?folder=15` | S (IX) | X (IX) | S (IX) | S (IX) |
| Danh mục & tài liệu › 20 › Hợp đồng khách hàng | `knowledge?folder=20-hd` | X (IX) | X (IX) | X (IX) | X (IX) |
| Danh mục & tài liệu › 40 › Hợp đồng nhà cung cấp | `knowledge?folder=40-hd` | X (IX) | X (IX) | X (IX) | X (IX) |
| Danh mục & tài liệu › 60 › Chứng từ gốc | `knowledge?folder=60-ct` | X (IX) | X (IX) | X (IX) | S (IX) |
| Danh mục & tài liệu › 70 › Hồ sơ cá nhân | `knowledge?folder=70-hs` | X (IX) | — | — | — |
| Quản trị hệ thống › Giao xử lý câu hỏi trợ lý | `ai-tasks` | S | — | S | — |
| Quản trị hệ thống › Chi phí & hạn mức | `ai-cost` | S | — | — | — |
<!-- MENU5:END -->

## 3. Việc trong ngày

| Thời điểm | Việc | Ở đâu |
|---|---|---|
| 07:00 | Đọc **bản tin sáng** | thông báo |
| Trong ngày | Theo dõi dashboard, nhận cảnh báo 🔴, theo dõi sự cố leo thang | `dash-exec` / thông báo |
| Khi có yêu cầu | Duyệt PR, PO, hợp đồng, công thức, kiểm kê, điều chỉnh tồn, kế hoạch SX, thực đơn, đơn nghỉ | `wf-inbox`, `prod-plan`, `menu-menu` |
| 17:00 | Đọc **báo cáo cuối ngày** | thông báo |
| 20:05 | 🔴 Điểm giao chưa có số lúc chốt (KD phụ trách + Trưởng KD + COO) – 18:00 NV KD đã nhận thẻ việc Kinh doanh | thông báo |
| Cuối tháng | Chỉ số theo tháng, giá thành suất | `kpi-monthly`, `cost-meal` |

## 4. Thao tác từng bước

### 4.1 Dashboard điều hành – `dash-exec`
**Chọn kỳ ở tab Tổng quan (KH-TEST-1, D-199):** đầu thanh lọc có **Ngày · Khoảng ngày · Tháng · Quý · Năm** (mặc định **Ngày** = màn như cũ: Ca, việc hôm nay, đơn theo ngày). Chọn kỳ khác → **bảng chỉ số cộng dồn của kỳ**: Suất đã giao · Ngày có giao hàng · Doanh thu · Nguyên vật liệu (2 dòng tiền chỉ hiện với tài khoản được xem Kết quả kinh doanh) · % nguyên vật liệu / doanh thu · Hoàn thành kế hoạch SX · Giao đúng giờ · Độ chính xác tồn kho · Phản ánh khách – mỗi dòng có **Kỳ trước** (tháng / quý / năm liền trước; khoảng ngày → cùng số ngày liền trước), **Thay đổi** (xanh = tốt, cam = xấu) và **Nguồn**. Tháng / Quý / Năm đổi bằng **◀ ▶**; Khoảng ngày chọn Từ – Đến (≤ 366 ngày). Ô Ca khóa ("Chỉ chọn ca khi xem một ngày"). Số suất / doanh thu / nguyên vật liệu cùng nguồn **Kết quả kinh doanh** → tháng khớp báo cáo; quý = tổng 3 tháng. Tỷ lệ chỉ số = tổng tử số ÷ tổng mẫu số cả kỳ (bình quân theo khối lượng), không phải trung bình cộng các ngày.
1. **Bảng điều hành có 3 tab** (UI-6.52, D-139): **Tổng quan · Chỉ số kinh doanh · Giá vốn & lãi gộp** – tab hiện theo quyền. Menu Điều hành chỉ còn **Bảng điều hành · Phê duyệt · Trung tâm Agent**; link cũ `#/kpi-daily`, `#/kpi-monthly`, `#/cost-meal` tự mở đúng tab. {target: dash-filter}
   **Bộ lọc chung** (một thanh cho cả 3 tab): ô **ngày** – bấm mở lịch, chọn mọi ngày đã qua, tối đa **hôm nay + 7**; nút **◀ ▶** lùi / tiến 1 ngày; **Hôm nay**; **Ca** (chỉ tab Tổng quan – 2 tab kia ô Ca mờ, "Không chia theo ca"); **Chi nhánh** = ô Đơn vị làm việc trên thanh trên cùng. **Mở từ menu luôn là hôm nay**; chuyển tab giữ ngày / ca đang chọn; link có `?date=` (cảnh báo, thông báo) mở đúng ngày. Số liệu do máy chủ tính, tự làm mới sau 60 giây.
   - Tab **Chỉ số kinh doanh**: công tắc Theo ngày (30 ngày **kết thúc tại ngày chọn**) / Theo tháng (12 tháng kết thúc tại tháng của ngày chọn); lọc nhóm chỉ tiêu.
   - Tab **Giá vốn & lãi gộp**: tháng = **tháng của ngày chọn** (không còn ◀ ▶ tháng riêng); lọc theo chi nhánh (khách thuộc chi nhánh, gồm đơn vị con); 3 tab con giữ nguyên; "Xu hướng theo ngày" đánh dấu ◆ ngày đang chọn.
   - Người chỉ có quyền Chỉ số / Giá vốn (không có Tổng quan): mục **Bảng điều hành** vẫn hiện, mở thẳng tab được phép.
2. **8 thẻ số liệu** (bấm thẻ để mở màn gốc). Mỗi thẻ: biểu tượng bên trái, tên + số chính, số phụ ngắn ngay sau số chính (vd "123 đơn", "350 / 1.000 phần"): {target: dash-cards}

| Thẻ | Ý nghĩa | Mở màn |
|---|---|---|
| Suất ăn kế hoạch | Tổng suất của đơn hợp lệ ngày ăn | `crm-order` |
| Đơn hàng trong ngày | Số đơn theo trạng thái | `crm-order` |
| Tiến độ sản xuất | % phần món đạt / **tổng phần kế hoạch sản xuất của ngày** (kể cả món chưa tạo mẻ – rê chuột thấy "chưa tạo mẻ N", FIX-E2E-1.3) | `prod-batch` |
| Giao hàng hoàn tất | Đã giao / tổng đơn giao | `log-execution` |
| Cảnh báo tồn kho | Nguyên liệu dưới tồn tối thiểu | `scm-inv-balance` |
| QC tạm giữ / loại | Mẻ giữ, mẻ loại, lô tạm giữ | `prod-batch` |
| Nhân sự theo ca | Đã vào ca / được phân ca | `hr-shift-assign` |
| Khiếu nại đang mở | Phản ánh mới / đang xử lý | `log-complaint` |

3. Biểu đồ **Sản lượng suất ăn 7 ngày** (Kế hoạch vs Thực nhận), **Tiến độ theo ca sản xuất** (thanh %), khối **Chỉ số theo ngày** (giá trị, mục tiêu, đạt / chưa đạt).
4. Bảng **Tình hình đơn hàng & giao nhận** (Mã đơn, Khách hàng, Suất ăn, Đơn hàng, Giao hàng) → bấm dòng mở đơn; **Xem tất cả →**.
5. Khối **Cảnh báo & công việc** (theo quyền tài khoản): mỗi việc có **Mở** → tới màn xử lý.

### 4.2 Chỉ số theo ngày / tháng – `kpi-daily`, `kpi-monthly`
**Tự tính (BIZ-3.5):** KPI ngày tự tính lúc **22:00**; KPI tháng tính lúc **01:00** cho tháng của hôm qua (ngày 1 chốt số tháng trước). Job lỗi → thông báo IT. Nút làm mới tay vẫn dùng được.
1. Chip nhóm: **Tất cả**, Sản xuất, Chất lượng, Giao hàng, Kho, Tài chính, Bao bì, Khách hàng.
2. Mỗi chỉ tiêu: nhóm, tên, nhãn **Đạt / Chưa đạt / Thiếu dữ liệu / Không có mục tiêu / Chưa có số**, giá trị gần nhất, mục tiêu (≥ / ≤), ngày / tháng, biểu đồ đường có vạch mục tiêu.
3. **Làm mới số liệu** – chỉ quản trị hệ thống thấy; tính lại và báo *"Đã làm mới N chỉ tiêu · M chỉ tiêu thiếu dữ liệu"*. Lịch tự tính KPI hằng ngày / tháng hiện **đang tắt** → số liệu chỉ có sau khi quản trị bấm làm mới.

### 4.3 Chín luồng nghiệp vụ – `flow-e2e` (cập nhật 15/12/2026 theo bản đồ luồng nghiệp vụ 1.28)
Mở từ nút **9 luồng nghiệp vụ** ở Bảng điều hành. Chọn luồng ở hàng nút trên cùng: 1 Bán hàng · 2 Đơn hàng → chốt đơn · 3 Thực đơn → công thức → kế hoạch sản xuất · 4 Mua hàng → nhận hàng → sơ chế → kho · 5 Sản xuất · 6 Giao hàng theo ca · 7 Phản ánh → đối soát → kế toán · 8 ATTP & hậu kiểm · 9 Nhân sự & tài khoản.
Mỗi bước có: màn hình, **ai làm**, **ai duyệt**, **mốc / hạn**, **điều kiện / cổng chặn**, **kết quả**; nút **Mở →** chỉ hiện khi tài khoản được xem màn đó. Bán lẻ web đang tạm tắt nên không có trong danh sách.

### 4.4 Giá thành – `cost-meal`, `cost-actual`
Xem `03_KE_HOACH.md` mục 4.10–4.11 (giá thành suất theo khách / ngày, giá thành thực tế theo lệnh SX, chênh lệch so định mức).

### 4.5 Duyệt và công bố thực đơn tuần – `menu-menu` (TDT-1, D-179)
Mở **Thực đơn tuần** (tuần sau mặc định): nhãn trạng thái + hạn công bố cạnh tên màn; nút chính **Duyệt** (mờ "còn n việc" khi bếp chưa xử lý hết ô trống / thiếu công thức / FC vượt) → **Công bố** → **Gửi phiếu đăng ký** (mở Đăng ký suất tuần đúng tuần). **Xuất gửi khách** (tệp Excel thực đơn) ở nút phụ / **⋯**. FC TB tuần / mục tiêu ở bên phải thanh công cụ. Chi tiết: HDSD Kế hoạch 03 §4.4.

### 4.5b Kế hoạch tuần – `week-plan` (KHT, D-228 – khi bật)
- Danh sách tuần: tab **Chờ duyệt** là việc của bạn (nút **Duyệt**). Cột Doanh thu / FC / Lãi sau nguyên liệu chỉ hiện với CEO, COO, Trưởng phòng KD, Kế toán.
- **Duyệt thực đơn** (bước 1): COO duyệt cấp 1 → Tổng giám đốc duyệt cấp 2 = **công bố** (gắn món cho đơn, báo Kinh doanh / bếp / kho).
- **Duyệt kế hoạch** (bước 4): xem Tổng hợp + Cần chú ý + thay đổi so với bản đã trình / đã duyệt → **Duyệt kế hoạch** hoặc **Trả lại** (ghi lý do). Thẻ, biểu đồ, bảng và các tab cùng một nguồn số; suất **Ngoài đăng ký** hiện dòng riêng, không cộng vào thẻ. **Cần chú ý** nêu từng điểm, ngày, bữa, món vượt FC, nặng nhất trước. Ô chi phí mỗi suất cuối bảng chỉ để thử tính, không lưu.
- Tuần ghi đỏ *Đang chạy, chưa duyệt kế hoạch*: kế hoạch chưa được duyệt trước khi tuần bắt đầu; đơn vẫn chạy.
- 09:00 thứ Tư / Năm / Sáu: nhắc duyệt thực đơn nếu bạn đang giữ. 20:00 thứ Sáu kế hoạch chưa duyệt: một cảnh báo đỏ – đơn vẫn chạy.

## 5. Trạng thái
Không có chứng từ riêng; xem trạng thái chứng từ ở `91_PHU_LUC.md`.

## 6. Lỗi / cảnh báo thường gặp

| Hiện tượng | Cách xử lý |
|---|---|
| Không tải được số liệu điều hành … | Kiểm mạng; bấm lại sau 60 giây; báo IT nếu kéo dài |
| KPI "Chưa có số" / "Thiếu dữ liệu" | Chưa làm mới hoặc thiếu dữ liệu nguồn – nhờ IT **Làm mới số liệu** |
| Bấm nút sửa báo không có quyền | Ban điều hành chỉ xem; thao tác giao cho phòng ban |
| Bấm **Duyệt** kế hoạch / thực đơn báo lỗi quyền | Chỉ CEO / COO có quyền Duyệt; kiểm tài khoản đúng nhóm |
| Nhập sổ AMIS: tệp vào khối đỏ "Không có cột TK đối ứng…" | Đã xuất *Sổ cái* – xuất lại *Sổ chi tiết các tài khoản* (xem **Cách xuất từ AMIS ▾** / tệp mẫu) |
| Nhập sổ AMIS: "Sổ TK … nhưng của tháng …" | Tệp khác tháng đang chọn – bấm **Đổi sang tháng …** hoặc xuất lại đúng kỳ |
| Nhập sổ AMIS: sổ "Trùng sổ" | Cùng sổ có ở 2 tệp – chọn 1 tệp ở khối cam (không cộng hai lần) |
| Không thấy *Nhập sổ AMIS* trong **Thao tác ▾** | Chỉ người có quyền Nhập mục Kết quả kinh doanh (Kế toán); người khác chỉ xem |

## 7. Trên điện thoại (bot Điều hành đã ngừng từ 21/12/2026 – D-208)

- Tổng quan hôm nay, việc đang mở, KPI, tiến độ bếp, giao vận, tồn & thiếu hụt: **Bảng điều hành** (`dash-exec`) và các màn ở mục 2, mở trên điện thoại. Truy xuất: gõ số chứng từ / mã vào ô tìm kiếm đầu trang.
- **Thông báo** (qua thông báo web (`00_CHUNG.md` mục **Thông báo sau khi bỏ bot**)): 07:00 bản tin sáng, 17:00 báo cáo cuối ngày, cảnh báo 🔴 (ATTP trọng yếu, thiếu suất, xe chưa rời bếp, điểm trễ, nhiệt độ IoT), yêu cầu duyệt quá hạn, job hệ thống lỗi.
- **Sự cố:** nút **Nhận xử lý / Đã xử lý** chỉ có ở bot cũ, **chưa có trên web** (GAP-BOTOFF-4) → sự cố vẫn **leo thang theo bậc** như cũ (vd ATTP trọng yếu 10′ → COO, 30′ → CEO-PMO; thiếu suất 15′ → COO, 45′ → CEO); xử lý trên màn liên quan.
- **Giờ yên lặng:** người không có phân ca (văn phòng, quản lý) nhận tin 🟡 / ⚪ trong 07:00–21:00, ngoài khung thì hẹn tới 07:00 hôm sau; tin 🔴 và tin leo thang gửi ngay.
- Duyệt trên điện thoại: `12_QUAN_LY_DUYET.md` mục 7.

## Giá vốn & lãi gộp (UI-6.27, D-108) – `cost-meal`
Mục **Điều hành › Giá vốn & lãi gộp** thay 3 màn cũ (Giá thành chuẩn · Giá thành thực tế · Giá vốn suất ăn – link cũ mở màn này tab Theo món). Đọc theo **tháng** (◀ ▶; tháng hiện tại tính tới hôm nay), **Xuất Excel**.
- 4 chỉ số: **Giá vốn nguyên liệu / suất** (so tháng trước) · **Tỷ lệ nguyên liệu / doanh thu** (xanh ≤ ngưỡng − 5 %, cam sát ngưỡng, đỏ vượt ngưỡng `KpiIngredientToRevenueMaxPct` – mặc định 55 %) · **Lãi sau nguyên liệu** · **Chi phí lỗi** (đơn bù / loại – tách khỏi suất bán).
- **Doanh thu** của từng đơn = số tiền **đã chốt đối soát** (cùng số Bảng kê thanh toán); đơn chưa chốt = đơn giá × **suất khách nhận** (không theo số đặt) – FIX-E2E-1.3.
- Dòng báo: "Giá vốn hiện chỉ gồm nguyên liệu" (chưa có định mức nhân công / chi phí chung – khi Kế toán khai, nhãn đổi thành "Lãi gộp"); "N đơn (x % suất) đang tạm tính theo giá thành chuẩn" – lệnh sản xuất của món chưa đóng **hoặc chưa xuất kho nguyên liệu (giá thành 0)**, hệ thống tự tính lại khi lệnh đóng (job 22:00 và ngày 1 hằng tháng).
- Tab **Theo khách hàng / hợp đồng** (mặc định, tỷ lệ cao nhất lên đầu, có dòng Cả tháng): bấm dòng → theo **ngày ăn** (suất, NL / suất, tỷ lệ, nguồn giá Thực tế / Tạm tính) → bấm ngày → đơn và giá vốn từng món. Vượt ngưỡng → nút **Lập phụ lục điều chỉnh giá** (mở hợp đồng).
- Tab **Theo món**: giá chuẩn / phần, thực tế / phần, chênh lệch % (> 5 % đỏ, > 2 % cam), tiền chênh, nguyên nhân chính (nguyên liệu vượt định mức, mẻ QC loại); bấm món → Bảng sản xuất ngày gần nhất.
- Tab **Xu hướng theo ngày**: biểu đồ tỷ lệ NL / DT theo ngày + đường ngưỡng (Xem bảng số dưới biểu đồ).
- Giá thành chuẩn **chỉ do hệ thống tự tính** (khóa công thức, đổi giá NCC, Tính lại) – không thêm / sửa tay.


## Chỉ số kinh doanh (UI-6.28, D-109) – `kpi-daily`
Nhóm **Điều hành** nay gồm: **Bảng điều hành · Chỉ số kinh doanh · Giá vốn & lãi gộp · Phê duyệt** (Phê duyệt cuối nhóm, vẫn hiện số việc chờ duyệt). "Chỉ số theo ngày" và "Chỉ số theo tháng" gộp thành **Chỉ số kinh doanh** với công tắc **Theo ngày | Theo tháng** ở đầu màn (máy nhớ lựa chọn): Theo ngày = 30 ngày gần nhất, Theo tháng = 12 tháng (tháng đang chạy tính đến hôm nay). Chip lọc mảng, thẻ từng chỉ tiêu (số mới nhất, Đạt / Chưa đạt / Thiếu dữ liệu, biểu đồ nhỏ có vạch mục tiêu) giữ nguyên; nút **Làm mới số liệu** (admin) chạy đúng job theo chế độ đang xem. Chỉ tiêu tài chính hiện "Tỷ lệ nguyên liệu / doanh thu", "Giá vốn nguyên liệu / suất" (chưa có định mức nhân công / chung). Link cũ `#/kpi-monthly` mở chế độ tháng.

## Hao hụt & nhà cung cấp (SCB-1.5, SCB-4, HHN-1 – D-161, D-162, D-203) – `dash-waste`
Điều hành › **Hao hụt & nhà cung cấp** trả lời 3 câu: *tháng này mất bao nhiêu tiền vì hao hụt, ở khâu nào?* · *nhà cung cấp nào làm mình mất tiền?* · *bất thường nào cần xử lý?* Một kỳ chung **‹ Tháng ›** ở đầu màn cho mọi tab (mặc định tháng này, tính đến hôm nay). Cạnh tên màn có chip bấm được: **n khâu vượt chuẩn**, **n bất thường** (chưa giao xử lý), **n chuẩn chờ duyệt ›** (chỉ người duyệt). **Xuất Excel** xuất cả file, sheet của tab đang xem đứng đầu.
6 tab: **Tổng quan** · **Nhà cung cấp** · **Nguyên liệu** · **Định mức vs thực xuất** · **Kiểm kê & hủy** · **Chuẩn hao hụt** (mở thẳng bằng `?tab=ov|sup|ing|iv|loss|std`).
- **Tổng quan – kết luận to:** tổng tiền hao hụt tháng, % giá trị nhập (tiền nhận hàng đã ghi sổ = số nhận × đơn giá), ▲ / ▼ so tháng trước, số khâu vượt chuẩn / cần chú ý.
- **5 khâu theo đường của hàng (HHN-1, D-203 b):** **Nhận hàng** (tiền giao thiếu so phiếu giao NCC ÷ giá trị nhập) · **Sơ chế** (tiền mua × tỷ lệ hao hụt từng phiếu sơ chế đã nhập kho; chuẩn = bình quân các chuẩn đã duyệt theo khối lượng, chưa có thì `Waste:StageTargetPct:PREP`) · **Nấu** (phần xuất vượt định mức × giá vốn bình quân đã xuất trong tháng – cùng số tab *Định mức vs thực xuất*) · **Chia & giao** (suất hỏng ở Sổ sản xuất › Hao hụt suất × giá vốn bình quân / suất của tháng; chưa có giá vốn suất → không quy ra tiền) · **Kho** (kiểm kê thiếu + hủy hàng). Mỗi khâu: tiền, % so giá trị nhập, chuẩn, trạng thái **Đạt / Cần chú ý / Vượt chuẩn / Chưa có số liệu** kèm lý do. Vượt chuẩn = % > chuẩn × (1 + `Waste:StageBadOverPct` %); cần chú ý = % > chuẩn. Bấm khâu → tab chi tiết (Chia & giao → Sổ sản xuất › Hao hụt suất).
- **Biểu đồ 6 tháng:** cột chồng tiền hao hụt theo 5 khâu, số tổng trên đỉnh cột; tháng đang chạy có dấu \*.
- **Bất thường cần xử lý:** phiếu sơ chế / phiếu nhập ngoài dải chuẩn (cách tính dải ở mục *Cảnh báo bất thường* dưới) + nguyên liệu xuất nấu vượt định mức > `Waste:AlertDeltaPct` %. Nút **Mở** (phiếu / tab Định mức) và **Giao xử lý** (người có quyền giao việc): tạo việc ở *Việc được giao* đã điền sẵn tiêu đề, mô tả, mức độ; một bất thường chỉ giao một việc chưa xong (giao lại khi việc cũ chưa xong → báo *Việc này đã được giao xử lý (VIEC-…)*). Bất thường đã giao rời khỏi danh sách, ghi dòng *Đã giao xử lý n việc*.
- **Nhà cung cấp cần xem lại:** 3 NCC tiền mất thêm nhiều nhất có đánh giá Cần xem lại / Theo dõi; **Trang NCC ›** mở hồ sơ NCC tab **Hao hụt**.
- **Tab Nhà cung cấp:** mỗi NCC – hao hụt sơ chế (so chuẩn đúng NCC, không có → chuẩn chung của nguyên liệu, không có → chuẩn khâu Sơ chế), giao thiếu %, sự cố NCC chưa xong (Mới / Đang xử lý), giao đúng hạn (ngày nhận ≤ ngày giao dự kiến của đơn mua), **tiền mất thêm** (= phần hao hụt sơ chế vượt chuẩn × giá mua + tiền giao thiếu) và **đánh giá**: *Cần xem lại* khi tiền mất thêm ≥ `Waste:SupplierBadAmount`, hoặc hao hụt vượt chuẩn ≥ `Waste:SupplierBadOverPts` điểm, hoặc đúng hạn < `Waste:SupplierBadOnTimePct` %; *Theo dõi* khi có hao hụt vượt chuẩn / giao thiếu > `Waste:SupplierWarnShortPct` % / đúng hạn < `Waste:SupplierWarnOnTimePct` % / còn sự cố mở; còn lại *Tốt*. Tìm theo tên, lọc theo nhóm hàng hoặc *Cần xem lại / theo dõi*. Cùng số hiện ở **hồ sơ NCC › tab Hao hụt** (chọn tháng, bảng + biểu đồ hao hụt từng nguyên liệu so chuẩn).
- **Tab Nguyên liệu:** chọn nguyên liệu (ô tìm) – biểu đồ hao hụt sơ chế 6 tháng theo NCC + đường cam *chuẩn đã duyệt*; bảng **So NCC theo giá thực sau sơ chế** (mục dưới). Nút **Đặt NCC ưu tiên…** (người có quyền Thêm) mở Kế hoạch & phiếu mua.
- **So NCC theo giá thực sau sơ chế** (SCB-1.4b – D-162 c: **chỉ phiếu 1 NCC hoặc phiếu đo đối chứng**; phiếu gộp nhiều NCC vẫn vào hao hụt tổng nhưng không vào so NCC, số phiếu gộp ghi dưới tiêu đề bảng; dòng **mua sơ chế sẵn** = NCC giao thẳng mã sơ chế, hao hụt 0): giá mua, hao hụt, **giá thực = tiền mua ÷ kg sau sơ chế = giá mua ÷ (1 − hao hụt)**; NCC giá thực thấp nhất của mỗi nguyên liệu gắn nhãn **rẻ nhất** (NCC giá mua rẻ hơn chưa chắc rẻ hơn sau sơ chế). Ít hơn `BusinessRules:Waste:FewSamplesPerMonth` (mặc định 3) phiếu trong tháng → nhãn **ít mẫu** (số chưa đủ tin cậy).
- **Biểu đồ nguyên liệu 6 tháng:** (đường từng NCC chỉ từ phiếu không trộn) hao hụt sơ chế từng NCC của nguyên liệu chọn ở ô bên phải (mặc định nguyên liệu nhiều phiếu nhất), đường nét đứt = TB chung; đường cam nét đứt = **chuẩn đã duyệt** (nếu có), dưới tiêu đề ghi dải bình thường hiện tại.
- **Cảnh báo bất thường (SCB-4.2 – theo dải):** phiếu sơ chế / dòng phiếu nhập có hao hụt **vượt** dải bình thường. Dải lấy theo thứ tự: (1) **chuẩn đã duyệt** còn hiệu lực ngày đó (ưu tiên chuẩn đúng NCC, không có → chuẩn chung) ± max(K × độ lệch trung vị, `Waste:MinBandPct`) khi đủ `Waste:MinSamples` phiếu (mặc định K = 3, 8 phiếu, tối thiểu ± 1 điểm), chưa đủ phiếu → ± `Waste:AlertDeltaPct`; (2) chưa có chuẩn nhưng đủ phiếu trong `Waste:StandardDays` ngày (mặc định 60) → **trung vị ± K × độ lệch trung vị**; (3) còn lại → TB `Waste:AvgDays` ngày ± `Waste:AlertDeltaPct` (sơ chế) / giao thiếu > `Waste:AlertDeltaPct` % (giao). Cột Hao hụt ghi căn cứ dải (vd "trung vị 10% ± 1,5 (20 phiếu)"). Hao hụt thấp hơn dải không báo (PROPOSED). Nút **Xem phiếu** mở phiếu nhập / màn Sơ chế.
- **Tin hằng sáng (job `WasteAlertDaily`, 07:30):** các phiếu ngoài dải của **hôm qua** gửi 1 thông báo / ngày cho nhóm `Waste:AlertGroups` (mặc định Trưởng mua hàng, Mua hàng, Bếp); không có phiếu ngoài dải → không gửi.
- **Tab Chuẩn hao hụt:** mỗi dòng = nguyên liệu × NCC (hoặc *Chung mọi NCC*) × khâu (Sơ chế / Giao), có số phiếu, **trung vị** ± độ lệch trung vị của `Waste:StandardDays` ngày tới hôm qua, **chuẩn hiện tại** (từ ngày), dải bình thường. Lọc nhanh Tất cả / Sơ chế / Giao. Người có quyền **Thêm** trên màn (Mua hàng, Trưởng mua hàng) tích các dòng đủ phiếu (ô **Đề xuất** điền sẵn = trung vị, sửa được) → **Gửi đề xuất** → chọn ngày áp dụng (không trước hôm nay) + ghi chú → yêu cầu duyệt vào **Phê duyệt › Chuẩn hao hụt** (mặc định Giám đốc vận hành, Giám đốc). Duyệt → chuẩn ghi vào hệ thống (người duyệt, thời điểm, số phiếu + trung vị lúc đề xuất); chuẩn cũ cùng dòng đóng ở ngày trước ngày áp dụng mới. Từ chối → không đổi gì. Dòng ít phiếu không chọn được; dòng đang chờ duyệt có nhãn **Chờ duyệt** và không đề xuất lại được tới khi duyệt xong. Chuẩn không sửa / xóa tay.
- **Tab Định mức vs thực xuất:** mặc định theo tháng đang chọn ở đầu màn; nút **Khoảng ngày** chọn Từ – Đến (tối đa 31 ngày). Cột **Tiền chênh** = chênh × giá vốn bình quân đã xuất trong kỳ; dòng cuối = tổng tiền xuất vượt định mức (= khâu Nấu). Bấm dòng → Sổ sản xuất › Mẻ. Định mức = công thức (ảnh chụp lúc phát hành lệnh) × suất kế hoạch của mẻ, gồm % hao hụt công thức; thực = phiếu xuất đã ghi sổ của mẻ + cấp từ kho bảo quản − trả lại kho bảo quản − thành phẩm dư quy đổi. Xem **Theo nguyên liệu** (chênh lệch lớn nhất lên đầu) hoặc **Theo món**. Chênh > 5 % tô đỏ, < −5 % tô cam; đơn vị công thức khác đơn vị kho → ghi *khác đơn vị*, không tính chênh. **Thành phẩm dư** (món đã nấu nhận vào kho bảo quản) quy về nguyên liệu cùng gốc của mẻ = kg chín ÷ hệ số chín (tỷ lệ chín trung bình đã cân) rồi trừ khỏi thực xuất; ô Thực xuất ghi nhỏ *đã trừ dư …*, file Excel có cột *Thành phẩm dư quy đổi (đã trừ)*.
- **Tab Kiểm kê & hủy:** nút chọn **Kiểm kê thiếu** (kèm tiền) / **Hủy hàng** (kèm tiền), lọc theo kho, ô tìm; bảng mặt hàng · kho · chênh số lượng · chênh tiền (phiếu kiểm kê **đã ghi sổ**, âm = thiếu) hoặc hàng hủy (bút toán hủy theo giá vốn). Bấm dòng → Chứng từ kho.
- **Xuất Excel** (người có quyền Xuất: Mua hàng, Trưởng mua hàng, Kế toán, Giám đốc): file `Hao_hut_NCC_yyyy_MM.xlsx` – sheet của tab đang xem đứng đầu; Khâu (5 khâu + tổng), NCC (đánh giá), Tổng hợp, So NCC, Cảnh báo (có dải + căn cứ), Phiếu sơ chế, Định mức vs thực xuất, Theo món, Kiểm kê theo kho / nhóm / mặt hàng, Hủy hàng. Kho, Bếp, QA, Kế hoạch chỉ xem.
- Số lấy từ phiếu sơ chế **đã nhập kho / đã ghi số** (Kho › Sơ chế hôm nay – SCB-1.4) và số trên phiếu giao NCC lúc nhận hàng (SCB-1.3). Hao hụt rã đông / hủy ở bếp bổ sung khi làm SCB-2 / SCB-3. Trợ lý AI đọc cùng số qua công cụ `hao_hut_so_che`.
- **Khi bật sơ chế (SCB-1.6):** giai đoạn **Chỉ đo** màn đã có số hao hụt / giá thực theo NCC nhưng tồn kho và giá vốn chưa đổi; sang **Đầy đủ** giá vốn món dùng đơn giá lô sơ chế (tiền mua ÷ kg sau). Đọc số NCC chỉ khi không còn nhãn **ít mẫu** (đủ phiếu 1 NCC / đối chứng trong tháng).

## Kết quả kinh doanh (RPT-1, D-140) – `dash-exec?tab=pl`

Tab thứ 4 của **Bảng điều hành**, chỉ **CEO, COO, FIN-IT, Kế toán (FIN-ACC)** thấy (mục quyền ẩn `dash-pl`; người khác không có tab, API bị từ chối). Tháng = **tháng của ngày đang chọn** ở bộ lọc chung; ô Ca mờ.

#### Bố cục tab (RPT-2, D-148 – 29/11/2026)

Tab gồm 5 khối; màn 1440 thấy trọn 3 khối đầu không cần cuộn:

1. **Thanh điều khiển** (một hàng): tiêu đề *Kết quả kinh doanh · tháng MM/yyyy* + mô tả so sánh · công tắc **Chính thức · AMIS / Tạm tính** – **áp cho cả tab** (thẻ, bảng, cột phải, xu hướng) và **giữ nguyên khi mở lại tab trong cùng phiên đăng nhập** · nhãn *Kỳ đã khóa / đang mở · đã / chưa nhập sổ AMIS* · nút **Thao tác ▾**: *Nhập sổ AMIS* (chỉ người có quyền Nhập – Kế toán), *Xem số AMIS tháng*, *Quy tắc phân loại*, *Xuất Excel*, *In PDF* (người có quyền Xuất). Bấm ra ngoài hoặc Esc để đóng menu.
2. **6 thẻ chỉ số**, mỗi thẻ có giá trị (trđ), **đường 12 tháng thu nhỏ**, **± so tháng trước** và **± cùng kỳ** năm trước (xanh = tốt, đỏ = xấu; chi phí tăng = đỏ; biên lợi nhuận so theo **điểm %**).
   - Lớp **Chính thức**: Doanh thu · Giá vốn hàng bán · Lợi nhuận gộp · CP bán hàng & quản lý · Lợi nhuận trước thuế · Biên LN trước thuế. Chưa nhập sổ tháng → thẻ ghi **"Chờ số AMIS"** kèm gợi ý *Thao tác ▾ › Nhập sổ AMIS*.
   - Lớp **Tạm tính**: Doanh thu · Nguyên vật liệu · Lãi gộp theo NVL · % NVL / doanh thu · Bao bì · Số suất (Doanh thu, NVL, % NVL **trùng số tab Giá vốn & lãi gộp**; bao bì = phiếu xuất bao bì theo định mức ACC-6).
3. **Báo cáo kết quả kinh doanh – một bảng**: cột *Chỉ tiêu · Tháng · % DT · Tháng trước · ± so tháng trước · Lũy kế năm · % DT*. Dòng tổng in đậm, **Lợi nhuận trước thuế** tô nổi. Bấm **▸** (hoặc Enter) ở *Giá vốn hàng bán* → 621 / 622 / 627, bấm tiếp ▸ ở 621 / 627 → khoản mục; tương tự *Chi phí bán hàng & quản lý* (641 / 642) và *Thu nhập − chi phí khác* (711 / 811). Nút **Mở tất cả chi tiết / Thu gọn chi tiết**. Chân bảng: **ROA / ROE tháng** và **quy năm**. Lớp Tạm tính: bảng rút gọn (doanh thu, NVL, lãi gộp theo NVL, bao bì, % NVL / DT, số suất).
   - **Cột phải**: *Nhận xét tháng* · *Đối chiếu số liệu* · *Cơ cấu giá vốn* (thanh 100 % + 6 khoản lớn: NVL trực tiếp, nhân công, các khoản 627 …; lớp Tạm tính: cơ cấu nguyên vật liệu theo nhóm). Màn hẹp: cột phải xuống dưới bảng.
4. **Xu hướng** – một biểu đồ: cột Doanh thu + Giá vốn (trục trái), đường Lợi nhuận trước thuế (trục phải). Nút **Giá trị / Tỷ lệ** (Tỷ lệ: biên lợi nhuận gộp, % CP bán hàng & quản lý / DT, biên LN trước thuế) và **12 tháng / Theo quý** (quý chưa đủ 3 tháng ghi "(n th)" – thay bảng theo quý cũ). Rê chuột xem số đủ; **Xem bảng số** dưới biểu đồ.
5. **Phân tích chi tiết** dạng tab:
   - **Doanh thu theo khách**: thanh cơ cấu bữa (Sáng / Trưa / Tối / Đêm) trong dòng, suất, doanh thu, % tổng, ± so tháng trước ("mới" = tháng trước chưa có); khách chưa xác nhận bảng kê gắn nhãn **"chưa xác nhận"**. Hiện theo khách – chưa gộp nhóm (GAP-RPT-01 chờ duyệt).
   - **Nguyên vật liệu theo nhóm**: thanh đậm = tháng này, nhạt = tháng trước, ±, **% lũy kế** (Pareto – dòng mờ là ngoài 80 % chi phí); 12 nhóm lớn + "N nhóm khác". Nút **Xem 12 tháng** mở bảng 12 tháng **màu nhiệt** (càng đậm càng tốn).
   - **Cơ cấu giá vốn**: từng khoản mục (tài khoản, thanh %, % giá vốn, % doanh thu) – có sau khi nhập sổ AMIS.

Đơn vị **triệu đồng (trđ, 1 chữ số thập phân)** – rê chuột lên số xem số đầy đủ. Bỏ so với bản cũ: 12 biểu đồ nhỏ, nút Tháng / Lũy kế, bảng theo quý, biểu đồ tròn doanh thu theo bữa, ghi chú AMIS cuối trang.

### Nhập sổ AMIS – số Chính thức (RPT-1.2)

- **Ai:** Kế toán (FIN-ACC – quyền Nhập + Sửa mục Kết quả kinh doanh). CEO / COO / FIN-IT chỉ xem.
- Tab **Kết quả kinh doanh** → **Thao tác ▾ › Nhập sổ AMIS** (RPT-3, D-155 – 04/12/2026). Hộp thoại một cột, đọc từ trên xuống:
  1. **Ô chọn tháng** (mặc định tháng của tab) + thanh **n / 7 sổ bắt buộc**. Đổi tháng → bảng tải lại.
  2. **Kéo thả** tệp Excel vào dải chọn tệp hoặc bấm **Chọn tệp…** – chọn **nhiều tệp một lần**; một tệp gộp nhiều TK (AMIS cho chọn nhiều TK khi xuất) được. Tệp được **kiểm ngay, chưa lưu**.
  3. **Bảng 9 sổ** – 7 bắt buộc: TK 511, 621, 622, 627, 641, 642, **B01-DN**; nhóm *Nộp khi có phát sinh*: TK 711, 811. Mỗi sổ một hàng: **Còn thiếu** · **Không bắt buộc** · **✓ Đã nhập** (ngày · người · số dòng lần gần nhất, tên tệp) · **Sẽ nhập** · **Sẽ ghi đè** (đã có – rê chuột xem bản đang dùng) · **Trùng sổ**. Tệp chọn vào tự ghim vào đúng hàng sổ.
  4. Khối đỏ **"Tệp không dùng được – sẽ bỏ qua"**: lỗi bằng lời (vd. *Không có cột "TK đối ứng" – có thể đã xuất "Sổ cái"*; *sheet không phải "B01-DN"*; *Sổ TK 811 nhưng của tháng 10/2026* – kèm nút **Đổi sang tháng 10/2026**). Nút **Bỏ** để bỏ tệp khỏi lần chọn.
  5. Khối cam **"Trùng sổ – chọn 1 tệp"**: cùng một sổ có ở 2 tệp (vd. tệp gộp + tệp lẻ TK 627) → chọn 1 tệp, **không cộng hai lần**; chưa chọn thì sổ đó không nhập.
  6. Nút **Nhập n sổ** – chỉ nhập sổ hợp lệ (tệp lỗi bỏ qua, không làm hỏng cả lần). Xong: dải xanh *Đã nhập n sổ tháng MM/yyyy · x dòng chưa phân loại khoản mục* + nút **Phân loại x dòng** (mở bảng quy tắc, mỗi dòng chưa phân loại có **+ Quy tắc** điền sẵn tài khoản + từ khóa) → **Xong – xem báo cáo** (đóng, vẽ lại tab).
  - **Chưa biết xuất?** · **Cách xuất từ AMIS ▾** (2 bước: *Sổ chi tiết các tài khoản* theo kỳ tháng, chọn các TK, Xuất khẩu › Excel, giữ nguyên mẫu; *Bảng cân đối kế toán B01-DN* cùng kỳ) · **⬇ Tệp mẫu sổ chi tiết** · **⬇ Tệp mẫu B01-DN** – tệp mẫu đúng cấu trúc hệ thống đọc, **số giả ghi [MẪU]**. Hệ thống cần: dòng "Tài khoản: 627, Tháng 11 năm 2026", cột Ngày hạch toán / TK đối ứng / Phát sinh Nợ / Phát sinh Có, sheet "B01-DN" có Mã số / Số cuối kỳ / Số đầu kỳ. **Tên menu AMIS do Kế toán xác nhận**; IT sửa nội dung "Cách xuất" ở cấu hình `AmisImport:ExportSteps` / `AmisImport:Requirement` (không cần build).
  - Điện thoại: mỗi sổ một thẻ, nút chính ghim đáy.
- Cách tính (khớp báo cáo kế toán): Doanh thu = PS Có 511 · Giá vốn hàng bán = PS Nợ 621 + 622 + 627 · CP bán hàng & quản lý = PS Nợ 641 + 642 · Thu nhập / chi phí khác = 711 / 811 · bỏ bút toán kết chuyển (911, 154). Lợi nhuận gộp = DT − GVHB; Lợi nhuận thuần = LN gộp − CP bán hàng & quản lý; **Lợi nhuận trước thuế** = LN thuần + TN khác − CP khác. ROA / ROE **theo tháng** = LN trước thuế ÷ bình quân (đầu + cuối kỳ) tổng tài sản (mã 280) / vốn chủ sở hữu (mã 400).
- **Nhập lại = cập nhật / thêm, không trùng (D-155 f):** khóa dữ liệu = (tháng, loại sổ). Mỗi chỉ tiêu đúng **một dòng** số: có rồi → cập nhật, chưa có → thêm; khoản mục của sổ không còn trong lần nhập mới → bỏ; chỉ tiêu suy ra (LN gộp, LN trước thuế, ROA / ROE…) tính lại. Danh sách dòng chưa phân loại của sổ đó được **thay**. Nhập lại bao nhiêu lần cũng như nhập một lần; nhập riêng 1 sổ (vd. TK 627) chỉ đổi số của sổ đó + chỉ tiêu suy ra. Hai người nhập cùng tháng cùng lúc → chạy lần lượt (khóa theo tháng). Job *Tạm tính* 23:30 dùng cùng luật.
- **Số AMIS tháng**: xem các chỉ tiêu, chi tiết khoản mục từng tài khoản, **dòng chưa phân loại** (đang tính vào "khác").
- **Quy tắc phân loại**: bảng *Tài khoản + từ khóa trong diễn giải (không dấu, nguyên từ, cách nhau |) hoặc TK đối ứng → khoản mục*; dòng sổ lấy quy tắc đầu tiên khớp. Kế toán thêm / sửa / xóa dòng → **Lưu quy tắc** → nhập lại sổ để phân loại lại.
- Lớp **Tạm tính** được chụp hằng đêm 23:30 (job *Kết quả kinh doanh – số tạm tính*) để có lịch sử khi chưa có số AMIS.

### Báo cáo kết quả kinh doanh đầy đủ (RPT-1.3)

- *(Từ RPT-2 bố cục đổi như mục "Bố cục tab" ở trên: tháng + lũy kế trên một bảng, xu hướng một biểu đồ, cơ cấu giá vốn ở cột phải + tab. Nội dung số liệu dưới đây giữ nguyên.)*
- **Chính thức**: bảng KQKD theo bố cục báo cáo kế toán – Doanh thu bán hàng (theo bữa) · Giá vốn hàng bán (Nguyên vật liệu trực tiếp theo nhóm, Nhân công trực tiếp, Chi phí sản xuất chung theo khoản mục) · **Lợi nhuận gộp** · **Chi phí bán hàng & quản lý** (bán hàng, quản lý doanh nghiệp) · **Lợi nhuận thuần** · Thu nhập / chi phí khác · **Lợi nhuận trước thuế** · ROA / ROE theo tháng; cột % doanh thu, tháng trước. Bảng **theo quý** (quý chưa đủ 3 tháng ghi số tháng). **12 biểu đồ xu hướng** 12 tháng (doanh thu, giá vốn, lợi nhuận gộp, chi phí, lợi nhuận thuần / trước thuế, % giá vốn / doanh thu, các biên lợi nhuận, ROA, ROE). **Cơ cấu giá vốn** tháng (biểu đồ tròn + bảng).
- **Tạm tính**: biểu đồ 12 tháng các số Delicare tự tính (doanh thu, nguyên vật liệu, lãi gộp theo NVL, % NVL / DT, bao bì, số suất) – chụp hằng đêm.
- Lịch sử 01 – 08/2026 đã nạp sẵn từ báo cáo kế toán (công cụ `tools/rpt1`, IT chạy một lần); từ tháng 9 Kế toán **Nhập sổ AMIS** mỗi tháng.

### Nhận xét tự động + xuất file (RPT-1.4)

- Khung **Nhận xét tháng** (cột phải): **Nhận xét tự động** (✓ tốt · ⚠ cần chú ý · • thông tin): doanh thu tăng / giảm so tháng trước và cùng kỳ, giá vốn tăng nhanh hơn doanh thu, % giá vốn / doanh thu, lợi nhuận trước thuế và biên lợi nhuận, **3 khoản chi phí tăng mạnh nhất**. Chưa có số AMIS → nhận xét theo số tạm tính (doanh thu, % NVL / doanh thu, nhóm NVL tăng mạnh).
- Ngưỡng ở cấu hình `BusinessRules:Pl` (IT / Kế toán đề xuất chỉnh): doanh thu đổi ≥ 5 % mới nêu; giá vốn nhanh hơn doanh thu ≥ 2 điểm %; khoản chi phí tăng ≥ 20 % và ≥ 10 triệu; biên lợi nhuận trước thuế < 5 %; % NVL / doanh thu (tạm tính) > 55 %.
- **Xuất Excel** / **In PDF** (người có quyền Xuất – CEO, COO, FIN-IT, Kế toán): báo cáo KQKD tháng + lũy kế (% doanh thu), nhận xét, thẻ chỉ số, trang 2 theo quý; tên tệp `Ket-qua-kinh-doanh-<yyyy-MM>`.

### Đối chiếu số liệu + ROA / ROE quy năm (RPT-1.5, 28/11/2026)

- Khung **Đối chiếu số liệu** (cột phải, dưới Nhận xét) (có khi đã nhập sổ AMIS) – hệ thống tự soát thay các kiểm tay trên file Excel:
  - **Thiếu sổ** 511 / 621 / 622 / 627 / 641 / 642 → chưa đủ để tính giá vốn / lợi nhuận.
  - **Doanh thu (TK 511) chưa xếp được vào bữa** (vd diễn giải lạ "Doanh thu 817 suất cơm…") – vẫn tính vào tổng doanh thu, nhưng cần thêm quy tắc phân loại.
  - Phần **"khác / chưa phân loại"** của 621 / 627 / 641 / 642 từ **15 %** số của tài khoản → thêm quy tắc phân loại.
  - **Doanh thu sổ AMIS lệch doanh thu Delicare** (suất đã giao × giá) từ **5 %** → soát hóa đơn chưa xuất / xuất trùng / giảm trừ.
  - **Bảng cân đối**: chưa nhập (chưa có ROA / ROE); tài sản dài hạn âm; tổng tài sản khác tổng nguồn vốn; số đầu kỳ khác số cuối kỳ tháng trước.
  - Không có gì bất thường → "✓ Đối chiếu không thấy bất thường".
- Bảng KQKD thêm **ROA / ROE quy năm (tháng × 12)** cạnh ROA / ROE tháng – để so với mức năm (không phải số thực tế cả năm).
- Cách tính hệ thống (đã soát với file kế toán 08/2026): ROA / ROE = lợi nhuận trước thuế ÷ **bình quân** (đầu kỳ + cuối kỳ) tổng tài sản / vốn chủ sở hữu; lợi nhuận thuần theo quý = lợi nhuận gộp − chi phí bán hàng & quản lý (không trừ chi phí khác 811); % tăng so tháng trước chia cho **tháng trước**. Số trên file Excel có thể khác ở 3 chỗ này cho đến khi Kế toán sửa công thức file.
- Ngưỡng ở `BusinessRules:Pl`: `UnclassifiedWarnPct` (15), `EstRevenueGapPct` (5).

## Chứng từ kho (KHO-4, D-185) – `scm-docs`
- Kho › **Chứng từ kho**: tra mọi phiếu kho theo 6 tab (Nhận hàng · Xuất kho · Chuyển kho · Kiểm kê · Trả NCC · Hủy hàng), lọc Kho / Trạng thái / Ngày, Xuất Excel.
- **Duyệt hủy hàng:** tab **Hủy hàng** → bấm phiếu **Chờ duyệt** → **Duyệt** / **Từ chối** (lý do) ngay trên hộp chi tiết – cùng quyền với Phê duyệt › Đề xuất hủy hàng. Nhân viên kho đề xuất từ Tồn kho, xác nhận đã hủy ở Kho hôm nay › Việc khác.
