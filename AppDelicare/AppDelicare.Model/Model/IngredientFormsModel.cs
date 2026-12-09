namespace AppDelicare.Model.Model
{
    /// <summary>
    /// SCB-1.2 (D-161 a, GAP-SCB-01): chuỗi dạng của một nguyên liệu – mã gốc (Thô) + mã Đã sơ chế + mã Đã nấu (nếu có).
    /// Ingredient/GetForms trả cho trang chi tiết nguyên liệu (khối "Chuỗi dạng nguyên liệu", mockup M1).
    /// </summary>
    public class IngredientFormsModel
    {
        /// <summary>Mã gốc (RAW) của chuỗi.</summary>
        public Guid RootId { get; set; }
        /// <summary>Id đang mở (có thể là mã con).</summary>
        public Guid CurrentId { get; set; }
        public bool RequiresPrep { get; set; }
        /// <summary>Giờ giữ tối đa ở kho bảo quản của từng dạng – null = mặc định BusinessRules:Prep.</summary>
        public int? PreppedHoldHours { get; set; }
        public int? CookedHoldHours { get; set; }
        public int DefaultHoldHoursPrepped { get; set; }
        public int DefaultHoldHoursCooked { get; set; }
        /// <summary>Chế độ sơ chế của bản cài: OFF / MEASURE / FULL.</summary>
        public string PrepMode { get; set; } = "OFF";
        /// <summary>3 dạng theo thứ tự RAW → PREPPED → COOKED; dạng chưa có mã: Id = null.</summary>
        public List<IngredientFormItem> ListForm { get; set; } = [];
        /// <summary>Công thức đang dùng dạng Đã sơ chế (R1 – định mức theo hàng đã sơ chế).</summary>
        public List<IngredientFormRecipe> ListRecipe { get; set; } = [];
    }

    public class IngredientFormItem
    {
        public string ProcessState { get; set; } = "RAW";
        public string? ProcessStateName { get; set; }
        public Guid? Id { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        public string? Status { get; set; }
        public string? UnitName { get; set; }
        /// <summary>Tồn (đơn vị kho) – cộng mọi kho.</summary>
        public decimal OnHandQuantity { get; set; }
        public int? KitchenHoldHours { get; set; }
        /// <summary>Dạng Đã sơ chế: hao hụt sơ chế TB 30 ngày (%, theo khối lượng) + số phiếu + giá thực / kg sau sơ chế.</summary>
        public decimal? AvgWastePercent30 { get; set; }
        public int PrepCount30 { get; set; }
        public decimal? RealUnitCost30 { get; set; }
        /// <summary>D-162 f (mã Đã sơ chế): giá NCC thấp nhất đang hiệu lực khi mua thẳng mã sơ chế sẵn.</summary>
        public decimal? DirectPrice { get; set; }
        public string? DirectSupplierName { get; set; }
        /// <summary>D-162 f: giá NCC thấp nhất đang hiệu lực của mã thô ÷ (1 − hao hụt sơ chế TB 30 ngày) – giá thực nếu mua thô rồi tự sơ chế.</summary>
        public decimal? RawRealPrice { get; set; }
        /// <summary>D-162 f: cách rẻ hơn – RAW (mua thô tự sơ chế) / PREPPED (mua sơ chế sẵn); null = chưa đủ số để so.</summary>
        public string? CheaperWay { get; set; }
    }

    public class IngredientFormRecipe
    {
        public Guid RecipeId { get; set; }
        public Guid DishId { get; set; }
        public string? DishName { get; set; }
        public string? VersionCode { get; set; }
        public decimal Quantity { get; set; }
        public string? UnitName { get; set; }
        public decimal? YieldQuantity { get; set; }
    }
}
