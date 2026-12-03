# Cầu nối Agent SDK – chạy agent bằng subscription trên máy dev (AGENT-SUB-1)

**Chỉ dùng trên máy dev của chính người phát triển.** Máy khác, server test, staging, production: KHÔNG chạy cầu nối này – giữ `Agent:ModelAccess = ApiKey` (mặc định): agent chạy trong Hermes, gọi mô hình bằng `ANTHROPIC_API_KEY` theo workspace của môi trường (deploy/README §13).

## Luồng

```
Web / Zalo CSKH → AppDelicare.WebApi (Agent:ModelAccess = Subscription)
   → POST http://127.0.0.1:8650/v1/chat/completions   (cầu nối này, kiểu OpenAI – thay Hermes)
   → Claude Agent SDK (@anthropic-ai/claude-agent-sdk) – đăng nhập subscription của người dùng máy (claude /login)
   → công cụ: MCP ToolGateway http://localhost:5130/mcp  (X-Agent-Code, X-Agent-Key, X-On-Behalf-Of chuyển nguyên → lọc quyền như Hermes)
```

- Prompt hệ thống = `app-delicare-agents/<MÃ>/SOUL.md`; mô hình = header `X-Delicare-Model` (Agent:ChatModel) hoặc `AGENT_SDK_MODEL`.
- **Tắt hết** công cụ dựng sẵn của Claude Code (Bash, Read, Write, Web…), bỏ cấu hình MCP người dùng / dự án / plugin (`strictMcpConfig`) và connector claude.ai của tài khoản (`ENABLE_CLAUDEAI_MCP_SERVERS=false`). Phát hiện công cụ ngoài `mcp__delicare__*` → dừng lượt.
- Có vé người hỏi → gọi `ping` trước: bị từ chối (chưa liên kết / chưa có quyền "Dùng bot Trợ lý" / hết ngân sách…) → trả đúng câu của ToolGateway, không gọi mô hình.
- Mỗi lượt báo `bao_chi_phi` với `mo_hinh = "subscription:<mô hình>"`, `chi_phi = 0` → tab **Sử dụng & chi phí** đếm lượt "qua subscription (máy dev, 0 đ)".
- Tiến trình SDK chạy với môi trường đã **bỏ** `ANTHROPIC_API_KEY` / `ANTHROPIC_AUTH_TOKEN` / khóa agent → chắc chắn dùng đăng nhập subscription (nhật ký: `xác thực none`).
- Chỉ nghe `127.0.0.1`; yêu cầu từ máy khác → 403. Tùy chọn `AGENT_SDK_BEARER` bắt buộc Bearer.

## Bật trên máy dev

1. Đăng nhập Claude Code bằng tài khoản subscription của mình (`/login`) – có tệp `%USERPROFILE%\.claude\.credentials.json`.
2. Chạy ToolGateway + cầu nối (tự `npm ci` lần đầu, tự sinh khóa agent ngẫu nhiên vào `agent-keys.local.env` – gitignore):
   ```
   powershell -ExecutionPolicy Bypass -File tools/agent-sdk-bridge/start-agent-local.ps1          # -NoBuild / -Stop
   ```
3. Bật chế độ cho API – `AppDelicare/AppDelicare.WebApi/appsettings.Development.local.json` (gitignore, không commit):
   ```jsonc
   "Agent": { "ModelAccess": "Subscription", "LocalSdkUrl": "http://127.0.0.1:8650/v1" }
   ```
4. Chạy lại API: `powershell -ExecutionPolicy Bypass -File tools/uat/start-uat.ps1`. Tab Sử dụng & chi phí hiện dòng "Máy dev này gọi AI bằng subscription…".

**Tắt / quay về khóa API:** xóa dòng `"Agent"` ở bước 3 (hoặc đặt `"ApiKey"`), chạy lại API; `start-agent-local.ps1 -Stop`.

## Chốt an toàn (không thể bật nhầm trên máy chủ)

- `Agent:ModelAccess = Subscription` chỉ có hiệu lực khi môi trường **Development** VÀ `Agent:LocalSdkUrl` là **localhost** – ngược lại API tự về `ApiKey` và ghi cảnh báo `[Agent] Agent:ModelAccess = Subscription bị bỏ qua`.
- Không có khóa nào được đặt trong compose / `.env` máy chủ cho chế độ này; `appsettings.json` mặc định `ApiKey`.
- Chính sách Anthropic: đăng nhập claude.ai / subscription **chỉ để chính chủ tài khoản thử nghiệm trên máy mình** – không dùng để phục vụ người dùng khác, không triển khai lên server. Môi trường dùng chung luôn dùng khóa API.

## Biến môi trường

| Biến | Mặc định | Ý nghĩa |
|---|---|---|
| `AGENT_SDK_PORT` | 8650 | cổng cầu nối (127.0.0.1) |
| `TOOLGATEWAY_URL` | http://localhost:5130 | ToolGateway (MCP `/mcp`, REST `/tools`) |
| `AGENT_SDK_MODEL` | claude-sonnet-5-5 | mô hình khi API không gửi `X-Delicare-Model` |
| `AGENT_SDK_MAX_TURNS` | 12 | số vòng công cụ tối đa / lượt |
| `AGENT_KEY_<MÃ>` | (start-agent-local.ps1 đặt) | khóa agent – cùng giá trị ToolGateway |
| `AGENT_SDK_BEARER` | trống | nếu đặt: bắt buộc `Authorization: Bearer …` |

Log: `%TEMP%\delicare-uat\agent-sdk.log`, `toolgateway.log`. Ngoài phạm vi: bot Trợ lý Telegram (chạy trong Hermes) và việc theo lịch mode ai (cron Hermes) – trên máy dev vẫn cần Hermes nếu muốn thử hai phần này.
