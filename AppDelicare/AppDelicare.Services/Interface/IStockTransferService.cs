#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;

namespace AppDelicare.Services.Interface
{
    public interface IStockTransferService
    {
        public Task<IResults<StockTransferViewModel>> GetAll(StockTransferSearchRequest request);
        public Task<IResult<bool>> Save(StockTransferRequest request, string typeSave);
        public IResults<StockTransfer> GetAllData();
        public Task<IResult<StockTransfer>> GetById(Guid id);

        // KHO-2.5 (D-164 f, l): phiếu chuyển kho 2 bước
        public Task<IResults<StockTransferListModel>> GetList(StockTransferListRequest request);
        public Task<IResult<StockTransferDetailModel>> GetDetail(Guid id);
        public Task<IResults<StockTransferWarehouseModel>> GetWarehouses();
        public Task<IResult<Guid>> Create(StockTransferCreateRequest request);
        public Task<IResult<Guid>> SaveLine(StockTransferLineSaveRequest request);
        public Task<IResult<bool>> DeleteLine(Guid lineId);
        public Task<IResult<bool>> Ship(Guid id);
        public Task<IResult<bool>> Receive(StockTransferReceiveRequest request);
        public Task<IResult<bool>> Cancel(StockTransferCancelRequest request);
        /// <summary>Tạo + xuất chuyển trong transaction của nghiệp vụ gọi (vd kho bảo quản "Trả về Kho").</summary>
        public Task<(Guid Id, string Number)> CreateShippedAsync(Guid fromWarehouseId, Guid toWarehouseId, IReadOnlyList<StockTransferShipLine> lines, string? note);
        /// <summary>Thẻ việc "Nhận chuyển" / "Nhận lại" của kho đến.</summary>
        public Task<List<MyTaskModel>> IncomingTasksAsync(Guid userId, UserPermissions perms, bool kitchen, Guid? warehouseId = null);
        Task<IResult<bool>> UndoReceive(Guid id);
    }
}
