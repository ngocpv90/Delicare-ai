using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>GV-2.2: lập kế hoạch tuần (JSON – danh sách ngày). Mode: TPL = theo tuyến cố định, điểm mới để người dùng xếp; NEAR = điểm mới xếp vào xe gần nhất.</summary>
    public class DeliveryPlanCreateRequest
    {
        [Required]
        public DateTime WeekStart { get; set; }
        /// <summary>Ngày lập (0 = Thứ Hai … 6 = Chủ nhật); trống = cả tuần.</summary>
        public List<int> ListDay { get; set; } = [];
        [MaxLength(10)]
        public string? Mode { get; set; }
    }

    /// <summary>GV-2.2: thêm / sửa chuyến kế hoạch – xe nhà, xe ngoài (tên + sức chở suất), tài xế, giờ xuất bến, vòng.</summary>
    public class DeliveryPlanTripSaveRequest
    {
        [Required]
        public Guid PlanId { get; set; }
        public Guid? TripId { get; set; }
        public DateTime Date { get; set; }
        public Guid? ShiftId { get; set; }
        public Guid? VehicleId { get; set; }
        /// <summary>Xe ngoài mới: tên xe / nhà xe + số suất chở được (tạo Vehicle VehicleType = EXTERNAL).</summary>
        [MaxLength(200)]
        public string? ExternalVehicleName { get; set; }
        public decimal? ExternalCapacityMeals { get; set; }
        public Guid? DriverEmployeeId { get; set; }
        [MaxLength(200)]
        public string? ExternalDriverName { get; set; }
        /// <summary>Giờ xuất bến "HH:mm".</summary>
        [MaxLength(5)]
        public string? DepartTime { get; set; }
        public int? LoopNo { get; set; }
    }

    /// <summary>GV-2.2: chuyển 1 điểm giao (ngày × ca) sang chuyến khác / bỏ khỏi xe (ToTripId trống).</summary>
    public class DeliveryPlanMoveRequest
    {
        [Required]
        public Guid PlanId { get; set; }
        public DateTime Date { get; set; }
        public Guid? ShiftId { get; set; }
        public Guid LocationId { get; set; }
        public Guid? ToTripId { get; set; }
        /// <summary>Xếp vào xe gần nhất cho mọi ngày × ca của tuần mà điểm chưa có xe.</summary>
        public bool AllWeek { get; set; }
    }

    /// <summary>GV-2.2: thứ tự điểm của chuyến (▲▼) – danh sách điểm giao theo thứ tự mới; Auto = sắp theo đường đi (GV-3.1).</summary>
    public class DeliveryPlanOrderRequest
    {
        [Required]
        public Guid TripId { get; set; }
        public List<Guid> ListLocationId { get; set; } = [];
        public bool Auto { get; set; }
    }

    /// <summary>GV-2.2: chép ô ngày × ca sang các ngày khác (xe, tài xế, nhóm điểm, thứ tự; số suất theo ngày được chép tới).</summary>
    public class DeliveryPlanCopyRequest
    {
        [Required]
        public Guid PlanId { get; set; }
        public DateTime FromDate { get; set; }
        public Guid? ShiftId { get; set; }
        public List<DateTime> ListToDate { get; set; } = [];
    }

    /// <summary>GV-2.2 / GV-3.2: ô ngày × ca – lập lại theo tuyến cố định / san tải (Apply = áp dụng đề xuất).</summary>
    public class DeliveryPlanCellRequest
    {
        [Required]
        public Guid PlanId { get; set; }
        public DateTime Date { get; set; }
        public Guid? ShiftId { get; set; }
        public bool Apply { get; set; }
    }

    /// <summary>GV-2.3: gửi duyệt / trả lại / rút lại / công bố / áp dụng luôn / cập nhật theo đơn.</summary>
    public class DeliveryPlanActionRequest
    {
        [Required]
        public Guid Id { get; set; }
        [MaxLength(2000)]
        public string? Note { get; set; }
    }

    /// <summary>GV-2.1: lưu tuyến cố định (JSON – danh sách điểm theo thứ tự).</summary>
    public class DeliveryTemplateSaveRequest
    {
        public Guid? Id { get; set; }
        [Required]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;
        public Guid? ShiftId { get; set; }
        public Guid? DefaultVehicleId { get; set; }
        public Guid? DefaultDriverEmployeeId { get; set; }
        public List<Guid> ListLocationId { get; set; } = [];
        [MaxLength(20)]
        public string? Status { get; set; }
    }
}
