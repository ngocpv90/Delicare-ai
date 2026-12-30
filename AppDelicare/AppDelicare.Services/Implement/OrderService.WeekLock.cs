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
            return (await OpenProposalsAsync(db, orderIds)).ToDictionary(p => p.OrderId, p =>
            {
                var changed = p.Proposal.Lines.ToDictionary(x => x.Id, x => x.Quantity);
                decimal total = p.Lines.Sum(l => changed.TryGetValue(l.Id, out decimal q) ? q : l.Quantity) + p.Proposal.NewLines.Sum(x => x.Quantity);
                return (total, p.DueAt, p.RequestNo);
            });
        }

        /// <summary>DHN-1 (D-233): cùng yêu cầu của <see cref="PendingChangesAsync"/>, trả theo bữa (số đang lưu → số đề nghị) – chỉ bữa có đổi.</summary>
        internal static async Task<Dictionary<Guid, List<(string MealType, decimal Old, decimal New)>>> PendingMealChangesAsync(DatabaseContext db, IReadOnlyCollection<Guid> orderIds)
        {
            var open = await OpenProposalsAsync(db, orderIds);
            var newIds = open.SelectMany(p => p.Proposal.NewLines).Select(x => x.ContractMealId).Distinct().ToList();
            var newMeals = newIds.Count == 0 ? [] : await db.ContractMeal.AsNoTracking().Where(m => newIds.Contains(m.Id)).Select(m => new { m.Id, m.MealType }).ToDictionaryAsync(m => m.Id, m => m.MealType);
            return open.ToDictionary(p => p.OrderId, p =>
            {
                var changed = p.Proposal.Lines.ToDictionary(x => x.Id, x => x.Quantity);
                bool create = p.Proposal.Kind == AfterCutoffProposal.Create; // thêm đơn sau chốt: đơn nháp đã giữ sẵn dòng → số đang có là số xin thêm
                return p.Lines.Select(l => (Meal: ProductionRules.OptionKey.Meal(l.MealType), Old: create ? 0m : l.Quantity, New: changed.TryGetValue(l.Id, out decimal q) ? q : l.Quantity))
                    .Concat(p.Proposal.NewLines.Select(x => (Meal: ProductionRules.OptionKey.Meal(newMeals.GetValueOrDefault(x.ContractMealId)), Old: 0m, New: x.Quantity)))
                    .GroupBy(x => x.Meal).Select(g => (g.Key, g.Sum(x => x.Old), g.Sum(x => x.New))).Where(x => x.Item2 != x.Item3).OrderBy(x => MealRank(x.Key)).ToList();
            });
        }

        private sealed record OpenProposal(Guid OrderId, DateTime? DueAt, string? RequestNo, AfterCutoffProposal Proposal, List<(Guid Id, string? MealType, decimal Quantity)> Lines);

        private static async Task<List<OpenProposal>> OpenProposalsAsync(DatabaseContext db, IReadOnlyCollection<Guid> orderIds)
        {
            var result = new List<OpenProposal>();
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
            var lines = await db.OrderLine.AsNoTracking().Where(l => ids.Contains(l.OrderId) && !l.IsDeleted).Select(l => new { l.Id, l.OrderId, l.MealType, l.Quantity }).ToListAsync();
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
                result.Add(new OpenProposal(a.OrderId, a.DueAt, a.RequestNo, new AfterCutoffProposal { Kind = p?.Kind ?? AfterCutoffProposal.Change, Lines = p?.Lines ?? [], NewLines = p?.NewLines ?? [] },
                    [.. lines.Where(l => l.OrderId == a.OrderId).Select(l => (l.Id, l.MealType, l.Quantity))]));
            }
            return result;
        }
    }
}
