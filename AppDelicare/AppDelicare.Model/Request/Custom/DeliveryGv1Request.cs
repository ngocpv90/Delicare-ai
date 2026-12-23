using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>
    /// GV-1.1 (D-213 f): tài xế đếm và nhận suất lên xe trước khi xuất bến (JSON – có danh sách lồng nhau). <c>TotalQuantity</c> = tổng đếm được;
    /// bằng tổng đã xếp → xong. Khác → <c>ListItem</c> số từng điểm (đơn giao) + <c>Reason</c> bắt buộc. Đếm lại được tới lúc xuất bến.
    /// </summary>
    public class DeliveryRoutePickRequest
    {
        [Required]
        public Guid Id { get; set; }
        public decimal TotalQuantity { get; set; }
        public List<DeliveryLoadItemRequest> ListItem { get; set; } = [];
        [MaxLength(1000)]
        public string? Reason { get; set; }
    }

    /// <summary>GV-1.4 (D-213 l): kết thúc chuyến lúc nào cũng được – điểm chưa giao chuyển Cần giao lại (lý do bắt buộc khi còn điểm).</summary>
    public class DeliveryRouteFinishRequest
    {
        [Required]
        public Guid Id { get; set; }
        [MaxLength(1000)]
        public string? Reason { get; set; }
    }

    /// <summary>
    /// GV-1.2 (D-213 g, i, k): thu khay tại điểm giao – riêng với giao suất, trước / sau khi giao, một phần, nhiều lần; tài xế khác thu được khi chuyến gốc đã kết thúc.
    /// Ảnh biên bản bắt buộc. <c>LeaveReason</c> (tùy chọn) = khay còn lại để lượt sau (điểm vào Khay chờ thu).
    /// </summary>
    public class DeliveryStopTrayRequest
    {
        [Required]
        public Guid Id { get; set; }
        public List<AppDelicare.Model.Model.DeliveryReturnItem> ListReturn { get; set; } = [];
        [MaxLength(1000)]
        public string? PhotoUrl { get; set; }
        [MaxLength(500)]
        public string? LeaveReason { get; set; }
        [MaxLength(1000)]
        public string? Note { get; set; }
        /// <summary>Chuyến của người thu (tài xế khác lấy khay) – trống = chuyến của điểm.</summary>
        public Guid? CollectorRouteId { get; set; }
        /// <summary>GAP-GV-04: mã thao tác máy tài xế sinh khi lưu tạm lúc mất sóng – gửi lại cùng mã không ghi trùng.</summary>
        [MaxLength(64)]
        public string? ClientEventId { get; set; }
        /// <summary>GV-3 (GAP-GV-03): vị trí máy tài xế lúc thu khay (nếu lấy được).</summary>
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
    }

    /// <summary>
    /// GV-1.4 (D-213 j): cập nhật lại số đã xác nhận ở một điểm – suất (giao / khách nhận) và / hoặc khay đã thu theo loại. Lý do + ảnh mới bắt buộc.
    /// Khóa suất khi Kinh doanh đã xác nhận đối soát; khóa khay khi bếp đã kiểm phiếu thu hồi.
    /// </summary>
    public class DeliveryStopCorrectRequest
    {
        [Required]
        public Guid Id { get; set; }
        public decimal? DeliveredQuantity { get; set; }
        public decimal? AcceptedQuantity { get; set; }
        [MaxLength(30)]
        public string? RejectReasonCode { get; set; }
        /// <summary>Tổng khay đã thu tại điểm trong chuyến này theo loại (số mới, không phải phần chênh).</summary>
        public List<AppDelicare.Model.Model.DeliveryReturnItem>? ListTray { get; set; }
        [Required]
        [MaxLength(1000)]
        public string Reason { get; set; } = string.Empty;
        [MaxLength(1000)]
        public string? PhotoUrl { get; set; }
    }

    /// <summary>GV-1.8 (D-213 l): giao khay chờ thu của một điểm giao cho tài xế (WorkTask, không thêm cột).</summary>
    /// <summary>
    /// GV-1.7 (D-213 e): xử lý nhãn "Đơn đổi a → b" của nhiều đơn giao một lần (JSON – danh sách). <c>Mode</c>: KEEP = giữ số kế hoạch (về số trước khi đổi),
    /// ACK = cập nhật theo đơn (giữ số mới, tắt nhãn).
    /// </summary>
    public class DeliveryOrderChangeRequest
    {
        public List<Guid> ListDeliveryOrderId { get; set; } = [];
        [Required]
        [MaxLength(10)]
        public string Mode { get; set; } = string.Empty;
    }

    public class TrayPendingAssignRequest
    {
        [Required]
        public Guid DeliveryLocationId { get; set; }
        /// <summary>Nhân viên lái xe (Employee) – trống = bỏ giao.</summary>
        public Guid? DriverId { get; set; }
    }
}
