namespace AppDelicare.Model.Option
{
    /// <summary>
    /// AI-2 (D-133): công tắc + giới hạn của Trợ lý AI (ToolGateway). Mục cấu hình <c>Agent</c>.
    /// Khóa từng agent KHÔNG ở đây: biến môi trường có tên ghi ở <c>BotConfiguration.SecretReference</c> (vd <c>AGENT_KEY_WH</c>).
    /// </summary>
    public sealed class AgentOptions
    {
        public const string Section = "Agent";

        /// <summary>Tắt hết agent (ToolGateway trả 503) – nghiệp vụ lõi vẫn chạy đúng giờ.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>Chặn mọi công cụ ghi <c>propose_*</c> (chỉ đọc).</summary>
        public bool ReadOnly { get; set; }

        /// <summary>Số lời gọi tối đa / phút / agent (vượt → 429). 0 = không giới hạn.</summary>
        public int RateLimitPerMinute { get; set; } = 60;

        /// <summary>Số dòng tối đa một công cụ đọc trả về (AI-3).</summary>
        public int MaxRows { get; set; } = 50;

        /// <summary>Mã bot Telegram nơi người hỏi liên kết (tra <c>X-On-Behalf-Of</c>); trống = mọi kênh Telegram.</summary>
        public string? AskingBotCode { get; set; }


        /// <summary>AI-9: hạn xác nhận đề xuất ghi của agent (phút) – quá hạn đề xuất bị hủy, agent đề xuất lại.</summary>
        public int ProposalTtlMinutes { get; set; } = 15;

        /// <summary>AI-4: webhook API server Hermes nhận sự kiện gấp; trống = tắt.</summary>
        public string? HermesWebhookUrl { get; set; }

        /// <summary>Thời hạn chờ webhook Hermes (giây) – quá hạn thì bỏ qua, nghiệp vụ vẫn chạy.</summary>
        public int WebhookTimeoutSeconds { get; set; } = 3;

        /// <summary>AI-6: tệp lịch chạy agent (một nguồn cho màn Lịch chạy + cron Hermes); tương đối = tìm từ ContentRoot lên 5 cấp (Docker: gắn thư mục app-delicare-agents).</summary>
        public string SchedulesFile { get; set; } = "app-delicare-agents/schedules.json";

        /// <summary>AI-13 (D-133 PROPOSED – anh điền): ngân sách chi phí AI / tháng (VND); trống / 0 = không cảnh báo ngân sách.</summary>
        public decimal? MonthlyBudget { get; set; }

        /// <summary>AI-13: tỷ giá quy đổi chi phí Hermes báo bằng USD sang VND.</summary>
        public decimal UsdToVnd { get; set; } = 25500m;

        /// <summary>AI-13: ngưỡng % ngân sách tháng gửi cảnh báo CEO / FIN-IT (một lần / tháng; tới 100% gửi thêm một lần).</summary>
        public decimal CostAlertPct { get; set; } = 80m;

        /// <summary>AI-14: API server Hermes kiểu OpenAI cho chat trên web, gồm /v1 (vd http://hermes-vivi:8642/v1); trống = chat tắt, màn báo tiếng Việt.</summary>
        public string? HermesApiUrl { get; set; }

        /// <summary>AI-15: agent ở container Hermes khác → URL riêng theo mã (vd KITCHEN → http://hermes-van-hanh:8642/v1). Không có mục → HermesApiUrl.</summary>
        public Dictionary<string, string> HermesApiUrlByAgent { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>AI-14: TÊN biến môi trường giữ khóa gọi API Hermes (không ghi khóa ở đây).</summary>
        public string HermesApiKeyEnv { get; set; } = "HERMES_API_KEY";

        /// <summary>AI-14: thời gian chờ Hermes trả lời 1 câu chat (giây).</summary>
        public int ChatTimeoutSeconds { get; set; } = 60;

        /// <summary>AI-25.4 (D-143): thêm 2–3 dòng nhận xét AI (Vivi) cuối bản tin dựng bằng mẫu – mặc định false (bản tin 0 token).</summary>
        public bool BriefingAiComment { get; set; }

        /// <summary>AI-25.4: bật bản tin dựng bằng mẫu (ban-tin.yaml – 5 job Briefing*) thay bản tin bot cũ MorningBrief / DailyReport / KnowledgeBrief*; false = quay về bản tin cũ.</summary>
        public bool TemplateBriefings { get; set; } = true;

        /// <summary>AI-25.5 (D-143): cảnh báo mức cao do AgentEventPump gửi (mỗi 5′) thêm 2–3 dòng nhận xét AI (Vivi) – mặc định false (0 token).</summary>
        public bool EventAiAnalysis { get; set; }

        /// <summary>AI-25.5: chu kỳ AgentEventPump trong AppDelicare.Job (phút, 1–60).</summary>
        public int EventPumpMinutes { get; set; } = 5;

        /// <summary>AI-25.7 (D-151 a): tổng chi phí tháng ≥ % này của ngân sách (Agent:MonthlyBudget hoặc mức đã nâng ở tab Sử dụng &amp; chi phí) → ToolGateway + Agent/Chat từ chối chat AI;
        /// Hỏi nhanh, bản tin mẫu, Job vẫn chạy. 0 = không chặn.</summary>
        public decimal BudgetHardStopPct { get; set; } = 100m;

        /// <summary>AI-25.7 (D-151 b): đơn giá theo mô hình (USD / 1 triệu token) – Hermes báo token → chi phí = token × đơn giá (khóa so khớp đúng tên hoặc tiền tố tên mô hình);
        /// mô hình không có trong bảng → dùng chi_phi Hermes báo.</summary>
        public Dictionary<string, AgentModelPrice> Pricing { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>AI-25.7 (D-151 d): mô hình cho chat (web + bot Trợ lý) – gửi Hermes header X-Delicare-Model; Hermes đặt model.default theo HERMES_MODEL_DEFAULT.</summary>
        public string ChatModel { get; set; } = "claude-sonnet-5-5";

        /// <summary>AI-25.7 (D-151 d): mô hình mặc định cho việc theo lịch mode: ai (cron Hermes – gen-cron.mjs ghim --model; mục lịch có "model" riêng thì theo mục).</summary>
        public string ScheduleModel { get; set; } = "claude-haiku-5-5";

        /// <summary>AI-SUB-2: cách toolgateway gọi model cho lõi trợ lý (KHÔNG đổi nơi trả lời) – <c>ApiKey</c> (mặc định, mọi máy chủ test / production: SDK Anthropic + ANTHROPIC_API_KEY)
        /// hoặc <c>Subscription</c> (CHỈ máy dev: cầu nối Claude Agent SDK trên máy {LocalSdkUrl}/model-turn, đăng nhập gói subscription của chính người đó; chi phí ghi subscription:&lt;model&gt;, 0 đ).
        /// Subscription chỉ có hiệu lực khi môi trường Development và <see cref="LocalSdkUrl"/> là localhost – còn lại tự về ApiKey + ghi log cảnh báo.</summary>
        public string ModelAccess { get; set; } = AgentModelAccess.ApiKey;

        /// <summary>AI-28.11 (D-214): nơi trả lời câu hỏi AI trên web / bản tin / cảnh báo: <c>ToolGateway</c> (lõi trợ lý mới – <c>Agent:Assistant:Url</c>/v1) ·
        /// <c>Hermes</c> (cũ – HermesApiUrl / HermesApiUrlByAgent) · <c>Off</c> (chỉ câu nhanh, 0 token). Giá trị lạ → ToolGateway.
        /// Zalo (CSKH) KHÔNG theo công tắc này – luôn dùng Hermes (D-214 e). AI-SUB-2: ModelAccess không đổi nơi trả lời – chỉ đổi cách toolgateway gọi model.</summary>
        public string ChatBackend { get; set; } = AgentChatBackend.ToolGateway;

        /// <summary>AI-SUB-2: địa chỉ cầu nối Agent SDK trên máy (tools/agent-sdk-bridge, gồm /v1) – toolgateway gọi {LocalSdkUrl}/model-turn (1 lượt model) khi ModelAccess = Subscription.</summary>
        public string LocalSdkUrl { get; set; } = "http://127.0.0.1:8650/v1";

        /// <summary>AI-26 (D-153 e): tiền tố mã màn → agent khung trợ lý nổi chọn sẵn (khớp tiền tố dài nhất; không khớp → VIVI – Trợ lý điều hành).</summary>
        public Dictionary<string, string> RouteAgents { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>AI-26 (D-153 c): phản hồi trung bình (giây) quá ngưỡng này → bảng giám sát báo agent "Chậm".</summary>
        public double MonitorSlowSeconds { get; set; } = 8;

        /// <summary>AI-26 (D-153 h): số lượt lỗi của 1 agent trong <see cref="AlertErrorWindowMinutes"/> → bot báo FIN-IT; 0 = tắt cảnh báo lỗi.</summary>
        public int AlertErrorCount { get; set; } = 3;

        public int AlertErrorWindowMinutes { get; set; } = 60;

        /// <summary>AI-26 (D-153 h): phản hồi trung bình &gt; số giây này trong <see cref="AlertSlowWindowMinutes"/> (≥ <see cref="AlertSlowMinTurns"/> lượt) → bot báo FIN-IT; 0 = tắt.</summary>
        public double AlertSlowSeconds { get; set; } = 15;

        public int AlertSlowWindowMinutes { get; set; } = 30;

        public int AlertSlowMinTurns { get; set; } = 3;

        /// <summary>AI-26: địa chỉ web (vd https://erp.delicare.vn) – cảnh báo bot kèm nút mở khung chi tiết agent; trống = không có nút.</summary>
        public string? WebBaseUrl { get; set; }

        /// <summary>AI-28.2 (D-214 b): lõi trợ lý gọi thẳng Claude trong toolgateway (thay Hermes).</summary>
        public AssistantOptions Assistant { get; set; } = new();

        /// <summary>AI-28.8 (D-214 i): hạn mức trợ lý theo phòng ban / người dùng (tính bằng tiền, đặt ở tab Chi phí &amp; hạn mức).</summary>
        public AgentQuotaOptions Quota { get; set; } = new();

        /// <summary>AI-29.1 (D-216): tệp Excel / CSV người dùng đính cho trợ lý – lưu trong DocumentStorage:RootPath/assistant-files, không bảng.</summary>
        public AgentFileOptions Files { get; set; } = new();
    }

    /// <summary>AI-29.1 (D-216 a, i): Agent:Files:* – giới hạn tệp trợ lý phân tích. Giá trị PROPOSED – BA/PO CONFIRM.</summary>
    public sealed class AgentFileOptions
    {
        /// <summary>Dung lượng tối đa 1 tệp (MB) – D-216 a: 20 MB.</summary>
        public int MaxFileSizeMb { get; set; } = 20;

        /// <summary>Tự xóa tệp (cả bản đánh dấu) sau số ngày này – D-216 i: 7 ngày (job AssistantFilePurge).</summary>
        public int RetentionDays { get; set; } = 7;

        /// <summary>Chặn tệp nén bất thường: tổng dung lượng sau giải nén tối đa (MB).</summary>
        public int MaxUnzippedMb { get; set; } = 200;

        /// <summary>Tỷ lệ nén tối đa của 1 phần trong tệp .xlsx (bom nén có tỷ lệ hàng nghìn lần).</summary>
        public int MaxCompressionRatio { get; set; } = 200;

        /// <summary>Số sheet tối đa đọc.</summary>
        public int MaxSheets { get; set; } = 30;

        /// <summary>Số ô có dữ liệu tối đa đọc (mọi sheet cộng lại).</summary>
        public int MaxCells { get; set; } = 1_000_000;

        /// <summary>Số tệp tối đa mỗi người đang giữ (tệp cũ nhất tự xóa khi vượt).</summary>
        public int MaxFilesPerUser { get; set; } = 20;

        /// <summary>Số dòng tối đa 1 công cụ tep_* trả về cho model (còn lại báo "còn N dòng").</summary>
        public int MaxRowsToModel { get; set; } = 40;

        /// <summary>Job dọn tệp quá hạn chạy mỗi N giờ (AppDelicare.Job – AssistantFilePurgeHost).</summary>
        public int PurgeHours { get; set; } = 6;
    }

    /// <summary>AI-28.8 (D-214 i): Agent:Quota:* – mức báo, chặn hẳn (tùy chọn, mặc định tắt), tháng đầu chỉ cảnh báo.</summary>
    public sealed class AgentQuotaOptions
    {
        /// <summary>Đã dùng ≥ % này của hạn mức (người hoặc phòng ban) → báo người hỏi 1 lần / tháng.</summary>
        public decimal WarnPct { get; set; } = 80m;

        /// <summary>true = ≥ 100 % hạn mức thì chặn hẳn câu hỏi AI (câu hỏi nhanh vẫn dùng được). Mặc định false: ≥ 100 % chỉ còn model mặc định (Haiku) + câu hỏi nhanh.</summary>
        public bool HardBlock { get; set; }

        /// <summary>Tháng đầu tiên có hạn mức chỉ cảnh báo (không hạ model, không chặn) – để quen số liệu.</summary>
        public bool FirstMonthWarnOnly { get; set; } = true;
    }

    /// <summary>
    /// AI-28.2 (D-214): cấu hình lõi trợ lý trong toolgateway – Agent:Assistant:*. Tên model / giới hạn không ghi cứng trong logic.
    /// Khóa Claude CHỈ ở toolgateway (biến môi trường tên <see cref="ApiKeyEnv"/>), không ghi ở đây.
    /// </summary>
    public sealed class AssistantOptions
    {
        /// <summary>Model mặc định cho tra cứu (D-214 g: Haiku trước).</summary>
        public string DefaultModel { get; set; } = "claude-haiku-5-5";

        /// <summary>Model bậc trên (phân tích, nhiều nguồn, lệnh ghi; Haiku xin chuyển) – AI-28.5.</summary>
        public string StrongModel { get; set; } = "claude-sonnet-5-5";

        /// <summary>AI-28.5 (D-214 g): model cao nhất – CHỈ khi người có quyền Sửa mục Trợ lý chọn "Phân tích sâu nhất".</summary>
        public string TopModel { get; set; } = "claude-opus-5-5";

        /// <summary>AI-28.5: model mặc định đã gọi công cụ đủ số vòng này mà chưa xong → chuyển model bậc trên (giữ kết quả công cụ đã có).</summary>
        public int EscalateAfterToolRounds { get; set; } = 3;

        /// <summary>AI-28.5: mảng việc dùng thẳng model bậc trên (Haiku chưa đạt nghiệm thu AI-28.10) – mã agent, vd ["PLAN","ACC"].</summary>
        public List<string> StrongAreas { get; set; } = [];

        /// <summary>AI-28.5: cụm từ (viết không dấu, chữ thường) trong câu hỏi → vào thẳng model bậc trên (phân tích, so sánh nhiều nguồn). Không thêm lượt AI để phân loại.</summary>
        public List<string> StrongKeywords { get; set; } = ["phan tich", "so sanh", "danh gia", "nguyen nhan", "xu huong", "vi sao", "tai sao", "giai thich"];

        /// <summary>AI-28.5: mức suy nghĩ của model bậc trên / cao nhất (low · medium · high); trống = mặc định của model.</summary>
        public string StrongEffort { get; set; } = "medium";

        /// <summary>Trần số vòng gọi model trong 1 câu hỏi (mỗi vòng có thể gọi nhiều công cụ). Hết vòng → buộc trả lời bằng dữ liệu đã có.</summary>
        public int MaxRounds { get; set; } = 6;

        /// <summary>Trần token ra mỗi lần gọi model.</summary>
        public int MaxOutputTokens { get; set; } = 1500;

        /// <summary>Tổng thời gian chờ 1 câu hỏi (giây, 5–300).</summary>
        public int TimeoutSeconds { get; set; } = 60;

        /// <summary>Số câu hỏi chạy cùng lúc – toàn hệ thống / mỗi người.</summary>
        public int MaxConcurrent { get; set; } = 8;

        public int MaxConcurrentPerUser { get; set; } = 2;

        /// <summary>Trần ký tự 1 kết quả công cụ gửi model – quá thì bớt dòng của danh sách (giữ JSON hợp lệ) kèm "còn N dòng".</summary>
        public int ToolResultMaxChars { get; set; } = 12000;

        /// <summary>Số lượt lịch sử tối đa nhận từ api (mỗi lượt user / assistant).</summary>
        public int HistoryTurns { get; set; } = 20;

        /// <summary>Số lần SDK tự thử lại khi Claude quá tải / lỗi mạng.</summary>
        public int MaxRetries { get; set; } = 2;

        /// <summary>TÊN biến môi trường giữ khóa Claude (chỉ toolgateway).</summary>
        public string ApiKeyEnv { get; set; } = "ANTHROPIC_API_KEY";

        /// <summary>TÊN biến môi trường giữ Bearer nội bộ api → toolgateway; trống / không đặt = không đòi Bearer (vé người hỏi vẫn bắt buộc).</summary>
        public string ChatKeyEnv { get; set; } = "HERMES_API_KEY";

        /// <summary>AI-28.4: chỉ dẫn mảng việc nạp giữa cuộc bằng tin hệ thống (Haiku 5.5 / Sonnet 5.5 hỗ trợ). false = gắn chữ sau kết quả công cụ (model cũ không nhận tin hệ thống giữa cuộc).</summary>
        public bool MidSystemMessages { get; set; } = true;

        /// <summary>AI-28.4: số mảng việc tối đa nạp sẵn theo màn đang mở.</summary>
        public int MaxScreenAreas { get; set; } = 2;

        /// <summary>AI-28.7: địa chỉ toolgateway cho việc nền AI của <c>AppDelicare.Job</c> (vd <c>http://toolgateway:8080</c>); trống = 4 việc AI theo lịch bỏ qua, ghi nhật ký.</summary>
        public string Url { get; set; } = string.Empty;

        /// <summary>AI-28.7: thời gian chờ 1 việc nền AI (giây, 30–900) – dài hơn câu hỏi trên web vì việc nền đọc nhiều tài liệu.</summary>
        public int JobTimeoutSeconds { get; set; } = 300;
    }

    /// <summary>AI-28.11: giá trị Agent:ChatBackend.</summary>
    public static class AgentChatBackend
    {
        public const string ToolGateway = "ToolGateway";
        public const string Hermes = "Hermes";
        public const string Off = "Off";

        public static string Of(AgentOptions o) =>
            string.Equals(o.ChatBackend?.Trim(), Hermes, StringComparison.OrdinalIgnoreCase) ? Hermes
            : string.Equals(o.ChatBackend?.Trim(), Off, StringComparison.OrdinalIgnoreCase) ? Off
            : ToolGateway;
    }

    /// <summary>AGENT-SUB-1: giá trị Agent:ModelAccess.</summary>
    public static class AgentModelAccess
    {
        public const string ApiKey = "ApiKey";
        public const string Subscription = "Subscription";

        public static bool IsSubscription(AgentOptions o) => string.Equals(o.ModelAccess, Subscription, StringComparison.OrdinalIgnoreCase);

        /// <summary>Chuẩn hóa <see cref="AgentOptions.ModelAccess"/>: Subscription chỉ giữ khi môi trường Development VÀ LocalSdkUrl là localhost;
        /// ngược lại đặt ApiKey và trả lý do (để ghi log). Giá trị lạ → ApiKey.</summary>
        public static string? Normalize(AgentOptions o, string? environmentName)
        {
            if (!IsSubscription(o))
            {
                o.ModelAccess = ApiKey;
                return null;
            }
            string? why = !string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase) ? $"môi trường {environmentName} không phải Development"
                : !IsLoopback(o.LocalSdkUrl) ? $"Agent:LocalSdkUrl {o.LocalSdkUrl} không phải localhost" : null;
            o.ModelAccess = why == null ? Subscription : ApiKey;
            return why;
        }

        /// <summary>Địa chỉ chỉ trên máy (127.0.0.1 / localhost / ::1).</summary>
        public static bool IsLoopback(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.IsLoopback || string.Equals(u.Host, "localhost", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>AI-25.7: đơn giá 1 mô hình (USD / 1 triệu token).</summary>
    public sealed class AgentModelPrice
    {
        public decimal InputPerMTok { get; set; }
        public decimal OutputPerMTok { get; set; }
        /// <summary>AI-28.5 (D-214 h): ghi đệm (5 phút) – trống = 1,25 × giá vào (tỉ lệ công bố của Anthropic).</summary>
        public decimal? CacheWritePerMTok { get; set; }
        /// <summary>AI-28.5: đọc đệm – trống = 0,1 × giá vào (tỉ lệ chung; Sonnet / Opus 5.5 có giá riêng – ghi trong cấu hình).</summary>
        public decimal? CacheReadPerMTok { get; set; }

        public decimal CacheWrite => CacheWritePerMTok ?? InputPerMTok * 1.25m;
        public decimal CacheRead => CacheReadPerMTok ?? InputPerMTok * 0.1m;
    }
}
