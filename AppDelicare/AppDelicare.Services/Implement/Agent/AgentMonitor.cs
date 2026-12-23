using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Knowledge;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement.Agent
{
    /// <summary>AI-26.4 (D-153 d): 1 lượt hỏi đáp (web / khung nổi / bot / theo lịch) – đã lọc theo quyền người xem.</summary>
    public sealed class AgentQaRowModel
    {
        public string CorrelationId { get; set; } = string.Empty;
        public DateTime At { get; set; }
        public string Agent { get; set; } = string.Empty;
        public string AgentName { get; set; } = string.Empty;
        /// <summary>WEB (tab Chat) · PANEL (khung trợ lý nổi) · BOT (Telegram – chỉ lượt cũ trước D-208) · ZALO · LICH (theo lịch).</summary>
        public string Channel { get; set; } = "WEB";
        public string? Asker { get; set; }
        public bool Mine { get; set; }
        /// <summary>Câu hỏi (≤ 300 ký tự). Lượt qua bot / trước AI-26 không lưu nội dung → null.</summary>
        public string? Question { get; set; }
        /// <summary>Trích câu trả lời (≤ 700 ký tự, đã bỏ chi tiết kỹ thuật).</summary>
        public string? Answer { get; set; }
        /// <summary>ok = trả lời được · nodata = thiếu dữ liệu · deny = ngoài quyền · err = lỗi (BUSINESS_RULES AI-26).</summary>
        public string Result { get; set; } = "ok";
        /// <summary>up / down / null.</summary>
        public string? Vote { get; set; }
        public string? Reason { get; set; }
        public double? Seconds { get; set; }
        public string? Conv { get; set; }
        /// <summary>Chức năng đã gọi – tên nghiệp vụ (mô tả công cụ).</summary>
        public List<string> ListTool { get; set; } = [];
        /// <summary>Tên kỹ thuật công cụ – chỉ người có quyền Sửa Trung tâm Agent (Chi tiết kỹ thuật).</summary>
        public List<string>? ListToolCode { get; set; }
        public string? ErrorNote { get; set; }
    }

    public sealed class AgentMonitorAgentModel
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Serves { get; set; } = string.Empty;
        public string Color { get; set; } = string.Empty;
        public int Wave { get; set; }
        /// <summary>ok = hoạt động tốt · slow = phản hồi chậm · err = có lỗi công cụ · off = chưa bật.</summary>
        public string State { get; set; } = "off";
        public int Questions { get; set; }
        public int Errors24h { get; set; }
        public List<int> ListTrend { get; set; } = [];
        public decimal? OkPct { get; set; }
        public decimal? UpPct { get; set; }
        public double? AvgSeconds { get; set; }
        public DateTime? LastAt { get; set; }
        public string? LastWho { get; set; }
        /// <summary>AI-28.9 (D-215 g): câu hỏi nhanh (không dùng AI) của mảng trong kỳ; Questions = câu dùng AI.</summary>
        public int QuickRuns { get; set; }
        /// <summary>Chi phí AI của mảng trong kỳ – null khi người xem không có quyền Chi phí &amp; hạn mức.</summary>
        public decimal? CostVnd { get; set; }
    }

    public sealed class AgentMonitorKpiModel
    {
        public int Questions { get; set; }
        public int PrevQuestions { get; set; }
        public int Askers { get; set; }
        public decimal? OkPct { get; set; }
        public decimal? NodataPct { get; set; }
        public int Nodata { get; set; }
        public decimal? DenyPct { get; set; }
        public decimal? ErrPct { get; set; }
        public decimal? UpPct { get; set; }
        public int Votes { get; set; }
        public int Down { get; set; }
        public double? AvgSeconds { get; set; }
        public string? SlowestAgent { get; set; }
        public double? SlowestSeconds { get; set; }
        /// <summary>AI-28.9 (D-215 g): câu hỏi nhanh trong kỳ (0 token).</summary>
        public int QuickRuns { get; set; }
        /// <summary>Câu AI có ghi chi phí · trong đó chỉ dùng model cơ bản (Haiku tự xong, không chuyển bậc).</summary>
        public int CostTurns { get; set; }
        public int FastTurns { get; set; }
        public decimal? FastPct { get; set; }
        /// <summary>Chi phí AI trong kỳ (đ) – null khi không có quyền Chi phí &amp; hạn mức (% ngân sách tháng: Agent/GetCost).</summary>
        public decimal? CostVnd { get; set; }
    }

    public sealed class AgentHealthModel
    {
        /// <summary>ok / warn / bad.</summary>
        public string State { get; set; } = "ok";
        public string Label { get; set; } = string.Empty;
        /// <summary>Máy chủ agent: ok / bad / idle (chưa có lượt 24 giờ) / off (chưa cấu hình).</summary>
        public string Server { get; set; } = "idle";
        /// <summary>Cổng dữ liệu (ToolGateway): ok / bad / idle.</summary>
        public string Gateway { get; set; } = "idle";
        public int Errors24h { get; set; }
        public List<AgentCountModel> ListErrAgent { get; set; } = [];
        public int SchedRuns { get; set; }
        public int SchedOn { get; set; }
    }

    public sealed class AgentCountModel
    {
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Count { get; set; }
        public int Errors { get; set; }
    }

    public sealed class AgentMonitorModel
    {
        public string Period { get; set; } = "today";
        public DateTime From { get; set; }
        public DateTime GeneratedAt { get; set; }
        public AgentHealthModel Health { get; set; } = new();
        public AgentMonitorKpiModel Kpi { get; set; } = new();
        public List<AgentMonitorAgentModel> ListAgent { get; set; } = [];
        public int ImproveCount { get; set; }
        public List<AgentQaRowModel> ListImprove { get; set; } = [];
        public List<AgentCountModel> ListTop { get; set; } = [];
        /// <summary>true = xem câu hỏi của mọi người (quyền Nhật ký agent); false = chỉ câu của chính mình.</summary>
        public bool AllAskers { get; set; }
    }

    public sealed class AgentHistoryRequest
    {
        public string? Agent { get; set; }
        /// <summary>all / down / nodata / err / deny / ok.</summary>
        public string? Filter { get; set; }
        public string? Q { get; set; }
        public int Page { get; set; } = 1;
        public int Days { get; set; } = 30;
    }

    public sealed class AgentHistoryModel
    {
        public int Total { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public Dictionary<string, int> Counts { get; set; } = [];
        public List<AgentQaRowModel> ListRow { get; set; } = [];
        public bool AllAskers { get; set; }
    }

    public sealed class AgentQaDetailModel
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Serves { get; set; } = string.Empty;
        public string Purpose { get; set; } = string.Empty;
        public string Writes { get; set; } = string.Empty;
        public string Color { get; set; } = string.Empty;
        public string State { get; set; } = "off";
        public bool Active { get; set; }
        public AgentMonitorKpiModel Today { get; set; } = new();
        public int Errors24h { get; set; }
        public DateTime? LastAt { get; set; }
        public string? LastWho { get; set; }
        public List<AgentCountModel> ListTrend { get; set; } = [];
        public List<AgentCountModel> ListTool { get; set; } = [];
        public List<AgentQaRowModel> ListError { get; set; } = [];
        public List<string> ListData { get; set; } = [];
        public List<string> ListSchedule { get; set; } = [];
        public List<string> ListChannel { get; set; } = [];
        public string Model { get; set; } = string.Empty;
        public bool AllAskers { get; set; }
    }

    public sealed class AgentFeedbackRequest
    {
        public string? CorrelationId { get; set; }
        /// <summary>up / down / trống = bỏ đánh giá.</summary>
        public string? Vote { get; set; }
        public string? Reason { get; set; }
    }

    public sealed class AgentAssignRequest
    {
        public string? CorrelationId { get; set; }
        public string? Note { get; set; }
    }

    public sealed class AgentAssistantPanelModel
    {
        public bool CanUse { get; set; }
        /// <summary>Tiền tố mã màn → agent (Agent:RouteAgents) – khung nổi chọn sẵn agent theo màn đang xem.</summary>
        public Dictionary<string, string> RouteAgents { get; set; } = [];
        public int Attention { get; set; }
        /// <summary>Agent đang bật để chọn trong khung (Mã, tên ngắn, màu, phục vụ).</summary>
        public List<AgentCenterAgentModel> ListAgent { get; set; } = [];
        /// <summary>AI-28.8: % hạn mức tháng đã dùng (mức nặng hơn giữa cá nhân và phòng ban); null = chưa đặt hạn mức.</summary>
        public decimal? QuotaPct { get; set; }
        /// <summary>AI-28.8: OK · WARN · FAST (chỉ model cơ bản) · BLOCK.</summary>
        public string? QuotaLevel { get; set; }
        /// <summary>AI-28.8 (D-215 h): có quyền Báo cáo sử dụng trợ lý + số câu cần xem của hôm qua (⋯ của màn Trợ lý).</summary>
        public bool CanReport { get; set; }
        public int ReportFlags { get; set; }
        /// <summary>AI-29 (D-216 b): có quyền Trợ lý phân tích tệp → hiện nút đính tệp Excel / CSV; FileMaxMb / FileDays = giới hạn hiện trên giao diện.</summary>
        public bool CanFile { get; set; }
        public int FileMaxMb { get; set; }
        public int FileDays { get; set; }
    }

    /// <summary>
    /// AI-26.4 / 26.5 (D-153 b–d, g, h): giám sát hỏi đáp của Trung tâm Agent – không bảng mới:
    /// lượt web = dòng <c>IntegrationLog</c> <c>agent_chat</c> (AI-26 lưu câu hỏi ≤ 300 ký tự + trích trả lời ≤ 700 + kết quả + hội thoại);
    /// lượt bot / theo lịch = nhóm lời gọi công cụ (DirectionCode IN) theo CorrelationId; 👍 / 👎 = dòng <c>agent_feedback</c> (CorrelationId của lượt).
    /// Người không có quyền Nhật ký agent chỉ thấy câu của chính mình. Cảnh báo FIN-IT: lỗi ≥ Agent:AlertErrorCount trong Agent:AlertErrorWindowMinutes
    /// hoặc phản hồi trung bình &gt; Agent:AlertSlowSeconds trong Agent:AlertSlowWindowMinutes.
    /// </summary>
    public interface IAgentMonitorService
    {
        Task<IResult<AgentMonitorModel>> GetMonitor(string? period);
        Task<IResult<AgentHistoryModel>> GetHistory(AgentHistoryRequest request);
        Task<IResult<AgentQaDetailModel>> GetAgentDetail(string? agent);
        Task<IResult<AgentQaRowModel>> Feedback(AgentFeedbackRequest request);
        Task<IResult<KnowledgeSaveResultModel>> Assign(AgentAssignRequest request);
        Task<IResult<AgentAssistantPanelModel>> GetAssistantPanel();
        Task<int> CheckAlertsAsync(DateTime now);
    }

    public static partial class AgentQa
    {
        public const string ChatOperation = "agent_chat";
        public const string FeedbackOperation = "agent_feedback";
        public const string AlertOperation = "agent_monitor_alert";
        public const int QuestionMax = 300, AnswerMax = 700;
        private static readonly string[] NotQa = ["ping", "bao_chi_phi"];

        [GeneratedRegex(@"❌|chưa\s+(đủ|có)\s+(số liệu|dữ liệu|số)|thiếu\s+(số liệu|dữ liệu)|chưa lấy được số|không có (số liệu|dữ liệu)|kho chưa có", RegexOptions.IgnoreCase)]
        private static partial Regex NoDataRx();
        [GeneratedRegex(@"chưa được cấp quyền|ngoài (phạm vi )?quyền|không có quyền (xem|truy cập)|chưa được xem mục", RegexOptions.IgnoreCase)]
        private static partial Regex DenyRx();
        [GeneratedRegex(@"`?mcp__[\w-]+`?|\bchat:[0-9a-f]{6,}\b|`[a-z]+(?:_[a-z0-9]+)+`|`[a-z]+[A-Z]\w*`|\b[a-z]+[A-Z][A-Za-z]+\b|\b[a-z]{2,}(?:_[a-z0-9]{2,})+\b")]
        private static partial Regex TechRx();
        [GeneratedRegex(@"```(\w+)[^\n]*\n([\s\S]*?)```")]
        private static partial Regex BlockRx();

        /// <summary>
        /// Phân loại kết quả 1 lượt (BUSINESS_RULES AI-26): lượt lỗi (API không nhận được trả lời / công cụ lỗi / bị chặn giới hạn) → <c>err</c>;
        /// công cụ trả 403 (ngoài quyền người hỏi) hoặc câu trả lời báo chưa được cấp quyền → <c>deny</c>; câu trả lời báo thiếu / chưa có dữ liệu (nhãn ❌),
        /// hoặc mọi công cụ dạng danh sách trả 0 dòng → <c>nodata</c>; còn lại <c>ok</c>.
        /// </summary>
        public static string Classify(bool failed, IEnumerable<(string Tool, string? Status, int? Http, int? Rows)> tools, string? reply)
        {
            var t = tools.Where(x => !NotQa.Contains(x.Tool)).ToList();
            var all = tools.ToList();
            if (failed || t.Any(x => x.Status == "Failed") || all.Any(x => x.Status == "Denied" && x.Http is 429 or 503))
            {
                return "err";
            }
            if (all.Any(x => x.Status == "Denied" && x.Http is 401 or 403) || (reply != null && DenyRx().IsMatch(reply)))
            {
                return "deny";
            }
            var listed = t.Where(x => x.Status == "Succeeded" && x.Rows != null).ToList();
            if ((reply != null && NoDataRx().IsMatch(Plain(reply))) || (listed.Count > 0 && listed.All(x => x.Rows == 0) && t.All(x => x.Rows != null)))
            {
                return "nodata";
            }
            return "ok";
        }

        /// <summary>Bỏ khối thẻ (giữ chữ), tên công cụ / trường / mã lượt – dùng cho trích câu trả lời và bot.</summary>
        public static string Plain(string reply)
        {
            string s = BlockRx().Replace(reply, m => m.Groups[1].Value is "kpi" or "callout" or "table" ? m.Groups[2].Value.Replace(" | ", ": ") : m.Groups[1].Value == "sources" ? "📎 " + m.Groups[2].Value : string.Empty);
            s = TechRx().Replace(s, string.Empty);
            s = Regex.Replace(s, @"(?m)^[ \t]*#{1,6}[ \t]*", string.Empty); // tiêu đề Markdown → chữ thường
            s = Regex.Replace(s, @"\*\*(.+?)\*\*", "$1");
            s = Regex.Replace(s, @"(?m)^[ \t]*[-*][ \t]+", "• ");
            s = Regex.Replace(s, @"[ \t]{2,}", " ");
            s = Regex.Replace(s, @"\(\s*\)", string.Empty);
            return Regex.Replace(s, @"\n{3,}", "\n\n").Trim();
        }

        public static string? Cut(string? s, int n) => s == null ? null : s.Length <= n ? s : s[..n].TrimEnd() + "…";

        /// <summary>Nhãn nghiệp vụ của công cụ: phần đầu mô tả (trước ":" / "." / " – "), ≤ 60 ký tự.</summary>
        public static string ToolLabel(string tool)
        {
            string? d = AgentToolRegistry.Find(tool)?.Description;
            if (string.IsNullOrWhiteSpace(d))
            {
                return "Chức năng khác";
            }
            int i = new[] { d.IndexOf(':'), d.IndexOf(". ", StringComparison.Ordinal), d.IndexOf(" – ", StringComparison.Ordinal), d.IndexOf(" (", StringComparison.Ordinal) }.Where(x => x > 0).DefaultIfEmpty(d.Length).Min();
            string l = d[..i].Trim().TrimEnd('.');
            return l.Length <= 60 ? l : l[..60].TrimEnd() + "…";
        }

        public static string Normalize(string q) => Regex.Replace(Regex.Replace(q.ToLowerInvariant(), @"[^\p{L}\p{N}\s]", " "), @"\s+", " ").Trim();

        /// <summary>Dòng agent_chat (AI-26): JSON ≤ 2.000 ký tự – cắt trích trả lời cho vừa.</summary>
        /// <summary>AI-27 (D-160 c): giá trị "in" trong nhật ký lượt chat khi câu hỏi nhập bằng giọng nói.</summary>
        public const string VoiceInput = "VOICE";

        public static string ChatJson(Guid user, int chars, string? error, string? question, string? answer, string? conv, long ms, string result, IEnumerable<string> tools, string? route, string channel, string? inputMode = null)
        {
            var tl = tools.Distinct().Take(6).ToList();
            string? a = Cut(answer == null ? null : Plain(answer), AnswerMax);
            for (int i = 0; i < 6; i++)
            {
                // AI-27: chỉ thêm "in" khi nói (giữ nguyên dạng cũ cho câu gõ chữ).
                string json = inputMode == null
                    ? JsonSerializer.Serialize(new { user, chars, error, q = Cut(question, QuestionMax), a, conv, ms, res = result, tools = tl, route, ch = channel })
                    : JsonSerializer.Serialize(new { user, chars, error, q = Cut(question, QuestionMax), a, conv, ms, res = result, tools = tl, route, ch = channel, @in = inputMode });
                if (json.Length <= 2000)
                {
                    return json;
                }
                a = a == null || a.Length < 80 ? null : Cut(a, a.Length / 2);
            }
            return inputMode == null
                ? JsonSerializer.Serialize(new { user, chars, error = Cut(error, 200), ms, res = result, ch = channel })
                : JsonSerializer.Serialize(new { user, chars, error = Cut(error, 200), ms, res = result, ch = channel, @in = inputMode });
        }
    }

    public sealed class AgentMonitorService(IUnitOfWork unitOfWork, IClock clock, ICurrentActor currentActor, IPermissionService permissions, IOptionsMonitor<AgentOptions> options,
        IAgentAdminService admin, IKnowledgeService knowledge, INotificationService notifications, IAgentCenterService center, IWorkTaskService workTasks, IAgentQuotaService quota, IAgentUsageReportService usage) : IAgentMonitorService
    {
        private static Result<T> Status<T>(int code, string message) => new() { ResponseCode = code, ResponseMessage = message };

        private sealed class Turn
        {
            public string Corr = string.Empty;
            public DateTime At;
            public string Agent = string.Empty;
            public string Channel = "WEB";
            public Guid? User;
            public string? Question, Answer, Conv, Vote, Reason, ErrorNote;
            public string Result = "ok";
            public double? Seconds;
            public List<(string Tool, string? Status, int? Http, int? Rows)> Tools = [];
        }

        private static string CodeOf(string? errorCode, string prefix) => errorCode is { } e && e.LastIndexOf(prefix, StringComparison.Ordinal) is int i and >= 0 ? e[(i + prefix.Length)..] : string.Empty;

        private static JsonElement? Json(string? s)
        {
            try
            {
                return string.IsNullOrWhiteSpace(s) ? null : JsonDocument.Parse(s).RootElement.Clone();
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static string? S(JsonElement? e, string k) => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        private static long? L(JsonElement? e, string k) => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(k, out var v) && v.TryGetInt64(out long x) ? x : null;
        private static Guid? G(JsonElement? e, string k) => Guid.TryParse(S(e, k), out var g) ? g : null;

        /// <summary>Lượt hỏi đáp trong [from, to): web (agent_chat) + nhóm lời gọi công cụ bot / theo lịch; kèm 👍 / 👎.</summary>
        private async Task<List<Turn>> TurnsAsync(DateTime from, DateTime to, string? agent = null)
        {
            var db = unitOfWork.DbContext;
            var chats = await db.IntegrationLog.AsNoTracking().Where(l => !l.IsDeleted && l.OperationCode == AgentQa.ChatOperation && l.RequestAt >= from && l.RequestAt < to)
                .Select(l => new { l.CorrelationId, l.RequestAt, l.ResponseAt, l.ErrorCode, l.LogStatus, l.ErrorMessage, l.CreatedBy }).ToListAsync();
            var calls = await db.IntegrationLog.AsNoTracking().Where(l => !l.IsDeleted && l.DirectionCode == "IN" && l.CorrelationId != null && l.RequestAt >= from && l.RequestAt < to.AddMinutes(10)
                    && !l.CorrelationId.StartsWith("quick:"))
                .Select(l => new { l.CorrelationId, l.RequestAt, l.ResponseAt, l.OperationCode, l.LogStatus, l.HttpStatus, l.ErrorCode, l.ErrorMessage }).ToListAsync();
            var byCorr = calls.GroupBy(c => c.CorrelationId!).ToDictionary(g => g.Key, g => g.OrderBy(c => c.RequestAt).ToList());
            var list = new List<Turn>();
            var seen = new HashSet<string>();
            foreach (var c in chats.Where(c => c.CorrelationId != null))
            {
                var j = Json(c.ErrorMessage);
                var t = new Turn
                {
                    Corr = c.CorrelationId!, At = c.RequestAt, Agent = CodeOf(c.ErrorCode, "CHAT:"), Channel = S(j, "ch") ?? "WEB", User = G(j, "user") ?? c.CreatedBy,
                    Question = S(j, "q"), Answer = S(j, "a"), Conv = S(j, "conv"), ErrorNote = S(j, "error"),
                    Seconds = L(j, "ms") is { } ms ? Math.Round(ms / 1000.0, 1) : c.ResponseAt is { } r ? (r - c.RequestAt).TotalSeconds : null,
                };
                if (byCorr.TryGetValue(t.Corr, out var cs))
                {
                    t.Tools = [.. cs.Select(x => (x.OperationCode ?? string.Empty, x.LogStatus, x.HttpStatus, (int?)L(Json(x.ErrorMessage), "rows")))];
                }
                t.Result = S(j, "res") ?? AgentQa.Classify(c.LogStatus != "Succeeded", t.Tools, null);
                seen.Add(t.Corr);
                list.Add(t);
            }
            foreach (var (corr, cs) in byCorr)
            {
                if (seen.Contains(corr) || corr.StartsWith("chat:", StringComparison.Ordinal) || cs.All(x => x.OperationCode is "ping" or "bao_chi_phi") || cs[0].RequestAt >= to)
                {
                    continue;
                }
                var j0 = Json(cs[0].ErrorMessage);
                string? obo = cs.Select(x => S(Json(x.ErrorMessage), "onBehalfOf")).FirstOrDefault(x => x != null);
                var t = new Turn
                {
                    Corr = corr, At = cs[0].RequestAt, Agent = CodeOf(cs[0].ErrorCode, "AGENT:"),
                    Channel = corr.StartsWith("sched:", StringComparison.Ordinal) ? "LICH" : obo?.StartsWith("zalo:", StringComparison.Ordinal) == true ? "ZALO" : obo?.StartsWith("web:", StringComparison.Ordinal) == true ? "WEB" : obo != null ? "BOT" : "LICH",
                    User = cs.Select(x => G(Json(x.ErrorMessage), "user")).FirstOrDefault(x => x != null),
                    Question = corr.StartsWith("sched:", StringComparison.Ordinal) ? "Việc theo lịch " + corr.Split(':').ElementAtOrDefault(1) : null,
                    Tools = [.. cs.Select(x => (x.OperationCode ?? string.Empty, x.LogStatus, x.HttpStatus, (int?)L(Json(x.ErrorMessage), "rows")))],
                    ErrorNote = cs.Select(x => S(Json(x.ErrorMessage), "error")).FirstOrDefault(x => x != null),
                };
                t.Result = AgentQa.Classify(false, t.Tools, null);
                list.Add(t);
            }
            if (agent != null)
            {
                list = [.. list.Where(t => t.Agent == agent)];
            }
            var corrs = list.Select(t => t.Corr).ToList();
            if (corrs.Count > 0)
            {
                var fb = await db.IntegrationLog.AsNoTracking().Where(l => !l.IsDeleted && l.OperationCode == AgentQa.FeedbackOperation && l.RequestAt >= from)
                    .Select(l => new { l.CorrelationId, l.ErrorMessage }).ToListAsync();
                var map = fb.Where(f => f.CorrelationId != null).GroupBy(f => f.CorrelationId!).ToDictionary(g => g.Key, g => g.Select(x => Json(x.ErrorMessage)).OrderBy(j => L(j, "seq") ?? 0).Last());
                foreach (var t in list)
                {
                    if (map.TryGetValue(t.Corr, out var j) && S(j, "vote") is { Length: > 0 } v)
                    {
                        t.Vote = v;
                        t.Reason = S(j, "reason");
                    }
                }
            }
            return [.. list.OrderByDescending(t => t.At)];
        }

        private async Task<(Guid User, bool AllAskers, bool Tech)> ViewerAsync()
        {
            var actor = currentActor.RequireActor();
            var p = await permissions.GetAsync(actor.UserId);
            return (actor.UserId, permissions.IsAllowed(p, "ai-agent-log", PermissionAction.View), permissions.IsAllowed(p, "ai-agents", PermissionAction.Edit));
        }

        private async Task<Dictionary<Guid, string>> NamesAsync(IEnumerable<Guid?> ids)
        {
            var list = ids.Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
            if (list.Count == 0)
            {
                return [];
            }
            var db = unitOfWork.DbContext;
            var rows = await (from u in db.User.AsNoTracking() where list.Contains(u.Id)
                              join p in db.Person.AsNoTracking() on u.PersonId equals p.Id into pp
                              from p in pp.DefaultIfEmpty()
                              select new { u.Id, u.UserName, Full = p != null ? p.FullName : null }).ToListAsync();
            return rows.ToDictionary(r => r.Id, r => string.IsNullOrWhiteSpace(r.Full) ? r.UserName ?? "người dùng" : r.Full!);
        }

        private static AgentQaRowModel Row(Turn t, Dictionary<Guid, string> names, Guid me, bool tech) => new()
        {
            CorrelationId = t.Corr, At = t.At, Agent = t.Agent, AgentName = AgentCenterService.ShortName.TryGetValue(t.Agent, out var n) ? n : t.Agent, Channel = t.Channel,
            Asker = t.User is { } u && names.TryGetValue(u, out var nm) ? nm : t.Channel == "LICH" ? "Theo lịch" : null, Mine = t.User == me,
            Question = t.Question, Answer = t.Answer, Result = t.Result, Vote = t.Vote, Reason = t.Reason, Seconds = t.Seconds is { } s ? Math.Round(s, 1) : null, Conv = t.User == me ? t.Conv : null,
            ListTool = [.. t.Tools.Where(x => x.Tool is not ("ping" or "bao_chi_phi")).Select(x => AgentQa.ToolLabel(x.Tool)).Distinct()],
            ListToolCode = tech ? [.. t.Tools.Select(x => x.Tool + (x.Status == "Succeeded" ? string.Empty : " ✕")).Distinct()] : null,
            ErrorNote = t.Result == "err" ? (tech ? t.ErrorNote : "Lỗi khi lấy dữ liệu / trả lời") : null,
        };

        private static decimal? Pct(int part, int total) => total == 0 ? null : Math.Round(part * 100m / total, 0);

        private static AgentMonitorKpiModel Kpi(List<Turn> q)
        {
            var votes = q.Where(t => t.Vote is "up" or "down").ToList();
            var secs = q.Where(t => t.Seconds != null).ToList();
            return new AgentMonitorKpiModel
            {
                Questions = q.Count, Askers = q.Where(t => t.User != null).Select(t => t.User).Distinct().Count(),
                OkPct = Pct(q.Count(t => t.Result == "ok"), q.Count), Nodata = q.Count(t => t.Result == "nodata"), NodataPct = Pct(q.Count(t => t.Result == "nodata"), q.Count),
                DenyPct = Pct(q.Count(t => t.Result == "deny"), q.Count), ErrPct = Pct(q.Count(t => t.Result == "err"), q.Count),
                Votes = votes.Count, Down = votes.Count(t => t.Vote == "down"), UpPct = Pct(votes.Count(t => t.Vote == "up"), votes.Count),
                AvgSeconds = secs.Count == 0 ? null : Math.Round(secs.Average(t => t.Seconds!.Value), 1),
            };
        }

        private static DateTime FromOf(string period, DateTime today) => period switch { "7d" => today.AddDays(-6), "30d" => today.AddDays(-29), _ => today };

        public async Task<IResult<AgentMonitorModel>> GetMonitor(string? period)
        {
            var o = options.CurrentValue;
            string per = period is "7d" or "30d" ? period : "today";
            DateTime now = clock.Now, today = clock.Today, from = FromOf(per, today), prevFrom = from.AddDays(-((today - from).Days + 1));
            var (me, all, tech) = await ViewerAsync();
            DateTime loadFrom = new[] { prevFrom, today.AddDays(-6), now.AddHours(-24) }.Min();
            var turns = await TurnsAsync(loadFrom, now.AddMinutes(1));
            bool Visible(Turn t) => all || t.User == me;
            var qa = turns.Where(t => t.Channel != "LICH").ToList();
            var cur = qa.Where(t => t.At >= from).ToList();
            var agents = (await admin.GetAll()).ListData ?? [];
            var sched = (await admin.GetSchedules()).ListData ?? [];
            var names = await NamesAsync(turns.Select(t => t.User));
            var m = new AgentMonitorModel { Period = per, From = from, GeneratedAt = now, AllAskers = all, Kpi = Kpi(cur) };
            m.Kpi.PrevQuestions = qa.Count(t => t.At >= prevFrom && t.At < from);
            var day24 = turns.Where(t => t.At >= now.AddHours(-24)).ToList();
            foreach (var a in agents)
            {
                var mine = cur.Where(t => t.Agent == a.Code).ToList();
                var k = Kpi(mine);
                int err24 = day24.Count(t => t.Agent == a.Code && t.Result == "err");
                var last = qa.FirstOrDefault(t => t.Agent == a.Code);
                m.ListAgent.Add(new AgentMonitorAgentModel
                {
                    Code = a.Code, Name = AgentCenterService.ShortName.TryGetValue(a.Code, out var sn) ? sn : a.Name, Serves = a.Serves, Color = a.Color, Wave = a.Wave,
                    State = !a.Active ? "off" : err24 >= Math.Max(1, o.AlertErrorCount) ? "err" : k.AvgSeconds > o.MonitorSlowSeconds ? "slow" : "ok",
                    Questions = mine.Count, Errors24h = err24, OkPct = k.OkPct, UpPct = k.UpPct, AvgSeconds = k.AvgSeconds,
                    ListTrend = [.. Enumerable.Range(0, 7).Select(i => today.AddDays(i - 6)).Select(d => qa.Count(t => t.Agent == a.Code && t.At >= d && t.At < d.AddDays(1)))],
                    LastAt = last?.At, LastWho = last == null ? null : Visible(last) && last.User is { } lu && names.TryGetValue(lu, out var ln) ? ln : last.Channel == "BOT" ? "qua bot" : "người dùng khác",
                });
            }
            await QuickAndCostAsync(m, cur, from, now, me, all);
            var slow = m.ListAgent.Where(a => a.AvgSeconds != null).OrderByDescending(a => a.AvgSeconds).FirstOrDefault();
            m.Kpi.SlowestAgent = slow?.Name;
            m.Kpi.SlowestSeconds = slow?.AvgSeconds;
            var improve = cur.Where(t => Visible(t) && (t.Vote == "down" || t.Result is "nodata" or "err")).ToList();
            m.ImproveCount = improve.Count;
            m.ListImprove = [.. improve.Take(8).Select(t => Row(t, names, me, tech))];
            m.ListTop = [.. cur.Where(t => Visible(t) && t.Question != null).GroupBy(t => AgentQa.Normalize(t.Question!)).Where(g => g.Key.Length > 0)
                .Select(g => new AgentCountModel { Key = g.Key, Name = g.First().Question!, Count = g.Count() }).OrderByDescending(x => x.Count).ThenBy(x => x.Name).Take(5)];
            // dải sức khỏe
            var h = m.Health;
            var lastChat = turns.Where(t => t.At >= now.AddHours(-24) && t.Corr.StartsWith("chat:", StringComparison.Ordinal)).OrderByDescending(t => t.At).FirstOrDefault();
            h.Server = !o.Enabled || string.IsNullOrWhiteSpace(AgentChatService.ChatUrl(o, "VIVI")) ? "off" : lastChat == null ? "idle" : lastChat.Result == "err" && lastChat.Tools.Count == 0 ? "bad" : "ok";
            var lastCall = turns.Where(t => t.At >= now.AddHours(-24) && t.Tools.Count > 0).OrderByDescending(t => t.At).FirstOrDefault();
            h.Gateway = lastCall == null ? "idle" : lastCall.Tools.Any(x => x.Status == "Failed" && x.Http >= 500) ? "bad" : "ok";
            h.Errors24h = day24.Count(t => t.Result == "err");
            h.ListErrAgent = [.. day24.Where(t => t.Result == "err").GroupBy(t => t.Agent).Select(g => new AgentCountModel { Key = g.Key, Name = AgentCenterService.ShortName.TryGetValue(g.Key, out var n) ? n : g.Key, Count = g.Count() }).OrderByDescending(x => x.Count)];
            h.SchedRuns = turns.Count(t => t.Channel == "LICH" && t.Corr.StartsWith("sched:", StringComparison.Ordinal) && t.At >= today);
            h.SchedOn = sched.Count(s => s.Enabled && s.AgentActive);
            int errAgents = m.ListAgent.Count(a => a.State == "err");
            h.State = h.Server == "bad" || h.Gateway == "bad" ? "bad" : errAgents > 0 || h.Errors24h > 0 ? "warn" : "ok";
            h.Label = h.State == "bad" ? "Có sự cố kết nối" : errAgents > 0 ? $"Hoạt động – {errAgents} agent có lỗi" : h.Errors24h > 0 ? $"Hoạt động – {h.Errors24h} lượt lỗi 24 giờ" : "Hoạt động tốt";
            return Result<AgentMonitorModel>.Success(m, ConstantHelper.Message.GetAllSuccessfully);
        }

        /// <summary>
        /// AI-28.9 (D-215 g): câu hỏi nhanh (nhật ký AGENT_QUICK:, theo người xem nếu không có quyền Nhật ký) + chi phí kỳ (agent_cost) theo mảng;
        /// "Haiku tự xong" = lượt web có chi phí mà mọi dòng chi phí (gồm #n sau chuyển bậc) chỉ dùng model mặc định.
        /// </summary>
        private async Task QuickAndCostAsync(AgentMonitorModel m, List<Turn> cur, DateTime from, DateTime now, Guid me, bool all)
        {
            var db = unitOfWork.DbContext;
            var quick = await db.IntegrationLog.AsNoTracking().Where(l => !l.IsDeleted && l.ErrorCode != null && l.ErrorCode.StartsWith(AgentQuickService.LogPrefix) && l.RequestAt >= from && l.RequestAt < now.AddMinutes(1)
                    && (all || l.CreatedBy == me))
                .GroupBy(l => l.ErrorCode).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
            m.Kpi.QuickRuns = quick.Sum(x => x.N);
            foreach (var a in m.ListAgent)
            {
                a.QuickRuns = quick.Where(x => x.Key == AgentQuickService.LogPrefix + a.Code).Sum(x => x.N);
            }
            var p = await permissions.GetAsync(me);
            bool canCost = permissions.IsAllowed(p, "ai-cost", PermissionAction.View);
            var raw = await db.IntegrationLog.AsNoTracking().Where(l => !l.IsDeleted && l.OperationCode == AgentCostService.Operation && l.RequestAt >= from && l.RequestAt < now.AddMinutes(1))
                .Select(l => new { l.RequestAt, l.CorrelationId, l.ErrorMessage }).ToListAsync();
            string def = options.CurrentValue.Assistant.DefaultModel ?? string.Empty;
            var rows = raw.Select(r => { var j = Json(r.ErrorMessage); return new { r.RequestAt, Base = (r.CorrelationId ?? string.Empty).Split('#')[0], Agent = S(j, "Agent") ?? string.Empty, Model = S(j, "Model"), Vnd = j is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty("Vnd", out var v) && v.TryGetDecimal(out var d) ? d : 0m }; }).ToList();
            var visible = cur.Where(t => all || t.User == me).Select(t => t.Corr).ToHashSet();
            var turns = rows.Where(r => r.Base.StartsWith("chat:", StringComparison.Ordinal) && (all || visible.Contains(r.Base))).GroupBy(r => r.Base).ToList();
            m.Kpi.CostTurns = turns.Count;
            m.Kpi.FastTurns = turns.Count(g => def.Length > 0 && g.All(r => r.Model != null && r.Model.StartsWith(def, StringComparison.OrdinalIgnoreCase)));
            m.Kpi.FastPct = Pct(m.Kpi.FastTurns, m.Kpi.CostTurns);
            if (!canCost)
            {
                return;
            }
            var period = rows;
            m.Kpi.CostVnd = period.Sum(r => r.Vnd);
            foreach (var a in m.ListAgent)
            {
                a.CostVnd = period.Where(r => r.Agent == a.Code).Sum(r => r.Vnd);
            }
        }

        public async Task<IResult<AgentHistoryModel>> GetHistory(AgentHistoryRequest request)
        {
            string? agent = string.IsNullOrWhiteSpace(request.Agent) ? null : request.Agent.Trim().ToUpperInvariant();
            var (me, all, tech) = await ViewerAsync();
            DateTime now = clock.Now;
            var turns = (await TurnsAsync(clock.Today.AddDays(-(Math.Clamp(request.Days, 1, 90) - 1)), now.AddMinutes(1), agent)).Where(t => all || t.User == me).ToList();
            var names = await NamesAsync(turns.Select(t => t.User));
            string q = (request.Q ?? string.Empty).Trim();
            if (q.Length > 0)
            {
                turns = [.. turns.Where(t => (t.Question ?? string.Empty).Contains(q, StringComparison.OrdinalIgnoreCase) || (t.User is { } u && names.TryGetValue(u, out var n) && n.Contains(q, StringComparison.OrdinalIgnoreCase)))];
            }
            var counts = new Dictionary<string, int>
            {
                ["all"] = turns.Count, ["down"] = turns.Count(t => t.Vote == "down"), ["nodata"] = turns.Count(t => t.Result == "nodata"), ["err"] = turns.Count(t => t.Result == "err"),
                ["deny"] = turns.Count(t => t.Result == "deny"), ["ok"] = turns.Count(t => t.Result == "ok"),
            };
            string f = request.Filter is "down" or "nodata" or "err" or "deny" or "ok" ? request.Filter : "all";
            var rows = f == "all" ? turns : f == "down" ? [.. turns.Where(t => t.Vote == "down")] : turns.Where(t => t.Result == f).ToList();
            const int Size = 20;
            int page = Math.Max(1, request.Page);
            return Result<AgentHistoryModel>.Success(new AgentHistoryModel
            {
                Total = rows.Count, Page = page, PageSize = Size, Counts = counts, AllAskers = all, ListRow = [.. rows.Skip((page - 1) * Size).Take(Size).Select(t => Row(t, names, me, tech))],
            }, ConstantHelper.Message.GetAllSuccessfully);
        }

        public async Task<IResult<AgentQaDetailModel>> GetAgentDetail(string? agent)
        {
            string code = (agent ?? string.Empty).Trim().ToUpperInvariant();
            var a = ((await admin.GetAll()).ListData ?? []).FirstOrDefault(x => x.Code == code);
            if (a == null)
            {
                return Status<AgentQaDetailModel>(404, "Không có agent " + code);
            }
            var o = options.CurrentValue;
            var (me, all, tech) = await ViewerAsync();
            DateTime now = clock.Now, today = clock.Today;
            var turns = await TurnsAsync(today.AddDays(-6), now.AddMinutes(1), code);
            var qa = turns.Where(t => t.Channel != "LICH").ToList();
            var names = await NamesAsync(turns.Select(t => t.User));
            var k = Kpi(qa.Where(t => t.At >= today).ToList());
            int err24 = turns.Count(t => t.At >= now.AddHours(-24) && t.Result == "err");
            var last = qa.FirstOrDefault();
            var d = new AgentQaDetailModel
            {
                Code = a.Code, Name = AgentCenterService.ShortName.TryGetValue(a.Code, out var sn) ? sn : a.Name, Serves = a.Serves, Purpose = a.Purpose, Writes = a.Writes, Color = a.Color, Active = a.Active,
                State = !a.Active ? "off" : err24 >= Math.Max(1, o.AlertErrorCount) ? "err" : k.AvgSeconds > o.MonitorSlowSeconds ? "slow" : "ok",
                Today = k, Errors24h = err24, LastAt = last?.At, AllAskers = all,
                LastWho = last == null ? null : (all || last.User == me) && last.User is { } lu && names.TryGetValue(lu, out var ln) ? ln : "người dùng khác",
                ListTrend = [.. Enumerable.Range(0, 7).Select(i => today.AddDays(i - 6)).Select(day => new AgentCountModel { Key = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Name = day.ToString("dd/MM", CultureInfo.InvariantCulture), Count = qa.Count(t => t.At >= day && t.At < day.AddDays(1)) })],
                ListTool = [.. turns.SelectMany(t => t.Tools).Where(x => x.Tool is not ("ping" or "bao_chi_phi")).GroupBy(x => x.Tool)
                    .Select(g => new AgentCountModel { Key = tech ? g.Key : string.Empty, Name = AgentQa.ToolLabel(g.Key), Count = g.Count(), Errors = g.Count(x => x.Status == "Failed") }).OrderByDescending(x => x.Count).Take(8)],
                ListError = [.. turns.Where(t => t.Result == "err" && (all || t.User == me)).Take(10).Select(t => Row(t, names, me, tech))],
                Model = $"Claude – chat: {o.ChatModel}, việc theo lịch: {o.ScheduleModel}",
            };
            // Cấu hình (chỉ xem): dữ liệu được xem = tên màn của công cụ đọc; lịch; kênh.
            var screens = AgentToolRegistry.All.Where(t => t.Agents.Contains(code) && t.ScreenId != null).Select(t => "#/" + t.ScreenId).Distinct().ToList();
            var menus = await unitOfWork.DbContext.ObjectMenu.AsNoTracking().Where(m => !m.IsDeleted && m.MetaLink != null && screens.Contains(m.MetaLink)).Select(m => m.Name).Distinct().ToListAsync();
            d.ListData = [.. menus.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).OrderBy(x => x)];
            d.ListSchedule = [.. ((await admin.GetSchedules()).ListData ?? []).Where(s => s.Agent == code).Select(s => $"{s.At ?? s.Cron} {s.Title}{(s.Enabled ? " ✓" : " (tắt)")}")];
            d.ListChannel = code == "CSKH" ? ["Zalo khách hàng"] : ["Web – Trung tâm Agent", "Khung trợ lý nổi"]; // BOT-OFF-5 (D-208): bỏ bot Trợ lý Telegram
            return Result<AgentQaDetailModel>.Success(d, ConstantHelper.Message.GetAllSuccessfully);
        }

        /// <summary>👍 / 👎 (D-153 g): chỉ người hỏi đánh giá câu trả lời của chính mình; mỗi lần đánh giá 1 dòng agent_feedback (sổ chỉ ghi thêm) – dòng mới nhất của lượt có hiệu lực.</summary>
        public async Task<IResult<AgentQaRowModel>> Feedback(AgentFeedbackRequest request)
        {
            string corr = (request.CorrelationId ?? string.Empty).Trim();
            string? vote = request.Vote is "up" or "down" ? request.Vote : null;
            string? reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
            if (reason is { Length: > 200 })
            {
                return Result<AgentQaRowModel>.Fail("Lý do tối đa 200 ký tự");
            }
            if (reason != null && KnowledgeVault.ScanSensitive(reason) is { } pii)
            {
                return Result<AgentQaRowModel>.Fail($"Không lưu: {pii}");
            }
            var actor = currentActor.RequireActor();
            var db = unitOfWork.DbContext;
            var chat = await db.IntegrationLog.AsNoTracking().Where(l => !l.IsDeleted && l.OperationCode == AgentQa.ChatOperation && l.CorrelationId == corr)
                .Select(l => new { l.CreatedBy, l.ErrorCode, l.IntegrationChannelId }).FirstOrDefaultAsync();
            if (chat == null || corr.Length == 0)
            {
                return Status<AgentQaRowModel>(404, "Không tìm thấy câu trả lời này");
            }
            if (chat.CreatedBy != actor.UserId)
            {
                return Status<AgentQaRowModel>(403, "Chỉ người hỏi đánh giá được câu trả lời");
            }
            // IntegrationLog chỉ ghi thêm → đổi ý = thêm dòng mới; dòng mới nhất của lượt có hiệu lực. Giới hạn 10 lần / lượt.
            int n = await db.IntegrationLog.CountAsync(l => !l.IsDeleted && l.OperationCode == AgentQa.FeedbackOperation && l.CorrelationId == corr);
            if (n >= 10)
            {
                return Result<AgentQaRowModel>.Fail("Đã đổi đánh giá câu này quá nhiều lần");
            }
            db.IntegrationLog.Add(new IntegrationLog
            {
                Id = Guid.NewGuid(), IntegrationChannelId = chat.IntegrationChannelId, DirectionCode = "OUT", OperationCode = AgentQa.FeedbackOperation, CorrelationId = corr, IdempotencyKey = $"FB:{corr}:{n + 1}",
                RequestAt = clock.Now, ResponseAt = clock.Now, LogStatus = "Succeeded", ErrorCode = "FB:" + CodeOf(chat.ErrorCode, "CHAT:"),
                ErrorMessage = JsonSerializer.Serialize(new { user = actor.UserId, vote, reason, seq = n + 1 }), CreatedDate = clock.Now, CreatedBy = actor.UserId, IsDeleted = false,
            });
            await db.SaveChangesAsync();
            return Result<AgentQaRowModel>.Success(new AgentQaRowModel { CorrelationId = corr, Vote = vote, Reason = reason, Agent = CodeOf(chat.ErrorCode, "CHAT:") },
                vote == null ? "Đã bỏ đánh giá" : vote == "up" ? "Cảm ơn anh / chị – đã ghi nhận câu trả lời hữu ích" : "Đã ghi nhận – câu này vào danh sách Câu hỏi cần cải thiện");
        }

        /// <summary>"Giao xử lý" (D-153 c; D-200 f): tạo WorkTask QA_ASK giao nhóm IT (FIN-IT) – hiện ở Trang chủ / Giao việc (#/wf-task) của người được giao. Lần 2 cùng câu → báo đã giao.</summary>
        public async Task<IResult<KnowledgeSaveResultModel>> Assign(AgentAssignRequest request)
        {
            string corr = (request.CorrelationId ?? string.Empty).Trim();
            var (me, all, _) = await ViewerAsync();
            var t = (await TurnsAsync(clock.Today.AddDays(-89), clock.Now.AddMinutes(1))).FirstOrDefault(x => x.Corr == corr && (all || x.User == me));
            if (t == null)
            {
                return Status<KnowledgeSaveResultModel>(404, "Không tìm thấy lượt hỏi đáp này (hoặc ngoài quyền xem)");
            }
            string note = (request.Note ?? string.Empty).Trim();
            if (note.Length > 500)
            {
                return Result<KnowledgeSaveResultModel>.Fail("Ghi chú tối đa 500 ký tự");
            }
            string name = AgentCenterService.ShortName.TryGetValue(t.Agent, out var n) ? n : t.Agent;
            string res = t.Result switch { "nodata" => "Thiếu dữ liệu", "deny" => "Ngoài quyền", "err" => "Lỗi", _ => "Trả lời được" };
            string q = t.Question ?? "(câu hỏi không lưu nội dung)";
            string content = $"Câu hỏi cần cải thiện của agent {name} ({t.At:dd/MM/yyyy HH:mm}, kênh {t.Channel}).\n\n- Câu hỏi: {q}\n- Kết quả: {res}{(t.Vote == "down" ? " · người hỏi chê 👎" + (t.Reason != null ? " – " + t.Reason : string.Empty) : string.Empty)}\n"
                + (t.Answer != null ? $"- Trích trả lời: {AgentQa.Cut(t.Answer, 300)}\n" : string.Empty) + (note.Length > 0 ? $"- Ghi chú người giao: {note}\n" : string.Empty)
                + "- Việc nên làm: bổ sung dữ liệu / SOP còn thiếu, hoặc chỉnh hướng dẫn agent (SOUL.md) rồi hỏi lại để kiểm.";
            var r = await workTasks.CreateQaAsk("Cải thiện câu trả lời: " + AgentQa.Cut(q, 60), content, "FIN-IT", null, clock.Today.AddDays(8).AddSeconds(-1), corr);
            return r.ResponseCode == 200
                ? Result<KnowledgeSaveResultModel>.Success(new KnowledgeSaveResultModel { Path = "#/wf-task?id=" + r.Data!.Id, Created = true }, $"Đã giao xử lý – việc {r.Data.TaskNo} hiện ở Trang chủ › Việc được giao")
                : Status<KnowledgeSaveResultModel>(r.ResponseCode, r.ResponseMessage ?? "Không tạo được việc");
        }

        public async Task<IResult<AgentAssistantPanelModel>> GetAssistantPanel()
        {
            var actor = currentActor.RequireActor();
            var p = await permissions.GetAsync(actor.UserId);
            var m = new AgentAssistantPanelModel
            {
                CanUse = permissions.IsAllowed(p, AgentCallResult.AssistantScreen, PermissionAction.View),
                RouteAgents = new Dictionary<string, string>(options.CurrentValue.RouteAgents, StringComparer.OrdinalIgnoreCase),
            };
            if (m.CanUse)
            {
                m.ListAgent = [.. ((await center.GetChatAgents()).ListData ?? []).Where(a => a.Active)];
            }
            if (m.CanUse)
            {
                var q = await quota.StateAsync(actor.UserId);
                (m.QuotaPct, m.QuotaLevel) = (q.Pct, q.Pct == null ? null : q.Level);
                m.CanReport = permissions.IsAllowed(p, AgentUsageReportService.ScreenId, PermissionAction.View);
                m.CanFile = permissions.IsAllowed(p, AssistantFileService.ScreenId, PermissionAction.View);
                if (m.CanFile)
                {
                    var fo = options.CurrentValue.Files ?? new AgentFileOptions();
                    (m.FileMaxMb, m.FileDays) = (fo.MaxFileSizeMb, fo.RetentionDays);
                }
                if (m.CanReport)
                {
                    m.ReportFlags = await usage.FlagCountAsync(clock.Today.AddDays(-1));
                }
            }
            if (m.CanUse && permissions.IsAllowed(p, "ai-tasks", PermissionAction.View))
            {
                try
                {
                    var b = (await center.GetTasks(false)).Data;
                    m.Attention = b == null ? 0 : b.Hot > 0 ? b.Hot : b.Open;
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "[AgentMonitor] không đếm được việc cần chú ý");
                }
            }
            return Result<AgentAssistantPanelModel>.Success(m, "OK");
        }

        /// <summary>D-153 h: agent lỗi ≥ AlertErrorCount lượt trong AlertErrorWindowMinutes, hoặc phản hồi trung bình &gt; AlertSlowSeconds trong AlertSlowWindowMinutes
        /// (≥ AlertSlowMinTurns lượt) → bot Điều hành báo người có quyền Thêm "Nhật ký tích hợp" (FIN-IT). Một sự cố = một cửa sổ thời gian (khóa agent + loại + mốc cửa sổ).</summary>
        public async Task<int> CheckAlertsAsync(DateTime now)
        {
            var o = options.CurrentValue;
            if (o.AlertErrorCount <= 0 && o.AlertSlowSeconds <= 0)
            {
                return 0;
            }
            int errWin = Math.Clamp(o.AlertErrorWindowMinutes, 5, 1440), slowWin = Math.Clamp(o.AlertSlowWindowMinutes, 5, 1440);
            var turns = (await TurnsAsync(now.AddMinutes(-Math.Max(errWin, slowWin)), now.AddMinutes(1))).Where(t => t.Agent.Length > 0).ToList();
            int sent = 0;
            foreach (var g in turns.GroupBy(t => t.Agent))
            {
                string name = AgentCenterService.ShortName.TryGetValue(g.Key, out var n) ? n : g.Key;
                var errs = g.Where(t => t.Result == "err" && t.At >= now.AddMinutes(-errWin)).ToList();
                var slow = g.Where(t => t.Seconds != null && t.Channel != "LICH" && t.At >= now.AddMinutes(-slowWin)).ToList();
                if (o.AlertErrorCount > 0 && errs.Count >= o.AlertErrorCount)
                {
                    sent += await SendAlertAsync(now, g.Key, "ERR", errWin, $"🔴 Agent {name} lỗi {errs.Count} lượt trong {errWin} phút",
                        $"Từ {errs.Min(t => t.At):HH:mm} đến {errs.Max(t => t.At):HH:mm} · xem Vận hành trợ lý › Tổng quan › {name} › Lỗi & cảnh báo",
                        [.. errs.Take(4).Select(t => $"• {t.At:HH:mm} {(t.Question != null ? AgentQa.Cut(t.Question, 60) : "lượt qua " + (t.Channel == "BOT" ? "bot" : "lịch"))}")]);
                }
                if (o.AlertSlowSeconds > 0 && slow.Count >= Math.Max(1, o.AlertSlowMinTurns) && slow.Average(t => t.Seconds!.Value) is double avg && avg > o.AlertSlowSeconds)
                {
                    sent += await SendAlertAsync(now, g.Key, "SLOW", slowWin, $"🟠 Agent {name} phản hồi chậm – trung bình {avg:0.#} giây",
                        $"{slow.Count} lượt trong {slowWin} phút (ngưỡng {o.AlertSlowSeconds:0.#} giây) · xem Vận hành trợ lý › Tổng quan › {name}", []);
                }
            }
            return sent;
        }

        private async Task<int> SendAlertAsync(DateTime now, string agent, string kind, int window, string title, string detail, List<string> lines)
        {
            var o = options.CurrentValue;
            long bucket = (long)(now - DateTime.UnixEpoch).TotalMinutes / window;
            string key = $"{NotificationCatalog.AgentMonitorAlert}:{agent}:{kind}:{bucket}";
            var db = unitOfWork.DbContext;
            // Sự cố còn kéo dài sang cửa sổ kế tiếp → không báo lại nếu cửa sổ trước đã báo (1 lần / sự cố).
            string prev = $"{NotificationCatalog.AgentMonitorAlert}:{agent}:{kind}:{bucket - 1}";
            if (await db.IntegrationLog.AsNoTracking().AnyAsync(l => !l.IsDeleted && l.OperationCode == AgentQa.AlertOperation && (l.IdempotencyKey == key || l.IdempotencyKey == prev)))
            {
                return 0;
            }
            string link = $"#/ai-agents?tab=overview&agent={agent}&dtab={(kind == "ERR" ? "err" : "ov")}";
            var buttons = string.IsNullOrWhiteSpace(o.WebBaseUrl) ? null : new[] { new NotificationButton("Mở khung chi tiết", Url: o.WebBaseUrl!.TrimEnd('/') + "/index.html" + link) }; // QR-FIX-1: "/#/…" bị nginx đổi "/" → /index.html#/quan-tri (mất đích)
            int n = await BusinessNotifier.ToMenusAsync(notifications, db, NotificationCatalog.AgentMonitorAlert, ["#/int-log"], new { title, detail, lines }, key, buttons: buttons, requireAdd: true, botCode: MessagingCode.BotDieuHanh);
            db.IntegrationLog.Add(new IntegrationLog
            {
                Id = Guid.NewGuid(), DirectionCode = "OUT", OperationCode = AgentQa.AlertOperation, CorrelationId = AgentQa.Cut(link, 100), IdempotencyKey = key, RequestAt = now, ResponseAt = now,
                LogStatus = "Succeeded", ErrorCode = $"MON:{kind}:{agent}", ErrorMessage = JsonSerializer.Serialize(new { title, detail, recipients = n }), CreatedDate = now, IsDeleted = false,
            });
            await db.SaveChangesAsync();
            return n;
        }
    }
}
