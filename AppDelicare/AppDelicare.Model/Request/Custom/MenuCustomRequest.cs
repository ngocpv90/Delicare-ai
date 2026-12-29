using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Request.Custom
{

    /// <summary>T13 (spec 6.3): tra thực đơn áp dụng.</summary>
    public class MenuResolveRequest
    {
        [Required]
        public Guid CustomerId { get; set; }
        public Guid? DeliveryLocationId { get; set; }
        [Required]
        public string? MealType { get; set; }
        [Required]
        public DateTime Date { get; set; }
    }

    /// <summary>T13 (spec 6.2): Approve / Publish / Expire thực đơn (form).</summary>
    public class MenuActionRequest
    {
        [Required]
        public Guid Id { get; set; }
        [MaxLength(1000)]
        public string? Note { get; set; }
        /// <summary>TDM-2 (D-224 h): người gửi / duyệt đã xem các cảnh báo (bắt buộc khi tuần còn cảnh báo).</summary>
        public bool Seen { get; set; }
        /// <summary>TDM-2 (D-224 e): Gợi ý – chỉ điền ô trống (false = gợi ý lại cả tuần).</summary>
        public bool OnlyEmpty { get; set; }
        /// <summary>NLC-2 (D-229 e): Gợi ý bữa đang mở – chỉ bữa này (trống = cả bốn bữa).</summary>
        [MaxLength(20)]
        public string? MealType { get; set; }
    }

    /// <summary>NLC-1 (D-229 d, f): thêm / bỏ một lựa chọn của bữa trong thực đơn tuần nhiều lựa chọn (form).</summary>
    public class MenuOptionRequest
    {
        [Required]
        public Guid Id { get; set; }
        [Required]
        [MaxLength(20)]
        public string? MealType { get; set; }
        /// <summary>Bỏ: số lựa chọn (2 – 5). Thêm: bỏ qua (lấy số trống nhỏ nhất).</summary>
        public int OptionNo { get; set; }
        /// <summary>Bỏ lựa chọn đang có suất: đã xác nhận chuyển suất về menu chính.</summary>
        public bool Confirm { get; set; }
    }

    /// <summary>TDM-2 (D-224 a, b): tạo thực đơn tuần (form) – Mode: SUGGEST (gợi ý menu) · BLANK (khung menu trống) · COPY (chép tuần SourceId) · DISH (chọn từng món).</summary>
    public class MenuWeekCreateRequest
    {
        public DateTime? WeekStart { get; set; }
        [MaxLength(20)]
        public string? Mode { get; set; }
        public Guid? SourceId { get; set; }
        /// <summary>Cũ (MENU-SET-2): Blank = khung trống. Giữ để không vỡ gọi cũ.</summary>
        public bool Blank { get; set; }
    }

    /// <summary>TDM-2 (D-224 b): đổi kiểu lập (chỉ Nháp) – Confirm = đã xác nhận xóa món đã chọn.</summary>
    public class MenuWeekModeRequest
    {
        [Required]
        public Guid Id { get; set; }
        [Required, MaxLength(10)]
        public string Mode { get; set; } = string.Empty;
        public bool Confirm { get; set; }
    }

    /// <summary>TDM-2 (D-224 g): đặt / bỏ Không phục vụ cho một bữa của một ngày.</summary>
    public class MenuNoServeRequest
    {
        [Required]
        public Guid Id { get; set; }
        public int Day { get; set; }
        [Required, MaxLength(10)]
        public string MealType { get; set; } = string.Empty;
        public bool NoServe { get; set; }
    }

    /// <summary>T13 (spec 6.2 clone): sao chép thực đơn thành bản nháp mới (form).</summary>
    public class MenuCloneRequest
    {
        [Required]
        public Guid Id { get; set; }
        /// <summary>MA-1.3 (D-63): bỏ qua – máy chủ sinh mã NU-YYMMDD-NNN theo ngày bắt đầu áp dụng. Giữ để không vỡ form cũ.</summary>
        [MaxLength(255)]
        public string? Code { get; set; }
        public string? Name { get; set; }
        [Required]
        public DateTime EffectiveFrom { get; set; }
        public DateTime? EffectiveTo { get; set; }
    }
}
