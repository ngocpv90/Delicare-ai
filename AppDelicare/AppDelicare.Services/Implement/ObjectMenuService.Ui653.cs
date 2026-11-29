using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// UI-6.53 (D-144): màn Cấu hình menu dạng cây – lưu mọi thay đổi (chuyển nhóm, thứ tự, tên, tên ngắn, biểu tượng, bật / tắt) MỘT lần trong một giao dịch,
    /// nhóm quyền đang xem từng mục, lịch sử đổi menu từ AuditChange. Không thêm bảng / cột, không đổi MetaLink.
    /// </summary>
    public partial class ObjectMenuService
    {
        private static readonly Regex IconPattern = new("^[a-z0-9-]{1,50}$", RegexOptions.Compiled);
        private const string GroupLinkPrefix = "#/group/";

        public async Task<IResult<int>> SaveBatch(List<ObjectMenuBatchItem> request)
        {
            if (request == null || request.Count == 0)
            {
                return Result<int>.Fail(ConstantHelper.Message.MenuBatchEmpty, 0);
            }
            if (request.Select(x => x.Id).Distinct().Count() != request.Count)
            {
                return Result<int>.Fail(ConstantHelper.Message.MenuBatchDuplicate, 0);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var all = _unitOfWork.ObjectMenuRepository.GetAll().Where(x => !x.IsDeleted).ToList();
                var byId = all.ToDictionary(x => x.Id);
                string? error = Validate(request, byId);
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<int>.Fail(error, 0);
                }
                int changed = 0;
                foreach (var r in request)
                {
                    var m = byId[r.Id];
                    string name = r.Name!.Trim();
                    string? shortName = Blank(r.ShortName), icon = Blank(r.IconName);
                    int level = r.ParentId == null ? 1 : 2;
                    if (m.ParentId == r.ParentId && m.OrderShow == r.OrderShow && m.LevelShow == level && m.Name == name
                        && m.ShortName == shortName && m.IconName == icon && m.IsActive == r.IsActive)
                    {
                        continue;
                    }
                    m.ParentId = r.ParentId;
                    m.LevelShow = level;
                    m.OrderShow = r.OrderShow;
                    m.Name = name;
                    m.ShortName = shortName;
                    m.IconName = icon;
                    m.IsActive = r.IsActive;
                    _unitOfWork.ObjectMenuRepository.Update(m);
                    changed++;
                }
                if (changed > 0)
                {
                    // Một lần SaveChanges = một lệnh ghi trong giao dịch: lỗi giữa chừng → không lưu mục nào. AuditChange ghi tự động (trường cũ → mới).
                    await _unitOfWork.ObjectMenuRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                }
                _unitOfWork.CommitTransaction();
                if (changed > 0)
                {
                    _permissionService.InvalidateAll(); // menu đổi → quyền / menu theo MetaLink đổi (CLAUDE.md §4.3)
                }
                return Result<int>.Success(changed, string.Format(ConstantHelper.Message.MenuBatchSaved, changed));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveBatch: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>Kiểm toàn bộ lần lưu trên trạng thái SAU khi áp (menu 2 cấp: nhóm không có cha, mục cấp 2 chỉ nằm dưới mục cấp 1, mục có con không có cha).</summary>
        private static string? Validate(List<ObjectMenuBatchItem> request, Dictionary<Guid, ObjectMenu> byId)
        {
            var missing = request.Select(r => r.Id).Concat(request.Where(r => r.ParentId != null).Select(r => r.ParentId!.Value))
                .Where(id => !byId.ContainsKey(id)).Distinct().ToList();
            if (missing.Count != 0)
            {
                return string.Format(ConstantHelper.Message.MenuNotFound, string.Join(ConstantHelper.CommaSpace, missing));
            }
            var parentAfter = byId.ToDictionary(x => x.Key, x => x.Value.ParentId);
            foreach (var r in request)
            {
                parentAfter[r.Id] = r.ParentId;
            }
            foreach (var r in request)
            {
                var m = byId[r.Id];
                string label = m.Name ?? m.MetaLink ?? r.Id.ToString();
                if (string.IsNullOrWhiteSpace(r.Name))
                {
                    return string.Format(ConstantHelper.Message.MenuNameRequired, m.MetaLink ?? label);
                }
                if (!string.IsNullOrWhiteSpace(r.IconName) && !IconPattern.IsMatch(r.IconName.Trim()))
                {
                    return string.Format(ConstantHelper.Message.MenuIconInvalid, r.IconName.Trim());
                }
                if (r.ParentId is not Guid pid)
                {
                    continue;
                }
                if (pid == r.Id)
                {
                    return ConstantHelper.Message.MenuParentNotFound;
                }
                if ((m.MetaLink ?? string.Empty).StartsWith(GroupLinkPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    return string.Format(ConstantHelper.Message.MenuGroupNoParent, label);
                }
                if (parentAfter[pid] != null)
                {
                    return ConstantHelper.Message.MenuMaxTwoLevels;
                }
                if (parentAfter.Any(kv => kv.Value == r.Id))
                {
                    return ConstantHelper.Message.MenuHasChildren;
                }
            }
            return null;
        }

        private static string? Blank(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

        /// <summary>UI-6.53.2: nhóm quyền đang Xem từng mục (UserRole.AllowAccess, nhóm chưa ngừng). Nhóm menu = hợp các nhóm xem được mục của nó.</summary>
        private async Task FillViewGroupsAsync(List<ObjectMenuTreeModel> menus)
        {
            var db = _unitOfWork.DbContext;
            var rows = await (from r in db.UserRole.AsNoTracking()
                              join g in db.UserGroup.AsNoTracking() on r.UserGroupId equals g.Id
                              where r.AllowAccess && !r.IsDeleted && !g.IsDeleted && r.ObjectMenuId != null
                              select new { MenuId = r.ObjectMenuId!.Value, GroupId = g.Id, g.Name })
                             .ToListAsync();
            var by = rows.GroupBy(x => x.MenuId).ToDictionary(x => x.Key, x => x.Select(y => new ObjectMenuGroupRef { Id = y.GroupId, Name = y.Name }).ToList());
            static List<ObjectMenuGroupRef> Distinct(IEnumerable<ObjectMenuGroupRef> list)
                => list.GroupBy(x => x.Id).Select(x => x.First()).OrderBy(x => x.Name, StringComparer.CurrentCulture).ToList();
            foreach (var m in menus)
            {
                var own = by.TryGetValue(m.Id, out var l) ? l : [];
                m.ViewGroups = m.ParentId == null
                    ? Distinct(own.Concat(m.Children.SelectMany(c => by.TryGetValue(c.Id, out var cl) ? cl : [])))
                    : Distinct(own);
            }
        }

        // ---------- UI-6.53.4: lịch sử thay đổi menu ----------
        private static readonly HashSet<string> HistoryFields = new(StringComparer.Ordinal) { "Name", "ShortName", "ParentId", "OrderShow", "IconName", "IsActive", "MetaLink", "IsDeleted" };
        // DatabaseContext: "- Prop: From 'a' to 'b' <br />" (sửa) · "- Prop: 'a' <br />" (thêm); script DB: "- Prop: 'a' → 'b' <br />".
        private static readonly Regex ChangeLine = new(@"^- (?<f>\w+): (?:From )?'(?<o>.*?)' (?:to|→) '(?<n>.*)'\s*(?:<br />)?\s*$", RegexOptions.Compiled);
        private static readonly Regex AddLine = new(@"^- (?<f>\w+): '(?<n>.*)'\s*(?:<br />)?\s*$", RegexOptions.Compiled);
        public const int HistoryMaxRows = 500;

        public async Task<IResult<List<ObjectMenuHistoryModel>>> GetHistory(DateTime? fromDate, DateTime? toDate)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime to = (toDate ?? DateTime.Now).Date.AddDays(1);
                DateTime from = (fromDate ?? to.AddDays(-31)).Date;
                var audits = await db.AuditChange.AsNoTracking()
                    .Where(a => a.EntityName == nameof(ObjectMenu) && !a.IsDeleted && a.CreatedDate >= from && a.CreatedDate < to && a.IdChange != null)
                    .OrderByDescending(a => a.CreatedDate).Take(HistoryMaxRows)
                    .Select(a => new { a.Id, MenuId = a.IdChange!.Value, a.Action, a.Changes, a.CreatedDate, a.CreatedBy })
                    .ToListAsync();
                var parsed = audits.Select(a => new { a, changes = Parse(a.Changes, a.Action) }).Where(x => x.changes.Count != 0).ToList();
                var menuIds = parsed.Select(x => x.a.MenuId)
                    .Concat(parsed.SelectMany(x => x.changes.Where(c => c.Field == "ParentId").SelectMany(c => new[] { c.Old, c.New })).Select(v => Guid.TryParse(v, out var g) ? g : Guid.Empty))
                    .Where(g => g != Guid.Empty).Distinct().ToList();
                var menus = await db.ObjectMenu.AsNoTracking().Where(m => menuIds.Contains(m.Id)).Select(m => new { m.Id, m.Name, m.MetaLink }).ToDictionaryAsync(m => m.Id);
                var userIds = parsed.Where(x => x.a.CreatedBy != null).Select(x => x.a.CreatedBy!.Value).Distinct().ToList();
                var users = await (from u in db.User.AsNoTracking()
                                   join p in db.Person.AsNoTracking() on u.PersonId equals p.Id into pj
                                   from p in pj.DefaultIfEmpty()
                                   where userIds.Contains(u.Id)
                                   select new { u.Id, u.UserName, FullName = p != null ? p.FullName : null }).ToListAsync();
                var userById = users.GroupBy(u => u.Id).ToDictionary(g => g.Key, g => g.First());
                string? MenuName(string? v) => Guid.TryParse(v, out var g) && menus.TryGetValue(g, out var m) ? m.Name : v;
                var list = parsed.Select(x =>
                {
                    menus.TryGetValue(x.a.MenuId, out var m);
                    var u = x.a.CreatedBy is Guid by && userById.TryGetValue(by, out var uu) ? uu : null;
                    foreach (var c in x.changes.Where(c => c.Field == "ParentId"))
                    {
                        c.Old = MenuName(c.Old);
                        c.New = MenuName(c.New);
                    }
                    return new ObjectMenuHistoryModel
                    {
                        Id = x.a.Id, At = x.a.CreatedDate, UserName = u?.UserName, FullName = u?.FullName, MenuId = x.a.MenuId,
                        MenuName = m?.Name, MetaLink = m?.MetaLink, Action = x.a.Action, Changes = x.changes,
                    };
                }).ToList();
                return Result<List<ObjectMenuHistoryModel>>.Success(list, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetHistory: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Tách cột Changes thành danh sách trường cũ → mới (bỏ dòng người thao tác và trường kỹ thuật).</summary>
        public static List<ObjectMenuHistoryChange> Parse(string? changes, string? action)
        {
            var result = new List<ObjectMenuHistoryChange>();
            if (string.IsNullOrWhiteSpace(changes))
            {
                return result;
            }
            bool added = string.Equals(action, "Added", StringComparison.OrdinalIgnoreCase);
            foreach (string raw in changes.Split('\n'))
            {
                string line = raw.Trim();
                var m = ChangeLine.Match(line);
                if (m.Success && HistoryFields.Contains(m.Groups["f"].Value))
                {
                    result.Add(new ObjectMenuHistoryChange { Field = m.Groups["f"].Value, Old = Empty(m.Groups["o"].Value), New = Empty(m.Groups["n"].Value) });
                    continue;
                }
                var a = added ? AddLine.Match(line) : Match.Empty;
                if (a.Success && HistoryFields.Contains(a.Groups["f"].Value))
                {
                    result.Add(new ObjectMenuHistoryChange { Field = a.Groups["f"].Value, New = Empty(a.Groups["n"].Value) });
                }
            }
            return result;
        }

        private static string? Empty(string v) => string.IsNullOrWhiteSpace(v) ? null : v;
    }
}
