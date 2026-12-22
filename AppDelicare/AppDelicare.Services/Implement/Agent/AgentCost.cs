using System.Globalization;
using System.Text.Json;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AppDelicare.Services.Implement.Agent
{
    // ======================================================================= Hermes báo chi phí

    /// <summary>
    /// AI-13 (D-133): Hermes báo token / chi phí MỖI LƯỢT bằng công cụ <c>bao_chi_phi</c> → 1 dòng IntegrationLog (DirectionCode <c>COST</c>, OperationCode <c>agent_cost</c>,
    /// IdempotencyKey <c>COST:&lt;agent&gt;:&lt;lượt&gt;</c> – báo lại cùng lượt không cộng 2 lần; chi phí quy VND theo <c>Agent:UsdToVnd</c>). Không bảng mới (GAP-AI-LOG tạm).
    /// AI-25.7 (D-151 b): mô hình có đơn giá ở <c>Agent:Pricing:&lt;mô hình&gt;</c> → chi phí = token × đơn giá (chi phí thật); không có → dùng <c>chi_phi</c> Hermes báo.
    /// Sau mỗi lần ghi: tổng tháng ≥ <c>Agent:CostAlertPct</c> %, 100 % và <c>Agent:BudgetHardStopPct</c> % ngân sách → báo CEO / FIN-IT 1 lần / tháng / ngưỡng.
    /// </summary>
    public static partial class AgentToolRegistry
    {
        private static IEnumerable<AgentToolDef> CostTools() =>
        [
            new AgentToolDef
            {
                Name = "bao_chi_phi", ScreenId = null, Agents = ["VIVI", "SALES", "PLAN", "PROC", "WH", "KITCHEN", "QA", "LOG", "PKG", "HR", "ACC", "CSKH", "KNOW"],
                Description = "Hermes gọi SAU MỖI LƯỢT trả lời để báo chi phí mô hình: mo_hinh, token_vao, token_ra (bắt buộc khi không gửi chi_phi), chi_phi (số – dùng khi mô hình chưa có đơn giá trong cấu hình), don_vi (USD / VND, mặc định USD), luot (mã lượt – báo lại cùng lượt không cộng 2 lần).",
                InputSchemaJson = "{\"type\":\"object\",\"properties\":{\"mo_hinh\":{\"type\":\"string\"},\"token_vao\":{\"type\":\"integer\"},\"token_ra\":{\"type\":\"integer\"},\"chi_phi\":{\"type\":\"number\"},\"don_vi\":{\"type\":\"string\",\"enum\":[\"USD\",\"VND\"]},\"luot\":{\"type\":\"string\"}},\"required\":[\"mo_hinh\"]}",
                RunAsync = async (ctx, a) => await Svc<IAgentCostService>(ctx).RecordAsync(ctx.AgentCode, ctx.CorrelationId, a, ctx.AskingUserId, ctx.Channel),
            },
        ];
    }

    public sealed class AgentCostAgentModel
    {
        public string Agent { get; set; } = string.Empty;
        public decimal CostVnd { get; set; }
        public long TokensIn { get; set; }
        public long TokensOut { get; set; }
        public int Turns { get; set; }
    }

    public sealed class AgentCostDayModel
    {
        public DateTime Date { get; set; }
        public decimal CostVnd { get; set; }
    }

    /// <summary>AI-25.7: 1 nhóm chi phí (người hỏi / kênh / mô hình).</summary>
    public sealed class AgentCostGroupModel
    {
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public decimal CostVnd { get; set; }
        public long TokensIn { get; set; }
        public long TokensOut { get; set; }
        public int Turns { get; set; }
    }

    /// <summary>AI-25.7: 1 lần đổi ngân sách ở tab Sử dụng &amp; chi phí.</summary>
    public sealed class AgentBudgetChangeModel
    {
        public DateTime At { get; set; }
        public decimal? From { get; set; }
        public decimal To { get; set; }
        public string? Note { get; set; }
        public string? By { get; set; }
    }

    public sealed class AgentCostModel
    {
        public string Month { get; set; } = string.Empty;
        /// <summary>Ngân sách đang áp dụng (mức đã đổi ở tab Sử dụng &amp; chi phí, không có → Agent:MonthlyBudget).</summary>
        public decimal? Budget { get; set; }
        /// <summary>AI-25.7: Agent:MonthlyBudget trong cấu hình; BudgetSource CONFIG / CHANGED.</summary>
        public decimal? ConfigBudget { get; set; }
        public string BudgetSource { get; set; } = "CONFIG";
        public decimal TotalVnd { get; set; }
        public decimal? Pct { get; set; }
        public decimal AlertPct { get; set; }
        /// <summary>AI-25.7 (D-151 a): ngưỡng chặn chat AI (% ngân sách, 0 = không chặn) và đang chặn hay không (chỉ tháng này).</summary>
        public decimal HardStopPct { get; set; }
        public bool Blocked { get; set; }
        public long TokensIn { get; set; }
        public long TokensOut { get; set; }
        public int Turns { get; set; }
        public decimal TodayVnd { get; set; }
        /// <summary>Ước tính cả tháng theo bình quân ngày đã qua.</summary>
        public decimal ForecastVnd { get; set; }
        /// <summary>AI-21 (D-138 g): tháng trước (yyyy-MM), tổng tháng trước, bình quân / lượt, số ngày của tháng, ngày đang tính (mốc thời gian trên thanh ngân sách).</summary>
        public string PrevMonth { get; set; } = string.Empty;
        public decimal PrevTotalVnd { get; set; }
        public decimal? PerTurnVnd { get; set; }
        public int DaysInMonth { get; set; }
        public int DaysPassed { get; set; }
        /// <summary>AI-25.2 (D-143): lượt theo nguồn trong tháng – Hỏi nhanh (AGENT_QUICK, 0 token) · Chat AI · Theo lịch (CorrelationId <c>sched:</c>).</summary>
        public int QuickRuns { get; set; }
        public int ChatTurns { get; set; }
        public decimal ChatVnd { get; set; }
        public int ScheduleTurns { get; set; }
        public decimal ScheduleVnd { get; set; }
        /// <summary>Ước tiết kiệm = số lượt Hỏi nhanh × chi phí trung bình 1 lượt Chat AI (chưa có lượt Chat AI → trung bình mọi lượt; chưa có gì → null).</summary>
        public decimal? SavedVnd { get; set; }
        /// <summary>AI-25.7 (D-151 b/d): lượt tính theo đơn giá cấu hình / theo chi phí Hermes báo; mô hình chat / theo lịch đang đặt.</summary>
        public int PricedTurns { get; set; }
        public int ReportedTurns { get; set; }
        /// <summary>AGENT-SUB-1: lượt chạy bằng subscription (máy dev, 0 đ) + cách gọi mô hình đang bật ở API này (ApiKey / Subscription).</summary>
        public int SubscriptionTurns { get; set; }
        public string? ModelAccess { get; set; }
        public string? ChatModel { get; set; }
        public string? ScheduleModel { get; set; }
        public List<AgentCostAgentModel> ListAgent { get; set; } = [];
        public List<AgentCostDayModel> ListDay { get; set; } = [];
        public List<AgentCostGroupModel> ListAsker { get; set; } = [];
        public List<AgentCostGroupModel> ListChannel { get; set; } = [];
        public List<AgentCostGroupModel> ListModel { get; set; } = [];
        public List<AgentBudgetChangeModel> ListBudgetChange { get; set; } = [];
    }

    /// <summary>AI-25.7: trạng thái ngân sách tháng này (dùng chặn chat AI).</summary>
    public sealed record AgentBudgetState(decimal? Budget, decimal TotalVnd, decimal? Pct, bool Blocked);

    public sealed class AgentBudgetRequest
    {
        public decimal? Budget { get; set; }
        public string? Note { get; set; }
    }

    public interface IAgentCostService
    {
        Task<object> RecordAsync(string agent, string? correlationId, JsonElement args, Guid? askingUserId = null, string? channel = null);
        Task<IResult<AgentCostModel>> GetCost(string? month);
        /// <summary>AI-25.7 (D-151 a): tháng này đã chạm <c>Agent:BudgetHardStopPct</c> % ngân sách chưa (đệm 20 giây).</summary>
        Task<AgentBudgetState> BudgetStateAsync();
        /// <summary>AI-25.7: đổi ngân sách tháng (mở lại chat AI khi đã chặn) – quyền Sửa ai-cost, ghi AuditChange.</summary>
        Task<IResult<AgentCostModel>> SetBudget(AgentBudgetRequest request);
    }

    public sealed class AgentCostService(IUnitOfWork unitOfWork, IClock clock, IOptionsMonitor<AgentOptions> options, INotificationService notifications, IMemoryCache cache, ICurrentActor currentActor, IAgentQuotaService quota) : IAgentCostService
    {
        public const string Operation = "agent_cost";
        public const string BudgetOperation = "agent_budget";
        public const string Direction = "COST";
        /// <summary>Câu từ chối khi hết ngân sách (Agent/Chat + ToolGateway).</summary>
        public const string BlockedMessage = "Đã dùng hết ngân sách AI tháng này – liên hệ quản trị";
        public const string BlockedCode = "HET_NGAN_SACH_AI";
        private const string StateKey = "agent-budget-state";

        /// <summary>Kênh của lượt: WEB (vé web:) · ZALO (zalo:) · TELEGRAM (id Telegram) · LICH (CorrelationId sched:) · KHAC.</summary>
        public static string ChannelOf(string? onBehalfOf, string? correlationId)
        {
            string ob = onBehalfOf?.Trim() ?? string.Empty;
            return ob.StartsWith(AgentWebTicket.Prefix, StringComparison.Ordinal) ? "WEB"
                : ob.StartsWith(AgentGatewayService.ZaloAskerPrefix, StringComparison.Ordinal) ? "ZALO"
                : ob.StartsWith(AgentJobTicket.Prefix, StringComparison.Ordinal) ? "LICH" // AI-28.1: việc nền có vé job:
                : ob.Length > 0 ? "TELEGRAM"
                : correlationId != null && correlationId.StartsWith("sched:", StringComparison.Ordinal) ? "LICH"
                : "KHAC";
        }

        public static string ChannelName(string? ch) => ch switch
        {
            "WEB" => "Chat trên web", "TELEGRAM" => "Bot Telegram", "ZALO" => "Zalo khách hàng", "LICH" => "Việc theo lịch", "KHAC" => "Khác", _ => "Chưa rõ (trước AI-25.7)",
        };

        /// <summary>Đơn giá mô hình: đúng tên, không có → khóa dài nhất là tiền tố tên (vd "claude-haiku-5-5" khớp "claude-haiku-5-5-2026…").</summary>
        /// <summary>AGENT-SUB-1: tiền tố mo_hinh của lượt chạy bằng subscription (cầu nối tools/agent-sdk-bridge) – ghi 0 đ.</summary>
        public const string SubscriptionPrefix = "subscription:";

        public static AgentModelPrice? PriceOf(AgentOptions o, string? model)
        {
            if (string.IsNullOrWhiteSpace(model) || o.Pricing.Count == 0)
            {
                return null;
            }
            string m = model.Trim();
            if (o.Pricing.TryGetValue(m, out var p))
            {
                return p;
            }
            return o.Pricing.Where(kv => kv.Key.Length > 0 && m.StartsWith(kv.Key, StringComparison.OrdinalIgnoreCase)).OrderByDescending(kv => kv.Key.Length).Select(kv => kv.Value).FirstOrDefault();
        }

        private sealed record CostRow(string Agent, string? Model, long In, long Out, decimal Vnd)
        {
            public bool Sched { get; init; }
            public Guid? User { get; init; }
            public string? Ch { get; init; }
            /// <summary>PRICE = token × Agent:Pricing · HERMES = chi_phi Hermes báo.</summary>
            public string? Src { get; init; }
            /// <summary>AI-28.5 (D-214 h): token ghi đệm / đọc đệm (nằm trong In) – dòng cũ không có = 0.</summary>
            public long? Cw { get; init; }
            public long? Cr { get; init; }
        }

        private sealed record BudgetRow(decimal Budget, decimal? Prev, string? Note);

        public async Task<object> RecordAsync(string agent, string? correlationId, JsonElement a, Guid? askingUserId = null, string? channel = null)
        {
            var o = options.CurrentValue;
            bool hasCost = a.ValueKind == JsonValueKind.Object && a.TryGetProperty("chi_phi", out var c) && c.ValueKind != JsonValueKind.Null;
            decimal? raw = null;
            if (hasCost)
            {
                raw = a.GetProperty("chi_phi").TryGetDecimal(out var cv) && cv >= 0 ? cv : throw new AgentToolException("chi_phi phải là số ≥ 0");
            }
            string unit = (AgentToolRegistry.Str(a, "don_vi") ?? "USD").Trim().ToUpperInvariant();
            if (unit is not ("USD" or "VND"))
            {
                throw new AgentToolException("don_vi phải là USD hoặc VND");
            }
            long tin = Math.Max(0, AgentToolRegistry.Int(a, "token_vao") ?? 0), tout = Math.Max(0, AgentToolRegistry.Int(a, "token_ra") ?? 0);
            // AI-28.5: token_vao = vào thường + ghi đệm + đọc đệm (usage thật của lõi trợ lý); mỗi loại một đơn giá.
            long cw = Math.Clamp(AgentToolRegistry.Int(a, "token_ghi_dem") ?? 0, 0, tin), cr = Math.Clamp(AgentToolRegistry.Int(a, "token_doc_dem") ?? 0, 0, tin - cw);
            string? model = Cut(AgentToolRegistry.Str(a, "mo_hinh"), 60);
            decimal vnd;
            string src;
            if (model != null && model.StartsWith(SubscriptionPrefix, StringComparison.OrdinalIgnoreCase))
            {
                // AGENT-SUB-1: lượt chạy bằng subscription trên máy dev (cầu nối Agent SDK) – không tốn tiền API, chỉ ghi token / lượt.
                vnd = 0;
                src = "SUB";
            }
            else if (PriceOf(o, model) is { } price && tin + tout > 0)
            {
                vnd = Math.Round(((tin - cw - cr) * price.InputPerMTok + cw * price.CacheWrite + cr * price.CacheRead + tout * price.OutputPerMTok) / 1_000_000m * o.UsdToVnd, 0);
                src = "PRICE";
            }
            else if (raw is { } r)
            {
                vnd = Math.Round(unit == "USD" ? r * o.UsdToVnd : r, 0);
                src = "HERMES";
            }
            else
            {
                throw new AgentToolException($"Thiếu chi_phi và mô hình «{model ?? "?"}» chưa có đơn giá (Agent:Pricing) hoặc thiếu token_vao / token_ra");
            }
            string turn = AgentToolRegistry.Str(a, "luot") ?? correlationId ?? Guid.NewGuid().ToString("N");
            string key = $"COST:{agent}:{turn}";
            var db = unitOfWork.DbContext;
            if (key.Length <= 100 && await db.IntegrationLog.AsNoTracking().AnyAsync(l => l.IdempotencyKey == key && l.OperationCode == Operation && !l.IsDeleted))
            {
                return new { daGhi = false, lyDo = "Lượt này đã báo chi phí" };
            }
            DateTime now = clock.Now;
            db.IntegrationLog.Add(new IntegrationLog
            {
                Id = Guid.NewGuid(), DirectionCode = Direction, OperationCode = Operation, CorrelationId = Cut(correlationId, 100), IdempotencyKey = Cut(key, 100),
                RequestAt = now, ResponseAt = now, HttpStatus = 200, LogStatus = "Succeeded", ErrorCode = Cut("COST:" + agent, 100),
                ErrorMessage = JsonSerializer.Serialize(new CostRow(agent, model, tin, tout, vnd) { User = askingUserId, Ch = channel ?? ChannelOf(null, correlationId), Src = src, Cw = cw > 0 ? cw : null, Cr = cr > 0 ? cr : null }, CostJson),
                CreatedDate = now, IsDeleted = false,
            });
            await db.SaveChangesAsync();
            cache.Remove(StateKey);
            await AlertAsync(now);
            if (askingUserId is { } asked && vnd > 0)
            {
                await quota.AfterUsageAsync(asked); // AI-28.8: hạn mức người hỏi / phòng ban – báo 1 lần / mức / tháng
            }
            return new { daGhi = true, chiPhiVnd = vnd, nguon = src switch { "PRICE" => "don_gia_cau_hinh", "SUB" => "subscription", _ => "hermes_bao" } };
        }

        private static readonly JsonSerializerOptions CostJson = new() { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

        private static string? Cut(string? s, int n) => s == null ? null : s.Length <= n ? s : s[..n];

        private async Task<List<(DateTime At, CostRow Row)>> RowsAsync(DateTime from, DateTime to)
        {
            var rows = await unitOfWork.DbContext.IntegrationLog.AsNoTracking().Where(l => !l.IsDeleted && l.OperationCode == Operation && l.RequestAt >= from && l.RequestAt < to)
                .Select(l => new { l.RequestAt, l.ErrorMessage, l.CorrelationId }).ToListAsync();
            var list = new List<(DateTime, CostRow)>();
            foreach (var r in rows)
            {
                try
                {
                    if (JsonSerializer.Deserialize<CostRow>(r.ErrorMessage ?? "{}") is { } c)
                    {
                        list.Add((r.RequestAt, c with { Sched = r.CorrelationId != null && r.CorrelationId.StartsWith("sched:", StringComparison.Ordinal) }));
                    }
                }
                catch (JsonException)
                {
                    // dòng hỏng – bỏ qua
                }
            }
            return list;
        }

        /// <summary>Các lần đổi ngân sách (mới nhất trước) – IntegrationLog COST / agent_budget.</summary>
        private async Task<List<(DateTime At, Guid? By, BudgetRow Row)>> BudgetRowsAsync(int take)
        {
            var rows = await unitOfWork.DbContext.IntegrationLog.AsNoTracking().Where(l => !l.IsDeleted && l.OperationCode == BudgetOperation && l.DirectionCode == Direction)
                .OrderByDescending(l => l.RequestAt).ThenByDescending(l => l.CreatedDate).Take(take).Select(l => new { l.RequestAt, l.ErrorMessage, l.CreatedBy }).ToListAsync();
            var list = new List<(DateTime, Guid?, BudgetRow)>();
            foreach (var r in rows)
            {
                try
                {
                    if (JsonSerializer.Deserialize<BudgetRow>(r.ErrorMessage ?? "{}") is { Budget: > 0 } b)
                    {
                        list.Add((r.RequestAt, r.CreatedBy, b));
                    }
                }
                catch (JsonException)
                {
                    // dòng hỏng – bỏ qua
                }
            }
            return list;
        }

        /// <summary>Ngân sách đang áp dụng: lần đổi gần nhất ở tab Sử dụng &amp; chi phí, không có → Agent:MonthlyBudget.</summary>
        private async Task<(decimal? Budget, string Source)> EffectiveBudgetAsync()
        {
            var last = (await BudgetRowsAsync(1)).FirstOrDefault();
            if (last.Row != null)
            {
                return (last.Row.Budget, "CHANGED");
            }
            var o = options.CurrentValue;
            return (o.MonthlyBudget is > 0 ? o.MonthlyBudget : null, "CONFIG");
        }

        private static bool IsBlocked(AgentOptions o, decimal? pct) => o.BudgetHardStopPct > 0 && pct is { } p && p >= o.BudgetHardStopPct;

        public async Task<AgentBudgetState> BudgetStateAsync()
        {
            if (cache.TryGetValue(StateKey, out AgentBudgetState? hit) && hit != null)
            {
                return hit;
            }
            var o = options.CurrentValue;
            var (budget, _) = await EffectiveBudgetAsync();
            DateTime m0 = new(clock.Today.Year, clock.Today.Month, 1);
            decimal total = budget is > 0 ? (await RowsAsync(m0, m0.AddMonths(1))).Sum(r => r.Row.Vnd) : 0;
            decimal? pct = budget is > 0 ? Math.Round(total / budget.Value * 100m, 1) : null;
            var state = new AgentBudgetState(budget, total, pct, IsBlocked(o, pct));
            cache.Set(StateKey, state, TimeSpan.FromSeconds(20));
            return state;
        }

        public async Task<IResult<AgentCostModel>> GetCost(string? month)
        {
            var o = options.CurrentValue;
            DateTime m0 = DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var mm) ? mm : new DateTime(clock.Today.Year, clock.Today.Month, 1);
            DateTime m1 = m0.AddMonths(1);
            var rows = await RowsAsync(m0, m1);
            var (budget, source) = await EffectiveBudgetAsync();
            decimal total = rows.Sum(r => r.Row.Vnd);
            int daysPassed = clock.Today >= m1 ? (m1 - m0).Days : Math.Max(1, (clock.Today - m0).Days + 1);
            var m = new AgentCostModel
            {
                Month = m0.ToString("yyyy-MM"), Budget = budget, ConfigBudget = o.MonthlyBudget is > 0 ? o.MonthlyBudget : null, BudgetSource = source, TotalVnd = total, AlertPct = o.CostAlertPct,
                HardStopPct = o.BudgetHardStopPct, ChatModel = o.ChatModel, ScheduleModel = o.ScheduleModel,
                TokensIn = rows.Sum(r => r.Row.In), TokensOut = rows.Sum(r => r.Row.Out), Turns = rows.Count, TodayVnd = rows.Where(r => r.At.Date == clock.Today).Sum(r => r.Row.Vnd),
                ForecastVnd = clock.Today >= m1 ? total : Math.Round(total / daysPassed * (m1 - m0).Days, 0),
                ListAgent = [.. rows.GroupBy(r => r.Row.Agent).Select(g => new AgentCostAgentModel { Agent = g.Key, CostVnd = g.Sum(x => x.Row.Vnd), TokensIn = g.Sum(x => x.Row.In), TokensOut = g.Sum(x => x.Row.Out), Turns = g.Count() })
                    .OrderByDescending(x => x.CostVnd)],
                ListDay = [.. Enumerable.Range(0, (m1 - m0).Days).Select(i => m0.AddDays(i)).Select(d => new AgentCostDayModel { Date = d, CostVnd = rows.Where(r => r.At.Date == d).Sum(r => r.Row.Vnd) })],
                PricedTurns = rows.Count(r => r.Row.Src == "PRICE"), SubscriptionTurns = rows.Count(r => r.Row.Src == "SUB"), ModelAccess = AgentModelAccess.IsSubscription(o) ? AgentModelAccess.Subscription : AgentModelAccess.ApiKey,
            };
            m.ReportedTurns = rows.Count - m.PricedTurns - m.SubscriptionTurns;
            m.Pct = m.Budget is { } b ? Math.Round(total / b * 100m, 1) : null;
            bool thisMonth = m0.Year == clock.Today.Year && m0.Month == clock.Today.Month;
            m.Blocked = thisMonth && IsBlocked(o, m.Pct);
            var prev = await RowsAsync(m0.AddMonths(-1), m0);
            m.PrevMonth = m0.AddMonths(-1).ToString("yyyy-MM");
            m.PrevTotalVnd = prev.Sum(r => r.Row.Vnd);
            m.PerTurnVnd = rows.Count > 0 ? Math.Round(total / rows.Count, 0) : null;
            m.DaysInMonth = (m1 - m0).Days;
            m.DaysPassed = clock.Today < m0 ? 0 : daysPassed;
            m.QuickRuns = await unitOfWork.DbContext.IntegrationLog.AsNoTracking().CountAsync(l => !l.IsDeleted && l.ErrorCode != null && l.ErrorCode.StartsWith(AgentQuickService.LogPrefix) && l.RequestAt >= m0 && l.RequestAt < m1);
            var chat = rows.Where(r => !r.Row.Sched).ToList();
            m.ChatTurns = chat.Count;
            m.ChatVnd = chat.Sum(r => r.Row.Vnd);
            m.ScheduleTurns = rows.Count - chat.Count;
            m.ScheduleVnd = total - m.ChatVnd;
            decimal? per = chat.Count > 0 ? m.ChatVnd / chat.Count : m.PerTurnVnd;
            m.SavedVnd = per is { } pv ? Math.Round(pv * m.QuickRuns, 0) : null;

            // AI-25.7 (D-151 b): theo người hỏi / kênh / mô hình.
            static AgentCostGroupModel Group(string key, string name, IEnumerable<(DateTime At, CostRow Row)> g)
                => new() { Key = key, Name = name, CostVnd = g.Sum(x => x.Row.Vnd), TokensIn = g.Sum(x => x.Row.In), TokensOut = g.Sum(x => x.Row.Out), Turns = g.Count() };
            var userIds = rows.Where(r => r.Row.User != null).Select(r => r.Row.User!.Value).Distinct().ToList();
            var budgetRows = await BudgetRowsAsync(10);
            userIds.AddRange(budgetRows.Where(x => x.By != null).Select(x => x.By!.Value));
            var names = userIds.Count == 0 ? [] : await unitOfWork.DbContext.User.AsNoTracking().Where(u => userIds.Contains(u.Id)).Select(u => new { u.Id, u.UserName }).ToDictionaryAsync(u => u.Id, u => u.UserName ?? string.Empty);
            m.ListAsker = [.. rows.GroupBy(r => r.Row.User).Select(g => Group(g.Key?.ToString("N") ?? string.Empty,
                    g.Key is { } u ? names.GetValueOrDefault(u, "?") : "Không có người hỏi (theo lịch / chưa rõ)", g))
                .OrderByDescending(x => x.CostVnd).Take(20)];
            m.ListChannel = [.. rows.GroupBy(r => r.Row.Ch ?? (r.Row.Sched ? "LICH" : string.Empty)).Select(g => Group(g.Key, ChannelName(g.Key), g)).OrderByDescending(x => x.CostVnd)];
            m.ListModel = [.. rows.GroupBy(r => r.Row.Model ?? string.Empty).Select(g => Group(g.Key, g.Key.Length > 0 ? g.Key : "Chưa rõ", g)).OrderByDescending(x => x.CostVnd)];
            m.ListBudgetChange = [.. budgetRows.Select(x => new AgentBudgetChangeModel { At = x.At, From = x.Row.Prev, To = x.Row.Budget, Note = x.Row.Note, By = x.By is { } by ? names.GetValueOrDefault(by) : null })];
            return Result<AgentCostModel>.Success(m, ConstantHelper.Message.GetAllSuccessfully);
        }

        public async Task<IResult<AgentCostModel>> SetBudget(AgentBudgetRequest request)
        {
            var actor = currentActor.RequireActor();
            if (request.Budget is not { } budget || budget <= 0)
            {
                return Result<AgentCostModel>.Fail("Ngân sách phải lớn hơn 0");
            }
            if (budget > 100_000_000_000m)
            {
                return Result<AgentCostModel>.Fail("Ngân sách quá lớn");
            }
            string note = (request.Note ?? string.Empty).Trim();
            if (note.Length < 3)
            {
                return Result<AgentCostModel>.Fail("Nhập lý do đổi ngân sách (tối thiểu 3 ký tự)");
            }
            var (prev, _) = await EffectiveBudgetAsync();
            budget = Math.Round(budget, 0);
            if (prev == budget)
            {
                return Result<AgentCostModel>.Fail("Ngân sách không đổi");
            }
            DateTime now = clock.Now;
            var db = unitOfWork.DbContext;
            var id = Guid.NewGuid();
            db.IntegrationLog.Add(new IntegrationLog
            {
                Id = id, DirectionCode = Direction, OperationCode = BudgetOperation, CorrelationId = "budget:" + now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
                RequestAt = now, ResponseAt = now, HttpStatus = 200, LogStatus = "Succeeded", ErrorCode = "BUDGET",
                ErrorMessage = JsonSerializer.Serialize(new BudgetRow(budget, prev, Cut(note, 300))), CreatedDate = now, CreatedBy = actor.UserId, IsDeleted = false,
            });
            db.AuditChange.Add(new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = id, EntityName = "AgentBudget", Action = "Update",
                Changes = JsonSerializer.Serialize(new { budget = new { from = prev, to = budget }, note = Cut(note, 300) }),
                CreatedDate = now, CreatedBy = actor.UserId, IsDeleted = false,
            });
            await db.SaveChangesAsync();
            cache.Remove(StateKey);
            await AlertAsync(now); // hạ ngân sách xuống dưới số đã dùng → báo ngay (80 % 1 lần / tháng; ngưỡng chặn theo mức ngân sách)
            var r = await GetCost(null);
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            return Result<AgentCostModel>.Success(r.Data!, r.Data!.Blocked
                ? string.Format(vi, "Đã đặt ngân sách {0:#,0} đ – vẫn đang chặn chat AI vì đã dùng {1:0.#} % (ngưỡng {2:0.#} %)", budget, r.Data.Pct, r.Data.HardStopPct)
                : string.Format(vi, "Đã đặt ngân sách {0:#,0} đ – chat AI hoạt động bình thường", budget));
        }

        /// <summary>Ngưỡng CostAlertPct, 100 % và BudgetHardStopPct ngân sách tháng → 1 tin / ngưỡng / tháng cho người có quyền Sửa Trung tâm agent (CEO, COO, FIN-IT).
        /// Ngưỡng chặn: khóa tin gồm cả mức ngân sách – nâng ngân sách rồi lại chạm ngưỡng thì báo lại.</summary>
        private async Task AlertAsync(DateTime now)
        {
            var o = options.CurrentValue;
            var cost = (await GetCost(now.ToString("yyyy-MM"))).Data!;
            if (cost.Budget is not > 0)
            {
                return;
            }
            var levels = new List<decimal> { o.CostAlertPct, 100m };
            if (o.BudgetHardStopPct > 0)
            {
                levels.Add(o.BudgetHardStopPct);
            }
            foreach (decimal level in levels.Where(x => x > 0).Distinct().OrderBy(x => x))
            {
                if (cost.Pct < level)
                {
                    continue;
                }
                bool stop = o.BudgetHardStopPct > 0 && level == o.BudgetHardStopPct;
                await BusinessNotifier.ToMenusAsync(notifications, unitOfWork.DbContext, NotificationCatalog.AgentCostAlert, ["#/ai-agents"], new
                {
                    title = stop
                        ? $"Chi phí Trợ lý AI tháng {now:MM/yyyy} đã {cost.Pct:0.#}% ngân sách – ĐÃ DỪNG chat AI"
                        : $"Chi phí Trợ lý AI tháng {now:MM/yyyy} đã {cost.Pct:0.#}% ngân sách",
                    detail = $"{cost.TotalVnd:#,0} / {cost.Budget:#,0} đ · ước cả tháng {cost.ForecastVnd:#,0} đ"
                        + (stop ? " · Hỏi nhanh, bản tin, job vẫn chạy · mở lại: Trung tâm Agent › Sử dụng & chi phí › Đổi ngân sách" : string.Empty),
                    lines = cost.ListAgent.Take(5).Select(x => $"🤖 {x.Agent}: {x.CostVnd:#,0} đ ({x.Turns} lượt)").ToList(),
                }, stop ? $"{NotificationCatalog.AgentCostAlert}:{now:yyyyMM}:{level:0}:B{cost.Budget:0}" : $"{NotificationCatalog.AgentCostAlert}:{now:yyyyMM}:{level:0}",
                requireAdd: true, botCode: MessagingCode.BotDieuHanh);
            }
        }
    }
}
