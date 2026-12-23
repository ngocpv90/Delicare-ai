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
    public interface IPurchaseOrderService
    {
        public Task<IResults<PurchaseOrderViewModel>> GetAll(PurchaseOrderSearchRequest request);
        public Task<IResult<bool>> Save(PurchaseOrderRequest request, string typeSave);
        public IResults<PurchaseOrder> GetAllData();
        public Task<IResult<PurchaseOrder>> GetById(Guid id);
        /// <summary>T15: chi tiết PO (dòng + đã nhận / đang chờ / còn lại, phiếu nhập, yêu cầu duyệt, thao tác được phép).</summary>
        public Task<IResult<PurchaseOrderDetailModel>> GetDetail(Guid id);
        /// <summary>UI-6 (D-80): trang chi tiết toàn màn – chi tiết + yêu cầu duyệt mới nhất + tiến độ nhận + phiếu nhập kèm QC.</summary>
        public Task<IResult<PurchaseOrderOverviewModel>> GetOverview(Guid id);
        /// <summary>T15: sửa toàn bộ dòng PO Nháp, tính lại tổng tiền.</summary>
        public Task<IResult<PurchaseOrderDetailModel>> UpdateLines(PurchaseOrderUpdateLinesRequest request);
        /// <summary>T15: Nháp → Chờ duyệt (ApprovalRequest PURCHASE_ORDER) hoặc tự duyệt dưới ngưỡng cấu hình.</summary>
        public Task<IResult<PurchaseOrderDetailModel>> Submit(PurchaseActionRequest request);
        /// <summary>T15: duyệt / từ chối qua engine T12.</summary>
        public Task<IResult<bool>> Decide(PurchaseActionRequest request, bool approve);
        public Task<IResult<PurchaseOrderDetailModel>> Send(PurchaseActionRequest request);
        public Task<IResult<PurchaseOrderDetailModel>> Cancel(PurchaseCancelRequest request);
        public Task<IResult<PurchaseOrderDetailModel>> Close(PurchaseActionRequest request);
        /// <summary>MH-1.6 (D-217 c): hẹn lại ngày giao (lý do bắt buộc).</summary>
        public Task<IResult<PurchaseOrderDetailModel>> Reschedule(PurchaseOrderRescheduleRequest request);
        /// <summary>T15: in Đơn đặt hàng NCC (.xlsx).</summary>
        public Task<IResult<byte[]>> ExportOrder(Guid id);
        /// <summary>T15 (handler duyệt): nội dung được duyệt (hash), tiêu đề hộp duyệt, thực thi quyết định (trong transaction của engine).</summary>
        public Task<string?> BuildApprovalStateAsync(Guid id);
        public Task<string?> DescribeAsync(Guid id);
        /// <summary>T15.1: mục quyền duyệt của PO – scm-po-director nếu tổng ≥ ngưỡng GĐ, còn lại scm-po.</summary>
        public Task<string> ApprovalScreenIdAsync(Guid id);
        /// <summary>BE2.3: các cấp duyệt của PO theo ngưỡng (D-11 mặc định 1 cấp; <c>PurchaseOrderDirectorTwoLevel</c> = scm-po → scm-po-director).</summary>
        public Task<IReadOnlyList<string>> ApprovalStepScreenIdsAsync(Guid id);
        public Task<string?> ApplyDecisionAsync(Guid id, bool approved, string? note);
        /// <summary>T15: cập nhật trạng thái nhận hàng sau khi ghi sổ phiếu nhập (trong transaction của GoodsReceipt/Post).</summary>
        public Task RefreshReceiptStatusAsync(Guid id);
        /// <summary>PREP-2.1: đóng đơn mua "Nhận một phần" chỉ còn số lẻ (chạy thử mặc định).</summary>
        public Task<IResult<PurchaseOrderSettleModel>> SettleRemainders(PrepRepairRequest request);
        /// <summary>UI-6.18 D (D-99): Chọn nhà cung cấp, lập PO từ lựa chọn, gửi nhiều PO.</summary>
        public Task<IResult<AppDelicare.Model.Model.SupplierPickBoardModel>> GetSupplierPickBoard(AppDelicare.Model.Model.SupplierPickBoardRequest request);
        public Task<IResult<AppDelicare.Model.Model.PurchaseRequestConvertResultModel>> CreateFromPick(AppDelicare.Model.Request.Custom.PurchasePickCreateRequest request);
        public Task<IResult<int>> SendMany(AppDelicare.Model.Request.Custom.PurchaseOrderSendManyRequest request);
        public Task<IResult<AppDelicare.Model.Model.PurchaseOrderSendTextModel>> GetSendText(Guid id);
        public Task<IResult<PurchaseOrderDetailModel>> MarkSent(AppDelicare.Model.Request.Custom.PurchaseOrderMarkSentRequest request);
        public Task<IResult<PurchaseOrderDetailModel>> MarkSupplierConfirmed(PurchaseActionRequest request);
        public Task<IResult<PurchaseOrderDetailModel>> DecreaseLine(AppDelicare.Model.Request.Custom.PurchaseOrderLineDecreaseRequest request);
        public Task<IResult<AppDelicare.Model.Model.PurchaseSendBoardModel>> GetSendBoard();
        public Task<IResult<AppDelicare.Model.Model.PurchaseOrderSendTextModel>> GetGroupSendText(List<Guid> ids);
        public Task<IResult<(byte[] File, string Name)>> ExportGroup(List<Guid> ids);
        public Task<IResult<int>> MarkSentGroup(AppDelicare.Model.Request.Custom.PurchaseSendGroupRequest request);
        public Task<IResult<PurchaseOrderDetailModel>> SupplierShort(AppDelicare.Model.Request.Custom.PurchaseSupplierShortRequest request);
    }
}
