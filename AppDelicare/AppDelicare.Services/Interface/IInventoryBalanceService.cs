using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using System;
using System.Threading.Tasks;

namespace AppDelicare.Services.Interface
{
    public interface IInventoryBalanceService
    {
        public Task<IResults<InventoryBalanceViewModel>> GetAll(InventoryBalanceSearchRequest request);
        public Task<IResult<bool>> Save(InventoryBalanceRequest request, string typeSave);
        public IResults<InventoryBalance> GetAllData();
        public Task<IResult<InventoryBalance>> GetById(Guid id);
        /// <summary>T16: tồn theo kho × nguyên liệu (khả dụng, xuất được, sắp hết hạn, mức tồn).</summary>
        public Task<IResults<InventorySummaryModel>> GetSummary(InventorySummaryRequest request);
        /// <summary>SCB-1.4b (D-162 j): Excel nguyên liệu dưới ngưỡng an toàn / cần đặt hàng.</summary>
        public Task<IResult<FileContentModel>> ExportBelowMin(InventorySummaryRequest request);
        /// <summary>KHO-2.4 (D-164 i): dưới ngưỡng an toàn theo mã gốc (MinStockRules), trong phạm vi kho người xem.</summary>
        public Task<IResult<MinStockBoardModel>> GetBelowMin();
        /// <summary>T16: tồn theo lô, sắp FEFO / FIFO, lý do chặn xuất.</summary>
        public Task<IResults<InventoryLotBalanceModel>> GetByLot(InventoryByLotRequest request);
        /// <summary>KHO-4.6 (D-187 d): trang chi tiết mặt hàng tồn (id = kho_nguyên liệu).</summary>
        public Task<IResult<InventoryItemOverviewModel>> GetItemOverview(string? id);
        /// <summary>T16: tính lại tồn từ sổ cái (chỉ admin).</summary>
        public Task<IResult<InventoryRebuildModel>> RebuildBalance(InventoryRebuildRequest request);
    }
}
