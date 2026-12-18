# UAT-FULL-4 – OPS-KIT (uat.ops-kit) – 18/12/2026

**Kết luận vai:** Một phần – E12 sơ chế, E16 nấu / khắc phục, E18 chia suất đạt; Quýt bắt lõi ≥ 70 °C, mẻ chờ Kho mà Kho không có phiếu (KIT4-E16-1, KIT4-E16-3); giao dư (KIT4-E17-1, -2).

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **19** mục / mong đợi 19 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Hao hụt & nhà cung cấp · Phê duyệt0 · Thực đơn tuần · Món ăn · Việc kho hôm nay · Tình trạng kho · Chứng từ kho · Bếp hôm nay · Chia suất & đóng gói · Kế hoạch sản xuất · Sổ sản xuất · Ghi ATTP hôm nay · Sổ ATTP · Phân ca · Chấm công · Nghỉ & đổi ca · Danh mục · Kho tri thức
- Trang đầu: [088-ops-kit-trang-dau-1366.png](img/flow/088-ops-kit-trang-dau-1366.png), [088-ops-kit-trang-dau-390.png](img/flow/088-ops-kit-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/acc-voucher` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/scm-po` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |

## Các bước luồng đã chạy

| # | Bước | Thao tác | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|---|
| 26 | E12 | Việc kho hôm nay › Sơ chế (vai Tổ sơ chế): 4 phiếu SC-261218-0007…0010 tự giao từ Kho lúc nhận | Gõ số cân sau + Enter từng dòng: Cải thảo 480 kg (12,9 % / định mức 20 %), Gừng 5,2 (10 %), Hành tàu 4,6 (10,9 % / định mức 5 %), Củ sả 8,8 (12 %); mỗi dòng có Hoàn tác (8 s); không có nút Nhập kho (tách nhiệm). Chưa thử Tách lỗi | Đạt | [030-ops-kit-e12-so-che-1366](img/flow/030-ops-kit-e12-so-che-1366.png), [031-ops-kit-e12-da-can-1366](img/flow/031-ops-kit-e12-da-can-1366.png) |
| 33 | E16 | Bếp hôm nay (2,0 s) › ca Sáng 18/12 (8 mẻ trễ) › Bắt đầu cả 8 mẻ chờ | Hộp liệt kê 8 mẻ thiếu NL, bắt ghi lý do → "Đã bắt đầu 8 mẻ"; suất kế hoạch số lẻ 1.630,7 | Đạt | [047-ops-kit-e16-bep-hom-nay-1366](img/flow/047-ops-kit-e16-bep-hom-nay-1366.png), [048-ops-kit-e16-bat-dau-1366](img/flow/048-ops-kit-e16-bat-dau-1366.png) |
| 34 | E16 | Xong mẻ SANG6H-07 Trứng luộc: lõi 75, suất ra 1630 (điền sẵn "1630.7"), lưu mẫu | "hệ thống tự Đạt, chia suất ngay" | Đạt | [049-ops-kit-e16-xong-me-form-1366](img/flow/049-ops-kit-e16-xong-me-form-1366.png) |
| 35 | E16 | Xong mẻ SANG6H-08 Xôi ruốc: lõi 65 → chặn "nhập hành động khắc phục" → khắc phục + đo lại 78 | "tự Đạt … Đã ghi 2 lần đo lõi: 65 °C (đã khắc phục) → 78 °C" | Đạt | [050-ops-kit-e16-khac-phuc-1366](img/flow/050-ops-kit-e16-khac-phuc-1366.png), [051-ops-kit-e16-sau-xong-1366](img/flow/051-ops-kit-e16-sau-xong-1366.png) |
| 36 | E17 | Bếp hôm nay › Giao dư mẻ SANG6H-08 Xôi ruốc (chưa có phiếu xuất ghi sổ) | Hộp chỉ có "Mẻ chưa có phiếu xuất đã ghi sổ – không có nguyên liệu để trả dư" + Không có dư / Giao kho bảo quản – KHÔNG có ô Thành phẩm dư (KIT3-E17-1 còn) | Có vấn đề | [052-ops-kit-e17-giao-du-1366](img/flow/052-ops-kit-e17-giao-du-1366.png), [053-ops-kit-e17-giao-du-khong-o-thanh-pham-1366](img/flow/053-ops-kit-e17-giao-du-khong-o-thanh-pham-1366.png) |
| 37 | E16 | Ca Tối: 20/21 mẻ "Chờ Kho xuất 0/n" (Bò sốt vang, Cải ngồng, Cơm…) trong khi Kho › Xuất cho bếp ca Tối chỉ có 1 dòng Quýt; Bắt đầu + Xong mẻ TOI-07 Quýt | Món Quýt (hoa quả) vẫn bắt nhiệt độ lõi ≥ 70 °C – gõ 8 °C bị "Dưới ngưỡng" bắt khắc phục; nhập 75 → tự Đạt | Có vấn đề | [054-ops-kit-e16-quyt-bat-lo-1366](img/flow/054-ops-kit-e16-quyt-bat-lo-1366.png) |
| 38 | E17 | Giao dư TOI-07 Quýt: trả dư nguyên bao 3 kg + Thành phẩm dư 5 kg → Giao kho bảo quản | "Đã giao dư … 1 mặt hàng – chờ kho bảo quản cân và nhận" (khai 2 dòng, báo 1) | Có vấn đề | [055-ops-kit-e17-giao-du-form-1366](img/flow/055-ops-kit-e17-giao-du-form-1366.png) |
| 40 | E18 | Chia suất & đóng gói (2,0 s) › ca Sáng 18/12: 17 điểm, chuyến CX-261218-XE00111-05; tab Theo món | Chỉ món đủ mẻ mở chia (đúng); Trứng luộc "Xong món này · 17 điểm" → xác nhận | Đạt | [060-ops-kit-e18-chia-suat-1366](img/flow/060-ops-kit-e18-chia-suat-1366.png) |
| 41 | E18 | Kết quả Xong món Trứng luộc | "Đã ghi chia 17 ô · mẻ đóng gói xong · lệnh LS-261217-0005 tự đóng · Đã lập phiếu xuất bao bì nháp PX-261218-0044 (1630 suất)" (KIT3-E18-1 có phiếu bao bì). Đã chia 1.631 phần trong khi mẻ ra 1.630 suất | Đạt | [061-ops-kit-e18-xong-mon-1366](img/flow/061-ops-kit-e18-xong-mon-1366.png) |

## Vấn đề của vai

| Mã | Mức | Màn | Mô tả | Nghi nguyên nhân | Mã cũ |
|---|---|---|---|---|---|
| KIT4-E16-1 | 🟡 | Bếp hôm nay › Xong mẻ | Món Quýt (hoa quả, không nấu) vẫn bắt nhiệt độ lõi ≥ 70 °C – nhập 8 °C bị "Dưới ngưỡng" bắt khắc phục. | Ngưỡng lõi áp mọi món, không theo nhóm món / CCP. |  |
| KIT4-E16-2 | 🟡 | Bếp hôm nay / Sổ sản xuất | Suất kế hoạch số lẻ 1.630,7; ô Suất ra điền sẵn "1630.7" (dấu chấm); Chia suất ghi 1.631 phần trong khi mẻ ra 1.630. | Suất kế hoạch mẻ không làm tròn. | PROD3-E23-1 |
| KIT4-E16-3 | 🟡 | Bếp hôm nay ↔ Kho › Xuất cho bếp | Ca Tối 18/12: 20/21 mẻ "Chờ Kho xuất 0/n" nhưng Kho › Xuất cho bếp ca Tối chỉ có 1 phiếu (Quýt) – phần thiếu tồn không lên phiếu, Kho không thấy việc, Bếp chờ mãi; mẻ Sáng đóng gói khi Xuất NL = 0 (Trứng luộc 0 / 1.631 quả) → giá thành thực tế và tồn kho không trừ. | Phiếu xuất ca chỉ lập dòng có tồn; không có thẻ "thiếu tồn – không xuất được" cho Kho / Bếp. | KIT3-E17-1 (gốc) |
| KIT4-E17-1 | 🟡 | Bếp hôm nay › Giao dư | Mẻ chưa có phiếu xuất ghi sổ (SANG6H-08 Xôi ruốc) – hộp Giao dư không có ô Thành phẩm dư. | Giao dư dựa trên phiếu xuất của mẻ. | KIT3-E17-1 |
| KIT4-E17-2 | 🟡 | Bếp hôm nay › Giao dư | TOI-07 Quýt khai 2 dòng (trả nguyên bao 3 kg + thành phẩm 5 kg) nhưng thông báo "Đã giao dư … 1 mặt hàng"; Kho chỉ nhận thành phẩm 5 kg, không thấy phiếu chuyển 3 kg nguyên bao (có thể do mẻ chưa có phiếu xuất). | Chưa rõ – cần xem LeftoverService giao dư dòng nguyên bao khi mẻ không có phiếu xuất. |  |

