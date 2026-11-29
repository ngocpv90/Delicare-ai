# UAT-RUN-1 (anh 2026-11-29): chạy ứng dụng trên máy dev ở CỔNG CỐ ĐỊNH, chạy liên tục (tiến trình độc lập – không tắt khi phiên Claude Code / cửa sổ lệnh kết thúc).
#   API (AppDelicare.WebApi, launch profile "http")  → http://localhost:5125  (Swagger: /swagger nếu bật ở Development)
#   FE  (ng serve, proxy /api → 5125)                 → http://localhost:4200
# Dùng:
#   powershell -ExecutionPolicy Bypass -File tools/uat/start-uat.ps1            # build API + chạy lại cả hai
#   powershell -ExecutionPolicy Bypass -File tools/uat/start-uat.ps1 -NoBuild   # chạy lại, không build
#   powershell -ExecutionPolicy Bypass -File tools/uat/start-uat.ps1 -Stop      # chỉ tắt
# Log: %TEMP%\delicare-uat\api.log, fe.log (ngoài repo). Không chứa / không in mật khẩu.
param([switch] $NoBuild, [switch] $Stop)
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

Write-Host '== Tắt bản đang chạy (cổng 5125, 4200)'
Stop-Port 5125; Stop-Port 4200
Get-Process -Name 'AppDelicare.WebApi' -ErrorAction SilentlyContinue | Stop-Process -Force -Confirm:$false -ErrorAction SilentlyContinue
if ($Stop) { Write-Host '== Đã tắt.'; return }
Start-Sleep -Seconds 1

if (-not $NoBuild) {
    Write-Host '== Build API'
    & dotnet build (Join-Path $root 'AppDelicare\AppDelicare.WebApi') -v q -nologo -clp:ErrorsOnly
    if ($LASTEXITCODE -ne 0) { throw 'Build API lỗi – xem thông báo trên' }
}

Write-Host '== Chạy API → http://localhost:5125'
Start-Process -FilePath 'dotnet' -ArgumentList @('run', '--no-build', '--project', 'AppDelicare.WebApi', '--launch-profile', 'http') `
    -WorkingDirectory (Join-Path $root 'AppDelicare') -WindowStyle Hidden `
    -RedirectStandardOutput (Join-Path $logDir 'api.log') -RedirectStandardError (Join-Path $logDir 'api.err.log')

Write-Host '== Chạy FE → http://localhost:4200'
Start-Process -FilePath 'cmd.exe' -ArgumentList @('/c', 'npx ng serve --port 4200') `
    -WorkingDirectory (Join-Path $root 'app-delicare-client') -WindowStyle Hidden `
    -RedirectStandardOutput (Join-Path $logDir 'fe.log') -RedirectStandardError (Join-Path $logDir 'fe.err.log')

Write-Host '== Chờ sẵn sàng'
$ok = @{ api = $false; fe = $false }
for ($i = 0; $i -lt 120 -and -not ($ok.api -and $ok.fe); $i++) {
    Start-Sleep -Seconds 2
    try { if ((Invoke-WebRequest 'http://localhost:5125/health' -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200) { $ok.api = $true } } catch {}
    try { if ((Invoke-WebRequest 'http://localhost:4200/' -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200) { $ok.fe = $true } } catch {}
}
Write-Host ("API: " + ($(if ($ok.api) { 'SẴN SÀNG' } else { 'CHƯA lên – xem ' + (Join-Path $logDir 'api.log') })))
Write-Host ("FE : " + ($(if ($ok.fe) { 'SẴN SÀNG' } else { 'CHƯA lên – xem ' + (Join-Path $logDir 'fe.log') })))
Write-Host "Log: $logDir"
