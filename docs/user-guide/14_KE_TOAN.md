---
screens: [acc-voucher, crm-reconciliation, crm-billing, acc-amis-code, acc-amis-recon, acc-period]
roles: []
updated: 2026-12-18
---
# 14 – Kế toán (kết nối MISA AMIS)

Viết theo code ACC-1 … ACC-8 (D-131, 26/11/2026). Delicare tự lập chứng từ từ nghiệp vụ đã xong; Kế toán chỉ xử lý dòng lỗi, gửi sang AMIS (hiện bằng file Excel mẫu AMIS – gửi qua API làm ở ACC-7), rồi khóa kỳ. Hạch toán, hóa đơn, công nợ, giá vốn chính thức làm trên **AMIS**.

## 1. Bạn là ai

- Nhóm quyền **FIN-ACC – Kế toán**: Thêm / Sửa / Xóa / Nhập + In / Xuất cả 5 mục nhóm **Kế toán**; xem (In / Xuất) Trả hàng NCC, Định mức bao bì.
- **CEO / COO**: xem (In / Xuất) nhóm Kế toán; **COO duyệt** mở lại đối soát đã chốt và mở khóa kỳ.
- **SAL-HEAD – Trưởng KD**: Bảng kê thanh toán (gửi khách xác nhận).
- Thông báo (bot Điều hành đã ngừng – D-208): 07:30 tóm tắt chứng từ của tháng; 08:00 từ ngày 5 nhắc khóa kỳ tháng trước.

## 2. Màn hình được dùng

Nhóm **Kế toán** còn 3 màn (ACC-UI-1, D-204): Chứng từ kế toán · Bảng kê thanh toán · Chốt sổ tháng. Ba màn dùng chung ô kỳ **‹ Tháng MM/YYYY ›** (mặc định: ngày 1 – 15 mở tháng trước, từ ngày 16 mở tháng này) và dải tiến độ một hàng ở đầu trang.

| Menu › Mục | screen-id | Dùng để |
|---|---|---|
| Kế toán › Chứng từ kế toán | `acc-voucher` | Việc theo nguyên nhân (Cần xử lý), tải Excel mẫu AMIS theo lượt, đánh dấu đã lập cả lượt, lịch sử tải / gửi AMIS |
| Kinh doanh › Đối soát suất ăn | `crm-reconciliation` | Kiểm đơn chênh lệch (bắt buộc lý do lỗi Delicare), **Chốt N đơn – số tiền** trước khi lập bảng kê (DSX-1, D-176) |
| Kế toán › Bảng kê thanh toán | `crm-billing` | Bảng kê tháng từng khách → khách xác nhận → phiếu bán tháng sẵn sàng. Đơn của **ngày ăn chưa tới** ghi riêng "Chưa tới ngày ăn: N đơn" – không tính là chờ đối soát, không chặn Sẵn sàng (FIX-E2E-1.3) |
| Danh mục › Danh mục AMIS (thẻ) | `sys-catalog?card=amis` → `acc-amis-code` | Nhận danh mục AMIS (Excel), ghép mã Delicare theo mã AMIS, xuất mã cần tạo trên AMIS. Nút **Nhập danh mục ›** ở Chứng từ kế toán mở thẳng màn này |
| Kế toán › Chốt sổ tháng | `acc-period` | 4 tab: **Điều kiện khóa** (6 điều kiện, ai làm) · **Đối chiếu AMIS** (8 chỉ tiêu – link cũ `acc-amis-recon` mở tab này) · **Các kỳ** · **Chứng từ điều chỉnh**. Chỉ **Kế toán trưởng** khóa kỳ; xin mở khóa (COO duyệt) |
| Điều hành › Giá vốn & lãi gộp | `cost-meal` | Giá vốn suất theo khách / món / ngày của **cả tháng**; dòng phạm vi đầu trang: số đơn đã chốt đối soát + doanh thu chốt (trước VAT – bằng tiền suất ăn của Bảng kê), đơn chốt chưa tính giá vốn, đơn còn tạm tính (KTS-1) |
| Sản xuất › Kế hoạch sản xuất (chỉ xem) | `prod-plan` | Xem giá thành thực tế theo kế hoạch / lệnh sản xuất – tab **Chênh lệch & giá thành** (KTS-1, ACC-E23-1) |
| Kinh doanh › Phản ánh khách hàng (chỉ xem) | `log-complaint` | Phản ánh Thiếu suất / Hỏng / Không đạt nhiệt độ có đơn → **Ghi giảm trừ** vào đối soát (KTS-1, CS-E21-2) |
| Phê duyệt › Mở lại đối soát | `wf-inbox?type=crm-recon-reopen` | (COO) duyệt mở lại đối soát đã chốt |
| Phê duyệt › Mở khóa kỳ | `wf-inbox?type=acc-period-unlock` | (COO) duyệt mở khóa kỳ |

## 3. Việc trong tháng

| Khi nào | Việc | Màn |
|---|---|---|
| Đầu kỳ / khi AMIS đổi danh mục | Nhập danh mục AMIS, ghép mã, tạo mã còn thiếu trên AMIS | Khớp mã AMIS |
| Hằng ngày (07:30 thông báo) | Xử lý tab Cần xử lý theo nguyên nhân (Giao việc cho bộ phận khác), tải Excel AMIS các chứng từ Sẵn sàng → nhập vào AMIS → Đánh dấu cả lượt đã lập | Chứng từ kế toán |
| Ngày 1 – 5 tháng sau | Gửi khách xác nhận bảng kê (thư / đã gửi tay), ghi nhận khách xác nhận / phản hồi lệch; 09:00 hằng ngày hệ thống nhắc khách đã gửi quá 3 ngày chưa phản hồi | Bảng kê thanh toán |
| Trước khi khóa | Nhập số AMIS (Excel mẫu / nhập tay), xử lý dòng lệch | Chốt sổ tháng › Đối chiếu AMIS |
| Hạn ngày 10 tháng sau | Kế toán trưởng khóa kỳ khi đủ điều kiện | Chốt sổ tháng › Điều kiện khóa |

## 4. Thao tác từng bước

### 4.1 Khớp mã AMIS
1. Trên AMIS: Danh mục › (Vật tư hàng hóa / Đơn vị tính / Khách hàng / Nhà cung cấp / Kho) › Xuất khẩu ra Excel.
2. Bấm **Nhập danh mục (Excel)** → chọn loại (hoặc để tự nhận) → chọn tệp → **Nhập**. Mỗi lần nhập thay bản cũ của loại đó.
3. Lọc **Cần xử lý**: *Chưa có trên AMIS* (tạo trên AMIS – nút **Xuất mã cần tạo**), *Lệch tên / đơn vị*, hoặc **Ghép mã** (đổi mã Delicare theo mã AMIS – nguyên liệu, khách, NCC).

### 4.2 Chứng từ kế toán (ACC-UI-1)
1. Chọn kỳ ‹ Tháng ›. Dải đầu trang: *n / N đã lập trên AMIS* · Cần xử lý · Sẵn sàng · Chờ lập · hạn chốt sổ (còn n ngày / quá hạn).
2. 5 tab theo bước: **Cần xử lý** → **Sẵn sàng gửi** → **Chờ lập trên AMIS** → **Đã lập** · **Tất cả** (lọc loại chứng từ, tuần, ô tìm). Link cũ `acc-voucher?tab=sale` / `purchase`… mở tab Tất cả.
3. Tab **Cần xử lý** hiện **mỗi nguyên nhân 1 dòng** (số chứng từ bị chặn, giá trị, ai sửa), chia 2 khối: *Kế toán tự xử lý* (Chưa nhận danh mục AMIS → **Nhập danh mục ›**, mã chưa có trên AMIS → **Xuất danh sách mã cần tạo**, Bảng kê chưa được khách xác nhận → **Bảng kê ›**) và *Chờ bộ phận khác* (Còn đơn chờ đối soát – NV kinh doanh, Phiếu nhận thiếu đơn giá / Phiếu xuất không gắn ca – NV kho…) có nút đi tới chỗ sửa và **Giao việc**. Bấm số chứng từ để xem đúng các chứng từ của nguyên nhân đó. Sửa một chỗ, cả nhóm tự hết lỗi.
4. Nút chính **Tải Excel AMIS (n)** tải mọi chứng từ Sẵn sàng (hoặc tích chọn ở thanh chân trang). Mỗi lần tải là **một lượt**: tab **Chờ lập trên AMIS** gom theo lượt – **Tải lại tệp** của lượt, sau khi nhập vào AMIS bấm **Đánh dấu cả lượt đã lập** (không phải tích từng dòng).
5. Nút ⋯: Đánh dấu đã lập (chọn tay) · **Lịch sử tải / gửi AMIS** · Chốt sổ tháng › · **Bảng công tháng (Chấm công)** (Bảng công không còn nằm trong danh sách chứng từ) · Gửi qua kết nối AMIS (chưa bật).
6. Bấm dòng → trang chi tiết toàn màn, ‹ n / N › để sang chứng từ kế tiếp; dòng hàng thiếu mã có nhãn *chưa có trên AMIS*. Nghiệp vụ gốc sửa / hủy sau khi gửi → dòng **Đã sửa – cần điều chỉnh**.

### 4.2b Đối soát suất ăn – chốt trước bảng kê (DSX-1, D-176)
Mở **Đối soát suất ăn**: màn vào thẳng tab **Có chênh lệch**. Kiểm từng đơn (khách nhận ≠ đặt hoặc có lỗi Delicare – lỗi > 0 bắt buộc chọn lý do) → chọn dòng → **Xác nhận N đơn**. Khối **Việc đối soát** có nút **Chốt N đơn – số tiền** (chốt mọi đơn đã xác nhận trong kỳ; ghi chú bắt buộc khi chênh lệch vượt ngưỡng). Khối **Doanh thu đối soát** cho biết đã chốt / chờ chốt / còn treo; bảng kê tháng chỉ lấy đơn **đã chốt** (số Đã chốt của tháng = tổng tiền suất ăn trên Bảng kê tháng cùng kỳ). Biểu đồ và 2 khối Điểm giao hụt / Lý do lỗi bấm được để lọc bảng. Chi tiết: `10_DIEM_PHAT.md` mục 4.2.

### 4.2c Ghi giảm trừ từ phản ánh khách (KTS-1, CS-E21-2)
1. Mở **Phản ánh khách hàng** (hoặc trang chi tiết phản ánh) → phản ánh **Thiếu suất / Hỏng / Không đạt nhiệt độ** có đơn gốc, chưa Đóng → nút **Ghi giảm trừ**.
2. Form **Ghi suất thực tế phục vụ** của đơn mở sẵn: lý do lỗi Delicare theo phân loại phản ánh, ghi chú "Giảm trừ theo phản ánh PA-…". Nhập **Suất trả lại / hủy do lỗi Delicare** = số suất giảm trừ → **Lưu đối soát**. Số tính tiền = khách nhận − suất lỗi → Bảng kê trừ tương ứng.
3. Đối soát của đơn **đã chốt** → hệ thống báo và mở **Đối soát suất ăn**: gửi **Mở lại** (COO duyệt) rồi ghi giảm trừ.
4. Muốn giao bù suất (thay vì trừ tiền) → **Tạo đơn bù** (Trưởng KD).

### 4.3 Bảng kê thanh toán (bước 4 – khách xác nhận)
1. Tab theo trạng thái: **Chờ đối soát** (người làm: NV kinh doanh – nút Mở Đối soát / Giao việc) → **Sẵn sàng gửi** → **Chờ khách xác nhận** (cột *Đã chờ n ngày*, nhãn *đã nhắc*) → **Khách phản hồi lệch** → **Đã xác nhận** · Tất cả. Lọc KD phụ trách, Lệch tháng trước (⚠ ±%). Dòng tổng cuối bảng.
2. Tích khách (hoặc bấm nút chính **Gửi khách xác nhận (n)**) → chọn **kênh**: gửi thư (khi đã bật gửi thư) hoặc **Đã gửi tay** qua Zalo / giấy / điện thoại / trực tiếp, ghi chú tùy chọn. Khách chuyển sang *Chờ khách xác nhận*.
3. Khách chưa phản hồi **sau 3 ngày** → 09:00 hằng ngày hệ thống nhắc (thông báo; khách có thư kế toán thì gửi lại thư), dòng có nhãn *đã nhắc*.
4. Khách đồng ý → **Ghi nhận khách xác nhận** (chọn kênh khách xác nhận); khách báo lệch → **Phản hồi lệch** (nội dung bắt buộc) → sửa đối soát (đối soát đã chốt: **Mở lại** – COO duyệt) rồi gửi lại.
5. Khách đã xác nhận → phiếu bán tháng của khách thành **Sẵn sàng** ở Chứng từ kế toán. Bấm dòng → trang chi tiết bảng kê ‹ k / N › (theo buổi, lịch sử gửi / xác nhận, thư kế toán khách), Excel / PDF.

### 4.4 Chốt sổ tháng › Đối chiếu AMIS
1. Mở **Chốt sổ tháng** → tab **Đối chiếu AMIS** (hoặc nút **Đối chiếu AMIS ›** ở điều kiện 6). **Tải Excel mẫu** (8 chỉ tiêu) → điền cột **Số AMIS** → **Nhập sổ AMIS**; hoặc gõ số → **Lưu**.
2. Cột **Kết quả**: *Khớp* · *Lệch – còn chứng từ* · *Lệch do giá xuất* (chỉ để biết – giá vốn chính thức lấy AMIS) · *Lệch* · *Chờ kiểm kê*.

### 4.5 Chốt sổ tháng › Điều kiện khóa và khóa kỳ
1. Tab **Điều kiện khóa** liệt kê **6 điều kiện theo thứ tự làm**, mỗi dòng có nhãn Đạt / Chặn / Cảnh báo, hiện trạng, **ai làm** và nút đi tới chỗ xử lý (+ **Giao việc** cho bộ phận khác): (1) đối soát mọi đơn đã chốt – NV kinh doanh · (2) bảng kê mọi khách phát sinh đã được xác nhận · (3) kiểm kê cuối tháng ghi sổ mọi kho – Quản lý kho · (4) không còn chứng từ lỗi / cần điều chỉnh · (5) mọi chứng từ đã gửi và đã lập trên AMIS · (6) đối chiếu số liệu với AMIS khớp (**cảnh báo** – chưa khớp vẫn khóa được khi ghi lý do).
2. Chỉ **Kế toán trưởng** (quyền Sửa trên Chốt sổ tháng) thấy nút **Khóa kỳ MM/YYYY**; nhân viên kế toán thấy thông báo "Kế toán trưởng khóa kỳ". Khóa khi còn cảnh báo → bắt buộc nhập lý do.
3. Cần sửa kỳ đã khóa → ⋯ **Xin mở khóa kỳ này** (lý do bắt buộc) → COO duyệt; hoặc để hệ thống lập **chứng từ điều chỉnh ĐC-…** (tab Chứng từ điều chỉnh). Tab **Các kỳ**: lịch sử khóa / mở.

## 5. Trạng thái

| Đối tượng | Trạng thái |
|---|---|
| Chứng từ kế toán | Cần xử lý (theo nguyên nhân) · Sẵn sàng gửi · Chờ lập trên AMIS (theo lượt tải) · Đã lập trên AMIS · Đã sửa – cần điều chỉnh |
| Bảng kê khách | Chờ đối soát · Sẵn sàng gửi · Chờ khách xác nhận (đã gửi thư / gửi tay) · Khách phản hồi lệch · Đã xác nhận |
| Kỳ kế toán | Đang mở · Đã khóa (· Chờ duyệt mở khóa) |
| Đối chiếu AMIS | Khớp · Lệch – còn chứng từ · Lệch do giá xuất · Lệch · Chưa có số AMIS · Chờ kiểm kê |

## 6. Lỗi / cảnh báo thường gặp

| Thông báo | Cách xử lý |
|---|---|
| Chưa nhận danh mục AMIS – nhập ở Khớp mã AMIS | Làm 4.1 trước |
| Chưa có trên AMIS: … | Tạo mã trên AMIS hoặc Ghép mã, nhập lại danh mục |
| Kỳ kế toán tháng MM/yyyy đã khóa – không … | Xin mở khóa kỳ (COO duyệt) hoặc lập chứng từ điều chỉnh ở kỳ đang mở |
| Tệp không đúng mẫu – cần cột «Mã chỉ tiêu» và «Số AMIS» | Tải lại Excel mẫu ở Chốt sổ tháng › Đối chiếu AMIS |
| Tính năng chưa được nâng cấp – … ACC-7 | Dùng file Excel cho tới khi có kết nối API AMIS |

## 7. Liên quan màn khác

- **Quản lý Kho › Nhận hàng** – danh sách phiếu nhận (`scm-gr`, `05_KHO.md` mục 4.2 – chỉ tra cứu, KHO-3.6): tìm theo số phiếu, NCC, **số hóa đơn NCC**, số đơn mua, mặt hàng; tab Đã nhập kho = phiếu đã ghi sổ (sinh chứng từ **Nhập mua**); cột Cân nhận / Nhập kho để đối chiếu với hóa đơn NCC. Kế toán không nhận hàng, không kết luận QA.
- **Kho › Trả hàng NCC** (`05_KHO.md`): phiếu trả đã ghi sổ → chứng từ **Trả lại hàng mua** (đối tượng = NCC).
- **Đóng gói & Giao hàng › Định mức bao bì** (`08_DONG_GOI.md`): phiếu xuất bao bì theo ca → chứng từ **Xuất bao bì** theo buổi.

## 8. Chứng từ kho (KHO-4, D-185) – `scm-docs`
- Quản lý Kho › **Chứng từ kho** thay các mục Nhận hàng, Xuất kho, Chuyển kho, Kiểm kê, Trả NCC cũ: mỗi loại 1 tab (chỉ tab bạn có quyền xem – Kế toán không có tab Hủy hàng). Lọc Kho / Trạng thái / Ngày, **Xuất Excel** theo tab; bấm dòng mở chi tiết phiếu (duyệt kiểm kê cấp 2 vẫn ở Phê duyệt).

## 9. Tồn kho (KHO-4.6, D-187) – `scm-inv-balance`
- Quản lý Kho › **Tồn kho**: tab **Theo mặt hàng** có cột **Giá trị (đ)** (tồn thực × đơn giá lô – chỉ hiện cho vai có quyền xem giá NCC, Kế toán có), tab **Theo lô**, tab **Sổ kho** (mọi giao dịch 90 ngày: chứng từ bấm mở được, loại, nhập / xuất, **người làm**).
- **Xuất Excel** (đầu trang): danh sách đang xem · Dưới tối thiểu · Tồn theo lô; tick nhiều dòng → **Xuất Excel n**.
- Bấm dòng → trang chi tiết mặt hàng: dải số có **Giá trị**, tab Biến động = sổ kho của mặt hàng ở kho đó. Kế toán chỉ xem – không chuyển / hủy / kiểm kê.
