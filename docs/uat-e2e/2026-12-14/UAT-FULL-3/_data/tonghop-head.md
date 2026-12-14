# UAT-FULL-3 – Biên bản tổng hợp (14/12/2026)

> UAT lại toàn bộ nghiệp vụ sau khi sửa UAT-FULL-2 (nhánh UAT-FULL-2-FIX, UF2-Y, MENU-FC-1, G2-HN-1) · kịch bản [UAT_KICH_BAN_THEO_VAI.md](../../UAT_KICH_BAN_THEO_VAI.md). Người chạy: Claude (đóng vai từng tài khoản `uat.*`).
> Chỉ thao tác trên màn như người dùng thật (Playwright có giao diện, form đăng nhập thật). **Không sửa code / dữ liệu tay trong lúc UAT** – chỉ ghi vấn đề. Truy vấn DB chỉ **đọc** để tìm nguyên nhân.

## 1. Chuẩn bị (2.0)

| Mục | Kết quả |
|---|---|
| Mã nguồn | `d5b04c14` (G2-HN-1) – nội dung trùng `main` @ `9c5c8b59` (đã gồm UAT-FULL-2-FIX, UF2-Y, GOLIVE-1.5, MENU-FC-1, G2-HN-1). Nhánh UAT `feat/UAT-FULL-3-uat-toan-bo` (worktree riêng), không sửa mã |
| Môi trường | DB dev (localdb `AppDelicare`), API bản publish của nhánh trên `http://localhost:5136` (`KitchenStore:Enabled = true`, `Leftover:Enabled = true`), FE `ng serve` `http://localhost:4211` |
| check-roles | **25/25 đạt** |
| full-flow | **250/250** (ngày thử 13/07/2028) |
| Ngày luồng | N = 14/12 (hôm nay, ngày ăn), N+1 = 15/12 · khách mới `[UAT-E2E] Thử Luồng 3` |
| Ảnh | 1366 + 390 cho bước luồng (`img/flow/`, đánh số toàn cục); ảnh quét từng vai ở `img/<vai>/` |
| Dữ liệu thô | `_data/flow.jsonl`, `_data/issues.jsonl`, `_data/sweep-*.jsonl` + `menu-*.json` |

**Phạm vi lượt ban ngày (14/12, 15:30 → 17:00):** E01→E03, E07→E11, E14→E21, E23, E24 + kịch bản từng vai 3.1→3.21 (lượt kiểm màn + quyền âm) + 3.Z quét 24 vai. **Lượt tối 14/12 20:04–21:10:** E04 (chốt đơn), E05 (sửa sau chốt → SAL-HEAD duyệt → người gửi nhận tin), E06 (job mua / MRP / nguyên liệu tối), E07 (kế hoạch 15/12, Việc của tôi COO / Mua hàng). **Lượt đêm 15/12 00:21:** E22 (job 22:00 / 23:30 / 00:15 + chạy lại tay). **Bán lẻ đang tạm tắt (GOLIVE-1)** → 3.13 B5, 3.16 B2, 3.21 không áp dụng.

**Kết luận nhanh:** luồng chính từ hợp đồng → đơn → mua → nhận → xuất → nấu → chia → giao → phản ánh **chạy thông**, không còn 🔴. Lỗi 🔴 của UAT-FULL-2 (WH2-E15-1 ghi sổ xuất, LOG2-E19-1 chuyến cũ cả ngày) **đã đóng**. Còn **5 🟠**: PLAN3-E06-1 (job 21:00 báo "0 nguyên liệu thiếu" vì bảng nhu cầu rỗng, trong khi màn Kế hoạch báo 20, Mua hàng báo 7), SALES3-E05-1 (sau 20:00 đơn đã "Đang sản xuất" nên không xin sửa số được – chỉ thêm được bằng Đơn phát sinh), KSTORE3-E17-1 (khai cơm dư đã nấu bị mất), KIT3-E16-1 (định mức Sa tế 1 lọ / suất) và G3-HN-1 (chuông cảnh báo quét AuditChange → 500 khi 24 phiên cùng mở). Đối soát → bảng kê → kế toán (E20 sau POD, E23) **chưa kiểm được trọn** vì đơn chỉ sang "Đã giao" khi giao đủ mọi ca, mà tài xế ca Trưa / Tối không có tài khoản `uat.*`.
