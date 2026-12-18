namespace AppDelicare.Model.Model
{
    /// <summary>SCB-1.5 (D-161 i): 1 đường trên biểu đồ hao hụt sơ chế theo tháng (1 NCC hoặc TB chung).</summary>
    public sealed class WasteSeriesModel
    {
        public Guid? SupplierId { get; set; }
        public string? Name { get; set; }
        /// <summary>Hao hụt % theo từng tháng của <see cref="WasteDashboardModel.ListMonth"/>; null = tháng đó không có phiếu.</summary>
        public List<decimal?> ListValue { get; set; } = [];
    }

    /// <summary>SCB-1.5 (R13): so NCC theo giá thực sau sơ chế = tiền mua ÷ kg sau = giá mua ÷ (1 − hao hụt).</summary>
    public sealed class WasteSupplierRowModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public string? UnitName { get; set; }
        public Guid? SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public decimal InputQuantity { get; set; }
        public decimal OutputQuantity { get; set; }
        /// <summary>Giá mua bình quân theo khối lượng (đ / đơn vị thô).</summary>
        public decimal? PurchasePrice { get; set; }
        public decimal? WastePercent { get; set; }
        public decimal? RealPrice { get; set; }
        public int SampleCount { get; set; }
        /// <summary>Giá thực thấp nhất của nguyên liệu trong kỳ.</summary>
        public bool IsBest { get; set; }
        /// <summary>Ít hơn <c>Waste:FewSamplesPerMonth</c> phiếu – số chưa đủ tin cậy.</summary>
        public bool FewSamples { get; set; }
        /// <summary>D-162 f: dòng mua thẳng mã Đã sơ chế (NCC giao sơ chế sẵn) – hao hụt sơ chế 0, giá thực = giá mua.</summary>
        public bool IsPreppedPurchase { get; set; }
    }

    /// <summary>SCB-1.5: cảnh báo bất thường – sơ chế lệch TB 30 ngày &gt; ngưỡng, giao thiếu so phiếu giao NCC (khâu A → B).</summary>
    public sealed class WasteAlertModel
    {
        /// <summary>PREP / DELIVERY.</summary>
        public string Stage { get; set; } = string.Empty;
        public string? StageName { get; set; }
        public DateTime Date { get; set; }
        public string? IngredientName { get; set; }
        public string? SupplierName { get; set; }
        public string? DocumentNumber { get; set; }
        /// <summary>Phiếu sơ chế (PREP) hoặc phiếu nhập (DELIVERY) – để mở chi tiết.</summary>
        public Guid DocumentId { get; set; }
        public decimal? Value { get; set; }
        public decimal? Average { get; set; }
        public string? Detail { get; set; }
        /// <summary>SCB-4.2: dải bình thường đã dùng để xét (chuẩn đã duyệt ± K × MAD / trung vị ± K × MAD / TB 30 ngày ± ngưỡng).</summary>
        public decimal? BandLow { get; set; }
        public decimal? BandHigh { get; set; }
        public decimal? Standard { get; set; }
        public string? Basis { get; set; }
        public Guid? IngredientId { get; set; }
        /// <summary>HHN-1 (D-203 c): BAD (lệch gấp đôi dải) / WARN.</summary>
        public string? Level { get; set; }
        /// <summary>HHN-1 (D-203 i): khóa chống trùng "Giao xử lý" = WASTE:&lt;khâu&gt;:&lt;số phiếu&gt;:&lt;nguyên liệu&gt;.</summary>
        public string? SourceKey { get; set; }
        /// <summary>Việc đã giao từ bất thường này (WorkTask cùng SourceKey) – số việc + trạng thái.</summary>
        public string? TaskNo { get; set; }
        public string? TaskStatus { get; set; }
    }

    /// <summary>HHN-1 (D-203 c): một khâu trên chuỗi 5 khâu của Tổng quan – tiền, %, chuẩn, tháng trước, trạng thái, lý do.</summary>
    public sealed class WasteStageCardModel
    {
        /// <summary>RECEIVE | PREP | COOK | SERVE | STOCK.</summary>
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>Đo cái gì (câu ngắn).</summary>
        public string? Description { get; set; }
        /// <summary>Tiền hao hụt (đ); null = chưa quy được ra tiền (vd chưa tính giá vốn suất).</summary>
        public decimal? Amount { get; set; }
        public decimal? Percent { get; set; }
        public decimal? TargetPercent { get; set; }
        public decimal? PrevAmount { get; set; }
        /// <summary>OK / WARN / BAD / NONE (chưa có số liệu).</summary>
        public string Status { get; set; } = "NONE";
        public string? Reason { get; set; }
        /// <summary>Tab chi tiết: sup · ing · iv · loss · book (Sổ sản xuất › Hao hụt suất).</summary>
        public string? Tab { get; set; }
    }

    /// <summary>HHN-1 (D-203 c): Tổng quan – kết luận to + 5 khâu + bất thường + NCC cần xem lại.</summary>
    public sealed class WasteOverviewModel
    {
        public DateTime Month { get; set; }
        public DateTime ToDate { get; set; }
        public bool IsCurrent { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal? PrevTotalAmount { get; set; }
        /// <summary>Giá trị nhập tháng (phiếu nhập Đã ghi sổ: SL đạt × đơn giá) – mẫu số %.</summary>
        public decimal PurchaseValue { get; set; }
        public decimal? PercentOfPurchase { get; set; }
        public string Status { get; set; } = "OK";
        public int BadCount { get; set; }
        public int WarnCount { get; set; }
        public List<WasteStageCardModel> ListStage { get; set; } = [];
        public List<WasteAlertModel> ListAlert { get; set; } = [];
        /// <summary>NCC cần xem lại / theo dõi (tối đa 3, nhiều tiền mất thêm trước).</summary>
        public List<WasteSupplierEvalModel> ListSupplierReview { get; set; } = [];
        public int SupplierReviewCount { get; set; }
        public int IvOverCount { get; set; }
        public int NoRecipeDishCount { get; set; }
        public int MissingWeighCount { get; set; }
        /// <summary>Đề xuất chuẩn hao hụt đang chờ duyệt.</summary>
        public int PendingStandardCount { get; set; }
        public string? PrepMode { get; set; }
    }

    /// <summary>HHN-1 (D-203 c): tiền hao hụt theo khâu 6 tháng (cột chồng).</summary>
    public sealed class WasteTrendModel
    {
        public List<string> ListMonth { get; set; } = [];
        /// <summary>Theo khâu: Code, Name, ListValue (đ) theo từng tháng của ListMonth.</summary>
        public List<WasteTrendSeriesModel> ListStage { get; set; } = [];
        public List<decimal> ListTotal { get; set; } = [];
        /// <summary>Tháng cuối là tháng đang chạy.</summary>
        public bool LastIsCurrent { get; set; }
    }

    public sealed class WasteTrendSeriesModel
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public List<decimal> ListValue { get; set; } = [];
    }

    /// <summary>HHN-1 (D-203 d): một NCC trong tháng – sơ chế vs chuẩn, giao thiếu, sự cố mở, đúng hạn, tiền mất thêm, đánh giá.</summary>
    public sealed class WasteSupplierEvalModel
    {
        public Guid SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public string? GroupName { get; set; }
        public decimal? PrepWastePercent { get; set; }
        public decimal? PrepTargetPercent { get; set; }
        /// <summary>Kg sơ chế trước (phiếu 1 NCC / đo đối chứng).</summary>
        public decimal PrepInputQuantity { get; set; }
        public int PrepOrderCount { get; set; }
        /// <summary>NCC giao sẵn mã đã sơ chế (không qua phiếu sơ chế).</summary>
        public bool PreppedPurchase { get; set; }
        public decimal PrepExcessAmount { get; set; }
        public decimal? ShortPercent { get; set; }
        public decimal ShortAmount { get; set; }
        public int ShortCount { get; set; }
        public int OpenIssueCount { get; set; }
        public decimal? OnTimePct { get; set; }
        public int ReceiptCount { get; set; }
        /// <summary>= phần hao hụt sơ chế vượt chuẩn × giá mua + tiền giao thiếu.</summary>
        public decimal LostAmount { get; set; }
        /// <summary>OK (Tốt) / WARN (Theo dõi) / BAD (Cần xem lại).</summary>
        public string Rating { get; set; } = "OK";
        public string? Reason { get; set; }
        /// <summary>Hao hụt sơ chế theo nguyên liệu của NCC (trang NCC › tab Hao hụt).</summary>
        public List<WasteSupplierIngredientModel> ListIngredient { get; set; } = [];
    }

    public sealed class WasteSupplierIngredientModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public decimal InputQuantity { get; set; }
        public decimal? WastePercent { get; set; }
        public decimal? TargetPercent { get; set; }
        public decimal ExcessAmount { get; set; }
        public int OrderCount { get; set; }
    }

    public sealed class WasteSuppliersModel
    {
        public DateTime Month { get; set; }
        public DateTime ToDate { get; set; }
        public List<WasteSupplierEvalModel> ListSupplier { get; set; } = [];
        public List<string> ListGroup { get; set; } = [];
    }

    /// <summary>SCB-1.5 (D-161 i – mockup M6): Điều hành › Hao hụt &amp; nhà cung cấp.</summary>
    public sealed class WasteDashboardModel
    {
        public DateTime Month { get; set; }
        public DateTime ToDate { get; set; }
        public decimal AlertDeltaPct { get; set; }
        public string? PrepMode { get; set; }
        /// <summary>Hao hụt sơ chế TB kỳ (bình quân theo khối lượng).</summary>
        public decimal? PrepWastePercent { get; set; }
        public decimal? PrevPrepWastePercent { get; set; }
        public decimal PrepWasteAmount { get; set; }
        public decimal DeliveryShortAmount { get; set; }
        public decimal? DeliveryShortPercent { get; set; }
        public int PrepOrderCount { get; set; }
        public int MissingWeighCount { get; set; }
        /// <summary>D-162 c: phiếu gộp nhiều NCC (không đo đối chứng) trong tháng – vào hao hụt tổng, không vào so NCC.</summary>
        public int MixedOrderCount { get; set; }
        public List<IdNameModel> ListIngredient { get; set; } = [];
        public Guid? IngredientId { get; set; }
        public string? IngredientName { get; set; }
        /// <summary>Nhãn tháng của biểu đồ (6 tháng tới tháng đang xem): "T7" … "T12".</summary>
        public List<string> ListMonth { get; set; } = [];
        public List<WasteSeriesModel> ListSeries { get; set; } = [];
        public WasteSeriesModel? Overall { get; set; }
        /// <summary>SCB-4.2: chuẩn sơ chế chung đã duyệt + dải hiện tại của nguyên liệu trên biểu đồ (vẽ đường ngang).</summary>
        public decimal? StandardPercent { get; set; }
        public decimal? BandLow { get; set; }
        public decimal? BandHigh { get; set; }
        public string? BandBasis { get; set; }
        public List<WasteSupplierRowModel> ListSupplier { get; set; } = [];
        public List<WasteAlertModel> ListAlert { get; set; } = [];
        /// <summary>KH-TEST-1.4 (D-199 – T2): Tổng quan đủ 4 khâu theo luồng – Nhận hàng · Sơ chế · Nấu · Chia &amp; giao (dùng lại số đã có, không tính lại).</summary>
        public List<WasteStageModel> ListStage { get; set; } = [];
        /// <summary>Số món có mẻ trong tháng nhưng chưa có công thức – không vào tỷ lệ khâu Nấu.</summary>
        public int NoRecipeDishCount { get; set; }
    }

    /// <summary>KH-TEST-1.4 (T2): một khâu trên Tổng quan hao hụt.</summary>
    public sealed class WasteStageModel
    {
        /// <summary>RECEIVE | PREP | COOK | SERVE.</summary>
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public decimal? Percent { get; set; }
        public decimal? Quantity { get; set; }
        /// <summary>Đơn vị của Quantity (kg / suất); trống khi các dòng khác đơn vị.</summary>
        public string? UnitName { get; set; }
        public decimal? Amount { get; set; }
        public string Basis { get; set; } = string.Empty;
        /// <summary>Ghi chú phụ (vd "2 nguyên liệu vượt chuẩn", "5 món chưa có công thức").</summary>
        public string? Note { get; set; }
        /// <summary>Tab / màn xem chi tiết: iv (Định mức vs thực xuất), book (Sổ sản xuất), ov.</summary>
        public string? Detail { get; set; }
    }

    public sealed class IdNameModel
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
    }
}
