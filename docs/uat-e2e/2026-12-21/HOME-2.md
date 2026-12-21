# HOME-2 – Trang chủ theo khung + màu ứng dụng (D-210) · biên bản kiểm 21/12/2026

Chạy trên DB dev (API `http://localhost:5125`, FE `http://localhost:4200`), nhánh `feat/HOME-2-trang-chu`. Mockup đối chiếu: `docs/frontend-handoff/assets/trang-chu-v9/index.html` (bản 9).

## Kết quả

| Kiểm | Lệnh | Kết quả |
|---|---|---|
| Giao diện thật 6 vai × 2 tình huống × 1366 + 390 | `node tools/uat/home-2.mjs --out … --mockup …` | **71 / 71 đạt** |
| HOME-1.5 UAT-E2E Trang chủ & giao việc (API, tài khoản `uat.*`) | `node tools/uat/home-flow.mjs` | **43 / 43 bước đạt** |
| responsive-audit 7 cỡ (390 / 768 / 820 / 900 / 1024 / 1180 / 1366) | `responsive-audit.mjs --screen home,wf-task` × 6 vai | **56 lượt / 0 lỗi** |
| `dotnet test` cả bộ | | **1200 / 1200** |
| full-flow `seed-demo` ngày 2028-10-19 | | **255 / 255** |
| build FE | `npm run build` | đạt |

Tình huống **"Mọi thứ ổn"**: giả lập trong trình duyệt (bọc `DC_HOST.get`: khâu Cần chú ý / Có vấn đề → Đạt, không có việc cần làm) – chỉ để xem giao diện rỗng, **không đổi dữ liệu**.

## Đối chiếu nghiệm thu (Ghi chú duyệt bản 9)

| Mục | Kết quả |
|---|---|
| Bảng A ① – không đổi máy chủ / API / quyền / menu / dữ liệu | Đạt – chỉ sửa `home.js`, `my-tasks.js` (dạng compact), `app.css` (khối `hm-`) |
| Bảng A ② – 4 thẻ `UI.kpi` gọn + dòng phụ chấm màu; Cần xử lý = danh sách + hộp Cả chuỗi; ô biểu tượng màu đầu khối; thứ tự theo vai | Đạt – COO: Cần xử lý → Việc tôi cần làm; 5 vai khác ngược lại; hộp 12 dòng; không còn chuỗi 12 ô trên trang |
| Bảng A ③ – chỉ màu / biến có sẵn, CSS riêng `hm-` | Đạt – `.kpi-icon.green/blue/purple/orange/red`, `--*-soft`; không sửa lớp dùng chung |
| Bảng A ④ – APP.myTasks compact đổi kiểu dòng; danh sách đủ giữ | Đạt – tab Tất cả / Quá hạn / Trong 2 giờ, vạch + nhãn, một nút; `#/home?tab=todo` không đổi |
| Ảnh hưởng chéo – Giao việc, Chấm công, Thông báo không đổi | Đạt – HOME-1.5 43 / 43; màn `wf-task` audit 0 lỗi |
| Bảng B – Xem hoạt động / làm việc / Vào – Ra ca / Giao – nhận – báo xong – nhắc | Đạt – nút Giao việc + Vào ca ở đầu trang; thao tác làm tại chỗ dùng lại hàm HOME-1 |

## Chi tiết từng bước

```
ĐẠT  1366 COO · Có vấn đề: 4 thẻ (Hoạt động hôm nay 4 / 12 khâu | Việc tôi cần làm 4 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 23 ngày) · chuỗi 12 ô trên trang: 0 · khối Cần xử lý hôm nay › Việc tôi cần làm › Công của tôi › Việc được giao · cột chính Cần xử lý hôm nay › Việc tôi cần làm · dòng khâu 4 · việc 4 · nút đầu trang: Giao việc, Vào ca
ĐẠT  COO: hộp "Cả chuỗi 12 khâu" – 12 dòng · link Luồng liên phòng: true
ĐẠT  COO: bấm thẻ "Việc được giao" → cuộn tới khối (đỉnh khối 0px / màn 900px, cuộn 839px, vẫn ở Trang chủ)
ĐẠT  COO: Việc tôi cần làm – tab Tất cả 4 | Quá hạn 3 | Trong 2 giờ 0
ĐẠT  390 COO · Có vấn đề: 4 thẻ (Hoạt động hôm nay 4 / 12 khâu | Việc tôi cần làm 4 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 23 ngày) · chuỗi 12 ô trên trang: 0 · khối Cần xử lý hôm nay › Việc tôi cần làm › Công của tôi › Việc được giao · cột chính Cần xử lý hôm nay › Việc tôi cần làm · dòng khâu 4 · việc 4 · nút đầu trang: Giao việc, Vào ca
ĐẠT  COO · bad: không lỗi JS / máy chủ
ĐẠT  1366 COO · Mọi thứ ổn: 4 thẻ (Hoạt động hôm nay 0 / 12 khâu | Việc tôi cần làm 0 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 23 ngày) · chuỗi 12 ô trên trang: 0 · khối Cần xử lý hôm nay › Việc tôi cần làm › Công của tôi › Việc được giao · cột chính Cần xử lý hôm nay › Việc tôi cần làm · dòng khâu 0 · việc 0 · rỗng: Không có khâu cần xử lý / Bạn đã xong hết việc · nút đầu trang: Giao việc, Vào ca
ĐẠT  1366 COO: Mọi thứ ổn → không dòng khâu, không việc, có trạng thái rỗng
ĐẠT  390 COO · Mọi thứ ổn: 4 thẻ (Hoạt động hôm nay 0 / 12 khâu | Việc tôi cần làm 0 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 23 ngày) · chuỗi 12 ô trên trang: 0 · khối Cần xử lý hôm nay › Việc tôi cần làm › Công của tôi › Việc được giao · cột chính Cần xử lý hôm nay › Việc tôi cần làm · dòng khâu 0 · việc 0 · rỗng: Không có khâu cần xử lý / Bạn đã xong hết việc · nút đầu trang: Giao việc, Vào ca
ĐẠT  390 COO: Mọi thứ ổn → không dòng khâu, không việc, có trạng thái rỗng
ĐẠT  COO · ok: không lỗi JS / máy chủ
ĐẠT  1366 Bếp trưởng · Có vấn đề: 4 thẻ (Hoạt động hôm nay 2 / 6 khâu | Việc tôi cần làm 3 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 10 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 2 · việc 3 · rỗng: Không có việc · nút đầu trang: Giao việc, Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  Bếp trưởng: hộp "Cả chuỗi 12 khâu" – 12 dòng · link Luồng liên phòng: false
ĐẠT  Bếp trưởng: bấm thẻ "Việc được giao" → cuộn tới khối (đỉnh khối 613px / màn 900px, cuộn 226px, vẫn ở Trang chủ)
ĐẠT  Bếp trưởng: tab Toàn chuỗi → "Cả chuỗi 12 khâu · cập nhật 23:45"
ĐẠT  Bếp trưởng: Việc tôi cần làm – tab Tất cả 3 | Quá hạn 3 | Trong 2 giờ 0
ĐẠT  390 Bếp trưởng · Có vấn đề: 4 thẻ (Hoạt động hôm nay 2 / 6 khâu | Việc tôi cần làm 3 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 10 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 2 · việc 3 · rỗng: Không có việc · nút đầu trang: Giao việc, Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  Bếp trưởng · bad: không lỗi JS / máy chủ
ĐẠT  1366 Bếp trưởng · Mọi thứ ổn: 4 thẻ (Hoạt động hôm nay 0 / 6 khâu | Việc tôi cần làm 0 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 10 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 0 · việc 0 · rỗng: Bạn đã xong hết việc / Không có khâu cần xử lý / Không có việc · nút đầu trang: Giao việc, Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  1366 Bếp trưởng: Mọi thứ ổn → không dòng khâu, không việc, có trạng thái rỗng
ĐẠT  390 Bếp trưởng · Mọi thứ ổn: 4 thẻ (Hoạt động hôm nay 0 / 6 khâu | Việc tôi cần làm 0 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 10 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 0 · việc 0 · rỗng: Bạn đã xong hết việc / Không có khâu cần xử lý / Không có việc · nút đầu trang: Giao việc, Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  390 Bếp trưởng: Mọi thứ ổn → không dòng khâu, không việc, có trạng thái rỗng
ĐẠT  Bếp trưởng · ok: không lỗi JS / máy chủ
ĐẠT  1366 NV bếp · Có vấn đề: 4 thẻ (Hoạt động hôm nay 2 / 6 khâu | Việc tôi cần làm 3 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 21 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 2 · việc 3 · rỗng: Không có việc · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  NV bếp: hộp "Cả chuỗi 12 khâu" – 12 dòng · link Luồng liên phòng: false
ĐẠT  NV bếp: bấm thẻ "Việc được giao" → cuộn tới khối (đỉnh khối 623px / màn 900px, cuộn 216px, vẫn ở Trang chủ)
ĐẠT  NV bếp: tab Toàn chuỗi → "Cả chuỗi 12 khâu · cập nhật 23:46"
ĐẠT  NV bếp: Việc tôi cần làm – tab Tất cả 3 | Quá hạn 3 | Trong 2 giờ 0
ĐẠT  390 NV bếp · Có vấn đề: 4 thẻ (Hoạt động hôm nay 2 / 6 khâu | Việc tôi cần làm 3 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 21 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 2 · việc 3 · rỗng: Không có việc · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  NV bếp · bad: không lỗi JS / máy chủ
ĐẠT  1366 NV bếp · Mọi thứ ổn: 4 thẻ (Hoạt động hôm nay 0 / 6 khâu | Việc tôi cần làm 0 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 21 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 0 · việc 0 · rỗng: Bạn đã xong hết việc / Không có khâu cần xử lý / Không có việc · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  1366 NV bếp: Mọi thứ ổn → không dòng khâu, không việc, có trạng thái rỗng
ĐẠT  390 NV bếp · Mọi thứ ổn: 4 thẻ (Hoạt động hôm nay 0 / 6 khâu | Việc tôi cần làm 0 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 21 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 0 · việc 0 · rỗng: Bạn đã xong hết việc / Không có khâu cần xử lý / Không có việc · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  390 NV bếp: Mọi thứ ổn → không dòng khâu, không việc, có trạng thái rỗng
ĐẠT  NV bếp · ok: không lỗi JS / máy chủ
ĐẠT  1366 NV kinh doanh · Có vấn đề: 4 thẻ (Hoạt động hôm nay 3 / 9 khâu | Việc tôi cần làm 11 việc | Việc được giao 4 đang mở | Công tháng 12 0 / 23 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 3 · việc 6 · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  NV kinh doanh: hộp "Cả chuỗi 12 khâu" – 12 dòng · link Luồng liên phòng: false
ĐẠT  NV kinh doanh: bấm thẻ "Việc được giao" → cuộn tới khối (đỉnh khối 0px / màn 900px, cuộn 839px, vẫn ở Trang chủ)
ĐẠT  NV kinh doanh: tab Toàn chuỗi → "Cả chuỗi 12 khâu · cập nhật 23:46"
ĐẠT  NV kinh doanh: Việc tôi cần làm – tab Tất cả 11 | Quá hạn 1 | Trong 2 giờ 6
ĐẠT  390 NV kinh doanh · Có vấn đề: 4 thẻ (Hoạt động hôm nay 3 / 9 khâu | Việc tôi cần làm 11 việc | Việc được giao 4 đang mở | Công tháng 12 0 / 23 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 3 · việc 6 · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  NV kinh doanh · bad: không lỗi JS / máy chủ
ĐẠT  1366 NV kinh doanh · Mọi thứ ổn: 4 thẻ (Hoạt động hôm nay 0 / 9 khâu | Việc tôi cần làm 0 việc | Việc được giao 4 đang mở | Công tháng 12 0 / 23 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 0 · việc 0 · rỗng: Bạn đã xong hết việc / Không có khâu cần xử lý · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  1366 NV kinh doanh: Mọi thứ ổn → không dòng khâu, không việc, có trạng thái rỗng
ĐẠT  390 NV kinh doanh · Mọi thứ ổn: 4 thẻ (Hoạt động hôm nay 0 / 9 khâu | Việc tôi cần làm 0 việc | Việc được giao 4 đang mở | Công tháng 12 0 / 23 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 0 · việc 0 · rỗng: Bạn đã xong hết việc / Không có khâu cần xử lý · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  390 NV kinh doanh: Mọi thứ ổn → không dòng khâu, không việc, có trạng thái rỗng
ĐẠT  NV kinh doanh · ok: không lỗi JS / máy chủ
ĐẠT  1366 NV kho · Có vấn đề: 4 thẻ (Hoạt động hôm nay 2 / 4 khâu | Việc tôi cần làm 88 việc | Việc được giao 3 đang mở | Công tháng 12 0 / 22 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 2 · việc 6 · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  NV kho: hộp "Cả chuỗi 12 khâu" – 12 dòng · link Luồng liên phòng: false
ĐẠT  NV kho: bấm thẻ "Việc được giao" → cuộn tới khối (đỉnh khối 0px / màn 900px, cuộn 839px, vẫn ở Trang chủ)
ĐẠT  NV kho: tab Toàn chuỗi → "Cả chuỗi 12 khâu · cập nhật 23:46"
ĐẠT  NV kho: Việc tôi cần làm – tab Tất cả 88 | Quá hạn 60 | Trong 2 giờ 17
ĐẠT  390 NV kho · Có vấn đề: 4 thẻ (Hoạt động hôm nay 2 / 4 khâu | Việc tôi cần làm 88 việc | Việc được giao 3 đang mở | Công tháng 12 0 / 22 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 2 · việc 6 · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  NV kho · bad: không lỗi JS / máy chủ
ĐẠT  1366 NV kho · Mọi thứ ổn: 4 thẻ (Hoạt động hôm nay 0 / 4 khâu | Việc tôi cần làm 0 việc | Việc được giao 3 đang mở | Công tháng 12 0 / 22 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 0 · việc 0 · rỗng: Bạn đã xong hết việc / Không có khâu cần xử lý · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  1366 NV kho: Mọi thứ ổn → không dòng khâu, không việc, có trạng thái rỗng
ĐẠT  390 NV kho · Mọi thứ ổn: 4 thẻ (Hoạt động hôm nay 0 / 4 khâu | Việc tôi cần làm 0 việc | Việc được giao 3 đang mở | Công tháng 12 0 / 22 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 0 · việc 0 · rỗng: Bạn đã xong hết việc / Không có khâu cần xử lý · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  390 NV kho: Mọi thứ ổn → không dòng khâu, không việc, có trạng thái rỗng
ĐẠT  NV kho · ok: không lỗi JS / máy chủ
ĐẠT  1366 Kế toán · Có vấn đề: 4 thẻ (Hoạt động hôm nay 1 / 4 khâu | Việc tôi cần làm 1 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 23 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 1 · việc 1 · rỗng: Không có việc · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  Kế toán: hộp "Cả chuỗi 12 khâu" – 12 dòng · link Luồng liên phòng: false
ĐẠT  Kế toán: bấm thẻ "Việc được giao" → cuộn tới khối (đỉnh khối 623px / màn 900px, cuộn 216px, vẫn ở Trang chủ)
ĐẠT  Kế toán: tab Toàn chuỗi → "Cả chuỗi 12 khâu · cập nhật 23:47"
ĐẠT  Kế toán: Việc tôi cần làm – tab Tất cả 1 | Quá hạn 0 | Trong 2 giờ 1
ĐẠT  390 Kế toán · Có vấn đề: 4 thẻ (Hoạt động hôm nay 1 / 4 khâu | Việc tôi cần làm 1 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 23 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 1 · việc 1 · rỗng: Không có việc · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  Kế toán · bad: không lỗi JS / máy chủ
ĐẠT  1366 Kế toán · Mọi thứ ổn: 4 thẻ (Hoạt động hôm nay 0 / 4 khâu | Việc tôi cần làm 0 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 23 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 0 · việc 0 · rỗng: Bạn đã xong hết việc / Không có khâu cần xử lý / Không có việc · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  1366 Kế toán: Mọi thứ ổn → không dòng khâu, không việc, có trạng thái rỗng
ĐẠT  390 Kế toán · Mọi thứ ổn: 4 thẻ (Hoạt động hôm nay 0 / 4 khâu | Việc tôi cần làm 0 việc | Việc được giao 0 đang mở | Công tháng 12 0 / 23 ngày) · chuỗi 12 ô trên trang: 0 · khối Việc tôi cần làm › Cần xử lý hôm nay › Công của tôi › Việc được giao · cột chính Việc tôi cần làm › Cần xử lý hôm nay · dòng khâu 0 · việc 0 · rỗng: Bạn đã xong hết việc / Không có khâu cần xử lý / Không có việc · nút đầu trang: Vào ca · có tab Bộ phận tôi / Toàn chuỗi
ĐẠT  390 Kế toán: Mọi thứ ổn → không dòng khâu, không việc, có trạng thái rỗng
ĐẠT  Kế toán · ok: không lỗi JS / máy chủ
```

## Ảnh

Màn thật: `home-<vai>-<bad|ok>-<1366|390>.png` (coo · bep = Bếp trưởng · nvb = NV bếp · kd = NV kinh doanh · kho = NV kho · kt = Kế toán; bad = Có vấn đề, ok = Mọi thứ ổn), hộp chuỗi `home-coo-chuoi-12-khau-1366.png`, `home-bep-chuoi-12-khau-1366.png`. Mockup đối chiếu: `mockup-coo-bad-*.png`, `mockup-kd-bad-*.png` (đủ 24 ảnh mockup: chạy lại `home-2.mjs --mockup`).

## Chưa làm / còn rủi ro

- Tình huống "Mọi thứ ổn" chỉ giả lập trong trình duyệt (DB dev đang có khâu cần xử lý ở mọi vai).
- Chưa kiểm SQL Server 2022 thật (không đổi SQL).
- Anh tạm chấp nhận bản 9 (GAP-HOME-UI) – giao diện có thể làm lại sau.
