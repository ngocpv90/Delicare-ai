# Biên bản PLAN-E07-4 + COO-E07-1 – Ngày mai chưa có kế hoạch vì thực đơn chưa công bố (13/12/2026, nhánh `fix/PLAN-E07-4-thuc-don-chua-cong-bo`)

**Vấn đề (UAT-FULL-1 lượt 21:57):** Mrp ngày 14/12 "KS-261214: 24 đơn, 13.782 suất, 0 món" – thực đơn tuần NU-261214-002 còn Nháp (kế hoạch / MRP chỉ dùng thực đơn **Đã công bố**). Màn Kế hoạch chỉ ghi "thường do ngày chưa có thực đơn"; COO không được báo.

**Phương án (3 – chọn 1):** (1) nêu đúng lý do + thẻ việc cho người duyệt kế hoạch (COO) hôm nay / mai + tin `MENU_MISSING` khi Mrp ra 0 món ← **chọn** (dùng lại thẻ / tin có sẵn, không thêm bảng, không đổi luật dùng thực đơn công bố); (2) cho Mrp dùng thực đơn Nháp – sai luật (thực đơn chưa duyệt vào sản xuất); (3) job riêng 20:05 kiểm thực đơn – trùng việc Mrp + MenuWeekLockReminder.

| Hạng mục | Kết quả |
|---|---|
| `ProductionRules.MenuGapAsync` (mới, dùng chung) | Chưa có thực đơn / còn Nháp / đã duyệt chưa công bố → câu lý do + việc cần làm; đã có thực đơn công bố → null |
| Kế hoạch › Cần xử lý + Việc của tôi (uat.ops-plan) | "…chưa có kế hoạch sản xuất – Thực đơn tuần 14/12 – 20/12 còn nháp – kế hoạch chỉ dùng thực đơn đã công bố · Kế hoạch xử lý hết ô Cần xử lý ở Thực đơn & Món ăn › Thực đơn tuần (tuần 14/12 – 20/12) → Gửi duyệt → COO Duyệt và Công bố → bấm Lập lại" (PLAN-E07-4b: gọi theo tuần – màn Thực đơn tuần không hiện mã NU-…) – `PLAN-E07-4/ops-plan-*.png` |
| Việc của tôi uat.coo (người duyệt kế hoạch) | Thẻ "Chưa có kế hoạch – ngày 14/12" (chỉ hôm nay / ngày mai; 16/12 không lên) – `PLAN-E07-4/coo-viec-cua-toi-*.png` |
| Mrp ra 0 món mà có đơn đã chốt | Tin `MENU_MISSING` "⛔ Ngày dd/MM: n suất đã chốt nhưng kế hoạch sản xuất không có món" → người làm thực đơn + Kế hoạch + người duyệt kế hoạch (khóa chống trùng `MRP_NO_DISH:<ngày>`) |
| `dotnet test` | 1184 / 1184 (thêm `MenuGapTests` 3 ca) |
| full-flow | 243 / 243 |
| responsive-audit `prod-plan`, `hr-my` × ops-plan / coo / ops-kit × 7 cỡ | 14 lượt, 0 lỗi – [RESP.md](PLAN-E07-4/RESP.md) |

**Chưa làm / còn rủi ro:**
- Tin `MENU_MISSING` từ Mrp chưa thấy chạy thật: bộ hẹn giờ Job đang chạy từ 10:31 (PID 20664) dùng bản build cũ và giữ khóa DLL. Lần chạy Job sau khi khởi động lại mới có tin; trên DB dev chưa ai liên kết bot, nên tin chỉ vào chuông.
- **Dữ liệu:** thực đơn NU-261214-002 vẫn Nháp, cần Bếp trưởng / COO duyệt và công bố rồi bấm Lập lại. Em không sửa tay (luật UAT).
