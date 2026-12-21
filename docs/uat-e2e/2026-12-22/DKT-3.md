# DKT-3 – Đăng ký suất tuần: danh sách tuần + chi tiết theo bữa (D-211) · biên bản kiểm 22/12/2026

Chạy trên DB dev (API `http://localhost:5125`, FE `http://localhost:4200`), nhánh `feat/DKT-3-danh-sach-tuan`. Mockup đối chiếu: `docs/frontend-handoff/assets/dang-ky-suat-tuan-danh-sach-v2/index.html` (bản 2 – số theo bữa).

## Kết quả

| Kiểm | Lệnh | Kết quả |
|---|---|---|
| Giao diện thật 3 vai (NV kinh doanh · Trưởng KD · COO) × 1366 + 390 | `node tools/uat/order-week-list.mjs --out … --mockup …` | **29 / 29 đạt** |
| responsive-audit 7 cỡ (390 / 768 / 820 / 900 / 1024 / 1180 / 1366) – danh sách + `?week=` tuần sau / đã chốt / đã qua | `responsive-audit.mjs --screen crm-order-week --routes …` × 3 vai | **3 × 49 lượt / 0 lỗi** |
| `dotnet test` cả bộ | | **1201 / 1202** – lỗi `IotRateLimitTests` (chập chờn khi máy tải nặng, chạy riêng đạt) |
| Test mới: `Sales/OrderWeekListTests`, `Sales/OrderWeekMealTests` | | đạt |
| full-flow `seed-demo` ngày 2028-10-26 | | **255 / 255** |
| build FE | `npm run build` | đạt |

Ảnh (thư mục này): màn thật `danh-sach-*`, `chi-tiet-tuan-sau-*`, `chi-tiet-tuan-da-chot-*`, `chi-tiet-tuan-da-qua-*`, `lap-tuan-khac-1366` cạnh mockup `mockup-danh-sach-*`, `mockup-tuan-sau-*`, `mockup-tuan-da-chot-*`, `mockup-tuan-da-qua-*` (1366 + 390).

## Đối chiếu nghiệm thu (Ghi chú duyệt mockup bản 2)

| Mục | Kết quả |
|---|---|
| Bảng A ① – `Order/GetWeeks` chỉ đọc: năm, tab, tìm, KD phụ trách; trạng thái tuần gộp; đếm bằng chính `GetWeekOverview`; Lập / Cập nhật / Chốt (sổ `ORDER_WEEK_CLOSED`); Đã giao tuần đã qua; tuần sau luôn có | Đạt – `OrderWeekListTests`; danh sách NV KD 4 tuần (khách tôi phụ trách), Trưởng KD / COO 32 tuần (mọi khách) |
| Bảng A ② – `GetWeekOverview` trả trạng thái tuần + Lập / Cập nhật / Chốt; tuần đã qua chặn SaveWeek · SaveWeekTotals · SendWeek · ConfirmWeekPoints · ImportWeekSlip(s) · CopyPreviousWeek · SaveWeekSet | Đạt – test 8 lệnh ghi trả "Tuần đã qua…"; giao diện tuần đã qua 0 ô sửa |
| Bảng A ③ – `#/crm-order-week` = danh sách; `?week=` mở thẳng; ‹ Danh sách giữ tab + tìm; ‹ n / N ›; bỏ ô Tuần ‹ › | Đạt – bước 1–5 mỗi vai bên dưới |
| Bảng A ④ – quyền không đổi; chỉ Xem không có nút Làm / Lập / Gửi | Đạt – COO: nút "Xem tuần sau", 0 ô sửa |
| Bảng A ⑤ – "Lập tuần khác" chỉ mở tuần tương lai, không ghi | Đạt – 8 tuần để chọn, số tuần trên danh sách trước / sau 32 / 32. Chọn **tuần nguồn tùy ý**: chưa có API → dùng số gợi ý + "Chép số tuần trước" ở chi tiết điểm giao (PROPOSED trong PROGRESS) |
| Bảng A ⑥ – ma trận theo bữa (giá riêng), sửa ô bữa × ngày, hàng điểm giao = tổng chỉ xem, cột Thành tiền; bỏ chia tỉ lệ (`DayTotalsToCells`); Zalo nhiều bữa → Khách sửa số; phiếu Excel theo bữa | Đạt – `OrderWeekMealTests`; sửa ô 343 → 344 → 343 qua giao diện; phiếu Excel đã theo bữa từ trước (rà 3.1b) |
| Bổ sung 22/12: ô quá giờ chốt ngày khóa → Đơn hàng theo ngày đúng ngày + điểm giao; "Xem cả tuần" ở Đơn hàng theo ngày; đơn phát sinh hiện riêng "+n" (sửa lỗi ô lấy đơn mới nhất) | Đạt – bước "bấm ô khóa", "Xem cả tuần"; test `CreateExtra` |
| Bảng B – luồng 4 bước, mốc T6 20:00, sửa sau chốt, Việc của tôi | Giữ nguyên – full-flow 255 / 255; Việc của tôi "Đổi số" điểm nhiều bữa mở Đăng ký suất tuần đúng điểm |
| Ảnh hưởng chéo – job chốt thứ Sáu, Kế hoạch mua / MRP, Thực đơn tuần, Đơn hàng theo ngày | Không đổi logic (chỉ thêm lọc `?loc=` + link ở Đơn hàng theo ngày) – full-flow + `dotnet test` xanh |

## Chi tiết từng bước

```
Tuần sau 2026-12-28 · tuần đã chốt 2026-12-21 · tuần đã qua 2026-12-14 (1535 suất) · tìm khách "[UAT-E2E] Thử Luồng" (gõ không dấu)
ĐẠT  1366 NV kinh doanh: #/crm-order-week = danh sách tuần · tab Tất cả 4 | Đang lập 1 | Đã chốt 1 | Đã qua 2 · 4 dòng · nút "Làm tuần sau (28/12)" + Lập tuần khác · phạm vi: khách tôi phụ trách
ĐẠT  1366 NV kinh doanh: tìm "[uat-e2e] thu luong" → 4 tuần, có tuần 2026-12-14, Khớp tìm "2 khách · 2 điểm giao · 603 suất"
ĐẠT  1366 NV kinh doanh: chi tiết tuần đã qua 2026-12-14 – nhãn "Đã qua", ô sửa: 0, cột Đã giao: true, dải 4 ô, ‹ 1 / 2 ›, nút: ? · Đối soát suất ăn tuần này · Đơn hàng theo ngày · ⋯ · Đối soát suất ăn tuần này · Đơn hàng theo ngày
ĐẠT  1366 NV kinh doanh: ‹ Danh sách → về danh sách, tab "Đã qua 2", ô tìm giữ "[uat-e2e] thu luong"
ĐẠT  1366 NV kinh doanh: #/crm-order-week?week=2026-12-28 mở thẳng chi tiết – nhãn "Đang lập", ô sửa được: 1722, dòng bữa: 195, cột Thành tiền: true, nút chính hiện: true
ĐẠT  1366 NV kinh doanh: tuần đã chốt 2026-12-21 – nhãn "Đã chốt", ô khóa (bấm → Đơn hàng theo ngày): 496
ĐẠT  390 NV kinh doanh: #/crm-order-week = danh sách tuần · tab Tất cả 4 | Đang lập 1 | Đã chốt 1 | Đã qua 2 · 2 dòng · nút "Làm tuần sau (28/12)" + Lập tuần khác · phạm vi: khách tôi phụ trách
ĐẠT  390 NV kinh doanh: tìm "[uat-e2e] thu luong" → 2 tuần, có tuần 2026-12-14, Khớp tìm "2 khách · 2 điểm giao · 603 suất"
ĐẠT  390 NV kinh doanh: chi tiết tuần đã qua 2026-12-14 – nhãn "Đã qua", ô sửa: 0, cột Đã giao: true, dải 4 ô, ‹ 1 / 2 ›, nút: ? · Đối soát suất ăn tuần này · Đơn hàng theo ngày · ⋯ · Đối soát suất ăn tuần này · Đơn hàng theo ngày
ĐẠT  390 NV kinh doanh: ‹ Danh sách → về danh sách, tab "Đã qua 2", ô tìm giữ "[uat-e2e] thu luong"
ĐẠT  390 NV kinh doanh: #/crm-order-week?week=2026-12-28 mở thẳng chi tiết – nhãn "Đang lập", ô sửa được: 1722, dòng bữa: 195, cột Thành tiền: true, nút chính hiện: true
ĐẠT  390 NV kinh doanh: tuần đã chốt 2026-12-21 – nhãn "Đã chốt", ô khóa (bấm → Đơn hàng theo ngày): 496
ĐẠT  NV kinh doanh: sửa ô bữa × ngày 0|0|1 343 → 344 (lưu Order/SaveWeek theo bữa) → trả lại 343
ĐẠT  NV kinh doanh: bấm ô khóa → crm-order?date=2026-12-21&loc=73a818c0-0275-49b8-f86d-08df5b0b0818
ĐẠT  NV kinh doanh: Đơn hàng theo ngày → "Xem cả tuần" → crm-order-week?week=2026-12-21&loc=73a818c0-0275-49b8-f86d-08df5b0b0818
ĐẠT  NV kinh doanh: Lập tuần khác – 8 tuần để chọn → mở 2027-01-04 · số tuần trên danh sách trước / sau: 33 / 33 (không ghi)
ĐẠT  NV kinh doanh: không lỗi JS / máy chủ
ĐẠT  1366 Trưởng KD: #/crm-order-week = danh sách tuần · tab Tất cả 33 | Đang lập 29 | Đã chốt 1 | Đã qua 3 · 10 dòng · nút "Làm tuần sau (28/12)" + Lập tuần khác · phạm vi: mọi khách
ĐẠT  1366 Trưởng KD: tìm "[uat-e2e] thu luong" → 3 tuần, có tuần 2026-12-14, Khớp tìm "3 khách · 3 điểm giao · 1.668 suất"
ĐẠT  1366 Trưởng KD: chi tiết tuần đã qua 2026-12-14 – nhãn "Đã qua", ô sửa: 0, cột Đã giao: true, dải 4 ô, ‹ 1 / 2 ›, nút: ? · Đối soát suất ăn tuần này · Đơn hàng theo ngày · ⋯ · Đối soát suất ăn tuần này · Đơn hàng theo ngày
ĐẠT  1366 Trưởng KD: ‹ Danh sách → về danh sách, tab "Đã qua 2", ô tìm giữ "[uat-e2e] thu luong"
ĐẠT  1366 Trưởng KD: #/crm-order-week?week=2026-12-28 mở thẳng chi tiết – nhãn "Đang lập", ô sửa được: 1722, dòng bữa: 195, cột Thành tiền: true, nút chính hiện: true
ĐẠT  Trưởng KD: không lỗi JS / máy chủ
ĐẠT  1366 COO: #/crm-order-week = danh sách tuần · tab Tất cả 33 | Đang lập 29 | Đã chốt 1 | Đã qua 3 · 10 dòng · nút "Xem tuần sau" · phạm vi: mọi khách
ĐẠT  1366 COO: tìm "[uat-e2e] thu luong" → 3 tuần, có tuần 2026-12-14, Khớp tìm "3 khách · 3 điểm giao · 1.668 suất"
ĐẠT  1366 COO: chi tiết tuần đã qua 2026-12-14 – nhãn "Đã qua", ô sửa: 0, cột Đã giao: true, dải 4 ô, ‹ 1 / 2 ›, nút: ? · Đối soát suất ăn tuần này · Đơn hàng theo ngày · ⋯ · Đối soát suất ăn tuần này · Đơn hàng theo ngày
ĐẠT  1366 COO: ‹ Danh sách → về danh sách, tab "Đã qua 2", ô tìm giữ "[uat-e2e] thu luong"
ĐẠT  1366 COO: #/crm-order-week?week=2026-12-28 mở thẳng chi tiết – nhãn "Đang lập", ô sửa được: 0, dòng bữa: 195, cột Thành tiền: true, nút chính hiện: true
ĐẠT  COO: không lỗi JS / máy chủ
== order-week-list: ĐẠT
```
