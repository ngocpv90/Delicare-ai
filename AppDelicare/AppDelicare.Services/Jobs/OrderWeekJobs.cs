using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AppDelicare.Services.Jobs
{
    /// <summary>
    /// KD-1.4 (D-165 i): đúng mốc <c>BusinessRules:Order:WeeklyLockTime</c> (mặc định Thứ 6 20:00) ghi nhận lịch tuần sau "Đã chốt tuần" – một dòng sổ
    /// <c>IntegrationLog</c> (ORDER_WEEK_CLOSED, khóa theo tuần, chạy lại không ghi thêm) kèm số điểm giao có / chưa có số và tổng suất lúc chốt.
    /// KHÔNG khóa sửa: sau mốc sửa số vẫn theo giờ chốt từng ngày. Nhãn trên Đăng ký suất tuần tính từ chính mốc này.
    /// DKT-1.3 (D-169 f): trước khi ghi chốt – điểm đã gửi khách mà khách im lặng → hệ thống tự xác nhận theo số đã gửi (cờ BusinessRules:OrderWeekAutoConfirm), báo KD phụ trách.
    /// </summary>
    public sealed class OrderWeekCloseJob(IUnitOfWork unitOfWork, IOrderService orderService, ICurrentActor currentActor, INotificationService notifications, IOptions<BusinessRulesOptions> rules) : IScheduledJob
    {
        public string Code => "OrderWeekClose";
        public string Name => "Chốt lịch tuần sau";
        public string Description => "Thứ 6 20:00 (theo cấu hình mốc chốt tuần) – điểm đã gửi khách mà khách chưa trả lời → hệ thống tự xác nhận theo số đã gửi, báo KD; ghi nhận lịch tuần sau đã chốt (mốc lập đơn mua tuần); không khóa sửa.";
        public string DefaultAt => "20:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            DateTime monday = OrderService.MondayOf(now.Date).AddDays(7);
            DateTime? lockAt = orderService.WeekLockOf(monday);
            if (lockAt == null || lockAt.Value.Date != now.Date)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, monday, "Không phải ngày chốt lịch tuần");
            }
            if (now < lockAt.Value)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, monday, $"Chưa tới mốc chốt tuần {lockAt.Value:HH:mm}");
            }
            var db = unitOfWork.DbContext;
            string key = $"{OrderService.WeekClosedOperation}:{monday:yyyyMMdd}";
            if (await db.IntegrationLog.AnyAsync(l => l.IdempotencyKey == key && l.OperationCode == OrderService.WeekClosedOperation, cancellationToken))
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, monday, $"Tuần {monday:dd/MM} đã ghi nhận chốt trước đó");
            }
            string autoText = string.Empty;
            if (rules.Value.OrderWeekAutoConfirm)
            {
                var auto = await orderService.AutoConfirmWeek(monday);
                if (auto.Points > 0)
                {
                    autoText = $"; hệ thống tự xác nhận {auto.Points} điểm ({auto.Orders} đơn) khách chưa trả lời";
                    foreach (var (owner, list) in auto.ByOwner)
                    {
                        var users = owner != Guid.Empty ? [owner] : await RecipientResolver.UsersInGroupsAsync(db, ["SAL-HEAD"]);
                        string text = $"✅ Chốt tuần {monday:dd/MM}: hệ thống tự xác nhận {list.Count} điểm giao khách chưa trả lời (theo số đã gửi):\n"
                            + string.Join("\n", list.Take(20).Select(x => "• " + x));
                        await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
                        {
                            Template = NotificationCatalog.ManualText, UserIds = [.. users], BotCode = MessagingCode.BotDieuHanh, Data = new { text },
                            IdempotencyKey = $"ORDER_WEEK_AUTO:{monday:yyyyMMdd}:{owner:N}",
                        });
                    }
                }
            }
            var ov = (await orderService.GetWeekOverview(new OrderWeekOverviewRequest { WeekStart = monday })).Data;
            string summary = (ov == null ? "Không đọc được lịch tuần"
                : $"Chốt lịch tuần {monday:dd/MM}: {ov.RegisteredPoints}/{ov.PointCount} điểm giao có số, {ov.UnregisteredPoints} điểm chưa có số, tổng {ov.TotalWeek:#,0.##} suất") + autoText;
            db.IntegrationLog.Add(new IntegrationLog
            {
                Id = Guid.NewGuid(), DirectionCode = "INTERNAL", OperationCode = OrderService.WeekClosedOperation, RequestAt = now, ResponseAt = now, LogStatus = "CLOSED",
                IdempotencyKey = key, ErrorMessage = summary, CreatedDate = now, CreatedBy = currentActor.Actor?.UserId,
            });
            await db.SaveChangesAsync(cancellationToken);
            return new JobOutcome(JobRunStatus.Succeeded, ov?.PointCount ?? 0, monday, summary);
        }
    }
}
