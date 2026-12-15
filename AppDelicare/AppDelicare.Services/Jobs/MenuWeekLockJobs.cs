using AppDelicare.Data.Interface;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AppDelicare.Services.Jobs
{
    /// <summary>
    /// SCB-3.3b (D-162 h): 09:00 ngày trước ngày khóa (Thứ 5) và ngày khóa (Thứ 6) – thực đơn tuần sau còn Nháp / chưa có → nhắc người làm thực đơn + COO:
    /// "Thực đơn tuần sau khóa lúc 17:00 Thứ 6 – sau đó đổi món phải qua Đề xuất đổi món". Tắt <c>Menu:WeeklyLockEnabled</c> → bỏ qua.
    /// </summary>
    public sealed class MenuWeekLockReminderJob(IUnitOfWork unitOfWork, INotificationService notifications, IOptions<BusinessRulesOptions> rules) : IScheduledJob
    {
        public string Code => "MenuWeekLockReminder";
        public string Name => "Nhắc hạn khóa thực đơn tuần sau";
        public string Description => "Ngày trước ngày khóa và ngày khóa thực đơn (mặc định Thứ 5, Thứ 6) – thực đơn tuần sau còn Nháp hoặc chưa có → nhắc người làm thực đơn + COO; tắt khóa thực đơn → bỏ qua.";
        public string DefaultAt => "09:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            var r = rules.Value;
            DateTime today = now.Date, monday = MenuWeekLock.MondayOf(today).AddDays(7);
            if (!MenuWeekLock.Enabled(r) || MenuWeekLock.LockAtOf(r, monday) is not { } lockAt)
            {
                return new JobOutcome(JobRunStatus.Skipped, 0, monday, "Khóa thực đơn tuần đang tắt");
            }
            if (today != lockAt.Date && today != lockAt.Date.AddDays(-1))
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, monday, "Không phải ngày nhắc khóa thực đơn");
            }
            if (now >= lockAt)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, monday, "Đã qua giờ khóa thực đơn");
            }
            var db = unitOfWork.DbContext;
            DateTime sunday = monday.AddDays(6);
            var menus = await db.Menu.AsNoTracking().Where(m => !m.IsDeleted && m.EffectiveFrom != null && m.EffectiveFrom >= monday && m.EffectiveFrom <= sunday)
                .Select(m => new { m.Code, m.Status }).ToListAsync(cancellationToken);
            var drafts = menus.Where(m => m.Status == MenuStatus.Draft).Select(m => m.Code ?? string.Empty).ToList();
            if (menus.Count > 0 && drafts.Count == 0)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, monday, "Thực đơn tuần sau đã gửi duyệt / công bố");
            }
            var users = new HashSet<Guid>(await RecipientResolver.UsersWithMenuOnlyAsync(db, "#/menu-menu", true));
            users.UnionWith(await RecipientResolver.UsersInGroupsAsync(db, ["COO"]));
            string when = lockAt.ToString("HH:mm dd/MM", System.Globalization.CultureInfo.InvariantCulture);
            int sent = await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
            {
                Template = NotificationCatalog.MenuMissing, UserIds = [.. users],
                Data = new
                {
                    title = $"⏰ Thực đơn tuần {monday:dd/MM} – {sunday:dd/MM} khóa lúc {when}",
                    detail = menus.Count == 0 ? "Chưa có thực đơn tuần sau – lập và gửi duyệt trước giờ khóa; sau giờ khóa đổi món phải qua Đề xuất đổi món (có duyệt)."
                        : "Còn thực đơn Nháp – hoàn tất và gửi duyệt trước giờ khóa; sau giờ khóa đổi món phải qua Đề xuất đổi món (có duyệt). Đơn mua tuần lập từ thực đơn đã khóa.",
                    lines = drafts.Take(10).Select(c => "📝 " + c).ToList(),
                },
                IdempotencyKey = $"MENU_WEEK_LOCK:{monday:yyyyMMdd}:{today:yyyyMMdd}",
            });
            return new JobOutcome(JobRunStatus.Succeeded, sent, monday, $"Nhắc khóa thực đơn tuần {monday:dd/MM} ({when}) – {sent} tin");
        }
    }
}
