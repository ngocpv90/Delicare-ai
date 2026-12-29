using AppDelicare.Data.Share;
using AppDelicare.Data.Interface;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.Extensions.Options;

namespace AppDelicare.Services.Jobs
{
    /// <summary>
    /// UI-6.9 (D-87 b): ngày <c>BusinessRules:BillingMonthNoticeDay</c> (1) hằng tháng 08:00 – bot Điều hành báo Kế toán (FIN-ACC) + Trưởng KD:
    /// "Bảng kê tháng MM/YYYY: X/Y khách sẵn sàng, Z khách còn N đơn chờ đối soát".
    /// </summary>
    public sealed class BillingMonthReadyJob(IBillingStatementService billing, IUnitOfWork unitOfWork, INotificationService notifications, IOptions<BusinessRulesOptions> rules) : IScheduledJob
    {
        public string Code => "BillingMonthReady";
        public string Name => "Báo bảng kê tháng trước";
        public string Description => "08:00 ngày 1 hằng tháng – báo Kế toán + Trưởng KD số khách có bảng kê tháng trước sẵn sàng / còn đơn chờ đối soát.";
        public string DefaultAt => "08:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            DateTime today = now.Date;
            if (today.Day != Math.Clamp(rules.Value.BillingMonthNoticeDay, 1, 28))
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, today, "Không phải ngày báo");
            }
            DateTime month = today.AddMonths(-1);
            var m = (await billing.GetMonthOverview(new BillingMonthRequest { Month = month })).Data;
            if (m == null)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, month, "Không tính được bảng kê");
            }
            string text = $"🧾 Bảng kê tháng {month:MM/yyyy}: {m.ReadyCount}/{m.ActiveCount} khách sẵn sàng"
                + (m.PendingCustomers > 0 ? $", {m.PendingCustomers} khách còn {m.PendingOrders} đơn chờ đối soát" : string.Empty)
                + $". Tổng phải thu (có VAT) {m.GrandTotal:#,0} đ.\nMở màn Bảng kê thanh toán để kiểm tra và xuất hàng loạt.";
            var users = await RecipientResolver.UsersInGroupsAsync(unitOfWork.DbContext, ["FIN-ACC", "SAL-HEAD"]);
            int sent = users.Count == 0 ? 0 : await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
            {
                Template = NotificationCatalog.ManualText, UserIds = [.. users], BotCode = MessagingCode.BotDieuHanh, Data = new { text }, IdempotencyKey = $"BILLING_MONTH:{month:yyyyMM}",
            });
            return new JobOutcome(JobRunStatus.Succeeded, sent, month, $"Tháng {month:MM/yyyy}: {m.ReadyCount}/{m.ActiveCount} sẵn sàng, {m.PendingOrders} đơn chờ – {sent} tin");
        }
    }

    /// <summary>
    /// ACC-UI-1 (D-204 h, D-131 f, bảng A ⑪): 09:00 hằng ngày – khách đã được gửi bảng kê (email hoặc "đã gửi tay" – BillingStatement/MarkSent) mà chưa xác nhận sau
    /// <c>BusinessRules:BillingRemindAfterDays</c> (3) ngày kể từ lần gửi / lần nhắc gần nhất → ghi lần nhắc (AuditChange CustomerReminded, người làm = job) + bot Điều hành
    /// báo Kế toán danh sách khách cần nhắc (chưa có hộp thư gửi – D-87 c: Kế toán nhắc khách qua kênh đã gửi). Kỳ: tháng trước + tháng này. Chạy lại cùng ngày = 0 tin.
    /// </summary>
    public sealed class BillingConfirmReminderJob(IBillingStatementService billing, IUnitOfWork unitOfWork, ICurrentActor currentActor, INotificationService notifications, IOptions<BusinessRulesOptions> rules, IClock clock) : IScheduledJob
    {
        public string Code => "BillingConfirmReminder";
        public string Name => "Nhắc khách xác nhận bảng kê";
        public string Description => "09:00 hằng ngày – khách đã gửi bảng kê mà chưa xác nhận sau N ngày (BusinessRules:BillingRemindAfterDays) → ghi lần nhắc + báo Kế toán nhắc khách.";
        public string DefaultAt => "09:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            DateTime today = now.Date;
            int days = rules.Value.BillingRemindAfterDays;
            if (days <= 0)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, today, "Tắt nhắc (BillingRemindAfterDays = 0)");
            }
            var db = unitOfWork.DbContext;
            Guid actor = currentActor.RequireActor().UserId; // AuditChange.CreatedBy bắt buộc trên SQL Server (KHT-FINAL)
            var lines = new List<string>();
            int reminded = 0;
            foreach (var month in new[] { new DateTime(today.Year, today.Month, 1).AddMonths(-1), new DateTime(today.Year, today.Month, 1) })
            {
                var m = (await billing.GetMonthOverview(new BillingMonthRequest { Month = month })).Data;
                if (m == null)
                {
                    continue;
                }
                string key = month.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
                foreach (var c in m.ListCustomer.Where(c => c.Stage == BillingStatementService.StageSent && c.SentAt != null))
                {
                    DateTime last = c.LastReminderAt is { } r && r > c.SentAt!.Value ? r : c.SentAt!.Value;
                    if ((today - last.Date).Days < days)
                    {
                        continue;
                    }
                    db.AuditChange.Add(BillingConfirmation.Log(c.CustomerId, BillingConfirmation.Reminded, key, $"Job {Code}: chờ {c.DaysWaiting} ngày", actor, clock.Now));
                    reminded++;
                    lines.Add($"• {c.CustomerName} – bảng kê {month:MM/yyyy}, đã chờ {c.DaysWaiting} ngày" + (c.ChannelName != null ? $" (gửi qua {c.ChannelName.ToLowerInvariant()})" : string.Empty)
                        + (c.SalesName != null ? $", KD {c.SalesName}" : string.Empty));
                }
            }
            if (reminded == 0)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, today, "Không có khách cần nhắc");
            }
            await db.SaveChangesAsync(cancellationToken);
            string text = $"⏰ {reminded} khách chưa xác nhận bảng kê sau {days} ngày – nhắc khách xác nhận:\n" + string.Join("\n", lines.Take(15)) + (lines.Count > 15 ? $"\n… và {lines.Count - 15} khách khác" : string.Empty)
                + "\nMở Kế toán › Bảng kê thanh toán › Chờ khách xác nhận.";
            var users = await RecipientResolver.UsersInGroupsAsync(db, ["FIN-ACC"]);
            int sent = users.Count == 0 ? 0 : await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
            {
                Template = NotificationCatalog.ManualText, UserIds = [.. users], BotCode = MessagingCode.BotDieuHanh, Data = new { text }, IdempotencyKey = $"BILLING_REMIND:{today:yyyyMMdd}",
            });
            return new JobOutcome(JobRunStatus.Succeeded, reminded, today, $"{reminded} khách cần nhắc – {sent} tin");
        }
    }
}
