using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement.Messaging
{
    /// <summary>Một người nhận đã liên kết bot: định danh + kênh (bot) sẽ gửi.</summary>
    public sealed record ResolvedRecipient(Guid IdentityId, Guid ChannelId, string BotCode, string ExternalUserId, Guid? UserId, Guid? EmployeeId);

    /// <summary>BOT-OFF-2 (D-208 e): một người nhận trên kênh WEB – tài khoản (nếu có) + nhân viên (nếu biết). Khóa = UserId, nhân viên chưa có tài khoản = EmployeeId.</summary>
    public sealed record WebRecipient(Guid? UserId, Guid? EmployeeId)
    {
        public Guid Key => UserId ?? EmployeeId!.Value;
    }

    /// <summary>
    /// BOT-1.1 (D-62): tìm người nhận cho outbox. Mỗi người (UserId hoặc EmployeeId) → định danh <c>Active</c> trên bot đích; người không có bot đích
    /// → bot Telegram khác người đó đang có (BOT_TELEGRAM §0 "người không có bot đích → bot người đó có"); không có bot nào → bỏ qua (không lỗi).
    /// Người nhận theo quyền (UserGroup × ObjectMenu) dùng <see cref="UsersWithMenuAsync"/>; theo ca / nhóm chat làm ở BOT-1.7 / 2.1.
    /// </summary>
    public static class RecipientResolver
    {
        /// <summary>Bot đang hoạt động: BotCode → IntegrationChannelId (BotConfiguration.BotStatus + IntegrationChannel.ChannelStatus = Active).</summary>
        public static async Task<Dictionary<string, Guid>> ActiveBotsAsync(DatabaseContext db, CancellationToken ct = default, params string[] providers)
        {
            // AI-19: mặc định chỉ bot Telegram (nhân viên) như cũ; kênh khách Zalo phải xin rõ (providers).
            string[] allowed = providers.Length == 0 ? [MessagingCode.ProviderTelegram] : providers;
            var rows = await (from b in db.BotConfiguration.AsNoTracking()
                              join c in db.IntegrationChannel.AsNoTracking() on b.IntegrationChannelId equals c.Id
                              where !b.IsDeleted && !c.IsDeleted && b.BotStatus == MessagingCode.StatusActive && c.ChannelStatus == MessagingCode.StatusActive
                                    && allowed.Contains(c.ProviderCode!)
                              select new { b.BotCode, c.Id })
                             .ToListAsync(ct);
            return rows.GroupBy(r => r.BotCode, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
        }

        public static async Task<List<ResolvedRecipient>> ResolveAsync(DatabaseContext db, string botCode, IReadOnlyCollection<Guid> userIds,
            IReadOnlyCollection<Guid> employeeIds, CancellationToken ct = default)
        {
            var bots = await ActiveBotsAsync(db, ct);
            if (bots.Count == 0 || (userIds.Count == 0 && employeeIds.Count == 0))
            {
                return [];
            }
            var channelIds = bots.Values.ToList();
            var botOfChannel = bots.ToDictionary(kv => kv.Value, kv => kv.Key);
            var identities = await db.UserExternalIdentity.AsNoTracking()
                .Where(i => !i.IsDeleted && (i.IdentityStatus == MessagingCode.Identity.Active || i.IdentityStatus == MessagingCode.Identity.PendingCode) && channelIds.Contains(i.IntegrationChannelId)
                            && ((i.UserId != null && userIds.Contains(i.UserId.Value)) || (i.EmployeeId != null && employeeIds.Contains(i.EmployeeId.Value))))
                .ToListAsync(ct);
            // Gom theo người: ưu tiên khóa UserId (người có tài khoản web), không có thì EmployeeId.
            var result = new List<ResolvedRecipient>();
            foreach (var person in identities.GroupBy(PersonKey))
            {
                var preferred = person.Where(i => botOfChannel[i.IntegrationChannelId].Equals(botCode, StringComparison.OrdinalIgnoreCase)).ToList();
                // Fallback: bot nhà (VH) trước, rồi bot khác.
                var chosen = preferred.Count > 0 ? preferred
                    : person.OrderBy(i => botOfChannel[i.IntegrationChannelId] == MessagingCode.BotVanHanh ? 0 : 1).Take(1).ToList();
                result.AddRange(chosen.Select(i => new ResolvedRecipient(i.Id, i.IntegrationChannelId, botOfChannel[i.IntegrationChannelId], i.ExternalUserId, i.UserId, i.EmployeeId)));
            }
            return result;
        }

        /// <summary>BOT-OFF-2: Id kênh WEB đang hoạt động (IntegrationChannel ChannelCode = WEB); null = chưa chạy seed / đã tắt → không ghi dòng WEB.</summary>
        public static Task<Guid?> WebChannelAsync(DatabaseContext db, CancellationToken ct = default)
            => db.IntegrationChannel.AsNoTracking()
                .Where(c => !c.IsDeleted && c.ChannelCode == MessagingCode.ChannelWeb && c.ProviderCode == MessagingCode.ProviderWeb && c.ChannelStatus == MessagingCode.StatusActive)
                .Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct);

        /// <summary>
        /// BOT-OFF-2 (D-208 e): người nhận kênh WEB – KHÔNG cần liên kết bot. Tài khoản đang mở (không xóa, IsActive) giữ theo UserId;
        /// nhân viên có tài khoản nội bộ (Employee.PersonId = User.PersonId) gộp về tài khoản đó, chưa có tài khoản → theo EmployeeId. Mỗi người 1 dòng.
        /// </summary>
        public static async Task<List<WebRecipient>> WebRecipientsAsync(DatabaseContext db, IReadOnlyCollection<Guid> userIds, IReadOnlyCollection<Guid> employeeIds,
            CancellationToken ct = default)
        {
            var result = new Dictionary<Guid, WebRecipient>();
            if (userIds.Count > 0)
            {
                var ids = userIds.ToList();
                var users = await (from u in db.User.AsNoTracking()
                                   where ids.Contains(u.Id) && !u.IsDeleted && u.IsActive
                                   select new
                                   {
                                       u.Id,
                                       EmployeeId = u.PersonId == null ? (Guid?)null
                                           : db.Employee.Where(e => e.PersonId == u.PersonId && !e.IsDeleted).Select(e => (Guid?)e.Id).FirstOrDefault(),
                                   }).ToListAsync(ct);
                foreach (var u in users)
                {
                    result[u.Id] = new WebRecipient(u.Id, u.EmployeeId);
                }
            }
            if (employeeIds.Count > 0)
            {
                var ids = employeeIds.ToList();
                var employees = await (from e in db.Employee.AsNoTracking()
                                       where ids.Contains(e.Id) && !e.IsDeleted
                                       select new
                                       {
                                           e.Id,
                                           UserId = e.PersonId == null ? (Guid?)null
                                               : db.User.Where(u => u.PersonId == e.PersonId && !u.IsDeleted && u.IsActive && (u.AccountType == null || u.AccountType == Identity.PersonLink.Internal))
                                                   .Select(u => (Guid?)u.Id).FirstOrDefault(),
                                       }).ToListAsync(ct);
                foreach (var e in employees)
                {
                    var r = new WebRecipient(e.UserId, e.Id);
                    if (!result.ContainsKey(r.Key))
                    {
                        result[r.Key] = r;
                    }
                }
            }
            return [.. result.Values];
        }

        private static string PersonKey(UserExternalIdentity i) => i.UserId != null ? "U:" + i.UserId : "E:" + i.EmployeeId;

        /// <summary>Tài khoản đang hoạt động có quyền vào (AllowAccess) menu <paramref name="metaLink"/> qua nhóm quyền (UserClaim → UserRole), kèm admin.</summary>
        public static async Task<List<Guid>> UsersWithMenuAsync(DatabaseContext db, string metaLink, CancellationToken ct = default)
        {
            var byGroup = from uc in db.UserClaim.AsNoTracking()
                          join g in db.UserGroup.AsNoTracking() on uc.UserGroupId equals g.Id
                          join r in db.UserRole.AsNoTracking() on g.Id equals r.UserGroupId
                          join m in db.ObjectMenu.AsNoTracking() on r.ObjectMenuId equals m.Id
                          join u in db.User.AsNoTracking() on uc.UserId equals u.Id
                          where !uc.IsDeleted && !g.IsDeleted && !r.IsDeleted && !m.IsDeleted && m.IsActive && r.AllowAccess && m.MetaLink == metaLink
                                && !u.IsDeleted && u.IsActive
                          select u.Id;
            var admins = db.User.AsNoTracking().Where(u => !u.IsDeleted && u.IsActive && u.IsAdmin).Select(u => u.Id);
            return await byGroup.Union(admins).Distinct().ToListAsync(ct);
        }

        /// <summary>
        /// BOT-1.7: người có quyền VÀO menu theo nhóm quyền – KHÔNG kèm admin (tin vận hành tới đúng người làm việc đó; admin không bị ngập).
        /// Dùng cho thông báo theo phòng / liên phòng (BOT_TELEGRAM §5.1 – người nhận theo quyền ObjectMenu).
        /// </summary>
        public static async Task<List<Guid>> UsersWithMenuOnlyAsync(DatabaseContext db, string metaLink, bool requireAdd = false, CancellationToken ct = default)
            => await (from uc in db.UserClaim.AsNoTracking()
                      join g in db.UserGroup.AsNoTracking() on uc.UserGroupId equals g.Id
                      join r in db.UserRole.AsNoTracking() on g.Id equals r.UserGroupId
                      join m in db.ObjectMenu.AsNoTracking() on r.ObjectMenuId equals m.Id
                      join u in db.User.AsNoTracking() on uc.UserId equals u.Id
                      where !uc.IsDeleted && !g.IsDeleted && !r.IsDeleted && !m.IsDeleted && m.IsActive && r.AllowAccess && (!requireAdd || r.AllowAdd) && m.MetaLink == metaLink
                            && !u.IsDeleted && u.IsActive
                      select u.Id).Distinct().ToListAsync(ct);

        /// <summary>BOT-2.2 / 2.3: tài khoản đang hoạt động thuộc các nhóm quyền theo TÊN (bậc leo thang – vd. "COO").</summary>
        public static async Task<List<Guid>> UsersInGroupsAsync(DatabaseContext db, IReadOnlyCollection<string> groups, CancellationToken ct = default)
        {
            if (groups.Count == 0)
            {
                return [];
            }
            var names = groups.ToList();
            return await (from uc in db.UserClaim.AsNoTracking()
                          join ug in db.UserGroup.AsNoTracking() on uc.UserGroupId equals ug.Id
                          join u in db.User.AsNoTracking() on uc.UserId equals u.Id
                          where !uc.IsDeleted && !ug.IsDeleted && (names.Contains(ug.Code!) || (ug.Code == null && names.Contains(ug.Name!))) && !u.IsDeleted && u.IsActive /* UI-6.43: theo mã nhóm */
                          select u.Id).Distinct().ToListAsync(ct);
        }

        /// <summary>
        /// BOT-1.7: người DUYỆT được bước có mục quyền <paramref name="screenId"/> – nhóm quyền có Vào + Sửa trên mục "#/wf-inbox?type=&lt;màn&gt;"
        /// (như PermissionService Approve, D-31). Không kèm admin (BOT_TELEGRAM §3.3 – chỉ người đúng là người duyệt).
        /// </summary>
        public static async Task<List<Guid>> UsersWithApproveAsync(DatabaseContext db, string screenId, CancellationToken ct = default)
        {
            string link = AppDelicare.Services.Interface.IPermissionService.ApproveMenuPrefix + AppDelicare.Services.Interface.IPermissionService.ApproveScreenOf(screenId); // UI-6.46: mục duyệt đã gộp
            return await (from uc in db.UserClaim.AsNoTracking()
                          join g in db.UserGroup.AsNoTracking() on uc.UserGroupId equals g.Id
                          join r in db.UserRole.AsNoTracking() on g.Id equals r.UserGroupId
                          join m in db.ObjectMenu.AsNoTracking() on r.ObjectMenuId equals m.Id
                          join u in db.User.AsNoTracking() on uc.UserId equals u.Id
                          where !uc.IsDeleted && !g.IsDeleted && !r.IsDeleted && !m.IsDeleted && m.IsActive && r.AllowAccess && r.AllowEdit && m.MetaLink == link
                                && !u.IsDeleted && u.IsActive
                          select u.Id).Distinct().ToListAsync(ct);
        }
    }
}
