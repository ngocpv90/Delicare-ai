# HOME-1.5 – UAT-E2E Trang chủ & giao việc (2026-12-21 07:03)

Chạy: `node tools/uat/home-flow.mjs --md ...` trên http://localhost:5125 (DB dev). Kết quả **43 / 43** bước đạt.

| # | Vai | Bước | Kết quả | Chi tiết |
|---|---|---|---|---|
| 1 | CEO | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 0 |
| 2 | CEO-PMO | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 0 |
| 3 | COO | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 0 |
| 4 | FIN-HR-HEAD | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 1 |
| 5 | FIN-HR | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 1 |
| 6 | FIN-ACC-HEAD | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 0 |
| 7 | FIN-ACC | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 0 |
| 8 | SAL-HEAD | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 0 |
| 9 | SAL-SALES | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 5 |
| 10 | QA | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 3 |
| 11 | OPS-KIT-HEAD | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 0 |
| 12 | OPS-KIT | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 0 |
| 13 | OPS-SCM-HEAD | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 0 |
| 14 | OPS-WH | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 3 |
| 15 | OPS-LOG | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 0 |
| 16 | OPS-DRV | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 0 |
| 17 | SEC-HEAD | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 0 |
| 18 | SEC | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 0 |
| 19 | FIN-IT | Trang đầu = Trang chủ, 4 khối tải được | ✓ | trang đầu home · khâu 12 · việc cần làm OK · công tháng OK · việc được giao giao cho tôi 1 |
| 20 | Bếp trưởng | Được giao việc trong phạm vi Bếp | ✓ | phạm vi Bếp · 2 người · có NV bếp: true · có NV kế toán (ngoài phạm vi): false |
| 21 | Bếp trưởng | Người ngoài bộ phận không nằm trong danh sách giao | ✓ |  |
| 22 | NV bếp | Không làm trưởng → không có quyền giao | ✓ |  |
| 23 | NV bếp | Tạo việc → bị chặn | ✓ | 403 |
| 24 | Bếp trưởng | Giao cho NV kế toán (ngoài phạm vi) → bị chặn | ✓ | Người / vai nhận ngoài đơn vị anh / chị phụ trách |
| 25 | Bếp trưởng | Thiếu nội dung → bị chặn | ✓ |  |
| 26 | Bếp trưởng | Giao việc cho NV bếp | ✓ | Đã giao việc – người nhận thấy trên Trang chủ và nhận tin bot |
| 27 | NV bếp | Thấy việc ở "Giao cho tôi" (Mới, nhận làm được) | ✓ | CV-261221-0014 · NEW |
| 28 | NV kế toán | Người ngoài Nhận làm → bị chặn | ✓ | Việc này không giao cho anh / chị và ngoài phạm vi theo dõi |
| 29 | NV bếp | Người nhận bấm Nhắc → bị chặn (chỉ người giao) | ✓ | 403 |
| 30 | NV bếp | Nhận làm (Mới → Đang làm) | ✓ | Đã nhận làm – người giao thấy "Đang làm" |
| 31 | Bếp trưởng | Nhắc lần 1 | ✓ | Đã nhắc – người nhận chưa liên kết bot, việc vẫn hiện trên Trang chủ của họ |
| 32 | Bếp trưởng | Nhắc lần 2 trong 2 giờ → bị chặn | ✓ | Đã nhắc lúc 07:03 – nhắc lại được từ 09:03 (tối đa 1 lần / 2 giờ) |
| 33 | NV bếp | Báo xong không ghi kết quả → bị chặn | ✓ | Ghi kết quả / đã làm gì trước khi báo xong |
| 34 | NV bếp | Báo xong có kết quả | ✓ | Đã báo xong – người giao nhận Tin báo |
| 35 | Bếp trưởng | Tab "Tôi đã giao": Đã xong, có kết quả, hết nút Nhắc / Hủy | ✓ | DONE · [DEMO] Đã vệ sinh, nhiệt độ sau 30 phút 3 °C |
| 36 | NV bếp | Người nhận Hủy → bị chặn | ✓ | 403 |
| 37 | Bếp trưởng | Người giao Hủy | ✓ | Đã hủy việc |
| 38 | COO | Phạm vi toàn công ty, có danh sách vai | ✓ | Toàn công ty · 19 vai · Nhân viên kinh doanh |
| 39 | COO | Giao việc cho vai NV kinh doanh | ✓ | Đã giao việc – người nhận thấy trên Trang chủ và nhận tin bot |
| 40 | NV kinh doanh | Thấy việc giao theo vai ở "Giao cho tôi" | ✓ | CV-261221-0016 · Nhân viên kinh doanh |
| 41 | NV kinh doanh | Nhận làm việc của vai | ✓ | Đã nhận làm – người giao thấy "Đang làm" |
| 42 | COO | Tab Toàn công ty có số theo bộ phận | ✓ | toàn công ty 14 việc · 6 bộ phận |
| 43 | COO | Hủy việc thử (dọn) | ✓ | Đã hủy việc |
