namespace AppDelicare.Model.Model
{
    /// <summary>UI-6.34 (D-115): "Điều phối giao hàng" – cột = chuyến + "Chưa gán chuyến", thẻ = điểm giao (DeliveryRoute/GetDispatchBoard).</summary>
    public class DispatchBoardModel
    {
        public DateTime Date { get; set; }
        public int RoutesReady { get; set; }
        public int PointsComplete { get; set; }
        public int PointsTotal { get; set; }
        public List<DispatchRouteModel> ListRoute { get; set; } = [];
        public List<DispatchPointModel> ListUnassigned { get; set; } = [];
        /// <summary>UI-6.35 (D-116): điểm giao thất bại – gán chuyến khác.</summary>
        public List<DispatchPointModel> ListRedeliver { get; set; } = [];
        /// <summary>GH-1.2: ca có hàng trong ngày (thứ tự giờ bắt đầu) – nút chọn ca.</summary>
        public List<DispatchShiftModel> ListShift { get; set; } = [];
    }

    /// <summary>GH-1.2: 1 ca của ngày giao.</summary>
    public class DispatchShiftModel
    {
        public Guid Id { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        public TimeSpan? StartTime { get; set; }
        public TimeSpan? EndTime { get; set; }
        public int RouteCount { get; set; }
        public int PointCount { get; set; }
        /// <summary>GH-2.5: số (đơn hàng × ca) đã chốt nhưng chưa có đơn giao – chờ lập chuyến (tắt tự lập chuyến sau chốt / đơn chốt muộn).</summary>
        public int WaitingCount { get; set; }
    }

    public class DispatchRouteModel
    {
        public Guid Id { get; set; }
        public string? RouteNo { get; set; }
        public string? Name { get; set; }
        public string? VehicleName { get; set; }
        public string? DriverName { get; set; }
        public DateTime? PlannedStart { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        public int PointsComplete { get; set; }
        public bool CanLoad { get; set; }
        public bool Loaded { get; set; }
        public Guid? VehicleId { get; set; }
        public Guid? DriverId { get; set; }
        /// <summary>GH-1.1: ca của chuyến / điểm (DeliveryOrder.ShiftId; trống = chuyến cũ cả ngày).</summary>
        public Guid? ShiftId { get; set; }
        public string? ShiftName { get; set; }
        /// <summary>GH-2.1 ⑥ (D-198 e): yêu cầu "Xếp xe chưa đủ hàng" (DELIVERY_LOAD_SHORT) mới nhất của chuyến – PENDING (Chờ duyệt xếp) / APPROVED (Đã duyệt xếp) / REJECTED; trống = chưa gửi. Chỉ đọc.</summary>
        public string? LoadApproval { get; set; }
        public string? LoadApprovalName { get; set; }
        public string? LoadApprovalNo { get; set; }
        public List<DispatchPointModel> ListPoint { get; set; } = [];
    }

    public class DispatchPointModel
    {
        public Guid DeliveryOrderId { get; set; }
        public Guid OrderId { get; set; }
        public string? DeliveryNumber { get; set; }
        public string? CustomerName { get; set; }
        public string? LocationName { get; set; }
        public decimal Meals { get; set; }
        public DateTime PlannedTime { get; set; }
        public bool Complete { get; set; }
        public List<string> ListMissing { get; set; } = [];
        /// <summary>GH-1.1: ca của chuyến / điểm (DeliveryOrder.ShiftId; trống = chuyến cũ cả ngày).</summary>
        public Guid? ShiftId { get; set; }
        public string? ShiftName { get; set; }
        /// <summary>GV-1.7 (D-213 e): nhãn "Đơn đổi a → b" còn mở (null = không đổi).</summary>
        public string? OrderChange { get; set; }
    }

    /// <summary>UI-6.34: chuyển điểm giao sang chuyến khác.</summary>
    public class DispatchMovePointRequest
    {
        public Guid DeliveryOrderId { get; set; }
        public Guid DeliveryRouteId { get; set; }
    }
}
