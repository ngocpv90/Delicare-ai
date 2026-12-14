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

        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note) => Task.FromResult<string?>(null);

        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note, string? proposalJson) => Task.FromResult<string?>(null);

        public Task<string?> RejectAsync(Guid businessId, Guid actorUserId, string note) => Task.FromResult<string?>(null);
    }
}
