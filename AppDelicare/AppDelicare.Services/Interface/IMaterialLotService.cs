using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using AppDelicare.Model.Request.Custom;
using System;
using System.Threading.Tasks;

namespace AppDelicare.Services.Interface
{
    public partial interface IMaterialLotService
    {
        public Task<IResults<MaterialLotViewModel>> GetAll(MaterialLotSearchRequest request);
        public Task<IResult<bool>> Save(MaterialLotRequest request, string typeSave);
        public IResults<MaterialLot> GetAllData();
        public Task<IResult<MaterialLot>> GetById(Guid id);

        // BE2.1 (spec 7.5) – danh sách lô + truy xuất xuôi.
        public Task<IResults<AppDelicare.Model.Model.MaterialLotListItemModel>> GetList(AppDelicare.Model.Request.Custom.MaterialLotListRequest request);
        public Task<IResult<AppDelicare.Model.Model.TraceModel>> Trace(Guid id);
        /// <summary>UI-6 (D-80): trang chi tiết toàn màn lô – nguồn, tồn theo kho, hạn dùng / chặn xuất, giao dịch kho.</summary>
        public Task<IResult<AppDelicare.Model.Model.MaterialLotOverviewModel>> GetOverview(Guid id);
        /// <summary>T16: tạm giữ lô (Available → OnHold), lý do bắt buộc.</summary>
        public Task<IResult<MaterialLot>> Hold(MaterialLotHoldRequest request);
        /// <summary>T16: mở lô tạm giữ (OnHold → Available).</summary>
        public Task<IResult<MaterialLot>> Release(MaterialLotHoldRequest request);
        /// <summary>BE2.4 (spec 7.5 LotExpiryJob – D-45 thao tác tay): lô hết hạn → Hết hạn + bút toán WASTE toàn bộ tồn; lô sắp hết hạn → cảnh báo.</summary>
        public Task<IResult<AppDelicare.Model.Model.LotExpiryResultModel>> ProcessExpired(MaterialLotExpireRequest request);
        /// <summary>KHO-FIX-1.2 (D-220): QA kết luận lô quá hạn khi đang sơ chế – USE (hạn mới + lý do) / DISCARD (bỏ khỏi phiếu sơ chế + hủy tồn 1 lần).</summary>
        public Task<IResult<bool>> DecideExpiry(MaterialLotExpiryDecideRequest request);
        /// <summary>LOT-TAG-1 (D-152 e): tra lô theo mã / link QR.</summary>
        public Task<IResult<AppDelicare.Model.Model.LotCodeModel>> GetByCode(string? code);
        /// <summary>LOT-TAG-1 (D-152 c, d): nội dung tem lô (xem trước).</summary>
        public Task<IResult<List<AppDelicare.Model.Model.LotLabelModel>>> GetLabels(AppDelicare.Model.Model.LotLabelRequest request);
        /// <summary>LOT-TAG-1 (D-152 c, d): PDF tem lô 50 × 30 mm.</summary>
        public Task<IResult<AppDelicare.Model.Model.FileContentModel>> PrintLabels(AppDelicare.Model.Model.LotLabelRequest request);
        /// <summary>KHO-2.3 (D-164 k): danh sách Chờ in tem / Đã in hôm nay.</summary>
        public Task<IResult<AppDelicare.Model.Model.LabelQueueModel>> GetLabelQueue(string? tab, string? source, Guid? warehouseId, string? keyword);
        public Task<int> CountLabelPendingAsync(Guid userId);
    }
}
