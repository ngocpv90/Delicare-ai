# Khóa cấu hình (CONFIG_KEYS)

> Sinh tự động bởi `node tools/config-keys.mjs` từ `AppDelicare.Model/Option/*.cs` (UI-6.47, D-125 d) – **đừng sửa tay**; thêm / đổi khóa thì sửa lớp cấu hình rồi chạy lại.
>
> - Khóa = đường dẫn trong `appsettings.json` (vd `BusinessRules:Hr:AutoMarkAbsentTime`); biến môi trường thay `:` bằng `__`.
> - Khóa **không ghi** trong appsettings / môi trường → dùng **mặc định** ở cột dưới; khi API khởi động, log cảnh báo một dòng liệt kê các khóa `BusinessRules` đang dùng mặc định (`ConfigDefaultsCheck`) – không làm sập.
> - Lịch job: `Jobs:<Mã job>` (`Enabled`, `At` "HH:mm" giờ VN) – xem màn **Job tự động** (`adm-job`).
> - Bí mật (chuỗi kết nối, token bot, khóa API) **không** ghi ở đây – xem `docs/claude/SECRETS_TODO.md`.

Tổng: **485 khóa** trong 18 section.

## Cờ "đường lùi" của đợt UI-6 – bỏ cờ sau UAT (UI-6.49 (4), D-127 d)

Mọi cờ dưới đây **mặc định = hành vi mới** ở mọi bản appsettings (dev, Staging, Production, Docker không ghi đè – test `FallbackFlagsUi649Tests` khóa lại). Đặt giá trị ở cột "Hành vi cũ" chỉ khi cần lùi tạm trong UAT; **bỏ cờ sau UAT** (xóa thuộc tính + nhánh code cũ).

| Khóa | Mặc định (mới) | Hành vi cũ | Task | Việc sau UAT |
|---|---|---|---|---|
| `BusinessRules:Hr:SwapConsentRequired` | true | false | UI-6.39 | Bỏ cờ sau UAT |
| `BusinessRules:Hr:AutoMarkAbsent` | true | false | UI-6.38 | Bỏ cờ sau UAT |
| `BusinessRules:PurchaseAutoCreatePoOnApprove` | false | true | UI-6.18 | Bỏ cờ sau UAT |
| `BusinessRules:PurchaseOrderAutoApproveFromApprovedRequest` | false | true | UI-6.18 | Bỏ cờ sau UAT |
| `BusinessRules:ProductionAutoCloseOrder` | true | false | UI-6.24 | Bỏ cờ sau UAT |
| `BusinessRules:ProductionAutoRecordOverProduction` | true | false | UI-6.49 | Bỏ cờ sau UAT |
| `BusinessRules:PackingManualCreate` | false | true | UI-6.34 | Bỏ cờ sau UAT |
| `BusinessRules:DeliveryAutoPlanAfterLock` | true | false | UI-6.34 | Bỏ cờ sau UAT |
| `BusinessRules:PackagingManualOutIn` | false | true | UI-6.35 | Bỏ cờ sau UAT |
| `BusinessRules:EmployeeStatusViaUpdate` | false | true | UI-6.36 | Bỏ cờ sau UAT |

## Agent

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `Agent:Enabled` | bool | true | Tắt hết agent (ToolGateway trả 503) – nghiệp vụ lõi vẫn chạy đúng giờ. | – |
| `Agent:ReadOnly` | bool | – | Chặn mọi công cụ ghi propose_* (chỉ đọc). | – |
| `Agent:RateLimitPerMinute` | int | 60 | Số lời gọi tối đa / phút / agent (vượt → 429). 0 = không giới hạn. | – |
| `Agent:MaxRows` | int | 50 | Số dòng tối đa một công cụ đọc trả về (AI-3). | – |
| `Agent:AskingBotCode` | string? | – | Mã bot Telegram nơi người hỏi liên kết (tra X-On-Behalf-Of); trống = mọi kênh Telegram. | – |
| `Agent:ProposalTtlMinutes` | int | 15 | AI-9: hạn xác nhận đề xuất ghi của agent (phút) – quá hạn đề xuất bị hủy, agent đề xuất lại. | – |
| `Agent:HermesWebhookUrl` | string? | – | AI-4: webhook API server Hermes nhận sự kiện gấp; trống = tắt. | – |
| `Agent:WebhookTimeoutSeconds` | int | 3 | Thời hạn chờ webhook Hermes (giây) – quá hạn thì bỏ qua, nghiệp vụ vẫn chạy. | – |
| `Agent:SchedulesFile` | string | "app-delicare-agents/schedules.json" | AI-6: tệp lịch chạy agent (một nguồn cho màn Lịch chạy + cron Hermes); tương đối = tìm từ ContentRoot lên 5 cấp (Docker: gắn thư mục app-delicare-agents). | – |
| `Agent:MonthlyBudget` | decimal? | – | AI-13 (D-133 PROPOSED – anh điền): ngân sách chi phí AI / tháng (VND); trống / 0 = không cảnh báo ngân sách. | D-133 |
| `Agent:UsdToVnd` | decimal | 25500m | AI-13: tỷ giá quy đổi chi phí Hermes báo bằng USD sang VND. | – |
| `Agent:CostAlertPct` | decimal | 80m | AI-13: ngưỡng % ngân sách tháng gửi cảnh báo CEO / FIN-IT (một lần / tháng; tới 100% gửi thêm một lần). | – |
| `Agent:HermesApiUrl` | string? | – | AI-14: API server Hermes kiểu OpenAI cho chat trên web, gồm /v1 (vd http://hermes-vivi:8642/v1); trống = chat tắt, màn báo tiếng Việt. | – |
| `Agent:HermesApiUrlByAgent` | Dictionary<string, string> | new(StringComparer.OrdinalIgnoreCase) | AI-15: agent ở container Hermes khác → URL riêng theo mã (vd KITCHEN → http://hermes-van-hanh:8642/v1). Không có mục → HermesApiUrl. | – |
| `Agent:HermesApiKeyEnv` | string | "HERMES_API_KEY" | AI-14: TÊN biến môi trường giữ khóa gọi API Hermes (không ghi khóa ở đây). | – |
| `Agent:ChatTimeoutSeconds` | int | 60 | AI-14: thời gian chờ Hermes trả lời 1 câu chat (giây). | – |
| `Agent:BriefingAiComment` | bool | – | AI-25.4 (D-143): thêm 2–3 dòng nhận xét AI (Vivi) cuối bản tin dựng bằng mẫu – mặc định false (bản tin 0 token). | D-143 |
| `Agent:TemplateBriefings` | bool | true | AI-25.4: bật bản tin dựng bằng mẫu (ban-tin.yaml – 5 job Briefing*) thay bản tin bot cũ MorningBrief / DailyReport / KnowledgeBrief*; false = quay về bản tin cũ. | – |
| `Agent:EventAiAnalysis` | bool | – | AI-25.5 (D-143): cảnh báo mức cao do AgentEventPump gửi (mỗi 5′) thêm 2–3 dòng nhận xét AI (Vivi) – mặc định false (0 token). | D-143 |
| `Agent:EventPumpMinutes` | int | 5 | AI-25.5: chu kỳ AgentEventPump trong AppDelicare.Job (phút, 1–60). | – |
| `Agent:BudgetHardStopPct` | decimal | 100m | AI-25.7 (D-151 a): tổng chi phí tháng ≥ % này của ngân sách (Agent:MonthlyBudget hoặc mức đã nâng ở tab Sử dụng &amp; chi phí) → ToolGateway + Agent/Chat từ chối chat AI; Hỏi nhanh, bản tin mẫu, Job vẫn chạy. 0 = khôn… | D-151 |
| `Agent:Pricing` | Dictionary<string, AgentModelPrice> | new(StringComparer.OrdinalIgnoreCase) | AI-25.7 (D-151 b): đơn giá theo mô hình (USD / 1 triệu token) – Hermes báo token → chi phí = token × đơn giá (khóa so khớp đúng tên hoặc tiền tố tên mô hình); mô hình không có trong bảng → dùng chi_phi Hermes báo. | D-151 |
| `Agent:ChatModel` | string | "claude-sonnet-5-5" | AI-25.7 (D-151 d): mô hình cho chat (web + bot Trợ lý) – gửi Hermes header X-Delicare-Model; Hermes đặt model.default theo HERMES_MODEL_DEFAULT. | D-151 |
| `Agent:ScheduleModel` | string | "claude-haiku-5-5" | AI-25.7 (D-151 d): mô hình mặc định cho việc theo lịch mode: ai (cron Hermes – gen-cron.mjs ghim --model; mục lịch có "model" riêng thì theo mục). | D-151 |
| `Agent:ModelAccess` | string | AgentModelAccess.ApiKey | AI-SUB-2: cách toolgateway gọi model cho lõi trợ lý (KHÔNG đổi nơi trả lời) – ApiKey (mặc định, mọi máy chủ test / production: SDK Anthropic + ANTHROPIC_API_KEY) hoặc Subscription (CHỈ máy dev: cầu nối Claude Agent SD… | – |
| `Agent:ChatBackend` | string | AgentChatBackend.ToolGateway | AI-28.11 (D-214): nơi trả lời câu hỏi AI trên web / bản tin / cảnh báo: ToolGateway (lõi trợ lý mới – Agent:Assistant:Url/v1) · Hermes (cũ – HermesApiUrl / HermesApiUrlByAgent) · Off (chỉ câu nhanh, 0 token). Giá trị … | D-214 |
| `Agent:LocalSdkUrl` | string | "http://127.0.0.1:8650/v1" | AI-SUB-2: địa chỉ cầu nối Agent SDK trên máy (tools/agent-sdk-bridge, gồm /v1) – toolgateway gọi {LocalSdkUrl}/model-turn (1 lượt model) khi ModelAccess = Subscription. | – |
| `Agent:RouteAgents` | Dictionary<string, string> | new(StringComparer.OrdinalIgnoreCase) | AI-26 (D-153 e): tiền tố mã màn → agent khung trợ lý nổi chọn sẵn (khớp tiền tố dài nhất; không khớp → VIVI – Trợ lý điều hành). | D-153 |
| `Agent:MonitorSlowSeconds` | double | 8 | AI-26 (D-153 c): phản hồi trung bình (giây) quá ngưỡng này → bảng giám sát báo agent "Chậm". | D-153 |
| `Agent:AlertErrorCount` | int | 3 | AI-26 (D-153 h): số lượt lỗi của 1 agent trong → bot báo FIN-IT; 0 = tắt cảnh báo lỗi. | D-153 |
| `Agent:AlertErrorWindowMinutes` | int | 60 | – | – |
| `Agent:AlertSlowSeconds` | double | 15 | AI-26 (D-153 h): phản hồi trung bình &gt; số giây này trong (≥ lượt) → bot báo FIN-IT; 0 = tắt. | D-153 |
| `Agent:AlertSlowWindowMinutes` | int | 30 | – | – |
| `Agent:AlertSlowMinTurns` | int | 3 | – | – |
| `Agent:WebBaseUrl` | string? | – | AI-26: địa chỉ web (vd https://erp.delicare.vn) – cảnh báo bot kèm nút mở khung chi tiết agent; trống = không có nút. | – |
| `Agent:Assistant:DefaultModel` | string | "claude-haiku-5-5" | Model mặc định cho tra cứu (D-214 g: Haiku trước). | D-214 |
| `Agent:Assistant:StrongModel` | string | "claude-sonnet-5-5" | Model bậc trên (phân tích, nhiều nguồn, lệnh ghi; Haiku xin chuyển) – AI-28.5. | – |
| `Agent:Assistant:TopModel` | string | "claude-opus-5-5" | AI-28.5 (D-214 g): model cao nhất – CHỈ khi người có quyền Sửa mục Trợ lý chọn "Phân tích sâu nhất". | D-214 |
| `Agent:Assistant:EscalateAfterToolRounds` | int | 3 | AI-28.5: model mặc định đã gọi công cụ đủ số vòng này mà chưa xong → chuyển model bậc trên (giữ kết quả công cụ đã có). | – |
| `Agent:Assistant:StrongAreas` | List<string> | [] | AI-28.5: mảng việc dùng thẳng model bậc trên (Haiku chưa đạt nghiệm thu AI-28.10) – mã agent, vd ["PLAN","ACC"]. | – |
| `Agent:Assistant:StrongKeywords` | List<string> | ["phan tich", "so sanh", "danh gia", "nguyen nhan", "xu h… | AI-28.5: cụm từ (viết không dấu, chữ thường) trong câu hỏi → vào thẳng model bậc trên (phân tích, so sánh nhiều nguồn). Không thêm lượt AI để phân loại. | – |
| `Agent:Assistant:StrongEffort` | string | "medium" | AI-28.5: mức suy nghĩ của model bậc trên / cao nhất (low · medium · high); trống = mặc định của model. | – |
| `Agent:Assistant:MaxRounds` | int | 6 | Trần số vòng gọi model trong 1 câu hỏi (mỗi vòng có thể gọi nhiều công cụ). Hết vòng → buộc trả lời bằng dữ liệu đã có. | – |
| `Agent:Assistant:MaxOutputTokens` | int | 1500 | Trần token ra mỗi lần gọi model. | – |
| `Agent:Assistant:TimeoutSeconds` | int | 60 | Tổng thời gian chờ 1 câu hỏi (giây, 5–300). | – |
| `Agent:Assistant:MaxConcurrent` | int | 8 | Số câu hỏi chạy cùng lúc – toàn hệ thống / mỗi người. | – |
| `Agent:Assistant:MaxConcurrentPerUser` | int | 2 | – | – |
| `Agent:Assistant:ToolResultMaxChars` | int | 12000 | Trần ký tự 1 kết quả công cụ gửi model – quá thì bớt dòng của danh sách (giữ JSON hợp lệ) kèm "còn N dòng". | – |
| `Agent:Assistant:HistoryTurns` | int | 20 | Số lượt lịch sử tối đa nhận từ api (mỗi lượt user / assistant). | – |
| `Agent:Assistant:MaxRetries` | int | 2 | Số lần SDK tự thử lại khi Claude quá tải / lỗi mạng. | – |
| `Agent:Assistant:ApiKeyEnv` | string | "ANTHROPIC_API_KEY" | TÊN biến môi trường giữ khóa Claude (chỉ toolgateway). | – |
| `Agent:Assistant:ChatKeyEnv` | string | "HERMES_API_KEY" | TÊN biến môi trường giữ Bearer nội bộ api → toolgateway; trống / không đặt = không đòi Bearer (vé người hỏi vẫn bắt buộc). | – |
| `Agent:Assistant:MidSystemMessages` | bool | true | AI-28.4: chỉ dẫn mảng việc nạp giữa cuộc bằng tin hệ thống (Haiku 5.5 / Sonnet 5.5 hỗ trợ). false = gắn chữ sau kết quả công cụ (model cũ không nhận tin hệ thống giữa cuộc). | – |
| `Agent:Assistant:MaxScreenAreas` | int | 2 | AI-28.4: số mảng việc tối đa nạp sẵn theo màn đang mở. | – |
| `Agent:Assistant:Url` | string | string.Empty | AI-28.7: địa chỉ toolgateway cho việc nền AI của AppDelicare.Job (vd http://toolgateway:8080); trống = 4 việc AI theo lịch bỏ qua, ghi nhật ký. | – |
| `Agent:Assistant:JobTimeoutSeconds` | int | 300 | AI-28.7: thời gian chờ 1 việc nền AI (giây, 30–900) – dài hơn câu hỏi trên web vì việc nền đọc nhiều tài liệu. | – |
| `Agent:Quota:WarnPct` | decimal | 80m | Đã dùng ≥ % này của hạn mức (người hoặc phòng ban) → báo người hỏi 1 lần / tháng. | – |
| `Agent:Quota:HardBlock` | bool | – | true = ≥ 100 % hạn mức thì chặn hẳn câu hỏi AI (câu hỏi nhanh vẫn dùng được). Mặc định false: ≥ 100 % chỉ còn model mặc định (Haiku) + câu hỏi nhanh. | – |
| `Agent:Quota:FirstMonthWarnOnly` | bool | true | Tháng đầu tiên có hạn mức chỉ cảnh báo (không hạ model, không chặn) – để quen số liệu. | – |
| `Agent:Files:MaxFileSizeMb` | int | 20 | Dung lượng tối đa 1 tệp (MB) – D-216 a: 20 MB. | D-216 |
| `Agent:Files:RetentionDays` | int | 7 | Tự xóa tệp (cả bản đánh dấu) sau số ngày này – D-216 i: 7 ngày (job AssistantFilePurge). | D-216 |
| `Agent:Files:MaxUnzippedMb` | int | 200 | Chặn tệp nén bất thường: tổng dung lượng sau giải nén tối đa (MB). | – |
| `Agent:Files:MaxCompressionRatio` | int | 200 | Tỷ lệ nén tối đa của 1 phần trong tệp .xlsx (bom nén có tỷ lệ hàng nghìn lần). | – |
| `Agent:Files:MaxSheets` | int | 30 | Số sheet tối đa đọc. | – |
| `Agent:Files:MaxCells` | int | 1_000_000 | Số ô có dữ liệu tối đa đọc (mọi sheet cộng lại). | – |
| `Agent:Files:MaxFilesPerUser` | int | 20 | Số tệp tối đa mỗi người đang giữ (tệp cũ nhất tự xóa khi vượt). | – |
| `Agent:Files:MaxRowsToModel` | int | 40 | Số dòng tối đa 1 công cụ tep_* trả về cho model (còn lại báo "còn N dòng"). | – |
| `Agent:Files:PurgeHours` | int | 6 | Job dọn tệp quá hạn chạy mỗi N giờ (AppDelicare.Job – AssistantFilePurgeHost). | – |

## BusinessRules

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `BusinessRules:TimeZone` | string | "Asia/Ho_Chi_Minh" | – | – |
| `BusinessRules:Hr:CheckInEarlyMinutes` | int | 120 | Được vào ca sớm nhất bao nhiêu phút trước giờ bắt đầu ca. | – |
| `BusinessRules:Hr:CheckInLateMinutes` | int | 0 | Sau giờ kết thúc ca bao nhiêu phút vẫn còn vào ca được (đi muộn rất nhiều); quá → không tìm thấy ca. | – |
| `BusinessRules:Hr:LateGraceMinutes` | int | 5 | Đi muộn quá N phút mới ghi "Đi muộn". | – |
| `BusinessRules:Hr:EarlyLeaveGraceMinutes` | int | 5 | Về sớm hơn giờ kết thúc ca quá N phút mới ghi "Về sớm". | – |
| `BusinessRules:Hr:RejectOutsideRadius` | bool | – | true = chấm GPS ngoài bán kính bếp bị chặn (không ghi); false = vẫn ghi với IsValid = false + cảnh báo (HR xem lại trên bảng công). | – |
| `BusinessRules:Hr:RequireCheckPhoto` | bool | – | ATT-PHOTO-1 (anh chốt 21/12/2026): true = tự chấm công bằng vị trí trên web / ứng dụng phải kèm ảnh chụp tại chỗ (chống giả vị trí, chấm hộ). Áp cả kênh bot (ATT-PHOTO-2 – bot không gửi được ảnh nên không tự chấm được… | – |
| `BusinessRules:Hr:DefaultRadiusMeters` | decimal | 150m | Bán kính mặc định (m) khi trạm bếp có tọa độ nhưng chưa nhập RadiusMeters. | – |
| `BusinessRules:Hr:AttendanceQrKey` | string? | – | ATT-QR-1 (D-158 b): khóa ký mã QR chấm công (HMAC) – CHỈ đặt bằng biến môi trường BusinessRules__Hr__AttendanceQrKey / user-secrets, không ghi vào appsettings; trống → suy ra từ Jwt:SigningKey. Đổi khóa = mọi tờ QR đa… | D-158 |
| `BusinessRules:Hr:AttendanceQrBaseUrl` | string? | – | ATT-QR-1: địa chỉ web in trong QR (&lt;địa chỉ&gt;/cc/&lt;mã&gt;); trống → địa chỉ trang người in đang mở. | – |
| `BusinessRules:Hr:BulkAssignMaxDays` | int | 31 | Phân ca hàng loạt tối đa N ngày / lần. | – |
| `BusinessRules:Hr:TimesheetMaxDays` | int | 62 | Bảng công tối đa N ngày / lần. | – |
| `BusinessRules:Hr:LeaveMaxBackdateDays` | int | 7 | Đơn nghỉ được lập lùi tối đa N ngày (nghỉ ốm đột xuất). | – |
| `BusinessRules:Hr:LeaveMaxDays` | int | 30 | Một đơn nghỉ tối đa N ngày. | – |
| `BusinessRules:Hr:GridDays` | int | 7 | Lưới ca: số ngày mặc định (spec: 7). | – |
| `BusinessRules:Hr:MaxShiftsPerWeek` | int | 6 | UI-6.37 (D-118 d): cảnh báo khi một người có ≥ N ca / tuần (chỉ cảnh báo). | UI-6.37 |
| `BusinessRules:Hr:SupplementWindowHours` | int | 3 | UI-6.38 (D-119 d): bổ sung giờ – tối đa N giờ sau kết thúc ca, ca trong N ngày gần nhất. | UI-6.38 |
| `BusinessRules:Hr:SwapConsentRequired` | bool | true | UI-6.39 (D-120): đơn đổi / nhường ca cần người nhận đồng ý trước (hạn N giờ, quá → tự hủy). | UI-6.39 |
| `BusinessRules:Hr:SwapConsentHours` | int | 24 | – | – |
| `BusinessRules:Hr:AnnualLeaveDays` | int | 12 | UI-6.39: phép năm = N ngày / năm (loại nghỉ AnnualLeaveTypeCode); chỉ cảnh báo khi vượt (AnnualLeaveBlockOver = false). | UI-6.39 |
| `BusinessRules:Hr:AnnualLeaveTypeCode` | string | "ANNUAL" | – | – |
| `BusinessRules:Hr:AnnualLeaveBlockOver` | bool | – | – | – |
| `BusinessRules:Hr:SupplementMaxDays` | int | 3 | – | – |
| `BusinessRules:Hr:AutoMarkAbsent` | bool | true | UI-6.38 (D-119 f): tự chuyển Vắng hằng ngày (job MarkAbsent) – giờ chạy mặc định 23:30. | UI-6.38 |
| `BusinessRules:Hr:AutoMarkAbsentTime` | string | "23:30" | – | – |
| `BusinessRules:Hr:ShiftMinStaff` | Dictionary<string, Dictionary<string, int>> | [] | UI-6.37 (D-118 c): định biên { "mã đơn vị": { "mã ca": n, "T7:mã ca": n, "CN:mã ca": n } } – thiếu cấu hình → không tính thiếu. | UI-6.37 |
| `BusinessRules:Hr:ScheduleRemindDay` | int | 5 | UI-6.37 (D-118 f): nhắc lịch tuần sau – thứ (1 = Thứ 2 … 7 = CN; mặc định 5 = Thứ 6) và giờ. | UI-6.37 |
| `BusinessRules:Hr:ScheduleRemindTime` | string | "15:00" | – | – |
| `BusinessRules:Hr:LegacyEmployeeMatch` | bool | true | HR-ACC-1.3 (D-82 i): true = khi tài khoản chưa gắn nhân viên qua Person (Employee.PersonId), dùng tạm cách đoán cũ (liên kết bot → tên đăng nhập = mã NV → SĐT) và ghi nhật ký cảnh báo mỗi lần. Giữ 1 bản phát hành rồi … | HR-ACC-1.3 |
| `BusinessRules:Common:ExportMaxRows` | int | 10000 | Xuất Excel / CSV danh sách: tối đa N dòng / lần (nhiều hơn → cắt, kèm dòng ghi chú cuối file). | – |
| `BusinessRules:Common:PrintBatchMaxItems` | int | 100 | In hàng loạt: tối đa N phiếu / lần (spec 2.5: 100). | – |
| `BusinessRules:Common:PrintDefaultFormat` | string | "pdf" | BE2.7.1: mẫu in khi client không gửi format (pdf \| xlsx \| docx). Spec 2.5 = PDF → mặc định "pdf" (PROPOSED – D-56 k). | BE2.7 |
| `BusinessRules:Common:HistoryMaxItems` | int | 500 | Lịch sử bản ghi: tối đa N mục (mới nhất trước). | – |
| `BusinessRules:Charts:DefaultRangeDays` | int | 30 | Đối soát / hao hụt: không gửi from / to → N ngày gần nhất (tính cả hôm nay). | – |
| `BusinessRules:Charts:MaxRangeDays` | int | 366 | Đối soát / hao hụt: khoảng tối đa 1 lần gọi (ngày). | – |
| `BusinessRules:Charts:TemperatureDefaultHours` | int | 48 | Chuỗi nhiệt độ: không gửi from / to → N giờ gần nhất (spec 9.3: 48 giờ). | – |
| `BusinessRules:Charts:TemperatureMaxRangeDays` | int | 31 | Chuỗi nhiệt độ: khoảng tối đa 1 lần gọi (ngày). | – |
| `BusinessRules:Charts:TemperatureMaxPoints` | int | 2000 | Chuỗi nhiệt độ: quá N lần đo → gộp theo khoảng phút (trung bình, min / max, đạt khi mọi lần đo đạt). | – |
| `BusinessRules:Alerts:CacheSeconds` | int | 60 | Cache kết quả chuông theo (người, chi nhánh) – giây (D-57 h: FE hỏi định kỳ 60 giây). | D-57 |
| `BusinessRules:Alerts:TemperatureHours` | int | 48 | Nhiệt độ ngoài ngưỡng: tính các lần đo trong N giờ gần nhất (spec 12.1: 48 giờ). | – |
| `BusinessRules:Alerts:LotExpiryDays` | int | 2 | Lô Khả dụng còn tồn hết hạn trong N ngày tới (tính cả hôm nay; spec 12.1: 2 ngày). | – |
| `BusinessRules:Alerts:SearchMinLength` | int | 2 | Tìm kiếm toàn cục: số ký tự tối thiểu của từ khóa (spec: ≥ 2). | – |
| `BusinessRules:Alerts:SearchMaxLength` | int | 100 | Tìm kiếm toàn cục: độ dài tối đa của từ khóa. | – |
| `BusinessRules:Alerts:SearchMaxPerType` | int | 5 | Tìm kiếm toàn cục: tối đa N bản ghi mỗi loại (spec: 5). | – |
| `BusinessRules:Alerts:SearchMaxScreens` | int | 10 | Tìm kiếm toàn cục: tối đa N màn hình (chức năng) trả về. | – |
| `BusinessRules:Alerts:RelatedMaxItems` | int | 8 | Tab Liên quan: tối đa N dòng mỗi nhóm (spec: 8); count vẫn là tổng. | – |
| `BusinessRules:Kpi:OnTimeToleranceMinutes` | int | 15 | DEL_ONTIME: giao trễ tối đa N phút so với giờ giao dự kiến (DeliveryOrder.PlannedDeliveryTime) vẫn tính đúng giờ. | – |
| `BusinessRules:Kpi:DailyDefaultRangeDays` | int | 30 | KPI ngày: không gửi from / to → N ngày gần nhất (tính cả hôm nay). | – |
| `BusinessRules:Kpi:DailyMaxRangeDays` | int | 366 | KPI ngày: khoảng tối đa 1 lần gọi (ngày). | – |
| `BusinessRules:Kpi:MonthlyDefaultMonths` | int | 12 | KPI tháng: không gửi fromMonth / toMonth → N tháng gần nhất (tính cả tháng này). | – |
| `BusinessRules:Kpi:MonthlyMaxMonths` | int | 36 | KPI tháng: khoảng tối đa 1 lần gọi (tháng). | – |
| `BusinessRules:Dashboard:CacheSeconds` | int | 60 | Cache phần số liệu chung (không gồm cảnh báo theo người) theo (ngày, ca, chi nhánh) – giây (spec 12.1: 60 giây). 0 = không cache. | – |
| `BusinessRules:Dashboard:ChartDays` | int | 7 | Biểu đồ suất ăn: số ngày tính tới ngày chọn (spec 12.1: 7 ngày). | – |
| `BusinessRules:Dashboard:OrdersTake` | int | 6 | Khối "đơn hàng trong ngày": số đơn đầu tiên trả về (spec 12.1: 6). | – |
| `BusinessRules:Dashboard:JourneyMaxDocuments` | int | 20 | Hành trình đơn: tối đa N chứng từ mỗi chặng (tổng vẫn trả ở documentCount). | – |
| `BusinessRules:Retail:Enabled` | bool | true | GOLIVE-1.1 (D-194 gói 8): bật / tắt Bán lẻ giai đoạn này. Tắt (false) → trang khách lẻ hiện "Tạm ngừng nhận đơn" (RetailPortal/GetStatus), máy chủ từ chối gửi đơn / đăng ký / nhận đơn; chuông "Đơn khách lẻ mới" + job … | D-194 |
| `BusinessRules:Retail:PausedMessage` | string? | – | GOLIVE-1.1: lời báo trên trang khách lẻ khi tạm ngừng (trống → câu mặc định RetailMessage.PortalPaused). | – |
| `BusinessRules:Retail:OrderCutoffHour` | int | 20 | Giờ chốt: đặt trước giờ này → nhận sớm nhất ngày mai; sau → ngày kia. | – |
| `BusinessRules:Retail:MaxDaysAhead` | int | 14 | Đặt trước tối đa bao nhiêu ngày. | – |
| `BusinessRules:Retail:MaxLines` | int | 20 | – | – |
| `BusinessRules:Retail:MaxQuantityPerLine` | int | 999 | – | – |
| `BusinessRules:Retail:SubmitLimitPerPhone` | int | 3 | Chống spam đơn WEB: số đơn tối đa / SĐT / cửa sổ. | – |
| `BusinessRules:Retail:SubmitLimitPerIp` | int | 10 | Chống spam đơn WEB: số đơn tối đa / IP / cửa sổ. | – |
| `BusinessRules:Retail:TrackLimitPerIp` | int | 20 | Tra cứu đơn: số lần tối đa / IP / cửa sổ. | – |
| `BusinessRules:Retail:LimitWindowMinutes` | int | 60 | – | – |
| `BusinessRules:Retail:DuplicateRequestHours` | int | 24 | Gửi lại cùng ClientRequestId trong khoảng này → trả lại đơn cũ. | – |
| `BusinessRules:Retail:NotifyNewOrder` | bool | true | Báo đơn WEB mới qua bot cho người có quyền màn "Đơn khách lẻ". | – |
| `BusinessRules:Retail:SessionDays` | int | 30 | RETAIL-2: thời hạn phiên đăng nhập của khách lẻ (ngày). | – |
| `BusinessRules:Retail:PasswordMinLength` | int | 6 | – | – |
| `BusinessRules:Retail:LoginFailLimit` | int | 5 | RETAIL-2: đăng nhập sai bao nhiêu lần (theo SĐT) thì khóa tạm. | – |
| `BusinessRules:Retail:LoginLockMinutes` | int | 15 | – | – |
| `BusinessRules:Retail:RegisterLimitPerIp` | int | 5 | RETAIL-2: số tài khoản tạo tối đa / IP / cửa sổ LimitWindowMinutes. | – |
| `BusinessRules:Pl:RevenueChangePct` | decimal | 5m | Doanh thu đổi so tháng trước từ bao nhiêu % thì nêu (tăng / giảm). | – |
| `BusinessRules:Pl:CostGapPct` | decimal | 2m | Giá vốn tăng nhanh hơn doanh thu từ bao nhiêu điểm % thì cảnh báo. | – |
| `BusinessRules:Pl:ItemIncreasePct` | decimal | 20m | Khoản chi phí tăng từ bao nhiêu % so tháng trước thì vào danh sách "tăng mạnh nhất". | – |
| `BusinessRules:Pl:ItemMinAmount` | decimal | 10_000_000m | … và tăng ít nhất bao nhiêu đồng (bỏ khoản nhỏ). | – |
| `BusinessRules:Pl:MarginWarnPct` | decimal | 5m | Biên lợi nhuận trước thuế dưới bao nhiêu % doanh thu thì cảnh báo. | – |
| `BusinessRules:Pl:FoodCostWarnPct` | decimal | 55m | % NVL / doanh thu (lớp tạm tính) trên bao nhiêu thì cảnh báo. | – |
| `BusinessRules:Pl:UnclassifiedWarnPct` | decimal | 15m | RPT-1.5 đối chiếu: phần "khác / chưa phân loại" của 1 tài khoản (621, 627, 641, 642) từ bao nhiêu % số của tài khoản thì cảnh báo. | – |
| `BusinessRules:Pl:EstRevenueGapPct` | decimal | 5m | RPT-1.5 đối chiếu: doanh thu sổ AMIS lệch doanh thu Delicare (tạm tính) từ bao nhiêu % thì cảnh báo. | – |
| `BusinessRules:Prep:Mode` | string | Off | – | – |
| `BusinessRules:Prep:FullSince` | DateTime? | – | KHO-6 (D-192 a, e): ngày bắt đầu chạy FULL – chỉ lô mã thô cần sơ chế nhận TỪ ngày này là "Đang nhập – sơ chế"; lô nhận trước đó (chế độ OFF / MEASURE, đã vào kho thô) giữ là tồn thô xuất được – không chuyển ngược. Tr… | D-192 |
| `BusinessRules:Prep:KitchenReceiveWeigh` | bool | – | D-162 g: bếp xác nhận kg nhận (+ kg sau rã đông hàng đông lạnh) từ phiếu xuất cho mẻ – điểm cân D. | D-162 |
| `BusinessRules:Prep:ScanAfterPrep` | bool | – | KHO-FIX-2.8 (D-222 f): Cân sau sơ chế + Nhập kho có ô quét tem hàng nhận (rổ sơ chế có tem). Mặc định false – chọn tay là chính, không hiện ô quét, không nhắc tem. Bật khi kho dán tem lên rổ sơ chế; vẫn giữ chọn tay. … | D-222 |
| `BusinessRules:Prep:KitchenReceiveTolerancePercent` | decimal | 2m | SCB-2.4b: bếp cân lệch so với số Kho xuất quá % này → tô cam + báo Nhân viên kho (PROPOSED – BA/PO CONFIRM, mặc định 2). | – |
| `BusinessRules:Prep:KitchenReceiveAlertGroups` | string[] | ["OPS-WH"] | SCB-2.4b: nhóm nhận tin khi bếp cân lệch (mặc định Nhân viên kho). | – |
| `BusinessRules:Prep:DefaultHoldHoursPrepped` | int | 24 | Hạn giữ kho bảo quản mặc định (giờ) khi tạo mã PREPPED / COOKED mà nguyên liệu gốc chưa cài. | – |
| `BusinessRules:Prep:DefaultHoldHoursCooked` | int | 24 | – | – |
| `BusinessRules:Prep:OverdueHours` | int | 4 | KHO-2 (D-164 h): hàng "Đang sơ chế" (Kho đã giao bếp, chưa nhập lại) quá số giờ này → cảnh báo Nhân viên kho. | D-164 |
| `BusinessRules:Prep:MergeWindowHours` | decimal | 2m | KHO-3 (D-182 c): giao sơ chế ghép vào phiếu đang mở cùng nguyên liệu, chưa cân, giao trong vòng số giờ này. | D-182 |
| `BusinessRules:Prep:DefaultShelfHours` | int | 48 | KHO-3 (D-182 h): hạn dùng lô sau sơ chế khi mã sơ chế chưa cài ShelfLifeDays (giờ). | D-182 |
| `BusinessRules:Prep:UnsentAlertHours` | decimal | 2m | KHO-3 (D-182 c): hàng cần sơ chế để lại quá số giờ này chưa giao → cảnh báo "Nhận &gt; n giờ chưa giao sơ chế". | D-182 |
| `BusinessRules:Prep:CheckAlertGroups` | string[] | ["OPS-SCM-HEAD"] | KHO-3 (D-182 g): nhóm nhận tin khi phải cân kiểm sơ chế (mặc định Trưởng mua hàng &amp; kho); ngưỡng lệch / số ngày dùng Waste:AlertDeltaPct / AvgDays. | D-182 |
| `BusinessRules:Prep:NoHistoryMaxWastePercent` | decimal | 25m | PREP-2.1 (WH-E13-3, PROPOSED – BA/PO CONFIRM): nguyên liệu chưa có phiếu sơ chế trong Waste:AvgDays ngày và chưa cài hao hụt định mức → hao hụt &gt; % này phải cân kiểm. | – |
| `BusinessRules:Receiving:NearExpiryWarnDays` | int | 30 | XNK-1.5 (D-218 l): hạn dùng còn dưới số ngày này khi nhận → cảnh báo, không chặn (đã quá hạn → chặn cứng). Mặt hàng có hạn dùng ngắn hơn số này không cảnh báo. Mặc định 30. | D-218 |
| `BusinessRules:Receiving:SpotCheckCount` | int | 2 | D-186 c: số dòng hàng cân hệ thống chọn ngẫu nhiên "Cân thật" mỗi lần nhận (bắt buộc gõ số cân; ≤ số này dòng cân → tất cả). 0 = tắt. | D-186 |
| `BusinessRules:Receiving:WeighUnitCodes` | List<string> | ["kg", "g", "gam", "gram", "lang", "tan", "yen"] | D-186 a: mã đơn vị tính theo khối lượng (không phân biệt hoa thường) – dòng nhận theo các đơn vị này là hàng cân; nguyên liệu Cần sơ chế luôn là hàng cân; đơn vị trống → hàng cân. | D-186 |
| `BusinessRules:Receiving:SuspectSpotDiffPct` | decimal | 2m | D-186 d (PROPOSED – BA/PO CONFIRM): cảnh báo "nghi không cân" khi 7 ngày dòng Cân thật lệch TB ≥ % này … | D-186 |
| `BusinessRules:Receiving:SuspectConfirmPct` | decimal | 80m | … và người nhận "xác nhận theo đặt" ≥ % này dòng cân … | – |
| `BusinessRules:Receiving:SuspectMinSpot` | int | 3 | … với ít nhất ngần này dòng Cân thật. | – |
| `BusinessRules:Receiving:RoundingQuantity` | decimal | 0.001m | PREP-2.1 (WH-E11-1, PROPOSED – BA/PO CONFIRM): phần còn phải nhận của dòng đơn mua ≤ max(số này, RoundingPercent % số đặt) → coi như đã nhận đủ (số lẻ do quy đổi / làm tròn). | – |
| `BusinessRules:Receiving:RoundingPercent` | decimal | 0.1m | – | – |
| `BusinessRules:Receiving:ShortIncidentQuantity` | decimal | 0.1m | PREP-2.1 (QA-E14-3, PROPOSED): không lập sự cố NCC "Giao thiếu" khi phần thiếu ≤ số này (đơn vị của dòng) HOẶC ≤ ShortIncidentPercent % số còn phải nhận. | – |
| `BusinessRules:Receiving:ShortIncidentPercent` | decimal | 0.5m | – | – |
| `BusinessRules:Ui:UndoSeconds` | int | 10 | – | – |
| `BusinessRules:Qc:Mode` | string | PostReview | – | – |
| `BusinessRules:Qc:ReviewHours` | int | 2 | Hạn hậu kiểm = hết ca + số giờ này. | – |
| `BusinessRules:Qc:HoldDecideHours` | int | 2 | Tạm giữ khẩn cấp: COO quyết Thả / Đề xuất hủy trong số giờ này – quá hạn nhắc COO + CEO. | – |
| `BusinessRules:Qc:ReviewAlertGroups` | string[] | ["QA", "COO"] | Nhóm nhận nhắc quá hạn hậu kiểm. KHÔNG DÙNG (QA-1.2): nhắc hậu kiểm gửi theo quyền Sửa màn qc-review / Duyệt qc-hold, không theo tên nhóm (D-31). Giữ khóa để cấu hình cũ không lỗi. | D-31 |
| `BusinessRules:Qc:ReviewDays` | int | 7 | QA-1.2: bảng Hậu kiểm QA đọc bản ghi của số ngày gần nhất này (thấy cả việc quá hạn hôm trước). | – |
| `BusinessRules:Inventory:MinStockAlertGroups` | string[] | ["OPS-WH", "OPS-SCM-HEAD", "SAL-SALES", "SAL-HEAD"] | Mặc định (ROLE-2, D-202 l): Nhân viên kho, Quản lý kho + Nhân viên kinh doanh (mua hàng), TP kinh doanh (D-164 i). | D-202 |
| `BusinessRules:KitchenStore:Enabled` | bool | – | Bật: "Cấp cho mẻ" trừ dòng phiếu xuất Nháp của Kho (số Xuất kho đã trừ phần kho bảo quản cấp). Tắt: màn kho bảo quản vẫn dùng được, Kho xuất như cũ. | – |
| `BusinessRules:KitchenStore:SoonHours` | int | 4 | Còn ≤ số giờ này tới hạn giữ → "sắp hết hạn giữ" (vàng, Dùng trước). | – |
| `BusinessRules:KitchenStore:DefaultYieldRatio` | decimal | 1m | Hệ số chín mặc định (kg sau nấu ÷ kg sơ chế) khi nguyên liệu chưa có số cân (KitchenYieldLog) trong Waste:AvgDays ngày. | – |
| `BusinessRules:KitchenStore:AlertGroups` | string[] | ["OPS-WH", "OPS-KIT"] | SCB-2.2 (D-164 d): nhóm nhận tin "lô quá hạn giữ ở kho bảo quản" (job KitchenHoldAlert) – mặc định Nhân viên kho (gồm kho bảo quản – ROLE-2) + Nhân viên bếp (Bếp trưởng nhận qua nhóm nhân viên). | D-164 |
| `BusinessRules:Leftover:Enabled` | bool | – | – | – |
| `BusinessRules:Purchase:WeeklyOrder` | bool | – | D-161 f: bật đơn mua tuần (job hằng ngày chỉ tạo đơn phát sinh). | D-161 |
| `BusinessRules:Purchase:WeeklyCutoff` | string | "Saturday 17:00" | Giờ chốt đơn tuần: "&lt;thứ&gt; HH:mm" – mặc định Thứ 7 17:00. | – |
| `BusinessRules:Purchase:MonthlyQuoteReminderDay` | int | 25 | D-161 g: nhắc báo giá tháng trước ngày này của tháng. | D-161 |
| `BusinessRules:Waste:AlertDeltaPct` | decimal | 5m | D-161 i: cảnh báo khi hao hụt lệch TB &gt; số điểm % này (chưa đủ mẫu / chưa có chuẩn). | D-161 |
| `BusinessRules:Waste:AvgDays` | int | 30 | D-161 b: số ngày lấy trung bình hao hụt đo. | D-161 |
| `BusinessRules:Waste:ControlDaysPerWeek` | int | 1 | D-162 b: số ngày / tuần đo đối chứng cho nguyên liệu ≥ 2 NCC. | D-162 |
| `BusinessRules:Waste:AlertK` | decimal | 3m | D-162 d: dải bình thường = trung vị ± K × độ lệch tuyệt đối trung vị. | D-162 |
| `BusinessRules:Waste:MinSamples` | int | 8 | D-162 d: số phiếu tối thiểu để dùng dải theo dao động. | D-162 |
| `BusinessRules:Waste:FewSamplesPerMonth` | int | 3 | D-162 c: dưới số phiếu / tháng này → cảnh báo "ít mẫu" khi so NCC. | D-162 |
| `BusinessRules:Waste:StandardDays` | int | 60 | SCB-4.2 (D-162 d): số ngày lấy mẫu để đề xuất chuẩn / tính dải theo dao động. | D-162 |
| `BusinessRules:Waste:MinBandPct` | decimal | 1m | SCB-4.2: dải tối thiểu ± điểm % quanh chuẩn khi độ lệch trung vị quá nhỏ (PROPOSED – BA/PO CONFIRM). | – |
| `BusinessRules:Waste:AlertGroups` | string[] | ["OPS-SCM-HEAD", "SAL-HEAD", "OPS-KIT"] | SCB-4.2: nhóm nhận cảnh báo hao hụt ngoài dải hằng ngày (job WasteAlertDaily) – ROLE-2: Quản lý kho, TP kinh doanh (mua hàng), Nhân viên bếp. | – |
| `BusinessRules:Waste:StageTargetPct` | Dictionary<string, decimal> | – | HHN-1 (D-203 j – PROPOSED – BA/PO CONFIRM): chuẩn % từng khâu trên Tổng quan hao hụt (RECEIVE · PREP · COOK · SERVE · STOCK). PREP dùng chuẩn đã duyệt bình quân theo khối lượng khi có; STOCK = % giá trị nhập. | D-203 |
| `BusinessRules:Waste:StageBadOverPct` | decimal | 10m | HHN-1: khâu vượt chuẩn quá số % này của chuẩn → đỏ (vượt ít hơn → cam). | – |
| `BusinessRules:Waste:SupplierBadAmount` | decimal | 3_000_000m | HHN-1 (D-203 d): đánh giá NCC "Cần xem lại" khi tiền mất thêm trong tháng ≥ số này (đ). | D-203 |
| `BusinessRules:Waste:SupplierBadOverPts` | decimal | 3m | HHN-1: "Cần xem lại" khi hao hụt sơ chế vượt chuẩn ≥ số điểm % này. | – |
| `BusinessRules:Waste:SupplierBadOnTimePct` | decimal | 85m | HHN-1: "Cần xem lại" khi giao đúng hạn dưới % này. | – |
| `BusinessRules:Waste:SupplierWarnShortPct` | decimal | 2m | HHN-1: "Theo dõi" khi giao thiếu trên % này. | – |
| `BusinessRules:Waste:SupplierWarnOnTimePct` | decimal | 95m | HHN-1: "Theo dõi" khi giao đúng hạn dưới % này. | – |
| `BusinessRules:Waste:CacheMinutes` | int | 5 | HHN-1: số phút đệm số liệu theo tháng (khâu, NCC). | – |
| `BusinessRules:Menu:WeeklyLockTime` | string | "Friday 17:00" | D-162 h: "&lt;thứ&gt; HH:mm" – khóa thực đơn tuần sau (mặc định Thứ 6 17:00); trống = không khóa. | D-162 |
| `BusinessRules:Menu:WeeklyLockEnabled` | bool | – | Tắt (mặc định) = không khóa / không nhắc – chạy như trước D-162. | D-162 |
| `BusinessRules:Menu:StandardPriceSang` | decimal? | – | MENU-SET (D-207 b): giá suất chuẩn bữa Sáng (đ) – trần giá NL menu = giá × KpiIngredientToRevenueMaxPct. Trống = chưa đặt (chỉ hiện FC, không chặn) – anh đặt số. | D-207 |
| `BusinessRules:Menu:StandardPriceTrua` | decimal? | – | MENU-SET (D-207 b): giá suất chuẩn bữa Trưa (đ). Trống = chưa đặt. | D-207 |
| `BusinessRules:Menu:FcWarnPct` | decimal | 65 | TDM-2 (D-224 f): mục tiêu FC% dùng chung cho thực đơn (lưới tuần, menu lập sẵn, đổi món, menu riêng khách) – **chỉ cảnh báo**; đổi món vượt mức vẫn chuyển COO duyệt. Không thay `KpiIngredientToRevenueMaxPct` (KPI). | D-224 |
| `BusinessRules:Menu:ApproverGroups` | string[] | ["COO"] | TDM-2 (D-224 i): mã nhóm duyệt chính thực đơn tuần (nhắc 09:00 thứ Sáu). Quyền Duyệt vẫn theo ma trận `UserRole`; cấu hình chỉ thu hẹp theo thời điểm. | D-224 |
| `BusinessRules:Menu:BackupApproverGroups` | string[] | ["CEO"] | TDM-2 (D-224 i): mã nhóm duyệt thay – chỉ duyệt được từ `BackupApproveTime` của tuần trước tuần thực đơn. Rỗng = không giới hạn. | D-224 |
| `BusinessRules:Menu:BackupApproveTime` | string | "Friday 15:00" | TDM-2 (D-224 i): mốc nhóm duyệt thay được duyệt (thứ + giờ, tuần trước tuần thực đơn). | D-224 |
| `BusinessRules:Menu:ApproverRemindTime` | string | "Friday 09:00" | TDM-4 (D-224 i): giờ nhắc nhóm duyệt chính khi thực đơn tuần sau chưa duyệt. | D-224 |
| `Jobs:MenuNoDishReminder:At` | string | "18:00" | TDM-4 (D-224 g): giờ nhắc bữa ngày mai có suất mà chưa có món → người lập thực đơn + COO; chạy lại cùng ngày không nhắc trùng. | D-224 |
| `Jobs:MenuApproverReminder:At` | string | "09:00" | TDM-4 (D-224 i): giờ chạy nhắc COO duyệt thực đơn tuần sau – thứ lấy từ `Menu:ApproverRemindTime` (giờ ở đây phải trùng). | D-224 |
| `Jobs:MenuBackupApprove:At` | string | "15:00" | TDM-4 (D-224 i): giờ báo CEO duyệt thay – thứ lấy từ `Menu:BackupApproveTime`. | D-224 |
| `BusinessRules:Menu:KitchenNotifyGroups` | string[] | ["OPS-KIT-HEAD","OPS-KIT"] | TDM-2 (D-224 h): mã nhóm Bếp trưởng nhận tin khi thực đơn tuần được gửi duyệt (góp ý trong nửa ngày, không chặn). | D-224 |
| `BusinessRules:Menu:StandardPriceToi` | decimal? | – | MENU-SET (D-207 b): giá suất chuẩn bữa Tối (đ). Trống = chưa đặt. | D-207 |
| `BusinessRules:Menu:StandardPriceDem` | decimal? | – | MENU-SET (D-207 b): giá suất chuẩn bữa Đêm (đ). Trống = chưa đặt. | D-207 |
| `BusinessRules:Menu:NoRepeatWeeks` | int | 1 | MENU-SET (D-207 c): Gợi ý cả tuần tránh menu đã dùng trong số tuần trước này. | D-207 |
| `BusinessRules:Menu:MaxSetsPerMeal` | int | 3 | MENU-SET (D-207 f): số menu tối đa của một bữa cho một điểm giao (mặc định + menu thêm). | D-207 |
| `BusinessRules:WeekPlan:Enabled` | bool | false | KHT (D-228): bật Kế hoạch tuần + (NLC, D-229) tuần lập mới dùng **thực đơn nhiều lựa chọn**; quy tắc chép số tuần gần nhất áp cả khi tắt – thực đơn chung tuần + kế hoạch tuần duyệt **hai cấp** COO → Tổng giám đốc (engine, loại `MENU_WEEK` / `WEEK_PLAN`); thực đơn chưa công bố → chặn gửi khách / tải phiếu gửi khách / đổi, thêm menu khách / trình kế hoạch (máy chủ); kế hoạch chờ duyệt → khóa lệnh sửa của Kinh doanh (khách trả lời vẫn ghi); doanh thu / lãi chỉ trả cho quyền `week-plan-money`; tắt job duyệt thay 15:00 cũ; báo đỏ lúc chốt tuần. **false = chạy y như cũ.** | D-228 |
| `BusinessRules:WeekPlan:MenuLevel1Screen` / `MenuLevel2Screen` / `PlanLevel1Screen` / `PlanLevel2Screen` | string | week-plan-menu-l1 / -l2 / week-plan-l1 / -l2 | KHT: mục quyền duyệt từng cấp (`#/wf-inbox?type=…` – gán trên ma trận quyền). | D-228 |
| `BusinessRules:WeekPlan:CeoDelegateGroups` | string[] | [] | KHT (D-228 o): mã nhóm được **duyệt thay Tổng giám đốc** cấp cuối từ `CeoDelegateFrom`; trống = chỉ Tổng giám đốc duyệt. Lịch sử ghi "Duyệt thay Tổng giám đốc"; vẫn không một người duyệt cả hai cấp; không bao giờ tự công bố. | D-228 |
| `BusinessRules:WeekPlan:CeoDelegateFrom` | string | "Friday 15:00" | KHT: "&lt;thứ&gt; HH:mm" của tuần trước tuần thực đơn – mốc nhóm duyệt thay được duyệt. | D-228 |
| `BusinessRules:WeekPlan:MenuRemindTimes` | string[] | Wednesday / Thursday / Friday 09:00 | KHT (D-228 i): ngày nhắc bước 1 (job `MenuApproverReminder` 09:00) – nhắc **người đang giữ** (người lập / COO / Tổng giám đốc), link Kế hoạch tuần bước 1. | D-228 |
| `BusinessRules:DishPortion:Enabled` | bool | false | DLM (D-230 h): đổi định lượng 1 suất ngay trên tab Công thức, khóa ô định lượng ở form món / Excel / API, tính yêu cầu định lượng riêng đã duyệt vào mua, nấu, giá vốn, phiếu chia suất. Tắt = y như trước. |
| `BusinessRules:DishPortion:MinPct` / `MaxPct` | decimal | 50 / 200 | DLM: định lượng mới phải trong khoảng này so với định lượng đang dùng – chặn gõ nhầm (PROPOSED). |
| `BusinessRules:DishPortion:RequestDishGroups` | string[] | Món chính, Món phụ, Món ăn sáng, Món ăn đêm | DLM (D-230 k): tên nhóm món khách được xin đổi định lượng. Rỗng = mọi nhóm. |
| `BusinessRules:DishPortion:ExpireCheckMinutes` | int | 5 | DLM (D-230 p): số phút giữa hai lần quét yêu cầu riêng quá hạn 20:00 (AppDelicare.Job). |
| `BusinessRules:Order:WeeklyLockTime` | string | "Friday 20:00" | KD-1.4 (D-165 i): "&lt;thứ&gt; HH:mm" – chốt lịch tuần sau (mặc định Thứ 6 20:00; mốc lập đơn mua tuần). Chỉ ghi nhận + nhãn, KHÔNG khóa sửa (sửa vẫn theo giờ chốt từng ngày). Trống = không có mốc. | D-165 |
| `BusinessRules:Delivery:ArriveBeforeShiftMinutes` | int | 30 | GH-1.1 ④: giờ giao dự kiến của điểm = giờ bắt đầu ca − số phút này (khi khung giờ nhận của điểm không nằm trong ca). PROPOSED – BA/PO CONFIRM. | – |
| `BusinessRules:Delivery:TrackMinSeconds` | int | 60 | DRV-TRACK-1 (PROPOSED – BA/PO CONFIRM): máy tài xế tự gửi vị trí – hai lần ghi liền nhau của một chuyến cách nhau tối thiểu bấy nhiêu giây (gửi dày hơn thì bỏ qua). | – |
| `BusinessRules:Delivery:TrackMinMoveMeters` | decimal | 30m | DRV-TRACK-1: hai vị trí cách nhau dưới số mét này coi là xe đứng yên – không cộng vào quãng đường. | – |
| `BusinessRules:Delivery:TrackMaxSpeedKmh` | double | 120 | DRV-TRACK-1: đoạn có tốc độ suy ra vượt ngưỡng này (km/h) là định vị lệch – không cộng vào quãng đường. | – |
| `BusinessRules:Delivery:TrackGapMinutes` | int | 10 | DRV-TRACK-1: hai lần ghi liền nhau cách quá số phút này = đứt quãng (tài xế tắt màn hình / mất mạng). | – |
| `BusinessRules:Delivery:FuelLitersPer100Km` | decimal | – | DRV-KM-1 (GAP-FUEL-01, PROPOSED – BA/PO CONFIRM): định mức nhiên liệu mặc định, lít / 100 km. 0 = chưa đặt (báo cáo chỉ có km). | – |
| `BusinessRules:Delivery:FuelLitersPer100KmByType` | Dictionary<string, decimal> | [] | DRV-KM-1: định mức riêng theo loại xe (khóa = Vehicle.VehicleType, không phân biệt hoa thường) – ưu tiên hơn định mức mặc định. | – |
| `BusinessRules:Delivery:FuelPricePerLiter` | decimal | – | DRV-KM-1: giá nhiên liệu, đồng / lít. 0 = chưa đặt (báo cáo có lít, không có tiền). | – |
| `BusinessRules:Issue:ExtraWarnPercent` | decimal | 5m | XK-1 (D-195 d): số xuất (ca + bổ sung) của mẻ vượt định mức mẻ × (1 + % này) → vẫn xuất được nhưng bắt lý do, ghi "Vượt định mức" để Trưởng kho / COO hậu kiểm. PROPOSED – BA/PO CONFIRM (mặc định 5). | D-195 |
| `BusinessRules:Issue:FefoToleranceDaysDry` | int | 30 | LOTX-1 (D-197 c): hàng khô – quét lô có hạn muộn hơn lô cũ nhất còn khả dụng QUÁ số ngày này mới hỏi lý do lệch FEFO (mặc định 30). | D-197 |
| `BusinessRules:Issue:FefoToleranceDaysFresh` | int | 1 | LOTX-1 (D-197 c): hàng tươi / sơ chế / mát / đông – chênh hạn TỪ số ngày này trở lên thì hỏi lý do lệch FEFO (mặc định 1). | D-197 |
| `BusinessRules:Issue:RequireScanFresh` | bool | true | LOTX-1 (D-197 e): hàng tươi / sơ chế / mát / đông bắt quét lô trước Ghi sổ – dòng chưa quét tách sang phiếu Nháp, phần còn lại vẫn ghi. Hàng khô không quét → trừ FEFO tự động. | D-197 |
| `BusinessRules:Issue:ShiftAutoTopUp` | bool | true | XNK-1 (D-218 c, f): hàng vào tồn (nhận hàng khô, nhập kho sau sơ chế) / tăng suất → phần còn thiếu của ca tự giữ chỗ + tự thêm vào phiếu xuất ca Nháp (đã ghi sổ → phiếu Nháp mới). Tắt = như cũ (D-77 C4). | D-218 |
| `BusinessRules:Issue:ShiftTopUpDaysAhead` | int | 1 | XNK-1.8 (D-218 c): số ngày tới (tính từ hôm nay) mà hàng vào tồn / chạy bù màn Xuất cho bếp còn tự giữ chỗ + tự thêm vào phiếu ca – mặc định 1 = hôm nay + ngày mai (như XNK-1.1). Ngưỡng nghiệp vụ đọc từ cấu hình (CLAU… | D-218 |
| `BusinessRules:Issue:KitchenDiffAlertGroups` | string[] | ["OPS-WH", "OPS-SCM-HEAD"] | XNK-1 (D-218 h): bếp nhận lệch quá Prep:KitchenReceiveTolerancePercent → báo các nhóm này xử lý (Kho xuất sai / Hao hụt). Mặc định Nhân viên kho + Quản lý kho. | D-218 |
| `BusinessRules:OrderCutoffHourPreviousDay` | int | 20 | – | – |
| `BusinessRules:OrderLockJobTime` | string | "20:00" | – | – |
| `BusinessRules:MrpJobTime` | string | "20:30" | – | – |
| `BusinessRules:PurchaseProposalJobTime` | string | "21:00" | – | – |
| `BusinessRules:StockCountVariancePctNeedApproval` | decimal | 2.0m | – | – |
| `BusinessRules:PortionDeviationPctNeedApproval` | decimal | 30.0m | – | – |
| `BusinessRules:TransportMinutesBeforeCutoff` | int | 60 | – | – |
| `BusinessRules:CoreTempMinC` | decimal | 70.0m | – | – |
| `BusinessRules:MaterialIssueTolerancePercent` | decimal | 2.0m | UI-6.56 (D-154 d): dung sai % khi đối chiếu Cần / Đã xuất của mẻ (trong dung sai = Đủ; vượt trên = Dư). Đơn vị đếm so số nguyên. | UI-6.56 |
| `BusinessRules:DeliveryTempMinC` | decimal | 60.0m | – | – |
| `BusinessRules:KpiOnTimeDeliveryTargetPct` | decimal | 95.0m | – | – |
| `BusinessRules:KpiIngredientToRevenueMaxPct` | decimal | 55.0m | – | – |
| `BusinessRules:MenuFcBlocksSubmit` | bool | – | MENU-FC-1 (D-196, anh chốt 14/12/2026): suất FC% vượt có khóa Gửi duyệt / Duyệt thực đơn tuần không. false (mặc định) = chỉ cảnh báo – COO thấy số suất vượt, mức cao nhất, chi tiết khi duyệt; true = khóa như D-179 c c… | D-196 |
| `BusinessRules:KpiContainerLossMaxPct` | decimal | 3.0m | – | – |
| `BusinessRules:ComplaintSlaHours` | Dictionary<string, int> | new() { ["HIGH"] = 4, ["MEDIUM"] = 24, ["LOW"] = 72 } | – | – |
| `BusinessRules:ChecklistOffsetsMinutes` | Dictionary<string, int> | – | – | – |
| `BusinessRules:ExpiringLotDays` | int | 7 | – | – |
| `BusinessRules:ShortageForecastDays` | int | 3 | – | – |
| `BusinessRules:PurchaseHorizonDays` | int | 7 | BIZ-1.3 (D-77 c): số ngày tính nhu cầu nguyên liệu dự kiến (D+1 → D+N) – kế hoạch mua theo ngày cần hàng. | BIZ-1.3 |
| `BusinessRules:PurchaseOrderLeadBufferDays` | int | 1 | BIZ-1.3: ngày phải đặt = ngày cần − lead time NCC ưu tiên − số ngày đệm này. | BIZ-1.3 |
| `BusinessRules:RecipeLaborCostPerServing` | decimal | – | Spec 5.2 bước 4: chi phí nhân công / suất khi khóa công thức (PROPOSED – BA/PO CONFIRM). | – |
| `BusinessRules:RecipeOverheadCostPerServing` | decimal | – | Spec 5.2 bước 4: chi phí chung / suất (PROPOSED – BA/PO CONFIRM). | – |
| `BusinessRules:RecipeStandardServings` | decimal | 100 | Số suất chuẩn của định lượng công thức khi Recipe.StandardOutputQty trống (spec 5.2: 100 suất). | – |
| `BusinessRules:RecipeCountUnitPerPortionMin` | decimal | 0.1m | WH2-E15-3 (UAT-FULL-2): nguyên liệu đơn vị đếm (Cái / Hũ / Cốc… – UnitMeasure.DecimalPrecision = 0) có định lượng / suất ngoài [Min; Max] → cảnh báo khi gửi duyệt công thức (vd 100 Hũ / suất do nhập nhầm g). PROPOSED … | – |
| `BusinessRules:RecipeCountUnitPerPortionMax` | decimal | 10m | – | – |
| `BusinessRules:RecipePackUnitCodes` | string[] | ["LO", "CHAI", "GOI", "HOP", "HU", "BICH", "TUI", "THUNG"… | KIT3-E16-1 (UAT-FULL-3): mã đơn vị bao gói (UnitMeasure.Code). Trong công thức nhiều dòng, nguyên liệu đơn vị này &gt; / suất → cảnh báo (vd "Sa tế 100 Lọ / 100 suất" = 1 lọ / suất). Công thức 1 dòng (bán nguyên hộp /… | – |
| `BusinessRules:RecipePackUnitPerPortionMax` | decimal | 0.2m | MUA-01: đơn vị bao gói trong công thức nhiều dòng &gt; ngưỡng này / suất → cảnh báo ở công thức, bảng thiếu, phiếu mua; gửi / khóa công thức và duyệt phiếu phải ghi lý do. PROPOSED – BA/PO CONFIRM. | – |
| `BusinessRules:RecipeMeasureUnitPerPortionMax` | Dictionary<string, decimal> | – | KIT4-E08-1 (UAT-FULL-4): đơn vị đo lường (UnitMeasure.Code, không phân biệt hoa thường) → định lượng tối đa / suất trước khi cảnh báo (vd "Bún tươi 28.000 kg / 100 suất" = 280 kg / suất do số gam bị coi là kg). Đơn vị… | – |
| `BusinessRules:RecipePortionBlockFactor` | decimal | 3m | KIT4-E08-1: định lượng / suất &gt; ngưỡng trên × hệ số này → CHẶN gửi duyệt / khóa / áp dụng công thức (chắc chắn nhầm đơn vị) và cảnh báo ở kế hoạch mua. Ngưỡng trên: đơn vị đo lường = ; đơn vị đếm / bao gói = . ≤ 0 … | – |
| `BusinessRules:MealTypeDefaultShift` | Dictionary<string, string> | – | T13: ca giao mặc định theo loại suất (MealType → Shift.Code), D-19 / BUSINESS_RULES mục 0 (PROPOSED – BA/PO CONFIRM). | T13 |
| `BusinessRules:MrpIncludeSafetyStock` | bool | true | T14 / D-12: MRP cộng tồn an toàn (InventoryPolicie.SafetyStock, không có thì Ingredient.SafetyStock) vào nhu cầu (PROPOSED – BA/PO CONFIRM). | T14 |
| `BusinessRules:MrpOptionBufferPct` | decimal | 15m | T14.1 (anh chốt 2026-11-16, GAP-MRP-03): thực đơn có ≥ 2 lựa chọn cho cùng loại suất → số suất chia đều cho các lựa chọn rồi cộng thêm % dự phòng này cho mỗi lựa chọn (0 = tắt). Thực đơn 1 lựa chọn không cộng. MENU-SE… | T14.1 |
| `BusinessRules:MrpOptionQtyBufferPct` | decimal | – | ORD-OPT-1.6 (D-74 e, anh chốt 2026-11-22): % dự phòng cho dòng đơn ĐÃ đăng ký theo lựa chọn (OrderLine.MenuOptionNo) – suất món = suất lựa chọn × (1 + % ÷ 100). Mặc định 0 (số khách đăng ký là số thật). Dòng không chọ… | D-74 |
| `BusinessRules:PurchaseOrderAutoApproveMaxAmount` | decimal | – | T15: PO có tổng tiền ≤ ngưỡng này được tự duyệt khi gửi (0 = mọi PO phải duyệt) – PROPOSED – BA/PO CONFIRM (GAP-PUR-03). | T15 |
| `BusinessRules:PurchaseOrderDirectorApprovalAmount` | decimal | 50_000_000m | T15.1 / D-11 (anh chốt 2026-11-16): PO có tổng tiền ≥ ngưỡng này phải do Giám đốc duyệt – quyền Duyệt trên mục menu #/wf-inbox?type=scm-po-director; dưới ngưỡng duyệt trên #/wf-inbox?type=scm-po. Vẫn duyệt 1 cấp. | T15.1 |
| `BusinessRules:PurchaseOrderAutoApproveFromRequest` | bool | – | BIZ-2.2 (D-77 – B3, C2): PO lập từ đề nghị mua Đã duyệt tự Đã duyệt khi đúng NCC gợi ý, đơn giá = bảng giá, số ≤ đề nghị, tổng &lt; ngưỡng Giám đốc. | BIZ-2.2 |
| `BusinessRules:PurchaseSlipAutoApproveMaxAmount` | decimal | – | PM-1 (D-180 d, anh chốt 2026-12-10): phiếu mua tổng ≤ ngưỡng (&gt; 0, không có dòng giảm) tự duyệt; 0 (mặc định) = mọi phiếu qua người có quyền Duyệt phiếu mua. PROPOSED. | D-180 |
| `BusinessRules:PurchaseLinePriceDeviationPct` | decimal | 30m | SCM4-E08-1 (UAT-FULL-4): cảnh báo dòng phiếu mua bất thường (lập phiếu + hộp duyệt) – đơn giá lệch giá bình quân các lần mua trước (cùng nguyên liệu × đơn vị) ≥ N % (cả tăng lẫn giảm; 0 = tắt). Lệch lớn thường là giá … | – |
| `BusinessRules:PurchaseLineAmountMultiple` | decimal | 5m | SCM4-E08-1: cảnh báo khi tiền dòng ≥ N lần tiền dòng bình quân các lần mua trước cùng nguyên liệu × đơn vị (0 = tắt). PROPOSED – BA/PO CONFIRM. MUA-01: dòng vượt → duyệt phiếu bắt buộc lý do. | – |
| `BusinessRules:PurchaseLineAmountWarnMax` | decimal | 100_000_000m | SCM4-E08-1: cảnh báo mọi dòng có tiền dòng ≥ ngưỡng này (đ), kể cả nguyên liệu chưa có lịch sử mua (0 = tắt). PROPOSED – BA/PO CONFIRM. | – |
| `BusinessRules:PurchaseLineCheckLookbackDays` | int | 90 | SCM4-E08-1: số ngày lịch sử đơn mua (đã duyệt trở đi, không hủy) dùng làm mốc so giá / tiền dòng. | – |
| `BusinessRules:PurchaseOrderMergeBySupplierDay` | bool | true | PUR-MERGE-1 (D-152 a): lập PO (tự động / từ đề nghị / màn Chọn NCC) gộp vào PO đang mở chưa gửi NCC cùng NCC + ngày giao; PO đã gửi → "Đơn bổ sung". false = mỗi lần lập 1 PO như cũ. | D-152 |
| `BusinessRules:PurchaseAutoCreatePoOnApprove` | bool | – | UI-6.18 B (D-99): duyệt cấp cuối đề nghị mua → hệ thống tự lập đơn mua (NCC theo quy tắc gợi ý chung). | UI-6.18 |
| `BusinessRules:PurchaseOrderAutoApproveFromApprovedRequest` | bool | – | UI-6.18 B (D-99): đơn mua tự lập từ đề nghị đã duyệt được tự duyệt khi mọi dòng NCC ưu tiên + giá không cao hơn ước tính + tổng &lt; ngưỡng Giám đốc. | UI-6.18 |
| `BusinessRules:ProductionAutoReleaseAfterLock` | bool | true | BIZ-2.4 (D-77 – B5, C3): sau chốt đơn theo ngày → tự lập kế hoạch SX, tự duyệt + phát hành (trừ trường hợp phải chờ COO). | BIZ-2.4 |
| `BusinessRules:ProductionAutoDraftIssueOnRelease` | bool | true | BIZ-2.5 (D-77 – C4): phát hành lệnh → tự tạo phiếu xuất Nháp theo ca (số = giữ chỗ, lô FEFO). | BIZ-2.5 |
| `BusinessRules:PackagingIssueAutoDraft` | bool | true | ACC-6 (D-131 j): ghi kết quả đóng gói → tự lập phiếu xuất bao bì Nháp theo ca = suất đạt × định mức (công thức món bao bì BB-&lt;buổi&gt;). | D-131 |
| `BusinessRules:PackagingIssueAutoPost` | bool | true | ACC-6 (D-131 j): job PackagingIssueAutoPost tự ghi sổ phiếu xuất bao bì Nháp sau khi hết ca (kho không sửa / ghi sổ tay). | D-131 |
| `BusinessRules:GoodsReceiptAutoPostAfterQc` | bool | true | BIZ-2.6 (D-77 – C5): QC đầu vào kết luận Đạt / Đạt một phần → tự ghi sổ phiếu nhập (phần đạt). | BIZ-2.6 |
| `BusinessRules:BatchAutoPass` | bool | true | BIZ-2.7 (D-77 – C6): mẻ đủ điều kiện (lõi, sản lượng, lưu mẫu, không lỗi trọng yếu) tự Đạt QC. | BIZ-2.7 |
| `BusinessRules:PackingAutoGenerateOnPass` | bool | true | BIZ-2.8 (D-77 – C7): mẻ Đạt → tự sinh lệnh đóng gói (PackingOrder/GenerateFromBatch). | BIZ-2.8 |
| `BusinessRules:ProductionAutoCloseOrder` | bool | true | UI-6.24 (D-105): lệnh SX chuyển Hoàn thành (mẻ cuối đóng gói / loại) → hệ thống tự Đóng (chênh lệch tiêu hao, giá thành thực tế, giải phóng giữ chỗ dư). Tắt → đóng tay. | UI-6.24 |
| `BusinessRules:ProductionAutoRecordOverProduction` | bool | true | UI-6.49 (3) (QĐ-26): job đóng lệnh 22:00 tự ghi Nấu dư = suất đạt − đã chia − hỏng / loại − nấu dư đã ghi (mẻ có kết quả đóng gói). false = ghi tay như cũ (đường lùi – bỏ cờ sau UAT). | UI-6.49 |
| `BusinessRules:BatchLateStartMinutes` | int | 10 | UI-6.25 (D-106): mẻ quá giờ bắt đầu kế hoạch N phút mà chưa nấu → trễ (tô đỏ, khối Cần làm ngay). | UI-6.25 |
| `BusinessRules:BatchQcWaitWarnMinutes` | int | 20 | UI-6.25 (D-106): mẻ Chờ QC quá N phút → cần QA xem. | UI-6.25 |
| `BusinessRules:ProductionAutoCloseTime` | string | "22:00" | UI-6.24 (D-105): giờ job cuối ngày đóng lệnh Hoàn thành còn sót + gửi 1 tin chênh lệch tiêu hao vượt ngưỡng của ngày (HH:mm, giờ VN). | UI-6.24 |
| `BusinessRules:TemperatureManualDueMinutes` | int | 60 | UI-6.31 (D-112): khu đo tay phải có ≥ 1 lần đo mỗi ca – quá N phút đầu ca chưa đo → "đến giờ chưa đo" + tin bot. | UI-6.31 |
| `BusinessRules:TemperatureRecheckMinutes` | int | 30 | FIX-E2E-1.4 (#44): khu ngoài ngưỡng đã ghi khắc phục → "chờ đo lại" tới khi có lần đo trong ngưỡng; nhắc đo lại sau N phút. PROPOSED – BA/PO CONFIRM. | – |
| `BusinessRules:IotSilenceMinutes` | int | 30 | UI-6.31: cảm biến (Iot:Devices) quá N phút không gửi số đo → "mất tín hiệu" (khu cần đo tay) + tin bot. | UI-6.31 |
| `BusinessRules:SystemChecklistCodes` | string[] | ["QA_FG"] | UI-6.33 (D-114): mã bộ kiểm tra hệ thống thêm (ngoài mã có giờ hạn, VS-KHAY, công đoạn, lưu mẫu) – không đổi mã / ngừng / xóa. | UI-6.33 |
| `BusinessRules:PackingManualCreate` | bool | – | UI-6.34 (D-115): cho lập tay lệnh đóng gói (mặc định tắt – hệ thống tự sinh theo mẻ). | UI-6.34 |
| `BusinessRules:DeliveryAutoPlanAfterLock` | bool | true | UI-6.34: tự lập chuyến theo khu vực cho ngày giao sau khi chốt đơn. | UI-6.34 |
| `BusinessRules:DeliveryKgPerMeal` | decimal | – | GV-3 (GAP-GV-03 – anh chốt 22/12): Vehicle.Capacity là tải trọng KG → số kg trung bình của 1 suất (kể cả khay / hộp) để quy ra số suất chở được. 0 = coi Capacity là số suất như trước (chưa có số thật). PROPOSED – BA/P… | – |
| `BusinessRules:DispatchShortWarnMinutes` | int | 30 | UI-6.34: còn N phút tới giờ xuất bến mà chuyến chưa đủ thực đơn → cảnh báo điều phối. | UI-6.34 |
| `BusinessRules:DeliveryLateWarnMinutes` | int | 15 | UI-6.35 (D-116): còn N phút tới cuối khung nhận mà chưa giao → bot "sắp trễ". | UI-6.35 |
| `BusinessRules:ContainerReturnDueDays` | int | 3 | UI-6.35: phiếu Chờ thu hồi quá N ngày → "quá hạn thu" + tin gộp / ngày. | UI-6.35 |
| `BusinessRules:PackagingManualOutIn` | bool | – | UI-6.35: cho ghi tay sổ bao bì loại Giao cho khách / Khách trả (mặc định tắt – tự ghi khi bàn giao, thu hồi). | UI-6.35 |
| `BusinessRules:EmployeeStatusViaUpdate` | bool | – | UI-6.36 (D-117 e): true = cho đổi Trạng thái nhân viên qua Employee/Update như cũ (mặc định false – chỉ qua Resign / SetStatus). | UI-6.36 |
| `BusinessRules:AccountInactiveWarnDays` | int | 60 | UI-6.42 (D-123): tài khoản không đăng nhập ≥ N ngày → cảnh báo "lâu không đăng nhập" (Account:InactiveWarnDays). | UI-6.42 |
| `BusinessRules:ReconciliationAutoCreate` | bool | true | BIZ-2.9 (D-77 – C8): đơn Đã giao → tự tạo đối soát (suất phục vụ = suất khách nhận). | BIZ-2.9 |
| `BusinessRules:ReconciliationAutoCloseHours` | int | 24 | BIZ-2.9: đối soát Khớp, không phản ánh mở, quá số giờ này → tự chốt (0 = tắt). | BIZ-2.9 |
| `BusinessRules:ReconcilePromptMinutes` | int | 120 | UI-6.8 (D-86 c): số phút sau bàn giao bot hỏi người nhận ở điểm phát "Đã phục vụ đủ" (0 = tắt). | UI-6.8 |
| `BusinessRules:MealCostAutoOnReconcileClose` | bool | true | BIZ-2.9 (C9): chốt đối soát → tự tính giá vốn suất (MealCost/Calculate). | BIZ-2.9 |
| `BusinessRules:MenuReminderWeekday` | int | 3 | BIZ-3.4 (D-77 – C12): thứ chạy job nhắc thực đơn chung tuần sau (0 = Chủ nhật … 3 = thứ Tư). | BIZ-3.4 |
| `BusinessRules:OrderWeekReminderWeekday` | int | 5 | BIZ-3.4: thứ chạy job nhắc khách chưa đăng ký suất tuần sau (5 = thứ Sáu). | BIZ-3.4 |
| `BusinessRules:StandardCostAutoOnSupplierPrice` | bool | true | BIZ-3.3 (D-77 – C10): lưu bảng giá NCC → tự tính lại giá thành chuẩn món dùng nguyên liệu + cảnh báo FC % thực đơn. | BIZ-3.3 |
| `BusinessRules:SalesVatPct` | decimal | 8m | BIZ-3.2 (D-77 – A7): VAT bán hàng % trên bảng kê thanh toán. | BIZ-3.2 |
| `BusinessRules:BillingMonthDeviationPct` | decimal | 20m | UI-6.9 (D-87): ⚠ khi tiền suất ăn tháng này lệch quá % này so tháng trước. | UI-6.9 |
| `BusinessRules:MenuCycleWeeks` | int | 4 | UI-6.11 (D-89 b): chu kỳ thực đơn (tuần) – tự lập nháp tuần N = nhân bản tuần N − chu kỳ. | UI-6.11 |
| `BusinessRules:MenuNoRepeatDays` | int | 14 | UI-6.11 (D-89 d): gợi ý món ưu tiên món chưa dùng trong số ngày này. | UI-6.11 |
| `BusinessRules:BillingMonthNoticeDay` | int | 1 | UI-6.9: ngày trong tháng bot báo bảng kê tháng trước (1 = ngày 1). | UI-6.9 |
| `BusinessRules:BillingRemindAfterDays` | int | 3 | ACC-UI-1 (D-204 h, D-131 f): khách chưa xác nhận bảng kê sau N ngày kể từ lúc gửi (gửi email hoặc "đã gửi tay") → job BillingConfirmReminder nhắc Kế toán nhắc khách (0 = tắt). | D-204 |
| `BusinessRules:ContainerLossFee` | Dictionary<string, decimal> | new(StringComparer.OrdinalIgnoreCase) | BIZ-3.2: phí / khay thất thoát vượt ngưỡng theo loại khay – CŨ: từ PKG-FEE phí đặt ở danh mục Loại hộp / khay (bảng PackagingType); mục này chỉ dùng cho loại không có trong danh mục. | BIZ-3.2 |
| `BusinessRules:GoodsReceiptOverReceivePct` | decimal | 10m | T15 (anh chốt 2026-11-16): được nhận vượt số đặt tối đa bao nhiêu % mỗi dòng PO (GAP-PUR-04). | T15 |
| `BusinessRules:LotLabel:WidthMm` | double | 50 | – | – |
| `BusinessRules:LotLabel:HeightMm` | double | 30 | – | – |
| `BusinessRules:LotLabel:QrMm` | double | 17 | – | – |
| `BusinessRules:LotLabel:BaseUrl` | string? | – | – | – |
| `BusinessRules:LotLabel:MaxLabels` | int | 500 | Tối đa số tem một lần in (chống in nhầm hàng nghìn tem). | – |
| `BusinessRules:ReceivingTemp` | Dictionary<string, ReceivingTempRule> | – | – | – |
| `BusinessRules:SupplierIssueDueDays` | int | 2 | T15: hạn xử lý sự cố NCC (SupplierIssue.DueAt) = lúc ghi sổ + số ngày này – PROPOSED (spec 9.1: +2 ngày). | T15 |
| `BusinessRules:ReceivingWarehouseByStorage` | Dictionary<string, string> | new(StringComparer.OrdinalIgnoreCase) | SCB-1.3 (D-163 c #6): kho nhận mặc định theo kiểu bảo quản nguyên liệu (FROZEN / CHILLED / DRY / AMBIENT → mã kho Warehouse.Code). Trống / mã không còn → tự đoán: FROZEN = kho lạnh tên có "đông", CHILLED = kho lạnh tê… | D-163 |
| `BusinessRules:PurchaseVat:DefaultPct` | decimal | 8m | – | – |
| `BusinessRules:PurchaseVat:ByIngredientCategoryCode` | Dictionary<string, decimal> | new(StringComparer.OrdinalIgnoreCase) | – | – |
| `BusinessRules:ProductionDefaultShiftCode` | string | "TRUA" | T17.1 (anh chốt 2026-11-16 – Pilot 4 ca / ngày, phát hành tách theo ca của đơn): chỉ còn là ca (Shift.Code) cho dòng đơn chưa gán ca và món không có trong đơn khi chia kế hoạch theo ca (GAP-PRD-01). | T17.1 |
| `BusinessRules:ProductionPackingMinutes` | int | 30 | T17: số phút chia suất / đóng gói trước giờ xuất bếp – mẻ cuối của mỗi món phải nấu xong trước (giờ xuất bếp − số phút này). PROPOSED (GAP-PRD-07). | T17 |
| `BusinessRules:ProductionDefaultMinutesPerBatch` | int | 60 | T17: số phút mỗi mẻ khi dây chuyền chưa có MinutesPerBatch (hoặc không chọn dây chuyền). PROPOSED (GAP-PRD-07). | T17 |
| `BusinessRules:ProductionRequireSampleBeforeRelease` | bool | – | T17: bắt buộc lưu mẫu (SAMPLE_RETAINED) trước khi mẻ đạt QC. Anh chốt 2026-11-16: lưu mẫu bắt buộc TRƯỚC KHI GIAO, không phải trước khi đạt QC → mặc định false (đạt QC chỉ cảnh báo khi chưa lưu mẫu); chặn ở T19 Delive… | T17 |
| `BusinessRules:PrepProductionLineCodes` | List<string> | [] | FIX-E2E-1.4 (#19): mã dây chuyền của món "Chuẩn bị" (trái cây / sữa / đồ đóng gói) – nhóm món gắn dây chuyền này: không đo lõi, không lưu mẫu. PROPOSED – BA/PO CONFIRM. | – |
| `BusinessRules:DeliveryRequirePackedBatches` | bool | true | T19: chặn xuất chuyến khi mẻ của ngày / ca chưa đóng gói xong (còn mẻ chưa Đã đóng gói / Không đạt) – PROPOSED – BA/PO CONFIRM (GAP-DLV-03). | T19 |
| `BusinessRules:DeliveryRequireSampleRetained` | bool | true | T19: chặn xuất chuyến khi có mẻ (đã đóng gói) của ngày / ca chưa lưu mẫu SAMPLE_RETAINED – anh chốt 2026-11-16. | T19 |
| `BusinessRules:ReconciliationBillingBasis` | string | "RECEIVED" | T19: cơ sở tính tiền khi đối soát: ORDERED / DELIVERED / ACCEPTED / SERVED – PROPOSED (spec 6.7: TotalAmount × suất nhận ÷ suất đặt; GAP-DLV-05). BIZ-1.4 (D-77 d): mặc định RECEIVED = suất khách ký nhận − suất lỗi Del… | T19 |
| `BusinessRules:ReconciliationVarianceRemarkPct` | decimal | 1.0m | T19: đóng đối soát có \|chênh lệch\| % lớn hơn ngưỡng này phải ghi chú (spec 6.7, GAP-F-11 tạm 1%) – PROPOSED. | T19 |
| `BusinessRules:DeliveryAutoComplaintOnRejected` | bool | true | T19: bàn giao có suất bị từ chối → tự tạo phản ánh PA- (SourceChannel POD, SHORTAGE) – spec 10.3, PROPOSED. | T19 |
| `BusinessRules:DeliveryRequireLoading` | bool | true | BE2.1 (spec 10.2 load / dispatch): xuất phát chỉ từ chuyến Đang xếp (Loading) và mọi đơn giao của chuyến đã có dòng xếp hàng Loaded (DeliveryRoute/Load). false = cho xuất phát thẳng từ Kế hoạch như T19. PROPOSED – BA/… | BE2.1 |
| `BusinessRules:ForecastVariancePctWarning` | decimal | 10.0m | BE2.2 (spec 6.6 confirm): \|đặt − dự báo\| / dự báo × 100 vượt ngưỡng này → cảnh báo + ghi nhận vào đơn (không chặn). PROPOSED – BA/PO CONFIRM. | BE2.2 |
| `BusinessRules:ForecastMaxDays` | int | 62 | BE2.2: số ngày tối đa của ma trận / công bố dự báo trong 1 lần gọi. | BE2.2 |
| `BusinessRules:ForecastLookbackWeeks` | int | 4 | FC-1.1 (D-76): số tuần nhìn lại khi tính dự báo gợi ý (trung bình suất thực nhận cùng thứ). | D-76 |
| `BusinessRules:ForecastAutoSuggest` | bool | true | DKT-1.1 (D-169 a, c): 22:00 hằng đêm tự lưu số gợi ý (số đơn cùng thứ tuần gần nhất) – tắt → không tạo gợi ý. | D-169 |
| `BusinessRules:ForecastSuggestAheadDays` | int | 14 | DKT-1.1: số ngày tới được tạo gợi ý mỗi đêm. | – |
| `BusinessRules:OrderWeekAutoConfirm` | bool | true | DKT-1.3 (D-169 f): 20:00 Thứ 6 (job chốt tuần) – dòng đã gửi khách, khách chưa trả lời → hệ thống tự xác nhận theo số đã gửi. | D-169 |
| `BusinessRules:ForecastSuggestMaxDays` | int | 14 | FC-1.1: số ngày tối đa của 1 lần tạo dự báo gợi ý. | – |
| `BusinessRules:ApprovalSteps` | Dictionary<string, string[]> | new(StringComparer.OrdinalIgnoreCase) | BE2.3 (spec 2.3 "cấu hình mẫu quy trình trong file cấu hình", GAP-F-08): BusinessType → danh sách mục quyền duyệt theo thứ tự bước (mỗi phần tử = screen-id của mục #/wf-inbox?type=&lt;id&gt;). Có khóa → thay quy trình… | BE2.3 |
| `BusinessRules:ApprovalStepDueHours` | int | 48 | BE2.3: hạn xử lý mỗi bước duyệt (giờ, tính từ lúc bước được giao). 0 = không có hạn. Quá hạn chỉ là cờ (D-45: không job). | BE2.3 |
| `BusinessRules:ApprovalStepDueHoursByType` | Dictionary<string, int> | new(StringComparer.OrdinalIgnoreCase) | BE2.3: hạn riêng theo BusinessType (giờ) – ghi đè . | BE2.3 |
| `BusinessRules:ApprovalMilestone:Enabled` | bool | true | Tắt = hạn theo giờ như trước FIX-E2E-1.2, không tự Hết hạn. | – |
| `BusinessRules:ApprovalMilestone:Types` | Dictionary<string, string> | new(StringComparer.OrdinalIgnoreCase) | – | – |
| `BusinessRules:ApprovalMilestone:CookStartTime` | string | "05:00" | Giờ bếp bắt đầu nấu ngày ăn (HH:mm) – mốc của đơn sửa sau chốt / lệch suất / kế hoạch SX. | – |
| `BusinessRules:ApprovalMilestone:SupplierSendTime` | string | "20:00" | KD-1.7 s3: giờ chốt đặt NCC (HH:mm, mặc định 20:00) – mốc duyệt đề nghị mua / đơn mua = giờ này, trước ngày cần / ngày giao ngày. | – |
| `BusinessRules:ApprovalMilestone:SupplierLeadDays` | int | 1 | – | – |
| `BusinessRules:ApprovalMilestone:CheckMinutes` | int | 60 | Chu kỳ job quét hết hạn (phút) – AppDelicare.Job. | – |
| `BusinessRules:ApprovalMilestone:RetailExpire` | bool | true | Đơn khách lẻ Mới quá ngày nhận mà chưa xác nhận → Hết hạn (D-163 b, #41). | D-163 |
| `BusinessRules:ApprovalBlockOverdueDecision` | bool | – | BE2.3: true = bước đã quá hạn không duyệt / từ chối được nữa (người gửi hủy rồi gửi lại). Mặc định false = chỉ gắn cờ quá hạn. | BE2.3 |
| `BusinessRules:ApprovalRequireDistinctApprovers` | bool | true | BE2.3: duyệt nhiều cấp – một người không quyết định 2 bước của cùng yêu cầu (quản trị viên được miễn). | BE2.3 |
| `BusinessRules:ApprovalBlockSelfApproval` | bool | true | MENU-5.3 (D-79 a5, thay D-52 d): true = người gửi (ApprovalRequest.RequestedBy) không thấy / không duyệt được BẤT KỲ cấp nào của yêu cầu mình (hộp duyệt, Decide, bot); quản trị viên được miễn. Hủy yêu cầu của mình vẫn… | MENU-5.3 |
| `BusinessRules:ApprovalAdminSelfApproveAllowed` | bool | – | ROLE-MULTI-1.2 (D-163 k): quản trị viên có được tự duyệt / tự kết luận chứng từ do chính mình lập / nhận không. Mặc định false (production chặn cả quản trị viên); appsettings.Development true (dev / thử nghiệm) – khi … | D-163 |
| `BusinessRules:ApprovalAdminSelfApproveTypes` | string[] | [Helper.AccountLifecycleCodes.CreateBusinessType, Helper.… | ACC-SELF-1 (anh chốt 19/12): loại yêu cầu quản trị viên được tự duyệt dù = false – mặc định 3 loại tài khoản (cấp mới / đổi nhóm / mở lại: admin tự tạo tài khoản và tự duyệt). Các loại khác vẫn tách người lập – người … | – |
| `BusinessRules:Roles:ConflictPairs` | List<string> | [] | – | – |
| `BusinessRules:PositionDefaultGroups` | Dictionary<string, string> | new(StringComparer.OrdinalIgnoreCase) | HR-ACC-1.6 (D-82 f, g): nhóm quyền gợi ý theo chức danh – mã chức danh (Position.Code) → tên nhóm quyền (UserGroup.Name, vd. "OPS-KIT"; nhiều nhóm cách nhau bằng dấu phẩy). Mặc định rỗng – IT điền (ví dụ ở appsettings… | HR-ACC-1.6 |
| `BusinessRules:ApprovalFlagPricePct` | decimal | 10m | APR-1.2 (D-81 f): cảnh báo PO khi giá dòng cao hơn lần mua trước cùng NCC ≥ N %. | APR-1.2 |
| `BusinessRules:SupplierOnTimeMinPct` | decimal | 90m | UI-6.18 C / UI-6.19 (D-99, D-100): NCC "đúng hẹn" khi tỉ lệ phiếu nhập không trễ ngày giao dự kiến của PO ≥ ngưỡng này (90 ngày gần nhất). | UI-6.18 |
| `BusinessRules:SupplierOnTimeLookbackDays` | int | 90 | – | – |
| `BusinessRules:ApprovalFlagStockCountLinePct` | decimal | 5m | APR-1.2 (D-81 f): cảnh báo kiểm kê khi dòng lệch &gt; N %. | APR-1.2 |
| `BusinessRules:ApprovalFlagRejectCount` | int | 2 | APR-1.2 (D-81 f): cảnh báo khi người gửi bị từ chối loại này ≥ N lần trong ngày. | APR-1.2 |
| `BusinessRules:ApprovalFlagRejectDays` | int | 30 | – | – |
| `BusinessRules:ApprovalBulkTypes` | string[] | ["LEAVE_REQUEST", "SHIFT_SWAP"] | APR-1.3 (D-81 d) – KHÔNG CÒN DÙNG từ APR-UI-2.3 (D-145 d: duyệt hàng loạt mọi loại); giữ để cấu hình cũ không lỗi. | APR-1.3 |
| `BusinessRules:ApprovalDueSoonHours` | int | 8 | APR-1.3: "Hết hạn trong N giờ" (thẻ chỉ số, nhãn sắp hết hạn). | APR-1.3 |
| `BusinessRules:ApprovalRemindHours` | int | 4 | APR-1.3 (D-81 h): mỗi yêu cầu nhắc qua bot tối đa 1 lần / N giờ. | APR-1.3 |
| `BusinessRules:PurchaseOrderDirectorTwoLevel` | bool | – | BE2.3 (PO nhiều cấp theo ngưỡng): true = PO ≥ duyệt 2 cấp (scm-po → scm-po-director). Mặc định false = 1 cấp Giám đốc như D-11 (anh chốt 2026-11-16). | BE2.3 |
| `BusinessRules:StockAdjustmentRequireApproval` | bool | true | BE2.3 (spec 7.6 adjust, GAP-F-04): điều chỉnh tồn tay phải duyệt STOCK_ADJUSTMENT trước khi ghi sổ. false = ghi ngay như T16. | BE2.3 |
| `BusinessRules:ProductionReserveOnRelease` | bool | true | BE2.4 (spec 8.1 release bước 4, Catalog 126): phát hành kế hoạch thì giữ chỗ nguyên liệu (MaterialReservation) cho lệnh SX mới. false = không giữ chỗ (như T17). | BE2.4 |
| `BusinessRules:MrpIncludeIncomingPurchaseOrders` | bool | true | BE2.4 (spec 7.1 bước 5): MRP trừ hàng sắp về từ PO Đã duyệt / Đã gửi / Nhận một phần có ngày giao dự kiến ≤ ngày sản xuất (trừ phần đã nhận). | BE2.4 |
| `BusinessRules:ProductionRequireStages` | bool | – | BE2.4 (T17 công đoạn theo tổ): true = mọi mẻ bắt buộc đi qua công đoạn (Sơ chế → Nấu → Chia suất) – nấu xong cần công đoạn Nấu xong, đóng gói cần Chia suất xong. Mặc định false = chỉ kiểm khi mẻ đã bắt đầu ghi công đo… | BE2.4 |
| `BusinessRules:ProductionStageTeams` | Dictionary<string, string> | – | BE2.4: tổ mặc định của từng công đoạn (ItemCode mục checklist PRD_STAGE → OrganizationUnit.Code loại TEAM, ORG_STRUCTURE.md). | BE2.4 |
| `BusinessRules:ProductionLaborCostPerHour` | decimal | – | BE2.4 (spec 8.5: LaborCost = giờ công × đơn giá, chưa có bảng lương): đơn giá 1 giờ công (VND). &gt; 0 và mẻ có ghi công đoạn → nhân công = Σ giờ công đoạn × số người × đơn giá; còn lại nhân công = số phần nấu được × . | BE2.4 |
| `BusinessRules:ConsumptionVariancePctWarning` | decimal | 5.0m | BE2.4 (spec 7.9): \|chênh lệch tiêu hao\| % vượt ngưỡng này → đánh dấu isOverThreshold (không chặn đóng lệnh). | BE2.4 |
| `BusinessRules:FoodSafetyCriticalFailHoldsBatch` | bool | true | BE2.5 (spec 9.2): tiêu chí trọng yếu (IsCritical) KHÔNG ĐẠT gắn mẻ → giữ mẻ: Đạt → Chờ QC (QcStatus HOLD), mẻ đang nấu / chờ QC → HOLD; mẻ bị chặn đạt QC / đóng gói / xuất chuyến tới khi tiêu chí đó được kiểm lại ĐẠT.… | BE2.5 |
| `BusinessRules:CleaningChecklistCode` | string | "VS-KHAY" | BE2.5 (spec 9.4): mã bộ checklist vệ sinh khay / hộp 6 bước (seed DB/seed/FoodSafetyQa_seed.sql). | BE2.5 |
| `BusinessRules:CleaningChemicalRequiredItems` | string[] | ["KHU_KHUAN"] | BE2.5: bước vệ sinh phải ghi hóa chất đã dùng khi ĐẠT (ItemCode của checklist vệ sinh). | BE2.5 |
| `BusinessRules:CleaningAutoCreateOnInspect` | bool | true | BE2.5 (spec 10.4 inspect "khay dùng được → tự tạo CleaningBatche"): kiểm tra thu hồi xong tự lập mẻ vệ sinh VS- cho số khay dùng được. | BE2.5 |
| `BusinessRules:PackagingOutOnDelivery` | bool | true | BE2.5 (spec 10.3 pod "Ghi PackagingLedger OUT nếu đóng khay"): bàn giao không gửi số khay → tự ghi OUT = suất khách nhận × , loại = loại bao bì của kết quả đóng gói của đơn, không có thì . false = chỉ ghi khi bàn giao… | BE2.5 |
| `BusinessRules:PackagingDefaultType` | string | "KHAY" | – | – |
| `BusinessRules:PackagingUnitsPerMeal` | decimal | 1m | – | – |
| `BusinessRules:PackagingUnitsPerMealByType` | Dictionary<string, decimal> | new(StringComparer.OrdinalIgnoreCase) | GH-2b (D-198, chốt theo ủy quyền 16/12/2026): số khay / hộp mỗi suất theo loại (mã danh mục PackagingType) – khay inox, hộp giữ nhiệt cá nhân 1 / suất; thùng giữ nhiệt chở chung nhiều suất (0,02 = 1 thùng / 50 suất). … | D-198 |

## Clients

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `Clients:KeyHash` | string? | – | – | – |
| `Clients:Enabled` | bool | true | – | – |

## CustomerImport

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `CustomerImport:MaxFileMb` | int | 5 | Dung lượng tối đa của file .xlsx (MB). | – |
| `CustomerImport:MaxCustomers` | int | 2000 | Số khách tối đa một lần nhập. | – |
| `CustomerImport:BackgroundThreshold` | int | 200 | Trên số khách này thì xác nhận nhập chạy nền (hàng đợi trong WebApi – Q3 anh duyệt 18/12), có tiến độ. | – |
| `CustomerImport:ExpireMinutes` | int | 60 | Kết quả kiểm tra giữ trong bộ nhớ máy chủ (phút) – quá hạn phải tải file lên lại. | – |

## DocumentStorage

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `DocumentStorage:RootPath` | string | "App_Data/DocumentFiles" | Thư mục gốc lưu tệp (tuyệt đối, hoặc tương đối với ContentRoot). Mặc định App_Data/DocumentFiles. | – |
| `DocumentStorage:MaxFileSizeMb` | int | 20 | Dung lượng tối đa 1 tệp (MB) – spec 2.4: 20 MB. | – |
| `DocumentStorage:AllowedExtensions` | List<string> | [".pdf", ".jpg", ".jpeg", ".png", ".xlsx", ".docx"] | Đuôi tệp được nhận (spec 2.4: pdf, jpg, png, xlsx, docx). Không bao giờ nhận tệp chạy được (.exe, .js, .html…) dù cấu hình. | – |
| `DocumentStorage:Categories` | List<string> | ["signature", "photo", "evidence", "contract", "health", … | Loại tài liệu (spec 2.4: signature, photo, evidence, contract, other). | – |

## Firebase

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `Firebase:ApiKey` | string? | – | – | – |
| `Firebase:AuthDomain` | string? | – | – | – |
| `Firebase:ProjectId` | string? | – | – | – |
| `Firebase:StorageBucket` | string? | – | – | – |
| `Firebase:MessagingSenderId` | string? | – | – | – |
| `Firebase:AppId` | string? | – | – | – |
| `Firebase:VapidKey` | string? | – | Khóa công khai Web Push (Cloud Messaging › Web Push certificates › Key pair). | – |
| `Firebase:ServiceAccountJson` | string? | – | BÍ MẬT: nội dung tệp khóa tài khoản dịch vụ (JSON) – để nguyên hoặc mã hóa base64 một dòng. Trống = không đẩy (hộp Thông báo vẫn chạy). | – |
| `Firebase:PushIntervalSeconds` | int | 20 | Vòng đẩy của container job chạy mỗi N giây. | – |
| `Firebase:PushWindowMinutes` | int | 4320 | PUSH-6: chỉ đẩy tin có THỜI ĐIỂM HIỆU LỰC (hết giờ yên lặng, hoặc lúc xếp hàng) trong N phút gần nhất – mặc định 3 ngày, đủ cho tin xếp tối thứ Sáu hẹn sáng thứ Hai và cho lúc container job ngừng lâu. Tin cũ hơn chỉ n… | – |
| `Firebase:PushBatch` | int | 200 | Tối đa N tin ĐẾN HẠN mỗi vòng (tin đang chờ giờ yên lặng không tính vào số này). | – |
| `Firebase:PushMaxRetry` | int | 6 | PUSH-6: đẩy lỗi tạm thời thì thử lại giãn dần 1 · 5 · 15 · 30 · 60 phút; quá N lần → tin chuyển Lỗi (vẫn hiện trong hộp). | – |
| `Firebase:PushSkipTemplates` | string[] | [] | PUSH-6: mặc định MỌI mẫu tin kênh WEB đều được đẩy ra điện thoại. Mẫu ghi ở đây chỉ vào hộp Thông báo (không đẩy). | – |
| `Firebase:MaxDevicesPerUser` | int | 5 | Mỗi tài khoản giữ tối đa N máy nhận thông báo (máy cũ nhất bị thu hồi). | – |

## Iot

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `Iot:ApiKeys` | List<string> | [] | Khóa API hợp lệ (header X-Api-Key) – mỗi cổng / thiết bị 1 khóa được. BÍ MẬT. | – |
| `Iot:MaxItemsPerRequest` | int | 500 | Tối đa N lần đo / request (spec: 500). | – |
| `Iot:RateLimitPerMinute` | int | 60 | Tối đa N request / phút / khóa (quá → HTTP 429). | – |
| `Iot:MaxAgeDays` | int | 7 | Lần đo cũ hơn N ngày → từ chối (gửi bù khi mất mạng vẫn nhận trong N ngày). | – |
| `Iot:MaxFutureMinutes` | int | 5 | Lần đo ở tương lai quá N phút (lệch đồng hồ thiết bị) → từ chối. | – |
| `Iot:MinTemperatureC` | decimal | -60m | Khoảng nhiệt độ hợp lý của cảm biến – ngoài khoảng coi là lỗi cảm biến, từ chối. | – |
| `Iot:MaxTemperatureC` | decimal | 150m | – | – |
| `Iot:MeasurementType` | string | "STORAGE" | TemperatureLog.MeasurementType mặc định (ReferenceLists TemperatureMeasurementType). | – |
| `Iot:Devices` | Dictionary<string, IotDeviceOptions> | new(StringComparer.OrdinalIgnoreCase) | Mã thiết bị (DeviceCode, không phân biệt hoa thường) → khu vực / vị trí kho. | – |

## Jobs

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `Jobs:Enabled` | bool | true | false = AppDelicare.Job không tự chạy (vẫn bấm tay được qua api/Job/Run). | – |
| `Jobs:At` | string? | – | Giờ chạy hằng ngày "HH:mm" (giờ VN). Trống = dùng giờ mặc định của job. | – |
| `Jobs:EverySeconds` | int? | – | BOT-OFF-1 (D-208 c, GAP-BOTOFF-1): chạy theo chu kỳ N giây thay cho giờ hằng ngày (bỏ qua ). Trống = dùng chu kỳ mặc định của job (0 = job hằng ngày). Nhỏ nhất 30 giây (vòng hỏi của AppDelicare.Job). Không lưu lịch tr… | D-208 |

## Knowledge

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `Knowledge:VaultPath` | string | "App_Data/Knowledge" | Thư mục gốc của kho; tương đối thì tính từ ContentRoot (như DocumentStorage). | – |
| `Knowledge:MaxNotesPerQuery` | int | 5 | Số ghi chú tối đa một lần tìm của agent (§7.8-4). | – |
| `Knowledge:SnippetLength` | int | 400 | Độ dài đoạn trích trả cho agent (ký tự). | – |
| `Knowledge:LogRetentionDays` | int | 90 | AI-12: nhật ký agent (96) quá số ngày này được gộp thành tóm tắt tháng. | – |
| `Knowledge:BriefKeepMonths` | int | 13 | AI-12: bản tin ngày (10 Ban GĐ/Bản tin) giữ số tháng này, cũ hơn chuyển Lưu trữ bản tin. | – |
| `Knowledge:SyncTwoWayTraining` | bool | – | AI-18: cho phép đồng bộ HAI CHIỀU thư mục 80 Đào tạo với Obsidian máy cá nhân (tools/kb-sync). Mặc định tắt – mọi thư mục chỉ một chiều (máy chủ → máy). | – |
| `Knowledge:AgentCanReadBod` | bool | – | AI-22.1 (D-141 g, §7.9 luật 3): agent được đọc BOD Bảo mật (khi người hỏi được cấp đích danh). Mặc định false – nội dung agent đọc được gửi tới nhà cung cấp mô hình AI. | D-141 |
| `Knowledge:MaxFileMb` | int | 20 | AI-22.2 (§7.9 luật 7): dung lượng tối đa 1 tệp gốc tải lên kho (MB). | – |
| `Knowledge:UserGuidePath` | string? | – | AI-22.3 (§7.11): thư mục nguồn Hướng dẫn sử dụng (docs/user-guide). Trống = tìm "docs/user-guide" đi ngược lên từ thư mục chạy (máy dev); Docker: /app/user-guide (mount chỉ đọc). | – |
| `Knowledge:ContractExpiryNoticeDays` | int | 30 | AI-22.5 (D-141 i): nhắc hợp đồng (khách / NCC / lao động) sắp hết hạn trước bao nhiêu ngày (thêm mốc 7 và 1 ngày). | D-141 |

## MasterImport

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `MasterImport:InitialLoadEnabled` | bool | – | Đang trong lần nạp đầu. Tắt → màn Nhập dữ liệu gốc không nạp được hợp đồng, giá suất, công thức, giá NCC, tồn đầu kỳ, khay hộp (kiểm ở máy chủ). | – |
| `MasterImport:MaxFileMb` | int | 20 | Dung lượng tối đa của tệp .xlsx (MB) – nginx MAX_UPLOAD_MB phải lớn hơn. | – |
| `MasterImport:EnvironmentLabel` | string? | – | Nhãn môi trường trên màn; trống = Production → "Hệ thống chạy thật", còn lại → "Bản thử". | – |
| `MasterImport:PriceDeviationPct` | decimal | 50m | Giá NCC lệch hơn số % này so với giá thấp nhất / cao nhất của NCC khác (cùng nguyên liệu, quy về ĐVT kho) → cần xác nhận + lý do. | – |
| `MasterImport:WasteSuspectBelowPct` | decimal | 1m | Hao hụt lớn hơn 0 và nhỏ hơn số % này → cần xác nhận (nghi gõ 0,15 thay vì 15). | – |
| `MasterImport:CheckCacheMinutes` | int | 30 | Kết quả kiểm tra giữ trong bộ nhớ để xem theo trang (phút); hết hạn tự kiểm lại từ tệp đã lưu. | – |

## Messaging

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `Messaging:MaxClaim` | int | 20 | Tối đa N dòng mỗi lần ClaimInbound / ClaimOutbound. | – |
| `Messaging:LeaseMinutes` | int | 5 | Dòng đang Processing / Sending quá N phút (container messaging chết giữa chừng) → được lấy lại. | – |
| `Messaging:RetryDelaysMinutes` | List<int> | [] | Giãn cách thử lại tin gửi lỗi (phút) theo số lần đã lỗi; hết danh sách = không thử nữa. Mặc định (để trống) = . Khởi tạo RỖNG vì binder cấu hình .NET NỐI mảng trong appsettings vào danh sách mặc định (thành 10 phần tử). | – |
| `Messaging:ConversationMaxPageSize` | int | 200 | Tối đa N bản ghi / trang của GetConversation. | – |
| `Messaging:LinkSigningKey` | string? | – | BOT-1.2 → AI-19: khóa ký mã liên kết Zalo khách (HMAC-SHA256, CustomerChannel) – BÍ MẬT ở env Messaging__LinkSigningKey (≥ 32 ký tự); trống = không tạo / nhận mã. | BOT-1.2 |
| `Messaging:QuietHours:Enabled` | bool | true | – | – |
| `Messaging:QuietHours:LeadMinutes` | int | 60 | – | – |
| `Messaging:QuietHours:DayStart` | string | "07:00" | – | – |
| `Messaging:QuietHours:DayEnd` | string | "21:00" | – | – |
| `Messaging:QuietHours:LookaheadDays` | int | 3 | Tìm ca kế tiếp trong N ngày; không có → coi như người không có phân ca. | – |
| `Messaging:Watch:BatchLateMinutes` | int | 15 | Mẻ chưa bắt đầu / chưa xong quá N phút so với kế hoạch → BATCH_LATE. | – |
| `Messaging:Watch:TripLateMinutes` | int | 10 | Xe chưa xuất phát quá N phút so với giờ dự kiến → TRIP_NOT_DEPARTED. | – |
| `Messaging:Watch:StopLateMinutes` | int | 15 | Điểm giao chưa đến quá N phút so với giờ dự kiến → STOP_LATE. | – |
| `Messaging:Watch:NotCheckedInMinutes` | int | 15 | Chưa vào ca quá N phút sau giờ bắt đầu → NOT_CHECKED_IN (1 tin / ca, gom danh sách). | – |
| `Messaging:Watch:ComplaintSlaWarnMinutes` | int | 60 | Phản ánh còn ≤ N phút tới hạn SLA → COMPLAINT_SLA (lần 2 khi đã quá hạn). | – |
| `Messaging:Watch:ApprovalOverdueEscalateHours` | int | 24 | Duyệt quá hạn: quá hạn → người duyệt của cấp; quá thêm N giờ → nhóm (bot DH). | – |
| `Messaging:Watch:ApprovalOverdueGroups` | List<string> | [] | Chưa có dữ liệu "cấp trên trực tiếp" → nhóm quyền theo tên (PROPOSED: COO). Khởi tạo rỗng (binder nối mảng). | – |
| `Messaging:Watch:ApprovalOverdueTopGroups` | List<string> | [] | BIZ-1.6 (D-77 f): bậc 3 – quá thêm ApprovalOverdueEscalateHours nữa (mặc định tổng 48 giờ sau hạn) → nhóm này (mặc định CEO). | BIZ-1.6 |
| `Messaging:ApprovalDigestHour` | int | 18 | APR-1.7 (D-81): giờ gửi tin tổng hợp duyệt cuối ngày (giờ VN, 0–23; &lt; 0 = tắt). Gửi ở lần RunWatch đầu tiên từ giờ này, 1 lần / người / ngày. | APR-1.7 |

## Integration

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `Integration:Misa:ProductByMeal` | Dictionary<string, string> | – | Buổi / loại suất Delicare → mã thành phẩm AMIS (SANG, TRUA, TOI, DEM; COM_SUAT = cơm suất bán lẻ). | – |
| `Integration:Misa:WarehouseMap` | Dictionary<string, string> | new(StringComparer.OrdinalIgnoreCase) | Kho Delicare (mã hoặc tên) → mã kho AMIS. Nhiều kho cùng 1 mã AMIS → chuyển kho nội bộ giữa chúng không gửi sang AMIS. | – |
| `Integration:Misa:ReasonCodes` | Dictionary<string, string> | new(StringComparer.OrdinalIgnoreCase) | Lý do xuất / nhập Delicare → mã lý do (diễn giải) trên AMIS (vd. PRODUCTION, PACKAGING, WASTE, ADJUSTMENT, RETURN). | – |
| `Integration:Misa:ExcelColumns` | Dictionary<string, List<string>> | new(StringComparer.OrdinalIgnoreCase) | ACC-2 (D-131 e): cột Excel theo mẫu "Thêm bằng Excel" của AMIS – loại chứng từ (SALE, PURCHASE, ISSUE, FG_IN, FG_OUT, STOCK_OTHER) → ["Tiêu đề cột:trường"] (trường: date, number, desc, objectCode, objectName, code, na… | D-131 |
| `Integration:Misa:CloseDueDay` | int | 10 | ACC-4 (D-131 h): hạn khóa kỳ = ngày N tháng sau (10); bot nhắc Kế toán từ ngày N (5) nếu kỳ trước chưa khóa. | D-131 |
| `Integration:Misa:CloseRemindFromDay` | int | 5 | – | – |
| `Integration:Misa:VoucherCacheSeconds` | int | 60 | ACC-UI-1 (D-204 f): đệm chứng từ của kỳ (giây) – mở Chứng từ kế toán / Chốt sổ tháng nhanh; xóa khi tải Excel / đánh dấu / ghi nhận bảng kê. 0 = không đệm. | D-204 |
| `Integration:Misa:SnapshotKeep` | int | 30 | Danh mục AMIS lưu tối đa N bản chụp (cũ hơn vẫn còn trong tài liệu đính kèm, chỉ không đọc). | – |
| `Integration:Misa:PrepConversionEnabled` | bool | – | KHO-3.2 (D-182 j): chứng từ "Chuyển đổi sơ chế" (xuất mã nhận / nhập mã sơ chế cùng tổng tiền) – tắt tới khi Kế toán xác nhận cách hạch toán (PROPOSED – BA/PO CONFIRM). | D-182 |

## Permissions

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `Permissions:CacheMinutes` | int | 5 | Thời gian cache quyền của mỗi user (phút). | – |

## PurchasePlan

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `PurchasePlan:Enabled` | bool | true | Tắt cả job lập đề nghị tự động (màn vẫn xem được, bấm tay vẫn chạy). | – |
| `PurchasePlan:RunTimes` | string[] | [] | Giờ job lập / cập nhật đề nghị mua cho phần đến hạn đặt (lần 1 = job PurchasePlan 14:00, lần 2 = job PurchasePlanEvening 20:15 – từ ngày kia trở đi, lần 3 = job PurchasePlanSupplement 19:30 – bổ sung trước giờ chốt NC… | – |
| `PurchasePlan:SendTime` | string | "15:00" | Giờ nhắc gửi đơn mua đã duyệt cho NCC (KD-1.6: Mua hàng sao chép tin + ghi đã gửi; đơn duyệt sau giờ này nhắc ngay khi duyệt). | – |
| `PurchasePlan:AutoSend` | bool | true | Gọi kênh tích hợp gửi NCC khi nhắc (KD-1.6: kênh LOG chỉ "giả lập gửi", không ghi Đã gửi NCC; false = chỉ nhắc). | – |
| `PurchasePlan:SubstituteMinSavingPct` | decimal | 5m | Thay thế rẻ hơn (giá trên 1 kg dùng được) ít nhất % này mới dùng; chênh ít hơn giữ nguyên liệu chuẩn. | – |
| `PurchasePlan:TolerancePct` | decimal | 10m | Đề nghị do hệ thống lập: số lượng ≤ nhu cầu tính × (1 + % này) mới coi là đúng định mức. | – |
| `PurchasePlan:SplitMaxCorrectionPct` | decimal | 15m | Chia NCC: tỷ lệ lần này = mục tiêu + (mục tiêu − lũy kế tháng), chặn trong ± số điểm này. | – |
| `PurchasePlan:SupplierConfirmHours` | int | 12 | Đơn đã gửi mà NCC chưa xác nhận trước giờ giao ít hơn số giờ này → bot báo Mua hàng. | – |
| `PurchasePlan:AutoSubmit` | bool | – | Tự gửi duyệt đề nghị do job lập (false = để Nháp cho người mua gửi). | – |
| `PurchasePlan:SupplierCutoffTime` | string | "20:00" | KD-1.7 (D-165 bổ sung 2): giờ chốt đặt NCC ngày trước ngày giao (HH:mm) – sau giờ này không lập đề nghị gửi NCC cho ngày mai (job 20:15, MRP 20:30). | D-165 |
| `PurchasePlan:DecreaseNotifyPct` | decimal | 10m | KD-1.7 s5: dòng đơn mua đã gửi dư ≥ % này so với nhu cầu tính lại → thẻ việc "báo NCC giảm trước 20:00"; dưới ngưỡng giữ nguyên. | – |

## ReferenceLists

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `ReferenceLists:Lists` | Dictionary<string, List<ReferenceItem>> | new(StringComparer.OrdinalIgnoreCase) | – | – |

## SystemUsers

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `SystemUsers:JobUserId` | string? | – | User.Id của tài khoản system (seed DB/seed/SystemUser_seed.sql). Trống = job không được ghi. | – |

## TaxCodeLookup

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `TaxCodeLookup:Enabled` | bool | – | Bật nút Tra cứu MST trên form khách hàng. | – |
| `TaxCodeLookup:Provider` | string | "Stub" | Nhà cung cấp – hiện chỉ có "Stub" (PROPOSED – anh chọn nhà cung cấp thật). | – |

## Zalo

| Khóa | Kiểu | Mặc định | Ý nghĩa | Task |
|---|---|---|---|---|
| `Zalo:BotCode` | string | "ZALO_KH" | Mã bot khách (BotConfiguration.BotCode, kênh ProviderCode ZALO). | – |
| `Zalo:AppId` | string? | – | App id của ứng dụng Zalo (không bí mật). | – |
| `Zalo:AppSecret` | string? | – | Khóa bí mật ứng dụng – đặt bằng biến môi trường Zalo__AppSecret. | – |
| `Zalo:RefreshToken` | string? | – | Token làm mới KHỞI TẠO (lần đầu sau khi cấp quyền OA) – biến môi trường Zalo__RefreshToken; sau đó dùng token lưu mã hóa trong DB. | – |
| `Zalo:TokenUrl` | string | "https://oauth.zaloapp.com/v4/oa/access_token" | – | – |
| `Zalo:LinkCodeHours` | int | 72 | Hạn mã liên kết khách (giờ) – KD gửi mã cho người liên hệ qua email / điện thoại. | – |
| `Zalo:MaxReplyLength` | int | 1900 | Độ dài tối đa 1 tin trả lời (Zalo giới hạn 2.000 ký tự). | – |
