using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;

namespace AppDelicare.Services.Interface
{
    /// <summary>SCB-1 (D-161 c): phiếu sơ chế (PrepOrder). SCB-1.3: giao sơ chế từ phiếu nhập; SCB-1.4 bổ sung AddLine / SetOutput / Post / Cancel / List / Detail.</summary>
    public interface IPrepOrderService
    {
        Task<IResult<PrepSendResultModel>> CreateFromReceipt(GoodsReceiptSendToPrepRequest request);
        Task<IResult<PrepBoardModel>> GetBoard(DateTime? date, Guid? warehouseId);
        Task<IResult<PrepOrderModel>> GetDetail(Guid id);
        Task<IResults<PrepOrderModel>> GetList(PrepOrderListRequest request);
        Task<IResult<PrepOrderModel>> SetOutput(PrepOrderOutputRequest request);
        Task<IResult<PrepOrderModel>> Post(PrepOrderOutputRequest request);
        Task<IResult<PrepOrderModel>> Cancel(PrepOrderCancelRequest request);
        Task<IResult<PrepOrderModel>> AddLine(PrepOrderAddLineRequest request);
        /// <summary>SCB-1.4b (D-162 e): quét tem lô thô để giao sơ chế.</summary>
        Task<IResult<PrepOrderModel>> ScanLot(PrepOrderScanLotRequest request);
        Task<IResult<PrepOrderModel>> RemoveLine(PrepOrderRemoveLineRequest request);
    }
}
