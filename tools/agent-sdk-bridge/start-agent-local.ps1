# AI-SUB-2 – CHỈ MÁY DEV: chạy ToolGateway (lõi trợ lý, Agent:ModelAccess = Subscription) + cầu nối Agent SDK "1 lượt model" (127.0.0.1).
# Luồng: api (Agent:ChatBackend = ToolGateway, Agent:Assistant:Url = http://localhost:<GatewayPort>) → toolgateway /v1/chat/completions (lõi: quyền, vòng, chi phí)
#        → SubscriptionAssistantModel → POST http://127.0.0.1:<BridgePort>/v1/model-turn → Claude Agent SDK (đăng nhập subscription của người dùng máy).
# Không còn khóa agent / AGENT_KEY_* (cầu nối không gọi ToolGateway). Máy khác / server: KHÔNG dùng – giữ ModelAccess = ApiKey (mặc định).
#   powershell -ExecutionPolicy Bypass -File tools/agent-sdk-bridge/start-agent-local.ps1                     # build ToolGateway + chạy cả hai (5130, 8650)
#   powershell -ExecutionPolicy Bypass -File tools/agent-sdk-bridge/start-agent-local.ps1 -NoBuild
#   powershell -ExecutionPolicy Bypass -File tools/agent-sdk-bridge/start-agent-local.ps1 -GatewayPort 5140 -BridgePort 8660   # cổng khác (máy đang chạy UAT)
#   powershell -ExecutionPolicy Bypass -File tools/agent-sdk-bridge/start-agent-local.ps1 -Stop                # tắt tiến trình trên 2 cổng
# Log: %TEMP%\delicare-uat\toolgateway.log, agent-sdk.log
param([switch] $NoBuild, [switch] $Stop, [int] $GatewayPort = 5130, [int] $BridgePort = 8650)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$logDir = Join-Path $env:TEMP 'delicare-uat'
New-Item -ItemType Directory -Force $logDir | Out-Null

function Stop-Port([int] $port) {
    $pids = Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue | Select-Object -ExpandProperty OwningProcess -Unique
    foreach ($p in $pids) { try { Stop-Process -Id $p -Force -Confirm:$false -ErrorAction Stop; Write-Host "  tắt tiến trình $p (cổng $port)" } catch {} }
}
Write-Host "== Tắt bản đang chạy (cổng $GatewayPort, $BridgePort)"
Stop-Port $GatewayPort; Stop-Port $BridgePort
if ($Stop) { Write-Host '== Đã tắt.'; return }

$cred = Join-Path $env:USERPROFILE '.claude\.credentials.json'
if (-not (Test-Path $cred)) { Write-Warning "Chưa thấy đăng nhập Claude ($cred). Đăng nhập Claude Code bằng tài khoản subscription (lệnh /login) rồi chạy lại." }
if ($env:ANTHROPIC_API_KEY) { Write-Host '  Lưu ý: có ANTHROPIC_API_KEY trong môi trường – cầu nối tự bỏ biến này, vẫn dùng subscription.' }

$tg = Join-Path $root 'AppDelicare\AppDelicare.ToolGateway'
if (-not $NoBuild) {
    Write-Host '== Build ToolGateway'
    & dotnet build $tg -v q -nologo -clp:ErrorsOnly
    if ($LASTEXITCODE -ne 0) { throw 'Build ToolGateway lỗi – xem thông báo trên' }
}
$bridge = $PSScriptRoot
if (-not (Test-Path (Join-Path $bridge 'node_modules\@anthropic-ai\claude-agent-sdk')) -or -not (Test-Path (Join-Path $bridge 'node_modules\zod'))) {
    Write-Host '== npm ci (cầu nối)'
    & cmd.exe /c "cd /d `"$bridge`" && npm ci --no-audit --no-fund"
    if ($LASTEXITCODE -ne 0) { throw 'npm ci lỗi' }
}

Write-Host "== Chạy cầu nối Agent SDK (subscription, 1 lượt model) → http://127.0.0.1:$BridgePort/v1/model-turn"
$env:AGENT_SDK_PORT = "$BridgePort"
Start-Process -FilePath 'node' -ArgumentList @('server.mjs') -WorkingDirectory $bridge -WindowStyle Hidden `
    -RedirectStandardOutput (Join-Path $logDir 'agent-sdk.log') -RedirectStandardError (Join-Path $logDir 'agent-sdk.err.log')

Write-Host "== Chạy ToolGateway (Development, ModelAccess = Subscription) → http://localhost:$GatewayPort"
# Cấu hình qua biến môi trường của tiến trình con (không ghi file): chốt Development + localhost vẫn kiểm ở ServiceRegistration.
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = "http://localhost:$GatewayPort"
$env:Agent__ModelAccess = 'Subscription'
$env:Agent__LocalSdkUrl = "http://127.0.0.1:$BridgePort/v1"
# Tệp trợ lý (AI-29, tep_*) do api lưu – toolgateway phải đọc CÙNG thư mục (Docker: volume chung). Máy dev: content root api = AppDelicare.WebApi.
$env:DocumentStorage__RootPath = Join-Path $root 'AppDelicare\AppDelicare.WebApi\App_Data\DocumentFiles'
Start-Process -FilePath 'dotnet' -ArgumentList @('run', '--no-build', '--no-launch-profile', '--project', 'AppDelicare.ToolGateway') `
    -WorkingDirectory (Join-Path $root 'AppDelicare') -WindowStyle Hidden `
    -RedirectStandardOutput (Join-Path $logDir 'toolgateway.log') -RedirectStandardError (Join-Path $logDir 'toolgateway.err.log')
Remove-Item Env:Agent__ModelAccess, Env:Agent__LocalSdkUrl, Env:DocumentStorage__RootPath, Env:ASPNETCORE_URLS, Env:AGENT_SDK_PORT -ErrorAction SilentlyContinue

$ok = @{ tg = $false; sdk = $false }
for ($i = 0; $i -lt 60 -and -not ($ok.tg -and $ok.sdk); $i++) {
    Start-Sleep -Seconds 2
    try { if ((Invoke-WebRequest "http://localhost:$GatewayPort/health" -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200) { $ok.tg = $true } } catch {}
    try { if ((Invoke-WebRequest "http://127.0.0.1:$BridgePort/health" -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200) { $ok.sdk = $true } } catch {}
}
Write-Host ("ToolGateway: " + ($(if ($ok.tg) { 'SẴN SÀNG' } else { 'CHƯA lên – xem ' + (Join-Path $logDir 'toolgateway.log') })))
Write-Host ("Cầu nối SDK: " + ($(if ($ok.sdk) { 'SẴN SÀNG' } else { 'CHƯA lên – xem ' + (Join-Path $logDir 'agent-sdk.err.log') })))
Write-Host "Bật trên API (appsettings.Development.local.json, không commit): `"Agent`": { `"ChatBackend`": `"ToolGateway`", `"Assistant`": { `"Url`": `"http://localhost:$GatewayPort`" } } rồi chạy lại API (tools/uat/start-uat.ps1)"
