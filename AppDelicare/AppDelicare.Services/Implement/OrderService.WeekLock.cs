using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Approval;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KD-1.4 (D-165 i, ①②): chốt lịch tuần – mốc <c>BusinessRules:Order:WeeklyLockTime</c> (mặc định Thứ 6 20:00 tuần trước). Mốc chỉ để ghi nhận
    /// "Đã chốt tuần" (nhãn + mốc lập đơn mua tuần SCB-3.2), KHÔNG khóa sửa: sau mốc sửa số vẫn theo giờ chốt từng ngày (KD-1.1).
    /// Ô đã chốt có yêu cầu sửa sau chốt đang chờ duyệt → số đề nghị + hạn duyệt (đọc từ duyệt sẵn có, không thêm cột).
    /// </summary>
    public partial class OrderService
    {
        public const string WeekClosedOperation = "ORDER_WEEK_CLOSED";

        /// <summary>Mốc chốt lịch của tuần bắt đầu <paramref name="monday"/> (lần gần nhất của "&lt;thứ&gt; HH:mm" trước thứ Hai đó); null = không cấu hình / sai định dạng.</summary>
        public DateTime? WeekLockOf(DateTime monday)
        {
            DateTime start = MondayOf(monday);
            DateTime? at = ApprovalMilestones.NextWeekly(_rules.Order?.WeeklyLockTime, start.AddDays(-7));
            return at != null && at < start ? at : null;
        }

        public bool IsWeekLocked(DateTime monday) => WeekLockOf(monday) is { } at && _clock.Now >= at;

        /// <summary>Yêu cầu sửa sau chốt đang chờ duyệt theo đơn → tổng số suất đề nghị (dòng sửa + dòng thêm), hạn duyệt, số yêu cầu.</summary>
        internal static async Task<Dictionary<Guid, (decimal Quantity, DateTime? DueAt, string? RequestNo)>> PendingChangesAsync(DatabaseContext db, IReadOnlyCollection<Guid> orderIds)
        {
            var result = new Dictionary<Guid, (decimal, DateTime?, string?)>();
            if (orderIds.Count == 0)
            {
                return result;
            }
            var open = await db.ApprovalRequest.AsNoTracking()
                .Where(a => !a.IsDeleted && a.BusinessId != null && orderIds.Contains(a.BusinessId.Value) && a.BusinessType == OrderStatus.ChangeAfterCutoffBusinessType && ApprovalRequestService.OpenStatuses.Contains(a.RequestStatus))
                .Select(a => new { OrderId = a.BusinessId!.Value, a.PayloadJson, a.DueAt, a.RequestNo, a.RequestedAt }).ToListAsync();
            if (open.Count == 0)
            {
                return result;
            }
            var ids = open.Select(a => a.OrderId).Distinct().ToList();
            var lines = await db.OrderLine.AsNoTracking().Where(l => ids.Contains(l.OrderId) && !l.IsDeleted).Select(l => new { l.Id, l.OrderId, l.Quantity }).ToListAsync();
            foreach (var a in open.OrderByDescending(a => a.RequestedAt).GroupBy(a => a.OrderId).Select(g => g.First()))
            {
                string? json = ApprovalRequestService.UnwrapPayload(a.PayloadJson).Proposal;
                AfterCutoffProposal? p = null;
                try
                {
                    p = string.IsNullOrEmpty(json) ? null : JsonConvert.DeserializeObject<AfterCutoffProposal>(json);
                }
                catch (JsonException)
                {
                    p = null;
                }
                var changed = (p?.Lines ?? []).ToDictionary(x => x.Id, x => x.Quantity);
                decimal total = lines.Where(l => l.OrderId == a.OrderId).Sum(l => changed.TryGetValue(l.Id, out decimal q) ? q : l.Quantity)
                    + (p?.NewLines ?? []).Sum(x => x.Quantity);
                result[a.OrderId] = (total, a.DueAt, a.RequestNo);
            }
            return result;
        }
    }
}
