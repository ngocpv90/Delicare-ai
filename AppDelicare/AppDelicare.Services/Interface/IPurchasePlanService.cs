using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;

namespace AppDelicare.Services.Interface
{
    /// <summary>UI-6.51 (D-137): kế hoạch mua tự động – job lập / cập nhật đề nghị theo hạn đặt, duyệt theo rủi ro, tự gửi NCC; màn "Kế hoạch mua".</summary>
    public interface IPurchasePlanService
    {
        Task<IResult<PurchasePlanBoardModel>> GetBoard(PurchasePlanBoardRequest request);
        Task<IResult<PurchasePlanCellDetailModel>> GetCell(PurchasePlanCellRequest request);
        /// <summary>Chạy ngay đúng luồng job (phần đến hạn / một ô "Đặt ngay").</summary>
        Task<IResult<PurchasePlanRunResultModel>> Run(PurchasePlanRunRequest request);
        Task<IResult<bool>> OverrideSubstitute(PurchasePlanOverrideSubstituteRequest request);
        Task<IResult<bool>> OverrideSplit(PurchasePlanOverrideSplitRequest request);
        /// <summary>Job 14:00 / 20:15 (<paramref name="first"/> = lần 14:00 – báo nguyên liệu tới hạn chưa có đơn mua).</summary>
        Task<PurchasePlanRunResultModel> RunJobAsync(bool first);
        /// <summary>Job giờ gửi NCC (KD-1.6): nhắc Mua hàng gửi đơn mua Đã duyệt của kế hoạch mua (sao chép tin + ghi đã gửi; kênh LOG giả lập); NCC chưa xác nhận sát giờ giao → bot.</summary>
        Task<(int Reminded, int Simulated, int Unconfirmed)> SendDueAsync();
        /// <summary>KD-1.7 s2: lần chạy 19:30 – bổ sung trước giờ chốt NCC + nhắc gửi + đề xuất giảm dòng đơn mua đã gửi.</summary>
        Task<PurchasePlanRunResultModel> RunSupplementAsync();
        /// <summary>Nhắc gửi các đơn mua Đã duyệt lập từ một đề nghị (sau giờ gửi gọi ngay khi duyệt) – trả số đơn đã nhắc.</summary>
        Task<int> SendForRequestAsync(Guid purchaseRequestId);
        /// <summary>SCB-3.2 (D-161 f): tab Đơn tuần – tuần giao theo NCC × ngày (chưa chốt = xem trước), đơn phát sinh, chỉ số.</summary>
        Task<IResult<PurchaseWeeklyOrderModel>> GetWeeklyOrder(PurchaseWeeklyOrderRequest request);
        /// <summary>SCB-3.2: "Chốt đơn tuần ngay" (trước giờ chốt) – cùng luồng job.</summary>
        Task<IResult<PurchaseWeeklyLockResultModel>> LockWeek(PurchaseWeeklyOrderRequest request);
        /// <summary>SCB-3.2: job giờ Purchase:WeeklyCutoff – chốt đơn tuần sau (đã chốt / chưa tới giờ / tắt → bỏ qua).</summary>
        Task<(bool Done, string Summary)> LockWeekJobAsync();
        /// <summary>SCB-3.2: ghi đã gửi NCC cho các đơn tuần Đã duyệt (hàng loạt, theo NCC hoặc tất cả).</summary>
        Task<IResult<int>> MarkWeekSent(PurchaseWeeklyMarkSentRequest request);
        Task<IResult<byte[]>> ExportWeek(PurchaseWeeklyOrderRequest request);
        Task<IResult<PurchaseWeekPlanModel>> GetWeekPlan(PurchaseWeekPlanRequest request);
        /// <summary>MH-1.2 (D-217 b): tab Nguyên liệu ở Đăng ký suất tuần / Đơn hàng theo ngày.</summary>
        Task<IResult<MaterialGapModel>> GetMaterialShortage(MaterialGapRequest request);
        Task<IResult<PurchaseSlipDraftModel>> GetSlipDraft(PurchaseSlipDraftRequest request);
        /// <summary>MH-1.4: thêm dòng trang Lập phiếu (nguyên liệu × ngày, NCC + giá + căn cứ).</summary>
        Task<IResult<PurchaseSlipRowsModel>> GetSlipRows(PurchaseSlipRowsRequest request);
        /// <summary>PM-1.6: ô thiếu ngày giao mai chưa lên phiếu (còn trước giờ chốt) – thẻ Việc của tôi.</summary>
        Task<List<(string? Ingredient, decimal Short, string? Unit)>> TomorrowGapAsync();
        /// <summary>SCB-3.3b (D-162 i): điều chỉnh % dự kiến theo khách × tuần (lý do bắt buộc; 0 = bỏ).</summary>
        Task<IResult<bool>> SetForecastAdjust(PurchaseWeeklyAdjustRequest request);
    }
}
