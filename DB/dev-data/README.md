# Dữ liệu DB dev (máy anh Ngọc) – cập nhật máy FE và server test

Xuất ngày 01/12/2026 từ DB dev `AppDelicare`, khớp code `main` commit `039fa9da`.
129 bảng, 191.143 dòng, định dạng `bcp` native (thư mục `data/`).

> DB dev chạy SQL Server 2025. File `.bak` của bản 2025 không khôi phục được lên SQL Server 2022 (server test), nên gói này dùng `bcp`. Gói cũng dùng được cho máy có SQL Server 2025 / LocalDB.

**Script nạp THAY THẾ toàn bộ dữ liệu của 129 bảng trên DB đích.** Sao lưu DB đích trước khi nạp. Script tự kiểm cấu trúc trước khi xóa: lệch thì dừng, không đụng dữ liệu.

## Nội dung gói

| Tệp | Dùng để |
|---|---|
| `data/<Bảng>.dat` | Dữ liệu từng bảng |
| `columns.txt` | Danh sách cột từng bảng – dùng để kiểm cấu trúc DB đích |
| `rowcounts.txt` | Số dòng từng bảng – dùng để so sau khi nạp |
| `import.ps1` | Nạp trên Windows (máy FE) |
| `import.sh` | Nạp trên Linux / Docker (server test) |
| `export-dev.ps1` | Script đã dùng để xuất – chạy lại khi cần bản mới |

## A. Máy FE (Windows)

Cần `sqlcmd` và `bcp` (Microsoft ODBC Driver + Command Line Utilities).

1. **Lấy code mới nhất:** `git pull origin main`
2. **Cập nhật cấu trúc DB.** Dùng LocalDB với tên DB `AppDelicare`:
   ```powershell
   .\deploy\db\Deploy-Database.ps1 -Server "(localdb)\MSSQLLocalDB" -Database AppDelicare -CreateDatabase -CreateSchemaIfEmpty
   ```
   - DB mới (chưa có tài khoản admin) có thể báo lỗi ở `OrganizationUnit_seed.sql`. Không sao: cấu trúc đã tạo xong, dữ liệu sẽ được thay ở bước 4.
3. **Kiểm cấu trúc** (chưa xóa gì):
   ```powershell
   .\import.ps1 -Server "(localdb)\MSSQLLocalDB" -Database AppDelicare
   ```
   - Kết quả đúng: "Cấu trúc khớp: 129 bảng".
   - DB đăng nhập bằng tài khoản SQL thì thêm `-SqlUser sa` và đặt trước mật khẩu: `$env:SQLCMDPASSWORD='...'`.
4. **Nạp thật:** chạy lại lệnh ở bước 3, thêm `-Yes`.
   - Xong khi thấy: "Đã nạp xong 129 bảng – số dòng khớp bản dev".
   - Trên máy dev mất khoảng 30 giây.
5. **Khởi động lại API.**

## B. Server test (Docker)

1. **Cập nhật code** về `main` và chạy `db-init` để cập nhật cấu trúc DB.
2. **Sao lưu DB test**, hoặc chụp volume dữ liệu của container SQL.
3. **Chép gói vào container SQL:** `docker cp delicare-dev-data-20261201 <container-sql>:/tmp/`
4. **Kiểm cấu trúc:**
   ```bash
   docker exec -it <container-sql> bash -c "cd /tmp/delicare-dev-data-20261201 && SQLCMDPASSWORD='***' bash import.sh localhost AppDelicare sa"
   ```
5. **Nạp thật:** chạy lại lệnh ở bước 4, thêm `--yes` sau `sa`.
6. **Khởi động lại** container API.

## Lưu ý

- **Tài khoản đăng nhập:** gói mang theo tài khoản của máy dev (`admin`, các tài khoản `uat.*`) với cùng mật khẩu. Mật khẩu xin anh Ngọc, không có trong gói.
- **Số liệu kinh doanh thật:** gói có sổ AMIS và Kết quả kinh doanh 01–08/2026, cùng khách hàng, nhà cung cấp, giá. Chỉ dùng trên máy FE và server test nội bộ, không gửi ra ngoài.
- **Khóa / token tích hợp:** token bot Telegram, Zalo và kênh gửi NCC được mã hóa theo khóa của máy dev. Máy khác không giải mã được – cần nhập lại ở màn Tích hợp nếu muốn dùng.
- **Lần sau:** khi cần bản mới, anh Ngọc chạy `export-dev.ps1` trên máy dev rồi gửi lại cả thư mục.
