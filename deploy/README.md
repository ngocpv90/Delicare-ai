# Triển khai DELICARE backend

Tài liệu này dành cho anh hoặc IT. **Cách chuẩn cho test và production: Linux + Docker (D-60, anh chốt 2026-11-17)** – mục 10. Cách A / B (Windows, IIS) chỉ còn để chạy thử trên máy dev Windows; **không** dùng IIS / Windows Service / Task Scheduler cho production.

| Cách | Khi nào dùng | Đã chạy thử |
|---|---|---|
| **A. Trên máy anh (LocalDB)** | Thử nhanh, UAT nội bộ | ✅ 2026-11-14; cập nhật 2026-11-17 (backend Pilot + giao diện Angular, mục 8–9) |
| **B. IIS (Windows Server)** | Nếu chọn IIS cho production | ✅ phần publish (`Publish-Iis.ps1`, lần cuối 2026-11-17) + chạy bản publish ở chế độ Staging; chưa cài lên IIS thật (cần quyền admin – anh / IT làm theo mục 4) |
| **C. Docker (SQL Server + API + Job)** | **Cách chuẩn (D-60)**: server test / dev FE; production theo mục 10 | ⚠️ Chưa chạy Docker thật (máy dev chưa cài Docker). `db-init.sh` đã chạy thật bằng Git Bash + sqlcmd trên LocalDB (T48.3) |

Sau khi chạy, kiểm tra theo mục 6.

---

## 1. Chuẩn bị chung

- **.NET 8 SDK** (để build / publish): https://dotnet.microsoft.com/download/dotnet/8.0
- **sqlcmd** (SQL Server Command Line Utilities) để chạy script DB.
- Repo đã clone về máy.

**Bí mật không bao giờ nằm trong repo.** Mỗi môi trường cần 3 giá trị, đặt bằng **biến môi trường**:

| Biến môi trường | Ý nghĩa |
|---|---|
| `ConnectionStrings__MainConnectionString` | Chuỗi kết nối DB của môi trường đó |
| `Jwt__SigningKey` | Khóa ký JWT, ≥ 32 byte, **mỗi môi trường một khóa riêng** |
| `ASPNETCORE_ENVIRONMENT` | `Staging` hoặc `Production` |
| `Licenses__GemBox` | (tùy chọn) license GemBox |

Sinh khóa JWT (PowerShell):
```powershell
[Convert]::ToBase64String((1..64 | ForEach-Object { Get-Random -Maximum 256 }) -as [byte[]])
```

## 2. Dựng database (chung cho A và B)

Script `deploy/db/Deploy-Database.ps1` chạy được nhiều lần, không nhân bản dữ liệu:
1. **Migration cấu trúc bảng** (2026-11-18 – `DB/README.md` mục Migration): chạy `DB/migrations/*.sql` theo thứ tự tên, mỗi file 1 lần. DB **rỗng** → baseline 124 bảng (cần cờ `-CreateSchemaIfEmpty`); DB đã đủ bảng → chỉ ghi nhận; migration mới → chạy 1 lần. `-ListMigrations`: xem trước (không đổi gì); `-MigrationsOnly`: chỉ đồng bộ bảng, không chạy SP / seed.
2. Chạy đúng thứ tự trong **`deploy/db/scripts.order`** (T48.3 – nguồn thứ tự **duy nhất**, `deploy/docker/db-init.sh` đọc cùng file): mọi stored procedure `DB/sp/` → tài khoản `admin` (nếu truyền `-AdminPassword` / biến `DELICARE_ADMIN_PASSWORD` và chưa có user này; hash PBKDF2) → seed cơ cấu tổ chức, menu, nhóm quyền, ca, checklist (`DB/seed/`, chỉ thêm phần chưa có).
3. **Mức tương thích (T48.5, D-61):** ngay sau khi mở DB, chạy `deploy/db/compat-level.sql` – mức > 160 (DB tạo trên SQL Server 2025) → đặt về **160** (SQL Server 2022) và ghi log; = 160 → giữ; < 160 → chỉ cảnh báo, không tự nâng. `deploy/docker/db-init.sh` làm y hệt.
4. `-ListOnly`: chỉ in thứ tự script, không kết nối DB. Tài khoản SQL có thể lấy từ biến môi trường `DELICARE_SQL_USER` / `DELICARE_SQL_PASSWORD` (mật khẩu đưa cho sqlcmd qua `SQLCMDPASSWORD`, không nằm trên dòng lệnh). `-TrustServerCertificate` cho SQL Server dùng chứng chỉ tự ký (Docker).

```powershell
# DB staging mới trên SQL Server (Windows Authentication)
./deploy/db/Deploy-Database.ps1 -Server "TÊN_SQL_SERVER" -Database AppDelicare_Staging `
    -CreateDatabase -CreateSchemaIfEmpty -AdminPassword (Read-Host -AsSecureString "Mật khẩu admin")

# Dùng tài khoản SQL thay cho Windows Authentication
./deploy/db/Deploy-Database.ps1 -Server "10.0.0.5,1433" -Database AppDelicare_Staging -SqlUser deploy `
    -SqlPassword (Read-Host -AsSecureString "Mật khẩu SQL") -CreateDatabase -CreateSchemaIfEmpty `
    -AdminPassword (Read-Host -AsSecureString "Mật khẩu admin")
```

> ⚠️ Không chạy lên DB production khi chưa có checklist go-live (T48.2: backup trước, phương án quay lui).

> ⚠️ **D-61:** chuẩn là **SQL Server 2022** (mức 160). **Không chuyển dữ liệu giữa các máy bằng `.bak`** – bản sao lưu từ SQL Server 2025 không khôi phục được trên 2022; chỉ dựng / cập nhật DB bằng script (`scripts.order`). Xem mục 11.

## 3. Cách A – chạy trên máy anh

Đã dựng sẵn trên máy anh: DB `AppDelicare_Staging` trên `(localdb)\MSSQLLocalDB`. Tài khoản và khóa nằm trong 2 file **không commit**: `deploy/staging.local.md` và `deploy/staging.local.env.ps1`.

```powershell
cd <repo>
. ./deploy/staging.local.env.ps1                      # nạp biến môi trường Staging
dotnet publish AppDelicare/AppDelicare.WebApi/AppDelicare.WebApi.csproj -c Release -o C:\Deploy\delicare-staging
cd C:\Deploy\delicare-staging
dotnet AppDelicare.WebApi.dll --urls http://localhost:5200
```

**Trợ lý AI trên máy dev bằng subscription (AI-SUB-2, thay AGENT-SUB-1)** – chỉ máy của người phát triển, để thử trợ lý (lõi AI-28) không tốn khóa API: đăng nhập Claude Code bằng tài khoản subscription của mình → `powershell -ExecutionPolicy Bypass -File tools/agent-sdk-bridge/start-agent-local.ps1` (toolgateway 5130 ở Development với `Agent__ModelAccess=Subscription` + cầu nối Agent SDK 127.0.0.1:8650 – chỉ gọi 1 lượt model, công cụ / quyền / số vòng / chi phí vẫn ở lõi) → thêm `"Agent": { "ChatBackend": "ToolGateway", "Assistant": { "Url": "http://localhost:5130" }, "ModelAccess": "Subscription" }` vào `AppDelicare.WebApi/appsettings.Development.local.json` (không commit) → chạy lại API. Câu hỏi luôn đi api → lõi trợ lý (ModelAccess không đổi đường đi); lượt ghi `subscription:<model>`, 0 đ. Chi tiết, cách tắt: `tools/agent-sdk-bridge/README.md`. Staging / production / máy khác **không** làm bước này (xem §13).

Xóa staging khi không dùng nữa:
```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -Q "DROP DATABASE AppDelicare_Staging"
```

## 4. Cách B – IIS (Windows Server)

1. Cài **ASP.NET Core 8.0 Hosting Bundle** trên máy chủ (https://dotnet.microsoft.com/download/dotnet/8.0 → "Hosting Bundle"), rồi chạy `iisreset`.
2. Dựng DB theo mục 2.
3. Publish:
   ```powershell
   ./deploy/iis/Publish-Iis.ps1 -Output C:\Deploy\delicare-api -Environment Staging
   ```
   Chép thư mục `C:\Deploy\delicare-api` lên máy chủ, ví dụ `D:\Sites\delicare-api`.
4. Trong IIS Manager:
   - Tạo **Application Pool** `delicare-api`, đặt **.NET CLR version = No Managed Code**.
   - Tạo **Site**, trỏ tới thư mục ở bước 3, gán App Pool trên, gắn binding (port / domain; staging có thể dùng HTTP nội bộ).
5. Đặt **biến môi trường bí mật** cho site. Cách an toàn: IIS Manager → site → **Configuration Editor** → section `system.webServer/aspNetCore` → `environmentVariables`, thêm 3 biến ở mục 1. Cách này ghi vào `web.config` **trên máy chủ**; không chép file đó về repo.
6. Cấp quyền ghi thư mục `Logs` (cạnh `AppDelicare.WebApi.dll`) cho tài khoản `IIS AppPool\delicare-api`.
7. Kiểm tra theo mục 6.

## 5. Cách C – Docker

```powershell
cd <repo>
copy deploy\docker\staging.env.example deploy\docker\staging.env   # điền mật khẩu SA, admin, khóa JWT (file KHÔNG commit)
docker compose -f deploy/docker/docker-compose.staging.yml --env-file deploy/docker/staging.env up -d --build
docker compose -f deploy/docker/docker-compose.staging.yml logs -f db-init   # xem khởi tạo DB
```

- `db`: SQL Server 2022 (cổng máy 14333).
- `db-init`: tạo DB, 124 bảng (lần đầu), SP, admin (lần đầu, PBKDF2), seed rồi dừng – theo `deploy/db/scripts.order`, chạy lại được.
- `api`: chạy ở cổng 8080. Tệp đính kèm (BE2.7) nằm ở volume `delicare-docs` → `/app/App_Data/DocumentFiles` (`DocumentStorage__RootPath`); `down -v` xóa cả tệp.

**Cập nhật DB sau `git pull` (T48.3, server Docker của dev FE):**
```bash
git pull && docker compose -f deploy/docker/docker-compose.staging.yml --env-file deploy/docker/staging.env run --rm db-init
```
hoặc `bash deploy/docker/update-db.sh` (chỉ chạy khi có thay đổi DB, ghi log, cron 5 phút tùy chọn). Chi tiết + phương án dự phòng (`Deploy-Database.ps1 -Server "<ip>,14333" -TrustServerCertificate` từ máy dev FE): `deploy/docker/README.md`.

Dừng: `docker compose ... down`. Thêm `-v` nếu muốn xóa luôn dữ liệu.

### Thư mục tệp đính kèm (BE2.7 – `DocumentStorage`)
- Tệp người dùng tải lên (`DocumentFile/Upload`) lưu **ngoài wwwroot**, tên = SHA-256, tại `DocumentStorage:RootPath` (mặc định `App_Data/DocumentFiles` cạnh `AppDelicare.WebApi.dll`). Giới hạn `DocumentStorage:MaxFileSizeMb` (20), đuôi `AllowedExtensions` (pdf, jpg, png, xlsx, docx – tệp chạy được luôn bị chặn).
- **IIS (cách B):** cấp quyền ghi thư mục `App_Data\DocumentFiles` cho `IIS AppPool\delicare-api` (như `Logs`), hoặc đặt biến môi trường `DocumentStorage__RootPath=D:\DelicareData\DocumentFiles` ra ổ dữ liệu riêng; **sao lưu thư mục này cùng DB** (DB chỉ giữ khóa lưu trữ). Không chép đè thư mục này khi cập nhật bản build.
- **Docker (cách C):** volume `delicare-docs` (đã khai báo trong `docker-compose.staging.yml`). Kestrel / IIS mặc định nhận request tới ~28–30 MB – tăng `MaxFileSizeMb` quá 25 thì phải tăng giới hạn request.
- Mẫu in (BE2.7.1): **PDF mặc định** (PDFsharp-MigraDoc 6.2.4, MIT) + xlsx / docx. Font PDF **Noto Sans nhúng trong `AppDelicare.Services.dll`** (giấy phép `Fonts/NotoSans-OFL.txt` đi kèm bản publish) → IIS và Docker **không cần cài font** (không thêm gói apt). Đổi mặc định: `BusinessRules__Common__PrintDefaultFormat=xlsx`. Word cần `Licenses__GemBox` (thiếu → bản dùng thử của GemBox).

### ToolGateway + kho tri thức (AI-1, D-133 – Trợ lý AI)
- Project `AppDelicare.ToolGateway` (ASP.NET Core 8): **MCP `/mcp`** (Streamable HTTP, SDK `ModelContextProtocol.AspNetCore` 2.4.0, không phiên), **REST `POST /tools/{name}`** (cùng bộ công cụ), `GET /tools`, `GET /health`. Chỉ gọi method Service – không truy cập CSDL riêng; cần cùng chuỗi kết nối như api (Service dùng DB).
- Docker: service `toolgateway` trong `docker-compose.yml` – **chỉ `expose: 8080`, không publish cổng** (Hermes gọi `http://toolgateway:8080/mcp` trong mạng Docker). Image: `docker build -f AppDelicare.ToolGateway/Dockerfile AppDelicare`.
- Volume `knowledge` (kho tri thức, `Knowledge__VaultPath=/app/App_Data/Knowledge`) gắn vào `api`, `job`, `toolgateway`; **sao lưu cùng DB** như `api-docs`. Staging / production: mục 13.
- AI-22.3 (D-141 l): Hướng dẫn sử dụng – gắn thêm `../../docs/user-guide:/app/user-guide:ro` + biến `Knowledge__UserGuidePath=/app/user-guide` cho `api` và `job`; job `UserGuideExport` (05:30) nhập vào Kho tài liệu › 80 › Hướng dẫn sử dụng sau mỗi lần phát hành (chạy lại không nhân bản). Trống biến → máy dev tự tìm `docs/user-guide`.
- Máy dev: `dotnet run --project AppDelicare/AppDelicare.ToolGateway --launch-profile http` → http://localhost:5130 (chuỗi kết nối từ user-secrets chung với WebApi). Khóa agent (AI-2): biến môi trường tên ghi ở `BotConfiguration.SecretReference` (vd `AGENT_KEY_WH`) – không commit.

### Cảm biến nhiệt độ IoT (BE3.2)
- API `POST api/IotTemperature/Receive` dùng **khóa riêng** (header `X-Api-Key`), không dùng đăng nhập. Khóa là **bí mật**: đặt biến môi trường cho API `Iot__ApiKeys__0=<khóa ≥ 32 ký tự>` (thêm `Iot__ApiKeys__1`… khi đổi khóa / nhiều cổng). Không đặt = API IoT tắt (401).
- Khai báo thiết bị → khu vực kho: `Iot__Devices__<MÃ-THIẾT-BỊ>__StorageZoneCode=<mã khu vực>` (hoặc `__StorageZoneId`), tùy chọn `__MeasurementType`, `__Enabled=false`. Docker: thêm vào `environment` của service `api`; IIS: `environmentVariables` của site.
- Chi tiết + giới hạn: `docs/frontend-handoff/BE3.2.md`.

### Job tự động (T23 – `AppDelicare.Job`, D-48)
Tiến trình **riêng** (không chạy trong WebApi – IIS tự tắt app khi không có truy cập). Chạy **đúng 1 bản**; nếu lỡ chạy 2 bản, khóa `sp_getapplock` theo mã job chặn chạy trùng.

| Job | Giờ (VN) | Việc (gọi đúng Service của nút bấm tay) |
|---|---|---|
| `LockOrders` | 20:00 | Khóa đơn Đã xác nhận của ngày mai (`Order/LockByMealDate`) |
| `Mrp` | 20:30 | MRP ngày sản xuất mai + đề nghị mua Nháp (`MaterialRequirement/Calculate`) |
| `LotExpiry` | 00:15 | Lô quá hạn → Hết hạn + hao hụt (`MaterialLot/ProcessExpired`) |
| `ContractExpiry` | 00:30 | Hợp đồng quá ngày hết hiệu lực → Hết hạn (`Contract/ExpireOverdue`) |
| `MarkAbsent` | 08:00 | Chốt vắng ca của hôm qua (`ShiftAssignment/MarkAbsent`) |

- **Lịch / bật tắt:** mục `Jobs` trong `appsettings.json` **của WebApi** (Job đọc file này dưới tên `appsettings.shared.json`), ví dụ biến môi trường `Jobs__Mrp__At=21:00`, `Jobs__LockOrders__Enabled=false`. Lỡ giờ (máy tắt) → chạy bù ngay khi bật lại, **trong cùng ngày**.
- **Tài khoản ghi:** `system` (seed `DB/seed/SystemUser_seed.sql`, Id cố định = `SystemUsers:JobUserId`, không đăng nhập được). Chạy tay `api/Job/Run` ghi dưới admin bấm.
- **Lịch sử chạy:** bảng `AnalyticsRefreshLog` (Succeeded / Skipped = nghiệp vụ từ chối hoặc không có gì / Failed / Locked) + log file `Logs/AppDelicare.Job*.log`. Xem: `GET api/Job/GetAll` (admin).
- **Bí mật:** chỉ cần `ConnectionStrings__MainConnectionString` (+ `Licenses__GemBox` nếu có). Môi trường: `DOTNET_ENVIRONMENT=Staging` / `Production`.
- **Docker (cách C):** service `job` trong `docker-compose.staging.yml` (đã khai báo, không scale).
- **Chạy thử trên máy dev Windows (cách A – không dùng cho production, D-60):**
  ```powershell
  dotnet publish AppDelicare/AppDelicare.Job/AppDelicare.Job.csproj -c Release -o C:\Deploy\delicare-job
  # chạy thử: liệt kê job, chạy 1 job rồi thoát
  $env:DOTNET_ENVIRONMENT = "Staging"; $env:ConnectionStrings__MainConnectionString = "<chuỗi kết nối>"
  dotnet C:\Deploy\delicare-job\AppDelicare.Job.dll --list
  dotnet C:\Deploy\delicare-job\AppDelicare.Job.dll --run ContractExpiry
  ```
  Chạy liên tục trên server: **chỉ Docker** (service `job`, `restart: unless-stopped`, HEALTHCHECK bằng file nhịp – mục 10). Không Task Scheduler / Windows Service (D-60, D-59 g đã bỏ).
- Cập nhật bản build Job: dừng tác vụ / container → publish đè → chạy lại. Deploy API không làm dừng Job và ngược lại.

## 6. Kiểm tra sau triển khai

| Bước | Lệnh / thao tác | Kỳ vọng |
|---|---|---|
| Sức khỏe | `GET /health` | `{"status":"Healthy","checks":{"database":{"status":"Healthy"}}, "environment":"Staging"}` |
| Còn sống | `GET /health/live` | HTTP 200 |
| Swagger | mở `/swagger` | Thấy nhóm theo controller (`Recipe`, `UserRole`…), không còn `/api/v1` |
| Đăng nhập | `POST /api/Authentication/Login` `{ "userName": "admin", "passWord": "…" }` | `data.token` |
| API danh mục | Swagger → Authorize (dán token) → `GET /api/OrganizationUnit/GetAll?Page=1&PageSize=50` | 33 đơn vị (DLC, CEO, OPS…) |
| Action nghiệp vụ | `GET /api/User/GetCurrent` | `{ "responseCode": 200, "data": { "user": {...}, "listMenu": [...] } }` |

File thử nhanh bằng VS Code REST Client: `docs/api-tests/*.http`.

## 7. Sự cố thường gặp

| Hiện tượng | Nguyên nhân / cách xử lý |
|---|---|
| App dừng ngay, báo "Cấu hình bí mật chưa đủ" | Thiếu `Jwt__SigningKey` hoặc `ConnectionStrings__MainConnectionString` |
| `/health` báo `Unhealthy` | Sai chuỗi kết nối, SQL Server không cho kết nối từ máy chủ API, hoặc firewall |
| Đăng nhập trả 400 "Tài khoản hoặc mật khẩu không đúng" | Sai mật khẩu; tạo lại admin trên DB mới bằng `-AdminPassword` |
| IIS lỗi 500.19 / 500.31 | Chưa cài Hosting Bundle hoặc chưa `iisreset` |
| Script PowerShell báo lỗi chuỗi tiếng Việt | Dùng đúng file trong repo (đã lưu UTF-8 BOM); không lưu lại bằng Notepad dạng ANSI |

## 8. Giao diện Angular trên staging (Pilot, cách A)

Angular gọi API bằng đường dẫn tương đối `/api/` và dùng route dạng `#/…` → chỉ cần đặt bản build vào `wwwroot` của API (API đã bật `UseDefaultFiles` + `UseStaticFiles`), cùng một địa chỉ, không cần CORS / proxy.

```powershell
cd <repo>\app-delicare-client
npm ci            # lần đầu
npm run build     # ra dist\w3crm\browser
Copy-Item .\dist\w3crm\browser\* C:\Deploy\delicare-staging\wwwroot -Recurse -Force   # giữ nguyên Import / Logs / Template có sẵn
```
Mở `http://localhost:5200/` → trang đăng nhập DELI-CARE. IIS (cách B): chép giống vậy vào `wwwroot` của site. Docker (cách C): `app-delicare-client/Dockerfile` + `nginx.conf` (nginx chuyển `/api/` sang container API).

## 9. Cập nhật staging (lặp lại mỗi đợt; đã làm 2026-11-17 sau backend Pilot và sau BE2.9)

1. DB: `./deploy/db/Deploy-Database.ps1 -Server "(localdb)\MSSQLLocalDB" -Database AppDelicare_Staging` (migration bảng chưa chạy – mỗi file 1 lần – rồi mọi SP + seed theo `deploy/db/scripts.order`; không đụng dữ liệu nghiệp vụ). Nếu tên tiếng Việt từng bị lỗi font (seed chạy tay thiếu `-f 65001`): `./deploy/db/Repair-VietnameseText.ps1 -Server … -Database … [-Apply]`.
2. Dừng bản API đang chạy (cửa sổ `dotnet AppDelicare.WebApi.dll`), rồi publish đè: `./deploy/iis/Publish-Iis.ps1 -Output C:\Deploy\delicare-staging -Environment Staging` (hoặc lệnh `dotnet publish` ở mục 3).
3. Build + chép Angular (mục 8).
4. Chạy: `. ./deploy/staging.local.env.ps1; cd C:\Deploy\delicare-staging; dotnet AppDelicare.WebApi.dll --urls http://localhost:5200`.
5. Kiểm tra mục 6 + mở `http://localhost:5200/`; toàn luồng: `docs/api-tests/full-flow.http` (đổi `@base = http://localhost:5200`, `@password` = mật khẩu admin staging, `@key` / `@day` / `@dow` mới) và `docs/claude/UAT_CHECKLIST.md` mục TOÀN LUỒNG R1 (bản cũ: `pilot-flow.http`, mục PILOT).
6. Tệp đính kèm (BE2.7): thư mục `C:\Deploy\delicare-staging\App_Data\DocumentFiles` (tạo 1 lần; `dotnet publish -o` không xóa thư mục này – **không xóa khi cập nhật**, sao lưu cùng DB). Muốn để ngoài thư mục bản build: đặt `$env:DocumentStorage__RootPath` trước bước 4.
7. Dừng: Ctrl+C ở cửa sổ đang chạy (hoặc `Get-CimInstance Win32_Process | ? { $_.CommandLine -like "*AppDelicare.WebApi.dll*" } | % { Stop-Process -Id $_.ProcessId }`).

Lần cập nhật gần nhất: **2026-11-17 – BE3.7** (T23 + BE3.1–BE3.5: DB 131 SP + seed SystemUser, KpiMetricDefinition; publish đè; `full-flow.http` 217 / 217 trên staging). Lần trước: **2026-11-17 – BE2.9** (toàn bộ BE-2: BE2.1–BE2.7 + sửa lỗi BE2.9): DB 131 SP + 8 seed theo `scripts.order` (không đụng bảng), publish đè (giữ bản build Angular cũ trong `wwwroot`), smoke 49 / 49, `full-flow.http` 216 / 216 trên staging (dữ liệu `[DEMO]` key B29S). Sau đó đã **dừng** API staging.

**Dữ liệu thử [DEMO] cho máy FE / server test:** `node tools/seed-demo/seed-demo.mjs --base <địa chỉ API> --password <mật khẩu admin>` – chạy lại toàn luồng `full-flow.http` qua API, mỗi lần 1 bộ mới (xem `tools/seed-demo/README.md`).

## 9b. Cập nhật máy FE / server test – menu, quyền, dữ liệu cấu hình (DEPLOY-SYNC-1, D-134)

Mọi DB (máy anh, máy FE, server test, DB mới) có **cùng** menu + quyền chỉ bằng quy trình dưới – **không chạy tay script nào**. Luôn dùng nhánh **`main`** (không dùng `develop` / `release/pilot`).

**Windows (localdb / SQL Server):**
```powershell
git checkout main; git pull origin main
./deploy/db/Deploy-Database.ps1 -Server "(localdb)MSSQLLocalDB" -Database AppDelicare   # DB mới: thêm -CreateDatabase -CreateSchemaIfEmpty -AdminPassword (Read-Host -AsSecureString)
# build lại API + FE (dotnet build; npm run build hoặc ng serve) → đăng xuất, đăng nhập lại, Ctrl + F5
```
**Docker:** `git pull origin main` → `docker compose run --rm db-init` → `docker compose up -d --build` → đăng nhập lại, Ctrl + F5.

Quy trình chạy: migration → SP + seed (`deploy/db/scripts.order`; cuối nhóm Seed là cấu hình **hội tụ**: `Z_Menu_sync.sql` → `D79_permission_matrix.sql` → `Agent_seed.sql`) → chuyển đổi dữ liệu 1 lần (`deploy/db/once.order`, ghi nhận `DelicareOnce:<file>`) → **CHECK** (`DB/scripts/CHECK_menu_permission.sql`). Cuối log phải có **`CHECK menu / quyền: 0 lệch`**; có lệch thì quy trình dừng và in từng dòng lệch.

- DB đã chạy tay các script chuyển đổi từ trước (DB dev của anh): lần đầu thêm `-AdoptOnce` (Docker: `ADOPT_ONCE=1`) – chỉ ghi nhận, không chạy lại (chạy lại sẽ đổi dữ liệu nạp sau).
- So 2 DB có sidebar giống hệt: `sqlcmd … -i DB/scripts/CHECK_sidebar_fingerprint.sql` trên cả hai, so cột Băm.
- Danh sách + phân loại mọi script: `docs/claude/DB_SCRIPTS_INVENTORY.md`.

Lần cập nhật gần nhất (DEPLOY-SYNC-1, 2026-11-28): DB dev của anh (`-AdoptOnce`, CHECK 0), staging `AppDelicare_Staging` (9 migration + 13 chuyển đổi, CHECK 0), DB thử trạng thái trước MENU-5 và DB mới tinh – cả 4 cùng dấu vân tay sidebar 10 vai trò.

## 10. Production Linux + Docker (T48.4, D-60)

**Thành phần** (`deploy/docker/docker-compose.production.yml`): `nginx` (build Angular từ `app-delicare-client` + HTTPS + chuyển `/api`, `/Import` → `api`), `api` (AppDelicare.WebApi), `job` (AppDelicare.Job – **đúng 1 bản**), `db-init` (chạy tay). **SQL Server không nằm trong compose production** – server / container riêng có ổ dữ liệu + backup.

**SQL Server (anh / IT chuẩn bị):**
- Đặt múi giờ **Asia/Ho_Chi_Minh** cho máy / container SQL Server (container: `TZ=Asia/Ho_Chi_Minh`). Lý do: cột mặc định `sysdatetime()` và SP so ngày theo giờ DB phải trùng giờ VN của ứng dụng. Lệch > 5 phút → `/health` báo `dbclock: Degraded` (kèm số phút lệch) và Job ghi cảnh báo lúc khởi động.
- Backup full hằng đêm + log 15 phút; volume tệp đính kèm `delicare-docs` backup cùng DB.
- Tài khoản ứng dụng riêng (**không dùng sa** cho api / job): `db-init` tạo bằng `deploy/db/app-login.sql` khi đặt `APP_DB_USER` + `APP_DB_PASSWORD` – quyền `db_datareader`, `db_datawriter`, `GRANT EXECUTE`, **không DDL**. Tài khoản quản trị SQL (`DB_ADMIN_USER` / `DB_ADMIN_PASSWORD`) chỉ dùng cho `db-init`.

**Lần đầu trên server Linux** (đã cài Docker Engine + compose plugin, clone repo):
```bash
cp deploy/docker/production.env.example deploy/docker/production.env   # điền – KHÔNG commit (gitignore)
mkdir -p deploy/docker/certs   # fullchain.pem + privkey.pem của domain (KHÔNG commit)
docker compose -f deploy/docker/docker-compose.production.yml --env-file deploy/docker/production.env run --rm db-init
docker compose -f deploy/docker/docker-compose.production.yml --env-file deploy/docker/production.env up -d --build
docker compose -f deploy/docker/docker-compose.production.yml ps        # api / job / nginx: healthy
```

**Cập nhật bản mới:** `git pull` → `run --rm db-init` (SP / seed mới) → `up -d --build`. Deploy `api` không làm dừng `job` và ngược lại.

**Kiểm tra:** `https://<domain>/health` → `database: Healthy`, `dbclock: Healthy`; `docker compose … exec job dotnet AppDelicare.Job.dll --list`; trạng thái `job` = healthy (HEALTHCHECK `--healthcheck`: vòng hẹn giờ ghi file nhịp `/tmp/delicare-job-heartbeat` trong 2 phút gần nhất).

**Log:** trong Docker chỉ ghi console (`Logging__ConsoleOnly=true`) – Docker giữ + xoay vòng (`json-file`, 20 MB × 10 / container): `docker compose … logs -f api job`. Chạy ngoài Docker (máy dev) vẫn ghi file `Logs/`.

**Bí mật** (chỉ trong `production.env` trên server): mật khẩu SQL quản trị + ứng dụng, `JWT_SIGNING_KEY`, `ADMIN_PASSWORD` (lần đầu), `GEMBOX_LICENSE`, `IOT_API_KEY_0/1`.

Máy dev hiện chưa có Docker → compose production **chưa chạy thật**; đã kiểm: build, test, `db-init.sh` (cú pháp + dry-run), `app-login.sql` trên LocalDB (tạo / chạy lại / quyền / đăng nhập SQL), `--healthcheck` + file nhịp, `/health` dbclock (PROGRESS T48.4).

## 11. Tương thích SQL Server 2022 (T48.5, D-61) – bắt buộc trước mỗi lần gộp `main`

- **Chuẩn:** SQL Server 2022, mức tương thích **160**. Máy anh giữ SQL Server 2025 cho DB dev nhưng DB đặt mức 160 (đã hạ 2026-11-17); máy dev FE, server test, production dùng 2022.
- **Script deploy giữ mức 160:** `deploy/db/compat-level.sql` (gọi từ `Deploy-Database.ps1` và `db-init.sh`) – xem mục 2 bước 3.
- **Chốt chặn cú pháp:** test `AppDelicare.Tests/Schema/SqlServer2022CompatibilityTests` quét `DB/**/*.sql`, `deploy/db/**/*.sql` và chuỗi SQL trong `AppDelicare.*/**/*.cs`; gặp cú pháp chỉ có từ 2025 (danh sách cấm ở CLAUDE.md mục 3.1, quy tắc 0) → test đỏ. Mức 160 không chặn hết các hàm này nên test là chốt chặn chính.
- **Kiểm trên SQL Server 2022 thật** (cổng riêng 14339, không đụng DB dev; cần Docker):

```bash
# 1) SQL Server 2022 tạm (giờ VN), mật khẩu chỉ trong phiên shell
export SA_PASSWORD='<mật khẩu mạnh tạm>'
docker run -d --name delicare-sql2022-check -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD="$SA_PASSWORD" -e TZ=Asia/Ho_Chi_Minh \
  -p 14339:1433 mcr.microsoft.com/mssql/server:2022-latest
# 2) db-init 2 lần trên DB trống (lần 2 không được đổi số dòng seed)
for i in 1 2; do REPO_ROOT=. DB_SERVER=localhost,14339 DB_NAME=AppDelicare_Check ADMIN_PASSWORD='<mật khẩu admin tạm>' \
  SQLCMD_BIN=sqlcmd bash deploy/docker/db-init.sh; done
# 3) Chạy WebApi trỏ vào DB này rồi chạy docs/api-tests/full-flow.http (phải đạt hết)
# 4) Dọn: docker rm -f delicare-sql2022-check
```

  Kết quả (số SP, số dòng seed lần 1 / lần 2, `full-flow.http`) ghi vào PROGRESS mục của đợt gộp.
- Máy dev hiện chưa có Docker → bước "kiểm trên SQL Server 2022 thật" **chưa chạy** (PROGRESS T48.5).

## 12. Container `messaging` – chỉ còn Zalo OA khách (BOT-1.3, D-62 → D-208)

> **D-208 (21/12/2026): bot Telegram đã gỡ (BOT-OFF-1 → 5).** Không còn bot VH / DH, webhook `/tg/`, biến `TELEGRAM_*`, công cụ thử `tools/bot-smoke` (đã chuyển `_obsolete/`). Việc nhắc / leo thang chạy ở container `job`; thông báo nội bộ ghi `OutboundMessage` kênh WEB (`docs/claude/NOTIFY_WEB_CHANNEL.md`) – không cần container nào gửi đi.

`AppDelicare/AppDelicare.Messaging` – **chỉ Zalo OA cho khách (AI-19)**, **không chạm DB**, gọi api qua HTTP bằng khóa client (`api/BotChannel/ClaimOutbound`, `MarkOutbound` + `CustomerChannel`). Đường: `POST /zalo/{botCode}` (webhook Zalo; nginx `/zalo/` → `messaging:8080`, messaging tắt thì trả 502, nginx vẫn chạy), `GET /health` = `{status, zalo, clientKeyConfigured}`. `/api/BotChannel/` từ ngoài → 404. **Chỉ cần chạy khi bật Zalo** (`ZALO_ENABLED=true`); tắt thì web / api không ảnh hưởng.

1. **Khóa** (sinh trên server, KHÔNG commit): `MESSAGING_CLIENT_KEY` = `openssl rand -hex 32`; `MESSAGING_CLIENT_KEY_HASH` = `printf %s "<khóa>" | sha256sum` (api – biến `Clients__MESSAGING__KeyHash` – so khóa bằng hash); `MESSAGING_LINK_SIGNING_KEY` = `openssl rand -hex 32` (api ký mã liên kết Zalo khách – GAP-BOTOFF-5).
2. **Zalo OA** (khi có OA thật): `ZALO_ENABLED=true`, `ZALO_APP_ID`, `ZALO_OA_SECRET_KEY` (messaging) + `ZALO_APP_SECRET`, `ZALO_REFRESH_TOKEN` (api) – `docker-compose.yml` gốc đã khai báo; compose staging / production **chưa** khai báo các biến Zalo (thêm khi bật OA thật – UAT AI-19); kênh / bot `ZALO_KH` trên màn Kênh tích hợp.
3. Điền vào `production.env` / `staging.env` / `.env` (biến mẫu trong `*.env.example`), `docker compose … up -d --build`.
4. **Kiểm**: `GET http://messaging:8080/health` (trong mạng Docker) hoặc `docker compose ps` (HEALTHCHECK `--healthcheck`); `/tg/…` → 404. Gửi thử không cần OA thật (đã làm ở BOT-OFF-5 trên DB dev): kênh + bot tạm + 1 tin `Queued`, chạy messaging với `Zalo__Enabled=true`, `Zalo__BotCode=<mã tạm>` → tin chuyển "Lỗi – Chưa có token Zalo OA" (có OA thật → "Đã gửi"); xóa dữ liệu tạm sau khi thử.

**Máy dev:** `dotnet user-secrets set "Messaging:ClientKey" "<khóa>" --project AppDelicare/AppDelicare.Messaging`, api đặt `Clients:MESSAGING:KeyHash` + `Messaging:LinkSigningKey` (user-secrets của WebApi), chạy `dotnet run --project AppDelicare/AppDelicare.Messaging --urls http://localhost:5140` (cổng 5140 – 5130 là ToolGateway, mục 13). Test: `AppDelicare.Tests/Messaging/MessagingZaloHostTests.cs` (không cần DB).

## 13. Trợ lý AI – ToolGateway + Hermes trên staging / production (AI-24, D-142 b)

> **Nhánh `feat/AI-28-go-hermes` (AI-28.11 – đã gộp main 23/12/2026 theo lệnh anh):** đã gỡ `hermes-vivi`, `hermes-van-hanh` khỏi 3 compose; chỉ còn `hermes-van-phong` cho **CSKH – trả lời khách Zalo** (Zalo không đổi). Trợ lý nội bộ (web, bản tin, cảnh báo, việc AI theo lịch) chạy ở lõi trợ lý trong `toolgateway`. Volume `hermes-data` / `hermes-vivi-data` / `hermes-van-hanh-data` **giữ nguyên** (khai báo còn trong compose) – xóa tay khi anh đồng ý: `docker volume ls | grep hermes` rồi `docker volume rm <tên>`. Sau khi gộp: `docker compose --profile hermes up -d --remove-orphans hermes-van-phong` để dừng 2 container cũ. Mẫu cấu hình cũ chuyển vào `_obsolete/hermes/`. Các bước "Cài lần đầu" dưới đây chỉ còn áp cho `hermes-van-phong`.

**Cách gọi mô hình (AI-SUB-2):** server test / staging / production luôn `Agent:ModelAccess = ApiKey` (mặc định, không cần đặt) – lõi trợ lý trong toolgateway gọi Claude bằng `ANTHROPIC_API_KEY` của workspace môi trường. Chế độ `Subscription` (toolgateway gọi model qua cầu nối Agent SDK bằng đăng nhập subscription cá nhân) chỉ dành cho máy dev – bảng local / test / product: `tools/agent-sdk-bridge/README.md` mục "Bảng cấu hình theo môi trường"; api và toolgateway tự bỏ qua nếu môi trường không phải Development hoặc `Agent:LocalSdkUrl` không phải localhost (log cảnh báo `[Agent] Agent:ModelAccess = Subscription bị bỏ qua`). Không đặt `Agent__ModelAccess` trong `.env` máy chủ.

**Thành phần** (cả `docker-compose.staging.yml` và `docker-compose.production.yml`, cùng mẫu với compose gốc):
- `toolgateway` (AppDelicare.ToolGateway – MCP `/mcp` + REST `/tools/{name}`): **chỉ `expose` 8080, không `ports`, nginx không chuyển ra ngoài**; healthcheck `/health`; không giữ quyền trong bộ nhớ (đổi quyền trên ma trận có hiệu lực ngay).
- 3 container Hermes, **profile `hermes`** (lệnh `up` thường không đụng tới): `hermes-vivi` (VIVI, KNOW – chat web; D-208 bỏ bot Trợ lý Telegram), `hermes-van-hanh` (KITCHEN, QA, LOG, PKG, WH), `hermes-van-phong` (SALES, PLAN, PROC, HR, ACC, CSKH) – nhóm theo `app-delicare-agents/hermes/groups.json`; mỗi container **1 volume riêng** (`hermes-<nhóm>-data`) + `app-delicare-agents/` chỉ đọc; không chuỗi kết nối DB.
- Volume `knowledge` (kho tri thức) gắn `api`, `job`, `toolgateway`; `app-delicare-agents/` (chỉ đọc) gắn `api` + `job` (lịch, câu hỏi nhanh, bản tin theo mẫu – AI-25 chạy ở job, 0 token). `api` có `Agent__HermesApiUrl*` trỏ đúng container theo nhóm.

**Biến** (`staging.env` / `production.env`, mẫu ở `*.env.example` – KHÔNG commit giá trị thật): `AGENT_KEY_<MÃ>` (13 – mỗi agent 1 khóa `openssl rand -hex 32`, cùng giá trị cho api, toolgateway, container nhóm), `HERMES_API_KEY` (`openssl rand -hex 32`), `ANTHROPIC_API_KEY`, `HERMES_MODEL_DEFAULT`, `HERMES_MODEL_SCHEDULED`, `AGENT_MONTHLY_BUDGET`, `AGENT_BUDGET_HARD_STOP_PCT` (AI-25.7); (D-208: bỏ biến token bot Trợ lý; `WEB_URL` / `Messaging__WebUrl` không còn dùng – nút 🌐 thuộc bot Telegram đã gỡ.)

**Cài lần đầu** (sau khi api chạy được – mục 10 / 12):
1. Sinh 13 khóa agent + `HERMES_API_KEY`; điền `.env`.
2. `docker compose -f deploy/docker/docker-compose.<staging|production>.yml --env-file deploy/docker/<staging|production>.env up -d --build toolgateway api job`
3. Cấu hình **mỗi** container Hermes 1 lần: `docker compose -f … --profile hermes run --rm hermes-vivi setup` (tương tự `hermes-van-hanh`, `hermes-van-phong`) – chép mẫu `app-delicare-agents/hermes/<nhóm>.config.example.yaml`, URL MCP `http://toolgateway:8080/mcp`.
4. Nạp lịch **chỉ việc `mode: ai`**: `node tools/agent-eval/gen-cron.mjs --group <nhóm> > cron-<nhóm>.sh`, chạy trong đúng container; việc template (bản tin, cảnh báo theo mẫu) đã chạy ở `job`. Nâng cấp từ bản cũ: xóa cron Hermes của việc đã chuyển sang template (`hermes cron list` / `remove`).
5. `docker compose -f … --profile hermes up -d`
6. Web: Phân quyền › mục **Dùng bot Trợ lý** (tên mục cũ – nay là quyền hỏi Trợ lý trên web, D-208) cho người được hỏi (mặc định Ban GĐ + trưởng bộ phận).

**Kiểm:** `docker compose -f … --profile hermes config` không lỗi; trong `hermes-vivi`: gọi `tools/list` qua MCP ra danh sách công cụ; hỏi 3 câu mẫu (`app-delicare-agents/VIVI/eval.yaml`), Trợ lý trên web trả lời câu tồn kho **đúng số màn web**; `node tools/agent-eval/run.mjs --quick` (Hỏi nhanh, 0 token). Sai khóa / người chưa liên kết → mã `CHUA_LIEN_KET`, thiếu quyền → `KHONG_CO_QUYEN_TRO_LY`.

**Kiểm soát chi phí API (AI-25.7, D-151 c)** – làm 1 lần cho mỗi môi trường, KHÔNG ghi giá trị thật vào repo / tài liệu:
1. **Tách workspace + khóa theo môi trường:** trên Claude Console tạo 2 workspace riêng (vd `delicare-staging`, `delicare-production`); mỗi workspace 1 khóa API riêng → `ANTHROPIC_API_KEY` trong `staging.env` / `production.env` tương ứng (không dùng chung khóa; máy dev dùng khóa staging hoặc không đặt). Khóa lộ → thu hồi ngay trên Console, đặt khóa mới vào `.env`, `docker compose … --profile hermes up -d`.
2. **Giới hạn chi tiêu ở phía nhà cung cấp (lớp chặn cuối):** đặt spend limit / tháng cho từng workspace trên Console – staging thấp (vd 10–20 % production), production ≈ 120 % `AGENT_MONTHLY_BUDGET` quy USD (để hệ thống tự chặn trước, Console chỉ chặn khi lỗi). Bật email cảnh báo của Console cho FIN-IT.
3. **Ngân sách trong hệ thống:** `AGENT_MONTHLY_BUDGET` (VND / tháng) – cảnh báo 80 %; `AGENT_BUDGET_HARD_STOP_PCT` (mặc định 100; 0 = không chặn) – chạm ngưỡng thì api + toolgateway từ chối chat AI, Hỏi nhanh / bản tin / job vẫn chạy. Mở lại: CEO / FIN-IT đổi ngân sách ở Trung tâm Agent › Sử dụng & chi phí (ghi nhật ký) – không cần sửa `.env` / khởi động lại.
4. **Đơn giá + mô hình:** `Agent:Pricing:<mô hình>` (USD / 1 triệu token) ở `appsettings.json` – đổi khi nhà cung cấp đổi giá (nguồn: trang giá Anthropic); mô hình theo loại việc: `HERMES_MODEL_DEFAULT` (chat – Sonnet) / `HERMES_MODEL_SCHEDULED` (việc theo lịch – Haiku; `gen-cron.mjs` ghim `--model` từng việc, mục lịch có `"model"` riêng thì theo mục). Nạp lại lịch sau khi đổi: chạy lại bước 4 phần Cài lần đầu.
5. **Kiểm:** tab Sử dụng & chi phí – tổng token khớp nhật ký (IntegrationLog `agent_cost`), số lượt "theo đơn giá mô hình" > 0 sau lượt chat đầu; so tổng tháng với báo cáo usage của Console (lệch nhỏ do tỷ giá `Agent:UsdToVnd`).

**Chuyển sang lõi trợ lý mới (AI-28.11, D-214) – anh làm trên máy chủ, theo thứ tự:**
1. `.env`: `ANTHROPIC_API_KEY` = khóa workspace của môi trường (toolgateway dùng – không còn chỉ Hermes); `HERMES_API_KEY` có giá trị (Bearer nội bộ api → toolgateway); `AGENT_CHAT_BACKEND=ToolGateway`; tùy chọn `TOOLGATEWAY_CPUS` / `TOOLGATEWAY_MEM` (mặc định 1 CPU, 768m).
2. Mở mạng ra ngoài cho container `toolgateway` tới `api.anthropic.com:443` (tường lửa / proxy của máy chủ).
3. `docker compose -f … up -d --build api toolgateway job` (Hermes chưa cần tắt – Zalo CSKH vẫn chạy qua `hermes-van-phong`).
4. Kiểm: `docker compose exec toolgateway curl -fsS http://localhost:8080/health`; trên web mở **Trợ lý** bằng tài khoản có quyền → chấm trạng thái xanh, hỏi 1 câu tồn kho → số đúng màn web; Vận hành trợ lý › Nhật ký có dòng mới (model Haiku). Chưa có khóa / chặn mạng → giao diện báo "Trợ lý AI tạm thời không kết nối được – dùng Hỏi nhanh", Hỏi nhanh vẫn chạy.
5. Nghiệm thu model thật (một lần): `EVAL_WEB_PASS=… node tools/agent-eval/run.mjs --chat --model haiku --out haiku.json` rồi `--model sonnet` (xem `app-delicare-agents/README.md`) → đặt `Agent:Assistant:StrongAreas` theo đề xuất in ra.
6. Quay lại khi có sự cố: `AGENT_CHAT_BACKEND=Hermes` (cần 3 container Hermes đang chạy) hoặc `Off` (chỉ Hỏi nhanh) → `docker compose -f … up -d api`. Gỡ hẳn Hermes làm ở nhánh `feat/AI-28-go-hermes` sau khi anh xác nhận chạy thử đạt.

**Sao lưu:** `bash deploy/docker/backup-volumes.sh <delicare-prod|delicare-staging> /backup/delicare 14` hằng đêm (cron trong đầu script) – volume `delicare-docs` + `knowledge` cùng giờ backup DB; volume Hermes giữ lịch sử chat / cấu hình (sao lưu tùy chọn). `db-init` / migration không đổi.

**Máy dev (Windows, không Docker):** ToolGateway `dotnet run --project AppDelicare/AppDelicare.ToolGateway --launch-profile http` → `http://localhost:5130`; messaging chạy cổng **5140** (`--urls http://localhost:5140`) để không trùng; Hermes trên Windows trỏ MCP `http://localhost:5130/mcp`.

Máy dev chưa có Docker → compose staging / production phần Trợ lý AI **chưa chạy thật** (đã kiểm: đọc YAML bằng js-yaml – anchor / merge, 13 khóa agent, ToolGateway không mở cổng; test so khớp `groups.json` ↔ 3 compose).

## 14. Tự cập nhật server bằng GitHub Actions (CICD-1)

Push lên nhánh `product` → workflow `.github/workflows/deploy-server.yml` SSH vào server, chạy `deploy/ci/deploy-server.sh`: `git merge --ff-only origin/product` + `docker compose build` + `docker compose up -d` (đúng `docker-compose.yml` + `.env` ở gốc repo trên server), rồi kiểm `/health/live` của API.

**Cài 1 lần trên server** (tài khoản SSH phải chạy được `git` và `docker` không cần `sudo` – nằm trong nhóm `docker`):
```bash
ssh-keygen -t ed25519 -N "" -C github-deploy -f ~/.ssh/github_deploy   # khóa riêng cho GitHub
cat ~/.ssh/github_deploy.pub >> ~/.ssh/authorized_keys
cat ~/.ssh/github_deploy                                                # chép nội dung → secret DEPLOY_SSH_KEY, rồi xoá tệp khóa riêng này
ssh-keyscan -p 22 <địa chỉ server>                                      # chép kết quả → secret DEPLOY_SSH_KNOWN_HOSTS
```
Repo trên server phải `git fetch` được không hỏi mật khẩu (repo riêng tư: deploy key chỉ đọc hoặc credential đã lưu).

**GitHub → Settings → Secrets and variables → Actions:** secrets `DEPLOY_SSH_HOST`, `DEPLOY_SSH_USER`, `DEPLOY_SSH_KEY`, `DEPLOY_SSH_KNOWN_HOSTS`; variables `DEPLOY_PATH` (thư mục repo trên server), `DEPLOY_SSH_PORT` (nếu khác 22).

**An toàn:** server có sửa tay chưa commit, đứng ở nhánh khác, hoặc lịch sử lệch → dừng, không ghi đè. Migration mới trong `DB/migrations/` **tự chạy** khi deploy (`DB_AUTO_MIGRATE=1`, mỗi file 1 lần, db-sync backup DB trước) – anh chốt 2026-12-08. Build lỗi thì container cũ vẫn chạy. Chỉ sửa `*.md` thì không deploy.

**Job (KHT-FINAL, 29/12/2026):** `docker compose up -d` luôn chạy `job` (không còn profile riêng). Script deploy báo **lỗi** nếu không có đúng 1 bản `job` đang chạy và khỏe sau 3 phút. Kiểm tay: `docker compose ps job`, `docker compose logs --since 30m job`. Không chạy `docker compose up --scale job=2`: hai bản sẽ cùng xử lý một việc.

**Quay lui:** script chỉ tiến nhanh, nên quay lui bằng một commit mới trên `product`, không đẩy ép lịch sử:
```bash
git checkout product && git pull --ff-only
git revert --no-edit -m 1 <commit gộp cần bỏ>   # tạo commit đảo lại
git push origin product                          # server tự deploy bản đã đảo
```
Migration đã chạy không bị lùi; bảng, cột mới để nguyên, mã cũ bỏ qua. Chỉ cần tắt Kế hoạch tuần, Định lượng 1 suất thì theo `docs/claude/LEN_THAT_KHT.md` mục 6.

**nginx của máy chủ (ngoài Docker, ngoài repo) – cần sửa tay 1 lần:** nginx đang chuyển `/` sang `/index.html#/quan-tri` ở `admin.*`. Phần sau dấu # do nginx gửi về ghi đè phần # của người dùng, nên dấu trang `https://admin…/#/quan-tri/week-plan` luôn mở Trang chủ. Từ KHT-FINAL, ứng dụng tự đổi địa chỉ sang `/index.html#/…` nên tải lại trang và liên kết mới đều đúng; chỉ dấu trang dạng cũ còn sai. Cách sửa hẳn: trong khối `server` của `admin.*`, thay lệnh chuyển hướng ở `location = /` bằng trả thẳng trang (chuyển tiếp tới container `web` như các đường dẫn khác), rồi `sudo nginx -t && sudo systemctl reload nginx`. Người chưa đăng nhập vẫn được ứng dụng đưa về trang đăng nhập.
