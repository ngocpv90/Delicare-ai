#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;

namespace AppDelicare.Services.Interface
{
    public interface IDeliveryStopService
    {
        public Task<IResults<DeliveryStopViewModel>> GetAll(DeliveryStopSearchRequest request);
        public Task<IResult<bool>> Save(DeliveryStopRequest request, string typeSave);
        public IResults<DeliveryStop> GetAllData();
        public Task<IResult<DeliveryStop>> GetById(Guid id);

        // T19 (Pilot P8) – thực hiện giao tại điểm: đến, bàn giao + POD (nhiệt độ ≥ 60 °C), thất bại.
        public Task<IResult<DeliveryRouteDetailModel>> Arrive(DeliveryStopArriveRequest request);
        public Task<IResult<DeliveryRouteDetailModel>> Deliver(DeliveryStopDeliverRequest request);
        public Task<IResult<DeliveryRouteDetailModel>> Fail(DeliveryStopFailRequest request);
        /// <summary>UI-6.35 (D-116): dữ liệu form bàn giao (số kế hoạch, người liên hệ, khay còn ở khách).</summary>
        public Task<IResult<AppDelicare.Model.Model.StopHandoverModel>> GetHandover(Guid id);
        /// <summary>GV-1.2 (D-213): thu khay tại điểm – một phần / nhiều lần / để lượt sau; bắt buộc ảnh.</summary>
        public Task<IResult<DeliveryRouteDetailModel>> CollectTrays(DeliveryStopTrayRequest request);
        /// <summary>GV-1.2 (D-213 i): cập nhật lại số suất / khay sau khi đã ghi – lý do + ảnh, khóa khi đã đối soát / đã kiểm khay.</summary>
        public Task<IResult<DeliveryRouteDetailModel>> Correct(DeliveryStopCorrectRequest request);
        /// <summary>GV-1.7 (D-213 e): Giữ số kế hoạch / Cập nhật theo đơn cho nhiều điểm có nhãn "Đơn đổi".</summary>
        public Task<IResult<int>> ResolveOrderChange(DeliveryOrderChangeRequest request);
    }
}
