# Biên bản kiểm KHO-3.7 – Form nhận hàng "nhận theo ngoại lệ" (D-186) – 12/12/2026

DB dev (LocalDB AppDelicare), API UAT cổng 5125 + FE dev 4200, tài khoản `uat.*` (không admin). Sơ chế OFF (mặc định UAT). Chưa kiểm SQL Server 2022 thật.

Dữ liệu mẫu `[DEMO]` giống mockup: AMICO – 2 đơn mua hôm nay (PO-261212-0901 21 dòng, PO-261212-0902 13 dòng; gộp 33 mặt hàng = **8 hàng cân + 25 đóng gói**); HKD Đoàn Thị Tâm – 1 đơn 1 dòng quá hẹn (PO-261119-0903).

## 1. Ảnh form thật cạnh mockup

| Bước | Mockup bản 8 | Form thật |
|---|---|---|
| Mở form (1366) | ![](kho37/mockup-1366-1-mo-form.png) | ![](kho37/k37-1366-1-mo-form.png) |
| Sau "Đã cân – khớp" (1366) | ![](kho37/mockup-1366-2-sau-khop.png) | ![](kho37/k37-1366-2-can-xong.png) |
| Khối đóng gói mở (1366) | ![](kho37/mockup-1366-3-dong-goi-mo.png) | ![](kho37/k37-1366-3-dong-goi-mo.png) |
| Mở form (390) | ![](kho37/mockup-390-1-mo-form.png) | ![](kho37/k37-390-1-mo-form.png) |
| Sau khớp (390) | ![](kho37/mockup-390-2-sau-khop.png) | ![](kho37/k37-390-2-sau-khop.png) · ![](kho37/k37-390-3-cuon-cuoi.png) |
| Chỉ dòng chênh lệch | – | ![](kho37/k37-1366-4-chi-chenh.png) |
| Dán cột số từ Excel | – | ![](kho37/k37-1366-5-dan-excel.png) |
| Lưu + Hoàn tác | – | ![](kho37/k37-1366-6-luu-hoan-tac.png) |
| NCC quá hẹn 1 mã | – | ![](kho37/k37-1366-7-qua-hen.png) · ![](kho37/k37-390-7-qua-hen.png) |
| Tình trạng kho (uat.coo) | – | ![](kho37/k37-1366-8-tinh-trang-kho-uat.coo.png) |

Lệch mockup đã sửa trước khi báo xong: thông báo "Cân thật" chỉ hiện sau khi bấm Lưu; nút ⋯ chỉ tô cam khi nhiệt độ vùng loại; khoảng trắng "Chỉ dòng chênh lệch (n)"; ẩn nút gập khi ≤ 10 dòng đóng gói. Còn khác có chủ ý: dòng phụ đầu form ghi "n đơn mua · N mặt hàng (w hàng cân · p đóng gói)"; ⋯ thêm Nhiệt độ riêng / Kho nhận dòng (giữ tính năng D-184 / SCB-1.3); không có quét mã vạch (GAP-BARCODE-1).

## 2. Đóng vai

| Vai | Bước | Kết quả |
|---|---|---|
| NV kho `uat.ops-wh` | Kho hôm nay › Chờ nhận › AMICO › Nhận hàng | Form 33 mặt hàng; Cân thật = Bột chiên giòn, Đường vàng (ô trống, nhãn đỏ); nút "Lưu 25 mặt hàng" khóa ✓ |
| | Đã cân – khớp 6 dòng | 31/33; thông báo "dòng Cân thật vẫn phải gõ số" ✓ |
| | Gõ 2 dòng Cân thật (12 · 13,9 kg) | "✓ Đã cân đủ", "Lưu 33 mặt hàng"; Chênh lệch −0,1 kg / thiếu 0,7 % ✓ |
| | Đóng gói: tìm "Bột ca" + Enter | Con trỏ vào ô số Bột cà ri ✓ |
| | Sửa 2 dòng → "Chỉ dòng chênh lệch (2)" | Chỉ 2 dòng ✓ |
| | Dán Excel `GV0016 1` / `KHONGCO123 5` | Xem trước: Bột năng 1 Gói; "Không tìm thấy mã"; 1/2 dòng áp dụng ✓ |
| | Ctrl + Enter | Hộp "Nhận thiếu so với đơn mua" → lưu: 33 mặt hàng, 4 phiếu nhập, sự cố Giao thiếu PO-261212-0901 ✓ |
| | Hoàn tác | 4 phiếu → Đã hủy (DB) ✓; lưu lại lần 2 (giữ) ✓ |
| | API: gửi dòng Cân thật `CONFIRMED` | 400 "Dòng Cân thật phải gõ số cân thực tế…" ✓ (test) |
| | NCC quá hẹn | Tiêu đề "Quá hẹn 23 ngày", "hẹn 19/11", không có chip đơn ✓ |
| | 390 px | Dạng thẻ, chân cố định ✓ |
| Bot Vận hành | Nhận đủ | Hỏi số cân 2 dòng Cân thật rồi mới lưu ✓ (test `MessagingReceiveUi650Tests`) |
| COO `uat.coo` | Tình trạng kho › "Người nhận hàng có cân thật không?" | "[UAT] Vũ Thị Giang – 8 dòng hàng cân · 75 % xác nhận theo đặt · Cân thật lệch TB 10 % (2 dòng)"; chưa nghi (cần ≥ 3 dòng Cân thật) ✓ |
| DB | `AuditChange` `ReceiveEntry` | SPOT / TYPED / CONFIRMED đúng từng dòng ✓ |

## 3. Đếm thao tác (đơn nhiều mã – D-186 i)

Form thật 33 mặt hàng, không lệch: **Đã cân – khớp (1) + gõ 2 dòng Cân thật (2) + Lưu (1) = 4 thao tác** (trước: gõ 33 ô). Có 2 dòng đóng gói lệch: + Xem / sửa + 2 ô = 7. Đúng mục tiêu mockup (đơn 100 mã ≈ 4 thao tác gõ).

## 4. Quét giao diện + hồi quy

| Kiểm | Kết quả |
|---|---|
| `responsive-audit --screen scm-today --user uat.ops-wh` | 8 lượt · 0 lỗi |
| `responsive-audit --screen scm-wh-status --user uat.coo` | 4 lượt · 0 lỗi (sau khi luật "chữ kỹ thuật" bỏ qua quy cách trong tên hàng "can 4.8L") |
| full-flow.http | 226/226 |
| `dotnet test` | 1081 + 60 (SqlServer) đạt |
| Build FE | đạt |
