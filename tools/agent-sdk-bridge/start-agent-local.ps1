# AGENT-SUB-1 – CHỈ MÁY DEV: chạy ToolGateway (5130) + cầu nối Agent SDK dùng subscription (127.0.0.1:8650).
# Dùng kèm "Agent": { "ModelAccess": "Subscription" } trong AppDelicare.WebApi/appsettings.Development.local.json (không commit),
# rồi chạy lại API (tools/uat/start-uat.ps1). Máy khác / server: KHÔNG dùng – giữ ModelAccess = ApiKey (mặc định).
#   powershell -ExecutionPolicy Bypass -File tools/agent-sdk-bridge/start-agent-local.ps1            # build ToolGateway + chạy cả hai
#   powershell -ExecutionPolicy Bypass -File tools/agent-sdk-bridge/start-agent-local.ps1 -NoBuild
#   powershell -ExecutionPolicy Bypass -File tools/agent-sdk-bridge/start-agent-local.ps1 -Stop
# Khóa agent: tự sinh ngẫu nhiên 1 lần vào tools/agent-sdk-bridge/agent-keys.local.env (gitignore *.local.env) – không in ra màn hình.
# Log: %TEMP%\delicare-uat\toolgateway.log, agent-sdk.log
param([switch] $NoBuild, [switch] $Stop)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$logDir = Join-Path $env:TEMP 'delicare-uat'
New-Item -ItemType Directory -Force $logDir | Out-Null

function Stop-Port([int] $port) {
    $pids = Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue | Select-Object -ExpandProperty OwningProcess -Unique
    foreach ($p in $pids) { try { Stop-Process -Id $p -Force -Confirm:$false -ErrorAction Stop; Write-Host "  tắt tiến trình $p (cổng $port)" } catch {} }
}
Write-Host '== Tắt bản đang chạy (cổng 5130, 8650)'
Stop-Port 5130; Stop-Port 8650
if ($Stop) { Write-Host '== Đã tắt.'; return }

$cred = Join-Path $env:USERPROFILE '.claude\.credentials.json'
if (-not (Test-Path $cred)) { Write-Warning "Chưa thấy đăng nhập Claude ($cred). Đăng nhập Claude Code bằng tài khoản subscription (lệnh /login) rồi chạy lại." }
if ($env:ANTHROPIC_API_KEY) { Write-Host '  Lưu ý: có ANTHROPIC_API_KEY trong môi trường – cầu nối tự bỏ biến này, vẫn dùng subscription.' }

# Khóa agent dùng chung cho ToolGateway + cầu nối (sinh 1 lần, giữ nguyên các lần sau).
$keyFile = Join-Path $PSScriptRoot 'agent-keys.local.env'
$agents = Get-ChildItem (Join-Path $root 'app-delicare-agents') -Directory | Where-Object { $_.Name -cmatch '^[A-Z]{2,10}$' -and (Test-Path (Join-Path $_.FullName 'SOUL.md')) } | ForEach-Object Name
$keys = @{}
if (Test-Path $keyFile) { foreach ($l in Get-Content $keyFile) { if ($l -match '^(AGENT_KEY_[A-Z]+)=(.+)$') { $keys[$Matches[1]] = $Matches[2] } } }
$changed = $false
foreach ($a in $agents) {
    $n = "AGENT_KEY_$a"
    if (-not $keys[$n]) { $b = New-Object byte[] 24; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); $keys[$n] = [Convert]::ToBase64String($b) -replace '[+/=]', ''; $changed = $true }
}
if ($changed) { ($keys.Keys | Sort-Object | ForEach-Object { "$_=$($keys[$_])" }) | Set-Content -Encoding ascii $keyFile; Write-Host "  đã sinh khóa agent mới → $keyFile" }
foreach ($k in $keys.Keys) { Set-Item -Path "Env:$k" -Value $keys[$k] }
Write-Host ("  agent: " + ($agents -join ', '))

$tg = Join-Path $root 'AppDelicare\AppDelicare.ToolGateway'
if (-not $NoBuild) {
    Write-Host '== Build ToolGateway'
    & dotnet build $tg -v q -nologo -clp:ErrorsOnly
    if ($LASTEXITCODE -ne 0) { throw 'Build ToolGateway lỗi – xem thông báo trên' }
}
$bridge = $PSScriptRoot
if (-not (Test-Path (Join-Path $bridge 'node_modules\@anthropic-ai\claude-agent-sdk'))) {
    Write-Host '== npm ci (cầu nối)'
    & cmd.exe /c "cd /d `"$bridge`" && npm ci --no-audit --no-fund"
    if ($LASTEXITCODE -ne 0) { throw 'npm ci lỗi' }
}

Write-Host '== Chạy ToolGateway → http://localhost:5130'
Start-Process -FilePath 'dotnet' -ArgumentList @('run', '--no-build', '--project', 'AppDelicare.ToolGateway', '--launch-profile', 'http') `
    -WorkingDirectory (Join-Path $root 'AppDelicare') -WindowStyle Hidden `
    -RedirectStandardOutput (Join-Path $logDir 'toolgateway.log') -RedirectStandardError (Join-Path $logDir 'toolgateway.err.log')

Write-Host '== Chạy cầu nối Agent SDK (subscription) → http://127.0.0.1:8650/v1'
Start-Process -FilePath 'node' -ArgumentList @('server.mjs') -WorkingDirectory $bridge -WindowStyle Hidden `
    -RedirectStandardOutput (Join-Path $logDir 'agent-sdk.log') -RedirectStandardError (Join-Path $logDir 'agent-sdk.err.log')

$ok = @{ tg = $false; sdk = $false }
for ($i = 0; $i -lt 60 -and -not ($ok.tg -and $ok.sdk); $i++) {
    Start-Sleep -Seconds 2
    try { if ((Invoke-WebRequest 'http://localhost:5130/health' -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200) { $ok.tg = $true } } catch {}
    try { if ((Invoke-WebRequest 'http://127.0.0.1:8650/health' -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200) { $ok.sdk = $true } } catch {}
}
Write-Host ("ToolGateway: " + ($(if ($ok.tg) { 'SẴN SÀNG' } else { 'CHƯA lên – xem ' + (Join-Path $logDir 'toolgateway.log') })))
Write-Host ("Cầu nối SDK: " + ($(if ($ok.sdk) { 'SẴN SÀNG' } else { 'CHƯA lên – xem ' + (Join-Path $logDir 'agent-sdk.err.log') })))
Write-Host 'Bật trên API: "Agent": { "ModelAccess": "Subscription" } trong appsettings.Development.local.json rồi chạy lại tools/uat/start-uat.ps1'
