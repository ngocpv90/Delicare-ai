using AppDelicare.Data.Interface;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AppDelicare.Services.Jobs
{
    // DKT-1.1 (D-169 k, anh chốt 2026-12-08): chỉ còn job tạo gợi ý hằng đêm (thay vòng dự báo tuần UI-6.5). Người nhận tin (khi cần): NV KD phụ trách khách + Trưởng KD (SAL-HEAD).

    internal static class ForecastJobRules
    {
        public static bool IsDay(DateTime today, int weekday) => (int)today.DayOfWeek == weekday % 7;

        /// <summary>NV KD phụ trách các khách có dòng trong tuần + nhóm SAL-HEAD.</summary>
        public static async Task<List<Guid>> RecipientsAsync(IUnitOfWork unitOfWork, IEnumerable<Guid> customerIds)
        {
            var db = unitOfWork.DbContext;
            var ids = customerIds.Distinct().ToList();
            var users = new HashSet<Guid>(await db.Customer.AsNoTracking().Where(c => ids.Contains(c.Id) && c.UserAssignId != null).Select(c => c.UserAssignId!.Value).ToListAsync());
            users.UnionWith(await RecipientResolver.UsersInGroupsAsync(db, ["SAL-HEAD"]));
            return [.. users];
        }

        public static Task<int> SendAsync(INotificationService notifications, List<Guid> users, string text, string key)
            => users.Count == 0 ? Task.FromResult(0) : BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
            {
                Template = NotificationCatalog.ManualText, UserIds = users, BotCode = MessagingCode.BotDieuHanh, Data = new { text }, IdempotencyKey = key,
            });
    }

    /// <summary>
    /// DKT-1.1 (D-169 a, c, k): 22:00 hằng đêm – lưu số gợi ý (số đơn cùng thứ tuần gần nhất) thành bản Đã công bố cho ForecastSuggestAheadDays (14) ngày tới.
    /// Ô đã có gợi ý / đã có đơn giữ nguyên. Bỏ 3 job cũ (báo Thứ 5, nhắc Thứ 6 12:00, tự công bố Thứ 6 16:00).
    /// </summary>
    public sealed class ForecastAutoSuggestJob(IForecastService forecasts, IOptions<BusinessRulesOptions> rules) : IScheduledJob
    {
        public string Code => "ForecastAutoSuggest";
        public string Name => "Tự tạo số gợi ý đăng ký suất";
        public string Description => "22:00 hằng đêm – số gợi ý = số đơn cùng thứ tuần gần nhất, lưu cho 14 ngày tới; ô đã có gợi ý / đã có đơn giữ nguyên; khách mới không gợi ý.";
        public string DefaultAt => "22:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            DateTime today = now.Date;
            if (!rules.Value.ForecastAutoSuggest)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, today, "Đã tắt (BusinessRules:ForecastAutoSuggest)");
            }
            DateTime from = today.AddDays(1), to = today.AddDays(Math.Max(1, rules.Value.ForecastSuggestAheadDays));
            var r = await forecasts.SuggestAhead(from, to);
            var d = r.Data;
            return new JobOutcome(JobRunStatus.Succeeded, d?.Created ?? 0, from,
                d == null ? r.ResponseMessage ?? "Không có khách có hợp đồng hiệu lực"
                : $"{from:dd/MM} – {to:dd/MM}: tạo {d.Created} ô gợi ý, giữ {d.Unchanged} ô đã có, bỏ qua {d.SkippedEdited} ô đã có đơn, {d.NewCustomers} khách mới chưa có số");
        }
    }
}
