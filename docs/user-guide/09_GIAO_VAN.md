---
screens: [hr-my, crm-customer, crm-order, prod-plan, qc-temperature, log-packing-order, log-route, log-execution, log-packaging-ledger, log-vehicle, log-complaint]
roles: [OPS-LOG]
updated: 2026-11-28
---
# 09 – Giao vận (điều phối, tài xế, thu hồi khay)

## 1. Bạn là ai

- Nhóm quyền: **OPS-LOG** (1.4 Điều phối giao nhận – điều phối viên) · **OPS-DRV – Tài xế** (GH-2, D-198 f: chỉ Chuyến của tôi + Việc của tôi + Hướng dẫn; tài xế cũ thuộc OPS-LOG giữ nguyên quyền).
- Bot: đã ngừng (D-208) – làm việc trên web (mở được trên điện thoại), tin nhận qua thông báo (mục 7). Tài xế dùng web trên điện thoại.
- Việc chính: lập đơn giao, lập chuyến nhiều xe theo khu vực, sắp điểm dừng, xếp hàng lên xe, xuất bến (đo nhiệt độ ≥ 60 °C), đến điểm, bàn giao + POD / giao thất bại, thu hồi khay hộp, sổ bao bì, phản ánh về giao hàng.

## 2. Màn hình được dùng

<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->
Quyền theo ma trận D-79 (đủ 20 nhóm: `docs/claude/MENU5_MATRIX.md`).

| Menu › Mục | screen-id | OPS-LOG | OPS-DRV |
|---|---|---|---|
| Trang chủ › Trang chủ | `home` | X | X |
| Trang chủ › Giao việc | `wf-task` | X + Thêm | X |
| Trang chủ › Trợ lý | `ai-bot-tro-ly` | X | — |
| Phê duyệt › Xếp xe chưa đủ hàng | `wf-inbox?type=log-load-short` | Duyệt | — |
| Phê duyệt › Lệnh của agent | `wf-inbox?type=ai-agent-cmd` | Duyệt | — |
| Phê duyệt › Duyệt SOP | `wf-inbox?type=kb-sop` | Duyệt | — |
| Khách hàng & NCC › Khách hàng | `crm-customer` | X | — |
| Khách hàng & NCC › Phản ánh khách hàng | `log-complaint` | S | — |
| Kế hoạch kinh doanh › Thực đơn tuần | `menu-menu` | X | — |
| Kế hoạch kinh doanh › Đăng ký suất tuần | `crm-order-week` | X | — |
| Kế hoạch kinh doanh › Đơn hàng theo ngày | `crm-order` | X | — |
| Kế hoạch kinh doanh › Kế hoạch tuần | `week-plan` | X | — |
| Sản xuất › Kế hoạch sản xuất | `prod-plan` | X | — |
| Sản xuất › Chia suất & đóng gói | `log-packing-order` | X | — |
| Chất lượng & ATTP › Ghi ATTP hôm nay | `qc-record` | S | — |
| Chất lượng & ATTP › Sổ ATTP | `qc-book` | X (IX) | — |
| Chất lượng & ATTP › Kiểm tra theo ca / mẻ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-checklist-result` | S | — |
| Chất lượng & ATTP › Nhật ký nhiệt độ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-temperature` | S | — |
| Giao vận › Kế hoạch giao vận | `log-plan` | S | — |
| Giao vận › Giao hàng hôm nay | `log-route` | S | — |
| Giao vận › Chuyến của tôi | `log-my-trip` | Sửa | S |
| Giao vận › Sổ giao hàng | `log-execution` | S | — |
| Giao vận › Khay hộp theo khách (tab của Sổ giao hàng, không lên menu) | `log-packaging-ledger` | S | — |
| Kế toán › Đối soát suất ăn | `crm-reconciliation` | X | — |
| Danh mục & tài liệu › Danh mục | `sys-catalog` | X | — |
| Danh mục & tài liệu › Kho tri thức | `knowledge` | X | X |
| Danh mục & tài liệu › Xe giao hàng | `log-vehicle` | Q | — |
| Danh mục & tài liệu › Loại hộp / khay | `log-packaging-type` | S | — |
| Danh mục & tài liệu › Định mức bao bì | `log-packaging-norm` | X | — |
| Danh mục & tài liệu › Hướng dẫn sử dụng | `user-guide` | X | X |
| Danh mục & tài liệu › 20 Kinh doanh & Hợp đồng | `knowledge?folder=20` | X | — |
| Danh mục & tài liệu › 45 ATTP | `knowledge?folder=45` | X | — |
| Danh mục & tài liệu › 55 Giao vận | `knowledge?folder=55` | S | — |
| Danh mục & tài liệu › 70 Nhân sự | `knowledge?folder=70` | X | X |
| Danh mục & tài liệu › 80 Đào tạo | `knowledge?folder=80` | X | X |
| Danh mục & tài liệu › 99 Mẫu | `knowledge?folder=99` | X | X |
| Danh mục & tài liệu › 15 Họp & giao ban | `knowledge?folder=15` | X (IX) | — |
| Danh mục & tài liệu › 80 › Hướng dẫn sử dụng | `knowledge?folder=80-hdsd` | X | X |
| Quản trị hệ thống › Giao xử lý câu hỏi trợ lý | `ai-tasks` | S | — |
<!-- MENU5:END -->

## 3. Việc trong ngày

> **GH-1 (D-194, 13/12/2026): giao hàng theo ca.** Mỗi đơn hàng × ca = một đơn giao; **một chuyến chỉ chở một ca**. Ca nào chia đủ thực đơn thì xếp xe đi ngay, không chờ ca khác. Một xe chạy được nhiều chuyến trong ngày (mỗi ca một chuyến).

| Thời điểm | Việc | Màn |
|---|---|---|
| Sau giờ chốt đơn | Hệ thống **tự lập chuyến theo từng ca** (xe dùng lại cho ca sau); kiểm chuyến "Chưa có tài xế" → **Xe / tài xế…** | Giao hàng hôm nay |
| Bếp chia xong món của ca | Điểm giao "Đủ thực đơn" của ca → **Xếp lên xe** | Giao hàng hôm nay › Xếp xe |
| Xếp xong | Tài xế **Đếm và nhận suất** (ghi tổng số suất trên xe; điều phối nhận thay được bằng **Nhận suất…**) | Chuyến của tôi / Giao hàng hôm nay |
| Giờ xuất bến của ca | **Xuất bến…** – đo nhiệt độ thùng ≥ 60 °C (dưới ngưỡng: ghi khắc phục, đo lại) | Giao hàng hôm nay / Chuyến của tôi |
| Trên đường | Tài xế: **Giao suất** và **Thu khay** ở từng điểm, **điểm nào trước cũng được**; hoặc **Không giao được** | Chuyến của tôi (điện thoại) |
| Hết điểm / hết giờ | **Kết thúc chuyến…** – điểm chưa giao sang Cần giao lại (ghi lý do), khay chưa lấy sang **Khay chờ thu** | Chuyến của tôi / Giao hàng hôm nay |
| Khay để lượt sau | Giao một tài xế đi lấy (tài xế nào lấy cũng được) | Giao hàng hôm nay › Khay chờ thu · Chuyến của tôi › Khay cần lấy |
| Có điểm thất bại | Giao lại bằng chuyến **cùng ca** hoặc lập chuyến mới của ca | Giao hàng hôm nay › Cần giao lại |
| Cuối ngày / tra cứu | Chuyến theo tuần, sổ giao nhận, bản đồ | Sổ giao hàng |

## 4. Thao tác từng bước

### 4.0 Kế hoạch giao vận – `log-plan` (lập xe cả tuần – GV-2 / GV-3, D-213)
Quản lý giao vận (OPS-LOG) lập; COO duyệt; Kinh doanh / Ban điều hành chỉ xem. **Mọi cảnh báo chỉ để lưu ý – không chặn** gửi duyệt hay công bố.
1. **Các tuần** – từ 2 tuần trước tới 8 tuần sau: số điểm / khách / suất đăng ký, trạng thái kế hoạch (Nháp · Chờ duyệt · Trả lại · Đã duyệt · Đã công bố), số chuyến, xe nhà / thuê, cảnh báo. Tuần chưa lập → **Lập**.
2. **Lập kế hoạch tuần** – chọn tuần, các ngày, cách xếp điểm mới: *Theo tuyến cố định – điểm mới để tôi tự xếp* hoặc *Xếp điểm mới vào xe gần nhất* (cần tọa độ). Số suất lấy từ đăng ký suất / đơn của tuần.
3. Trang kế hoạch có 5 tab:
   - **Cả tuần** – mỗi ngày × ca: số chuyến, suất đã xếp / cần giao, thanh tải (đỏ = quá sức chở), chấm cảnh báo. Bấm ô để mở **Theo ngày**.
   - **Theo ngày** – ‹ › đổi ngày, nút ca. **Thêm chuyến** (xe nhà hoặc **Xe thuê ngoài mới…**: tên nhà xe + số suất chở được; tài xế trong danh sách hoặc tên tài xế xe thuê), **Chép sang ngày khác…** (chép xe, tài xế, nhóm điểm, thứ tự; số suất theo ngày được chép tới), **San tải tự động…** (đề xuất chuyển ít điểm nhất để không xe nào quá tải – xem trước rồi **Áp dụng đề xuất**). Ca chưa có kế hoạch → **Lập ca này theo tuyến cố định** / **Xếp xe gần nhất**.
     - Điểm **chưa có xe**: nút **Xếp vào <xe gợi ý>** (xe có điểm gần nhất, đường chim bay), ô chọn xe khác, **Gần nhất cả tuần** (xếp điểm vào xe gần nhất ở mọi ngày × ca còn thiếu).
     - Mỗi chuyến: ▲▼ đổi thứ tự, **Chuyển xe…** / **Bỏ khỏi xe**, **Xe / tài xế…** (xe, tài xế, giờ xuất bến, vòng), **Sắp theo đường đi** (gần nhất trước, cần tọa độ), **Chạy thêm vòng** (cùng xe, vòng sau), **Xóa chuyến** (điểm về "chưa có xe"), **Xem trên bản đồ** (Google Maps theo thứ tự điểm). Điểm có đơn đổi số hiện "đơn hiện n".
   - **Xe & tài xế** – bảng xe × ngày: ca, vòng, tài xế, số suất; xe đang bảo trì / ngừng ghi đỏ.
   - **Cảnh báo** – thiếu xe, quá tải, chưa có tài xế, tài xế nghỉ phép, xe bảo trì, trùng chuyến, điểm chưa có xe → **Mở ca này**.
   - **Nhật ký** – ai lập / sửa / gửi / duyệt / công bố, lúc nào.
4. **Gửi duyệt…** (ghi chú tùy chọn) → **Chờ duyệt** (khóa sửa; **Rút lại** để sửa tiếp). COO duyệt ở **Phê duyệt › Kế hoạch giao vận** hoặc ngay trên trang (**Duyệt** / **Trả lại** – lý do bắt buộc, hiện ở đầu trang cho người lập).
5. **Công bố…** – tài xế thấy lịch ở **Chuyến của tôi › Lịch tuần**; hệ thống lập chuyến giao (`log-route`) cho các ngày đã chốt đơn theo đúng xe / tài xế / thứ tự kế hoạch (ngày chưa chốt đơn lập sau khi chốt). Được công bố cả khi chưa duyệt (**Công bố ngay (chưa duyệt)** – nhật ký ghi rõ "chưa được duyệt").
6. Sửa kế hoạch đã công bố → nhãn **Có thay đổi chưa áp dụng**: **Gửi duyệt lại** hoặc **Áp dụng luôn**.
7. **Đơn đổi số** sau khi lập: khung "n điểm có đơn đổi số" → **Cập nhật theo đơn** (lấy số mới) hoặc **Giữ số kế hoạch** (ẩn khung trên máy này).
8. Tab **Tuyến cố định** (ở danh sách): nhóm điểm thường đi cùng xe theo ca – tên, ca, xe / tài xế mặc định, điểm theo thứ tự đi (▲▼ ✕). Tab **Tọa độ gợi ý**: vị trí trung bình từ GPS các lần giao → chọn điểm → **Dùng tọa độ đã chọn** (giúp gợi ý xe gần nhất / sắp đường đi).
- Sức chở xe lưu theo kg; quy ra suất bằng `BusinessRules:DeliveryKgPerMeal` (trống = sức chở ghi theo suất).

### 4.1 Giao hàng hôm nay – `log-route` (GH-1, gộp Điều phối giao hàng + phần điều phối của Theo dõi giao hàng)
1. Chọn **ngày** (‹ ›) và **ca** (Sáng / Trưa / Tối / Đêm; dữ liệu cũ chưa tách ca hiện "Chuyến cũ (cả ngày)"). Đầu trang: "x / y điểm đủ thực đơn" và "x / y chuyến đã xuất bến" **của ca đang chọn**.
2. 5 tab: **Xếp xe** · **Đang giao** · **Cần giao lại** · **Đã xong** (số trên tab là của ca đang chọn) · **Khay chờ thu** (mọi điểm còn khay sau khi chuyến kết thúc – không theo ca).
3. **Xếp xe** – nhóm theo chuyến của ca (xe, tài xế, giờ xuất bến, x/y điểm đủ): mỗi điểm giao có suất của ca, giờ giao, "Đủ thực đơn" hoặc "Còn thiếu" + món thiếu (chỉ tính **món của ca đó**).
   - **Xe / tài xế…** – đổi xe hoặc gán tài xế cho chuyến chưa xuất bến (chỉ cảnh báo xe bận khi xe đã có chuyến **cùng ca**).
   - **Chuyển xe…** – chuyển điểm giao sang chuyến khác **cùng ca** (khác ca bị chặn).
   - **Xếp lên xe** – đủ thực đơn của ca là xếp được. Chưa đủ → hộp liệt kê điểm / món thiếu; người có quyền **Phê duyệt › Xếp xe chưa đủ hàng** có thể **Xếp có điều kiện** (lý do bắt buộc).
   - **Nhận suất…** (GV-1, D-213 f – sau khi xếp, trước xuất bến): tổng số suất đếm được trên xe; khác số đã xếp → ghi số từng điểm (tổng phải khớp) + lý do. Tài xế tự làm ở Chuyến của tôi; điều phối làm thay cho xe ngoài / tài xế không có tài khoản. Đếm lại được tới lúc xuất bến. Chưa nhận suất thì máy chủ chặn xuất bến.
   - **Xếp có điều kiện** (D-213 o): chuyến được duyệt xếp thiếu món chỉ cần các món **có trên xe** đã đóng gói + lưu mẫu, không đòi đủ mẻ của cả ca. Vẫn chặn khi chưa lưu mẫu / dưới 60 °C.
   - **Xuất bến…** (sau khi nhận suất) – nhiệt độ thùng; dưới 60 °C bắt ghi hành động khắc phục. Máy chủ chặn khi mẻ **của ca chuyến** chưa đóng gói xong / chưa lưu mẫu, hoặc lần đo cuối dưới ngưỡng.
4. **+ Lập chuyến** – bắt buộc chọn **Ca**; chọn xe (ẩn xe Ngừng / [DEMO]), tài xế, giờ xuất bến (trống = giờ giao sớm nhất của ca − thời gian vận chuyển); danh sách điểm chưa gán / cần giao lại **của ca** (mặc định chọn hết).
   - **Lập chuyến giống lần trước…** (GH-2.5 – khách có lịch xe cố định): chọn **Ca** và **Chép từ** (mặc định cùng thứ tuần trước nếu hôm đó có chuyến của ca, không có thì lần giao gần nhất cùng ca; chọn được ngày khác trong danh sách) → hộp xem trước từng chuyến: xe, tài xế, giờ xuất bến, số suất, điểm giao theo thứ tự → **Lập n chuyến**.
   - Chép đúng **xe, tài xế, nhóm điểm giao, thứ tự điểm, giờ xuất bến / về** (vd 03:30) – nên mốc chia suất và dòng Việc của tôi của Bếp tính theo giờ xuất bến thật. Điểm lần trước không có đơn hôm nay → bỏ; điểm có đơn nhưng lần trước không có (điểm mới) → **Chưa gán chuyến** (gán tay bằng Gán chuyến… hoặc + Lập chuyến); xe lần trước đang Bảo trì / Ngừng hoặc đã có chuyến cùng ca → báo, điểm của xe đó để Chưa gán chuyến; tài xế nghỉ việc / trùng giờ → chuyến chưa có tài xế (gán ở Xe / tài xế…).
   - Ca chưa có chuyến nào vẫn hiện trên nút Ca kèm số đơn đã chốt chờ xếp.
   - Ca đã có chuyến **tự lập theo khu vực sau chốt đơn** (còn Kế hoạch, chưa xếp hàng, chưa giao) → hộp hiện ô **Thay n chuyến kế hoạch của ca (CX-…)**: tích → xem trước tính như đã thay, **Lập** sẽ xóa các chuyến đó và xếp lại điểm theo lần trước (chuyến đã xếp hàng / đã có sự kiện giao giữ nguyên). Không cần quyền Xóa chuyến (PROPOSED – anh xác nhận). Nơi xếp xe hoàn toàn theo lịch cố định có thể tắt tự lập chuyến sau chốt (`BusinessRules:DeliveryAutoPlanAfterLock = false`).
5. **Đang giao** – mỗi dòng một chuyến (nút **Kết thúc chuyến…**): dải điểm theo thứ tự (xám chờ, xanh dương đã đến, xanh lá đã giao, đỏ thất bại, cam trễ), nhiệt độ xuất bến (lần đo cuối trước khi xuất), "Điểm n trễ (hẹn HH:mm)". **Trễ tính theo giờ của ca**: khung nhận của điểm nếu nằm trong ca, không thì giờ bắt đầu ca.
6. **Cần giao lại** – điểm giao thất bại (lý do, từ chuyến nào): giao lại bằng chuyến cùng ca, hoặc **Lập chuyến** mới của ca.
7. **Đã xong** – chuyến đã giao xong phần suất: giờ xuất bến → về, điểm đã giao, nhiệt độ, khay thu, "n điểm chờ khay". Chuyến chỉ còn chờ khay **không làm xe / tài xế bận**.
8. **Khay chờ thu** – điểm giao · số khay còn ở điểm · từ chuyến nào · lý do để lại · tài xế được giao. Ô **Giao tài xế lấy…** tạo việc cho tài xế (Việc của tôi + tab Khay cần lấy); thu đủ thì việc tự đóng. Không giao ai thì tài xế nào thu cũng được.
- **Giờ giao của điểm theo ca:** khung nhận của điểm nếu nằm trong [giờ bắt đầu ca − 30′, giờ kết thúc ca]; không thì **giờ bắt đầu ca − `Delivery:ArriveBeforeShiftMinutes`** (mặc định 30 phút).
- **Tự lập chuyến:** chốt đơn xong hệ thống lập chuyến theo khu vực **cho từng ca** (mọi xe sẵn sàng); thiếu xe → điểm vào "Chưa gán chuyến" của ca + thông báo. Đơn chốt muộn / bổ sung nằm ở "Chưa gán chuyến" của ca, chỉ gán được vào chuyến cùng ca.
- **Thông báo:** "🚚 Chuyến … đủ hàng"; sắp trễ / đã trễ theo giờ của ca.
- **Đơn đổi số sau khi lập chuyến** (GV-1.7): điểm gắn nhãn cam "Đơn tăng / giảm n suất" ở Xếp xe, màn Xếp hàng của bếp và thẻ điểm của tài xế. Nút **n điểm đơn đổi…** → **Giữ số** (giao như đã xếp) hoặc **Cập nhật theo đơn** – xử lý một lần cho nhiều điểm. Bấm **Xếp lên xe** khi còn điểm đổi số → hệ thống hỏi lại một lần (không chặn).

### 4.2 Chuyến của tôi – `log-my-trip` (tài xế, điện thoại – GV-1, D-213)
Chỉ chuyến có mình là tài xế (nhóm **OPS-DRV – Tài xế**; điều phối OPS-LOG lái xe cũng dùng). Ba tab: **Hôm nay** · **Khay cần lấy** · **Lịch tuần** (chuyến cả tuần từ kế hoạch đã công bố – ngày, ca, giờ xuất bến, xe, vòng, các điểm; ‹ › đổi tuần). Chọn ngày, **nút ca** (cao ≥ 44 px).
- Ô **Việc bây giờ** luôn nói việc kế tiếp và vì sao chờ: *Chờ xếp xe* → *Đếm và nhận suất* → *Đo nhiệt độ và xuất bến* → *Còn n điểm chưa giao, m điểm chờ khay* → *Chuyến đã xong*. Dưới là thanh 4 bước: Nhận suất · Xuất bến · Giao và thu khay · Xong chuyến.
- **Đếm và nhận suất** – ghi tổng số suất đếm được; khác số đã xếp → ghi số từng điểm + lý do lệch.
- Khối **Suất nhận lên xe / Khách đã nhận / Còn trên xe**; lọc điểm **Tất cả · Chưa giao · Còn khay · Đã xong**. Mọi điểm chưa giao có nút như nhau – **không bắt giao theo thứ tự**; "Gợi ý: đang gần nhất" chỉ hiện khi điểm có tọa độ.
- **Giao suất** – Khách nhận **Đủ n** hoặc **Số khác** (giao không quá số đã nhận lên xe của điểm); khác **kế hoạch** → chọn lý do (sinh phản ánh `PA-…`). **Người nhận** chọn từ danh bạ điểm (hoặc Người khác…), nhiệt độ (dưới 60 °C ghi khắc phục), số khay để lại, **ảnh biên bản bắt buộc** (mở máy ảnh). Tích **Thu khay luôn tại đây** nếu thu cùng lúc (không điền sẵn – ghi số thực thu).
- **Thu khay** – lúc nào cũng được sau xuất bến: trước, cùng lúc hoặc sau khi giao; một phần, nhiều lần. Không điền sẵn; nút **Thu đủ n** chỉ điền khi bấm. Còn lại → *Để ngỏ* hoặc *Để lượt sau: lý do*. Ảnh biên bản bắt buộc. Không thu quá số khay đang ở **điểm giao** đó (khách nhiều điểm không lẫn khay).
- **Đếm trên xe khác số n?** (GV-1.6, trong hộp Giao suất): ghi số đếm được trên xe + lý do khi khác số đã nhận – lưu cùng lần giao, Sổ giao hàng hiện "đếm trên xe ±n".
- **Mất sóng** (GAP-GV-04): Giao suất / Thu khay vẫn bấm được – thao tác **lưu tạm trên máy** (khung "n thao tác đang lưu tạm"), có sóng tự gửi hoặc bấm **Gửi ngay**; gửi lại nhiều lần không bị trùng. Vị trí GPS gửi kèm khi lấy được (không lấy được vẫn gửi).
- **Cập nhật lại số** (điểm đã giao) – sửa số khách nhận / khay đã thu: lý do + ảnh mới, có lịch sử. Khóa số suất khi Kinh doanh đã xác nhận đối soát; khóa khay khi bếp đã kiểm.
- **Không giao được** – lý do + ghi chú → điểm vào **Cần giao lại**; điều phối nhận tin ngay.
- **Kết thúc chuyến…** – được bấm khi còn điểm / còn khay: điểm chưa giao → Cần giao lại (lý do bắt buộc); khay còn ở điểm → **Khay cần lấy** của mọi tài xế.
- Tab **Khay cần lấy** – điểm còn khay (giao cho mình gắn nhãn *Giao cho tôi*) → **Ghi khay đã lấy** (ảnh bắt buộc), **Chỉ đường**.
- Bấm **n ảnh biên bản** trên thẻ điểm để xem lại ảnh và lịch sử sửa.

### 4.3 Sổ giao hàng – `log-execution` (tra cứu, GH-2 – D-198 g)
Năm tab, theo tuần (‹ ›), tab hiện theo quyền; cạnh tên tab là **số dòng của tuần đang xem** (Khay hộp = số dòng khách × loại): **Chuyến · Giao nhận · Chia suất** (quyền Xem Sổ giao hàng – Bếp, Điều phối, Điểm phát, Kế toán, Điều hành) · **Khay hộp** (quyền Xem `log-packaging-ledger`) · **Bản đồ**.
- **Chuyến**: lọc **Ca** / **Trạng thái**; cột Ngày · Chuyến · Ca · Xe · tài xế · Điểm đã giao · **Nhận đi** · **Khách nhận** · Nhiệt độ xuất bến · Khay thu (+ "n điểm chờ khay") · Trạng thái; bấm dòng → trang chuyến (nút **Nhận suất** / **Kết thúc chuyến** theo trạng thái).
- **Giao nhận**: các lần giao suất – **Kế hoạch · Nhận đi · Giao · Khách nhận · Lý do lệch** · người nhận · nhiệt độ · **n ảnh** (xem ngay trong trang); lọc *Khác kế hoạch*; **In** phiếu giao nhận.
- **Chia suất**: kết quả chia theo ngày · ca · điểm giao · món (phần, hỏng / thiếu + lý do, mẻ); chip "n hỏng / thiếu ›" ở Chia suất & đóng gói mở thẳng tab này đã lọc.
- **Khay hộp**: xem 4.4.
- **Bản đồ**: vị trí theo sự kiện có tọa độ (đến điểm, giao thất bại) – không phải định vị liên tục.
- Link cũ `#/log-execution?mode=driver` mở **Chuyến của tôi**; `?tab=board` mở tab Đang giao của Giao hàng hôm nay; `#/log-packaging-ledger` mở tab Khay hộp.

### 4.4 Khay hộp – tab của Sổ giao hàng (`log-packaging-ledger` ẩn khỏi menu, giữ quyền)
**Khay giao đi và thu về ghi tự động khi tài xế giao suất / thu khay** – không ghi tay. Hai cách xem: **Theo điểm giao** (mặc định, GV-1.3 – đầu ngày · giao · thu · thất thoát · còn lại của từng điểm; "Chưa rõ điểm giao" là khay ghi trước khi tách theo điểm mà không suy được điểm) · **Theo khách × loại** (như cũ, phí thất thoát tính theo khách).
1. **Khay tại bếp** (đầu tab): mỗi loại – sạch · đang vệ sinh · chờ kiểm · cần ngày mai (suất đã chốt × số khay mỗi suất **theo loại**: khay inox, hộp giữ nhiệt 1 / suất; thùng giữ nhiệt 1 / 50 suất – cấu hình `PackagingUnitsPerMealByType`) → **đủ / thiếu N**.
   - **Khai tồn / nhập khay mới…** (quyền Thêm): chọn loại (điền sẵn loại thiếu nhiều nhất) rồi chọn
     - **Đếm thực tế (khai tồn)** – mặc định: gõ số khay sạch đếm được; hệ thống ghi một dòng điều chỉnh để số "sạch" **bằng đúng số đếm** (khớp sổ → báo "Số khay đếm khớp sổ – không cần ghi").
     - **Nhập thêm khay mới** – cộng thêm số khay mua mới.
   - **Loại khay hỏng…**: loại (điền sẵn loại sạch nhiều nhất), số (không quá số sạch), lý do.
2. Bảng **khách × loại**: Đã giao, Đã thu, Hỏng, Thất thoát, **Còn ở khách**, **Quá hạn thu** (quá `ContainerReturnDueDays` = 3 ngày), Tỷ lệ thất thoát (đỏ khi vượt ngưỡng), Phí thất thoát / cái; lọc Loại / Quá hạn / Ngưỡng; chip đầu màn "n khách quá hạn thu" / "n vượt ngưỡng". Bấm dòng → sổ của khách × loại (chỉ xem; ‹ n / N › sang dòng khác).
3. **Ghi thất thoát** (quyền Thêm): chọn dòng → nút "Ghi thất thoát n dòng…" – số lượng + lý do (khách làm mất / hỏng không trả). Sổ không sửa / xóa.
- Thông báo nhắc điều phối khi khách có khay quá hạn thu (1 tin / khách / ngày).

### 4.7 Phản ánh – `log-complaint`
**Đơn bù (BIZ-3.1):** phản ánh loại **Thiếu suất / Hỏng – đổ vỡ / Không đạt nhiệt độ** có gắn đơn (kể cả phản ánh tự tạo khi khách từ chối suất lúc bàn giao) → nút **Tạo đơn bù** trên dòng: số suất (trống = số khách từ chối ở POD), tích **Khách đặt thêm – tính tiền** nếu không phải lỗi Delicare. Hệ thống tạo đơn **Đã chốt** cùng ngày ăn / điểm giao / loại suất (lựa chọn chia theo đơn gốc), **giá 0** khi lỗi Delicare, đơn bù gắn với phản ánh (hệ thống tự ghi); phản ánh → Đang xử lý; thông báo 🔴 Kế hoạch + điều phối **nấu ưu tiên, giao bù**. Mỗi phản ánh 1 đơn bù. Giao bù xong → bấm **Đã xử lý** phản ánh. Kế hoạch ngày đó đã phát hành → hệ thống **tự sinh lệnh + mẻ bổ sung** nhãn 🔴 *Đơn bù* (nấu ưu tiên) và phiếu xuất Nháp cho kho (D-78).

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
| Khay hộp giao / thu ghi tự động khi tài xế bàn giao … chỉ ghi tay thất thoát | Thu khay bằng **Thu khay** / **Giao suất** ở Chuyến của tôi; ghi tay chỉ "Ghi thất thoát" |
| … tài xế chưa nhận suất (đếm và ghi số suất trên xe) | Bấm **Đếm và nhận suất** (hoặc điều phối **Nhận suất…**) rồi xuất bến |
| Chụp ảnh biên bản để xác nhận | Chụp ảnh biên bản khi giao suất / thu khay / sửa số |
| Không giao quá n suất đã nhận lên xe cho điểm này | Giao ≤ số đã nhận; thiếu thì ghi Số khác |
| Khách nhận n suất khác kế hoạch m – chọn lý do | Chọn lý do lệch |
| Điểm giao … chỉ còn n … – không thu m | Thu ≤ số khay đang ở điểm đó |
| Còn n điểm chưa giao – ghi lý do… | Ghi lý do khi kết thúc chuyến |
| Kinh doanh đã xác nhận đối soát đơn … | Báo Kinh doanh sửa ở Đối soát suất ăn |

## 7. Trên điện thoại (bot Telegram đã ngừng từ 21/12/2026 – D-208)

- Mở web trên điện thoại (giao diện co giãn): việc hôm nay ở **Trang chủ** và **Việc của tôi**; thao tác làm trên các màn ở mục 2 – 4.
- Tài xế: xuất phát (nhiệt độ thức ăn), đã đến, giao đủ / giao số khác / không giao được, nhận hộp về – làm trên màn theo dõi chuyến / bàn giao (mục 2 – 4). Tự ghi xuất phát / đã đến theo vị trí trực tiếp chỉ có ở bot cũ – nay bấm trên web.
- Điều phối: giao vận hôm nay trên màn chuyến (mục 2).
- Mã QR in trước đây để mở bot (kệ / vị trí, dây chuyền, xe, phiếu in) không còn mở bot – tra trên web bằng ô tìm kiếm đầu trang hoặc màn tương ứng. QR chấm công (trang `/cc`) và tem lô vẫn dùng.
- Thông báo (qua thông báo web (`00_CHUNG.md` mục **Thông báo sau khi bỏ bot**)): 🔴 xe chưa rời bếp quá giờ, 🔴 điểm trễ, 🔴 nhiệt độ giao < 60 °C, 🔴 báo thiếu suất; tài xế 🟡 được phân / đổi chuyến.
