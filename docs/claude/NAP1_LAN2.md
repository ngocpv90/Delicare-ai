# NAP-1 – Sổ làn 2 (màn hình, đối chiếu, số đầu kỳ, hướng dẫn chạy thật)

Nhánh `feat/NAP-1-lan2`, tách từ `b0676754` "NAP-1.0 hop dong". DB `AppDelicare_NAP2`, API 5202, web 4202. Làn 1 là bên gộp.

| Mục | Trạng thái |
|---|---|
| 1.8 Giao diện | Xong phần làn 2, đã thử đủ 4 đợt với API thật của làn 1 (mục 8) |
| 1.7 Đối chiếu, lịch sử | Xong phần làn 2 (`d79bf546`), đã chạy với 4 đợt nạp thật |
| 1.5 Ghi đợt 4 | Xong phần làn 2 (`e5c14508`), đã chạy qua `Approve` thật |
| 1.9 (b) Hướng dẫn nạp trên product | Xong: `docs/claude/GOLIVE_NAP_DU_LIEU.md`. Lệnh `docker` chưa chạy thử (máy dev không có Docker) |

## 1. Việc cần làn 1 làm
1. **Tên menu**: bỏ chữ "(Excel)" ở mục `#/sys-import` (nguồn CodeGen `Seeds.Menu5.cs`, `catalog.js` sinh theo) – mockup và màn mới là "Nhập dữ liệu gốc".
2. **Đường vào cho người của bộ phận và người duyệt**: menu `sys-import` chỉ nhóm Quản trị hệ thống thấy. Người khác mở bằng liên kết được, vì màn nằm trong danh sách mở chung của giao diện. Đề xuất: cấp **Xem** mục menu này cho nhóm có quyền Nhập ít nhất một bảng và cho người duyệt.
3. **Quyền Nhập**: trên bản sao dữ liệu dev, **không nhóm nào** có cờ Nhập ở các màn danh mục, Nhân viên, Chấm công. Nếu seed không cấp thì chỉ quản trị nạp được, và nút nhập ở hai màn kia bị ẩn. Cần seed cờ Nhập theo cột "Người nhập" của mockup.
4. **Hộp Phê duyệt**: dòng `MASTER_IMPORT` nên có `summary.openLink = "sys-import?batch=<BatchId>"` và `canBulk = false`. Thiếu `openLink` thì giao diện tự ghép từ `businessId`.
5. `Load` / `Approve` trả `loaded = false`: giao diện hiện `responseMessage` rồi mở lại lần nạp, nên `responseMessage` phải là câu người dùng đọc được.

6. **Bộ đọc** đưa cho bộ ghi bảng 22, 23 và các bảng đối chiếu **mã** đã đổi, không đưa chữ: dạng hàng, bữa, loại khay. `Contract.Name` giữ đúng số hợp đồng giấy trong tệp.
7. **Tệp đã nạp** lưu ở `DocumentFile` với `Id = BatchId`: mục "Vai trên hệ thống" của đối chiếu đọc lại cột vai trò từ tệp này (GAP-NAP-2: DB không có cột).

8. **Mục 3 ở trên đã xong**: seed của làn 1 (`732f11dc`) cấp quyền Nhập cho các nhóm. Mục 1 (bỏ chữ "(Excel)") và mục 2 (ai thấy menu) vẫn còn.
9. **Commit sửa `Name = no`** ở `MasterImportWriters.Linked.cs`. Trên `ad7457ad`, gửi duyệt đợt 3 bị chặn: "Đếm lại bảng Hợp đồng: tệp 1 dòng, hệ thống 0 dòng", vì tên ghi là "Hợp đồng <số>". Làn 1 đang sửa dở trong worktree, em không đụng.

## 2. Quyết định (3 phương án, chọn 1)
**Q1 – API nhập Excel cũ (`ImportExcel/Import`)**
- a) Chặn mọi loại, trừ Nhân viên và máy chấm công. **← chọn**: hết đường nạp vòng qua bước kiểm tra và duyệt.
- b) Chỉ chặn trên hệ thống chạy thật: bản thử và bản thật khác nhau, dễ sót lỗi.
- c) Xóa hẳn API: hỏng nút nhập của màn Nhân viên và trang Khách.
- Ảnh hưởng: `tools/real1/01-import.mjs` (dựng dữ liệu thử) không còn nạp được qua API này. Trang Khách dùng API riêng, không đổi.

**Q2 – Thẻ trên điện thoại**
- a) Theo đúng mockup, tắt phần tự xếp cột của khung chung cho riêng bảng của màn này. **← chọn**
- b) Để khung NET-1 tự xếp: nhãn trạng thái nằm riêng một dòng trên tên bảng, khác mockup.
- c) Sửa khung chung: ảnh hưởng mọi màn khác.

**Q3 – Duyệt ở hộp Phê duyệt chung**
- a) Chỉ có nút "Mở để duyệt". **← chọn**: máy chủ từ chối duyệt tại hộp vì thiếu ô sao lưu.
- b) Thêm ô sao lưu ngay tại hộp: người duyệt không xem từng số khác thường.
- c) Giữ nút Duyệt rồi báo lỗi: thừa một bước.

**Q4 – Đối chiếu "Số dòng"**
- a) So số dòng trong tệp với số dòng trong DB **đã ghi vào nhật ký lúc nạp**. **← chọn**: sau khi dùng thật, người dùng thêm bản ghi thì mục này không bị báo sai.
- b) Đếm lại DB mỗi lần mở: vài ngày sau luôn lệch.
- c) Chỉ báo "đã nạp": không phát hiện được dòng rơi.

**Q5 – "Vai trên hệ thống"**
- a) Đọc cột vai trò từ tệp đã nạp. **← chọn**
- b) Đếm mọi nhân viên chưa có tài khoản: báo thừa công nhân không dùng phần mềm.
- c) Thêm cột vào DB: cần anh duyệt.

**Q6 – Loại giao dịch của tồn đầu kỳ**
- a) `RECEIPT`, `ReferenceType = OpeningStock`. **← chọn**
- b) `ADJUSTMENT`: bị đẩy sang chứng từ kế toán "Kho khác", trùng với số dư kế toán đã có.
- c) Loại giao dịch mới: phải sửa mọi báo cáo kho.

**Q7 – Hàng thô tồn đầu kỳ còn phải sơ chế**
- a) Lúc nạp tự lập phiếu sơ chế nháp: có phiếu mà chưa ai giao hàng.
- b) Hiện ở *Việc kho hôm nay › Nhận hàng*, nhóm "Đã nhận – còn việc"; kho bấm **Giao sơ chế** như hàng mới nhận. **← chọn**
- c) Cho xuất thẳng cho bếp: bỏ qua cân hao hụt.
- Lô nhập **trước** ngày `Prep:FullSince` xuất thẳng được theo quy tắc đang có. Ngày nhập để trống = ngày duyệt, nên lô đi qua sơ chế.

**Q8 – Khay đang ở khách**
- a) Ghi khay ở khách, kèm một dòng bù vào kho cùng số lượng để số khay trong kho đúng bằng số trong tệp. **← chọn**: sổ khay chỉ ghi thêm, số cuối đúng.
- b) Chỉ ghi khay ở khách: số khay trong kho bị trừ oan.
- c) Sửa cách tính tồn khay: ảnh hưởng màn khay đang dùng.

**Q9 – Nạp đợt 4 lần hai**
- a) Chặn khi đã có tồn đầu kỳ hoặc khay đầu kỳ. **← chọn**: sai thì sửa bằng kiểm kê.
- b) Ghi thêm phần chênh: khó truy.
- c) Đảo toàn bộ rồi nạp lại: hỏng khi hàng đã xuất.

**Q10 – Bật / tắt nạp lần đầu trên máy chủ**
Compose chưa đưa `MasterImport:InitialLoadEnabled` vào container, nên trên máy chủ không bật được.
- a) Thêm biến `MASTER_IMPORT_INITIAL_LOAD` (mặc định `false`) vào 3 compose và tệp `.env` mẫu. **← chọn**: bật tắt chỉ sửa `.env`.
- b) Sửa `appsettings.json` rồi dựng lại: phải đẩy code hai lần, dễ quên tắt.
- c) Đặt công tắc trên màn: thêm chỗ lưu trong DB, thêm quyền.

## 3. Khác mockup, có chủ ý
- Đợt 1, 2 chỉ hiện 3 bước vì không có bước Duyệt.
- Người duyệt thấy "Món · dòng công thức" (mockup "Món · công thức"), vì số trả về là số dòng.
- Đối chiếu có thêm nút **Nhập số kế toán**, vì hợp đồng cần số này để so tồn đầu kỳ.
- Số trên tab Đối chiếu chỉ đếm mục **Chưa đạt**, không đếm mục chờ nạp.

## 4. Bằng chứng 1.8
- Ảnh 8 trạng thái × 1366 / 820 / 390: `docs/uat-e2e/2026-12-25/NAP-1.8/`. **Dữ liệu trong ảnh là giả**, chỉ nằm trong script kiểm thử, không nằm trong mã ứng dụng.
- Kịch bản bấm 20 bước với dữ liệu giả: 20 đạt, 0 lỗi JS, 0 lỗi máy chủ.
- `responsive-audit`: `sys-import` 8 lượt (màn báo chưa có API và trang tải tệp), `wf-inbox` 4, `hr-attendance` + `adm-employee` 16; 0 lỗi. Các trạng thái có dữ liệu của `sys-import` **chưa quét** bằng công cụ này.
- Test máy chủ: nhóm Import 16/16, Bot3Backend 4/4. Không chạy `dotnet test` toàn bộ (theo lệnh anh).
- Trên `AppDelicare_NAP2` em đã bật cờ Nhập của nhóm `uat.fin-hr` ở Chấm công và Nhân viên để thử nút. DB khác không đổi.

## 5. Bằng chứng 1.7
- Gọi API thật bằng `uat.fin-it`: `GetReconcile` trả đủ 8 mục ở trạng thái chờ, `GetHistory` trả danh sách rỗng; 0 lỗi JS, 0 lỗi máy chủ.
- Hợp đồng đã chấm dứt không đếm. Giá và hợp đồng kiểm tại ngày muộn hơn giữa hôm nay và ngày chạy thật.

## 6. Bằng chứng 1.5
- Test: MasterImport 11/11 (có test ghi vào SQL Server LocalDB rồi hoàn tác), sơ chế + việc kho 77/77, tương thích 2022 + cú pháp giao diện + menu + sổ kho 31/31.
- Trình duyệt, `uat.ops-wh`, 2 lô thử: lô còn hạn → Giao sơ chế → Hoàn tác → trở lại chờ giao; lô hết hạn hiện lý do, không có nút giao. 0 lỗi JS. Hai lô thử đã xóa khỏi `AppDelicare_NAP2`.
- `responsive-audit`: `scm-today` 8/8, `scm-inv-balance` 8/8. Ảnh: `docs/uat-e2e/2026-12-25/NAP-1.5/`.
- Có sẵn từ trước, không sửa: lô thô tạo tay không có phiếu nhận và không phải tồn đầu kỳ vẫn không có đường giao sơ chế trên màn này.

## 7. Bằng chứng ghép thử hai làn và 1.9 (b)
Ghép thử `feat/NAP-1-lan2` (`e5c14508`) với `feat/NAP-1` (`732f11dc`) ở thư mục tạm, không commit:
- Không xung đột; build 0 lỗi; test MasterImport + menu + tương thích 2022: 64/64.
- Trình duyệt, `uat.fin-it`, API thật, tệp [DEMO] từ `MasterImportBook` của làn 1, DB `AppDelicare_NAP2`: đợt 1 nạp 12 dòng, đợt 2 nạp 11 dòng (1 số cần xác nhận phải ghi lý do), đếm lại khớp cả 13 bảng; Đối chiếu và Lịch sử ra đúng số; 0 lỗi JS, 0 lỗi máy chủ.
- Lỗi tìm ra và đã sửa: tệp bị từ chối thì lý do chỉ hiện thoáng qua. Nay nằm lại trên trang tải tệp.
- Dựng DB trống bằng `db-init.sh` của bản ghép: xong sau 87 giây, 0 lỗi, kiểm menu / quyền 0 lệch. Số liệu "tự có" trong hướng dẫn lấy từ DB này.
- 9 câu SQL kiểm sau nạp chạy được trên DB trống và `AppDelicare_NAP2`. Câu 6, 8 chưa có dữ liệu đợt 4 để đối chiếu số.
- Ảnh: `docs/uat-e2e/2026-12-25/NAP-1.9/` (dữ liệu [DEMO]).

## 8. Chạy thử đợt 3, 4 trên bản gộp
`feat/NAP-1` (`ad7457ad`) + `feat/NAP-1-lan2` (`1e72d2f6`) + dòng sửa `Name = no` ở mục 1.9, thư mục tạm, DB `AppDelicare_NAP2`, tệp [DEMO]:

| Bước | Kết quả |
|---|---|
| `uat.fin-it` tải, gửi duyệt đợt 3 (16 dòng), đợt 4 (4 dòng) | Đạt. Người nạp không thấy nút duyệt |
| `uat.coo` mở từ hộp Phê duyệt, tích sao lưu, duyệt và nạp | Đạt. Đếm lại khớp cả 10 bảng |
| Nhập số kế toán 2.440.000 rồi 2.500.000 | Đạt, rồi lệch -60.000 đ, đúng |
| Nạp lại đợt 4 | Bị chặn, có lý do |
| Hàng thô tồn đầu kỳ | Hiện ở Việc kho hôm nay, chờ giao sơ chế |
| Câu SQL 6, 7, 8 của hướng dẫn | 2 lô, 2.440.000 đ; 0 lô lệch sổ; khay 500 trong kho, 200 ở khách |

0 lỗi JS, 0 lỗi máy chủ. Các mục đối chiếu còn "Chưa đạt" là do dữ liệu dev cũ trong DB thử.

**Chưa làm:** diễn tập một ngày trên DB trống (1.9 a, làn 1); tệp thật cỡ lớn; `dotnet test` toàn bộ (theo lệnh anh); SQL Server 2022 thật.

---

SẴN SÀNG GỘP 85b00d49
