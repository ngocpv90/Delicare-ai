using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using System;
using System.Threading.Tasks;

namespace AppDelicare.Services.Interface
{
    public interface IProductionOrderService
    {
        public Task<IResults<ProductionOrderViewModel>> GetAll(ProductionOrderSearchRequest request);
        public Task<IResult<bool>> Save(ProductionOrderRequest request, string typeSave);
        public IResults<ProductionOrder> GetAllData();
        public Task<IResult<ProductionOrder>> GetById(Guid id);
        // T17 (Pilot P7): chi tiết lệnh SX (ảnh chụp định lượng, mẻ, phiếu xuất).
        public Task<IResult<ProductionOrderDetailModel>> GetDetail(Guid id);
        /// <summary>UI-6 (D-80): trang chi tiết toàn màn (…/GetOverview).</summary>
        public Task<IResult<ProductionOrderOverviewModel>> GetOverview(Guid id);
        // BE2.4 (Catalog 126, 144, 145, 153): giữ chỗ bổ sung, hủy, đóng lệnh (chênh lệch tiêu hao + giá thành), tính giá thành thực tế.
        public Task<IResult<ProductionOrderDetailModel>> Reserve(AppDelicare.Model.Request.Custom.ProductionActionRequest request);
        public Task<IResult<ProductionOrderDetailModel>> Cancel(AppDelicare.Model.Request.Custom.ProductionOrderCancelRequest request);
        public Task<IResult<ProductionOrderCloseResultModel>> Close(AppDelicare.Model.Request.Custom.ProductionActionRequest request);
        /// <summary>FIX-E2E-1.2 (D-163 b, #20): giữ chỗ còn lại của lệnh thuộc ngày SX TRƯỚC <paramref name="day"/> (chưa đóng / chưa hủy) → giải phóng, phân bổ lại tồn.
        /// Job đóng lệnh 22:00 gọi. Trả số lệnh của các giữ chỗ đã giải phóng; chạy lại = 0.</summary>
        public Task<List<string>> ReleaseStaleReservationsAsync(DateTime day);
        public Task<IResult<ActualCostListModel>> CalculateCost(AppDelicare.Model.Request.Custom.ProductionActionRequest request);
    }
}
