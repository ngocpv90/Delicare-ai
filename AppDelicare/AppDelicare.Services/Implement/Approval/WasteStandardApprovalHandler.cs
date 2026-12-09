using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Implement.Approval
{
    /// <summary>
    /// SCB-4.2 (D-161 j): duyệt đề xuất chuẩn hao hụt WASTE_STANDARD (mục <c>#/wf-inbox?type=dash-waste-std</c>, mặc định COO, CEO). Không có bảng đề xuất –
    /// nội dung ở đề xuất của ApprovalRequest. Duyệt → ghi WasteStandard (đóng chuẩn cũ cùng khóa); từ chối / hủy → không ghi gì.
    /// </summary>
    public class WasteStandardApprovalHandler(IWasteStandardService standards) : IApprovalHandler
    {
        public string BusinessType => WasteStandardStatus.BusinessType;

        public string ScreenId => WasteStandardStatus.ScreenId;

        public Task<string?> BuildPayloadAsync(Guid businessId) => Task.FromResult<string?>($"{{\"type\":\"{WasteStandardStatus.BusinessType}\",\"referenceId\":\"{businessId}\"}}");

        public Task<string?> DescribeAsync(Guid businessId) => standards.DescribeAsync(businessId);

        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note) => Task.FromResult<string?>(ConstantHelper.Message.RecordNotFoundMessage);

        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note, string? proposalJson) => standards.ApplyAsync(businessId, actorUserId, proposalJson);

        public Task<string?> RejectAsync(Guid businessId, Guid actorUserId, string note) => Task.FromResult<string?>(null);
    }
}
