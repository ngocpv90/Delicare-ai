---
screens: []
roles: []
updated: 2026-12-04
---
# 00 – Thao tác chung trên web DELICARE

> Áp dụng cho mọi vai trò. Đọc phần này trước rồi mới đọc file của vai trò mình.
> Viết theo code ngày 2026-11-19 (giao diện `app-delicare-client`, chế độ dữ liệu thật). Chỗ code chưa có hoặc khác tài liệu: xem `90_CHENH_LECH.md`.

## 1. Đăng nhập, đổi mật khẩu, đăng xuất

**Đăng nhập** – địa chỉ web của công ty, trang `/dang-nhap`.

1. Nhập **Tên đăng nhập**, **Mật khẩu**.
2. Nhập **Mã xác nhận**: gõ lại 4 ký tự hiện ở ô bên cạnh.
3. Bấm **Đăng nhập** → vào trang chủ (Dashboard điều hành nếu có quyền).

| Thông báo | Nguyên nhân | Cách xử lý |
|---|---|---|
| Vui lòng nhập tên đăng nhập / mật khẩu / mã xác nhận | Bỏ trống ô | Nhập đủ 3 ô |
| Mã xác nhận không đúng | Gõ sai mã 4 ký tự – mã mới được sinh, form bị xóa | Nhập lại cả 3 ô với mã mới |
| Tài khoản hoặc mật khẩu không đúng | Sai tên / mật khẩu | Nhập lại; quên mật khẩu → nhờ quản trị **Đặt lại mật khẩu** |
| Tài khoản của bạn đang bị khóa, vui lòng liên hệ với quản trị viên | Quản trị đã **Khóa** tài khoản | Liên hệ quản trị (IT) |
| Mật khẩu tạm đã hết hạn, liên hệ quản trị | Mật khẩu tạm quá 24 giờ chưa dùng | Nhờ quản trị đặt lại lần nữa |
| Không thể kết nối với server… | Mất mạng / máy chủ dừng | Kiểm tra mạng; báo IT |

**Đổi mật khẩu** – bấm tên / ảnh đại diện góc phải → hộp **Tài khoản** → **Đổi mật khẩu**.

1. Nhập **Mật khẩu hiện tại**, **Mật khẩu mới (từ 9 ký tự)**, **Nhập lại mật khẩu mới**.
2. Bấm **Lưu** → "Đã đổi mật khẩu".
3. Lỗi tại chỗ: *Mật khẩu mới không được trùng mật khẩu hiện tại*, *Mật khẩu nhập lại chưa khớp*, *Mật khẩu mới phải từ 9 ký tự*.

**Đăng xuất** – hộp **Tài khoản** → **Đăng xuất**.

## 2. Bố cục màn hình

| Vùng | Nội dung |
|---|---|
| Thanh menu trái | **Từ 22/12/2026 (MENU-7, D-212): 12 nhóm, xếp theo trình tự làm việc** – **Phê duyệt** (chỉ hiện với người có quyền duyệt, luôn đứng đầu) · **Ban điều hành** (Bảng điều hành · Hao hụt & NCC · Trợ lý AI · Chỉ số …) · **Khách hàng & NCC** (Khách hàng · Hợp đồng · Khiếu nại · Nhà cung cấp & báo giá · Nguyên liệu) · **Kế hoạch kinh doanh** (Món ăn → Danh sách menu → Thực đơn tuần → Đăng ký suất tuần → Đơn hàng → Mua hàng → Đơn mua) · **Kho** · **Sản xuất** · **Chất lượng & ATTP** · **Giao vận** · **Kế toán** (Đối soát · Bảng kê thanh toán · Chứng từ kế toán · **Chốt sổ tháng** – có tab **Mã AMIS**) · **Nhân sự** · **Danh mục & tài liệu** (Danh mục · Tài liệu & Tri thức · Hướng dẫn sử dụng) · **Quản trị hệ thống**. Nhóm chỉ có 1 mục hiện thành 1 dòng. Mục có biểu tượng **👁 (Chỉ xem)** bên phải = bạn chỉ được xem, không thêm / sửa. **Trang chủ** không còn trên menu: bấm biểu tượng **⌂** ở đầu dòng đường dẫn (hoặc logo) để về Trang chủ. Đơn **xin nghỉ / đổi ca** của chính mình: nút **Xin nghỉ / đổi ca** ở khối Chấm công trên Trang chủ (mọi nhân viên, không cần quyền màn Nghỉ phép). Link cũ (`#/crm-order`, `#/scm-po`, `#/wf-task`, `#/acc-amis-code` …) vẫn mở đúng màn / tab và menu bên trái mở đúng nhóm. *(Lịch sử – MENU-6, 18/12/2026: **Từ 18/12/2026 (MENU-6, D-201):** Trang chủ (+ Giao việc khi được giao việc cho người khác) · Điều hành · Kinh doanh · Kế toán (Chứng từ kế toán · Bảng kê thanh toán · **Chốt sổ tháng** = tab Đối chiếu AMIS + Khóa kỳ) · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · **Sản xuất** (Bếp hôm nay · **Chia suất & đóng gói** · Kế hoạch sản xuất · Sổ sản xuất – có tab Chia suất) · Chất lượng & ATTP · **Giao hàng** (Giao hàng hôm nay · Chuyến của tôi · Sổ giao hàng) · Nhân sự · **Danh mục** (một trang thẻ theo quyền) · **Kho tri thức** · Quản trị hệ thống (gồm **Nhật ký hệ thống** và **Tin nhắn & bot** dạng tab). Link cũ của các mục đã gộp vẫn mở đúng màn / tab; ô tìm kiếm tìm được cả tab (vd "Tin nhắn & bot › Tin đến"). Mô tả cũ dưới đây giữ làm lịch sử. — Trước đây: 14 nhóm theo vai trò (MENU-5, D-79): **Việc của tôi** (luôn đầu – thẻ việc theo vai trò: Kinh doanh, Trưởng KD, Mua hàng, Kho – làm xong ngay trên thẻ, mục Đã xong; phần cá nhân chấm công, đơn nghỉ / đổi ca thu gọn dưới "Của riêng tôi") · Điều hành (Bảng điều hành · **Phê duyệt** · chỉ số ngày / tháng – D-93; người chỉ có quyền duyệt vẫn thấy nhóm Điều hành với mục Phê duyệt) · Kinh doanh · Thực đơn & Món ăn · **Mua hàng** · **Kho** · Sản xuất · **Giá thành** · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự · Quản trị hệ thống · **Nhật ký & Tích hợp** (chỉ quản trị). Trong nhóm: việc hằng ngày trước, danh mục sau. **Chỉ hiện mục bạn có quyền Truy cập** – quyền theo từng màn (`docs/claude/MENU5_MATRIX.md`). Nút thu gọn menu ở đầu thanh; trên điện thoại bấm ☰. Mở web: **Việc của tôi** cho mọi vai nghiệp vụ; **Bảng điều hành** chỉ là trang đầu của vai điều hành (được Xem + Xuất Bảng điều hành trên ma trận quyền – CEO / COO / CEO-PMO), có nút **Việc của tôi: n (n gấp)** ở đầu trang (VCT-1). Người kiêm nhiệm: theo vai trò chính.)* |
| Ô tìm kiếm trên cùng | Tìm chức năng + chứng từ (xem mục 4) |
| **Đơn vị làm việc** (góc trên) | Chọn chi nhánh / đơn vị → các màn lọc số liệu theo đơn vị đó. "Tất cả đơn vị" = không lọc |
| Chuông 🔔 | Cảnh báo & công việc (mục 5) |
| ❓ / **Hướng dẫn sử dụng** | Hộp trợ giúp ngắn. Nút **Chuyển sang dữ liệu DEMO** (dữ liệu mẫu trong trình duyệt, chỉ để trình diễn) chỉ hiện với tài khoản quản trị; lỡ bấm thì mở lại hộp và bấm **Chuyển về dữ liệu thật (API)** |
| Tên tài khoản (góc phải) | Thông tin, Đổi mật khẩu, Đăng xuất |

**Trên máy tính bảng và điện thoại** (màn hình hẹp hơn 1.200 px – iPad dọc / ngang, điện thoại; RESP-1.2, 04/12/2026):
- Menu trái ẩn đi để nhường chỗ cho nội dung. Bấm nút **☰** cạnh logo để mở menu (trượt từ trái, phủ lên màn); chọn một mục, chạm vùng tối bên ngoài hoặc bấm Esc để đóng.
- Ô tìm kiếm trên cùng ẩn trên màn hẹp – mở chức năng bằng menu ☰.
- Nút, thẻ lọc, ô nhập được làm to hơn (tối thiểu 44 px) để chạm bằng ngón tay; chữ trong ô nhập 16 px nên iPhone / iPad không tự phóng to khi chạm vào ô.
- Hộp thoại (Thêm / Sửa / Xác nhận…) trên điện thoại mở **toàn màn hình**: tiêu đề và nút **✕** ở trên, nội dung cuộn ở giữa, các nút Hủy / Lưu luôn ghim ở đáy (kể cả khi bàn phím bật lên). Nút robot Trợ lý tạm ẩn khi hộp thoại hoặc bàn phím đang mở.
- Các nút trước đây chỉ hiện khi rê chuột (vd. ⋯ của từng nhóm người dùng, gợi ý ca trong ô phân ca) nay luôn hiện trên màn cảm ứng.
- **Bảng danh sách trên điện thoại** hiện thành **thẻ** (RESP-1.3): dòng đậm là mã / tên chính, dòng mờ bên dưới là thông tin phụ, trạng thái ở góc phải, các cột khác hiện dạng "Tên cột: giá trị". Chạm vào thẻ để mở chi tiết; chạm vào ô vuông đầu thẻ để chọn dòng.
- **Bảng số / ma trận** (bảng kê, kết quả kinh doanh, ma trận suất…) giữ dạng bảng: vuốt ngang trong khung bảng, cột đầu (tên dòng) đứng yên. Trên máy tính bảng một số cột phụ được ẩn bớt – xem đủ ở trang chi tiết.
- **Nút trên từng dòng** (Xem, Sửa, Xóa…) trên máy tính bảng / điện thoại gom vào nút **⋯** ở cuối dòng / thẻ: chạm ⋯ để mở danh sách thao tác, chạm ra ngoài để đóng. Trên điện thoại, các nút phụ ở đầu trang (Xuất CSV, Xuất Excel…) cũng gom vào **⋯** cạnh nút chính.
- **Bộ lọc** trên điện thoại (từ 2 ô lọc trở lên) gom vào nút **Lọc**: chạm để mở tấm lọc từ dưới lên, chọn điều kiện (bảng lọc ngay), bấm **Xong** để đóng. Nút hiện **Lọc (n)** khi đang có n điều kiện khác mặc định.
- Hàng tab dài vuốt ngang được, tab đang mở tự cuộn vào giữa. Thẻ số liệu: điện thoại 2 thẻ / hàng, máy tính bảng 3 – 4 thẻ / hàng. Biểu đồ trên điện thoại đưa chú giải xuống dưới và bớt nhãn trục; xoay màn thì tự vẽ lại.
- **Hộp thoại trên máy tính bảng** (RESP-1.4) rộng gần hết màn (chừa lề 2 bên) thay vì khung hẹp 500 px; bảng nhập liệu nhiều cột trong hộp thoại (vd. Nhận hàng: Số nhận, Lô NCC, Hạn dùng, Kết quả, Nhận xét) hiện thành **thẻ 2 cột** "tên cột: ô nhập" để không phải vuốt ngang. Nút đầu trang có chữ dài tự xuống dòng trên điện thoại.
- **Ma trận ngày × dòng** (Thực đơn tuần, Đăng ký suất tuần, Kế hoạch mua › Toàn cảnh 7 ngày, Phân ca) trên máy tính bảng vuốt ngang trong khung, **cột tên dòng và tên nhóm đứng yên** (RESP-1.5). Mẹo: xoay ngang iPad để thấy nhiều ngày hơn. Các thao tác cần nhấp đúp / kéo thả bằng chuột có cách chạm thay thế: Trung tâm Agent chạm ô robot → nút 💬 Chat; Cấu hình menu nút ▲ ▼; Phân ca chạm – vuốt để tô nhiều ô.
- Các thao tác hiện trường đã kiểm bằng chạm trên điện thoại / máy tính bảng (04/12/2026): Ghi hao hụt, Tạo đơn nghỉ / Xin đổi ca / Hủy đơn, Nhận hàng (Nhận đủ – Đạt tất cả), Tạo phiếu xuất, Tạo phiếu kiểm kê, trang lô (quét QR tem lô), Kiểm tra theo bộ (Đạt tất cả), Đo tay nhiệt độ / Ghi một lượt, Chuyến của tôi (tài xế), Hộp phê duyệt (Từ chối → ô lý do, tìm kiếm), nút Trợ lý nổi.

**Dùng trên điện thoại / máy tính bảng – mẹo (RESP-1.6, 04/12/2026):**
- **Thêm vào màn hình chính** để mở nhanh như ứng dụng: iPhone / iPad (Safari) → nút **Chia sẻ** ⬆ → **Thêm vào MH chính**; Android (Chrome) → **⋮** → **Thêm vào màn hình chính**. Biểu tượng DeliCare hiện trên màn hình chính, chạm là mở thẳng trang đăng nhập / trang đang dùng (vẫn chạy trong trình duyệt, cần mạng).
- **Xoay ngang** máy tính bảng / điện thoại khi xem **ma trận** (Thực đơn tuần, Đăng ký suất tuần, Phân ca, Kế hoạch mua › Toàn cảnh 7 ngày, Bảng công, bảng kê): thấy nhiều ngày / cột hơn; cột tên dòng luôn đứng yên khi vuốt ngang. Màn tự vẽ lại khi xoay, không cần tải lại.
- Gõ số / chữ: chạm vào ô nhập, khung nhập tự cuộn lên trên bàn phím; nút **Lưu / Hủy** của hộp thoại luôn ghim ở đáy (trên bàn phím).
- Chức năng cần **nhấp đúp / kéo thả** bằng chuột đều có cách chạm thay thế (xem từng màn): Trung tâm Agent chạm ô robot → **💬 Chat**; Cấu hình menu nút **▲ ▼**; Phân ca chọn nút ca rồi **vuốt** qua các ô.
- Chữ dài trong bảng (địa chỉ giao, tóm tắt món, mô tả lỗi) trên máy tính bị cắt 2 dòng – rê chuột để xem đủ; trên điện thoại / máy tính bảng hiện **đủ chữ** (không có rê chuột). Danh sách Nhân viên trên điện thoại: chạm vùng quanh ô ☐ để chọn, chạm phần còn lại của thẻ để mở hồ sơ.
- **Trang khách lẻ** (đặt món, giỏ hàng, đơn của tôi) dùng tốt trên điện thoại: nút và liên kết to ≥ 44 px, ô nhập chữ 16 px nên iPhone không tự phóng to.
- Mỗi đợt sửa giao diện được kiểm bằng công cụ quét tự động ở 4 cỡ màn (điện thoại 390, iPad dọc 820, iPad ngang 1180, máy tính 1440) cho từng vai trò – kết quả mới nhất ở `docs/claude/RESP_AUDIT.md`.

Mỗi màn có địa chỉ riêng `…/#/quan-tri/<screen-id>` (vd. `#/quan-tri/crm-order`). Có thể đánh dấu trang để mở nhanh. Màn bạn không có quyền sẽ báo *"Vai trò … không có quyền truy cập màn hình này"*.

## 2a. Trang chủ (`home` – HOME-2, D-210, 21/12/2026)
Trang đầu sau đăng nhập của **mọi tài khoản**. Ảnh: `docs/uat-e2e/2026-12-21/HOME-2/` (vd `home-coo-bad-1366.png`, `home-kd-bad-390.png`).
- **Đầu trang:** dòng chào (tên · thứ ngày · giờ); bên phải **Giao việc** (người được giao việc cho người khác) và **Vào ca / Ra ca** (đã ra ca: "Đã ra ca HH:mm").
- **4 thẻ chỉ số** (bấm thẻ → cuộn tới khối tương ứng): **Hoạt động hôm nay** – số khâu cần xử lý / 12 khâu (vai có phạm vi: / số khâu của bộ phận + khâu liền kề), ô biểu tượng đỏ khi có khâu có vấn đề, cam khi chỉ cần chú ý, xanh khi ổn · **Việc tôi cần làm** – số việc, chấm đỏ quá hạn, chấm cam trong 2 giờ · **Việc được giao** – việc đang mở (giao cho tôi + tôi giao), quá hạn / Đúng hạn · **Công tháng** – ngày công / ngày có ca, lần muộn, giờ công (tài khoản không có hồ sơ nhân viên: không có thẻ này).
- **Cần xử lý hôm nay:** chỉ các khâu vàng / đỏ – mỗi dòng: việc · khâu · bộ phận phụ trách · **số to** + đơn vị bên phải; bấm dòng mở màn của khâu. Vai có phạm vi có tab **Bộ phận tôi · Toàn chuỗi**. Nút **Cả chuỗi 12 khâu ›** mở hộp 12 khâu có nhãn trạng thái (+ **Mở Luồng liên phòng** khi có quyền). Không có khâu cần xử lý → "Không có khâu cần xử lý". Trang chủ **không còn** dải 12 ô màu (xem qua hộp).
- **Việc tôi cần làm:** tab **Tất cả · Quá hạn · Trong 2 giờ** (số trong viên tròn); mỗi dòng: vạch màu theo độ gấp · tên việc · nhãn (Quá hạn đỏ, Trong 2 giờ cam, Hôm nay xanh dương) · hạn · **một nút làm tại chỗ** (nút chính khi quá hạn). **Xem tất cả việc ›** mở danh sách đủ (mục 2b).
- **Thứ tự khối:** người xem cả chuỗi (CEO, COO, CEO-PMO) thấy **Cần xử lý hôm nay** trước **Việc tôi cần làm**; vai khác ngược lại. Cột phải (màn rộng): **Công của tôi** · **Việc được giao**.
- **Công của tôi:** ô hôm nay (ca, giờ vào / ra, nhãn muộn, nút Vào / Ra ca) · 4 ô số (ngày công, giờ công, lần muộn, ngày phép trong năm) · lịch tháng có hàng thứ T2 → CN (đủ xanh, muộn cam, vắng đỏ, phép xanh dương, hôm nay nền xanh đậm, ngày tới viền nét đứt) · **Bảng công ›**.
- **Việc được giao:** tab **Cho tôi · Tôi giao** (người được giao việc) **· Công ty** (CEO / COO; trưởng đơn vị: **Đơn vị**); mỗi dòng: chữ viết tắt người trong vòng tròn · tên việc · nhãn Mới / Đang làm / Quá hạn · người giao / người nhận · hạn · Nhận làm / Báo xong / Nhắc. **Tất cả ›** mở màn Giao việc.
- Mỗi khối tải riêng: một khối lỗi chỉ hiện lỗi trong khối đó, các khối khác vẫn dùng được.

## 2b. Việc của tôi – nơi bàn giao việc (VCT-1, D-194 gói 5)

Việc chuyển từ người này sang người kia hiện thành **một dòng "Cần làm"** cho người **có quyền làm bước tiếp theo** (theo ma trận quyền, không theo tên nhóm). Làm xong thì dòng tự mất.

| Tab | Nội dung |
|---|---|
| **Cần làm** | Bảng dòng: Việc (tiêu đề, mô tả, nhãn nhóm việc) · Từ · Hạn · nút. Gấp (viền đỏ) lên đầu, sau đó theo hạn. Ô **Nhóm việc** lọc khi bạn có ≥ 2 nhóm. Danh sách dài hiện 20 dòng đầu + **Hiện thêm n việc**. |
| **Chờ người khác** | Yêu cầu bạn đã gửi đang chờ duyệt: đang ở bước nào, ai giữ, quá hạn. |
| **Tin báo** | Yêu cầu của bạn đã được **duyệt / từ chối** trong 24 giờ (kèm người duyệt, lý do từ chối). Chuông có mục **Kết quả yêu cầu của bạn** mở thẳng tab này. |
| **Đã xong hôm nay** | Việc bạn đã làm hôm nay (báo suất, duyệt, xác nhận đơn…). |

Nhóm việc mới (ngoài Kinh doanh, Duyệt đơn hàng, Mua hàng, Kho, Kho bảo quản, Sản xuất, Hậu kiểm công thức đã có):

| Nhóm | Ai thấy (quyền) | Dòng | Nút |
|---|---|---|---|
| Sơ chế | Sửa **Sơ chế** (chế độ sơ chế Đầy đủ) | Cân sau sơ chế – n phiếu | **Cân ngay** → Việc kho hôm nay › Sơ chế |
| Chờ tôi duyệt | Người được duyệt bước đó | Duyệt … (gộp theo loại) | Việc nhỏ: **Duyệt / Từ chối** tại chỗ; phiếu lớn: **Xem & duyệt** / **Mở Phê duyệt** |
| Phản ánh | Sửa **Phản ánh khách hàng** | Phản ánh mới chưa ai nhận (5 dòng gần hạn nhất + 1 dòng gộp phần còn lại); phản ánh của bạn còn ≤ 4 giờ / quá hạn | **Nhận xử lý** tại chỗ (giao cho chính bạn) · **Xử lý** |
| Hợp đồng | Sửa **Hợp đồng** | Hợp đồng đang hiệu lực hết hạn trong 30 ngày | **Gia hạn** |
| Điều phối giao hàng | Sửa **Điều phối giao hàng** | Hôm nay: đơn giao chưa xếp chuyến · chuyến chưa có tài xế · chuyến đủ hàng – xếp lên xe · điểm giao thất bại cần giao lại | **Mở Giao hàng hôm nay** |

Chuông **Phản ánh** chỉ báo người được **Sửa** Phản ánh khách hàng (người xử lý), không báo người chỉ xem (vd. Hợp đồng).

## 3. Màn danh sách chung (dùng cho mọi danh mục và nhiều chứng từ)

Phần lớn màn có dạng danh sách giống nhau:

1. **Thẻ số liệu** đầu trang: Tổng bản ghi + 3 trạng thái nhiều nhất.
2. **Lọc nhanh:** các chip trạng thái (vd. "Nháp · 3") – bấm để lọc, **Tất cả** để bỏ lọc.
3. **Thanh công cụ bảng:** ô **Tìm trong N dòng…** (tìm theo mọi cột đang hiện), ô chọn lọc theo một cột tham chiếu (vd. Khách hàng: Tất cả).
4. Bấm tiêu đề cột để sắp xếp; cuối bảng chọn **5 / 10 / 20 / 50 dòng/trang** và chuyển trang.
5. Cột thao tác trên mỗi dòng: 👁 **Xem** (mở ngăn chi tiết), ✎ **Sửa** (bị mờ nếu không có quyền Sửa), 🗑 **Xóa** (chỉ hiện khi có quyền Xóa), cộng các nút nghiệp vụ riêng của màn (Gửi duyệt, Ghi sổ, In…).
6. Nút đầu trang:
   - **Tạo mới** – mở form nhập (mờ nếu không có quyền Thêm). Nhiều màn chứng từ **không có Tạo mới** vì chứng từ chỉ sinh qua nghiệp vụ (vd. phiếu nhập, mẻ, đơn giao) – xem file vai trò.
   - **Xuất CSV** – tải các dòng đang có trên màn (bỏ qua bộ lọc tìm kiếm). Cần quyền Xuất.
   - **Xuất Excel** – chỉ hiện với danh sách máy chủ hỗ trợ; xuất đủ dòng từ máy chủ, đúng quyền.

**Form Tạo mới / Chỉnh sửa:** ô có dấu * là bắt buộc; ô chọn danh mục liệt kê tối đa 400 dòng đầu. Bấm **Tạo mới** / **Lưu thay đổi**; **Hủy** để đóng. Lỗi trùng mã / tên: *Mã … đã tồn tại, vui lòng nhập mã khác*, *Tên … đã tồn tại…*. Xóa danh mục đang dùng: *Không thể xóa dữ liệu danh mục này do dữ liệu đang được sử dụng*.

**Ngăn chi tiết (bấm vào một dòng):** mở bên phải, gồm các tab:

| Tab | Nội dung |
|---|---|
| Thông tin | Toàn bộ trường của bản ghi (+ khối riêng của từng màn) |
| (tab riêng) | Tùy màn: Chi tiết dòng, Loại suất & đơn giá, Tiêu chí (bộ kiểm tra ATTP), Hành trình (đơn hàng), Sự kiện giao (đơn giao), Nguyên liệu & an toàn (mẻ)… |
| Liên quan | Bản ghi liên quan theo nhóm (khách hàng, hợp đồng, đơn hàng, NCC, nguyên liệu, PO, lô, món, nhân viên); bấm để mở, "Xem tất cả →" để sang màn danh sách |
| Lịch sử xử lý | Dòng thời gian: tạo, sửa, gửi duyệt, quyết định duyệt, lịch sử phản ánh, tệp đính kèm |

**Tab Lịch sử (dòng thời gian – UI-6.14, áp cho mọi trang chi tiết và hồ sơ khách hàng / nhà cung cấp / nhân viên):**

- Bên trái là **dòng thời gian** nhóm theo ngày ("Hôm nay", "Hôm qua", "Thứ … dd/MM/yyyy"), mới nhất ở trên, giờ ở bên phải. Mỗi hoạt động là một câu: **người thực hiện** + việc đã làm + chứng từ (bấm số chứng từ để mở trang chi tiết). Việc do hệ thống / job tự làm ghi người là **Hệ thống**.
- **Màu chấm:** xanh lá = tạo · xanh dương = sửa · cam = gửi duyệt · xanh lá đậm = duyệt / chuyển trạng thái tiến lên · đỏ = từ chối, hủy, xóa · tím = tài liệu · xám = hệ thống tự làm · biểu tượng đơn hàng / phản ánh cho hoạt động của đơn, phản ánh liên quan. Chú thích màu ở khối bên phải.
- **Thay đổi** hiện thành thẻ nhỏ "Tên trường: ~~giá trị cũ~~ → **giá trị mới**" (tên trường tiếng Việt, mã đổi ra tên, Có / Không, số có dấu chấm nghìn, ngày dd/MM/yyyy). Quá 3 thay đổi → bấm "+ N thay đổi khác". Ý kiến duyệt hiện trong khung trích dẫn.
- Hoạt động của **chứng từ liên quan** (vd. với khách hàng: hợp đồng, đơn đặt suất, đơn giao, phản ánh) được gộp vào cùng dòng thời gian – chỉ những loại chứng từ bạn có quyền xem.
- **Lọc nhanh:** Tất cả · Thông tin · Trạng thái & duyệt · Hợp đồng, đơn, phản ánh · Tài liệu (số trong nút = số hoạt động); ô **Mọi người thực hiện** chọn một người hoặc "Hệ thống". Mỗi lần tải 20 hoạt động, bấm **Xem thêm 20 hoạt động cũ hơn** để xem tiếp.
- Bên phải là khối **Liên quan** (số chứng từ theo loại, 3 chứng từ mới nhất có nút **Mở**, "Mở màn" sang danh sách). Trên điện thoại khối này nằm trên dòng thời gian.

Chân ngăn: nút nghiệp vụ của màn + **Chỉnh sửa** (nếu được sửa) + **Đóng**. Phím `Esc` đóng hộp / ngăn đang mở.

**Sổ chỉ ghi thêm:** sổ kho, nhật ký nhiệt độ, chấm công, sổ bao bì, kết quả vệ sinh – **không có Sửa / Xóa**. Ghi sai thì ghi bút toán / dòng ngược lại hoặc hủy chứng từ gốc.

## 4. Tìm kiếm toàn cục

1. Gõ vào ô tìm kiếm trên cùng (không cần dấu: "don hang" tìm được "Đơn hàng").
2. Từ 1 ký tự: hiện **chức năng** khớp tên. Từ 2 ký tự: thêm **chứng từ / bản ghi** (khách hàng, hợp đồng, đơn hàng, NCC, nguyên liệu, PO, lô, món… – mỗi loại tối đa 5, theo quyền Xem).
3. Bấm một kết quả → mở màn và ngăn chi tiết của bản ghi. `Esc` xóa ô tìm.

Lỗi: *Từ khóa tìm kiếm phải từ … đến … ký tự*.

## 5. Chuông cảnh báo

> **Cách hiển thị chung (FIX-E2E-1.6):** ngày hiệu lực / ngày cần / ngày đặt… hiện **dd/MM/yyyy** (không kèm giờ); tham chiếu tới bản ghi đã xóa hiện **(đã xóa)** thay vì mã; danh sách mặc định chỉ hiện bản ghi **còn hiệu lực** (chip **Còn hiệu lực** – bỏ chip để xem cả bản ghi đã đóng), mới nhất lên đầu (phản ánh **Đã xử lý** vẫn nằm trong **Còn hiệu lực** cho tới khi **Đóng** – FIX-E2E-1.8); ngăn chi tiết không hiện mã kỹ thuật – nội dung dạng dữ liệu máy (JSON) gom vào mục **Dữ liệu kỹ thuật** thu gọn.

Bấm 🔔 → ngăn **Cảnh báo & công việc**, cập nhật mỗi 60 giây, theo quyền Xem và đơn vị đang chọn. Cảnh báo **gộp theo loại**, loại nghiêm trọng (đỏ) lên đầu; **số trên chuông = số loại cảnh báo**, rê chuột vào số để xem tổng số mục (FIX-E2E-1.6). Mỗi dòng có **Xử lý →** để mở màn liên quan. Số trên mục menu **Yêu cầu phê duyệt** = số việc chờ chính bạn duyệt.

### Thông báo sau khi bỏ bot

**Bot Telegram (Vận hành, Điều hành, Trợ lý) đã ngừng từ 21/12/2026 (D-208).** Không đổi bước, vai hay chốt chặn nào – chỉ đổi nơi nhận tin:
- Mọi tin trước đây bot gửi (nhắc việc, cảnh báo 🔴, chờ duyệt, kết quả duyệt, bản tin sáng / cuối ngày…) nay hệ thống ghi vào **thông báo web** cho đúng người nhận, kể cả người chưa từng liên kết bot.
- **Hộp Thông báo** trên web và **thông báo đẩy trên điện thoại** sẽ có khi bản nối Firebase xong (đang làm). Trong lúc chờ: theo dõi bằng **chuông 🔔**, **Việc của tôi** và **Trang chủ** như hiện tại.
- Việc hôm nay: **Trang chủ** (thay Thẻ ngày / Thẻ ca của bot). Duyệt: màn **Phê duyệt** (`wf-inbox`). Chấm công: **Việc của tôi** hoặc quét QR tại trạm (mở trang web `/cc`). Hỏi Trợ lý AI: khung chat trên web.
- Bot **Zalo** cho khách hàng giữ nguyên.

| Cảnh báo | Mở màn |
|---|---|
| Nguyên liệu dưới tồn tối thiểu | Số dư tồn kho `scm-inv-balance` |
| Yêu cầu chờ bạn duyệt (… đã quá hạn) | Yêu cầu phê duyệt `wf-inbox` |
| Phiếu nhập chờ kết luận QC | Phiếu kiểm tra QC `qc-inspection` |
| Lô nguyên liệu đang tạm giữ | Lô nguyên liệu `scm-lot` |
| Nhiệt độ ngoài ngưỡng (kể cả cảm biến IoT) | Nhật ký nhiệt độ `qc-temperature` |
| Phản ánh quá hạn xử lý / Phản ánh đang mở (người được Sửa Phản ánh) | Phản ánh khách hàng `log-complaint` |
| Lô sắp hết hạn | Lô nguyên liệu `scm-lot` |
| Kết quả yêu cầu của bạn (đã duyệt / từ chối trong 24 giờ) | Việc của tôi › Tin báo `hr-my` |
| Tin nhắn gửi lỗi | (màn tin nhắn ra đang ẩn – báo IT) |

## 6. Duyệt và hủy yêu cầu duyệt (dùng chung)

Mọi chứng từ cần duyệt đều đi qua **Yêu cầu phê duyệt** (`wf-inbox`) – xem `12_QUAN_LY_DUYET.md`. Người gửi:
- Theo dõi ở tab **Lịch sử xử lý** của chứng từ hoặc tab **Tất cả** của hộp duyệt.
- **Hủy yêu cầu**: chỉ người gửi, khi còn chờ duyệt, bắt buộc ghi lý do.
- **Người gửi không tự duyệt** (D-79): yêu cầu do bạn gửi không hiện trong *Chờ tôi duyệt*, hộp duyệt hiện nhãn **Bạn gửi – chờ người khác duyệt**; bấm Duyệt (vd. mở từ thông báo) báo *Bạn là người gửi yêu cầu này – cần người khác duyệt*. Áp cho **mọi cấp**, kể cả khi bạn có quyền duyệt loại đó (tài khoản quản trị được miễn).
- Sửa chứng từ sau khi đã gửi duyệt → *Nội dung chứng từ đã thay đổi sau khi gửi duyệt – gửi duyệt lại*.

## 7. In phiếu, tải tệp

- Nút **In** / **In phiếu** tải tệp PDF (hoặc Excel với biên bản giao hàng, thực đơn gửi khách, phiếu sản xuất…). Một số phiếu chỉ in được ở trạng thái nhất định: *Phiếu nhập … chưa có kết luận QC – chưa in được*, *Phiếu xuất … chưa ở trạng thái Đã xuất*, *Đối soát … còn Mở – chốt đối soát rồi mới in biên bản*.
- In hàng loạt (phiếu giao của cả chuyến): tối đa theo cấu hình – *In hàng loạt tối đa … phiếu / lần*.
- Phiếu in không còn mã QR mở bot (bot Telegram đã ngừng – D-208); mở lại phiếu bằng ô tìm kiếm đầu trang (gõ số chứng từ).

## 8. Mốc giờ tự động của hệ thống (giờ Việt Nam)

| Giờ | Việc hệ thống tự làm | Ảnh hưởng |
|---|---|---|
| 00:15 | Lô quá hạn dùng → **Hết hạn**, ghi hủy tồn | Kho, QC |
| 00:30 | Hợp đồng Hiệu lực quá ngày hết hiệu lực → **Hết hạn** | Kinh doanh |
| Mỗi giờ | Yêu cầu duyệt quá **mốc nghiệp vụ** (giờ nấu, 15:00 gửi NCC, ngày hiệu lực) → **Hết hạn** + báo người gửi; đơn khách lẻ **Mới** quá ngày nhận → **Hết hạn** (FIX-E2E-1.2) | Người gửi duyệt, Điểm phát |
| 07:00 | Bản tin sáng (thông báo – quản lý); việc của tôi + chờ tôi duyệt xem ở **Trang chủ** (thay Thẻ ngày – D-208) | Quản lý, mọi người có việc |
| 08:00 | Chốt **Vắng** các ca hôm qua không vào ca | Nhân sự |
| 16:00 | Nhắc người duyệt sắp nghỉ còn việc chờ duyệt (thông báo) | Người duyệt |
| 17:00 | Báo cáo cuối ngày (thông báo) | Quản lý |
| 19:00 | Nhắc nhân viên KD: đơn ngày mai chưa xác nhận (thông báo) | Kinh doanh |
| **20:00** | **Chốt đơn**: đơn Đã xác nhận của ngày mai → **Đã chốt**; sau giờ này mọi thay đổi đơn ngày mai phải qua duyệt | Kinh doanh, Kế hoạch |
| 20:30 | Tính **nhu cầu nguyên liệu (MRP)** ngày mai – phần thiếu thành yêu cầu mua chờ Mua hàng đưa vào phiếu mua (PM-1) | Kế hoạch, Mua hàng |
| 21:00 | Gửi nhân viên kho nguyên liệu cần cho ngày mai (thông báo) | Kho |
| 22:00 | Đóng lệnh sản xuất đã xong + **giải phóng giữ chỗ nguyên liệu còn lại** của lệnh các ngày trước (FIX-E2E-1.2) | Bếp, Kho |

Chỉ số theo ngày / tháng hiện **không chạy tự động** – quản trị bấm **Làm mới số liệu** trên màn KPI.

## 9. Mã chứng từ

Hệ thống tự sinh số, dạng `<tiền tố>-<YYMMDD>-<số>`:

| Tiền tố | Chứng từ |
|---|---|
| DH- / PN- / PX- / KK- / MH- / LS- / DG- / GH- / DM- / DC- / GD- | Đơn hàng / phiếu nhập / phiếu xuất / kiểm kê / yêu cầu mua / lệnh SX / lệnh đóng gói / đơn giao / đổi món / đổi ca / giao dịch kho tay (trước 19/11/2026 dùng chung `PH-`) – bảng đủ: 91_PHU_LUC.md §2 |
| HD- | Hợp đồng |
| KS- | Kế hoạch sản xuất (1 kế hoạch / ngày; trước 19/11/2026: `KH-`) |
| PO- | Đơn mua hàng |
| LO- | Lô nguyên liệu (kèm mã NCC; trước 19/11/2026: `NL-`) |
| ME- | Mẻ nấu |
| CX- | Chuyến xe (kèm mã xe) |
| VS- | Mẻ vệ sinh khay / hộp |
| PA- | Phản ánh khách hàng |
| DN- | Đơn nghỉ |
| XN- | Yêu cầu phê duyệt |

## 10. Lỗi chung thường gặp

| Thông báo | Ý nghĩa / cách xử lý |
|---|---|
| Bạn không có quyền {thao tác} trên màn hình {màn} | Thiếu quyền Thêm / Sửa / Xóa / In / Xuất – nhờ quản trị cấp trên ma trận quyền |
| Bạn không có quyền duyệt loại yêu cầu này | Thiếu mục "Phê duyệt › …" tương ứng |
| Không tìm thấy bản ghi (hoặc đã xóa) | Dữ liệu đã đổi – tải lại trang (F5) |
| Chỉ {thao tác} khi {chứng từ} ở trạng thái {A} (hiện tại: {B}) | Thao tác không hợp với trạng thái hiện tại – xem bảng trạng thái của màn |
| … chỉ tạo / đổi trạng thái qua thao tác nghiệp vụ (…) | Không sửa trực tiếp được – dùng nút nghiệp vụ trên màn |
| Lý do là bắt buộc (3–1000 ký tự) / Nhập lý do hủy (tối thiểu 3 ký tự) | Mọi thao tác Hủy / Từ chối / Thanh lý đều phải ghi lý do |
| Tệp vượt quá … MB / Không nhận tệp … | Tệp đính kèm tối đa 20 MB, chỉ pdf, jpg, png, xlsx, docx |
| Màn hình trắng / "Không tải được dữ liệu" | Mạng chập chờn – F5; còn lỗi thì chụp màn hình gửi IT |

## Nút "?" – Hướng dẫn sử dụng ngay trên màn (AI-22.3, 28/11/2026)

- Mọi màn có nút **?** cạnh tiêu đề → ngăn **Hướng dẫn sử dụng** mở bên phải (điện thoại: tấm trượt từ dưới lên), 3 tab:
  - **Các bước** – từng bước của màn; bấm **Chỉ cho tôi** để hệ thống tô viền đúng chỗ trên màn.
  - **Câu hỏi thường gặp** – bấm câu hỏi để xem trả lời.
  - **Hỏi Trợ lý điều hành** – hỏi trợ lý AI về màn đang mở (trả lời theo hướng dẫn, có nêu nguồn; trợ lý tắt thì 2 tab kia vẫn dùng được).
- Cuối ngăn: **Hướng dẫn có giúp được không? Có / Chưa** (góp ý để bổ sung) và **Mở toàn bộ hướng dẫn**.
- **Thư viện**: menu **Tài liệu & Tri thức › Hướng dẫn sử dụng** (màn riêng, ngang Kho tri thức – mọi tài khoản nội bộ) – mục lục theo nhóm, **Màn tôi dùng | Tất cả**, nhãn **Mới**, ô tìm (gõ không dấu được), dải **Có gì mới**; trong trang có **Mở màn**, **In / tải PDF**, **Hỏi Trợ lý điều hành**, mục lục.
- Hướng dẫn tự cập nhật theo mỗi bản phát hành (người dùng không sửa được trực tiếp).
