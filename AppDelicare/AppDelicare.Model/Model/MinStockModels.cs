namespace AppDelicare.Model.Model
{
    /// <summary>
    /// KHO-2.4 (D-164 i): một dòng "tồn so mức" theo mã gốc – Kho (thô + đã sơ chế) + kho bảo quản (chưa nấu); thành phẩm đã nấu không tính.
    /// </summary>
    public class MinStockItemModel
    {
        public int STT { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public Guid? UnitId { get; set; }
        public string? UnitName { get; set; }
        /// <summary>Tồn khả dụng ở Kho (mã gốc + dạng đã sơ chế).</summary>
        public decimal MainQuantity { get; set; }
        /// <summary>Tồn khả dụng chưa nấu ở kho bảo quản.</summary>
        public decimal KitchenQuantity { get; set; }
        public decimal Quantity { get; set; }
        public decimal MinimumStock { get; set; }
        public decimal? MaximumStock { get; set; }
        public bool BelowMin { get; set; }
        /// <summary>Có đơn mua đang chờ giao đúng hẹn / hàng đang nhập – sơ chế (MH-1.1, D-217 i: chỉ để ghi "Đang về", không tắt cảnh báo).</summary>
        public bool Ordered { get; set; }
        public string? OrderedDetail { get; set; }
        /// <summary>MH-1.1 (D-217 i, l4): số đang về đúng hẹn (đơn quá ngày hẹn chưa giao không tính) – ghi cạnh cảnh báo, không tắt cảnh báo.</summary>
        public decimal IncomingQuantity { get; set; }
        /// <summary>Gợi ý đề nghị mua = mức tối đa − tồn; không có mức tối đa → null (để trống).</summary>
        public decimal? SuggestedQuantity { get; set; }
        public string? PreferredSupplierName { get; set; }
        /// <summary>"Dưới ngưỡng an toàn" (MH-1.1: không còn "Đã đặt, chờ về").</summary>
        public string? StatusText { get; set; }
    }

    public class MinStockBoardModel
    {
        public int BelowCount { get; set; }
        public int OrderedCount { get; set; }
        public bool CanCreatePurchaseRequest { get; set; }
        public List<MinStockItemModel> ListItem { get; set; } = [];
    }
}
