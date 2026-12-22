namespace AppDelicare.Model.Model
{
    /// <summary>GV-2 (D-213 b): 1 dòng danh sách tuần ở màn Kế hoạch giao vận.</summary>
    public class DeliveryPlanWeekModel
    {
        public DateTime WeekStart { get; set; }
        public DateTime WeekEnd { get; set; }
        public Guid? PlanId { get; set; }
        /// <summary>Mã trạng thái (DRAFT / PENDING / RETURNED / APPROVED / PUBLISHED) – trống = chưa lập.</summary>
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        public bool HasUnapplied { get; set; }
        public int TripCount { get; set; }
        public decimal Meals { get; set; }
        public int HomeVehicles { get; set; }
        public int ExternalTrips { get; set; }
        public int WarningCount { get; set; }
        /// <summary>Đăng ký suất tuần: số điểm giao / số khách có suất trong tuần.</summary>
        public int RegisteredPoints { get; set; }
        public int RegisteredCustomers { get; set; }
        public decimal RegisteredMeals { get; set; }
        public string? CreatedByName { get; set; }
        public bool IsPast { get; set; }
    }

    /// <summary>GV-2: chi tiết 1 kế hoạch tuần (5 tab: Cả tuần · Theo ngày · Xe &amp; tài xế · Cảnh báo · Nhật ký).</summary>
    public class DeliveryPlanDetailModel
    {
        public Guid Id { get; set; }
        public DateTime WeekStart { get; set; }
        public DateTime WeekEnd { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        public bool HasUnapplied { get; set; }
        public bool WasPublished { get; set; }
        public string? Note { get; set; }
        /// <summary>Lý do trả lại gần nhất (khi Trả lại).</summary>
        public string? ReturnReason { get; set; }
        public Guid? ApprovalId { get; set; }
        /// <summary>Người xem có được sửa (Quản lý giao vận, kế hoạch không đang chờ duyệt).</summary>
        public bool CanEdit { get; set; }
        public bool CanApprove { get; set; }
        public decimal KgPerMeal { get; set; }
        public List<DeliveryPlanShiftModel> ListShift { get; set; } = [];
        public List<DeliveryPlanDayModel> ListDay { get; set; } = [];
        public List<DeliveryPlanVehicleModel> ListVehicle { get; set; } = [];
        public List<DeliveryPlanWarningModel> ListWarning { get; set; } = [];
        public List<DeliveryPlanDiffModel> ListDiff { get; set; } = [];
        public List<DeliveryPlanLogModel> ListLog { get; set; } = [];
        public int TripCount { get; set; }
        public decimal Meals { get; set; }
        public int ExternalTrips { get; set; }
        /// <summary>Điểm giao có suất trong tuần nhưng chưa có tọa độ (gợi ý theo khoảng cách bỏ qua các điểm này).</summary>
        public int PointsNoCoordinate { get; set; }
    }

    public class DeliveryPlanShiftModel
    {
        public Guid? Id { get; set; }
        public string? Name { get; set; }
        public TimeSpan? StartTime { get; set; }
    }

    public class DeliveryPlanDayModel
    {
        public DateTime Date { get; set; }
        public List<DeliveryPlanCellModel> ListCell { get; set; } = [];
    }

    /// <summary>1 ô ngày × ca: các chuyến + điểm chưa có xe + cảnh báo.</summary>
    public class DeliveryPlanCellModel
    {
        public DateTime Date { get; set; }
        public Guid? ShiftId { get; set; }
        public string? ShiftName { get; set; }
        /// <summary>Ô đã có chuyến kế hoạch (false = "Ca này chưa có kế hoạch xe").</summary>
        public bool Planned { get; set; }
        public decimal NeedMeals { get; set; }
        public decimal Meals { get; set; }
        public decimal Capacity { get; set; }
        public List<DeliveryPlanTripModel> ListTrip { get; set; } = [];
        public List<DeliveryPlanLooseModel> ListLoose { get; set; } = [];
        public List<DeliveryPlanWarningModel> ListWarning { get; set; } = [];
    }

    public class DeliveryPlanTripModel
    {
        public Guid Id { get; set; }
        public Guid? VehicleId { get; set; }
        public string? VehicleName { get; set; }
        public bool External { get; set; }
        /// <summary>Sức chở quy ra suất (Capacity ÷ kg/suất).</summary>
        public decimal? Capacity { get; set; }
        public Guid? DriverEmployeeId { get; set; }
        public string? DriverName { get; set; }
        public TimeSpan? DepartTime { get; set; }
        public int LoopNo { get; set; }
        public Guid? DeliveryTemplateId { get; set; }
        public string? TemplateName { get; set; }
        public Guid? DeliveryRouteId { get; set; }
        public string? RouteNo { get; set; }
        public decimal Meals { get; set; }
        /// <summary>Quãng đường gợi ý (km, đường chim bay bếp → các điểm theo thứ tự) – null khi thiếu tọa độ.</summary>
        public decimal? Km { get; set; }
        public List<DeliveryPlanStopModel> ListStop { get; set; } = [];
    }

    public class DeliveryPlanStopModel
    {
        public Guid Id { get; set; }
        public Guid LocationId { get; set; }
        public string? LocationName { get; set; }
        public string? CustomerName { get; set; }
        public decimal PlannedMeals { get; set; }
        /// <summary>Số suất đăng ký / đơn hiện tại – khác PlannedMeals = đơn đã đổi.</summary>
        public decimal CurrentMeals { get; set; }
        public int SequenceNo { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
    }

    /// <summary>Điểm có suất mà chưa có xe + gợi ý xe gần nhất (GV-3.1, đường chim bay).</summary>
    public class DeliveryPlanLooseModel
    {
        public Guid LocationId { get; set; }
        public string? LocationName { get; set; }
        public string? CustomerName { get; set; }
        public decimal Meals { get; set; }
        public Guid? SuggestTripId { get; set; }
        public string? SuggestVehicle { get; set; }
        public decimal? SuggestKm { get; set; }
        public bool HasCoordinate { get; set; }
    }

    public class DeliveryPlanVehicleModel
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
        public bool External { get; set; }
        public decimal? Capacity { get; set; }
        public decimal? CapacityKg { get; set; }
        /// <summary>Xe đang bảo trì / ngừng (cảnh báo, không chặn).</summary>
        public string? Off { get; set; }
        public Guid? DefaultDriverEmployeeId { get; set; }
        public string? DefaultDriverName { get; set; }
        /// <summary>Xe ngoài: chỉ dùng cho ngày × ca này (từ chuyến kế hoạch).</summary>
        public string? UsedOn { get; set; }
    }

    /// <summary>Cảnh báo – không chặn (D-213 a, m). Level: r = cần xử lý, o = lưu ý. Kind: veh · over · drv · off · dup · loose · leave.</summary>
    public class DeliveryPlanWarningModel
    {
        public DateTime Date { get; set; }
        public Guid? ShiftId { get; set; }
        public string? ShiftName { get; set; }
        public string? Kind { get; set; }
        public string? Level { get; set; }
        public string? Text { get; set; }
    }

    /// <summary>Đơn / đăng ký đã đổi so với kế hoạch (D-213 e).</summary>
    public class DeliveryPlanDiffModel
    {
        public DateTime Date { get; set; }
        public Guid? ShiftId { get; set; }
        public string? ShiftName { get; set; }
        public Guid StopId { get; set; }
        public Guid LocationId { get; set; }
        public string? LocationName { get; set; }
        public decimal PlannedMeals { get; set; }
        public decimal CurrentMeals { get; set; }
    }

    public class DeliveryPlanLogModel
    {
        public DateTime At { get; set; }
        public string? Who { get; set; }
        public string? Text { get; set; }
    }

    /// <summary>GV-3.2: đề xuất san tải – chuyển ít điểm nhất để không xe nào quá tải.</summary>
    public class DeliveryPlanBalanceModel
    {
        public bool Possible { get; set; }
        public string? Message { get; set; }
        public List<DeliveryPlanMoveModel> ListMove { get; set; } = [];
    }

    public class DeliveryPlanMoveModel
    {
        public Guid LocationId { get; set; }
        public string? LocationName { get; set; }
        public decimal Meals { get; set; }
        public Guid? FromTripId { get; set; }
        public string? FromVehicle { get; set; }
        public Guid ToTripId { get; set; }
        public string? ToVehicle { get; set; }
    }

    /// <summary>GV-2.1: tuyến cố định.</summary>
    public class DeliveryTemplateModel
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
        public Guid? ShiftId { get; set; }
        public string? ShiftName { get; set; }
        public Guid? DefaultVehicleId { get; set; }
        public string? VehicleName { get; set; }
        public Guid? DefaultDriverEmployeeId { get; set; }
        public string? DriverName { get; set; }
        public string? Status { get; set; }
        public List<DeliveryPlanStopModel> ListStop { get; set; } = [];
    }

    /// <summary>GV-2.5: lịch tuần của tài xế (tab Lịch tuần ở Chuyến của tôi) – từ kế hoạch đã công bố.</summary>
    public class DriverWeekModel
    {
        public DateTime WeekStart { get; set; }
        public bool Published { get; set; }
        public List<DriverWeekTripModel> ListTrip { get; set; } = [];
    }

    public class DriverWeekTripModel
    {
        public DateTime Date { get; set; }
        public string? ShiftName { get; set; }
        public TimeSpan? DepartTime { get; set; }
        public string? VehicleName { get; set; }
        public int LoopNo { get; set; }
        public int Points { get; set; }
        public decimal Meals { get; set; }
        public List<string> ListPoint { get; set; } = [];
    }
}
