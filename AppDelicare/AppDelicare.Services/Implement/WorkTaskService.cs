#nullable enable
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Identity;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// HOME-1 (D-200 e – i): bảng việc chung <c>WorkTask</c> – việc Agent sinh (AGENT), lãnh đạo giao (MANUAL), "Giao xử lý" câu hỏi Trợ lý (QA_ASK).
    /// <para><b>Quyền giao (D-200 g – anh duyệt phương án A 18/12):</b> quyền Thêm màn "Giao việc" (<c>wf-task</c>) là điều kiện cần; phạm vi = đơn vị mà nhân viên của tài khoản
    /// làm trưởng (<c>OrganizationUnit.ManagerId</c>) + đơn vị con; <b>toàn công ty</b> = Thêm <c>wf-task</c> + Xem <c>ai-flow</c> (hoặc quản trị). Không theo tên nhóm (D-31).</para>
    /// <para><b>Việc của tôi:</b> giao đích danh tôi, hoặc giao vai tôi thuộc mà đơn vị của việc chứa đơn vị của tôi (việc vai không gắn đơn vị → mọi thành viên vai).
    /// Ai cũng thấy việc của mình (Trang chủ) – không cần quyền màn.</para>
    /// </summary>
    public partial class WorkTaskService(IUnitOfWork unitOfWork, IPermissionService permissions, ICurrentActor currentActor, IClock clock,
        IDocumentNumberService documentNumbers, INotificationService notifications, IMemoryCache cache) : IWorkTaskService
    {
        public const string Screen = "wf-task";
        public const string FlowScreen = "ai-flow";
        /// <summary>Tài liệu đính kèm (DocumentFile Resource) – CommonRegistry.</summary>
        public const string Resource = nameof(WorkTask);
        public static readonly TimeSpan NudgeGap = TimeSpan.FromHours(2);
        private static readonly SemaphoreSlim AgentSync = new(1, 1);

        private DatabaseContext Db => unitOfWork.DbContext;

        // ================================================================= phạm vi người xem

        private sealed record Unit(Guid Id, Guid? ParentId, string? Name, Guid? ManagerId);

        /// <summary>Phạm vi của người xem: nhóm, đơn vị (và chuỗi đơn vị cha), đơn vị quản lý (+ con), quyền giao.</summary>
        public sealed class Viewer
        {
            public Guid UserId { get; init; }
            public Guid? EmployeeId { get; init; }
            public Guid? UnitId { get; init; }
            public HashSet<Guid> GroupIds { get; init; } = [];
            /// <summary>Đơn vị của tôi + mọi đơn vị cha (việc vai gắn đơn vị X → thành viên vai ở X hoặc đơn vị con của X).</summary>
            public HashSet<Guid> UnitChain { get; init; } = [];
            /// <summary>Đơn vị tôi làm trưởng + đơn vị con.</summary>
            public HashSet<Guid> Managed { get; init; } = [];
            public List<Guid> ManagedRoots { get; init; } = [];
            public bool HasAdd { get; init; }
            public bool Company { get; init; }
            public bool IsAdmin { get; init; }
            public bool CanAssign => HasAdd && (Company || Managed.Count > 0);
            public bool HasUnit => Company || Managed.Count > 0;
        }

        private async Task<List<Unit>> UnitsAsync()
            => await cache.GetOrCreateAsync("worktask:units", async e =>
            {
                e.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60);
                return await Db.OrganizationUnit.AsNoTracking().Where(u => !u.IsDeleted).Select(u => new Unit(u.Id, u.ParentId, u.Name, u.ManagerId)).ToListAsync();
            }) ?? [];

        private static HashSet<Guid> Descendants(IReadOnlyList<Unit> units, IEnumerable<Guid> roots)
        {
            var set = new HashSet<Guid>(roots);
            var queue = new Queue<Guid>(set);
            while (queue.Count > 0)
            {
                Guid p = queue.Dequeue();
                foreach (var c in units.Where(u => u.ParentId == p))
                {
                    if (set.Add(c.Id))
                    {
                        queue.Enqueue(c.Id);
                    }
                }
            }
            return set;
        }

        private static HashSet<Guid> Chain(IReadOnlyList<Unit> units, Guid? unitId)
        {
            var set = new HashSet<Guid>();
            var byId = units.GroupBy(u => u.Id).ToDictionary(g => g.Key, g => g.First());
            Guid? cur = unitId;
            while (cur is { } id && set.Add(id) && byId.TryGetValue(id, out var u))
            {
                cur = u.ParentId;
            }
            return set;
        }

        public async Task<Viewer> ViewerAsync(Guid userId)
        {
            var perms = await permissions.GetAsync(userId);
            var employee = await PersonLink.EmployeeOfUserAsync(Db, userId);
            var units = await UnitsAsync();
            var roots = employee == null ? [] : units.Where(u => u.ManagerId == employee.Id).Select(u => u.Id).ToList();
            bool hasAdd = permissions.IsAllowed(perms, Screen, PermissionAction.Add);
            var groups = await Db.UserClaim.AsNoTracking().Where(c => c.UserId == userId && !c.IsDeleted && c.UserGroupId != null).Select(c => c.UserGroupId!.Value).ToListAsync();
            return new Viewer
            {
                UserId = userId, EmployeeId = employee?.Id, UnitId = employee?.OrganizationUnitId, GroupIds = [.. groups],
                UnitChain = Chain(units, employee?.OrganizationUnitId), Managed = Descendants(units, roots), ManagedRoots = roots,
                HasAdd = hasAdd, IsAdmin = perms.IsAdmin,
                Company = perms.IsAdmin || (hasAdd && permissions.IsAllowed(perms, FlowScreen, PermissionAction.View)),
            };
        }

        private async Task<Viewer> MeAsync() => await ViewerAsync(currentActor.RequireActor().UserId);

        private IQueryable<WorkTask> Live => Db.WorkTask.AsNoTracking().Where(t => !t.IsDeleted);

        private IQueryable<WorkTask> OpenRows => Live.Where(t => t.Status == WorkTaskCode.New || t.Status == WorkTaskCode.Doing);

        /// <summary>Việc của tôi: đích danh hoặc vai tôi thuộc (đơn vị của việc chứa đơn vị tôi / việc vai không gắn đơn vị).</summary>
        private static IQueryable<WorkTask> MineOf(IQueryable<WorkTask> q, Viewer v)
        {
            Guid me = v.UserId;
            var groups = v.GroupIds.ToList();
            var chain = v.UnitChain.ToList();
            return q.Where(t => t.AssigneeUserId == me
                || (t.AssigneeUserId == null && t.AssigneeGroupId != null && groups.Contains(t.AssigneeGroupId.Value) && (t.OrganizationUnitId == null || chain.Contains(t.OrganizationUnitId.Value))));
        }

        /// <summary>Toàn công ty → mọi việc; trưởng đơn vị → việc gắn đơn vị trong phạm vi.</summary>
        private static IQueryable<WorkTask> ScopeOf(IQueryable<WorkTask> q, Viewer v)
        {
            if (v.Company)
            {
                return q;
            }
            var managed = v.Managed.ToList();
            return q.Where(t => t.OrganizationUnitId != null && managed.Contains(t.OrganizationUnitId.Value));
        }

        public static bool IsMine(WorkTask t, Viewer v)
            => t.AssigneeUserId == v.UserId
                || (t.AssigneeUserId == null && t.AssigneeGroupId is { } g && v.GroupIds.Contains(g) && (t.OrganizationUnitId == null || v.UnitChain.Contains(t.OrganizationUnitId.Value)));

        private static bool InScope(WorkTask t, Viewer v) => v.Company || (t.OrganizationUnitId is { } u && v.Managed.Contains(u));

        private static bool CanSee(WorkTask t, Viewer v) => IsMine(t, v) || t.AssignedByUserId == v.UserId || InScope(t, v);

        /// <summary>Đính kèm / lịch sử của việc: người nhận, người giao hoặc người có phạm vi.</summary>
        public async Task<bool> CanSeeAsync(Guid taskId)
        {
            var t = await Live.FirstOrDefaultAsync(x => x.Id == taskId);
            return t != null && CanSee(t, await MeAsync());
        }

        // ================================================================= đọc

        private async Task<Dictionary<Guid, string>> NamesAsync(IEnumerable<Guid?> ids)
        {
            // "Họ tên (tài khoản)" → chỉ họ tên cho gọn.
            var raw = await CommonAccess.UserNamesAsync(Db, ids);
            return raw.ToDictionary(kv => kv.Key, kv => kv.Value.EndsWith(')') && kv.Value.LastIndexOf(" (", StringComparison.Ordinal) is int i and > 0 ? kv.Value[..i] : kv.Value);
        }

        private async Task<List<WorkTaskItemModel>> MapAsync(List<WorkTask> rows, Viewer v)
        {
            if (rows.Count == 0)
            {
                return [];
            }
            var users = await NamesAsync(rows.SelectMany(t => new[] { t.AssigneeUserId, t.AssignedByUserId, t.DoneByUserId }));
            var groupIds = rows.Where(t => t.AssigneeGroupId != null).Select(t => t.AssigneeGroupId!.Value).Distinct().ToList();
            var groups = await Db.UserGroup.AsNoTracking().Where(g => groupIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id, g => g.Name ?? g.Code ?? string.Empty);
            var units = (await UnitsAsync()).GroupBy(u => u.Id).ToDictionary(g => g.Key, g => g.First().Name ?? string.Empty);
            var ids = rows.Select(t => t.Id).ToList();
            var files = await FileCountsAsync(ids);
            var nudged = await LastNudgesAsync([.. rows.Where(t => t.AssignedByUserId == v.UserId && WorkTaskCode.IsOpen(t.Status)).Select(t => t.Id)]);
            DateTime now = clock.Now;
            return [.. rows.Select(t =>
            {
                bool mine = IsMine(t, v), sent = t.AssignedByUserId == v.UserId, open = WorkTaskCode.IsOpen(t.Status);
                return new WorkTaskItemModel
                {
                    Id = t.Id, TaskNo = t.TaskNo, SourceType = t.SourceType ?? WorkTaskCode.Manual, SourceKey = t.SourceKey, SourceRoute = t.SourceRoute, Title = t.Title ?? string.Empty,
                    Description = t.Description, TodoText = t.TodoText, Severity = t.Severity ?? WorkTaskCode.Normal,
                    AssigneeUserId = t.AssigneeUserId, AssigneeUserName = t.AssigneeUserId is { } a ? users.GetValueOrDefault(a) : null,
                    AssigneeGroupId = t.AssigneeGroupId, AssigneeGroupName = t.AssigneeGroupId is { } g ? groups.GetValueOrDefault(g) : null,
                    AssignedByUserId = t.AssignedByUserId, AssignedByName = t.AssignedByUserId is { } b ? users.GetValueOrDefault(b) : null,
                    OrganizationUnitId = t.OrganizationUnitId,
                    DeptName = t.OrganizationUnitId is { } u && units.TryGetValue(u, out var un) ? un : t.AssigneeGroupId is { } g2 ? groups.GetValueOrDefault(g2) : null,
                    DueAt = t.DueAt, Status = t.Status ?? WorkTaskCode.New, CloseCondition = t.CloseCondition, CreatedAt = t.CreatedDate, AcceptedAt = t.AcceptedAt, DoneAt = t.DoneAt,
                    DoneByName = t.DoneByUserId is { } d ? users.GetValueOrDefault(d) : null, ResultNote = t.ResultNote,
                    IsOverdue = open && t.DueAt != null && t.DueAt < now, FileCount = files.GetValueOrDefault(t.Id),
                    IsMine = mine, IsSent = sent,
                    CanAccept = mine && t.Status == WorkTaskCode.New, CanDone = mine && open,
                    CanCancel = open && t.SourceType != WorkTaskCode.Agent && (sent || (v.CanAssign && InScope(t, v))),
                    CanNudge = open && sent && (t.AssigneeUserId != null || t.AssigneeGroupId != null),
                    LastNudgedAt = nudged.TryGetValue(t.Id, out var n) ? n : null,
                };
            })];
        }

        private async Task<Dictionary<Guid, int>> FileCountsAsync(List<Guid> ids)
        {
            var res = new Dictionary<Guid, int>();
            if (ids.Count == 0)
            {
                return res;
            }
            // DocumentFile không có cột tham chiếu: khóa lưu trong FileNameHas (DocumentStorageRules) – đếm theo tài nguyên WorkTask.
            var names = await Db.DocumentFile.AsNoTracking().Where(f => !f.IsDeleted && f.FileNameHas != null && f.FileNameHas.Contains(Resource)).Select(f => f.FileNameHas!).ToListAsync();
            foreach (string n in names)
            {
                var key = DocumentStorageRules.Parse(n);
                if (key?.Resource == Resource && key.RecordId is { } rid && ids.Contains(rid))
                {
                    res[rid] = res.GetValueOrDefault(rid) + 1;
                }
            }
            return res;
        }

        private static string NudgeCorrelation(Guid id) => $"WT-NUDGE:{id:N}";

        private async Task<Dictionary<Guid, DateTime>> LastNudgesAsync(List<Guid> ids)
        {
            var res = new Dictionary<Guid, DateTime>();
            if (ids.Count == 0)
            {
                return res;
            }
            var keys = ids.Select(NudgeCorrelation).ToList();
            DateTime since = clock.Now - NudgeGap;
            var rows = await Db.OutboundMessage.AsNoTracking().Where(o => !o.IsDeleted && o.CorrelationId != null && keys.Contains(o.CorrelationId) && o.QueuedAt >= since)
                .GroupBy(o => o.CorrelationId!).Select(g => new { g.Key, At = g.Max(x => x.QueuedAt) }).ToListAsync();
            foreach (var id in ids)
            {
                string k = NudgeCorrelation(id);
                if (rows.FirstOrDefault(r => r.Key == k) is { } r)
                {
                    res[id] = r.At;
                }
                else if (cache.TryGetValue(k, out DateTime at) && at >= since)
                {
                    res[id] = at; // người nhận chưa liên kết bot – vẫn chống nhắc dồn
                }
            }
            return res;
        }

        private static IOrderedQueryable<WorkTask> Ordered(IQueryable<WorkTask> q)
            => q.OrderBy(t => t.Status == WorkTaskCode.New || t.Status == WorkTaskCode.Doing ? 0 : 1).ThenBy(t => t.Severity == WorkTaskCode.Hot ? 0 : t.Severity == WorkTaskCode.Warn ? 1 : 2)
                .ThenBy(t => t.DueAt ?? DateTime.MaxValue).ThenByDescending(t => t.CreatedDate);

        public async Task<IResult<WorkTaskBoardModel>> GetBoard()
        {
            var v = await MeAsync();
            DateTime now = clock.Now, since = now.AddHours(-24);
            var mine = await Ordered(MineOf(OpenRows, v)).Take(50).ToListAsync();
            var sent = await Ordered(Live.Where(t => t.AssignedByUserId == v.UserId && (t.Status == WorkTaskCode.New || t.Status == WorkTaskCode.Doing || (t.DoneAt != null && t.DoneAt >= since)))).Take(50).ToListAsync();
            var board = new WorkTaskBoardModel
            {
                CanAssign = v.CanAssign, Company = v.Company, HasUnit = v.HasUnit, ScopeName = await ScopeNameAsync(v),
                CountMine = await MineOf(OpenRows, v).CountAsync(), CountSent = await OpenRows.CountAsync(t => t.AssignedByUserId == v.UserId),
                OverdueMine = await MineOf(OpenRows, v).CountAsync(t => t.DueAt != null && t.DueAt < now),
                ListMine = await MapAsync(mine, v), ListSent = await MapAsync(sent, v),
            };
            if (v.HasUnit)
            {
                var all = await MapAsync(await Ordered(ScopeOf(OpenRows, v)).ToListAsync(), v);
                board.CountAll = all.Count;
                board.ListAll = [.. all.Take(50)];
                board.ListDept = [.. all.GroupBy(t => t.DeptName ?? "Khác").Select(g => new WorkTaskDeptModel { Dept = g.Key, Count = g.Count(), Overdue = g.Count(x => x.IsOverdue) })
                    .OrderByDescending(x => x.Overdue).ThenByDescending(x => x.Count).ThenBy(x => x.Dept)];
            }
            return Result<WorkTaskBoardModel>.Success(board, ConstantHelper.Message.GetAllSuccessfully);
        }

        private async Task<string?> ScopeNameAsync(Viewer v)
        {
            if (v.Company)
            {
                return "Toàn công ty";
            }
            if (v.ManagedRoots.Count == 0)
            {
                return null;
            }
            var units = await UnitsAsync();
            return string.Join(", ", units.Where(u => v.ManagedRoots.Contains(u.Id)).Select(u => u.Name));
        }

        public async Task<IResults<WorkTaskItemModel>> GetList(WorkTaskListRequest request)
        {
            var v = await MeAsync();
            DateTime now = clock.Now, today = clock.Today;
            string tab = (request.Tab ?? "mine").Trim().ToLowerInvariant();
            IQueryable<WorkTask> q;
            switch (tab)
            {
                case "sent":
                    q = OpenRows.Where(t => t.AssignedByUserId == v.UserId);
                    break;
                case "all":
                    q = v.HasUnit ? ScopeOf(OpenRows, v) : Live.Where(_ => false);
                    break;
                case "done":
                    // Đã xong: việc của tôi + tôi đã giao + (phạm vi).
                    var closed = Live.Where(t => t.Status != WorkTaskCode.New && t.Status != WorkTaskCode.Doing);
                    var mineIds = MineOf(closed, v).Select(t => t.Id);
                    var scopeIds = v.HasUnit ? ScopeOf(closed, v).Select(t => t.Id) : closed.Where(_ => false).Select(t => t.Id);
                    q = closed.Where(t => t.AssignedByUserId == v.UserId || mineIds.Contains(t.Id) || scopeIds.Contains(t.Id));
                    break;
                default:
                    q = MineOf(OpenRows, v);
                    break;
            }
            if (!string.IsNullOrWhiteSpace(request.SearchText))
            {
                string s = request.SearchText.Trim();
                q = q.Where(t => (t.Title != null && t.Title.Contains(s)) || (t.TaskNo != null && t.TaskNo.Contains(s)) || (t.Description != null && t.Description.Contains(s)));
            }
            if (request.OrganizationUnitId is { } unit)
            {
                var sub = Descendants(await UnitsAsync(), [unit]).ToList();
                q = q.Where(t => t.OrganizationUnitId != null && sub.Contains(t.OrganizationUnitId.Value));
            }
            if (request.AssigneeUserId is { } au)
            {
                q = q.Where(t => t.AssigneeUserId == au);
            }
            if (!string.IsNullOrWhiteSpace(request.Severity))
            {
                q = q.Where(t => t.Severity == request.Severity);
            }
            if (!string.IsNullOrWhiteSpace(request.SourceType))
            {
                q = q.Where(t => t.SourceType == request.SourceType);
            }
            switch ((request.Due ?? string.Empty).ToLowerInvariant())
            {
                case "overdue":
                    q = q.Where(t => t.DueAt != null && t.DueAt < now);
                    break;
                case "today":
                    var end = today.AddDays(1);
                    q = q.Where(t => t.DueAt != null && t.DueAt < end);
                    break;
                case "week":
                    var wend = today.AddDays(7);
                    q = q.Where(t => t.DueAt != null && t.DueAt < wend);
                    break;
            }
            int total = await q.CountAsync();
            int size = Math.Clamp(request.PageSize, 1, 200), page = Math.Max(1, request.Page);
            var ordered = tab == "done" ? q.OrderByDescending(t => t.DoneAt) : Ordered(q);
            var list = await MapAsync(await ordered.Skip((page - 1) * size).Take(size).ToListAsync(), v);
            return new Results<WorkTaskItemModel>(list, total) { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully };
        }

        public async Task<IResult<WorkTaskItemModel>> GetById(Guid id)
        {
            var v = await MeAsync();
            var t = await Live.FirstOrDefaultAsync(x => x.Id == id);
            if (t == null)
            {
                return Result<WorkTaskItemModel>.Fail(ConstantHelper.Message.WorkTaskNotFound);
            }
            if (!CanSee(t, v))
            {
                return Err(ConstantHelper.Message.WorkTaskForbidden, CommonAccess.Forbidden);
            }
            return Result<WorkTaskItemModel>.Success((await MapAsync([t], v))[0], ConstantHelper.Message.GetAllSuccessfully);
        }

        public async Task<IResult<WorkTaskAssignOptionsModel>> GetAssignOptions()
        {
            var v = await MeAsync();
            var res = new WorkTaskAssignOptionsModel { CanAssign = v.CanAssign, Company = v.Company, ScopeName = await ScopeNameAsync(v) };
            var units = await UnitsAsync();
            var unitNames = units.GroupBy(u => u.Id).ToDictionary(g => g.Key, g => g.First().Name ?? string.Empty);
            res.ListUnit = [.. units.Where(u => v.Company || v.Managed.Contains(u.Id)).OrderBy(u => u.Name).Select(u => new WorkTaskOptionModel { Id = u.Id, Name = u.Name ?? string.Empty })];
            if (!v.CanAssign)
            {
                return Result<WorkTaskAssignOptionsModel>.Success(res, ConstantHelper.Message.GetAllSuccessfully);
            }
            var inScope = (await PeopleAsync()).Where(p => v.Company || (p.UnitId is { } u && v.Managed.Contains(u))).ToList();
            res.ListUser = [.. inScope.OrderBy(p => p.UnitId is { } u ? unitNames.GetValueOrDefault(u) : "~").ThenBy(p => p.Name)
                .Select(p => new WorkTaskOptionModel { Id = p.UserId, Name = p.Name, Sub = p.UnitId is { } u ? unitNames.GetValueOrDefault(u) : null })];
            var memberCount = inScope.SelectMany(p => p.Groups.Select(g => (g, p.UserId))).GroupBy(x => x.g).ToDictionary(g => g.Key, g => g.Count());
            var groups = await Db.UserGroup.AsNoTracking().Where(g => !g.IsDeleted && g.Code != null).Select(g => new { g.Id, g.Name, g.Code }).ToListAsync();
            res.ListGroup = [.. groups.Where(g => memberCount.ContainsKey(g.Id) && !g.Code!.StartsWith("AGENT", StringComparison.OrdinalIgnoreCase) && !string.Equals(g.Code, "ADMINISTRATOR", StringComparison.OrdinalIgnoreCase))
                .OrderBy(g => g.Name).Select(g => new WorkTaskOptionModel { Id = g.Id, Name = g.Name ?? g.Code!, Sub = $"{memberCount[g.Id]} người" })];
            return Result<WorkTaskAssignOptionsModel>.Success(res, ConstantHelper.Message.GetAllSuccessfully);
        }

        private sealed record Person(Guid UserId, string Name, Guid? UnitId, List<Guid> Groups);

        /// <summary>Tài khoản nội bộ đang mở + đơn vị nhân viên + nhóm.</summary>
        private async Task<List<Person>> PeopleAsync()
        {
            var users = await Db.User.AsNoTracking().Where(u => !u.IsDeleted && u.IsActive && u.AccountType == "INTERNAL")
                .Select(u => new { u.Id, u.UserName, u.PersonId }).ToListAsync();
            var personIds = users.Where(u => u.PersonId != null).Select(u => u.PersonId!.Value).Distinct().ToList();
            var names = await Db.Person.AsNoTracking().Where(p => personIds.Contains(p.Id)).Select(p => new { p.Id, p.FullName }).ToDictionaryAsync(p => p.Id, p => p.FullName);
            var emp = await Db.Employee.AsNoTracking().Where(e => !e.IsDeleted && e.PersonId != null && personIds.Contains(e.PersonId.Value))
                .Select(e => new { PersonId = e.PersonId!.Value, e.OrganizationUnitId }).ToListAsync();
            var unitOf = emp.GroupBy(e => e.PersonId).ToDictionary(g => g.Key, g => g.First().OrganizationUnitId);
            var claims = await Db.UserClaim.AsNoTracking().Where(c => !c.IsDeleted && c.UserGroupId != null && c.UserId != null).Select(c => new { UserId = c.UserId!.Value, GroupId = c.UserGroupId!.Value }).ToListAsync();
            var groupsOf = claims.GroupBy(c => c.UserId).ToDictionary(g => g.Key, g => g.Select(x => x.GroupId).ToList());
            return [.. users.Select(u =>
            {
                string? full = u.PersonId is { } p ? names.GetValueOrDefault(p) : null;
                return new Person(u.Id, string.IsNullOrWhiteSpace(full) ? u.UserName ?? string.Empty : full!, u.PersonId is { } pp ? unitOf.GetValueOrDefault(pp) : null, groupsOf.GetValueOrDefault(u.Id) ?? []);
            })];
        }

        /// <summary>Người nhận thật của việc (đích danh / thành viên vai trong đơn vị của việc) – gửi tin.</summary>
        private async Task<List<Guid>> RecipientsAsync(WorkTask t)
        {
            if (t.AssigneeUserId is { } u)
            {
                return [u];
            }
            if (t.AssigneeGroupId is not { } g)
            {
                return [];
            }
            var people = await PeopleAsync();
            var within = t.OrganizationUnitId is { } unit ? Descendants(await UnitsAsync(), [unit]) : null;
            return [.. people.Where(p => p.Groups.Contains(g) && (within == null || (p.UnitId is { } pu && within.Contains(pu)))).Select(p => p.UserId)];
        }

        // ================================================================= ghi

        public async Task<IResult<WorkTaskItemModel>> Create(WorkTaskCreateRequest request)
        {
            var v = await MeAsync();
            if (!v.CanAssign)
            {
                return Err(v.HasAdd ? ConstantHelper.Message.WorkTaskNoUnit : ConstantHelper.Message.WorkTaskNoAssignRight, CommonAccess.Forbidden);
            }
            string title = (request.Title ?? string.Empty).Trim();
            if (title.Length == 0)
            {
                return Result<WorkTaskItemModel>.Fail(ConstantHelper.Message.WorkTaskTitleRequired);
            }
            if ((request.AssigneeUserId == null) == (request.AssigneeGroupId == null))
            {
                return Result<WorkTaskItemModel>.Fail(ConstantHelper.Message.WorkTaskAssigneeRequired);
            }
            if (request.DueAt is not { } due || due < clock.Now.AddMinutes(-5))
            {
                return Result<WorkTaskItemModel>.Fail(ConstantHelper.Message.WorkTaskDueInvalid);
            }
            string severity = string.IsNullOrWhiteSpace(request.Severity) ? WorkTaskCode.Normal : request.Severity.Trim().ToUpperInvariant();
            if (!WorkTaskCode.Severities.Contains(severity))
            {
                return Result<WorkTaskItemModel>.Fail(ConstantHelper.Message.WorkTaskSeverityInvalid);
            }
            // HHN-1 (D-203 i): giao từ bất thường – chỉ nhận khóa nguồn có tiền tố cho phép, việc cùng nguồn còn mở → từ chối.
            string? sourceKey = string.IsNullOrWhiteSpace(request.SourceKey) ? null : request.SourceKey.Trim();
            string? sourceRoute = string.IsNullOrWhiteSpace(request.SourceRoute) ? null : request.SourceRoute.Trim();
            if (sourceKey != null)
            {
                if (!WorkTaskCode.ManualSourcePrefixes.Any(p => sourceKey.StartsWith(p, StringComparison.Ordinal)) || (sourceRoute != null && !sourceRoute.StartsWith("#/", StringComparison.Ordinal)))
                {
                    return Result<WorkTaskItemModel>.Fail(ConstantHelper.Message.WorkTaskSourceInvalid);
                }
                string? dupNo = await Db.WorkTask.AsNoTracking().Where(t => !t.IsDeleted && t.SourceKey == sourceKey && (t.Status == WorkTaskCode.New || t.Status == WorkTaskCode.Doing))
                    .Select(t => t.TaskNo).FirstOrDefaultAsync();
                if (dupNo != null)
                {
                    return Result<WorkTaskItemModel>.Fail(string.Format(ConstantHelper.Message.WorkTaskSourceDuplicate, dupNo));
                }
            }
            var people = await PeopleAsync();
            Guid? unit;
            if (request.AssigneeUserId is { } uid)
            {
                var p = people.FirstOrDefault(x => x.UserId == uid);
                if (p == null)
                {
                    return Result<WorkTaskItemModel>.Fail(ConstantHelper.Message.WorkTaskAssigneeInvalid);
                }
                if (!v.Company && (p.UnitId is not { } pu || !v.Managed.Contains(pu)))
                {
                    return Result<WorkTaskItemModel>.Fail(ConstantHelper.Message.WorkTaskOutOfScope);
                }
                unit = p.UnitId;
            }
            else
            {
                Guid gid = request.AssigneeGroupId!.Value;
                if (!await Db.UserGroup.AsNoTracking().AnyAsync(g => g.Id == gid && !g.IsDeleted))
                {
                    return Result<WorkTaskItemModel>.Fail(ConstantHelper.Message.WorkTaskAssigneeInvalid);
                }
                if (v.Company)
                {
                    unit = null; // vai toàn công ty – mọi thành viên
                }
                else
                {
                    // Trưởng đơn vị giao cho vai → chỉ thành viên vai trong đơn vị quản lý (đơn vị gốc chứa thành viên).
                    var units = await UnitsAsync();
                    var root = v.ManagedRoots.FirstOrDefault(r => people.Any(p => p.Groups.Contains(gid) && p.UnitId is { } pu && Descendants(units, [r]).Contains(pu)));
                    if (root == Guid.Empty)
                    {
                        return Result<WorkTaskItemModel>.Fail(ConstantHelper.Message.WorkTaskOutOfScope);
                    }
                    unit = root;
                }
            }
            var now = clock.Now;
            var task = new WorkTask
            {
                Id = Guid.NewGuid(), SourceType = WorkTaskCode.Manual, SourceKey = sourceKey, SourceRoute = sourceRoute, Title = Trim(title, 500), Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                Severity = severity, AssigneeUserId = request.AssigneeUserId, AssigneeGroupId = request.AssigneeUserId == null ? request.AssigneeGroupId : null, AssignedByUserId = v.UserId,
                OrganizationUnitId = unit, DueAt = due, Status = WorkTaskCode.New, CorrelationId = currentActor.CorrelationId,
            };
            using var tran = await unitOfWork.OpenTransaction();
            try
            {
                task.TaskNo = await documentNumbers.NextAsync(DocumentKind.WorkTask, now);
                Db.WorkTask.Add(task);
                await Db.SaveChangesAsync(ConstantHelper.TypeSave.Insert);
                string by = people.FirstOrDefault(p => p.UserId == v.UserId)?.Name ?? string.Empty;
                await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
                {
                    Template = NotificationCatalog.WorkTaskAssigned, UserIds = [.. (await RecipientsAsync(task)).Where(x => x != v.UserId)],
                    Data = new { title = $"{task.TaskNo} · {task.Title}", detail = $"Hạn {due:HH:mm dd/MM} · giao bởi {by}" + (task.Description is { } d ? "\n" + Cut(d, 300) : string.Empty) },
                    IdempotencyKey = $"{NotificationCatalog.WorkTaskAssigned}:{task.Id:N}", CorrelationId = task.CorrelationId,
                });
                unitOfWork.CommitTransaction();
            }
            catch (Exception ex)
            {
                unitOfWork.RollbackTransaction();
                Log.Error(string.Concat("[", GetType().Name, "]", " Create: ", ex.ToString()));
                throw;
            }
            return Result<WorkTaskItemModel>.Success((await MapAsync([task], v))[0], ConstantHelper.Message.WorkTaskCreated);
        }

        private async Task<(WorkTask? Task, Viewer V, string? Error, int Code)> LoadAsync(Guid? id)
        {
            var v = await MeAsync();
            var t = id is { } x ? await Db.WorkTask.FirstOrDefaultAsync(w => w.Id == x && !w.IsDeleted) : null;
            if (t == null)
            {
                return (null, v, ConstantHelper.Message.WorkTaskNotFound, 400);
            }
            if (!CanSee(t, v))
            {
                return (null, v, ConstantHelper.Message.WorkTaskForbidden, CommonAccess.Forbidden);
            }
            return (t, v, null, 200);
        }

        private static Result<WorkTaskItemModel> Err(string message, int code) => new() { ResponseCode = code, ResponseMessage = message };

        public async Task<IResult<WorkTaskItemModel>> Accept(WorkTaskActionRequest request)
        {
            var (t, v, err, code) = await LoadAsync(request.Id);
            if (t == null)
            {
                return Err(err!, code);
            }
            if (!IsMine(t, v))
            {
                return Err(ConstantHelper.Message.WorkTaskNotAssignee, CommonAccess.Forbidden);
            }
            if (t.Status != WorkTaskCode.New)
            {
                return Err(ConstantHelper.Message.WorkTaskNotNew, 400);
            }
            t.Status = WorkTaskCode.Doing;
            t.AcceptedAt = clock.Now;
            // Nhận làm việc giao theo vai → việc thành của người nhận (người giao thấy ai đang làm, người khác trong vai không thấy nữa).
            t.AssigneeUserId ??= v.UserId;
            await Db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
            return Result<WorkTaskItemModel>.Success((await MapAsync([t], v))[0], ConstantHelper.Message.WorkTaskAccepted);
        }

        public async Task<IResult<WorkTaskItemModel>> Done(WorkTaskActionRequest request)
        {
            var (t, v, err, code) = await LoadAsync(request.Id);
            if (t == null)
            {
                return Err(err!, code);
            }
            if (!IsMine(t, v))
            {
                return Err(ConstantHelper.Message.WorkTaskNotAssignee, CommonAccess.Forbidden);
            }
            if (!WorkTaskCode.IsOpen(t.Status))
            {
                return Err(ConstantHelper.Message.WorkTaskClosed, 400);
            }
            string? note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            if (note == null && t.SourceType != WorkTaskCode.Agent)
            {
                return Err(ConstantHelper.Message.WorkTaskResultRequired, 400);
            }
            var now = clock.Now;
            t.Status = WorkTaskCode.Done;
            t.AcceptedAt ??= now;
            t.AssigneeUserId ??= v.UserId;
            t.DoneAt = now;
            t.DoneByUserId = v.UserId;
            t.ResultNote = note;
            await Db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
            return Result<WorkTaskItemModel>.Success((await MapAsync([t], v))[0], t.AssignedByUserId == null ? ConstantHelper.Message.WorkTaskDoneAgent : ConstantHelper.Message.WorkTaskDone);
        }

        public async Task<IResult<WorkTaskItemModel>> Cancel(WorkTaskActionRequest request)
        {
            var (t, v, err, code) = await LoadAsync(request.Id);
            if (t == null)
            {
                return Err(err!, code);
            }
            bool can = t.SourceType != WorkTaskCode.Agent && (t.AssignedByUserId == v.UserId || (v.CanAssign && InScope(t, v)));
            if (!can)
            {
                return Err(ConstantHelper.Message.WorkTaskNotAssigner, CommonAccess.Forbidden);
            }
            if (!WorkTaskCode.IsOpen(t.Status))
            {
                return Err(ConstantHelper.Message.WorkTaskClosed, 400);
            }
            string? note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            if (note == null)
            {
                return Err(ConstantHelper.Message.WorkTaskCancelReason, 400);
            }
            t.Status = WorkTaskCode.Cancelled;
            t.DoneAt = clock.Now;
            t.DoneByUserId = v.UserId;
            t.ResultNote = note;
            await Db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
            return Result<WorkTaskItemModel>.Success((await MapAsync([t], v))[0], ConstantHelper.Message.WorkTaskCancelled);
        }

        public async Task<IResult<WorkTaskItemModel>> Nudge(WorkTaskActionRequest request)
        {
            var (t, v, err, code) = await LoadAsync(request.Id);
            if (t == null)
            {
                return Err(err!, code);
            }
            if (t.AssignedByUserId != v.UserId)
            {
                return Err(ConstantHelper.Message.WorkTaskNotAssigner, CommonAccess.Forbidden);
            }
            if (!WorkTaskCode.IsOpen(t.Status))
            {
                return Err(ConstantHelper.Message.WorkTaskClosed, 400);
            }
            if ((await LastNudgesAsync([t.Id])).TryGetValue(t.Id, out var last))
            {
                return Err(string.Format(ConstantHelper.Message.WorkTaskNudgeTooSoon, last.ToString("HH:mm"), last.Add(NudgeGap).ToString("HH:mm")), 400);
            }
            var now = clock.Now;
            var to = (await RecipientsAsync(t)).Where(x => x != v.UserId).ToList();
            int sent = await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
            {
                Template = NotificationCatalog.WorkTaskNudge, UserIds = to,
                Data = new { title = $"{t.TaskNo} · {t.Title}", detail = t.DueAt is { } d ? (d < now ? $"Đã quá hạn {d:HH:mm dd/MM}" : $"Hạn {d:HH:mm dd/MM}") : null },
                IdempotencyKey = $"{NotificationCatalog.WorkTaskNudge}:{t.Id:N}:{now:yyyyMMddHHmm}", CorrelationId = NudgeCorrelation(t.Id),
            });
            cache.Set(NudgeCorrelation(t.Id), now, NudgeGap);
            var item = (await MapAsync([t], v))[0];
            item.LastNudgedAt = now;
            return Result<WorkTaskItemModel>.Success(item, sent > 0 ? ConstantHelper.Message.WorkTaskNudged : ConstantHelper.Message.WorkTaskNudgedNoBot);
        }

        private static string Cut(string s, int n) => s.Length <= n ? s : s[..n].TrimEnd() + "…";

        private static string Trim(string s, int n) => s.Length <= n ? s : s[..n];

        // ================================================================= chuông · Tin báo · khối ②

        /// <summary>Chuông (D-200 h): việc của tôi đang mở (quá hạn) + việc tôi giao đã quá hạn.</summary>
        public async Task<(int Mine, int MineOverdue, int SentOverdue)> CountAlertAsync(Guid userId)
        {
            var v = await ViewerAsync(userId);
            DateTime now = clock.Now;
            var mine = MineOf(OpenRows, v);
            return (await mine.CountAsync(), await mine.CountAsync(t => t.DueAt != null && t.DueAt < now),
                await OpenRows.CountAsync(t => t.AssignedByUserId == userId && t.DueAt != null && t.DueAt < now));
        }

        private IQueryable<WorkTask> NewsRows(Guid userId)
        {
            DateTime since = clock.Now.AddHours(-24);
            return Live.Where(t => t.AssignedByUserId == userId && t.AssigneeUserId != userId
                && ((t.Status == WorkTaskCode.Doing && t.AcceptedAt != null && t.AcceptedAt >= since) || (t.Status == WorkTaskCode.Done && t.DoneAt != null && t.DoneAt >= since)));
        }

        /// <summary>Tin báo người giao (D-200 h): việc tôi giao được nhận làm / báo xong trong 24 giờ.</summary>
        public async Task<List<MyTaskNewsModel>> NewsAsync(Guid userId)
        {
            var rows = await NewsRows(userId).OrderByDescending(t => t.DoneAt ?? t.AcceptedAt).Take(30).ToListAsync();
            var names = await NamesAsync(rows.SelectMany(t => new[] { t.AssigneeUserId, t.DoneByUserId }));
            return [.. rows.Select(t =>
            {
                bool done = t.Status == WorkTaskCode.Done;
                string who = (done ? t.DoneByUserId : t.AssigneeUserId) is { } w ? names.GetValueOrDefault(w) ?? string.Empty : string.Empty;
                return new MyTaskNewsModel
                {
                    Title = $"{t.TaskNo} {t.Title} – {(done ? "đã báo xong" : "đã nhận làm")}" + (who.Length > 0 ? " – " + who : string.Empty),
                    Detail = done && t.ResultNote is { } r ? "Kết quả: " + Cut(r, 160) : null, At = (done ? t.DoneAt : t.AcceptedAt) ?? t.CreatedDate, Tone = done ? "ok" : "info",
                    Link = "#/wf-task?id=" + t.Id,
                };
            })];
        }

        public async Task<int> CountNewsAsync(Guid userId) => await NewsRows(userId).CountAsync();

        /// <summary>Mã cảnh báo hôm nay đã thành việc Agent đang mở – khối ② không lặp (D-200 i).</summary>
        public async Task<HashSet<string>> OpenAlertCodesAsync()
        {
            string suffix = ":" + clock.Today.ToString("yyyyMMdd");
            var keys = await OpenRows.Where(t => t.SourceType == WorkTaskCode.Agent && t.SourceKey != null && t.SourceKey.StartsWith("ALERT:") && t.SourceKey.EndsWith(suffix))
                .Select(t => t.SourceKey!).ToListAsync();
            return [.. keys.Select(k => k.Split(':')).Where(p => p.Length >= 3).Select(p => p[1])];
        }

        // ================================================================= Agent (HOME-1.2)

        /// <summary>Id nhóm theo mã (UserGroup.Code) – map vai của Agent.</summary>
        public async Task<Dictionary<string, Guid>> GroupIdsByCodeAsync()
            => (await Db.UserGroup.AsNoTracking().Where(g => !g.IsDeleted && g.Code != null).Select(g => new { g.Code, g.Id }).ToListAsync())
                .GroupBy(g => g.Code!, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// HOME-1.2 (D-200 f): đồng bộ việc Agent theo khóa nguồn (thay sổ việc thư mục 98): việc mới → NEW; đã tự đóng mà nguồn lại có điều kiện → mở lại;
        /// đã báo xong → không mở lại; đang mở mà người xem kiểm được nguồn (<paramref name="canJudge"/>) và nguồn không còn → AUTO_CLOSED; việc của ngày đã qua → AUTO_CLOSED.
        /// Trả mọi việc Agent liên quan (khóa đang có + việc đang mở + việc đóng hôm nay).
        /// </summary>
        public async Task<List<WorkTask>> SyncAgentAsync(IReadOnlyCollection<WorkTaskAgentSeed> open, Func<string, bool> canJudge)
        {
            await AgentSync.WaitAsync();
            // Sinh số CV-… phải nằm trong transaction (DocumentNumberService giữ khóa tới khi ghi xong).
            using var tran = await unitOfWork.OpenTransaction();
            try
            {
                DateTime now = clock.Now, today = clock.Today;
                var keys = open.Select(o => o.Key).ToHashSet(StringComparer.Ordinal);
                var keyList = keys.ToList();
                var rows = await Db.WorkTask.Where(t => !t.IsDeleted && t.SourceType == WorkTaskCode.Agent && t.SourceKey != null
                    && (keyList.Contains(t.SourceKey) || t.Status == WorkTaskCode.New || t.Status == WorkTaskCode.Doing || (t.DoneAt != null && t.DoneAt >= today))).ToListAsync();
                var byKey = rows.GroupBy(t => t.SourceKey!, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CreatedDate).First(), StringComparer.Ordinal);
                var groups = await GroupIdsByCodeAsync();
                bool changed = false;
                foreach (var o in open)
                {
                    string title = Trim(o.Title, 500);
                    if (byKey.TryGetValue(o.Key, out var t))
                    {
                        if (t.Status == WorkTaskCode.AutoClosed)
                        {
                            t.Status = WorkTaskCode.New; t.DoneAt = null; t.DoneByUserId = null; t.ResultNote = null; changed = true;
                        }
                        if (WorkTaskCode.IsOpen(t.Status) && (t.Title != title || t.Severity != o.Severity))
                        {
                            t.Title = title; t.Severity = o.Severity; changed = true; // số trong tiêu đề đổi theo nguồn
                        }
                        continue;
                    }
                    var n = new WorkTask
                    {
                        Id = Guid.NewGuid(), TaskNo = await documentNumbers.NextAsync(DocumentKind.WorkTask, now), SourceType = WorkTaskCode.Agent, SourceKey = o.Key, SourceRoute = o.Route,
                        Title = title, Description = o.Detail, TodoText = o.Todo, Severity = o.Severity, CloseCondition = o.CloseWhen, DueAt = o.DueAt, Status = WorkTaskCode.New,
                        AssigneeGroupId = o.OwnerGroupCode != null && groups.TryGetValue(o.OwnerGroupCode, out var gid) ? gid : null, CorrelationId = o.Agent,
                    };
                    Db.WorkTask.Add(n);
                    byKey[o.Key] = n;
                    changed = true;
                }
                foreach (var t in byKey.Values.Where(t => WorkTaskCode.IsOpen(t.Status) && !keys.Contains(t.SourceKey!)))
                {
                    bool stale = KeyDate(t.SourceKey!) is { } d && d < today;
                    if (stale || canJudge(t.SourceKey!))
                    {
                        t.Status = WorkTaskCode.AutoClosed; t.DoneAt = now; t.ResultNote = stale ? "Việc của ngày đã qua – Agent tính lại theo ngày" : "Nguồn đã hết điều kiện"; changed = true;
                    }
                }
                if (changed)
                {
                    await Db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                }
                unitOfWork.CommitTransaction();
                return [.. byKey.Values];
            }
            catch (Exception ex)
            {
                unitOfWork.RollbackTransaction();
                Log.Error(string.Concat("[", GetType().Name, "]", " SyncAgentAsync: ", ex.ToString()));
                throw;
            }
            finally
            {
                AgentSync.Release();
            }
        }

        /// <summary>Ngày trong khóa ALERT:{mã}:{yyyyMMdd} / FLOW:{yyyyMMdd}:{NN}; khóa khác (NOTE / QA) → null.</summary>
        public static DateTime? KeyDate(string key)
        {
            string[] p = key.Split(':');
            string? s = p.Length >= 3 ? (p[0] == "ALERT" ? p[2] : p[0] == "FLOW" ? p[1] : null) : null;
            return s != null && DateTime.TryParseExact(s, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var d) ? d : null;
        }

        /// <summary>Việc Agent / QA_ASK (không phải cảnh báo, bước luồng) người xem thấy được – tab Giao việc của Trung tâm Agent.</summary>
        public async Task<List<(WorkTask Task, bool Mine)>> FollowTasksAsync(bool includeDone)
        {
            var v = await MeAsync();
            DateTime since = clock.Today.AddDays(-1);
            var q = Live.Where(t => (t.SourceType == WorkTaskCode.QaAsk || (t.SourceType == WorkTaskCode.Agent && t.SourceKey != null && t.SourceKey.StartsWith("NOTE:")))
                && (t.Status == WorkTaskCode.New || t.Status == WorkTaskCode.Doing || (includeDone && t.DoneAt != null && t.DoneAt >= since)));
            var rows = await q.OrderByDescending(t => t.CreatedDate).Take(200).ToListAsync();
            return [.. rows.Where(t => CanSee(t, v)).Select(t => (t, IsMine(t, v)))];
        }

        /// <summary>"Đã xử lý" ở Trung tâm Agent (Agent/CloseTask) → Done theo khóa nguồn / Id.</summary>
        public async Task<IResult<WorkTaskItemModel>> DoneByKey(string key, string? note)
        {
            var v = await MeAsync();
            var t = Guid.TryParse(key.StartsWith("WT:", StringComparison.Ordinal) ? key[3..] : string.Empty, out var id)
                ? await Db.WorkTask.FirstOrDefaultAsync(x => !x.IsDeleted && x.Id == id)
                : await Db.WorkTask.Where(x => !x.IsDeleted && x.SourceKey == key).OrderByDescending(x => x.CreatedDate).FirstOrDefaultAsync();
            if (t == null)
            {
                return Err(ConstantHelper.Message.WorkTaskNotFound, 404);
            }
            if (!WorkTaskCode.IsOpen(t.Status))
            {
                return Result<WorkTaskItemModel>.Success((await MapAsync([t], v))[0], t.Status == WorkTaskCode.AutoClosed ? ConstantHelper.Message.WorkTaskAutoClosedAlready : ConstantHelper.Message.WorkTaskDoneAlready);
            }
            var now = clock.Now;
            t.Status = WorkTaskCode.Done; t.AcceptedAt ??= now; t.DoneAt = now; t.DoneByUserId = v.UserId; t.ResultNote = note;
            await Db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
            return Result<WorkTaskItemModel>.Success((await MapAsync([t], v))[0], ConstantHelper.Message.WorkTaskDoneAgent);
        }

        /// <summary>"Giao xử lý" câu hỏi Trợ lý (D-153 c → D-200 f): WorkTask QA_ASK cho vai / người.</summary>
        public async Task<IResult<WorkTaskItemModel>> CreateQaAsk(string title, string? description, string? ownerGroupCode, Guid? assigneeUserId, DateTime? dueAt, string correlationId)
        {
            var v = await MeAsync();
            var groups = await GroupIdsByCodeAsync();
            Guid? gid = ownerGroupCode != null && groups.TryGetValue(ownerGroupCode, out var g) ? g : null;
            string qaKey = "QA:" + correlationId;
            var dup = await Db.WorkTask.AsNoTracking().Where(t => !t.IsDeleted && t.SourceKey == qaKey && (t.Status == WorkTaskCode.New || t.Status == WorkTaskCode.Doing)).Select(t => t.TaskNo).FirstOrDefaultAsync();
            if (dup != null)
            {
                return Result<WorkTaskItemModel>.Fail($"Câu hỏi này đã được giao xử lý ({dup}) và đang mở");
            }
            var task = new WorkTask
            {
                Id = Guid.NewGuid(), SourceType = WorkTaskCode.QaAsk, SourceKey = "QA:" + correlationId,
                SourceRoute = "#/ai-monitor", Title = Trim(title, 500), Description = description, Severity = WorkTaskCode.Normal, AssigneeUserId = assigneeUserId,
                AssigneeGroupId = assigneeUserId == null ? gid : null, AssignedByUserId = v.UserId, DueAt = dueAt, Status = WorkTaskCode.New, CorrelationId = Trim(correlationId, 100),
            };
            await InsertNumberedAsync(task);
            await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
            {
                Template = NotificationCatalog.WorkTaskAssigned, UserIds = [.. (await RecipientsAsync(task)).Where(x => x != v.UserId)],
                Data = new { title = $"{task.TaskNo} · {task.Title}", detail = "Giao xử lý câu hỏi Trợ lý" },
                IdempotencyKey = $"{NotificationCatalog.WorkTaskAssigned}:{task.Id:N}", CorrelationId = task.CorrelationId,
            });
            return Result<WorkTaskItemModel>.Success((await MapAsync([task], v))[0], ConstantHelper.Message.WorkTaskCreated);
        }

        /// <summary>Chuyển sổ việc: thêm 1 việc đã dựng sẵn (bỏ qua nếu khóa nguồn đã có). Trả true = đã thêm (dryRun: sẽ thêm).</summary>
        public async Task<bool> ImportAsync(WorkTask task, bool dryRun)
        {
            string key = task.SourceKey!;
            if (await Db.WorkTask.AsNoTracking().AnyAsync(t => !t.IsDeleted && t.SourceKey == key))
            {
                return false;
            }
            if (dryRun)
            {
                return true;
            }
            task.Id = Guid.NewGuid();
            await InsertNumberedAsync(task);
            return true;
        }

        /// <summary>Cấp số CV-… + thêm 1 việc trong transaction riêng (DocumentNumberService yêu cầu transaction đang mở).</summary>
        private async Task InsertNumberedAsync(WorkTask task)
        {
            using var tran = await unitOfWork.OpenTransaction();
            try
            {
                task.TaskNo = await documentNumbers.NextAsync(DocumentKind.WorkTask, clock.Now);
                Db.WorkTask.Add(task);
                await Db.SaveChangesAsync(ConstantHelper.TypeSave.Insert);
                unitOfWork.CommitTransaction();
            }
            catch
            {
                unitOfWork.RollbackTransaction();
                throw;
            }
        }
    }
}
