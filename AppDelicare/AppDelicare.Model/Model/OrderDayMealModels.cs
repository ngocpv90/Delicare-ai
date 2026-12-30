using System.ComponentModel.DataAnnotations;
using AppDelicare.Model.Request.Custom;

namespace AppDelicare.Model.Model
{
    /// <summary>DHN-1 (D-233 d): lưu số một bữa ngay trong bảng Đơn hàng theo ngày – <c>Order/SaveDayMeal</c>.</summary>
    public class OrderDayMealSaveRequest
    {
        [Required]
        public Guid DeliveryLocationId { get; set; }
        [Required]
        public DateTime MealDate { get; set; }
        [Required]
        public Guid ContractMealId { get; set; }
        /// <summary>Số mới của cả bữa.</summary>
        [Range(0, 1000000)]
        public decimal Quantity { get; set; }
        /// <summary>Số của bữa người dùng đang thấy – khác số đang lưu thì không ghi đè.</summary>
        public decimal OldQuantity { get; set; }
        /// <summary>Số từng lựa chọn đang thấy (tổng giữ nguyên mà chia khác cũng là người khác vừa sửa). Trống = chỉ kiểm tổng.</summary>
        public List<OrderWeekSplitOptionRequest>? ListSeen { get; set; }
    }

    public class OrderDayMealUndoRequest
    {
        [Required]
        public Guid UndoId { get; set; }
    }

    public class OrderDayMealSaveModel
    {
        /// <summary>Vì sao không lưu: WEEK_OPEN (tuần chưa chốt – sửa ở Kế hoạch tuần) · AFTER_CUTOFF (mở khung Đổi số) · CLOSED · CONFLICT (người khác vừa đổi, tải lại) · PENDING · null.</summary>
        public string? Code { get; set; }
        public Guid? OrderId { get; set; }
        /// <summary>Số của bữa sau khi lưu; CONFLICT = số người khác vừa lưu.</summary>
        public decimal Quantity { get; set; }
        public bool Created { get; set; }
        /// <summary>Đơn vừa tạo: suất của các bữa khác lấy theo số gợi ý (như Kế hoạch tuần, bước 2).</summary>
        public decimal SuggestedOther { get; set; }
        /// <summary>Kết quả phải chờ duyệt, chưa ghi số mới.</summary>
        public bool ApprovalRequested { get; set; }
        public List<string> ListWarning { get; set; } = [];
        /// <summary>Khóa Hoàn tác (máy chủ giữ số từng lựa chọn trước khi sửa); hết hiệu lực lúc 20:00 hôm trước.</summary>
        public Guid? UndoId { get; set; }
    }
}
