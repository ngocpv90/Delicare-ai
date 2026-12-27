---
screens: [cost-meal, hr-my, ai-tasks, sal-retail-order, menu-menu, menu-recipe, menu-dish, scm-issue, scm-inv-balance, prod-plan, prod-batch, prod-waste, qc-checklist-result, qc-temperature, qc-cleaning, qc-checklist, log-packing-order, log-packaging-type, log-packaging-norm, hr-shift-assign, hr-attendance, hr-leave, hr-shift, prod-line, knowledge, knowledge?folder=30, knowledge?folder=45, knowledge?folder=50, knowledge?folder=70, knowledge?folder=80, knowledge?folder=99, knowledge?folder=15, knowledge?folder=80-hdsd]
roles: [OPS-KIT, OPS-MNT]
updated: 2026-12-04
---
# 07 – Bếp trung tâm / sản xuất

## 1. Bạn là ai
> **BIZ-2.7 / 2.8 – Mẻ tự Đạt, tự lệnh đóng gói:** sau Kết thúc nấu, mẻ đủ điều kiện – lõi gần nhất ≥ 70 °C, **đã ghi sản lượng**, **đã lưu mẫu**, không tiêu chí trọng yếu FAIL đang mở – **tự Đạt QC** (không cần bấm Đạt). Thiếu điều kiện → giữ Chờ QC, màn báo còn thiếu gì. QA vẫn **Tạm giữ** (cả mẻ đã tự Đạt, chưa đóng gói → về Chờ QC) / **Loại** được. Mẻ Đạt (tay / tự) → **tự sinh lệnh đóng gói** theo đơn; đóng gói hoàn tất bằng lệnh đóng gói (Bắt đầu → Ghi kết quả).


- Nhóm quyền: **OPS-KIT** (1.3 Bếp trung tâm – bếp trưởng, trưởng ca, tổ trưởng các tổ Sơ chế, Nấu, Cơm / Canh, Chia suất / Đóng gói, Vệ sinh, QA bếp).
- Bot: đã ngừng (D-208) – làm việc trên web (mở được trên điện thoại), tin nhận qua thông báo (mục 7). Công nhân, tổ trưởng dùng web trên điện thoại / máy tính bảng tại bếp.
- Việc chính: chạy mẻ theo bảng điều độ (bắt đầu → đo nhiệt độ lõi → nấu xong + sản lượng → lưu mẫu), checklist ATTP theo ca, ghi hao hụt, theo dõi lệnh sản xuất.

## 2. Màn hình được dùng

<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->
Quyền theo ma trận D-79 (đủ 20 nhóm: `docs/claude/MENU5_MATRIX.md`).

| Menu › Mục | screen-id | OPS-KIT | OPS-MNT |
|---|---|---|---|
| Trang chủ › Trang chủ | `home` | X | X |
| Trang chủ › Giao việc | `wf-task` | X | X |
| Trang chủ › Trợ lý | `ai-bot-tro-ly` | X | — |
| Phê duyệt › Lệnh của agent | `wf-inbox?type=ai-agent-cmd` | Duyệt | — |
| Ban điều hành › Hao hụt & nhà cung cấp | `dash-waste` | X | — |
| Ban điều hành › Bản tin bếp đầu ca | `ai-ban-tin-bep` | X | — |
| Kế hoạch kinh doanh › Món ăn | `menu-dish` | X | — |
| Kế hoạch kinh doanh › Thực đơn tuần | `menu-menu` | X | — |
| Kế hoạch kinh doanh › Kế hoạch tuần | `week-plan` | X | — |
| Kế hoạch kinh doanh › Công thức chế biến | `menu-recipe` | S | — |
| Kho › Việc kho hôm nay | `scm-today` | X | — |
| Kho › Kho bảo quản hôm nay (tab của Việc kho hôm nay, không lên menu) | `scm-kstore` | X | — |
| Kho › Sơ chế hôm nay (tab của Việc kho hôm nay, không lên menu) | `scm-prep` | S (In) | — |
| Kho › Tình trạng kho | `scm-inv-balance` | X | — |
| Kho › Chứng từ kho | `scm-docs` | X | — |
| Kho › Xuất kho (tab của Chứng từ kho, không lên menu) | `scm-issue` | X | — |
| Sản xuất › Kế hoạch sản xuất | `prod-plan` | X | — |
| Sản xuất › Bếp hôm nay | `prod-kitchen-today` | S | — |
| Sản xuất › Chia suất & đóng gói | `log-packing-order` | S | — |
| Sản xuất › Sổ sản xuất | `prod-book` | X (IX) | X (IX) |
| Chất lượng & ATTP › Ghi ATTP hôm nay | `qc-record` | S | S |
| Chất lượng & ATTP › Sổ ATTP | `qc-book` | X (IX) | X (IX) |
| Chất lượng & ATTP › Bộ kiểm tra ATTP | `qc-checklist` | X | — |
| Chất lượng & ATTP › Kiểm tra theo ca / mẻ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-checklist-result` | S | — |
| Chất lượng & ATTP › Nhật ký nhiệt độ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-temperature` | S | S |
| Chất lượng & ATTP › Vệ sinh khay hộp (tab của Ghi ATTP hôm nay, không lên menu) | `qc-cleaning` | S | — |
| Nhân sự › Phân ca | `hr-shift-assign` | X | — |
| Nhân sự › Chấm công | `hr-attendance` | X | — |
| Nhân sự › Nghỉ & đổi ca | `hr-leave` | X | — |
| Danh mục & tài liệu › Danh mục | `sys-catalog` | X | X |
| Danh mục & tài liệu › Kho tri thức | `knowledge` | X | X |
| Danh mục & tài liệu › Ca làm việc | `hr-shift` | X | — |
| Danh mục & tài liệu › Dây chuyền & trạm bếp | `prod-line` | X | S |
| Danh mục & tài liệu › Loại hộp / khay | `log-packaging-type` | X | — |
| Danh mục & tài liệu › Định mức bao bì | `log-packaging-norm` | X | — |
| Danh mục & tài liệu › Hướng dẫn sử dụng | `user-guide` | X | X |
| Danh mục & tài liệu › 30 Thực đơn & Công thức | `knowledge?folder=30` | S | — |
| Danh mục & tài liệu › 45 ATTP | `knowledge?folder=45` | X | — |
| Danh mục & tài liệu › 50 Sản xuất | `knowledge?folder=50` | S | — |
| Danh mục & tài liệu › 70 Nhân sự | `knowledge?folder=70` | X | X |
| Danh mục & tài liệu › 80 Đào tạo | `knowledge?folder=80` | X | X |
| Danh mục & tài liệu › 99 Mẫu | `knowledge?folder=99` | X | X |
| Danh mục & tài liệu › 15 Họp & giao ban | `knowledge?folder=15` | S (IX) | — |
| Danh mục & tài liệu › 80 › Hướng dẫn sử dụng | `knowledge?folder=80-hdsd` | X | X |
| Quản trị hệ thống › Giao xử lý câu hỏi trợ lý | `ai-tasks` | S | — |
<!-- MENU5:END -->

## 3. Việc trong ca

| Thời điểm | Việc | Ở đâu |
|---|---|---|
| Trước ca | Xem ca, việc chính, checklist, việc tồn ở **Trang chủ** / **Việc của tôi** (Thẻ ca của bot đã bỏ – D-208) | Trang chủ |
| Vào ca | **Chấm công**: quét QR tại trạm (trang `/cc`) hoặc **Việc của tôi** | `/cc`, `hr-my` |
| Đầu ca | Kiểm kho đã xuất nguyên liệu cho mẻ (tab Nguyên liệu & an toàn) | `prod-batch` |
| Từng mẻ | **Bắt đầu nấu** → **Kết thúc nấu** (đo nhiệt độ lõi ≥ 70 °C + sản lượng) → **Ghi lưu mẫu** | `prod-batch` |
| Theo hạn | Checklist ATTP của ca | `qc-checklist-result` |
| Sau QC đạt | **Tạo lệnh đóng gói** (hoặc tổ đóng gói tự lập) | `prod-batch` |
| Có dư / hỏng | **Ghi hao hụt** | `prod-batch` / `prod-waste` |
| Ra ca | **Chấm công** ra ca (QR `/cc` hoặc Việc của tôi) | `/cc`, `hr-my` |

## 4. Thao tác từng bước

### 4.00 Menu Sản xuất sau SX-1 (D-191, 13/12/2026) – đọc trước
Menu **Sản xuất** còn 3 mục: **Bếp hôm nay** (làm) · **Kế hoạch sản xuất** (việc cần xử lý + tra cứu kế hoạch) · **Sổ sản xuất** (tra cứu). Mục **Mẻ nấu** và **Hao hụt** đã ẩn khỏi menu nhưng **giữ quyền** (Bắt đầu / Xong mẻ vẫn cần quyền Sửa Mẻ nấu); link cũ `#/prod-batch` mở **Bếp hôm nay › Theo giờ**, `#/prod-waste` mở **Sổ sản xuất › Hao hụt suất**. Các mục 4.0, 4.1, 4.3, 4.5 bên dưới mô tả cách cũ – chỉ còn đúng phần trang chi tiết mẻ / lệnh.

**Bếp hôm nay – các tab:**
- **Theo giờ** (Bếp trưởng, Kế hoạch, COO): thanh mẻ theo dây chuyền, vạch *Bây giờ* và *Hạn xong nấu*, viền đỏ = mẻ trễ; bấm thanh → trang chi tiết mẻ.
- **Nhận hàng cho mẻ** (khi bản cài bật bếp cân nhận hàng) – như mục 4.8 bước 3.
- **Nấu**: mẻ chờ / đang nấu; dòng đầu **Món chờ công thức** – món có trong kế hoạch ngày nhưng chưa có công thức khóa nên chưa ra lệnh (các món khác vẫn ra lệnh bình thường). Bếp trưởng bấm **Mở công thức** → khóa công thức → hệ thống **tự ra lệnh** món đó.
- **Giao dư**: mẻ đã xong chưa khai dư – **Giao dư** hoặc **Không có dư**.
- **Đã xong**: mẻ đã xong trong ca.
- Đầu trang: ‹ Ngày › · chọn **Ca** · chọn **Dây chuyền** (máy tính bảng đặt tại dây chuyền nhớ lựa chọn); chỉ số gọn *x / y mẻ xong · n mẻ trễ · n món chờ công thức*.
- Nút **Bắt đầu cả n mẻ chờ** (Bếp trưởng): bắt đầu mọi mẻ chờ của ca đang xem trong 1 lần; mẻ thiếu nguyên liệu → nhập **một lý do chung** cho cả nhóm.
- **Xong mẻ…** (một hộp): nhiệt độ lõi (dưới ngưỡng → hành động khắc phục + đo lại; lưu cả 2 lần đo), suất ra, lưu mẫu, hao hụt trong mẻ → đủ điều kiện hệ thống tự Đạt (QA hậu kiểm – D-190).

**Sổ sản xuất (`prod-book`) – tra cứu:** kỳ 7 ngày / 30 ngày / Tháng này / Khoảng… (tối đa 62 ngày) + Ca; 4 tab **Mẻ** (lõi đầu → cuối, suất ra, trạng thái, "có khắc phục") · **Sản lượng** (món: mẻ xong / tổng, kế hoạch, thực ra, chênh, dư giao kho bảo quản) · **Hao hụt suất** (lúc, loại, món, mẻ, số suất / kg, người ghi, lý do) · **Lệnh SX**. Bấm dòng → trang chi tiết mẻ / lệnh. Nút **+ Ghi hao hụt** (bếp – chọn mẻ trong kỳ, loại, số suất, lý do) và **Xuất Excel** (4 sheet cùng 4 tab, tên `So_san_xuat_yyyyMMdd.xlsx`). Quyền: mọi vai trước đây xem Mẻ nấu / Sản lượng / Hao hụt được Xem + In + Xuất Sổ sản xuất.

### 4.0 Mẻ nấu – 1 chạm mỗi mẻ (UI-6.25, D-106)
Màn **Mẻ nấu** xem **một ngày** (◀ ngày ▶ hoặc chọn ngày) và **một ca** (4 thẻ ca: giờ xuất bếp, x/y mẻ xong, số mẻ trễ, thanh tiến độ – mặc định ca đang chạy). Công tắc **Dây chuyền / Bếp trưởng** (máy nhớ lựa chọn).
- **Chế độ Dây chuyền** (bếp đứng máy): chọn dây chuyền (máy nhớ) → khối **ĐANG NẤU** (món, suất, giờ, đã lưu mẫu món trong ca chưa) với nút to **Xong mẻ** và **Ghi hao hụt**; chưa có mẻ đang nấu → nút to **Bắt đầu nấu** mẻ kế tiếp. Khối **Mẻ chờ QC – cần bổ sung** (lý do chưa tự Đạt + nút **Đã lưu mẫu**; QA có Đạt / Tạm giữ / Loại). Cột **Tiếp theo** (trễ tô đỏ) và **Đã xong trong ca**.
- **Hộp Xong mẻ**: Nhiệt độ lõi* (bàn phím số to; báo Đạt / Dưới ngưỡng ngay – dưới ngưỡng phải nhập hành động khắc phục) · Số suất nấu được (mặc định kế hoạch, nút −/+) · **Lưu mẫu món này trong ca** (đã lưu ở mẻ trước → hiện giờ đã lưu; chưa → ô xác nhận **không tích sẵn**) · Hao hụt trong mẻ (Hư hỏng / Hao hụt sơ chế / Hỏng khi đóng gói + số suất). Nút **Xong mẻ** hoặc **Xong & bắt đầu <món kế tiếp> (giờ)** (cùng dây chuyền). Đủ điều kiện → "hệ thống tự Đạt QC"; thiếu → "Chờ QC: <thiếu gì>". Tất cả ghi trong 1 lần – lỗi thì không ghi gì.
- **Món chuẩn bị (FIX-E2E-1.4 – PROPOSED):** món thuộc nhóm món gắn dây chuyền có mã trong `BusinessRules:PrepProductionLineCodes` (mặc định `DC-CHUAN-BI` – trái cây, sữa, đồ đóng gói…) **không bắt buộc đo nhiệt độ lõi và không lưu mẫu**: hộp Xong mẻ ghi "Món chuẩn bị", ô nhiệt độ không bắt buộc, không có ô lưu mẫu; tự Đạt QC / đóng gói / xuất chuyến không chặn vì thiếu lõi / mẫu. Cách bật: Quản trị tạo dây chuyền mã `DC-CHUAN-BI` và gắn vào nhóm món (vd "Trái cây – sữa"); nhóm con dùng dây chuyền của nhóm cha.
- **Lưu mẫu theo món × ca**: mẻ đầu của món trong ca lưu mẫu, các mẻ sau dùng lại (tự Đạt và xuất chuyến đều tính theo món × ca). Ghi lưu mẫu lần nữa → báo "Món này trong ca đã lưu mẫu lúc …".
- **Chế độ Bếp trưởng**: 4 chỉ số (Mẻ của ca · Đang nấu · Tự Đạt QC / cần QA xem · Trễ / cần xử lý); khối **Cần làm ngay** (đến giờ chưa bắt đầu – nút Bắt đầu / **Bắt đầu cả n mẻ**; quá giờ xong – Xong mẻ; chờ QC quá 20 phút – mở mẻ); tab **Theo giờ** (mỗi dây chuyền một dòng, mẻ là thanh theo giờ, màu theo trạng thái, viền đỏ = trễ, viền đứt = nấu thêm, vạch Bây giờ và Hạn xong nấu; bấm thanh mở trang mẻ); tab **Sản lượng & hao hụt ca** theo món (mẻ xong, kế hoạch, nấu được, đạt, loại QC, hao hụt khác, %).
- Ngưỡng trễ trong cấu hình: `BatchLateStartMinutes` (10 phút), `BatchQcWaitWarnMinutes` (20 phút). Nút **Bảng sản xuất ngày** mở trang kế hoạch của ngày.

### 4.1 Bảng điều độ mẻ – `prod-batch` (cách cũ – chế độ DEMO)
1. Chọn **Ngày sản xuất** (chip 5 ngày gần nhất, hoặc ô chọn ngày).
2. Dòng trạng thái đếm mẻ: Kế hoạch · Đang nấu · Chờ QC · Đạt · Đã đóng gói · Không đạt.
3. Thẻ số liệu: Số mẻ (số lệnh), Phần món kế hoạch, Phần món đạt QC, Tạm giữ / Loại.
4. Lưới **Ca × Dây chuyền** (mỗi dây chuyền ghi suất / mẻ, phút / mẻ; cột "Chưa gán dây chuyền" nếu có). Mỗi thẻ mẻ: món, số mẻ `ME-…`, số suất, **Lõi …°C ✓/✗** hoặc "Chưa đo nhiệt độ lõi", "đã / chưa lưu mẫu", trạng thái, QC.
5. Bấm thẻ mẻ → ngăn chi tiết (thanh tiến trình, lệnh SX + ca, công thức phiên bản khóa, nhiệt độ lõi, checklist theo mẻ; tab **Nguyên liệu & an toàn**).

**Trang chi tiết mẻ (UI-6):** chế độ dữ liệu thật, bấm thẻ mẻ → trang `#/prod-batch-detail?id=…` thay ngăn chi tiết: thanh bước Kế hoạch → Đang nấu → Chờ QC → Đạt → Đã đóng gói (Không đạt: đỏ); nút theo trạng thái như bảng 4.2 (**Bắt đầu nấu**, **Kết thúc nấu → Chờ QC**, **Ghi sản lượng**, **Ghi lưu mẫu**, **QC: Đạt / Tạm giữ / Loại mẻ**, **Tạo lệnh đóng gói**; ⋯ → Ghi hao hụt, In phiếu sản xuất, Mở lệnh sản xuất); 4 chỉ số Sản lượng, Nhiệt độ lõi (so ngưỡng), Công đoạn (xong / tổng), Hao hụt. Tổng quan: thông tin mẻ (lệnh, kế hoạch, ngày, ca, dây chuyền, công thức khóa, giờ), điều kiện còn thiếu, an toàn thực phẩm, nguyên liệu theo định lượng. Tab **QC & an toàn** (nhiệt độ lõi từng lần đo + khắc phục, lưu mẫu), **Công đoạn** (Bắt đầu / Xong), **Nguyên liệu & xuất kho**. "← Danh sách" quay lại đúng bộ lọc / trang / vị trí cuộn; Ctrl + bấm hoặc chuột giữa → mở tab mới; tab chung **Chứng từ liên quan / Tài liệu / Lịch sử**. Quyền = quyền xem màn danh sách. Chế độ DEMO vẫn mở ngăn chi tiết.

**Tab Nguyên liệu & xuất kho của mẻ (UI-6.56):**
- **Đầu tab:** dòng tóm tắt "Đã nhận đủ n / N nguyên liệu – còn … thiếu, … chờ ghi sổ", thanh tiến độ (xanh lá = đủ, xanh dương = trong phiếu nháp, đỏ = thiếu) và chip lọc **Tất cả / Cần xử lý / Lệch FEFO / Đủ**.
- **Bảng nguyên liệu:** **Cần** và **Đã xuất** cùng tính theo **đơn vị kho** của nguyên liệu (tự quy đổi từ đơn vị công thức). Cần đã cộng hao hụt sơ chế.
  - Dòng có vấn đề nằm trên cùng, theo thứ tự Thiếu → Chưa xuất → Thiếu quy đổi → Phiếu nháp → Lệch FEFO → Dư → Đủ.
  - **Đủ** nghĩa là đã xuất trong khoảng ± 2 % so với Cần (cấu hình `BusinessRules:MaterialIssueTolerancePercent`).
  - Nguyên liệu tính theo cái / quả được làm tròn lên số nguyên và không bao giờ báo Dư.
- **Xem lô:** bấm một dòng để xem lô đã xuất: mã lô (bấm để mở trang lô), nhà cung cấp, ngày nhận, HSD, số lượng, phiếu xuất và kết quả quét tem (✓ Đúng lô / ⚠ Lệch FEFO kèm lý do / Chưa quét). Nguyên liệu chưa xuất thì hiện lô gợi ý theo hạn dùng sớm nhất.
- **Xuất phần còn thiếu:** dùng được khi mẻ ở trạng thái Kế hoạch hoặc Đang nấu.
  - Hộp thoại liệt kê các nguyên liệu Thiếu / Chưa xuất, kèm số đề xuất mà bạn sửa được.
  - Hệ thống tạo **mỗi kho 1 phiếu xuất nháp** và tự chọn lô theo hạn dùng. Phiếu **không tự ghi sổ**: nhân viên kho quét tem rồi ghi sổ.
  - Nguyên liệu đã nằm trong một phiếu nháp thì không tạo trùng; khi đó dùng **Ghi sổ phiếu nháp**, nút này mở phiếu.
  - Cần quyền **Sửa** ở Mẻ nấu, hoặc quyền **Thêm** ở Xuất kho.
- **In phiếu lĩnh:** in danh sách nguyên liệu (kho, cần, đã xuất, còn thiếu, lô) kèm chỗ ký của bếp và nhân viên kho.
- **Cột phải:** liệt kê các phiếu xuất của mẻ (người ghi sổ, hoặc "chờ nhân viên kho"). Khối **Chi phí nguyên liệu** gồm: đã xuất = số xuất × đơn giá lô, theo suất, so với giá thành chuẩn, kèm lý do chênh. Mẻ chưa xuất thì hiện số **dự kiến**. Khối này chỉ hiện với người có quyền xem **Giá vốn**.
- **Trên điện thoại:** mỗi nguyên liệu là một thẻ dọc; bấm thẻ để xem lô.

### 4.2 Chạy một mẻ
| Trạng thái mẻ | Nút | Thao tác |
|---|---|---|
| Kế hoạch | **Bắt đầu nấu** | → Đang nấu (lệnh SX → Đang SX) |
| Đang nấu | **Kết thúc nấu → Chờ QC** | Hộp **Ghi nhận sản lượng & nhiệt độ lõi**: nhập **Sản lượng thực tế** (số phần) và **Nhiệt độ lõi °C** → **Lưu**. Hệ thống ghi nhiệt độ lõi → nấu xong → ghi sản lượng; dừng ở bước đầu tiên bị từ chối |
| Đang nấu / Chờ QC / Đạt / Đã đóng gói / Không đạt | **Ghi hao hụt** | Loại hao hụt*, Số suất / Kg, Lý do, Cách xử lý |
| Chờ QC | **Ghi lưu mẫu** | Ghi "Đã lưu mẫu" (bắt buộc trước khi xe xuất phát) |
| Chờ QC | **QC: PASS / HOLD / REJECT** | Việc của QA (`06_QC_ATTP.md` 4.5) |
| Đạt | **Tạo lệnh đóng gói** | Sinh lệnh đóng gói từ mẻ (chia số phần đạt cho các đơn Đã chốt / Đang SX của ngày) |
| Đạt | **Loại mẻ** | Ghi chú bắt buộc |

**Nhiệt độ lõi:** ngưỡng đạt hiện trên hộp nhập (cấu hình, mặc định **≥ 70 °C**); ô nhiệt độ để trống, nhập số đo thật. Đo dưới ngưỡng: hiện ô **Hành động khắc phục** (bắt buộc, vd. *gia nhiệt lại 10 phút*). Mẻ chưa cho Đạt QC được tới khi đo lại đạt.

### 4.3 Bảng sản xuất ngày & lệnh sản xuất (UI-6.24 – menu Sản xuất còn 4 mục: Kế hoạch sản xuất · Mẻ nấu · Hao hụt · Dây chuyền & trạm bếp)
- Màn **Mẻ nấu** giữ bảng điều độ ca × dây chuyền; nút **Bảng sản xuất ngày** mở trang kế hoạch của ngày đang xem (ma trận món × ca, tiến độ mẻ) – xem `03_KE_HOACH.md` mục 4.7.
- Tab **Sản lượng** trong Mẻ nấu: danh sách chỉ xem (sản lượng ghi ở mẻ – Kết thúc nấu / Loại mẻ). Link cũ `#/prod-output` mở tab này.
- **Dây chuyền & trạm bếp** (UI-6.26, D-107) – 2 tab:
  - **Dây chuyền**: mỗi dây chuyền có Tên, **Công suất (suất / mẻ)**, **Thời gian 1 mẻ (phút)**, **Nhóm món đang gán**, Trạng thái. Khi ra lệnh sản xuất, mỗi món nấu ở **dây chuyền của nhóm món** (nhóm con trống → nhóm cha): số mẻ = suất ÷ công suất (làm tròn lên), mỗi mẻ đúng số phút của dây chuyền. Nhóm chưa gán (hoặc dây chuyền đã ngừng) → món nấu **1 mẻ** + cảnh báo "Món X (nhóm Y) chưa gán dây chuyền – nấu 1 mẻ".
  - Đầu màn cảnh báo "N nhóm món chưa gán dây chuyền" + nút **Gán nhanh** (bảng nhóm món × ô chọn dây chuyền, lưu một lần). **Thêm dây chuyền / Sửa**: Tên*, Công suất*, Thời gian 1 mẻ*, Trạng thái, **Nhóm món** (tick nhiều – tick nhóm đang ở dây chuyền khác = chuyển sang), Ghi chú; mã tự sinh DC-NNN. Dây chuyền Ngừng hoạt động không gán được cho nhóm.
  - **Bàn nấu** (trước là Trạm bếp): Mã, Tên bàn nấu, Khu vực, Ghi chú, Trạng thái + **In QR** – không còn tọa độ / bán kính. Bắt đầu mẻ không hỏi bàn nấu. Link cũ `#/prod-workstation` mở tab này.
  - Ở màn **Món ăn**, cột nhóm bên trái hiện dây chuyền của từng nhóm (cam = chưa gán); ⋯ → **Gán dây chuyền**.
- Lệnh sản xuất không tạo tay; **lệnh tự đóng** khi mẻ cuối đóng gói / loại (chênh lệch, giá thành, trả nguyên liệu giữ chỗ dư). Chi tiết trang lệnh: `03_KE_HOACH.md` mục 4.8.

### 4.4 Kế hoạch sản xuất – `prod-plan`
Bếp xem kế hoạch ngày, **Xuất phiếu sản xuất** (nút xuất trên dòng). Lập / ra lệnh xem `03_KE_HOACH.md` mục 4.7.

### 4.5 Hao hụt – `prod-waste` (mục menu đã ẩn – SX-1.4: xem / ghi ở **Sổ sản xuất › Hao hụt suất**, mục 4.00)
Xem `03_KE_HOACH.md` mục 4.9. Hao hụt gắn mẻ nên ghi ngay trên mẻ (nút **Ghi hao hụt**) để số hao hụt của mẻ được cập nhật.

### 4.6 Checklist, nhiệt độ, vệ sinh
Xem `06_QC_ATTP.md` mục 4.3, 4.4, 4.6.

### 4.7 Thực đơn tuần – `menu-menu` (TDT-1, D-179; TDM, D-224)
**Từ D-224:** Bếp trưởng lập / sửa / gửi duyệt được như NV kinh doanh (tuần bất kỳ, kiểu Theo menu hoặc Chọn từng món – HDSD 03 §4.4); nhân viên bếp chỉ xem. Khi KD gửi duyệt, Bếp trưởng nhận tin **góp ý trong nửa ngày** (không chặn). Bếp trưởng nhận nhắc **18:00 hôm trước** khi bữa ngày mai có suất mà chưa có món, và tin **Thứ Tư** khi thực đơn tuần sau có món mất công thức khóa / FC vượt 65 %. Món chưa có công thức khóa **chặn gửi duyệt** – khóa công thức trước. Đổi món / bổ sung / đổi cả menu đã duyệt: kế hoạch SX Nháp tự đổi; kế hoạch đã phát hành → bếp nhận tin xử lý tay.

Bếp trưởng lập / sửa thực đơn tuần sau theo HDSD Kế hoạch **03 §4.4**. Tóm tắt: mở màn → nút **Gửi duyệt (còn n việc)** mờ → bấm **Cần xử lý · n** chọn *Ô trống* (hoặc loại khác) → bấm ô cam / nét đứt → chọn món gợi ý → số việc giảm; nút **↓** nhảy ô cần xử lý tiếp; gõ tên món ở ô tìm để tô vàng các ô khớp. Hết việc → **Gửi duyệt** bật. Khóa sửa Thứ 6 17:00 (nhãn cạnh tên màn); sau đó chỉ đổi món có duyệt.


### 4.7b Đơn hàng cả tuần – xem số suất kèm món (MKT, D-227)
Bếp trưởng có quyền **Xem** Đơn hàng theo ngày (Kế hoạch kinh doanh › Đơn hàng theo ngày) → nút **Tuần** cạnh tên màn.
- Tab **Theo món**: số suất từng món mỗi ngày của cả tuần, nhóm theo loại món – **cùng cách tính với Kế hoạch sản xuất** (đã gồm đổi món / đổi cả menu đã duyệt, menu khách chọn). Dùng để chuẩn bị trước nhân lực, nguyên liệu.
- Tab **Bữa và món**: từng bữa / ngày có những menu nào, bao nhiêu suất. Ô **đỏ «Chưa có món»** = bữa có suất mà thực đơn chưa có món → báo Kinh doanh / bổ sung thực đơn trước 20:00 hôm trước. Thẻ *Bữa có suất nhưng chưa có món* đếm các ô này.
- Dưới tên ngày: *Đã chốt* (số đã khóa cho bếp) / *Còn sửa được* (Kinh doanh còn đổi số / menu được).
- **In bảng tuần** (A3 ngang). Xuất Excel cần quyền Xuất (mặc định Bếp trưởng chỉ Xem).

### 4.8 Bếp hôm nay – `prod-kitchen-today` (SCB-2.3, SCB-2.4b)
Màn chính của tổ bếp trên máy tính bảng: **một mẻ một dòng, nút đổi theo bước**.
1. Chọn ngày (‹ ›) và **ca** (Sáng / Trưa / Tối / Đêm – mặc định ca đầu tiên chưa xong). Đầu màn báo: mẻ đến giờ nấu nhưng chưa nhận đủ hàng, dòng bếp cân lệch so với Kho xuất, mẻ đã giao dư đang chờ kho bảo quản cân.
2. Chuỗi 4 bước: **① Nhận hàng cho mẻ → ② Đang nấu → ③ Kết thúc mẻ → ④ Giao dư cho kho bảo quản**.
3. **Nhận hàng** (khi bản cài bật bếp cân nhận hàng): số Kho xuất điền sẵn, bếp chỉ sửa dòng cân khác. Hàng đông lạnh nhập thêm **kg sau rã đông** – hao hụt rã đông vào màn Hao hụt (giai đoạn *Rã đông*). Lệch quá ngưỡng (mặc định 2 %) → dòng tô cam, báo Nhân viên kho.
   - **Phiếu xuất cả ca (KBEP-1):** Kho lập một phiếu xuất cho cả lệnh (món × ca), lệnh có nhiều mẻ thì số của từng mẻ = số phiếu chia theo suất kế hoạch của mẻ (vd 25 kg gạo cho 3 mẻ 100 / 100 / 50 suất → 10 / 10 / 5 kg). Kho (tab Xuất cho bếp) và Bếp thấy cùng số. Bếp **nhận hàng một lần cho cả lệnh** – hộp ghi "Phiếu xuất cả ca của lệnh … – nhận một lần cho n mẻ của món"; mẻ sau của cùng lệnh thấy đã nhận.
4. **Bắt đầu nấu**: kho chưa xuất đủ phần của mẻ thì hỏi lý do trước khi cho nấu; mẻ đó gắn nhãn **Nấu khi thiếu NL** và không tính vào "đã nhận đủ" ở bước ①. Bắt đầu xong báo "Đã bắt đầu nấu mẻ ME-… lúc HH:mm".
5. **Kết thúc mẻ** (một hộp): suất ra thực tế (điền sẵn kế hoạch – dòng mẻ đã xong hiện **suất thực / kế hoạch**, vd 930/932 suất), **nhiệt độ lõi** (bắt buộc; dưới ngưỡng phải ghi hành động khắc phục và nhập **Đo lại sau khắc phục** – hệ thống lưu **cả 2 lần đo** vào nhật ký nhiệt độ cho QA xem), đã lưu mẫu, **cân tỷ lệ chín** nguyên liệu chính (không bắt buộc), **trả dư nguyên liệu** (tích *nguyên bao chưa mở* nếu còn nguyên bao) và **thành phẩm dư** (kg món đã nấu).
   - Trả dư nguyên liệu tối đa bằng **phần đã xuất cho mẻ**; cái / hộp / hũ… (đơn vị đếm) chỉ nhận **số nguyên**.
   - *Kết thúc & giao dư* → kho bảo quản thấy số bếp khai ở hộp Nhận dư (điền sẵn), cân lại và xác nhận mới vào tồn.
   - *Kết thúc · không có dư* → mẻ ghi không có dư, xong bước ④.
   - *Để sau* → mẻ đã kết thúc vẫn còn nút **Giao dư** trên dòng.
6. Bếp không tự nhập tồn kho bảo quản – chỉ khai; Nhân viên kho bảo quản cân và xác nhận (HDSD 05 mục 15).
7. **Xin xuất thêm** (XK-1, D-195 – mẻ chờ nấu / đang nấu): thiếu nguyên liệu (hao hụt, rơi vãi, cân thiếu…) **không lấy hàng ngoài phiếu** – bấm **Xin xuất thêm** trên dòng mẻ → chọn nguyên liệu (mặc định các nguyên liệu của mẻ, thêm được dòng ngoài công thức), số lượng, **lý do** → **Gửi kho**. Kho nhận thẻ *Bếp xin xuất thêm* ở Việc của tôi / Việc kho hôm nay. Tổng đã xuất + xin thêm vượt định mức mẻ quá 5 % (cấu hình `Issue:ExtraWarnPercent`) hoặc nguyên liệu ngoài công thức → **bắt ghi lý do**, phiếu gắn nhãn **Vượt định mức** để hậu kiểm. Bảng **Yêu cầu xin xuất thêm của tôi (24 giờ)** dưới màn: *Chờ kho* · *Kho đã xuất* (số phiếu, lô) · *Kho không xuất* + lý do kho ghi.

## 5. Trạng thái

| Chứng từ | Luồng |
|---|---|
| Mẻ | Kế hoạch → Đang nấu → Chờ QC → Đạt / Không đạt → Đã đóng gói; Hủy |
| QC mẻ | Đạt / Tạm giữ / Từ chối |
| Lệnh SX | Kế hoạch → Phát hành → Đang SX → Hoàn thành → Đóng; Hủy |
| Công đoạn | Chưa làm → Đang làm → Đã xong (nút **Bắt đầu / Xong** ở tab Công đoạn trên web) |

## 6. Lỗi / cảnh báo thường gặp

| Thông báo | Cách xử lý |
|---|---|
| Nhiệt độ lõi … °C dưới ngưỡng 70 °C – phải ghi hành động khắc phục… | Nấu tiếp / hâm lại, đo lại ≥ 70 °C |
| Cảnh báo: nhiệt độ lõi … dưới ngưỡng – mẻ bị chặn đạt QC / đóng gói tới khi đo lại đạt | Đo lại |
| Chưa đo nhiệt độ lõi / Chưa ghi sản lượng mẻ | Dùng **Kết thúc nấu** đủ 2 ô |
| Số phần nấu được phải lớn hơn 0… | Nhập sản lượng |
| Mẻ đã ghi lưu mẫu lúc … | Đã lưu – không cần ghi lại |
| Chỉ … khi mẻ ở trạng thái … | Làm đúng thứ tự Bắt đầu → Kết thúc → QC |
| Mẻ …: phải xong công đoạn Nấu trước khi nấu xong mẻ | Mở mẻ → tab **Công đoạn** → **Bắt đầu / Xong** từng công đoạn theo thứ tự |
| Mẻ có tiêu chí ATTP trọng yếu chưa đạt | QA kiểm lại tiêu chí sau khắc phục |
| Cảnh báo: mẻ … chưa có phiếu xuất nguyên liệu đã ghi sổ | Báo kho xuất nguyên liệu |
| Đang tải dữ liệu mẻ – thử lại sau giây lát | Bấm lại sau vài giây |
| Thiếu quy đổi đơn vị … → … – khai báo ở Đơn vị tính | Danh mục **Đơn vị tính** → thêm quy đổi giữa đơn vị công thức và đơn vị kho của nguyên liệu |
| …: đã có trong phiếu nháp PX-… – ghi sổ phiếu đó | Mở phiếu nháp (**Ghi sổ phiếu nháp**) – nhân viên kho quét tem, ghi sổ |
| Mẻ … đang … – không xuất thêm nguyên liệu | Mẻ đã qua Đang nấu (Chờ QC / Đạt / Hủy…) – chỉ xem |
| …: chưa xác định kho xuất – chọn kho | Nguyên liệu không còn tồn ở kho nào – nhập kho / chuyển kho trước |

## 7. Trên điện thoại (bot Telegram đã ngừng từ 21/12/2026 – D-208)

- Mở web trên điện thoại (giao diện co giãn): việc hôm nay ở **Trang chủ** và **Việc của tôi**; thao tác làm trên các màn ở mục 2 – 4.
- Làm mẻ trên màn **Mẻ sản xuất** (`prod-batch`): Bắt đầu, nhiệt độ lõi, Xong mẻ (sản lượng), công đoạn, ghi thừa / nấu thêm, lưu mẫu. Mẻ Chờ QC chưa có sản lượng: ngăn chi tiết mẻ có nút **Ghi sản lượng**.
- Mã QR in trước đây để mở bot (kệ / vị trí, dây chuyền, xe, phiếu in) không còn mở bot – tra trên web bằng ô tìm kiếm đầu trang hoặc màn tương ứng. QR chấm công (trang `/cc`) và tem lô vẫn dùng.
- Thông báo (qua thông báo web (`00_CHUNG.md` mục **Thông báo sau khi bỏ bot**)): 🔴 mẻ trễ > 15′, 🔴 nhiệt độ lõi < 70 °C, 🔴 lỗi trọng yếu checklist, 🟡 checklist sắp hạn, 🟡 người tổ chưa vào ca, 🟡 kế hoạch đã duyệt.

## 8. Sơ chế trước khi nấu (SCB-1.4, D-161 c)

- Sơ chế **Đầy đủ** là chế độ chuẩn (KHO-6, D-192): **Tổ sơ chế** cân hàng sau sơ chế ở **Việc kho hôm nay › tab Sơ chế** (xem HDSD 05 – Kho, mục 11): gõ số kg sau sơ chế trên dòng → hao hụt, chia NCC; thông báo sau khi ghi nêu số + đơn vị + hao hụt và mốc so (PREP-2), vd *Đã ghi 95 kg Gà sau sơ chế – hao hụt 9,8 % (trung bình 30 ngày 8,1 %) – chờ Kho nhập kho*; cột Nhà cung cấp gộp tên trùng; hàng lỗi NCC → **Tách lỗi…**. Tổ sơ chế không nhập kho – Nhân viên kho (khác người cân) nhập kho dạng sơ chế, rồi mới xuất cho bếp. Mẻ nấu không còn công đoạn Sơ chế, bắt đầu ở Nấu.
- Khi đó **mẻ nấu bỏ công đoạn Sơ chế** – mẻ bắt đầu ở **Nấu** (trên web, dòng công đoạn không còn "Sơ chế").
- **Ngày đo đối chứng (SCB-1.4b):** màn Sơ chế hôm nay báo "Hôm nay đo đối chứng: … – sơ chế riêng NCC A / NCC B" → sơ chế riêng hàng từng NCC, cân riêng, nhập số sau từng dòng. Không làm được → bấm Nhập kho, nhập lý do bỏ qua.
- Có thể **quét tem lô** hàng thô ngay tại khu sơ chế để đưa lô vào phiếu (ô quét đầu màn).

## Công thức chế biến – bếp trưởng lập (FIX-E2E-1.7, D-163 i, j)

- **Bếp trưởng** (nhóm OPS-KIT) **Tạo phiên bản mới**, thêm / sửa định lượng, **Gửi duyệt**; **COO duyệt** rồi **Áp dụng**. Người gửi không tự duyệt yêu cầu của mình. Kế hoạch sản xuất chỉ xem công thức.
- **CT-1 (D-181) – công thức nằm ở trang món › tab Công thức** (bỏ màn *Công thức chế biến*; link cũ tự mở tab này). Bảng cây: mỗi dòng là 1 phiên bản (nhãn trạng thái, hiệu lực, giá vốn / suất, nút), bấm dòng để mở / gập nguyên liệu; bật **So sánh với bản đang áp dụng** để thấy nguyên liệu *mới* / *bỏ* / *đổi* (số cũ gạch ngang).
- **Áp dụng ngay (bếp trưởng / COO):** **+ Phiên bản mới** → chọn *Chép từ* + **Áp dụng ngay** → sửa định lượng → **Lưu & áp dụng** (hoặc nút **Áp dụng ngay** trên bản Nháp). Hộp thoại gợi ý **ngày sớm nhất** (ngày sau ngày cuối đã có kế hoạch sản xuất phát hành – các ngày đó giữ công thức cũ) và báo **nguyên liệu lệch** trên các ngày đã có đơn mua đã duyệt / đã gửi NCC (lượng tăng / giảm, thành tiền, dòng *muộn* khi đã quá giờ chốt NCC). **Lý do bắt buộc** khi có lệch hoặc khi bếp trưởng áp dụng. Bếp trưởng áp dụng → bản mới dùng ngay, COO nhận việc **hậu kiểm** (*Đồng ý* hoặc *Hoàn tác về bản trước*); COO tự áp dụng thì không cần hậu kiểm.
- Vẫn dùng được đường cũ **Lưu nháp → Gửi duyệt → COO duyệt** khi không gấp. Kế hoạch mua tự tính lại theo bản mới; Mua hàng nhận thẻ *Công thức món … đổi từ …* để lập phiếu bổ sung / báo NCC giảm.
- **Tùy chọn giảm tải COO:** quản trị bật cấu hình `BusinessRules:ApprovalSteps:RECIPE_VERSION = ["menu-recipe-l1", "menu-recipe"]` → công thức duyệt 2 cấp: **Phê duyệt › Công thức – cấp 1** (bếp trưởng, người khác người lập) rồi COO. Không bật = 1 cấp COO như cũ.
- **Bảo trì** (OPS-MNT) ghi được **Nhật ký nhiệt độ** (đo thiết bị, xem khu chưa đo); báo thiết bị hỏng ở **Vị trí làm việc** (đổi trạng thái).

### Đổi định lượng 1 suất (DLM, D-230 – chỉ khi quản trị bật)

- Mở **Món ăn → món → tab Công thức**. Số ở đầu tab là lượng **đã nấu chín của 1 suất** (gam, hoặc số cái với món theo cái). Mọi nguyên liệu bên dưới cũng tính cho 1 suất.
- Đổi định lượng: bấm **−** / **+** hoặc gõ số. Nguyên liệu theo cân tăng giảm cùng tỷ lệ. Nguyên liệu đếm được (trứng, đùi…) giữ nguyên số. Số cũ gạch ngang nằm cạnh số mới.
- **Hao hụt khi nấu:** chọn **% hao** cho đồ hao đi khi nấu, **lần nở** cho đồ khô (gạo thường 2,3: 1 phần gạo ra 2,3 phần cơm).
- Chọn **Áp dụng từ ngày**, rồi **Lưu nháp**, **Gửi COO duyệt** hoặc **Áp dụng ngay** (bếp trưởng). Ngày đã phát hành kế hoạch nấu giữ số cũ.
- Món ghi **Chưa khai định lượng**: cân một suất đã nấu chín rồi nhập số cân. Lần khai đầu chỉ ghi số, không đổi nguyên liệu.
- **Bỏ bản nháp** đưa tab về công thức đang áp dụng. Các bản cũ ở mục **Lịch sử công thức** cuối tab.
- Khi đã bật, form Món ăn và tệp Excel không đổi được định lượng.

## Hàng dư và kho bảo quản (SCB-2, D-161 d, e; D-164 d, e, f)
- **Cuối ca:** nộp lại hàng dư cho **Nhân viên kho bảo quản** – nguyên liệu chưa dùng (nguyên bao chưa mở giữ lô gốc; đã mở thì kho bảo quản lập lô mới, hạn giữ ngắn) và – khi bản cài bật – **thành phẩm đã nấu** (cân kg). Kho bảo quản ghi ở màn **Kho bảo quản hôm nay** (HDSD 05 mục 15); mẻ không có dư được ghi *không có dư*.
- **Trước khi nấu:** mẻ cần nguyên liệu mà kho bảo quản đang giữ thì kho bảo quản **cấp hàng dư trước** (thành phẩm quy đổi theo hệ số chín); phiếu xuất của Kho cho mẻ giảm tương ứng (khi bật kho bảo quản).
- Bếp **xem** được màn Kho bảo quản hôm nay (hàng đang giữ, hạn giữ) để biết dùng gì trước. Lô quá hạn giữ không được cấp – kho bảo quản đề xuất hủy.
- **Tỷ lệ chín:** khi kết thúc mẻ, cân kg sơ chế đưa vào và kg sau nấu – dùng tính hệ số quy đổi thành phẩm dư và giá vốn (ở hộp Kết thúc mẻ của màn **Bếp hôm nay** – mục 4.8).
- **Giá thành mẻ (SCB-2.4):** nguyên liệu tính cả phần kho bảo quản cấp cho mẻ (theo giá lô) và **trừ** phần hàng dư / thành phẩm dư đã nộp lại kho bảo quản – mẻ chỉ chịu phần thực dùng.

## 9. Nhận hàng từ kho theo ca (XNK-1, D-218 – 23/12/2026; thay cách nhận theo mẻ ở mục 4.8 bước 3)

- **Nhận một lần cho cả ca**, không theo từng mẻ. **Nhân viên bếp và bếp trưởng đều nhận được**: màn **Bếp hôm nay** → nút **Nhận hàng cả ca** (một nút cho mọi phiếu đã ghi sổ của ca). Người thứ hai bấm sau → báo *Ca này đã được … nhận lúc …*. Nhân viên kho không nhận thay bếp.
- Số **điền sẵn theo số kho xuất**; chỉ sửa dòng cân khác. Hàng kho xuất tiếp sau lần nhận (phiếu tự thêm khi hàng vừa nhập kho, xuất thêm) → nhận riêng phần mới.
- **Chưa bấm nhận vẫn nấu được**, màn có nhắc.
- Lệch > 2 % → dòng tô màu, kho **bắt buộc xử lý** (*Kho xuất sai* – kho sửa số xuất; hoặc *Hao hụt* – kho ghi lý do). Lệch ≤ 2 % chỉ ghi nhận. Bếp không tự xử lý lệch.
- Kho **hủy phiếu đã xuất** chỉ khi bếp **chưa nhận**. Bếp đã nhận hoặc mẻ đã nấu → trả hàng dư qua **Giao dư** (mục *Hàng dư và kho bảo quản*).
- Người bấm nhận và giờ nhận được hệ thống ghi theo tài khoản, hiện ở phiếu xuất (dòng **Bếp nhận**), cột **Bếp nhận** từng dòng, và bản in phiếu xuất (HDSD 05 mục 19.8). Phiếu cũ chưa có thì hiện **–**.
- Xin xuất thêm giữ như mục 4.8 bước 7. Nếu kho tách phiếu (phần hàng tươi chưa quét), phiếu mới giữ nguyên số mẻ, lý do, người xin.

## 10. Kho xuất một lần cho cả ca – Bếp cần biết gì (KHO-FIX-2, D-222 – 25/12/2026)
- Kho quét tem và ghi sổ **một lần cho cả ca**; bếp vẫn **Nhận hàng cả ca** ở **Bếp hôm nay** như mục 9. Nhân viên bếp **không có** tab Xuất cho bếp.
- Cần thêm: **Xin xuất thêm** trên mẻ → kho lập phiếu bổ sung gắn mẻ. Kho chỉ hủy được lần xuất khi bếp **chưa nhận** và mẻ **chưa nấu**.
- **Sơ chế** (tổ sơ chế): gõ số cân sau sơ chế trên dòng + Enter. Khi quản trị bật `Prep:ScanAfterPrep`, màn Sơ chế có thêm ô quét tem hàng nhận của phiếu – quét → con trỏ tới ô cân của phiếu đó; tem của việc khác → báo lô đang ở đâu, không nhận. Mất tem: gõ số trên dòng như cũ.
- Cho phép camera trên iPhone / Android: xem **05_KHO.md mục 21.3**.
