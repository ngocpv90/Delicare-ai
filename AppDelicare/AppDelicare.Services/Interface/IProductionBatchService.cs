using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using System;
using System.Threading.Tasks;

namespace AppDelicare.Services.Interface
{
    public partial interface IProductionBatchService
    {
        public Task<IResults<ProductionBatchViewModel>> GetAll(ProductionBatchSearchRequest request);
        public Task<IResult<bool>> Save(ProductionBatchRequest request, string typeSave);
        /// <summary>QA-1.1 (D-190 j): mẻ Chờ QC (không giữ) → tự Đạt nếu đủ điều kiện (chạy thử / thật).</summary>
        public Task<IResult<QcReleasePendingModel>> ReleaseQcPending(bool dryRun);
        public IResults<ProductionBatch> GetAllData();
        public Task<IResult<ProductionBatch>> GetById(Guid id);
        /// <summary>BE2.1 (spec 7.5 trace – chiều ngược từ mẻ).</summary>
        public Task<IResult<AppDelicare.Model.Model.TraceModel>> Trace(Guid id);
        // T17 (Pilot P7): bảng mẻ, chi tiết, xuất NL cho mẻ (FEFO), bắt đầu / xong, nhiệt độ lõi, lưu mẫu, sản lượng, hao hụt, QC đạt / giữ / loại, đóng gói, in Phiếu sản xuất.
        public Task<IResult<ProductionBoardModel>> GetBoard(ProductionBoardRequest request);
        // SCB-2.3 / 2.4b: Bếp hôm nay
        public Task<IResult<KitchenTodayModel>> GetKitchenToday(ProductionBoardRequest request);
        /// <summary>SX-1.3: Sổ sản xuất (prod-book) – mẻ · sản lượng · hao hụt suất · lệnh SX theo khoảng ngày.</summary>
        public Task<IResult<ProductionBookModel>> GetBook(ProductionBookRequest request);
        public Task<IResult<byte[]>> ExportBook(ProductionBookRequest request);
        public Task<IResult<KitchenReceiveModel>> GetKitchenReceive(Guid id);
        public Task<IResult<KitchenReceiveResultModel>> KitchenReceive(KitchenReceiveRequest request);
        public Task<IResult<string>> DeclareLeftover(KitchenLeftoverDeclareRequest request);
        public Task<IResult<ProductionBatchDetailModel>> GetDetail(Guid id);
        /// <summary>UI-6 (D-80): trang chi tiết toàn màn (…/GetOverview).</summary>
        public Task<IResult<ProductionBatchOverviewModel>> GetOverview(Guid id);
        // BE2.4 (T17 công đoạn theo tổ): bắt đầu / xong công đoạn, tiến độ bếp theo tổ.
        public Task<IResult<ProductionBatchDetailModel>> StartStage(AppDelicare.Model.Request.Custom.ProductionStageRequest request);
        public Task<IResult<ProductionBatchDetailModel>> FinishStage(AppDelicare.Model.Request.Custom.ProductionStageRequest request);
        public Task<IResult<ProductionStageBoardModel>> GetStageBoard(AppDelicare.Model.Request.Custom.ProductionStageBoardRequest request);
        public Task<IResult<MaterialIssueDetailModel>> CreateMaterialIssue(ProductionBatchIssueRequest request);
        /// <summary>UI-6.56 (D-154): tab Nguyên liệu &amp; xuất kho.</summary>
        public Task<IResult<BatchMaterialBoardModel>> GetMaterialBoard(Guid id);
        public Task<IResult<BatchMaterialCostModel>> GetMaterialCost(Guid id);
        public Task<IResult<BatchIssueShortageResult>> IssueShortage(BatchIssueShortageRequest request);
        /// <summary>XK-1 (D-195 e): Bếp hôm nay › Xin xuất thêm.</summary>
        public Task<IResult<BatchIssueShortageResult>> RequestExtra(BatchExtraRequest request);
        /// <summary>XK-1 (D-195 d): kiểm mẻ + vượt định mức cho phiếu Bổ sung.</summary>
        public Task<BatchExtraCheckModel?> ExtraCheckAsync(Guid batchId, IEnumerable<(Guid IngredientId, decimal Quantity)> lines, Guid? excludeIssueId = null);
        public Task<IResult<ProductionBatchDetailModel>> Start(ProductionBatchStartRequest request);
        public Task<IResult<ProductionBatchDetailModel>> Finish(ProductionBatchFinishRequest request);
        public Task<IResult<ProductionBatchDetailModel>> Complete(AppDelicare.Model.Model.ProductionBatchCompleteRequest request);
        public Task<IResult<AppDelicare.Model.Model.ProductionBatchStartManyModel>> StartMany(AppDelicare.Model.Model.ProductionBatchStartManyRequest request);
        public Task<IResult<ProductionBatchDetailModel>> RecordCoreTemperature(ProductionBatchTemperatureRequest request);
        public Task<IResult<ProductionBatchDetailModel>> RecordSampleRetained(ProductionBatchSampleRequest request);
        public Task<IResult<ProductionBatchDetailModel>> RecordOutput(ProductionBatchOutputRequest request);
        public Task<IResult<ProductionBatchDetailModel>> RecordWaste(ProductionBatchWasteRequest request);
        /// <summary>BOT-3.3 (D-72): nấu thêm – mẻ bổ sung cùng lệnh / món với mẻ gốc.</summary>
        public Task<IResult<ProductionBatchDetailModel>> CreateExtra(ProductionBatchExtraRequest request);
        public Task<IResult<ProductionBatchDetailModel>> Release(ProductionActionRequest request);
        public Task<IResult<ProductionBatchDetailModel>> Hold(ProductionActionRequest request);
        public Task<IResult<ProductionBatchDetailModel>> Reject(ProductionActionRequest request);
        public Task<IResult<ProductionBatchDetailModel>> Pack(ProductionActionRequest request);
        public Task<IResult<byte[]>> ExportProductionSheet(Guid id);
    }
}
