using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;

namespace AppDelicare.Services.Interface
{
    /// <summary>
    /// GV-2 / GV-3 (D-213 b, c, p3): kế hoạch giao vận tuần (chi tiết ngày × ca) + tuyến cố định + gợi ý khoảng cách / san tải.
    /// Mọi cảnh báo KHÔNG chặn; kế hoạch chưa duyệt / chưa công bố không chặn lập chuyến tay hay tự lập theo khu vực.
    /// </summary>
    public interface IDeliveryPlanService
    {
        Task<IResults<DeliveryPlanWeekModel>> GetWeeks(DateTime? from);

        Task<IResult<DeliveryPlanDetailModel>> GetDetail(Guid id);

        Task<IResult<DeliveryPlanDetailModel>> Create(DeliveryPlanCreateRequest request);

        Task<IResult<DeliveryPlanDetailModel>> SaveTrip(DeliveryPlanTripSaveRequest request);

        Task<IResult<DeliveryPlanDetailModel>> DeleteTrip(Guid id);

        Task<IResult<DeliveryPlanDetailModel>> MoveStop(DeliveryPlanMoveRequest request);

        Task<IResult<DeliveryPlanDetailModel>> OrderStops(DeliveryPlanOrderRequest request);

        Task<IResult<DeliveryPlanDetailModel>> CopyDay(DeliveryPlanCopyRequest request);

        Task<IResult<DeliveryPlanDetailModel>> RebuildCell(DeliveryPlanCellRequest request);

        Task<IResult<DeliveryPlanBalanceModel>> GetBalance(Guid planId, DateTime date, Guid? shiftId);

        Task<IResult<DeliveryPlanDetailModel>> ApplyBalance(DeliveryPlanCellRequest request);

        Task<IResult<DeliveryPlanDetailModel>> SyncOrders(DeliveryPlanActionRequest request);

        Task<IResult<DeliveryPlanDetailModel>> Submit(DeliveryPlanActionRequest request);

        Task<IResult<DeliveryPlanDetailModel>> Recall(DeliveryPlanActionRequest request);

        Task<IResult<DeliveryPlanDetailModel>> Publish(DeliveryPlanActionRequest request);

        Task<IResult<DriverWeekModel>> GetMyWeek(DateTime? weekStart);

        Task<IResults<DeliveryTemplateModel>> GetTemplates();

        Task<IResult<DeliveryTemplateModel>> SaveTemplate(DeliveryTemplateSaveRequest request);

        Task<IResult<bool>> DeleteTemplate(Guid id);

        /// <summary>Duyệt (handler): đổi trạng thái, không commit – engine commit.</summary>
        Task<string?> ApplyDecisionAsync(Guid id, string decision, Guid actorUserId);
    }
}
