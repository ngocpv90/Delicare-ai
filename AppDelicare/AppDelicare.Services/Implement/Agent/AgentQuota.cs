using System.Globalization;
using System.Text.Json;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AppDelicare.Services.Implement.Agent
{
    /// <summary>AI-28.8: mức hạn mức của người hỏi – NONE (chưa đặt) · OK · WARN (≥ Agent:Quota:WarnPct) · FAST (≥ 100 %: chỉ model mặc định + câu hỏi nhanh) · BLOCK (≥ 100 % và bật chặn hẳn).</summary>
    public static class AgentQuotaLevel
    {
        public const string None = "NONE", Ok = "OK", Warn = "WARN", Fast = "FAST", Block = "BLOCK";
    }

    public sealed record AgentQuotaState(decimal? Pct, string Level, decimal? UserPct = null, decimal? DeptPct = null);

    /// <summary>1 dòng hạn mức (phòng ban / người dùng) ở tab Chi phí &amp; hạn mức.</summary>
    public sealed class AgentQuotaRowModel
    {
        /// <summary>Id phòng ban / người dùng (N); "" = nhóm Chưa rõ phòng ban.</summary>
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>Người dùng: tên phòng ban (hoặc Chưa rõ phòng ban).</summary>
        public string? Dept { get; set; }
        public decimal UsedVnd { get; set; }
        public decimal? QuotaVnd { get; set; }
        public decimal? Pct { get; set; }
        public string Level { get; set; } = AgentQuotaLevel.None;
        public int Turns { get; set; }
        public int Users { get; set; }
    }

    public sealed class AgentQuotaModel
    {
        public string Month { get; set; } = string.Empty;
        public decimal WarnPct { get; set; }
        public bool HardBlock { get; set; }
        /// <summary>Tháng đầu có hạn mức – chỉ cảnh báo (Agent:Quota:FirstMonthWarnOnly).</summary>
        public bool WarnOnly { get; set; }
        public decimal TotalVnd { get; set; }
        public List<AgentQuotaRowModel> ListDept { get; set; } = [];
        public List<AgentQuotaRowModel> ListUser { get; set; } = [];
        /// <summary>Phòng ban để chọn khi đặt hạn mức (Id N, tên).</summary>
        public List<AgentQuotaRowModel> ListDeptOption { get; set; } = [];
    }

    public sealed class AgentQuotaRequest
    {
        /// <summary>DEPT / USER.</summary>
        public string? Kind { get; set; }
        /// <summary>Id phòng ban / người dùng; phòng ban trống = nhóm Chưa rõ phòng ban.</summary>
        public Guid? Key { get; set; }
        /// <summary>Hạn mức đ / tháng; 0 = bỏ hạn mức.</summary>
        public decimal? Amount { get; set; }
        public string? Note { get; set; }
    }

    public interface IAgentQuotaService
    {
        /// <summary>Hạn mức tháng này của người hỏi (lấy mức nặng hơn giữa hạn mức người và hạn mức phòng ban), đệm 20 giây.</summary>
        Task<AgentQuotaState> StateAsync(Guid userId);
        /// <summary>Sau mỗi lượt có chi phí: xóa đệm + báo người hỏi khi chạm mức báo / 100 % (1 lần / mức / tháng).</summary>
        Task AfterUsageAsync(Guid userId);
        Task<IResult<AgentQuotaModel>> GetQuota(string? month);
        Task<IResult<AgentQuotaModel>> SetQuota(AgentQuotaRequest request);
    }

    /// <summary>
    /// AI-28.8 (D-214 i): hạn mức trợ lý theo phòng ban và người dùng, tính bằng tiền, cùng cách lưu ngân sách tháng – không bảng / cột mới:
    /// mỗi lần đặt = 1 dòng <c>IntegrationLog</c> (COST / <c>agent_quota</c>, chỉ thêm dòng, lần sau cùng thắng) + <c>AuditChange</c>.
    /// Phòng ban của người hỏi: <c>User.PersonId</c> → <c>Employee.PersonId</c> → <c>OrganizationUnitId</c>; không gắn nhân viên / thuộc nhiều đơn vị → "Chưa rõ phòng ban".
    /// Số đã dùng = các dòng chi phí <c>agent_cost</c> của tháng có người hỏi (việc theo lịch không tính vào hạn mức của ai).
    /// </summary>
    public sealed class AgentQuotaService(IUnitOfWork unitOfWork, IClock clock, IOptionsMonitor<AgentOptions> options, INotificationService notifications, IMemoryCache cache, ICurrentActor currentActor) : IAgentQuotaService
    {
        public const string Operation = "agent_quota";
        public const string Dept = "DEPT", User = "USER";
        public const string NoDeptName = "Chưa rõ phòng ban";
        public const string BlockedMessage = "Anh/chị đã dùng hết hạn mức Trợ lý AI tháng này – vẫn dùng được câu hỏi nhanh; cần thêm hạn mức thì liên hệ quản trị";
        public const string BlockedCode = "HET_HAN_MUC_AI";
        private const string QuotasKey = "agent-quota-rows";

        private sealed record QuotaRow(string Kind, Guid Key, decimal Amount, decimal? Prev, string? Note);
        private sealed record UsageRow(Guid? User, decimal Vnd);

        private DatabaseContext Db => unitOfWork.DbContext;

        /// <summary>Hạn mức đang áp dụng theo (loại, khóa) + tháng của lần đặt đầu tiên.</summary>
        private async Task<(Dictionary<(string, Guid), decimal> Map, DateTime? First)> QuotasAsync()
        {
            if (cache.TryGetValue(QuotasKey, out (Dictionary<(string, Guid), decimal>, DateTime?) hit) && hit.Item1 != null)
            {
                return hit;
            }
            var rows = await Db.IntegrationLog.AsNoTracking().Where(l => !l.IsDeleted && l.OperationCode == Operation && l.DirectionCode == AgentCostService.Direction)
                .OrderBy(l => l.RequestAt).ThenBy(l => l.CreatedDate).Select(l => new { l.RequestAt, l.ErrorMessage }).ToListAsync();
            var map = new Dictionary<(string, Guid), decimal>();
            DateTime? first = null;
            foreach (var r in rows)
            {
                try
                {
                    if (JsonSerializer.Deserialize<QuotaRow>(r.ErrorMessage ?? "{}") is { Kind: Dept or User } q)
                    {
                        first ??= r.RequestAt;
                        if (q.Amount > 0)
                        {
                            map[(q.Kind, q.Key)] = q.Amount;
                        }
                        else
                        {
                            map.Remove((q.Kind, q.Key));
                        }
                    }
                }
                catch (JsonException)
                {
                    // dòng hỏng – bỏ qua
                }
            }
            var v = (map, first);
            cache.Set(QuotasKey, v, TimeSpan.FromSeconds(30));
            return v;
        }

        private async Task<List<UsageRow>> UsageAsync(DateTime from, DateTime to)
        {
            var rows = await Db.IntegrationLog.AsNoTracking().Where(l => !l.IsDeleted && l.OperationCode == AgentCostService.Operation && l.RequestAt >= from && l.RequestAt < to)
                .Select(l => l.ErrorMessage).ToListAsync();
            var list = new List<UsageRow>();
            foreach (var r in rows)
            {
                try
                {
                    if (JsonSerializer.Deserialize<UsageRow>(r ?? "{}") is { } u)
                    {
                        list.Add(u);
                    }
                }
                catch (JsonException)
                {
                    // dòng hỏng – bỏ qua
                }
            }
            return list;
        }

        /// <summary>Phòng ban của từng người dùng: đúng 1 đơn vị → đơn vị đó; không gắn nhân viên / nhiều đơn vị → Guid.Empty (Chưa rõ phòng ban).</summary>
        public static async Task<Dictionary<Guid, Guid>> DeptOfAsync(DatabaseContext db, IEnumerable<Guid> users)
        {
            var ids = users.Distinct().ToList();
            var result = ids.ToDictionary(u => u, _ => Guid.Empty);
            if (ids.Count == 0)
            {
                return result;
            }
            var pairs = await (from u in db.User.AsNoTracking()
                               join e in db.Employee.AsNoTracking() on u.PersonId equals e.PersonId
                               where ids.Contains(u.Id) && u.PersonId != null && !e.IsDeleted && e.OrganizationUnitId != null
                               select new { u.Id, Unit = e.OrganizationUnitId!.Value }).ToListAsync();
            foreach (var g in pairs.GroupBy(p => p.Id))
            {
                var units = g.Select(x => x.Unit).Distinct().ToList();
                result[g.Key] = units.Count == 1 ? units[0] : Guid.Empty;
            }
            return result;
        }

        private static decimal? Pct(decimal used, decimal? quota) => quota is > 0 ? Math.Round(used / quota.Value * 100m, 1) : null;

        private string LevelOf(decimal? pct, bool warnOnly)
        {
            var o = options.CurrentValue.Quota;
            if (pct is not { } p)
            {
                return AgentQuotaLevel.None;
            }
            if (p >= 100m && !warnOnly)
            {
                return o.HardBlock ? AgentQuotaLevel.Block : AgentQuotaLevel.Fast;
            }
            return p >= Math.Clamp(o.WarnPct, 1m, 100m) ? AgentQuotaLevel.Warn : AgentQuotaLevel.Ok;
        }

        private bool WarnOnly(DateTime? first)
            => options.CurrentValue.Quota.FirstMonthWarnOnly && first is { } f && f.Year == clock.Today.Year && f.Month == clock.Today.Month;

        private static string StateKey(Guid user) => "agent-quota:" + user.ToString("N");

        public async Task<AgentQuotaState> StateAsync(Guid userId)
        {
            if (cache.TryGetValue(StateKey(userId), out AgentQuotaState? hit) && hit != null)
            {
                return hit;
            }
            var (map, first) = await QuotasAsync();
            AgentQuotaState state;
            if (map.Count == 0)
            {
                state = new AgentQuotaState(null, AgentQuotaLevel.None);
            }
            else
            {
                DateTime m0 = new(clock.Today.Year, clock.Today.Month, 1);
                var usage = await UsageAsync(m0, m0.AddMonths(1));
                var depts = await DeptOfAsync(Db, usage.Where(u => u.User != null).Select(u => u.User!.Value).Append(userId));
                Guid dept = depts[userId];
                decimal? qu = map.TryGetValue((User, userId), out var a) ? a : null, qd = map.TryGetValue((Dept, dept), out var b) ? b : null;
                decimal? pu = Pct(usage.Where(u => u.User == userId).Sum(u => u.Vnd), qu);
                decimal? pd = Pct(usage.Where(u => u.User is { } x && depts.GetValueOrDefault(x) == dept).Sum(u => u.Vnd), qd);
                decimal? pct = pu == null ? pd : pd == null ? pu : Math.Max(pu.Value, pd.Value);
                state = new AgentQuotaState(pct, LevelOf(pct, WarnOnly(first)), pu, pd);
            }
            cache.Set(StateKey(userId), state, TimeSpan.FromSeconds(20));
            return state;
        }

        public async Task AfterUsageAsync(Guid userId)
        {
            cache.Remove(StateKey(userId));
            var s = await StateAsync(userId);
            if (s.Pct is not { } p || s.Level is AgentQuotaLevel.None or AgentQuotaLevel.Ok)
            {
                return;
            }
            DateTime now = clock.Now;
            bool full = p >= 100m;
            string detail = s.Level switch
            {
                AgentQuotaLevel.Block => "Câu hỏi AI tạm dừng tới hết tháng – câu hỏi nhanh vẫn dùng được.",
                AgentQuotaLevel.Fast => "Từ giờ tới hết tháng trợ lý chỉ dùng model cơ bản; câu hỏi nhanh vẫn dùng được.",
                _ when full => "Tháng đầu áp dụng hạn mức nên trợ lý vẫn chạy bình thường – từ tháng sau sẽ hạn chế khi vượt.",
                _ => "Khi dùng hết, trợ lý chỉ còn model cơ bản và câu hỏi nhanh.",
            };
            await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
            {
                Template = NotificationCatalog.AgentQuotaAlert, UserIds = [userId],
                Data = new { title = string.Format(CultureInfo.GetCultureInfo("vi-VN"), "Anh/chị đã dùng {0:0.#} % hạn mức Trợ lý AI tháng {1:MM/yyyy}", p, now), detail, link = "#/ai-bot-tro-ly" },
                IdempotencyKey = $"{NotificationCatalog.AgentQuotaAlert}:{now:yyyyMM}:{(full ? "100" : "WARN")}:{userId:N}",
            });
        }

        public async Task<IResult<AgentQuotaModel>> GetQuota(string? month)
        {
            var o = options.CurrentValue.Quota;
            DateTime m0 = DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var mm) ? mm : new DateTime(clock.Today.Year, clock.Today.Month, 1);
            var (map, first) = await QuotasAsync();
            bool warnOnly = WarnOnly(first);
            var usage = await UsageAsync(m0, m0.AddMonths(1));
            var users = usage.Where(u => u.User != null).Select(u => u.User!.Value).Concat(map.Keys.Where(k => k.Item1 == User).Select(k => k.Item2)).Distinct().ToList();
            var depts = await DeptOfAsync(Db, users);
            var unitIds = depts.Values.Concat(map.Keys.Where(k => k.Item1 == Dept).Select(k => k.Item2)).Where(g => g != Guid.Empty).Distinct().ToList();
            var units = await Db.OrganizationUnit.AsNoTracking().Where(u => !u.IsDeleted).Select(u => new { u.Id, u.Name }).ToListAsync();
            var unitName = units.ToDictionary(u => u.Id, u => u.Name ?? "?");
            string DeptName(Guid g) => g == Guid.Empty ? NoDeptName : unitName.GetValueOrDefault(g, "?");
            var people = users.Count == 0 ? [] : await (from u in Db.User.AsNoTracking()
                                                        join p in Db.Person.AsNoTracking() on u.PersonId equals p.Id into pj
                                                        from p in pj.DefaultIfEmpty()
                                                        where users.Contains(u.Id)
                                                        select new { u.Id, u.UserName, Full = p != null ? p.FullName : null }).ToListAsync();
            var userName = people.ToDictionary(x => x.Id, x => x.Full is { Length: > 0 } f ? f + " (" + x.UserName + ")" : x.UserName ?? "?");

            var m = new AgentQuotaModel { Month = m0.ToString("yyyy-MM"), WarnPct = o.WarnPct, HardBlock = o.HardBlock, WarnOnly = warnOnly, TotalVnd = usage.Sum(u => u.Vnd) };
            var deptKeys = depts.Values.Concat(unitIds).Distinct();
            foreach (Guid d in deptKeys.Concat(map.ContainsKey((Dept, Guid.Empty)) ? [Guid.Empty] : []).Distinct())
            {
                var rows = usage.Where(u => u.User is { } x && depts.GetValueOrDefault(x) == d).ToList();
                decimal used = rows.Sum(u => u.Vnd);
                decimal? quota = map.TryGetValue((Dept, d), out var q) ? q : null;
                var pct = Pct(used, quota);
                m.ListDept.Add(new AgentQuotaRowModel
                {
                    Key = d == Guid.Empty ? string.Empty : d.ToString("N"), Name = DeptName(d), UsedVnd = used, QuotaVnd = quota, Pct = pct, Level = LevelOf(pct, warnOnly),
                    Turns = rows.Count, Users = rows.Select(r => r.User).Distinct().Count(),
                });
            }
            m.ListDept = [.. m.ListDept.OrderByDescending(x => x.UsedVnd).ThenBy(x => x.Name)];
            foreach (Guid u in users)
            {
                var rows = usage.Where(x => x.User == u).ToList();
                decimal used = rows.Sum(x => x.Vnd);
                decimal? quota = map.TryGetValue((User, u), out var q) ? q : null;
                var pct = Pct(used, quota);
                m.ListUser.Add(new AgentQuotaRowModel
                {
                    Key = u.ToString("N"), Name = userName.GetValueOrDefault(u, "?"), Dept = DeptName(depts.GetValueOrDefault(u)), UsedVnd = used, QuotaVnd = quota, Pct = pct,
                    Level = LevelOf(pct, warnOnly), Turns = rows.Count, Users = 1,
                });
            }
            m.ListUser = [.. m.ListUser.OrderByDescending(x => x.UsedVnd).ThenBy(x => x.Name).Take(200)];
            m.ListDeptOption = [.. units.OrderBy(u => u.Name).Select(u => new AgentQuotaRowModel { Key = u.Id.ToString("N"), Name = u.Name ?? "?" }).Prepend(new AgentQuotaRowModel { Key = string.Empty, Name = NoDeptName })];
            return Result<AgentQuotaModel>.Success(m, ConstantHelper.Message.GetAllSuccessfully);
        }

        public async Task<IResult<AgentQuotaModel>> SetQuota(AgentQuotaRequest request)
        {
            var actor = currentActor.RequireActor();
            string kind = (request.Kind ?? string.Empty).Trim().ToUpperInvariant();
            if (kind is not (Dept or User))
            {
                return Result<AgentQuotaModel>.Fail("Chọn đặt hạn mức cho phòng ban hoặc người dùng");
            }
            if (request.Amount is not { } amount || amount < 0)
            {
                return Result<AgentQuotaModel>.Fail("Hạn mức phải là số ≥ 0 (0 = bỏ hạn mức)");
            }
            if (amount > 10_000_000_000m)
            {
                return Result<AgentQuotaModel>.Fail("Hạn mức quá lớn");
            }
            string note = (request.Note ?? string.Empty).Trim();
            if (note.Length < 3)
            {
                return Result<AgentQuotaModel>.Fail("Nhập lý do đặt hạn mức (tối thiểu 3 ký tự)");
            }
            Guid key = request.Key ?? Guid.Empty;
            if (kind == User && (key == Guid.Empty || !await Db.User.AsNoTracking().AnyAsync(u => u.Id == key && !u.IsDeleted)))
            {
                return Result<AgentQuotaModel>.Fail("Người dùng không tồn tại");
            }
            if (kind == Dept && key != Guid.Empty && !await Db.OrganizationUnit.AsNoTracking().AnyAsync(u => u.Id == key && !u.IsDeleted))
            {
                return Result<AgentQuotaModel>.Fail("Phòng ban không tồn tại");
            }
            var (map, _) = await QuotasAsync();
            decimal? prev = map.TryGetValue((kind, key), out var pv) ? pv : null;
            amount = Math.Round(amount, 0);
            if ((prev ?? 0) == amount)
            {
                return Result<AgentQuotaModel>.Fail("Hạn mức không đổi");
            }
            DateTime now = clock.Now;
            var id = Guid.NewGuid();
            Db.IntegrationLog.Add(new IntegrationLog
            {
                Id = id, DirectionCode = AgentCostService.Direction, OperationCode = Operation, CorrelationId = "quota:" + now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
                RequestAt = now, ResponseAt = now, HttpStatus = 200, LogStatus = "Succeeded", ErrorCode = $"QUOTA:{kind}:{key:N}",
                ErrorMessage = JsonSerializer.Serialize(new QuotaRow(kind, key, amount, prev, note.Length > 300 ? note[..300] : note)), CreatedDate = now, CreatedBy = actor.UserId, IsDeleted = false,
            });
            Db.AuditChange.Add(new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = id, EntityName = "AgentQuota", Action = "Update",
                Changes = JsonSerializer.Serialize(new { kind, key, amount = new { from = prev, to = amount }, note = note.Length > 300 ? note[..300] : note }),
                CreatedDate = now, CreatedBy = actor.UserId, IsDeleted = false,
            });
            await Db.SaveChangesAsync();
            cache.Remove(QuotasKey);
            if (kind == User)
            {
                cache.Remove(StateKey(key));
            }
            var r = await GetQuota(null);
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            return Result<AgentQuotaModel>.Success(r.Data!, amount == 0 ? "Đã bỏ hạn mức" : string.Format(vi, "Đã đặt hạn mức {0:#,0} đ / tháng", amount));
        }
    }
}
