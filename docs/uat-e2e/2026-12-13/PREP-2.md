# Biên bản nghiệm thu PREP-2 – Toàn vẹn sơ chế & số lẻ khi nhận (13/12/2026)

Nhánh `feat/PREP-2-so-che-so-le` · DB dev `AppDelicare` · API 5125 + giao diện 4200 · Playwright có giao diện · ảnh ở `PREP-2/img/`.

## 1. Chuyển đổi dữ liệu trên DB dev (chạy thật)

| Bước | Lệnh | Kết quả |
|---|---|---|
| Kiểm trước | `DB/scripts/CHECK_prep_integrity.sql` | TRUNG_DONG_NHAP 1 · DONG_SO_LE 1 · PO_SO_LE 4 |
| Chạy thử | `PrepOrder/RepairLines` DryRun=true (admin) | gỡ 1 dòng trùng + 1 dòng số lẻ ở SC-261213-0009 – không ghi |
| Chạy thử | `PurchaseOrder/SettleRemainders` DryRun=true | 4 đơn: PO-261208-0005 / 0006 / 0007, PO-261210-0017 – không ghi |
| Chạy thật | cả hai, DryRun=false | gỡ 1 + 1 dòng; đóng 4 đơn (Đã nhận đủ) |
| Chạy lại lần 2 | cả hai, DryRun=false | 0 / 0 / 0 việc |
| Kiểm sau | `CHECK_prep_integrity.sql` | 0 · 0 · 0 |

SC-261213-0009 sau chuyển đổi: cân trước 148,6598 kg (đúng 1 dòng phiếu nhập), cân sau 140,5 kg, hao hụt 5,49 %. Nhân viên kho không có quyền gọi lệnh chuyển đổi (403 với uat.ops-wh / uat.ops-kit – đúng, lệnh dành cho quản trị).

## 2. Chạy lại UAT E11 → E13

| Bước | Vai | Thao tác | Kết quả | Ảnh |
|---|---|---|---|---|
| E11.1 | uat.ops-wh | Mở Việc kho hôm nay › Nhận hàng | 5 dòng "Chờ nhận" số lẻ (0,0001–0,0003 kg) không còn; dòng nhận 0,0002 kg (PO-261208-0036) không còn ở "Chờ giao sơ chế" | `E11-0-kho-hom-nay-390.png` |
| E11.2 | uat.ops-wh | Nhận theo số đơn PO-261209-0040 (+ PO-261209-0043) | Ô chọn đơn ghi **Đơn mua chờ nhận (hôm nay và sắp tới)**; Kho nhận chỉ còn Kho khô / mát / đông (không còn 25 kho [DEMO]) | `E11-1-…-1366/390.png` |
| E11.3 | uat.ops-wh | Nhiệt độ thùng xe 6,5 °C → Lưu khi chưa ghi khắc phục | Hiện **một** ô "Khắc phục chung cho cả xe *"; thông báo *Nhiệt độ thùng xe ở vùng nhận có điều kiện – ghi một khắc phục chung cho cả xe…* | `E11-2-thieu-khac-phuc-1366.png` |
| E11.4 | uat.ops-wh | Ghi khắc phục chung → Lưu | Lưu 2 phiếu nhập, lập sự cố nhiệt độ, có nút Hoàn tác | `E11-3-luu-hoan-tac-1366.png` |
| E11.5 | uat.ops-wh | Bấm Hoàn tác | *Đã hoàn tác phiếu nhập PN-261213-0055, PN-261213-0056 – hàng về Chờ nhận, tem chưa in*; 2 sự cố tự lập bị hủy; tem không tải (chờ hết 10 giây hoàn tác) | `E11-4-da-hoan-tac-1366.png` |
| E12.1 | uat.ops-kit (API, 2 yêu cầu song song) | Quét lô LO-261208-TDK-17 hai lần cùng lúc | 1 phiếu SC-261213-0016 (1 dòng); yêu cầu kia: *Lô LO-261208-TDK-17 đã nằm trong phiếu sơ chế SC-261213-0016* | – |
| E12.2 | uat.ops-kit | Tab Sơ chế: gõ 160 + Enter | *Đã ghi 160 kg Thịt nạc vai heo đông lạnh sau sơ chế – hao hụt 9,6 % (trung bình 30 ngày 5,5 %) – chờ Kho nhập kho* | `E12-1…`, `E12-2-can-sau-thong-bao-1366.png` |
| E13.1 | uat.ops-wh | Tab Nhập kho: SC-261213-0009 (trước đây kẹt "Không đủ tồn") | Cột Cần chú ý: *Hao hụt lệch định mức 25 % – cân kiểm*; hộp Cân kiểm nêu *Hao hụt 5,5 % – lệch định mức 25 %* | `E13-1…`, `E13-2-can-kiem-1366.png` |
| E13.2 | uat.ops-wh | Cân kiểm 140,5 → Nhập kho | *Đã nhập kho Thịt nạc vai heo đông lạnh theo số cân kiểm 140,5* | `E13-3-nhap-kho-xong-1366.png` |
| E13.3 | uat.ops-wh (API) | Nhập kho SC-261213-0016 (người cân là uat.ops-kit) | Đạt | – |

## 3. Đóng mã vấn đề

| Mã | Mức | Trạng thái | Bằng chứng |
|---|---|---|---|
| KIT-E12-4 | 🟠 | Đã đóng | khóa `Prep:GiveLine` + kiểm theo lô / dòng phiếu nhận; E12.1; test `Prep2IntegrityTests`; chuyển đổi mục 1 |
| WH-E13-2 | 🟠 | Đã đóng | E13.1–E13.2; thông báo `PrepLotShort` nêu lô / còn / cần / cách gỡ |
| WH-E11-1 | 🟠 | Đã đóng | ngưỡng `Receiving:Rounding*`; E11.1; `SettleRemainders` |
| WH-E13-1 | 🟡 | Đã đóng | dòng ≤ 0,001 không đi luồng sơ chế; E11.1 |
| WH-E13-3 | 🟡 | Đã đóng | mốc định mức / ngưỡng chung 25 %; E13.1; test `Waste_baseline…` |
| WH-E11-2 | 🟡 | Đã đóng | E11.3 |
| WH-E11-4 | 🟡 | Đã đóng | E11.5 (cùng cách cho Nhập kho sau sơ chế ở Kho hôm nay) |
| WH-E11-3 | ⚪ | Đã đóng | E11.2 |
| KIT-E12-3 | ⚪ | Đã đóng | E12.2 |
| KIT-E12-2 | 🟡 | Đã đóng (mã) | cột NCC gộp tên trùng (`new Set`) – dữ liệu UAT hôm nay không có phiếu nhiều dòng cùng NCC để chụp |
| QA-E14-3 | 🟡 | Một phần | phần ngưỡng: không lập sự cố "Giao thiếu" số lẻ (`Receiving:ShortIncident*`, test). Phần sắp xếp danh sách sự cố → QA-1 |

## 4. Kiểm tra chung
- `dotnet test`: xanh (mục PROGRESS). `full-flow.http`: 238/238. `ng build`: đạt.
- responsive-audit `scm-today, scm-prep` × uat.ops-wh, uat.ops-kit × 7 cỡ: 14 lượt, 0 lỗi.

## 5. Còn mở
- **PREP-2-N1 (🟡, mới):** phiếu sơ chế lập bằng quét tem lô (không gắn dòng phiếu nhận) không hiện ở Việc kho hôm nay › Nhập kho. Chế độ Đầy đủ ẩn ô quét nên bình thường không phát sinh, nhưng HDSD 05 vẫn ghi "quét tem lô ở tab Sơ chế" cho tồn thô cũ. Đề xuất xử lý ở KTS-1 / UAT-FULL-2: hiện phiếu không có dòng phiếu nhận ở tab Nhập kho (hoặc bỏ dòng HDSD).
- Tem chờ hết thời gian hoàn tác ở **Nhập kho sau sơ chế** chỉ kiểm bằng đọc mã (không còn dòng để thao tác trên giao diện).
- Chuyển đổi gán người sửa phiếu SC-261213-0009 = quản trị (cột "Người cân" ở bảng lấy người sửa cuối); quy tắc chặn tự nhập kho dùng nhật ký nên không ảnh hưởng.
