# HHN-1 – Hao hụt & nhà cung cấp (`dash-waste`) – biên bản kiểm 18/12/2026

Nhánh `feat/HHN-1-hao-hut-ncc` (từ main `22dc9197`) · API `:5196` + FE `:4206` trên DB dev · mockup `docs/frontend-handoff/assets/hao-hut-ncc` bản 1 (D-203).

## 1. Đối chiếu nghiệm thu (D-203)

| # | Yêu cầu | Kết quả | Bằng chứng |
|---|---|---|---|
| a | Kết luận to: tổng tiền, % giá trị nhập, so tháng trước, số khâu vượt | Đạt – 3,24 tỷ · 45,4 % giá trị nhập · ▲ 735,3 tr · vượt chuẩn ở 2 khâu | `HHN-1/admin-dash_waste_tab_ov-1366.png` |
| b | Chuỗi 5 khâu Nhận hàng · Sơ chế · Nấu · Chia & giao · Kho, có tiền / % / chuẩn / lý do / so tháng trước, bấm → tab chi tiết | Đạt | ảnh ov 1366 + 390; test `Five_stages_match_source_screens_and_trend_and_suppliers_are_consistent` (số khâu = số màn nguồn) |
| c | Cột chồng 6 tháng theo khâu (Chart.js qua `UI.chart`, `stacked`) | Đạt (dev chỉ có số T11, T12) | ảnh ov |
| d | Một kỳ chung ‹ Tháng › cho mọi tab, tab trong khung, `?tab=` | Đạt – 6 tab, link `?tab=ov|sup|ing|iv|loss|std` | 12 ảnh / vai |
| e | Tab Nguyên liệu (biểu đồ NCC + chuẩn, so giá thực) | Đạt | `*_tab_ing-*.png` |
| f | Định mức vs thực xuất: theo tháng hoặc khoảng ≤ 31 ngày, cột **Tiền chênh**, tổng | Đạt; dòng vượt nhiều tiền nhất lên đầu | `*_tab_iv-*.png` |
| g | Kiểm kê & hủy: 2 nút kèm tiền, lọc kho, cột Kho | Đạt | `*_tab_loss-*.png` |
| h | Chuẩn hao hụt giữ cách làm SCB-4.2, đưa về khuôn | Đạt; dòng chờ duyệt / đủ phiếu lên đầu | `*_tab_std-*.png` |
| i | **Giao xử lý** bất thường → WorkTask (SourceKey chống giao trùng) | Đạt ở máy chủ (test `Waste_anomaly_source_key_blocks_duplicate_while_open_and_rejects_foreign_prefix`); **chưa bấm được trên giao diện** – DB dev không có bất thường T10 → T1/2027 | xem mục 4 |
| j | Tab Nhà cung cấp: hao hụt sơ chế, giao thiếu, sự cố mở, đúng hạn, tiền mất thêm, đánh giá + lý do | Đạt | `*_tab_sup-*.png` |
| k | Hồ sơ NCC › tab **Hao hụt** (cùng số) + link `?tab=waste` | Đạt | `*-ncc360-hao-hut-*.png` |
| l | Xuất Excel theo tab đang xem (sheet tab lên đầu; không chọn tab → thứ tự sheet cũ) | Đạt | test `WasteReportScb15Tests.Export_returns_excel_with_four_sheets` |
| m | Tin bot hằng sáng trỏ `#/dash-waste?tab=ov` + nút "Mở bất thường" | Đạt (code + test job hiện có) | `BotJobs.WasteAlertDailyJob` |

## 2. Kiểm tự động

- `responsive-audit` 7 cỡ (390 / 768 / 820 / 900 / 1024 / 1180 / 1366), màn `dash-waste` (6 tab):
  - admin: 49 lượt, **0 lỗi**;
  - `uat.coo`, `uat.ops-scm`, `uat.ops-kit`, `uat.fin-acc`, `uat.ops-wh`: mỗi vai 49 lượt, **0 lỗi**.
- Full-flow `seed-demo.mjs --base :5196`: **255 / 255 đạt** (bộ DEMOSQ8AJO).
- `dotnet test`: chạy toàn bộ 1.255 test cùng lúc với 3 luồng khác trên cùng DB dev → 60 lỗi, trong đó 54 là hết thời gian chờ HttpClient. Chạy lại 60 test đó: 58 đạt. Còn 2:
  - `WasteReportScb15Tests` (thứ tự sheet) → **đã sửa**, đạt;
  - `RecipeApplyCt1Tests` – cũng đỏ ở nhánh LOTX-1b không liên quan, nghi do ROLE-2 đang đổi nhóm quyền trên DB dev; kiểm lại sau khi gộp ROLE-2.
- `ng build` xanh. Mở 6 tab + trang NCC bằng admin và `uat.coo`: 0 lỗi JS.
- Thời gian: GetOverview lần đầu 5,4 s (đệm 5 phút), GetTrend 140 ms, GetSuppliers 21 ms (đệm).

## 3. Sửa trong lúc kiểm

- Tiền trong lý do khâu hiện "3232,3 tr" → "3,23 tỷ" (định dạng vi-VN).
- Đánh giá NCC: "giao đúng hạn" chỉ tính khi có ≥ `Waste:FewSamplesPerMonth` (3) phiếu có ngày giao dự kiến (trước đó 1–2 phiếu trễ làm 22 NCC bị "Cần xem lại") – **PROPOSED – BA/PO CONFIRM**.
- Cột tên / lý do tự xuống dòng (cột Đánh giá bị khuất ở 1366); tab Nguyên liệu 2 : 3, < 1280 px xếp dọc; "-0 đ" ở Kiểm kê thiếu.

## 4. Chưa làm / còn rủi ro

- Nút **Giao xử lý** chưa bấm thử trên giao diện thật (không có dữ liệu bất thường); đã kiểm ở máy chủ.
- Ngưỡng `Waste:StageTargetPct`, `StageBadOverPct`, `Supplier*` là **PROPOSED** – chờ anh chốt.
- Khâu Kho dev = 3,23 tỷ do bộ dữ liệu thử hủy hàng (WASTE) – số thật của DB dev, không phải lỗi tính.
- Khâu Nấu dùng % chênh định mức (−62,5 % do mẻ dev chưa xuất kho), khác các khâu khác (% giá trị nhập); tiền Nấu chỉ tính phần vượt.
- `BUSINESS_FLOW_MAP.md` là file chưa commit của anh → chưa sửa được. Dòng cần sửa: mục Hao hụt – thay "4 khâu" bằng 5 khâu (thêm Kho), thêm "Giao xử lý → WorkTask (SourceKey WASTE:…)", "hồ sơ NCC › tab Hao hụt".
- Chưa kiểm trên SQL Server 2022 thật (máy không có Docker); không có SQL / script DB mới.
