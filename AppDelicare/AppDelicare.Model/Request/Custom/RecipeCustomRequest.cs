using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>T45R: tạo phiên bản công thức mới (Draft) cho món, có thể sao chép dòng từ phiên bản cũ.</summary>
    public class RecipeVersionRequest
    {
        [Required]
        public Guid DishId { get; set; }
        public Guid? CopyFromRecipeId { get; set; }
    }

    /// <summary>T45R: duyệt / từ chối công thức. Từ chối bắt buộc ghi lý do (Note).</summary>
    public class RecipeDecisionRequest
    {
        [Required]
        public Guid Id { get; set; }
        [MaxLength(1000)]
        public string? Note { get; set; }
    }

    /// <summary>T45R: khóa công thức đã duyệt, áp dụng từ ngày (mặc định hôm nay).</summary>
    public class RecipeLockRequest
    {
        [Required]
        public Guid Id { get; set; }
        public DateTime? EffectiveFrom { get; set; }
        /// <summary>MUA-01.2: bắt buộc khi công thức có dòng định lượng / suất khác thường mà lúc gửi duyệt chưa ghi lý do.</summary>
        [MaxLength(1000)]
        public string? Reason { get; set; }
    }
}

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>T45R: tính lại giá thành chuẩn. ListDishId: danh sách Dish.Id cách nhau dấu phẩy, trống = mọi món có công thức đang khóa.</summary>
    public class StandardCostRecalculateRequest
    {
        public string? ListDishId { get; set; }
    }
    /// <summary>CT-1 (D-181 d): áp dụng ngay bản Nháp / Đã duyệt từ ngày chọn. Lý do bắt buộc khi có cảnh báo phiếu mua hoặc người áp dụng không duyệt cấp cuối (hậu kiểm).</summary>
    public class RecipeApplyRequest
    {
        [Required]
        public Guid Id { get; set; }
        [Required]
        public DateTime? EffectiveFrom { get; set; }
        [MaxLength(1000)]
        public string? Reason { get; set; }
    }
}
