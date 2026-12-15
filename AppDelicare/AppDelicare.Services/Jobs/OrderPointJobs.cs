using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Jobs
{
    // UI-6.6 (D-85 c – anh chốt 2026-11-23, phương án a): điểm giao chưa có số lúc chốt → KHÔNG tự tạo đơn (tiền tính theo số khách ký nhận).
    // 18:00 nhắc KD phụ trách các điểm chưa có số ngày mai; 20:05 (sau LockOrders 20:00) vẫn chưa có → bot đỏ KD + Trưởng KD + COO kèm danh sách.

    internal static class OrderPointJobRules
    {
        public static string Lines(IEnumerable<(Guid CustomerId, string? CustomerName, Guid? UserAssignId, string? LocationName)> points, int take = 25)
        {
            var list = points.ToList();
            return string.Join("\n", list.Take(take).Select(p => $"• {p.CustomerName} · {p.LocationName}")) + (list.Count > take ? $"\n… và {list.Count - take} điểm khác" : string.Empty);
        }
    }

    /// <summary>
    /// KD-1.8 (D-165 m): 18:00 – <b>một thẻ việc Kinh doanh</b> cho mỗi NV KD phụ trách khách (gộp "điểm giao chưa có số" 18:00 + "khách chưa chốt đơn" 19:00 cũ).
    /// Nội dung lấy từ nguồn việc "Việc của tôi" (<see cref="IMyTaskService.BuildFor"/>, bộ SALES – chưa có số / chưa xác nhận / chưa báo khách / bot khách chờ duyệt),
    /// cùng số với web; 1 tin / người / ngày ăn (chống trùng). Khách chưa có NV phụ trách → người có quyền Thêm đơn hàng nhận danh sách. Giữ 20:05 <see cref="OrderMissingAtCutoffJob"/>.
    /// </summary>
    public sealed class OrderMissingReminderJob(IUnitOfWork unitOfWork, INotificationService notifications, IMyTaskService myTasks, ICurrentActor currentActor) : IScheduledJob
    {
        public string Code => "OrderMissingReminder";
        public string Name => "Thẻ việc Kinh doanh trước giờ chốt";
        public string Description => "18:00 – mỗi NV kinh doanh nhận 1 thẻ việc từ Việc của tôi: điểm giao chưa có số, đơn chưa xác nhận, khách chưa báo suất ngày mai (20:00 hệ thống chốt, không tự tạo đơn).";
        public string DefaultAt => "18:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            var db = unitOfWork.DbContext;
            DateTime tomorrow = now.Date.AddDays(1);
            var owners = await db.Customer.AsNoTracking().Where(c => !c.IsDeleted && c.UserAssignId != null).Select(c => c.UserAssignId!.Value).Distinct().ToListAsync(cancellationToken);
            int sent = 0, tasks = 0;
            foreach (Guid user in owners)
            {
                MyTaskBoardModel board;
                using (currentActor.BeginScope(ActorInfo.ForUser(user)))
                {
                    board = await myTasks.BuildFor(user);
                }
                var mine = board.ListTask.Where(t => t.Source == MyTaskService.SourceSales).ToList();
                if (mine.Count == 0)
                {
                    continue;
                }
                tasks += mine.Count;
                var s = board.Sales;
                var lines = new List<string>();
                if (s != null && s.CustomerCount > 0)
                {
                    lines.Add($"Điểm giao có số {s.PointsWithNumber}/{s.PointCount} · Đã báo khách {s.NoticedCount}/{s.CustomerCount} · Đã xác nhận {s.ConfirmedCount}/{s.CustomerCount}");
                }
                lines.AddRange(mine.Take(15).Select(t => "• " + (string.IsNullOrEmpty(t.CustomerName) || t.Title.Contains(t.CustomerName) ? t.Title : $"{t.CustomerName}: {t.Title}")));
                if (mine.Count > 15)
                {
                    lines.Add($"… và {mine.Count - 15} việc khác");
                }
                sent += await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
                {
                    Template = NotificationCatalog.OrdersUnconfirmed, UserIds = [user],
                    Data = new
                    {
                        title = $"{mine.Count} việc kinh doanh trước {board.CutoffAt:HH:mm} – suất ngày {board.MealDate:dd/MM}",
                        detail = $"{board.CutoffAt:HH:mm} hệ thống chốt, không tự tạo đơn thay khách. Mở Việc của tôi trên web để làm từng việc.",
                        lines,
                    },
                    IdempotencyKey = $"{NotificationCatalog.OrdersUnconfirmed}:{tomorrow:yyyyMMdd}:{user:N}",
                });
            }
            // Khách chưa có NV phụ trách: không thuộc thẻ việc của ai → người có quyền Thêm đơn hàng nhận danh sách (như job 19:00 cũ).
            var noOwnerPoints = (await OrderService.PointsWithoutOrderAsync(unitOfWork, tomorrow)).Where(p => p.UserAssignId == null).ToList();
            var noOwnerOrders = await (from o in db.Order.AsNoTracking()
                                       join c in db.Customer.AsNoTracking() on o.CustomerId equals c.Id
                                       where !o.IsDeleted && c.UserAssignId == null && o.MealDate >= tomorrow && o.MealDate < tomorrow.AddDays(1)
                                             && (o.Status == OrderStatus.Draft || o.Status == OrderStatus.Submitted)
                                       orderby c.Name
                                       select new { No = o.OrderNo ?? o.OrderNumber, o.Status, Customer = c.Name }).ToListAsync(cancellationToken);
            if (noOwnerPoints.Count + noOwnerOrders.Count > 0)
            {
                var lines = noOwnerPoints.Take(15).Select(p => $"• {p.CustomerName} · {p.LocationName}: chưa có số").Concat(noOwnerOrders.Take(15).Select(o => $"• {o.Customer}: {o.No} – {OrderStatus.Label(o.Status)}")).ToList();
                sent += await BusinessNotifier.ToMenusAsync(notifications, db, NotificationCatalog.OrdersUnconfirmed, ["#/crm-order"],
                    new { title = $"Khách chưa có NV phụ trách – suất ngày {tomorrow:dd/MM}", detail = "Gán NV phụ trách ở hồ sơ khách hoặc nhập số / xác nhận trước giờ chốt.", lines },
                    $"{NotificationCatalog.OrdersUnconfirmed}:{tomorrow:yyyyMMdd}:none", requireAdd: true);
            }
            return new JobOutcome(JobRunStatus.Succeeded, sent, tomorrow,
                $"Ngày {tomorrow:dd/MM}: {tasks} việc KD của {owners.Count} NV phụ trách · {noOwnerPoints.Count} điểm + {noOwnerOrders.Count} đơn khách chưa có NV phụ trách – {sent} tin");
        }
    }

    /// <summary>20:05 – sau giờ chốt vẫn còn điểm chưa có số ngày mai → bot đỏ NV KD phụ trách + Trưởng KD (SAL-HEAD) + COO kèm danh sách, để gọi khách và nhập qua yêu cầu sửa sau chốt.</summary>
    public sealed class OrderMissingAtCutoffJob(IUnitOfWork unitOfWork, INotificationService notifications) : IScheduledJob
    {
        public string Code => "OrderMissingAtCutoff";
        public string Name => "Báo đỏ điểm giao chưa có số lúc chốt";
        public string Description => "20:05 – đã chốt mà điểm giao vẫn chưa có số ngày mai → báo đỏ KD phụ trách + Trưởng KD + COO kèm danh sách (không tự tạo đơn; nhập qua yêu cầu sửa sau chốt).";
        public string DefaultAt => "20:05";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            DateTime tomorrow = now.Date.AddDays(1);
            var points = await OrderService.PointsWithoutOrderAsync(unitOfWork, tomorrow);
            if (points.Count == 0)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, tomorrow, $"Ngày {tomorrow:dd/MM}: mọi điểm giao đã có số");
            }
            var users = new HashSet<Guid>(points.Where(p => p.UserAssignId != null).Select(p => p.UserAssignId!.Value));
            users.UnionWith(await RecipientResolver.UsersInGroupsAsync(unitOfWork.DbContext, ["SAL-HEAD", "COO"]));
            string text = $"🔴 Đã chốt đơn ngày {tomorrow:dd/MM} nhưng {points.Count} điểm giao chưa có số suất – hệ thống KHÔNG tự tạo đơn.\n"
                + OrderPointJobRules.Lines(points) + "\nGọi khách lấy số rồi nhập qua \"Yêu cầu thay đổi sau giờ chốt\".";
            int sent = users.Count == 0 ? 0 : await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
            {
                Template = NotificationCatalog.ManualText, UserIds = [.. users], BotCode = MessagingCode.BotDieuHanh, Data = new { text },
                IdempotencyKey = $"ORDER_MISSING_CUTOFF:{tomorrow:yyyyMMdd}",
            });
            return new JobOutcome(JobRunStatus.Succeeded, sent, tomorrow, $"Ngày {tomorrow:dd/MM}: {points.Count} điểm chưa có số lúc chốt – {sent} tin");
        }
    }
}
