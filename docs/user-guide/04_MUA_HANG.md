---
screens: [hr-my, dash-exec, kpi-daily, ai-tasks, menu-menu, menu-recipe, scm-purchase, scm-po, scm-supplier, scm-supplier-material, scm-ingredient, scm-gr, scm-supplier-return, scm-issue, scm-inv-balance, scm-stockcount, prod-plan, qc-inspection, qc-supplier-issue, log-packaging-norm, scm-uom, scm-warehouse, knowledge, knowledge?folder=30, knowledge?folder=40, knowledge?folder=60, knowledge?folder=70, knowledge?folder=80, knowledge?folder=99, knowledge?folder=15, knowledge?folder=40-hd, knowledge?folder=80-hdsd, scm-uom-conversion]
roles: [OPS-SCM, OPS-SCM-HEAD]
updated: 2026-12-23
---
# 04 – Mua hàng (phiếu mua, gửi NCC, nhà cung cấp – MH-1 D-217)

## 1. Bạn là ai

> **MH-1 (D-217, 23/12/2026) – Mua hàng đi theo chuỗi kinh doanh** (thay phần "kế hoạch mua tuần / Gửi NCC / Đơn mua hàng" của PM-1 bên dưới):
> - **Thiếu nguyên liệu tính ngay ở số suất:** tab **Nguyên liệu** của **Đăng ký suất tuần** và **Đơn hàng theo ngày** – Cần · Tồn dùng được · Đơn mua đang về · **Thiếu / dư** (phần theo suất khách chưa xác nhận ghi riêng). Dải "Thiếu n nguyên liệu" + nút **Lập phiếu mua**. Đơn quá ngày hẹn chưa giao **không** tính là hàng đang về. **OW-PM-1:** phần đã lên phiếu chờ duyệt và phần ở ngày quá giờ chốt được ghi riêng (không tính vào "Thiếu", không có nút); trang Lập phiếu mở đúng các ngày của tuần / ngày đang xem.
> - **Màn Mua hàng** (`scm-purchase`, tên cũ "Kế hoạch & phiếu mua") = **danh sách phiếu mua**: tab Tất cả · Chờ duyệt · Cần gửi NCC · **NCC trễ hẹn** · **Đề nghị từ kho**. Bấm phiếu → chi tiết theo NCC × ngày giao: gửi NCC (tin, sao chép), NCC xác nhận, **hẹn lại** (bắt buộc lý do), báo giảm / báo thiếu, đóng đơn – làm ngay tại đây. Mục menu **Đơn mua hàng** không còn trên thanh bên của người có Mua hàng (Kho / Kế toán chỉ xem đơn mua vẫn thấy).
> - **Trang Lập phiếu mua = một bảng:** hàng = nguyên liệu, cột = ngày giao; gõ số trong ô (Enter / mũi tên chuyển ô), chọn NCC trên dòng, ô khác đề xuất tô cam; xem **Theo nguyên liệu** hoặc **Theo NCC**. 4 nguồn: Theo tuần · Theo ngày · **Lập tay (bắt buộc lý do – CEO đọc)** · Từ đề nghị kho.
> - **Điền NCC 5 bước:** chỉ 1 NCC → điền · ngày đó đã có đơn cùng mặt hàng → theo NCC đang giao · có tỷ lệ chia → chia · có NCC chính → điền · còn lại hệ thống chọn ngẫu nhiên 1 NCC, ghi "Hệ thống tự đề xuất" + chênh giá so NCC rẻ nhất (chọn một lần khi mở phiếu).
> - **Đơn đã gửi NCC cho ngày đó:** phải chọn **Gộp** (giữ 1 đơn, tab Cần gửi NCC hiện "Báo bổ sung: thêm x, tổng y"; kho nhận 1 lần) hoặc **Tách** (đơn mới, giao riêng) – không chọn sẵn, chưa chọn thì không lập được.
> - **Đề nghị từ kho:** chọn dòng → **Đưa vào phiếu mua** hoặc **Từ chối (bắt buộc lý do)** – kho nhận tin trả lời. Đây là tiếp nhận, không phải một cấp duyệt.
> - **Duyệt:** **chỉ CEO** (Phê duyệt › Phiếu mua), duyệt / từ chối **từng nhóm NCC × ngày** (từ chối bắt buộc lý do → phiếu "Duyệt một phần", đơn của nhóm bị từ chối hủy). Người lập không tự duyệt.

> **PM-1 (D-180, 10/12/2026) – luồng mua mới:** Mua hàng **tự lập phiếu mua** ở màn **Mua hàng** (`scm-purchase`) → **người có quyền Duyệt phiếu mua** (mặc định chỉ CEO – MH-1.9, D-217 k) duyệt cả phiếu hoặc từng NCC × ngày giao → Mua hàng **gửi NCC gộp** theo NCC × ngày giao (tin nhắn / Excel / PDF) → Kho nhận hàng như cũ. Hệ thống **không còn tự lập / tự duyệt** đề nghị, đơn mua; không còn duyệt 2 tầng, không còn ngưỡng 50 triệu, không còn tự chốt đơn tuần Thứ 7. Không lập đơn mua tay (mọi đơn mua sinh từ phiếu mua đã duyệt).
> **BIZ-2.6 – QC xong tự nhập kho:** kết luận QC **Đạt / Đạt một phần** → hệ thống **tự Ghi sổ** phần đạt (lô, tồn, PO) ngay trong thao tác kết luận. **Không đạt** cả phiếu → không nhập, Ghi sổ tay để tạo sự cố NCC. Nút **Ghi sổ** chỉ còn dùng khi tự ghi sổ lỗi.


- Nhóm quyền: **OPS-SCM** (1.2 Mua hàng và Kho) – dùng chung với nhân viên kho (`05_KHO.md`). Người lập phiếu **không tự duyệt** phiếu của mình; quyền duyệt nằm ở mục **Phê duyệt › Phiếu mua** (gán theo nhóm quyền, mặc định COO / CEO).
- Bot: đã ngừng (D-208) – làm việc trên web (mở được trên điện thoại), tin nhận qua thông báo (mục 7). Người có quyền duyệt duyệt trên màn **Phê duyệt**.
- Việc chính: xem kế hoạch mua tuần (thiếu / dư theo nguyên liệu × ngày giao), lập phiếu mua, gửi NCC gộp, ghi NCC xác nhận / báo thiếu, quản lý bảng giá NCC.

## 2. Màn hình được dùng

<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->
Quyền theo ma trận D-79 (đủ 20 nhóm: `docs/claude/MENU5_MATRIX.md`).

| Menu › Mục | screen-id | OPS-SCM | OPS-SCM-HEAD |
|---|---|---|---|
| Trang chủ › Trang chủ | `home` | X | X |
| Trang chủ › Giao việc | `wf-task` | X | X + Thêm |
| Trang chủ › Trợ lý | `ai-bot-tro-ly` | — | X |
| Phê duyệt › Phiếu kiểm kê – cấp 1 | `wf-inbox?type=scm-stockcount` | — | Duyệt |
| Phê duyệt › Xếp xe chưa đủ hàng | `wf-inbox?type=log-load-short` | — | Duyệt |
| Phê duyệt › Lệnh của agent | `wf-inbox?type=ai-agent-cmd` | — | Duyệt |
| Phê duyệt › Duyệt SOP | `wf-inbox?type=kb-sop` | — | Duyệt |
| Ban điều hành › Bảng điều hành | `dash-exec` | — | X |
| Ban điều hành › Hao hụt & nhà cung cấp | `dash-waste` | X + Thêm (IX) | X + Thêm (IX) |
| Ban điều hành › Chỉ số kinh doanh | `kpi-daily` | — | X |
| Khách hàng & NCC › Nhà cung cấp & báo giá | `scm-supplier` | Q | X |
| Khách hàng & NCC › Nguyên liệu | `scm-ingredient` | Q | Q |
| Khách hàng & NCC › Bảng giá nhà cung cấp (tab của Nhà cung cấp, không lên menu) | `scm-supplier-material` | Q | X |
| Kế hoạch kinh doanh › Món ăn | `menu-dish` | X | X |
| Kế hoạch kinh doanh › Thực đơn tuần | `menu-menu` | X | X |
| Kế hoạch kinh doanh › Đơn hàng theo ngày | `crm-order` | — | X |
| Kế hoạch kinh doanh › Mua hàng | `scm-purchase` | S (IX) | X (IX) |
| Kế hoạch kinh doanh › Kế hoạch tuần | `week-plan` | — | X |
| Kế hoạch kinh doanh › Đơn mua hàng (tab của Mua hàng, không lên menu) | `scm-po` | X (IX) | X (IX) |
| Kế hoạch kinh doanh › Công thức chế biến | `menu-recipe` | X | X |
| Kho › Việc kho hôm nay | `scm-today` | X | S (In) |
| Kho › Kho bảo quản hôm nay (tab của Việc kho hôm nay, không lên menu) | `scm-kstore` | — | S |
| Kho › Sơ chế hôm nay (tab của Việc kho hôm nay, không lên menu) | `scm-prep` | X | X |
| Kho › Tình trạng kho | `scm-inv-balance` | X (IX) | Q (IX) |
| Kho › Chứng từ kho | `scm-docs` | X | X (IX) |
| Kho › Tổng quan kho (Trưởng kho) (tab của Việc kho hôm nay, không lên menu) | `scm-wh-status` | — | X |
| Kho › Nhận hàng (tab của Chứng từ kho, không lên menu) | `scm-gr` | X | S (IX) |
| Kho › Xuất kho (tab của Chứng từ kho, không lên menu) | `scm-issue` | X | S (IX) |
| Kho › Chuyển kho (tab của Chứng từ kho, không lên menu) | `scm-transfer` | — | S (IX) |
| Kho › Kiểm kê (tab của Chứng từ kho, không lên menu) | `scm-stockcount` | — | S (IX) |
| Kho › Trả hàng NCC (tab của Chứng từ kho, không lên menu) | `scm-supplier-return` | Sửa | S (IX) |
| Kho › Hủy hàng (tab của Chứng từ kho, không lên menu) | `scm-disposal` | — | S |
| Sản xuất › Kế hoạch sản xuất | `prod-plan` | X | X |
| Sản xuất › Sổ sản xuất | `prod-book` | — | X (IX) |
| Chất lượng & ATTP › Hậu kiểm QA | `qc-review` | X | X |
| Chất lượng & ATTP › Sự cố nhà cung cấp | `qc-supplier-issue` | X | X |
| Chất lượng & ATTP › Sổ ATTP | `qc-book` | X (IX) | X (IX) |
| Chất lượng & ATTP › Sổ kiểm tra hàng nhập (tab của Sổ ATTP, không lên menu) | `qc-inspection` | X | X |
| Danh mục & tài liệu › Danh mục | `sys-catalog` | X | X |
| Danh mục & tài liệu › Kho tri thức | `knowledge` | X | X |
| Danh mục & tài liệu › Đơn vị tính | `scm-uom` | Q | Q |
| Danh mục & tài liệu › Kho & vị trí | `scm-warehouse` | X | Q |
| Danh mục & tài liệu › Định mức bao bì | `log-packaging-norm` | X | X |
| Danh mục & tài liệu › Hướng dẫn sử dụng | `user-guide` | X | X |
| Danh mục & tài liệu › 30 Thực đơn & Công thức | `knowledge?folder=30` | X | X |
| Danh mục & tài liệu › 40 Kho & Truy xuất | `knowledge?folder=40` | X | S |
| Danh mục & tài liệu › 60 Kế toán | `knowledge?folder=60` | — | X |
| Danh mục & tài liệu › 70 Nhân sự | `knowledge?folder=70` | X | X |
| Danh mục & tài liệu › 80 Đào tạo | `knowledge?folder=80` | X | X |
| Danh mục & tài liệu › 99 Mẫu | `knowledge?folder=99` | X | X |
| Danh mục & tài liệu › 15 Họp & giao ban | `knowledge?folder=15` | — | S (IX) |
| Danh mục & tài liệu › 40 › Hợp đồng nhà cung cấp | `knowledge?folder=40-hd` | X (IX) | S (IX) |
| Danh mục & tài liệu › 80 › Hướng dẫn sử dụng | `knowledge?folder=80-hdsd` | X | X |
| Quản trị hệ thống › Giao xử lý câu hỏi trợ lý | `ai-tasks` | S | S |
<!-- MENU5:END -->

## 3. Việc trong ngày

**Một hạn duy nhất: 20:00 hằng ngày** – hàng giao ngày D phải **gửi NCC trước 20:00 ngày D−1** (cấu hình `PurchasePlan:SupplierCutoffTime`). Nên lập phiếu sớm (thường trước 2 ngày) để còn thời gian duyệt.

| Giờ | Việc | Màn |
|---|---|---|
| Thứ 6 20:00 | Chốt suất tuần sau (Kinh doanh) → Kế hoạch mua tuần có số cần cho tuần sau | – |
| Trong ngày | Mở **Mua hàng › Kế hoạch mua tuần**, xem ô **thiếu / dư** → **Lập phiếu mua** (Ngày mai / Tuần tới / Tất cả còn thiếu / chọn ngày) → *Lập phiếu & gửi duyệt*. Một ngày lập nhiều phiếu khi phát sinh | `scm-purchase` |
| 14:00 · 19:30 · 20:15 | Hệ thống **chỉ tính lại + nhắc** (không tự lập đề nghị / đơn): thẻ *Việc của tôi* + thông báo – "Ngày mai còn thiếu chưa lên phiếu", "Phiếu chờ duyệt có hàng giao ngày mai" (gửi người có quyền duyệt), "Đơn đã duyệt chưa gửi NCC" | tự động nhắc |
| Sau khi phiếu được duyệt | **Mua hàng › Gửi NCC**: mỗi dòng = 1 NCC × 1 ngày giao (gộp mọi phần đã duyệt chưa gửi) → ✉ tin nhắn / ⬇ Excel / PDF → **Ghi đã gửi** (chọn kênh) | `scm-purchase?tab=send` |
| Trước 20:00 | Gửi xong mọi NCC có hàng giao ngày mai; gọi NCC chưa xác nhận → **NCC đã xác nhận** / **Báo thiếu** | `scm-purchase?tab=send` |
| Sau 20:00 | Ngày mai còn thiếu → thẻ *Thiếu nguyên liệu sau giờ chốt* + báo bếp trưởng (dùng tồn / mua ngoài / đổi món). Lập phiếu cho ngày giao ngày mai sau 20:00 bị chặn | – |
| Khi bếp trưởng / COO đổi công thức (CT-1, D-181 f) | Thẻ *Việc của tôi* **Công thức món … đổi từ dd/MM – n nguyên liệu** (3 ngày sau khi áp dụng) → **Xem kế hoạch mua**: kế hoạch đã tính theo bản mới – lập phiếu bổ sung hoặc báo NCC giảm. Mua hàng chỉ **xem** tab Công thức trên trang món | `scm-purchase?tab=plan` |
| Khi Kinh doanh xin đổi đơn sau giờ khóa | Hộp duyệt hiện dòng **Nguyên liệu: Đủ từ tồn / Thiếu …**; duyệt khi thiếu → báo bếp trưởng + Mua hàng | `wf-inbox` |
| Khi hàng về | Nhân viên kho **Nhận hàng** theo đơn mua (xem `05_KHO.md`) – không đổi | `scm-gr` |

## 4. Thao tác từng bước

### 4.1 Màn Mua hàng – `scm-purchase` (PM-1, D-180)

Một mục menu, **3 tab**: **Kế hoạch mua tuần · Phiếu mua · Gửi NCC** (số trên tab = việc cần làm). Thay các màn cũ *Kế hoạch mua*, *Đề nghị mua* (link cũ `#/scm-requirement`, `#/scm-pr` tự chuyển về tab tương ứng). Màn **Đơn mua** (`scm-po`) chỉ còn tra cứu.

**Tab Kế hoạch mua tuần** – lưới nguyên liệu (nhóm theo NCC gợi ý) × 9 ngày giao. Mỗi ô **một số** = số cần, kèm nhãn màu: **✓ đủ** (đã có phiếu duyệt / tồn đủ) · **chờ duyệt** · **thiếu n** · **dư n**. Đầu cột ghi hạn gửi; cột **ngày mai** tô cam "hạn gửi 20:00 hôm nay". Cách tính (một nguồn số dùng chung với Kế hoạch nguyên liệu, tồn tối thiểu, kho hôm nay): *phải mua = nhu cầu (số suất × định mức, đã tính nguyên liệu thay thế) + tồn an toàn − tồn dùng được − đơn mua đã duyệt sắp về − phần chờ duyệt*; phần đang chờ duyệt **không cộng hai lần**. Ô có **yêu cầu mua** (từ MRP bổ sung, kho dưới tồn tối thiểu, bao bì thiếu, thay thế nguyên liệu) ghi nguồn – Mua hàng đưa vào phiếu.
- Thanh công cụ một hàng: ô tìm → **NCC** → **Chỉ thiếu / dư** → **↓ Excel** (theo NCC) → **Lập phiếu mua (n)**.
- Bấm ô **thiếu** → mở trang Lập phiếu điền sẵn ô đó.
- **⋯ trên dòng → Đổi nhà cung cấp** (quyền Sửa): *Chuyển sang NCC khác* hoặc *Chia nhiều NCC theo %* (tổng 100 %), phạm vi *Chỉ lần này* / *Từ nay về sau* (lưu vào giá NCC, cần quyền Sửa giá NCC), **lý do** bắt buộc. Lần lập phiếu sau tự chia dòng theo NCC.

**Trang Lập phiếu mua** (mở từ nút, không phải tab; **‹ Kế hoạch mua tuần** để quay lại):
1. Chọn ngày giao: nút nhanh **Ngày mai · Tuần tới · Tất cả còn thiếu** hoặc bấm từng ngày.
2. Bảng điền sẵn phần **thiếu** (số dương) và **dư** (số giảm – chỉ dùng được khi đã có đơn của NCC × ngày đó). Sửa số; đổi NCC trên dòng (chỉ NCC có giá hiệu lực – đơn giá lấy theo giá NCC, không gõ tay). Số gợi ý đã làm tròn lên **mức đặt tối thiểu** của NCC; nhập thấp hơn vẫn lưu được nhưng có cảnh báo "dưới mức đặt tối thiểu".
3. **Lập phiếu & gửi duyệt** → phiếu `PM-YYMMDD-NNNN` **Chờ duyệt** + hệ thống lập **đơn mua Nháp** cho từng NCC × ngày giao trong phiếu. Về tab Phiếu mua.
   - Dòng có dấu **⚠** ghi tên món và định lượng / suất (vd *Sa tế 1 lọ / suất, thường ≤ 0,2*): số cần mua có thể sai vì công thức nhập nhầm đơn vị. Báo Bếp trưởng kiểm công thức trước khi gửi phiếu; hệ thống không tự sửa số.
- ⛔ Phiếu rỗng / số 0; dòng không có NCC có giá; hàng giao ngày mai sau 20:00.

**Tab Phiếu mua** – danh sách phiếu (lọc Trạng thái: Chờ duyệt · Đã duyệt · Duyệt một phần · Từ chối). Bấm dòng → **chi tiết phiếu** ‹ n / N ›: 4 ô (tổng tiền · số NCC × ngày · số dòng · ngày giao sớm nhất + hạn gửi), bảng cây **NCC × ngày giao → dòng hàng** + trạng thái từng nhóm (Chờ duyệt / Đã duyệt / Từ chối + lý do). Mua hàng **chỉ xem** – sửa thì lập phiếu khác (phần bị từ chối hiện lại "thiếu" trên kế hoạch).

**Tab Gửi NCC** – nhóm theo **ngày giao**, xếp theo hạn gửi (ngày mai tô đỏ "hạn 20:00 hôm nay"). Mỗi dòng = **1 NCC × 1 ngày giao**, gộp mọi phần đã duyệt chưa gửi từ các phiếu (ghi "gộp từ PM-…") → NCC nhận **một số đơn**. Loại: **Đơn mới** · **Đơn bổ sung** (NCC × ngày đó đã gửi rồi – in "ĐƠN ĐẶT HÀNG BỔ SUNG") · **Báo giảm**.
- ▸ xem dòng hàng · **✉ Tin nhắn** (soạn sẵn, sao chép dán Zalo / email) · **PDF** · **⬇ XLSX** – Excel mẫu gửi NCC (`Dat_hang_<NCC>_<ddMMyyyy>.xlsx`: NCC, ngày giao, số đơn, nguyên liệu – số – đơn vị – đơn giá – thành tiền, tổng) · **Ghi đã gửi** (chọn kênh Zalo / Email / Điện thoại / Khác + ghi chú) · **Ghi đã gửi cả ngày**.
- Hệ thống **không tự gửi** NCC – chỉ ghi người, giờ, kênh khi bấm Ghi đã gửi.
- Khối **Đã gửi – chờ NCC xác nhận**: **Nhà cung cấp đã xác nhận** / **Báo thiếu** (nhập số NCC không giao được → phần thiếu hiện lại "thiếu" trên kế hoạch để lập phiếu NCC khác).

### 4.2 Phê duyệt › Phiếu mua – `wf-inbox?type=scm-pm` (người có quyền duyệt)

- Quyền = **Duyệt** trên mục *Phê duyệt › Phiếu mua* (ma trận quyền, gán theo nhóm – mặc định **chỉ CEO**, MH-1.9 D-217 k). Muốn người khác duyệt thay → quản trị gán thêm quyền, không cần sửa phần mềm.
- **Một cấp duyệt, mọi phiếu** (ngưỡng cấu hình `BusinessRules:PurchaseSlipAutoApproveMaxAmount` = 0 → không phiếu nào tự duyệt).
- Danh sách mặc định **Chờ duyệt** (phiếu có hàng giao ngày mai lên đầu). Mở phiếu → cùng trang chi tiết, có ô chọn từng nhóm NCC × ngày giao:
  - **Duyệt tất cả** · **Duyệt phần đã chọn** → đơn mua của nhóm đó thành **Đã duyệt** (gộp vào đơn chưa gửi cùng NCC × ngày nếu có).
  - **Phiếu có dòng bất thường (MUA-01):** bấm Duyệt → hộp liệt kê từng dòng (món nào, bao nhiêu mỗi suất, thường bao nhiêu; hoặc tiền gấp mấy lần bình quân). Kiểm định lượng công thức, đơn vị và giá; nếu đúng thì ghi **Lý do vẫn duyệt** rồi bấm **Vẫn duyệt**. Không có lý do thì hệ thống không cho duyệt, kể cả duyệt hàng loạt ở Phê duyệt. Phiếu bình thường duyệt như cũ.
  - **Từ chối phần đã chọn** – **lý do bắt buộc** → đơn của nhóm đó **Hủy**, phần đó hiện lại "thiếu" trên kế hoạch.
  - Trạng thái phiếu: Chờ duyệt → **Đã duyệt / Duyệt một phần / Từ chối**.
- ⛔ Người lập phiếu không duyệt phiếu của mình (nút ẩn, máy chủ cũng chặn).
- **Duyệt trên điện thoại:** mở màn **Phê duyệt** trên web – duyệt cả phiếu hoặc từng phần (bot Điều hành đã ngừng – D-208).

### 4.3 Đơn mua (PO) – `scm-po` (tra cứu)
Màn **chỉ để tra cứu**: không còn **Tạo mới**, **Gửi duyệt**, **Lập PO** từ đề nghị (máy chủ chặn: "Đơn mua chỉ sinh từ phiếu mua đã duyệt…"). Nút **Gửi NCC** trên dòng mở **Mua hàng › Gửi NCC**.

**Danh sách (DMTC-4.5):** tab **Tất cả · Chờ duyệt · Chờ nhận hàng** (Đã duyệt / Đã gửi NCC / Nhận một phần) **· Quá hẹn giao**; lọc **Nhà cung cấp · Ngày giao · Loại đơn** (Đơn thường / Đơn bổ sung / Đơn gộp) – PM-2 bỏ lọc Trạng thái (trùng tab) và khung *Lọc theo nguyên liệu* (xem ở **Nguyên liệu › tab Đơn mua & nhận hàng**). Cột: Số PO (nhãn **Bổ sung cho …** / **Gộp**) · Nhà cung cấp · Ngày đặt · Giao dự kiến (**trễ n ngày**) · Giá trị · Trạng thái · **Nhận hàng** (đơn còn chờ nhận: liên kết **Nhận ở Kho hôm nay ›** – mở Kho hôm nay tab *Chờ nhận*, lọc sẵn NCC) · Phiếu mua. Đơn mua chỉ tra cứu: trên dòng chỉ còn nút **In**; Gửi NCC / NCC đã xác nhận / Đóng / Hủy ở **trang chi tiết đơn** theo quyền. Bấm dòng → trang chi tiết đơn mua ‹ n / N ›.

| Nút (trang chi tiết đơn; dòng chỉ còn In) | Khi nào | Kết quả |
|---|---|---|
| **In** | Mọi lúc | Tải Đơn đặt hàng NCC (có VAT theo cấu hình; đơn bổ sung in "ĐƠN ĐẶT HÀNG BỔ SUNG") |
| **Gửi NCC** | Đã duyệt | Mở Mua hàng › Gửi NCC đúng NCC × ngày giao |
| **NCC đã xác nhận** | Đã gửi NCC | Ghi giờ + người ghi |
| *(không còn nút Nhận hàng – PM-2)* | Đã duyệt / Đã gửi NCC / Nhận một phần | Khung "Nhận hàng làm ở **Kho hôm nay**" + liên kết (xem `05_KHO.md`) |
| **Đóng** | Nhận một phần / Đã nhận đủ | → Đóng (không nhận thêm) |
| **Hủy** | Đã duyệt / Đã gửi NCC | Bắt buộc lý do; PO đã có phiếu nhập không hủy được |

**Gộp đơn theo NCC + ngày giao (D-152, nay gộp lúc duyệt):** đơn Đã duyệt cùng NCC × ngày giao **chưa gửi NCC** gộp thành một đơn (cùng nguyên liệu cộng vào dòng sẵn có; nhãn **Gộp**, mục *Phiếu mua* liệt kê đủ). Đơn **đã gửi NCC** không bị sửa: phần duyệt sau thành **Đơn bổ sung** (*Bổ sung cho PO-…*), giảm thì **Báo giảm** (giảm dòng khi chưa nhận hàng). Tắt gộp: `BusinessRules:PurchaseOrderMergeBySupplierDay = false`.

### 4.4 Nhà cung cấp – `scm-supplier`, giá NCC (quyền `scm-supplier-material`)
> **PM-2 (D-183, 12/12/2026):** bỏ màn riêng *Bảng giá nhà cung cấp* (mục menu ẩn, **quyền giữ** – tab của Nhà cung cấp). Giá NCC làm ở **trang Nhà cung cấp** (theo NCC: tab *Bảng giá nguyên liệu*, Nhập báo giá Excel, Gia hạn, Báo giá tháng) và **trang Nguyên liệu** (theo nguyên liệu: tab *Giá nhà cung cấp* – so giá, Đặt ưu tiên, Chia tỷ lệ NCC). Người không có quyền giá (Nhân viên kho, QA…) không thấy cột / lọc / tab / chỉ số về giá. Đường dẫn cũ `#/scm-supplier-material` tự chuyển về danh sách Nhà cung cấp (`?tab=month` mở hộp Báo giá tháng).
- **Tỷ lệ chia NCC (UI-6.51, D-137 g):** ở **trang Nguyên liệu › tab Giá nhà cung cấp**, nguyên liệu có từ 2 NCC → nút **Chia tỷ lệ NCC…**: nhập % từng NCC (tổng phải **100 %**; để trống tất cả = chọn 1 NCC như cũ). Mỗi lần đặt, số lượng chia theo tỷ lệ và **bù lệch lũy kế tháng** (tỷ lệ lần này = mục tiêu + (mục tiêu − lũy kế), tối đa ±15 điểm); phần dưới mức tối thiểu của NCC dồn cho NCC còn lại; NCC bị loại (hết giá, không kịp, sự cố nặng) → phần của NCC đó chia lại. Mỗi NCC một đơn mua. Cột *Tỷ lệ chia* + nhãn "Đang chia …" hiện trên tab.
- **Danh sách NCC (DMTC-3, D-174; PM-2):** tab **Tất cả · Đang giao dịch · Ngừng giao dịch · Sự cố đang mở**. Cột Mã · **Nhà cung cấp** (+ địa chỉ một dòng) · **Nhóm hàng chính** · *(có quyền giá)* **Giá đang hiệu lực** (số mặt hàng + số ưu tiên + nhãn "n sắp hết hạn") · **NL chỉ NCC này cấp** (nhãn cam khi ≥ 10) · Đơn mua đang mở · Sự cố đang mở · Trạng thái. Lọc: **Nhóm hàng** · *(có quyền giá)* **Bảng giá** (Có giá sắp hết hạn 7 ngày / Chưa có giá) · **Đơn mua**. Nút đầu trang *(có quyền giá)*: **Báo giá tháng** (nhãn Đã chốt / Chưa chốt – mở hộp so tháng trước, chốt / mở khóa) · **Xuất bảng giá** (nguyên liệu × NCC, giá quy về ĐVT kho hôm nay) · **Thêm nhà cung cấp**.
- **Bấm vào dòng NCC** → mở **hồ sơ nhà cung cấp** cả trang: **‹ Danh sách** quay về đúng tab / lọc / trang; **‹ n / N ›** (phím ← →) đi NCC trước / sau trong danh sách đang lọc.
- **Phần đầu hồ sơ:** tên, mã `NC-…`, loại NCC, trạng thái, MST, người liên hệ, điện thoại, địa chỉ; nút **Sửa**, **Nhập báo giá Excel**, **Thêm giá**, **Ghi sự cố**, ⋯ **In hồ sơ** / **Ngừng giao dịch** (nút hiện theo quyền). Không có "Tạo PO" – đơn mua chỉ sinh từ phiếu mua đã duyệt.
- **4 thẻ chỉ số:** PO đang mở (số phụ: tổng giá trị) · Giao đúng hạn 90 ngày (số lần nhận) · Hàng bị loại 90 ngày (ngày nhận gần nhất) · Sự cố đang mở (/ tổng · số quá hạn).
- **Tab Tổng quan (UI-2R, D-69):** hai cột – **trái 1/3 "Thông tin nhà cung cấp"**: người liên hệ · điện thoại liên hệ + công ty · email · địa chỉ · loại NCC + số nguyên liệu / số ưu tiên · lần nhận hàng gần nhất (số phiếu); nhóm **Pháp lý** (tên đầy đủ, MST + sao chép, địa chỉ đăng ký), **Phân loại** (loại, trạng thái, bắt đầu giao dịch = PO / phiếu nhập sớm nhất), **Ghi chú**, **Hệ thống**. **Phải 2/3**: **Cần chú ý** (PO trễ hạn giao, sự cố quá hạn, lô tạm giữ / cận date, giá hết hiệu lực trong 15 ngày) → **Nguyên liệu cung cấp** (giá, hạn hiệu lực – tô cam khi còn ≤ 15 ngày, "thấp nhất trong N NCC", nhãn **Ưu tiên**; + Thêm giá, Xem bảng giá) cạnh **Đánh giá NCC** 90 ngày (giao đúng hạn, đạt QC, sự cố đúng hạn + số lần nhận / sự cố) → **Giá trị mua 6 tháng** (PO đặt và đã nhận – ghi sổ, triệu đồng; dòng tháng này) → **Đơn mua đang mở** (hẹn giao, giá trị, trạng thái hoặc "Trễ N ngày").
  - **Khối thông tin bên trái (UI-2R, dùng chung 3 màn chi tiết):** 6 dòng chính luôn hiện (điện thoại / email bấm để gọi / gửi thư); bên dưới là các **nhóm gập** – bấm tiêu đề nhóm (hoặc Tab + Enter) để mở / gập, dòng xám dưới tiêu đề là tóm tắt; trình duyệt **nhớ nhóm đang mở** cho lần sau. Ô trống không hiện; nhóm chưa có gì ghi "Chưa có thông tin · Bổ sung" (bấm Bổ sung = Sửa, chỉ khi có quyền sửa). Nút sao chép cạnh MST / CCCD. Màn rộng: khối này đứng yên khi cuộn; màn < 1200px: xếp trên cùng.
- **Các tab khác** (chỉ hiện khi có quyền xem màn tương ứng): **Bảng giá nguyên liệu** (quyền giá – tìm nguyên liệu, lọc **Hiệu lực**: Đang hiệu lực / Sắp hết hạn 7 ngày / Tăng ≥ 10% so giá trước / Tất cả (cả giá cũ); **Mẫu báo giá**; cột Đơn giá NCC / đơn vị · **Quy về ĐVT kho** (đỏ *Chưa quy đổi*) · **Thấp nhất NCC khác** (đỏ khi NCC khác rẻ hơn) · So giá trước · Hiệu lực (+ *sắp hết hạn*) · Đặt tối thiểu · Giao sau; nút **Ưu tiên**, **Sửa**; tích chọn dòng → **Gia hạn n**) · **Đơn mua** (lọc ngày đặt, trạng thái) · **Nhận hàng và QC** (lọc ngày nhận) · **Lô nguyên liệu** (hạn dùng, QC, "cận date") · **Sự cố** (nút **Nhận xử lý / Đã xử lý / Đóng / Mở lại** như màn `qc-supplier-issue`) · **Tài liệu** · **Lịch sử** (+ Liên quan). Bấm dòng để mở chứng từ.
- **Nhập báo giá Excel (trang NCC):** Tải mẫu (nguyên liệu đang có + giá hiện hành + cột Giá mới / Đơn vị / Áp dụng từ) → Tải lên → xem trước Tăng / Giảm / Mới / Lỗi → **Áp dụng** (mỗi dòng = giá mới). *(PM-2: màn ma trận nguyên liệu × NCC đã bỏ – so giá xem ở trang Nguyên liệu, việc cần làm về giá ở ô lọc **Giá NCC** của danh sách Nguyên liệu.)*
- **Form giá nguyên liệu của NCC (UI-6.19):** NCC* / Nguyên liệu* (gõ để tìm, mở từ trang NCC / nguyên liệu thì điền sẵn) · **Đơn giá*** (> 0) + **Giá tính theo*** (chỉ đơn vị quy đổi được về ĐVT kho; + tạo đơn vị đóng gói) – dưới ô hiện "= X đ / ĐVT kho" và "so với giá trước ±%" (tăng ≥ 10% → đỏ "đơn mua sẽ phải duyệt") · **Áp dụng từ ngày*** / Đến ngày (trống = chưa hết hạn) · Đặt tối thiểu · Số ngày giao · **Ngày giao trong tuần** (T2…CN / Hằng ngày) · Ưu tiên · Mã hàng của NCC · Yêu cầu chất lượng. Cột phải: **Lịch sử giá** (quy về ĐVT kho, %) + **So với NCC khác** (giá, ưu tiên, rẻ nhất, % đúng hẹn). **Luật lưu:** thêm giá mới → giá đang áp dụng của cùng NCC × nguyên liệu **tự kết thúc hôm trước** (không báo trùng); cùng ngày bắt đầu → "sửa giá ngày đó thay vì thêm"; **giá đã áp dụng không sửa đè** đơn giá / đơn vị – nút **Lưu giá mới từ ngày** (mặc định hôm nay); nút **Lưu thông tin phụ** chỉ đổi tối thiểu / ngày giao / mã hàng / yêu cầu / ngày kết thúc; bật ưu tiên → báo tên NCC bị bỏ ưu tiên.

### 4.5 Nguyên liệu, đơn vị – `scm-ingredient`, `scm-uom`, `scm-uom-conversion`
**Màn Đơn vị tính – gộp quy đổi (UI-6.22, D-103):** mục menu "Quy đổi đơn vị" đã ẩn. Danh sách: Mã · Đơn vị · Loại (**Gốc** / **Đóng gói**) · **= bao nhiêu đơn vị gốc** · **Đang dùng ở** (số nguyên liệu, giá NCC, dòng công thức, dòng chứng từ) · Trạng thái; lọc Tất cả / Gốc / Đóng gói. **+ Đơn vị gốc** (mã, tên, ký hiệu – kg, g, lít, ml là đơn vị chuẩn, khóa sửa). **+ Đơn vị đóng gói**: chọn loại bao bì (thùng / bao / khay / hộp / chai / can / túi / kiện / bình / lốc) + "1 đơn vị = [số] [đơn vị gốc]" → tên tự sinh (vd "thùng 10 kg"); đã có cùng kích cỡ → hệ thống chọn lại đơn vị đó. Đơn vị đã dùng không đổi được kích cỡ (tạo đơn vị mới). Bấm dòng để sửa; đơn vị gốc có link **Quy đổi khác** (giữa 2 đơn vị gốc khác loại – hiếm). Trong form Nguyên liệu, liên kết **+ Tạo đơn vị đóng gói** (cạnh nhãn Đơn vị mua) tạo ngay tại chỗ.

**Màn Nguyên liệu (DMTC-1, D-168 – thay cột nhóm bên trái):** bảng Mã · Tên (nhãn Cần sơ chế / Đã sơ chế) · Nhóm · ĐVT · Bảo quản · **NCC ưu tiên** (+ số NCC khác) · **Đơn giá / ĐVT** (giá đang hiệu lực của NCC ưu tiên; không có ưu tiên → NCC rẻ nhất) · **Dùng trong** (số món có công thức đang dùng). Cột giá / NCC chỉ hiện với người có quyền xem Bảng giá nhà cung cấp; cột Dùng trong chỉ hiện với người có quyền xem Công thức. Tab: **Tất cả · Chưa có giá NCC · Chưa dùng trong công thức · Chỉ 1 NCC**. Lọc: Nhóm · Bảo quản · Nhà cung cấp · Dạng · Trạng thái. **Quản lý nhóm** (nút trên đầu trang hoặc "Quản lý nhóm…" ở chân lọc Nhóm) mở hộp thoại: nhóm + số nguyên liệu, **+ Thêm nhóm**, ⋯ Đổi tên / Ngừng dùng (khóa khi nhóm còn nguyên liệu đang dùng) / Dùng lại; nhóm ngừng dùng không có trong ô chọn của form; tên nhóm không trùng, chỉ 1 cấp. Mục menu "Nhóm nguyên liệu" vẫn ẩn. Trong form nguyên liệu, chọn nhóm → **gợi ý loại bảo quản + đơn vị kho** theo đa số nguyên liệu cùng nhóm.

**Cách tìm và lọc (DMTC-1, D-168 – mọi danh sách):** ô tìm **không cần gõ dấu**, gõ nhiều từ bất kỳ thứ tự ("ca chim kho" ra "Cá chim kho …"; "suon" ra "Sườn …"), chữ khớp tô vàng. Nút lọc thả xuống chọn được **nhiều giá trị** (số bên cạnh = số dòng còn lại theo các lọc khác; > 8 lựa chọn có ô tìm; "Bỏ chọn"); lọc đang dùng hiện thành **thẻ có ✕** + "Xóa tất cả". Tab dưới tiêu đề là **việc cần xử lý** (có số). Mỗi trang 50 dòng (đổi 25 / 100 ở chân bảng). Bấm một dòng → trang chi tiết: nút **‹ n / N ›** (hoặc phím ← →) đi qua đúng các dòng **đang lọc**, **Danh sách** quay lại giữ nguyên tìm / lọc / tab / trang. Menu trái: nút **‹ Thu gọn** ở chân menu, hệ thống nhớ cho lần sau (máy tính).

**Form Nguyên liệu (UI-6.20, D-101; SCB-1.2) – 6 nhóm** (dùng chung cho Thêm / Sửa ở danh sách, nút Sửa trang chi tiết và "+ Tạo nguyên liệu mới" ở tab Công thức):
1. **Thông tin chung:** Tên* · **Nhóm nguyên liệu*** (chọn danh mục, + Thêm nhóm theo quyền) · Quy cách · Mã (tự sinh, chỉ đọc).
2. **Đơn vị:** **Đơn vị kho*** · Đơn vị mua · Đơn vị xuất – 2 ô sau **chỉ liệt kê đơn vị quy đổi được về đơn vị kho** (ghi "= N kg"), để trống = đơn vị kho.
3. **Bảo quản & ATTP:** **Loại bảo quản*** chọn 1 trong 3 – **Khô / thường**, **Mát 0–5 °C**, **Đông lạnh ≤ −18 °C** (mỗi loại ghi ngưỡng nhận hàng); **Quản lý hạn dùng** (1 công tắc) → **Hạn dùng (ngày)***; **Quản lý theo lô** tự bật khi có hạn dùng (tắt thì báo "xuất theo hạn dùng cần quản lý lô"); **Kiểm tra khi nhận** tự bật với Mát / Đông lạnh (chỉ QA tắt được, có cảnh báo ATTP); Điều kiện bảo quản (mô tả).
4. **Định mức:** **Hao hụt sơ chế %** (dùng khi công thức không ghi hao hụt riêng) · **Tồn tối thiểu**, **Tồn an toàn** (theo đơn vị kho) – kho có định mức riêng (màn Định mức tồn kho) thì dùng định mức kho; form liệt kê các kho đang có định mức riêng.
5. **Sơ chế & kho bảo quản (SCB-1.2, D-161):** nguyên liệu thô có ô **Cần sơ chế trước khi nấu** (hàng thô giao bếp sơ chế, cân lại rồi nhập kho dạng Đã sơ chế; công thức dùng dạng sơ chế) + **Giờ giữ tối đa ở kho bảo quản** (1–720 giờ, để trống = mặc định 24 giờ – cấu hình bản cài). Mã dạng Đã sơ chế / Đã nấu chỉ có ô giờ giữ, dạng chỉ đọc. Bản cài chưa bật quản lý sơ chế → dòng ghi "cài đặt ở đây sẽ áp dụng khi bật"; khi đã bật, lưu nguyên liệu thô có Cần sơ chế → **tự tạo mã dạng Đã sơ chế** (báo trong thông báo lưu).
6. **Ghi chú · Trạng thái** (Đang dùng / Ngừng dùng). Ngừng dùng nguyên liệu còn trong công thức / đề nghị / đơn mua chưa xong → vẫn lưu, báo *"Lưu ý: nguyên liệu còn trong …"* kèm số chứng từ.

**Một nguyên liệu – 3 dạng (SCB-1.2, D-161 a):** mã gốc = **Thô** (mua vào, có giá NCC); mã **Đã sơ chế** ("… (sơ chế)" – công thức dùng, nhập kho từ phiếu sơ chế) và **Đã nấu** ("… (đã nấu)" – chỉ khi có thành phẩm dư) là mã con, mã NL- tự sinh, kế thừa nhóm, đơn vị kho, bảo quản, luôn quản lý theo lô. Danh sách có cột **Dạng** (Thô · cần sơ chế / Đã sơ chế / Đã nấu) và dải lọc **Dạng nguyên liệu** (hiện khi đã có mã dạng con). Ô chọn nguyên liệu khi lập phiếu mua / bảng giá NCC **chỉ có mã Thô**. Khi bản cài bật sơ chế mà còn nguyên liệu Cần sơ chế chưa có mã → dải cảnh báo + nút **Tạo mã sơ chế (N)** (quyền Thêm; chạy lại không tạo trùng). Ngoài ra job **Tạo mã sơ chế còn thiếu** (05:00 hằng ngày, màn Job tự động) tự tạo mã cho nguyên liệu vừa bật cờ hàng loạt (nhập Excel / script) – lưu từng nguyên liệu ở form thì mã được tạo ngay. Mã sơ chế tự sinh **chưa có hạn dùng / giờ giữ riêng** – bếp / mua hàng kiểm lại ở tab Dạng & sơ chế. Trang chi tiết nguyên liệu → tab **Dạng & sơ chế**: 3 thẻ Thô → Đã sơ chế → Đã nấu (tồn mọi kho; dạng sơ chế: hao hụt sơ chế trung bình 30 ngày theo khối lượng, số phiếu, giá thực sau sơ chế = tiền hàng thô ÷ kg sau sơ chế; giờ giữ kho bảo quản), dạng chưa có mã → nút **Tạo mã …** (quyền Thêm); khối **Cài đặt sơ chế & kho bảo quản** và **Công thức dùng dạng sơ chế**. Mã gốc còn mã dạng con thì không xóa được. Ban đầu nguyên liệu thô nhóm Thịt …, gia cầm, thủy hải sản, rau củ được đánh dấu Cần sơ chế (gợi ý – bếp / mua hàng sửa ở form).

Lỗi thường gặp: *Chọn nhóm nguyên liệu trong danh mục*; *Giờ giữ tối đa ở kho bảo quản phải từ 1 đến 720 giờ*; *Chỉ tạo dạng sơ chế / đã nấu từ nguyên liệu thô (mã gốc)*; *Chọn đơn vị kho của nguyên liệu*; *Loại bảo quản phải là Khô / thường, Mát 0–5 °C hoặc Đông lạnh ≤ −18 °C*; *Đơn vị mua / xuất chưa quy đổi được về đơn vị kho*.

Danh mục chung. Lưu ý khi nhập nguyên liệu: kiểu bảo quản (Mát / Đông lạnh / thường – dùng để kiểm nhiệt độ nhận hàng), số ngày hạn dùng, tỷ lệ thu hồi, tồn an toàn. Quy đổi đơn vị phải có cho mọi cặp đơn vị công thức ↔ đơn vị tồn kho, thiếu thì MRP bỏ qua phần đó.
- *Nguyên liệu quản lý hạn dùng phải có số ngày hạn dùng lớn hơn 0*, *Tỷ lệ thu hồi phải trong (0, 100]*, *Hệ số quy đổi phải lớn hơn 0*, *Cặp quy đổi đơn vị này đã tồn tại*.

### 4.6 Trang chi tiết – phiếu mua, đơn mua, nguyên liệu (UI-6)
Bấm một dòng ở **Phiếu mua**, **Đơn mua** hoặc **Nguyên liệu** → mở **trang chi tiết toàn màn** (đường dẫn riêng, gửi được cho người khác; Ctrl + bấm hoặc bấm chuột giữa → mở tab mới). **← Danh sách** quay lại đúng bộ lọc, trang và vị trí cuộn đang xem. Quyền xem trang = quyền xem màn danh sách. Nút trên phần đầu là **đúng các nút trên dòng** của danh sách và chỉ hiện khi trạng thái / quyền cho phép (nút phụ nằm trong ⋯).
- **Đơn mua:** phần đầu số PO + trạng thái, NCC, ngày đặt / giao dự kiến, phiếu mua gốc (bấm để mở); **thanh tiến trình** Nháp → Chờ duyệt → Đã duyệt → Đã gửi NCC → Nhận một phần → Đã nhận đủ → Đóng (Hủy = đỏ). Nút **Nhận hàng**, **Gửi duyệt**, **Gửi NCC** / **Gửi lại NCC** (hộp sao chép tin – KD-1.6), **NCC đã xác nhận**, **Đóng PO**, **In đơn**; mục Thông tin đơn có **Gửi NCC** (giờ · kênh · người) và **NCC xác nhận**; ⋯ **Hủy đơn mua**, **Mở màn Phê duyệt**. 4 thẻ: Giá trị gồm VAT (chưa VAT) · Đã nhận % (số dòng còn chờ) · Phiếu nhập · Bị loại QC. Tab: Tổng quan · Dòng hàng (đặt / đơn giá / VAT / đã nhận / chờ QC / còn lại) · **Phiếu nhập & QC** (mỗi phiếu: kho, phiếu QC, kết quả, nhận / đạt / loại – bấm số phiếu mở trang phiếu nhập) · Duyệt (khi đã gửi duyệt) · Chứng từ liên quan · Tài liệu · Lịch sử.
- **Duyệt phiếu mua:** xem mục 4.2 (Phê duyệt › Phiếu mua – duyệt / từ chối từng NCC × ngày giao).
- **Phiếu mua:** trang chi tiết ‹ n / N › – 4 ô tổng tiền · NCC × ngày · số dòng · ngày giao sớm nhất + hạn gửi; bảng cây NCC × ngày giao → dòng hàng, trạng thái từng nhóm. Yêu cầu mua cũ (số `MH-…`, đề nghị lập trước PM-1) vẫn mở xem được.
- **Nguyên liệu (hồ sơ – DMTC-1):** phần đầu tên, mã, nhóm, nhãn **Cần sơ chế** / **Dưới tồn tối thiểu** / **N lô sắp hết hạn**; nút **Sửa**, **Danh sách lô**; **Danh sách · ‹ n / N ›** (phím ← →). Cảnh báo: **chưa có giá NCC đang hiệu lực** (mã sơ chế: giá tính theo dạng thô – nút Xem dạng & sơ chế) · **NCC ưu tiên đắt hơn NCC rẻ nhất** (chênh %, nút Xem giá). Cột trái: **Thông tin chung** (mã, nhóm, ĐVT kho, quy cách, bảo quản, hạn dùng, tồn tối thiểu / an toàn, ghi chú) + **Chỉ số** (giá NCC ưu tiên, số NCC có giá, chênh rẻ nhất – đắt nhất, tồn khả dụng, giá mua gần nhất). Tab: **Giá nhà cung cấp** (rẻ → đắt, thanh so sánh, nhãn Ưu tiên / Rẻ nhất, giá hết hiệu lực, lịch sử giá mua theo đơn mua; PM-2: giá quy về ĐVT kho, so giá trước, tỷ lệ chia, % đúng hẹn, nút **Đặt ưu tiên** / **Sửa** / **Chia tỷ lệ NCC…** / **+ Thêm giá** – chỉ người có quyền giá) · **Đơn mua & nhận hàng** (PM-2: "n đơn đang mở · còn chờ nhận x"; bảng đơn mua có nguyên liệu này: Đặt / Đã nhận / Còn chờ, nhãn *trễ*; **Phiếu nhận gần nhất** – nhãn *Đang nhập – sơ chế* khi hàng còn ở khâu sơ chế) · **Dùng trong món** (món có công thức đang dùng nguyên liệu này + định lượng; bấm tên món mở trang món nếu có quyền xem Món ăn) · **Tồn kho** (theo kho, lô còn tồn hết hạn trước xuất trước, giao dịch kho gần đây) · **Dạng & sơ chế** · Lô · Chứng từ liên quan · Tài liệu · Lịch sử.

### 4.7 Chọn nhà cung cấp theo giá thực sau sơ chế (SCB-1.5)
Điều hành › **Hao hụt & nhà cung cấp** (`dash-waste`): tab **Nhà cung cấp** đánh giá từng NCC trong tháng (hao hụt sơ chế so chuẩn, giao thiếu, sự cố chưa xong, giao đúng hạn, **tiền mất thêm**, nhãn *Tốt / Theo dõi / Cần xem lại*) – cùng số ở hồ sơ NCC › tab **Hao hụt**; tab **Nguyên liệu** so các NCC của cùng một nguyên liệu theo **giá thực = giá mua ÷ (1 − hao hụt sơ chế)**, nhãn **rẻ nhất** / **ít mẫu**, biểu đồ hao hụt 6 tháng theo NCC, cảnh báo giao thiếu so phiếu giao NCC. Mua hàng / Trưởng mua hàng có nút **Xuất Excel** để gửi kèm khi đàm phán giá. Cách tính chi tiết: HDSD Ban điều hành mục *Hao hụt & nhà cung cấp*.

**Đề xuất chuẩn hao hụt (SCB-4.2, D-161 j):** tab **Chuẩn hao hụt** của màn này – hệ thống tính **trung vị** hao hụt đo 60 ngày theo nguyên liệu × NCC × khâu (sơ chế / giao); dòng đủ 8 phiếu trở lên chọn được. Tích dòng → sửa số ở ô **Đề xuất** nếu cần (mặc định = trung vị) → **Gửi đề xuất** → chọn ngày áp dụng → lãnh đạo duyệt ở **Phê duyệt › Chuẩn hao hụt**. Chuẩn được duyệt dùng làm dải cảnh báo (chuẩn ± 3 × độ lệch trung vị) trên màn và thông báo hằng sáng.

**Mua thẳng mã sơ chế sẵn (SCB-1.4b, D-162 f):** NCC giao hàng đã sơ chế → ô chọn nguyên liệu ở form **giá NCC**, **Lập phiếu mua** cho chọn cả mã **… (sơ chế)** (không cho mã đã nấu). Nhận hàng mã sơ chế nhập kho thẳng, không qua phiếu sơ chế. So sánh: hồ sơ nguyên liệu tab **Dạng & sơ chế** – thẻ mã sơ chế hiện **Mua sơ chế sẵn** (giá NCC thấp nhất đang hiệu lực) và **Mua thô ÷ (1 − hao hụt)** (giá thô thấp nhất ÷ (1 − hao hụt TB 30 ngày)), kèm dòng "… đang rẻ hơn". Màn Hao hụt & nhà cung cấp có dòng nhãn **mua sơ chế sẵn** (hao hụt 0, giá thực = giá mua) cạnh các NCC hàng thô.

**Excel dưới tồn tối thiểu (SCB-1.4b, D-162 j):** Kho › Tồn kho → **Xuất Excel › Dưới tối thiểu** (gợi ý mua tới mức an toàn, NCC ưu tiên) – dùng để lập phiếu mua bổ sung. Chi tiết: HDSD Kho mục 12.

**Lập phiếu mua từ Tồn kho (KHO-4.6, D-187):** Kho › Tồn kho → bấm nhãn **n dưới tối thiểu** → tick mặt hàng → **Lập phiếu mua n** (số gợi ý = mức an toàn − xuất được, sửa được) → hệ thống ghi yêu cầu mua rồi mở **Lập phiếu mua** – dòng thiếu hiện sẵn trong ô thiếu của kế hoạch tuần. Cột / ô **Giá trị** tồn chỉ hiện cho người có quyền xem giá NCC. Nhân viên kho bấm **Yêu cầu mua n** → yêu cầu Nháp chờ Mua hàng (cùng chỗ hiện), không tự gửi duyệt được.

### 4.8 Đơn mua tuần, đơn phát sinh, báo giá tháng (SCB-3, sửa theo PM-1)
Chỉ có khi công ty bật **đặt hàng theo tuần** (quản trị bật `Purchase:WeeklyOrder`). Tắt thì mọi đơn là đơn theo ngày.

| Mốc | Việc |
|---|---|
| Ngày 25 (cấu hình) + cuối tháng | Hệ thống nhắc lấy báo giá tháng sau của các NCC → nhập ở **trang Nhà cung cấp** (Nhập báo giá Excel / Thêm giá, áp dụng từ ngày 1). |
| Trước tháng mới | **Nhà cung cấp → Báo giá tháng**: xem so với tháng trước → **Chốt báo giá**. Chốt rồi thì giá trong tháng không sửa được; cần sửa → **Mở khóa** (bắt buộc lý do). |
| Thứ 6 17:00 | Thực đơn tuần sau **khóa sửa**. Thứ 6 20:00 chốt suất tuần sau. |
| Cuối tuần | Mua hàng **lập phiếu mua** cho tuần sau (Lập phiếu mua → *Tuần tới*). **Không còn tự chốt đơn tuần Thứ 7 17:00** (nút *Chốt đơn tuần ngay* báo "Không còn chốt đơn tuần…"). |
| Phân loại | Phần của phiếu có ngày giao thuộc tuần sau, **duyệt trước Thứ 2 tuần đó** = **đơn tuần** (số `DT-YYMMDD-NNN`); duyệt sau đó = **đơn phát sinh**. |
| Trong tuần | Khách tăng suất → ô **thiếu** trên Kế hoạch mua tuần → lập phiếu bổ sung; khách giảm → ô **dư** → phiếu giảm (Báo giảm khi đơn đã gửi). |

**Tab Đơn tuần** (xem): bảng theo NCC × ngày (T2 … CN), **Xuất Excel** mỗi NCC một sheet, **Ghi đã gửi NCC** cho cả tuần (chọn kênh) – dùng được khi đã có đơn tuần đã duyệt.


## 5. Trạng thái

| Chứng từ | Luồng |
|---|---|
| Ô kế hoạch mua tuần | Đủ / Chờ duyệt / Thiếu n / Dư n (tính lại mỗi lần mở) |
| Phiếu mua | Chờ duyệt → Đã duyệt / Duyệt một phần / Từ chối |
| Yêu cầu mua (hệ thống ghi, chờ Mua hàng đưa vào phiếu) | Nháp → (đã lên phiếu PM-…) |
| Đơn mua (PO) | Nháp (trong phiếu chờ duyệt) → Đã duyệt → Đã gửi NCC → Nhận một phần → Đã nhận đủ → Đóng; Hủy |

## 6. Lỗi / cảnh báo thường gặp

| Thông báo | Cách xử lý |
|---|---|
| Phiếu mua chưa có dòng nào có số lượng… | Nhập số cần mua thêm (hoặc số âm để giảm) |
| Mỗi dòng phiếu mua phải chọn nhà cung cấp | Chọn NCC trên dòng |
| … chưa có giá hiệu lực cho … ngày giao … | Chọn NCC khác hoặc cập nhật giá ở **Nguyên liệu › Giá nhà cung cấp** |
| Đã quá hạn gửi NCC cho hàng giao … | Sau 20:00 không lập phiếu cho ngày mai – xử lý theo thẻ "thiếu sau giờ chốt" (tồn / thay thế / mua ngoài) |
| Cảnh báo: … dưới mức đặt tối thiểu … của NCC | Vẫn lưu được; nên đặt đủ mức tối thiểu hoặc gọi NCC |
| Đơn mua chỉ sinh từ phiếu mua đã duyệt – lập phiếu mua ở màn Mua hàng | Không tạo / gửi duyệt đơn mua tay nữa – lập phiếu mua |
| Không sửa dòng đơn mua trực tiếp… | Lập phiếu bổ sung hoặc giảm |
| Yêu cầu mua không gửi duyệt riêng… | Đưa yêu cầu vào phiếu mua (ô thiếu trên Kế hoạch mua tuần) |
| Không còn chốt đơn tuần… | Lập phiếu mua *Tuần tới* |
| … còn … chưa giảm được (đơn đã nhận hàng…) | Báo NCC / Kho xử lý phần đã nhận |
| Cảnh báo: nguyên liệu … thiếu quy đổi đơn vị … | Thêm quy đổi đơn vị |
| PO đã có phiếu nhập … – không hủy được (đóng PO bằng Close) | Dùng **Đóng** |
| PO còn phiếu nhập chưa ghi sổ: … | Nhân viên kho ghi sổ / hủy phiếu trước khi đóng |
| Nhà cung cấp đang ngừng giao dịch | Chọn NCC khác |

## 7. Trên điện thoại (bot Telegram đã ngừng từ 21/12/2026 – D-208)

- Mở web trên điện thoại (giao diện co giãn): việc hôm nay ở **Trang chủ** và **Việc của tôi**; thao tác làm trên các màn ở mục 2 – 4.
- Nguyên liệu ngày mai, PO sắp về / trễ, hàng về hôm nay, tồn dưới mức, cận date: xem trên các màn ở mục 2.
- Thông báo (qua thông báo web (`00_CHUNG.md` mục **Thông báo sau khi bỏ bot**)): ngày mai còn thiếu chưa lên phiếu, đơn đã duyệt chưa gửi NCC, thiếu sau giờ chốt, PO trễ hẹn, 🔴 QC đầu vào không đạt.
- Người có quyền **Duyệt phiếu mua**: duyệt / từ chối trên màn **Phê duyệt** (`wf-inbox`) – cả phiếu hoặc từng phần (`12_QUAN_LY_DUYET.md`).
