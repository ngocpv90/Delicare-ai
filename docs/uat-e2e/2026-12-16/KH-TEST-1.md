# KH-TEST-1 – Nghiệm thu sửa theo phản hồi khách thử nghiệm (D-199)

- Ngày: 16/12/2026 · nhánh `feat/KH-TEST-1-phan-hoi-khach` · DB dev (`(localdb)\MSSQLLocalDB` / AppDelicare) · API `http://localhost:5136` (Debug) · giao diện `ng serve` cổng 4212.
- Danh sách nghiệm thu = bảng A + bảng B + ảnh hưởng chéo trong mockup `docs/frontend-handoff/assets/phan-hoi-khach-thu-1/index.html`.
- File `Test_web` của khách **không có trên máy** (D-199 chỉ trích các mục T1…T17) → lượt này chạy lại theo đúng các mục T của D-199 bằng Chrome có giao diện / không giao diện (CDP). **Chạy lại đúng file Test_web trên production: chờ anh gửi file + cập nhật production.**

## 1. Ảnh màn thật cạnh mockup (1366 + 390)

| Vai (tài khoản) | Màn | Mockup 1366 | Thật 1366 | Mockup 390 | Thật 390 |
|---|---|---|---|---|---|
| COO (uat.coo) | Bảng điều hành – chọn kỳ (T1) | [ảnh](KH-TEST-1/mockup-coo-dash-1366.png) | [ảnh](KH-TEST-1/that-coo-dash-1366.png) | [ảnh](KH-TEST-1/mockup-coo-dash-390.png) | [ảnh](KH-TEST-1/that-coo-dash-390.png) |
| COO (uat.coo) | Hao hụt – theo khâu (T2) | [ảnh](KH-TEST-1/mockup-coo-waste-1366.png) | [ảnh](KH-TEST-1/that-coo-waste-1366.png) | [ảnh](KH-TEST-1/mockup-coo-waste-390.png) | [ảnh](KH-TEST-1/that-coo-waste-390.png) |
| COO (uat.coo) | Trung tâm Agent – AI chưa sẵn sàng (T3) | [ảnh](KH-TEST-1/mockup-coo-agent-1366.png) | [ảnh](KH-TEST-1/that-coo-agent-1366.png) | [ảnh](KH-TEST-1/mockup-coo-agent-390.png) | [ảnh](KH-TEST-1/that-coo-agent-390.png) |
| Quản trị (uat.fin-it) | Trung tâm Agent (T3) | [ảnh](KH-TEST-1/mockup-it-agent-1366.png) | [ảnh](KH-TEST-1/that-it-agent-1366.png) | [ảnh](KH-TEST-1/mockup-it-agent-390.png) | [ảnh](KH-TEST-1/that-it-agent-390.png) |
| Kinh doanh (uat.sal-sales) | Trang khách – Nhập Excel / Đặt vị trí (T8, T9) | [ảnh](KH-TEST-1/mockup-sal-c360-1366.png) | [ảnh](KH-TEST-1/that-sal-c360-1366.png) | [ảnh](KH-TEST-1/mockup-sal-c360-390.png) | [ảnh](KH-TEST-1/that-sal-c360-390.png) |
| Kinh doanh (uat.sal-sales) | Hợp đồng – không còn "(đã xóa)" (T7) | [ảnh](KH-TEST-1/mockup-sal-hd-1366.png) | [ảnh](KH-TEST-1/that-sal-hd-1366.png) | [ảnh](KH-TEST-1/mockup-sal-hd-390.png) | [ảnh](KH-TEST-1/that-sal-hd-390.png) |
| Thực đơn (uat.kit-plan*) | Món ăn – Sửa công thức 2 lần bấm (T16) | [ảnh](KH-TEST-1/mockup-plan-dish-1366.png) | [ảnh](KH-TEST-1/that-plan-dish-1366.png) | [ảnh](KH-TEST-1/mockup-plan-dish-390.png) | [ảnh](KH-TEST-1/that-plan-dish-390.png) |

\* Vai "Thực đơn (OPS-PLAN)" của mockup: trên DB dev quyền Sửa công thức nằm ở tài khoản uat.kit-plan (nhóm lập thực đơn); uat.ops-plan được kiểm ở responsive-audit.

Ghi chú khác mockup (chấp nhận): số liệu thật của DB dev (kỳ trước tháng 11 = 0 vì DB dev chưa có đơn giao tháng 11; % NVL / doanh thu 178,4 % do giá bán dữ liệu thử thấp). Bảng điều hành thật có thêm Doanh thu / Nguyên vật liệu cho vai có quyền Kết quả kinh doanh (COO) – vai không có quyền tiền (OPS-PLAN) không thấy (`showMoney=false`).

## 2. Kết quả từng mục

| Mục | Bước | Kết quả |
|---|---|---|
| T1 Bảng điều hành theo kỳ | COO › Bảng điều hành › Tổng quan › Ngày / Khoảng ngày / Tháng / Quý / Năm; ◀ ▶ | Đạt (1366 + 390). Tháng 12/2026: Suất 8.929 = PL_EST_MEALS; % NVL 178,4 = PL_EST_FOOD_PCT (Kết quả kinh doanh); quý = tổng 3 tháng; 31 ngày cộng = tháng (test SQL). ◀ về Tháng 11/2026; ▶ khóa ở kỳ hiện tại; ô Ca khóa khi không xem Ngày. Khoảng ngày đảo / > 366 ngày → báo lỗi. |
| T2 Hao hụt theo khâu | COO › Hao hụt & NCC › Tổng quan | Đạt. 4 khâu đúng thứ tự Nhận hàng · Sơ chế · **Nấu** · Chia & giao; Nhận hàng / Sơ chế = số cũ; Nấu = định mức vs thực xuất (công thức test); "n món chưa có công thức"; Nấu › Xem chi tiết mở tab Định mức vs thực xuất đúng tháng. DB dev tháng 12: Nấu −61,45 % (xuất ít hơn định mức – có dòng giải thích). |
| T3 AI chưa sẵn sàng | COO / FIN-IT › Trung tâm Agent › hỏi tự do | Đạt: máy dev không chạy Hermes → `Agent/GetHermesStatus` = `down`, màn hiện khung "Trợ lý AI chưa sẵn sàng", ô hỏi tự do khóa (1366 + 390). Hỏi nhanh vẫn chạy. Khung trợ lý nổi: có mã khóa ô hỏi, **chưa chụp được bằng script** (bộ chọn nút nổi) – kiểm tay khi lên production. |
| T4 Quay lại đúng dòng | Danh sách khách › mở khách trang 2 › ‹ Danh sách | Đạt: về đúng trang, cuộn tới và tô dòng vừa mở. |
| T7 Hợp đồng khách đã xóa | KD › Hợp đồng | Đạt: 0 dòng "(đã xóa)"; `Contract/GetDeletedCustomers` (test: khách đã xóa có 2 hợp đồng được liệt kê, hợp đồng đã xóa không tính). DB dev 0 dòng. |
| T8 Nhập điểm giao / người liên hệ từ Excel | KD (uat.sal-sales) › trang khách › Nhập Excel | Đạt: Tải file mẫu (điền sẵn mã khách) → chọn file → **Xem trước** (n hợp lệ / m lỗi, không ghi) → Ghi n dòng. Dòng của khách khác bị từ chối; quyền = Sửa `crm-customer` (D-97 – màn Điểm giao đã ẩn, gộp vào trang khách). |
| T9 Đặt vị trí không gõ tọa độ | KD › trang khách › điểm giao › Đặt vị trí | Đạt: không còn ô vĩ độ / kinh độ; bản đồ chọn điểm "Dùng vị trí này". |
| T15 Giữ tên cột khi cuộn | Mọi danh sách khuôn chung | Đạt: tên cột dính khi cuộn khung bảng (sửa ở khuôn danh sách chung `.table-wrap`; kiểm bằng script trên danh sách khách, các màn khác qua responsive-audit). |
| T16 Sửa công thức 2 lần bấm | uat.kit-plan › Món ăn › dòng "tên công thức lệch" › Sửa công thức | Đạt: 11 nút trên trang; 1 lần bấm mở chi tiết món tab Công thức, tạo bản Nháp (MON-0052-V3 trên DB dev), tô dòng chính, con trỏ ở ô định lượng. |

## 3. Kiểm chung

- `dotnet build` xanh; `dotnet test` **1.247 / 1.247** (lượt đầu 7 test SQL lỗi do worktree thiếu cấu hình dev – môi trường; chạy lại toàn bộ xanh).
- `full-flow.http` (seed-demo): **255 / 255** (bộ DEMOSQ5826).
- `ng build` xanh; không lỗi JS khi mở các màn trên.
- responsive-audit 8 màn × 7 cỡ (390 / 768 / 820 / 900 / 1024 / 1180 / 1366) × 4 vai (COO, SAL, OPS-PLAN, FIN-IT): **532 lượt đo · 0 lượt lỗi**.

## 4. Còn chờ

- Cập nhật production lên `main` (anh kiểm commit đang chạy + cho push `product`), rồi chạy lại các bước trên production.
- File `Test_web` của khách để chạy lại đúng từng bước bằng Playwright có giao diện.
- Dọn hợp đồng của khách đã xóa trên production (CHECK → anh duyệt danh sách → cleanup DryRun=1 → 0).
- Bật Hermes (anh nhập khóa Anthropic) – hạn mức đề xuất 3.000.000 đ / tháng, `Agent__ReadOnly=true` khi khách thử.
