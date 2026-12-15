# Biên bản nghiệm thu KTS-1 – Kế toán khớp số (13/12/2026)

Nhánh `feat/KTS-1-khop-so` (tách từ main `d8dd9af6`). DB dev localdb `AppDelicare`. Chạy lại UAT **E23** + **3.17** bằng tài khoản `uat.fin-acc` (Playwright có giao diện). Chỉ thị: D-194 gói 7.

## 1. Kết quả chung

| Kiểm | Kết quả |
|---|---|
| `dotnet test` (4 luồng) | **1180 / 1180 đạt** (thêm `Accounting/KtsKhopSoTests` 2 test; sửa `MealMarginUi627Tests` – kỳ nay là cả tháng) |
| `full-flow.http` | **243 / 243 đạt** (thêm mục 20: phạm vi Giá vốn, 5 điều kiện Khóa kỳ) |
| Build FE (`ng build`) | đạt (máy cần `NODE_OPTIONS=--dns-result-order=ipv4first` để tải font – lỗi mạng của Node, không phải code) |
| responsive-audit 7 cỡ – 6 màn × 4 vai | **63 lượt đo, 0 lượt lỗi** – [KTS-1/RESP.md](KTS-1/RESP.md) |
| Quyền (CodeGen `--layers security`) | seed ObjectMenu / UserRole / Z_Menu_sync / Agent + D79 `DryRun=0` lần 1 cập nhật 1 dòng, lần 2 = 0; `CHECK_menu_permission.sql` = 0 |

## 2. Mã vấn đề UAT-FULL-1 – đối chiếu từng dòng

| Mã | Trước | Sau KTS-1 (DB dev, `uat.fin-acc`) | Bằng chứng |
|---|---|---|---|
| **ACC-3.17-1** 🟠 | Khóa kỳ 11/2026: "Đối soát mọi đơn… Đạt", "Bảng kê của 0 khách… Đạt" trong khi Bảng kê báo 20 đơn chờ (11 khách) | Khóa kỳ: "Còn **20** đơn chờ đối soát" · "Bảng kê của **11** khách… Còn 11 / 11 khách chưa xác nhận" = Bảng kê "20 đơn chờ đối soát (11 khách)". Một hàm chung `ReconciliationPendingRules` cho cả hai màn | [01 1366](KTS-1/img/01-khoa-ky-t11-1366.png) · [01 390](KTS-1/img/01-khoa-ky-t11-390.png) · [02 Bảng kê 1366](KTS-1/img/02-bang-ke-t11-1366.png) · [02 390](KTS-1/img/02-bang-ke-t11-390.png); test `KtsKhopSoTests` |
| **ACC-E23-2** 🟠 | Giá vốn T12: 1 đơn / 19 suất / 665.000 đ ≠ Chứng từ kế toán 175,32 tr | Giá vốn T12: **6 đơn**, doanh thu **175.315.000 đ** = Chứng từ kế toán "Doanh thu sẽ gửi 175,32 tr". Nguyên nhân: Giá vốn cắt tháng hiện tại tới hôm nay, Bảng kê lấy cả tháng (5 đơn [DEMO] đã chốt ngày ăn 21 → 25/12). Thêm dòng phạm vi: "Đã chốt đối soát trong tháng: 6 đơn · doanh thu chốt 175.315.000 đ (trước VAT – cùng tiền suất ăn của Bảng kê) · … đơn còn chờ đối soát" | [03 1366](KTS-1/img/03-gia-von-t12-1366.png) · [03 390](KTS-1/img/03-gia-von-t12-390.png) |
| **ACC-E23-1** 🟡 | FIN-ACC không xem được giá thành mẻ / lệnh | FIN-ACC xem **Kế hoạch sản xuất** + chi tiết lệnh (tab Chênh lệch & giá thành) – chỉ xem; tab Món của Giá vốn bấm dòng mở được kế hoạch | [04](KTS-1/img/04-ke-hoach-sx-fin-acc-1366.png) |
| **CS-E21-2** ⚪ | Phản ánh Thiếu suất chỉ ghi chữ, kế toán không thấy để trừ | Nút **Ghi giảm trừ** trên danh sách / chi tiết phản ánh (Thiếu suất · Hỏng · Không đạt nhiệt độ có đơn, chưa Đóng) cho người có Sửa Đối soát → mở form đối soát của đơn, điền lý do theo phân loại + ghi chú "Giảm trừ theo phản ánh PA-…"; suất lỗi Delicare trừ khỏi số tính tiền Bảng kê. Đối soát đã chốt → báo "đã chốt – gửi yêu cầu mở lại" và mở Đối soát suất ăn. FIN-ACC thêm quyền xem Phản ánh khách hàng | [05](KTS-1/img/05-phan-anh-ghi-giam-tru-1366.png) · [06 đơn đã chốt](KTS-1/img/06-ghi-giam-tru-da-chot-1366.png) |
| **COO-E09-2** ⚪ | Phiếu mua: "Giao sớm nhất 21/12 · hạn gửi 20:00 21/12" – hạn gửi theo phần còn chờ (22/12), giao sớm nhất theo mọi phần | "Giao sớm nhất" tính cùng tập phần với hạn gửi (phần còn chờ duyệt; hết phần chờ → mọi phần), ghi "phần còn chờ ·" khi phiếu duyệt một phần | đọc mã `purchase-slip.js` (PM-261213-0022 nay đã duyệt hết – không còn ca một phần trên DB dev) |
| **ACC-E23-3** 🟡 | 612 / 925 dòng chứng từ "Chưa có trên AMIS" | Việc dữ liệu trước go-live (không sửa code): Kế toán dùng **Khớp mã AMIS › Xuất danh sách mã cần tạo** (Excel mỗi loại 1 sheet), lập mã trên AMIS rồi nhập lại danh mục | màn `acc-amis-code` |

## 3. Kiểm theo vai
- `uat.fin-acc`: Khóa kỳ, Bảng kê, Giá vốn (1366 + 390), Kế hoạch sản xuất (quyền mới), Phản ánh khách hàng → Ghi giảm trừ – 0 lỗi JS.
- Không có quyền: SAL-CS / SAL-HEAD (xử lý phản ánh, không có Sửa Đối soát) **không thấy** nút Ghi giảm trừ – đúng quyền; người có Sửa Đối soát + xem Phản ánh: FIN-ACC, OPS-POS.

## 4. Chưa làm / còn rủi ro
- Ghi giảm trừ trên đơn **chưa chốt** đối soát chưa bấm được trên giao diện vì DB dev không có đơn Đã giao + có biên bản giao nhận mà chưa chốt; nhánh này dùng lại `OrderReconciliation/Reconcile` sẵn có (test đối soát hiện có đạt). Chạy lại ở UAT-FULL-2 (E21 → E23).
- Giá vốn T12 trên DB dev có tỷ lệ 178 % do 5 đơn [DEMO] dữ liệu giá thành không thật – không phải lỗi tính.
- Trưởng KD / CSKH chưa tự ghi giảm trừ được (cần Kế toán) – PROPOSED trong DECISIONS (phương án 1 trong 3).
- Catalog API (xlsx) chưa cập nhật – máy chưa có openpyxl.
