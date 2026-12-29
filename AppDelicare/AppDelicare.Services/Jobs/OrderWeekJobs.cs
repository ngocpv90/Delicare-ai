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
                            // U21 (KHT-ALL): link mở đúng tuần – bật Kế hoạch tuần → bước 2, tắt → Đăng ký suất tuần.
                            Template = NotificationCatalog.ManualText, UserIds = [.. users], BotCode = MessagingCode.BotDieuHanh,
                            Data = new { text, link = WeekPlanRules.On(rules.Value) ? $"#/{WeekPlanRules.ScreenId}?week={monday:yyyy-MM-dd}&step=2" : $"#/crm-order-week?week={monday:yyyy-MM-dd}" },
                            IdempotencyKey = $"ORDER_WEEK_AUTO:{monday:yyyyMMdd}:{owner:N}",
                        });
                    }
                }
            }
            var ov = (await orderService.GetWeekOverview(new OrderWeekOverviewRequest { WeekStart = monday })).Data;
            string summary = (ov == null ? "Không đọc được lịch tuần"
                : $"Chốt lịch tuần {monday:dd/MM}: {ov.RegisteredPoints}/{ov.PointCount} điểm giao có số, {ov.UnregisteredPoints} điểm chưa có số, tổng {ov.TotalWeek:#,0.##} suất") + autoText;
            if (WeekPlanRules.On(rules.Value))
            {
                summary += await WeekPlanCutoffAlertAsync(db, monday, ov, cancellationToken);
            }
            db.IntegrationLog.Add(new IntegrationLog
            {
                Id = Guid.NewGuid(), DirectionCode = "INTERNAL", OperationCode = OrderService.WeekClosedOperation, RequestAt = now, ResponseAt = now, LogStatus = "CLOSED",
                IdempotencyKey = key, ErrorMessage = summary, CreatedDate = now, CreatedBy = currentActor.Actor?.UserId,
            });
            await db.SaveChangesAsync(cancellationToken);
            return new JobOutcome(JobRunStatus.Succeeded, ov?.PointCount ?? 0, monday, summary);
        }

        /// <summary>
        /// KHT (D-228 i – AC9, AC10): bật Kế hoạch tuần, tới mốc chốt tuần mà kế hoạch (bước 4) chưa duyệt → vẫn mua / nấu / giao như cũ (không chặn gì),
        /// gửi MỘT cảnh báo đỏ cho người duyệt COO + Tổng giám đốc. Thực đơn chưa công bố → ghi rõ điểm còn Nháp, ai được nhắc, việc phải làm để không mất suất nấu.
        /// Trả đoạn ghi thêm vào nhật ký job.
        /// </summary>
        private async Task<string> WeekPlanCutoffAlertAsync(AppDelicare.Data.Connection.DatabaseContext db, DateTime monday, OrderWeekOverviewModel? ov, CancellationToken ct)
        {
            var opt = rules.Value.WeekPlan;
            var menu = await WeekPlanRules.CommonMenuAsync(db, monday);
            bool published = WeekPlanRules.Published(menu);
            bool approved = menu != null && await WeekPlanRules.LastApprovedAsync(db, WeekPlanRules.PlanBusinessType, menu.Id) != null
                && await WeekPlanRules.OpenRequestAsync(db, WeekPlanRules.PlanBusinessType, menu.Id) == null;
            if (published && approved)
            {
                return "; kế hoạch tuần đã duyệt";
            }
            var draft = (ov?.ListCustomer ?? []).SelectMany(c => c.ListPoint.Where(p => p.TotalWeek > 0 && p.ConfirmState != "CONFIRMED").Select(p => $"{c.CustomerName} › {p.LocationName}")).ToList();
            var users = new HashSet<Guid>(await RecipientResolver.UsersWithApproveAsync(db, opt.PlanLevel1Screen, ct));
            users.UnionWith(await RecipientResolver.UsersWithApproveAsync(db, opt.PlanLevel2Screen, ct));
            if (!published)
            {
                users.UnionWith(await RecipientResolver.UsersWithApproveAsync(db, opt.MenuLevel2Screen, ct));
                users.UnionWith(await RecipientResolver.UsersWithMenuOnlyAsync(db, "#/menu-menu", true, ct));
            }
            // U21 (KHT-ALL): mẫu tin riêng mức KHẨN (đỏ) + link mở đúng tuần / bước (hộp Thông báo đọc data.link).
            string title = published
                ? $"Tuần {monday:dd/MM}: kế hoạch tuần CHƯA được duyệt. Đơn vẫn tự xác nhận, vẫn chuyển mua hàng / nấu / giao như thường."
                : $"Tuần {monday:dd/MM}: thực đơn tuần CHƯA được Tổng giám đốc duyệt công bố – {draft.Count} điểm giao còn Nháp (chưa gửi khách được).";
            string detail = published
                ? "Việc cần làm: COO / Tổng giám đốc mở Kế hoạch tuần › bước 4 để duyệt (số liệu sau chốt không phải trình lại)."
                : "Việc cần làm để không mất suất nấu: (1) Tổng giám đốc duyệt công bố thực đơn ngay (dòng đơn tự gắn món); (2) Kinh doanh xác nhận thay khách các điểm còn Nháp ở Kế hoạch tuần › bước 2; số suất đã nhập giữ nguyên.";
            await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
            {
                Template = NotificationCatalog.WeekPlanCutoff, UserIds = [.. users], BotCode = MessagingCode.BotDieuHanh,
                Data = new { title, detail, lines = published ? new List<string>() : draft.Take(20).Select(x => "• " + x).ToList(), link = $"#/{WeekPlanRules.ScreenId}?week={monday:yyyy-MM-dd}&step={(published ? 4 : 1)}" },
                IdempotencyKey = $"WEEK_PLAN_CUTOFF:{monday:yyyyMMdd}",
            });
            return published
                ? $"; KẾ HOẠCH TUẦN CHƯA DUYỆT – đã báo đỏ {users.Count} người duyệt (COO / Tổng giám đốc)"
                : $"; THỰC ĐƠN CHƯA CÔNG BỐ – {draft.Count} điểm còn Nháp ({string.Join(", ", draft.Take(10))}); đã nhắc {users.Count} người (COO, Tổng giám đốc, người lập thực đơn); việc cần làm: duyệt công bố + xác nhận thay khách";
        }
    }
}
