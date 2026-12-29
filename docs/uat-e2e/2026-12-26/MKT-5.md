# UAT-E2E MKT-5 – Đổi menu cả khách + Đơn hàng cả tuần (D-227) – 26/12/2026

- DB dev, API nhánh `feat/MKT` (cổng 5133), tuần 2027-02-08; khách [UAT-E2E] Thử Luồng 4 (5 điểm giao: Nhà ăn A + [UAT-E2E] MKT Xưởng 2..5).
- Menu: B = Cá chiên vừng · C = Cá sốt cay (menu riêng Xưởng 4 thứ 4) · D = Sườn sốt chua ngọt (một phần).
- Kịch bản: `UAT_API=http://localhost:5133 node tools/uat/mkt-5-flow.mjs --yes` (mọi thay đổi qua API theo vai; chạy lại được – đầu mỗi lần đặt lại số Trưa). Chạy 3 lần liên tiếp đều đạt.

| # | Bước | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|
| 1 | Khách có 5 điểm giao | 5 | 5 | ĐẠT |
| 2 | X4 thứ 4 có menu riêng C 30 suất | 200 | 200 Đã lưu: Cá sốt cay – 30 suất (mặc định còn 70) | ĐẠT |
| 3 | Xem trước: X5 (chưa có số) bỏ qua | X5 không có ô đổi | 0 ô | ĐẠT |
| 4 | Xem trước: X4 thứ 4 (menu riêng) giữ nguyên | bỏ qua | Đã có menu riêng, giữ nguyên | ĐẠT |
| 5 | Xem trước: số ô đổi = 4 điểm × 4 ngày − 1 | 15 | 15 | ĐẠT |
| 6 | Áp dụng: số ô đã đổi = số ô xem trước | 15 | 15 | ĐẠT |
| 7 | Áp dụng: từng ô trùng xem trước | trùng | trùng | ĐẠT |
| 8 | A thứ 2: 100 suất theo menu B, mặc định 0 | B 100 / mặc định 0 | B 100 / mặc định 0 | ĐẠT |
| 9 | X4 thứ 4: menu riêng C 30 giữ nguyên | C 30 | C 30 | ĐẠT |
| 10 | Tổng suất từng điểm không đổi | {"X2":500,"X3":500,"X4":500,"X5":0,"A":500} | {"X2":500,"X3":500,"X4":500,"X5":0,"A":500} | ĐẠT |
| 11 | Trạng thái điểm không đổi (X3 vẫn đã xác nhận) | {"X2":"DRAFT","X3":"CONFIRMED","X4":"DRAFT","X5":"NONE","A":"DRAFT"} | {"X2":"DRAFT","X3":"CONFIRMED","X4":"DRAFT","X5":"NONE","A":"DRAFT"} | ĐẠT |
| 12 | Bấm Áp dụng lần 2: không đổi thêm | 0 | Không có ô nào đổi được – xem lý do từng ô ở Xem trước | ĐẠT |
| 13 | Một việc nhắc Kinh doanh báo khách (có điểm đã xác nhận) | 1 | 1 · Báo lại khách [UAT-E2E] Thử Luồng 4: đã đổi menu 60 ô | ĐẠT |
| 14 | Dải Hoàn tác: lần đổi gần nhất | 15 ô | 15 ô | ĐẠT |
| 15 | Hoàn tác: menu trả đúng như trước khi đổi | trùng | trùng | ĐẠT |
| 16 | Áp lại: cùng số ô | 15 | 15 | ĐẠT |
| 17 | Đổi toàn bộ rồi tăng 100 → 120: theo menu B | B 120 / mặc định 0 | B 120 / mặc định 0 | ĐẠT |
| 18 | Hoàn tác sau khi có người sửa: bị từ chối | từ chối | 400 Không hoàn tác được: có người đã sửa tiếp sau khi đổi ở [UAT-E2E] MKT Xưởng 2 T2 08/02. Muốn đổi lại thì dùng Đổi menu cả khách. | ĐẠT |
| 19 | Một phần 30/100: mặc định 70 / D 30 | 70 / 30 | 70 / 30 | ĐẠT |
| 20 | Rồi tăng 120: mặc định 90 / D 30 | 90 / 30 | 90 / 30 | ĐẠT |
| 21 | Tổng tuần = Đăng ký suất tuần | 2120 | 2120 | ĐẠT |
| 22 | Lọc khách: tổng = tổng khách ở Đăng ký suất tuần | 2040 | 2040 | ĐẠT |
| 23 | Tổng tuần = cộng các ngày | 2120 | 2120 | ĐẠT |
| 24 | Theo món = món × suất tính tay (khách thử) | 50 món-ngày khớp | 50 khớp, 0 lệch  | ĐẠT |
| 25 | Xuất Excel 3 sheet – uat.sal-sales (có quyền Xuất) | 200 | 200 11122 byte 651 ms | ĐẠT |
| 26 | Xuất Excel 3 sheet – uat.fin-acc (có quyền Xuất) | 200 | 200 11122 byte 112 ms | ĐẠT |
| 27 | Xuất Excel 3 sheet – uat.ops-kit-head (chỉ Xem) | 403 | 403 139 byte 7 ms | ĐẠT |
| 28 | Mua hàng xem được tuần | 200 | 200 | ĐẠT |
| 29 | Nhân viên bếp (không có quyền crm-order) bị chặn | 403 | 403 | ĐẠT |
| 30 | Số mua T2–T6 = tính tay | không lệch | 02-08 15/15 · 02-09 9/9 · 02-10 27/27 · 02-11 9/9 · 02-12 16/16 | ĐẠT |
| 31 | Bảng tuần 140 điểm × 7 ngày ≤ 2 s | ≤ 2000 ms | 118 / 139 / 101 ms | ĐẠT |
| 32 | Xem trước đổi menu ≤ 2 s | ≤ 2000 ms | 116 / 133 / 131 ms | ĐẠT |

**Số mua (Kế hoạch mua tuần, uat.ops-scm-head) so với tính tay** (BIZ-1.1: tinh × suất ÷ sản lượng ÷ (1 − % chế biến) ÷ (1 − % sơ chế), mua theo mã thô):

| Ngày | Nguyên liệu khớp | Lệch |
|---|---|---|
| 2027-02-08 | 15 / 15 | 0 |
| 2027-02-09 | 9 / 9 | 0 |
| 2027-02-10 | 27 / 27 | 0 |
| 2027-02-11 | 9 / 9 | 0 |
| 2027-02-12 | 16 / 16 | 0 |

**Tốc độ (ms):** Xem trước 108 · Áp dụng (15 ô, 4 điểm) 1879 · Bảng tuần 118 / 139 / 101 · Xem trước lặp 116 / 133 / 131 · Kế hoạch mua tuần 591.

Ảnh giao diện (ngoài repo – có dữ liệu DB dev): `D:\Duan\Delicare\MKT-anh\` (1366 / 820 / 390 + mockup cùng cỡ ở `mockup\`).
