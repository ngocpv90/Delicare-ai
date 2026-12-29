using AppDelicare.Model.Entity;

namespace AppDelicare.Model.Model
{
    /// <summary>T45R (spec 5.2): một phiên bản công thức kèm dòng định lượng và giá vốn NVL / suất.</summary>
    public class RecipeVersionModel
    {
        public Recipe? Recipe { get; set; }
        public List<RecipeLine> ListLine { get; set; } = [];
        public decimal CostPerMeal { get; set; }
        /// <summary>false = có dòng thiếu giá NCC / thiếu quy đổi đơn vị.</summary>
        public bool CostComplete { get; set; }
        /// <summary>CT-1 (D-181 d): yêu cầu hậu kiểm đang mở (Bếp trưởng áp dụng ngay – chờ COO Đồng ý / Hoàn tác) + lý do áp dụng.</summary>
        public Guid? ReviewRequestId { get; set; }
        public string? ReviewReason { get; set; }
        /// <summary>CT-1: yêu cầu duyệt phiên bản đang mở (bản Chờ duyệt) + mục quyền của bước đang chờ (menu-recipe-l1 = Bếp trưởng, menu-recipe = COO).</summary>
        public Guid? ApprovalRequestId { get; set; }
        public string? ApprovalScreenId { get; set; }
        public string? ApprovalStepName { get; set; }
        /// <summary>Người đăng nhập duyệt / hậu kiểm được yêu cầu đang mở (đúng cấp, không tự duyệt).</summary>
        public bool ApprovalCanDecide { get; set; }
        public bool ReviewCanDecide { get; set; }
    }

    /// <summary>T45R (spec 5.2 bước 6): giá vốn NVL của công thức.</summary>
    public class RecipeCostModel
    {
        public Guid RecipeId { get; set; }
        public decimal MealCount { get; set; }
        /// <summary>Số suất chuẩn của định lượng (Recipe.StandardOutputQty, mặc định 100).</summary>
        public decimal StandardServings { get; set; }
        public List<RecipeLineCostModel> ListLine { get; set; } = [];
        public decimal TotalMaterialCost { get; set; }
        public decimal CostPerMeal { get; set; }
        public bool Complete { get; set; }
    }

    public class RecipeLineCostModel
    {
        public Guid LineId { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        /// <summary>Định lượng tinh (sau chế biến).</summary>
        public decimal Quantity { get; set; }
        public Guid UnitId { get; set; }
        /// <summary>BIZ-1.1: % hao hụt sơ chế (dòng, trống = theo nguyên liệu) / % hao hụt chế biến.</summary>
        public decimal? PrepWastePercent { get; set; }
        public decimal? CookWastePercent { get; set; }
        /// <summary>BIZ-1.1: lượng sau sơ chế = tinh ÷ (1 − % chế biến); lượng mua (trước sơ chế) = sau sơ chế ÷ (1 − % sơ chế) – giá vốn tính trên lượng mua.</summary>
        public decimal QuantityAfterPrep { get; set; }
        public decimal GrossQuantity { get; set; }
        /// <summary>DLM-2: lượng sống chưa làm tròn (chỉ dùng trong máy chủ – làm tròn ở hiển thị).</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public decimal GrossExact { get; set; }
        /// <summary>DLM-2 (D-230 d): tỷ lệ nở khi nấu (230 = 2,3 lần).</summary>
        public decimal? YieldPercent { get; set; }
        public decimal? UnitPrice { get; set; }
        public Guid? PriceUnitId { get; set; }
        public decimal? Amount { get; set; }
        public string? Warning { get; set; }
        /// <summary>KIT3-E16-1: định lượng / suất bất thường (đơn vị đếm / bao gói) – "Sa tế 1 Lọ / suất". Không ảnh hưởng Complete (chỉ nhắc kiểm lại).</summary>
        public string? PortionWarning { get; set; }
        /// <summary>SCB-2.4 (D-161 b): dòng trỏ mã sơ chế → giá theo mã gốc (thô), lượng mua = lượng sơ chế ÷ (1 − hao hụt sơ chế); nguồn %: "MEASURED" (đo) / "LINE" (dòng) / "INGREDIENT" (chuẩn mã gốc).</summary>
        public Guid? PriceIngredientId { get; set; }
        public string? PriceIngredientName { get; set; }
        public string? PrepWasteSource { get; set; }
    }
}
