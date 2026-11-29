using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Implement.Approval
{
    /// <summary>
    /// BE2.6 (spec 11.3, T21) – duyệt đơn nghỉ (BusinessType LEAVE_REQUEST; quyền duyệt = mục menu <c>#/wf-inbox?type=hr-leave</c> "Phê duyệt › Đơn xin nghỉ", seed T07:
    /// CEO / COO / FIN-HR). Mặc định 1 cấp (đổi bằng <c>BusinessRules:ApprovalSteps:LEAVE_REQUEST</c>). Duyệt → Đã duyệt + bỏ các ca chưa chấm công trong khoảng nghỉ;
    /// từ chối → Từ chối; người gửi hủy → Đã hủy.
    /// </summary>
    public class LeaveRequestApprovalHandler(ILeaveRequestService leaveRequestService, AppDelicare.Data.Interface.IUnitOfWork unitOfWork, Microsoft.Extensions.Options.IOptions<AppDelicare.Model.Option.ReferenceListsOptions> referenceLists) : IApprovalHandler
    {
        private readonly ILeaveRequestService _service = leaveRequestService;

        public string BusinessType => LeaveRequestStatus.BusinessType;

        public string ScreenId => LeaveRequestStatus.ScreenId;

        public Task<string?> BuildPayloadAsync(Guid businessId) => _service.BuildApprovalStateAsync(businessId);

        public Task<string?> DescribeAsync(Guid businessId) => _service.DescribeAsync(businessId);

        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note) => _service.ApplyDecisionAsync(businessId, LeaveRequestStatus.Approved);

        public Task<string?> RejectAsync(Guid businessId, Guid actorUserId, string note) => _service.ApplyDecisionAsync(businessId, LeaveRequestStatus.Rejected);

        public Task<string?> CancelAsync(Guid businessId, Guid actorUserId, string reason) => _service.ApplyDecisionAsync(businessId, LeaveRequestStatus.Cancelled);

        /// <summary>APR-1.2 (D-81 e): khuôn tóm tắt chung – ApprovalSummaries. APR-UI-2 (quét UI-6.10): "Loại nghỉ" hiện tên tiếng Việt theo ReferenceLists:LeaveType thay vì mã.</summary>
        public async Task<AppDelicare.Model.Model.ApprovalSummaryModel?> GetSummaryAsync(Guid businessId, ApprovalSummaryContext ctx)
        {
            var s = await ApprovalSummaries.LeaveAsync(businessId, ctx);
            var kind = s?.Info.FirstOrDefault(i => i.Label == "Loại nghỉ");
            if (kind != null && referenceLists.Value.Lists.TryGetValue("LeaveType", out var items))
            {
                kind.Value = items.FirstOrDefault(i => string.Equals(i.Code, kind.Value, StringComparison.OrdinalIgnoreCase))?.Label ?? kind.Value;
            }
            return s;
        }

        /// <summary>HR-ACC-1.3 (D-82 i): nhân viên xin nghỉ – người duyệt là chính người đó thì bị chặn.</summary>
        public async Task<Guid?> SubjectEmployeeIdAsync(Guid businessId)
            => await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstOrDefaultAsync(
                unitOfWork.DbContext.LeaveRequest.Where(l => l.Id == businessId).Select(l => (Guid?)l.EmployeeId));
    }
}
