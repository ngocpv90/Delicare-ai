using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;

namespace AppDelicare.Services.Interface
{
    /// <summary>SCB-1 (D-161 c): phiếu sơ chế (PrepOrder). SCB-1.3: giao sơ chế từ phiếu nhập; SCB-1.4 bổ sung AddLine / SetOutput / Post / Cancel / List / Detail.</summary>
    public interface IPrepOrderService
    {
        Task<IResult<PrepSendResultModel>> CreateFromReceipt(GoodsReceiptSendToPrepRequest request);
    }
}
