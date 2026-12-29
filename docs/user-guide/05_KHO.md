---
screens: [hr-my, dash-exec, kpi-daily, ai-tasks, menu-menu, menu-recipe, scm-purchase, scm-po, scm-supplier, scm-supplier-material, scm-ingredient, scm-gr, scm-supplier-return, scm-issue, scm-inv-balance, scm-stockcount, prod-plan, qc-inspection, qc-supplier-issue, log-packaging-norm, scm-uom, scm-warehouse, knowledge, knowledge?folder=30, knowledge?folder=40, knowledge?folder=45, knowledge?folder=60, knowledge?folder=70, knowledge?folder=80, knowledge?folder=99, knowledge?folder=15, knowledge?folder=40-hd, knowledge?folder=80-hdsd]
roles: [OPS-WH, OPS-SCM-HEAD]
updated: 2026-12-23
---
# 05 – Kho (nhận hàng, tồn kho, lô, xuất kho, kiểm kê)

## 1. Bạn là ai

> **MH-1 (D-217 h, i, j – 23/12/2026):**
> - **Cảnh báo dưới ngưỡng an toàn:** ngưỡng = **tồn an toàn** (định mức theo kho trước, mức chung của nguyên liệu sau); chưa khai → tồn tối thiểu. Hệ thống **chỉ cảnh báo** (không soạn sẵn đề nghị), còn cảnh báo **đến khi tồn thực đạt ngưỡng**; có đơn đang về thì ghi bên cạnh (đơn trễ hẹn không tính). Hiện ở Việc kho hôm nay, Tình trạng kho, file Excel "Dưới ngưỡng an toàn".
> - **Đề nghị mua hàng:** Việc kho hôm nay › **Đề nghị mua** → **Lập đề nghị mua**: mặt hàng (chọn từ danh mục), số lượng (không điền sẵn), **ngày cần (bắt buộc)**, ghi chú – không NCC, không giá. Bảng trạng thái từng dòng: **Chờ kinh doanh → Chờ CEO duyệt → CEO đã duyệt → Đang về → Đã nhận**, hoặc **Kinh doanh từ chối / CEO từ chối** kèm lý do + số phiếu.
> - **Nhận hàng đơn gộp / tách:** đơn gộp = **1 dòng, 1 phiếu nhận** mỗi mặt hàng (ghi "Đang chờ thêm: … chưa báo NCC" cho phần chưa duyệt / chưa báo NCC – không phải nhận); đơn tách = dòng riêng nhãn **"Đơn tách – giao riêng"**, nhận riêng.

> **BIZ-2.5 – Phiếu xuất theo ca:** phát hành lệnh SX → hệ thống tạo sẵn **phiếu xuất Nháp** cho mọi lệnh của ca (số = số đã giữ chỗ, lô FEFO phân bổ sẵn), nhân viên kho nhận thông báo "Phiếu xuất ca … sẵn sàng". **Chứng từ kho › tab Xuất kho** (người có quyền Sửa xuất kho – KHO-5.0) có khối **Phiếu xuất theo ca** (ca chưa ghi sổ trong 7 ngày): quét lô / ghi sổ / hủy từng phiếu Nháp ở bảng dưới rồi bấm **Ghi sổ cả ca** một lần; người chỉ Xem không thấy các nút này. Kho xuất = kho có nhiều tồn nhất cho nguyên liệu của lệnh.


- Nhóm quyền: **Nhân viên kho** (OPS-WH – ghi sổ nhập / xuất, kiểm kê; MENU-5 D-79); **Nhân viên kho bảo quản** (OPS-KSTORE – KHO-2.1, D-164 a: giữ kho bán thành phẩm / đồ sơ chế ở nhà máy; xem tồn, lô, sổ kho, kiểm kê kho mình; nhận / giao hàng chuyển kho khi có màn Chuyển kho – KHO-2.5); **Trưởng mua hàng & kho** (OPS-SCM-HEAD) duyệt kiểm kê cấp 1. Quyền từng màn: `docs/claude/MENU5_MATRIX.md`.
- Bot: đã ngừng (D-208) – làm việc trên web (mở được trên điện thoại), tin nhận qua thông báo (mục 7).
- Việc chính: nhận hàng theo PO, ghi sổ nhập kho sau QC, theo dõi tồn theo lô (FEFO), xuất nguyên liệu cho sản xuất, chuyển kho, điều chỉnh tồn, kiểm kê, xử lý lô hết hạn, truy xuất.

**Nguyên tắc sổ kho:** tồn kho tính từ **sổ cái giao dịch**, không sửa trực tiếp. Mọi thay đổi đi qua phiếu nhập, phiếu xuất, chuyển kho, điều chỉnh, kiểm kê. Bút toán đã ghi **không sửa, không xóa** được.

## 2. Màn hình được dùng

<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->
Quyền theo ma trận D-79 (đủ 20 nhóm: `docs/claude/MENU5_MATRIX.md`).

| Menu › Mục | screen-id | OPS-WH | OPS-KSTORE | OPS-SCM-HEAD |
|---|---|---|---|---|
| Trang chủ › Trang chủ | `home` | X | X | X |
| Trang chủ › Giao việc | `wf-task` | X | X | X + Thêm |
| Trang chủ › Trợ lý | `ai-bot-tro-ly` | — | — | X |
| Phê duyệt › Phiếu kiểm kê – cấp 1 | `wf-inbox?type=scm-stockcount` | — | — | Duyệt |
| Phê duyệt › Xếp xe chưa đủ hàng | `wf-inbox?type=log-load-short` | — | — | Duyệt |
| Phê duyệt › Lệnh của agent | `wf-inbox?type=ai-agent-cmd` | Duyệt | — | Duyệt |
| Phê duyệt › Duyệt SOP | `wf-inbox?type=kb-sop` | — | — | Duyệt |
| Ban điều hành › Bảng điều hành | `dash-exec` | — | — | X |
| Ban điều hành › Hao hụt & nhà cung cấp | `dash-waste` | X | X | X + Thêm (IX) |
| Ban điều hành › Chỉ số kinh doanh | `kpi-daily` | — | — | X |
| Ban điều hành › Bản tin kho buổi sáng | `ai-ban-tin-kho` | X | — | — |
| Khách hàng & NCC › Nhà cung cấp & báo giá | `scm-supplier` | X | — | X |
| Khách hàng & NCC › Nguyên liệu | `scm-ingredient` | X | X | Q |
| Khách hàng & NCC › Bảng giá nhà cung cấp (tab của Nhà cung cấp, không lên menu) | `scm-supplier-material` | — | — | X |
| Kế hoạch kinh doanh › Món ăn | `menu-dish` | — | — | X |
| Kế hoạch kinh doanh › Thực đơn tuần | `menu-menu` | — | — | X |
| Kế hoạch kinh doanh › Đơn hàng theo ngày | `crm-order` | — | — | X |
| Kế hoạch kinh doanh › Mua hàng | `scm-purchase` | — | — | X (IX) |
| Kế hoạch kinh doanh › Kế hoạch tuần | `week-plan` | — | — | X |
| Kế hoạch kinh doanh › Đơn mua hàng (tab của Mua hàng, không lên menu) | `scm-po` | X | — | X (IX) |
| Kế hoạch kinh doanh › Công thức chế biến | `menu-recipe` | — | — | X |
| Kho › Việc kho hôm nay | `scm-today` | S (In) | X | S (In) |
| Kho › Kho bảo quản hôm nay (tab của Việc kho hôm nay, không lên menu) | `scm-kstore` | S | S | S |
| Kho › Sơ chế hôm nay (tab của Việc kho hôm nay, không lên menu) | `scm-prep` | X | — | X |
| Kho › Tình trạng kho | `scm-inv-balance` | Q (IX) | X (IX) | Q (IX) |
| Kho › Chứng từ kho | `scm-docs` | X (IX) | X (IX) | X (IX) |
| Kho › Tổng quan kho (Trưởng kho) (tab của Việc kho hôm nay, không lên menu) | `scm-wh-status` | — | — | X |
| Kho › Nhận hàng (tab của Chứng từ kho, không lên menu) | `scm-gr` | S (IX) | — | S (IX) |
| Kho › Xuất kho (tab của Chứng từ kho, không lên menu) | `scm-issue` | S (IX) | S (IX) | S (IX) |
| Kho › Chuyển kho (tab của Chứng từ kho, không lên menu) | `scm-transfer` | S (IX) | S | S (IX) |
| Kho › Kiểm kê (tab của Chứng từ kho, không lên menu) | `scm-stockcount` | S (IX) | S (IX) | S (IX) |
| Kho › Trả hàng NCC (tab của Chứng từ kho, không lên menu) | `scm-supplier-return` | S (IX) | — | S (IX) |
| Kho › Hủy hàng (tab của Chứng từ kho, không lên menu) | `scm-disposal` | S | S | S |
| Sản xuất › Kế hoạch sản xuất | `prod-plan` | X | X | X |
| Sản xuất › Sổ sản xuất | `prod-book` | X (IX) | X (IX) | X (IX) |
| Chất lượng & ATTP › Ghi ATTP hôm nay | `qc-record` | S | — | — |
| Chất lượng & ATTP › Hậu kiểm QA | `qc-review` | — | — | X |
| Chất lượng & ATTP › Sự cố nhà cung cấp | `qc-supplier-issue` | — | — | X |
| Chất lượng & ATTP › Sổ ATTP | `qc-book` | X (IX) | — | X (IX) |
| Chất lượng & ATTP › Sổ kiểm tra hàng nhập (tab của Sổ ATTP, không lên menu) | `qc-inspection` | — | — | X |
| Chất lượng & ATTP › Kiểm tra theo ca / mẻ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-checklist-result` | S | — | — |
| Chất lượng & ATTP › Nhật ký nhiệt độ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-temperature` | S | — | — |
| Danh mục & tài liệu › Danh mục | `sys-catalog` | X | — | X |
| Danh mục & tài liệu › Kho tri thức | `knowledge` | X | X | X |
| Danh mục & tài liệu › Đơn vị tính | `scm-uom` | — | — | Q |
| Danh mục & tài liệu › Kho & vị trí | `scm-warehouse` | Q | — | Q |
| Danh mục & tài liệu › Định mức bao bì | `log-packaging-norm` | X | — | X |
| Danh mục & tài liệu › Hướng dẫn sử dụng | `user-guide` | X | X | X |
| Danh mục & tài liệu › 30 Thực đơn & Công thức | `knowledge?folder=30` | — | — | X |
| Danh mục & tài liệu › 40 Kho & Truy xuất | `knowledge?folder=40` | S | — | S |
| Danh mục & tài liệu › 45 ATTP | `knowledge?folder=45` | X | — | — |
| Danh mục & tài liệu › 60 Kế toán | `knowledge?folder=60` | — | — | X |
| Danh mục & tài liệu › 70 Nhân sự | `knowledge?folder=70` | X | X | X |
| Danh mục & tài liệu › 80 Đào tạo | `knowledge?folder=80` | X | X | X |
| Danh mục & tài liệu › 99 Mẫu | `knowledge?folder=99` | X | X | X |
| Danh mục & tài liệu › 15 Họp & giao ban | `knowledge?folder=15` | X (IX) | — | S (IX) |
| Danh mục & tài liệu › 40 › Hợp đồng nhà cung cấp | `knowledge?folder=40-hd` | — | — | S (IX) |
| Danh mục & tài liệu › 80 › Hướng dẫn sử dụng | `knowledge?folder=80-hdsd` | X | X | X |
| Quản trị hệ thống › Giao xử lý câu hỏi trợ lý | `ai-tasks` | S | — | S |
<!-- MENU5:END -->

**KHO-5 (D-188, 12/12/2026): kho là MỘT nghiệp vụ – menu Quản lý Kho còn 3 mục:** **Việc kho hôm nay** (bắt đầu việc + việc dở) · **Tình trạng kho** (tên mới của Tồn kho – tra cứu tồn, lọc **Dạng hàng**: Thô · Đã sơ chế · Đã nấu) · **Chứng từ kho** (tra cứu). Kho bảo quản hôm nay, Sơ chế hôm nay và màn 5 câu hỏi cũ (nay là mục quyền **Tổng quan kho (Trưởng kho)**) **không còn trên menu** – thành tab của Việc kho hôm nay, quyền giữ nguyên; link cũ mở đúng tab. Xem mục 3.0.

*(Lịch sử)* **KHO-4 (D-185, 11/12/2026): menu Quản lý Kho còn 6 mục** – Kho hôm nay · Kho bảo quản hôm nay · Sơ chế hôm nay · Tồn kho · **Chứng từ kho** · Tình trạng kho. Nhận hàng, Xuất kho, Chuyển kho, Kiểm kê, Trả NCC, Hủy hàng thành **tab của Chứng từ kho** (quyền từng loại giữ nguyên; link cũ mở đúng tab / chi tiết) – xem mục 17.

*(Lịch sử)* **UI-6.29 (D-110): menu Kho còn 5 mục** – Nhận hàng · Xuất kho · Tồn kho · Kiểm kê · Kho & vị trí. Các mục cũ đã ẩn và mở đúng chỗ: Lô hàng & hạn dùng (`scm-lot`) → Tồn kho tab **Theo lô & hạn dùng**; Sổ kho (`scm-inv-txn`) → Tồn kho tab **Sổ kho**; Định mức tồn kho (`scm-inv-policy`) → Tồn kho tab **Định mức theo kho**; Khu bảo quản / Vị trí kệ → Kho & vị trí tab tương ứng; Giữ chỗ nguyên liệu → Xuất kho tab **Giữ chỗ nguyên liệu**; Chênh lệch tiêu hao → Giá vốn & lãi gộp tab Theo món / Bảng sản xuất ngày. Quyền ở mục cũ được gộp vào mục cha (không ai mất quyền xem). Chuyển kho / Điều chỉnh tồn chỉ còn ở Tồn kho tab đầu (`scm-transfer`, `scm-adjustment` ẩn từ MENU-4). Các mục "Chi tiết phiếu nhập / phiếu xuất / kiểm kê" cũng đã bỏ: xem dòng trong chi tiết phiếu, hoặc **Nguyên liệu › tab Đơn mua & nhận hàng** (PM-2 bỏ khung *Lọc theo nguyên liệu* trên danh sách Phiếu nhập / Phiếu xuất).

## 3. Việc trong ngày

### 3.0 Việc kho hôm nay (`scm-today`, KHO-5, D-188) – một màn, tab theo bước đi của hàng
Đầu trang: chỉ số **n việc quá giờ** · **n dòng bếp nhận lệch** (bấm → tab Xuất cho bếp) · **n người nghi không cân (7 ngày)** (Trưởng kho / COO – bấm xem danh sách); công tắc **Tự in tem khi lưu** (nhớ theo người dùng). Dưới dải tab có dòng **Người làm: …** cho biết bước đó ai làm.

| Tab | Ai thấy | Làm gì |
|---|---|---|
| **Tất cả** | Trưởng kho / COO (mở sẵn) | Bảng tổng mỗi bước: số việc còn, người làm, nút **Mở** |
| **Nhận hàng** | Nhân viên kho (mở sẵn) | Chờ nhận theo NCC → **Nhận hàng**; đã nhận còn việc: Chờ QA (chỉ xem), **Để lại – chưa giao sơ chế** → **Giao sơ chế** (chọn nhiều được). Nút đầu trang **Nhận theo số đơn / hóa đơn…** |
| **Sơ chế** | Tổ sơ chế (mở sẵn), Kho xem | Phiếu chờ cân sau sơ chế – gõ số + Enter lưu (Hoàn tác 10 giây), **Tách lỗi…**. Ẩn khi sơ chế **Tắt** |
| **Nhập kho** | Nhân viên kho | Chỉ khi sơ chế **Đầy đủ**: hàng đã cân chờ nhập → **Nhập kho** / **Cân kiểm** khi hao hụt lệch, chọn nhiều → Nhập kho n / In tem n |
| **Xuất cho bếp** | Nhân viên kho, NV kho bảo quản (mở sẵn) | Chọn **ngày + ca**; nhóm theo **mẻ** – phiếu xuất cả ca lập theo lệnh, lệnh nhiều mẻ thì mỗi mẻ hiện **phần chia theo suất** (ghi "phiếu ca chung n mẻ"), cùng số Bếp hôm nay thấy; mẻ của món không cần nguyên liệu không hiện (KBEP-1). Mỗi nguyên liệu: Cần cho mẻ · **① Kho bảo quản cấp** (nút **① Cấp cho mẻ** – NV kho bảo quản) · **② Kho xuất** (phiếu + lô gợi ý, nút **Quét lô** – NV kho) · **Bếp nhận** (lệch tô cam → **Xem lệch** mở mẻ). Chân bảng: **Ghi sổ xuất Ca n** (hộp xác nhận – ghi sổ ca không hoàn tác được) |
| **Nhận dư & hạn giữ** | NV kho bảo quản (khi có kho bảo quản) | Ô chọn Chờ nhận dư / Đang giữ / Sắp hết hạn giữ → **Cân và nhận** (số bếp khai điền sẵn), **Đề xuất hủy** |
| **Cuối ngày** | Kho, Kho bảo quản | **Kiểm nhanh cuối ngày – Kho hàng hóa** (tối đa 12 mặt hàng hệ thống chọn) → **Bắt đầu đếm / Đếm tiếp**; **Kiểm kê cuối ngày – Kho bảo quản** → **Bắt đầu đếm** |
| **Việc khác** | Người làm kho | Nhận chuyển · Kiểm kê đang đếm · Xác nhận đã hủy · Trả NCC chờ NCC nhận (cả 2 loại kho) |
| **Đã xong** | Mọi vai | Việc đã làm trong ngày: lúc · việc · kho · người làm; lọc Việc / Loại kho; bấm dòng mở chứng từ |

Chế độ sơ chế (cấu hình `Prep:Mode`): **Tắt** ẩn Sơ chế + Nhập kho · **Chỉ đo** ẩn Nhập kho (hàng vào tồn khi nhận) · **Đầy đủ** hiện đủ. Không có kho bảo quản trong phạm vi → ẩn Nhận dư & hạn giữ, cột ①.

*(Lịch sử – trước KHO-5)*

> **KHO-2.2 – Kho hôm nay (`scm-today`, trang đầu của Nhân viên kho):** đăng nhập là vào thẳng màn này. Đầu màn: số mặt hàng **dưới tồn tối thiểu**, **đơn mua đã đặt, chờ về**, **kho bảo quản đang giữ** (chỉ xem – bấm để mở Tồn kho / Đơn mua).
> - **Chuỗi 5 chặng** (bấm để xem việc cả ngày của chặng): **Hàng về** (NCC hẹn giao hôm nay – nút **Nhận hàng** mở form nhận theo NCC) · **Sơ chế** (hàng đã giao bếp: *Đang sơ chế* → quá 4 giờ (cấu hình `Prep:OverdueHours`) báo đỏ → bếp cân xong thành *Chờ nhận lại*, bấm **Nhập Kho**) · **Xuất kho** (phiếu xuất theo ca – **Soạn hàng** ghi sổ cả ca) · **Trả NCC** (phiếu NCC đã đồng ý nhận lại – **Trả hàng**) · **Cuối ngày** (**Kiểm nhanh** tối đa 12 mặt hàng hệ thống chọn sẵn: số trên sổ điền sẵn, chỉ sửa ô lệch + ghi lý do; lệch quá ngưỡng tự gửi Trưởng mua hàng & kho duyệt).
> - **Việc cần làm bây giờ**: 3 việc gấp nhất – cùng danh sách với thẻ Kho ở **Việc của tôi**.
> - **Hàng đang sơ chế không xuất được và không đưa vào kiểm kê** (vẫn nằm trong sổ cho tới khi Nhập Kho sau sơ chế). Cuối ngày có thêm **Đề xuất hủy** (§14); thẻ **Nhận lại** hàng nguyên bao từ kho bảo quản (§16) và nút **Chờ in tem** (§13) hiện ngay trên màn.

**Một ngày của Nhân viên kho (sổ tay KHO-2.6 – đã chạy thử cả ngày bằng tài khoản `uat.*`):**

| Giờ | Việc | Ở đâu · số lần bấm |
|---|---|---|
| 05:30 – 08:00 | Nhận hàng NCC: cân, ghi thiếu / thừa; hàng cần QA chờ QA kết luận | Kho hôm nay › thẻ **Nhận hàng** → **Nhận đủ – Đạt tất cả** (sửa dòng lệch) → **Lưu** · 3 bấm |
| Sau khi nhận | Hàng *Cần sơ chế*: giao bếp sơ chế → bếp cân sau → **Nhập Kho** | Mở phiếu nhập › **Giao sơ chế** (2 bấm); thẻ **Nhập Kho** khi bếp đã cân (2 bấm) |
| Khi rảnh | In tem cả loạt | **Chờ in tem** › Chọn tất cả › **In tem** · 2 bấm / lần |
| 09:30 / 15:30 | Xuất kho theo ca (đã trừ phần kho bảo quản cấp cho mẻ) | thẻ **Soạn hàng** → **Ghi sổ cả ca** · 2 bấm |
| Khi QA báo | Trả hàng NCC (điền sẵn) | thẻ **Trả hàng** (§8) |
| Khi có | Nhận lại hàng nguyên bao từ kho bảo quản | thẻ **Nhận lại** → hộp nhận (số điền sẵn) → **Nhận lại vào Kho** · 2 bấm |
| 17:00 | Kiểm nhanh Kho · đề xuất hủy · xem dưới tồn tối thiểu (yêu cầu mua không bắt buộc – Mua hàng lập phiếu mua, PM-1) | thẻ **Kiểm nhanh**; ô **dưới tồn tối thiểu** đầu màn |

Không làm: kết luận QA, đặt mua, duyệt hủy, quản lý kho bảo quản.


| Giờ | Việc | Màn |
|---|---|---|
| 00:15 | Hệ thống tự chuyển lô quá hạn → **Hết hạn** + ghi hủy tồn. **Trừ phần lô đang sơ chế** (phiếu sơ chế Nháp): giữ nguyên tồn, báo Quản lý kho + QA một lần, chờ QA kết luận (KHO-FIX-1, D-220 – mục 20) | tự động |
| Sáng | Xem cận date / dưới tồn tối thiểu (chuông, thông báo) | Tồn kho (tab Theo nguyên liệu / Theo lô) |
| Khi hàng về | **Kho hôm nay › Chờ nhận** → **Nhận hàng** (cân, nhiệt độ, lô) → **Lưu**; QA kết luận sau | `scm-today` |
| Trước giờ nấu | **Xuất kho** phần nguyên liệu đã giữ chỗ cho lệnh SX | `scm-issue` |
| Khi hàng về sau | **Giữ chỗ bổ sung** cho lệnh còn thiếu | Xuất kho › tab Giữ chỗ nguyên liệu |
| Định kỳ | **Kiểm kê** | `scm-stockcount` |
| 21:00 | Thông báo nguyên liệu cần cho ngày mai | thông báo |

## 4. Thao tác từng bước

### 4.1 Nhận hàng – ở **Kho hôm nay** – "nhận theo ngoại lệ" (KHO-3.7, D-186)
1. **Kho hôm nay › tab Chờ nhận**: mỗi NCC hẹn giao hôm nay / quá hẹn → **Nhận hàng**. Đơn khác: nút đầu trang **Nhận theo số đơn / hóa đơn…** (gõ số đơn mua hoặc số hóa đơn NCC), hoặc gõ ở ô tìm của màn. Danh sách phiếu nhận nằm ở **Chứng từ kho › tab Nhận hàng** – chỉ tra cứu, không nhận hàng ở đó.
2. Form nhận gộp mọi đơn còn mở của NCC (có từ 2 đơn thì hiện ô **Đơn mua chờ nhận (hôm nay và sắp tới)** – bỏ tick đơn không giao hôm nay). Đơn đã quá hẹn: nhãn đỏ **Quá hẹn n ngày** ở tiêu đề. Đầu form 3 ô: **Kho nhận** (chỉ kho nhận hàng NCC; kho dữ liệu thử [DEMO] không hiện), **Số hóa đơn / phiếu giao NCC**, **Nhiệt độ thùng xe** (khi có hàng mát / đông).
   - **① Hàng cân** (hàng tính theo kg / g…, hàng cần sơ chế): ô **Thực nhận** đã điền sẵn số còn phải nhận (chữ xám, *chờ xác nhận*). Cân xong, đúng số → bấm **✓ khớp** ở dòng, hoặc **Đã cân – khớp n dòng** cho mọi dòng còn chờ. Lệch → gõ số cân thật (gõ số = đã xác nhận). Cột **Chênh lệch** tự tính.
   - Dòng có nhãn đỏ **Cân thật**: hệ thống chọn ngẫu nhiên 2 dòng mỗi NCC mỗi ngày – ô để trống, **bắt buộc gõ số cân**, "Đã cân – khớp" không điền dòng này. Cố gửi theo số đặt → *Dòng Cân thật phải gõ số cân thực tế, không xác nhận theo số đặt: …* 
   - **② Hàng đóng gói** (cái / hộp / gói…): đã điền sẵn theo **số còn phải nhận** hoặc **phiếu giao NCC** (đổi ở ô "Đã điền sẵn theo"; phiếu giao NCC = tải Excel mẫu đã điền). Dòng đúng không cần làm gì. Đơn nhiều dòng thì khối gập lại – bấm **Xem / sửa**; ô **Tìm** (Enter nhảy tới ô số), **Chỉ dòng chênh lệch (n)**, **Dán cột số từ Excel…** (2 cột mã hàng hoặc tên + số thực nhận; xem trước, mã không khớp bỏ qua). Mỗi lần hiện tối đa 60 dòng – dùng ô tìm để tới dòng khác.
   - **Giao sơ chế** (dòng cần sơ chế): mặc định tích – **Lưu là hàng sang Tổ sơ chế ngay**, kể cả hàng có nhãn **Hậu kiểm ưu tiên** (QA kiểm sau, không chờ QA – KHO-6, D-192 c). Bỏ tích = để lại kho, giao sau bằng nút **Giao sơ chế** trên dòng ở tab Nhận hàng (có **Hoàn tác** 10 giây). Thông báo sau khi lưu: *Đã lập n phiếu nhập: n đã ghi sổ, n dòng đã giao Tổ sơ chế*.
   - Bản cài **chưa bật sơ chế đầy đủ** (Tắt / Chỉ đo): form nhận và Việc kho hôm nay có dòng báo *Bản cài chưa bật sơ chế đầy đủ – hàng nhận xong vào thẳng kho hàng hóa, không có bước giao Tổ sơ chế…* – hàng cần sơ chế nhập kho như hàng thường.
   - **Nhiệt độ thùng xe ở vùng nhận có điều kiện** (vd hàng mát 5–8 °C – PREP-2): hiện **một** ô **Khắc phục chung cho cả xe*** dưới ô nhiệt độ – ghi một lần (vd *Chuyển ngay tủ mát, dùng trước ca trưa*), áp cho mọi dòng hàng mát / đông theo nhiệt độ thùng xe. Dòng có **Nhiệt độ riêng** ở vùng có điều kiện thì ghi khắc phục riêng ở dòng đó (trống = dùng khắc phục chung). Thiếu khắc phục → thông báo nêu **mọi** dòng còn thiếu.
   - **Số lẻ còn sót (PREP-2):** phần còn phải nhận của dòng đơn mua ≤ max(0,001; 0,1 % số đặt) coi như **đã nhận đủ** – dòng không còn ở Chờ nhận, đơn mua chuyển **Đã nhận đủ**. Nhận thiếu chỉ lập sự cố **Giao thiếu** khi phần thiếu > 0,1 (đơn vị dòng) **và** > 0,5 % số còn phải nhận (cấu hình `Receiving:Rounding*`, `Receiving:ShortIncident*`).
   - Nút **⋯** ở dòng: Lô NCC, Hạn dùng, Số trên phiếu giao, Nhiệt độ riêng dòng, Kho nhận riêng (khi có nhiều kho), Nhận xét. Tự mở khi thiếu hạn dùng hoặc nhiệt độ vùng loại.
   - Phím: **Enter** sang ô dưới, **Ctrl + Enter** lưu. Chân form: tiến độ "n/N mặt hàng có số". Nút **Lưu n mặt hàng** khóa khi còn dòng hàng cân chờ xác nhận / số sai.
   - Hệ thống ghi lại cách nhập từng dòng (gõ / xác nhận theo đặt / cân thật) – **Tình trạng kho** theo dõi người nhận "nghi không cân" (xem mục 18).
3. **Lưu** (tùy chọn **In tem khi lưu**). Hệ thống tách mỗi đơn mua một phiếu nhập. Hàng không cần QA, nhiệt độ đạt → **nhập kho ngay**; hàng cần QA → phiếu **Chờ QC**, QA kết luận ở *Phê duyệt › Kiểm tra hàng nhập*. **Người nhận không tự kết luận QA** (kể cả khi có quyền QA) – *Người nhận hàng không tự kết luận QA – phiếu đã gửi QA*. Sau khi lưu có **Hoàn tác** 10 giây (hủy phiếu và sự cố NCC do chính lần lưu đó tự lập) – bấm xong hiện *Đã hoàn tác phiếu nhập … – hàng về Chờ nhận, tem chưa in*. Bật **In tem khi lưu** thì tem chỉ tải **sau khi hết 10 giây hoàn tác** (hoàn tác thì không in) – tránh dán tem của phiếu đã hủy.
- ⛔ Không nhận hàng NCC thẳng vào **kho bảo quản** (kho bếp): *Không nhận hàng nhà cung cấp thẳng vào kho bảo quản – chọn kho nhận hàng…*; hàng sang kho bảo quản bằng **Chuyển kho**.
- Nhận vượt tối đa 10% số đặt mỗi dòng: *… vượt số còn được nhận …*. Nhận thiếu → hỏi giao bù / đóng dòng + sự cố Giao thiếu.

### 4.2 Danh sách phiếu nhận – Chứng từ kho › tab Nhận hàng `scm-gr` (chỉ tra cứu)
- Tab: **Tất cả · Hôm nay · Chờ QA · Đang nhập – sơ chế · Đã nhập kho** (+ **Không nhập kho** = phiếu bị loại / đã hủy, khi có). Ô tìm: số phiếu, NCC, số hóa đơn NCC, số đơn mua, mặt hàng; lọc **NCC**, **Ngày nhận**. Hiện phiếu 90 ngày gần nhất.
- Cột: Số phiếu (+ số đơn mua) · NCC · Nhận lúc · Mặt hàng · Cân nhận · Nhập kho · Trạng thái. Bấm dòng → trang chi tiết phiếu (‹ n / N › để chuyển phiếu).
- Ở trang chi tiết (thao tác theo quyền):

| Nút | Khi nào | Kết quả |
|---|---|---|
| **Kiểm tra & kết luận** | Chờ QC – chỉ QA | Mở form kết luận đầy đủ (từng dòng) |
| **Ghi sổ** | Đạt / Đạt một phần / Từ chối (tự ghi sổ lỗi) | Ghi sổ tay – tạo **lô** `LO-…`, nhập kho **phần đạt**, cập nhật PO |
| **In** | Đạt / Đạt một phần / Từ chối / Đã ghi sổ | Phiếu nhập kho PDF |
| **Hủy** | Chưa ghi sổ, chưa hủy | Bắt buộc lý do |

### 4.3 Tồn kho – `scm-inv-balance` (KHO-4.6, D-187 – 4 tab: Theo mặt hàng · Theo lô · Đang nhập – sơ chế · Sổ kho)
1. **Cạnh tên màn**: nhãn **n dưới tối thiểu** (đỏ) và **n lô quá / sắp hết hạn** (cam) – bấm nhãn = lọc ngay danh sách tương ứng.
2. **Nút đầu trang**: **Kiểm kê…** (phiếu kiểm kê) · **Xuất Excel** (3 loại: danh sách đang xem · Dưới tối thiểu – gợi ý mua tới mức an toàn · Tồn theo lô) · **Tính lại tồn** (chỉ quản trị, nằm trong ⋯).
3. **Tab Theo mặt hàng** – lọc Kho · Nhóm hàng · Tình trạng (Dưới tối thiểu · Có lô quá / sắp hết hạn · Có hàng bị chặn · Hết hàng). Cột: **Mặt hàng** (nhãn *Sau sơ chế* / *Đã nấu*, dòng phụ mã · nhóm) · Kho · **Xuất được** (đỏ "bị chặn x" khi có lô quá hạn / QC không đạt / tạm giữ) · Đã giữ · Tồn thực · **Tối thiểu** (nhãn *Dưới tối thiểu* / *Sắp chạm*) · **Hạn gần nhất** (nhãn *Quá hạn* / *< 24 giờ* / *< 48 giờ* / *≤ 7 ngày*) · **Giá trị** (chỉ người có quyền xem giá NCC – Thu mua, Kế toán, Ban điều hành; NV kho, Bếp không thấy). Dòng dưới tối thiểu lên đầu.
   - Kho chưa đặt mức riêng → dùng **mức chung** của nguyên liệu (Danh mục › Nguyên liệu), trừ kho bảo quản.
   - Tick nhiều dòng → **Kiểm kê n** (phiếu kiểm kê đột xuất mọi lô của các mặt hàng) · **Yêu cầu mua n** (NV kho – thành yêu cầu Nháp chờ Mua hàng, hiện ở ô thiếu của Kế hoạch mua tuần) hoặc **Lập phiếu mua n** (Thu mua – mở Mua hàng › Lập phiếu mua) · **Xuất Excel n**. Số gợi ý = mức an toàn (hoặc tối thiểu) − xuất được, sửa được trước khi gửi.
4. **Tab Theo lô** – lọc Kho · Hạn dùng · Tem; xếp theo hạn, nhãn **Xuất trước**, lý do bị chặn. Tick lô → Chuyển kho · Đề xuất hủy · Kiểm kê · Trả NCC · In tem.
5. **Tab Đang nhập – sơ chế** – lô đã nhận nhưng chưa vào kho: *Đang sơ chế* / *Chờ QA* / *Chờ nhập kho*, "Đã chờ" (nhãn *Lâu* khi > 12 giờ).
6. **Tab Sổ kho** – mọi giao dịch 90 ngày gần nhất (mặc định 7 ngày): Lúc · Chứng từ (bấm mở phiếu) · Loại · Mặt hàng · Lô · Nhập + · Xuất − · **Người** làm.
7. **Bấm một dòng mặt hàng → trang chi tiết** (‹ n / N › theo danh sách đang lọc, phím ← →): nút **Kiểm kê** · **Yêu cầu mua** / **Lập phiếu mua**; dải số Xuất được · Đã giữ cho mẻ · Bị chặn (quá hạn) · Tồn thực · Tối thiểu (*mức chung* / *mức riêng kho*) · Đang về · Giá trị (vai xem giá); tab **Lô (FEFO)** (chọn lô → thao tác như bước 4) · **Biến động** (sổ kho của mặt hàng ở kho này) · **Đang về** (đơn mua đang mở còn chờ nhận) · **Định mức** (mức chung + **Đặt / Sửa mức riêng cho kho này** – thay tab "Định mức theo kho" cũ).

### 4.4 Chuyển kho / vị trí – nút **Chuyển kho**
> Nút này chuyển **ngay một bước** (đổi kệ / đổi kho ngay tại chỗ). Hàng đi đường giữa **Kho ↔ kho bảo quản** hoặc giữa nhà máy → dùng **phiếu chuyển 2 bước** (Xuất chuyển → Nhận) ở §16 để có số hao hụt vận chuyển.

1. **Chuyển kho** (Tồn kho tab Theo nguyên liệu, hoặc trên một lô trong hộp Tồn theo lô).
2. Chọn **Nguyên liệu***, Lô, **Từ kho*** + vị trí, **Đến kho*** + vị trí, **Số lượng chuyển***, **Lý do*** (≥ 3 ký tự) → **Chuyển kho** → xác nhận.
- *Nơi chuyển đến phải khác nơi chuyển đi*, *Không đủ tồn khả dụng của …: còn …, cần …*.

### 4.5 Điều chỉnh tồn – nút **Điều chỉnh tồn**
1. Chọn Nguyên liệu*, Lô, Kho*, Vị trí, **Số lượng điều chỉnh** (+ tăng / − giảm, khác 0), Đơn giá (khi nhập thêm), **Lý do***, Ghi chú → **Ghi điều chỉnh** → xác nhận.
2. Mặc định điều chỉnh tay **phải được duyệt** ("Phê duyệt › Phiếu điều chỉnh tồn") trước khi ghi sổ: *Đã gửi duyệt điều chỉnh tồn (yêu cầu …) – chỉ ghi sổ khi được duyệt*.

### 4.6 Lô nguyên liệu – màn Lô hàng & hạn dùng (từ KHO-4.6 tab **Theo lô** của Tồn kho là cách xem nhanh; link cũ `#/scm-lot` vẫn mở được)
- Chip lọc: **Tất cả / Còn tồn / Hết hạn trong 3 ngày / Trong 7 ngày / Trong 30 ngày**.
- Bấm một dòng → **trang chi tiết lô** (mục 4.12).
- Cột: Số lô, Nguyên liệu, NCC, Ngày nhận, HSD (đỏ nếu sắp hết), Tồn, Khả dụng, QC, Trạng thái.
- Nút trên dòng:
  - **Truy xuất** → chuỗi *Nhà cung cấp → Đơn mua → Phiếu nhập → Lô → Phiếu xuất → Lệnh SX → Mẻ (+ "truy ngược mẻ") → Nhiệt độ → Lệnh đóng gói → Đơn hàng → Đơn giao → Khách hàng*.
  - **Tạm giữ** (lô Khả dụng): bắt buộc lý do – lô tạm giữ không được gợi ý, không xuất được.
  - **Mở giữ** (lô Tạm giữ): lô trở lại khả dụng.
- **Xử lý lô hết hạn** (đầu trang): xem trước danh sách lô quá hạn (+ lô sắp hết hạn), giá trị hủy ước tính → **Chuyển hết hạn và hủy tồn N lô** → ghi chú → xác nhận. Lô đang tạm giữ được bỏ qua (xử lý riêng). **Lô đang sơ chế** được bỏ qua với lý do "Đang sơ chế (phiếu …) – giữ tồn, chờ QA kết luận"; lô sơ chế một phần chỉ hủy phần chưa giao (mục 20).

### 4.7 Giữ chỗ nguyên liệu – Xuất kho › tab **Giữ chỗ nguyên liệu** (nhân viên kho bấm được **Giữ chỗ bổ sung**)
1. Khối **Giữ chỗ theo kế hoạch sản xuất**: bấm nút kế hoạch (`KS-…` · ngày) → bảng giữ chỗ mọi lệnh (Cần, Đang giữ, **Chưa giữ được**, trạng thái); bấm số lệnh để mở lệnh.
2. Nút **Lệnh SX** trên dòng → hộp giữ chỗ của lệnh:
   - **Giữ chỗ bổ sung** (khi còn thiếu và hàng đã về) → giữ thêm từ tồn khả dụng.
   - **Xuất kho cho lệnh** → mở hộp xuất kho (4.8).

### 4.8 Xuất nguyên liệu cho sản xuất – `scm-issue`
> **XK-1 (D-195, 14/12/2026): mọi lần hàng ra khỏi kho đều có phiếu xuất.** Ngoài phiếu theo ca, có 2 loại phiếu tay: **Bổ sung cho bếp** (gắn mẻ; bếp xin hoặc kho tự lập) và **Khác** (mẫu QC, hủy mẫu, xuất nội bộ… – **lý do bắt buộc**). Lập ở: nút **Xuất cho bếp…** trên dòng đã nhập kho (Việc kho hôm nay › Nhập kho – hàng sơ chế vừa nhập, bếp cần ngay); nút đầu trang **+ Lập phiếu xuất** (Việc kho hôm nay › Xuất cho bếp, Chứng từ kho › Xuất kho); **Tình trạng kho** chọn dòng / lô → **Xuất kho n** (điền sẵn kho, lô, số khả dụng; cùng một kho, bỏ lô bị chặn). Form: loại phiếu · kho (NV kho bảo quản mặc định kho của mình) · mẻ (phiếu Bổ sung) · dòng nguyên liệu + số lượng + **lô** (mặc định *Tự chọn theo hạn dùng gần nhất*; lô Tạm giữ / hết hạn chỉ hiện số, không chọn được) · lý do → **Lưu nháp** hoặc **Lưu & ghi sổ** (có quyền In thì hỏi **In phiếu** ngay). Xuất bổ sung vượt định mức mẻ quá 5 % → bắt lý do, phiếu gắn nhãn **Vượt định mức**.
>
> **Bếp xin xuất thêm:** khối **Bếp xin xuất thêm** ở Việc kho hôm nay › Xuất cho bếp (và thẻ ở Việc của tôi – quá 30 phút thành Gấp): **Lập phiếu xuất** (mở form điền sẵn mẻ, kho, dòng – chọn lô rồi **Lưu & ghi sổ**) hoặc **Không xuất** (ghi lý do – bếp thấy ngay). Phiếu bếp xin chưa chọn lô không ghi sổ thẳng ở danh sách. Khối **Phiếu xuất bổ sung / khác hôm nay** liệt kê phiếu đã lập trong ngày.
>
> **Chứng từ kho › Xuất kho:** lọc **Nguồn** (Theo ca · Bổ sung · Khác · Bao bì) và **Định mức** (Vượt định mức). **Chứng từ kho › Nhập kho** (tên mới của tab Nhận hàng): gồm phiếu nhận NCC và mọi lần ghi tăng tồn khác – **Sau sơ chế**, **Nhận dư** (bếp giao dư), **Trả về kho**, **Chuyển kho đến**; lọc **Nguồn**, bấm dòng xem các dòng nhập.

**Cách 1 – theo lệnh đã giữ chỗ**
1. Khối **Lệnh sản xuất đã giữ chỗ – chờ xuất kho**: bấm nút lệnh (`LS-…` · món).
2. Hộp **Xuất kho cho lệnh …**: chọn **Kho xuất***, Ghi chú; bảng nguyên liệu + **Số lượng xuất** (mặc định = đang giữ).
3. **Gợi ý lô** → mỗi dòng hiện lô nên xuất (theo hạn dùng gần nhất / nhập trước xuất trước), số thiếu, số lô bị chặn.
4. **Tạo phiếu xuất** → phiếu **Nháp**; hộp hỏi **Ghi sổ xuất kho ngay?** → **Ghi sổ xuất kho** (tồn bị trừ theo từng lô, không sửa được).
5. **Xuất theo định mức của mẻ** (nếu lệnh có mẻ Kế hoạch / Đang nấu): bấm nút mẻ → phiếu xuất nháp theo định mức × số phần của mẻ.

**Cách 2 – phiếu xuất tay:** **Tạo phiếu xuất** → chọn kho, thêm dòng (nguyên liệu, số lượng) → Gợi ý lô → Tạo phiếu xuất.

**Trên danh sách phiếu xuất:** **Ghi sổ** (Nháp), **Hủy** (Nháp; hoặc Đã xuất – ghi bút toán đảo, tồn trở lại; bắt buộc lý do), **In** (Đã xuất).
- Không chọn lô bằng tay – hệ thống tự phân bổ. *Cảnh báo: còn lô … nên xuất trước lô …*.

### 4.9 Kiểm kê – `scm-stockcount`
1. **Tạo phiếu kiểm kê** → **Kho kiểm kê***, Loại (Đột xuất / Hằng ngày / Hằng tuần / Hằng tháng), Ngày kiểm kê, Người phụ trách, Chỉ kiểm một nguyên liệu (tùy chọn), Ghi chú → **Tạo phiếu**. Hệ thống lấy mọi nguyên liệu + lô đang có tồn làm dòng và mở hộp kiểm đếm.
2. Hộp **Kiểm đếm – phiếu …**: mỗi dòng Nguyên liệu, Lô (HSD), **Tồn hệ thống**, **Số đếm thực tế**, Chênh lệch (đỏ nếu vượt ngưỡng), **Lý do chênh lệch** (bắt buộc khi lệch).
3. **Lưu số đếm** (phải lưu trước khi gửi duyệt / ghi sổ).
4. Nếu có dòng lệch **> 2%** → **Gửi duyệt** (2 cấp: Quản lý kho → Kế toán). Chờ duyệt xong mới ghi sổ.
5. **Ghi sổ** → mỗi dòng lệch tạo một bút toán điều chỉnh; tồn = số đếm. Không hoàn tác.
6. **In** biên bản kiểm kê bất kỳ lúc nào.
- **Danh sách (DMTC-4.8):** tab **Tất cả · Đang kiểm** (phiếu Nháp / Đang kiểm – còn phải đếm) **· Chờ duyệt chênh lệch**; lọc **Trạng thái · Kho · Loại · Phụ trách** (có "Chưa giao người"); ô tìm số phiếu, kho, người phụ trách.
- Nút trên từng dòng: **Kiểm đếm** (Nháp / Đang kiểm), **Ghi sổ** (đã duyệt), "Chờ duyệt →" (đang chờ), **In**.
- Bấm dòng → chi tiết phiếu; **‹ n / N ›** chuyển phiếu kế trong danh sách đang lọc, **Danh sách** quay về đúng tab / bộ lọc.

### 4.10 Chênh lệch tiêu hao (mục menu đã ẩn – xem ở Giá vốn & lãi gộp tab Theo món, Bảng sản xuất ngày)
Màn cũ (link `#/scm-consumption-var` mở Giá vốn & lãi gộp): chọn khoảng ngày, tick **Chỉ dòng vượt ngưỡng cảnh báo** (> 5%) → **Tải lại**. Số liệu sinh khi **đóng lệnh sản xuất**.

### 4.11 Kho & vị trí – `scm-warehouse` (3 tab: Kho · Khu bảo quản · Vị trí kệ)
Tab **Kho**: nút **Sơ đồ** trên dòng kho → các khu bảo quản (ngưỡng nhiệt độ) và vị trí trong khu. Tab **Khu bảo quản** (nhiệt độ tối thiểu / tối đa), tab **Vị trí kệ** (thêm / sửa, nút **In QR vị trí kho**).

### 4.12 Trang chi tiết – phiếu nhập, lô (UI-6)
Bấm một dòng ở **Nhận hàng** hoặc tab **Theo lô & hạn dùng** → **trang chi tiết toàn màn** (đường dẫn riêng; Ctrl + bấm / chuột giữa → tab mới; **← Danh sách** giữ bộ lọc, trang, vị trí cuộn). Quyền xem = quyền xem màn danh sách; nút phần đầu là đúng các nút trên dòng, hiện theo trạng thái / quyền.
- **Phiếu nhập:** phần đầu số phiếu + trạng thái + nhãn kết luận QC, NCC, kho, ngày nhận, PO (bấm mở trang đơn mua); tiến trình **Chờ QC → QC kết luận (Đạt / Đạt một phần / Từ chối) → Đã ghi sổ** (Hủy = đỏ). Nút **Ghi sổ nhập kho**, **Mở phiếu QC** (khi Chờ QC), **In phiếu**; ⋯ **Hủy phiếu nhập**. 4 thẻ: Số dòng (số lô đã tạo) · Dòng bị loại · **Lệch nhiệt độ** (vùng có điều kiện / loại / thiếu số đo) · Giá trị đạt (giá trị nhận). Tab: Tổng quan (thông tin + dòng + **lô đã tạo** – bấm số lô mở trang lô) · Dòng & QC (nhiệt độ, lô NCC, HSD, kết quả, "Dùng trước") · Kiểm tra cảm quan · Tài liệu · Lịch sử.
- **Lô:** phần đầu số lô + trạng thái + QC + nhãn hạn (Đã hết hạn / Còn N ngày), nguyên liệu (bấm mở hồ sơ nguyên liệu), NCC, ngày nhận, HSD; khung vàng **Không xuất được** + lý do khi lô bị chặn. Nút **Truy xuất** (hộp truy xuất như ở danh sách), **Tạm giữ** / **Mở tạm giữ** (chỉ người có quyền Duyệt "Giữ / thả lô"). 4 thẻ: Tồn thực · Khả dụng (đã giữ) · Đã xuất (số nhập) · Hạn dùng còn bao nhiêu ngày. Tab: Tổng quan (nguồn: phiếu nhập, đơn mua, NSX, đơn giá nhập, số nhận / đạt; tồn theo kho; giao dịch gần nhất) · Giao dịch kho · **Truy xuất** (chuỗi NCC → … → khách hàng ngay trên trang) · Chứng từ liên quan · Lịch sử.

### 4.13 Tem lô QR – in tem, quét khi xuất / kiểm kê / chuyển kho (LOT-TAG-1, D-152 c–g)
Mỗi lô có **một mã** (số lô `LO-…`, in cả bằng chữ dưới QR); mọi kiện của lô dán cùng một tem. QR chứa đường dẫn `<địa chỉ web>/l/<mã lô>` – quét bằng điện thoại mở thẳng **trang chi tiết lô**.

**In tem** (cần quyền **In** ở Lô / Nhận hàng / Tồn kho):
1. **KHO-2.3:** nhận hàng / nhập Kho sau sơ chế **không còn hỏi in ngay** – lô mới vào màn **Chờ in tem** (mục 13), in loạt khi rảnh.
2. Hoặc: trang phiếu nhập → **In tem lô**; trang lô → **In tem**; tab **Theo lô & hạn dùng** → nút **In tem** trên dòng (in lại khi tem mất / rách).
3. Hộp **In tem lô**: mỗi lô một dòng, ô **Số tem (số kiện)** (mặc định 1, tối đa 500 tem / lần) → **Tải PDF tem** → mở PDF, in bằng máy in tem nhiệt khổ **50 × 30 mm**.
4. Trên tem: QR (≥ 15 mm) + mã lô, tên + mã nguyên liệu, NCC, ngày nhận, **HSD chữ lớn**, khối lượng / kiện (số đạt ÷ số kiện), khung màu theo vùng bảo quản (**Mát** xanh · **Đông** tím · **Khô** cam), kệ (nếu lô đã cất vào vị trí), **ƯU TIÊN DÙNG TRƯỚC** (lô nhận có điều kiện), "Kiện k/n".
   **LOTX-1:** khối lượng in dạng **"~x kg / kiện (lúc nhập)"** – số lúc nhập, không phải số còn lại. Lần in đầu với ≥ 2 tem, hệ thống ghi nhớ cỡ kiện của lô (để biết bao nào đã mở).
5. **Tem bao dở (LOTX-1):** xuất xong còn bao đã mở (tồn của lô không chia hết cỡ kiện) → hệ thống mời **In tem bao dở**: 1 tem, **cùng mã lô / QR**, ghi **"BAO DỞ – mở ngày dd/mm"**, không ghi kg – bấm **In tem** (hộp thoại in, chọn máy in tem) hoặc **Tải PDF** (lưu tệp rồi in sau); **Xem tem** để xem trước. Dán lên bao dở, **để bao dở phía trước, lô mới xếp phía sau / bên dưới**. Lần xuất sau gợi ý **"Lấy bao dở trước"** – trừ khi bao dở hạn dùng muộn hơn lô hạn sớm nhất quá ngưỡng hỏi lý do (mặc định khô 30 ngày, tươi 1 ngày – quản trị đổi trong cấu hình).

**Quét tem khi xuất kho** (`scm-issue`, quyền **Sửa** phiếu xuất) – **LOTX-1 (D-197): quét = ghi nhận lô thực lấy**, lô gợi ý theo hạn dùng chỉ là gợi ý:
1. Phiếu **Nháp** → nút **Quét lô** → hộp **Quét tem lô – phiếu …**; ô quét luôn sẵn con trỏ – bấm cò máy quét (hoặc gõ mã lô + Enter).
2. Đúng lô gợi ý → dòng **Đã quét**. Quét lại kiện khác cùng lô → "đã xác nhận trước đó".
2b. **Lấy từ 2 lô:** nhập ô **Số lấy từ lô này** (số cân / đếm) rồi quét tem → dòng **tự tách**: phần vừa quét ghi lô đó, phần còn lại chờ quét lô khác (vd 70 kg = 50 kg lô A + 20 kg lô B). Để trống = lấy cả phần còn lại của dòng.
3. Lô khác lô gợi ý: **chỉ hỏi lý do khi lệch hạn vượt ngưỡng** – hàng khô lệch **> 30 ngày**, hàng tươi / sơ chế / mát / đông lệch **≥ 1 ngày** (cấu hình `Issue:FefoToleranceDaysDry` / `FefoToleranceDaysFresh`); trong ngưỡng thì đổi lô luôn, không hỏi. Vượt ngưỡng → khung vàng *"Lô X hạn dd/MM đang ở <kệ / kho> – nên xuất trước"* → chọn **Lô gợi ý hỏng / hư bao bì**, **Không tìm thấy lô gợi ý**, **Lý do khác** (ghi rõ) – hoặc **Quét lại lô đúng**. Chọn lý do → dòng đổi sang lô vừa quét, nhãn **Lệch FEFO: <lý do>** (lô quét không đủ → tách dòng, phần còn lại chờ quét).
4. Bị chặn ngay: lô **hết hạn / tạm giữ / QC không đạt**, lô **khác nguyên liệu** trên phiếu ("lấy nhầm hàng?"), mã không tồn tại.
5. **Ghi sổ xuất kho** ngay trong hộp. **Hàng tươi / sơ chế / mát / đông bắt buộc quét** (`Issue:RequireScanFresh`, truy xuất ATTP): phiếu chỉ còn dòng tươi chưa quét → báo, chưa ghi sổ; phiếu lẫn → dòng tươi chưa quét tách sang **phiếu Nháp mới** (cùng ca / lệnh) để quét sau, phần còn lại ghi sổ. **Hàng khô không quét** vẫn ghi sổ – trừ theo lô gợi ý, sổ kho ghi **"trừ tự động"** (nhãn *Trừ tự động* trên dòng). **Ghi sổ xuất Ca n** cũng vậy: báo các dòng hàng tươi *chờ quét tem*, ghi sổ phần còn lại. Lập phiếu bằng **Lưu & ghi sổ** khi có hàng tươi → mở thẳng hộp quét. Đầu màn Xuất kho đầu màn Xuất kho có dòng thống kê 30 ngày: số dòng đã quét / chưa xác nhận / lệch FEFO.
6. Soạn hàng bằng **điện thoại**: mở hộp Quét lô của phiếu (máy nhớ phiếu đang quét 2 giờ) → dùng camera quét QR trên kiện → trang lô có nút **Quét vào phiếu PX-…** → bấm để xác nhận.

**Quét khi kiểm kê** (hộp **Kiểm đếm**): ô quét ở đầu hộp – quét tem → nhảy tới dòng của lô, tô xanh "đã thấy", con trỏ ở ô **Số đếm thực tế** (Enter → quay lại ô quét). Dòng dưới ô quét: *Đã thấy x / y lô · chưa thấy: …* (lô chưa thấy = thiếu / để sai chỗ). Lô không có trong phiếu → báo "hàng thừa" để ghi chú khi xử lý chênh lệch.

**Quét khi chuyển kho** (hộp **Chuyển kho / vị trí**): quét tem → tự điền nguyên liệu, lô, kho + vị trí đang chứa lô; chỉ còn nhập số lượng, nơi đến, lý do.

## 5. Trạng thái

| Chứng từ | Luồng |
|---|---|
| Phiếu nhập | Chờ QC → Đạt / Đạt một phần / Từ chối → Đã ghi sổ; Hủy |
| Lô | Khả dụng ↔ Tạm giữ → Hết hạn / Đã dùng hết; QC: Đạt / Tạm giữ / Từ chối |
| Giữ chỗ | Đã giữ → Đã xuất một phần → Đã xuất → Đã giải phóng |
| Phiếu xuất | Nháp → Đã xuất; Hủy |
| Phiếu kiểm kê | Nháp → Đang kiểm → Chờ duyệt → Đã ghi sổ |

## 6. Lỗi / cảnh báo thường gặp
- *Lô … không thuộc nguyên liệu nào trên phiếu – lấy nhầm hàng?* (quét tem): kiện đang cầm không phải nguyên liệu của phiếu xuất – lấy lại đúng hàng.
- *Lô … hạn dd/MM đang ở … – nên xuất trước* (quét tem): chọn lý do hoặc lấy đúng lô gợi ý.
- *Số tem mỗi lần in từ 1 đến 500*: chia nhiều lần in.

| Thông báo | Cách xử lý |
|---|---|
| Chỉ nhận hàng theo PO Đã duyệt / Đã gửi NCC / Nhận một phần | PO chưa duyệt – chờ duyệt |
| Nhập số nhận cho ít nhất một dòng / Đơn mua này không còn dòng nào chờ nhận | Kiểm số nhận |
| {nguyên liệu}: ngày sản xuất sau hạn dùng | Sửa hạn dùng |
| Không đủ tồn khả dụng của …: còn …, cần … | Giảm số xuất / chờ hàng về / giữ chỗ bổ sung |
| Đơn vị tính khác đơn vị của tồn kho hiện có (…) | Dùng đúng đơn vị tồn kho |
| Chỉ tạm giữ lô đang khả dụng / Chỉ mở lô đang tạm giữ | Kiểm trạng thái lô |
| Mẻ … đã có phiếu xuất … – xuất thêm qua MaterialIssue/Create hoặc hủy phiếu cũ | Dùng **Tạo phiếu xuất** theo lệnh |
| Lệnh này không còn nguyên liệu đang giữ chỗ để xuất | Đã xuất đủ / chưa giữ chỗ → Giữ chỗ bổ sung |
| Dòng … lệch … – phải ghi lý do chênh lệch | Nhập lý do |
| Chênh lệch kiểm kê …% vượt ngưỡng 2% – gửi duyệt … | Bấm Gửi duyệt |
| Phiếu kiểm kê đang chờ duyệt – chưa ghi sổ được | Chờ duyệt |
| Phiếu kiểm kê không có dòng lệch > 2% – không cần duyệt, ghi sổ trực tiếp | Bấm Ghi sổ |
| Tồn kho được tính từ sổ cái – không thêm / sửa / xóa trực tiếp | Dùng điều chỉnh / kiểm kê |
| Phải thỏa Tồn tối thiểu ≤ Tồn an toàn ≤ Điểm đặt hàng ≤ Tồn tối đa | Sửa chính sách tồn |

## 7. Trên điện thoại (bot Telegram đã ngừng từ 21/12/2026 – D-208)

- Mở web trên điện thoại (giao diện co giãn): việc hôm nay ở **Trang chủ** và **Việc của tôi**; thao tác làm trên các màn ở mục 2 – 4.
- Tồn dưới mức, cận date, nguyên liệu ngày mai, PO sắp về / trễ, hàng về hôm nay: xem trên các màn ở mục 2.
- Mã QR in trước đây để mở bot (kệ / vị trí, dây chuyền, xe, phiếu in) không còn mở bot – tra trên web bằng ô tìm kiếm đầu trang hoặc màn tương ứng. QR chấm công (trang `/cc`) và tem lô vẫn dùng.
- Thông báo (qua thông báo web (`00_CHUNG.md` mục **Thông báo sau khi bỏ bot**)): dưới tồn tối thiểu, lô cận / hết hạn, 21:00 nguyên liệu cho ngày mai, 🔴 QC đầu vào không đạt, IoT nhiệt độ kho ngoài ngưỡng.

## 8. Trả hàng NCC (ACC-5, D-131 i) – `scm-supplier-return`

Trả lại NCC hàng **đã nhập kho** bị hỏng, sai quy cách, gần / quá hạn hoặc giao thừa. Hàng bị loại ngay lúc nhận thì ghi số loại ở phiếu nhận, không lập phiếu trả.

1. **Nhân viên kho** (Kho › Trả hàng NCC) → **Lập phiếu trả** → tìm lô (mã lô, nguyên liệu, NCC, số phiếu nhận) → chọn lô → nhập **Số trả** (không vượt tồn còn trả được) + **Lý do** (Hàng hỏng / biến chất · Sai quy cách · Gần / quá hạn dùng · Giao thừa) + ghi chú → **Lập phiếu trả**. Lô chuyển **Tạm giữ** (không xuất cho sản xuất), hệ thống thông báo Mua hàng.
2. **Mua hàng** hỏi NCC → mở phiếu → **NCC đồng ý** hoặc **NCC không nhận** (ghi lý do – lô bỏ tạm giữ).
3. NCC đến nhận hàng → **Nhân viên kho** mở phiếu → **Ghi sổ – NCC đã nhận hàng** → tồn kho giảm (sổ kho "Trả lại", giá lô). Kế toán thấy chứng từ **Trả lại hàng mua**.
4. Chưa ghi sổ thì **Hủy phiếu** được (lý do bắt buộc) – lô bỏ tạm giữ.

- Số phiếu dạng **TH-yyMMdd-xxxx**; trạng thái: Chờ NCC xác nhận → NCC đồng ý – chờ giao trả → Đã trả – đã ghi sổ (hoặc NCC không nhận / Đã hủy). Phiếu hiện cả ở Chất lượng › Sự cố NCC (loại "Trả hàng NCC") nhưng chỉ đổi trạng thái ở màn này.
- Ảnh hàng lỗi / biên bản: tải lên ở mục **Ảnh hàng lỗi / biên bản** trong chi tiết phiếu (Nhân viên kho, Mua hàng đều làm được).
- Mở nhanh: nút **Trả hàng NCC** ở trang chi tiết phiếu nhận (đã ghi sổ) hoặc trang lô → hộp lập phiếu đã lọc sẵn phiếu / lô đó.
- Mua hàng bấm **✅ NCC đồng ý / ⛔ NCC không nhận** trên phiếu trả ở web (không nhận → nhập lý do). Nút trên tin bot đã bỏ (D-208).
- Lỗi thường gặp: "Số trả vượt tồn còn trả được của lô: tối đa …" (trừ phần đang chờ trả ở phiếu khác) · "Lô này không gắn nhà cung cấp" · "Kỳ kế toán tháng … đã khóa".

## 9. Phiếu xuất bao bì tự lập (ACC-6, D-131 j)

- Khi Bếp ghi kết quả đóng gói, hệ thống lập **phiếu xuất Nháp "Xuất bao bì"** theo ca = suất đạt × định mức (Đóng gói & Giao hàng › Định mức bao bì). Phiếu nằm ở **Kho › Xuất kho**, ghi chú "Xuất bao bì <buổi> ca … ngày … – … suất đạt × định mức".
- Nhân viên kho kiểm, **sửa số** nếu dùng thực tế khác, rồi Ghi sổ; không làm gì thì **23:30** job tự ghi sổ phiếu của ca đã hết giờ (lỗi thì thông báo Nhân viên kho).
- Vật tư thiếu tồn không đưa vào phiếu, hệ thống thông báo Mua hàng để đưa phần thiếu vào phiếu mua (nút 🛒 Tạo yêu cầu mua trên tin bot đã bỏ – D-208).

## 10. Nhận hàng theo nhà cung cấp (UI-6.50, D-132 → KHO-3.6 → KHO-3.7)

Làm theo **mục 4.1** (Kho hôm nay › Chờ nhận → Nhận hàng). Form gộp mọi đơn còn mở của NCC; mỗi đơn mua một phiếu nhập (đơn cũ trước).
- **Điện thoại:** dòng hiện dạng thẻ. Web không dùng camera.
- **QR trên đơn mua in:** Mua hàng in đơn (PDF – "In đơn (PDF, có QR)") gửi NCC in kèm khi giao. Nhận hàng làm trên web (mục 4.1, cùng các chặn: dòng Cân thật, kho bảo quản, người nhận không tự kết luận QA). Đường quét QR mở bot nhận hàng đã bỏ (D-208).
- Nút **Phiếu giao NCC (Excel)** ở trang đơn mua: tải mẫu để thu mua gửi NCC.

## 11. Sơ chế hôm nay (SCB-1.4, D-161 c) – `scm-prep`

Chỉ có khi bản cài bật sơ chế (cấu hình **Chỉ đo** hoặc **Đầy đủ**); tắt thì màn báo "Chưa bật sơ chế". Dùng trên máy tính bảng ở khu sơ chế.

1. **Kho giao:** trên phiếu nhận đã nhập kho bấm **Giao sơ chế** (nguyên liệu thô có đánh dấu Cần sơ chế và đã có mã dạng sơ chế). Hàng cùng nguyên liệu, cùng kho, cùng ngày gom vào **một phiếu sơ chế SC-YYMMDD-NNNN**, mỗi nhà cung cấp / lô một dòng.
   - **Hàng tồn đầu kỳ** (nạp khi bắt đầu dùng phần mềm): hàng thô cần sơ chế nằm ở **Việc kho hôm nay › Nhận hàng**, nhóm **Đã nhận – còn việc**, ghi "Tồn đầu kỳ" → bấm **Giao sơ chế**. Lô đã hết hạn không giao được.
2. **Bếp cân:** mở **Kho › Sơ chế hôm nay** → chip **Chờ cân sau** → chọn thẻ nguyên liệu (cột phải **Còn chờ**). Bảng trên thẻ là số kho đã cân theo NCC · lô. Gõ **một số** khối lượng sau sơ chế vào ô lớn (gõ "34,5" hoặc "34.5").
3. Hệ thống hiện ngay **hao hụt %** = (trước − sau) ÷ trước, so với **TB 30 ngày** của nguyên liệu (lệch quá ngưỡng thì tô đỏ), **phần hao hụt chia cho từng NCC theo tỷ lệ khối lượng** và **giá trị chuyển nguyên** (tiền mua ÷ kg sau = đơn giá dạng sơ chế).
4. **Đo đối chứng** (phiếu có từ 2 NCC): tick ô → nhập số sau riêng từng NCC / lô (khi sơ chế tách riêng để so NCC).
5. Bấm **Nhập kho … (sơ chế)**:
   - Chế độ **Đầy đủ**: xuất các lô thô, nhập **một lô dạng sơ chế** (số lô `…-SC-NN`, hạn giữ theo mã sơ chế), **giữ nguyên tổng tiền**; hệ thống hỏi **In tem lô** – dán tem lên thùng hàng sơ chế.
   - Chế độ **Chỉ đo**: nút là **Ghi số** – chỉ lưu số và hao hụt, **tồn kho không đổi**.
6. Chip **Đã nhập kho** (Chỉ đo: **Đã ghi số**) – phiếu trong ngày: trước → sau, lô, hao hụt %, nút **Tem** in lại tem. Chip **Thiếu số cân** – phiếu ngày trước chưa cân, cân và nhập kho như trên.
- **Hủy phiếu** (chỉ phiếu chờ cân, bắt buộc lý do): dòng phiếu nhận trở lại chưa giao, kho bấm Giao sơ chế lại được.
- Phiếu đã nhập kho không sửa được; bấm Nhập kho 2 lần không nhập trùng.
- Quyền: Nhân viên kho, Bếp, Trưởng bộ phận Mua hàng – Thêm / Sửa / In; Mua hàng, QA, Ban điều hành – Xem.

**Bổ sung SCB-1.4b (D-162):**
- **Quét tem lô để giao sơ chế:** ô **Quét tem lô hàng thô** đầu màn – quét tem QR của lô thô (hoặc gõ mã lô, Enter). Hệ thống tự điền nguyên liệu, NCC, lô, số kg tồn của lô và thêm vào phiếu sơ chế Nháp hôm nay của nguyên liệu (cùng kho) – chưa có thì lập phiếu mới. Lô đã nằm trong phiếu sơ chế khác, lô không phải hàng thô cần sơ chế, lô hết tồn → báo lỗi ngay dưới ô quét. Vẫn giao được bằng nút **Giao sơ chế** trên phiếu nhận như cũ.
- **Đo đối chứng tự lên lịch:** nguyên liệu có từ 2 NCC giao trong 30 ngày, mỗi tuần hệ thống chọn `Waste:ControlDaysPerWeek` ngày (mặc định 1, Thứ 2 – Thứ 7, cố định theo nguyên liệu × tuần). Ngày đó màn báo từ sáng **"Hôm nay đo đối chứng: Gà ta – sơ chế riêng NCC A / NCC B"**, thẻ phiếu có khung cam và ô **Đo đối chứng** được tick sẵn. Muốn nhập kho mà không cân riêng → hệ thống hỏi **lý do bỏ qua** (bắt buộc), lý do hiện cạnh tên nguyên liệu trên khung báo. Đã đo xong → ✓ đã đo.
- Vì sao: phiếu gộp nhiều NCC chia hao hụt theo khối lượng nên mọi NCC cùng một % – **chỉ phiếu 1 NCC hoặc phiếu đo đối chứng mới dùng để so NCC** trên màn Hao hụt & nhà cung cấp.

**Bật sơ chế từng bước (SCB-1.6 – đã chạy thử 07/12/2026):**
- **Bước 1 – Chỉ đo (1–2 tuần):** quản trị đặt chế độ **Chỉ đo**. Kho vẫn bấm Giao sơ chế / quét tem, bếp vẫn cân số sau, nút là **Ghi số**: màn Hao hụt & nhà cung cấp có số ngay nhưng **tồn kho, giá vốn không đổi** (hàng xuất sản xuất vẫn là mã thô). Dùng để tập thói quen cân và lấy TB hao hụt 30 ngày.
- **Bước 2 – Đầy đủ:** đổi sang **Đầy đủ**. Từ phiếu sơ chế kế tiếp: lô thô về 0, lô dạng sơ chế tăng đúng số cân sau, **đơn giá lô sơ chế = tiền mua ÷ kg sau** (tổng tiền không đổi). Ví dụ chạy thử: gà 37 kg (Quốc Khánh 25 kg × 64.000 + Sơn Lâm 12 kg × 48.000 = 2.176.000 ₫) → cân sau 30,7 kg → lô sơ chế 30,7 kg × 70.879 ₫ = 2.176.000 ₫, hao hụt 17 % chia 4,3 kg / 2 kg theo khối lượng.
- Lô thô **đã ghi số ở chế độ Chỉ đo** không quét / giao sơ chế lại được (tránh đo hai lần) – sau khi bật Đầy đủ, lô đó dùng như hàng thô (xuất sản xuất mã thô).
- **Tắt** (về **Tắt**): màn Sơ chế hôm nay báo "Chưa bật sơ chế", phiếu nhận không còn nút Giao sơ chế, luồng nhận → xuất sản xuất chạy như cũ; phiếu và số đo cũ vẫn giữ trên màn Hao hụt.
- Chạy thử trên máy UAT: `tools/uat/start-uat.ps1 -PrepMode MEASURE` (hoặc `FULL`, `OFF`).

**Đầy đủ là chế độ vận hành chuẩn (KHO-6, D-192 – từ 13/12/2026):** cấu hình gốc `Prep:Mode = FULL` (trống tham số `-PrepMode` = Đầy đủ). Luồng hằng ngày:
1. **Nhân viên kho** nhận hàng (mục 4.1) – hàng cần sơ chế tự giao Tổ sơ chế khi Lưu (hàng thường nhập kho ngay). Trong kho: hàng đã nhận chưa sơ chế = **Đang nhập – sơ chế** (Tồn kho › tab riêng), **chưa xuất được cho bếp**.
2. **Tổ sơ chế** (Việc kho hôm nay › tab **Sơ chế**): gõ số **cân sau** trên dòng → Enter / **Ghi**; hàng lỗi của NCC → **Tách lỗi…** (số kg + lý do → sự cố NCC, không tính vào hao hụt). Tổ sơ chế **không có nút Nhập kho**.
3. **Nhân viên kho khác người cân** (tab **Nhập kho**): **Nhập kho** trên dòng hoặc chọn nhiều → **Nhập kho n**; hao hụt lệch → hộp **Cân kiểm** trước khi nhập (PREP-2 – mốc so: **trung bình 30 ngày** của nguyên liệu, lệch > 5 điểm; chưa có lịch sử → **hao hụt định mức** của nguyên liệu, lệch > 5 điểm; chưa cài định mức → hao hụt > **25 %** – cấu hình `Prep:NoHistoryMaxWastePercent`). Cột **Cần chú ý** và hộp cân kiểm ghi rõ mốc, vd *Hao hụt lệch định mức 25 % – cân kiểm*. Người vừa cân tự nhập kho → *Người cân sau không được tự nhập kho phiếu … – nhờ người khác nhập kho*. Nhập xong: lô dạng sơ chế khả dụng, in tem (tự in nếu bật), **Xuất cho bếp** lấy được.
- **Lô thô không đủ tồn khi nhập kho** (PREP-2): thông báo nêu lô, còn bao nhiêu, cần bao nhiêu kèm lý do và cách gỡ – vd lô đã nằm ở phiếu sơ chế khác (dòng trùng) → *nhờ Bếp gỡ dòng trùng / quản trị chạy gỡ trùng*; lô đã xuất cho bếp → *hủy phiếu sơ chế, kho giao lại phần còn*.
- **Chống trùng dòng (PREP-2):** một dòng phiếu nhận chỉ giao sơ chế **một lần** (bấm 2 lần / 2 máy cùng lúc vẫn chỉ ghi 1 dòng). Dữ liệu cũ bị trùng: quản trị gọi `PrepOrder/RepairLines` (chạy thử mặc định, `DryRun=false` để ghi; chạy lại = 0) – gỡ dòng trùng / dòng số lẻ ở phiếu Nháp; `PurchaseOrder/SettleRemainders` đóng đơn mua kẹt "Nhận một phần" vì số lẻ. Tự kiểm: `DB/scripts/CHECK_prep_integrity.sql` (kỳ vọng 0 / 0 / 0).
- **Tồn thô cũ không chuyển ngược:** lô nhận **trước ngày bật Đầy đủ** (`Prep:FullSince`) giữ là tồn thô dùng được, không hiện "Chờ giao sơ chế"; chỉ hàng nhận từ ngày đó đi luồng sơ chế. Muốn đưa tồn thô cũ đi sơ chế: quét tem lô ở tab Sơ chế.
- Mẻ nấu ở chế độ Đầy đủ **không có công đoạn Sơ chế** – mẻ bắt đầu ở Nấu (sơ chế đã làm ở phiếu sơ chế).

## 12. Dưới tồn tối thiểu + yêu cầu mua (SCB-1.4b → KHO-2.4, D-164 i, PM-1)
**Cách tính (một quy tắc cho mọi nơi – chuông, Việc của tôi, Kho hôm nay, Excel, bản tin kho sáng):**
- Theo **mã gốc**: nguyên liệu thô + dạng **đã sơ chế** của nó ở Kho, cộng phần **chưa nấu** ở **kho bảo quản**; món / thành phẩm **đã nấu không tính**. Chỉ tính kho trong phạm vi nhà máy của mình.
- Mức tối thiểu: lấy **Định mức theo kho** (cộng các Kho có định mức); nguyên liệu chưa có định mức theo kho → lấy *Tồn tối thiểu* ở danh mục nguyên liệu. Ví dụ: gà tối thiểu 10 kg, còn 4 kg thô + 3 kg sơ chế ở Kho + 2 kg ở kho bảo quản = 9 kg → **Dưới tối thiểu**.
- Có **đơn mua đang chờ giao** (Đã duyệt / Đã gửi NCC / Nhận một phần) → hiện **Đã đặt, chờ về** kèm số đơn + ngày giao, không báo nữa, không đếm vào chuông.

**Báo 1 lần:** khi nguyên liệu vừa tụt dưới mức (sau khi ghi sổ xuất kho, và lần quét 05:20 hằng ngày), hệ thống gửi **một thông báo** cho nhóm cấu hình `Inventory:MinStockAlertGroups` (mặc định Nhân viên kho, Mua hàng, Trưởng mua hàng & kho + khối Kinh doanh). Còn dưới mức thì không nhắc lại; nhập hàng rồi lại tụt dưới mức → báo lần mới.

**Xem và tạo yêu cầu mua:**
1. **Kho hôm nay** → ô đầu màn **N dưới tồn tối thiểu · M đã đặt, chờ về** → hộp **Nguyên liệu dưới tồn tối thiểu**: tồn (Kho + kho bảo quản), tối thiểu / tối đa, trạng thái, NCC ưu tiên.
2. Người có quyền **Thêm** ở màn **Mua hàng** (Mua hàng, Trưởng mua hàng & kho) thấy cột **Yêu cầu mua**: số điền sẵn = **tối đa − tồn**; chưa có mức tối đa thì ô trống – tự nhập. Tích dòng cần → **Tạo yêu cầu mua** → yêu cầu mua (số `MH-…`) hiện ở ô **thiếu** của Mua hàng › Kế hoạch mua tuần kèm nguồn; Mua hàng đưa vào phiếu mua (PM-1, D-180 i). **Không bắt buộc** – Mua hàng vẫn tự rà và lập phiếu.
3. **Tải Excel** (quyền Xuất Tồn kho) – cũng có ở Tồn kho › nút **Excel dưới tối thiểu**: cột Tồn Kho, Tồn kho bảo quản, Tổng tồn, Tối thiểu, Thiếu so tối thiểu, Tối đa, Gợi ý mua, NCC ưu tiên, Trạng thái, Đơn mua chờ về.
- Tồn kho › tick **Chỉ nguyên liệu dưới mức tồn** vẫn xem theo **từng kho** (mức tồn của kho đó) – dùng để soát từng kho; cảnh báo chung theo mã gốc như trên.
- **Bản tin sáng (thông báo):** bản tin kho 05:30 – khối "Dưới tồn tối thiểu" dùng cùng quy tắc (cột Tồn, Tối thiểu, Kho / Kho + kho bảo quản).

## 13. Chờ in tem (KHO-2.3, D-164 d) – `scm-label`
Dùng chung cho **Nhân viên kho** và **Nhân viên kho bảo quản** (cần quyền **In** ở Chờ in tem). Lô **còn tồn** trong kho mình phụ trách mà **chưa in tem** nằm ở đây; lô đã xuất hết không cần in.
1. Mở **Kho › Chờ in tem** (hoặc bấm **Chờ in tem N lô** ở đầu màn Kho hôm nay / thẻ việc *Còn N lô chưa in tem*).
2. Tab **Chờ in** – lô xếp theo **đợt**: *Nhận hàng · NCC · số phiếu · giờ*, *Sau sơ chế · giờ*, *Kho bảo quản · tên kho · giờ*. Chip lọc theo nguồn có đếm; ô tìm theo lô / nguyên liệu / NCC (Enter).
3. Tích từng lô, tích tiêu đề đợt để chọn cả đợt, hoặc **Chọn tất cả** ở thanh dưới. Ô bên phải mỗi lô = **số tem (số kiện)**, mặc định 1 – chỉ sửa lô nhiều kiện.
4. **Xem trước** → xem tem thu nhỏ (mã lô, nguyên liệu, HSD, vùng bảo quản, khối lượng / kiện, *Ưu tiên dùng trước*).
5. **In N tem** → tải **một file PDF** khổ 50 × 30 mm (tối đa 500 tem / lần) → in bằng máy in tem. Lô vừa in rời tab Chờ in, sang tab **Đã in hôm nay**.
6. Tem mất / rách: tab **Đã in hôm nay** → chọn lô → **In lại N tem** (hệ thống cộng số tem đã in, giữ giờ in lần đầu). Lô in từ hôm trước: in lại ở Tồn kho › tab Theo lô & hạn dùng.
- **Xuất kho:** gợi ý lô có nhãn **Chưa in tem** – vẫn chọn tay được, nên in tem trước khi soạn hàng.

## 14. Đề xuất hủy hàng (KHO-2.4b, D-164 g)
Hàng hỏng, dập nát, hết hạn, nhiễm côn trùng… **không tự trừ tồn** – phải gửi duyệt rồi mới hủy. Dùng chung cho **Nhân viên kho** và **Nhân viên kho bảo quản** (quyền **Sửa** ở Kiểm kê hoặc Sổ kho), chỉ với kho mình phụ trách.
1. **Đề xuất:** Tồn kho › tab **Theo lô & hạn dùng** → dòng lô → **Đề xuất hủy** (hoặc nút **Hủy hàng** ở đầu màn Tồn kho → **Đề xuất hủy mới** → chọn dòng tồn theo kho / lô).
2. Nhập **số lượng hủy** (≤ tồn), **lý do** (bắt buộc), ghi chú, **ảnh hàng hỏng** (không bắt buộc) → **Gửi duyệt hủy**. Lúc này **chưa trừ tồn**; giá trị hủy tính theo giá vốn lô (hoặc giá bình quân).
3. **Duyệt:** Giám đốc vận hành (COO) duyệt ở **Phê duyệt › Đề xuất hủy hàng** – thấy nguyên liệu, lô, số lượng, giá trị, lý do, ảnh. Từ chối → không ghi gì. Người gửi còn **Rút đề xuất** được khi chưa duyệt.
4. **Hủy thật:** duyệt xong, đề xuất chuyển **Chờ hủy** → thẻ việc **Xác nhận hủy** ở Kho hôm nay / Việc của tôi (hoặc nút **Hủy hàng** ở Tồn kho, tab *Chờ hủy*). Đổ bỏ hàng rồi bấm **Xác nhận hủy** → máy chủ ghi sổ hủy, trừ tồn ngay, kiểm lại tồn lúc xác nhận.
- Mỗi đề xuất chỉ hủy một lần; tab **Tất cả (90 ngày)** xem lại đề xuất đã hủy / từ chối / rút kèm số chứng từ sổ kho.
- Hủy ở kho bảo quản của bếp: cùng luồng; nhắc Bếp trưởng và trừ khỏi danh sách xuất ca làm ở SCB-2.

## 15. Kho bảo quản hôm nay (SCB-2.2 / 2.3, D-161 d, e; D-164 d, e, f) – `scm-kstore`
Trang đầu của **Nhân viên kho bảo quản** (kho đặt tại bếp giữ hàng dư, đồ sơ chế, thành phẩm đã nấu). Bếp và Trưởng mua hàng & kho chỉ xem. Có nhiều kho bảo quản thì chọn kho ở góc phải.
- **Đầu màn:** số lô **quá hạn giữ** (đỏ), **sắp hết hạn** (dưới *KitchenStore:SoonHours* giờ, mặc định 4), **Chờ in tem**. Bấm hai ô đầu để mở chặng Hạn giữ.
- **Chuỗi 4 chặng** (số xong / tổng): **Nhận dư** (bếp nộp lại cuối ca) · **Cấp cho mẻ** (dùng hàng dư trước) · **Hạn giữ** (sắp hết / quá hạn) · **Cuối ngày** (kiểm kê kho bảo quản). Bấm chặng để xem việc cả ngày của chặng.
- **Việc cần làm bây giờ:** cùng danh sách với Việc của tôi (nguồn Kho bảo quản).

**Nhận dư (cuối ca):**
1. Tab **Chờ nhận dư**: mỗi mẻ một dòng. **Cân và nhận** trên dòng chỉ mở **mẻ đó**; nút **Nhận cả ca … (n mẻ)** ở đầu bảng mở cả ca (KBEP-1). Hộp liệt kê từng **mẻ đã nấu xong** (một mẻ hoặc cả ca), mỗi mẻ có các nguyên liệu Kho đã xuất (kèm số đã xuất, lô) và – khi bản cài bật nhận thành phẩm dư – dòng **thành phẩm đã nấu**.
2. Cân và nhập số còn dư (cái / hộp / hũ… nhập **số nguyên** – máy chủ không nhận số lẻ ở đơn vị đếm). Dòng có lô gốc có 3 nút: **Đã mở** (mặc định) · **Nguyên bao – giữ tại bếp** (giữ nguyên lô gốc và hạn gốc, không áp hạn giữ ngắn) · **Nguyên bao – trả về Kho** (nhận vào rồi lập ngay **phiếu chuyển** về Kho đã xuất lô – trạng thái *Đang chuyển*; Nhân viên kho thấy việc **Nhận lại** – mục 16). Hàng **đã mở / thành phẩm** → máy chủ lập **lô mới** (số lô có chữ *BQ*), hạn giữ = giờ nhận + **Giờ giữ tối đa ở kho bảo quản** của nguyên liệu (không có thì 24 giờ), không quá hạn lô gốc. Lô mới vào **Chờ in tem**.
3. **Nhận dư** → ghi sổ kho bảo quản (trả dư / nhập thành phẩm dư theo mẻ). **Mẻ không nhập số nào = không có dư** (hệ thống hỏi xác nhận, nêu tên các mẻ sẽ ghi không có dư, rồi ghi luôn) – khi nhận cả ca không phải bấm từng mẻ.
- Thành phẩm dư nhận theo mã **… (đã nấu)** của nguyên liệu (tự tạo nếu chưa có). Giá vốn = giá xuất trung bình của nguyên liệu cho lệnh ÷ **hệ số chín**.

**Cấp cho mẻ (trước khi nấu):**
1. Chặng **Cấp cho mẻ** liệt kê mẻ **kế hoạch hôm nay / ngày mai** mà kho bảo quản đang giữ đúng nguyên liệu mẻ cần (cùng mã) hoặc **thành phẩm cùng mã gốc**.
2. **Cấp cho mẻ** → số cấp **điền sẵn** theo lô hạn giữ sớm nhất; thành phẩm quy đổi theo **hệ số chín** (vd hệ số 0,8: 2,4 kg thành phẩm thay 3 kg sơ chế). Chỉ sửa ngoại lệ → **Cấp cho mẻ**.
3. Máy chủ ghi sổ xuất kho bảo quản cho mẻ. Khi bản cài bật kho bảo quản (*KitchenStore:Enabled*), số cấp được **trừ khỏi phiếu xuất Nháp của Kho** cho mẻ đó (dòng về 0 thì bỏ) – Kho xuất ít đi tương ứng.
- **Lô quá hạn giữ không cấp được** – hệ thống báo và nhắc đề xuất hủy.

**Hạn giữ / hủy:** chặng **Hạn giữ** và bảng **Đang giữ** (Mặt hàng · Loại · Còn · Hạn giữ) – nhãn đỏ *Quá hạn giữ*, cam *Còn … giờ*, xám *Nguyên bao · hạn lô*. Lô quá hạn → **Đề xuất hủy** (cùng luồng mục 14: duyệt → Chờ hủy → **Xác nhận hủy**). Lô đã gửi đề xuất hiện *Chờ duyệt hủy*.

**Cuối ngày:** chặng **Cuối ngày** → **Bắt đầu kiểm** → lập phiếu kiểm kê ngày cho mọi mặt hàng đang giữ rồi mở màn **Kiểm kê** để nhập số đếm (như mục 4.9).

**Tỷ lệ chín (bếp cân khi kết thúc mẻ):** số kg sơ chế đưa vào và kg sau nấu ghi theo mẻ (API `KitchenStore/RecordYield`, quyền Sửa Mẻ sản xuất). Hệ số chín = tổng kg sau nấu ÷ tổng kg sơ chế trong *Waste:AvgDays* ngày (mặc định 30); chưa có số cân thì dùng *KitchenStore:DefaultYieldRatio* (mặc định 1). Màn cân của bếp làm cùng mockup "Bếp hôm nay" (D-164 o).

**Một ngày của Nhân viên kho bảo quản (sổ tay KHO-2.6):**

| Giờ | Việc | Ở đâu |
|---|---|---|
| Cuối mỗi ca | Nhận dư từ bếp: cân, chọn **Đã mở** / **Nguyên bao – giữ tại bếp** / **Nguyên bao – trả về Kho** | chặng **Nhận dư** |
| Khi rảnh | In tem hàng dư | **Chờ in tem** |
| Trước mỗi ca | Cấp cho mẻ hàng dư dùng được (hệ thống trừ phần này khỏi phiếu xuất ca của Kho) | chặng **Cấp cho mẻ** |
| Khi có cảnh báo | Sắp hết hạn giữ: báo bếp dùng trước · quá hạn: **Đề xuất hủy** → COO duyệt → **Xác nhận hủy** (§14) | chặng **Hạn giữ** |
| 20:00 | Kiểm kê kho bảo quản | chặng **Cuối ngày** |

Không làm: báo tồn cho Kho / kinh doanh (hệ thống tự hiện ở Kho hôm nay và tính đơn mua), nhận hàng NCC, duyệt hủy.

## 16. Chuyển kho (KHO-2.5, D-164 f, l) – `scm-transfer`
Phiếu chuyển **2 bước** vì hai người chịu trách nhiệm: kho đi **Xuất chuyển**, kho đến cân rồi **Nhận chuyển**. Dùng cho chuyển hàng giữa các nhà máy và cho hàng nguyên bao kho bảo quản trả về Kho. Nhân viên kho, Nhân viên kho bảo quản, Trưởng mua hàng & kho làm được; lãnh đạo, kế toán chỉ xem. Mỗi người chỉ thấy phiếu có kho đi hoặc kho đến thuộc nhà máy của mình.

**Chuyển hàng (kho đi):**
1. **Kho › Chuyển kho** → **+ Tạo phiếu chuyển** → chọn **Từ kho** (kho của nhà máy mình) và **Đến kho** → **Tạo phiếu**. Phiếu ở trạng thái **Nháp**, số `CK-YYMMDD-NNNN`.
2. Trên trang phiếu, **quét tem lô** (hoặc gõ mã lô) rồi Enter → thêm dòng với **toàn bộ số còn** của lô ở kho đi; quét lại cùng lô không cộng dồn. Sửa số ở ô **Số xuất** nếu chỉ chuyển một phần; **Bỏ** để xóa dòng.
3. Hàng không có tem → **Chọn hàng không có tem**: nhập số chuyển cho từng lô / mặt hàng (lọc bằng ô tìm).
4. **Xuất chuyển** → hàng trừ khỏi kho đi ngay, phiếu thành **Đang chuyển**. Hàng đang chuyển **không thuộc kho nào** nên không xuất được ở đâu cho tới khi bên nhận bấm nhận. Dòng nhập theo mặt hàng (không chọn lô) được chia theo lô **hạn gần trước** lúc xuất.

**Nhận hàng (kho đến):**
1. Việc **Nhận chuyển … từ …** (hoặc **Nhận lại … từ kho bảo quản**) hiện ở *Việc cần làm bây giờ* của Kho hôm nay / Kho bảo quản hôm nay và Việc của tôi; trên danh sách phiếu có nút **Nhận** / **Nhận lại**.
2. Hộp nhận liệt kê dòng với **số nhận điền sẵn = số xuất**. Quét tem để đánh dấu đã thấy hàng; cân thiếu thì sửa số nhận (0 nếu mất). Không nhận nhiều hơn số xuất.
3. **Nhận vào kho** → hàng vào kho đến **giữ nguyên lô, hạn, giá vốn và tem cũ**. Dòng thiếu → phần chênh ghi **Hao hụt vận chuyển** (có tiền theo giá lô) và hiện ở cột *Hao hụt* của danh sách.

**Danh sách phiếu (DMTC-4.9):** tab **Tất cả · Chờ nhận** (phiếu Đang chuyển – chờ kho đến cân và nhận) **· Nháp** (kho đi đang soạn); lọc **Trạng thái · Kho đi · Kho đến · Loại** (Chuyển kho / Trả về Kho – chỉ hiện khi có phiếu trả về); ô tìm số phiếu, mặt hàng, kho. Bấm dòng → trang phiếu; **‹ n / N ›** (hoặc phím ← →) sang phiếu kế trong danh sách đang lọc, **← Danh sách phiếu** về đúng tab / bộ lọc. Nút **Nhận** / **Nhận lại** ngay trên dòng phiếu mình được nhận.

**Hủy phiếu:** phiếu **Nháp** hủy luôn. Phiếu **Đang chuyển** → **Hủy phiếu** + lý do → hàng **về lại kho đi** đúng vị trí đã xuất. Phiếu đã nhận không hủy được (sai thì lập phiếu chuyển ngược).

| Trạng thái | Nghĩa |
|---|---|
| Nháp | Kho đi đang soạn – chưa trừ kho |
| Đang chuyển | Đã trừ kho đi, chờ kho đến nhận |
| Đã nhận | Đã cộng kho đến (thiếu = hao hụt vận chuyển) |
| Đã hủy | Không chuyển; nếu đã xuất thì hàng đã về lại kho đi |

## 17. Bắt đầu việc từ Tồn kho · Việc khác · Chứng từ kho (KHO-4, D-185)
**Tồn kho › tab Lô & hạn dùng = chỗ bắt đầu việc.**
1. Lọc **Kho** (Kho hàng hóa / Kho bảo quản), **Hạn dùng** "Sắp / quá hạn (< 48 giờ)", **Nhà cung cấp**; ô tìm mặt hàng / lô.
2. Tích ô các lô (hoặc ô đầu bảng = cả trang). Lô **Đang nhập – sơ chế** không tích được.
3. Thanh chọn (nút theo quyền của bạn):
   - **Chuyển kho n** – phiếu 2 bước: chọn kho đến, sửa số nếu chuyển một phần → **Xuất chuyển** (trừ kho đi ngay). Kho đến bấm **Nhận chuyển** ở mục Việc khác. Lô phải cùng một kho: *Chọn lô của cùng một kho đi.*
   - **Đề xuất hủy n** – số hủy (≤ tồn), lý do, ảnh → gửi COO duyệt; duyệt xong mới hủy (mục 14).
   - **Kiểm kê n** – lập phiếu kiểm kê Đột xuất cho các lô chọn, nhập số đếm ngay; các lô cùng một kho.
   - **Trả NCC n** – chỉ khi các lô cùng một NCC (nút mờ nếu khác NCC); lý do → phiếu trả chờ NCC đồng ý (mục 8).
   - **In tem n**.
4. Nút đầu trang **Kiểm kê…**: phiếu kiểm kê định kỳ theo kho (ngày / tuần / tháng) – như mục 4.9.
5. Không sửa / chuyển tồn trực tiếp ở Tồn kho (chỉ quản trị); sửa tồn qua Kiểm kê.

**Việc khác** – việc dở của các chứng từ khác ở kho của bạn:
- **Kho hôm nay › tab Việc khác** (Kho hàng hóa) và khối **Việc khác** ở **Kho bảo quản hôm nay** (chỉ hiện khi có việc).
- Loại việc: **Nhận chuyển** (hoặc **Nhận lại** hàng bếp trả về) · **Kiểm kê đang đếm** → **Đếm tiếp** · **Chờ hủy** (đã duyệt) → **Xác nhận đã hủy** · **Trả NCC** NCC đã đồng ý → **NCC đã nhận**.

**Chứng từ kho** `scm-docs` – tra cứu mọi phiếu kho:
- Tab (chỉ hiện tab bạn có quyền xem): **Nhận hàng · Xuất kho · Chuyển kho · Kiểm kê · Trả NCC · Hủy hàng**; số trên tab = phiếu đang dở.
- Ô tìm số chứng từ / NCC / mặt hàng; lọc **Kho**, **Trạng thái** (Đang dở / Đã xong), **Ngày**. **Xuất Excel** theo tab (cần quyền Xuất).
- Bấm dòng → trang / hộp chi tiết của loại phiếu đó (‹ › chuyển phiếu); quay lại đúng tab.
- **Hủy hàng**: COO duyệt / từ chối ngay trên hộp chi tiết; người đề xuất rút được khi chưa duyệt; nhân viên kho **Xác nhận đã hủy** khi đã đổ bỏ.
- Ai thấy gì: Nhân viên kho / Trưởng kho 6 tab; Nhân viên kho bảo quản: Chuyển kho, Kiểm kê, Hủy hàng; Kế toán: 5 tab (không Hủy hàng); QA: Nhận hàng, Trả NCC; COO: 6 tab.

## 18. Người nhận hàng có cân thật không? – Tình trạng kho (KHO-3.7, D-186 e)

**Kho › Tình trạng kho** (`scm-wh-status` – COO, Trưởng kho) có câu hỏi **"Người nhận hàng có cân thật không?"**: 7 ngày gần nhất, mỗi người nhận một dòng – *số dòng hàng cân · % xác nhận theo đặt · Cân thật lệch trung bình x % (n dòng)*.
- Nhãn đỏ **Nghi không cân** khi: có ít nhất 3 dòng Cân thật, lệch trung bình ≥ 2 % **và** ≥ 80 % dòng hàng cân bấm "khớp" theo số đặt (cân thật thường lệch nhưng lại xác nhận gần hết theo số đặt). Ngưỡng ở cấu hình `BusinessRules:Receiving` (SuspectMinSpot / SuspectSpotDiffPct / SuspectConfirmPct).
- Phiếu đã hủy / Hoàn tác không tính.

## 19. Nhập kho và xuất kho theo ca (XNK-1, D-218 – 23/12/2026)

> Đã chạy thật trọn một ngày ăn theo đúng vai (UAT XNK-1.9, 23/12/2026 – biên bản `docs/uat-e2e/2026-12-23/XNK-1.md`). Ngưỡng và khóa cấu hình: BUSINESS_RULES mục 5 (khối XNK-1).

### 19.1 Hai loại hàng khi nhận
- **Không cần sơ chế** (gạo, mì chính, nước mắm, bột canh, muối…): lưu phiếu nhận là **vào tồn ngay**.
- **Cần sơ chế** (gà, cá, thịt, rau…): nhận → Tổ sơ chế → cân lại sau sơ chế → kho bấm **Nhập kho** → **lúc đó mới vào tồn**. Người nhập kho phải khác người cân sau sơ chế (D-192).
- Hàng tươi khai thiếu cờ "cần sơ chế" hoặc thiếu mã đã sơ chế: dòng nhận **báo ngay**, mặc định vẫn cho qua sơ chế – không lặng lẽ vào kho. Form nhận hàng ghi rõ từng dòng **Cần sơ chế** / **Không cần sơ chế**; dòng cần sơ chế có ô **Giao sơ chế** mặc định tích.

### 19.2 Chặn và quy đổi khi nhận
- **Đã quá hạn dùng** vào ngày nhận → máy chủ **không cho lưu** (*… hạn dùng … đã qua ngày nhận … – không nhận, để số nhận 0 và trả lại NCC*). Còn dưới 30 ngày (`Receiving:NearExpiryWarnDays`) → chỉ cảnh báo.
- **Đơn vị mua khác đơn vị kho** (vd mua thùng, kho tính kg) → hệ thống tự quy đổi và hiện cả hai số. Mặt hàng chưa khai quy đổi → bắt buộc gõ số theo đơn vị kho.
- **Giao thiếu**: khi lưu, hộp **Nhận thiếu so với đơn mua** hiện các món thiếu – chọn **từng món** *Chờ NCC giao bù* hoặc *Đóng phần thiếu* (có nút *Đóng phần thiếu tất cả*); không đóng cả đơn. Hệ thống lập sự cố NCC "Giao thiếu"; đơn mua thành **Nhận một phần**. NCC giao bù → nhận trên chính đơn đó (phiếu nhận mới), phiếu xuất ca tự thêm phần còn thiếu.

### 19.3 Sửa số đã nhận
- Nút **Sửa số nhận** trên dòng ở **Việc kho hôm nay** (cần quyền Sửa Nhận hàng). NV kho và quản lý kho sửa được, **bắt buộc lý do**; hệ thống giữ lịch sử số cũ → số mới và người sửa.
- Hàng cần sơ chế: sửa được **đến khi** Tổ sơ chế ghi số cân sau sơ chế. Hàng khô: sửa được đến khi lô đã xuất; sau đó dùng **Kiểm kê**.
- Sửa ghi bằng bút toán điều chỉnh, không xóa bút toán cũ.

### 19.4 Phiếu xuất theo ca tự cập nhật
- Hàng vào tồn (nhận hàng khô, nhập kho sau sơ chế) → phần còn thiếu của ca **tự giữ chỗ và tự thêm vào phiếu Nháp** của ca (dòng vết *Phiếu tự thêm … (vừa nhập kho)*). Phiếu của ca đã ghi sổ → hệ thống lập **phiếu Nháp mới** cho phần thiếu. Không đủ cho mọi ca → ca nấu sớm hơn được trước. Không ai phải bấm thêm; mở màn Xuất cho bếp chỉ chạy bù, không cộng trùng. Áp cho ngày ăn hôm nay + ngày mai (`Issue:ShiftTopUpDaysAhead`).
- **Nhiều kho**: mỗi kho một phiếu cho ca. Thiếu một món chỉ báo món đó, các món khác vẫn xuất.
- **Đổi suất sau chốt**: tăng → phiếu tự thêm; giảm → kho thấy *bếp cần 143 kg, phiếu đang 156 kg* → bấm **Lấy số mới** hoặc **Giữ số cũ**. Đã xuất dư → bếp trả qua Giao dư.
- Kho vẫn là người kiểm và **ghi sổ**.

### 19.5 Màn Xuất cho bếp
- **Việc kho hôm nay › Xuất cho bếp**. Mặc định xem **Theo nguyên liệu** (tổng cả ca); chuyển được sang **Theo mẻ**. Mỗi kho một khối, nút ghi sổ theo từng kho (ghi sổ cả ca của kho đó). NV bếp không ghi sổ được.
- Cột: **Cần cả ca** (công thức × suất, đã trừ phần kho bảo quản cấp) · Đã xuất · Xuất lần này · Lô · **Còn thiếu + đang ở đâu** (Chờ NCC giao, hẹn … / Đang sơ chế / Chờ nhập kho / Chờ giao bù / Chưa có nguồn).
- Hàng tươi vẫn quét tem theo lô (D-197).

### 19.6 Bếp nhận và xử lý lệch
- Bếp nhận **một lần cho cả ca** (xem HDSD 07 mục 9). Kho xem số bếp nhận ở chi tiết phiếu xuất, cột **Bếp nhận** (19.8).
- Lệch **> 2 %** → kho **bắt buộc xử lý**: **Kho xuất sai** (sửa số xuất, tồn đổi theo) hoặc **Hao hụt** (ghi lý do). Lệch ≤ 2 % chỉ ghi nhận. Dòng cần xử lý hiện ở khối **Bếp nhận lệch** của màn Xuất cho bếp (NV kho + quản lý kho được báo – `Issue:KitchenDiffAlertGroups`). *Kho xuất sai* đưa phần dư về tồn bằng bút toán điều chỉnh, giá vốn tính lại.

### 19.7 Xuất thêm và hủy phiếu đã xuất
- Xuất thêm: bếp xin theo mẻ → kho **Lập phiếu xuất** hoặc **Không xuất** (lý do) – như mục 4.8. Phần hàng tươi chưa quét bị tách sang phiếu mới **giữ nguyên loại, số mẻ, lý do, người xin**.
- **Hủy phiếu đã xuất**: bếp **chưa nhận** → hủy được (bắt buộc lý do), hàng về tồn, giữ chỗ lại cho ca. Bếp **đã nhận** hoặc mẻ đã nấu → không hủy, dùng **Giao dư**.

### 19.8 Ai làm bước nào – Người làm (XNK-1.7, đã chạy)
Hệ thống tự lấy theo tài khoản đăng nhập, **không gõ tay**. Mỗi người hiện dạng *Tên – Vai trò – giờ:phút ngày*. Phiếu cũ chưa có dữ liệu hiện **–**, hệ thống không đoán.

| Chỗ xem | Phiếu nhận hàng | Phiếu xuất kho |
|---|---|---|
| **Chứng từ kho** › tab Nhận hàng / Xuất kho – cột **Người làm** (ẩn trên điện thoại; tìm được theo tên; có trong file Excel) | Nhận: người nhận từ NCC · Nhập kho: người ghi tồn | Xuất: người ghi sổ xuất · Bếp nhận |
| **Trang chi tiết phiếu nhận** – khối **Người làm** + chữ nhỏ ở từng dòng | Nhận hàng từ NCC · Sửa số nhận (số cũ → mới, số lần sửa) · Cân sau sơ chế · Nhập kho · Nhập kho sau sơ chế | – |
| **Hộp chi tiết phiếu xuất** (bấm dòng ở tab Xuất kho) | – | Lập phiếu · Người xuất · Bếp nhận · Hủy phiếu (nếu có); bảng dòng có cột **Bếp nhận** (tô màu khi khác số xuất); nút **In phiếu** (phiếu Đã xuất, cần quyền In) |
| **Bản in** | Mục thông tin có các bước trên; ghi chú từng lần sửa số nhận | Mục thông tin có các bước trên; cột **Bếp nhận** sau **Số lượng xuất**; chân phiếu có người xuất / bếp nhận |

- Phiếu bao bì không có bước **Bếp nhận**.
- Người sửa số nhận chỉ hiện khi dòng **có** sửa sau lúc lập phiếu.

## 20. Lô quá hạn khi hàng đang sơ chế (KHO-FIX-1, D-220 – 24/12/2026)
Hàng đã **giao sơ chế** nhưng chưa **nhập kho** mà lô thô quá hạn dùng thì **không bị tự hủy** nữa.
- **Job 00:15** giữ nguyên tồn và trạng thái phần lô đang nằm trong phiếu sơ chế Nháp. Quản lý kho (người có quyền **Tình trạng kho**) và QA (quyền **Hậu kiểm**) nhận **một** thông báo cho mỗi lô; chạy lại không báo lại. Lô chỉ giao sơ chế một phần: phần chưa giao vẫn hủy như lô hết hạn.
- **Việc kho hôm nay › Nhập kho:** dòng có nhãn đỏ **Quá hạn dd/MM – chờ QA**; bấm Nhập kho báo "Lô … quá hạn dd/MM – chờ QA kết luận". Dòng bị chặn không mở hộp cân kiểm; **Nhập kho nhiều dòng** bỏ qua dòng bị chặn và nêu lý do.
- **QA kết luận** ở **Hậu kiểm QA › Sự cố & phản ánh**, dòng "Lô … quá hạn … khi đang sơ chế":
  - **Dùng được** → chọn **hạn dùng mới** (sau hôm nay) + căn cứ → Kho nhập kho bình thường; hạn lô sau sơ chế không vượt hạn mới.
  - **Không dùng** → lý do → lô bị bỏ khỏi phiếu sơ chế (phiếu hết dòng thì tự Hủy), tồn được hủy **đúng một lần**.
- **Lô hết tồn** (bị hủy / xuất / điều chỉnh sau khi giao sơ chế): dòng có nhãn **Lô hết tồn**; bấm Nhập kho báo rõ bút toán đã trừ (loại, số, giờ). Hủy phiếu sơ chế xong, dòng **không** quay lại "Chờ giao sơ chế"; giao lại báo "Lô … đã hết tồn".
- **Hủy hàng / chuyển kho / trả NCC / điều chỉnh** không lấy được phần lô đang sơ chế ("Lô … có x kg đang sơ chế (phiếu …) – chỉ trừ được y kg"). Muốn trừ: nhập kho hoặc hủy phiếu sơ chế trước.

## 21. Xuất cho bếp một lần cho cả ca – quét tem bằng camera (KHO-FIX-2, D-222 – 25/12/2026)

### 21.1 Màn Xuất cho bếp (Việc kho hôm nay › tab **Xuất cho bếp**)
- Đầu màn: **ngày** (bấm để đổi) + **nút ca** (mỗi nút ghi *chờ xuất n* / *chờ hàng về n* / *đã xuất đủ*). Số trên tab = số mặt hàng còn chờ.
- Bảng theo **kho** → **nguyên liệu**: Cần · Lô gợi ý · Số lấy · Trạng thái (*Chưa quét* / *Đã quét tem*). Phiếu theo từng món vẫn có ở bên dưới (xem bằng **Theo mẻ**), bạn không phải mở từng phiếu.
- Hàng **tươi / sơ chế / mát / đông**: bấm nút chính **Quét tem n mặt hàng** (hoặc **Quét tem** trên dòng) → quét tem lô (tem in lúc nhập kho sau sơ chế). **Một lần quét áp cho mọi phiếu của ca cùng nguyên liệu**, kể cả ở nhiều kho. Hàng khô không bắt quét.
- Thanh dưới cùng lúc nào cũng chỉ **một nút chính**: còn hàng chưa quét → **Quét tem n mặt hàng**; quét xong → **Ghi sổ xuất ca** → hộp chọn kho (mặc định các kho ghi sổ được; báo hàng chưa quét / còn thiếu / kho bảo quản chưa cấp) → Ghi sổ từng kho, kho lỗi được báo riêng. Bấm hai lần hoặc mất mạng giữa chừng **không trừ kho hai lần**.
- Hàng về sau khi đã lập phiếu: tự thêm, có nhãn **Vừa nhập kho, tự thêm**. Yêu cầu của **ngày khác** nằm ở khối riêng, không lẫn vào ca đang xem.
- Bếp xin thêm: khối **Việc phát sinh** → **Lập phiếu xuất** / **Không xuất**. **Xuất bổ sung / khác**: chọn mẻ (ngày + ca); vượt định mức có cảnh báo; loại **Khác** bắt buộc lý do.
- Nhầm: **Hủy lần xuất này** (ghi lý do) → hàng về tồn, giữ chỗ lại, phiếu nháp của ca được lập lại. Bếp **đã nhận** hoặc mẻ **đã nấu** → không hủy được.
- Từ tab **Nhập kho**, dòng đã nhập kho có nút **Xem ở phiếu ca** → mở đúng ca, tô dòng nguyên liệu.
- **In phiếu ca**: một tờ gộp cho cả ca. Giám đốc vận hành chỉ xem, không có nút quét / ghi sổ.

### 21.2 Cách quét: camera hay máy quét
- Hộp quét có 2 nút: **Quét bằng camera** · **Máy quét / gõ mã**. Điện thoại / máy tính bảng mặc định camera; máy tính mặc định máy quét. Máy nhớ lựa chọn lần sau.
- Camera: đưa tem vào khung; đọc được thì máy rung nhẹ (máy có hỗ trợ) và tự xác nhận; cùng một tem quét liền nhau chỉ tính một lần. Chỗ tối: nút **Đèn pin** (máy có hỗ trợ).
- Đóng hộp, đổi màn hoặc chuyển sang ứng dụng khác → camera **tắt hẳn** (đèn camera tắt).
- Tem rách / mất: gõ mã lô (chữ dưới QR) rồi Enter, hoặc **Chọn tay** trên dòng.

### 21.3 Cho phép camera
- Camera chỉ mở khi vào ứng dụng bằng địa chỉ **https://**. Vào bằng http → hộp quét ghi *Camera chỉ mở được khi vào ứng dụng bằng địa chỉ https://* – dùng máy quét / gõ mã.
- **iPhone / iPad (Safari):** lần đầu bấm **Cho phép**. Lỡ bấm Không: **Cài đặt › Safari › Camera › Cho phép** (hoặc trên Safari: **aA › Cài đặt trang web › Camera › Cho phép**). Ứng dụng đã **Thêm vào MH chính**: **Cài đặt › tên ứng dụng › Camera**; nếu không có mục đó, mở bằng Safari rồi cho phép.
- **Android (Chrome):** lần đầu bấm **Cho phép**. Lỡ chặn: bấm biểu tượng **khóa / cài đặt** cạnh địa chỉ › **Quyền** › **Camera** › **Cho phép**, rồi tải lại trang. Ứng dụng đã cài: **Cài đặt máy › Ứng dụng › Chrome › Quyền › Camera**.
- **Máy tính (Chrome / Edge):** biểu tượng camera trên thanh địa chỉ › **Luôn cho phép**.
- Báo lỗi trong hộp quét: *Chưa cho phép dùng camera…* (làm như trên rồi bấm **Thử lại**) · *Máy không có camera dùng được* · *Camera đang được ứng dụng khác dùng* (đóng ứng dụng kia, **Thử lại**). Lúc nào cũng có nút **Gõ mã** để làm tiếp.

### 21.4 Quét ở các việc khác + Quét tìm lô
- Ô quét có ở: **Kiểm kê** (tới dòng của lô), **Chuyển kho** (lập: thêm dòng; nhận: tô dòng đã thấy), **Chứng từ kho / Tình trạng kho › Theo lô** (quét → chọn việc: Chuyển kho · Đề xuất hủy · Kiểm kê · Trả NCC · In tem), **Giao sơ chế** (tab Nhận hàng), **Cấp cho mẻ** (Kho bảo quản), **Đề xuất hủy**.
- Tem **không thuộc việc đang làm** → *Tem này không thuộc việc này – không nhận* + lô đang ở đâu. Mỗi việc vẫn **Chọn tay** được.
- Nút **Quét tìm lô** (đầu Việc kho hôm nay, Tình trạng kho): lô ở kho nào, còn bao nhiêu, hạn dùng, hôm nay đang ở bước nào → **Mở việc của lô** / **Xem lô** / **Tìm ca cần lô này** / **Đề xuất hủy**.

### 21.5 Sơ chế: chọn tay hay quét (`Prep:ScanAfterPrep`)
- **Mặc định (tắt):** hàng sau sơ chế chưa có tem → tổ sơ chế **gõ số cân** trên dòng + Enter; kho **chọn dòng** (hoặc ô Chọn cả trang) → **Nhập kho**. Không có ô quét.
- **Bật** (quản trị đổi cấu hình, không cần sửa phần mềm): thêm ô quét tem hàng nhận của phiếu – ở Sơ chế quét → con trỏ tới ô cân; ở Nhập kho quét tem của bất kỳ NCC nào trong phiếu → nhập kho **cả phiếu một lần** (có Hoàn tác). Chọn tay vẫn dùng được.
- Cả hai chế độ: hao hụt lệch → **Cân kiểm**; lô **quá hạn chờ QA / hết tồn** không chọn được (rê chuột vào ô chọn để xem lý do); người nhập kho phải khác người cân.
