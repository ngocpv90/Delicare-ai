# Biên bản kiểm KHO-4.6 – Màn Tồn kho mới (D-187) – 12/12/2026

DB dev (LocalDB AppDelicare), API UAT cổng 5125 + FE dev 4200, tài khoản `uat.*` (không admin). Mockup: `docs/frontend-handoff/assets/ton-kho/index.html` (bản 9). Chưa kiểm SQL Server 2022 thật.

## 1. Ảnh màn thật cạnh mockup

| Phần | Mockup bản 9 | Màn thật |
|---|---|---|
| Theo mặt hàng (1366) | ![](kho46/mockup-1366-1-mat-hang.png) | ![](kho46/ops-wh-1366-1-mat-hang.png) · vai xem giá: ![](kho46/fin-acc-1366-1-mat-hang.png) |
| Theo lô (1366) | ![](kho46/mockup-1366-2-theo-lo.png) | ![](kho46/ops-wh-1366-2-theo-lo.png) |
| Đang nhập – sơ chế (1366) | ![](kho46/mockup-1366-3-dang-nhap.png) | ![](kho46/ops-wh-1366-3-dang-nhap.png) (DB dev đang 0 lô chờ) |
| Sổ kho (1366) | ![](kho46/mockup-1366-4-so-kho.png) | ![](kho46/ops-wh-1366-4-so-kho.png) |
| Trang chi tiết (1366) | ![](kho46/mockup-1366-5-chi-tiet.png) | ![](kho46/ops-wh-1366-5-chi-tiet.png) · ![](kho46/ops-wh-1366-6-bien-dong.png) · ![](kho46/ops-wh-1366-6-dang-ve.png) · ![](kho46/ops-wh-1366-6-dinh-muc.png) · COO: ![](kho46/coo-1366-5-chi-tiet.png) |
| Theo mặt hàng (390) | ![](kho46/mockup-390-1-mat-hang.png) | ![](kho46/ops-wh-390-1-mat-hang.png) |

Lệch mockup đã sửa trước khi báo xong: mũi tên sắp xếp ở cột cuối trống (bỏ sắp theo mức, danh sách xếp sẵn dưới tối thiểu lên đầu); lý do bị chặn lặp lại ở lô đã có nhãn Quá hạn; "Đã in" xuống dòng; NV kho không thấy nút **Yêu cầu mua** (thiếu quyền Thêm Mua hàng – sửa: quyền Thêm Kiểm kê cũng lập được yêu cầu Nháp); nút ⋯ trống ở trang chi tiết khi vai không có nút.
Khác có chủ ý: chip "Hiện dấu thay đổi / vai giả lập" của mockup không đưa vào app; dải số dùng thẻ chỉ số chung `UI.kpi` (6–7 thẻ → 2 hàng theo D-88).

## 2. Đóng vai

| Vai | Bước | Kết quả |
|---|---|---|
| NV kho `uat.ops-wh` | Mở Tồn kho | Tab "Theo mặt hàng 146 · Theo lô 437 · Đang nhập – sơ chế 0 · Sổ kho"; nhãn "2 dưới tối thiểu · 45 lô quá / sắp hết hạn"; **không có cột Giá trị** ✓ |
| | Bấm "2 dưới tối thiểu" | 2 dòng (Cá chim bỏ đầu, Cá cơm – Kho đông) ✓ |
| | Bấm dòng Cá chim | Trang chi tiết, ‹ 1 / 2 ›, nút Kiểm kê + Yêu cầu mua, Tối thiểu 853 "mức riêng kho", không có thẻ Giá trị ✓ |
| | Tab Biến động | 7 dòng, chứng từ CK-261209-0001/0002, Người "[UAT] Vũ Thị Giang" ✓ |
| | Tab Định mức | Mức chung –, Riêng Kho đông tối thiểu 853 / tối đa 893, nút "Sửa mức riêng cho kho này" ✓ |
| | Tab Sổ kho | 916 dòng (7 ngày), dòng đầu GD-…-0004 "Hủy lô hết hạn" −50 Administrator ✓ |
| | API lập yêu cầu mua `submit:true` | Lưu Nháp, không gửi duyệt ✓ (test `Kho46StockTests`) |
| Thu mua `uat.ops-scm` | Mở Tồn kho | Có cột **Giá trị (đ)** ✓ |
| Kế toán `uat.fin-acc` | Mở Tồn kho / chi tiết | Cột Giá trị + thẻ Giá trị; không có nút Kiểm kê / Yêu cầu mua ✓ |
| COO `uat.coo` | Mở chi tiết | Thẻ Giá trị 61.338.834 đ; không có nút (DB dev COO chỉ có quyền Xem Tồn kho / Mua hàng – theo ma trận quyền), không còn ⋯ trống ✓ |
| Bếp `uat.ops-kit` | Mở Tồn kho | Chỉ xem, không có cột Giá trị ✓; API lập yêu cầu mua → 403 ✓ (test) |

0 lỗi JS ở mọi vai.

## 3. Kiểm tự động

- `responsive-audit.mjs --screen scm-inv-balance` (390 / 820 / 1180 / 1440 + chi tiết dòng đầu): ops-wh 8/0 · ops-scm 8/0 · coo 8/0 · fin-acc 8/0 · ops-kit 8/0; `crm-customer` (coo) 8/0 sau khi sửa `D.headRow`. Công cụ audit bỏ qua nút trong thông báo nổi (toast "Có đơn khách lẻ chờ xác nhận") khi đo chồng nhau.
- `dotnet test`: 1085 + 60 xanh (mới: `Inventory/Kho46StockTests` 3 test).
- `full-flow.http`: 226/226; `npm run build` FE: đạt.
