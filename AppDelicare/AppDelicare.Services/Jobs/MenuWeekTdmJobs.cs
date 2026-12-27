using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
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
    // TDM-4 (D-224 g, i, n – anh chốt 2026-12-25): nhắc lập / duyệt thực đơn tuần. Dùng hạ tầng job + thông báo sẵn có;
    // khóa chống trùng (IdempotencyKey) theo ngày / tuần → chạy lại cùng ngày không nhắc lần 2. Kiểm Thứ Tư = MenuWeekReminderJob (đã có).

    /// <summary>18:00 – bữa ngày mai có suất mà chưa có món (thực đơn của dòng đơn không có món ngày đó) → người lập thực đơn + COO.</summary>
    public sealed class MenuNoDishReminderJob(IUnitOfWork unitOfWork, IOrderService orders, INotificationService notifications) : IScheduledJob
    {
        public string Code => "MenuNoDishReminder";
        public string Name => "Nhắc bữa chưa có món";
        public string Description => "18:00 – bữa ngày mai có suất mà chưa có món → người lập thực đơn + COO (thông báo web).";
        public string DefaultAt => "18:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            DateTime day = now.Date.AddDays(1);
            var model = (await orders.GetDay(new OrderDayRequest { MealDate = day })).Data;
            var lines = (model?.ListCustomer ?? [])
                .SelectMany(c => c.ListRow.Where(r => r.ListAttention.Any(a => a.Code == "NO_DISH"))
                    .Select(r => $"• {c.CustomerName}{(string.IsNullOrWhiteSpace(r.LocationName) ? string.Empty : " – " + r.LocationName)}: {r.ListAttention.First(a => a.Code == "NO_DISH").Label}"))
                .ToList();
            if (lines.Count == 0)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, day, "Không có bữa chưa có món");
            }
            var db = unitOfWork.DbContext;
            var users = new HashSet<Guid>(await RecipientResolver.UsersWithMenuOnlyAsync(db, "#/menu-menu", true));
            users.UnionWith(await RecipientResolver.UsersInGroupsAsync(db, ["COO"]));
            int sent = await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
            {
                Template = NotificationCatalog.MenuMissing, UserIds = [.. users],
                Data = new { title = $"🔴 {lines.Count} điểm giao có bữa chưa có món ngày {day:dd/MM}", detail = "Bổ sung món ở Thực đơn tuần (Bổ sung món – COO duyệt) trước giờ chốt 20:00 để kịp mua.", lines = lines.Take(30).ToList() },
                IdempotencyKey = $"MENU_NO_DISH:{day:yyyyMMdd}",
            });
            return new JobOutcome(JobRunStatus.Succeeded, sent, day, $"{lines.Count} điểm giao có bữa chưa có món ngày {day:dd/MM} – {sent} tin");
        }
    }

    /// <summary>
    /// Thứ Sáu 09:00 (<c>BusinessRules:Menu:ApproverRemindTime</c>) – thực đơn chung tuần sau còn Chờ duyệt → COO (nhóm <c>Menu:ApproverGroups</c>);
    /// còn Nháp / chưa có → người lập thực đơn. Từ 15:00 (<c>Menu:BackupApproveTime</c>) chạy <see cref="MenuBackupApproveJob"/>.
    /// </summary>
    public sealed class MenuApproverReminderJob(IUnitOfWork unitOfWork, INotificationService notifications, IOptions<BusinessRulesOptions> rules) : IScheduledJob
    {
        public string Code => "MenuApproverReminder";
        public string Name => "Nhắc COO duyệt thực đơn tuần sau";
        public string Description => "Thứ Sáu 09:00 – thực đơn chung tuần sau còn Chờ duyệt → COO; còn Nháp → người lập thực đơn (thông báo web).";
        public string DefaultAt => "09:00";

        public Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
            => WeekPlanRules.On(rules.Value)
                // KHT-2 (D-228 i): bật Kế hoạch tuần → nhắc bước 1 từ 09:00 thứ Tư, Năm, Sáu đúng người đang giữ (thay nhắc thứ Sáu của D-224).
                ? MenuApproveNotify.RunWeekPlanAsync(unitOfWork, notifications, now, rules.Value.WeekPlan, cancellationToken)
                : MenuApproveNotify.RunAsync(unitOfWork, notifications, now, rules.Value.Menu.ApproverRemindTime, rules.Value.Menu.ApproverGroups, backup: false, cancellationToken);
    }

    /// <summary>Thứ Sáu 15:00 (<c>Menu:BackupApproveTime</c>) – thực đơn chung tuần sau vẫn Chờ duyệt → CEO (<c>Menu:BackupApproverGroups</c>) được duyệt thay.</summary>
    public sealed class MenuBackupApproveJob(IUnitOfWork unitOfWork, INotificationService notifications, IOptions<BusinessRulesOptions> rules) : IScheduledJob
    {
        public string Code => "MenuBackupApprove";
        public string Name => "Mở quyền CEO duyệt thực đơn tuần sau";
        public string Description => "Thứ Sáu 15:00 – thực đơn chung tuần sau vẫn Chờ duyệt → CEO duyệt thay (thông báo web).";
        public string DefaultAt => "15:00";

        public Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
            => WeekPlanRules.On(rules.Value)
                // KHT-2 (D-228 c, o): bật Kế hoạch tuần → không còn CEO duyệt thay 15:00 (Tổng giám đốc là cấp 2; nhóm duyệt thay theo WeekPlan:CeoDelegateGroups).
                ? Task.FromResult(new JobOutcome(JobRunStatus.Succeeded, 0, now.Date, "Kế hoạch tuần đang bật – Tổng giám đốc duyệt cấp 2, không mở duyệt thay 15:00"))
                : MenuApproveNotify.RunAsync(unitOfWork, notifications, now, rules.Value.Menu.BackupApproveTime, rules.Value.Menu.BackupApproverGroups, backup: true, cancellationToken);
    }

    internal static class MenuApproveNotify
    {
        /// <summary>
        /// KHT-2 (D-228 i): mốc nhắc <c>WeekPlan:MenuRemindTimes</c> (mặc định thứ Tư / Năm / Sáu 09:00 tuần trước) – thực đơn chung tuần sau chưa công bố →
        /// đúng người đang giữ: chưa lập / Nháp / bị trả lại → người lập thực đơn; chờ cấp 1 → người duyệt COO; chờ cấp 2 → người duyệt Tổng giám đốc. Không tự công bố.
        /// </summary>
        public static async Task<JobOutcome> RunWeekPlanAsync(IUnitOfWork unitOfWork, INotificationService notifications, DateTime now, WeekPlanOptions opt, CancellationToken ct)
        {
            DateTime monday = WeekRules.NextMonday(now.Date);
            if (!opt.MenuRemindTimes.Select(t => MenuService.WeekMoment(monday, t)).Any(at => at != null && at.Value.Date == now.Date && now >= at.Value))
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, now.Date, "Không phải ngày nhắc thực đơn tuần");
            }
            var db = unitOfWork.DbContext;
            var menu = await WeekPlanRules.CommonMenuAsync(db, monday);
            if (WeekPlanRules.Published(menu) || menu?.Status == MenuStatus.Approved)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, monday, "Thực đơn tuần sau đã công bố");
            }
            string state = MenuService.WeekStateOf(menu);
            var open = menu == null ? null : await WeekPlanRules.OpenRequestAsync(db, WeekPlanRules.MenuBusinessType, menu.Id);
            int step = open?.CurrentStepNo ?? 1;
            List<Guid> users = state == MenuService.StateSubmitted
                ? await RecipientResolver.UsersWithApproveAsync(db, open == null || step <= 1 ? opt.MenuLevel1Screen : opt.MenuLevel2Screen)
                : [.. await RecipientResolver.UsersWithMenuOnlyAsync(db, "#/menu-menu", true)];
            string week = $"{monday:dd/MM} – {monday.AddDays(6):dd/MM}";
            // KHT-FIX-1.3 (D-228 u): cùng hạn bước 1 với Kế hoạch tuần / Việc của tôi – "hạn T4 dd/MM" (hết ngày Thứ Tư), quá thì ghi rõ.
            DateTime due = WeekPlanRules.MenuDueAt(monday);
            string dueText = $"Hạn T4 {due:dd/MM}" + (now > due ? " – đã quá hạn" : "") + ". ";
            string title = state == MenuService.StateSubmitted
                ? $"🔴 Thực đơn tuần {week} đang chờ {(open != null && step >= 2 ? "Tổng giám đốc" : "COO")} duyệt"
                : $"🔴 Thực đơn tuần {week} {(menu == null ? "chưa lập" : state == MenuService.StateReturned ? "bị trả lại – chưa trình lại" : "còn Nháp – chưa trình duyệt")}";
            int sent = await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
            {
                Template = NotificationCatalog.MenuMissing, UserIds = [.. users],
                Data = new
                {
                    title,
                    detail = dueText + (state == MenuService.StateSubmitted ? "Mở Kế hoạch tuần › tuần sau › bước 1 để duyệt (người lập không tự duyệt)."
                        : "Mở Kế hoạch tuần › tuần sau › bước 1, lập xong thì trình duyệt. Chưa công bố thì chưa gửi khách được."),
                    lines = new List<string>(), link = $"#/{WeekPlanRules.ScreenId}?week={monday:yyyy-MM-dd}&step=1",
                },
                IdempotencyKey = $"WEEK_PLAN_MENU_REMIND:{monday:yyyyMMdd}:{now:yyyyMMdd}",
            });
            return new JobOutcome(JobRunStatus.Succeeded, sent, monday, $"{title} – {sent} tin");
        }

        public static async Task<JobOutcome> RunAsync(IUnitOfWork unitOfWork, INotificationService notifications, DateTime now, string? moment, IEnumerable<string>? groups, bool backup, CancellationToken ct)
        {
            DateTime monday = WeekRules.NextMonday(now.Date);
            DateTime? at = MenuService.WeekMoment(monday, moment);
            if (at == null || now.Date != at.Value.Date)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, now.Date, "Không phải ngày nhắc");
            }
            var db = unitOfWork.DbContext;
            var menu = await db.Menu.AsNoTracking().Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common && m.EffectiveFrom == monday)
                .OrderByDescending(m => m.CreatedDate).FirstOrDefaultAsync(ct);
            string state = MenuService.WeekStateOf(menu);
            if (state is MenuService.StatePublished or MenuService.StateApproved or MenuService.StateExpired)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, monday, "Thực đơn tuần sau đã duyệt");
            }
            bool pending = state == MenuService.StateSubmitted;
            if (backup && !pending)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, monday, "Không có thực đơn chờ duyệt");
            }
            var users = pending
                ? await RecipientResolver.UsersInGroupsAsync(db, [.. groups ?? []])
                : [.. await RecipientResolver.UsersWithMenuOnlyAsync(db, "#/menu-menu", true)];
            string week = $"{monday:dd/MM} – {monday.AddDays(6):dd/MM}";
            string title = pending
                ? backup ? $"🔴 Thực đơn tuần {week} vẫn chờ duyệt – CEO được duyệt thay từ {at:HH:mm}" : $"🔴 Thực đơn tuần {week} đang chờ COO duyệt"
                : $"🔴 Thực đơn tuần {week} {(menu == null ? "chưa lập" : state == MenuService.StateReturned ? "bị trả lại – chưa gửi duyệt lại" : "còn Nháp – chưa gửi duyệt")}";
            int sent = await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
            {
                Template = NotificationCatalog.MenuMissing, UserIds = [.. users],
                Data = new { title, detail = pending ? "Mở Thực đơn tuần › tuần sau › Duyệt & công bố (người lập không tự duyệt)." : "Lập và gửi duyệt thực đơn tuần sau để COO công bố trước 15:00 thứ Sáu.", lines = new List<string>() },
                IdempotencyKey = $"MENU_APPROVE_{(backup ? "CEO" : "COO")}:{monday:yyyyMMdd}",
            });
            return new JobOutcome(JobRunStatus.Succeeded, sent, monday, $"{title} – {sent} tin");
        }
    }
}
