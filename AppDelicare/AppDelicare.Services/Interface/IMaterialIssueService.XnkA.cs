using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>XNK-1.1 / 1.2 (làn A): Xuất cho bếp theo ca – chạy bù, ghi sổ theo kho, giảm suất sau chốt, số cần theo hàm mẻ.</summary>
    public partial interface IMaterialIssueService
    {
        Task<IResult<ShiftIssueSyncResult>> SyncShiftIssues(XnkShiftSyncRequest request);
        Task<IResult<int>> PostShiftByWarehouse(XnkShiftPostRequest request);
        Task<IResult<XnkShiftScanModel>> ScanShiftLot(XnkShiftScanRequest request);
        Task<IResult<int>> CancelShift(XnkShiftCancelRequest request);
        Task<IResult<int>> ResolveShiftDecrease(XnkShiftDecreaseRequest request);
        Task<List<XnkOrderNeedModel>> XnkOrderNeedsAsync(IReadOnlyCollection<Guid> productionOrderIds);
    }
}
