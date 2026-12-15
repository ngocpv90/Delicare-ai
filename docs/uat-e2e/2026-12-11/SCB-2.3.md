# SCB-2.3 / 2.4b – Bếp hôm nay: nhận hàng, nấu, kết thúc mẻ, giao dư – đóng vai (11/12/2026)

UAT (API :5125, FE :4200, DB dev, `-KitchenStore -KitchenReceive`), tài khoản `uat.*` (không phải admin). Ngày 11/12/2026, ca Trưa (35 mẻ).

## Luồng 2 vai · 10 / 10 bước đạt

| # | Vai trò | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|---|
| 1 | uat.ops-kit | Mở Bếp hôm nay | Ca đầu chưa xong, cảnh báo, chuỗi 4 bước | Trưa · 35 mẻ; "14 mẻ đến giờ nấu nhưng chưa nhận đủ hàng"; ① 0/35 | Đạt |
| 2 | uat.ops-kit | Nhận hàng ME-261211-TRUA-03, sửa dòng Cải thảo −5 % | Dòng tô cam, cảnh báo | "Cải thảo: bếp cân 164,8 so với Kho xuất 173,48 kg (lệch -5%)" | Đạt |
| 3 | uat.ops-kit | Xác nhận nhận cả mẻ | Lưu, báo OPS-WH | Lưu; api.log: gửi báo nhóm OPS-WH (UAT chưa liên kết bot – không có người nhận) | Đạt |
| 4 | uat.ops-kit | Bắt đầu nấu TRUA-03 | Đang nấu | Đang nấu · bắt đầu 07:07 | Đạt |
| 5 | uat.ops-kit | Bắt đầu nấu TRUA-04 khi chưa nhận đủ | Hỏi lý do | Hỏi lý do → "Kho đang soạn" → Đang nấu | Đạt |
| 6 | uat.ops-kit | Kết thúc TRUA-03: lõi 78 °C, chín 0,8, trả dư 1,5 kg, thành phẩm 2,4 kg | Quy đổi, khai dư | "≈ 2,4 ÷ 0,8 = 3 kg"; dòng "Chờ kho bảo quản cân" | Đạt |
| 7 | uat.ops-kstore | Kho bảo quản hôm nay › Nhận dư | Số bếp khai điền sẵn | RETURN 1,5 · COOKED 2,4; "bếp đã giao dư 07:07" | Đạt |
| 8 | uat.ops-kstore | Gọi `DeclareLeftover` (khai thay bếp) | Bị chặn | 403 | Đạt |
| 9 | test | Tắt `Prep:KitchenReceiveWeigh` | Nhận hàng bị chặn | 400 "Chưa bật bước bếp cân nhận hàng – liên hệ quản trị viên" (KitchenTodayTests) | Đạt |
| 10 | test | Kết thúc không có dư / khai lần 2 | Xong ④ / bị chặn | DONE; "đã khai" (KitchenTodayTests) | Đạt |

Màn đã sửa: `prod-kitchen-today` (mới), `scm-kstore` – responsive-audit 4 + 4 lượt, 0 lỗi. Ảnh 1440 / 390: danh sách, hộp Nhận hàng, hộp Kết thúc mẻ.
