---
screens: [hr-my, prod-line, ai-tasks, adm-employee, hr-shift-assign, hr-attendance, hr-leave, adm-orgunit, adm-position, hr-shift, knowledge, knowledge?folder=70, knowledge?folder=80, knowledge?folder=99, knowledge?folder=15, knowledge?folder=70-hs, knowledge?folder=80-hdsd, int-identity]
roles: [FIN-HR]
updated: 2026-12-04
---
# 11 – Nhân sự: phân ca, chấm công, nghỉ phép, đổi ca

## 1. Bạn là ai

- Nhóm quyền: **FIN-HR** (3.2 Nhân sự – trưởng phòng / chuyên viên). Nhóm này có quyền sửa mọi màn `hr-*`, `wf-*` và được cấp **quyền duyệt **Đơn xin nghỉ**, **Đơn đổi ca** (D-79) – duyệt ở màn **Phê duyệt** (sidebar, D-81) hoặc ngay trên `hr-leave` / `hr-swap`.
- Mọi nhân viên có tài khoản web tự chấm công và lập đơn nghỉ / đổi ca ở màn **Việc của tôi** (`hr-my`, không cần quyền màn nào – xem 6.2). Đơn **đang chờ duyệt** của chính mình có nút **Hủy đơn** ngay trong danh sách đơn nghỉ / đổi ca ở màn này (ghi lý do → Hủy đơn; RESP-1.4) – không cần quyền màn Nghỉ & đổi ca.
- Bot: **Vận hành** (👥 Nhân sự: Ai chưa vào ca, chấm hộ; 👤 Cá nhân: chấm công, lịch ca, xin nghỉ, đổi ca). Trưởng phòng NS được cấp thêm bot **Điều hành**.

## 2. Màn hình được dùng

<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->
Quyền theo ma trận D-79 (đủ 20 nhóm: `docs/claude/MENU5_MATRIX.md`).

| Menu › Mục | screen-id | FIN-HR |
|---|---|---|
| Trang chủ › Trang chủ | `home` | X |
| Trang chủ › Giao việc | `wf-task` | X + Thêm |
| Phê duyệt › Nghỉ & đổi ca | `wf-inbox?type=hr-leave` | Duyệt |
| Phê duyệt › Lệnh của agent | `wf-inbox?type=ai-agent-cmd` | Duyệt |
| Phê duyệt › Duyệt SOP | `wf-inbox?type=kb-sop` | Duyệt |
| Điều hành › Giao việc | `ai-tasks` | S |
| Điều hành › Dùng bot Trợ lý | `ai-bot-tro-ly` | X |
| Nhân sự › Nhân viên | `adm-employee` | S (IX) |
| Nhân sự › Phân ca | `hr-shift-assign` | S (IX) |
| Nhân sự › Chấm công | `hr-attendance` | S (IX) |
| Nhân sự › Nghỉ & đổi ca | `hr-leave` | S (IX) |
| Danh mục hệ thống › Danh mục | `sys-catalog` | X |
| Danh mục hệ thống › Công ty & đơn vị | `adm-orgunit` | X |
| Danh mục hệ thống › Chức vụ | `adm-position` | Q |
| Danh mục hệ thống › Ca làm việc | `hr-shift` | Q |
| Tài liệu & Tri thức › Kho tri thức | `knowledge` | X |
| Tài liệu & Tri thức › Hướng dẫn sử dụng | `user-guide` | X |
| Tài liệu & Tri thức › 70 Nhân sự | `knowledge?folder=70` | S |
| Tài liệu & Tri thức › 80 Đào tạo | `knowledge?folder=80` | X |
| Tài liệu & Tri thức › 99 Mẫu | `knowledge?folder=99` | X |
| Tài liệu & Tri thức › 15 Họp & giao ban | `knowledge?folder=15` | S (IX) |
| Tài liệu & Tri thức › 70 › Hồ sơ cá nhân | `knowledge?folder=70-hs` | S (IX) |
| Tài liệu & Tri thức › 80 › Hướng dẫn sử dụng | `knowledge?folder=80-hdsd` | X |
| Quản trị hệ thống › Liên kết tài khoản chat (tab của Tin nhắn & bot, không lên menu) | `int-identity` | X |
<!-- MENU5:END -->

## 3. Việc trong tuần / ngày

| Khi nào | Việc | Màn |
|---|---|---|
| Cuối tuần trước | Phân ca tuần tới (hàng loạt + chỉnh từng ô), **Xác nhận lịch** | `hr-shift-assign` |
| 07:00 hằng ngày | Bot gửi thẻ ngày; 15′ trước ca gửi **Thẻ ca** cho từng người | bot |
| Đầu ca | Theo dõi **Ai chưa vào ca**, chấm hộ khi có lý do | bot `/chuavao` / `hr-attendance` |
| 08:00 | Hệ thống tự **chốt vắng** các ca hôm qua không vào ca | tự động |
| Khi có đơn | Duyệt đơn nghỉ / đổi ca; phân người thay khi thiếu | `wf-inbox`, `hr-shift-assign` |
| 16:00 | Bot nhắc bàn giao cho người nghỉ ngày mai | bot |
| Cuối kỳ | Xem **Bảng công** (≤ 62 ngày), chi tiết từng người | `hr-attendance` |

## 4. Thao tác từng bước

### 4.0a Danh sách Nhân viên – `adm-employee` (UI-6.36; khuôn danh sách gọn DMTC-4.3, 10/12/2026)
- Nút đầu màn: **Đối chiếu tài khoản · n** (chỉ khi còn nhân viên chưa gắn tài khoản / hồ sơ người) · **Nhập từ Excel** (tải file mẫu → điền → nạp; dòng lỗi như thiếu họ tên, SĐT sai / trùng người đang làm được bỏ qua và liệt kê) · **Thêm nhân viên**.
- **Tab có số đếm:** **Tất cả · Chưa có tài khoản** (gồm người đang chờ IT duyệt) **· Chưa liên kết bot · Mới vào (≤ 30 ngày)** – 3 tab việc chỉ đếm người **Đang làm việc**.
- **Lọc (nút thả xuống, chọn nhiều, có số):** **Trạng thái** (mặc định **Đang làm việc** – bấm ✕ trên thẻ lọc để xem cả Tạm nghỉ / Đã nghỉ việc) · **Đơn vị** (gõ để tìm; chọn đơn vị cha gồm cả đơn vị con) · **Chức vụ** · **Tài khoản** (Chưa có / Chờ IT duyệt / Đã có / Đã khóa). Ô tìm: tên, mã, số điện thoại, tên đăng nhập. Quay lại từ hồ sơ giữ nguyên tab / lọc / trang; hồ sơ có ‹ n / N › theo danh sách đang lọc.
- (Chip tài khoản cũ của UI-6.55 nay là nút lọc **Tài khoản**.)
- **Cột:** Mã · Họ tên (SĐT) · Chức vụ · Đơn vị · **Tài khoản** (Có / Chờ IT duyệt / Chưa có / Đã khóa + tên đăng nhập + nút) · Trạng thái (người đã hẹn nghỉ: "Nghỉ từ dd/MM") · **Bot** · Ngày vào làm. Bấm dòng → hồ sơ nhân viên.
- **Nút trong ô Tài khoản** theo quyền:
  - Người có quyền cấp tài khoản (IT / quản trị) thấy **Tạo tài khoản** – mở hộp tạo đã điền sẵn nhân viên, tên đăng nhập gợi ý (Phạm Văn Ngọc → `ngocpv`, trùng → `ngocpv1`) và nhóm theo chức vụ. Cách dùng hộp: xem 01_QUAN_TRI mục 4.1.
  - Nhân sự thấy **Yêu cầu cấp tài khoản** – cùng hộp; yêu cầu gửi IT kèm tên gợi ý + nhóm, IT sửa được trước khi duyệt.
  - Người đã có tài khoản → **Xem tài khoản ›** (trang chi tiết tài khoản).
- **Chọn nhiều** (ô đầu dòng; ô trên tiêu đề = chọn cả trang, rồi **Chọn cả N người đang lọc**): thanh **Đã chọn n người** hiện trên bảng, kèm **Bỏ chọn**; chọn giữ khi đổi tab / lọc / trang.
  - IT / quản trị → **Tạo tài khoản cho n người** (chỉ tính người chưa có tài khoản): bảng điền sẵn tên gợi ý (không trùng giữa các dòng) + nhóm theo chức vụ, sửa từng dòng; dòng sai / trùng báo đỏ, có dòng lỗi thì **không tạo người nào**.
    - Tạo xong hiện danh sách tên đăng nhập + mật khẩu tạm **một lần** (người chưa liên kết bot), tải được CSV để phát. Cần nhiều nhóm cho một người → tạo xong dùng **Đổi nhóm quyền** ở màn Tài khoản.
  - Nhân sự → **Đề nghị cấp tài khoản** (mỗi người một yêu cầu, tên + nhóm gợi ý; bỏ qua người đã có / đang chờ).
  - Ai có quyền sửa nhân viên đều có: Tạo mã liên kết bot · Xuất Excel.
- Màn **Đối chiếu tài khoản** (nút đầu màn) có tab quay về **Danh sách**.

### 4.0c Thêm / sửa nhân viên (UI-6.36)
- **Thông tin cá nhân:** Họ tên\* · **Điện thoại\*** – gõ xong hệ thống kiểm ngay: sai định dạng (10 số, bắt đầu 0) hoặc **trùng người đang làm** ("Số này đang dùng cho … (mã)…") → nút Lưu khóa · Giới tính (Nam / Nữ / Khác) · Ngày sinh · Email · Địa chỉ.
- **Công việc:** Đơn vị\* (gõ để tìm, cây cha → con) · Chức vụ\* · Ngày vào làm\* (mặc định hôm nay). Không có ô Mã (hệ thống cấp), Trạng thái, Công ty (lấy theo đơn vị).
- **Tài khoản & bot** (chỉ khi thêm): tích **Cấp tài khoản web** → hiện nhóm quyền gợi ý theo chức vụ (IT đổi được khi duyệt); **Tạo mã liên kết bot** (mặc định tích) → lưu xong hiện mã / QR.
- **Lưu & mở hồ sơ** → mở hồ sơ người mới. **Sửa** (hồ sơ) dùng cùng form, không có nhóm Tài khoản & bot; đổi trạng thái chỉ bằng nút trên hồ sơ.

### 4.0 Nhân viên – `adm-employee` › bấm dòng nhân viên
Mở **hồ sơ nhân viên** cả trang (← về danh sách). Ai xem được danh sách nhân viên thì mở được hồ sơ; **ngày sinh, giới tính, địa chỉ** chỉ hiện với người có quyền **Sửa** hồ sơ nhân viên (NS, quản trị) – máy chủ không gửi các trường này cho người khác.
- **Việc cần làm cho người mới** (UI-6.36 – vào làm ≤ 30 ngày, tự ẩn khi xong hết): Đề nghị cấp tài khoản (xong khi đã có tài khoản / đang chờ IT) · Liên kết bot (**Tạo mã + QR**) · Phân ca tuần này (**Phân ca**) · Giấy khám sức khỏe (**Tải lên** – lưu ở tab Tài liệu, loại "Giấy khám sức khỏe").
- **Phần đầu:** họ tên, mã, chức danh, đơn vị, ngày vào làm + thâm niên, trạng thái, nhãn **Đã / Chưa liên kết bot**, SĐT, email. Nút **Sửa**, **Phân ca** (mở màn phân ca), **Chấm công hộ** (chọn sẵn nhân viên), ⋯ **Tạo mã liên kết bot** (hạn 72 giờ), **Tạo đơn nghỉ thay**, **In hồ sơ**, **Cho nghỉ việc** – nút hiện theo quyền.
- **4 thẻ chỉ số:** Ca tháng này (giờ công) · Đúng giờ (tháng) · Ngày nghỉ năm nay (số đơn chờ duyệt) · Vắng / muộn (tháng) – cùng cách tính với **Bảng công**.
- **Tab Tổng quan (UI-2R, D-69):** hai cột – **trái 1/3 "Thông tin nhân viên"**: chức danh + đơn vị · điện thoại · email · ngày vào làm + thâm niên · ca thường làm (ca được phân nhiều nhất 30 ngày qua) · liên kết bot + tài khoản web; nhóm **Cá nhân** (ngày sinh, giới tính, địa chỉ – biểu tượng khóa; **chỉ hiện với người có quyền Sửa hồ sơ nhân viên**, máy chủ không trả cho người khác), **Công việc** (chức danh, đơn vị, nhóm quyền, ngày vào làm), **Giấy tờ** (giấy khám sức khỏe, hợp đồng lao động – lưu ở tab Tài liệu), **Hệ thống**. **Phải 2/3**: **Cần chú ý** (ca hôm nay đã tới giờ mà chưa vào ca, ≥ 2 lần chấm ngoài bán kính trong 7 ngày, đơn chờ duyệt, chưa liên kết bot, thiếu SĐT) → **Ca 7 ngày tới** (ngày nghỉ tô cam, ✓ đã vào ca, dòng "Hôm nay"; nút Phân ca) cạnh **Nghỉ phép và đơn từ** (đơn chờ duyệt lên đầu, đơn gần đây, số ngày đã nghỉ năm nay theo loại) → **Giờ công 30 ngày** → **Chấm công gần đây** (ngày, ca, vào – ra, hình thức, kết quả Hợp lệ / Muộn / Về sớm / Ngoài bán kính; Xem bảng công). Tạo mã liên kết bot: menu ⋯ ở phần đầu hoặc tab Tài khoản và bot.
  - **Khối thông tin bên trái (UI-2R, dùng chung 3 màn chi tiết):** 6 dòng chính luôn hiện (điện thoại / email bấm để gọi / gửi thư); bên dưới là các **nhóm gập** – bấm tiêu đề nhóm (hoặc Tab + Enter) để mở / gập, dòng xám dưới tiêu đề là tóm tắt; trình duyệt **nhớ nhóm đang mở** cho lần sau. Ô trống không hiện; nhóm chưa có gì ghi "Chưa có thông tin · Bổ sung" (bấm Bổ sung = Sửa, chỉ khi có quyền sửa). Nút sao chép cạnh MST / CCCD. Màn rộng: khối này đứng yên khi cuộn; màn < 1200px: xếp trên cùng.
- **Các tab khác** (theo quyền xem màn `hr-*`): **Lịch ca** (lưới tuần, ‹ › đổi tuần, bấm ngày mở màn phân ca) · **Chấm công** (lọc từ – đến) · **Nghỉ phép** (tổng ngày nghỉ năm theo loại; bấm đơn → tab **Xử lý đơn**: Duyệt / Từ chối / Hủy theo quyền; nút **Tạo đơn nghỉ thay**) · **Đổi ca** (đơn nhân viên đề nghị hoặc được nhận ca) · **Công việc** (chuyến xe, mẻ… gắn nhân viên) · **Tài khoản và bot** · **Tài liệu** · **Lịch sử**.
- **Tab Tài khoản và bot (HR-ACC-1, D-82):** trạng thái tài khoản **Chưa có / Đang chờ IT duyệt / Hoạt động / Đã khóa**, tên đăng nhập, nhóm quyền, nhóm gợi ý theo chức danh, yêu cầu đang chờ. Nút theo quyền: NS **Đề nghị cấp tài khoản** (chọn nhóm đề xuất + lý do → IT duyệt) / **Đề nghị mở lại**; IT **Tạo ngay**, **Đặt lại mật khẩu**, **Khóa**. Tài khoản gắn với nhân viên qua **hồ sơ người** – đổi mã nhân viên / SĐT / tên đăng nhập không mất liên kết. Lần đăng nhập cuối chưa có chỗ lưu (GAP-ACC-01). Phép năm còn lại và giấy khám sức khỏe chưa có dữ liệu (GAP-HR-06, GAP-HR-07).

### 4.0b Tuyển mới, nghỉ việc, đối chiếu tài khoản (HR-ACC-1, D-82)
- **Tuyển mới:** **Thêm nhân viên** → tích **Cấp tài khoản web** → **Lưu & mở hồ sơ**. Yêu cầu **Cấp tài khoản** tự gửi IT (nhóm quyền gợi ý theo chức danh, IT chỉnh được – thẻ duyệt của IT chọn sẵn đúng nhóm, vd chức vụ kế toán → nhóm **Kế toán**; FIX-E2E-1.8). Lưu xong kiểm ở hồ sơ: trạng thái tài khoản phải là **Đang chờ IT duyệt** – nếu vẫn **Chưa có tài khoản** thì bấm **Đề nghị cấp tài khoản** ở Nhân viên 360. IT duyệt xong: tài khoản tên = mã nhân viên viết thường, mật khẩu tạm gửi qua bot (nếu nhân viên đã liên kết) hoặc IT báo trực tiếp. NS **không** tự cấp quyền.
- **Đổi chức danh:** nhóm gợi ý của chức danh mới khác nhóm hiện tại → tự có yêu cầu **Đổi nhóm quyền** cho IT (người đó giữ quyền cũ trong lúc chờ).
- **Cho nghỉ việc** (UI-6.36 – hồ sơ › ⋯): **Ngày nghỉ việc\*** (mặc định hôm nay, chọn được ngày tương lai) · **Lý do\*** (Xin nghỉ / Hết hợp đồng / Kỷ luật / Khác) · Ghi chú. Hộp **Hệ thống sẽ** liệt kê trước: khóa tài khoản, gỡ liên kết bot, hủy các ca đã phân **sau** ngày nghỉ (kèm ngày – báo người phân ca qua bot), chuyển yêu cầu duyệt đang giữ. **Xác nhận nghỉ việc**: ngày nghỉ hôm nay → làm ngay; ngày tương lai → hồ sơ ghi "Nghỉ từ dd/mm", tài khoản **tự khóa đúng ngày** (job 00:30), nút **Hủy hẹn nghỉ việc**. Ngày + lý do ghi ở tab Lịch sử.
- **Tạm nghỉ / Quay lại làm** (hồ sơ › ⋯): tạm nghỉ khóa tài khoản + bot; quay lại → yêu cầu **Mở lại tài khoản** cho IT. Form Sửa **không** đổi trạng thái.
- **Sửa họ tên / SĐT / ngày sinh / giới tính / địa chỉ** ở màn nào (Nhân viên hay hồ sơ cá nhân của tài khoản) cũng ghi cả hai nơi.
- **Đối chiếu tài khoản** (màn **Nhân viên** → nút đầu màn **Đối chiếu tài khoản · n** – NS + IT): nhân viên **chưa gắn** người, chia 3 nhóm như script chuyển dữ liệu: **Khớp chắc** (script tự gắn khi chạy thật) · **Nhiều ứng viên** (vd. 2 người trùng SĐT, các cách đoán ra người khác nhau) · **Không khớp** (chưa có tài khoản). Mỗi ứng viên ghi vì sao khớp (liên kết bot / tên đăng nhập = mã NV / trùng SĐT) → **Gắn**; hoặc **Chọn tài khoản…** (tài khoản nội bộ chưa gắn ai); nhân viên chưa có tài khoản → **Hồ sơ** › **Đề nghị cấp tài khoản**. Người đã gắn nhân viên khác không gắn lần 2. Cần quyền **Sửa** màn Nhân viên **và** **Sửa** màn Tài khoản.
- Trong thời gian chuyển đổi (1 bản phát hành) tài khoản chưa gắn vẫn được **đoán tạm** theo cách cũ để không gián đoạn chấm công; người dùng thấy ở **Việc của tôi** thông báo *Tài khoản chưa gắn với nhân viên* → NS gắn ở tab Đối chiếu.

### 4.1 Phân ca – `hr-shift-assign` (UI-6.37 – tuần Thứ 2 – CN)
- **Đầu màn:** ◀ **Tuần dd/mm – dd/mm** ▶ (mặc định tuần hiện tại; nút **Tuần này**, **Tuần sau**). Ngày đã qua mờ và khóa. Nhãn trạng thái tuần: *Chưa phân ca* / *Nháp · N ca chưa chốt* / *Có N thay đổi chưa gửi* / *Đã chốt & gửi*.
- **4 thẻ:** Ca đã phân (tuần) · **Ca thiếu người** (số cặp ngày × ca × tổ dưới định biên – bấm để cuộn tới dòng tổng đỏ) · Người chưa có ca (từ hôm nay, không nghỉ phép) · Ca chưa chốt.
- **Lọc:** tổ / đơn vị (gõ để tìm, cây cha → con), chức vụ, tìm tên / mã. Mở từ hồ sơ nhân viên (**Phân ca**) → chỉ hiện người đó (chip **Chỉ một nhân viên ✕**).
- **Lưới:** dòng = nhân viên nhóm theo tổ; 7 cột ngày; cột **Tuần** = số ca / giờ công + cảnh báo cam khi ≥ 6 ca hoặc không có ngày nghỉ (chỉ cảnh báo). Ô: **nháp** viền đứt · **đã chốt** nền xanh · **✓** đã vào ca · **vắng** đỏ · **Phép** cam · **…** đơn nghỉ chờ duyệt · **⇄** đang có đơn đổi ca · viền cam = **đổi sau khi chốt** (chưa gửi). Rê chuột xem chi tiết.
- **Dòng "Đã phân / cần"** dưới mỗi tổ: mỗi ngày từng ca "S 8/10" – đỏ khi thiếu, xanh khi đủ; tổ chưa cấu hình định biên chỉ hiện số đã phân.
- **Tô ca:** chọn một nút ca (mã + giờ) hoặc **Bỏ ca**, rồi **bấm hoặc kéo** qua nhiều ô – mỗi ô một chạm, hệ thống lưu theo lô khi thả chuột / sau 1 giây; ô không đổi được (ngày đã qua, nghỉ phép đã duyệt, đã chấm công, đang đổi ca) trở lại như cũ và báo lý do. **Thôi tô** → bấm ô mở hộp chọn ca như trước. **Máy tính bảng (RESP-1.5):** chọn nút ca rồi **chạm và vuốt ngón tay** qua các ô để tô liền nhiều ô (nhấc tay là lưu); khi đang chọn nút tô, vuốt trên ô là tô chứ không cuộn – muốn cuộn lưới thì vuốt ở cột tên / tiêu đề ngày hoặc bấm **Thôi tô**. Lưới vuốt ngang được, cột **Nhân viên** và tên tổ đứng yên.
- **Sao chép tuần trước:** chép ca theo thứ sang tuần đang xem, **chỉ điền ô trống**; bỏ qua ngày đã qua, nghỉ phép, người đã nghỉ việc (liệt kê ô bỏ qua). Chạy lại không tạo thêm.
- **Phân ca hàng loạt:** chọn ca, khoảng ngày (mặc định tuần đang xem từ hôm nay), thứ không phân; chọn người nhanh **Cả tổ …** / **Tất cả <chức vụ>** + ô tìm. Ô đã có ca / ngày phép giữ nguyên.
- **Chốt & gửi lịch:** ca nháp → đã chốt, mỗi người nhận lịch qua bot. Sau khi chốt mà sửa / bỏ ô → ô viền cam, nút đổi thành **Gửi N thay đổi**: mỗi người một tin "🔁 Lịch ca của bạn thay đổi" (ca cũ → ca mới / đã hủy ca); bấm lại không gửi trùng.
- **Thứ 6 15:00:** tuần sau còn ca nháp / thiếu người / chưa phân → bot nhắc trưởng đơn vị + người phân ca (1 tin / tuần).
- **Điện thoại:** xem **theo ngày** (◀ ngày ▶): mỗi ca một khối "giờ · n/cần người" + danh sách người.

### 4.2 Danh mục ca – `hr-shift`
**Tạo mới**: Mã, Tên, Giờ bắt đầu, Giờ kết thúc (khác nhau, trong 00:00–23:59; ca qua đêm kết thúc ngày hôm sau). Ca ngừng dùng không phân được.

### 4.3 Tự chấm công – **Việc của tôi** (`hr-my`) › **Chấm công hôm nay** (hoặc `hr-attendance` › **Ca hôm nay của tôi** nếu có quyền vào màn)
1. Khối hiển thị tên, mã NV và bảng ca của bạn (Ngày, Ca, Giờ kế hoạch, Vào ca, Ra ca, Trạng thái – có nhãn hợp lệ / **Ngoài bán kính**, "muộn N′").
2. Bấm **Vào ca** (hiện từ 120′ trước giờ ca) → trình duyệt hỏi quyền vị trí → cho phép → *"Đã vào ca …"*.
3. Hết ca bấm **Ra ca**.
- Vị trí phải trong **150 m** quanh trạm bếp; ngoài bán kính vẫn ghi nhưng đánh dấu chưa hợp lệ.
- *Tài khoản chưa gắn với nhân viên…* → NS / IT gắn ở màn **Đối chiếu tài khoản** (nút đầu màn Nhân viên) (tài khoản tạo từ màn Nhân viên tự gắn sẵn).

### 4.3a Chấm công bằng mã QR dán ở trạm (ATT-QR-1, D-158)
Mỗi trạm (cổng, bếp, kho… – danh mục **Trạm bếp**) có **1 tờ A5 "Quét để chấm công"** dán tường. Không cần cài app.
1. Mở **camera** điện thoại, hướng vào mã → chạm vào đường link hiện ra.
2. **Đã đăng nhập web trên máy** → vào thẳng màn chấm công: thẻ tên của bạn, thẻ trạm (ca, giờ ca, **Trong khu vực · x m** / **Ngoài khu vực** / **Chưa lấy được vị trí**) và **1 nút lớn** – tự là **Vào ca** hoặc **Ra ca** theo ca của bạn.
3. **Chưa đăng nhập** → chọn **Chấm bằng Telegram** (mở bot Vận hành, không cần mật khẩu: bot chào "📍 Chấm Vào ca … tại <trạm>" → bấm phím **📍 Chấm công** gửi vị trí trong 10 phút) hoặc **Đăng nhập web**. Ô **Nhớ lựa chọn trên máy này** bật sẵn – lần sau quét là chuyển thẳng. Đổi lại: link **Chấm bằng Telegram / đổi cách chấm** dưới màn chấm công.
4. Kết quả hiện màn màu lớn: **xanh "Đã vào ca hh:mm"** (Đúng giờ / Đi muộn x phút) hoặc **cam "Đã ghi – chờ quản lý xác nhận"**. Bấm 2 lần / quét lại ngay không bị ghi trùng.
- **Vị trí**: điện thoại lấy vị trí ngay khi mở (chờ tối đa 10 giây). Trong bán kính trạm → hợp lệ; ngoài bán kính → như chấm GPS (đánh dấu / chặn theo cấu hình). **Không lấy được vị trí** (tắt định vị / từ chối) → bấm **Thử lấy vị trí lại**, hoặc vẫn bấm nút – lần chấm ghi **Thiếu vị trí**, chờ quản lý xác nhận ở màn Chấm công.
- Chỉ tờ QR có **chữ ký** mới chấm được; gõ tay mã trạm không được nhận.

**Quản lý điểm chấm công và in tờ QR** – màn **Công ty & đơn vị › tab Địa điểm chấm công** (`adm-orgunit?tab=loc`, ORG-LOC-1 / D-159; quyền theo màn Dây chuyền & bàn nấu: Xem = danh sách, Sửa = thêm điểm, đặt vị trí, In tờ QR + In lại mã mới). Nút **QR chấm công** ở màn Dây chuyền bếp vẫn in được, nhưng thêm / đặt vị trí làm ở tab Địa điểm. Chấm công chỉ so với **điểm chấm công** – Bàn nấu không tính (chưa có điểm chấm công nào có vị trí thì tạm so với mọi trạm có vị trí và ghi cảnh báo).
- Bảng điểm: Mã · Tên · **Vị trí** (Đã đặt · bán kính / **Chưa có vị trí**) · **Lần in**. Điểm chưa có vị trí không in được – bấm **Đặt vị trí** trước (mục 4.3b).
- Tích trạm → **In tờ QR (n)** → tệp PDF, mỗi trạm 1 trang A5 (tên + mã trạm, QR lớn, 3 bước, "Bật định vị khi chấm", ngày in + lần in).
- Tờ **mất / rách / bị chụp lại** → **In lại mã mới** → tờ cũ **hết hiệu lực ngay**, in và dán tờ mới (nhật ký ghi ai đổi lúc nào).

### 4.3b Đặt vị trí điểm chấm công (ORG-LOC-1, D-159)
Công ty & đơn vị › tab **Địa điểm chấm công** › **Đặt vị trí** (hoặc **Sửa vị trí**) ở dòng điểm. Có 2 cách:
1. **Cách 1 – Đứng tại cổng, lấy vị trí của thiết bị** (nên dùng): mở màn này trên **điện thoại**, đứng ngay tại cổng, bấm **📍 Lấy vị trí hiện tại** (cho phép Vị trí khi trình duyệt hỏi; chờ tối đa 15 giây). Hiện tọa độ + **sai số ± m**. Sai số **trên 50 m** (máy tính bàn / laptop lấy vị trí theo mạng) → cảnh báo cam, **không cho Lưu** – lấy lại bằng điện thoại hoặc dùng Cách 2.
2. **Cách 2 – Dán tọa độ hoặc link Google Maps:** dán `20.97154, 105.77702` hoặc link Google Maps dạng dài (có `@vĩ độ,kinh độ` hoặc `!3d…!4d…`). **Link rút gọn** (`maps.app.goo.gl`) không chứa tọa độ → mở link, **bấm giữ đúng điểm** trên Google Maps để hiện tọa độ, chép tọa độ đó rồi dán.
- Chọn **bán kính**: 50 · 100 · 150 · 200 m hoặc **Khác…** (20 – 1.000 m). Bếp có tường bao: 50 – 100 m; khu rộng / nhiều cổng: 150 – 200 m.
- Bấm **Lưu vị trí**. Nhật ký ghi ai đặt, lúc nào, bằng cách nào (thiết bị ± m / dán tọa độ). Tọa độ phải nằm trong lãnh thổ Việt Nam. Đổi vị trí **không cần in lại QR** (tờ cũ vẫn dùng được).
- **Định vị chỉ chạy trên https** (hoặc localhost). Máy chạy thử UAT trong mạng nội bộ: mở `https://<IP máy UAT>:4443`; điện thoại cần cài **chứng chỉ gốc DeliCare UAT** một lần – tải và xem hướng dẫn tại `http://<IP máy UAT>:4480/` (Android: Cài đặt › Bảo mật › Cài chứng chỉ › Chứng chỉ CA; iPhone: cài hồ sơ rồi bật tin cậy ở Cài đặt chung › Giới thiệu › Cài đặt tin cậy chứng nhận).

### 4.4 Chấm công – `hr-attendance` (UI-6.38)
Đầu màn: lọc **tổ / đơn vị** (gõ để tìm), nút **Xuất bảng công** (Excel tháng đang xem). 3 tab – nhân viên tự chấm ở **Việc của tôi** hoặc bot (không còn khối "Ca hôm nay của tôi" ở đây).
- **Hôm nay** (mặc định): chọn ca (nút ca ghi giờ, *đang diễn ra / bắt đầu sau x giờ / đã xong*, có mặt / được phân). 4 thẻ: Có mặt / được phân · **Chưa vào ca (quá giờ)** · Đi muộn (tổng phút) · **Cần xử lý**. 4 cột:
  - **Chưa vào ca**: "quá giờ x′" (đỏ) hoặc "chưa tới giờ", SĐT bấm gọi; **Chấm hộ** (giờ vào thực tế – trống = bây giờ, **lý do\***) · **Báo vắng** (khi đã quá giờ).
  - **Đã vào ca**: giờ vào, "muộn x′", "ngoài bán kính N m".
  - **Nghỉ phép**: người có đơn nghỉ đã duyệt hôm nay.
  - **Cần xử lý** (3 ngày gần nhất): *Thiếu ra ca* → **Bổ sung giờ**; *Ngoài bán kính* → **Xác nhận hợp lệ** (ghi lý do, vd. nhận xe ở bãi).
  - Ca hết giờ mà không vào ca **tự chuyển Vắng lúc 23:30** (không còn nút Chốt vắng). Quá giờ bắt đầu ca còn người chưa vào ca → bot báo người phụ trách chấm công + **trưởng đơn vị** của người đó.
- **Bảng công**: ◀ **tháng** ▶; dòng = nhân viên nhóm theo tổ, cột = ngày (Chủ nhật tô nhạt); ký hiệu **✓** đủ · **M** muộn / về sớm · **V** vắng · **P** phép · **T** thiếu ra / vào ca · **!** ngoài bán kính chưa xác nhận · **–** không có ca · **…** ca hôm nay chưa vào; dấu **\*** = có lần bổ sung giờ. Cột tổng **Công · Giờ · Muộn · Vắng · Phép**. Dải **Cần xử lý trước khi xuất lương** (thiếu giờ ra / vào, ngoài bán kính chưa xác nhận, vắng không có đơn nghỉ) – bấm để lọc. Bấm ô → giờ vào / ra, muộn / về sớm + **Bổ sung giờ** (ô T / V) hoặc **Xác nhận hợp lệ** (ô !).
- **Sổ chấm công**: mọi lần chấm – chỉ xem, không sửa / xóa.
- **Bổ sung giờ** (quên vào / ra ca): Loại (Ra ca / Vào ca) · **Giờ thực tế\*** · **Lý do\*** (Quên chấm công · Điện thoại hết pin / mất mạng · Máy chấm công lỗi · Khác) · Ghi chú. Chỉ trong khung ca (từ trước giờ vào ca theo quy định tới 3 giờ sau giờ kết thúc) và cho ca trong **3 ngày** gần nhất; ca đã có lần chấm cùng loại thì không bổ sung. Ghi **thêm** một lần chấm "[BỔ SUNG] lý do – ghi bởi …", tính lại đi muộn / về sớm / giờ công; ca thành **Hoàn thành** khi đủ vào + ra (kể cả ca đã Vắng).
- **Xuất bảng công**: tệp Excel tháng – mỗi người một dòng, ngày theo cột (ký hiệu), tổng công / giờ / muộn / vắng / phép.

### 4.5 Nghỉ & đổi ca – `hr-leave` (UI-6.39 – gộp Đơn xin nghỉ + Đơn đổi ca)
Mục "Đơn đổi ca" đã gộp vào đây (link cũ mở màn này, lọc Đổi ca). Phê duyệt: một mục **Phê duyệt › Nghỉ & đổi ca** hiện cả hai loại – mỗi người chỉ thấy loại mình được duyệt. Hồ sơ nhân viên: một tab **Nghỉ & đổi ca**; Việc của tôi: một khung.
- **4 thẻ:** Chờ duyệt (quá hạn · số nghỉ · số đổi ca) · Nghỉ hôm nay (tên) · Nghỉ 7 ngày tới (người · ngày công) · **Ca trống do nghỉ** (ca bị bỏ theo đơn nghỉ đã duyệt chưa có người thay – bấm mở Phân ca).
- **Tab Đơn:** chip trạng thái (**Chờ duyệt** mặc định – gồm *Chờ người nhận đồng ý* · Đã duyệt · Từ chối / hủy · Tất cả) + chip loại (Xin nghỉ · Đổi ca · Nhường ca) + tìm. Cột **Ảnh hưởng**: số ca bị bỏ, "tổ thiếu N người <ngày>", vượt phép năm, "người nhận đã / chưa đồng ý"; Gửi lúc đỏ khi quá hạn duyệt. Nút **Xem / duyệt**, **Hủy đơn** (người gửi), **Đồng ý / Từ chối** (người nhận ca).
- **Hộp duyệt đơn nghỉ:** phép năm còn → sau đơn; người cùng tổ nghỉ trùng ngày; khung "Duyệt đơn sẽ bỏ N ca – tổ còn x / cần y"; **người có thể thay** (cùng tổ, ngày đó chưa có ca, không phép); ý kiến (bắt buộc khi từ chối); tick **Duyệt xong mở Phân ca** (mặc định bật khi có ca bị bỏ).
- **Tab Lịch nghỉ:** 2 tuần (◀ ▶): nghỉ đã duyệt (nền xanh), chờ duyệt (viền cam), đổi / nhường ca (tím); ngày tổ sẽ thiếu người nếu duyệt hết đơn chờ → viền đỏ "… thiếu N".
- **Tạo đơn** (một nút, 3 loại):
  - **Xin nghỉ:** nhân viên (trống = chính bạn; người có quyền Thêm chọn người khác, gõ để tìm) · loại nghỉ · từ – đến ngày · **lý do\***; hiện ngay phép năm còn / sau đơn (loại phép năm), các ca sẽ bị bỏ, người cùng tổ đã xin nghỉ trùng.
  - **Đổi ca:** chọn **thẻ ca của tôi** (ca còn mở 14 ngày tới) → **thẻ ca của đồng nghiệp** (cùng tổ ±7 ngày, đã lọc trùng giờ / phép) · lý do\*.
  - **Nhường ca:** thẻ ca của tôi → **người cùng tổ đang trống** ngày đó · lý do\*.
- **Người nhận đồng ý trước:** đơn đổi / nhường ca mới ở trạng thái **Chờ người nhận đồng ý**; người nhận nhận tin bot (✅ Đồng ý / ❌ Từ chối) hoặc trả lời ở **Việc của tôi**. Đồng ý → đơn chuyển người duyệt (kiểm lại 2 ca); từ chối → đơn Từ chối, báo người xin; quá **24 giờ** không trả lời → đơn tự hủy, báo người xin.
- Duyệt nghỉ → ca trong khoảng nghỉ **tự bỏ**; duyệt đổi ca → hệ thống đổi người trên ca. Phép năm = **12 ngày / năm** trừ ngày phép năm đã duyệt trong năm (chỉ cảnh báo khi vượt, không chặn). Không sửa đơn; chỉ người gửi hủy đơn đang chờ.

## 5. Trạng thái

| Chứng từ | Luồng |
|---|---|
| Ca được phân | Kế hoạch → Xác nhận → Đã vào ca → Hoàn thành; Vắng |
| Đơn nghỉ / đổi ca | Chờ duyệt → Đã duyệt / Từ chối; Đã hủy |
| Chấm công (hình thức) | GPS · QR · Máy chấm công · Chấm hộ |

## 6. Lỗi / cảnh báo thường gặp

### 6.1 Thông báo
| Thông báo | Cách xử lý |
|---|---|
| Không phân ca cho ngày đã qua | Chỉ phân từ hôm nay |
| Ca … đã … / đã có chấm công – không đổi / bỏ được, dùng đơn đổi ca | Lập đơn đổi ca |
| … nghỉ phép ngày … (đơn … đã duyệt) – không phân ca | Phân người khác |
| Ca … đang có đơn đổi ca chờ duyệt – xử lý đơn trước | Duyệt / từ chối đơn trước |
| Khoảng ngày không hợp lệ … tối đa N ngày | Phân ca ≤ 31 ngày; bảng công ≤ 62 ngày |
| Ngoài bán kính bếp: cách trạm … m (cho phép 150 m) | Đến đúng bếp rồi chấm; hoặc nhờ chấm hộ |
| Mã QR không hợp lệ hoặc đã được thay – báo quản lý | Tờ đã được in lại / bị sửa – báo quản lý dán tờ mới |
| Chấm công bằng QR cần quét tờ QR tại trạm (mã có chữ ký) | Quét đúng tờ dán ở trạm |
| Điểm chưa có vị trí – mở Công ty & đơn vị › Địa điểm chấm công → Đặt vị trí trước khi in mã QR | Đặt vị trí (mục 4.3b) rồi in |
| Sai số ± n m – … không lưu được vị trí này | Vị trí lấy từ máy tính / chỗ khuất – lấy lại bằng điện thoại tại cổng hoặc dán tọa độ |
| Tọa độ nằm ngoài lãnh thổ Việt Nam | Dán nhầm thứ tự – vĩ độ (≈ 8 – 23) trước, kinh độ (≈ 102 – 117) sau |
| Trình duyệt chỉ cho lấy vị trí khi mở bằng địa chỉ https | Mở hệ thống bằng https (UAT: cổng 4443) hoặc dùng Cách 2 |
| Chưa có điểm chấm công nào có vị trí – đang so với mọi trạm có vị trí (cảnh báo khi chấm) | Quản trị đặt vị trí cho điểm chấm công |
| Không có ca được phân để vào ca lúc này … – ca gần nhất …, vào ca được từ … | Chờ tới giờ, hoặc nhờ NS phân ca |
| … đang ở ca … (đã vào ca, chưa ra ca) | Ra ca trước |
| … chưa vào ca nào – không ra ca được | Vào ca trước |
| Chấm hộ phải ghi lý do | Nhập lý do |
| Không có quyền … cho nhân viên khác (cần quyền Thêm trên màn …) | Xin quyền / tự chấm |
| Đơn nghỉ chỉ được lập lùi tối đa 7 ngày / … tối đa 30 ngày / đơn | Sửa ngày |
| … đã có đơn nghỉ … trùng khoảng ngày | Hủy đơn cũ trước |
| … đã chấm công / đã vào ca … – không xin nghỉ ngày đó | Bỏ ngày đó khỏi đơn |
| … đã có ca khác ngày … – không nhận thêm ca | Chọn người nhận khác / hoán đổi |
| Người nhận phải khác người xin đổi ca / Hai ca giống nhau… | Chọn lại |
| Đơn … không còn ở trạng thái Chờ duyệt | Đơn đã được xử lý |
| Không lấy được vị trí – hãy cho phép trình duyệt dùng định vị rồi thử lại | Bật định vị |

### 6.2 Ai tự chấm công được trên web?
Mọi tài khoản đã gắn với nhân viên: menu **Nhân sự › Việc của tôi** (`hr-my`) có **Chấm công hôm nay** (Vào ca / Ra ca), **Tạo đơn nghỉ**, và nút **Đổi ca** trên từng ca của mình – không cần quyền màn `hr-attendance` / `hr-leave` / `hr-swap` (D-69). Các màn `hr-*` (xem bảng công, đơn của mọi người, lập hộ) vẫn theo ma trận quyền. Ngoài web vẫn chấm được bằng bot (📍 Chấm công).

## 7. Trên bot Telegram

- **📍 Chấm công** (`/chamcong`, nút cố định) – bot xin vị trí → bấm nút **gửi vị trí** của Telegram (không chuyển tiếp vị trí cũ; vị trí quá 120 giây bị từ chối). QR tại bếp (`?start=CHAMCONG`) cũng mở chấm công.
- **⚡ Ca của tôi** – ca hôm nay, giờ, trạng thái vào / ra.
- 📅 **Lịch ca** (`/lichca`) – lịch 7 ngày tới.
- 🏖 **Xin nghỉ** (`/nghi`) – chọn loại nghỉ → ngày bắt đầu (**Hôm nay / Ngày mai / Ngày kia / Ngày khác…** gõ dd/MM) → số ngày → gõ lý do → đơn gửi duyệt.
- 🔁 **Đổi ca** (`/doica`) – chỉ cho người có tài khoản web.
- 📝 **Đơn của tôi** (`/donct`) – đơn nghỉ / đổi ca của tôi và trạng thái.
- 👥 **Ai chưa vào ca** (`/chuavao`) – NS / trưởng đơn vị: danh sách chưa vào ca; nút **✍️ Chấm hộ** từng người (gõ lý do).
- Thông báo: 🟡 ca đã xác nhận, 🟡 kết quả duyệt đơn, 🟡 người chưa vào ca sau 10′, 16:00 nhắc bàn giao người nghỉ ngày mai.
