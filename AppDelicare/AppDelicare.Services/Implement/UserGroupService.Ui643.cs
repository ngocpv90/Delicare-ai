using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Model.Model
{
    /// <summary>UI-6.43 (D-124): danh sách "Nhóm quyền" theo khối (UserGroup/GetList).</summary>
    public class UserGroupListModel
    {
        public List<UserGroupItemModel> ListItem { get; set; } = [];
        public int Groups { get; set; }
        public int Blocks { get; set; }
        public int AccountsWithGroup { get; set; }
        public int AccountsNoGroup { get; set; }
        public int EmptyGroups { get; set; }
        public int ChangedLast7Days { get; set; }
        // ADM-GRP-1 (D-206): dải đầu màn.
        /// <summary>Số vai thực tế (D-202 a) đang có nhóm.</summary>
        public int Role20 { get; set; }
        /// <summary>Nhóm đang dùng (không khối LEGACY, không nhóm của agent).</summary>
        public int InUse { get; set; }
        public int DiffGroups { get; set; }
        /// <summary>Nhóm khối LEGACY (ngừng / vai soi agent).</summary>
        public int Retired { get; set; }
        public int RetiredAccounts { get; set; }
        public int AgentGroups { get; set; }
        /// <summary>Kiểu nhóm → nhãn (FE không tự đặt tên).</summary>
        public Dictionary<string, string> Kinds { get; set; } = AppDelicare.Services.Implement.PermissionKinds.Labels;
    }

    public class UserGroupItemModel
    {
        public Guid Id { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? GroupBlock { get; set; }
        public string? GroupBlockName { get; set; }
        public int Accounts { get; set; }
        public int Screens { get; set; }
        public int ApprovalTypes { get; set; }
        public DateTime? LastModified { get; set; }
        public string? LastModifiedBy { get; set; }
        // ADM-GRP-1 (D-206)
        /// <summary>FULL · HEAD · MIRROR · MANUAL · ADMIN · AGENT (suy ra – PermissionKinds).</summary>
        public string Kind { get; set; } = AppDelicare.Services.Implement.PermissionKinds.Manual;
        public bool HasStandard { get; set; }
        public bool IsRetired { get; set; }
        /// <summary>Nhóm cộng thêm: nhóm gốc dùng kèm.</summary>
        public Guid? BaseGroupId { get; set; }
        public string? BaseGroupCode { get; set; }
        public string? BaseGroupName { get; set; }
        /// <summary>Màn được thêm / sửa trở lên · màn chỉ xem (in / xuất).</summary>
        public int ScreensDo { get; set; }
        public int ScreensView { get; set; }
        /// <summary>Số ô (màn + loại duyệt) khác ma trận chuẩn.</summary>
        public int DiffCount { get; set; }
        /// <summary>Agent soi quyền Xem của nhóm (vai soi agent).</summary>
        public List<string> Agents { get; set; } = [];
    }

    public class UserGroupCopyRequest
    {
        /// <summary>Trống → nhóm trống quyền.</summary>
        public Guid? FromId { get; set; }
        public string? Name { get; set; }
        public string? Code { get; set; }
        public string? GroupBlock { get; set; }
        public string? Description { get; set; }
    }

    public class UserGroupDeleteRequest
    {
        public Guid Id { get; set; }
        /// <summary>Gõ lại mã nhóm để xác nhận.</summary>
        public string? ConfirmCode { get; set; }
    }

    public class UserGroupDeleteCheckModel
    {
        public bool CanDelete { get; set; }
        public int RoleRows { get; set; }
        public List<string> ListReason { get; set; } = [];
    }

    public class UserGroupUsersRequest
    {
        public Guid UserGroupId { get; set; }
        public List<Guid> UserIds { get; set; } = [];
    }

    public class UserGroupStatusRequest
    {
        public Guid Id { get; set; }
        /// <summary>ADM-GRP-1: Ngừng dùng khi còn tài khoản → chuyển tài khoản sang nhóm này.</summary>
        public Guid? ReceiverGroupId { get; set; }
        /// <summary>ADM-GRP-1: Dùng lại → khối mới (không LEGACY).</summary>
        public string? GroupBlock { get; set; }
    }

    /// <summary>UI-6.43: trang chi tiết nhóm – thông tin, tài khoản trong nhóm, lịch sử (đổi nhóm + đổi quyền).</summary>
    public class UserGroupDetailModel
    {
        public UserGroupItemModel Group { get; set; } = new();
        public bool CodeLocked { get; set; }
        public List<UserGroupMemberRow> ListUser { get; set; } = [];
        public List<UserGroupHistoryRow> ListHistory { get; set; } = [];
    }

    public class UserGroupMemberRow
    {
        public Guid Id { get; set; }
        public string? UserName { get; set; }
        public string? FullName { get; set; }
        public bool IsActive { get; set; }
        public int GroupCount { get; set; }
        /// <summary>ADM-GRP-1: tên các nhóm khác của tài khoản.</summary>
        public List<string> OtherGroups { get; set; } = [];
    }

    public class UserGroupHistoryRow
    {
        public DateTime? At { get; set; }
        public string? By { get; set; }
        public string? Action { get; set; }
        public string? Changes { get; set; }
    }
}

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// UI-6.43 (D-124): nhóm quyền có Mã (Code – luồng duyệt / bot / nhóm gợi ý tìm theo mã), tên tiếng Việt, mô tả, khối.
    /// Insert / Update: tên không trùng; mã G2 không trùng, khóa khi đã dùng (bước duyệt / cấu hình); khối theo danh mục UserGroupBlock.
    /// </summary>
    public partial class UserGroupService
    {
        public const string BlockList = "UserGroupBlock";
        private T Svc<T>() where T : notnull => _services.GetRequiredService<T>();

        private Dictionary<string, string> BlockLabels()
            => Svc<IOptions<ReferenceListsOptions>>().Value.Lists.TryGetValue(BlockList, out var l)
                ? l.Where(x => x.Code != null).GroupBy(x => x.Code!, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Label ?? g.Key, StringComparer.OrdinalIgnoreCase)
                : new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Mã đang được dùng ở bước duyệt hoặc cấu hình (nhóm gợi ý chức vụ, nhóm leo thang duyệt).</summary>
        private async Task<bool> CodeInUseAsync(string code)
        {
            var db = _unitOfWork.DbContext;
            if (await db.ApprovalStep.AsNoTracking().AnyAsync(s => !s.IsDeleted && s.ApproverRoleCode == code))
            {
                return true;
            }
            var rules = Svc<IOptions<BusinessRulesOptions>>().Value;
            bool inMap = rules.PositionDefaultGroups.Values.Any(v => (v ?? string.Empty).Split(',', ';').Select(x => x.Trim()).Contains(code, StringComparer.OrdinalIgnoreCase));
            var w = Svc<IOptionsMonitor<MessagingOptions>>().CurrentValue.Watch;
            IEnumerable<string> over = (w.ApprovalOverdueGroups.Count > 0 ? w.ApprovalOverdueGroups : WatchOptions.DefaultApprovalOverdueGroups)
                .Concat(w.ApprovalOverdueTopGroups.Count > 0 ? w.ApprovalOverdueTopGroups : WatchOptions.DefaultApprovalOverdueTopGroups);
            return inMap || over.Contains(code, StringComparer.OrdinalIgnoreCase);
        }

        private async Task<string?> RulesAsync(UserGroupRequest request, UserGroup? exist)
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return ConstantHelper.Message.GroupNameRequired;
            }
            request.Name = request.Name.Trim();
            // Mã trống: nhóm cũ giữ mã; nhóm mới có tên đúng mẫu mã (vd. FIN-IT) → dùng tên làm mã.
            string? raw = string.IsNullOrWhiteSpace(request.Code) ? exist?.Code ?? (exist == null ? request.Name : exist.Name) : request.Code;
            var (code, codeError) = CodeRules.NormalizeUserCode(raw);
            if (codeError != null)
            {
                return string.IsNullOrWhiteSpace(request.Code) ? ConstantHelper.Message.GroupCodeRequired : codeError;
            }
            request.Code = code;
            var db = _unitOfWork.DbContext;
            if (await db.UserGroup.AsNoTracking().AnyAsync(g => !g.IsDeleted && g.Id != request.Id && g.Code == code))
            {
                return string.Format(ConstantHelper.Message.GroupCodeExist, code);
            }
            if (exist?.Code is { } old && !string.Equals(old, code, StringComparison.OrdinalIgnoreCase) && await CodeInUseAsync(old))
            {
                return string.Format(ConstantHelper.Message.GroupCodeLocked, old);
            }
            var blocks = BlockLabels();
            if (!string.IsNullOrWhiteSpace(request.GroupBlock) && blocks.Count > 0 && !blocks.ContainsKey(request.GroupBlock.Trim()))
            {
                return string.Format(ConstantHelper.Message.GroupBlockInvalid, string.Join(", ", blocks.Values));
            }
            request.GroupBlock = string.IsNullOrWhiteSpace(request.GroupBlock) ? exist?.GroupBlock : request.GroupBlock.Trim().ToUpperInvariant();
            request.Description = request.Description == null ? exist?.Description : request.Description.Trim();
            return null;
        }

        public async Task<IResult<UserGroupListModel>> GetList(string? keyword, bool emptyOnly)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var groups = await db.UserGroup.AsNoTracking().Where(g => !g.IsDeleted).ToListAsync();
                var claims = await db.UserClaim.AsNoTracking().Where(c => !c.IsDeleted && c.UserGroupId != null && c.UserId != null)
                    .Join(db.User.AsNoTracking().Where(u => !u.IsDeleted), c => c.UserId, u => (Guid?)u.Id, (c, u) => new { c.UserGroupId, u.Id }).ToListAsync();
                // ADM-GRP-1: một truy vấn quyền (mọi cờ) cho mọi nhóm – tính màn làm / xem, loại duyệt và ô lệch chuẩn (mở ≤ 1 s).
                var roles = await (from r in db.UserRole.AsNoTracking()
                                   join om in db.ObjectMenu.AsNoTracking() on r.ObjectMenuId equals om.Id
                                   where !r.IsDeleted && r.AllowAccess && r.UserGroupId != null && !om.IsDeleted && om.IsActive && om.MetaLink != null && om.LevelShow == 2
                                   select new { r.UserGroupId, om.MetaLink, Role = r }).ToListAsync();
                var byGroup = roles.GroupBy(r => r.UserGroupId!.Value).ToDictionary(g => g.Key, g => g.GroupBy(x => x.MetaLink!, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(x => x.Key, x => PermissionKinds.Bits(x.First().Role), StringComparer.OrdinalIgnoreCase));
                var activeLinks = (await db.ObjectMenu.AsNoTracking().Where(o => !o.IsDeleted && o.IsActive && o.LevelShow == 2 && o.MetaLink != null).Select(o => o.MetaLink!).ToListAsync())
                    .Where(PermissionKinds.IsManaged).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var lastRole = (await db.UserRole.AsNoTracking().Where(r => !r.IsDeleted && r.UserGroupId != null).GroupBy(r => r.UserGroupId!.Value)
                    .Select(g => new { g.Key, At = g.Max(x => x.ModifiedDate ?? x.CreatedDate) }).ToListAsync()).ToDictionary(x => x.Key, x => x.At);
                var blocks = BlockLabels();
                DateTime since = Svc<IClock>().Now.AddDays(-7);
                var items = groups.Select(g =>
                {
                    DateTime? last = new[] { g.ModifiedDate ?? g.CreatedDate, lastRole.GetValueOrDefault(g.Id) }.Max();
                    var mine = byGroup.GetValueOrDefault(g.Id) ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    var screens = mine.Where(x => !PermissionKinds.IsApproval(x.Key) && !MenuTabs.IsTab(x.Key)).Select(x => PermissionKinds.ClassOf(x.Value, false)).ToList();
                    string? baseCode = PermissionKinds.BaseOf(g.Code);
                    var baseGroup = baseCode == null ? null : groups.FirstOrDefault(x => string.Equals(x.Code, baseCode, StringComparison.OrdinalIgnoreCase));
                    return new UserGroupItemModel
                    {
                        Id = g.Id, Code = g.Code, Name = g.Name, Description = g.Description, GroupBlock = g.GroupBlock,
                        GroupBlockName = g.GroupBlock != null && blocks.TryGetValue(g.GroupBlock, out var b) ? b : g.GroupBlock == null ? "Khác" : g.GroupBlock,
                        Accounts = claims.Where(c => c.UserGroupId == g.Id).Select(c => c.Id).Distinct().Count(),
                        Screens = screens.Count,
                        ScreensDo = screens.Count(s => s == UserRoleLevels.Edit || s == UserRoleLevels.Full),
                        ScreensView = screens.Count(s => s == UserRoleLevels.View || s == UserRoleLevels.ViewPrint),
                        ApprovalTypes = mine.Count(x => PermissionKinds.IsApproval(x.Key) && x.Value[2] == '1'), // D-31: duyệt = Truy cập + Sửa
                        LastModified = last,
                        Kind = PermissionKinds.Of(g.Code), HasStandard = PermissionKinds.HasStandard(g.Code),
                        IsRetired = string.Equals(g.GroupBlock, PermissionKinds.LegacyBlock, StringComparison.OrdinalIgnoreCase),
                        BaseGroupId = baseGroup?.Id, BaseGroupCode = baseCode, BaseGroupName = baseGroup?.Name ?? baseCode,
                        DiffCount = !PermissionKinds.HasStandard(g.Code) ? 0 : activeLinks.Count(l =>
                            PermissionKinds.ClassOf(mine.GetValueOrDefault(l) ?? "0000000", PermissionKinds.IsApproval(l)) != PermissionKinds.ClassOf(PermissionKinds.StdBits(g.Code, l)!, PermissionKinds.IsApproval(l))),
                        Agents = PermissionKinds.AgentsOf(g.Code),
                    };
                }).ToList();
                var users = await db.User.AsNoTracking().Where(u => !u.IsDeleted && u.IsActive).Select(u => u.Id).ToListAsync();
                var withGroup = claims.Select(c => c.Id).ToHashSet();
                bool InUse(UserGroupItemModel i) => !i.IsRetired && i.Kind != PermissionKinds.Agent;
                var role20 = PermissionStandard.Role20.ToHashSet(StringComparer.OrdinalIgnoreCase);
                var m = new UserGroupListModel
                {
                    Groups = items.Count, Blocks = items.Select(i => i.GroupBlock).Distinct().Count(), AccountsWithGroup = users.Count(withGroup.Contains), AccountsNoGroup = users.Count(u => !withGroup.Contains(u)),
                    EmptyGroups = items.Count(i => InUse(i) && i.Accounts == 0), ChangedLast7Days = items.Count(i => i.LastModified >= since),
                    Role20 = items.Count(i => InUse(i) && i.Code != null && role20.Contains(i.Code)), InUse = items.Count(InUse),
                    DiffGroups = items.Count(i => i.DiffCount > 0), Retired = items.Count(i => i.IsRetired), RetiredAccounts = items.Where(i => i.IsRetired).Sum(i => i.Accounts),
                    AgentGroups = items.Count(i => i.Kind == PermissionKinds.Agent),
                };
                IEnumerable<UserGroupItemModel> q = items;
                if (!string.IsNullOrWhiteSpace(keyword))
                {
                    string k = keyword.Trim();
                    q = q.Where(i => (i.Name ?? "").Contains(k, StringComparison.OrdinalIgnoreCase) || (i.Code ?? "").Contains(k, StringComparison.OrdinalIgnoreCase));
                }
                if (emptyOnly)
                {
                    q = q.Where(i => i.Accounts == 0);
                }
                string[] order = UserGroupBlocks.Order; // UI-6.55: SYSTEM, LEGACY cuối
                m.ListItem = [.. q.OrderBy(i => i.GroupBlock == null ? 99 : Array.IndexOf(order, i.GroupBlock) is var x && x >= 0 ? x : 50).ThenBy(i => i.Name)];
                return Result<UserGroupListModel>.Success(m, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetList: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<UserGroupDetailModel>> GetDetail(Guid id)
        {
            var list = await GetList(null, false);
            var item = list.Data?.ListItem.FirstOrDefault(x => x.Id == id);
            if (item == null)
            {
                return Result<UserGroupDetailModel>.Fail(ConstantHelper.Message.GroupNotFound);
            }
            var db = _unitOfWork.DbContext;
            var members = await (from c in db.UserClaim.AsNoTracking()
                                 join u in db.User.AsNoTracking() on c.UserId equals u.Id
                                 join p in db.Person.AsNoTracking() on u.PersonId equals p.Id into pj
                                 from p in pj.DefaultIfEmpty()
                                 where !c.IsDeleted && c.UserGroupId == id && !u.IsDeleted
                                 select new UserGroupMemberRow { Id = u.Id, UserName = u.UserName, FullName = p != null ? p.FullName : null, IsActive = u.IsActive }).Distinct().ToListAsync();
            var mids = members.Select(m => m.Id).ToList();
            var others = await (from c in db.UserClaim.AsNoTracking()
                                join g in db.UserGroup.AsNoTracking() on c.UserGroupId equals g.Id
                                where !c.IsDeleted && !g.IsDeleted && c.UserId != null && mids.Contains(c.UserId.Value)
                                select new { UserId = c.UserId!.Value, g.Id, g.Name }).ToListAsync();
            members.ForEach(m =>
            {
                var mine = others.Where(o => o.UserId == m.Id).ToList();
                m.GroupCount = Math.Max(1, mine.Select(o => o.Id).Distinct().Count());
                m.OtherGroups = [.. mine.Where(o => o.Id != id).Select(o => o.Name ?? string.Empty).Distinct().OrderBy(n => n)];
            });
            // ADM-UG-PERF: truy vấn con EXISTS thay danh sách ~200 mã UserRole (OPENJSON) – trước mất ~30 giây trên AuditChange lớn, giao diện hết giờ chờ.
            var hist = await db.AuditChange.AsNoTracking()
                .Where(a => !a.IsDeleted && a.IdChange != null && (a.IdChange == id || db.UserRole.Any(r => r.UserGroupId == id && r.Id == a.IdChange)))
                .OrderByDescending(a => a.CreatedDate).Take(100).ToListAsync();
            var byIds = hist.Where(h => h.CreatedBy != null).Select(h => h.CreatedBy!.Value).Distinct().ToList();
            var names = await db.User.AsNoTracking().Where(u => byIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.UserName);
            return Result<UserGroupDetailModel>.Success(new UserGroupDetailModel
            {
                Group = item,
                CodeLocked = item.Code != null && await CodeInUseAsync(item.Code),
                ListUser = [.. members.OrderBy(m => m.UserName)],
                ListHistory = [.. hist.Select(h => new UserGroupHistoryRow
                {
                    At = h.CreatedDate, By = h.CreatedBy != null && names.TryGetValue(h.CreatedBy.Value, out var n) ? n : null,
                    Action = h.Action switch
                    {
                        "RoleSaveMany" => "Đổi quyền",
                        ResetAction => "Đặt lại theo ma trận chuẩn",
                        CopyAction => "Sao chép quyền",
                        RetireAction => "Ngừng dùng",
                        ReactivateAction => "Dùng lại",
                        _ => h.EntityName == nameof(UserRole) ? "Đổi quyền (ma trận cũ)" : h.Action == "Added" ? "Tạo nhóm" : "Sửa nhóm",
                    },
                    Changes = h.Changes,
                })],
            }, ConstantHelper.Message.GetAllSuccessfully);
        }

        public async Task<IResult<AccountBulkResultModel>> AddUsers(UserGroupUsersRequest request)
        {
            var db = _unitOfWork.DbContext;
            var group = await db.UserGroup.AsNoTracking().FirstOrDefaultAsync(g => g.Id == request.UserGroupId && !g.IsDeleted);
            if (group == null)
            {
                return Result<AccountBulkResultModel>.Fail(ConstantHelper.Message.GroupNotFound);
            }
            // ADM-GRP-1 (D-206 / D-202): nhóm ngừng (LEGACY) và nhóm của agent không nhận tài khoản; nhóm cộng thêm chỉ nhận người đang ở nhóm gốc.
            string kind = PermissionKinds.Of(group.Code);
            if (string.Equals(group.GroupBlock, PermissionKinds.LegacyBlock, StringComparison.OrdinalIgnoreCase) || kind == PermissionKinds.Agent)
            {
                return Result<AccountBulkResultModel>.Fail(ConstantHelper.Message.GroupNoAccounts);
            }
            Guid? baseId = PermissionKinds.BaseOf(group.Code) is { } bc
                ? await db.UserGroup.AsNoTracking().Where(g => !g.IsDeleted && g.Code == bc).Select(g => (Guid?)g.Id).FirstOrDefaultAsync() : null;
            var r = new AccountBulkResultModel();
            foreach (var uid in request.UserIds.Distinct())
            {
                if (await db.UserClaim.AnyAsync(c => !c.IsDeleted && c.UserId == uid && c.UserGroupId == request.UserGroupId))
                {
                    continue;
                }
                if (baseId != null && !await db.UserClaim.AnyAsync(c => !c.IsDeleted && c.UserId == uid && c.UserGroupId == baseId))
                {
                    string name = await db.User.Where(u => u.Id == uid).Select(u => u.UserName).FirstOrDefaultAsync() ?? string.Empty;
                    r.ListSkipped.Add(string.Format(ConstantHelper.Message.GroupHeadNeedsBase, name, PermissionKinds.BaseOf(group.Code)));
                    continue;
                }
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = uid, UserGroupId = request.UserGroupId, CreatedDate = Svc<IClock>().Now, CreatedBy = Svc<ICurrentActor>().Actor?.UserId });
                r.Done++;
            }
            await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
            request.UserIds.ForEach(u => Svc<IPermissionService>().Invalidate(u));
            return Result<AccountBulkResultModel>.Success(r, r.ListSkipped.Count == 0 ? string.Format(ConstantHelper.Message.GroupUsersAdded, r.Done)
                : string.Concat(string.Format(ConstantHelper.Message.GroupUsersAdded, r.Done), ". ", string.Join("; ", r.ListSkipped)));
        }

        public async Task<IResult<AccountBulkResultModel>> RemoveUsers(UserGroupUsersRequest request)
        {
            var db = _unitOfWork.DbContext;
            var r = new AccountBulkResultModel();
            foreach (var uid in request.UserIds.Distinct())
            {
                var mine = await db.UserClaim.Where(c => !c.IsDeleted && c.UserId == uid).ToListAsync();
                var row = mine.FirstOrDefault(c => c.UserGroupId == request.UserGroupId);
                if (row == null)
                {
                    continue;
                }
                if (mine.Count <= 1)
                {
                    string name = await db.User.Where(u => u.Id == uid).Select(u => u.UserName).FirstOrDefaultAsync() ?? string.Empty;
                    r.ListSkipped.Add(string.Format(ConstantHelper.Message.AccountBulkNoGroupLeft, name));
                    continue;
                }
                row.IsDeleted = true;
                r.Done++;
            }
            await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
            request.UserIds.ForEach(u => Svc<IPermissionService>().Invalidate(u));
            return Result<AccountBulkResultModel>.Success(r, string.Format(ConstantHelper.Message.GroupUsersRemoved, r.Done, r.ListSkipped.Count));
        }

    }
}
