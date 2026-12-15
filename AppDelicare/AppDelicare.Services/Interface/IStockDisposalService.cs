using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>KHO-2.4b (D-164 g): đề xuất hủy hàng chung (STOCK_DISPOSAL) – đề xuất → duyệt → nhân viên kho xác nhận hủy → WASTE có giá vốn.</summary>
    public interface IStockDisposalService
    {
        Task<IResult<StockDisposalItemModel>> Propose(StockDisposalProposeRequest request);
        Task<IResult<StockDisposalListModel>> GetList(string? status);
        Task<IResult<StockDisposalItemModel>> Confirm(StockDisposalActionRequest request);
        Task<List<StockDisposalItemModel>> WaitingAsync(Guid userId);
        Task<string?> DescribeAsync(Guid referenceId);
        Task<string?> CheckBeforeApproveAsync(string? proposalJson);
    }
}
