# MKT-FIX-1 – UAT trên DB dev (26/12/2026)

Tài khoản: `uat.sal-sales` (Kinh doanh); tab Lập thực đơn kiểm bằng cùng tài khoản; responsive / net-audit thêm `uat.ops-kit-head`. Giao diện nhánh `feat/MKT` (wt-mkt). Kịch bản: `tools/uat/mkt-fix-1.mjs` (chỉ đọc), `tools/uat/mkt-fix-btnon.mjs` (122 màn).

| # | Điểm kiểm | Kết quả | Ghi chú |
|---|---|---|---|
| 1 | AC1 tới tuần cách 3 tháng | Đạt | 4 lần bấm · Tuần 12 · 22/03 – 28/03 · hộp đã đóng |
| 2 | AC1 địa chỉ đổi theo tuần | Đạt |  |
| 3 | AC1 tuần 53 năm 2026 | Đạt | Tuần 53 28/12 – 03/01 |
| 4 | AC1 tuần đã qua mở được | Đạt | Tuần 46 09/11 – 15/11 Đã qua, xem lại |
| 5 | AC1 lùi năm | Đạt |  |
| 6 | AC1 nút Tuần này | Đạt |  |
| 7 | AC1 Esc / bấm ngoài / hai hộp đóng nhau | Đạt | Esc true · ngoài true · mở chọn tuần đóng Hiển thị true · ngược lại true |
| 8 | AC2 Đăng ký suất tuần › Lập tuần giữ khóa | Đạt | {"yr":true,"past":true,"now":true,"tag":true} |
| 9 | AC2 Thực đơn tuần › Lập thực đơn giữ khóa | Đạt | {"yr":true,"past":true,"now":true} |
| 10 | AC3 đổi tab / tải lại / lùi / Mở Đăng ký suất tuần đúng tuần | Đạt | tab true · tải lại true · lùi true · nút mở true |
| 11 | AC3 bấm nhanh 5 tuần – bảng là tuần cuối | Đạt | Tuần 4 · 25/01 – 31/01 |
| 12 | AC3 Xuất Excel / In dùng tuần đang chọn | Đạt | Xuất Excel gửi WeekStart = tuần đang chọn (params()), In vẽ bảng đang hiện |
| 13 | AC4 vị trí nút Ngày / Tuần lệch 0 px ở 1366 | Đạt | 494.8,102 |
| 14 | AC5 nút đang chọn nền #468524 chữ trắng đậm ở 1366 | Đạt | {"t":"Ngày","bg":"rgb(70, 133, 36)","fg":"rgb(255, 255, 255)","fw":"700","n":1} / {"t":"Tuần","bg":"rgb(70, 133, 36)","fg":"rgb(255, 255, 255)","fw":"700","n":1} |
| 15 | AC4 vị trí nút Ngày / Tuần lệch 0 px ở 1920 | Đạt | 494.8,102 |
| 16 | AC5 nút đang chọn nền #468524 chữ trắng đậm ở 1920 | Đạt | {"t":"Ngày","bg":"rgb(70, 133, 36)","fg":"rgb(255, 255, 255)","fw":"700","n":1} / {"t":"Tuần","bg":"rgb(70, 133, 36)","fg":"rgb(255, 255, 255)","fw":"700","n":1} |
| 17 | AC4 nhãn Tự chốt dài không đẩy nút | Đạt | 494.8,102 → 494.8,102 |
| 18 | AC5 rê chuột / khung chọn giữ màu đang chọn | Đạt | rê rgb(70, 133, 36) · chọn phím rgb(70, 133, 36) |
| 19 | AC5 tương phản chữ ≥ 4,5 : 1 | Đạt | trắng trên #468524 = 4,53 : 1 |
| 20 | AC4 nhãn dài xuống dòng gọn ở điện thoại | Đạt |  |
| 21 | AC6 số dòng khách và dòng điểm giao thẳng cột (7 ngày + Cả tuần) | Đạt | {"rows":8,"cells":64,"bad":0,"maxd":0} |
| 22 | D-227 q ô lọc khách hàng giới hạn bề rộng | Đạt | {"w":260,"ell":"ellipsis"} |
| 23 | AC7 không tràn ngang 320–1920 + hộp chọn tuần không bị cắt | Đạt | 50 lượt · 0 lỗi |
| 24 | AC7 0 lỗi JS / máy chủ | Đạt |  |

**Tổng:** 24 điểm · 0 lỗi. responsive-audit 36 lượt 0 lỗi · net-audit 9 lượt 0 lỗi · dò nút đang chọn 122 màn: trước 2 / 2 nút trông như nút thường → sau 0.
