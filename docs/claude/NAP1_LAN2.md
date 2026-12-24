# NAP-1 – Sổ làn 2 (màn hình, đối chiếu, số đầu kỳ, hướng dẫn chạy thật)

Nhánh `feat/NAP-1-lan2`, tách từ `b0676754` "NAP-1.0 hop dong". DB `AppDelicare_NAP2`, API 5202, web 4202. Làn 1 là bên gộp.

| Mục | Trạng thái |
|---|---|
| 1.8 Giao diện | Xong phần làn 2, thử bằng dữ liệu giả theo hợp đồng. **Chưa thử với API thật của làn 1** |
| 1.7 Đối chiếu, lịch sử | Chưa làm |
| 1.5 Ghi đợt 4 | Chưa làm |
| 1.9 (b) Hướng dẫn nạp trên product | Chưa làm |

## 1. Việc cần làn 1 làm
1. **Tên menu**: bỏ chữ "(Excel)" ở mục `#/sys-import` (nguồn CodeGen `Seeds.Menu5.cs`, `catalog.js` sinh theo) – mockup và màn mới là "Nhập dữ liệu gốc".
2. **Đường vào cho người của bộ phận và người duyệt**: menu `sys-import` chỉ nhóm Quản trị hệ thống thấy. Người khác mở bằng liên kết được, vì màn nằm trong danh sách mở chung của giao diện. Đề xuất: cấp **Xem** mục menu này cho nhóm có quyền Nhập ít nhất một bảng và cho người duyệt.
3. **Quyền Nhập**: trên bản sao dữ liệu dev, **không nhóm nào** có cờ Nhập ở các màn danh mục, Nhân viên, Chấm công. Nếu seed không cấp thì chỉ quản trị nạp được, và nút nhập ở hai màn kia bị ẩn. Cần seed cờ Nhập theo cột "Người nhập" của mockup.
4. **Hộp Phê duyệt**: dòng `MASTER_IMPORT` nên có `summary.openLink = "sys-import?batch=<BatchId>"` và `canBulk = false`. Thiếu `openLink` thì giao diện tự ghép từ `businessId`.
5. `Load` / `Approve` trả `loaded = false`: giao diện hiện `responseMessage` rồi mở lại lần nạp, nên `responseMessage` phải là câu người dùng đọc được.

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
