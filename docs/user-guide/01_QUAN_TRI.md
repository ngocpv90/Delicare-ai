---
screens: [dash-pl, ai-agents, ai-tasks, ai-schedule, adm-orgunit, adm-reference, adm-admin-unit, kpi-definition, knowledge?folder=95, knowledge?folder=99, adm-user, adm-usergroup, adm-objectmenu, sys-import, adm-document, adm-job, adm-audit, adm-access-log, adm-merge-conflict, int-channel, int-bot, int-identity, int-inbound, int-outbound, int-log, kpi-refresh, scm-uom]
roles: [FIN-IT]
updated: 2026-12-03
---
# 01 – Quản trị hệ thống (IT / quản trị)

## 1. Bạn là ai

- Nhóm quyền: **FIN-IT** (3.4 IT / Hệ thống và Dữ liệu). Tài khoản có cờ **Quản trị** (IsAdmin) có mọi quyền và thấy thêm một số nút chỉ dành cho quản trị.
- Bot: đã ngừng (D-208) – tình trạng hệ thống xem trên web: **Job tự động** (`adm-job`), **Kênh tin nhắn** (`int-outbound`).
- Việc chính: tạo / khóa tài khoản, phân quyền theo nhóm, sắp xếp menu, cây tổ chức, kho tài liệu, theo dõi job và nhật ký.

## 2. Màn hình được dùng

Menu **Quản trị hệ thống** (FIN-IT: xem + sửa + xuất):

<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->
Xem mọi màn nghiệp vụ; bảng dưới chỉ liệt kê mục có quyền hơn **Xem** (đủ ma trận: `docs/claude/MENU5_MATRIX.md`).

| Menu › Mục | screen-id | FIN-IT |
|---|---|---|
| Phê duyệt › Tài khoản | `wf-inbox?type=adm-user` | Duyệt |
| Ban điều hành › Kết quả kinh doanh | `dash-pl` | X (IX) |
| Sản xuất › Sổ sản xuất | `prod-book` | X (IX) |
| Chất lượng & ATTP › Sổ ATTP | `qc-book` | X (IX) |
| Danh mục & tài liệu › Công ty & đơn vị | `adm-orgunit` | Q (IX) |
| Danh mục & tài liệu › Danh mục dùng chung | `adm-reference` | Q (IX) |
| Danh mục & tài liệu › Địa giới hành chính | `adm-admin-unit` | Q (IX) |
| Danh mục & tài liệu › Danh mục chỉ số | `kpi-definition` | S (IX) |
| Danh mục & tài liệu › 95 Nguồn BOT | `knowledge?folder=95` | S |
| Danh mục & tài liệu › 99 Mẫu | `knowledge?folder=99` | S |
| Quản trị hệ thống › Tài khoản | `adm-user` | Q (IX) |
| Quản trị hệ thống › Nhóm quyền | `adm-usergroup` | Q (IX) |
| Quản trị hệ thống › Cấu hình menu | `adm-objectmenu` | Q (IX) |
| Quản trị hệ thống › Vận hành trợ lý | `ai-agents` | S |
| Quản trị hệ thống › Nhập dữ liệu gốc | `sys-import` | Q (IX) |
| Quản trị hệ thống › Tài liệu đính kèm | `adm-document` | Q (IX) |
| Quản trị hệ thống › Job tự động | `adm-job` | Q (IX) |
| Quản trị hệ thống › Nhật ký hệ thống | `adm-audit` | S (IX) |
| Quản trị hệ thống › Nhật ký truy cập (tab của Nhật ký hệ thống, không lên menu) | `adm-access-log` | Q (IX) |
| Quản trị hệ thống › Nhật ký tích hợp (tab của Nhật ký hệ thống, không lên menu) | `int-log` | S (IX) |
| Quản trị hệ thống › Nhật ký tính chỉ số (tab của Nhật ký hệ thống, không lên menu) | `kpi-refresh` | S (IX) |
| Quản trị hệ thống › Dữ liệu trùng cần gộp | `adm-merge-conflict` | S (IX) |
| Quản trị hệ thống › Kênh tin nhắn | `int-outbound` | S (IX) |
| Quản trị hệ thống › Tin nhắn đến (tab của Kênh tin nhắn, không lên menu) | `int-inbound` | S (IX) |
| Quản trị hệ thống › Kênh nhắn tin (tab của Kênh tin nhắn, không lên menu) | `int-channel` | S (IX) |
| Quản trị hệ thống › Bot (tab của Kênh tin nhắn, không lên menu) | `int-bot` | S (IX) |
| Quản trị hệ thống › Liên kết tài khoản chat (tab của Kênh tin nhắn, không lên menu) | `int-identity` | S (IX) |
| Quản trị hệ thống › Giao xử lý câu hỏi trợ lý | `ai-tasks` | S |
| Quản trị hệ thống › Lịch chạy | `ai-schedule` | S |
| Quản trị hệ thống › Chi phí & hạn mức | `ai-cost` | S |
<!-- MENU5:END -->

| `adm-reference` | Danh mục dùng chung | **Chỉ xem** các giá trị chọn sẵn (loại suất, loại kho, kênh phản ánh…) và màn / cột đang dùng. Thêm / sửa giá trị = sửa cấu hình máy chủ (liên hệ quản trị hệ thống) |

Các màn `dbx-explorer`, `dbx-gap` **đang ẩn** ở chế độ dữ liệu thật. Nhóm **Tích hợp** (`int-*`) hiện theo ma trận quyền.

**Dọn menu (MENU-4, 2026-11-23):** bảng con không còn mục menu riêng – nhập / xem trong màn chính, quyền theo màn chính (ma trận quyền không còn hiện các mục này):

| Mục đã ẩn | Nhập / xem ở |
|---|---|
| Loại suất & đơn giá | Form + tab chi tiết **Hợp đồng** |
| Chi tiết đơn đặt suất | **Đơn đặt suất** / Đăng ký suất tuần |
| Chi tiết định lượng · Chi tiết thực đơn | **Công thức chế biến** · **Thực đơn tuần** |
| Chi tiết phiếu mua / đơn mua / phiếu nhập / phiếu xuất / kiểm kê | Màn chứng từ tương ứng; tra theo nguyên liệu: **Nguyên liệu › tab Đơn mua & nhận hàng** (PM-2) |
| Chi tiết kế hoạch sản xuất · Chi tiết kiểm tra hàng nhập | **Kế hoạch sản xuất** · **Kiểm tra hàng nhập** |
| Tiêu chí kiểm tra | **Bộ kiểm tra ATTP** → tab **Tiêu chí** |
| Điểm dừng · Diễn biến giao hàng · Lịch sử xử lý phản ánh | **Chuyến giao hàng** · **Theo dõi chuyến giao** · **Phản ánh khách hàng** |
| Các bước duyệt · Lịch sử duyệt · Chứng từ trong yêu cầu duyệt | Chi tiết yêu cầu trong **Hộp phê duyệt** |
| Phiếu chuyển kho · Phiếu điều chỉnh tồn | Nút **Chuyển kho** / **Điều chỉnh tồn** trên màn **Tồn kho** (duyệt điều chỉnh vẫn ở Phê duyệt › Phiếu điều chỉnh tồn) |
| Thông tin cá nhân | **Tài khoản** / **Nhân viên** |
| Hộp phê duyệt (nhóm Nhân sự) và 20 mục "Phê duyệt › …" | 1 mục **Phê duyệt** (màn tổng – D-81); các dòng quyền giữ nguyên, cấp ở nhóm **Phê duyệt** của tab Phân quyền, trang Nhóm quyền (§4.5 – Được duyệt / Không) |

Chỉ xem (bỏ Thêm / Sửa tay – dữ liệu do nghiệp vụ ghi): **Sản lượng** (ghi khi kết thúc mẻ nấu), **Xếp hàng lên xe** và **Xác nhận đã giao** (Theo dõi chuyến), **Liên kết tài khoản chat** (mã liên kết; nút Liên kết / Gỡ liên kết).

## 3. Việc theo thứ tự

| Khi nào | Việc |
|---|---|
| Trước go-live | Cây tổ chức → nhóm quyền → ma trận quyền → tài khoản → kiểm quyền hiệu lực từng vai |
| Nhân viên mới | Tạo tài khoản, lấy mật khẩu tạm, gửi cho người dùng |
| Nhân viên nghỉ / mất máy | Khóa tài khoản |
| Quên mật khẩu | Đặt lại mật khẩu → mật khẩu tạm hiện **một lần**: **Đưa trực tiếp cho người dùng**, hoặc **Đổi mật khẩu hộ** ngay khi người dùng đang ở cạnh (mục 4.1a) |
| Hằng ngày | Xem **Job tự động** (job lỗi) và **Kênh tin nhắn** (tin gửi lỗi); xử lý xung đột dữ liệu |
| Khi cần | Làm mới KPI (màn Chỉ số theo ngày / tháng – xem `13_BAN_DIEU_HANH.md`) |

## 4. Thao tác từng bước

### 4.1 Tài khoản – `adm-user` (UI-6.42; khuôn danh sách gọn DMTC-4.4, 10/12/2026)
- **Tab có số đếm (thay 4 thẻ cũ):** **Tất cả · Chờ IT xử lý** (bấm mở trang yêu cầu, có tab quay về **Tài khoản**) **· Đang khóa · Đang dùng mật khẩu tạm** (trạng thái Phải đổi mật khẩu) **· Nghỉ việc còn mở · Không đăng nhập 60 ngày**. Còn tài khoản của người đã nghỉ việc mà chưa khóa → nút đầu trang **Khóa ngay n tài khoản nghỉ việc**.
- **Danh sách:** nút lọc thả xuống (chọn nhiều, có số) **Loại** (Nhân viên · Hệ thống · Khách hàng) · **Trạng thái** · **Nhóm quyền** (có "Chưa có nhóm") · **Đơn vị** (chọn đơn vị cha gồm đơn vị con) · **Kiêm nhiệm** (chỉ khi có tài khoản có cặp vai trò xung đột); ô tìm tên đăng nhập / họ tên / mã NV; chân bảng "1–20 / n tài khoản" + số dòng mỗi trang. Cột: Tên đăng nhập · **Người dùng** (họ tên, mã · chức vụ · đơn vị; "đã nghỉ việc" đỏ / "tạm nghỉ" cam; tài khoản hệ thống ghi rõ, kèm "quản trị") · **Nhóm quyền** · **Truy cập gần nhất** (+ số ngày khi lâu không đăng nhập) · **Trạng thái** (Hoạt động · Phải đổi mật khẩu · Đã khóa · Nghỉ việc – còn mở) · **Thao tác ▾**: Xem quyền hiệu lực · Đổi nhóm quyền · Đặt lại mật khẩu (quản trị) · **Đổi mật khẩu hộ** (quản trị, chỉ khi tài khoản đang dùng mật khẩu tạm còn hạn) · Lịch sử truy cập · Khóa / Mở khóa. **Không còn Sửa / Xóa** – tài khoản là dấu vết người thao tác, không dùng nữa thì **Khóa**. Chọn nhiều (ô đầu dòng; ô trên tiêu đề = cả trang, rồi **Chọn cả n tài khoản đang lọc**; thanh **Đã chọn n tài khoản** trên bảng) → **Thêm nhóm quyền · Bỏ nhóm quyền · Khóa** (tài khoản sẽ hết nhóm thì giữ nguyên và báo; không khóa chính mình / quản trị cuối cùng). Bấm dòng → **trang chi tiết tài khoản** toàn màn (UI-6.49; có ‹ n / N › theo danh sách đang lọc, **Danh sách** quay về giữ lọc): Tổng quan · Nhóm & quyền hiệu lực · Truy cập (30 lần gần nhất) · Lịch sử; nút Đổi nhóm quyền, Khóa / Mở khóa, Đặt lại mật khẩu (quản trị). Ctrl + bấm → tab mới.
- **4.1a Đặt lại mật khẩu + Đổi mật khẩu hộ (ACC-PW-1, D-157 – 03/12/2026, chỉ tài khoản quản trị; không áp cho chính mình – đổi của mình dùng "Đổi mật khẩu" ở menu cá nhân):**
  0. Người đăng nhập bằng mật khẩu tạm chỉ thấy hộp **Đổi mật khẩu** – chưa tải menu, danh mục, chuông cảnh báo (FIX-E2E-1.5); đổi xong trang tự tải lại.
  1. **Thao tác ▾ → Đặt lại mật khẩu** (dòng mô tả "Cấp mật khẩu tạm 24 giờ") → xác nhận. Hộp kết quả hiện **mật khẩu tạm một lần duy nhất** + **Sao chép**, giờ hết hạn (24 giờ); mật khẩu cũ không còn dùng được.
  2. Chọn một trong hai: **Đổi mật khẩu hộ ngay** (người dùng đang ở cạnh, không tự đổi được) hoặc **Đưa trực tiếp cho người dùng** (sao chép mật khẩu tạm, báo trực tiếp – không còn gửi qua bot, D-208).
  3. **Đổi mật khẩu hộ:** mật khẩu tạm vừa đặt lại **đã tự điền** (chỉ giữ trong hộp đang mở, đóng hộp là mất). Mở từ menu sau đó (dòng "Tài khoản đang dùng mật khẩu tạm") thì phải **nhập mật khẩu tạm**. Gõ **Mật khẩu mới** (nút Hiện / **Tạo ngẫu nhiên**) + **Nhập lại**; 3 điều kiện sáng xanh khi đạt: **từ 8 ký tự · khác tên đăng nhập · khác mật khẩu tạm**, hai ô phải khớp.
  4. Ô **"Bắt đổi lại khi đăng nhập lần đầu" bật sẵn** – người dùng vào bằng mật khẩu mới rồi bị yêu cầu tự đổi (hạn 7 ngày, cấu hình `Auth:OnBehalfPasswordDays`). Chỉ tắt khi người dùng không tự đổi được – khi đó quản trị biết mật khẩu này.
  5. **Lưu mật khẩu mới** → hộp Xong: mật khẩu tạm đã hủy; trạng thái dòng thành **Phải đổi mật khẩu** (bật) hoặc **Hoạt động** (tắt).
  - Nhập sai mật khẩu tạm **5 lần trong 15 phút** → thao tác đổi hộ cho tài khoản đó tạm khóa 15 phút. Mỗi lần đổi hộ ghi **Nhật ký thay đổi** (ai đổi cho ai, lúc nào, có bắt đổi lại không – không ghi mật khẩu); người dùng đã liên kết bot nhận tin "Mật khẩu của bạn được … đổi hộ lúc … Không phải bạn yêu cầu → báo IT ngay".
  - Trên điện thoại hộp mở toàn màn, hai lựa chọn xếp dọc.
- **Chờ IT xử lý** (tab trên danh sách → trang riêng): thẻ yêu cầu từ Nhân sự – **Tuyển mới** (cấp tài khoản) · **Đổi chức vụ** (nhóm mới / cũ) · **Quay lại làm** (mở lại); nhân viên, chức vụ, đơn vị, người gửi, ngày, nhóm gợi ý; chưa liên kết bot thì IT xem mật khẩu tạm 1 lần. Nút **Đổi nhóm & duyệt · Từ chối · Duyệt & tạo / Duyệt** – cùng quy trình với Phê duyệt › Tài khoản (người không có quyền duyệt chỉ xem).
- **Tạo tài khoản (UI-6.55, D-150 – 03/12/2026)** – hộp gồm 3 phần:
  - **Nhân viên:** ô tìm theo tên / mã (tối đa 6 gợi ý, chỉ nhân viên **đang làm chưa có tài khoản**; ↑ ↓ Enter để chọn). Chọn xong thành thẻ gọn (tên · mã · chức vụ · đơn vị) có nút **Đổi**.
  - **Tên đăng nhập:** hệ thống **gợi ý = tên + chữ đầu của họ và tên đệm**, bỏ dấu, đ → d, chữ thường (Phạm Văn Ngọc → `ngocpv`; Nguyễn Thị Thu Hà → `hantt`). Trùng bất kỳ tài khoản nào – **kể cả tài khoản đã khóa** – thì thêm số nhỏ nhất còn trống (`ngocpv1`, `ngocpv2`…). Phần trong ngoặc vuông / tròn của họ tên (vd `[UAT-E2E]`, `(Kế toán)`) **không** dùng để sinh tên (FIX-E2E-1.6).
    - Sửa được. Hệ thống kiểm ngay: chỉ chữ thường không dấu, số, dấu `.` `_` `-`, dài 3–30 ký tự; không dùng tên dành riêng (admin, root, system, administrator, support); không dùng lại tên đã có.
    - Sai / trùng → báo đỏ kèm nút **Dùng gợi ý …**. Hai người lưu cùng lúc trùng tên → người sau nhận lỗi kèm gợi ý mới.
    - Tài khoản đã có (kể cả `uat.*`) **giữ nguyên tên**.
  - **Nhóm quyền:** chip nhóm **theo chức vụ** đã chọn sẵn (× để bỏ). **+ Thêm / đổi nhóm** mở danh sách **theo khối** (Ban điều hành · Vận hành · Kinh doanh · Tài chính – Hỗ trợ · QA / ATTP), khối đóng sẵn, mỗi nhóm có mô tả.
    - Cảnh báo khi một người vừa có nhóm lập vừa có nhóm duyệt (Mua hàng + Trưởng mua hàng; Kinh doanh + Trưởng kinh doanh), và khi chọn hơn 3 nhóm.
    - Nhóm hệ thống và nhóm cũ không hiện ở đây.
  - **Mật khẩu tạm** – một dòng: hiện cho IT xem **một lần** để báo trực tiếp nhân viên (hạn 24 giờ, đổi ở lần đăng nhập đầu).
  - **Tài khoản hệ thống** – chỉ quản trị: tên đăng nhập (nên bắt đầu `svc-` / `bot-` / `api-`), mục đích bắt buộc, chỉ chọn nhóm khối **Hệ thống**. **Khách hàng** – giai đoạn sau.
- **Nhóm hệ thống / nhóm cũ (D-150 e):** nhóm khối **Hệ thống** (agent AI, bot, tích hợp) chỉ quản trị gán, ở tab Tài khoản hệ thống hoặc **Đổi nhóm quyền**; máy chủ chặn cấp cho tài khoản nhân viên. Nhóm khối **Nhóm cũ** ("1"…"17", "123", "Administrator" cũ…) ẩn khỏi mọi bộ chọn – vẫn hiện ở màn Nhóm quyền để dọn.
- **Bộ chọn nhóm theo khối** dùng chung cho: Tạo tài khoản · Đổi nhóm quyền · Thêm / Bỏ nhóm hàng loạt · **Đổi nhóm & duyệt** (tab Chờ IT xử lý – IT sửa được cả **tên đăng nhập** của yêu cầu cấp tài khoản trước khi duyệt). Ở **Phê duyệt › Tài khoản** (`wf-inbox`), mở thẻ yêu cầu cấp tài khoản → ô **Tên đăng nhập sẽ tạo** điền sẵn tên gợi ý, sửa trực tiếp, hệ thống báo ngay còn trống / đã dùng; bấm **Duyệt** là tạo theo tên trong ô (FIX-E2E-1.6).
- Tài khoản cho nhân viên chỉ đi qua đường này hoặc Nhân viên › Đề nghị cấp tài khoản (IT duyệt) – không còn hộp tạo người dùng tự gõ tên / lấy từ nhân viên.

### 4.2 Khóa / mở khóa tài khoản – `adm-user`
1. Trên dòng tài khoản bấm **Khóa** (hoặc **Mở khóa**) → xác nhận.
2. Người bị khóa không đăng nhập được và không nhận thông báo nữa.
3. Không tự khóa được tài khoản đang đăng nhập: *Không thể tự khóa tài khoản của chính mình*.
4. **Khóa có hiệu lực ngay** (D-82 h): người đang đăng nhập bị chặn ở thao tác kế tiếp – *Tài khoản đã bị khóa – liên hệ IT* – và về màn đăng nhập.
5. **Nhân viên nghỉ việc** (NS đổi trạng thái *Nghỉ việc* / *Ngừng*): tài khoản **tự khóa**, liên kết kênh chat (nếu có) bị thu hồi, yêu cầu duyệt người đó đang giữ được **chuyển bậc kế** (COO → CEO), yêu cầu người đó đã gửi thì người duyệt nhận tin báo. Không cần IT xác nhận. Job **Khóa tài khoản nhân viên đã nghỉ** (00:30 hằng ngày) khóa nốt trường hợp đổi trạng thái ngoài màn (nhập Excel…) và báo FIN-IT. Nhân viên **quay lại làm** → yêu cầu **Mở lại tài khoản** cho IT duyệt.

### 4.2b Kiêm nhiệm nhiều vai trò – Vai trò chính, cặp xung đột (ROLE-MULTI-1, D-163 k, l)
1. **Đổi nhóm quyền** (Thao tác ▾ trên dòng tài khoản): chọn từ 2 nhóm trở lên → hiện ô **Vai trò chính**. Vai trò chính quyết định **trang đầu** khi đăng nhập (Tổng quan điều hành / Hôm nay ở bếp / Việc của tôi – theo riêng quyền của vai trò chính). **Quyền vẫn là hợp mọi nhóm** – kiêm nhiệm thấy đủ màn của cả hai vai trò.
2. **Cặp vai trò xung đột** (cấu hình `BusinessRules:Roles:ConflictPairs` – mặc định: Thủ kho + QA, Thu mua + Phụ trách thu mua, Kinh doanh + Trưởng KD, Hợp đồng + Trưởng KD, Bếp + Giám đốc vận hành, Nhân sự + IT, Bếp + Nhân viên kho bảo quản – SCB-2): khi lưu, hệ thống báo *Cặp vai trò xung đột: …* và hỏi **Lý do kiêm nhiệm** → bấm **Vẫn gán**. Lý do được ghi vào **Nhật ký** (`adm-audit`, hành động "RoleConflict"). Lưu lại cùng bộ nhóm sau đó không hỏi lại.
3. **Thêm nhóm hàng loạt**: tài khoản nào sẽ sinh cặp xung đột mới thì **bị bỏ qua** và liệt kê tên – gán riêng tài khoản đó để ghi lý do. Các tài khoản khác vẫn lưu.
4. Danh sách **Tài khoản** có chip **Có cặp xung đột · n** để lọc; cột Nhóm quyền hiện nhãn *Kiêm nhiệm xung đột* (rê chuột xem cặp nào).
5. **Tách nhiệm luôn áp dụng dù kiêm nhiệm:** người gửi yêu cầu không tự duyệt; người lập phiếu nhận hàng không tự kết luận QC phiếu đó (*Bạn đã lập phiếu nhận này – kết luận chất lượng phải do QA khác thực hiện*). Bản chạy thật **chặn cả quản trị viên** (`BusinessRules:ApprovalAdminSelfApproveAllowed = false`); bản thử nghiệm cho quản trị viên tự duyệt nhưng vẫn ghi nhật ký.
6. Tài khoản thử kiêm nhiệm: `uat.kit-plan` (Bếp + Kế hoạch), `uat.wh-scm` (Thủ kho + Thu mua), `uat.acc-hr` (Kế toán + Nhân sự), `uat.ceo-coo` (Giám đốc + Giám đốc vận hành).

### 4.3 Xem quyền hiệu lực của một tài khoản – `adm-user`
Bấm nút hình khiên (**Quyền hiệu lực của tài khoản**) trên dòng → bảng cây menu × 7 quyền (Truy cập, Thêm, Sửa, Xóa, In, Xuất, Nhập), cộng dồn mọi nhóm của tài khoản. Tài khoản quản trị: "có mọi quyền".

### 4.4 Nhóm quyền – `adm-usergroup` (ADM-GRP-1, D-206 – 20/12/2026; gồm cả Phân quyền)
Mỗi nhóm là một vai trò. Nhóm có **Tên** tiếng Việt (vd. "Nhân viên kho"), **Mã** (vd. `OPS-WH` – luồng duyệt, thông báo, nhóm gợi ý theo chức vụ tìm theo mã), **Khối** (Ban điều hành · Vận hành · Kinh doanh · Tài chính – Nhân sự · QA / ATTP · Bảo vệ · Hệ thống) và **Mô tả**. 20 vai thực tế: `docs/claude/ORG_STRUCTURE.md`; quyền chuẩn từng màn: `docs/claude/MENU5_MATRIX.md` (bộ sinh mã – ma trận chuẩn).
- **Kiểu nhóm** (máy tự suy ra, không chọn tay): **Nhóm đủ** (thuộc ma trận chuẩn) · **Cộng thêm** (nhóm của trưởng – dùng *kèm* nhóm gốc, vd. Bếp trưởng kèm Nhân viên bếp; quyền thật = hợp 2 nhóm) · **Vai soi agent** (nhóm cũ đã ngừng, 0 người, agent đọc dữ liệu theo quyền Xem của nhóm) · **Admin cấp tay** (nhóm tạo tay, ngoài ma trận chuẩn – vd. Hỗ trợ vận hành) · **Quản trị** (Quản trị hệ thống – không Ngừng / Xóa) · **Nhóm của agent** (nhóm riêng của tài khoản agent – chỉ xem).
- **Danh sách:** dải một hàng – số vai thực tế · nhóm đang dùng · tài khoản có nhóm · **tài khoản chưa có nhóm ›** (mở Tài khoản) · nhóm chưa có tài khoản · **nhóm lệch ma trận chuẩn** · nhóm ngừng. Lọc một hàng: tìm tên / mã · **Khối** · **Kiểu** · **Trạng thái** (Đang dùng – mặc định · Ngừng / agent · Tất cả) · **Cần chú ý** (lệch chuẩn hoặc chưa có tài khoản) · Xóa lọc. Bảng: Nhóm · Mã · Khối · Kiểu (nhóm cộng thêm ghi "kèm …") · Tài khoản · **Màn làm / xem** · Loại duyệt · Cần chú ý · Sửa gần nhất · **Sửa** + **⋯** (Mở · Sửa tên / khối / mô tả · Sao chép thành nhóm mới · Thêm tài khoản · Đặt lại theo ma trận chuẩn · Xuất quyền nhóm · Ngừng dùng / Dùng lại · Xóa nhóm). Điện thoại: thẻ, giữ ⋯. **Ma trận quyền mọi nhóm (Excel)** ở đầu màn.
- **Tạo nhóm / Sao chép:** Tên · Mã (chữ hoa không dấu, không trùng) · Khối · *Bắt đầu từ quyền của* (trống hoặc chép từ nhóm khác) · Mô tả. Nhóm tạo tay là **Admin cấp tay**.
- **Sửa:** đổi tên / khối / mô tả. **Mã bị khóa** khi nhóm thuộc ma trận chuẩn, là nhóm agent, hoặc đang dùng ở bước duyệt / cấu hình (nhóm gợi ý chức vụ, nhóm nhận cảnh báo duyệt quá hạn).
- **Ngừng dùng:** nhóm chuyển sang khối "Nhóm cũ – không dùng", ẩn khỏi ô chọn nhóm, **giữ quyền + lịch sử**. Còn tài khoản → bắt buộc chọn **nhóm nhận** (tài khoản được chuyển sang, không ai hết nhóm). Bị chặn khi nhóm đang ở bước duyệt / cấu hình, hoặc là **nhóm duyệt duy nhất** của một loại yêu cầu (cấp quyền duyệt cho nhóm khác trước). **Dùng lại:** chọn khối đang dùng.
- **Xóa nhóm:** chỉ khi đủ 4 điều kiện – nhóm tạo tay (không thuộc ma trận chuẩn) · 0 tài khoản · không duyệt / không ở luồng duyệt · không agent nào soi; gõ lại mã nhóm để xác nhận, lịch sử giữ lại. Không đủ → hộp thoại nêu lý do (nhóm chuẩn: nút **Ngừng dùng thay thế**).
- **Đặt lại theo ma trận chuẩn:** đưa các ô lệch về đúng mức chuẩn (ô đúng chuẩn không đổi), ghi Lịch sử.

### 4.5 Trang nhóm – Quyền màn hình, Quyền duyệt, Tài khoản, Xem trước menu, So sánh, Lịch sử
Mục menu "Phân quyền" đã bỏ (link cũ `#/adm-permission?g=…` mở đúng trang nhóm; Cấu hình menu › Mở ma trận quyền lọc sẵn màn). Sửa quyền cần quyền **Sửa** màn Nhóm quyền; người chỉ có quyền Xem thấy mức dạng nhãn, không có nút.
Đầu trang: **‹ Danh sách** · nhãn kiểu · **‹ n / N ›** (theo bộ lọc của danh sách) · **Xem lại & lưu (n)** khi có thay đổi · ⋯ (Sửa · Sao chép · Đặt lại theo chuẩn · Ngừng dùng · Xóa · Xuất). Dải thông báo theo kiểu nhóm (cộng thêm dùng kèm nhóm nào · vai soi agent · admin cấp tay · lệch chuẩn n ô). Cột trái: thông tin nhóm.
1. **Quyền màn hình:** màn xếp theo nhóm menu (tab của một màn thụt dưới màn, nhãn **tab**); mỗi màn **5 nút mức liền nhau** – Không · Xem · Xem, in & xuất · Xem & sửa (thêm, sửa) · Toàn quyền (thêm cả xóa, nhập file); máy tính bảng dọc / điện thoại là ô chọn. Dòng đã đổi tô vàng; ô khác ma trận chuẩn có dòng **"chuẩn: …"**. Đầu mỗi nhóm menu: n / m có quyền + **Đặt cả nhóm…**. Lọc **Chỉ màn có quyền** · **Chỉ ô đã đổi / lệch chuẩn**. Quyền lẻ từ ma trận chuẩn (vd. thêm + sửa, không in) hiện ở mức gần nhất kèm dòng "gồm: …"; chọn lại đúng mức chuẩn sẽ ghi đúng các cờ chuẩn.
2. **Quyền duyệt** (tách khỏi bảng màn): mỗi loại yêu cầu một công tắc **Được duyệt** (= Truy cập + Sửa trên mục "Phê duyệt › …", D-31) + cột **nhóm duyệt khác**.
   - Đổi bao nhiêu cũng được (cả 2 tab) → **thanh chân** "n thay đổi chưa lưu · có hiệu lực ngay với n tài khoản" → **Xem lại & lưu** (bảng Trước / Sau) → **Lưu thay đổi**: lưu một lần, ghi lịch sử. Nhóm menu tự bật khi có màn được xem, tự tắt khi không còn màn nào. **Bỏ thay đổi** / rời trang / ‹ › sẽ hỏi lại.
3. **Tài khoản** (vai soi agent: **Agent dùng**): tên đăng nhập, người dùng, **nhóm khác**, trạng thái; **Mở** (trang tài khoản) + ⋯ **Chuyển sang nhóm khác** · **Khóa tài khoản** · **Bỏ khỏi nhóm này** (không bỏ được nhóm duy nhất – dùng Chuyển / Khóa). **Thêm tài khoản** (tìm, chọn nhiều); nhóm cộng thêm chỉ nhận người **đang ở nhóm gốc**; nhóm ngừng / nhóm agent không nhận tài khoản.
4. **Xem trước menu:** 2 cột **Đang dùng | Sau khi lưu** (màn mới gắn nhãn, báo số màn bị mất); nhóm cộng thêm = hợp với nhóm gốc.
5. **So sánh:** chọn nhóm khác → các màn có mức khác nhau (và số màn giống nhau).
6. **Lịch sử:** tạo / sửa nhóm, đổi quyền, đặt lại theo chuẩn, sao chép, ngừng / dùng lại (ai, lúc nào, Trước → Sau).

**Quyền Duyệt** không phải cột riêng: mỗi loại duyệt là một mục menu **"Phê duyệt › …"** (nhóm Phê duyệt). Cấp **Truy cập + Sửa** trên mục đó = được duyệt loại đó. Danh sách mục duyệt:

| Mục quyền | Duyệt gì |
|---|---|
| Phê duyệt › Hợp đồng (`crm-contract`) | Hợp đồng |
| Phê duyệt › Đơn đặt suất (`crm-order`) | Lệch suất > 30% và sửa / thêm đơn sau giờ chốt |
| Phê duyệt › Chính sách giá (`crm-price-policy`) | Duyệt phụ lục điều chỉnh giá trong hợp đồng (UI-6.4, D-83) |
| Phê duyệt › Công thức chế biến (`menu-recipe`) | Phiên bản công thức |
| Phê duyệt › Thực đơn tuần (`menu-menu`) | (có mục quyền) |
| Phê duyệt › Yêu cầu đổi món (`menu-change-request`) | Đổi món |
| Phê duyệt › Phiếu mua (`scm-pm`) | Phiếu mua – một cấp, duyệt cả phiếu / từng NCC × ngày giao (PM-1; MH-1.9 D-217 k: chỉ CEO). 4 mục cũ *Đề nghị mua cấp 1 / cấp 2*, *Đơn mua hàng (Giám đốc)* đã ẩn |
| Phê duyệt › Phiếu kiểm kê / (cấp 2 – Kế toán) | Kiểm kê lệch > 2% |
| Phê duyệt › Phiếu điều chỉnh tồn (`scm-adjustment`) | Điều chỉnh tồn tay |
| Phê duyệt › Kế hoạch sản xuất (`prod-plan`) | Nút **Duyệt** kế hoạch SX |
| Phê duyệt › Kiểm tra hàng nhập (`qc-inspection`) | (có mục quyền) |
| Phê duyệt › Đơn xin nghỉ / Đơn đổi ca | Nghỉ, đổi ca |
| Phê duyệt › Tất cả yêu cầu duyệt (`wf-inbox`) | Xem hộp duyệt |

Hai mục quyền vào bot cũ (`#/bot-van-hanh`, `#/bot-dieu-hanh`) đã ngừng (D-208): không hiện trên ma trận, giữ dòng cũ để tra cứu.

### 4.6 Cấu hình menu – `adm-objectmenu` (UI-6.53)
Màn có 3 tab: **Cây menu** (mặc định) · **Danh sách** (bảng cũ: tìm, lọc, sửa) · **Lịch sử thay đổi**.

**Tab Cây menu**
1. Cây 3 cấp: **nhóm** › **màn** › **tab của màn**. Các mục là tab / mục quyền của một màn (vd. 11 tab dưới *Trung tâm Agent*, 4 tab dưới *Bảng điều hành*, các mục *Phê duyệt › …*) có nhãn xanh **"Tab của màn · không lên menu"** – chỉ dùng để phân quyền, không bao giờ lên thanh menu. Mục đang tắt có nhãn xám **"Đang tắt"**.
2. Bấm **▸ / ▾** để mở / thu từng nhóm và từng màn có tab; **Mở hết** / **Thu gọn hết**. Trạng thái mở giữ trong phiên.
3. Ô **Tìm** gõ không dấu được (vd. `nhat ky`) – nhóm chứa kết quả tự mở. Chip lọc **Tất cả · Đang hiện · Đang tắt · Tab / mục quyền** kèm số mục.
4. Đổi thứ tự: **kéo tay nắm ⋮⋮** lên / xuống trong nhóm, hoặc thả lên một mục của nhóm khác (đặt trước / sau mục đó) hay thả vào dòng nhóm (xuống cuối nhóm). Trên máy tính bảng / bàn phím dùng nút **▲ ▼** (màn cảm ứng ẩn tay nắm ⋮⋮ vì không kéo thả được bằng ngón tay, nút ▲ ▼ to 44 px; chuyển mục sang nhóm khác bằng ô **Nhóm cha** ở khung bên phải – RESP-1.5). Tab chỉ đổi thứ tự trong màn cha; nhóm chỉ đổi thứ tự với nhóm.
5. Bấm một dòng → **khung chi tiết** bên phải (máy tính bảng / điện thoại: dưới cây): Tên hiển thị · Tên ngắn · **Thuộc nhóm** (chuyển nhóm cho màn) · **Biểu tượng** (chỉ nhóm – biểu tượng trên thanh menu; *Mặc định* = theo tên nhóm) · Vị trí · công tắc **Hiện trên thanh menu** (với tab: tắt = thu quyền tab, không phải ẩn tab) · Đường dẫn (chỉ đọc) + **Mở màn** · số **nhóm quyền đang được xem** (bấm tên nhóm hoặc **Mở ma trận quyền ›** để mở trang phân quyền của nhóm, lọc sẵn theo mục) · **Xem trước nhóm trên thanh menu** (đúng thứ tự, bỏ mục tắt / tab).
6. **Mọi thao tác chỉ là bản nháp**: thanh vàng **"N thay đổi chưa lưu"** ghi từng thay đổi bằng lời (*Chuyển … sang nhóm …*, *Đổi thứ tự …*, *Đổi tên …*, *Tắt …*). **Hoàn tác** = bỏ hết; **Lưu thay đổi** = lưu tất cả **một lần** – lỗi thì **không lưu mục nào** và báo lý do. Rời màn khi còn thay đổi → hệ thống hỏi xác nhận.
7. Lưu xong: thanh menu của chính bạn cập nhật ngay; người khác thấy từ lần mở trang sau.
- Kéo một mục chỉ đổi số thứ tự của **chính mục đó** (các mục khác giữ nguyên); ▲ ▼ đổi chỗ 2 mục (2 mục đổi).
- Không có quyền **Sửa** màn này → cây chỉ xem (không tay nắm, không ▲ ▼, không nút Lưu).
- Đường dẫn (MetaLink) không đổi ở màn này (gắn với quyền).
- Lỗi: *Menu chỉ có 2 cấp…*, *Mục menu đang có mục con nên phải là mục cấp 1*, *"…" là nhóm menu cấp 1 – không đặt vào nhóm khác được*, *Tên hiển thị không được để trống*.

**Tab Lịch sử thay đổi**: chọn **Từ ngày – Đến ngày** (mặc định 30 ngày gần nhất) → **Xem**: mỗi dòng = một mục đã đổi – lúc nào, ai đổi, mục nào, trường nào *cũ → mới* (Tên hiển thị, Tên ngắn, Nhóm, Thứ tự, Biểu tượng, Hiện trên menu). Tối đa 500 lần đổi gần nhất.

### 4.6b Nhóm "Danh mục hệ thống" (UI-6.40)
Các danh mục ít thay đổi gom vào một nhóm menu ngay trên **Quản trị hệ thống** (mã màn, link cũ và quyền từng mục giữ nguyên; nhóm chỉ hiện khi bạn được xem ít nhất một mục):
- **Tổ chức:** Công ty & đơn vị · Chức vụ · Ca làm việc. **Mua hàng & kho:** Đơn vị tính · Kho & vị trí. **Sản xuất:** Dây chuyền & bàn nấu. **Giao hàng:** Xe giao hàng. **Dùng chung:** Danh mục dùng chung · Địa giới hành chính · Danh mục chỉ số.
- **Tổng quan danh mục** (mục đầu nhóm): mỗi danh mục bạn được xem một thẻ – số bản ghi đang dùng, lần sửa gần nhất (ngày, người) và **cảnh báo thiếu dữ liệu** màu đỏ (bấm mở đúng màn): đơn vị chưa có trưởng, nhân viên chưa gắn đơn vị, chức vụ chưa có nhóm quyền gợi ý, tổ chưa có số người tối thiểu cho ca, nguyên liệu dùng đơn vị chưa có quy đổi, khu bảo quản chưa có ngưỡng nhiệt độ, nhóm món chưa gán dây chuyền, xe đang hoạt động chưa có tải trọng. Cảnh báo chưa tính được thì không hiện.

### 4.6c Chuẩn bị dữ liệu trước khi chạy thật (UI-6.49)
Trang **Danh mục hệ thống** (bấm tên nhóm trên menu) → nút **Xuất danh sách cần bổ sung** → tệp Excel: sheet **Tổng hợp** (loại · số dòng · người bổ sung · màn) + mỗi loại một sheet (chỉ loại thuộc màn bạn được xem). **Hệ thống không tự sửa** – người phụ trách bổ sung trên màn tương ứng rồi xuất lại tới khi các sheet trống.

| Sheet | Người bổ sung | Làm ở đâu |
|---|---|---|
| Đơn vị chưa có trưởng | Nhân sự | Công ty & đơn vị → chọn đơn vị → Trưởng đơn vị |
| Nhân viên chưa gắn đơn vị | Nhân sự | Nhân viên → Sửa → Đơn vị |
| Số điện thoại trùng | Nhân sự | Nhân viên → sửa đúng số của từng người |
| Tổ chưa có định biên ca | Nhân sự (IT nhập cấu hình) | Số người tối thiểu mỗi ca (`BusinessRules:Hr:ShiftMinStaff`) |
| Nhóm quyền ngoài chuẩn | IT | Nhóm quyền → chuyển tài khoản sang nhóm chuẩn → Ngừng dùng nhóm (hoặc chọn khối) |
| Nhóm món chưa gán dây chuyền | Bếp trưởng | Dây chuyền & bàn nấu → gán nhóm món |
| Món / Nguyên liệu chưa phân nhóm | Bếp trưởng / Mua hàng | Món ăn, Nguyên liệu → cột trái nhóm |
- **Danh sách danh mục (DMTC-4.11 – 4.25, 10/12/2026):** mọi danh mục nhỏ (Loại hộp / khay · Đơn vị tính · Kho & vị trí · Dây chuyền & bàn nấu · Chức vụ · Ca làm việc · Xe giao hàng · Địa giới hành chính · Danh mục chỉ số · Kho tài liệu · Kênh nhắn tin · Bot · Liên kết tài khoản chat · Job tự động · Danh mục dùng chung) cùng một khuôn: ô tìm + nút lọc thả xuống (chọn nhiều, có số đếm) + thẻ lọc ✕ ở trên bảng; chân bảng "1–20 / N" + chọn số dòng 10 / 20 / 50 / 100. Danh mục có trạng thái có tab **Tất cả · Đang hoạt động · Ngừng hoạt động** (Loại hộp / khay thêm tab **Chưa đặt phí**); danh mục không có trạng thái (Địa giới, Kho tài liệu, Danh mục dùng chung) không có tab. Lọc theo cột tham chiếu (vd Tài xế mặc định, Kênh nhắn tin) và cột loại (Loại kho…) chỉ hiện khi có ít nhất 2 giá trị. Mọi nút cũ giữ nguyên (Sơ đồ kho, Thử quy đổi, Đơn vị gốc / đóng gói, QR chấm công, Liên kết tay, Tải tệp lên, Chạy ngay…). **Danh mục dùng chung** nay là một bảng mọi giá trị, lọc **Danh mục** để xem từng danh mục.

### 4.7 Công ty & đơn vị – `adm-orgunit` (UI-6.41 – gộp Công ty + Sơ đồ tổ chức; ORG-LOC-1 / D-159 – tách 3 tab)
Mục "Công ty" đã gộp vào đây (link cũ mở màn này, chọn sẵn công ty). Đầu màn là **dải công ty** (chữ viết tắt, tên, MST, trạng thái; nhiều công ty thì có ô chọn công ty). Dưới là **3 tab**: **Thông tin công ty · Cơ cấu tổ chức (số đơn vị) · Địa điểm chấm công (số điểm)**. Link `adm-orgunit?tab=info|org|loc` mở thẳng tab.

**Tab Thông tin công ty** (sửa theo quyền của mục Công ty):
- **Hồ sơ pháp nhân:** Tên đầy đủ · Mã · Mã số thuế · Địa chỉ đăng ký · Điện thoại · Email · Ghi chú – nút **Sửa** (tên, mã số thuế 10 / 13 số, địa chỉ, điện thoại, email, ghi chú; **không xóa công ty**). Các thông tin này **in ở đầu mọi phiếu in, hóa đơn và tệp Excel**.
- **Xem trước đầu phiếu in:** đúng mẫu đầu Phiếu xuất kho đang in (tên, địa chỉ, điện thoại, MST). Thiếu địa chỉ / MST → dòng đỏ **Còn thiếu …** – bổ sung trước khi in chứng từ thật.
- **Tóm tắt:** số đơn vị · số nhân viên (bấm → tab Cơ cấu) · số điểm chấm công, số điểm **chưa có vị trí** (bấm → tab Địa điểm).

**Tab Cơ cấu tổ chức** (bộ máy – không có thông tin pháp nhân):
- **Đầu tab:** ô **Tìm đơn vị** (mở nhánh chứa kết quả) · **Thêm đơn vị**. 4 thẻ: Đơn vị đang hoạt động (số công ty · bếp · tổ / phòng) · Nhân viên (đã gắn đơn vị) · **Chưa có trưởng đơn vị** (bấm để lọc cây) · **Nhân viên chưa gắn đơn vị** (bấm mở màn Nhân viên).
- **Cây bên trái:** gốc là **công ty** (công ty chỉ có 1 đơn vị gốc cùng tên thì hiện 1 dòng), dưới là ban / khối / bếp / phòng / tổ; mỗi nút có biểu tượng theo loại, nhãn đỏ **chưa có trưởng**, số nhân viên (gồm đơn vị con). Bấm dòng công ty → sang tab Thông tin công ty. Điện thoại: cây trên, chi tiết dưới.
- **Chọn đơn vị:** đường dẫn cha, tên + **loại** (tiếng Việt: Công ty con · Ban điều hành · Khối · Chi nhánh · Bếp · Phòng ban · Tổ · Kho) + trạng thái; Mã · **Trưởng đơn vị** (chưa có → **chọn ngay**) · Nhân viên · Kho · **Điểm chấm công** của đơn vị (bấm → tab Địa điểm; chưa có → **＋ Thêm**). Nút **＋ Đơn vị con · Sửa · Chuyển sang đơn vị khác** (chuyển sang công ty khác thì cả nhánh đổi công ty; không chuyển vào chính nhánh con) **· Ngừng hoạt động / Hoạt động lại** (chặn khi còn nhân viên đang làm hoặc đơn vị con đang hoạt động; hoạt động lại khi đơn vị cha đang hoạt động). Tab **Nhân viên** (gồm đơn vị con; bấm mở hồ sơ) · **Đơn vị con** · **Kho** · **Lịch sử**.
- **Thêm / Sửa đơn vị:** **Thuộc\*** (điền sẵn nút đang chọn) · Tên\* · Mã\* (chữ hoa không dấu; khóa khi đã dùng) · **Loại\*** · Trưởng đơn vị (chỉ nhân viên đang làm) · Điện thoại · Địa chỉ · Ghi chú. Công ty lấy theo đơn vị cha.
- Trưởng đơn vị nhận thông báo nhắc lịch ca tuần sau và báo người chưa vào ca – đơn vị chưa có trưởng sẽ không ai nhận.
- Đơn vị loại **Chi nhánh** xuất hiện trong hộp **Đơn vị làm việc** ở đầu trang.

**Tab Địa điểm chấm công** (quyền theo màn Dây chuyền & bàn nấu: Xem = xem bảng, Sửa = thêm / đặt vị trí / in QR – như ATT-QR-1):
- Chỉ gồm **điểm chấm công** (cổng bếp, cổng kho…). **Bàn nấu** của màn Dây chuyền bếp là thứ khác – không dùng để chấm công, không hiện ở đây.
- **Bảng điểm:** Điểm (tên + mã) · Đơn vị · Vị trí (**Đã đặt** + **Xem bản đồ** mở Google Maps / **Chưa có vị trí**) · Bán kính · Lần in QR · nút **Đặt vị trí / Sửa vị trí · In QR** (mờ khi chưa có vị trí) **· Sửa**.
- **＋ Thêm điểm:** Tên\* (vd "Cổng bếp Mỹ Đình") · Đơn vị · Trạng thái · Ghi chú. **Mã tự sinh** CC-001, CC-002… và **không sửa được** sau khi tạo (mã in trên tờ QR). Lưu xong mở luôn hộp **Đặt vị trí**.
- **Đặt vị trí** – cách làm chi tiết ở HDSD Nhân sự mục 4.3b. Bán kính 20 – 1.000 m.
- **In QR (n điểm)** ở đầu tab in một lần mọi điểm đã có vị trí đang hoạt động. Trong **Sửa** có **Sao chép link** và **In lại mã mới** (tờ cũ hết hiệu lực ngay).
- **Sơ đồ bán kính** (bên phải): vẽ minh họa vòng bán kính của điểm đang chọn và các điểm trong 3 km quanh đó (không phải bản đồ thật). Nhiều điểm trùng vị trí gộp thành 1 vòng, ghi "(+n)". Chọn dòng khác để xem khu khác.

### 4.8 Kho tài liệu – `adm-document`
1. **Tải tệp lên** → chọn tệp (pdf, jpg, jpeg, png, xlsx, docx; tối đa 20 MB).
2. Nút tải xuống trên mỗi dòng.
- Lỗi: *Chỉ nhận tệp …*, *Tệp vượt quá 20 MB*, *Nội dung tệp không khớp đuôi*, *Tệp không còn trên máy chủ – báo quản trị kiểm tra thư mục DocumentStorage:RootPath*.

### 4.8b Nhập dữ liệu gốc – `sys-import`
Dùng khi đưa dữ liệu thật vào hệ thống lần đầu, bằng **một bộ mẫu Excel 23 bảng**. Menu **Quản trị hệ thống → Nhập dữ liệu gốc**. Người có quyền **Nhập** ở màn nào thì thấy và nạp được bảng của màn đó. Nhãn cạnh tiêu đề cho biết đang ở **Hệ thống chạy thật** hay **Bản thử**.

| Đợt | Nội dung | Duyệt |
|---|---|---|
| 1 | Đơn vị, chức vụ, đơn vị tính, nhóm nguyên liệu, nhà cung cấp | Không |
| 2 | Nhân viên, xe, quy cách, kho, khu, dây chuyền, nguyên liệu, nhóm món | Không |
| 3 | Bảng giá, món, công thức, khách hàng, liên hệ, điểm giao, hợp đồng, giá suất | Có |
| 4 | Tồn kho đầu kỳ, khay hộp đầu kỳ | Có |

1. Bấm **Tải bộ mẫu**, điền dữ liệu, xóa dòng ví dụ. Mỗi lần chỉ nạp bảng của một đợt, theo thứ tự 1 → 4.
2. Bấm **Tải tệp lên** → chọn hoặc thả tệp `.xlsx`. Bước này chỉ kiểm tra, chưa ghi gì.
3. Tab **Lỗi phải sửa**: sửa trong Excel theo cột *Cách sửa* rồi bấm **Tải tệp đã sửa**. Còn một lỗi thì cả đợt chưa nạp được.
4. Tab **Cần xác nhận**: số khác thường. Đúng thực tế thì ghi lý do rồi bấm **Giữ số này**; sai thì sửa trong Excel.
5. Đợt 1, 2: bấm **Nạp**. Đợt 3, 4: bấm **Gửi duyệt**. Người duyệt phải **khác** người tải tệp; mở **Phê duyệt → Mở để duyệt**, xem từng số khác thường rồi **Duyệt và nạp** hoặc **Trả lại**.
6. Trước khi nạp phải sao lưu cơ sở dữ liệu và đánh dấu vào ô xác nhận. Giữ màn hình mở tới khi có kết quả. Một dòng lỗi thì cả đợt không ghi.
7. Tab **Đối chiếu**: 8 mục phải **Đạt** hết trước khi mở cho người dùng. Bấm **Nhập số kế toán** để so giá trị tồn đầu kỳ. Tab **Lịch sử nạp**: xem lại từng lần và tải lại tệp đã nạp.

- Hiện *Đã tắt nạp lần đầu*: quản trị máy chủ chưa bật chức năng này.
- Nhập Excel nhân viên vẫn ở màn **Nhân viên**; điểm giao và liên hệ của một khách ở **trang khách hàng**; dữ liệu máy chấm công ở màn **Chấm công** → **Nhập máy chấm công** (cần quyền Nhập ở màn đó).

### 4.8c Danh mục chọn sẵn (loại suất, loại kho, loại khay…)
Các trường dưới đây **chỉ chọn trong danh sách**, không gõ chữ tự do – trên mọi form, khi nhập Excel và khi gọi API:

| Danh mục | Dùng ở | Giá trị |
|---|---|---|
| Loại suất | Hợp đồng, dự báo, thực đơn, đơn đặt suất, chính sách giá | Sáng · Trưa · Tối · Đêm |
| Loại kho | Kho | Nguyên liệu · Thành phẩm · Bao bì · Kho lạnh · Kho bảo quản |
| Kiểu bảo quản | Nguyên liệu | Nhiệt độ thường · Mát · Đông lạnh · Khô |
| Loại nhà cung cấp | Nhà cung cấp | Thịt · Rau củ · Hàng khô · Bao bì · Khác |
| Loại khay / hộp | Kết quả đóng gói, thu hồi khay, sổ bao bì | Khay inox · Hộp giữ nhiệt · Thùng giữ nhiệt |
| Kênh tiếp nhận / Phân loại | Phản ánh khách hàng | Điện thoại · Zalo · Email · Trực tiếp · Biên bản giao nhận / Chất lượng món · Thiếu suất · Giao trễ · Vệ sinh – ATTP · Bao bì · Thái độ phục vụ · Khác |
| Loại hủy, loại đo nhiệt độ, loại nghỉ, hình thức chấm công, loại phát sinh bao bì | Màn tương ứng | Theo danh sách trên màn hình |

- Thêm / đổi giá trị: **bộ phận IT** sửa mục `ReferenceLists` trong cấu hình máy chủ (`appsettings.json`) rồi khởi động lại – không cần sửa phần mềm. Nhập Excel / API nhận cả **mã** lẫn **tên** (vd. "Kho lạnh" = COLD), lưu mã.
- Bản ghi cũ có giá trị ngoài danh sách: ô chọn hiện "(giá trị cũ)"; vẫn sửa được các trường khác, chỉ không đổi sang giá trị lạ mới. IT chuẩn hóa một lần bằng script `DB/scripts/REF1_normalize_catalog_codes.sql` (chạy thử trước, sau khi sao lưu).
- Lỗi: *Loại kho «…» không có trong danh mục (RAW – Nguyên liệu, …)* → chọn lại trong danh sách.

### 4.9 Xung đột dữ liệu – `adm-merge-conflict`
1. Dòng chưa xử lý có nút **Xử lý** → nhập **Cách xử lý** (bắt buộc, ≤ 1000 ký tự) → **Đã xử lý**.
2. Sau khi lưu không sửa lại được. Lỗi: *Xung đột này đã được xử lý*.

### 4.10 Nhật ký – `adm-audit`, `adm-access-log`
Chỉ xem / lọc / xuất. Audit log ghi mọi thêm / sửa / xóa; tab **Lịch sử xử lý** của từng chứng từ đọc từ đây.

## 5. Trạng thái

| Đối tượng | Trạng thái |
|---|---|
| Tài khoản | Đang hoạt động / Bị khóa (nút Khóa / Mở khóa) |
| Liên kết chat (Zalo) | Hoạt động / Thu hồi / Bị chặn (người dùng chặn kênh) |
| Mục menu | Đang bật / Đang tắt |

## 6. Lỗi / cảnh báo thường gặp

| Thông báo | Cách xử lý |
|---|---|
| UserName … đã tồn tại | Chọn tên đăng nhập khác |
| Tên đăng nhập chỉ gồm chữ thường không dấu… | Sửa tên đăng nhập |
| Hồ sơ này đã có tài khoản đăng nhập (…) | Mỗi hồ sơ 1 tài khoản – dùng tài khoản cũ |
| Không tìm thấy nhóm người dùng | Nhóm đã xóa – tải lại trang |
| Đường dẫn … đã tồn tại | MetaLink menu trùng – sửa đường dẫn |
| Người dùng báo "không có quyền truy cập màn hình này" | Nhóm quyền › trang nhóm của họ › Quyền màn hình: chọn mức **Xem** cho màn đó → Xem lại & lưu; người dùng tải lại trang |
| Người dùng có quyền mà nút vẫn mờ | Thiếu quyền Thêm / Sửa / Xuất của màn đó |
| Người dùng không duyệt được | Cấp mục **Phê duyệt › …** đúng loại (Truy cập + Sửa) |
| … «…» không có trong danh mục (…) | Giá trị phải chọn trong danh sách – xem 4.8c; cần giá trị mới → IT bổ sung danh mục |

## 7. Trên điện thoại (bot Telegram đã ngừng từ 21/12/2026 – D-208)

- Tình trạng hệ thống: **Job tự động** (`adm-job`) – job lỗi; **Kênh tin nhắn** (`int-outbound`) – tin gửi lỗi.
- Cảnh báo 🔴 job lỗi, 🔴 tin gửi thất bại nhiều lần: nhận qua thông báo web (`00_CHUNG.md` mục **Thông báo sau khi bỏ bot**).
- Gỡ liên kết kênh chat (Zalo) của một tài khoản: **Kênh tin nhắn › tab Liên kết chat** → mở dòng → **Gỡ liên kết** (chỉ quản trị).

## Thử quy đổi đơn vị (FE-2, 28/11/2026) – `scm-uom`

Kiểm nhanh một quy đổi trước khi dùng trong công thức / phiếu nhập.

1. **Mở Thử quy đổi** – Danh mục & tài liệu › Đơn vị tính → nút **Thử quy đổi** trên đầu màn. {target: uom-try}
2. **Nhập số lượng, chọn Từ đơn vị / Sang đơn vị** → bấm **Quy đổi**.
3. **Đọc kết quả** – theo quy đổi đang hiệu lực (vd 1 kg = 1.000 g; thùng 10 kg → kg). Chưa có quy đổi giữa 2 đơn vị → báo "Chưa có quy đổi" – thêm quy đổi ở cột trái của màn. {target: uom-list}

## Tab của một màn trong phân quyền (MENU-TAB, 28/11/2026)

- Một số mục quyền là **tab của một màn**, không phải menu: **Trung tâm Agent** (Giao việc, Luồng liên phòng, Lịch chạy, Nhật ký agent, Sử dụng & chi phí) và **Bảng điều hành** (Chỉ số kinh doanh, Giá vốn & lãi gộp, Kết quả kinh doanh).
- Ở **Nhóm quyền › Phân quyền**, **Xem trước menu**, **Ma trận phân quyền**, **Cây menu**: các mục này hiện **lồng ngay dưới màn cha** với nhãn **tab**, không lên thanh menu và không tính vào số màn. Vẫn cấp quyền riêng từng tab (vd tab Sử dụng & chi phí chỉ CEO / COO / IT).
- Tìm kiếm trên đầu trang hiện dạng "Trung tâm Agent › Sử dụng & chi phí".
