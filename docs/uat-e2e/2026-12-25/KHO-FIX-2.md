# UAT-E2E KHO-FIX-2 – Xuất cho bếp theo ca + quét tem bằng camera (D-222) – 25/12/2026

Nhánh `feat/KHO-FIX-2` (từ `origin/product` 47e53da7), API 5126 + FE 4230 trên **DB dev**. Tài khoản `uat.*` (mật khẩu chỉ nạp từ `tools/uat/uat.local.env`, không in).
Ảnh chụp **không đưa vào repo** (có dữ liệu dev) – nằm ở `D:\Duan\Delicare\KHO-FIX-2-anh\` (máy anh). Kịch bản chạy bằng Chrome headless (scratch `ko1 … ko19.mjs`).

| # | Vai | Bước | Kết quả | Ảnh |
|---|---|---|---|---|
| 1 | uat.ops-wh | Việc kho hôm nay › Xuất cho bếp, ngày có 4 món / 2 kho | Một bảng cả ca theo kho → nguyên liệu; 1 nút chính dưới cùng; 1366×768 không cuộn mới thấy nút | `out-admin-1366/820/390.png` |
| 2 | uat.ops-wh | Quét tem sai mã / đúng mã | Sai → "Không tìm thấy lô"; đúng → áp cho mọi phiếu ca cùng nguyên liệu ở cả 2 kho, dòng "Đã quét tem" | `scan-open-1366.png`, `scan-done-1366.png` |
| 3 | uat.ops-wh | Ghi sổ xuất ca, bấm 2 lần liền | Trừ kho **một lần** (70 / 27 / 200 – khớp định mức, giá vốn = tiền lô) | `post-dlg-1366.png`, `posted-1366.png` |
| 4 | uat.ops-wh | Hủy lần xuất này | Hàng về tồn, giữ chỗ lại, phiếu nháp ca lập lại (gạo 18, gà 27); bếp đã nhận → máy chủ chặn (test) | `cancel-dlg-1366.png`, `out-aftercancel-*.png` |
| 5 | uat.ops-wh | Việc phát sinh / Xuất bổ sung loại Khác vượt định mức | Cảnh báo vượt, bắt lý do; gắn mẻ ngày + ca; xem Theo mẻ | `extra-dlg-1366.png`, `batch-1366.png` |
| 6 | uat.ops-wh | Nhập kho › Xem ở phiếu ca | Mở đúng ngày + ca, tô dòng nguyên liệu | `deeplink-hl-1366.png` |
| 7 | uat.ops-scm-head | Như 2 – 4 | Đạt | `role-uat.ops-scm-head-1366.png` |
| 8 | uat.ceo-coo | Mở Xuất cho bếp | Chỉ xem ("Nhân viên kho quét tem và ghi sổ"), không nút quét / ghi sổ; gọi API ghi → 403 (test) | `role-uat.ceo-coo-1366.png` |
| 9 | uat.ops-kit | Việc kho hôm nay | Không có tab Xuất cho bếp (nhận ở Bếp hôm nay) | `role-uat.ops-kit-1366.png` |
| 10 | admin | Hộp quét – camera bị từ chối | Báo cách cho phép (iPhone / Android) + Thử lại / Gõ mã; Gõ mã chuyển chế độ máy quét | `cam-nocam-1366.png` |
| 11 | admin | Camera giả (luồng video có QR thật `/l/<lô>`) | jsQR đọc được, xác nhận 1 lần; đóng hộp → track "ended" (camera tắt hẳn) | `cam-fake-scan-1366.png` |
| 12 | admin | Vào bằng http (giả lập không https, máy cảm ứng) | Hộp quét ghi "Camera chỉ mở được khi vào ứng dụng bằng địa chỉ https://" | – |
| 13 | uat.ops-wh | Chuyển kho: lập (quét thêm dòng) / nhận (quét tô dòng) | Đạt; phiếu thử CK-261225-0001 [DEMO] đã hủy | `transfer-compose/receive-1366.png` |
| 14 | admin | Quét tìm lô · Theo lô quét → chọn việc · Đề xuất hủy quét chọn dòng | Đạt; tem việc khác → "không thuộc việc này" + lô ở đâu | `find-lot-admin-1366.png`, `lot-tab-scan-admin-1366.png` |
| 15 | uat.ops-kit | Sơ chế, `Prep:ScanAfterPrep=true`: quét tem lô 2 của phiếu 2 NCC | Con trỏ tới ô cân SC-261222-0004; tem việc khác bị từ chối | `prep-scan-uat.ops-kit-1366/390.png` |
| 16 | uat.ops-wh | Nhập kho, `Prep:ScanAfterPrep=true`: quét tem của phiếu SC-261214-0007 | Nhập kho cả phiếu 1 lần, có Hoàn tác | `post-scan-uat.ops-wh-1366.png`, `post-scan-done-uat.ops-wh-1366.png` |
| 17 | uat.ops-kit / uat.ops-wh | `Prep:ScanAfterPrep=false` (mặc định) | Không có ô quét; Nhập kho còn ô Chọn cả trang | – |
| 18 | – | 320 → 1920 px | Không tràn ngang; thanh nút không bị tabbar che (≤ 820 px đẩy lên 62 px) | – |

**Chưa kiểm:** camera trên **điện thoại thật** (iPhone Safari, Android Chrome, web app đã cài) – bước thử ở PROGRESS mục KHO-FIX-2. Giao sơ chế (#ktGiveScan) và Cấp cho mẻ (#ksScan) chưa bấm được trên giao diện vì DB dev không có dòng Chờ giao sơ chế / việc cấp cho mẻ lúc thử.
