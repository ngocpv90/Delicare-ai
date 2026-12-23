namespace AppDelicare.Model.Model
{
    /// <summary>UI-6.35 (D-116): thu khay kỳ trước khi bàn giao (DeliveryStop/Deliver ListReturn).</summary>
    public class DeliveryReturnItem
    {
        public string? PackagingType { get; set; }
        public int ReturnedQty { get; set; }
        public int DamagedQty { get; set; }
    }

    /// <summary>UI-6.35: dữ liệu form "Bàn giao" của tài xế (DeliveryStop/GetHandover).</summary>
    public class StopHandoverModel
    {
        public Guid StopId { get; set; }
        /// <summary>GV-1.7 (D-213 e): nhãn "Đơn đổi a → b" còn mở của điểm – tài xế thấy ngay lúc giao.</summary>
        public string? OrderChange { get; set; }
        /// <summary>GH-2.2 (D-198 f): đơn giao của điểm – tải ảnh bàn giao (DocumentFile Resource = DeliveryOrder).</summary>
        public Guid DeliveryOrderId { get; set; }
        /// <summary>DRV-TRACK-1: số đơn giao + số đơn hàng – tài xế đối chiếu với phiếu giấy ngay trên hộp bàn giao.</summary>
        public string? DeliveryNumber { get; set; }
        public string? OrderNumber { get; set; }
        public string? CustomerName { get; set; }
        public string? LocationName { get; set; }
        public decimal PlannedMeals { get; set; }
        /// <summary>GV-1.2: số suất của điểm đã nhận lên xe (DeliveryLoading.LoadedQty) – giao không quá số này.</summary>
        public decimal? LoadedMeals { get; set; }
        /// <summary>GV-1 A17: danh bạ người nhận của điểm (liên hệ + người đã nhận trước đây).</summary>
        public List<string> ListReceiver { get; set; } = [];
        public string? ContactName { get; set; }
        public string? ContactPhone { get; set; }
        public string? DefaultPackagingType { get; set; }
        /// <summary>FIX-E2E-1.4 (#28): ngưỡng nhiệt độ bàn giao (°C) – dưới ngưỡng form hiện ô Hành động khắc phục.</summary>
        public decimal TempMinC { get; set; }
        /// <summary>FIX-E2E-1.4 (#29): số khay / hộp gợi ý để lại = suất × định mức (PackagingUnitsPerMeal).</summary>
        public decimal PackagingUnitsPerMeal { get; set; }
        public List<StopTrayModel> ListTray { get; set; } = [];
    }

    public class StopTrayModel
    {
        public string PackagingType { get; set; } = string.Empty;
        public string? Label { get; set; }
        /// <summary>Số khay còn ở khách (sổ bao bì) – điền sẵn số thu.</summary>
        public decimal AtCustomer { get; set; }
    }

    /// <summary>UI-6.35: "Theo dõi giao hàng" – mỗi dòng một chuyến + dải điểm (DeliveryRoute/GetTrackBoard).</summary>
    public class TrackBoardModel
    {
        public DateTime Date { get; set; }
        public int RoutesInTransit { get; set; }
        public int PointsDelivered { get; set; }
        public int PointsTotal { get; set; }
        public int PointsLate { get; set; }
        public int PointsFailed { get; set; }
        public List<TrackRouteModel> ListRoute { get; set; } = [];
    }

    public class TrackRouteModel
    {
        public Guid Id { get; set; }
        public string? RouteNo { get; set; }
        public string? VehicleName { get; set; }
        public string? DriverName { get; set; }
        public Guid? DriverId { get; set; }
        public DateTime? PlannedStart { get; set; }
        public DateTime? ActualStart { get; set; }
        public decimal? DispatchTemperature { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        public string? LastPosition { get; set; }
        public DateTime? LastPositionAt { get; set; }
        /// <summary>GH-1.1: ca của chuyến / điểm (DeliveryOrder.ShiftId; trống = chuyến cũ cả ngày).</summary>
        public Guid? ShiftId { get; set; }
        public string? ShiftName { get; set; }
        /// <summary>GH-2.1 ⑦: ngày giao của chuyến (Sổ giao hàng đọc theo khoảng ngày).</summary>
        public DateTime DeliveryDate { get; set; }
        /// <summary>GV-1.1: tài xế đã nhận suất (sự kiện PICKED sau lần xếp xe cuối) + tổng suất nhận đi.</summary>
        public bool Picked { get; set; }
        public decimal? PickedMeals { get; set; }
        public DateTime? PickedAt { get; set; }
        /// <summary>GV-1: tổng suất đã xếp lên xe (DeliveryLoading).</summary>
        public decimal LoadedMeals { get; set; }
        public DateTime? ActualEnd { get; set; }
        /// <summary>GV-1 (D-213 l): số điểm còn khay ở điểm chưa xác nhận xong (chuyến đã giao hết suất mà còn số này = "Đã giao hết – còn chờ khay").</summary>
        public int TrayWaitPoints { get; set; }
        public List<TrackStopModel> ListStop { get; set; } = [];
    }

    public class TrackStopModel
    {
        /// <summary>GV-1.7 (D-213 e): nhãn "Đơn đổi a → b" còn mở.</summary>
        public string? OrderChange { get; set; }
        /// <summary>GV-1.6 (D-213 h): số chênh khi tài xế đếm lại trên xe (đếm thật − đã nhận) + lý do.</summary>
        public decimal? RecountDiff { get; set; }
        public string? RecountReason { get; set; }
        public Guid StopId { get; set; }
        public Guid? DeliveryOrderId { get; set; }
        public int SequenceNo { get; set; }
        public string? CustomerName { get; set; }
        public string? LocationName { get; set; }
        public string? Address { get; set; }
        /// <summary>PLANNED | ARRIVED | DELIVERED | FAILED.</summary>
        public string Status { get; set; } = "PLANNED";
        public bool Late { get; set; }
        public DateTime? PlannedArrival { get; set; }
        public DateTime? ActualArrival { get; set; }
        public DateTime? WindowEnd { get; set; }
        public decimal PlannedMeals { get; set; }
        public decimal? Delivered { get; set; }
        public decimal? Accepted { get; set; }
        public decimal TraysReturned { get; set; }
        public string? FailReason { get; set; }
        /// <summary>GH-2.1 (D-198 f): ảnh phiếu giao của điểm (ProofOfDeliverie.PhotoUrl).</summary>
        public string? PhotoUrl { get; set; }
        /// <summary>GH-2.1 (D-198 f): khay còn ở khách trước ngày giao (giao − thu − thất thoát) – tài xế thu kỳ này.</summary>
        public decimal TraysDue { get; set; }
        /// <summary>GV-1: điểm giao (CustomerDeliveryLocation) + tọa độ (gợi ý "đang gần nhất"; trống thì ẩn).</summary>
        public Guid? LocationId { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        /// <summary>GV-1.1: số suất của điểm đã xếp / tài xế nhận lên xe.</summary>
        public decimal? LoadedMeals { get; set; }
        /// <summary>GV-1.3: khay đang còn ở điểm giao (mọi kỳ, theo PackagingLedger.DeliveryLocationId).</summary>
        public decimal TraysAtPoint { get; set; }
        /// <summary>GV-1.2: điểm đã xác nhận xong khay (không còn khay ở điểm, hoặc đã ghi để lượt sau, hoặc điểm không dùng khay).</summary>
        public bool TrayDone { get; set; }
        public string? TrayLeftReason { get; set; }
        /// <summary>GV-1.4: ảnh biên bản của điểm (giao suất, thu khay, sửa số) – mới nhất trước.</summary>
        public List<TrackPhotoModel> ListPhoto { get; set; } = [];
        /// <summary>GV-1.4: lịch sử cập nhật lại số (mô tả sự kiện CORRECTED).</summary>
        public List<string> ListCorrection { get; set; } = [];
        /// <summary>GV-1.4 (D-213 j): khóa sửa số suất (KD đã xác nhận đối soát) / số khay (bếp đã kiểm).</summary>
        public bool MealsLocked { get; set; }
        public bool TraysLocked { get; set; }
        /// <summary>GV-1.2: lý do khách nhận khác kế hoạch (ghi chú biên nhận).</summary>
        public string? Remark { get; set; }
        public string? ReceiverName { get; set; }
    }

    public class TrackPhotoModel
    {
        public string? Kind { get; set; }
        public string? Url { get; set; }
        public DateTime At { get; set; }
    }

    /// <summary>GV-1.8 (D-213 l): một dòng "Khay chờ thu" – điểm giao còn khay sau khi chuyến đã kết thúc.</summary>
    public class TrayPendingModel
    {
        public Guid LocationId { get; set; }
        public Guid CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public string? LocationName { get; set; }
        public string? Address { get; set; }
        public decimal Trays { get; set; }
        public string? FromRouteNo { get; set; }
        public Guid? FromRouteId { get; set; }
        public Guid? StopId { get; set; }
        public DateTime? Since { get; set; }
        public string? Reason { get; set; }
        public Guid? DriverId { get; set; }
        public string? DriverName { get; set; }
        public bool Overdue { get; set; }
    }

    /// <summary>GH-2b (D-198 g): số đếm trên tab Sổ giao hàng (Chuyến · Giao nhận · Chia suất) cho khoảng ngày – một lần gọi, không tải từng tab.</summary>
    public class DeliveryBookCountModel
    {
        public int Routes { get; set; }
        public int Pods { get; set; }
        public int Packs { get; set; }
    }

    public class PodBookRequest
    {
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public Guid? CustomerId { get; set; }
        public Guid? RouteId { get; set; }
    }

    public class PodBookRowModel
    {
        public Guid Id { get; set; }
        public DateTime? ReceivedAt { get; set; }
        public string? RouteNo { get; set; }
        public string? DeliveryNumber { get; set; }
        public string? CustomerName { get; set; }
        public string? LocationName { get; set; }
        public decimal Delivered { get; set; }
        public decimal Accepted { get; set; }
        public decimal Rejected { get; set; }
        public string? ReceiverName { get; set; }
        public decimal? Temperature { get; set; }
        public string? PhotoUrl { get; set; }
        public string? SignatureUrl { get; set; }
        public Guid DeliveryOrderId { get; set; }
        /// <summary>GV-1.8: suất kế hoạch · tài xế nhận đi · lý do khác kế hoạch · số ảnh biên bản (giao, thu khay, sửa số).</summary>
        public decimal Planned { get; set; }
        public decimal? Loaded { get; set; }
        public string? Remark { get; set; }
        public int PhotoCount { get; set; }
        public List<TrackPhotoModel> ListPhoto { get; set; } = [];
        /// <summary>GV-1.6 (D-213 h): đếm lại trên xe – số chênh (đếm thật − đã nhận) + lý do.</summary>
        public decimal? RecountDiff { get; set; }
        public string? RecountReason { get; set; }
    }

    /// <summary>GV-1.8 (D-213 k): khay theo ĐIỂM GIAO × loại – kỳ trước để lại, giao trong ngày, thu trong ngày, còn ở điểm.</summary>
    public class PackagingLocationRowModel
    {
        public Guid CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public Guid? LocationId { get; set; }
        public string? LocationName { get; set; }
        public string PackagingType { get; set; } = string.Empty;
        public decimal Before { get; set; }
        public decimal OutToday { get; set; }
        public decimal InToday { get; set; }
        public decimal LossToday { get; set; }
        public decimal Remaining { get; set; }
    }
}
