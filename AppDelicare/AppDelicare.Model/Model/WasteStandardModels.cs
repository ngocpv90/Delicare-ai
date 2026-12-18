namespace AppDelicare.Model.Model
{
    /// <summary>SCB-4.2 (D-162 d): thống kê hao hụt đo của 1 khóa (nguyên liệu × NCC × khâu) trong cửa sổ <c>Waste:StandardDays</c> + chuẩn đang áp dụng.</summary>
    public sealed class WasteStandardStatsModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        /// <summary>null = chuẩn chung của nguyên liệu (mọi NCC).</summary>
        public Guid? SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public string StageCode { get; set; } = string.Empty;
        public string? StageName { get; set; }
        public int SampleCount { get; set; }
        /// <summary>Bình quân theo khối lượng (%).</summary>
        public decimal? WeightedPercent { get; set; }
        public decimal? MedianPercent { get; set; }
        /// <summary>Độ lệch tuyệt đối trung vị (điểm %).</summary>
        public decimal? MadPercent { get; set; }
        /// <summary>Đề xuất = trung vị (bền với phiếu cân sai) – chỉ khi đủ mẫu.</summary>
        public decimal? SuggestedPercent { get; set; }
        public decimal? CurrentPercent { get; set; }
        public DateTime? CurrentFrom { get; set; }
        public decimal? BandLow { get; set; }
        public decimal? BandHigh { get; set; }
        /// <summary>Đủ <c>Waste:MinSamples</c> phiếu → được đề xuất.</summary>
        public bool Eligible { get; set; }
        /// <summary>Đang có đề xuất chờ duyệt cho khóa này.</summary>
        public bool Pending { get; set; }
    }

    public sealed class WasteStandardProposalModel
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int MinSamples { get; set; }
        public decimal AlertK { get; set; }
        public List<WasteStandardStatsModel> ListRow { get; set; } = [];
    }

    /// <summary>Nội dung đề xuất lưu trong ApprovalRequest.PayloadJson (proposal) – kèm số liệu lúc đề xuất để người duyệt xem.</summary>
    public sealed class WasteStandardProposal
    {
        public DateTime EffectiveFrom { get; set; }
        public string? Note { get; set; }
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public List<WasteStandardProposalLine> ListLine { get; set; } = [];
    }

    public sealed class WasteStandardProposalLine
    {
        public Guid IngredientId { get; set; }
        public Guid? SupplierId { get; set; }
        public string StageCode { get; set; } = string.Empty;
        public decimal StandardPercent { get; set; }
        public int SampleCount { get; set; }
        public decimal? MedianPercent { get; set; }
        public decimal? MadPercent { get; set; }
        public decimal? CurrentPercent { get; set; }
    }

    /// <summary>SCB-4.3: định mức (công thức × suất của mẻ) so với thực xuất (xuất kho + cấp từ kho bảo quản − trả lại − thành phẩm dư quy đổi) theo nguyên liệu / món.</summary>
    public sealed class IssueVarianceRowModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public Guid? DishId { get; set; }
        public string? DishName { get; set; }
        public string? UnitName { get; set; }
        public decimal RequiredQuantity { get; set; }
        public decimal ActualQuantity { get; set; }
        /// <summary>SCB-4.3: thành phẩm dư quy về nguyên liệu (kg chín ÷ hệ số chín) đã trừ khỏi thực xuất.</summary>
        public decimal LeftoverQuantity { get; set; }
        public decimal? VarianceQuantity { get; set; }
        public decimal? VariancePercent { get; set; }
        /// <summary>Đơn vị công thức khác đơn vị kho → không tính chênh.</summary>
        public bool UnitMismatch { get; set; }
        public int BatchCount { get; set; }
        /// <summary>HHN-1 (D-203 f): tiền chênh = chênh × giá vốn bình quân đã xuất trong kỳ (âm = xuất ít hơn định mức).</summary>
        public decimal? VarianceValue { get; set; }
    }

    public sealed class IssueVarianceModel
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int BatchCount { get; set; }
        /// <summary>KH-TEST-1.4 (T2): số món có mẻ trong kỳ nhưng chưa có công thức (không có dòng định mức → không vào tỷ lệ Nấu).</summary>
        public int NoRecipeDishCount { get; set; }
        /// <summary>HHN-1: Σ tiền chênh dương (xuất vượt định mức) theo nguyên liệu.</summary>
        public decimal OverValue { get; set; }
        public List<IssueVarianceRowModel> ListIngredient { get; set; } = [];
        public List<IssueVarianceRowModel> ListDish { get; set; } = [];
    }

    /// <summary>SCB-4.3: chênh lệch kiểm kê đã ghi sổ + hủy hàng (WASTE) trong tháng.</summary>
    public sealed class StockLossRowModel
    {
        public string? Group { get; set; }
        public string? Name { get; set; }
        public string? UnitName { get; set; }
        public decimal? Quantity { get; set; }
        public decimal Value { get; set; }
        public int Count { get; set; }
        /// <summary>HHN-1 (D-203 g): kho của dòng (lọc kho ở tab Kiểm kê &amp; hủy).</summary>
        public string? WarehouseName { get; set; }
    }

    public sealed class StockLossModel
    {
        public DateTime Month { get; set; }
        public decimal CountVarianceValue { get; set; }
        public decimal CountShortValue { get; set; }
        public decimal DisposalValue { get; set; }
        public int StockCountCount { get; set; }
        public List<StockLossRowModel> ListWarehouse { get; set; } = [];
        public List<StockLossRowModel> ListCategory { get; set; } = [];
        public List<StockLossRowModel> ListTopItem { get; set; } = [];
        public List<StockLossRowModel> ListDisposal { get; set; } = [];
    }
}
