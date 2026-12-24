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
    public interface IPurchaseRequestService
    {
        public Task<IResults<PurchaseRequestViewModel>> GetAll(PurchaseRequestSearchRequest request);
        public Task<IResult<bool>> Save(PurchaseRequestRequest request, string typeSave);
        public IResults<PurchaseRequest> GetAllData();
        public Task<IResult<PurchaseRequest>> GetById(Guid id);
        /// <summary>T15: chi tiết đề nghị mua (dòng + NCC gợi ý + tiền ước tính + PO đã lập).</summary>
        public Task<IResult<PurchaseRequestDetailModel>> GetDetail(Guid id);
        /// <summary>UI-6 (D-80): trang chi tiết toàn màn – chi tiết + yêu cầu duyệt mới nhất + người đề nghị + độ phủ NCC.</summary>
        public Task<IResult<PurchaseRequestOverviewModel>> GetOverview(Guid id);
        /// <summary>T15 (spec 7.2 convert-to-po): lập PO Nháp theo NCC gợi ý, đề nghị → Converted.</summary>
        public Task<IResult<PurchaseRequestConvertResultModel>> ConvertToPurchaseOrder(PurchaseRequestConvertRequest request);
        /// <summary>T15: hủy đề nghị Nháp / Đã duyệt (lý do bắt buộc).</summary>
        public Task<IResult<PurchaseRequestDetailModel>> Cancel(PurchaseCancelRequest request);

        // BE2.3 (D-46) – duyệt đề nghị mua 2 cấp qua engine (PURCHASE_REQUEST).
        public Task<IResult<PurchaseRequestDetailModel>> Submit(PurchaseActionRequest request);
        public Task<IResult<bool>> Decide(PurchaseActionRequest request, bool approve);
        public Task<string?> BuildApprovalStateAsync(Guid id);
        public Task<string?> DescribeAsync(Guid id);
        public Task<string?> ApplyDecisionAsync(Guid id, bool approved, string? note);

        // PM-1 (D-180 c, d): phiếu mua – lập từ kế hoạch mua tuần, danh sách / chi tiết, duyệt cả phiếu hoặc từng NCC × ngày giao.
        public Task<IResult<AppDelicare.Model.Model.PurchaseSlipDetailModel>> CreateSlip(AppDelicare.Model.Request.Custom.PurchaseSlipCreateRequest request);
        public Task<IResults<AppDelicare.Model.Model.PurchaseSlipRowModel>> GetSlips(AppDelicare.Model.Request.Custom.PurchaseSlipSearchRequest request);
        /// <summary>MH-1.6 (D-217 c): số trên tab màn Mua hàng (Tất cả / Chờ duyệt / Cần gửi NCC / NCC trễ hẹn).</summary>
        public Task<IResult<AppDelicare.Model.Model.PurchaseSlipTabsModel>> GetSlipTabs();
        /// <summary>MH-1.8 (D-217 j): đề nghị mua hàng của kho + trạng thái theo chuỗi (tab Đề nghị từ kho / Việc kho hôm nay).</summary>
        public Task<IResult<AppDelicare.Model.Model.StoreRequestListModel>> GetStoreRequests(AppDelicare.Model.Model.StoreRequestSearchRequest request);
        /// <summary>MH-1.8: kinh doanh từ chối đề nghị của kho (bắt buộc lý do, báo người gửi).</summary>
        public Task<IResult<AppDelicare.Model.Model.StoreRequestListModel>> RejectStoreRequest(AppDelicare.Model.Model.StoreRequestRejectRequest request);
        public Task<IResult<AppDelicare.Model.Model.PurchaseSlipDetailModel>> GetSlip(Guid id);
        /// <summary>MUA-01.2: phiếu mua có dòng bất thường → câu yêu cầu lý do khi duyệt; bình thường → null.</summary>
        public Task<string?> ApproveNoteRequiredAsync(Guid id);

        public Task<IResult<AppDelicare.Model.Model.PurchaseSlipDetailModel>> DecideSlip(AppDelicare.Model.Request.Custom.PurchaseSlipDecideRequest request);
        /// <summary>UI-6.18 (D-99): tạo kèm dòng, sửa dòng (Nháp), gợi ý NCC từng dòng, tự lập đơn mua sau khi duyệt cấp cuối.</summary>
        public Task<IResult<AppDelicare.Model.Model.PurchaseRequestDetailModel>> CreateWithLines(AppDelicare.Model.Request.Custom.PurchaseRequestCreateRequest request);
        public Task<IResult<AppDelicare.Model.Model.PurchaseRequestDetailModel>> UpdateLines(AppDelicare.Model.Request.Custom.PurchaseRequestUpdateLinesRequest request);
        public Task<IResults<AppDelicare.Model.Model.SupplierPickLineModel>> GetSupplierSuggestion(AppDelicare.Model.Request.Custom.SupplierSuggestRequest request);
        public Task<string?> AutoCreatePoAsync(Guid purchaseRequestId);

        /// <summary>UI-6.51 (D-137 c): số cấp duyệt – đề nghị lập tay 2 cấp (L1 → L2); đề nghị do kế hoạch mua lập vượt định mức 1 cấp Trưởng mua hàng, tổng ≥ ngưỡng Giám đốc thêm COO.</summary>
        public Task<IReadOnlyList<string>> ApprovalStepScreenIdsAsync(Guid id);
    }
}
