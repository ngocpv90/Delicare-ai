using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Identity;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement.Agent
{
    /// <summary>Ngữ cảnh 1 lời gọi công cụ của agent (AI-1 / AI-2, D-133).</summary>
    public sealed class AgentToolContext
    {
        public string AgentCode { get; init; } = string.Empty;
        public Guid AgentUserId { get; init; }
        /// <summary>Người đang hỏi (tra từ <c>UserExternalIdentity</c>); null = việc theo lịch, chỉ quyền agent.</summary>
        public Guid? AskingUserId { get; init; }
        /// <summary>AI-19: người hỏi là KHÁCH (tài khoản CUSTOMER liên kết Zalo) → mã khách; công cụ chỉ trả / ghi dữ liệu của khách này.</summary>
        public Guid? CustomerId { get; init; }
        public string CorrelationId { get; init; } = string.Empty;
        public IServiceProvider Services { get; init; } = null!;
        /// <summary>Hỏi nhanh (không gửi AI): số dòng tối đa công cụ được trả thay cho Agent:MaxRows – để đếm / tổng đúng.</summary>
        public int? RowLimit { get; init; }
        /// <summary>AI-25.7: kênh của lượt (WEB / TELEGRAM / ZALO / LICH / KHAC – AgentCostService.ChannelOf) – ghi kèm chi phí.</summary>
        public string? Channel { get; init; }
        /// <summary>AI-28.3: lời gọi từ lõi trợ lý (một trợ lý chung) – kho tri thức dùng phạm vi trợ lý (không BOD, không 70-HS – D-214 f5).</summary>
        public bool Assistant { get; init; }
    }

    /// <summary>
    /// 1 công cụ của ToolGateway: tên (giữ tên hàm cũ LEGACY_GATEWAY.md nếu có, mới thì snake_case), mô tả tiếng Việt cho mô hình, schema tham số (JSON Schema),
    /// màn dùng kiểm quyền Xem (agent ∩ người hỏi), agent được dùng (rỗng = mọi agent), và hàm chạy – CHỈ gọi method Service sẵn có (không SQL riêng).
    /// </summary>
    public sealed class AgentToolDef
    {
        public string Name { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public string InputSchemaJson { get; init; } = "{\"type\":\"object\",\"properties\":{}}";
        public string? ScreenId { get; init; }
        public IReadOnlyList<string> Agents { get; init; } = [];
        public Func<AgentToolContext, JsonElement, Task<object?>> RunAsync { get; init; } = (_, _) => Task.FromResult<object?>(null);
        /// <summary>AI-19: công cụ dành cho KHÁCH (CSKH – Zalo) – chỉ trả / ghi dữ liệu của khách đang hỏi (ctx.CustomerId). Người hỏi là khách chỉ dùng được loại này.</summary>
        public bool CustomerScoped { get; init; }

        public bool AllowedFor(string agentCode) => Agents.Count == 0 || Agents.Contains(agentCode, StringComparer.OrdinalIgnoreCase);
    }

    public sealed class AgentCallRequest
    {
        public string? AgentCode { get; init; }
        public string? AgentKey { get; init; }
        /// <summary>Mã định danh ngoài của người hỏi (vd Telegram user id) – header <c>X-On-Behalf-Of</c>.</summary>
        public string? OnBehalfOf { get; init; }
        public string Tool { get; init; } = string.Empty;
        public JsonElement Arguments { get; init; }
        public string? CorrelationId { get; init; }

        /// <summary>AI-28.2: lời gọi từ lõi trợ lý CÙNG tiến trình (đã kiểm Bearer + vé người hỏi) – bỏ qua khóa agent. <c>internal</c>: lớp HTTP / MCP
        /// của toolgateway (assembly khác) không đặt được, nên không ai từ ngoài bỏ qua khóa agent. Vé người hỏi + quyền vẫn kiểm như thường.</summary>
        internal bool TrustedInProcess { get; init; }
    }

    /// <summary>Kết quả gọi công cụ – <c>Status</c> theo HTTP: 200 / 400 / 401 / 403 / 404 / 429 / 500 / 503.</summary>
    public sealed class AgentCallResult
    {
        public int Status { get; init; } = 200;
        public string? Message { get; init; }
        public object? Data { get; init; }
        /// <summary>AI-23.4 (D-142): mã từ chối người hỏi – CHUA_LIEN_KET / KHONG_CO_QUYEN_TRO_LY / BOT_TRO_LY_TAT (Hermes trả đúng câu theo SOUL).</summary>
        public string? Code { get; init; }
        public static AgentCallResult Ok(object? data) => new() { Status = 200, Data = data };
        public static AgentCallResult Fail(int status, string message, string? code = null) => new() { Status = status, Message = message, Code = code };

        public const string NotLinked = "CHUA_LIEN_KET";
        public const string NoAssistantRight = "KHONG_CO_QUYEN_TRO_LY";
        public const string AssistantOff = "BOT_TRO_LY_TAT";
        /// <summary>AI-23.1: mục quyền "Dùng bot Trợ lý" – người hỏi qua Telegram / web phải có quyền Xem.</summary>
        public const string AssistantScreen = "ai-bot-tro-ly";
        public const string AssistantBot = "TRO_LY";
        /// <summary>AI-28.1 (D-214 f1): lời gọi không có người hỏi hợp lệ và không phải việc nền có vé ký → từ chối, 0 dữ liệu.</summary>
        public const string MissingAsker = "THIEU_NGUOI_HOI";
    }

    /// <summary>Kết quả kiểm danh tính agent (AI-2): agent hợp lệ hay mã lỗi + câu báo.</summary>
    /// <param name="JobTask">AI-28.1: việc nền đã xác thực bằng vé <c>job:</c> (Job ký) – mã việc; null = có người hỏi.</param>
    public sealed record AgentIdentity(string AgentCode, Guid AgentUserId, Guid? AskingUserId, Guid? CustomerId = null, string? JobTask = null);

    /// <summary>
    /// AI-1 (D-133): lõi ToolGateway – danh sách công cụ + gọi công cụ. ToolGateway (MCP <c>/mcp</c> + REST <c>/tools/{name}</c>), web (Trung tâm agent) và test
    /// đều đi qua đây. Mỗi lời gọi chạy trong <c>ICurrentActor.BeginScope(ActorInfo.ForAgent(...))</c> nên CreatedBy / nhật ký ghi đúng agent.
    /// </summary>
    public interface IAgentGatewayService
    {
        Task<(AgentCallResult Error, IReadOnlyList<AgentToolDef> Tools)> ListToolsAsync(AgentCallRequest request);
        Task<AgentCallResult> CallAsync(AgentCallRequest request);

        /// <summary>AI-28.2: lõi trợ lý (cùng tiến trình) liệt kê công cụ cho người hỏi – không cần khóa agent; vé + quyền kiểm như thường.</summary>
        Task<(AgentCallResult Error, IReadOnlyList<AgentToolDef> Tools)> ListToolsForAssistantAsync(string agentCode, string? onBehalfOf);

        /// <summary>AI-28.2: lõi trợ lý gọi 1 công cụ cho người hỏi – kiểm lại quyền MỖI lần gọi (D-214 f2), ghi IntegrationLog như lời gọi ngoài.</summary>
        Task<AgentCallResult> CallForAssistantAsync(string agentCode, string? onBehalfOf, string tool, JsonElement arguments, string? correlationId);

        /// <summary>AI-28.2 / 28.3: lõi trợ lý ghi chi phí từ usage thật – model KHÔNG gọi được (bao_chi_phi bị chặn trong chat, D-214 f6 / h).</summary>
        Task<AgentCallResult> RecordCostForAssistantAsync(string agentCode, string? onBehalfOf, JsonElement arguments, string? correlationId);
        /// <summary>AI-28.5 (D-214 g): người hỏi (vé web hợp lệ) có quyền Sửa mục Trợ lý → được chọn model cao nhất. Lõi kiểm lại, không tin tham số api gửi.</summary>
        Task<bool> CanUseTopModelAsync(string? onBehalfOf);
    }

    public static partial class AgentToolRegistry
    {
        public const string Version = "ai-3";
        private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
        public static JsonSerializerOptions WebJson => Web;

        /// <summary>Danh bạ công cụ (AI-1: ping; AI-3 thêm công cụ đọc).</summary>
        public static IReadOnlyList<AgentToolDef> All { get; } = [.. Build(), .. ReadTools(), .. OpsReadTools(), .. AlertTools(), .. CostTools(), .. KnowledgeTools(), .. Wave3Tools(), .. CustomerTools(), .. CommandTools(), .. FileTools()];

        // ---- tham số công cụ (JSON Schema đơn giản) ----
        public static string? Str(JsonElement a, string k) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s.Trim() : null;
        public static bool? Bool(JsonElement a, string k) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var v) ? v.ValueKind == JsonValueKind.True ? true : v.ValueKind == JsonValueKind.False ? false : null : null;
        public static int MaxRows(AgentToolContext ctx) => ctx.RowLimit ?? Math.Clamp(Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetService<IOptions<AgentOptions>>(ctx.Services)?.Value.MaxRows ?? 50, 1, 500);

        public static AgentToolDef? Find(string? name) => All.FirstOrDefault(t => string.Equals(t.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));

        public static string Serialize(object? data) => JsonSerializer.Serialize(data, Web);

        /// <summary>Số dòng của kết quả (đếm mảng "items" / "rows" nếu có) – ghi nhật ký.</summary>
        public static int RowsOf(object? data)
        {
            if (data == null) return 0;
            var e = JsonSerializer.SerializeToElement(data, Web);
            foreach (var k in new[] { "items", "rows", "list" })
            {
                if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var a) && a.ValueKind == JsonValueKind.Array) return a.GetArrayLength();
            }
            return e.ValueKind == JsonValueKind.Array ? e.GetArrayLength() : 1;
        }

        private static List<AgentToolDef> Build() =>
        [
            new AgentToolDef
            {
                Name = "ping",
                Description = "Kiểm tra kết nối ToolGateway: trả giờ máy chủ (giờ Việt Nam), phiên bản danh bạ công cụ và agent đang gọi.",
                RunAsync = (ctx, _) => Task.FromResult<object?>(new
                {
                    ok = true, version = Version, agent = ctx.AgentCode, correlationId = ctx.CorrelationId,
                    time = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, OperatingSystem.IsWindows() ? "SE Asia Standard Time" : "Asia/Ho_Chi_Minh").ToString("yyyy-MM-dd HH:mm:ss"),
                }),
            },
            new AgentToolDef
            {
                Name = "get_ton_kho",
                Description = "Tồn kho nguyên liệu theo kho: tồn thực, đã giữ, khả dụng, dưới ngưỡng an toàn. Lọc theo từ khóa (mã / tên nguyên liệu) hoặc chỉ dòng dưới ngưỡng an toàn.",
                InputSchemaJson = """{"type":"object","properties":{"tu_khoa":{"type":"string","description":"Mã hoặc tên nguyên liệu"},"duoi_toi_thieu":{"type":"boolean","description":"Chỉ nguyên liệu dưới ngưỡng an toàn"}}}""",
                ScreenId = "scm-inv-balance",
                Agents = ["VIVI", "WH", "KITCHEN", "PROC", "PLAN"],
                RunAsync = async (ctx, args) =>
                {
                    var svc = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<IInventoryBalanceService>(ctx.Services);
                    if (Bool(args, "duoi_toi_thieu") == true)
                    {
                        // KHO-2.4 (D-164 i): cùng hàm với chuông / Kho hôm nay – theo mã gốc (Kho + kho bảo quản chưa nấu), có PO đúng hẹn thì ghi số đang về (MH-1.1 – vẫn là dưới mức).
                        var low = (await svc.GetBelowMin()).Data?.ListItem ?? [];
                        string? kw = Str(args, "tu_khoa");
                        if (!string.IsNullOrWhiteSpace(kw)) low = [.. low.Where(x => (x.IngredientName ?? "").Contains(kw, StringComparison.OrdinalIgnoreCase) || (x.IngredientCode ?? "").Contains(kw, StringComparison.OrdinalIgnoreCase))];
                        int lmax = MaxRows(ctx);
                        return new
                        {
                            total = low.Count, truncated = low.Count > lmax,
                            items = low.Take(lmax).Select(x => new { kho = x.KitchenQuantity > 0 ? "Kho + kho bảo quản" : "Kho", ma = x.IngredientCode, ten = x.IngredientName, dvt = x.UnitName, ton = x.Quantity, kha_dung = x.Quantity, toi_thieu = x.MinimumStock, trang_thai = x.StatusText }),
                        };
                    }
                    var r = await svc.GetSummary(new AppDelicare.Model.Request.Custom.InventorySummaryRequest { SearchText = Str(args, "tu_khoa"), BelowMin = Bool(args, "duoi_toi_thieu") });
                    int max = MaxRows(ctx);
                    var list = (r.ListData ?? []).ToList();
                    return new
                    {
                        total = list.Count, truncated = list.Count > max,
                        items = list.Take(max).Select(x => new { kho = x.WarehouseName, ma = x.IngredientCode, ten = x.IngredientName, dvt = x.UnitName, ton = x.OnHandQuantity, da_giu = x.ReservedQuantity, kha_dung = x.AvailableQuantity }),
                    };
                },
            },
        ];
    }

    /// <summary>
    /// AI-2 (D-133): gọi công cụ có xác thực. Thứ tự kiểm: <c>Agent:Enabled</c> (503) → mã + khóa agent (401; khóa = biến môi trường tên ở
    /// <c>BotConfiguration.SecretReference</c>, so SHA-256 thời gian cố định) → <c>BotStatus</c> Active (403) → giới hạn / phút (429) → công cụ có (404) và thuộc
    /// danh sách agent (403) → <c>Agent:ReadOnly</c> chặn <c>propose_*</c> (403) → quyền Xem màn của công cụ: agent ∩ người hỏi (403). Người hỏi = <c>X-On-Behalf-Of</c>
    /// tra <c>UserExternalIdentity</c> kênh Telegram; không tra được → chỉ quyền agent + cảnh báo log. Chạy trong <c>BeginScope(ActorInfo.ForAgent)</c>.
    /// Mọi lời gọi (kể cả bị từ chối) ghi 1 dòng <c>IntegrationLog</c> (kênh HERMES, OperationCode = công cụ, ErrorCode = AGENT:&lt;mã&gt; / mã lỗi,
    /// ErrorMessage = JSON {ms, user, rows} – GAP-AI-LOG tạm, PayloadHash = SHA-256 tham số).
    /// </summary>
    public class AgentGatewayService(IServiceProvider services, ICurrentActor currentActor, IUnitOfWork unitOfWork, IPermissionService permissions,
        IOptionsMonitor<AgentOptions> options, IConfiguration configuration, IMemoryCache cache, IClock clock) : IAgentGatewayService
    {
        public const string ChannelCode = "HERMES";
        /// <summary>AI-19: tiền tố X-On-Behalf-Of khi người hỏi là khách Zalo (Hermes / API chuyển nguyên id Zalo kèm tiền tố).</summary>
        public const string ZaloAskerPrefix = "zalo:";
        private readonly IServiceProvider _services = services;
        private readonly ICurrentActor _currentActor = currentActor;
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IPermissionService _permissions = permissions;
        private readonly IOptionsMonitor<AgentOptions> _options = options;
        private readonly IConfiguration _configuration = configuration;
        private readonly IMemoryCache _cache = cache;

        private sealed record Auth(AgentCallResult? Error, AgentIdentity? Identity, Guid? ChannelId);

        /// <summary>Kiểm danh tính agent + người hỏi (dùng cho liệt kê và gọi công cụ).</summary>
        private async Task<Auth> AuthenticateAsync(AgentCallRequest request, bool countRate)
        {
            var o = _options.CurrentValue;
            var db = _unitOfWork.DbContext;
            var channel = await db.IntegrationChannel.AsNoTracking().Where(c => !c.IsDeleted && c.ChannelCode == ChannelCode).Select(c => new { c.Id, c.ChannelStatus }).FirstOrDefaultAsync();
            if (!o.Enabled || channel == null || channel.ChannelStatus != "Active")
            {
                return new Auth(AgentCallResult.Fail(503, "Trợ lý AI đang tắt"), null, channel?.Id);
            }
            string code = (request.AgentCode ?? string.Empty).Trim().ToUpperInvariant();
            if (code.Length == 0 || (!request.TrustedInProcess && string.IsNullOrEmpty(request.AgentKey)))
            {
                return new Auth(AgentCallResult.Fail(401, "Thiếu mã hoặc khóa agent"), null, channel.Id);
            }
            var bot = await db.BotConfiguration.AsNoTracking().Where(b => !b.IsDeleted && b.IntegrationChannelId == channel.Id && b.BotCode == code)
                .Select(b => new { b.BotStatus, b.SecretReference }).FirstOrDefaultAsync();
            if (bot == null)
            {
                return new Auth(AgentCallResult.Fail(401, request.TrustedInProcess ? $"Không có mảng việc {code}" : "Khóa agent không đúng"), null, channel.Id);
            }
            if (!request.TrustedInProcess)
            {
                string? secret = bot.SecretReference is { Length: > 0 } name ? Environment.GetEnvironmentVariable(name) ?? _configuration[name] : null;
                if (string.IsNullOrEmpty(secret) || !SameKey(secret, request.AgentKey!))
                {
                    return new Auth(AgentCallResult.Fail(401, "Khóa agent không đúng"), null, channel.Id);
                }
            }
            if (bot.BotStatus != "Active")
            {
                return new Auth(AgentCallResult.Fail(403, $"Agent {code} đang tắt"), null, channel.Id);
            }
            if (countRate && o.RateLimitPerMinute > 0)
            {
                string key = $"agent-rate:{code}:{DateTime.UtcNow:yyyyMMddHHmm}";
                var counter = _cache.GetOrCreate(key, e => { e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2); return new int[1]; })!;
                int n = Interlocked.Increment(ref counter[0]);
                if (n > o.RateLimitPerMinute)
                {
                    return new Auth(AgentCallResult.Fail(429, $"Agent {code} gọi quá {o.RateLimitPerMinute} lần / phút"), null, channel.Id);
                }
            }
            var agentUser = await db.UserExternalIdentity.AsNoTracking().Where(x => !x.IsDeleted && x.IntegrationChannelId == channel.Id && x.ExternalUserId == code && x.UserId != null)
                .Select(x => x.UserId).FirstOrDefaultAsync();
            if (agentUser == null || !await db.User.AsNoTracking().AnyAsync(u => u.Id == agentUser && !u.IsDeleted && u.IsActive))
            {
                return new Auth(AgentCallResult.Fail(403, $"Agent {code} chưa có tài khoản dịch vụ"), null, channel.Id);
            }
            Guid? asking = null, customer = null;
            // AI-28.1 (D-214 f1): không có người hỏi → chỉ việc nền có vé "job:<việc>:<hạn>:<HMAC>" (AgentJobTicket, khóa Jwt:SigningKey) được chạy.
            // KHÔNG tin X-Correlation-Id "sched:…" do bên gọi tự khai; không trả dữ liệu theo quyền agent.
            if (string.IsNullOrWhiteSpace(request.OnBehalfOf))
            {
                Log.Warning("[AgentGateway] {Agent}: lời gọi không có người hỏi – từ chối ({Code})", code, AgentCallResult.MissingAsker);
                return new Auth(AgentCallResult.Fail(403, "Không xác định được người hỏi – trợ lý không trả dữ liệu", AgentCallResult.MissingAsker), null, channel.Id);
            }
            if (request.OnBehalfOf.Trim().StartsWith(AgentJobTicket.Prefix, StringComparison.Ordinal))
            {
                string? task = AgentJobTicket.Verify(_configuration, request.OnBehalfOf.Trim(), DateTime.UtcNow);
                if (task == null)
                {
                    Log.Warning("[AgentGateway] {Agent}: vé việc nền sai chữ ký / hết hạn – từ chối", code);
                    return new Auth(AgentCallResult.Fail(403, "Vé việc nền không hợp lệ", AgentCallResult.MissingAsker), null, channel.Id);
                }
                return new Auth(null, new AgentIdentity(code, agentUser.Value, null, null, task), channel.Id);
            }
            if (request.OnBehalfOf?.Trim() is { } zext && zext.StartsWith(ZaloAskerPrefix, StringComparison.Ordinal))
            {
                // AI-19 (D-06): khách hỏi qua Zalo – "zalo:<id Zalo>" → tài khoản CUSTOMER đã liên kết → người liên hệ → khách. Không thấy → từ chối như người chưa liên kết.
                string zid = zext[ZaloAskerPrefix.Length..];
                var hit = await (from x in db.UserExternalIdentity.AsNoTracking()
                                 join c in db.IntegrationChannel.AsNoTracking() on x.IntegrationChannelId equals c.Id
                                 join u in db.User.AsNoTracking() on x.UserId equals u.Id
                                 join cc in db.CustomerContact.AsNoTracking() on u.Id equals cc.UserId
                                 where !x.IsDeleted && x.ExternalUserId == zid && x.IdentityStatus == "Active" && c.ProviderCode == MessagingCode.ProviderZalo && !c.IsDeleted
                                       && !u.IsDeleted && u.IsActive && u.AccountType == PersonLink.Customer && !cc.IsDeleted
                                 select new { u.Id, cc.CustomerId }).FirstOrDefaultAsync();
                if (hit == null)
                {
                    return new Auth(AgentCallResult.Fail(403, "Tài khoản Zalo chưa liên kết DELI-CARE – gửi mã liên kết do nhân viên kinh doanh cấp"), null, channel.Id);
                }
                return new Auth(null, new AgentIdentity(code, agentUser.Value, hit.Id, hit.CustomerId), channel.Id);
            }
            if (!string.IsNullOrWhiteSpace(request.OnBehalfOf))
            {
                string ext = request.OnBehalfOf.Trim();
                string? botCode = string.IsNullOrWhiteSpace(o.AskingBotCode) ? null : o.AskingBotCode.Trim();
                // AI-14 (D-133): chat trên web – vé "web:<user>:<hạn>:<HMAC>" do API cấp (AgentWebTicket); sai chữ ký / hết hạn → coi như chưa liên kết.
                var configuration = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>(services);
                Guid? web = ext.StartsWith(AgentWebTicket.Prefix, StringComparison.Ordinal) ? AgentWebTicket.Verify(configuration, ext, DateTime.UtcNow) : null;
                if (web is { } wu && await db.User.AsNoTracking().AnyAsync(u => u.Id == wu && !u.IsDeleted && u.IsActive))
                {
                    asking = wu;
                }
                else if (!ext.StartsWith(AgentWebTicket.Prefix, StringComparison.Ordinal))
                asking = await (from x in db.UserExternalIdentity.AsNoTracking()
                                join c in db.IntegrationChannel.AsNoTracking() on x.IntegrationChannelId equals c.Id
                                where !x.IsDeleted && x.ExternalUserId == ext && x.UserId != null && x.IdentityStatus == "Active" && c.ProviderCode == "TELEGRAM"
                                      && (botCode == null || db.BotConfiguration.Any(b => b.IntegrationChannelId == c.Id && b.BotCode == botCode && !b.IsDeleted))
                                select x.UserId).FirstOrDefaultAsync();
                if (asking == null)
                {
                    // AI-7 (D-133, AI_AGENT_REVIEW §9): người hỏi chưa liên kết / bị chặn → KHÔNG dùng công cụ dữ liệu (không trả dữ liệu theo quyền agent).
                    Log.Warning("[AgentGateway] {Agent}: người hỏi {External} chưa liên kết DELI-CARE – từ chối", code, ext);
                    return new Auth(AgentCallResult.Fail(403, ext.StartsWith(AgentWebTicket.Prefix, StringComparison.Ordinal) ? "Phiên chat trên web hết hạn / không hợp lệ – mở lại khung chat" : "Anh/chị chưa liên kết tài khoản – dùng Trợ lý trong khung chat trên web", AgentCallResult.NotLinked), null, channel.Id);
                }
                // AI-23.1 (D-142): bot Trợ lý tắt trên tab Bot Trợ lý → từ chối mọi câu hỏi qua Telegram (chat web + việc theo lịch không bị ảnh hưởng). Chưa có cấu hình bot → coi như bật.
                if (web == null)
                {
                    string assistant = botCode ?? AgentCallResult.AssistantBot;
                    var tro = await db.BotConfiguration.AsNoTracking().Where(b => b.BotCode == assistant && !b.IsDeleted)
                        .Select(b => new { b.BotStatus, Channel = db.IntegrationChannel.Where(c => c.Id == b.IntegrationChannelId).Select(c => c.ChannelStatus).FirstOrDefault() }).FirstOrDefaultAsync();
                    if (tro != null && (tro.BotStatus != "Active" || (tro.Channel != null && tro.Channel != "Active")))
                    {
                        return new Auth(AgentCallResult.Fail(403, "Bot Trợ lý đang tạm dừng", AgentCallResult.AssistantOff), null, channel.Id);
                    }
                }
                // AI-23.1 (D-142, thay Agent:AskingGroups – D-31): người hỏi phải có quyền Xem mục "Dùng bot Trợ lý" (ma trận quyền, đổi là có hiệu lực).
                if (!_permissions.IsAllowed(await _permissions.GetAsync(asking.Value), AgentCallResult.AssistantScreen, PermissionAction.View))
                {
                    return new Auth(AgentCallResult.Fail(403, "Tài khoản chưa được cấp quyền dùng Trợ lý – liên hệ quản trị", AgentCallResult.NoAssistantRight), null, channel.Id);
                }
            }
            return new Auth(null, new AgentIdentity(code, agentUser.Value, asking, customer), channel.Id);
        }

        private static bool SameKey(string expected, string given)
            => CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(expected)), SHA256.HashData(Encoding.UTF8.GetBytes(given)));

        /// <summary>Từ chối khi agent HOẶC người hỏi không có quyền Xem màn (người hỏi bị giới hạn bot – Pending – không tính quyền Duyệt).</summary>
        public static async Task<string?> DenyAsync(IPermissionService permissions, Guid agentUserId, Guid? askingUserId, string screenId, PermissionAction action)
        {
            var agent = await permissions.GetAsync(agentUserId);
            if (!agent.IsAdmin && !permissions.IsAllowed(agent, screenId, action))
            {
                return $"Agent không có quyền {ActionVi(action)} màn {screenId}";
            }
            if (askingUserId is { } u && !permissions.IsAllowed(await permissions.GetAsync(u), screenId, action))
            {
                return $"Người hỏi không có quyền {ActionVi(action)} màn {screenId}";
            }
            return null;
        }

        private static string ActionVi(PermissionAction a) => a switch
        {
            PermissionAction.View => "Xem", PermissionAction.Add => "Thêm", PermissionAction.Edit => "Sửa", PermissionAction.Delete => "Xóa",
            PermissionAction.Approve => "Duyệt", PermissionAction.Export => "Xuất", PermissionAction.Print => "In", PermissionAction.Import => "Nhập", _ => a.ToString(),
        };

        public async Task<(AgentCallResult Error, IReadOnlyList<AgentToolDef> Tools)> ListToolsAsync(AgentCallRequest request)
        {
            var auth = await AuthenticateAsync(request, countRate: false);
            if (auth.Error != null)
            {
                return (auth.Error, []);
            }
            var id = auth.Identity!;
            var list = new List<AgentToolDef>();
            bool chat = AssistantChat(request, id);
            var off = chat ? await AreasOffAsync(auth.ChannelId) : null;
            foreach (var t in AgentToolRegistry.All.Where(t => chat ? AssistantTools.InChat(t) && !AssistantTools.AreaOff(t, off) : t.AllowedFor(id.AgentCode)))
            {
                if (_options.CurrentValue.ReadOnly && t.Name.StartsWith("propose_", StringComparison.Ordinal))
                {
                    continue;
                }
                if (id.CustomerId != null && !t.CustomerScoped)
                {
                    continue;
                }
                if (t.ScreenId == null || (chat ? await DenyAskerAsync(_permissions, id.AskingUserId!.Value, t.ScreenId, PermissionAction.View)
                        : await DenyAsync(_permissions, id.AgentUserId, id.CustomerId != null ? null : id.AskingUserId, t.ScreenId, PermissionAction.View)) == null)
                {
                    list.Add(t);
                }
            }
            return (AgentCallResult.Ok(null), list);
        }

        /// <summary>AI-28.3: lời gọi từ lõi trợ lý CÓ người hỏi (không phải việc nền) → một trợ lý chung: quyền chỉ theo người hỏi (D-214 f2), mảng việc chỉ là nhãn (D-214 c).</summary>
        private static bool AssistantChat(AgentCallRequest request, AgentIdentity id) => request.TrustedInProcess && id.AskingUserId != null && id.CustomerId == null && id.JobTask == null;

        /// <summary>AI-28.7: danh sách công cụ cố định của việc nền (schedules.json, mục AI đang bật) – trống khi việc không còn trong lịch → mọi công cụ bị từ chối.</summary>
        private IReadOnlySet<string> JobTools(string task)
        {
            var job = AgentAiJobs.Find(_configuration, AgentAiJobs.Root, task);
            return job == null ? new HashSet<string>() : job.ListTool.ToHashSet(StringComparer.Ordinal);
        }

        /// <summary>AI-28.4 (D-214 c): mảng việc đang tắt = BotConfiguration kênh HERMES có BotStatus khác Active (cùng công tắc màn Trung tâm agent).</summary>
        private async Task<IReadOnlySet<string>> AreasOffAsync(Guid? channelId)
        {
            if (channelId == null)
            {
                return new HashSet<string>();
            }
            var codes = await _unitOfWork.DbContext.BotConfiguration.AsNoTracking()
                .Where(b => !b.IsDeleted && b.IntegrationChannelId == channelId && b.BotCode != null && b.BotStatus != "Active").Select(b => b.BotCode!).ToListAsync();
            return codes.Select(c => c.ToUpperInvariant()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Người hỏi thiếu quyền → câu từ chối KHÔNG nêu dữ liệu có tồn tại hay không.</summary>
        public static async Task<string?> DenyAskerAsync(IPermissionService permissions, Guid askingUserId, string screenId, PermissionAction action)
            => permissions.IsAllowed(await permissions.GetAsync(askingUserId), screenId, action) ? null : $"Người hỏi không có quyền {ActionVi(action)} màn {screenId}";

        public async Task<AgentCallResult> RecordCostForAssistantAsync(string agentCode, string? onBehalfOf, JsonElement arguments, string? correlationId)
        {
            var request = new AgentCallRequest { AgentCode = agentCode, OnBehalfOf = onBehalfOf, Tool = "bao_chi_phi", Arguments = arguments, CorrelationId = correlationId, TrustedInProcess = true };
            var auth = await AuthenticateAsync(request, countRate: false);
            if (auth.Error != null)
            {
                return auth.Error;
            }
            var id = auth.Identity!;
            try
            {
                using var scope = _currentActor.BeginScope(ActorInfo.ForAgent(id.AgentUserId, id.AgentCode), correlationId);
                var cost = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<IAgentCostService>(_services);
                return AgentCallResult.Ok(await cost.RecordAsync(id.AgentCode, correlationId, arguments, id.AskingUserId, AgentCostService.ChannelOf(onBehalfOf, correlationId)));
            }
            catch (AgentToolException ex)
            {
                return AgentCallResult.Fail(400, ex.Message);
            }
        }

        public async Task<bool> CanUseTopModelAsync(string? onBehalfOf)
        {
            var user = AgentWebTicket.Verify(_configuration, onBehalfOf?.Trim(), DateTime.UtcNow);
            return user != null && _permissions.IsAllowed(await _permissions.GetAsync(user.Value), AgentCallResult.AssistantScreen, PermissionAction.Edit);
        }

        public Task<(AgentCallResult Error, IReadOnlyList<AgentToolDef> Tools)> ListToolsForAssistantAsync(string agentCode, string? onBehalfOf)
            => ListToolsAsync(new AgentCallRequest { AgentCode = agentCode, OnBehalfOf = onBehalfOf, TrustedInProcess = true });

        public Task<AgentCallResult> CallForAssistantAsync(string agentCode, string? onBehalfOf, string tool, JsonElement arguments, string? correlationId)
            => CallAsync(new AgentCallRequest { AgentCode = agentCode, OnBehalfOf = onBehalfOf, Tool = tool, Arguments = arguments, CorrelationId = correlationId, TrustedInProcess = true });

        public async Task<AgentCallResult> CallAsync(AgentCallRequest request)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            DateTime started = clock.Now; // giờ VN (IClock) – như mọi bản ghi khác
            string correlation = string.IsNullOrWhiteSpace(request.CorrelationId) ? Guid.NewGuid().ToString("N") : request.CorrelationId!;
            var auth = await AuthenticateAsync(request, countRate: true);
            AgentCallResult result;
            int rows = 0;
            if (auth.Error != null)
            {
                result = auth.Error;
            }
            else
            {
                var id = auth.Identity!;
                var tool = AgentToolRegistry.Find(request.Tool);
                bool chat = AssistantChat(request, id);
                string? deny = tool == null ? null
                    : chat && !AssistantTools.InChat(tool) ? $"Công cụ «{tool.Name}» không dùng trong trò chuyện"
                    : chat && AssistantTools.AreaOff(tool, await AreasOffAsync(auth.ChannelId)) ? "Mảng việc của công cụ này đang tắt"
                    : !chat && !tool.AllowedFor(id.AgentCode) ? $"Công cụ «{tool.Name}» không thuộc agent {id.AgentCode}"
                    : id.JobTask != null && request.TrustedInProcess && !JobTools(id.JobTask).Contains(tool.Name) ? $"Công cụ «{tool.Name}» không thuộc danh sách của việc nền {id.JobTask}"
                    : _options.CurrentValue.ReadOnly && tool.Name.StartsWith("propose_", StringComparison.Ordinal) ? "Trợ lý AI đang ở chế độ chỉ đọc"
                    : id.CustomerId != null && !tool.CustomerScoped ? "Khách hàng chỉ dùng được công cụ dành cho khách (đơn, thực đơn, xác nhận suất, báo thiếu, phản ánh của chính mình)"
                    : tool.ScreenId != null ? (chat ? await DenyAskerAsync(_permissions, id.AskingUserId!.Value, tool.ScreenId, PermissionAction.View)
                        : await DenyAsync(_permissions, id.AgentUserId, id.CustomerId != null ? null : id.AskingUserId, tool.ScreenId, PermissionAction.View))
                    : null;
                if (tool == null)
                {
                    result = AgentCallResult.Fail(404, $"Không có công cụ «{request.Tool}»");
                }
                else if (deny != null)
                {
                    result = AgentCallResult.Fail(403, deny);
                }
                else if (tool.Name != "bao_chi_phi" && id.JobTask == null
                         && (await Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<IAgentCostService>(_services).BudgetStateAsync()).Blocked)
                {
                    // AI-25.7 (D-151 a): hết ngân sách → từ chối chat AI (web / Telegram / Zalo); việc nền có vé job: (AI-28.1 – không theo sched: tự khai) và báo chi phí vẫn chạy.
                    result = AgentCallResult.Fail(429, AgentCostService.BlockedMessage, AgentCostService.BlockedCode);
                }
                else
                {
                    try
                    {
                        // AI-28.3 (D-214 f3, f4): trò chuyện với trợ lý – công cụ ĐỌC chạy bằng tài khoản người hỏi; ĐỀ XUẤT ghi đứng tên tài khoản dịch vụ + askedBy.
                        var actor = chat && !AssistantTools.Writes(tool) ? ActorInfo.ForUser(id.AskingUserId!.Value) : ActorInfo.ForAgent(id.AgentUserId, id.AgentCode);
                        using var scope = _currentActor.BeginScope(actor, correlation);
                        var ctx = new AgentToolContext { AgentCode = id.AgentCode, AgentUserId = id.AgentUserId, AskingUserId = id.AskingUserId, CustomerId = id.CustomerId, CorrelationId = correlation, Services = _services, Channel = AgentCostService.ChannelOf(request.OnBehalfOf, correlation), Assistant = request.TrustedInProcess };
                        var data = await tool.RunAsync(ctx, request.Arguments);
                        // AI-3: che dữ liệu cá nhân + cắt Agent:MaxRows TẬP TRUNG – mọi công cụ (kể cả thêm sau) đều đi qua.
                        var (masked, n) = AgentMask.Apply(data, AgentToolRegistry.MaxRows(ctx), AgentToolRegistry.WebJson);
                        rows = n > 0 ? n : masked == null ? 0 : 1;
                        result = AgentCallResult.Ok(masked);
                    }
                    catch (AgentToolException ex)
                    {
                        result = AgentCallResult.Fail(400, ex.Message);
                    }
                    catch (Exception ex)
                    {
                        Log.Error(ex, "[AgentGateway] {Agent} {Tool}", id.AgentCode, tool.Name);
                        result = AgentCallResult.Fail(500, "Lỗi khi chạy công cụ – xem log máy chủ");
                    }
                }
            }
            await LogAsync(auth, request, correlation, result, started, watch.ElapsedMilliseconds, rows);
            return result;
        }

        /// <summary>1 dòng IntegrationLog / lời gọi (chạy dưới actor agent, hoặc system khi chưa xác thực được).</summary>
        private async Task LogAsync(Auth auth, AgentCallRequest request, string correlation, AgentCallResult result, DateTime started, long ms, int rows)
        {
            try
            {
                Guid? actorId = auth.Identity?.AgentUserId ?? (Guid.TryParse(_configuration[$"{SystemUsersOptions.Section}:{nameof(SystemUsersOptions.JobUserId)}"], out var sys) ? sys : null);
                if (actorId == null)
                {
                    return;
                }
                using var scope = _currentActor.BeginScope(auth.Identity != null ? ActorInfo.ForAgent(auth.Identity.AgentUserId, auth.Identity.AgentCode) : ActorInfo.ForSystem(actorId.Value), correlation);
                string args = request.Arguments.ValueKind == JsonValueKind.Undefined ? "{}" : request.Arguments.GetRawText();
                string code = (request.AgentCode ?? string.Empty).Trim().ToUpperInvariant();
                var db = _unitOfWork.DbContext;
                db.IntegrationLog.Add(new IntegrationLog
                {
                    Id = Guid.NewGuid(), IntegrationChannelId = auth.ChannelId, DirectionCode = "IN", OperationCode = Trim(request.Tool, 100), CorrelationId = Trim(correlation, 100),
                    RequestAt = started, ResponseAt = clock.Now, HttpStatus = result.Status,
                    LogStatus = result.Status == 200 ? "Succeeded" : result.Status is 401 or 403 or 429 or 503 ? "Denied" : "Failed",
                    ErrorCode = Trim(result.Status == 200 ? "AGENT:" + code : $"{result.Status}:AGENT:{code}", 100),
                    ErrorMessage = Trim(JsonSerializer.Serialize(new { ms, rows, user = auth.Identity?.AskingUserId, onBehalfOf = request.OnBehalfOf, error = result.Message, code = result.Code }, ReadableJson), 2000), // AI-23: code = mã từ chối người hỏi
                    PayloadHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(args))),
                    CreatedDate = clock.Now, CreatedBy = actorId, IsDeleted = false,
                });
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[AgentGateway] không ghi được IntegrationLog");
            }
        }

        private static readonly JsonSerializerOptions ReadableJson = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        private static string? Trim(string? s, int max) => s == null ? null : s.Length <= max ? s : s[..max];
    }

    /// <summary>Lỗi tham số / nghiệp vụ của công cụ – trả 400 kèm câu báo tiếng Việt.</summary>
    public sealed class AgentToolException(string message) : Exception(message);

}

namespace AppDelicare.Services.Implement.Agent
{
    /// <summary>AI-2 (D-133): tài khoản dịch vụ của agent = User có liên kết <c>UserExternalIdentity</c> trên kênh HERMES (không theo tên nhóm cứng).</summary>
    public static class AgentAccounts
    {
        public const string LoginDenied = "Tài khoản agent (Trợ lý AI) không đăng nhập web / bot được";

        public static Task<bool> IsAgentAsync(AppDelicare.Data.Connection.DatabaseContext db, Guid userId)
            => (from x in db.UserExternalIdentity.AsNoTracking()
                join c in db.IntegrationChannel.AsNoTracking() on x.IntegrationChannelId equals c.Id
                where x.UserId == userId && !x.IsDeleted && c.ProviderCode == AgentGatewayService.ChannelCode && !c.IsDeleted
                select x.Id).AnyAsync();
    }
}

namespace AppDelicare.Services.Implement.Agent
{
    /// <summary>
    /// AI-28.1 (D-214 f1): vé danh tính việc nền "job:&lt;mã việc&gt;:&lt;hạn unix&gt;:&lt;HMAC&gt;" – do Job (cùng Jwt:SigningKey) ký, thay việc tin
    /// X-Correlation-Id "sched:" tự khai. Khóa tách mục đích với vé web (tiền tố khác) nên vé web không dùng thay được.
    /// </summary>
    /// <summary>
    /// AI-28.3 (D-214 f): bộ công cụ của trò chuyện với trợ lý chung. Bỏ: công cụ hệ thống (f6), công cụ của khách (Zalo – e), công cụ chỉ của việc nền KNOW
    /// (ghi bản chữ / tóm tắt – AI-28.7). Ghi = đề xuất propose_* hoặc ghi kho 96–98 → chạy dưới tài khoản dịch vụ; còn lại là ĐỌC → chạy dưới tài khoản người hỏi.
    /// </summary>
    public static class AssistantTools
    {
        public static readonly IReadOnlySet<string> JobOnly = new HashSet<string>(StringComparer.Ordinal) { "ghi_ban_chu", "ghi_tom_tat" };

        /// <summary>AI-29.6: công cụ Trợ lý phân tích tệp (tep_*, phan_tich_lai_giam) – chỉ nạp khi câu hỏi kèm tệp.</summary>
        public static bool FileTool(AgentToolDef t) => t.ScreenId == AssistantFileService.ScreenId;

        public static bool InChat(AgentToolDef t) => !AssistantCodes.SystemTools.Contains(t.Name) && !JobOnly.Contains(t.Name) && !CustomerOnly(t);

        /// <summary>Công cụ CHỈ của khách (Zalo – mảng CSKH): khach_*, propose_portion_confirm / shortage_report / complaint. Công cụ kho tri thức dùng chung (CustomerScoped) vẫn vào chat.</summary>
        public static bool CustomerOnly(AgentToolDef t) => t.CustomerScoped && t.Agents.Count > 0 && t.Agents.All(x => string.Equals(x, "CSKH", StringComparison.OrdinalIgnoreCase));

        /// <summary>AI-28.4: công cụ chỉ thuộc các mảng đang tắt → bỏ khỏi chat (công cụ dùng chung – không gắn mảng – vẫn dùng được).</summary>
        public static bool AreaOff(AgentToolDef t, IReadOnlySet<string>? off) => off is { Count: > 0 } && t.Agents.Count > 0 && t.Agents.All(off.Contains);

        public static bool Writes(AgentToolDef t) => t.Name.StartsWith("propose_", StringComparison.Ordinal) || t.Name.StartsWith("ghi_", StringComparison.Ordinal)
            || AssistantCodes.SystemTools.Contains(t.Name);
    }

    public static class AgentJobTicket
    {
        public const string Prefix = "job:";
        private static readonly System.Text.RegularExpressions.Regex TaskId = new("^[a-z0-9-]{1,60}$", System.Text.RegularExpressions.RegexOptions.Compiled);

        private static byte[] Key(IConfiguration configuration) => Encoding.UTF8.GetBytes("agent-job-ticket:" + (configuration["Jwt:SigningKey"] ?? throw new InvalidOperationException("Thiếu Jwt:SigningKey")));

        public static string Issue(IConfiguration configuration, string task, DateTime nowUtc, int minutes = 30)
        {
            if (!TaskId.IsMatch(task))
            {
                throw new ArgumentException("Mã việc nền không hợp lệ", nameof(task));
            }
            long exp = new DateTimeOffset(nowUtc.AddMinutes(minutes), TimeSpan.Zero).ToUnixTimeSeconds();
            string body = $"{task}:{exp}";
            return Prefix + body + ":" + Convert.ToHexString(HMACSHA256.HashData(Key(configuration), Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
        }

        /// <summary>Vé hợp lệ + còn hạn → mã việc; còn lại null.</summary>
        public static string? Verify(IConfiguration configuration, string? ticket, DateTime nowUtc)
        {
            if (ticket == null || !ticket.StartsWith(Prefix, StringComparison.Ordinal) || string.IsNullOrEmpty(configuration["Jwt:SigningKey"]))
            {
                return null;
            }
            var parts = ticket[Prefix.Length..].Split(':');
            if (parts.Length != 3 || !TaskId.IsMatch(parts[0]) || !long.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long exp))
            {
                return null;
            }
            byte[] expected = HMACSHA256.HashData(Key(configuration), Encoding.UTF8.GetBytes(parts[0] + ":" + parts[1]));
            byte[] given;
            try
            {
                given = Convert.FromHexString(parts[2]);
            }
            catch (FormatException)
            {
                return null;
            }
            return CryptographicOperations.FixedTimeEquals(expected, given) && DateTimeOffset.FromUnixTimeSeconds(exp).UtcDateTime > nowUtc ? parts[0] : null;
        }
    }
}
