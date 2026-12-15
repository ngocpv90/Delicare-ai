# MENU-FC-1 (D-196) – FC vượt chỉ cảnh báo, COO thấy thông tin vượt ngưỡng ở mọi chỗ duyệt

- Ngày chạy: 14/12/2026, DB dev, API 5136 (bản nhánh `feat/MENU-FC-1`), FE 4211.
- Dữ liệu thử: thực đơn chung **NU-270412-001** (tuần 12/04/2027), nhân bản từ NU-261214-002 (đủ món, 31 suất FC vượt). Ghi chú gửi duyệt gắn `[DEMO] MENU-FC-1`.
- Vai: `uat.ops-plan` (Kế hoạch – lập và gửi) → `uat.coo` (Giám đốc vận hành – duyệt).

## Kết quả theo AC

| # | Tiêu chí (ROADMAP MENU-FC-1) | Kết quả | Bằng chứng |
|---|---|---|---|
| 1.1 | `MenuFcBlocksSubmit` mặc định false (code + appsettings) | ĐẠT | `BusinessRulesOptions.cs`; test `Default_fc_over_warns_only…` (không cấu hình → `canSubmit = true`) |
| 1.1 | Hộp Gửi duyệt khi còn FC vượt: tóm tắt "n suất FC vượt mục tiêu (cao nhất x % – buổi thứ ngày)" + ô ghi chú cho COO, không bắt buộc | ĐẠT | img 079 (hộp gửi), 080/089/090 (sau khi gửi: "Gửi duyệt lúc 14:11 14/12 · Ghi chú người gửi: …") |
| 1.2 | Thực đơn tuần: dải cảnh báo "n suất FC vượt · FC tuần x % / mục tiêu y % · cao nhất", nút "Xem n suất vượt" (lọc FC), "Chi tiết" (ngày · buổi · lựa chọn · giá vốn · giá bán · FC · chênh), ghi chú người gửi | ĐẠT | img 084 (1366), 085 (390), 089, 090 |
| 1.2 | Hộp Duyệt: câu tóm tắt + ghi chú người gửi + bảng chi tiết + dòng "Hệ thống lưu vết…" | ĐẠT | img 086 (1366), 087 (390) |
| 1.2 | Việc của tôi (COO): thẻ "Duyệt thực đơn chung tuần 12/04" · "FC vượt: 31 suất FC vượt mục tiêu 55 % (cao nhất 460,5 % – Trưa Chủ nhật 18/04) · Ghi chú: …", nút "Xem & duyệt" mở `#/menu-menu?week=…&flag=FC` | ĐẠT | img 081, 082; test kiểm câu + đường dẫn |
| 1.2 | Tin bot / chuông dùng cùng câu | ĐẠT (nội dung) · tin không gửi trên DB dev | `MenuService.SubmitText` (test `Submit_bot_text_carries_fc_summary_and_sender_note`). DB dev: 2 tài khoản nhóm COO chưa liên kết bot → log "không có người nhận đã liên kết bot (users 2)", không có dòng OutboundMessage. Chuông (img 083) là bảng cảnh báo tổng hợp, không có tin riêng cho thực đơn tuần – thẻ việc ở Việc của tôi thay thế |
| 1.2 | Lưu vết khi duyệt, không thêm cột | ĐẠT | `Menu.Note` NU-270412-001: `[Gửi duyệt 14/12/2026 14:11] [DEMO] MENU-FC-1: …` + `[Duyệt 14/12/2026 14:11] Duyệt với 31 suất FC vượt mục tiêu 55 % (cao nhất 460,5 % – Trưa Chủ nhật 18/04)` (AuditChange tự ghi khi sửa Menu) |
| 1.3 | Chỉ có FC vượt → gửi + duyệt được; còn ô trống → khóa | ĐẠT | img 088 ("Đã duyệt"); test `Empty_cell_still_blocks_submit_and_approve` (Gửi duyệt báo lỗi, câu lỗi không nhắc FC; `canSubmit = false` → màn khóa nút Duyệt) |

## Kiểm tra kỹ thuật

- `dotnet test`: 1.210/1.210 (chạy song song 4 luồng: 20 test hết thời gian chờ HttpClient do máy quá tải – chạy lại riêng 20/20 đạt); thêm 2 test mới cho MENU-FC-1, sửa 1 test cũ.
- full-flow `seed-demo` ngày 11/07/2028: 250/250.
- `ng build`: đạt.
- `responsive-audit.mjs` (390 / 820 / 1180 / 1440): `menu-menu` × ops-plan, `menu-menu` × coo, `hr-my` × coo → 12 lượt, **0 lỗi** (`MENU-FC-1/RESP-*.md`).
- Không đổi menu / quyền / DB → không cần D79 / CHECK_menu_permission.

## Ghi chú / còn lại

- Máy chủ **không chặn** `Menu/Approve` khi còn ô trống (giữ hành vi cũ: thực đơn chung chỉ vài ngày vẫn duyệt được từ danh sách – test `MenuCalendarTests` và seed dựa vào đó). Màn Thực đơn tuần khóa nút Duyệt theo `canSubmit`.
- Thực đơn tuần không đi qua `ApprovalRequest` nên **không có trong hộp Phê duyệt** (`wf-inbox`); COO thấy thẻ ở Việc của tôi (nhóm "Chờ tôi duyệt").
- Ảnh 077–080 chụp trước khi sửa lỗi xuống dòng ở dải cảnh báo; ảnh đúng sau khi sửa: 089, 090.
- Dữ liệu FC 460 % của tuần nguồn NU-261214-002 do giá vốn chuẩn của 2 món rất cao – là dữ liệu dev, không phải lỗi tính.
