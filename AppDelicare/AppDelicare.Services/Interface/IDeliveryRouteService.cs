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
    public interface IDeliveryRouteService
    {
        public Task<IResults<DeliveryRouteViewModel>> GetAll(DeliveryRouteSearchRequest request);
        public Task<IResult<bool>> Save(DeliveryRouteRequest request, string typeSave);
        public IResults<DeliveryRoute> GetAllData();
        public Task<IResult<DeliveryRoute>> GetById(Guid id);

        // T19 (Pilot P8) – chuyến xe CX-, nhiệt độ giao ≥ 60 °C, xuất phát.
        public Task<IResult<DeliveryBoardModel>> GetBoard(DeliveryDateRequest request);
        /// <summary>BOT-1.5b: chuyến của chính tài xế (DriverId = nhân viên của tài khoản) trong ngày giao.</summary>
        public Task<IResult<DeliveryBoardModel>> GetMine(DateTime? deliveryDate);
        public Task<IResults<DeliveryReadyOrderModel>> GetReadyOrders(DeliveryDateRequest request);
        public Task<IResult<DeliveryRouteDetailModel>> GetDetail(Guid id);
        /// <summary>UI-6 (D-80): trang chi tiết toàn màn (…/GetOverview).</summary>
        public Task<IResult<DeliveryRouteOverviewModel>> GetOverview(Guid id);
        public Task<IResult<DeliveryRouteDetailModel>> Create(DeliveryRouteCreateRequest request);
        public Task<IResult<DeliveryRouteDetailModel>> RecordTemperature(DeliveryTemperatureRequest request);
        public Task<IResult<DeliveryRouteDetailModel>> Dispatch(DeliveryRouteDispatchRequest request);
        /// <summary>BOT-3.2 (D-72): đổi xe / tài xế của chuyến chưa xuất phát.</summary>
        public Task<IResult<DeliveryRouteDetailModel>> Reassign(DeliveryRouteReassignRequest request);
        public Task<IResult<byte[]>> ExportDeliveryNote(Guid id);

        // BE2.1 – lập chuyến nhiều xe theo khu vực, đổi thứ tự điểm dừng, xếp hàng lên xe.
        public Task<IResult<DeliveryRoutePlanModel>> Plan(DeliveryRoutePlanRequest request);
        /// <summary>GH-2.5 (D-199 j): xem trước lập chuyến giống lần trước cùng ca (không ghi).</summary>
        public Task<IResult<DeliveryRouteCopyModel>> GetCopyPreview(DeliveryRouteCopyRequest request);
        /// <summary>GH-2.5 (D-199 j): lập chuyến giống lần trước cùng ca.</summary>
        public Task<IResult<DeliveryRouteCopyModel>> CreateFromPrevious(DeliveryRouteCopyRequest request);
        /// <summary>GH-1.1 ⑨: chuyển đổi một lần chuyến / đơn giao cũ của 1 ngày sang giao theo ca.</summary>
        public Task<IResult<DeliveryShiftConvertModel>> ConvertToShifts(DeliveryShiftConvertRequest request);
        public Task<IResult<DeliveryRouteDetailModel>> UpdateStops(DeliveryRouteStopsRequest request);
        public Task<IResult<DeliveryLoadModel>> Load(DeliveryRouteLoadRequest request);
        /// <summary>UI-6.34 (D-115): bảng điều phối chuyến × điểm giao.</summary>
        public Task<IResult<AppDelicare.Model.Model.DispatchBoardModel>> GetDispatchBoard(DateTime? date);
        public Task<IResult<AppDelicare.Model.Model.DeliveryOrderActionModel>> MovePoint(AppDelicare.Model.Model.DispatchMovePointRequest request);
        public Task<string?> AutoPlanAfterLockAsync(DateTime date);
        /// <summary>GV-2.4: sinh chuyến của ngày từ kế hoạch giao vận đã công bố (null = ngày không có kế hoạch).</summary>
        public Task<string?> GenerateFromPlanAsync(DateTime date);
        public Task<int> RemindDispatchAsync(DateTime now);
        /// <summary>UI-6.35 (D-116): Theo dõi giao hàng.</summary>
        public Task<IResult<AppDelicare.Model.Model.TrackBoardModel>> GetTrackBoard(DateTime? date, Guid? driverId = null);
        public Task<IResult<AppDelicare.Model.Model.TrackBoardModel>> GetMyTrack(DateTime? date);
        public Task<IResult<AppDelicare.Model.Model.TrackBoardModel>> GetBook(DateTime? from, DateTime? to, Guid? shiftId);
        public Task<IResult<AppDelicare.Model.Model.DeliveryBookCountModel>> GetBookCounts(DateTime? from, DateTime? to);
        public Task<IResult<List<AppDelicare.Model.Model.PodBookRowModel>>> GetPodBook(AppDelicare.Model.Model.PodBookRequest request);
        public Task<int> RemindLateStopsAsync(DateTime now);
        /// <summary>GV-1.1 (D-213 f): tài xế nhận suất lên xe (đếm số trên xe).</summary>
        public Task<IResult<DeliveryRouteDetailModel>> Pick(DeliveryRoutePickRequest request);
        /// <summary>GV-1.1 (D-213 k): kết thúc chuyến – điểm chưa giao cần lý do.</summary>
        public Task<IResult<DeliveryRouteDetailModel>> Finish(DeliveryRouteFinishRequest request);
        /// <summary>GV-1.3 (D-213 j): khay chờ thu theo điểm giao.</summary>
        public Task<IResult<List<TrayPendingModel>>> GetTrayPending(Guid? driverId = null);
        public Task<IResult<List<TrayPendingModel>>> GetMyTrayPending();
        public Task<IResult<bool>> AssignTrayPending(TrayPendingAssignRequest request);
    }
}
