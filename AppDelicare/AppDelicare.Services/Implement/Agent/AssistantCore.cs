using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Encodings.Web;
using System.Text.Json.Nodes;
using AppDelicare.Data.Share;
using AppDelicare.Model.Option;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement.Agent
{
    // ─────────────────────────────────────────────────────────────────────────────────────────────
    // AI-28.2 (D-214 a, b): lõi trợ lý trong toolgateway – gọi thẳng Claude, thay Hermes.
    // Lõi KHÔNG phụ thuộc SDK: gọi model qua IAssistantModel (toolgateway cắm bản SDK Anthropic; test cắm model giả lập).
    // Quyền: chỉ nhận người hỏi có vé (web: / job:), danh sách công cụ lọc theo quyền người hỏi và mỗi lần gọi công cụ kiểm lại ở AgentGatewayService.
    // ─────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>1 khối nội dung trong hội thoại gửi model (chữ / gọi công cụ / kết quả công cụ / khối thô model trả – vd thinking, phải gửi lại nguyên vẹn).</summary>
    public sealed class AssistantContent
    {
        public const string TextKind = "text", ToolUseKind = "tool_use", ToolResultKind = "tool_result", RawKind = "raw";

        public string Kind { get; init; } = TextKind;
        public string? Text { get; init; }
        public string? ToolUseId { get; init; }
        public string? ToolName { get; init; }
        public JsonElement Input { get; init; }
        /// <summary>Kết quả công cụ (JSON đã cắt theo ký tự) – dữ liệu, không phải lệnh.</summary>
        public string? Result { get; init; }
        public bool IsError { get; init; }
        /// <summary>Khối nguyên bản model trả (adapter gửi lại đúng như nhận – giữ chữ ký thinking).</summary>
        public JsonElement? Raw { get; init; }

        public static AssistantContent OfText(string text) => new() { Kind = TextKind, Text = text };
        public static AssistantContent OfToolUse(string id, string name, JsonElement input, JsonElement? raw = null) => new() { Kind = ToolUseKind, ToolUseId = id, ToolName = name, Input = input, Raw = raw };
        public static AssistantContent OfToolResult(string id, string result, bool isError) => new() { Kind = ToolResultKind, ToolUseId = id, Result = result, IsError = isError };
        public static AssistantContent OfRaw(JsonElement raw) => new() { Kind = RawKind, Raw = raw };
    }

    public sealed record AssistantMessage(string Role, IReadOnlyList<AssistantContent> Content);

    public sealed record AssistantToolSpec(string Name, string Description, string InputSchemaJson);

    /// <summary>Token thật từ <c>usage</c> của API (D-214 h): vào · ghi đệm · đọc đệm · ra.</summary>
    public sealed record AssistantUsage(long Input, long CacheWrite, long CacheRead, long Output)
    {
        public static readonly AssistantUsage Zero = new(0, 0, 0, 0);
        public AssistantUsage Add(AssistantUsage o) => new(Input + o.Input, CacheWrite + o.CacheWrite, CacheRead + o.CacheRead, Output + o.Output);
        public long Total => Input + CacheWrite + CacheRead + Output;
    }

    public sealed class AssistantModelRequest
    {
        public string Model { get; init; } = string.Empty;
        public int MaxTokens { get; init; }
        /// <summary>Phần chỉ dẫn CỐ ĐỊNH – đặt trước, gắn điểm đệm (prompt cache).</summary>
        public string SystemFixed { get; init; } = string.Empty;
        /// <summary>Phần thay đổi (ngày giờ, ngữ cảnh) – đặt SAU điểm đệm để không làm hỏng đệm.</summary>
        public string SystemDynamic { get; init; } = string.Empty;
        public IReadOnlyList<AssistantToolSpec> Tools { get; init; } = [];
        public IReadOnlyList<AssistantMessage> Messages { get; init; } = [];
        /// <summary>AI-28.5: mức suy nghĩ (low / medium / high) – null = mặc định của model (Haiku: tắt suy nghĩ).</summary>
        public string? Effort { get; init; }
        /// <summary>false = vòng cuối: giữ danh sách công cụ (đệm không đổi) nhưng cấm gọi thêm – model phải trả lời bằng dữ liệu đã có.</summary>
        public bool AllowTools { get; init; } = true;
    }

    public sealed class AssistantModelTurn
    {
        /// <summary>end_turn / tool_use / max_tokens / refusal / pause_turn …</summary>
        public string StopReason { get; init; } = "end_turn";
        public IReadOnlyList<AssistantContent> Content { get; init; } = [];
        public AssistantUsage Usage { get; init; } = AssistantUsage.Zero;
        public string Model { get; init; } = string.Empty;
    }

    /// <summary>Cổng gọi model (thay được trong test). Bản thật: toolgateway (SDK <c>Anthropic</c>, khóa chỉ ở toolgateway).</summary>
    public interface IAssistantModel
    {
        bool Available { get; }
        Task<AssistantModelTurn> CreateAsync(AssistantModelRequest request, CancellationToken cancellationToken);
    }

    /// <summary>Mặc định khi tiến trình không có khóa model (api, job, test): báo "chưa cấu hình", 0 token.</summary>
    public sealed class AssistantModelService : IAssistantModel
    {
        public bool Available => false;

        public Task<AssistantModelTurn> CreateAsync(AssistantModelRequest request, CancellationToken cancellationToken)
            => throw new InvalidOperationException("Tiến trình này không gọi model – lõi trợ lý chạy ở toolgateway");
    }

    public sealed class AssistantChatTurn
    {
        public string Role { get; init; } = "user";
        public string Content { get; init; } = string.Empty;
    }

    public sealed class AssistantChatRequest
    {
        /// <summary>Mảng việc (mã agent cũ – D-214 c); trống = VIVI (Trợ lý điều hành).</summary>
        public string? AgentCode { get; init; }
        /// <summary>Vé người hỏi <c>web:</c> (api ký) hoặc <c>job:</c> (Job ký). Không có / khác loại → từ chối, 0 token.</summary>
        public string? OnBehalfOf { get; init; }
        public IReadOnlyList<AssistantChatTurn> Messages { get; init; } = [];
        public string? CorrelationId { get; init; }
        /// <summary>Danh sách công cụ cố định của việc nền (AI-28.7) – null = mọi công cụ người hỏi được dùng.</summary>
        public IReadOnlyList<string>? OnlyTools { get; init; }
        /// <summary>AI-28.4: mã màn người hỏi đang mở (vd <c>wh-stock</c>) – nạp sẵn chỉ dẫn mảng việc của màn đó.</summary>
        public string? Screen { get; init; }
        /// <summary>AI-28.5: "" = theo quy tắc · <c>deep</c> = người hỏi bấm Phân tích kỹ (model bậc trên) · <c>top</c> = model cao nhất (chỉ người có quyền Sửa mục Trợ lý; lõi kiểm lại).</summary>
        public string? Tier { get; init; }
        /// <summary>AI-29.6: câu hỏi kèm tệp (header X-Delicare-File) → nạp thêm công cụ tep_* (không có tệp: không nạp – giữ khối cố định ≤ 7.000 token).</summary>
        public bool WithFile { get; init; }
    }

    public sealed class AssistantToolCall
    {
        public string Name { get; init; } = string.Empty;
        public int Status { get; init; }
        public int Chars { get; init; }
    }

    public sealed class AssistantChatResult
    {
        public int Status { get; init; } = 200;
        public string? Code { get; init; }
        public string? Message { get; init; }
        public string Reply { get; init; } = string.Empty;
        public string? Model { get; init; }
        public AssistantUsage Usage { get; init; } = AssistantUsage.Zero;
        public int Rounds { get; init; }
        public IReadOnlyList<AssistantToolCall> ToolCalls { get; init; } = [];
        public string? StopReason { get; init; }
        /// <summary>AI-28.4: mảng việc đã nạp chỉ dẫn riêng trong lượt (theo màn + công cụ đã gọi).</summary>
        public IReadOnlyList<string> Areas { get; init; } = [];
        /// <summary>AI-28.5: các model đã dùng theo thứ tự + lý do chọn / chuyển bậc (null = model mặc định, không chuyển).</summary>
        public IReadOnlyList<string> Models { get; init; } = [];
        public string? Escalation { get; init; }

        public static AssistantChatResult Fail(int status, string message, string? code = null) => new() { Status = status, Message = message, Code = code };
    }

    public interface IAssistantChatService
    {
        Task<AssistantChatResult> ChatAsync(AssistantChatRequest request, CancellationToken cancellationToken);
    }

    /// <summary>Mã từ chối riêng của lõi trợ lý.</summary>
    public static class AssistantCodes
    {
        /// <summary>D-214 e: Zalo ngoài phạm vi – lõi nội bộ không phục vụ người hỏi <c>zalo:</c>.</summary>
        public const string OutOfScope = "NGOAI_PHAM_VI";
        public const string NoModel = "CHUA_CAU_HINH_MODEL";
        public const string Busy = "TRO_LY_BAN";
        public const string Timeout = "QUA_THOI_GIAN";
        public const string ModelError = "LOI_MODEL";

        /// <summary>D-214 f6: công cụ hệ thống – không đưa vào chat.</summary>
        public static readonly IReadOnlySet<string> SystemTools = new HashSet<string>(StringComparer.Ordinal) { "ping", "lay_su_kien", "gui_canh_bao", "bao_chi_phi" };
    }

    public sealed class AssistantChatService(IAgentGatewayService gateway, IAssistantModel model, IOptionsMonitor<AgentOptions> options,
        IAgentCostService cost, IClock clock, IConfiguration configuration, IAgentQuotaService quota) : IAssistantChatService
    {
        public async Task<AssistantChatResult> ChatAsync(AssistantChatRequest request, CancellationToken cancellationToken)
        {
            var o = options.CurrentValue;
            var a = o.Assistant;
            string agent = string.IsNullOrWhiteSpace(request.AgentCode) ? "VIVI" : request.AgentCode.Trim().ToUpperInvariant();
            string correlation = string.IsNullOrWhiteSpace(request.CorrelationId) ? "chat:" + Guid.NewGuid().ToString("N")[..16] : request.CorrelationId!;
            string asker = request.OnBehalfOf?.Trim() ?? string.Empty;

            // (1) Người hỏi – kiểm TRƯỚC mọi thứ, 0 token (D-214 f1, e).
            if (asker.StartsWith(AgentGatewayService.ZaloAskerPrefix, StringComparison.Ordinal))
            {
                return AssistantChatResult.Fail(403, "Trợ lý nội bộ không phục vụ khách qua Zalo", AssistantCodes.OutOfScope);
            }
            if (!asker.StartsWith(AgentWebTicket.Prefix, StringComparison.Ordinal) && !asker.StartsWith(AgentJobTicket.Prefix, StringComparison.Ordinal))
            {
                Log.Warning("[Assistant] {Agent}: câu hỏi không có vé người hỏi – từ chối ({Code})", agent, AgentCallResult.MissingAsker);
                return AssistantChatResult.Fail(403, "Không xác định được người hỏi – trợ lý không trả dữ liệu", AgentCallResult.MissingAsker);
            }
            // AI-28.7: việc nền – mảng việc + danh sách công cụ CỐ ĐỊNH lấy từ schedules.json theo mã việc trong vé (bên gọi không tự khai được).
            bool isJob = asker.StartsWith(AgentJobTicket.Prefix, StringComparison.Ordinal);
            IReadOnlyList<string>? only = request.OnlyTools;
            if (isJob)
            {
                var job = AgentAiJobs.Find(configuration, AgentAiJobs.Root, AgentAiJobs.TaskOf(asker));
                if (job == null)
                {
                    Log.Warning("[Assistant] vé việc nền không khớp mục AI đang bật trong schedules.json – từ chối");
                    return AssistantChatResult.Fail(403, "Việc nền không có trong lịch AI (schedules.json)", AgentCallResult.MissingAsker);
                }
                agent = job.Agent;
                only = request.OnlyTools == null ? job.ListTool : [.. job.ListTool.Intersect(request.OnlyTools, StringComparer.Ordinal)];
            }
            // (2) Vé + quyền "Dùng Trợ lý" + danh sách công cụ theo quyền người hỏi – AgentGatewayService kiểm (cùng luật với MCP / REST).
            var (error, allowed) = await gateway.ListToolsForAssistantAsync(agent, asker);
            if (error.Status != 200)
            {
                return AssistantChatResult.Fail(error.Status, error.Message ?? "Từ chối", error.Code);
            }
            // Trò chuyện: bỏ công cụ hệ thống / chỉ của việc nền / chỉ của khách. Việc nền: đúng danh sách của việc (được cả ghi_ban_chu, gui_canh_bao…), trừ công cụ khách + báo chi phí.
            var tools = allowed.Where(t => isJob ? !AssistantTools.CustomerOnly(t) && t.Name != "bao_chi_phi" : AssistantTools.InChat(t) && (request.WithFile || !AssistantTools.FileTool(t)))
                .Where(t => only == null || only.Contains(t.Name, StringComparer.Ordinal))
                .ToList();
            // (3) Ngân sách (D-151) – việc nền vẫn chạy.
            if (!isJob && (await cost.BudgetStateAsync()).Blocked)
            {
                return AssistantChatResult.Fail(429, AgentCostService.BlockedMessage, AgentCostService.BlockedCode);
            }
            // (3b) AI-28.8 (D-214 i): hạn mức người hỏi / phòng ban – ≥ 100 %: chỉ model mặc định (hoặc chặn hẳn khi bật Agent:Quota:HardBlock). Việc nền không tính hạn mức.
            string? tier = request.Tier;
            if (!isJob && AgentWebTicket.Verify(configuration, asker, DateTime.UtcNow) is { } askerId)
            {
                var q = await quota.StateAsync(askerId);
                if (q.Level == AgentQuotaLevel.Block)
                {
                    return AssistantChatResult.Fail(429, AgentQuotaService.BlockedMessage, AgentQuotaService.BlockedCode);
                }
                if (q.Level == AgentQuotaLevel.Fast)
                {
                    tier = AssistantTiers.Fast;
                }
            }
            bool fastOnly = string.Equals(tier, AssistantTiers.Fast, StringComparison.OrdinalIgnoreCase);
            if (!model.Available)
            {
                return AssistantChatResult.Fail(503, "Trợ lý AI chưa được cấu hình khóa model – dùng Hỏi nhanh", AssistantCodes.NoModel);
            }
            var messages = History(request.Messages, Math.Max(2, a.HistoryTurns));
            if (messages.Count == 0)
            {
                return AssistantChatResult.Fail(400, "Câu hỏi trống");
            }
            // (4) Giới hạn số câu chạy cùng lúc (tổng + mỗi người).
            string who = asker.Split(':') is { Length: > 1 } p ? p[0] + ":" + p[1] : asker;
            using var lease = AssistantLimiter.TryEnter(who, Math.Max(1, a.MaxConcurrent), Math.Max(1, a.MaxConcurrentPerUser));
            if (lease == null)
            {
                return AssistantChatResult.Fail(429, "Trợ lý đang trả lời nhiều câu cùng lúc – anh/chị thử lại sau ít giây", AssistantCodes.Busy);
            }

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(isJob ? TimeSpan.FromSeconds(Math.Clamp(a.JobTimeoutSeconds, 30, 900)) : TimeSpan.FromSeconds(Math.Clamp(a.TimeoutSeconds, 5, 300)));
            // AI-28.5 (D-214 g): chọn bậc model bằng quy tắc máy chủ – không thêm lượt AI để phân loại.
            bool canTop = !fastOnly && string.Equals(tier, AssistantTiers.Top, StringComparison.OrdinalIgnoreCase) && await gateway.CanUseTopModelAsync(asker);
            string lastQuestion = messages.Count > 0 ? string.Concat(messages[^1].Content.Where(c => c.Kind == AssistantContent.TextKind).Select(c => c.Text)) : string.Empty;
            string modelName = a.DefaultModel;
            // AI-28.4: công cụ ĐỌC nạp sẵn (sắp theo tên – đệm ổn định); lệnh ĐỀ XUẤT ghi chỉ mở khi cần qua mo_lenh_ghi → lap_de_xuat (danh sách công cụ không đổi giữa cuộc).
            var reads = tools.Where(t => !AssistantWrites.IsPropose(t)).OrderBy(t => t.Name, StringComparer.Ordinal).ToList();
            var writes = tools.Where(AssistantWrites.IsPropose).OrderBy(t => t.Name, StringComparer.Ordinal).ToDictionary(t => t.Name, StringComparer.Ordinal);
            var specs = reads.Select(t => new AssistantToolSpec(t.Name, t.Description, t.InputSchemaJson)).ToList();
            if (writes.Count > 0)
            {
                specs.AddRange(AssistantWrites.Specs);
            }
            var allowedNames = reads.Select(t => t.Name).ToHashSet(StringComparer.Ordinal);
            var byName = tools.ToDictionary(t => t.Name, StringComparer.Ordinal);
            bool writesOpened = false;
            var areas = AssistantWrites.InitialAreas(agent, request.Screen, tools, a.MaxScreenAreas);
            var (current, escalation) = AssistantTiers.Start(a, tier, canTop, areas, lastQuestion);
            if (!fastOnly && current == a.DefaultModel && a.StrongModel != a.DefaultModel)
            {
                specs.Add(AssistantTiers.EscalateSpec); // Haiku tự xin chuyển khi câu khó / thiếu dữ liệu
            }
            var models = new List<string> { current };
            var usageBy = new Dictionary<string, AssistantUsage>(StringComparer.Ordinal);
            int toolRounds = 0;
            string fixedPrompt = AssistantPrompt.Fixed();
            string dynamicPrompt = AssistantPrompt.Dynamic(clock.Now, areas);
            var usage = AssistantUsage.Zero;
            var calls = new List<AssistantToolCall>();
            string reply = string.Empty, stop = "end_turn";
            int round = 0;
            try
            {
                int maxRounds = Math.Max(1, a.MaxRounds);
                while (round < maxRounds)
                {
                    round++;
                    bool last = round == maxRounds;
                    var turn = await model.CreateAsync(new AssistantModelRequest
                    {
                        Model = current, MaxTokens = Math.Max(256, a.MaxOutputTokens), SystemFixed = fixedPrompt, SystemDynamic = dynamicPrompt,
                        Tools = specs, Messages = messages.ToList(), AllowTools = !last && specs.Count > 0,
                        Effort = current == a.DefaultModel || string.IsNullOrWhiteSpace(a.StrongEffort) ? null : a.StrongEffort.Trim().ToLowerInvariant(),
                    }, cts.Token);
                    usage = usage.Add(turn.Usage);
                    stop = turn.StopReason;
                    modelName = string.IsNullOrEmpty(turn.Model) ? current : turn.Model;
                    usageBy[modelName] = (usageBy.TryGetValue(modelName, out var u0) ? u0 : AssistantUsage.Zero).Add(turn.Usage);
                    messages.Add(new AssistantMessage("assistant", turn.Content));
                    var uses = turn.Content.Where(c => c.Kind == AssistantContent.ToolUseKind).ToList();
                    if (turn.StopReason != "tool_use" || uses.Count == 0)
                    {
                        reply = string.Join("\n", turn.Content.Where(c => c.Kind == AssistantContent.TextKind && !string.IsNullOrWhiteSpace(c.Text)).Select(c => c.Text!.Trim()));
                        break;
                    }
                    var results = new List<AssistantContent>();
                    var touched = new List<string>();
                    string? askedUp = null;
                    bool openedNow = false;
                    foreach (var use in uses)
                    {
                        string name = use.ToolName ?? string.Empty;
                        AssistantContent r;
                        if (name == AssistantTiers.EscalateTool && specs.Contains(AssistantTiers.EscalateSpec))
                        {
                            bool can = current == a.DefaultModel;
                            askedUp = can ? AssistantTiers.Reason(use.Input) : null;
                            r = AssistantContent.OfToolResult(use.ToolUseId!, can
                                ? JsonSerializer.Serialize(new { da_chuyen = true, ghi_chu = "Vòng sau dùng model mạnh hơn – kết quả công cụ đã có vẫn dùng được, không cần gọi lại." }, AssistantToolResult.ModelJson)
                                : ErrorJson("Đang dùng model mạnh – trả lời bằng dữ liệu đã có"), !can);
                            calls.Add(new AssistantToolCall { Name = name, Status = can ? 200 : 400 });
                        }
                        else if (writes.Count > 0 && name == AssistantWrites.OpenTool)
                        {
                            writesOpened = true;
                            openedNow = true;
                            var open = AssistantWrites.Open(writes.Values, use.Input);
                            r = AssistantContent.OfToolResult(use.ToolUseId!, open.Json, false);
                            touched.AddRange(open.Areas);
                            calls.Add(new AssistantToolCall { Name = name, Status = 200, Chars = open.Json.Length });
                        }
                        else if (writes.Count > 0 && name == AssistantWrites.ProposeTool)
                        {
                            var (cmd, args) = AssistantWrites.ReadPropose(use.Input);
                            if (!writesOpened)
                            {
                                r = AssistantContent.OfToolResult(use.ToolUseId!, ErrorJson($"Gọi {AssistantWrites.OpenTool} trước để xem lệnh được dùng"), true);
                                calls.Add(new AssistantToolCall { Name = name, Status = 400 });
                            }
                            else if (cmd == null || !writes.TryGetValue(cmd, out var wt))
                            {
                                r = AssistantContent.OfToolResult(use.ToolUseId!, ErrorJson($"Lệnh «{cmd}» không dùng được trong cuộc này"), true);
                                calls.Add(new AssistantToolCall { Name = cmd ?? name, Status = 403 });
                            }
                            else
                            {
                                var res = await gateway.CallForAssistantAsync(agent, asker, wt.Name, args, correlation);
                                string body = res.Status == 200
                                    ? AssistantToolResult.Fit(JsonSerializer.Serialize(res.Data, AssistantToolResult.ModelJson), Math.Max(500, a.ToolResultMaxChars))
                                    : ErrorJson(res.Message ?? "Lỗi công cụ");
                                r = AssistantContent.OfToolResult(use.ToolUseId!, body, res.Status != 200);
                                calls.Add(new AssistantToolCall { Name = wt.Name, Status = res.Status, Chars = body.Length });
                                touched.AddRange(AssistantWrites.AreasOf(wt));
                            }
                        }
                        else if (!allowedNames.Contains(name))
                        {
                            // Model gọi công cụ ngoài danh sách đã nạp (bịa tên / lệnh cài trong dữ liệu) → từ chối, không chạy.
                            r = AssistantContent.OfToolResult(use.ToolUseId!, ErrorJson($"Công cụ «{name}» không dùng được trong cuộc này"), true);
                            calls.Add(new AssistantToolCall { Name = name, Status = 403 });
                        }
                        else
                        {
                            var res = await gateway.CallForAssistantAsync(agent, asker, name, use.Input, correlation);
                            string body = res.Status == 200
                                ? AssistantToolResult.Fit(JsonSerializer.Serialize(res.Data, AssistantToolResult.ModelJson), Math.Max(500, a.ToolResultMaxChars))
                                : ErrorJson(res.Message ?? "Lỗi công cụ");
                            r = AssistantContent.OfToolResult(use.ToolUseId!, body, res.Status != 200);
                            calls.Add(new AssistantToolCall { Name = name, Status = res.Status, Chars = body.Length });
                            if (byName.TryGetValue(name, out var td))
                            {
                                touched.AddRange(AssistantWrites.AreasOf(td));
                            }
                        }
                        results.Add(r);
                    }
                    // AI-28.4: mảng việc mới chạm tới → chỉ dẫn riêng của mảng đi bằng TIN HỆ THỐNG sau kết quả công cụ (kênh của hệ thống, không lẫn với dữ liệu;
                    // không sửa khối system đầu → đệm giữ nguyên). Model không hỗ trợ tin hệ thống giữa cuộc → Agent:Assistant:MidSystemMessages=false: gắn chữ sau kết quả.
                    string? areaText = AssistantWrites.NewAreasText(touched, areas);
                    if (areaText != null && !a.MidSystemMessages)
                    {
                        results.Add(AssistantContent.OfText(areaText));
                    }
                    messages.Add(new AssistantMessage("user", results));
                    if (areaText != null && a.MidSystemMessages)
                    {
                        messages.Add(new AssistantMessage("system", [AssistantContent.OfText(areaText)]));
                    }
                    // AI-28.5 (D-214 g): Haiku tự xin · mở lệnh ghi · quá N vòng công cụ → model bậc trên, giữ nguyên hội thoại + kết quả công cụ đã có.
                    toolRounds++;
                    if (!fastOnly && current == a.DefaultModel && a.StrongModel != a.DefaultModel)
                    {
                        string? why = askedUp != null ? "tro_ly_xin: " + askedUp
                            : openedNow ? "lenh_ghi"
                            : toolRounds >= Math.Max(1, a.EscalateAfterToolRounds) ? $"qua_{toolRounds}_vong_cong_cu" : null;
                        if (why != null)
                        {
                            current = a.StrongModel;
                            escalation = why;
                            models.Add(current);
                            maxRounds = Math.Max(maxRounds, round + 2); // model bậc trên có ít nhất 2 vòng
                            Log.Information("[Assistant] {Agent} {Corr}: chuyển {From} → {To} ({Why})", agent, correlation, a.DefaultModel, current, why);
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                Log.Information("[Assistant] {Agent} {Corr}: người hỏi ngắt sau {Rounds} vòng", agent, correlation, round);
                await RecordCostsAsync(agent, correlation, asker, usageBy);
                return new AssistantChatResult { Status = 499, Code = "NGUOI_HOI_NGAT", Message = "Đã dừng", Usage = usage, Rounds = round, ToolCalls = calls, Model = modelName };
            }
            catch (OperationCanceledException)
            {
                Log.Warning("[Assistant] {Agent} {Corr}: quá {Sec}s sau {Rounds} vòng", agent, correlation, a.TimeoutSeconds, round);
                await RecordCostsAsync(agent, correlation, asker, usageBy);
                return new AssistantChatResult { Status = 504, Code = AssistantCodes.Timeout, Message = "Trợ lý trả lời quá lâu – anh/chị hỏi gọn hơn hoặc thử lại", Usage = usage, Rounds = round, ToolCalls = calls, Model = modelName };
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[Assistant] {Agent} {Corr}: lỗi gọi model", agent, correlation);
                await RecordCostsAsync(agent, correlation, asker, usageBy);
                return new AssistantChatResult { Status = 502, Code = AssistantCodes.ModelError, Message = "Trợ lý AI tạm thời không kết nối được – thử lại sau ít phút hoặc dùng Hỏi nhanh", Usage = usage, Rounds = round, ToolCalls = calls, Model = modelName };
            }
            if (stop == "refusal")
            {
                reply = "Em không trả lời được câu này.";
            }
            else if (reply.Length == 0)
            {
                reply = "Em chưa trả lời được câu này – anh/chị thử hỏi gọn hơn (theo ngày, theo mã chứng từ…).";
            }
            else if (stop == "max_tokens")
            {
                reply += "\n\n_(Câu trả lời dài, đã cắt – hỏi tiếp phần anh/chị cần.)_";
            }
            await RecordCostsAsync(agent, correlation, asker, usageBy);
            Log.Information("[Assistant] {Agent} {Corr} {Models} ({Why}): {Rounds} vòng, {Tools} công cụ, token vào {In} / ghi đệm {Cw} / đọc đệm {Cr} / ra {Out}",
                agent, correlation, string.Join("→", models), escalation ?? "mặc định", round, calls.Count, usage.Input, usage.CacheWrite, usage.CacheRead, usage.Output);
            return new AssistantChatResult { Reply = reply, Model = modelName, Usage = usage, Rounds = round, ToolCalls = calls, StopReason = stop, Areas = areas, Models = models, Escalation = escalation };
        }

        private static string ErrorJson(string message) => JsonSerializer.Serialize(new { loi = message }, AssistantToolResult.ModelJson);

        /// <summary>Lịch sử từ api: chỉ user / assistant có chữ, cắt 4.000 ký tự / lượt, gộp lượt liền cùng vai, bắt đầu bằng user, kết thúc bằng user.</summary>
        public static List<AssistantMessage> History(IReadOnlyList<AssistantChatTurn> turns, int maxTurns)
        {
            var list = new List<(string Role, string Text)>();
            foreach (var t in turns.Where(t => t.Role is "user" or "assistant" && !string.IsNullOrWhiteSpace(t.Content)).TakeLast(maxTurns + 1))
            {
                string text = t.Content.Length > 4000 ? t.Content[..4000] : t.Content;
                if (list.Count > 0 && list[^1].Role == t.Role)
                {
                    list[^1] = (t.Role, list[^1].Text + "\n\n" + text);
                }
                else
                {
                    list.Add((t.Role, text));
                }
            }
            while (list.Count > 0 && list[0].Role != "user")
            {
                list.RemoveAt(0);
            }
            if (list.Count == 0 || list[^1].Role != "user")
            {
                return [];
            }
            return list.Select(x => new AssistantMessage(x.Role, [AssistantContent.OfText(x.Text)])).ToList();
        }

        /// <summary>D-214 h: ghi chi phí từ usage thật (AgentCostService – IntegrationLog COST, khóa lượt chống ghi 2 lần). AI-28.8 tách 4 loại token / đơn giá.</summary>
        /// <summary>AI-28.5: mỗi model một dòng chi phí (đơn giá riêng) – lượt đầu khóa theo mã lượt, model chuyển sau thêm hậu tố.</summary>
        private async Task RecordCostsAsync(string agent, string correlation, string asker, Dictionary<string, AssistantUsage> usageBy)
        {
            int i = 0;
            foreach (var (m, u) in usageBy)
            {
                await RecordCostAsync(agent, i++ == 0 ? correlation : correlation + "#" + i, asker, m, u);
            }
        }

        private async Task RecordCostAsync(string agent, string correlation, string asker, string modelName, AssistantUsage usage)
        {
            if (usage.Total == 0)
            {
                return;
            }
            try
            {
                // Ghi qua gateway (hàm riêng – model không gọi được): tài khoản dịch vụ trợ lý + người hỏi, kênh theo vé, khóa lượt chống ghi 2 lần.
                var args = JsonSerializer.SerializeToElement(new
                {
                    mo_hinh = modelName, token_vao = usage.Input + usage.CacheWrite + usage.CacheRead, token_ra = usage.Output,
                    token_ghi_dem = usage.CacheWrite, token_doc_dem = usage.CacheRead, luot = correlation,
                });
                var r = await gateway.RecordCostForAssistantAsync(agent, asker, args, correlation);
                if (r.Status != 200)
                {
                    Log.Warning("[Assistant] {Agent} {Corr}: không ghi được chi phí – {Status} {Msg}", agent, correlation, r.Status, r.Message);
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[Assistant] {Agent} {Corr}: không ghi được chi phí", agent, correlation);
            }
        }
    }

    /// <summary>
    /// Cắt kết quả công cụ theo KÝ TỰ (D-214, AI-28.2): không cắt giữa JSON – bớt dòng cuối của danh sách dài nhất (ghi "còn N dòng"), rồi cắt chuỗi dài nhất;
    /// vẫn quá → câu báo thu hẹp câu hỏi.
    /// </summary>
    public static class AssistantToolResult
    {
        public const string MoreKey = "_con_lai";

        /// <summary>JSON gửi model: giữ nguyên chữ Việt (không mã hóa \uXXXX – mã hóa làm số token tăng nhiều lần); camelCase như web.</summary>
        public static readonly JsonSerializerOptions ModelJson = new(AgentToolRegistry.WebJson) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        public static string Fit(string json, int maxChars)
        {
            if (json.Length <= maxChars)
            {
                return json;
            }
            JsonNode? root;
            try
            {
                root = JsonNode.Parse(json);
            }
            catch (JsonException)
            {
                return TooBig(json.Length);
            }
            if (root is JsonArray rootArray)
            {
                root = new JsonObject { ["dong"] = rootArray };
            }
            if (root is not JsonObject obj)
            {
                return root is JsonValue v && v.TryGetValue(out string? s) && s != null ? JsonSerializer.Serialize(Cut(s, maxChars - 40), ModelJson) : TooBig(json.Length);
            }
            var removed = new Dictionary<JsonArray, int>();
            string text = obj.ToJsonString(ModelJson);
            // (a) bớt dòng của mảng dài nhất (mảng nào còn > 1 phần tử)
            while (text.Length > maxChars)
            {
                var arr = Arrays(obj).Where(x => x.Count > 1).OrderByDescending(x => x.ToJsonString().Length).FirstOrDefault();
                if (arr == null)
                {
                    break;
                }
                int drop = Math.Max(1, arr.Count / 4);
                for (int i = 0; i < drop && arr.Count > 1; i++)
                {
                    arr.RemoveAt(arr.Count - 1);
                }
                removed[arr] = removed.GetValueOrDefault(arr) + drop;
                text = Mark(obj, removed);
            }
            // (b) cắt chuỗi dài nhất
            int guard = 0;
            while (text.Length > maxChars && guard++ < 20)
            {
                var longest = Strings(obj).OrderByDescending(x => x.Value.Length).FirstOrDefault();
                if (longest.Node == null || longest.Value.Length < 200)
                {
                    break;
                }
                int keep = Math.Max(100, longest.Value.Length - (text.Length - maxChars) - 80);
                longest.Node.ReplaceWith(JsonValue.Create(Cut(longest.Value, keep)));
                text = Mark(obj, removed);
            }
            return text.Length <= maxChars ? text : TooBig(json.Length);
        }

        private static string Mark(JsonObject obj, Dictionary<JsonArray, int> removed)
        {
            int n = removed.Values.Sum();
            if (n > 0)
            {
                obj[MoreKey] = $"còn {n} dòng chưa gửi – hỏi hẹp hơn (theo ngày, theo mã…) để xem";
            }
            return obj.ToJsonString(ModelJson);
        }

        private static string Cut(string s, int keep) => s.Length <= keep ? s : s[..Math.Max(0, keep)] + $"… (còn {s.Length - keep} ký tự)";

        private static string TooBig(int len) => JsonSerializer.Serialize(new { loi = $"Kết quả quá lớn ({len} ký tự) – hãy hỏi hẹp hơn (theo ngày, theo mã…)" }, ModelJson);

        private static IEnumerable<JsonArray> Arrays(JsonNode? node)
        {
            if (node is JsonArray a)
            {
                yield return a;
                foreach (var x in a.SelectMany(Arrays))
                {
                    yield return x;
                }
            }
            else if (node is JsonObject o)
            {
                foreach (var x in o.Select(p => p.Value).SelectMany(Arrays))
                {
                    yield return x;
                }
            }
        }

        private static IEnumerable<(JsonValue Node, string Value)> Strings(JsonNode? node)
        {
            if (node is JsonValue v && v.TryGetValue(out string? s) && s != null)
            {
                yield return (v, s);
            }
            else if (node is JsonArray a)
            {
                foreach (var x in a.SelectMany(Strings))
                {
                    yield return x;
                }
            }
            else if (node is JsonObject o)
            {
                foreach (var x in o.Where(p => p.Key != MoreKey).Select(p => p.Value).SelectMany(Strings))
                {
                    yield return x;
                }
            }
        }
    }

    /// <summary>Đếm số câu đang chạy (tổng + mỗi người) – trong 1 tiến trình toolgateway.</summary>
    internal static class AssistantLimiter
    {
        private static int _total;
        private static readonly ConcurrentDictionary<string, int> PerUser = new(StringComparer.Ordinal);

        public static IDisposable? TryEnter(string who, int max, int maxPerUser)
        {
            if (Interlocked.Increment(ref _total) > max)
            {
                Interlocked.Decrement(ref _total);
                return null;
            }
            if (PerUser.AddOrUpdate(who, 1, (_, v) => v + 1) > maxPerUser)
            {
                Release(who);
                return null;
            }
            return new Lease(who);
        }

        private static void Release(string who)
        {
            PerUser.AddOrUpdate(who, 0, (_, v) => Math.Max(0, v - 1));
            Interlocked.Decrement(ref _total);
        }

        private sealed class Lease(string who) : IDisposable
        {
            private int _done;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _done, 1) == 0)
                {
                    Release(who);
                }
            }
        }
    }
}
