# HHN-1 – bấm thử "Giao xử lý" bất thường hao hụt trên giao diện thật (21/12/2026)

Đóng mục còn treo của HHN-1 (biên bản `docs/uat-e2e/2026-12-18/HHN-1.md` mục 4: "nút Giao xử lý chưa bấm thử trên giao diện – DB dev không có bất thường").

**Dữ liệu:** DB dev tháng 10/2026 → 02/2027 vẫn **0 bất thường** (định mức = thực xuất ở cả 123 nguyên liệu tháng 12). Thử tạo bất thường thật bằng luồng nghiệp vụ (NV bếp xin xuất thêm 15 kg rau dền cho mẻ ME-261211-TRUA-04 → NV kho lập phiếu) **không được – hết tồn** → phiếu Nháp đã hủy có lý do [DEMO]. Vì vậy **dòng bất thường được giả lập ở trình duyệt** (bọc `Store.query('WasteReport/GetOverview')` thêm 1 dòng khâu Nấu, khóa `WASTE:COOK:202612:<rau dền>`); **mọi lệnh ghi là thật** trên API + DB dev.

| # | Vai | Bước | Kết quả |
|---|---|---|---|
| 1 | COO (uat.coo) | Hao hụt & nhà cung cấp › Tổng quan tháng 12 – thấy dòng bất thường có nút **Giao xử lý** (1366 + 390) | ✓ `1-bat-thuong-giao-xu-ly-*.png` |
| 2 | COO | Bấm Giao xử lý → hộp Giao việc điền sẵn "Xử lý hao hụt nấu: Rau dền (T12/2026)", mô tả, mức Gấp; chọn Bếp trưởng | ✓ `2-hop-giao-viec-1366.png` |
| 3 | COO | Giao việc → "Đã giao việc – người nhận thấy trên Trang chủ và nhận tin bot" (CV-261221-0017) | ✓ |
| 4 | COO | Bấm Giao xử lý lần 2 cùng bất thường → **bị chặn**: "Việc này đã được giao xử lý (CV-261221-0017) và chưa xong" | ✓ `3-giao-trung-bi-chan-1366.png` |
| 5 | Bếp trưởng (uat.ops-kit-head) | Trang chủ › Giao cho tôi: CV-261221-0017 · Mới · Gấp · nguồn `WASTE:COOK:…` · mở lại `#/dash-waste?tab=ov` · người giao COO | ✓ |
| 6 | Bếp trưởng | Nhận làm → Báo xong có kết quả | ✓ |
| 7 | COO | Xem việc: Đã xong + kết quả | ✓ |

Lỗi JS: 0. Script: chạy CDP headless (như `tools/ui-check`), không thêm công cụ vào repo vì dữ liệu giả lập chỉ dùng một lần.

**Còn lại:** bất thường thật (khâu Sơ chế / Nhận hàng / Nấu) sẽ tự hiện khi DB có dữ liệu lệch; ánh xạ "việc đã giao" lên dòng bất thường (`TaskNo` / `TaskStatus`) làm ở máy chủ và đã có test `Waste_anomaly_source_key_blocks_duplicate_while_open_and_rejects_foreign_prefix`.
