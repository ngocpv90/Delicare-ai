# Dữ liệu DB dev (máy anh Ngọc) – nạp lên máy chủ test

Xuất ngày 30/11/2026 từ DB dev `AppDelicare`, khớp code `main` commit `039fa9da` (gồm UI-6.54).
129 bảng, 191.143 dòng, định dạng `bcp` native (thư mục `data/`).

> DB dev chạy SQL Server 2025, máy chủ test chạy SQL Server 2022. File `.bak` của bản 2025 không khôi phục được lên 2022, nên gói này dùng `bcp`.

## Lấy gói

Giải nén `DB/dev-data/delicare-dev-data-20261130.zip` (18,7 MB) → thư mục `dev-data-20261130/` (~158 MB). Dữ liệu để dạng nén vì bảng AuditChange ra file 141 MB, vượt giới hạn 100 MB / file của GitHub.

> Anh Ngọc đồng ý đưa gói này lên git (30/11/2026) dù có số liệu kinh doanh thật – không chép gói ra ngoài repo / máy chủ test nội bộ.

## Nội dung gói

| Tệp | Dùng để |
|---|---|
| `data/<Bảng>.dat` | Dữ liệu từng bảng |
| `columns.txt` | Danh sách cột từng bảng – script nạp dùng để kiểm cấu trúc DB đích trước khi xóa |
| `rowcounts.txt` | Số dòng từng bảng – script nạp so lại sau khi nạp |
| `import.sh` | Nạp trên Linux / Docker (mssql-tools18) |
| `import.ps1` | Nạp trên Windows |
| `export-dev.ps1` | Script đã dùng để xuất, chạy lại khi cần bản mới |

## Cách nạp

**Script THAY THẾ toàn bộ dữ liệu của 129 bảng trên DB đích.** Sao lưu DB đích trước khi chạy.

1. Cập nhật code và cấu trúc DB đích lên đúng bản `main`:
   - Lấy code: `git pull origin main`.
   - Cập nhật cấu trúc: chạy `db-init` (Docker) hoặc `deploy/db/Deploy-Database.ps1` (Windows).
2. Sao lưu DB đích: `BACKUP DATABASE`, hoặc chụp volume dữ liệu của container.
3. Chép cả thư mục này lên máy chủ (ví dụ vào container SQL: `docker cp dev-data-20261130 <container-sql>:/tmp/`).
4. Chạy thử, chỉ kiểm cấu trúc, chưa xóa gì:
   - Linux: `SQLCMDPASSWORD='***' bash import.sh localhost AppDelicare sa`
   - Windows: `$env:SQLCMDPASSWORD='***'; .\import.ps1 -Server "host,1433" -Database AppDelicare -SqlUser sa`

   Báo "Cấu trúc khớp: 129 bảng" là được. Nếu báo lệch: DB đích chưa đúng bản code, quay lại bước 1.
5. Nạp thật: chạy lại lệnh ở bước 4, thêm `--yes` (Linux) hoặc `-Yes` (Windows).

   Script làm lần lượt:
   1. Tắt ràng buộc.
   2. Xóa dữ liệu cũ.
   3. Nạp từng bảng (giữ nguyên Id).
   4. Bật lại ràng buộc.
   5. So số dòng với `rowcounts.txt`.

   Thông báo "Đã nạp xong – số dòng khớp bản dev" là xong. Trên máy dev, nạp vào DB mới dựng từ repo mất khoảng 30 giây.
6. Khởi động lại API.

## Lưu ý

- **Tài khoản đăng nhập là của máy dev.** Gồm `admin` và các tài khoản `uat.*`, cùng mật khẩu như máy dev. Mật khẩu xin anh Ngọc, không có trong gói này.
- **Có số liệu kinh doanh thật.** Gói gồm sổ AMIS và Kết quả kinh doanh (tháng 01 – 08/2026), khách hàng, nhà cung cấp, giá. Chỉ dùng trên máy chủ test nội bộ: không đưa lên git, không gửi ra ngoài.
- **Khóa / token tích hợp đã mã hóa theo khóa của máy dev.** Gồm bot Telegram, Zalo, kênh gửi NCC. Máy chủ test không giải mã được, cần nhập lại ở màn Tích hợp nếu muốn dùng.
- **Cột "Đã chạy" của các job theo lịch sử máy dev.** Sau khi nạp, dịch vụ Job trên máy chủ test chạy tiếp theo giờ của máy chủ.
