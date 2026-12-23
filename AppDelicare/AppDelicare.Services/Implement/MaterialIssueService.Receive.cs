using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// XNK-1.3 (làn B – D-218 g, h, i): bếp nhận một lần cho cả ca (ghi KitchenReceivedBy / KitchenReceivedDate lên từng phiếu, số nhận lên MaterialIssueLine.ReceivedQuantity)
    /// + kho xử lý dòng lệch &gt; ngưỡng (Kho xuất sai / Hao hụt). XNK-1.0: bản rỗng (hợp đồng) – làn B viết thân hàm.
    /// </summary>
    public partial class MaterialIssueService
    {
        public Task<IResults<KitchenShiftReceiveModel>> GetKitchenShifts(DateTime date)
            => Task.FromResult<IResults<KitchenShiftReceiveModel>>(new Results<KitchenShiftReceiveModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = [], TotalRecords = 0 });

        public Task<IResult<KitchenShiftReceiveResultModel>> KitchenReceiveShift(KitchenShiftReceiveRequest request)
            => Task.FromResult<IResult<KitchenShiftReceiveResultModel>>(Result<KitchenShiftReceiveResultModel>.Fail(ConstantHelper.Message.XnkNotUpgraded));

        public Task<IResults<KitchenIssueDiffModel>> GetKitchenDiffs(DateTime? fromDate, bool onlyOpen)
            => Task.FromResult<IResults<KitchenIssueDiffModel>>(new Results<KitchenIssueDiffModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = [], TotalRecords = 0 });

        public Task<IResult<string>> ResolveKitchenDiff(KitchenIssueDiffResolveRequest request)
            => Task.FromResult<IResult<string>>(Result<string>.Fail(ConstantHelper.Message.XnkNotUpgraded));
    }
}
