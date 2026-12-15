using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Implement.Approval
{
    /// <summary>
    /// KHO-2.4b (D-164 g): duyệt đề xuất hủy hàng STOCK_DISPOSAL (mục <c>#/wf-inbox?type=scm-disposal</c>, mặc định COO). Không có bảng phiếu hủy – nội dung ở đề xuất.
    /// Duyệt → chỉ kiểm lại tồn (yêu cầu thành Đã duyệt = "Chờ hủy"); bút toán WASTE ghi khi nhân viên của kho xác nhận hủy (StockDisposal/Confirm). Từ chối / hủy → không ghi gì.
    /// </summary>
    public class StockDisposalApprovalHandler(IStockDisposalService disposals) : IApprovalHandler
    {
        public string BusinessType => StockDisposalStatus.BusinessType;

        public string ScreenId => StockDisposalStatus.ScreenId;

        public Task<string?> BuildPayloadAsync(Guid businessId) => Task.FromResult<string?>($"{{\"type\":\"{StockDisposalStatus.BusinessType}\",\"referenceId\":\"{businessId}\"}}");

        public Task<string?> DescribeAsync(Guid businessId) => disposals.DescribeAsync(businessId);

        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note) => Task.FromResult<string?>(ConstantHelper.Message.RecordNotFoundMessage);

        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note, string? proposalJson) => disposals.CheckBeforeApproveAsync(proposalJson);

        public Task<string?> RejectAsync(Guid businessId, Guid actorUserId, string note) => Task.FromResult<string?>(null);
    }
}
