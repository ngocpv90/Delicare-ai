using AppDelicare.Data.Interface;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement.Approval
{
    /// <summary>
    /// GV-2.3 (D-213 b): duyệt kế hoạch giao vận tuần – <c>DELIVERY_PLAN</c>, BusinessId = DeliveryPlan.Id, quyền = mục <c>#/wf-inbox?type=log-plan</c> (COO – Seeds.Menu5).
    /// Duyệt → Đã duyệt (OPS-LOG bấm Công bố); Trả lại → Trả lại (lý do ở nhật ký); hủy (Rút lại) → Nháp / Đã công bố – chưa áp dụng.
    /// Kế hoạch chưa duyệt vẫn công bố được (D-213 m, p3) – duyệt không phải điều kiện chặn.
    /// </summary>
    public class DeliveryPlanApprovalHandler(IUnitOfWork unitOfWork, IDeliveryPlanService planService) : IApprovalHandler
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IDeliveryPlanService _planService = planService;

        public string BusinessType => DeliveryPlanStatus.BusinessType;

        public string ScreenId => DeliveryPlanStatus.Screen;

        public Task<string?> BuildPayloadAsync(Guid businessId) => DeliveryPlanService.PayloadAsync(_unitOfWork.DbContext, businessId);

        public async Task<string?> DescribeAsync(Guid businessId)
        {
            var p = await _unitOfWork.DbContext.DeliveryPlan.AsNoTracking().FirstOrDefaultAsync(x => x.Id == businessId);
            return p == null ? null : $"Kế hoạch giao vận tuần {p.WeekStart:dd/MM} – {p.WeekStart.AddDays(6):dd/MM/yyyy}";
        }

        /// <summary>Khuôn tóm tắt: số chuyến / suất / xe ngoài, 3 cảnh báo đầu, mỗi ngày 1 dòng (chuyến, suất, điểm chưa có xe) – người duyệt không phải mở kế hoạch.</summary>
        public async Task<ApprovalSummaryModel?> GetSummaryAsync(Guid businessId, ApprovalSummaryContext ctx)
        {
            var r = await _planService.GetDetail(businessId);
            if (r.Data is not { } d)
            {
                return null;
            }
            var s = new ApprovalSummaryModel
            {
                Title = $"Kế hoạch giao vận tuần {d.WeekStart:dd/MM} – {d.WeekEnd:dd/MM/yyyy}",
                MainValue = $"{d.TripCount} chuyến · {d.Meals:#,0.#} suất" + (d.ExternalTrips > 0 ? $" · {d.ExternalTrips} chuyến xe ngoài" : string.Empty),
                Reason = string.IsNullOrWhiteSpace(d.Note) ? null : $"Ghi chú người lập: {d.Note}",
                LineHeaders = ["Ngày", "Chuyến", "Suất", "Chưa có xe"],
                OpenLink = $"#/log-plan?id={d.Id}",
            };
            foreach (var w in d.ListWarning.OrderBy(w => w.Level == "r" ? 0 : 1).Take(3))
            {
                s.Flags.Add(new ApprovalFlagModel { Text = $"{w.Date:dd/MM} {w.ShiftName}: {w.Text}", Severity = w.Level == "r" ? "warn" : "info" });
            }
            if (d.ListWarning.Count > 3)
            {
                s.Info.Add(new ApprovalInfoModel { Label = "Cảnh báo khác", Value = $"{d.ListWarning.Count - 3} (xem tab Cảnh báo của kế hoạch)" });
            }
            if (d.WasPublished)
            {
                s.Info.Add(new ApprovalInfoModel { Label = "Lần duyệt", Value = "Duyệt lại sau khi đã công bố" });
            }
            foreach (var day in d.ListDay)
            {
                var cells = day.ListCell;
                int trips = cells.Sum(c => c.ListTrip.Count);
                int loose = cells.Sum(c => c.ListLoose.Count);
                if (trips == 0 && loose == 0)
                {
                    continue;
                }
                s.Lines.Add(new ApprovalLineModel
                {
                    Cells = [$"{ProductionRules.Day(day.Date)}", trips.ToString(), cells.Sum(c => c.Meals).ToString("#,0.#"), loose == 0 ? "–" : $"{loose} điểm"],
                    Highlight = loose > 0,
                });
            }
            s.LineCount = s.Lines.Count;
            return s;
        }

        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note) => _planService.ApplyDecisionAsync(businessId, "APPROVE", actorUserId);

        public Task<string?> RejectAsync(Guid businessId, Guid actorUserId, string note) => _planService.ApplyDecisionAsync(businessId, "REJECT", actorUserId);

        public Task<string?> CancelAsync(Guid businessId, Guid actorUserId, string reason) => _planService.ApplyDecisionAsync(businessId, "CANCEL", actorUserId);
    }
}
