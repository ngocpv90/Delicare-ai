namespace AppDelicare.Model.Model
{
    /// <summary>
    /// CT-1 (D-181 e): kết quả kiểm ngày áp dụng phiên bản công thức – dùng chung cho Áp dụng ngay, Duyệt &amp; áp dụng, Khóa.
    /// <see cref="Blocked"/> = ngày đã có kế hoạch sản xuất phát hành (hoặc đã qua) → phải chọn từ <see cref="EarliestDate"/>.
    /// <see cref="ListImpact"/> = nguyên liệu lệch so với bản đang áp dụng trên các ngày đã có đơn mua đã duyệt / đã gửi NCC.
    /// </summary>
    public class RecipeApplyCheckModel
    {
        public Guid RecipeId { get; set; }
        public Guid DishId { get; set; }
        public string? DishName { get; set; }
        public string? VersionCode { get; set; }
        public string? ActiveVersionCode { get; set; }
        public DateTime EffectiveFrom { get; set; }
        public DateTime EarliestDate { get; set; }
        public bool Blocked { get; set; }
        public string? BlockMessage { get; set; }
        /// <summary>Ngày ăn đầu / cuối có đơn mua đã duyệt / đã gửi chứa nguyên liệu lệch (null = không cảnh báo).</summary>
        public DateTime? ImpactFrom { get; set; }
        public DateTime? ImpactTo { get; set; }
        public decimal ImpactMeals { get; set; }
        public decimal ImpactAmount { get; set; }
        public List<RecipeApplyImpactModel> ListImpact { get; set; } = [];
        /// <summary>Có phần hàng giao ngày mai sau giờ chốt NCC (hoặc đã giao) – không đặt kịp.</summary>
        public bool HasLate { get; set; }
        public string? SupplierCutoffTime { get; set; }
        /// <summary>Người đang đăng nhập áp dụng ngay sẽ cần COO hậu kiểm (không có quyền duyệt cấp cuối).</summary>
        public bool NeedsReview { get; set; }
        public bool ReasonRequired { get; set; }
        /// <summary>MUA-01.2: dòng định lượng / suất khác thường ("Sa tế 1 lọ / suất, thường ≤ 0,2") – có thì gửi duyệt / áp dụng / khóa bắt buộc lý do.</summary>
        public List<string> ListPortionWarning { get; set; } = [];
    }

    /// <summary>CT-1: một nguyên liệu lệch – lượng mua theo suất các ngày đã có đơn mua (dương = cần thêm, âm = dư), thành tiền theo giá NCC ưu tiên.</summary>
    public class RecipeApplyImpactModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public Guid? UnitId { get; set; }
        public string? UnitName { get; set; }
        public decimal Quantity { get; set; }
        public decimal Amount { get; set; }
        /// <summary>Phần không đặt kịp (giao ngày mai sau giờ chốt / đã giao).</summary>
        public decimal LateQuantity { get; set; }
        public string? Kind { get; set; }
    }

    /// <summary>CT-1 (D-181 d): nội dung hậu kiểm lưu ở ApprovalRequest.ProposalJson (loại RECIPE_REVIEW) – không thêm cột.</summary>
    public class RecipeReviewProposal
    {
        public Guid RecipeId { get; set; }
        public Guid? PreviousRecipeId { get; set; }
        public DateTime? PreviousEffectiveFrom { get; set; }
        public DateTime? PreviousEffectiveTo { get; set; }
        public DateTime EffectiveFrom { get; set; }
        public string? Reason { get; set; }
        public decimal ImpactAmount { get; set; }
        public int ImpactCount { get; set; }
    }
}
