# Biên bản kiểm lại – sửa lỗi UAT-FULL-2 (14/12/2026)

Nhánh `feat/UAT-FULL-2-fix` · API 5136 + giao diện 4211 chạy từ nhánh này, **DB dev** · tài khoản `uat.*` (không phải admin) · ảnh ở `UAT-FULL-2-FIX/img/flow/`.

| # | Lỗi | Vai trò | Bước | Kết quả | Ảnh |
|---|---|---|---|---|---|
| 1 | LOG2-E19-1 🔴 | uat.ops-log | Giao hàng hôm nay 14/12 → nút **Tách chuyến cũ theo ca** → xem trước (7 đơn ghi ca, 17 đơn tách, 1 chuyến lẫn ca → 7 điểm trả về) → **Tách theo ca** | Đạt – nút tự ẩn sau khi tách; ca Sáng 17/17 điểm đủ thực đơn | 003–008 |
| 2 | LOG2-E19-1 | uat.ops-log | Ca Trưa: Lập chuyến 30B-09031 (3 điểm) → Xếp lên xe | Hộp "chưa đủ thực đơn" + ô lý do + nút **Gửi duyệt xếp có điều kiện** | 009–014 |
| 3 | LOG2-E19-1 | uat.ops-log | Gửi duyệt → bấm Xếp lại | "đã gửi yêu cầu XN-261214-061…"; bấm lại → "đang chờ duyệt…" (không tạo yêu cầu trùng) | 015–016 |
| 4 | LOG2-E19-1 | uat.coo | Phê duyệt › Xếp xe chưa đủ hàng → Duyệt | "Đã duyệt XN-261214-061" | 017–020 |
| 5 | LOG2-E19-1 | uat.ops-log | Xếp lên xe lại | "Đã xếp CX-261214-XE00107-01 có điều kiện" → trạng thái Đã xếp lên xe, nút Xuất bến | 021–023 |
| 6 | (phát sinh) | uat.coo | Chuyến ca Tối gửi duyệt (XN-261214-062) → Xem chi tiết | **Đã sửa trong lượt**: chi tiết hiện "Lý do người điều phối…" + bảng Điểm giao / Món còn thiếu (trước chỉ "Cần duyệt theo quy trình"); chip **Giao hàng 1** (trước thiếu); "Đang lọc: Xếp xe chưa đủ hàng" (trước in `log-load-short`) | 026–028 |
| 7 | LOG2-E19-1 | uat.coo → uat.ops-log | Từ chối XN-261214-062 có ý kiến | "Đã từ chối"; chuông OPS-LOG: "2 yêu cầu bạn gửi đã được duyệt / từ chối" | 029–030 |
| 8 | WH2-E15-1 🔴 | uat.ops-wh | Việc kho hôm nay › Xuất cho bếp → **Ghi sổ xuất Trưa – KS-261214** (PX-261213-0071, 5 dòng chưa quét lô) | Đạt – Đã xuất; dòng Gạo Nhật tự đổi lô: "Đổi lô LO-261208-TDK-08 → LO-261213-NCCHHK-01 (35,176) khi ghi sổ – lô cũ thiếu khả dụng" (trước: lỗi thiếu tồn, không ghi sổ được) | 031–034 |
| 9 | WH2-E15-3 🟠 | uat.ops-kit | Món MON-0423 Chả rim mắm › Công thức → Chép thành bản mới → Gửi duyệt | **Đã sửa trong lượt** (giao diện trước nuốt câu cảnh báo): toast "Đã gửi duyệt. Cảnh báo định lượng – kiểm lại đơn vị: Nem rán 0,05 Cái / suất" | 035–037 |
| 10 | QA2-E14-1 🟠 | – | Gộp sự cố NCC đang mở (nối mô tả, nâng mức) | DB dev không còn lệnh sơ chế chưa ghi sổ để báo lỗi hàng thật → kiểm bằng 2 test `SupplierIssueAppendUf2Tests` (xanh) | – |

Ngoài lề: 3 phiếu PX-261214-0011 / 0015 / 0022 (em hủy khi dọn full-flow XK-1) có lý do hủy bị lỗi mã hóa → đã sửa lại chữ trên DB dev.

Kiểm khác: full-flow 250/250 (2028-07-08, API nhánh sửa) · ng build đạt · responsive-audit 0 lượt lỗi: log-route / uat.ops-log (4), wf-inbox / uat.coo (4), scm-today / uat.ops-wh (8), menu-dish / uat.ops-kit (8).

Còn lại: MON-0423-V2 đang chờ duyệt với Nem rán 5 Cái / 100 suất (PROPOSED: anh / bếp trưởng xác nhận định lượng thật); Job PID 15796 là bản cũ.
