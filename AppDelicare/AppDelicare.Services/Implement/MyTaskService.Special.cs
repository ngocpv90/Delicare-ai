using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>YCD-5 (D-230 n): việc "Duyệt yêu cầu đặc biệt" cho Tổng giám đốc – gộp theo tuần, hạn = giờ chốt của ngày ăn sớm nhất.</summary>
    public partial class MyTaskService
    {
        public const string SpecialApproveScreenId = "week-plan-l2";

        private async Task SpecialRequestAsync(MyTaskBoardModel board)
        {
            DateTime today = clock.Today;
            var rows = await unitOfWork.DbContext.MealSpecialRequest.AsNoTracking()
                .Where(r => !r.IsDeleted && r.Status == MealSpecialRequestStatus.Pending && r.MealDate >= today)
                .Select(r => new { r.WeekStart, r.CustomerId, r.SubmissionId, r.MealDate, r.RequestType }).ToListAsync();
            if (rows.Count == 0)
            {
                return;
            }
            var cusIds = rows.Select(r => r.CustomerId).Distinct().ToList();
            var names = await unitOfWork.DbContext.Customer.AsNoTracking().Where(c => cusIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
            foreach (var w in rows.GroupBy(r => r.WeekStart.Date).OrderBy(g => g.Key))
            {
                int asks = w.Select(r => r.SubmissionId).Distinct().Count();
                var t = New(SourceApproval, "SPECIAL_REQUEST_DECIDE", $"Duyệt {asks} yêu cầu đặc biệt của khách – tuần {w.Key:dd/MM}", MyTaskUrgency.High);
                t.Description = string.Join(" · ", w.GroupBy(r => r.CustomerId).Select(g => names.GetValueOrDefault(g.Key) ?? "Khách").Distinct().Take(5))
                    + (w.Select(r => r.CustomerId).Distinct().Count() > 5 ? " …" : string.Empty) + " – quá giờ chốt chưa duyệt thì tính theo chuẩn";
                t.DueAt = orderService.CutoffOf(w.Min(r => r.MealDate));
                t.ObjectType = "MEAL_SPECIAL_REQUEST";
                t.ActionCode = "OPEN"; t.ActionLabel = "Mở Phê duyệt"; t.CanAct = true;
                t.Link = "#/wf-inbox";
                board.ListTask.Add(t);
            }
        }
    }
}
