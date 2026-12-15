# Biên bản kiểm PM-2 – Mua hàng: gộp Bảng giá NCC vào trang NCC / Nguyên liệu (D-183) – 12/12/2026

DB dev (LocalDB AppDelicare), API UAT cổng 5125 + FE dev 4200, tài khoản `uat.*`. Chế độ sơ chế: FULL khi đóng vai (để thấy "Đang nhập – sơ chế"), MEASURE khi chạy full-flow. Chưa kiểm SQL Server 2022 thật.

## 1. Đóng vai

| Vai | Bước | Kết quả |
|---|---|---|
| Thu mua `uat.ops-scm` | Menu Mua hàng | 4 mục: Mua hàng · Đơn mua hàng · Nhà cung cấp · Nguyên liệu (không còn "Bảng giá nhà cung cấp") ✓ |
| | Danh sách NCC | Nút **Báo giá tháng** (nhãn *Chưa chốt*) · **Xuất bảng giá** · **Thêm nhà cung cấp**; tab Tất cả / Đang giao dịch / Ngừng giao dịch / Sự cố đang mở; lọc Nhóm hàng · **Bảng giá** · Đơn mua; cột *Giá đang hiệu lực* ✓ |
| | NCC › tab Bảng giá nguyên liệu (`scm-supplier-360?id=…&tab=price`) | Mở thẳng tab; lọc Hiệu lực, Mẫu báo giá, 94 dòng giá; cột Quy về ĐVT kho, Thấp nhất NCC khác (đỏ khi rẻ hơn), So giá trước, Hiệu lực; ô chọn → Gia hạn n; nút đầu **Nhập báo giá Excel**, **Thêm giá** ✓ |
| | Nguyên liệu › tab Giá nhà cung cấp | Rẻ → đắt quy về ĐVT kho, Ưu tiên, So giá trước, Tỷ lệ chia, Đúng hẹn, **+ Thêm giá**; giá cũ + lịch sử giá mua bên dưới ✓ |
| | Nguyên liệu › tab **Đơn mua & nhận hàng** | "2 đơn đang mở · còn chờ nhận 250 kg"; bảng Đặt / Đã nhận / Còn chờ, nhãn *trễ*; Phiếu nhận gần nhất (Chờ QC / Đã ghi sổ) ✓ |
| | Đơn mua | Không còn khung *Lọc theo nguyên liệu*, không còn lọc Trạng thái; dòng chỉ còn **In**; cột Nhận hàng ✓ |
| | `#/scm-supplier-material?tab=month` (link job) | Chuyển về Nhà cung cấp + mở hộp Báo giá tháng ✓ |
| Nhân viên kho `uat.ops-wh` | Đơn mua › tab Chờ nhận hàng → **Nhận ở Kho hôm nay ›** | Mở `scm-today?tab=WAIT_RECEIVE&sup=<NCC>`: tab Chờ nhận, lọc sẵn NCC (thẻ "Nhà cung cấp: …") ✓ |
| | Danh sách NCC | Không có cột / lọc / nút về giá ✓ |
| | Trang NCC | Không có tab Bảng giá; tab Tổng quan · Đơn mua · Nhận hàng và QC · Lô nguyên liệu ✓ |
| | Trang Nguyên liệu | Không có tab Giá NCC, không có chỉ số giá ở khung trái; có tab Đơn mua & nhận hàng ✓ |
| | `#/scm-supplier-material` | "Tài khoản chưa được cấp quyền…" (không có quyền giá – đúng) ✓ |
| Kế toán `uat.fin-acc` | Trang NCC | Có tab Bảng giá nguyên liệu (xem), không có nút Sửa / Ưu tiên / Gia hạn ✓ |
| QA `uat.qa` | Trang NCC / Nguyên liệu | Không thấy giá (chỉ Ghi sự cố) ✓ |
| Trưởng mua hàng `uat.ops-scm-head` | Các màn trên | Như Thu mua ✓ |

## 2. Quét giao diện (responsive-audit, cỡ 390 / 768 / 820 / 900 / 1024 / 1180 / 1366)

| Vai | Màn | Lượt | Lỗi |
|---|---|---|---|
| uat.ops-scm | scm-po, scm-supplier, scm-ingredient, scm-gr | 70 | 0 |
| uat.ops-wh | + scm-today, scm-issue, trang NCC tab giá, trang Nguyên liệu | 91 | 0 |
| uat.ops-scm-head | như trên | 105 | 0 |
| uat.fin-acc | như trên | 63 | 3 – cả 3 là hộp thông báo nổi "Có đơn khách lẻ chờ xác nhận" (có sẵn, không thuộc PM-2) che nút; bố cục màn không lỗi |

## 3. Kiểm tự động
- `dotnet test` 2 đợt (không SQL / SQL): xem PROGRESS.
- full-flow (MEASURE): 226/226.
- Build FE: đạt.
- DB dev `CHECK_menu_permission.sql`: 0 lệch (không đổi seed / quyền).
