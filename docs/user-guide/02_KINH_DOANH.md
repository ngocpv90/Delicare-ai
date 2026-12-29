---
screens: [hr-my, dash-exec, kpi-daily, cost-meal, ai-tasks, crm-customer, crm-contract, crm-order-week, crm-order, crm-reconciliation, log-complaint, crm-billing, sal-retail-order, sal-retail-product, menu-menu, menu-dish, log-route, log-execution, log-packaging-ledger, log-packaging-type, knowledge, knowledge?folder=20, knowledge?folder=30, knowledge?folder=55, knowledge?folder=70, knowledge?folder=80, knowledge?folder=99, knowledge?folder=15, knowledge?folder=20-hd, knowledge?folder=80-hdsd, crm-contact, crm-location]
roles: [SAL-SALES, SAL-CON, SAL-HEAD, SAL-CS]
updated: 2026-12-23
---
# 02 – Kinh doanh, hợp đồng, đơn hàng

## 1. Bạn là ai

> **MH-1.2 (D-217 b – 23/12/2026):** **Đăng ký suất tuần** (chi tiết tuần) và **Đơn hàng theo ngày** có thêm tab **Nguyên liệu**: Cần · Tồn dùng được · Đơn mua đang về · **Thiếu / dư**; mở dòng xem cách ra số (món × suất × định lượng); phần theo suất khách chưa xác nhận ghi riêng. Tab số suất có dải "Thiếu n nguyên liệu" + nút **Lập phiếu mua** (mở trang Lập phiếu mua đã điền sẵn phần thiếu). Sửa số suất → phần thiếu đổi theo. Phiếu mua do **CEO** duyệt (Phê duyệt › Phiếu mua).
>
> **OW-PM-1 (24/12/2026):** dải báo nói rõ 3 phần: **Thiếu n nguyên liệu** (còn lập phiếu được → có nút **Lập phiếu mua**) · **n nguyên liệu đã lên phiếu mua chờ duyệt: PM-…** (bấm số phiếu để mở) · **n nguyên liệu thiếu ở ngày đã quá giờ chốt** (không lập phiếu được nữa – báo Mua hàng mua gấp). Đã lên phiếu hết → dải xanh dương "Đã lên phiếu mua đủ phần thiếu – chờ duyệt", không còn nút. Trang Lập phiếu mua mở ra **đúng các ngày của tuần / ngày đang xem**; nếu không còn gì để lập thì báo rõ, không hiện bảng trống.


- Nhóm quyền: **SAL-SALES** (2.2 Bán hàng) và **SAL-CON** (2.3 Quản lý hợp đồng / đơn hàng). Cùng một bộ quyền.
- Bot: đã ngừng (D-208) – làm việc trên web (mở được trên điện thoại), tin nhận qua thông báo (mục 7).
- Việc chính: hồ sơ khách hàng, hợp đồng + loại suất (điều chỉnh giá bằng phụ lục trong hợp đồng), dự báo, **đơn hàng hằng ngày (chốt trước 20:00)**, đối soát suất.

## 2. Màn hình được dùng

<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->
Quyền theo ma trận D-79 (đủ 20 nhóm: `docs/claude/MENU5_MATRIX.md`).

| Menu › Mục | screen-id | SAL-SALES | SAL-CON | SAL-HEAD | SAL-CS |
|---|---|---|---|---|---|
| Trang chủ › Trang chủ | `home` | X | X | X | X |
| Trang chủ › Giao việc | `wf-task` | X | X | X + Thêm | X |
| Trang chủ › Trợ lý | `ai-bot-tro-ly` | X | — | X | — |
| Phê duyệt › Đơn đặt suất (sửa sau chốt) | `wf-inbox?type=crm-order` | — | — | Duyệt | — |
| Phê duyệt › Lệnh của agent | `wf-inbox?type=ai-agent-cmd` | Duyệt | — | Duyệt | — |
| Phê duyệt › Duyệt SOP | `wf-inbox?type=kb-sop` | — | — | Duyệt | — |
| Ban điều hành › Bảng điều hành | `dash-exec` | X | — | X | — |
| Ban điều hành › Hao hụt & nhà cung cấp | `dash-waste` | X + Thêm (IX) | — | X + Thêm (IX) | — |
| Ban điều hành › Chỉ số kinh doanh | `kpi-daily` | X | — | X | — |
| Ban điều hành › Giá vốn & lãi gộp | `cost-meal` | X (IX) | — | X (IX) | — |
| Ban điều hành › Bản tin kho buổi sáng | `ai-ban-tin-kho` | X | — | X | — |
| Ban điều hành › Nhắc chốt suất | `ai-ban-tin-kd` | X | — | X | — |
| Khách hàng & NCC › Khách hàng | `crm-customer` | Q (IX) | Q (IX) | Q (IX) | X |
| Khách hàng & NCC › Hợp đồng | `crm-contract` | Q (IX) | Q (IX) | Q (IX) | — |
| Khách hàng & NCC › Phản ánh khách hàng | `log-complaint` | S | X | S | S |
| Khách hàng & NCC › Nhà cung cấp & báo giá | `scm-supplier` | Q | — | Q | — |
| Khách hàng & NCC › Nguyên liệu | `scm-ingredient` | Q | — | Q | — |
| Khách hàng & NCC › Bảng giá nhà cung cấp (tab của Nhà cung cấp, không lên menu) | `scm-supplier-material` | Q | — | Q | — |
| Kế hoạch kinh doanh › Món ăn | `menu-dish` | S | X | S | X |
| Kế hoạch kinh doanh › Menu món ăn | `menu-set` | S (Xuất) | — | S (Xuất) | — |
| Kế hoạch kinh doanh › Thực đơn tuần | `menu-menu` | Q | X | Q | X |
| Kế hoạch kinh doanh › Đăng ký suất tuần | `crm-order-week` | Q (IX) | Q (IX) | Q (IX) | — |
| Kế hoạch kinh doanh › Đơn hàng theo ngày | `crm-order` | Q (IX) | Q (IX) | Q (IX) | X |
| Kế hoạch kinh doanh › Mua hàng | `scm-purchase` | S (IX) | — | S (IX) | — |
| Kế hoạch kinh doanh › Kế hoạch tuần | `week-plan` | S (Xuất) | X (Xuất) | S (Xuất) | X |
| Kế hoạch kinh doanh › Đơn mua hàng (tab của Mua hàng, không lên menu) | `scm-po` | X (IX) | — | X (IX) | — |
| Kế hoạch kinh doanh › Công thức chế biến | `menu-recipe` | X | — | X | — |
| Kho › Việc kho hôm nay | `scm-today` | X | — | X | — |
| Kho › Sơ chế hôm nay (tab của Việc kho hôm nay, không lên menu) | `scm-prep` | X | — | X | — |
| Kho › Tình trạng kho | `scm-inv-balance` | X (IX) | — | X (IX) | — |
| Kho › Chứng từ kho | `scm-docs` | X | — | X | — |
| Kho › Nhận hàng (tab của Chứng từ kho, không lên menu) | `scm-gr` | X | — | X | — |
| Kho › Xuất kho (tab của Chứng từ kho, không lên menu) | `scm-issue` | X | — | X | — |
| Kho › Trả hàng NCC (tab của Chứng từ kho, không lên menu) | `scm-supplier-return` | Sửa | — | Sửa | — |
| Sản xuất › Kế hoạch sản xuất | `prod-plan` | S | — | S | — |
| Sản xuất › Bếp hôm nay | `prod-kitchen-today` | X | — | X | — |
| Sản xuất › Sổ sản xuất | `prod-book` | X (IX) | — | X (IX) | — |
| Chất lượng & ATTP › Ghi ATTP hôm nay | `qc-record` | X | — | X | — |
| Chất lượng & ATTP › Hậu kiểm QA | `qc-review` | X | — | X | — |
| Chất lượng & ATTP › Sự cố nhà cung cấp | `qc-supplier-issue` | X | — | X | — |
| Chất lượng & ATTP › Sổ ATTP | `qc-book` | X (IX) | — | X (IX) | — |
| Chất lượng & ATTP › Bộ kiểm tra ATTP | `qc-checklist` | X | — | X | — |
| Chất lượng & ATTP › Sổ kiểm tra hàng nhập (tab của Sổ ATTP, không lên menu) | `qc-inspection` | X | — | X | — |
| Chất lượng & ATTP › Kiểm tra theo ca / mẻ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-checklist-result` | X | — | X | — |
| Chất lượng & ATTP › Nhật ký nhiệt độ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-temperature` | X | — | X | — |
| Chất lượng & ATTP › Vệ sinh khay hộp (tab của Ghi ATTP hôm nay, không lên menu) | `qc-cleaning` | X | — | X | — |
| Giao vận › Kế hoạch giao vận | `log-plan` | X | — | X | — |
| Giao vận › Giao hàng hôm nay | `log-route` | X | X | X | — |
| Giao vận › Sổ giao hàng | `log-execution` | X | X | X | X |
| Giao vận › Khay hộp theo khách (tab của Sổ giao hàng, không lên menu) | `log-packaging-ledger` | X | X | X | — |
| Kế toán › Đối soát suất ăn | `crm-reconciliation` | S | X | S | X |
| Kế toán › Bảng kê thanh toán | `crm-billing` | X (IX) | X (IX) | Q (IX) | — |
| Danh mục & tài liệu › Danh mục | `sys-catalog` | X | X | X | — |
| Danh mục & tài liệu › Kho tri thức | `knowledge` | X | X | X | X |
| Danh mục & tài liệu › Đơn vị tính | `scm-uom` | Q | — | Q | — |
| Danh mục & tài liệu › Kho & vị trí | `scm-warehouse` | X | — | X | — |
| Danh mục & tài liệu › Loại hộp / khay | `log-packaging-type` | X | X | X | — |
| Danh mục & tài liệu › Định mức bao bì | `log-packaging-norm` | X | — | X | — |
| Danh mục & tài liệu › Hướng dẫn sử dụng | `user-guide` | X | X | X | X |
| Danh mục & tài liệu › 20 Kinh doanh & Hợp đồng | `knowledge?folder=20` | X | X | S | X |
| Danh mục & tài liệu › 30 Thực đơn & Công thức | `knowledge?folder=30` | X | — | X | — |
| Danh mục & tài liệu › 40 Kho & Truy xuất | `knowledge?folder=40` | X | — | X | — |
| Danh mục & tài liệu › 50 Sản xuất | `knowledge?folder=50` | X | — | X | — |
| Danh mục & tài liệu › 55 Giao vận | `knowledge?folder=55` | X | — | X | X |
| Danh mục & tài liệu › 70 Nhân sự | `knowledge?folder=70` | X | X | X | X |
| Danh mục & tài liệu › 80 Đào tạo | `knowledge?folder=80` | X | X | X | X |
| Danh mục & tài liệu › 99 Mẫu | `knowledge?folder=99` | X | X | X | X |
| Danh mục & tài liệu › 15 Họp & giao ban | `knowledge?folder=15` | — | — | S (IX) | — |
| Danh mục & tài liệu › 20 › Hợp đồng khách hàng | `knowledge?folder=20-hd` | S (IX) | S (IX) | S (IX) | — |
| Danh mục & tài liệu › 40 › Hợp đồng nhà cung cấp | `knowledge?folder=40-hd` | X (IX) | — | X (IX) | — |
| Danh mục & tài liệu › 80 › Hướng dẫn sử dụng | `knowledge?folder=80-hdsd` | X | X | X | X |
| Quản trị hệ thống › Giao xử lý câu hỏi trợ lý | `ai-tasks` | S | — | S | — |
<!-- MENU5:END -->

Mặc định nhóm KD **không có quyền duyệt** (lệch suất, sửa đơn sau giờ chốt, hợp đồng do Ban điều hành duyệt – xem `12_QUAN_LY_DUYET.md`).

## 3. Việc trong ngày

| Giờ | Việc | Màn |
|---|---|---|
| Đầu kỳ | Tạo / gia hạn hợp đồng, gửi duyệt | `crm-contract` |
| Thứ Năm – trước 16:00 thứ Sáu | Xem gợi ý dự báo tuần sau, sửa ô cần, Công bố (quá 16:00 thứ Sáu hệ thống tự công bố) | `crm-order-week` |
| 07:00 | **Trang chủ**: việc của tôi hôm nay + việc chờ tôi duyệt (thay Thẻ ngày của bot – D-208) | Trang chủ |
| Hằng ngày, trước 20:00 | Nhập số ngày mai → khách xác nhận → báo suất (làm ở **Việc của tôi**) | `hr-my`, `crm-order` |
| **18:00** | **Thẻ việc Kinh doanh** (thông báo + chuông 🔔): còn bao nhiêu việc trước 20:00 – điểm giao chưa có số, đơn chưa xác nhận, khách chưa báo suất, khách / agent gửi đề xuất chờ duyệt – xử lý nốt | thông báo, chuông |
| **20:00** | Hệ thống tự **chốt** mọi đơn Đã xác nhận của ngày mai | tự động |
| Sau 20:00 | Thay đổi đơn ngày mai → xin duyệt (mục 4.6) | `crm-order` |
| Sau giao hàng | Xác nhận dòng khớp (1 nút), xử lý dòng chênh lệch, chốt đối soát | `crm-reconciliation` |

**Giờ chốt:** đơn cho ngày ăn D phải xong trước **20:00 ngày D-1**.

### 3.1 Việc của tôi – trang đầu của Kinh doanh (KD-1.5, D-165 c)
Mở **Việc của tôi** là thấy việc cần làm, làm xong ngay trên thẻ, không phải chuyển màn:
- **Đầu trang:** tiêu đề *Còn N việc trước 20:00* (sau 20:00: *Đã chốt 20:00 · N việc theo dõi*; từ 00:00 ngày ăn: *Suất ngày … đã khóa*), số suất ngày mai của khách mình phụ trách, vòng đếm ngược tới giờ chốt; 3 thanh tiến độ **Điểm giao có số · Đã báo khách · Đã xác nhận**.
- **Khách vừa gọi / nhắn?** – gõ tên khách → bảng nhanh: suất ngày mai, đã báo khách chưa, phản ánh đang mở, hợp đồng đến ngày nào; nút **Khách đổi số suất** (ô − / + từng điểm giao × bữa: trước 20:00 lưu thẳng; sau 20:00 chọn lý do → gửi Trưởng phòng KD / COO duyệt, hạn 23:59; từ 00:00 ngày ăn không sửa được), **Khách phản ánh** (khi tài khoản có quyền Thêm phản ánh), **Tin báo suất**, **Mở hồ sơ khách đầy đủ**.
- **CẦN LÀM:** thẻ theo độ gấp – *Duyệt yêu cầu khách gửi qua bot* (Từ chối / Duyệt), *Đơn chưa xác nhận* (Khách xác nhận), *Báo suất ngày mai cho N khách* (**Sao chép cả N** → dán vào Zalo nhóm từng khách, hệ thống ghi Đã báo; **Từng khách** để xem / sao chép riêng; trình duyệt chặn sao chép thì hiện ô tin để sao chép tay rồi bấm **Ghi đã báo**), *Bot đã từ chối* (Gửi duyệt), *Nhập số* / *Xem đơn* (mở màn tương ứng).
- **Tuần sau (DKT-1.4, D-169):** từ đầu tuần tới **20:00 Thứ 6** – *Nhập số dự kiến cho N điểm khách mới* · *N điểm khách sửa số tuần sau – xem & xác nhận* · *N điểm chưa gửi khách số tuần sau* · *N điểm chờ khách xác nhận* (khách im lặng → hệ thống tự xác nhận lúc chốt tuần); bấm mở Đăng ký suất tuần đúng tuần. Thứ 6 16:00 thông báo nhắc thêm danh sách khách chưa có số.
- **ĐÃ XONG:** việc đã làm hôm nay (báo suất, xác nhận đơn, duyệt / từ chối) kèm giờ.
- **Trưởng phòng KD:** thẻ *yêu cầu sửa sau chốt chờ duyệt* (Từ chối / Duyệt) + bảng **Tiến độ đội** (Khách · Điểm có số · Đã báo khách · Đơn đã xác nhận theo từng nhân viên).
- **CỦA RIÊNG TÔI** (bấm để mở): chấm công, ca, đơn nghỉ / đổi ca, chuyến giao – như trước.


**Menu của nhân viên kinh doanh (KD-1.8, D-165 n):** Việc của tôi · Đơn hàng theo ngày · Đăng ký suất tuần · Khách hàng · Phản ánh khách hàng · Hợp đồng · Đối soát suất ăn · Bảng kê thanh toán · Thực đơn tuần · Kho tri thức · Hướng dẫn sử dụng. Không còn Món ăn, các màn giao hàng / khay hộp, Bán lẻ (thông tin giao hàng, khay hộp, thu hồi vỏ của khách vẫn xem ở **Hồ sơ khách hàng 360**). Không còn mục **Phê duyệt**: đề xuất của khách qua bot Zalo và đề xuất đổi số của Trợ lý AI (agent KD) hiện thành **thẻ Duyệt / Từ chối** ngay ở Việc của tôi. NV KD được **ghi phản ánh** (nút *Khách phản ánh* ở bảng nhanh của khách) – CSKH / QA xử lý và đóng. NV KD được **tải phiếu** ở Đăng ký suất tuần để gửi khách.

## 4. Thao tác từng bước

### 4.1 Khách hàng 360° – `crm-customer`
**Điều khoản (BIZ-3.6):** form khách hàng có ô **Ngưỡng thất thoát khay (%)** – trống = theo cấu hình chung (3 %); vượt ngưỡng → cảnh báo thất thoát khay và tính phí trên bảng kê (nếu có phí / khay). **Cách tính tiền theo hợp đồng (D-78):** khi tạo hợp đồng chọn *Cách tính tiền đối soát* (Theo cấu hình chung / Theo số khách nhận / Theo suất ăn thực tế / Theo số đặt – chốt); chi tiết hợp đồng có nút **Đổi** (quyền Sửa) – áp cho các lần đối soát sau.
- **Thêm / sửa khách hàng (CUST-1, D-205 – form một trang):**
  1. Bấm **Thêm khách hàng** (đầu trang) → chọn **Doanh nghiệp | Cá nhân** ở đầu form (đổi được trước khi lưu, dữ liệu đã nhập được giữ).
  2. **Thông tin chính** – Doanh nghiệp: Tên doanh nghiệp*, Tên giao dịch (tự điền theo tên doanh nghiệp, sửa được), **Mã số thuế***, Điện thoại*, Địa chỉ trụ sở*. Cá nhân: Họ*, Tên*, Số CCCD, Điện thoại*, Địa chỉ*. Rời ô Mã số thuế / CCCD → hệ thống báo ngay nếu **đã có khách dùng số này** (kèm mã và tên khách đó). Nút **Tra cứu MST** chỉ hiện khi quản trị đã bật nguồn tra cứu (`TaxCodeLookup`) – tự điền tên, địa chỉ.
  3. **Người liên hệ** (bảng, chỉ khách Doanh nghiệp): mỗi dòng Họ tên · Chức vụ · SĐT · Email · **Vai trò** (bấm chọn nhiều: *Đại diện pháp luật · Chủ doanh nghiệp · Người liên hệ*) · **Liên hệ chính** (chọn 1). Mỗi dòng cần ít nhất 1 vai trò; dòng có vai trò *Người liên hệ* cần SĐT hoặc email; chưa chọn liên hệ chính → hệ thống lấy người liên hệ đầu tiên. Một người giữ nhiều vai trò thì chỉ nhập 1 dòng. Khách cá nhân không có bảng liên hệ.
  4. **Điểm giao hàng** (bảng): Tên điểm · Địa chỉ* · Giờ nhận từ – đến · Người nhận · Mặc định. Ô **Dùng địa chỉ trụ sở (thường trú) làm điểm giao đầu tiên** được chọn sẵn khi tạo mới. Ô *Người nhận* gợi ý tên trong bảng liên hệ; gõ tên mới → bấm **+ Thêm vào người liên hệ** để đưa người đó vào bảng liên hệ.
  5. **Thông tin bổ sung** (gập): Số / ngày / nơi cấp ĐKKD, email, Ngành, Quy mô, Nguồn, NV phụ trách, Chi nhánh phục vụ, Ghi chú (cá nhân: giới tính, ngày sinh, ngày / nơi cấp CCCD, nghề nghiệp). Ô chọn chỉ chọn trong danh mục.
  6. Bấm **Lưu** (hoặc **Lưu & tạo tiếp** để mở form trống ngay). Lỗi hiện đỏ dưới đúng ô / dòng; lỗi bất kỳ → không lưu gì. Đóng form khi đã nhập dữ liệu → hệ thống hỏi lại trước khi bỏ.
  - **Sửa:** cùng form, có đủ bảng liên hệ và điểm giao. Người liên hệ có tài khoản Zalo / điểm giao đã có đơn không xóa được – bấm bỏ thì chuyển **Ngừng hoạt động**. Loại khách khóa khi khách đã có hợp đồng / đơn.
  - Hồ sơ 360 và cột **Liên hệ chính** ở danh sách đọc từ bảng người liên hệ (không còn các ô người liên hệ cũ trên khách hàng). Mã `KHB-…` / `KHC-…` máy chủ tự sinh.
- **Nhập khách hàng từ Excel (CUST-1.B, D-205 k–m – cần quyền Thêm ở màn Khách hàng):** nút **Nhập từ Excel** ở đầu trang (màn hẹp: trong ⋯).
  1. **Tải file mẫu** – 1 file 3 sheet *Khach_hang · Nguoi_lien_he · Diem_giao_hang* nối nhau bằng cột **Mã tham chiếu** (tự đặt, vd K1, K2…), sheet *Huong_dan* giải thích từng cột; cột có `*` bắt buộc; ô danh mục (Loại KH, Ngành, Quy mô, Nguồn, NV phụ trách, Trạng thái) có danh sách chọn. Xóa dòng ví dụ trước khi điền. File mẫu cũ (khác phiên bản) bị từ chối – tải lại mẫu mới.
  2. **Chọn file và kiểm tra** (.xlsx, ≤ 5 MB, ≤ 2.000 khách – cấu hình `CustomerImport`). Hệ thống kiểm toàn bộ, **chưa ghi gì**: thẻ *Hợp lệ · Có lỗi · Đã có trong hệ thống* (theo MST / CCCD), bảng lỗi (sheet · dòng · cột · lý do, lọc theo sheet), 20 khách hợp lệ đầu. **Tải file lỗi** = chính file đã nộp, ô lỗi tô đỏ + cột *Lỗi* cuối mỗi sheet – sửa rồi tải lên lại.
  3. Chọn cách xử lý khách **đã có**: *Bỏ qua* (mặc định) hoặc *Cập nhật* (ghi đè ô có giá trị trong file, thêm liên hệ / điểm giao mới khác tên). Còn lỗi → phải sửa file hoặc đánh dấu **Chỉ nhập các khách hàng hợp lệ**. Bấm **Xác nhận nhập** → bảng kết quả *Tạo mới · Cập nhật · Bỏ qua · Không ghi được* (mỗi khách ghi riêng – một khách lỗi không làm hỏng khách khác). Mỗi lần kiểm tra chỉ xác nhận được **1 lần** (kết quả kiểm tra giữ 60 phút).
  - Trên 200 khách: nhập **chạy nền**, hộp thoại hiện thanh tiến độ – đóng được, theo dõi lại ở tab **Lịch sử nhập** (lưu ý: API khởi động lại giữa chừng thì lần nhập đang chạy dừng, khách đã ghi vẫn giữ – nhập lại file với *Bỏ qua*).
  - **Xem khách vừa nhập** / tab **Lịch sử nhập** (thời điểm, người nhập, tên file, kết quả) → danh sách chỉ hiện khách của lần nhập đó, dòng *Xem tất cả khách hàng* để bỏ lọc.
- **Danh sách (DMTC-3, D-174 – theo khuôn Món ăn / Nguyên liệu):** cột Mã · **Khách hàng** (tên hiển thị đậm, tên pháp lý dòng nhỏ khi khác) · Loại · **Hợp đồng hiệu lực** (số hợp đồng, "đến dd/mm/yyyy", nhãn cam **còn n ngày** khi ≤ 60 ngày; khách đang hoạt động chưa có hợp đồng hiệu lực → nhãn *Chưa có*) · Điểm giao · Suất TB / ngày (7 ngày – đơn Đã giao / Đã đối soát 7 ngày đã qua ÷ 7) · Trạng thái. Ô tìm không dấu theo mã, tên hiển thị, tên pháp lý ("co loa" → khách Cổ Loa). Nút lọc thả xuống chọn nhiều: **Trạng thái · Loại khách · Điểm giao** (có / chưa có; thêm **Chi nhánh** khi khách thuộc > 1 chi nhánh), thẻ lọc ✕ + Xóa tất cả. Chân bảng "1–20 / 49 khách hàng · [20] dòng/trang" (10 / 20 / 50 / 100, nhớ theo màn).
- **Tab việc cần xử lý** (thay 4 thẻ chỉ số cũ): **Tất cả · Sắp hết hợp đồng** (hợp đồng hiệu lực còn ≤ 60 ngày) **· Chưa có hợp đồng hiệu lực · Thiếu mã số thuế** (khách Doanh nghiệp, phục vụ xuất hóa đơn / AMIS) – 3 tab việc chỉ đếm khách **đang hoạt động**, số cam khi > 0.
- **Bấm một dòng → màn Hồ sơ khách hàng 360 (cả trang)** – nút **‹ Danh sách** (hoặc đường dẫn "Danh sách khách hàng") quay về **đúng tab, bộ lọc, trang** đang xem; **‹ n / N ›** (phím ← →) đi khách trước / sau trong danh sách đang lọc (mở hồ sơ từ chỗ khác → không có ‹ ›). Phần đầu: phần đầu (chữ viết tắt, tên, mã, loại, trạng thái, ngành, chi nhánh, NV phụ trách, địa chỉ, điện thoại, MST / CCCD) + nút **Sửa**, **Tạo đơn**, **Ghi phản ánh**, ⋯ (**Tạo hợp đồng**, **In hồ sơ**, **Ngừng hoạt động**) theo quyền; 4 thẻ chỉ số; các tab **Tổng quan** (khối *Cần chú ý*: hợp đồng còn ≤ 30 ngày, phản ánh quá hạn, khay thất thoát vượt ngưỡng, chưa chốt đơn ngày mai sau 19:00, thiếu điểm giao / liên hệ chính · Thông tin khách hàng · Điểm giao và liên hệ · Hợp đồng hiện hành · biểu đồ Suất đặt – giao – nhận 30 ngày · Đơn hàng gần đây), **Hợp đồng và giá**, **Đơn hàng** (lọc ngày ăn từ – đến, trạng thái), **Giao nhận**, **Đối soát**, **Khay hộp**, **Phản ánh**, **Dự báo và thực đơn**, **Tài liệu** (tải lên ≤ 20 MB), **Lịch sử** (+ Liên quan). Tab chỉ hiện khi tài khoản có quyền xem màn tương ứng; bấm dòng trong tab để mở chứng từ.
- **Tab Tổng quan (UI-2R, D-69):** hai cột – **trái 1/3 "Thông tin khách hàng"**: người liên hệ chính (+ chức vụ) · điện thoại liên hệ + tổng đài · email · địa chỉ · NV phụ trách · chi nhánh phục vụ; nhóm **Pháp lý** (mở sẵn; khách cá nhân: ngày sinh / CCCD chỉ người có quyền Sửa hồ sơ khách mới thấy – có biểu tượng khóa), **Phân loại**, **Ghi chú**, **Hệ thống** (tạo / cập nhật lúc, bởi). **Phải 2/3**: Cần chú ý → **Điểm giao và liên hệ** (suất/ngày từng điểm = TB 30 ngày; nút + Điểm giao, + Liên hệ) cạnh **Hợp đồng hiện hành** (còn N ngày, điều khoản thanh toán, đơn giá theo loại suất, Xem / Gia hạn) → **Suất đặt – giao – nhận 30 ngày** (kèm chênh đặt – nhận trung bình) → **Đơn hàng gần đây** (số đơn, ngày ăn, suất, thành tiền, trạng thái; lọc trạng thái, Xem tất cả).
  - **Khối thông tin bên trái (UI-2R, dùng chung 3 màn chi tiết):** 6 dòng chính luôn hiện (điện thoại / email bấm để gọi / gửi thư); bên dưới là các **nhóm gập** – bấm tiêu đề nhóm (hoặc Tab + Enter) để mở / gập, dòng xám dưới tiêu đề là tóm tắt; trình duyệt **nhớ nhóm đang mở** cho lần sau. Ô trống không hiện; nhóm chưa có gì ghi "Chưa có thông tin · Bổ sung" (bấm Bổ sung = Sửa, chỉ khi có quyền sửa). Nút sao chép cạnh MST / CCCD. Màn rộng: khối này đứng yên khi cuộn; màn < 1200px: xếp trên cùng.
- Mở khách từ màn khác (liên kết, tìm kiếm) → ngăn xem nhanh **360°** + nút **Mở hồ sơ đầy đủ**: thẻ **Hợp đồng hiệu lực** / **Suất TB/ngày (7 ngày)** / **Doanh thu đã đối soát** (kèm số đơn) / **Khiếu nại đang mở** (kèm "/ tổng · % đúng hạn"); tab **Liên hệ & điểm giao**, **Hợp đồng & giá**, **Đơn hàng** (15 đơn gần nhất), **Liên quan**, **Lịch sử xử lý**.
- Thêm / sửa khách bằng **Thêm khách hàng** / **Sửa**.

### 4.2 Người liên hệ, điểm giao – `crm-contact`, `crm-location`
**UI-6.16 (D-97): mục menu "Điểm giao hàng" đã ẩn** – điểm giao thêm / sửa / ngừng hoạt động **chỉ ở trang Khách hàng**, khối **Điểm giao và liên hệ**: nút **+ Điểm giao**, nút ✎ cạnh từng điểm (Sửa, đổi Trạng thái = Ngừng hoạt động); mỗi dòng: tên (bấm → trang chi tiết điểm giao), địa chỉ, khung giờ nhận, người nhận, trạng thái (khi ngừng), suất TB / ngày. Quyền theo màn **Khách hàng** (Xem = xem điểm giao; Sửa / Thêm = thêm / sửa điểm giao). Link cũ `#/crm-location` mở danh sách Khách hàng, `#/crm-location?id=…` mở trang chi tiết điểm giao. Điều phối tìm điểm giao ở màn **Chuyến giao hàng** (ô Tìm điểm giao).

Điểm giao cần: tên, địa chỉ, **giờ nhận từ – đến**, người nhận + số điện thoại, vị trí.
- **Đặt vị trí không gõ tọa độ (KH-TEST-1, D-199):** trong form điểm giao, ô **Vị trí** có nút **📍 Đặt vị trí…** → hộp bản đồ: **Đứng tại điểm giao** (lấy vị trí điện thoại), dán link Google Maps, hoặc kéo ghim → **Dùng vị trí này** → lưu cùng điểm giao. **Bỏ vị trí** để xóa. Không có ô nhập vĩ độ / kinh độ.
- **Nhập Excel từ trang khách (KH-TEST-1, D-199):** khối **Điểm giao và liên hệ** → nút **Nhập Excel** (cần quyền Sửa khách hàng) → chọn **Điểm giao hàng** hoặc **Người liên hệ** → **Tải file mẫu** (cột Mã khách hàng điền sẵn khách đang mở) → điền mỗi dòng một điểm giao / người → **Chọn file và xem trước** (kiểm từng dòng như ghi thật, chưa ghi gì; dòng lỗi liệt kê kèm lý do) → **Ghi n dòng**. Dòng của khách khác bị từ chối; mã điểm giao thuộc khách khác bị từ chối. Người liên hệ trùng họ tên (không phân biệt hoa thường) → cập nhật chức vụ / điện thoại / email thay vì thêm mới. Vị trí để trống được, đặt sau bằng nút 📍.
- **Người nhận** (khách doanh nghiệp): **chọn trong danh sách người liên hệ của khách** (người liên hệ đang hoạt động, người liên hệ chính xếp đầu); chọn xong SĐT tự điền theo người liên hệ. Chưa có người cần chọn → thêm ở **Người liên hệ** trước. Điểm giao cũ có người nhận ngoài danh sách hiện "(giá trị cũ)" – vẫn sửa được trường khác; đổi người nhận thì phải chọn trong danh sách. Nhập Excel cũng kiểm như vậy ngay ở bước **Kiểm tra** (cột *SĐT nhận* để trống = lấy SĐT người liên hệ; có ghi thì phải trùng SĐT người đó, sai báo lỗi tại ô). Khách cá nhân: nhập tự do.
- *Chọn người nhận trong danh sách người liên hệ của khách*; *Người nhận «…» không có trong danh sách người liên hệ của khách – thêm vào Người liên hệ trước*; *SĐT người nhận không khớp người liên hệ «…»*.
- *Giờ giao từ phải nhỏ hơn giờ giao đến*; *Vĩ độ phải trong [-90, 90]*; *Kinh độ phải trong [-180, 180]*.
- *Còn đơn giao chưa hoàn tất tại điểm này – không ngừng hoạt động được*; *Điểm giao còn N đơn hàng chưa giao (từ hôm nay: DH-…) – không ngừng hoạt động được* (UI-6.16).

**Trang chi tiết điểm giao (UI-6):** bấm tên điểm giao ở trang Khách hàng (hoặc ở trang đơn hàng, ô Tìm điểm giao của Chuyến giao hàng) → mở **trang riêng** `#/crm-location-detail?id=…` (Ctrl / chuột giữa = tab mới; **← Điểm giao hàng** quay lại đúng bộ lọc, trang, vị trí cuộn). Phần đầu: tên, mã, khách, địa chỉ, giờ nhận, người nhận; nút **Sửa** (cần quyền Sửa), **Bản đồ** (khi có tọa độ), ⋯ **Hồ sơ khách hàng**. 4 thẻ: **Suất TB / ngày** (30 ngày), **Đơn 30 ngày**, **Giao đúng giờ** (% đơn giao Đã giao trước giờ dự kiến + 15 phút / Đã giao + Thất bại, 30 ngày), **Phản ánh đang mở** (của các đơn tại điểm). Tab **Tổng quan** (thông tin điểm giao · đơn và giao hàng gần đây) · **Đơn hàng** · **Giao hàng** · **Phản ánh** (tab chỉ hiện khi có quyền xem màn tương ứng). Điểm giao chưa có tab Lịch sử / Tài liệu.

### 4.3 Hợp đồng – `crm-contract`
- **Hợp đồng của khách đã xóa (KH-TEST-1, D-199):** mặc định **ẩn** khỏi danh sách và bộ lọc Khách hàng; khi còn, phía trên bảng có ô **Hiện hợp đồng của khách đã xóa (n)** – bật lên thì các dòng đó ghi *Khách đã xóa · mã tên cũ* và bộ lọc có mục **Khách đã xóa**. Khách còn hợp đồng / đơn thì nên **Ngừng hoạt động** thay vì xóa.
- **Khách chỉ dùng nguyên liệu chuẩn (UI-6.51, D-137 f):** ô chọn trong form tạo hợp đồng và khối **Nguyên liệu thay thế** ở trang hợp đồng (nút **Chỉ dùng nguyên liệu chuẩn / Cho phép thay thế**, quyền Sửa). Bật thì phần suất của khách này không bao giờ dùng nguyên liệu thay thế.
**Tạo hợp đồng**
1. **Tạo hợp đồng** (đầu trang) → hộp **Tạo hợp đồng**.
2. Nhập: **Khách hàng***, **Tên hợp đồng***, Số hợp đồng (máy chủ tự sinh `HD-…`; số hợp đồng giấy của khách ghi ở Ghi chú), Ngày ký, **Hiệu lực từ***, Hiệu lực đến, Điều khoản thanh toán, Giá trị hợp đồng, Ghi chú.
3. Bảng **Loại suất & đơn giá***: mỗi dòng **Loại suất** (gợi ý mã có sẵn, vd. SANG / TRUA / TOI / DEM), Tên suất, Đơn giá. **Thêm loại suất** để thêm dòng, 🗑 để bỏ dòng.
4. **Tạo hợp đồng** → hợp đồng ở **Nháp**.
- Lỗi tại chỗ: *Chọn khách hàng*, *Nhập tên hợp đồng*, *Nhập ngày bắt đầu hiệu lực*, *Ngày hết hiệu lực phải sau ngày bắt đầu*, *Nhập ít nhất 1 loại suất*, *Mỗi dòng phải có mã loại suất*, *Mỗi loại suất chỉ được xuất hiện một lần*, *Đơn giá phải lớn hơn 0*.

**Gửi duyệt:** dòng Nháp có nút **Gửi duyệt** → "Đã gửi duyệt hợp đồng …" → trạng thái **Chờ duyệt**. Duyệt xong → **Hiệu lực**. Bị từ chối → về **Nháp**, sửa rồi gửi lại.

**Xem chi tiết:** tab **Loại suất & đơn giá** (khách, trạng thái, yêu cầu duyệt đang chờ, số đơn đang mở, cảnh báo). Chỉ **Chỉnh sửa** được khi Nháp.

**Danh sách hợp đồng (DMTC-4.1, D-174 – theo khuôn Khách hàng / Món ăn):** tab **Tất cả · Chờ duyệt · Nháp · Sắp hết hạn** (đang hiệu lực, còn ≤ 60 ngày) – thay 4 thẻ cũ. Ô tìm không dấu theo số, tên hợp đồng, tên khách. Lọc thả xuống: **Trạng thái · Khách hàng · Thời hạn** (có / không thời hạn). Cột **Số hợp đồng** (+ tên hợp đồng) · **Khách hàng** · **Hiệu lực** (từ – đến, "không thời hạn", nhãn **còn n ngày** khi ≤ 60) · **Loại suất** · **Trạng thái**; mới nhất lên đầu; ngày dạng dd/MM/yyyy. Nút **Gửi duyệt** (Nháp) / **Thanh lý** (Đang hiệu lực) vẫn ở ⋯ trên dòng. Bấm dòng → trang chi tiết hợp đồng có **‹ n / N ›** (phím ← →) và **Danh sách** quay về đúng tab / lọc / trang.

**Trang chi tiết hợp đồng (UI-6):** bấm 1 dòng hợp đồng (ở danh sách hoặc hồ sơ khách 360) → **trang riêng** `#/crm-contract-detail?id=…` thay ngăn trượt (chế độ DEMO vẫn ngăn trượt). Phần đầu: số hợp đồng + trạng thái + "Chờ duyệt …" / "Còn N ngày"; thanh bước **Nháp → Chờ duyệt → Hiệu lực → Hết hạn** (Chấm dứt tô đỏ); nút theo trạng thái – **Gửi duyệt**, **Sửa** (Nháp), **Duyệt / Từ chối** (Chờ duyệt), ⋯ **Thanh lý hợp đồng** (Hiệu lực), **Mở màn Phê duyệt**, **Hồ sơ khách hàng** – đúng các thao tác như ở danh sách. 4 thẻ: **Giá trị hợp đồng**, **Còn hiệu lực** (ngày), **Đơn hàng** (chưa giao · suất 30 ngày), **Đã đối soát** (Σ tiền chốt). Tab **Tổng quan** (thông tin · loại suất & đơn giá · cách tính tiền đối soát – đổi được khi có quyền Sửa) · **Đơn hàng** (20 đơn gần nhất) · **Duyệt** (khi đã gửi duyệt: các cấp, cảnh báo) · **Chứng từ liên quan** · **Tài liệu** · **Lịch sử**.

**Thanh lý:** dòng Hiệu lực có **Thanh lý** → nhập **Lý do thanh lý*** → **Thanh lý** → **Chấm dứt**.
- *Còn … đơn hàng chưa giao có ngày ăn sau …: … – hủy / giao xong trước khi chấm dứt*.

**Quét hợp đồng hết hạn:** nút đầu trang → hệ thống liệt kê hợp đồng Hiệu lực đã quá ngày hết hiệu lực → **Chuyển sang Hết hạn** (không hoàn tác). Job 00:30 cũng tự làm việc này.

### 4.4 Số gợi ý và độ lệch gợi ý (DBX-1, D-175)
Số gợi ý hằng tuần **không còn nhập / công bố tay**: mỗi đêm 22:00 hệ thống tự tạo số gợi ý cho 14 ngày tới = **số đơn cùng thứ của tuần gần nhất** (trong 4 tuần, bỏ đơn đã hủy; tuần nghỉ lễ thì lấy tuần trước đó) và lưu bản **Đã công bố**; ô đã có đơn / đã gửi khách giữ nguyên; khách chưa có đơn nào = **khách mới** – không có gợi ý, KD nhập số ở Đăng ký suất tuần. Nhân viên kinh doanh làm việc với số gợi ý ở **Đăng ký suất tuần** (4.5b).

Màn riêng "Độ chính xác dự báo" **đã bỏ** (link cũ tự mở **Đăng ký suất tuần**). Ai có quyền xem **Đăng ký suất tuần** xem độ lệch ở 2 chỗ:
- **Bảng điều hành – thẻ "Lệch gợi ý 4 tuần":** sai số chung 4 tuần đã qua (Σ |gợi ý − thực nhận| / Σ thực nhận) + số khách vượt ngưỡng 10%. Bấm thẻ → danh sách khách vượt ngưỡng; bấm một khách → Hồ sơ khách hàng 360, tab **Dự báo**. Không tải được số → thẻ hiện "–".
- **Hồ sơ khách hàng 360 – tab Dự báo, khối "Lệch gợi ý 4 tuần":** dòng 4 tuần + từng tuần: số ngày so, gợi ý, thực nhận, sai số % (đỏ khi vượt ngưỡng), lệch (gợi ý cao / thấp hơn bao nhiêu %).

Chỉ so những ngày **đơn đã chốt** (Đã khóa / Đang sản xuất / Đã giao / Đã đối soát); ngày còn đơn chưa chốt chưa tính – tránh coi là "thực nhận 0".

Số gợi ý được dùng: (1) điền sẵn số gửi khách ở Đăng ký suất tuần; (2) kế hoạch mua cho ngày chưa có đơn (sau đơn đã chốt → đã xác nhận → đơn chờ khách xác nhận).

### 4.4a Kế hoạch tuần – `week-plan` (KHT, D-228 – chỉ khi quản trị bật Kế hoạch tuần)
Một màn cho cả tuần: **danh sách** (một dòng một tuần: Tình trạng · Việc tiếp theo – ai, làm gì, hạn · Suất; nút **Làm tiếp / Duyệt / Xem** theo vai trò) và **chi tiết 4 bước**. Màn Thực đơn tuần và Đăng ký suất tuần vẫn giữ trên menu.
- **Hàng đầu chi tiết (KHT-FIX-1, D-228 p – r):** một hàng duy nhất: *Kế hoạch tuần* · **‹ Tuần n · dd/MM – dd/MM ▾ ›** (bấm tên tuần mở ô chọn các tuần gần đó + *Xem danh sách tuần*) · **một nhãn tình trạng kèm hạn** (rê chuột: việc tiếp theo, ai làm) · nút của bước bên phải (máy tính 1200–1799 px và điện thoại: nút chính + **⋯** chứa nút còn lại). Ngay dưới là **dải 4 bước** (bước đã xong có ✓, bước khóa ghi lý do ngắn). Không còn dòng *‹ Danh sách*, tên tuần, nhãn hay hạn lặp lại trong thân bước.
- **Hạn bước 1 (D-228 u):** thực đơn tuần phải được duyệt **hết thứ Tư** của tuần trước tuần ăn (09:00 hay 23:00 thứ Tư vẫn chưa quá hạn; 00:01 thứ Năm là quá hạn). Danh sách, chi tiết và Việc của tôi cùng hiện một hạn (*hạn T4 dd/MM*).
- Cảnh báo đỏ, lý do trả lại (thực đơn hoặc kế hoạch), lý do khóa hiện ngay trên trang – điện thoại không cần rê chuột.
1. **Lập kế hoạch tuần** (nút đầu trang): chọn tuần + cách lập (gợi ý cả tuần, khung trống, nhân bản tuần khác) → mở bước 1.
2. **Bước 1 – Thực đơn tuần:** làm như màn Thực đơn tuần → **Gửi duyệt**. COO duyệt → chờ Tổng giám đốc; Tổng giám đốc duyệt → **công bố**. Bị trả lại: sửa theo góp ý rồi gửi lại.
3. **Bước 2 – Đăng ký suất:** nhập / sửa / chép số suất **bất cứ lúc nào**. Thực đơn chưa công bố: **chưa gửi khách được** (nút mờ, lý do ghi ngay cạnh nút); xác nhận thay khách vẫn làm được. Chia suất Sáng, Đêm: xem §4.4d.
4. **Bước 3 – Khách hàng và món ăn** (mở sau khi công bố): thêm menu (tối đa 3 mỗi bữa), đổi menu cả khách, hoàn tác; **Lấy menu riêng tuần trước cho tất cả khách** → xem trước từng điểm → Áp dụng (điểm lỗi không làm hỏng điểm khác; bấm lại không cộng trùng).
5. **Bước 4 – Duyệt kế hoạch:** tab **Tổng hợp** có 5 thẻ (Tổng suất, Doanh thu, Nguyên liệu, FC, Lãi – kèm so tuần trước), biểu đồ từng ngày, **Cần chú ý** và bảng **Kế hoạch cả tuần**; tiền chỉ hiện với CEO, COO, Trưởng phòng KD, Kế toán. Các tab khác: Theo khách hàng, Theo menu, Nguyên liệu, Yêu cầu đặc biệt, Lịch sử duyệt. Dòng **Ngoài đăng ký** là suất của đơn phát sinh, đơn trùng, điểm hoặc khách đã ngừng, hết hợp đồng: không cộng vào thẻ, bấm để xem từng đơn. Xem xong → **Trình duyệt toàn bộ kế hoạch** (COO → Tổng giám đốc). Trong lúc chờ duyệt bạn **không sửa** được kế hoạch (muốn sửa: **Rút lại để sửa**); khách vẫn trả lời số bình thường.
6. **Đã duyệt mà còn đổi** số / món trước 20:00 thứ Sáu → tình trạng **Đang điều chỉnh** → trình lại cả kế hoạch. Sau 20:00 thứ Sáu không phải trình lại.
7. **Tuần đã chạy mà chưa duyệt** ghi đỏ *Đang chạy, chưa duyệt kế hoạch*. Bếp vẫn mua, nấu, giao bình thường; nút Trình duyệt không còn hiện.

### 4.4b Đổi menu cho cả khách một lần (MKT, D-227)
Dùng khi khách muốn đổi menu **một bữa cho nhiều điểm giao, nhiều ngày** trong tuần (trước giờ chốt ngày 20:00 hôm trước).
1. **Đăng ký suất tuần** → dòng tên khách → nút **Đổi menu cả khách** (hoặc ở trang một điểm giao: **⋯ › Áp cho điểm khác** – điền sẵn menu của điểm đang xem).
2. Chọn **bữa** → chọn menu từng ngày (ô chọn nhanh + **Điền mọi ngày**, hoặc **Lấy menu tuần trước**; mỗi ngày: Giữ nguyên / menu / Về menu mặc định). Ngày không đổi được hiện lý do (đã chốt, Không phục vụ, chưa có món…).
3. **Số suất:** *Toàn bộ suất của bữa* hoặc *Một phần* – nhập số suất đổi cho từng điểm (vd 30 trên 100).
4. Chọn điểm giao (nhãn *đã xác nhận* / *có menu riêng* / *khách mới*). Điểm đã có menu riêng được **giữ nguyên**, trừ khi tích **Ghi đè**.
5. **Xem trước** – bảng điểm × ngày: nhãn xanh = số suất đổi / tổng bữa; chữ xám = bỏ qua kèm lý do; cảnh báo FC > 65 %, đã có phiếu mua, điểm đã xác nhận. → **Áp dụng n ô**.
- Tổng suất, thành tiền và trạng thái *Đã xác nhận* **không đổi**. Ô số hiện **tên menu khác** dưới số suất. Mỗi điểm ghi một dòng Lịch sử.
- Có điểm đã xác nhận → **một việc** «Báo lại khách …: đã đổi menu n ô» ở Việc của tôi (gộp cho cả khách).
- **Hoàn tác:** dải đầu màn *Đã đổi menu n ô của … · Hoàn tác*. Chỉ hoàn tác được khi chưa ai sửa tiếp các ô đó và chưa qua giờ chốt; nếu không, đổi lại bằng chính nút Đổi menu cả khách.
- **Tăng / giảm suất sau khi đổi:** đổi **toàn bộ** rồi tăng 100 → 120 thì cả 120 suất ăn menu đã đổi; đổi **một phần** 30 / 100 rồi tăng 120 thì 90 mặc định + 30 menu đã đổi (cùng quy tắc ở mọi chỗ sửa số: màn tuần, màn ngày, khách sửa số, Excel, chép tuần trước).

### 4.4d Đăng ký suất tuần nhiều lựa chọn (NLC, D-229)
Áp cho tuần có **thực đơn nhiều lựa chọn** (Sáng / Đêm Lựa chọn 1 … 5; Trưa / Tối Menu chính + Menu phụ – xem HDSD 03 §4.4a). Tuần cũ giữ cách cũ.
- **Mặc định khách ăn menu chính** (Lựa chọn 1). Danh sách mỗi điểm một dòng tổng; trang điểm giao có hàng *Menu chính · mặc định của khách*, hàng lựa chọn khác chỉ hiện khi có suất.
- **Chỉ khách đặc biệt mới đổi menu:** nút **Đổi menu** ở từng điểm giao; **Đổi cả khách** ở dòng khách (khi khách có từ 2 điểm giao). Hộp đổi menu (cùng hộp §4.4b): **Lựa chọn của tuần** đứng đầu, sau đó **Menu riêng của khách**; điền sẵn **Menu phụ 1 · các ngày có suất · toàn bộ suất · điểm đang bấm** (Đổi cả khách: mọi điểm) → thường chỉ **Xem trước → Áp dụng** (≤ 3 lần bấm). Ngày không có lựa chọn đó ghi *(ngày này không có)*. **Về menu chính** đưa suất về menu chính. Hoàn tác, bộ lọc **Có đổi menu**, nhãn **Có đổi menu** ở điểm, chữ cam dưới số (*Phụ 1*, *Phụ 2*, *Riêng 6*) như §4.4b.
- Tổng suất, thành tiền, trạng thái xác nhận **không đổi** khi đổi menu. Lựa chọn về 0 suất vẫn còn trong thực đơn; menu riêng 6 – 9 về 0 suất tự bỏ.
- Tối đa **5 menu / bữa / điểm giao**. "Lấy menu riêng tuần trước" chỉ lấy menu riêng của khách, không lấy lựa chọn 1 – 5 của tuần cũ.

**Chia suất bữa Sáng, Đêm theo lựa chọn** (D-232):
1. Ở dòng bữa Sáng hoặc Đêm của điểm giao, bấm mở khung chia: mỗi hàng là một lựa chọn, mỗi cột là một ngày.
2. Nhập số suất cho Lựa chọn 2, 3 … **Lựa chọn 1 tự nhận phần còn lại.** Khách ăn trọn một lựa chọn khác: bấm icon dồn ở lựa chọn đó.
3. Nhập quá tổng của bữa → báo lỗi ngay trong khung, không lưu. Ngày ghi *Chưa có món* thì không nhập được.
4. Đổi tổng suất khi đã chia: tăng thì cộng vào Lựa chọn 1; giảm dưới số đã chia thì các lựa chọn khác giảm theo tỉ lệ, có thông báo và **Hoàn tác**. Ví dụ 170 / 80 / 50, tổng 300 → 350 thành 220 / 80 / 50; tổng 300 → 100 thành 1 / 61 / 38.
- **Không còn ô tích chọn điểm.** Gửi khách và Tải phiếu chạy theo bộ lọc đang chọn; Xác nhận thay khách làm ở từng dòng. Đổi menu là icon ⇄ ở dòng khách và dòng điểm giao.
- **Phiếu Excel** gửi khách có đủ các lựa chọn đã có món; khách điền số vào từng lựa chọn rồi gửi lại. Tổng khác số đã gửi thì màn đọc phiếu báo số cũ → mới. Phiếu mẫu cũ vẫn đọc được. **Tin Zalo** ghi số từng lựa chọn khi điểm có chia.

**Chép số tuần gần nhất** (D-229 k – m, áp cả khi tắt Kế hoạch tuần; số gợi ý ban đêm dùng **cùng quy tắc**):
- Mỗi điểm giao, mỗi bữa, mỗi thứ lấy số của **tuần gần nhất có số**; tuần điểm đó nghỉ cả bữa, hoặc ngày bếp nghỉ (cả công ty không có suất) thì **tự lùi tiếp, không giới hạn 4 tuần** (vd bếp nghỉ 10 ngày, nghỉ 5 tuần vẫn ra đủ số).
- Thứ trống ở **2 tuần gần nhất có số** (khách vẫn ăn các ngày khác) → coi là khách không ăn thứ đó, để trống.
- Tổng mọi lựa chọn / menu của bữa → ghi vào **menu chính** (vd 400 menu chính + 160 menu phụ → 560 menu chính). Không lấy đơn đã hủy, đơn phát sinh.
- Ô lấy từ tuần cũ hơn hiện chữ nhỏ **"lấy từ dd/MM"** dưới ô. Chỉ điền ô trống – số đã nhập / đã gửi khách không đổi.

### 4.4c Đơn hàng cả tuần (MKT, D-227)
**Đăng ký suất tuần › Đơn hàng cả tuần** hoặc **Đơn hàng theo ngày › Tuần**. Nút **Ngày / Tuần** đứng ngay sau tên màn, cùng một chỗ ở hai chế độ; nút đang chọn nền xanh chữ trắng. Nhãn *Tự chốt 20:00 · còn …* (chế độ Ngày) đứng sau hai nút này. Chỉ xem, không có tiền.
- 4 thẻ: **Tổng suất tuần** (kèm tuần trước) · **Khách · điểm giao** · **Bữa có suất nhưng chưa có món** · **Suất chưa xác nhận**. Dưới tên ngày: *Đã chốt* / *Còn sửa được*.
- 3 tab: **Bữa và món** (mỗi ô: tổng suất + từng menu và món; vạch xanh = mặc định, vạch cam = menu khách chọn) · **Theo món** (số suất từng món mỗi ngày – trùng kế hoạch sản xuất) · **Theo khách hàng** (từng điểm giao, nhãn *Chưa xác nhận*; số dòng tên khách thẳng cột với dòng điểm giao).
- **Chọn tuần (MKT-FIX-1, D-227 o):** ‹ › lùi / tới một tuần; **bấm tên tuần** mở hộp chọn: Năm ‹ › · Tháng hoặc Cả năm · nút **Tuần này** · ô tuần (cả tuần 53). Xem lại được **tuần đã qua** (nhãn *Đã qua, xem lại*), lùi được năm trước. Chọn xong hộp đóng, bảng tải đúng tuần, địa chỉ đổi theo (tải lại trang vẫn đúng tuần). Esc hoặc bấm ra ngoài để đóng. Màn Lập tuần, Lập thực đơn vẫn khóa tuần đã qua.
- Lọc: ô tìm (không dấu), bữa, khách (ô gọn – tên dài rút gọn, rê chuột xem đủ); **Hiển thị**: chỉ menu khác mặc định · gồm suất chưa xác nhận · hiện đủ món (máy nhớ lựa chọn). Mở Hiển thị thì hộp chọn tuần đóng và ngược lại.
- Bấm một ô → danh sách khách / điểm / menu của ô + **Mở chi tiết ngày**; bấm tên ngày → Đơn hàng theo ngày của ngày đó (nút Quay lại của trình duyệt về đúng tab). Gửi liên kết cho người khác: địa chỉ giữ tuần + tab.
- **Xuất Excel** (3 trang, cần quyền Xuất) · **In bảng tuần** (A3 ngang).

### 4.5 Đơn hàng theo ngày – `crm-order` (UI-6.15, D-96 → DNG-1, D-170 → DNG-2, D-178)
Màn để **theo dõi một ngày ăn, đổi số khi khách gọi và xử lý việc phát sinh** (Kinh doanh, bếp, điều phối, kế toán). Số cả tuần vẫn gợi ý / gửi khách ở **Đăng ký suất tuần** (4.5b) – hai màn ghi **cùng một đơn**, số luôn khớp. Tên cũ "Đơn đặt suất" – link cũ vẫn mở đúng màn.

**Đầu màn (DNG-2, MKT-FIX-1):** tên màn + **?** (giải thích quy tắc đổi số theo giờ) + nút **Ngày / Tuần** + nhãn giờ chốt (đứng sau nút, điện thoại xuống dòng): *Tự chốt 20:00 · còn x giờ* (cam) → *Đã chốt 20:00 · sửa phải xin duyệt đến 23:59* (xanh dương) → *Đã quá thời gian thay đổi* (xám, từ 00:00 ngày ăn); *Quá giờ chốt – còn N đơn chưa chốt* (đỏ) khi đã qua 20:00 mà còn đơn chưa chốt (bấm **Chốt đơn theo ngày** hoặc xử lý đơn đó – FIX-E2E-1.1). Bên phải: nút chính **+ Thêm đơn phát sinh** · *Mở Đăng ký suất tuần* (đúng tuần) · *Xuất Excel* (tệp CSV đúng bảng đang xem) · *Chốt đơn theo ngày* (chỉ người có quyền Sửa + quyền duyệt KD – job 20:00 vẫn là chính); quá 3 nút thì vào **⋯**.

**Xem cả tuần (DKT-3):** dưới tên mỗi điểm giao có link **Xem cả tuần** → Đăng ký suất tuần của tuần chứa ngày đang xem, mở đúng điểm giao. Ngược lại, bấm ô đã khóa ở Đăng ký suất tuần mở màn này **lọc 1 điểm giao** (nút **✕ 1 điểm giao** trên thanh công cụ để bỏ lọc).

**Khung bảng**
- **Mở màn luôn là ngày hôm nay**, tab Tất cả (không nhớ ngày lần trước). Thẻ việc / liên kết mở thẳng đúng ngày + tab (vd *Cần xử lý* ngày mai).
- **Tab = việc**, có số đếm (cam khi còn việc): **Cần xử lý** · **Chờ duyệt** (sửa sau giờ chốt chờ Trưởng KD / COO) · **Đơn phát sinh** · **Đã hủy** · **Tất cả**.
- **Thanh công cụ một hàng:** ô **tìm khách, điểm giao, số đơn** (gõ không dấu được) → **‹ 📅 ngày ›** (bấm nhãn ngày mở lịch chọn ngày bất kỳ; ‹ › lùi / tiến 1 ngày; nhãn ghi *hôm nay / ngày mai*) → **Khách hàng** (chọn nhiều) → **Tiến độ** (Chưa có đơn · Chưa xác nhận · Đã xác nhận · Đã chốt · Đang nấu · Đã giao · Đã đối soát) → bên phải **tổng suất ngày** (rê chuột: điểm có đơn x/y · thành tiền chưa VAT · so tuần trước ± %; màn hẹp dưới 1180 px ẩn tổng).
- **Tích chọn đơn** (hoặc ô đầu bảng = chọn cả bảng) → thanh thao tác **Xác nhận n đơn chưa xác nhận** (một lần cho cả nhóm; đơn nào không xác nhận được hiện danh sách lý do) · **Xuất Excel dòng đã chọn** · **Bỏ chọn**.
- Nhóm theo **khách** (bấm dòng khách để gập / mở; có tổng từng buổi); dòng con là **điểm giao**, gồm cả điểm **chưa có đơn**: hiện **số gợi ý tuần gần nhất** (chữ xám nghiêng) + trạng thái từ màn tuần – *Chưa gửi khách* / *Chờ khách – tự xác nhận 20:00 Thứ 6* / *Chưa có số*.
- Dưới tên điểm giao: dòng **▸ Menu: Trưa: tên menu số suất · …** – bấm **▸** mở bảng theo menu (mặc định / menu thêm, số suất, FC theo giá khách); trước giờ chốt có nút **+ Thêm / đổi menu** (mở chi tiết điểm giao ở Đăng ký suất tuần). Nhãn **Có menu thêm**, **Vượt FC theo giá khách** ở cột Cần chú ý (chỉ thông tin); nút lọc **Menu**. (MENU-SET-3, D-207 g)
- Cột **Sáng · Trưa · Tối · Đêm** (chỉ buổi có trong hợp đồng – rê chuột xem chia theo menu) · **Tổng** · **Tiến độ** 5 chấm Đã xác nhận → Đã chốt → Đang nấu → Đã giao → Đã đối soát (đơn chưa xác nhận để "—", đơn hủy gạch ngang) · **Cần chú ý** · nút cuối dòng.
- Dưới tên điểm ghi nguồn: *Từ đăng ký suất tuần · DH-…* hoặc *Đơn phát sinh · DH-… · lý do*. Một điểm có đơn tuần + đơn phát sinh → mỗi đơn một dòng. Cuối bảng: **Tổng ngày** (đang lọc / tìm: *Tổng n dòng đang lọc*).
- **Cần chú ý** (hệ thống tự tính, cùng cách tính với thẻ việc ở Việc của tôi): *Chưa có số* (sau 18:00 thêm "đã nhắc"); *Chưa xác nhận* + nút **Xác nhận**; *Lệch số / Sửa sau chốt – chờ duyệt* + nút **Duyệt** (người có quyền duyệt KD; mở trang đơn, tab Duyệt); *Lệch ±N% so tuần trước*; *Hết hạn duyệt*; *Bot đã từ chối* (đỏ – khách nhắn bot sau giờ chốt, KD gọi lại khách); *Đơn phát sinh* (nhãn xanh, không tính vào cần xử lý). Sau giờ chốt điểm chưa có số ghi *Không có đơn (đã chốt)*.
- **Bấm một dòng có đơn** → trang chi tiết đơn (dưới): **Danh sách** về đúng ngày + tab; **‹ n / N ›** (hoặc phím ← →) sang đơn trước / sau trong danh sách đang lọc.

**Đổi số / Nhập số ngay tại dòng (D-170 a)** – cùng ngăn với ô "Khách vừa gọi" ở Việc của tôi; hệ thống tự chọn đường theo giờ:
| Lúc bấm | Ngăn hiện | Bấm |
|---|---|---|
| Trước 20:00 hôm trước ngày ăn | Số từng buổi / lựa chọn (ô số + − / +), dòng *Tổng cũ → mới* + % lệch (cam khi > 30 %) | **Lưu** – ghi ngay, kế hoạch sản xuất và mua hàng tự tính lại (lệch nhiều chỉ cảnh báo) |
| 20:00 – 23:59 hôm trước | Như trên + **Lý do*** (Khách báo muộn · KD quên nhập · Sự cố phía khách · Khác – Khác phải ghi chi tiết) | **Gửi duyệt** – Trưởng phòng KD / COO duyệt trước 23:59; quá hạn → giao theo số đã chốt. Dòng hiện *Sửa sau chốt – chờ duyệt* |
| Từ 00:00 ngày ăn | Ô số bị khóa, báo *Đã quá thời gian thay đổi* | **Không thể lưu** – khách cần thêm suất → **Thêm đơn phát sinh** |

- Điểm **chưa có đơn**: nút **Nhập số** – trước giờ chốt nhập **tổng suất ngày** (điền sẵn số gợi ý) → **Lưu** tạo đơn như ở Đăng ký suất tuần (hệ thống chia theo buổi / lựa chọn, đơn chờ khách xác nhận); sau giờ chốt ngăn chuyển sang **Thêm đơn phát sinh** (chọn sẵn khách + điểm giao, tự gửi duyệt).
- Đơn đang nấu / đã giao / đã hủy không có nút Đổi số. Điện thoại: mỗi dòng thành một thẻ, nút cao ≥ 44 px.

**Thêm đơn phát sinh** (quyền Thêm): chọn **Khách hàng*** → **Ngày ăn*** → **Điểm giao*** → **Lý do*** (Sự kiện / tiệc · Khách đặt thêm · Đơn bù do phản ánh · Khác) + ghi chú → nhập số suất theo **buổi × lựa chọn** (món trong set, đơn giá theo hợp đồng) → nút **Tạo đơn · N suất · tiền**.
- Điểm đã có đơn tuần cùng ngày → báo *"Điểm này đã có đơn … từ đăng ký tuần – đơn này là đơn thêm"* (không chặn).
- Trước giờ chốt: đơn **Đã xác nhận** luôn (vào kế hoạch). Sau giờ chốt: đơn Nháp + **tự gửi Trưởng KD duyệt** (lý do = lý do phát sinh).

**Trang chi tiết đơn (UI-6):** bấm dòng ở Đơn hàng theo ngày (hoặc số đơn ở màn khác) → **trang riêng** `#/crm-order-detail?id=…` (Ctrl / chuột giữa = tab mới; **← Đơn hàng theo ngày** quay lại đúng ngày ăn / bộ lọc / vị trí cuộn). Phần đầu: số đơn, trạng thái, "Chờ duyệt …", "Đã quá giờ chốt"; khách · điểm giao · ngày ăn · hợp đồng · NV phụ trách; thanh bước 7 trạng thái (Hủy tô đỏ). Nút (chỉ nút máy chủ cho phép, cần quyền Sửa): **Xác nhận**, **Chốt số lượng**, **Sửa số suất** (hộp sửa số từng dòng → *Lưu số lượng*), **Yêu cầu sửa sau chốt**, ⋯ **Hủy đơn**, **Mở màn Phê duyệt**, **Hồ sơ khách hàng**. 4 thẻ: **Tổng suất** (dự báo, % lệch), **Thành tiền**, **Giao hàng** (số phiếu giao, khách nhận), **Phản ánh đang mở**. Tab **Tổng quan** (thông tin đơn – bấm khách / điểm giao / hợp đồng để mở; cảnh báo; suất theo ca / loại suất; đối soát) · **Chi tiết dòng** · **Giao hàng** · **Phản ánh** · **Duyệt** (khi có yêu cầu lệch suất / sửa sau chốt) · **Chứng từ liên quan** · **Tài liệu** · **Lịch sử**. Chế độ DEMO vẫn mở ngăn chi tiết như dưới.

**Xử lý đơn (bấm vào thẻ / dòng)** – ngăn chi tiết (chế độ DEMO):
- Đầu ngăn: thanh tiến trình trạng thái; hộp thông tin: **Hạn chốt đơn**, "đã quá giờ chốt", **Đang chờ duyệt** (lệch suất / thay đổi sau giờ chốt), dự báo + % lệch.
- Bảng dòng: Ca, Loại suất, **Lựa chọn** (*Lựa chọn N* + món trong set; "–" = đơn cũ không theo lựa chọn), Điểm giao, **Số lượng** (ô sửa được khi cho phép), Dự báo, Đơn giá, Thành tiền. Mọi lựa chọn cùng buổi cùng đơn giá.
- Nút (chỉ hiện nút máy chủ cho phép):

| Nút | Khi nào | Kết quả |
|---|---|---|
| **Lưu số lượng** | Nháp / Đã gửi / Đã xác nhận, trước giờ chốt, không có yêu cầu duyệt đang chờ | Cập nhật số suất, tính lại tiền |
| **Xác nhận** | Nháp hoặc Đã gửi, trước giờ chốt | Hộp xác nhận hiện % lệch so với dự báo → **Đã xác nhận** (BIZ-2.1: đơn nhân viên nhập **không còn bước Gửi**; *Đã gửi* chỉ dùng cho đơn khách tự đăng ký) |
| **Chốt số lượng (Locked)** | Đã xác nhận | → Đã chốt (không cần đợi job 20:00) |
| **Hủy đơn** | Nháp / Đã gửi (mọi lúc); Đã xác nhận (trước giờ chốt) | Bắt buộc **Lý do hủy** → Hủy |

- **Lệch suất lớn (BIZ-2.1):** trước giờ chốt sửa số **ghi ngay, không đi duyệt**. Tổng suất lệch > 30% so với **trung bình 4 tuần cùng thứ của điểm giao** → chỉ **cảnh báo** + ghi vào ghi chú đơn `[LECH_TB_4_TUAN]`. Sau giờ chốt vẫn phải gửi *Yêu cầu sửa sau chốt* (người duyệt: Trưởng KD – nhóm SAL-CON – hoặc COO).
- **Ba khung giờ đổi số suất (KD-1.1, D-165 e) – đơn ngày ăn D:**
  1. **Trước 20:00 ngày D-1:** sửa số tự do (Đăng ký suất tuần / trang chi tiết đơn), không cần duyệt – lệch > 30% chỉ cảnh báo.
  2. **20:00 – 23:59 ngày D-1:** chỉ qua **Yêu cầu sửa sau chốt** (trang chi tiết đơn): nhập số mới + **chọn lý do** (*Khách báo muộn / KD quên nhập / Sự cố phía khách / Khác* – Khác phải ghi chi tiết) → **Trưởng phòng Kinh doanh hoặc COO** duyệt (người gửi không tự duyệt). **Hạn duyệt 23:59 ngày D-1** – quá hạn yêu cầu tự **Hết hạn**, báo người gửi, đơn giao theo số đã chốt. Khách nhắn bot sau 20:00 → bot trả lời *Đã quá thời gian thay đổi*; khách báo qua bot trước 20:00 mà KD duyệt sau 20:00 → hệ thống tự tạo yêu cầu sửa sau chốt, lý do điền sẵn *Khách báo qua bot lúc hh:mm*.
  3. **Từ 00:00 ngày D:** chặn mọi đường (web, bot Zalo của khách, trợ lý AI) – *Đã quá thời gian thay đổi*; yêu cầu còn treo không duyệt được nữa.
  - Khách báo số qua bot Zalo (KD duyệt trước 20:00) = khách xác nhận → đơn **Đã xác nhận**.
  - **Phiếu báo suất ngày mai (KD-1.3, D-165 d):** trước 20:00 hệ thống soạn sẵn tin cho từng khách có số: ngày ăn, từng điểm giao × bữa × số suất, tổng, món từng bữa theo thực đơn của đơn, dòng "cần điều chỉnh vui lòng báo lại trước 20:00". KD **Sao chép** (từng khách hoặc cả loạt) → dán vào Zalo nhóm của khách → hệ thống ghi **Đã báo** (người, giờ, kênh). Khách chưa có số không vào loạt. **Việc của tôi** có thẻ *Báo suất ngày mai cho N khách* tới khi báo hết (mục 3.1). Hệ thống không tự gửi Zalo.
  - **Bot Zalo của khách (KD-1.2):** trước 20:00 tin khách thành đề xuất chờ KD duyệt – thẻ việc ghi *duyệt trước 20:00 để không phải xin lãnh đạo duyệt*; từ 20:00 bot **không tạo đề xuất**, trả lời *Đã quá thời gian thay đổi* và tạo thẻ **Bot đã từ chối** cho KD phụ trách. Bot khách **không còn mục Đổi món** – khách gọi KD, KD đổi món trên trang chi tiết đơn.
- Tab **Hành trình**: các chặng đơn → kế hoạch → sản xuất → đóng gói → giao → đối soát → phản ánh, kèm chứng từ từng chặng.

- **Chốt đơn theo ngày** (đầu màn `crm-order`, cần quyền Sửa): chọn ngày ăn → **Chốt đơn** → xác nhận → khóa mọi đơn **Đã xác nhận** của ngày (chỉ khi đã tới giờ chốt 20:00 hôm trước; bình thường job 20:00 tự chốt). Màn báo số đơn đã chốt và số đơn còn chưa xác nhận / đang chờ duyệt.

### 4.5b Đăng ký suất tuần – `crm-order-week` (DKT-1, D-169 · DKT-2, D-177 · DKT-3, D-211)
Mỗi tuần KD đi **4 bước: Gợi ý → Gửi khách → Xác nhận → Chốt tuần**. Số đã xác nhận đi thẳng vào đơn hàng (mỗi ngày 1 đơn); **20:00 hôm trước** hệ thống tự chốt từng ngày.

**Danh sách các tuần (DKT-3):** mở menu **Đăng ký suất tuần** = danh sách tuần (tuần sau + mọi tuần đã có đơn). Tuần **cập nhật gần nhất** đứng trên, cùng giờ thì tuần lập gần nhất; tuần sau chưa lưu số luôn đứng đầu. Bấm tiêu đề cột để xếp theo cách khác. Link có `?week=` (Việc của tôi, Đơn hàng theo ngày, thông báo) vẫn mở thẳng chi tiết tuần.
- **Tab:** *Tất cả* · *Đang lập* (gồm *Chưa bắt đầu*) · *Đã chốt* · *Đã qua*. **4 trạng thái tuần:** **Chưa bắt đầu** (chưa ai lưu số – chỉ có số gợi ý) → **Đang lập** (đã có đơn, trước 20:00 Thứ 6) → **Đã chốt** (qua mốc chốt tuần, tuần chưa hết) → **Đã qua** (Chủ nhật của tuần đã qua – **chỉ xem để tra soát**, máy chủ chặn mọi lệnh ghi).
- **Thanh lọc:** ô tìm (tên / mã khách, điểm giao, "tuần 52", ngày dd/MM – gõ không dấu được; khi tìm hiện cột **Khớp tìm**: *khách · số điểm giao · số suất*) · **Khách phụ trách** (*Khách tôi phụ trách* là mặc định của NV kinh doanh có khách; Trưởng KD / COO mặc định *Mọi khách*, chọn được từng KD) · **Năm**.
- **Cột:** Tuần (nhãn *Tuần này* / *Tuần sau*, khoảng ngày) · Trạng thái · Điểm giao (thanh tiến độ + *n / N đã xác nhận*) · Tổng suất (thành tiền, % so tuần trước, suất phát sinh) · Còn việc (chưa có số / chưa gửi / khách sửa / chờ khách; tuần đã chốt: sửa sau chốt chờ duyệt; tuần đã qua: số đã giao) · Cập nhật gần nhất · Lập (ai, lúc nào; *Hệ thống* khi đơn do job tạo) · Chốt tuần (mốc / lúc chốt, số điểm hệ thống tự xác nhận). Bấm dòng hoặc 👁 mở tuần; tuần này / đã qua có nút **Đối soát suất ăn**.
- **Nút đầu trang:** **Lập tuần** (người có quyền sửa; người chỉ xem: **Xem tuần sau**) – chọn tuần giống màn Thực đơn tuần (Năm ‹ › · Tháng hoặc Cả năm · bấm ô tuần; tuần đã qua bị khóa; tuần nền xanh đã có trên danh sách – bấm là mở) rồi **Mở tuần dd/MM**: tuần mở ở trạng thái *Chưa bắt đầu* với số gợi ý; **không ghi gì** cho tới khi sửa số / gửi khách. Tài khoản chỉ xem có nút **Xem tuần sau**.

**Chi tiết tuần – đầu màn (DKT-2 → DKT-3):** tên **Tuần N · khoảng ngày** + **?** + nhãn trạng thái tuần + nhãn đếm ngược **Chốt tuần sau … ngày … giờ** (rê chuột xem mốc 20:00 Thứ 6; qua mốc: **Đã chốt tuần**) · bên phải **1 nút chính đổi theo bước** – *Gửi khách N điểm giao* → *Nhập số N điểm khách mới* → *Xem N điểm khách sửa số* → *Xem N điểm chờ khách* → *Đã xác nhận đủ cả tuần* – và các nút *Tải phiếu gửi khách* (Excel), *Tải phiếu khách gửi lại* (nhiều tệp), *Đơn hàng theo ngày* (tuần đã chốt); quá 3 nút thì vào **⋯**. Tuần **Đã qua** chỉ còn *Đối soát suất ăn tuần này* · *Đơn hàng theo ngày*.
- Dưới nút: **‹ Danh sách** (về danh sách đúng tab, ô tìm) · **‹ n / N ›** (tuần trên / dưới trong danh sách đang lọc). Đổi tuần bằng danh sách – thanh công cụ không còn ô **Tuần ‹ ›**.
- **Dải 4 ô:** *Tổng suất · thành tiền* (% so tuần trước) · *Lập · người* (ngày, giờ) · *Cập nhật · người* (ngày, giờ, số người sửa) · *Chốt tuần* (mốc / lúc chốt, còn bao lâu). Dưới dải: ghi chú theo trạng thái (tuần chưa bắt đầu / đã chốt / đã qua) và số **suất phát sinh** của tuần.

**Khung bảng:**
- **Tab = việc cần làm**, có số đếm (cam khi còn việc): **Chưa có số** (khách mới – chỉ hiện khi có) · **Chưa gửi** · **Khách sửa số** · **Chờ khách** · **Đã xác nhận** · **Tất cả**. Số trên tab thay cho dòng tiến độ 4 bước cũ. Thẻ việc ở **Việc của tôi** mở thẳng đúng tab.
- **Thanh công cụ một hàng:** ô **tìm khách, điểm giao** (gõ không dấu được) → **Tuần ‹ ›** (mặc định tuần sau) → **Khách hàng** (chọn nhiều) → **Bữa** (Sáng / Trưa / Tối / Đêm, chọn nhiều – chỉ hiện khi tuần có từ 2 bữa; chỉ hiện các dòng bữa đã chọn, vẫn sửa số tại ô) → bên phải **tổng suất · thành tiền** (màn hẹp dưới 1180 px ẩn tổng). Gửi khách / Xác nhận vẫn tính cả ngày của điểm giao.
- **Tích chọn điểm giao** (hoặc ô đầu bảng = chọn cả bảng) → thanh thao tác **Gửi khách n điểm** (chỉ điểm Chưa gửi đã có số) · **Xác nhận thay khách** (điểm Chờ khách / Khách sửa số – chọn *Khách báo qua* một lần cho cả nhóm) · **Bỏ chọn**.
- Chân khung: chú giải màu ô + **Mở tất cả / Thu gọn**. Không phân trang (trên 80 điểm giao các khách mặc định thu gọn).

**4 bước:**
1. **Gợi ý** – hệ thống tự có sẵn (mục 4.4): ô chữ **xám nghiêng** = số gợi ý, chưa có đơn. Khách mới: ô **?** – KD nhập số dự kiến (bấm ô **?** trên bảng – tab **Chưa có số** – hoặc trang chi tiết điểm giao); có số thì điểm sang tab **Chưa gửi**.
2. **Gửi khách** – nút chính *Gửi khách N điểm giao* (hoặc nút **Gửi khách** trên từng dòng / tích nhiều điểm → **Gửi khách n điểm**): hệ thống tạo đơn **Đã gửi** theo số đã nhập, ngày trống lấy số gợi ý, rồi gửi khách **một tin cả tuần**: khách đã liên kết **Zalo** nhận bảng số + nút *Đồng ý cả tuần* / *Sửa số*; khách chưa liên kết → ghi kênh *phiếu Excel* – tải phiếu bằng nút **Tải phiếu gửi khách** để gửi. Dòng chuyển **Chờ khách** (kênh, giờ gửi).
3. **Xác nhận** –
   - Khách nhắn **"đồng ý"** → các ngày chưa chốt **Đã xác nhận** ngay (cột Xác nhận: *Khách đồng ý · qua Zalo · giờ*).
   - Khách nhắn **"sửa T3 3000, T7 0"** (nhiều điểm: *"sửa <mã điểm> T3 3000"*) → số mới lưu, ô **cam** + số gợi ý **gạch ngang** dưới ô, dòng vào tab **Khách sửa số** → KD bấm **Xem & xác nhận**. Ngày đã qua 20:00 hôm trước bot từ chối, hướng dẫn gọi KD.
   - Khách gọi điện / gửi email / gửi phiếu → KD bấm **Xác nhận thay khách** trên dòng, chọn **Khách báo qua** (Điện thoại / Zalo / Email / Phiếu Excel) → *KD xác nhận · tên KD · qua … · giờ*.
4. **Chốt tuần 20:00 Thứ 6** – dòng **đã gửi mà khách im lặng** → hệ thống **tự xác nhận theo số đã gửi** (*Hệ thống tự xác nhận*), báo KD phụ trách danh sách (công tắc `BusinessRules:OrderWeekAutoConfirm`). Dòng chưa gửi / khách mới **không tự xác nhận**; dòng khách sửa số đang chờ KD giữ số khách. Chốt tuần là mốc lập đơn mua tuần – **không khóa sửa**: vẫn sửa được tới giờ chốt từng ngày (20:00 hôm trước).

**Bảng tuần – số theo BỮA (DKT-3, D-211 l):**
- Mọi khách có hợp đồng hiệu lực → điểm giao → **mỗi bữa trong hợp đồng một dòng** (*Trưa · 35.000 đ/suất* – mỗi bữa giá riêng) × 7 ngày, cột **Cả tuần**, **Thành tiền** (số × giá bữa). Điểm giao có 1 bữa: một dòng gộp (tên bữa · giá ghi dưới tên điểm). Điểm có nhiều bữa: **dòng điểm giao (chữ đậm) = tổng các bữa, chỉ xem**; sửa ở dòng bữa. **Mỗi ô một số**:

| Ô | Ý nghĩa |
|---|---|
| Chữ xám nghiêng, viền đứt | Số gợi ý (chưa có đơn) hoặc đơn bằng đúng số gợi ý, chưa xác nhận |
| Cam (+ số gợi ý gạch ngang dưới ô) | Khác số gợi ý (khách sửa / KD sửa) hoặc số mới không có gợi ý |
| Xanh lá | Đã xác nhận / đã chốt |
| **?** cam viền đứt | Khách mới – chưa có số |
| — | Ngoài hợp đồng / chưa có số (tuần đã qua: không có đơn) |
| ⏳ | Đã chốt, có yêu cầu sửa sau chốt chờ Trưởng phòng KD / COO duyệt (rê chuột xem số, hạn) |

| Xám đặc (bấm được) | Ngày đã qua giờ chốt ngày (20:00 hôm trước), đơn đã chốt / đang sản xuất hoặc đang chờ duyệt – **bấm ô → Đơn hàng theo ngày đúng ngày + điểm giao** để đổi số (mục 4.6) |
| **+n** (tím, dưới ô) | Đơn **phát sinh** của ngày đó (tạo ở Đơn hàng theo ngày) – hiện riêng, **không cộng** vào số đăng ký với khách |

- **Bấm số ở ô bữa × ngày để sửa** (Enter lưu, Esc bỏ): chỉ đổi đúng bữa đó; trong bữa **giữ số menu thêm**, phần còn lại vào **Mặc định**. Hệ thống **không còn chia số tổng của ngày cho các bữa**. Bấm tiêu đề cột ngày → Đơn hàng theo ngày của ngày đó.
- **Số tổng ngày ở nơi khác** (Việc của tôi – Đổi số, bot Zalo *"sửa T3 300"*): chỉ áp được khi điểm giao **có 1 bữa** ngày đó. Điểm **nhiều bữa** → Việc của tôi báo *"Điểm giao có nhiều bữa – nhập số theo từng bữa…"* và mở Đăng ký suất tuần đúng điểm giao; khách nhắn sửa qua Zalo → **không đổi số**, điểm sang **Khách sửa số** kèm nội dung khách nhắn để KD nhập theo bữa.
- **Tuần đã qua:** chỉ hiện điểm giao có đơn / có giao; cột **Đã giao** (biên bản giao nhận) và **Chênh**; không có tab việc, không sửa được – chênh lệch chi tiết xem ở **Đối soát suất ăn**.
- Cạnh tên điểm giao: nhãn **+n menu** (rê chuột: *T2 Trưa: tên menu số suất*) và **Vượt FC**; nút lọc **Menu** (Có menu thêm · Vượt FC theo giá khách). Ngày đã qua giờ chốt không sửa được (sửa qua mục 4.6).
- Cột **Cả tuần**; cột **Xác nhận** = trạng thái (chấm màu) + ai · kênh · giờ (dòng Chờ khách ghi thêm *Im lặng → tự xác nhận 20:00 T6*); nút trên dòng: **Gửi khách** (chưa gửi) · **Nhập số** (khách mới) · **Xác nhận thay khách** (chờ khách) · **Xem & xác nhận** (khách sửa số) · **Sửa** (đã xác nhận – mở trang chi tiết điểm giao).
- Bấm dòng khách để mở / thu gọn. **Bấm tên điểm giao** → trang chi tiết. Điện thoại: mỗi khách một thẻ, mỗi điểm giao một lưới 7 ô + ô tích + nút cao ≥ 44 px.

**Trang chi tiết điểm giao** (bấm tên điểm giao): **‹ Danh sách** (về đúng tab, bộ lọc, tuần) · tên điểm + khách · tuần · trạng thái xác nhận · tổng suất · **‹ n / N ›** (đi điểm trước / sau trong danh sách đang lọc) · **nút thao tác ở đầu trang, bên phải ngang tên điểm** (UI-HEAD-1): ở tab Số theo menu là **Xác nhận điểm này** · **Lưu nháp các ô đã điền** (khi có ô vừa điền) · **Chép số tuần trước** · **In phiếu**, rồi nút theo tình huống (Gửi khách / Xác nhận thay khách / Xem & xác nhận); tối đa 3 nút, còn lại trong **⋯** (điện thoại: nút chính + ⋯). Hai tab:

**Tab Số theo menu (MENU-SET-3, D-207 f):** nhóm **bữa** (bấm để mở / gập; dòng bữa có tổng từng ngày, giá, số menu) → dòng **Mặc định** (menu của Thực đơn tuần) và các dòng **Menu thêm** × ngày: ô số suất, nhãn **FC n %** (giá nguyên liệu suất ÷ giá khách – đỏ khi vượt mục tiêu 55 %, chỉ cảnh báo), **tên menu + món là chữ nhỏ dưới ô** (rê chuột xem đủ + TB 4 tuần).
- **+ Thêm menu** (ở dòng bữa, trước giờ chốt): chọn **Ngày** (ghi số suất mặc định còn) → **Menu** (danh sách menu Đang dùng của bữa, kèm món + FC; menu điểm đã có thì *cộng thêm suất*) → **Số suất** → **Thêm menu**. Số suất **chuyển từ Mặc định** – tổng bữa không đổi. Tối đa **3 menu / bữa / điểm giao** (mặc định + 2). Không đủ suất mặc định → báo lỗi.
- **Sửa số ô Menu thêm**: Mặc định tự bù lại; về **0** = bỏ menu đó (số trở về Mặc định). Sau giờ chốt không thêm / đổi menu – dùng Đổi số / Đổi món (mục 4.6).
- **Chép số tuần gần nhất** (trước đây *Chép số tuần trước*) dồn hết vào Mặc định (không chép menu thêm) – lấy tuần gần nhất có số theo từng thứ (§4.4d). **Phiếu Excel** ghi dòng *Menu mặc định / Menu thêm* + tên menu; mã ẩn theo **mã menu**, nên khách gửi lại phiếu vẫn khớp đúng menu dù thứ tự lựa chọn đổi. **⚠** = lệch > 30 % so TB 4 tuần cùng thứ – chỉ cảnh báo. Gõ số rồi **rời ô / Enter = lưu Nháp** (ngày đó). Dòng **Tổng suất**, **Thành tiền**. Nút:

| Nút | Kết quả |
|---|---|
| **Chép số tuần gần nhất** | Điền ô trống bằng số tuần gần nhất có số (từng thứ, từng bữa; tổng mọi menu vào menu chính – §4.4d) – chưa lưu, bấm **Lưu nháp các ô đã điền** |
| **In phiếu** | Tải phiếu Excel của điểm này |
| **Xác nhận điểm này** | Lưu cả tuần của điểm → mỗi ngày có số thành đơn **Đã xác nhận** (cảnh báo lệch dự báo nếu có) |
| **Xác nhận điểm này** khi cả tuần **0 suất** (FIX-E2E-1.4) | Hiện hộp **Cả tuần 0 suất** – bắt chọn lý do (Khách nghỉ cả tuần · Nghỉ lễ / Tết · Hợp đồng tạm dừng · Điểm giao ngừng nhận · Khác). Không tạo đơn; lý do ghi vào lịch sử điểm giao. Chưa có số thì bấm **Hủy** và nhập số. Lưu nháp 0 suất không hỏi |

**Tab Lịch sử:** của chính điểm đang xem (không phải chọn lại) – từng đơn trong tuần: tạo đơn, thêm / sửa dòng (số trước → sau), gửi, xác nhận, chốt; ai làm, lúc nào.

- **Ngày bị khóa** (nhãn *Khóa*): đã qua 20:00 hôm trước, đơn đã chốt / đang sản xuất, hoặc đang chờ duyệt → sửa qua mục 4.6.
- Sửa số của đơn **Đã xác nhận** lệch > 30 % → ngày đó **Chờ duyệt** (như sửa trên đơn).
- **Kế hoạch mua** dùng số theo thứ tự: đơn đã chốt → đã xác nhận → **đơn chờ khách xác nhận** (đã gửi / khách sửa) → số gợi ý (DKT-1.5).
- **Kho / bếp nhận đúng số**: sau chốt, kế hoạch sản xuất và nhu cầu nguyên liệu tính **số suất lựa chọn × món trong set** (vd 2.000 suất LC1 → 2.000 phần mỗi món của LC1; món 2 cái / suất như bánh mì → 4.000 cái) – không còn chia đều + 15%. Dòng đơn **chưa chọn menu** tính hết theo **menu mặc định** (MENU-SET-4).

**Thực đơn tuần ảnh hưởng tới đăng ký suất (TDM, D-224):**
- Bữa **Không phục vụ** (đặt ở Thực đơn tuần): ô khóa, nhãn "Không phục vụ" – không nhập được suất (cả chép tuần trước, sửa đơn); đơn có sẵn chỉ giảm về 0.
- Bữa **có suất mà chưa có món**: ô và đầu phiếu tô đỏ "chưa có món"; Đơn hàng theo ngày có nhãn "Tối chưa có món"; **Báo suất khách** hiện khung đỏ và hỏi lại trước khi gửi. Cột Menu ở Đơn hàng theo ngày hiện món chính (tuần Chọn từng món) hoặc tên menu (tuần Theo menu); ▸ Menu mở đủ món.
- **Lấy menu riêng tuần trước** (nút trên trang điểm giao): hộp xem trước từng menu riêng của tuần trước – Ngày · Bữa · Menu · Suất · Chép / Không chép + lý do (ngày đã chốt, Không phục vụ, menu ngừng, "Món X chưa có công thức khóa", Mặc định không đủ suất…) → **Chép n menu**. Ngày chưa nhập suất thì lấy luôn số suất tuần trước.
- Đổi món, bổ sung món, đổi cả menu sau công bố: HDSD 03 §4.6 (KD gửi; COO duyệt khi vượt luật).

### 4.6 Thay đổi đơn sau giờ chốt
- **Sửa số suất** sau giờ chốt (20:00 D-1) – kể cả đơn **Đã chốt**: bấm **Đổi số** ngay trên dòng ở Đơn hàng theo ngày (mục 4.5), hoặc trong trang chi tiết đơn có nút **Yêu cầu sửa sau chốt** (chỉ hiện khi đã quá giờ chốt): nhập số suất mới từng dòng + **Lý do*** → **Gửi yêu cầu** → yêu cầu duyệt ORDER_CHANGE_AFTER_CUTOFF (số `XN-…`) chờ **Trưởng KD (nhóm SAL-CON) hoặc COO** duyệt (BIZ-2.1); duyệt xong số lượng mới được ghi, đơn → Đã chốt.
- **Thêm đơn mới** sau giờ chốt: dùng **Tạo đơn hàng** + lý do (mục 4.5 bước 4).
- **Đổi món**: bộ phận Kế hoạch tạo **Yêu cầu đổi món** (`03_KE_HOACH.md`).
- Trước giờ chốt không cần duyệt: sửa số trực tiếp (lệch > 30 % so trung bình 4 tuần chỉ cảnh báo – mục 4.5).

### 4.7 Điều chỉnh giá – phụ lục trong hợp đồng (UI-6.4, D-83)
Mục menu "Chính sách giá" **đã bỏ**: đổi giá giữa kỳ làm bằng **phụ lục điều chỉnh giá** ngay trong hợp đồng (link cũ tới Chính sách giá tự mở hợp đồng).
1. Mở hợp đồng **đang Hiệu lực** → tab **Loại suất & đơn giá**: bảng giá gốc theo loại suất + giá **đang áp hôm nay** (theo giá gốc hay theo phụ lục nào).
2. Bấm **+ Điều chỉnh giá** (quyền Sửa hợp đồng): tích loại suất + nhập **giá mới** (> 0, nhiều loại suất một lần được), **Áp dụng từ ngày** (từ ngày mai, trong hiệu lực hợp đồng), **Đến ngày** (trống = hết hợp đồng), **Lý do** → **Lập phụ lục** (Nháp).
3. Trên dòng phụ lục: **Đính kèm phụ lục** (bản đã ký hai bên – PDF / ảnh) → **Gửi duyệt**. Chưa đính kèm thì không gửi duyệt được.
4. Người duyệt (CEO) duyệt ở màn **Phê duyệt** (loại *Phụ lục điều chỉnh giá* – thấy giá cũ → giá mới, chênh %, ngày áp dụng, có phụ lục chưa). Duyệt → **Hiệu lực**; từ chối → *Từ chối* kèm lý do (xóa được bản Nháp / Từ chối).
- **Lịch sử điều chỉnh giá** trong tab: từng phụ lục (từ – đến ngày, giá cũ → mới, chênh %, trạng thái, người duyệt, số tệp phụ lục); phụ lục **đang áp hôm nay** được tô đậm.
- **Tra giá khi chốt đơn:** phụ lục đang hiệu lực của hợp đồng → giá gốc trong hợp đồng. Giá trên đơn **cố định lúc chốt** – phụ lục duyệt sau giờ chốt không đổi đơn đã chốt.
- Lỗi: *Chỉ điều chỉnh giá khi hợp đồng đang Hiệu lực*, *Áp dụng từ ngày phải từ ngày mai…*, *Thời gian áp dụng phải nằm trong hiệu lực hợp đồng…*, *Loại suất … đã có phụ lục … chồng thời gian áp dụng*, *Chưa đính kèm phụ lục đã ký…*.

### 4.7b Bảng kê thanh toán – `crm-billing` (UI-6.9, D-87)
Tổng hợp tiền phải thu từng khách trong tháng (suất tính tiền đã chốt đối soát × đơn giá cố định lúc chốt + phí thất thoát khay + VAT, trừ suất lỗi Delicare) để gửi khách xác nhận khối lượng → hóa đơn / công nợ ở phần mềm kế toán. **Mở màn là hệ thống tự tính cho mọi khách – không còn nút "Lập bảng kê".**

- **Tháng** ◀ ▶ (mặc định tháng trước).
- **3 bước:**
  - ① *Chốt hết đối soát của tháng* – nút *N đơn chờ đối soát (M khách)* mở tab Chờ đối soát.
  - ② *Kiểm tra* – bấm dòng xem chi tiết; ⚠ = tiền suất lệch > 20 % so tháng trước (`BillingMonthDeviationPct`).
  - ③ *Xuất / in hàng loạt* – nút **Xuất tất cả khách sẵn sàng (N)**.
- **4 thẻ:** Tổng phải thu (có VAT) · Khách sẵn sàng / khách có phát sinh · Đơn chờ đối soát · Phí thất thoát khay.
- **Tab Theo khách hàng:** mọi khách có phát sinh (khách hợp đồng hiệu lực không phát sinh xếp cuối).
  - Cột: suất tính tiền, tiền suất ăn (⚠ khi lệch), phí khay, VAT, tổng thanh toán.
  - **Trạng thái:** **Sẵn sàng** (đã chốt hết đối soát) · **Chờ đối soát · N đơn** (số tạm tính) · **Không phát sinh**.
  - Nút **XLS / PDF** trên từng dòng (xuất ngay); dòng **Tổng**.
  - Bấm dòng → **chi tiết ngay dưới**: theo buổi – suất tính tiền, suất lỗi đã trừ, đơn giá, thành tiền; phí khay; ghi chú đơn bù giá 0; cảnh báo "số tạm tính" khi còn đơn chờ.
- **Chọn nhiều** (ô chọn đầu dòng / chọn tất cả) → **thanh dưới đáy**: "Đã chọn N khách · tổng tiền" (cảnh báo nếu có khách chờ đối soát).
  - **Excel** = 1 tệp, sheet *Tổng hợp* + mỗi khách 1 sheet.
  - **PDF** = 1 tệp nén, mỗi khách 1 tệp `BangKe_<MaKH>_<YYYYMM>.pdf`.
- **Gửi khách xác nhận** (trên dòng và thanh chọn): **chưa nâng cấp** – bấm hiện "Tính năng chưa được nâng cấp. Vui lòng liên hệ quản trị viên." (D-87 c – đợt sau: email / Zalo OA / cổng khách).
- **Tab Chờ đối soát:** đơn chưa chốt đối soát của tháng, nhóm theo khách; nút mở màn **Đối soát suất ăn**.
- **Tab Lịch sử xuất:** ai xuất / in, lúc nào, khách nào, kỳ nào (gồm cả xuất lô).
- **Tự động:** 08:00 **ngày 1** hằng tháng hệ thống gửi thông báo cho Kế toán + Trưởng KD: "Bảng kê tháng MM/YYYY: X/Y khách sẵn sàng, Z khách còn N đơn chờ đối soát".
- Cách tính giữ nguyên BIZ-3.2:
  - chỉ đơn có **đối soát đã chốt**;
  - **suất tính tiền** = khách nhận − lỗi Delicare;
  - **đơn giá cố định lúc chốt**;
  - **phí thất thoát khay** = khay mất vượt ngưỡng × phí / khay (`ContainerLossFee`);
  - **VAT 8 %** (`SalesVatPct`);
  - đơn bù do lỗi Delicare (giá 0) không tính.
- Mẫu Excel / PDF có ô ký: khách hàng, kế toán, đại diện Delicare.
- **Quyền:** Kinh doanh + Kế toán xem / xuất / in.

### 4.8 Đối soát suất – `crm-reconciliation` (DSX-1, D-176)
Bảng điều khiển đối soát: kỳ 7 ngày / 30 ngày / Tháng này + Khách hàng ở đầu trang; **Doanh thu đối soát** (theo số đặt · đã chốt · chờ chốt · còn treo + phần khách nhận ít hơn đặt, giảm trừ lỗi Delicare) và **Việc đối soát** (① ② ③); 2 biểu đồ Đặt – Giao – Nhận theo ngày + chuỗi 5 khâu; **Điểm giao hụt nhiều nhất** và **Giảm trừ lỗi Delicare theo lý do** – bấm biểu đồ / khối để lọc bảng. Trưởng KD / KD **chỉ xem** (mở tab Tất cả, lọc khách của mình, không ô nhập / nút). Thao tác chi tiết: `10_DIEM_PHAT.md` mục 4.2.

## 5. Trạng thái chứng từ

| Chứng từ | Luồng | Ai chuyển |
|---|---|---|
| Hợp đồng | Nháp → Chờ duyệt → Hiệu lực → Hết hạn (job 00:30 / Quét) / Chấm dứt (Thanh lý) | KD gửi duyệt, Ban điều hành duyệt |
| Dự báo | Nháp → Đã công bố → Bị thay thế | KD |
| Đơn hàng | Nháp → (Đã gửi – đơn khách tự đăng ký) → Đã xác nhận → Đã chốt → Đang sản xuất → Đã giao → Đã đối soát; Hủy | KD tới Đã chốt (hoặc job 20:00); Đang sản xuất khi phát hành kế hoạch SX; Đã giao khi bàn giao xong; Đã đối soát khi đối soát |
| Đối soát | Mở → Khớp / Chênh lệch → Đóng | KD / Điểm phát |

## 6. Lỗi / cảnh báo thường gặp

| Thông báo | Nguyên nhân → cách xử lý |
|---|---|
| Khách hàng không có hợp đồng đang hiệu lực tại ngày … | Hợp đồng chưa duyệt / hết hạn → gửi duyệt hoặc gia hạn hợp đồng |
| Chọn khách hàng có hợp đồng hiệu lực | Như trên |
| Đã quá giờ chốt đơn (…) cho ngày ăn … – không … được | Sau 20:00 D-1 → xem mục 4.6 |
| Đã có đơn … cho khách / điểm giao / ngày ăn này – sửa đơn đó thay vì tạo mới | Mở đơn cũ để sửa |
| Đơn phải có ít nhất 1 dòng số suất lớn hơn 0 / Nhập ít nhất 1 dòng số lượng > 0 | Nhập số suất |
| Không xác định được ca giao cho loại suất … – chọn ca | Loại suất chưa gắn ca mặc định → báo IT / chọn ca |
| Đơn đang có yêu cầu duyệt … – chờ duyệt / từ chối trước khi sửa tiếp | Đợi người duyệt; hoặc người gửi **Hủy yêu cầu** ở hộp duyệt |
| Lệch dự báo …% … vượt ngưỡng 10% – đã ghi nhận | Chỉ cảnh báo, không chặn |
| Hủy đơn phải ghi lý do | Nhập lý do |
| Lựa chọn N không có trong thực đơn áp dụng của … ngày … (lựa chọn đang có: …) | Thực đơn đã đổi → chọn lựa chọn đang có / báo bếp |
| Chưa có thực đơn áp dụng cho … ngày … – không chọn được lựa chọn | Gán thực đơn cho khách hoặc nhờ Kế hoạch công bố thực đơn chung |
| Trùng dòng suất (cùng suất hợp đồng, ca và lựa chọn) | Mỗi lựa chọn chỉ 1 dòng |
| Không phải phiếu đăng ký suất của hệ thống / Phiếu không đúng khách / điểm giao / tuần | Tải lại phiếu từ màn Đăng ký suất tuần đúng khách, điểm giao, tuần; không sửa hàng / cột ẩn |
| Phiếu của tuần …, không phải tuần đang mở | Chuyển màn sang đúng tuần của phiếu rồi tải lên lại |
| Phiếu chưa điền số suất – không có gì để lưu | Khách gửi lại phiếu trống – liên hệ khách |
| Không có điểm giao nào có đơn Nháp / khách gửi chờ xác nhận | Mọi điểm đã xác nhận hoặc đã quá giờ chốt |
| Không có số gợi ý cho buổi còn trống | Khách mới hoặc tuần gần nhất không có đơn – nhập số ở Đăng ký suất tuần (ô ? / trang chi tiết điểm giao) |
| Chỉ sửa hợp đồng / loại suất khi hợp đồng ở trạng thái Nháp | Hợp đồng đã duyệt chỉ Thanh lý; muốn đổi giá → **phụ lục điều chỉnh giá** trong hợp đồng (4.7) hoặc hợp đồng mới |
| Số hợp đồng … đã tồn tại | Để trống ô số để tự sinh |
| Hợp đồng đã hết hạn (…) – không duyệt được | Sửa ngày hiệu lực rồi gửi lại |
| Khoảng ngày không hợp lệ (tối đa 62 ngày) | Thu hẹp khoảng ngày (Nhập dự báo nhiều ngày) |
| Khách đã đăng ký số suất ngày này – dùng số đăng ký, không sửa dự báo | Ô xanh dương chỉ đọc; muốn đổi số → sửa đơn / đăng ký suất tuần |
| Không sửa dự báo của ngày đã qua | Chỉ sửa từ hôm nay trở đi |
| Ngành "…" không có trong danh mục – chọn một trong: … (tương tự Quy mô / Giới tính / Nguồn) | Chọn giá trị trong ô chọn |
| Không tìm thấy nhân viên phụ trách (tài khoản người dùng đang hoạt động) | Tài khoản đã khóa / xóa → chọn người khác |
| Điểm giao đầu tiên: thiếu tên điểm giao / địa chỉ · giờ nhận từ phải nhỏ hơn giờ nhận đến | Sửa khối Điểm giao đầu tiên hoặc bấm **Bỏ điểm giao** |
| Mã số thuế … đã có ở khách hàng doanh nghiệp KHB-… | Khách đã có – mở khách đó thay vì tạo mới |

## 7. Trên điện thoại (bot Telegram đã ngừng từ 21/12/2026 – D-208)

- Mở web trên điện thoại (giao diện co giãn): việc hôm nay ở **Trang chủ** và **Việc của tôi**; thao tác làm trên các màn ở mục 2 – 4.
- Đơn ngày mai, khách chưa chốt: xem trên màn đơn hàng / đăng ký suất (mục 2).
- Thông báo (qua thông báo web (`00_CHUNG.md` mục **Thông báo sau khi bỏ bot**)): 📋 18:00 thẻ việc Kinh doanh trước giờ chốt; 🔴 20:05 điểm giao chưa có số lúc chốt; kết quả duyệt đơn / hợp đồng mình gửi.
Tạo / sửa đơn chỉ làm trên web.

## Bán lẻ – ảnh sản phẩm và doanh thu bán lẻ (RETAIL-1 §8, 28/11/2026)

- **Danh sách Sản phẩm bán lẻ (DMTC-4.2, 10/12/2026):** tab **Tất cả · Đang bán · Ngừng bán** (số trên tab); ô tìm mã, tên món, mô tả; nút lọc **Nhóm · Bữa bán · Nhãn** (món không chọn bữa = bán mọi bữa, hiện ở mọi lựa chọn bữa). Cột Giá bán kèm đơn vị ("35.000 ₫ / suất"). Nút trên dòng giữ nguyên (**Thêm / Đổi ảnh · Sửa · Ngừng bán / Bán lại**, trên màn hẹp nằm trong **⋯**); bấm xong màn giữ đúng tab / lọc / trang đang xem.
- **Bán lẻ › Sản phẩm bán lẻ** → **Thêm ảnh / Đổi ảnh** trên dòng sản phẩm (quyền Sửa): chọn ảnh **jpg / png ≤ 2 MB** → ảnh hiện ở danh sách và trên **trang khách lẻ** (thay biểu tượng). Sản phẩm **Ngừng bán** thì ảnh không còn trên trang khách.
- **Trạng thái Hết hạn (FIX-E2E-1.2):** đơn **Mới** mà quá ngày nhận vẫn chưa xác nhận → hệ thống tự chuyển **Hết hạn** (mỗi giờ). Đơn Hết hạn không tính doanh thu, không xếp tuyến giao, không đổi trạng thái được nữa; lọc bằng nút **Hết hạn** trên danh sách. Khách vẫn cần → lập đơn mới.
- **Giao sớm và thu tiền mặt (FIX-E2E-1.4):** chuyển **Đang giao** / **Hoàn thành** khi chưa tới ngày nhận → hệ thống hỏi **"Đã gọi khách đồng ý giao sớm?"**; đồng ý thì ghi vào ghi chú đơn. Đơn thu tiền khi nhận (không chuyển khoản) chưa thanh toán → bấm **Hoàn thành** phải xác nhận **"Đã thu đủ N đ"**; ghi chú đơn lưu người thu và giờ thu. Máy chủ chặn nếu thiếu xác nhận (kể cả gọi qua bot / API).
- **Bán lẻ › Đơn khách lẻ** → **Doanh thu**: chọn khoảng **ngày nhận** (tối đa 92 ngày) → Doanh thu (đơn **Hoàn tất**, gồm phí giao), Đang xử lý (Mới / Đã xác nhận / Đang giao – chưa tính doanh thu), Giá trị trung bình / đơn, Đơn hủy (% số đơn); biểu đồ theo ngày; bảng **theo món** (số lượng), **theo bữa**, **theo kênh**, **theo thanh toán**.
- Chưa làm (cần anh quyết): thanh toán trực tuyến (chọn cổng thanh toán), đưa đơn lẻ vào kế hoạch sản xuất / tính nguyên liệu (cần nối sản phẩm bán lẻ ↔ món – GAP-RETAIL-01), đồng bộ AMIS (chờ ACC-7), OTP / quên mật khẩu (cần cổng SMS / Zalo ZNS).
