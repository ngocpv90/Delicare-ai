# Cầu nối Agent SDK – thử trợ lý bằng subscription trên máy dev (AI-SUB-2)

**Chỉ dùng trên máy dev của chính người phát triển.** Máy khác, server test, staging, production: KHÔNG chạy cầu nối này – giữ `Agent:ModelAccess = ApiKey` (mặc định): lõi trợ lý trong toolgateway gọi Claude bằng `ANTHROPIC_API_KEY` của workspace môi trường (deploy/README §13).

## Luồng (AI-SUB-2 – thay AGENT-SUB-1)

```
Web → api Agent/Chat (Agent:ChatBackend = ToolGateway, Agent:Assistant:Url = http://localhost:5130)
   → toolgateway POST /v1/chat/completions → lõi trợ lý AssistantChatService
        (vé người hỏi, quyền "Dùng Trợ lý", danh sách công cụ theo quyền, số vòng, cắt kết quả, chuyển Haiku → Sonnet, hạn mức, ghi chi phí)
   → IAssistantModel theo Agent:ModelAccess:
        ApiKey       → AnthropicAssistantModel (SDK Anthropic, ANTHROPIC_API_KEY)
        Subscription → SubscriptionAssistantModel → POST http://127.0.0.1:8650/v1/model-turn (cầu nối này)
                         → Claude Agent SDK (@anthropic-ai/claude-agent-sdk) – đăng nhập subscription của người dùng máy (claude /login)
```

- **Cầu nối chỉ gọi model, đúng 1 lượt mỗi yêu cầu** (`maxTurns = 1`). Lõi gửi: chỉ dẫn cố định + thay đổi, danh sách công cụ (JSON Schema, đã lọc theo quyền người hỏi), hội thoại (gồm lời gọi công cụ và kết quả các vòng trước). Cầu nối trả: chữ (`stop_reason = end_turn`) hoặc các yêu cầu gọi công cụ (`stop_reason = tool_use`, khối `tool_use` có `id`, `name`, `input`).
- **Công cụ do lõi chạy**: model xin gọi công cụ → cầu nối trả yêu cầu về lõi; lõi kiểm công cụ có trong danh sách đã nạp, gọi `AgentGatewayService` (kiểm quyền lần nữa), cắt kết quả, rồi gọi cầu nối lượt sau kèm kết quả. Cầu nối **không** gọi ToolGateway, **không** giữ khóa agent, **không** ghi chi phí.
- Công cụ khai báo với SDK là máy chủ MCP **trong tiến trình** (`createSdkMcpServer`, tên `mcp__delicare__<công cụ>`, schema JSON → zod bằng `z.fromJSONSchema`); handler không làm gì – vòng dừng ngay sau lượt model nên model không thấy kết quả rỗng đó. Tên trả về lõi đã bỏ tiền tố.
- Hội thoại nhiều lượt: Agent SDK chỉ nhận tin "user" ở đầu vào nên các lượt trước được viết lại thành bản ghi có thẻ `<da_goi_cong_cu>` / `<ket_qua_cong_cu>` (dữ liệu, không phải chỉ dẫn); tin hệ thống giữa cuộc (chỉ dẫn mảng việc) đi vào chỉ dẫn hệ thống.
- **Tắt hết** công cụ dựng sẵn của Claude Code (`tools: []` + danh sách cấm), bỏ cấu hình MCP người dùng / dự án / plugin (`strictMcpConfig`, `settingSources: []`) và connector claude.ai (`ENABLE_CLAUDEAI_MCP_SERVERS=false`). Phát hiện công cụ ngoài danh sách lõi gửi → dừng lượt.
- Tiến trình SDK chạy với môi trường đã **bỏ** `ANTHROPIC_API_KEY` / `ANTHROPIC_AUTH_TOKEN` / `ANTHROPIC_BASE_URL` / Bedrock / Vertex / `AGENT_KEY_*` → chắc chắn dùng đăng nhập subscription (nhật ký: `xác thực none`).
- Haiku: tắt suy nghĩ (`thinking: disabled` + `maxThinkingTokens: 0` – chỉ đặt `thinking` thì SDK vẫn nghĩ, đo 23/12). Model bậc trên: `effort` theo `Agent:Assistant:StrongEffort`.
- **Không áp** `max_tokens` của lõi (đặt `CLAUDE_CODE_MAX_OUTPUT_TOKENS` thấp làm Claude Code tự viết tiếp nhiều lượt rồi báo lỗi) – giới hạn độ dài trả lời chỉ kiểm được trên máy chủ test có khóa API.
- Nhật ký chi phí: lõi ghi `subscription:<model>`, **0 đ**, nguồn `SUB` – không tính ngân sách tháng, không tính hạn mức phòng ban / người dùng.
- Hạn mức gói: SDK báo `rate_limit_event`; bị chặn (`rejected`) → cầu nối trả 429 "Đã chạm hạn mức gói subscription (…) – mở lại lúc …"; `GET /health` trả trạng thái hạn mức gần nhất (bộ nghiệm thu đọc khi dừng).
- Chỉ nghe `127.0.0.1`; yêu cầu từ máy khác → 403. Tùy chọn `AGENT_SDK_BEARER` (cầu nối + toolgateway cùng đọc) bắt buộc Bearer.

## Bật trên máy dev

1. Đăng nhập Claude Code bằng tài khoản subscription của mình (`/login`) – có tệp `%USERPROFILE%\.claude\.credentials.json`.
2. Chạy cầu nối + toolgateway (toolgateway chạy Development, `Agent__ModelAccess=Subscription`, `Agent__LocalSdkUrl` đặt qua biến môi trường tiến trình con – không ghi tệp):
   ```
   powershell -ExecutionPolicy Bypass -File tools/agent-sdk-bridge/start-agent-local.ps1                                      # 5130 + 8650
   powershell -ExecutionPolicy Bypass -File tools/agent-sdk-bridge/start-agent-local.ps1 -GatewayPort 5140 -BridgePort 8660   # cổng khác
   ```
3. API – `AppDelicare/AppDelicare.WebApi/appsettings.Development.local.json` (gitignore, không commit):
   ```jsonc
   "Agent": { "ChatBackend": "ToolGateway", "Assistant": { "Url": "http://localhost:5130" }, "ModelAccess": "Subscription" }
   ```
   (`ModelAccess` ở api chỉ để tab Sử dụng & chi phí hiện dòng "máy dev gọi AI bằng subscription" – **không** đổi đường đi nữa.)
4. Chạy lại API: `powershell -ExecutionPolicy Bypass -File tools/uat/start-uat.ps1`.

**Tắt / quay về khóa API:** `start-agent-local.ps1 -Stop`; chạy toolgateway bình thường (không đặt `Agent__ModelAccess`) với `ANTHROPIC_API_KEY`.

## Bảng cấu hình theo môi trường

| Khóa | Máy dev (local, subscription) | Server test | Production |
|---|---|---|---|
| `ASPNETCORE_ENVIRONMENT` (toolgateway) | `Development` | `Staging` | `Production` |
| `Agent:ChatBackend` (api) | `ToolGateway` | `ToolGateway` | `ToolGateway` |
| `Agent:Assistant:Url` (api, job) | `http://localhost:5130` | `http://toolgateway:8080` | `http://toolgateway:8080` |
| `Agent:ModelAccess` (toolgateway) | `Subscription` (biến môi trường do start-agent-local.ps1 đặt) | **không đặt** (= `ApiKey`) | **không đặt** (= `ApiKey`) |
| `Agent:LocalSdkUrl` (toolgateway) | `http://127.0.0.1:8650/v1` | – (bị bỏ qua) | – (bị bỏ qua) |
| `ANTHROPIC_API_KEY` (toolgateway) | không cần | khóa workspace test | khóa workspace production |
| Cầu nối `tools/agent-sdk-bridge` | chạy | **không** chạy | **không** chạy |
| Chi phí ghi | `subscription:<model>`, 0 đ | theo đơn giá `Agent:Pricing` | theo đơn giá `Agent:Pricing` |

## Chốt an toàn (không thể bật nhầm trên máy chủ)

- `Agent:ModelAccess = Subscription` chỉ có hiệu lực khi môi trường **Development** VÀ `Agent:LocalSdkUrl` là **localhost** – ngược lại tự về `ApiKey` và ghi cảnh báo `[Agent] Agent:ModelAccess = Subscription bị bỏ qua` (cùng chốt ở api và toolgateway – `ServiceRegistration`). `SubscriptionAssistantModel` kiểm lại localhost trước mỗi lượt; khi khởi động toolgateway ghi `[Assistant] cách gọi model: …`.
- Không có khóa nào được đặt trong compose / `.env` máy chủ cho chế độ này; `appsettings.json` mặc định `ApiKey`.
- Chính sách Anthropic: đăng nhập claude.ai / subscription **chỉ để chính chủ tài khoản thử nghiệm trên máy mình** – không dùng để phục vụ người dùng khác, không triển khai lên server. Môi trường dùng chung luôn dùng khóa API.

## Biến môi trường cầu nối

| Biến | Mặc định | Ý nghĩa |
|---|---|---|
| `AGENT_SDK_PORT` | 8650 | cổng cầu nối (127.0.0.1) |
| `AGENT_SDK_TIMEOUT_MS` | 120000 | chờ tối đa 1 lượt model (lõi còn giới hạn tổng câu hỏi `Agent:Assistant:TimeoutSeconds`) |
| `AGENT_SDK_BEARER` | trống | nếu đặt: bắt buộc `Authorization: Bearer …` (toolgateway gửi cùng biến) |

Log: `%TEMP%\delicare-uat\agent-sdk.log` (mỗi lượt: model, ms, end_turn / tool_use [công cụ], token, nguồn xác thực), `toolgateway.log`. Ngoài phạm vi: Zalo (CSKH luôn Hermes) và bot Trợ lý Telegram.

## Nghiệm thu bằng lời trên máy dev (theo đợt, vì hạn mức gói)

```
set -a; . tools/uat/uat.local.env; set +a       # UAT_PASSWORD (không in)
F=docs/uat-e2e/<ngày>/AI-SUB-2/eval-haiku.json
AGENT_SDK_URL=http://127.0.0.1:8650 API_URL=http://localhost:5125/api node tools/agent-eval/run.mjs --chat --model haiku --verbose --limit 30 --resume $F --out $F
```

Chạm hạn mức gói giữa chừng → mã thoát 4, tệp `--out` ghi `dungO` + `hanMucGoi`; chạy lại đúng lệnh (có `--resume`) sau giờ mở lại. Bộ 20 câu nhanh (8 một phòng · 5 liên phòng · 5 ngoài quyền · 2 tệp Excel bịa): `tools/agent-eval/sub2-20.mjs`.
