# GH-2b – chốt 4 mục tồn của GH-2 (16/12/2026, DB dev, Playwright có giao diện)

Anh giao em tự chọn phương án tốt nhất cho 4 mục còn lại của GH-2. Ảnh trong thư mục `GH-2b/`.

| # | Vai | Bước | Kết quả | Ảnh |
|---|---|---|---|---|
| 1 | OPS-PLAN | Định mức bao bì: lập 4 buổi (1 combo đũa thìa / suất, [DEMO]) → Gửi duyệt | 4 × "Đã gửi duyệt định mức" | – |
| 2 | COO | Duyệt XN-261216-019…022 | 4 × 200, ma trận: bản 1 áp dụng cho Sáng / Trưa / Tối / Đêm | – |
| 3 | OPS-KIT | Nấu 35 mẻ ca Trưa 16/12 (78 °C, lưu mẫu) | 35 / 35 | – |
| 4 | OPS-KIT | Chia suất › Trưa › Theo món › "Xong món này" × 7 | 7 / 7 món, 22 / 22 điểm; **PX-261216-0011 phiếu xuất bao bì Nháp (suất trưa, 6.480 suất) lập một lần**, không còn câu "Chưa có định mức…" (KIT3-E18-1) | 01-ops-kit-chia-trua-da-du-1366 |
| 5 | OPS-LOG | Giao hàng hôm nay › Trưa › Xe / tài xế → [UAT] Tô Văn Yên | "Đã cập nhật xe / tài xế", chuyến Đã xếp lên xe | 02-ops-log-xep-trua-1366 |
| 6 | OPS-DRV | Chuyến của tôi › Xuất bến 66 °C → Bàn giao 22 điểm | 22 / 22, khay điền sẵn = suất × 1 (khay inox) | 03-ops-drv-giao-du-trua-1366 |
| 7 | OPS-POS | Việc của tôi | dòng **"3 điểm đã nhận hàng – xác nhận suất phục vụ"** → Xác nhận suất mở Đối soát tab Chờ xác nhận | 04-…-1366 / 390, 05-… |
| 8 | OPS-LOG | Sổ giao hàng | tab **Chuyến 12 · Giao nhận 73 · Chia suất 1.767 · Khay hộp 100** (khớp GetBookCounts) | 06-…-1366 / 390 |
| 9 | OPS-LOG | Sổ giao hàng › Khay hộp › Khay tại bếp | Khay inox: sạch 5.150 · chờ kiểm 14.814 · cần ngày mai 13.787 (1 khay / suất) · thiếu 8.637 | 07-… |

Kiểm: `dotnet test` 1.238 / 1.238 · full-flow 255 / 255 · ng build xanh · responsive-audit 120 lượt 0 lỗi (log-execution, log-packing-order, log-my-trip, log-packaging-norm, hr-my × 7 vai × 5 cỡ).
