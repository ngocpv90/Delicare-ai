Kiểm tra chất lượng toàn bộ trước khi bàn giao:
1. dotnet build AppDelicare/AppDelicare.sln và dotnet test – báo lỗi, cảnh báo mới.
2. Giao diện (D-65 – em làm cả FE): có thay đổi trong app-delicare-client/ thì chạy `node tools/ui-check/js-syntax.mjs` (kiểm cú pháp mọi tệp JS engine – ng build không biên dịch các tệp này) + `npm run build` + responsive-audit màn đã sửa; task chỉ backend thì xác nhận không có thay đổi trong app-delicare-client/.
3. Quét vi phạm luật cứng (CLAUDE.md mục 3): grep các lệnh CREATE TABLE / ALTER TABLE / ADD / FOREIGN KEY / CREATE SCHEMA trong DB/ và code; tên bảng/cột trong code không có trong docs/reference/20261113_structure_db_appdelicare.sql; chuỗi giống bí mật (key, token, password) trong file được git theo dõi; SQL ghép chuỗi.
4. Đối chiếu task DONE trong ROADMAP với AC – liệt kê AC chưa có bằng chứng.
Báo cáo dạng bảng: mục kiểm tra · kết quả · file/ dòng · đề xuất sửa. Chỉ sửa khi anh đồng ý. $ARGUMENTS
