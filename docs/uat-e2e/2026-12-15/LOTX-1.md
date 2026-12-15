# LOTX-1 – Xuất theo lô thực lấy (D-197) · UAT giao diện thật 15/12/2026

- Nhánh `feat/LOTX-1-xuat-theo-lo` · API bản nhánh (cổng 5136, DB dev `AppDelicare`) · giao diện ng serve 4211 · Playwright có giao diện.
- Tài khoản: **uat.ops-wh** (Nhân viên kho, không phải admin).
- Ảnh: `LOTX-1/img/flow/` – mỗi bước 1366 + 390.
- Cấu hình: `Issue:FefoToleranceDaysDry = 30`, `Issue:FefoToleranceDaysFresh = 1`, `Issue:RequireScanFresh = true`.

> **Thay dữ liệu:** DB dev không còn gạo khả dụng (`[DEMO] Gạo X7BE23` đã xóa mềm, `Gạo Nhật` đã giữ chỗ hết cho kế hoạch) → kịch bản "gạo" chạy bằng **Đường vàng** (hàng khô đóng bao, Kho khô, 2 lô HSD 25/05 và 10/06/2027 – lệch 16 ngày). Cùng luật hàng khô. Kịch bản gạo 70 kg = 50 + 20 có trong test `LotxIssueTests` (DB thử).
> "Rau sơ chế lô mới hơn 1 ngày": DB dev chỉ có 1 lô cho mỗi loại rau sơ chế → chạy bằng **Thịt nạc vai heo đông lạnh (sơ chế)** (PREPPED, 2 lô lệch 2 ngày). "Rau sơ chế chưa quét – báo" chạy đúng bằng **Bí xanh (sơ chế)**.

| # | Kịch bản (AC) | Thao tác | Kết quả | Ảnh |
|---|---|---|---|---|
| 0 | Tem ghi khối lượng / kiện lúc nhập | Lô LO-261126-TDK-19 (Đường vàng, 70 kg) › **In tem** 7 tem › Xem tem › Tải PDF | Tem "~10 kg / kiện (lúc nhập) · k/7"; tải PDF → hệ thống ghi cỡ kiện 10 kg vào lô | 349–352 |
| 1 | **Lấy bao lô khác – không hỏi lý do** (hàng khô, lệch ≤ 30 ngày) | Lập phiếu xuất Khác 25 kg (PX-261215-0008, gợi ý TDK-19 25) › Quét lô › quét **LO-261212-NCCAMICO-15** (muộn hơn 16 ngày) | Không hiện hộp lý do – ghi nhận lô quét | 353–358 |
| 2 | **Lấy từ 2 lô – tách dòng** | Ô **Số lấy từ lô này** = 10 rồi quét MICO-15; quét TDK-19 | "Lô …-15: ghi nhận 10 – tách dòng, còn 15 chờ quét lô khác" → 2 dòng: TDK-19 15 kg + MICO-15 10 kg, cả 2 **Đã quét**. Ghi sổ → Issued (25 = 15 + 10). Bản sau chỉnh có đơn vị: "ghi nhận 1 kg – tách dòng, còn 2 kg …" (PX-261215-0012, phiếu thử đã hủy) | 357–360, 388–389 |
| 3 | **In tem bao dở** | Ghi sổ PX-261215-0008 | TDK-19 còn 55 kg (không chia hết 10) → nhãn "Còn bao dở sau xuất" trên dòng, sau ghi sổ tự mở hộp **In tem bao dở**; Xem tem: 1 tem, cùng mã lô, "BAO DỞ – mở ngày 15/12", không ghi kg | 361–364 |
| 4 | **Lần sau gợi ý bao dở** | Lập phiếu xuất Đường vàng 5 kg | "Gợi ý: LO-261126-TDK-19 5 **Lấy bao dở trước**" (phiếu không lưu) | 365–366 |
| 5 | **Hàng sơ chế lô mới hơn ≥ 1 ngày – hỏi lý do** | Lập phiếu Thịt nạc vai sơ chế 5 kg (PX-261215-0009, gợi ý SC-14 HSD 08/03) › quét **SC-16** (HSD 10/03) | Khung vàng "Lô SC-14 hạn 08/03 đang ở Kho đông – sớm hơn lô SC-16 2 ngày, nên xuất trước…" → chọn **Lô gợi ý hỏng** → dòng đổi sang SC-16, nhãn "Lệch hạn dùng: Lô gợi ý hỏng / hư bao bì" → Ghi sổ → Issued | 372–375, 380–383 |
| 6 | **Hàng tươi chưa quét – báo** | (a) PX-261215-0009 bấm **Lưu & ghi sổ** khi chưa quét → hệ thống không ghi sổ, mở thẳng hộp quét, toast "có hàng tươi / sơ chế – quét tem lô thực lấy rồi ghi sổ"; bấm Ghi sổ (bản đầu) → máy chủ trả "Phiếu PX-261215-0009: hàng tươi / sơ chế chưa quét tem lô – … Quét tem lô thực lấy rồi ghi sổ (truy xuất ATTP)". (b) Bí xanh (sơ chế) 2 kg (PX-261215-0011) – bản sau sửa: bấm Ghi sổ → báo ngay trong hộp, không gọi ghi sổ | Đạt – không có bút toán nào khi chưa quét. PX-261215-0011 đã hủy | 374–375, 378–379, 386–387 |
| 7 | **Lô Tạm giữ – chặn** | Phiếu Quýt 1 kg (PX-261215-0010) › quét **LO-261213-NCCAVINA-05** (Tạm giữ) | "Lô LO-261213-NCCAVINA-05 đang tạm giữ" – không đổi dòng. Phiếu thử đã hủy | 384–385 |

**Lỗi tìm thấy và đã sửa trong lượt:**
- Hộp xác nhận ghi sổ phiếu **chỉ có** hàng tươi chưa quét ghi "tách sang phiếu Nháp mới" (sai – máy chủ từ chối) → sửa: báo ngay trong hộp, không gọi ghi sổ (ảnh 386–387).
- Tin tách dòng thiếu đơn vị → thêm đơn vị (ảnh 388–389).
- Nút "In tem bao dở" bị cắt ở 390 → đổi thành "In tem"; chữ gợi ý ô số rút gọn "Trống = cả dòng".

**Responsive-audit** (uat.ops-wh, 4 cỡ × 2): scm-today 8 · scm-docs 8 · scm-inv-balance 8 = **24 lượt · 0 lỗi**.

**Dữ liệu để lại trên DB dev:** PX-261215-0008 (Đường vàng 25 kg, Issued), PX-261215-0009 (Thịt nạc vai sơ chế 5 kg, Issued); PX-261215-0010 / 0011 / 0012 đã hủy. Lô LO-261126-TDK-19 ghi cỡ kiện `[KIEN:10]` trong ghi chú; lô LO-261203-NC00054-02 (`[DEMO]` Gạo X7BE23 đã xóa mềm) ghi `[KIEN:30]` ở lần thử đầu (in tem, không xuất).
