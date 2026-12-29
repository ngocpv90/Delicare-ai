namespace AppDelicare.Model.Model
{
    /// <summary>DLM-2 (D-230 a–f): định lượng 1 suất của món – mọi số theo <b>1 suất đã nấu chín</b>, số đang áp dụng cạnh số mới.</summary>
    public class DishPortionModel
    {
        public bool Enabled { get; set; }
        public Guid DishId { get; set; }
        public string? DishCode { get; set; }
        public string? DishName { get; set; }
        /// <summary>Đơn vị định lượng: "g" (món chưa khai đơn vị) hoặc đơn vị của món ("cái").</summary>
        public string UnitName { get; set; } = "g";
        public bool ByPiece { get; set; }
        /// <summary>Bản đang xem (bản đang mở nếu có, không thì bản đang áp dụng).</summary>
        public Guid? RecipeId { get; set; }
        public string? VersionCode { get; set; }
        public string? Status { get; set; }
        public DateTime? EffectiveFrom { get; set; }
        /// <summary>Bản đang áp dụng (cột số cũ).</summary>
        public Guid? ActiveRecipeId { get; set; }
        public string? ActiveVersionCode { get; set; }
        /// <summary>true = bản đang áp dụng đã khai định lượng 1 suất.</summary>
        public bool Declared { get; set; }
        /// <summary>Định lượng 1 suất của bản đang áp dụng (chưa khai → số gợi ý).</summary>
        public decimal CurrentSize { get; set; }
        /// <summary>Định lượng 1 suất đang xem (số mới).</summary>
        public decimal Size { get; set; }
        public decimal MinSize { get; set; }
        public decimal MaxSize { get; set; }
        /// <summary>Tổng nguyên liệu sống cho 1 suất (gam), chỉ tính nguyên liệu theo khối lượng.</summary>
        public decimal RawWeight { get; set; }
        public decimal CurrentRawWeight { get; set; }
        public decimal? CostPerServing { get; set; }
        public decimal? CurrentCostPerServing { get; set; }
        public bool CostComplete { get; set; }
        /// <summary>Ngày sớm nhất áp dụng được (sau ngày đã phát hành kế hoạch nấu).</summary>
        public DateTime EarliestDate { get; set; }
        /// <summary>Có thay đổi so với bản đang áp dụng.</summary>
        public bool Changed { get; set; }
        public List<DishPortionLineModel> ListLine { get; set; } = [];
        public List<DishPortionMealModel> ListMeal { get; set; } = [];
    }

    /// <summary>DLM-4 (D-230 h): công tắc định lượng 1 suất cho giao diện.</summary>
    public class DishPortionConfigModel
    {
        public bool Enabled { get; set; }
        public decimal MinPct { get; set; }
        public decimal MaxPct { get; set; }
    }

    public class DishPortionLineModel
    {
        public Guid LineId { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        /// <summary>Đơn vị hiện trên màn: g, ml hoặc đơn vị đếm.</summary>
        public string? UnitName { get; set; }
        public bool IsCount { get; set; }
        /// <summary>Nguyên liệu giữ nguyên số khi đổi định lượng (đếm được, món tính theo gam).</summary>
        public bool Fixed { get; set; }
        public decimal Cooked { get; set; }
        public decimal? CurrentCooked { get; set; }
        public decimal CookWastePercent { get; set; }
        /// <summary>Tỷ lệ nở khi nấu (lần); null = tính theo hao hụt nấu.</summary>
        public decimal? Swell { get; set; }
        public decimal PrepWastePercent { get; set; }
        /// <summary>MEASURED = số cân sơ chế thật (không sửa tay).</summary>
        public string? PrepWasteSource { get; set; }
        public decimal Raw { get; set; }
        public decimal? CurrentRaw { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? PriceUnitName { get; set; }
        public decimal? Amount { get; set; }
        public decimal? CurrentAmount { get; set; }
        public string? Warning { get; set; }
        /// <summary>KHT-FINAL: COOK = thịt / cá chưa khai hao hụt nấu; SWELL = đồ khô chưa khai tỷ lệ nở; null = đủ. Chỉ cảnh báo, không chặn.</summary>
        public string? CookGap { get; set; }
        public string? SubstituteGroup { get; set; }
        public decimal? MaxSharePct { get; set; }
        /// <summary>Dòng khai nguyên liệu thay thế (không có định lượng riêng).</summary>
        public bool IsSubstitute { get; set; }
    }

    /// <summary>KHT-FINAL: món có nguyên liệu chưa khai hao hụt nấu / tỷ lệ nở trong công thức đang áp dụng (bộ lọc danh sách Món ăn).</summary>
    public class DishCookGapModel
    {
        public Guid DishId { get; set; }
        /// <summary>Thịt, cá chưa khai hao hụt nấu.</summary>
        public List<string> ListCook { get; set; } = [];
        /// <summary>Đồ khô chưa khai tỷ lệ nở.</summary>
        public List<string> ListSwell { get; set; } = [];
    }

    /// <summary>Chi phí nguyên liệu trên giá bán của suất ăn gần nhất có món này.</summary>
    public class DishPortionMealModel
    {
        public DateTime Date { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public int OptionNo { get; set; }
        public decimal? SellPrice { get; set; }
        public decimal? FcPct { get; set; }
        public decimal? CurrentFcPct { get; set; }
        public bool Over { get; set; }
    }
}
