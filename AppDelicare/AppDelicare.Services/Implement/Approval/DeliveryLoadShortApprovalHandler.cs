using AppDelicare.Data.Interface;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement.Approval
{
    /// <summary>
    /// LOG2-E19-1 (UAT-FULL-2): duyệt "Xếp xe chưa đủ hàng" – <c>DELIVERY_LOAD_SHORT</c>, BusinessId = chuyến, quyền = mục
    /// <c>#/wf-inbox?type=log-load-short</c> (COO, OPS-SCM-HEAD – Seeds.Menu5). Người điều phối không có quyền duyệt bấm "Xếp có điều kiện" → gửi yêu cầu
    /// (lý do + điểm thiếu trong đề xuất). Duyệt = cho phép một lần: người điều phối bấm Xếp lên xe lại là xếp được (DeliveryRouteService.Load kiểm
    /// yêu cầu đã duyệt của chuyến). Từ chối / hủy → không đổi gì. Không bảng / cột mới.
    /// </summary>
    public class DeliveryLoadShortApprovalHandler(IUnitOfWork unitOfWork) : IApprovalHandler
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;

        public string BusinessType => DeliveryRules.LoadShortBusinessType;

        public string ScreenId => DeliveryRules.LoadShortApproveScreen;

        public async Task<string?> BuildPayloadAsync(Guid businessId)
        {
            var r = await _unitOfWork.DbContext.DeliveryRoute.AsNoTracking().FirstOrDefaultAsync(x => x.Id == businessId);
            return r == null ? null : $"{{\"type\":\"{BusinessType}\",\"routeId\":\"{r.Id}\",\"status\":\"{r.Status}\"}}";
        }

        public async Task<string?> DescribeAsync(Guid businessId)
        {
            var r = await _unitOfWork.DbContext.DeliveryRoute.AsNoTracking().FirstOrDefaultAsync(x => x.Id == businessId);
            return r == null ? null : $"Xếp xe chưa đủ hàng – chuyến {DeliveryRules.RouteNumber(r)} ngày {r.DeliveryDate:dd/MM/yyyy}";
        }

        /// <summary>Khuôn tóm tắt: lý do người điều phối ghi + từng điểm giao còn thiếu món (đọc từ đề xuất {reason, lacks}) – người duyệt không phải mở chuyến.</summary>
        public async Task<AppDelicare.Model.Model.ApprovalSummaryModel?> GetSummaryAsync(Guid businessId, ApprovalSummaryContext ctx)
        {
            var r = await ctx.Db.DeliveryRoute.AsNoTracking().FirstOrDefaultAsync(x => x.Id == businessId);
            if (r == null)
            {
                return null;
            }
            string? reason = null;
            var lacks = new List<string>();
            if (!string.IsNullOrWhiteSpace(ctx.ProposalJson))
            {
                try
                {
                    var j = Newtonsoft.Json.Linq.JObject.Parse(ctx.ProposalJson);
                    reason = (string?)j["reason"];
                    lacks = j["lacks"]?.Values<string>().Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).ToList() ?? [];
                }
                catch (Newtonsoft.Json.JsonException)
                {
                    // đề xuất hỏng → khuôn không có dòng, vẫn duyệt được
                }
            }
            var s = new AppDelicare.Model.Model.ApprovalSummaryModel
            {
                Title = $"Xếp xe chưa đủ hàng – chuyến {DeliveryRules.RouteNumber(r)} ngày {r.DeliveryDate:dd/MM/yyyy}",
                Reason = string.IsNullOrWhiteSpace(reason) ? null : $"Lý do người điều phối: {reason}",
                MainValue = lacks.Count == 0 ? null : $"{lacks.Count} điểm giao chưa đủ thực đơn",
                LineHeaders = ["Điểm giao", "Món còn thiếu"],
                LineCount = lacks.Count,
            };
            foreach (string l in lacks.Take(20))
            {
                int k = l.IndexOf(": thiếu ", StringComparison.Ordinal);
                s.Lines.Add(new AppDelicare.Model.Model.ApprovalLineModel { Cells = k < 0 ? [l, null] : [l[..k], l[(k + 8)..]] });
            }
            return s;
        }

        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note) => Task.FromResult<string?>(null);

        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note, string? proposalJson) => Task.FromResult<string?>(null);

        public Task<string?> RejectAsync(Guid businessId, Guid actorUserId, string note) => Task.FromResult<string?>(null);
    }
}
