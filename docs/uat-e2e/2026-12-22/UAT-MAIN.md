# UAT toàn bộ ứng dụng trên main sau khi gộp – 22/12/2026

**Lệnh anh:** gộp code vào main (DKT-3 + UI-SELECT-1, MENU-SET-6, HOME-2; UI-HEAD-1) rồi đóng vai người dùng đăng nhập và UAT toàn bộ tính năng.
**Bản chạy:** main `945ca0fd` (đã fetch origin – main trên git không có commit mới) · API :5125 + Job + FE :4200 trên DB dev · tài khoản `uat.*` (19 vai + khách lẻ), không dùng admin trừ full-flow.

| # | Kịch bản (đóng vai qua giao diện / API giao diện gọi) | Vai | Kết quả |
|---|---|---|---|
| 1 | `prepare-uat --yes` – ca 2 tuần, tồn đầu kỳ, danh mục AMIS mẫu, dọn khách thử | – | 0 lỗi (5 thay đổi) |
| 2 | `login-check` – **đăng nhập thật trên trình duyệt** (gõ form, mã xác nhận) → trang chủ, 0 lỗi JS | 19 nhân viên + khách lẻ | **20 / 20** |
| 3 | `check-roles` – nhóm, nhân viên, menu, việc chờ, không thấy yêu cầu của chính mình | 20 tài khoản | **22 / 22** |
| 4 | `full-flow` (seed-demo) – luồng đầu–cuối: khách → hợp đồng → đơn → kế hoạch → mua → kho → sản xuất → đóng gói → giao → đối soát → hóa đơn | quản trị + duyệt theo vai | **255 / 255** |
| 5 | `home-flow` – trang chủ 4 khối + giao việc trong Bếp | mọi vai | **43 / 43** |
| 6 | `home-2` – trang chủ mới theo vai | nhiều vai | **71 / 71** |
| 7 | `kd-day` – một ngày Kinh doanh 4 mốc giờ | NV KD, Mua hàng | 2 / 3 – **dữ liệu**: lượt chạy lúc làm DKT-3 (23 / 23) đã khóa đơn ngày 23/12 bằng job 20:00 → hôm nay không còn đơn ngày mai sửa tự do |
| 8 | `kho-day` – một ngày Kho + kho bảo quản | NV kho, QA, bếp | 17 / 20 → sửa kịch bản bước 18 (kỳ vọng cũ KHO-2.4-Q1, nay KHO-4.6 cho NV kho lập yêu cầu mua Nháp) → bước H đạt; còn 2 bước **dữ liệu** (không có phiếu sơ chế chờ nhập; phiếu xuất ca có hàng tươi chưa quét tem lô) – cùng lỗi như lần chạy 10/12 |
| 9 | `menu-set-week --week 2029-01-08` – menu thêm theo tuần → đơn → kế hoạch | KD, Bếp | **19 / 19** |
| 10 | `menu-week-list` – Thực đơn tuần danh sách → chi tiết | Bếp trưởng… | **22 / 22** |
| 11 | `order-week-list` – Đăng ký suất tuần (sửa ô thật rồi trả lại) | NV KD, Trưởng KD, COO | **29 / 29** |
| 12 | `ui-head-1` – nút đầu trang chi tiết điểm giao | NV KD, COO | **20 / 20** |
| 13 | `change-after-cutoff` – đổi số sau giờ chốt | NV KD | **chưa chạy được giờ này**: cần đơn ngày mai đã chốt + đã sang Kế hoạch (sau 20:00); thử ngày 21, 22/12 → máy chủ chặn đúng "Đã quá thời gian thay đổi" |
| 14 | `contract-from-customer` – tạo hợp đồng ngay tại chi tiết khách | NV KD | **6 / 6** |
| 15 | `select-search-check` – ô chọn có ô tìm | – | **6 / 6** |
| 16 | `responsive-audit` – **mở mọi màn trong menu của 20 vai**, từng tab, trang chi tiết dòng đầu, hộp thoại Thêm × 390 / 820 / 1180 / 1440: lỗi JS, API 4xx / 5xx, tràn, chữ cắt, chồng, vùng chạm, chữ tiếng Anh / kỹ thuật, thẻ chỉ số | 20 vai, 62 màn | **432 lượt, 0 lỗi** (`UAT-MAIN/RESP_AUDIT.md`) |

Kèm: `dotnet test` bản gộp 1201 / 1202 → lỗi duy nhất là test hẹn giờ `ProdOverviewTests` (ngày cố định 21/12) – đã sửa (TEST-FIX), lớp test 5 / 5, nhóm đọc HDSD 16 / 16; build FE đạt.

**Kết luận:** không phát hiện lỗi ứng dụng. 3 kịch bản chưa trọn do trạng thái dữ liệu theo giờ (đơn ngày mai đã bị khóa bởi lượt chạy trước / chưa tới 20:00 / phiếu sơ chế, tem lô của ngày) – không phải lỗi màn; 1 kỳ vọng cũ trong kịch bản kho đã cập nhật theo KHO-4.6.

**Chưa làm / còn rủi ro:** chưa kiểm SQL Server 2022 thật cho bản gộp; `kd-day` và `change-after-cutoff` nên chạy lại tối nay sau 20:00 (hoặc ngày mai trước 20:00) khi có đơn ngày mai mới; chưa push lên git.
