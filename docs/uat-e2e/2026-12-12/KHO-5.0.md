# KHO-5.0 – Vá ngay: Ghi sổ xuất kho theo ca ở Chứng từ kho (D-188 o) · 12/12/2026

Môi trường: UAT local (API :5125, FE :4200, DB dev `AppDelicare`), tài khoản `uat.*` (không phải admin). Kịch bản trình duyệt thật (Chrome headless).

**Chuẩn bị dữ liệu:** 25 / 26 ca Nháp trên DB dev là phần dư của test ([DEMO] thịt bò, lô hết tồn → máy chủ từ chối đúng: "Không đủ tồn khả dụng…").
Phiếu PX-261210-0007 (kế hoạch KS-261211, ca Trưa): `uat.ops-wh` quét lô thay thế còn tồn `LO-261208-TDK-06` qua `MaterialIssue/ScanLot` (lý do lệch FEFO "Không tìm thấy lô gợi ý") – đúng lệnh hộp Quét lô gọi.

| # | Vai | Bước | Kết quả | Đánh giá |
|---|---|---|---|---|
| 1 | uat.ops-wh | Chứng từ kho › Xuất kho: khối "Phiếu xuất theo ca – Ghi sổ cả ca" + nút Quét lô / Ghi sổ / Hủy trên dòng Nháp | khối có 26 ca; 6 dòng Nháp trên trang đầu đủ 3 nút | Đạt |
| 2 | uat.ops-wh | Bấm Quét lô trên phiếu Nháp | mở hộp quét tem lô (`APP.issueScan`) | Đạt |
| 3 | uat.ops-wh | Ghi sổ cả ca Trưa – kế hoạch KS-261211 (1 phiếu Nháp) | "Đã ghi sổ 1 phiếu xuất của ca" | Đạt |
| 4 | uat.ops-wh | Sau ghi sổ | ca hết Nháp → rời khối; số trên tab Xuất kho 26 → 25 | Đạt |
| 5 | uat.ops-kit (chỉ Xem `scm-issue`) | Chứng từ kho › Xuất kho | không có khối ca, 0 nút; vẫn xem 20 dòng | Đạt |
| 6 | – | Lỗi JS / HTTP 500 suốt kịch bản | không có | Đạt |
| 7 | uat.ops-wh | Ca không đủ tồn → Ghi sổ cả ca | máy chủ từ chối, thông báo màu cảnh báo "Đã ghi sổ 0 phiếu … phiếu lỗi: Không đủ tồn…", dữ liệu không đổi | Đạt |

Ảnh: `docs/frontend-handoff/assets/kho-5-0/` (1366 + 390 của uat.ops-wh, hộp quét lô, uat.ops-kit).
responsive-audit `scm-docs` + `scm-docs?tab=issue` (390 / 820 / 1180 / 1440): 12 lượt, 0 lỗi.
full-flow 226/226; build FE đạt.
