# UAT-RUN-1 (anh 2026-11-29): chạy ứng dụng trên máy dev ở CỔNG CỐ ĐỊNH, chạy liên tục (tiến trình độc lập – không tắt khi phiên Claude Code / cửa sổ lệnh kết thúc).
#   API (AppDelicare.WebApi, launch profile "http")  → http://localhost:5125  (Swagger: /swagger nếu bật ở Development)
#   FE  (ng serve, proxy /api → 5125)                 → http://localhost:4200
#   HTTPS LAN (ORG-LOC-1.4, D-159 g) – điện thoại       → https://<IP LAN>:4443 (chứng chỉ gốc + hướng dẫn cài: http://<IP LAN>:4480/)
# Dùng:
#   powershell -ExecutionPolicy Bypass -File tools/uat/start-uat.ps1            # build API + chạy lại cả hai
#   powershell -ExecutionPolicy Bypass -File tools/uat/start-uat.ps1 -NoBuild   # chạy lại, không build
#   powershell -ExecutionPolicy Bypass -File tools/uat/start-uat.ps1 -Stop      # chỉ tắt
#   powershell -ExecutionPolicy Bypass -File tools/uat/start-uat.ps1 -NoHttps   # không chạy cổng https LAN
#   powershell -ExecutionPolicy Bypass -File tools/uat/start-uat.ps1 -PrepMode FULL   # SCB-1.6: chế độ sơ chế cho API + Job (OFF / MEASURE / FULL; trống = theo appsettings – gốc FULL từ KHO-6, D-192)
#   powershell -ExecutionPolicy Bypass -File tools/uat/start-uat.ps1 -NoJob     # FIX-E2E-1.1 (D-163 h): không chạy AppDelicare.Job (mặc định CÓ chạy – job hẹn giờ 20:00 khóa đơn, 21:00 nguyên liệu…)
#   powershell -ExecutionPolicy Bypass -File tools/uat/start-uat.ps1 -PrepMode FULL -KitchenStore   # SCB-2: bật kho bảo quản (cấp cho mẻ trừ phiếu xuất) + nhận thành phẩm dư
#   powershell -ExecutionPolicy Bypass -File tools/uat/start-uat.ps1 -KitchenReceive   # SCB-2.4b: Bếp hôm nay có bước ① bếp cân nhận hàng cho mẻ (điểm D)
#   powershell -ExecutionPolicy Bypass -File tools/uat/start-uat.ps1 -WeeklyOrder   # SCB-3: bật đặt hàng theo tuần (đơn tuần DT, khóa thực đơn, báo giá tháng)
# Job dùng DB dev qua user-secrets (Development). Bot / Zalo chỉ gửi qua container messaging – máy dev không chạy messaging nên tin nằm trong hàng đợi, không tới người thật.
# Log: %TEMP%\delicare-uat\api.log, fe.log (ngoài repo). Không chứa / không in mật khẩu.
param([switch] $NoBuild, [switch] $Stop, [switch] $NoHttps, [switch] $NoJob, [switch] $KitchenStore, [switch] $KitchenReceive, [switch] $WeeklyOrder, [ValidateSet('', 'OFF', 'MEASURE', 'FULL')] [string] $PrepMode = '')
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$logDir = Join-Path $env:TEMP 'delicare-uat'
New-Item -ItemType Directory -Force $logDir | Out-Null

function Stop-Port([int] $port) {
    $pids = Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue | Select-Object -ExpandProperty OwningProcess -Unique
    foreach ($p in $pids) {
        try { Stop-Process -Id $p -Force -Confirm:$false -ErrorAction Stop; Write-Host "  tắt tiến trình $p (cổng $port)" } catch {}
    }
}

# ORG-LOC-1.4 (D-159 g): https trong mạng LAN cho điện thoại (định vị chỉ chạy trên https). Chứng chỉ gốc + chứng chỉ máy tạo bằng openssl có sẵn
# trong Git for Windows (không cài thêm), lưu NGOÀI repo: %LOCALAPPDATA%\delicare-uat\certs (không commit khóa). Chứng chỉ máy tự tạo lại khi IP LAN đổi.
function Find-OpenSsl {
    $c = Get-Command openssl -ErrorAction SilentlyContinue
    if ($c) { return $c.Source }
    foreach ($p in @("$env:ProgramFiles\Git\usr\bin\openssl.exe", "$env:ProgramFiles\Git\mingw64\bin\openssl.exe", "${env:ProgramFiles(x86)}\Git\usr\bin\openssl.exe")) { if (Test-Path $p) { return $p } }
    return $null
}
function Get-LanIPv4 {
    @(Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' -and $_.PrefixOrigin -ne 'WellKnown' } | Select-Object -ExpandProperty IPAddress | Sort-Object -Unique)
}
function Initialize-UatCert([string] $dir) {
    $ErrorActionPreference = 'Continue' # openssl ghi tiến độ ra stderr – không coi là lỗi (PowerShell 5.1)
    $ssl = Find-OpenSsl
    if (-not $ssl) { Write-Host '  KHÔNG thấy openssl (Git for Windows) – bỏ qua https'; return $false }
    New-Item -ItemType Directory -Force $dir | Out-Null
    $utf8 = New-Object System.Text.UTF8Encoding($false)
    $caKey = Join-Path $dir 'uat-ca.key'; $caCrt = Join-Path $dir 'uat-ca.crt'
    if (-not (Test-Path $caCrt) -or -not (Test-Path $caKey)) {
        $cnf = Join-Path $dir 'ca.cnf'
        [IO.File]::WriteAllText($cnf, "[req]`ndistinguished_name=dn`nprompt=no`nx509_extensions=v3`n[dn]`nCN=DeliCare UAT Local CA`nO=DeliCare UAT`n[v3]`nbasicConstraints=critical,CA:TRUE`nkeyUsage=critical,keyCertSign,cRLSign`nsubjectKeyIdentifier=hash`n", $utf8)
        & $ssl req -x509 -newkey rsa:2048 -nodes -sha256 -days 3650 -keyout $caKey -out $caCrt -config $cnf 2>&1 | Out-Null
        if ($LASTEXITCODE -ne 0) { Write-Host '  Tạo chứng chỉ gốc lỗi – bỏ qua https'; return $false }
        Write-Host "  Đã tạo chứng chỉ gốc mới: $caCrt (cài lên điện thoại – xem http://<IP>:4480/)"
    }
    $sans = @('DNS:localhost', "DNS:$env:COMPUTERNAME", 'IP:127.0.0.1') + @(Get-LanIPv4 | ForEach-Object { "IP:$_" })
    $sanText = ($sans -join ',')
    $sanFile = Join-Path $dir 'san.txt'; $crt = Join-Path $dir 'uat.crt'; $key = Join-Path $dir 'uat.key'
    $old = if (Test-Path $sanFile) { [IO.File]::ReadAllText($sanFile) } else { '' }
    $expired = $false
    if (Test-Path $crt) { try { $x = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($crt); $expired = $x.NotAfter -lt (Get-Date).AddDays(14) } catch { $expired = $true } }
    if ((Test-Path $crt) -and (Test-Path $key) -and $old -eq $sanText -and -not $expired) { return $true }
    $cnf = Join-Path $dir 'uat.cnf'; $ext = Join-Path $dir 'uat.ext'; $csr = Join-Path $dir 'uat.csr'
    [IO.File]::WriteAllText($cnf, "[req]`ndistinguished_name=dn`nprompt=no`n[dn]`nCN=$env:COMPUTERNAME`nO=DeliCare UAT`n", $utf8)
    [IO.File]::WriteAllText($ext, "basicConstraints=CA:FALSE`nkeyUsage=critical,digitalSignature,keyEncipherment`nextendedKeyUsage=serverAuth`nsubjectAltName=$sanText`n", $utf8)
    & $ssl req -newkey rsa:2048 -nodes -sha256 -keyout $key -out $csr -config $cnf 2>&1 | Out-Null
    & $ssl x509 -req -in $csr -CA $caCrt -CAkey $caKey -CAcreateserial -out $crt -days 397 -sha256 -extfile $ext 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Host '  Tạo chứng chỉ máy lỗi – bỏ qua https'; return $false }
    [IO.File]::WriteAllText($sanFile, $sanText, $utf8)
    Write-Host "  Chứng chỉ máy mới cho: $sanText"
    return $true
}

Write-Host '== Tắt bản đang chạy (cổng 5125, 4200, 4443, 4480)'
Stop-Port 5125; Stop-Port 4200; Stop-Port 4443; Stop-Port 4480
Get-Process -Name 'AppDelicare.WebApi' -ErrorAction SilentlyContinue | Stop-Process -Force -Confirm:$false -ErrorAction SilentlyContinue
# FIX-E2E-1.1: tắt Job đang chạy (dotnet run --project AppDelicare.Job hoặc AppDelicare.Job.exe)
Get-Process -Name 'AppDelicare.Job' -ErrorAction SilentlyContinue | Stop-Process -Force -Confirm:$false -ErrorAction SilentlyContinue
Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe'" -ErrorAction SilentlyContinue | Where-Object { $_.CommandLine -like '*AppDelicare.Job*' } | ForEach-Object { try { Stop-Process -Id $_.ProcessId -Force -Confirm:$false -ErrorAction Stop; Write-Host "  tắt Job $($_.ProcessId)" } catch {} }
if ($Stop) { Write-Host '== Đã tắt.'; return }
Start-Sleep -Seconds 1

if (-not $NoBuild) {
    Write-Host '== Build API'
    & dotnet build (Join-Path $root 'AppDelicare\AppDelicare.WebApi') -v q -nologo -clp:ErrorsOnly
    if ($LASTEXITCODE -ne 0) { throw 'Build API lỗi – xem thông báo trên' }
    if (-not $NoJob) {
        Write-Host '== Build Job'
        & dotnet build (Join-Path $root 'AppDelicare\AppDelicare.Job') -v q -nologo -clp:ErrorsOnly
        if ($LASTEXITCODE -ne 0) { throw 'Build Job lỗi – xem thông báo trên' }
    }
}

Write-Host '== Chạy API → http://localhost:5125'
# SCB-1.6 (D-161 k, D-162 a): công tắc sơ chế cho phiên UAT – biến môi trường ghi đè BusinessRules:Prep:Mode (tiến trình con kế thừa).
if ($PrepMode) { $env:BusinessRules__Prep__Mode = $PrepMode; Write-Host "   Sơ chế: $PrepMode" } else { Remove-Item Env:BusinessRules__Prep__Mode -ErrorAction SilentlyContinue }
# SCB-2 (D-161 d, e; D-164 d): công tắc kho bảo quản + thành phẩm dư cho phiên UAT (BusinessRules:KitchenStore:Enabled, BusinessRules:Leftover:Enabled).
if ($KitchenStore) { $env:BusinessRules__KitchenStore__Enabled = 'true'; $env:BusinessRules__Leftover__Enabled = 'true'; Write-Host '   Kho bảo quản + thành phẩm dư: bật' } else { Remove-Item Env:BusinessRules__KitchenStore__Enabled, Env:BusinessRules__Leftover__Enabled -ErrorAction SilentlyContinue }
# SCB-2.4b (D-162 g): bếp cân nhận hàng cho mẻ (BusinessRules:Prep:KitchenReceiveWeigh).
if ($KitchenReceive) { $env:BusinessRules__Prep__KitchenReceiveWeigh = 'true'; Write-Host '   Bếp cân nhận hàng: bật' } else { Remove-Item Env:BusinessRules__Prep__KitchenReceiveWeigh -ErrorAction SilentlyContinue }
# SCB-3 (D-161 f): công tắc đặt hàng theo tuần (BusinessRules:Purchase:WeeklyOrder) cho phiên UAT.
if ($WeeklyOrder) { $env:BusinessRules__Purchase__WeeklyOrder = 'true'; $env:BusinessRules__Menu__WeeklyLockEnabled = 'true'; Write-Host '   Đặt hàng theo tuần + khóa thực đơn: bật' } else { Remove-Item Env:BusinessRules__Purchase__WeeklyOrder, Env:BusinessRules__Menu__WeeklyLockEnabled -ErrorAction SilentlyContinue }
# AI-29.6: api / job / toolgateway dùng CHUNG thư mục tệp (Docker: volume api-docs). Máy dev mỗi tiến trình có ContentRoot riêng → đặt đường dẫn tuyệt đối
# (đúng chỗ api vẫn lưu) để job dọn tệp Trợ lý phân tích tệp và toolgateway đọc được tệp đã tải.
$env:DocumentStorage__RootPath = Join-Path $root 'AppDelicare\AppDelicare.WebApi\App_Data\DocumentFiles'
Start-Process -FilePath 'dotnet' -ArgumentList @('run', '--no-build', '--project', 'AppDelicare.WebApi', '--launch-profile', 'http') `
    -WorkingDirectory (Join-Path $root 'AppDelicare') -WindowStyle Hidden `
    -RedirectStandardOutput (Join-Path $logDir 'api.log') -RedirectStandardError (Join-Path $logDir 'api.err.log')

if (-not $NoJob) {
    Write-Host '== Chạy Job (AppDelicare.Job – hẹn giờ theo appsettings Jobs, giờ VN)'
    $env:DOTNET_ENVIRONMENT = 'Development'
    Start-Process -FilePath 'dotnet' -ArgumentList @('run', '--no-build', '--project', 'AppDelicare.Job') `
        -WorkingDirectory (Join-Path $root 'AppDelicare') -WindowStyle Hidden `
        -RedirectStandardOutput (Join-Path $logDir 'job.log') -RedirectStandardError (Join-Path $logDir 'job.err.log')
}

Write-Host '== Chạy FE → http://localhost:4200'
Start-Process -FilePath 'cmd.exe' -ArgumentList @('/c', 'npx ng serve --port 4200') `
    -WorkingDirectory (Join-Path $root 'app-delicare-client') -WindowStyle Hidden `
    -RedirectStandardOutput (Join-Path $logDir 'fe.log') -RedirectStandardError (Join-Path $logDir 'fe.err.log')

$https = $false
if (-not $NoHttps) {
    Write-Host '== HTTPS LAN cho điện thoại → https://<IP LAN>:4443'
    $certDir = Join-Path $env:LOCALAPPDATA 'delicare-uat\certs'
    if (Initialize-UatCert $certDir) {
        Start-Process -FilePath 'node' -ArgumentList @((Join-Path $root 'tools\uat\https-proxy.mjs'), '--dir', $certDir, '--port', '4443', '--http-port', '4480', '--target', '4200') `
            -WorkingDirectory $root -WindowStyle Hidden `
            -RedirectStandardOutput (Join-Path $logDir 'https.log') -RedirectStandardError (Join-Path $logDir 'https.err.log')
        $https = $true
    }
}

Write-Host '== Chờ sẵn sàng'
$ok = @{ api = $false; fe = $false }
for ($i = 0; $i -lt 120 -and -not ($ok.api -and $ok.fe); $i++) {
    Start-Sleep -Seconds 2
    try { if ((Invoke-WebRequest 'http://localhost:5125/health' -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200) { $ok.api = $true } } catch {}
    try { if ((Invoke-WebRequest 'http://localhost:4200/' -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200) { $ok.fe = $true } } catch {}
}
Write-Host ("API: " + ($(if ($ok.api) { 'SẴN SÀNG' } else { 'CHƯA lên – xem ' + (Join-Path $logDir 'api.log') })))
if (-not $NoJob) {
    $jobUp = @(Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe'" -ErrorAction SilentlyContinue | Where-Object { $_.CommandLine -like '*AppDelicare.Job*' }).Count -gt 0
    Write-Host ("Job: " + ($(if ($jobUp) { 'ĐANG CHẠY (danh sách giờ: dotnet run --project AppDelicare\AppDelicare.Job -- --list)' } else { 'CHƯA lên – xem ' + (Join-Path $logDir 'job.log') })))
}
Write-Host ("FE : " + ($(if ($ok.fe) { 'SẴN SÀNG' } else { 'CHƯA lên – xem ' + (Join-Path $logDir 'fe.log') })))
if ($https) {
    Start-Sleep -Seconds 1
    $listen = @(Get-NetTCPConnection -State Listen -LocalPort 4443 -ErrorAction SilentlyContinue).Count -gt 0
    $ips = @(Get-LanIPv4)
    Write-Host ("HTTPS: " + ($(if ($listen) { 'SẴN SÀNG – ' + (($ips | ForEach-Object { "https://$($_):4443" }) -join ' · ') + ' · chứng chỉ gốc: ' + (($ips | ForEach-Object { "http://$($_):4480/" }) -join ' · ') } else { 'CHƯA lên – xem ' + (Join-Path $logDir 'https.err.log') })))
}
Write-Host "Log: $logDir"
