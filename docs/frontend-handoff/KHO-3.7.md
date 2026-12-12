# KHO-3.7 – Form nhận hàng "nhận theo ngoại lệ" – phương án B (D-186)

Mockup: `docs/frontend-handoff/assets/form-nhan-hang/index.html` (bản 8, nút "B – điền sẵn + xác nhận"). Engine: `modules/receive.js` (viết lại `rcvOpen`), `css/app.css` (khối `.rcv8`), `modules/kho-today.js` (Tình trạng kho câu 5). **Không thêm bảng / cột; giữ mọi cổng chặn D-184.**

## 1. API (khung cũ – chỉ thêm trường)

| API | Thay đổi |
|---|---|
| `GET PurchaseOrder/GetReceivingBundle` (dữ liệu mở form) | Mỗi dòng thêm `weigh` (true = hàng cân: cờ Cần sơ chế, hoặc đơn vị thuộc `Receiving:WeighUnitCodes`, hoặc không có đơn vị) và `spotCheck` (true = dòng **Cân thật**). Gói thêm `spotCheckCount`. Dòng sắp: hàng cân trước, rồi theo tên. |
| `POST GoodsReceipt/CreateMany` | Mỗi dòng nhận `entryMethod`: `TYPED` (gõ) · `CONFIRMED` (xác nhận theo số đặt / phiếu giao). Bỏ trống = `TYPED` (API cũ, bot cũ). Dòng Cân thật gửi `CONFIRMED` → **400** `Dòng Cân thật phải gõ số cân thực tế, không xác nhận theo số đặt: <tên>`. Mỗi dòng ghi `AuditChange` (`GoodsReceiptLine` / `ReceiveEntry`: cách nhập, hàng cân, số còn phải nhận, số nhận). |
| `GET WarehouseToday/GetStatus` | Thêm `listWeighing` (người nhận, 7 ngày): tên, chi tiết, `tone` (`danger` = nghi không cân). |

**Chọn dòng Cân thật** (máy chủ, `ReceivingEntry`): HMAC-SHA256 (khóa suy từ `Jwt:SigningKey`) trên NCC + ngày + mặt hàng × đơn vị + id dòng đơn mua → lấy `Receiving:SpotCheckCount` (2) dòng nhỏ nhất trong **mọi dòng hàng cân còn mở** của NCC. Cùng ngày mở lại form / lưu đều ra cùng dòng; người dùng không đoán trước được. Không lưu bảng.

## 2. Form (`rcvOpen`)

- Đầu: tiêu đề "Nhận hàng · NCC" + nhãn **Quá hẹn n ngày**; dòng phụ "n đơn mua · N mặt hàng (w hàng cân · p hàng đóng gói) · hẹn …"; chip đơn mua khi ≥ 2 đơn; lưới 3 ô Kho nhận · Số hóa đơn / phiếu giao · Nhiệt độ thùng xe.
- **① Hàng cân**: số điền sẵn xám (*chờ xác nhận*), "✓ khớp" từng dòng, "Đã cân – khớp n dòng"; dòng Cân thật ô trống + nhãn đỏ; Chênh lệch tự tính; Giao sơ chế; ⋯ (Lô NCC, Hạn dùng, Số trên phiếu giao, Nhiệt độ riêng, Kho nhận dòng, Nhận xét).
- **② Hàng đóng gói**: điền sẵn theo còn phải nhận / phiếu giao NCC (Excel); > 10 dòng thì gập (chip dòng khác số + "Xem / sửa"); tìm (Enter → ô số), "Chỉ dòng chênh lệch (n)", "Dán cột số từ Excel…" (xem trước, mã không khớp bỏ qua); tối đa 60 dòng / lần.
- Chân cố định: tiến độ, "In tem khi lưu", Hủy, **Lưu n mặt hàng** (khóa khi còn hàng cân chờ xác nhận / lỗi). Enter sang ô dưới, Ctrl + Enter lưu, Hoàn tác 10 giây. ≤ 560 px dạng thẻ.
- Đã bỏ (theo mockup): "Gộp n đơn mua…", "Nhận đủ hàng đóng gói", đoạn giải thích cuối form, "Thêm thông tin ▾".

## 3. Bot Vận hành

"Nhận đủ" hỏi số cân từng dòng Cân thật (ForceReply `op-rcv-spot`) rồi mới gửi; dòng Cân thật gửi `TYPED`, còn lại `CONFIRMED`. Thẻ gói nhận liệt kê dòng Cân thật.

## 4. Cấu hình (`BusinessRules:Receiving`)

`SpotCheckCount` 2 · `WeighUnitCodes` [kg, g, gam, gram, lang, tan, yen] · `SuspectSpotDiffPct` 2 · `SuspectConfirmPct` 80 · `SuspectMinSpot` 3.
