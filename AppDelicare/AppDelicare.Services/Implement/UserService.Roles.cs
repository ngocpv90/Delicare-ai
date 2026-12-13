using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Serilog;
using System.Text.Json;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// ROLE-MULTI-1 (D-163 k, l): kiêm nhiệm nhiều vai trò – vai trò chính (<c>User.PrimaryGroupId</c>, GAP-ROLE-01) quyết định trang đầu;
    /// cặp vai trò xung đột (<c>BusinessRules:Roles:ConflictPairs</c>, theo <c>UserGroup.Code</c>) → gán vẫn được nhưng bắt ghi lý do (AuditChange).
    /// </summary>
    public partial class UserService
    {
        /// <summary>Thứ tự trang đầu theo quyền của vai trò chính (khớp APP.home của giao diện).</summary>
        public static readonly string[] HomeScreens = ["dash-exec", "qc-review", "hr-my"]; // VCT-1 (D-194 gói 5): Bảng điều hành (vai được Xuất) · QA-1.5 (D-190): Hậu kiểm QA (vai Sửa được) · còn lại Việc của tôi

        private static readonly JsonSerializerOptions ReadableJson = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        private BusinessRulesOptions Rules => _services.GetRequiredService<IOptions<BusinessRulesOptions>>().Value;

        private static List<Guid> ParseGroupIds(string? list)
            => (list ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => Guid.TryParse(x, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty).Distinct().ToList();

        /// <summary>Các cặp xung đột có trong tập nhóm – nhãn "Tên nhóm A + Tên nhóm B".</summary>
        public async Task<List<string>> RoleConflictsOfAsync(IReadOnlyCollection<Guid> groupIds)
        {
            var pairs = (Rules.Roles?.ConflictPairs ?? []).Select(p => p.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                .Where(p => p.Length == 2).ToList();
            if (pairs.Count == 0 || groupIds.Count < 2)
            {
                return [];
            }
            var groups = await _unitOfWork.DbContext.UserGroup.AsNoTracking().Where(g => groupIds.Contains(g.Id) && !g.IsDeleted && g.Code != null)
                .Select(g => new { g.Code, g.Name }).ToListAsync();
            var byCode = groups.GroupBy(g => g.Code!, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Name ?? g.Key, StringComparer.OrdinalIgnoreCase);
            return pairs.Where(p => byCode.ContainsKey(p[0]) && byCode.ContainsKey(p[1])).Select(p => byCode[p[0]] + " + " + byCode[p[1]]).Distinct().ToList();
        }

        /// <summary>
        /// Gán nhóm tạo cặp xung đột MỚI (chưa có trước đó) → chưa có lý do thì trả lỗi (giao diện hỏi lý do rồi gửi lại); có lý do → ghi AuditChange "RoleConflict".
        /// Trả chuỗi lỗi hoặc rỗng. Gọi trong transaction của nơi gọi.
        /// </summary>
        private async Task<string> GuardRoleConflictAsync(Guid userId, IReadOnlyCollection<Guid> oldGroups, IReadOnlyCollection<Guid> newGroups, string? reason)
        {
            var added = (await RoleConflictsOfAsync(newGroups)).Except(await RoleConflictsOfAsync(oldGroups)).ToList();
            if (added.Count == 0)
            {
                return string.Empty;
            }
            reason = reason?.Trim();
            if (string.IsNullOrEmpty(reason) || reason.Length < 3)
            {
                return string.Format(ConstantHelper.Message.RoleConflictNeedReason, string.Join("; ", added));
            }
            _unitOfWork.DbContext.AuditChange.Add(new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = userId, EntityName = nameof(User), Action = "RoleConflict",
                Changes = JsonSerializer.Serialize(new { Conflicts = added, Reason = reason }, ReadableJson),
                CreatedBy = _currentActor.Actor?.UserId, CreatedDate = _clock.Now,
            });
            await _unitOfWork.DbContext.SaveChangesAsync();
            Log.Information("ROLE_CONFLICT {UserId} {Conflicts} – {Reason}", userId, string.Join("; ", added), reason);
            return string.Empty;
        }

        /// <summary>Vai trò chính hợp lệ = thuộc tập nhóm của tài khoản; không thì null (null = nhóm đầu tiên).</summary>
        private static Guid? ResolvePrimary(Guid? wanted, Guid? current, IReadOnlyCollection<Guid> groups)
            => wanted is { } w && groups.Contains(w) ? w : current is { } c && groups.Contains(c) ? c : null;

        /// <summary>Danh sách tài khoản đang có cặp vai trò xung đột (bộ lọc "Có cặp xung đột" ở màn Tài khoản).</summary>
        public async Task<IResults<UserRoleConflictModel>> GetRoleConflicts()
        {
            try
            {
                var claims = await _unitOfWork.DbContext.UserClaim.AsNoTracking().Where(c => !c.IsDeleted && c.UserId != null && c.UserGroupId != null)
                    .Select(c => new { UserId = c.UserId!.Value, UserGroupId = c.UserGroupId!.Value }).ToListAsync();
                var list = new List<UserRoleConflictModel>();
                foreach (var g in claims.GroupBy(c => c.UserId).Where(g => g.Count() > 1))
                {
                    var conflicts = await RoleConflictsOfAsync(g.Select(x => x.UserGroupId).ToList());
                    if (conflicts.Count > 0)
                    {
                        list.Add(new UserRoleConflictModel { UserId = g.Key, ListConflict = conflicts });
                    }
                }
                return new Results<UserRoleConflictModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = list.Count };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetRoleConflicts: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// Vai trò chính + trang đầu: trang đầu = màn đầu tiên trong <see cref="HomeScreens"/> mà RIÊNG vai trò chính được xem (kiêm nhiệm không đổi trang đầu).
        /// Quản trị viên / không có nhóm → null (giao diện dùng thứ tự mặc định).
        /// </summary>
        public async Task<(Guid? PrimaryGroupId, string? PrimaryGroupName, string? HomeScreen)> HomeOfAsync(Guid userId)
        {
            var db = _unitOfWork.DbContext;
            var user = await db.User.AsNoTracking().Where(u => u.Id == userId).Select(u => new { u.IsAdmin, u.PrimaryGroupId }).FirstOrDefaultAsync();
            if (user == null)
            {
                return (null, null, null);
            }
            var groups = await db.UserClaim.AsNoTracking().Where(c => c.UserId == userId && !c.IsDeleted && c.UserGroupId != null).OrderBy(c => c.CreatedDate).Select(c => c.UserGroupId!.Value).ToListAsync();
            Guid? primary = ResolvePrimary(user.PrimaryGroupId, null, groups) ?? (groups.Count > 0 ? groups[0] : null);
            if (primary == null)
            {
                return (null, null, null);
            }
            string? name = await db.UserGroup.AsNoTracking().Where(g => g.Id == primary).Select(g => g.Name).FirstOrDefaultAsync();
            if (user.IsAdmin)
            {
                return (primary, name, null);
            }
            // VCT-1 (D-194 gói 5 – G-UX-1): trang đầu = Việc của tôi cho mọi vai nghiệp vụ (cả người một vai); chỉ vai được XUẤT Bảng điều hành
            // (Ban điều hành – CEO / COO / CEO-PMO theo ma trận quyền, không theo tên nhóm – D-31) vào Bảng điều hành. Thay KHO-5.5 (Việc kho hôm nay là
            // trang đầu người làm kho): việc kho đã nằm trong Việc của tôi (nguồn Kho).
            bool exec = await (from r in db.UserRole.AsNoTracking()
                               join m in db.ObjectMenu.AsNoTracking() on r.ObjectMenuId equals m.Id
                               where r.UserGroupId == primary && r.AllowAccess && r.AllowExport && !r.IsDeleted && !m.IsDeleted && m.MetaLink == "#/" + HomeScreens[0]
                               select r.Id).AnyAsync();
            if (exec)
            {
                return (primary, name, HomeScreens[0]);
            }
            // QA-1.5 (D-190): vai chính hậu kiểm được (Sửa Hậu kiểm QA) → trang đầu Hậu kiểm QA.
            bool reviewer = await (from r in db.UserRole.AsNoTracking()
                                   join m in db.ObjectMenu.AsNoTracking() on r.ObjectMenuId equals m.Id
                                   where r.UserGroupId == primary && r.AllowAccess && r.AllowEdit && !r.IsDeleted && !m.IsDeleted && m.MetaLink == "#/" + HomeScreens[1]
                                   select r.Id).AnyAsync();
            return (primary, name, reviewer ? HomeScreens[1] : "hr-my");
        }
    }
}
