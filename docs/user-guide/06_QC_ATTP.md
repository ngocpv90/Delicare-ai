---
screens: [hr-my, dash-exec, kpi-daily, ai-tasks, log-complaint, menu-menu, menu-recipe, menu-dish, scm-supplier, scm-ingredient, scm-gr, scm-inv-balance, prod-plan, prod-batch, qc-inspection, qc-checklist-result, qc-temperature, qc-cleaning, qc-supplier-issue, qc-checklist, log-route, log-execution, knowledge, knowledge?folder=30, knowledge?folder=40, knowledge?folder=45, knowledge?folder=50, knowledge?folder=55, knowledge?folder=70, knowledge?folder=80, knowledge?folder=99, knowledge?folder=15, knowledge?folder=80-hdsd]
roles: [QA]
updated: 2026-11-28
---
# 06 – QC / An toàn thực phẩm

## 1. Bạn là ai

- Nhóm quyền: **QA** (Khối QA/QC và ATTP 4.1–4.5) và QA/QC bếp (**OPS-KIT-QA**, dùng nhóm **OPS-KIT**). QA được cấp thêm **"Phê duyệt › Kiểm tra hàng nhập"** (BIZ-3.7: mục này **đã ẩn** – không loại duyệt nào dùng; QC đầu vào kết luận ngay trên `qc-inspection`, Đạt / Đạt một phần tự ghi sổ).
- Bot: đã ngừng (D-208) – làm việc trên web (mở được trên điện thoại), tin nhận qua thông báo (mục 7).
- Việc chính: QC nguyên liệu đầu vào, sự cố NCC, checklist ATTP theo ca / mẻ, nhật ký nhiệt độ, QC thành phẩm (mẻ), vệ sinh khay / hộp 6 bước.

## 2. Màn hình được dùng

<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->
Quyền theo ma trận D-79 (đủ 20 nhóm: `docs/claude/MENU5_MATRIX.md`).

| Menu › Mục | screen-id | QA |
|---|---|---|
| Trang chủ › Trang chủ | `home` | X |
| Trang chủ › Giao việc | `wf-task` | X |
| Trang chủ › Trợ lý | `ai-bot-tro-ly` | X |
| Phê duyệt › Lệnh của agent | `wf-inbox?type=ai-agent-cmd` | Duyệt |
| Phê duyệt › Duyệt SOP | `wf-inbox?type=kb-sop` | Duyệt |
| Ban điều hành › Bảng điều hành | `dash-exec` | X |
| Ban điều hành › Hao hụt & nhà cung cấp | `dash-waste` | X |
| Ban điều hành › Chỉ số kinh doanh | `kpi-daily` | X |
| Khách hàng & NCC › Phản ánh khách hàng | `log-complaint` | S (IX) |
| Khách hàng & NCC › Nhà cung cấp & báo giá | `scm-supplier` | X |
| Khách hàng & NCC › Nguyên liệu | `scm-ingredient` | X |
| Kế hoạch kinh doanh › Món ăn | `menu-dish` | X |
| Kế hoạch kinh doanh › Menu món ăn | `menu-set` | X |
| Kế hoạch kinh doanh › Thực đơn tuần | `menu-menu` | X |
| Kế hoạch kinh doanh › Kế hoạch tuần | `week-plan` | X |
| Kế hoạch kinh doanh › Công thức chế biến | `menu-recipe` | X |
| Kho › Việc kho hôm nay | `scm-today` | X |
| Kho › Sơ chế hôm nay (tab của Việc kho hôm nay, không lên menu) | `scm-prep` | X |
| Kho › Tình trạng kho | `scm-inv-balance` | X |
| Kho › Chứng từ kho | `scm-docs` | X |
| Kho › Nhận hàng (tab của Chứng từ kho, không lên menu) | `scm-gr` | X |
| Kho › Trả hàng NCC (tab của Chứng từ kho, không lên menu) | `scm-supplier-return` | X |
| Sản xuất › Kế hoạch sản xuất | `prod-plan` | X |
| Sản xuất › Sổ sản xuất | `prod-book` | X (IX) |
| Chất lượng & ATTP › Ghi ATTP hôm nay | `qc-record` | S |
| Chất lượng & ATTP › Hậu kiểm QA | `qc-review` | S (IX) |
| Chất lượng & ATTP › Sự cố nhà cung cấp | `qc-supplier-issue` | Q |
| Chất lượng & ATTP › Sổ ATTP | `qc-book` | X (IX) |
| Chất lượng & ATTP › Bộ kiểm tra ATTP | `qc-checklist` | Q |
| Chất lượng & ATTP › Sổ kiểm tra hàng nhập (tab của Sổ ATTP, không lên menu) | `qc-inspection` | S (IX) |
| Chất lượng & ATTP › Kiểm tra theo ca / mẻ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-checklist-result` | S (IX) |
| Chất lượng & ATTP › Nhật ký nhiệt độ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-temperature` | S (IX) |
| Chất lượng & ATTP › Vệ sinh khay hộp (tab của Ghi ATTP hôm nay, không lên menu) | `qc-cleaning` | S (IX) |
| Giao vận › Giao hàng hôm nay | `log-route` | X |
| Giao vận › Sổ giao hàng | `log-execution` | X |
| Danh mục & tài liệu › Kho tri thức | `knowledge` | X |
| Danh mục & tài liệu › Hướng dẫn sử dụng | `user-guide` | X |
| Danh mục & tài liệu › 30 Thực đơn & Công thức | `knowledge?folder=30` | X |
| Danh mục & tài liệu › 40 Kho & Truy xuất | `knowledge?folder=40` | X |
| Danh mục & tài liệu › 45 ATTP | `knowledge?folder=45` | S |
| Danh mục & tài liệu › 50 Sản xuất | `knowledge?folder=50` | X |
| Danh mục & tài liệu › 55 Giao vận | `knowledge?folder=55` | X |
| Danh mục & tài liệu › 70 Nhân sự | `knowledge?folder=70` | X |
| Danh mục & tài liệu › 80 Đào tạo | `knowledge?folder=80` | X |
| Danh mục & tài liệu › 99 Mẫu | `knowledge?folder=99` | X |
| Danh mục & tài liệu › 15 Họp & giao ban | `knowledge?folder=15` | S (IX) |
| Danh mục & tài liệu › 80 › Hướng dẫn sử dụng | `knowledge?folder=80-hdsd` | X |
| Quản trị hệ thống › Giao xử lý câu hỏi trợ lý | `ai-tasks` | S |
<!-- MENU5:END -->

## 3. Việc trong ngày

| Khi nào | Việc | Màn |
|---|---|---|
| Hàng về | Kết luận QC đầu vào ngay sau khi kho tạo phiếu nhập | `qc-inspection` |
| Đầu / trong ca | Checklist ATTP theo ca (hạn làm hiện trên màn) | `qc-checklist-result` |
| Theo tần suất | Ghi nhiệt độ kho, tủ, khu chia suất | `qc-temperature` |
| Sau nấu | QC thành phẩm từng mẻ (sau khi bếp đo nhiệt độ lõi, ghi sản lượng) | `prod-batch` |
| Có sự cố NCC | Xử lý trong hạn (mặc định 2 ngày) | `qc-supplier-issue` |
| Khay thu hồi về | Kiểm tra → vệ sinh 6 bước → kết luận | `qc-cleaning` |

## 3b. Từ QA-1 (D-190): vận hành tự kiểm · QA hậu kiểm
Menu **Chất lượng & ATTP** còn 5 mục: **Ghi ATTP hôm nay** · **Hậu kiểm QA** · **Sự cố nhà cung cấp** · **Sổ ATTP** · Bộ kiểm tra. Hàng nhập, mẻ nấu, kiểm tra ca, nhiệt độ, vệ sinh khay **không chờ QA** – vận hành tự kiểm, QA hậu kiểm sau (không chặn hàng). Các mục 4.1 / 4.3 / 4.4 / 4.6 bên dưới giờ là tab của *Ghi ATTP hôm nay* (ghi) và *Sổ ATTP* (tra cứu); link cũ tự mở đúng tab.

**Hậu kiểm QA** (`#/qc-review` – trang đầu của QA):
1. Đầu trang: *n chờ hậu kiểm · n quá hạn (qua ca) · Hậu kiểm 7 ngày %*. 4 tab: **Cần hậu kiểm** · **Ngoài ngưỡng & khắc phục** · **Sự cố & phản ánh** · **Đã hậu kiểm**. Lọc Loại (Hàng nhập, Sơ chế, Mẻ nấu, Lưu mẫu, Kiểm tra ca, Nhiệt độ, Vệ sinh khay, Giao hàng), Ưu tiên; ‹ › đổi ngày.
2. Xem nhanh: chọn nhiều dòng → **Đạt n**; một dòng → **Đạt**. Bấm nhầm → **Hoàn tác** trên thông báo (trong vài giây) hoặc ở tab Đã hậu kiểm. Dòng do chính mình ghi không hậu kiểm được (người khác hậu kiểm). Bấm dòng → chứng từ gốc.
3. **Không đạt…** → nhập lý do + chọn ít nhất 1 hành động: *Lập sự cố NCC* / *Trả NCC phần còn lại* (hàng nhập, sơ chế – lô còn lại tự Tạm giữ); *Giao việc khắc phục* cho nhóm phụ trách khu (hạn 2 giờ / hết ca / 24 giờ – người nhận thấy thẻ "Khắc phục ATTP" ở Việc của tôi, bấm **Đã khắc phục** ghi đã làm gì); *Tạm giữ khẩn cấp* lô / mẻ – báo COO kèm truy xuất đơn / chuyến / khách.
4. Tab **Sự cố & phản ánh**: tạm giữ khẩn cấp (COO bấm **Thả** hoặc **Đề xuất hủy**, hạn 2 giờ), sự cố NCC đang mở, phản ánh khách về chất lượng / vệ sinh → **Mở** màn xử lý.

**Ghi ATTP hôm nay** (`#/qc-record` – Bếp, Kho, Tổ khay): tab Kiểm tra theo ca · Nhiệt độ · Vệ sinh khay – chỉ hiện tab / bộ kiểm tra của khu mình. Cách ghi như mục 4.3 / 4.4 / 4.6 (mặc định Đạt, "Đạt tất cả", Không đạt bắt buộc khắc phục). Việc kho hôm nay / Bếp hôm nay hiện chỉ số **n lượt ATTP đến hạn** – bấm mở Ghi ATTP hôm nay. Thông báo nhắc lượt đến hạn gửi theo khu.

**Sổ ATTP** (`#/qc-book`): 6 tab Hàng nhập · Kiểm tra ca / mẻ · Nhiệt độ · Vệ sinh khay · Lưu mẫu · Hậu kiểm QA; In sổ / Xuất Excel trong từng tab.

**Lô tạm giữ**: trang lô hiện *Khả dụng 0* (không xuất được). Trang lô / phiếu nhập có nút **Lập sự cố NCC** điền sẵn NCC + phiếu nhập + lô; ô Nhà cung cấp có ô tìm. Danh sách sự cố xếp Mới + quá hạn lên đầu, mới báo trước.

## 4. Thao tác từng bước

### 4.1 Kiểm tra hàng nhập – hàng chờ ở **Phê duyệt › Kiểm tra hàng nhập** + **Sổ kiểm tra hàng nhập** (`qc-inspection`, UI-6.29)
**Kết luận (QA)** – KHO-3.6 (D-184):
1. Mở **Phê duyệt › Kiểm tra hàng nhập** (`#/wf-inbox?type=qc-inspection`; sổ hiện khung vàng *N phiếu nhận hàng chờ kết luận → Mở hàng chờ*). Tab **Chờ kết luận** / **Đã kết luận (7 ngày)**, lọc NCC. Mỗi dòng = một phiếu nhận: số phiếu, NCC, giờ nhận, mặt hàng + nhiệt độ.
2. **Đạt** (một bấm) → mọi dòng của phiếu Đạt, hệ thống ghi sổ, lập lô; hàng cần sơ chế mà Kho để tích *Giao sơ chế* → tự sang Tổ sơ chế. Có **Hoàn tác** ngay sau khi bấm. Phiếu có dòng *Có điều kiện* / vượt ngưỡng / cần xác nhận không rã đông → **Đạt** mở form đầy đủ để xác nhận từng dòng.
3. **Không đạt…** → hộp chọn kết quả từng dòng (Không đạt / Đạt một phần + số đạt), **lý do** + ghi chú → hệ thống ghi sổ phần đạt, dòng không đạt tự lập **Sự cố NCC**.
4. Form kết luận đầy đủ: trang chi tiết phiếu nhận → **Kiểm tra & kết luận**.
- **Người kiểm** = nhân viên gắn với tài khoản đang kết luận (tự ghi). ⛔ **Người đã nhận hàng (lập phiếu) không được kết luận QA phiếu đó** – kể cả khi có quyền QA; QA đứng ở cửa kho không tự nhận hàng rồi tự kết luận.

**Sổ kiểm tra hàng nhập (chỉ xem):** mỗi dòng = một nguyên liệu trong phiếu nhận, **gom theo ngày** (mở / gập; "N phiếu · M dòng · K không đạt"; nút **In ngày**). Cột Giờ · Nguyên liệu (bảo quản) · NCC (+ số phiếu) · Lô kho · Hạn dùng · Nhận / đạt · Nhiệt độ (màu theo vùng + ngưỡng) · Cảm quan / bao bì · Kết quả · Người kiểm (hoặc **Tự đạt**) · In.
- Lọc: ô tìm (nguyên liệu, NCC, số lô, số phiếu); kỳ **Hôm nay · 7 ngày · Tháng này · Chọn khoảng**; Kết quả (gồm *Nhận có điều kiện*, *Chờ kết luận*); Bảo quản; NCC; **Chỉ nhiệt độ ngoài ngưỡng**. 4 thẻ: Lượt kiểm · Tỷ lệ đạt · Có điều kiện / Không đạt · Nhiệt độ ngoài ngưỡng.
- Bấm dòng → ngăn chi tiết (đủ tiêu chí, nhận xét, lô kho) + tab **Lô này đã đi đâu**; nút **Mở phiếu nhập**, **Truy xuất lô**, **In phiếu kiểm tra**.
- Tab **Theo nhà cung cấp**: phiếu, dòng kiểm, đạt, có điều kiện, không đạt, nhiệt độ ngoài ngưỡng, **tỷ lệ đạt** (thấp lên đầu), lần kiểm gần nhất; bấm NCC → lọc sổ.
- Đầu màn: **In sổ kiểm thực bước 1** (theo khoảng ngày đang xem) + **Xuất Excel**.
- **Không có nút Sửa / Xóa / Kết luận trên sổ.** Hồ sơ kiểm tra không sửa được (*Hồ sơ kiểm tra hàng nhập không sửa được sau khi kết luận – ghi bổ sung ở lô hoặc sự cố nhà cung cấp.*). Sai sau khi nhập kho → Tạm giữ lô, sự cố NCC hoặc Điều chỉnh tồn (có lý do).

Ngưỡng nhiệt độ nhận hàng:

| Kiểu bảo quản | Nhận | Nhận có điều kiện (bắt buộc lý do) | Loại (chỉ được Không đạt) |
|---|---|---|---|
| Mát (CHILLED) | ≤ 5 °C | 5 – 8 °C | > 8 °C |
| Đông lạnh (FROZEN) | ≤ −18 °C | −18 – −15 °C (+ xác nhận "không rã đông") | > −15 °C |

**Đạt một phần:** chọn Đạt một phần → hiện ô **Số đạt** (> 0 và nhỏ hơn số nhận) – chỉ phần đạt được nhập kho. **Hàng đông lạnh** nhận có điều kiện (−18 … −15 °C) → tick **Không có dấu hiệu rã đông** (bắt buộc).

### 4.2 Sự cố nhà cung cấp – `qc-supplier-issue` (UI-6.33)
- **Danh sách (DMTC-4.10):** tab **Tất cả · Mới · Đang xử lý · Quá hạn** (chỉ sự cố chưa xử lý xong, quá hạn xử lý theo hạn máy chủ tính); quá hạn luôn lên đầu + nhãn đỏ. Cột NCC · Mô tả ngắn (rê chuột xem đủ) · Loại · Mức độ · Phiếu nhập / đơn mua · Hạn xử lý · Phụ trách · Trạng thái (+ hướng xử lý). Lọc **Trạng thái · Nhà cung cấp** (có số sự cố từng NCC – thay thẻ "NCC nhiều sự cố nhất") **· Loại · Mức độ · Thời gian báo** (30 ngày qua / 31 – 90 ngày / trước 90 ngày); ô tìm mô tả, NCC, số phiếu, người phụ trách. Mở từ hồ sơ NCC (`?supplier=`) → đã lọc sẵn NCC đó.
- **Nút bước tiếp trên dòng:** **Nhận xử lý** (bạn là người phụ trách) → **Đã xử lý** (chọn **hướng xử lý**: Đổi hàng · Trả hàng · Trừ tiền thanh toán · Cảnh cáo nhà cung cấp · Khác + ghi chú bắt buộc) → **Đóng**; **Mở lại** (ghi lý do).
- Bấm dòng → ngăn chi tiết (mô tả đủ, chứng từ, hướng xử lý, tab **Lịch sử**). **Sửa** chỉ khi Mới / Đang xử lý (Loại, Mức độ, Mô tả, chứng từ).
- **Lập sự cố** (nút đầu màn): **Nhà cung cấp\*** · **Loại\*** (Chất lượng · Nhiệt độ · Giao trễ · Giao thiếu · Sai quy cách · Giấy tờ / hóa đơn · Khác) · **Mức độ** (Cao · Trung bình · Thấp) · **Mô tả\*** · Phiếu nhập / đơn mua của NCC đã chọn. Trạng thái Mới, hạn xử lý tự tính.
- Sự cố tự sinh khi ghi sổ phiếu nhập có dòng Không đạt / Đạt một phần (loại Chất lượng / Nhiệt độ).
- **Không xóa được** (*Sự cố nhà cung cấp là hồ sơ chất lượng… ghi nhầm thì đóng với hướng xử lý Khác, ghi chú 'Ghi nhầm'*). Sự cố quá hạn: hệ thống gửi 1 thông báo gộp / ngày cho QA, mua hàng.

### 4.3 Kiểm tra theo ca / mẻ – `qc-checklist-result` (UI-6.30 – kiểm thực bước 2)
Màn có 3 tab: **Hôm nay** · **Sổ kiểm tra** · **Tỷ lệ đạt**.

**Hôm nay (chỗ làm việc):**
1. Chọn ngày bằng ◀ ▶ (mặc định hôm nay). 4 thẻ: Lượt đến hạn · Đã làm · **Quá hạn** · **Lỗi trọng yếu đang mở**.
2. **Ma trận Bộ kiểm tra × Ca**: mỗi ô "đã ghi / số tiêu chí" + giờ hạn; màu: Chưa đến hạn · Đến hạn (xanh dương) · **Quá hạn (đỏ)** · Đạt hết (xanh lá) · Có lỗi (cam) · **Có lỗi trọng yếu (đỏ)** + "Giữ mẻ: …". Cột ca đang chạy tô nổi. Hạn = giờ xuất bếp của ca + độ lệch của bộ (Sơ chế −150′, Vệ sinh khu sơ chế −90′, Làm lạnh nhanh −20′, Vệ sinh bếp +90′).
3. Chỉ hiện bộ ghi ở màn này; bộ **công đoạn / lưu mẫu** ghi ở **Mẻ nấu**, **vệ sinh khay** ở **Vệ sinh khay hộp**.
4. Bấm ô → **form kiểm tra**: tiêu chí theo thứ tự, kết quả **mặc định Đạt**, nút **Đạt tất cả**; ô **Giá trị đo** chỉ ở tiêu chí có chuẩn đo; **Không đạt** → bắt buộc **hành động khắc phục**.
5. Tiêu chí **trọng yếu** Không đạt → khối **Mẻ bị ảnh hưởng**: tick mẻ của ca (mẻ Đang nấu / Chờ QC được tick sẵn) **hoặc** tick **Không ảnh hưởng mẻ nào** + lý do (bắt buộc). **Ghi kết quả** → mẻ được chọn **bị giữ** (Đạt → Chờ QC + tạm giữ; Đã đóng gói → chặn xuất chuyến) – thông báo ghi rõ "Mẻ bị giữ: …"; hệ thống gửi thông báo 🔴 tới QA, trưởng ca, bếp trưởng, COO.
6. Kiểm lại sau khắc phục: mở lại ô, đổi tiêu chí sang **Đạt** → các mẻ đang bị giữ vì tiêu chí đó được mở chặn. Chỉ ghi tiêu chí thay đổi (kiểm lại = ghi lần mới, không sửa lần cũ).
- Lượt quá hạn: hệ thống gửi **1 thông báo gộp theo ca** "⏰ Kiểm tra ATTP quá hạn" cho trưởng ca + QA.
- Lỗi: *Có tiêu chí trọng yếu Không đạt – chọn mẻ bị ảnh hưởng (mẻ sẽ bị giữ) hoặc ghi lý do không ảnh hưởng mẻ nào*, *Tiêu chí … KHÔNG ĐẠT – bắt buộc ghi hành động khắc phục*, *Bộ kiểm tra … ghi ở màn Mẻ nấu …*.

**Sổ kiểm tra (chỉ xem – hồ sơ kiểm thực bước 2):** mỗi dòng = một tiêu chí đã ghi, **gom theo ngày** (mở / gập, "N lượt · M tiêu chí · K không đạt", nút **In ngày**). Cột Giờ ghi · Ca · Bộ kiểm tra · Tiêu chí (nhãn **Trọng yếu**, **Kiểm lại**) · Giá trị đo (+ chuẩn) · Kết quả · Khắc phục · Mẻ bị giữ · Người kiểm. Ô tìm + kỳ **Hôm nay · 7 ngày · Tháng này · Chọn khoảng** + lọc Bộ · Ca · Kết quả · **Chỉ lỗi trọng yếu**. Đầu màn **In sổ kiểm thực bước 2** + **Xuất Excel**. Không có Sửa / Xóa. Điện thoại: thẻ gọn.

**Tỷ lệ đạt:** biểu đồ tỷ lệ đạt 30 ngày theo bộ (kết quả mới nhất mỗi tiêu chí trong ngày / ca) + bảng **tiêu chí hay Không đạt nhất** (số lần, lần gần nhất).

### 4.3b Bộ kiểm tra – tab "Bộ kiểm tra" trong Kiểm tra theo ca / mẻ (UI-6.33)
Mục "Bộ kiểm tra ATTP" không còn trên menu – mở tab **Bộ kiểm tra** (người có quyền bộ kiểm tra; link cũ `#/qc-checklist` mở tab này).
- Danh sách: Mã (+ nhãn **Bộ hệ thống**), Tên, Khu vực, Tần suất, Số tiêu chí, Trạng thái; bấm 👁 → tab **Tiêu chí** (thêm / sửa / xếp thứ tự; tiêu chí đã có kết quả chỉ đổi thứ tự / mô tả).
- **Tạo mới:** Tên\*, Khu vực (Bếp · Khu sơ chế · Đóng gói / khay hộp · Kho · Giao hàng), Tần suất (Mỗi ca · Mỗi mẻ · Mỗi ngày · Mỗi tuần), hiệu lực, ghi chú – **mã tự sinh** từ tên (BKT_…), phiên bản 1.
- **Bộ hệ thống** (sơ chế, vệ sinh khu sơ chế, làm lạnh nhanh, vệ sinh bếp, vệ sinh khay, công đoạn, kiểm soát mẻ / thành phẩm): không đổi mã, không ngừng dùng, không xóa – sửa nội dung bằng **Tạo phiên bản mới**.
- **Tạo phiên bản mới:** chọn ngày áp dụng (từ ngày mai) → chép toàn bộ tiêu chí sang phiên bản mới; bản cũ hết hiệu lực ngày trước đó. Kiểm tra theo ca tự dùng bản có hiệu lực theo ngày.
- Hạn làm: bộ hệ thống theo giờ xuất bếp (Sơ chế −150′, Vệ sinh khu sơ chế −90′, Làm lạnh nhanh −20′, Vệ sinh bếp +90′); **bộ tự tạo – trong ca (hạn = hết ca)**.

### 4.4 Nhật ký nhiệt độ – `qc-temperature` (UI-6.31)
3 tab: **Hôm nay** · **Sổ nhiệt độ** · **Biểu đồ**.

**Hôm nay:** ngày ◀ ▶ + nhãn **ca đang chạy** + nút to **Ghi một lượt**. 4 thẻ: Khu đang ngoài ngưỡng · **Đến giờ chưa đo (ca này)** · **Cảm biến mất tín hiệu** · Lần ngoài ngưỡng 7 ngày (đã khắc phục / còn mở).
- Khối **Cần xử lý ngay**: khu ngoài ngưỡng chưa khắc phục → **Đo lại & ghi khắc phục**; khu đến giờ chưa đo / cảm biến mất tín hiệu → **Đo tay ngay**.
- **Chờ đo lại (FIX-E2E-1.4):** ghi hành động khắc phục **chưa** là xong – khu giữ trạng thái **Ngoài ngưỡng – chờ đo lại** (vẫn đếm ở thẻ "Khu đang ngoài ngưỡng", nằm trong "Cần xử lý ngay", nút **Đo lại**) tới khi có một lần đo **trong ngưỡng**. Dòng nhắc hiện hạn đo lại = giờ đo ngoài ngưỡng + `TemperatureRecheckMinutes` (mặc định 30 phút); quá hạn ghi "quá hạn đo lại".
- Mỗi khu một thẻ: nhiệt độ mới nhất, ngưỡng, giờ đo, nhãn **Cảm biến** / **Ghi tay**, đường 24 giờ (dải xanh = ngưỡng), trạng thái (Đạt · Ngoài ngưỡng chưa khắc phục · Đến giờ chưa đo · Cảm biến mất tín hiệu). Bấm thẻ → tab Biểu đồ của khu.
- **Lịch đo:** khu không có cảm biến (hoặc cảm biến mất tín hiệu) phải đo **ít nhất 1 lần mỗi ca**; quá **60 phút đầu ca** chưa đo → "Đến giờ chưa đo" + thông báo trưởng ca, QA (1 tin / ca). Cảm biến quá **30 phút** không gửi số → "Cảm biến mất tín hiệu" + thông báo (1 lần / khoảng mất) – đo tay khu đó tới khi có lại.

**Ghi một lượt:** mỗi khu ghi tay (và khu cảm biến đang mất tín hiệu) một dòng – ngưỡng, lần trước, ô nhiệt độ to; nhập là tô xanh / đỏ ngay; ngoài ngưỡng → **hành động khắc phục bắt buộc**; để trống = chưa đo khu đó; **Lưu cả lượt** (một lần). Loại đo tự theo loại khu, giờ đo = lúc lưu. Ngoài ngưỡng → thông báo trưởng ca + QA.
- **Đo lại & ghi khắc phục:** ghi **lần đo mới** kèm khắc phục (không sửa lần cũ). Lần ngoài ngưỡng được coi **đã khắc phục** khi có khắc phục hoặc có lần đo sau trong ngưỡng của cùng khu.

**Sổ nhiệt độ (chỉ xem):** gom theo ngày (số lần đo / ngoài ngưỡng, nút **In ngày**); cột Giờ · Khu vực / đối tượng · Loại đo · Nhiệt độ · Ngưỡng · Kết quả · Người đo / nguồn ("Cảm biến <mã>") · Khắc phục. Ô tìm + kỳ (Hôm nay · 7 ngày · Tháng này · Chọn khoảng) + lọc khu, nguồn, **Chỉ ngoài ngưỡng**, **Gồm lõi mẻ / giao hàng / nhận hàng** (mặc định tắt; bật thì có link mở mẻ / lô). **In sổ nhiệt độ** + **Xuất Excel**. Không Sửa / Xóa.

**Biểu đồ:** một biểu đồ cho khu đã chọn – **48 giờ / 7 ngày / 30 ngày**, dải ngưỡng, điểm ngoài ngưỡng tô đỏ.
- Nhiệt độ lõi mẻ, giao hàng, nhận hàng ghi ở màn Mẻ nấu / Chuyến giao hàng / Nhận hàng (*Nhiệt độ «…» ghi ở màn …*).

### 4.5 QC thành phẩm (mẻ) – `prod-batch`
Bấm thẻ mẻ trên **bảng điều độ** (ngày × ca × dây chuyền) → ngăn chi tiết:
- Tab **Nguyên liệu & an toàn**: điều kiện còn thiếu (đỏ), ngưỡng nhiệt độ lõi ≥ 70 °C, lưu mẫu, đã xuất nguyên liệu chưa, sản lượng, công đoạn, nhiệt độ lõi, lưu mẫu, hao hụt.
- Mẻ **Chờ QC**: **Ghi lưu mẫu**, **QC: PASS**, **HOLD**, **REJECT** (HOLD / REJECT bắt buộc ghi chú).
  - PASS → **Đạt**; HOLD → giữ ở Chờ QC (Tạm giữ); REJECT → **Không đạt** (tự ghi hao hụt "QC loại").
- Mẻ **Đạt**: **Loại mẻ** (nếu phát hiện sau), **Tạo lệnh đóng gói**.
- *Mẻ … chưa đạt điều kiện ATTP: Chưa đo nhiệt độ lõi / Nhiệt độ lõi … dưới ngưỡng 70 °C / Chưa ghi sản lượng mẻ / Tiêu chí ATTP trọng yếu chưa đạt…*.

### 4.6 Vệ sinh khay hộp – `qc-cleaning` (UI-6.32)
Một màn cho cả việc kiểm tra khay thu hồi và vệ sinh 6 bước (mục "Kiểm tra vệ sinh" và "Kiểm tra khay hộp thu hồi" đã ẩn – link cũ mở màn này). 2 tab: **Hôm nay** · **Sổ vệ sinh**.

**Đầu màn:** ngày ◀ ▶; thanh **Khay sạch cho ngày mai** theo loại bao bì: *sẵn sàng / cần (suất đã chốt ngày mai × khay mỗi suất) – thiếu N* (đỏ) · đang vệ sinh · chờ kiểm tra. Tồn khay sạch đầu kỳ ghi ở **Sổ bao bì** (loại "Sẵn sàng dùng lại"). 4 thẻ: Chờ kiểm tra · Đang vệ sinh · Hoàn tất hôm nay (đạt / tổng) · Tỷ lệ đạt 7 ngày.

**Hôm nay – 3 cột:**
1. **Chờ kiểm tra** (phiếu thu hồi Đã thu hồi: khách, loại, đơn giao, giờ thu, phải thu / thu về / hỏng / thiếu) → **Kiểm tra**: chọn kết quả một chạm (Đủ / Thiếu / Hỏng / Bẩn / Không đạt – gợi ý sẵn Thiếu khi thu về ít hơn, Hỏng khi có hỏng), số hỏng / thiếu điền sẵn, **người kiểm = tài khoản đang đăng nhập**, ghi chú bắt buộc khi khác Đủ → **Ghi kiểm tra & lập mẻ** (khay dùng được tự vào mẻ vệ sinh mới).
2. **Đang vệ sinh** (mẻ: số, khách, loại, số lượng, thanh 6 bước, "Bước x/6 · người phụ trách") → **Ghi bước**: bước đã ghi hiện Đạt + người / giờ; bước còn lại **mặc định Đạt**; bước khử khuẩn **hóa chất điền sẵn** theo lần ghi gần nhất; Không đạt → khắc phục bắt buộc (khóa kết luận).
   - **Lưu bước đã làm** – ghi lần lượt tới bước Không đạt đầu tiên.
   - **Đạt tất cả & kết luận** – một chạm: ghi Đạt mọi bước còn lại + kết luận Đạt → khay vào sổ bao bì "sẵn sàng dùng lại". Bị chặn khi mẻ có bước Không đạt.
3. **Hoàn tất hôm nay**: Đạt – sẵn sàng / Không đạt + lý do + **Vệ sinh lại** (lập mẻ mới đúng số khay của mẻ không đạt).

**Sổ vệ sinh (chỉ xem):** gom theo ngày (số mẻ, số không đạt, **In ngày**); cột Giờ kết luận · Mẻ · Khách · Loại · Số lượng · Kết quả · Hóa chất khử khuẩn · Người làm · Khắc phục; tìm + kỳ (Hôm nay · 7 ngày · Tháng này · Chọn khoảng) + lọc kết quả; bấm số mẻ → đủ 6 bước (người, giờ, hóa chất, số lần ghi). **In sổ vệ sinh** + **Xuất Excel**. Không Sửa / Xóa.

## 5. Trạng thái

| Chứng từ | Luồng |
|---|---|
| Kiểm tra hàng nhập (dòng) | Đạt / Đạt một phần / Không đạt / Chờ kết luận (+ nhãn "Có điều kiện") |
| Sự cố NCC | Mới → Đang xử lý → Đã xử lý → Đóng (Đã xử lý ↔ Mở lại) |
| Checklist (tiêu chí) | PASS / FAIL |
| Mẻ | Kế hoạch → Đang nấu → Chờ QC → Đạt / Không đạt → Đã đóng gói; QC: Đạt / Tạm giữ / Từ chối |
| Mẻ vệ sinh | Đang vệ sinh → Hoàn tất (Đạt – sẵn sàng dùng lại / Không đạt – vệ sinh lại) |
| Thu hồi khay | Chờ thu hồi → Đã thu hồi → Đã kiểm tra |

## 6. Lỗi / cảnh báo thường gặp

| Thông báo | Cách xử lý |
|---|---|
| Chưa kết luận đủ các dòng / Nhập lý do cho dòng HOLD/REJECT | Chọn kết quả mọi dòng, ghi lý do |
| {NL}: nhiệt độ nhận … > … °C (vùng loại) – chỉ được kết luận KHONG_DAT | Chọn REJECT |
| {NL}: nhiệt độ nhận … vượt ngưỡng … – kết luận KHONG_DAT hoặc ghi lý do chấp nhận | Ghi lý do / hành động khắc phục |
| {NL}: hạn dùng … trước ngày nhận – chỉ kết luận KHONG_DAT | Chọn REJECT |
| {NL}: DAT_MOT_PHAN cần số lượng đạt > 0 và < số nhận | Dòng HOLD: nhập Số lượng đạt nhỏ hơn số nhận |
| Không chuyển sự cố từ … sang … | Bước chuyển không hợp lệ |
| Chuyển Đã xử lý phải ghi cách xử lý | Nhập cách xử lý |
| Tiêu chí bắt buộc chưa có kết quả: … | Ghi đủ tiêu chí |
| Nhiệt độ ngoài ngưỡng của khu vực – nhập hành động khắc phục | Nhập khắc phục |
| Bước … chưa làm được: bước trước … chưa ĐẠT | Làm bước trước |
| Bước …: phải ghi hóa chất đã dùng | Nhập hóa chất |
| Mẻ vệ sinh … chưa ĐẠT đủ các bước | Làm đủ trước khi kết luận Đạt |

## 7. Trên điện thoại (bot Telegram đã ngừng từ 21/12/2026 – D-208)

- Mở web trên điện thoại (giao diện co giãn): việc hôm nay ở **Trang chủ** và **Việc của tôi**; thao tác làm trên các màn ở mục 2 – 4.
- Checklist ATTP, mẻ đang giữ, lô chờ QC đầu vào, cảnh báo ATTP, lô vệ sinh hôm nay: làm / xem trên các màn ở mục 2 – 4.
- Thông báo 🔴 (qua thông báo web (`00_CHUNG.md` mục **Thông báo sau khi bỏ bot**)): lỗi trọng yếu checklist, nhiệt độ lõi < 70 °C, nhiệt độ kho (IoT) ngoài ngưỡng, QC đầu vào không đạt.
- Nút **Nhận xử lý / Đã xử lý** trên thẻ sự cố chỉ có ở bot cũ, **chưa có trên web** (GAP-BOTOFF-4, chờ hộp Thông báo): cảnh báo vẫn **leo thang COO sau 10′** như cũ; xử lý trực tiếp trên màn liên quan (mẻ, checklist, lô).

## 8. Chứng từ kho (KHO-4, D-185) – `scm-docs`
- QA thấy 2 tab: **Nhận hàng** (phiếu nhận, kết quả QC) và **Trả NCC** (hàng Không đạt trả nhà cung cấp) – chỉ xem. Kết luận QA vẫn ở Phê duyệt › Kiểm tra hàng nhập.
