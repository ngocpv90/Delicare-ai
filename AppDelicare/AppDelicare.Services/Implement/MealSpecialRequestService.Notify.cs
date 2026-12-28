using System.Globalization;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// YCD-3 (D-230 n): tin báo của yêu cầu đặc biệt – gửi xong báo Tổng giám đốc (người có quyền duyệt kế hoạch cấp Tổng giám đốc), quyết xong / hết hạn báo người gửi.
    /// Gửi sau khi đã ghi xong (lỗi gửi tin chỉ ghi log, không làm hỏng việc). Không thêm bảng, dùng khuôn tin tự do có sẵn.
    /// </summary>
    public partial class MealSpecialRequestService
    {
        private const string TgdApproveScreen = "week-plan-l2";

        private INotificationService? Notifications => _services.GetService<INotificationService>();

        private async Task<Dictionary<Guid, string?>> CustomerNamesAsync(IEnumerable<Guid> ids)
        {
            var list = ids.Distinct().ToList();
            return await _unitOfWork.DbContext.Customer.AsNoTracking().Where(c => list.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.DisplayName ?? c.Name);
        }

        private static string Days(IEnumerable<MealSpecialRequest> rows)
            => string.Join(", ", rows.Select(r => r.MealDate.Date).Distinct().OrderBy(d => d).Select(d => d.ToString("dd/MM", CultureInfo.InvariantCulture)));

        private async Task NotifySubmittedAsync(List<MealSpecialRequest> rows)
        {
            try
            {
                var n = Notifications;
                if (n == null || rows.Count == 0)
                {
                    return;
                }
                var to = (await RecipientResolver.UsersWithApproveAsync(_unitOfWork.DbContext, TgdApproveScreen)).Where(u => u != rows[0].CreatedBy).Distinct().ToList();
                var names = await CustomerNamesAsync(rows.Select(r => r.CustomerId));
                var r0 = rows[0];
                string text = $"🔔 Yêu cầu đặc biệt chờ Tổng giám đốc duyệt\n{names.GetValueOrDefault(r0.CustomerId)} · {MealSpecialRequestType.Label(r0.RequestType)} · {MenuService.MealName(r0.MealType)} · {Days(rows)}"
                    + (string.IsNullOrWhiteSpace(r0.Reason) ? "" : $"\nLý do: {r0.Reason}") + $"\nHạn duyệt: 20:00 hôm trước ngày giao. Mở Phê duyệt để xem chi phí thêm và FC.";
                await BusinessNotifier.SafeEnqueueAsync(n, new NotificationRequest
                {
                    Template = NotificationCatalog.ManualText, UserIds = to, Data = new { text },
                    IdempotencyKey = $"MSR_SENT:{r0.SubmissionId:N}", CorrelationId = "MSR:" + r0.SubmissionId.ToString("N"),
                });
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[MealSpecialRequestService] NotifySubmitted");
            }
        }

        private async Task NotifyDecidedAsync(List<MealSpecialRequest> rows)
        {
            try
            {
                var n = Notifications;
                if (n == null || rows.Count == 0)
                {
                    return;
                }
                var names = await CustomerNamesAsync(rows.Select(r => r.CustomerId));
                foreach (var g in rows.Where(r => r.CreatedBy != null).GroupBy(r => (r.CreatedBy!.Value, r.CustomerId, r.Status)))
                {
                    bool ok = g.Key.Status == MealSpecialRequestStatus.Approved;
                    var r0 = g.First();
                    string text = (ok ? "✅ Tổng giám đốc đã duyệt" : "❌ Tổng giám đốc không duyệt") + $" yêu cầu đặc biệt\n{names.GetValueOrDefault(g.Key.CustomerId)} · {MealSpecialRequestType.Label(r0.RequestType)} · {MenuService.MealName(r0.MealType)} · {Days(g)}"
                        + (string.IsNullOrWhiteSpace(r0.DecisionNote) ? "" : $"\nTrả lời: {r0.DecisionNote}")
                        + (ok ? "\nĐơn, số mua và phiếu chia suất đã tính theo yêu cầu này." : "\nĐiểm giao giữ định lượng / menu chuẩn. Sửa rồi gửi lại ở Kế hoạch tuần, bước 3.");
                    await BusinessNotifier.SafeEnqueueAsync(n, new NotificationRequest
                    {
                        Template = NotificationCatalog.ManualText, UserIds = [g.Key.Item1], Data = new { text },
                        IdempotencyKey = $"MSR_DECIDED:{r0.Id:N}:{r0.Status}:{r0.DecidedAt:yyyyMMddHHmmss}", CorrelationId = "MSR:" + r0.SubmissionId.ToString("N"),
                    });
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[MealSpecialRequestService] NotifyDecided");
            }
        }

        public async Task NotifyExpiredAsync(List<MealSpecialRequest> rows)
        {
            try
            {
                var n = Notifications;
                if (n == null || rows.Count == 0)
                {
                    return;
                }
                var names = await CustomerNamesAsync(rows.Select(r => r.CustomerId));
                // KHT-ALL U13: gom theo người gửi + khách + LOẠI + BỮA – trước đây gom chung loại / bữa nên tin lấy nhãn dòng đầu (vd "Đổi menu · Trưa · 06/09, 30/09" trong khi 30/09 là đổi định lượng).
                foreach (var g in rows.Where(r => r.CreatedBy != null).GroupBy(r => (r.CreatedBy!.Value, r.CustomerId, r.RequestType, r.MealType)))
                {
                    var r0 = g.First();
                    string text = $"⌛ Yêu cầu đặc biệt đã hết hạn (Tổng giám đốc chưa duyệt trước 20:00 hôm trước)\n{names.GetValueOrDefault(g.Key.CustomerId)} · {MealSpecialRequestType.Label(r0.RequestType)} · {MenuService.MealName(r0.MealType)} · {Days(g)}\nĐiểm giao ăn theo định lượng / menu chuẩn.";
                    await BusinessNotifier.SafeEnqueueAsync(n, new NotificationRequest
                    {
                        Template = NotificationCatalog.ManualText, UserIds = [g.Key.Item1], Data = new { text },
                        IdempotencyKey = $"MSR_EXPIRED:{r0.Id:N}", CorrelationId = "MSR:" + r0.SubmissionId.ToString("N"),
                    });
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[MealSpecialRequestService] NotifyExpired");
            }
        }
    }
}
