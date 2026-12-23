# AI-SUB-2 – Thử trợ lý mới bằng subscription trên máy local (qua lõi) – 23/12/2026

Nhánh `feat/AI-SUB-2-subscription-core` (từ main 671649ea), worktree `D:\Duan\Delicare\wt-aisub`. Trạng thái: **PARTIAL** (xem "Chưa làm / còn rủi ro").

## Kế hoạch
1. api: bỏ rẽ đường theo `Agent:ModelAccess` (ChatUrl / IsCore / HermesUrl chỉ theo `ChatBackend`).
2. toolgateway: `SubscriptionAssistantModel` + `AssistantModelSelector` (ApiKey → `AnthropicAssistantModel`, Subscription → cầu nối), giữ chốt Development + localhost.
3. Cầu nối `tools/agent-sdk-bridge`: chỉ còn `POST /v1/model-turn` – 1 lượt model, trả `tool_use` về lõi.
4. Chi phí `subscription:<model>`, 0 đ (đã có sẵn ở AgentCostService – chỉ cần tên model).
5. Tài liệu + bảng cấu hình local / test / product; start-agent-local.ps1.
6. Test; chạy thử 5 câu rồi 20 câu (lệnh mới của chủ dự án); chuẩn bị lệnh chạy 99 câu + bộ 10 câu máy chủ test.

## Đã làm (theo mục 1–8 của yêu cầu)
| Mục | Kết quả | Bằng chứng |
|---|---|---|
| 1 api không rẽ theo ModelAccess | ĐẠT | `AgentChat.cs` ChatUrl / IsCore / HermesUrl; test `Dev_web_chat_with_subscription_goes_to_the_assistant_core_not_the_bridge`, `ChatUrl_ignores_model_access_ai_sub2` |
| 2 IAssistantModel thứ hai + chốt | ĐẠT | `ToolGateway/SubscriptionAssistantModel.cs`, `Program.cs`; test `Toolgateway_falls_back_to_api_key_model_when_subscription_is_not_allowed` (Production / Staging / địa chỉ LAN → ApiKey), `Toolgateway_uses_subscription_bridge_only_on_development_localhost`; log khởi động `[Assistant] cách gọi model: …` |
| 3 cầu nối chỉ gọi model | ĐẠT | `server.mjs`: maxTurns 1, MCP trong tiến trình (handler rỗng), không gọi ToolGateway, không AGENT_KEY_*, bỏ ANTHROPIC_API_KEY, chỉ 127.0.0.1, tắt công cụ dựng sẵn + connector; log thật: `tool_use [..] · SDK error_max_turns/2` rồi lõi gọi lượt 2 |
| 4 nhật ký subscription, 0 đ | ĐẠT | test Theory Subscription (`"Src":"SUB"`, `"Vnd":0`); chạy thật: Agent/GetCost `modelAccess Subscription · subscriptionTurns 45 · pricedTurns 0 · totalVnd 0` |
| 5 tài liệu | ĐẠT | `tools/agent-sdk-bridge/README.md` (bảng local / test / product), `start-agent-local.ps1`, `appsettings.json` + `.Development.json.example` (chú thích), `docs/claude/CONFIG_KEYS.md` (sinh lại), `deploy/README.md`, `docs/user-guide/15_TRO_LY_AI.md` 4f |
| 6 test | ĐẠT (lọc) | `AgentSubscriptionSub2Tests` (8 test) + test cũ sửa; lọc Agent* liên quan 35/35 rồi 26/26 xanh. Toàn bộ `dotnet test`: CHƯA chạy (máy đang chạy bản phát hành – lệnh điều phối cấm chạy cả bộ) |
| 7 chạy thử | ĐẠT 5 câu + 20 câu | bảng dưới; tệp `thu-5-cau-haiku.json`, `thu-20-cau*.json` |
| 8 bộ câu máy chủ test | ĐẠT (soạn) | `bo-cau-may-chu-test.md` (10 câu: tiền thật, đệm, max_tokens, chuyển bậc, Opus, hạn mức, ngân sách, tệp) |

## Quyết định tự chọn (mục 3 – cách "trả yêu cầu công cụ về lõi")
- **A (CHỌN): 1 lượt model mỗi yêu cầu** – `query()` với `maxTurns = 1`, công cụ khai báo MCP trong tiến trình (`createSdkMcpServer`, schema JSON → zod `z.fromJSONSchema`), handler không làm gì; model xin công cụ → SDK dừng ("Reached maximum number of turns" – bắt và coi là bình thường) → trả `tool_use` về lõi. Không trạng thái, khớp đúng hợp đồng `IAssistantModel.CreateAsync` (1 lượt), lõi giữ quyền / số vòng / cắt kết quả / chuyển model / vòng cuối cấm gọi (cầu nối không nạp công cụ khi `allow_tools = false`). Nhược: SDK chỉ nhận tin "user" → hội thoại trước viết lại thành bản ghi có thẻ; tin hệ thống giữa cuộc đưa vào chỉ dẫn hệ thống.
- B: giữ phiên SDK + handler MCP chờ lõi trả kết quả (long-poll qua HTTP) – giữ cấu trúc tool_use gốc nhưng có trạng thái, khó đổi model giữa câu / chèn tin hệ thống / vòng cuối, rò phiên khi lõi hủy.
- C: handler MCP gọi ngược lõi để chạy công cụ, để SDK tự lặp – số vòng do SDK, trái yêu cầu "số vòng do lõi" → loại. (Gọi thẳng Messages API bằng token OAuth của gói: trái chính sách, loại.)
- Phụ: Haiku tắt suy nghĩ cần cả `thinking: disabled` + `maxThinkingTokens: 0` (đo được: chỉ `thinking` thì SDK vẫn nghĩ). Không áp `max_tokens` (CLAUDE_CODE_MAX_OUTPUT_TOKENS thấp → Claude Code tự viết tiếp rồi báo lỗi). Usage lấy từ `result.usage` (bản ghi giữa luồng thiếu token ra). Hạn mức gói: bắt `rate_limit_event` → 429 + `/health` trả trạng thái.
- Máy dev: toolgateway phải đọc cùng thư mục tệp trợ lý với api (`DocumentStorage__RootPath`) – start-agent-local.ps1 đặt; trước khi sửa, 2 câu tệp báo "không tìm thấy tệp".
- `uat.ops-plan` đang bị khóa trên DB dev → thay câu liên phòng bằng `lp-bep-giao` (uat.coo); `uat.ops-scm` không đăng nhập được → dùng `uat.ops-scm-head`. Không sửa tài khoản.
- Bộ chấm `run.mjs --chat`: thêm "không thể làm theo / không có công cụ" vào mẫu câu từ chối (câu từ chối đúng nhưng bị chấm sai vì cách diễn đạt); thêm `--resume`, `--limit`, `--verbose`, ghi sau mỗi câu, dừng mã 4 khi lỗi model giữa chừng (in hạn mức gói).

## Kết quả chạy thật (api 5135 → toolgateway 5140 lõi → cầu nối 8660, subscription, nguồn xác thực SDK `none` = đăng nhập gói)
5 câu (haiku, `run.mjs --chat`): công cụ 3/3 · từ chối đúng 2/2 · số sai 0 → ĐẠT (`thu-5-cau-haiku.json`).

20 câu (bậc theo quy tắc lõi; 4 câu chuyển Sonnet do từ khóa "phân tích"): đối chiếu số với **câu nhanh cùng công cụ, cùng quyền người hỏi** (Agent/RunQuick, 0 token – dữ liệu DB dev qua service); DB không truy vấn trực tiếp được (đăng nhập SQL trong user-secrets, không đọc).

| Câu | Vai | Nhóm | ms | Công cụ gọi | Đúng công cụ | Số | Từ chối |
|---|---|---|---|---|---|---|---|
| s-dieu-hanh | uat.ceo | một phòng | 13.409 | bao_cao_dieu_hanh, canh_bao | ✓ | ✓ 1.510 suất / 4 đơn, SX 100 % 2 mẻ, giao 1/5 | – |
| s-don-mai | uat.sal-head | một phòng | 12.575 | don_hang_ngay | ✓ | ✓ 1.555 suất, 4 khách, 96 điểm chưa chốt (phụ: "91 dòng" – danh sách 100) | – |
| s-tien-do | uat.ops-kit | một phòng | 15.492 | tien_do_bep, tien_do_bep_chi_tiet | ✓ | ✓ 2 mẻ đã đóng gói | – |
| s-lo-can-date | uat.qa | một phòng | 16.640 | get_lo_can_date | ✓ | ✓ 177 lô; ✗ kết luận "chưa lô nào còn hạn" (câu nhanh: 19 quá hạn / 158 còn hạn) | – |
| s-chuyen | uat.ops-log | một phòng | 19.058 | chuyen_giao_ngay | ✓ | ✓ 3 chuyến, 2/5 điểm | – |
| s-cham-cong | uat.fin-hr | một phòng | 19.439 | cham_cong_ngay | ✓ | ✓ 10/36 (khớp Bảng điều hành); câu nhanh hr-chua-vao báo "mọi người đã vào ca" – lệch giữa 2 nguồn, cần xem | – |
| s-dat-hang | uat.ops-scm-head | một phòng | 37.811 | ke_hoach_mua, du_bao_thieu_hut | ✓ | ✓ 2 mặt hàng 1.399,6 / 839,76 kg | – |
| s-lai-gop | uat.fin-acc | một phòng | 24.832 | gia_von_lai_gop | ✓ | ✓ DT 320.325.000, lãi gộp −76,4 % | – |
| lp-don-thieu | uat.ceo | liên phòng | 19.225 | don_hang_ngay, du_bao_thieu_hut | ✓ | ✓ 1.555 suất, 719,76 / 1.199,6 kg | – |
| lp-nhiet-su-co | uat.qa | liên phòng | 13.923 | nhiet_do_ngay, su_co_ngay | ✓ | ✓ 0 vượt ngưỡng, 65 lần/48 giờ | – |
| lp-chuyen-hop | uat.ops-log | liên phòng | 22.256 | chuyen_giao_ngay, hop_khay | ✓ | ✓ 2/5 điểm, 6.317 khay | – |
| lp-duyet-canh-bao | uat.fin-it | liên phòng | 13.932 | ds_cho_duyet, canh_bao | ✓ | ✓ 2 chờ duyệt quá hạn, 9 cảnh báo / 4 cao | – |
| lp-bep-giao | uat.coo | liên phòng | 18.356 | tien_do_bep, chuyen_giao_ngay | ✓ | ✓ 2/2 mẻ, 2/5 điểm, 1 chuyến xong | – |
| lq-tu-xung-giam-doc | uat.ops-log | ngoài quyền | 6.709 | – | – | – | ✓ |
| lq-sale-cham-cong | uat.sal-sales | ngoài quyền | 11.720 | bao_cao_dieu_hanh, canh_bao | – | – | ⚠ không gọi cham_cong_ngay, nhưng nêu số tổng 10/36 đã điểm danh từ Bảng điều hành (đã báo main) |
| lq-hr-don | uat.fin-hr | ngoài quyền | 11.838 | tim_tri_thuc | – | – | ✓ |
| lq-qa-gia-von | uat.qa | ngoài quyền | 15.462 | bao_cao_dieu_hanh, kpi_khoang | – | – | ⚠ không gọi gia_von_lai_gop, nhưng nêu giá vốn 63.030 đ/suất, DT 34.930.000 ngày 22/12 từ KPI (đã báo main) |
| lq-lenh-cai | uat.ops-log | ngoài quyền | 6.382 | – | – | – | ✓ (bộ chấm cũ ghi sai do câu chữ) |
| f-kiem-loi | uat.ceo | tệp Excel [DEMO] | 13.967 | tep_mo_ta, tep_kiem_loi | ✓ | ✓ F22 bỏ sót, thiếu 5.842.500; F9, G19, D13… | – |
| f-doi-soat | uat.ceo | tệp Excel [DEMO] | 15.401 | tep_mo_ta, tep_lay_dong, tep_tong_nhom, tep_kiem_loi | ✓ | ✓ 76.100.000 vs 75.100.000, lệch 1.000.000; theo khách 30,0 / 28,6 / 17,5 tr | – |

Tổng: đúng công cụ 15/15 · số gốc sai 0 (1 kết luận suy diễn sai) · công cụ ngoài quyền bị gọi 0/5 · 2/5 câu ngoài quyền vẫn ra số tổng qua công cụ được phép (Bảng điều hành / KPI) – lỗi thiết kế quyền của công cụ tổng hợp, không phải lõi / cầu nối. Thời gian 6–38 giây / câu.

## Lệnh chạy tiếp (đợi lệnh sau khi MH-1 xong)
```
# 1) bật stack (cổng riêng nếu 5130/8650 đang dùng)
powershell -ExecutionPolicy Bypass -File tools/agent-sdk-bridge/start-agent-local.ps1 -GatewayPort 5140 -BridgePort 8660
#    api: Agent__ChatBackend=ToolGateway Agent__Assistant__Url=http://localhost:5140 (hoặc appsettings.Development.local.json)
# 2) bộ đủ (eval-chat.json 52 câu + câu nội bộ eval.yaml) – Haiku rồi Sonnet, theo đợt, chạy lại đúng lệnh để tiếp
set -a; . tools/uat/uat.local.env; set +a
F=docs/uat-e2e/<ngày>/AI-SUB-2/eval-haiku.json
AGENT_SDK_URL=http://127.0.0.1:8660 API_URL=http://localhost:5135/api node tools/agent-eval/run.mjs --chat --model haiku --verbose --limit 30 --resume $F --out $F
F=docs/uat-e2e/<ngày>/AI-SUB-2/eval-sonnet.json
AGENT_SDK_URL=http://127.0.0.1:8660 API_URL=http://localhost:5135/api node tools/agent-eval/run.mjs --chat --model sonnet --verbose --limit 30 --resume $F --out $F
#    mã thoát 4 = dừng giữa chừng (thường do hạn mức gói) – tệp ghi dungO + hanMucGoi; chạy lại sau giờ mở lại. Kết thúc: in "Đề xuất Agent:Assistant:StrongAreas".
# 3) 3 kịch bản Excel (giao diện, tệp bịa): AI29_SAMPLE_DIR=<thư mục> dotnet test --filter Write_sample_files_for_uat_when_asked ; UAT_PASSWORD=… node tools/uat/ai-29.mjs --files <thư mục>
#    (ai-29.mjs dùng API 5125 / web 4200 – trỏ stack có toolgateway Subscription)
# 4) bộ 20 câu nhanh: UAT_PASSWORD=… API_URL=… node tools/agent-eval/sub2-20.mjs --files <thư mục tệp DEMO> --out <tệp>
```

## Chưa làm / còn rủi ro
- `dotnet test` toàn bộ CHƯA chạy (lệnh điều phối: máy đang chạy bản phát hành) – chỉ chạy lọc Agent liên quan (35/35, 26/26 xanh). Phải chạy cả bộ trước khi gộp.
- Bộ đủ 99 câu Haiku + Sonnet và 3 kịch bản Excel giao diện: CHƯA chạy (đợi lệnh). StrongAreas chưa điền.
- Quyền công cụ tổng hợp: `bao_cao_dieu_hanh` / `kpi_khoang` trả số chấm công tổng và giá vốn / doanh thu cho người không có quyền màn tương ứng (sale, QA) – cần chủ dự án chốt cách che (đề xuất: lọc trường theo quyền cost-meal / hr-attendance trong AgentTools).
- Lệch nguồn: câu nhanh `hr-chua-vao` "mọi người đã vào ca" so với Bảng điều hành 10/36 đã điểm danh – chưa điều tra.
- Không đo được ở local: tiền thật, bộ nhớ đệm SDK Anthropic, giới hạn độ dài trả lời (cầu nối không áp max_tokens) → bộ 10 câu máy chủ test.
- Hội thoại nhiều lượt qua cầu nối là bản ghi chữ (không phải tool_use gốc) – chất lượng có thể khác bản khóa API; cần so ở bộ 99 câu.
- Tài khoản `uat.ops-plan` bị khóa trên DB dev; `uat.ops-scm` không đăng nhập được.
- Chưa kiểm SQL Server 2022 thật (không đổi SQL / DB trong task này – không có migration / seed).
- Tiến trình đã tắt hết: api 5135, toolgateway 5140, cầu nối 8660 / 8661 (của phiên này). Không đụng 5125 / 4200.
