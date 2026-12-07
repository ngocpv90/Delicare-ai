namespace AppDelicare.Model.Model
{
    /// <summary>SCB-1.4 (D-161 c): dòng phiếu sơ chế – trước sơ chế theo NCC / lô; sau sơ chế = phần chia theo tỷ lệ khối lượng (R4) hoặc số cân riêng khi đo đối chứng.</summary>
    public sealed class PrepOrderLineModel
    {
        public Guid Id { get; set; }
        public Guid? GoodsReceiptLineId { get; set; }
        public string? GoodsReceiptNumber { get; set; }
        public Guid? LotId { get; set; }
        public string? LotNumber { get; set; }
        public Guid? SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public decimal InputQuantity { get; set; }
        public decimal? UnitCost { get; set; }
        public decimal? InputAmount { get; set; }
        public decimal? OutputQuantity { get; set; }
        /// <summary>Khối lượng hao hụt của dòng = trước − sau.</summary>
        public decimal? WasteQuantity { get; set; }
        public decimal? WastePercent { get; set; }
        /// <summary>R13: giá thực / kg sau sơ chế của NCC này = tiền mua ÷ kg sau.</summary>
        public decimal? RealUnitCost { get; set; }
    }

    /// <summary>SCB-1.4: phiếu sơ chế (thẻ trên màn Sơ chế hôm nay + chi tiết).</summary>
    public sealed class PrepOrderModel
    {
        public Guid Id { get; set; }
        public string? PrepOrderNumber { get; set; }
        public DateTime PrepDate { get; set; }
        public DateTime CreatedDate { get; set; }
        public string? CreatedByName { get; set; }
        public Guid? WarehouseId { get; set; }
        public string? WarehouseName { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public Guid? PreppedIngredientId { get; set; }
        public string? PreppedIngredientName { get; set; }
        public string? UnitName { get; set; }
        public string? Mode { get; set; }
        public string? ModeName { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        public decimal InputQuantity { get; set; }
        public decimal? OutputQuantity { get; set; }
        public decimal? WasteQuantity { get; set; }
        public decimal? WastePercent { get; set; }
        public decimal InputAmount { get; set; }
        /// <summary>Giá trị chuyển nguyên: đơn giá / kg sau sơ chế = tiền mua ÷ kg sau (R13).</summary>
        public decimal? OutputUnitCost { get; set; }
        /// <summary>Hao hụt TB 30 ngày của nguyên liệu (phiếu đã nhập kho, bình quân theo khối lượng); null = chưa có mẫu.</summary>
        public decimal? AverageWastePercent30 { get; set; }
        public int AverageSampleCount30 { get; set; }
        /// <summary>Hao hụt lệch TB 30 ngày quá ngưỡng <c>BusinessRules:Waste:AlertDeltaPct</c>.</summary>
        public bool WasteAlert { get; set; }
        public bool IsControl { get; set; }
        public string? ControlNote { get; set; }
        public Guid? OutputLotId { get; set; }
        public string? OutputLotNumber { get; set; }
        public DateTime? PostedAt { get; set; }
        public string? PostedByName { get; set; }
        public string? Note { get; set; }
        public bool CanPost { get; set; }
        public bool CanCancel { get; set; }
        public List<PrepOrderLineModel> ListLine { get; set; } = [];
    }

    /// <summary>SCB-1.4: màn "Sơ chế hôm nay" – chip Chờ cân sau / Đã nhập kho / Thiếu số cân + thẻ phiếu.</summary>
    public sealed class PrepBoardModel
    {
        public DateTime Date { get; set; }
        public string? Mode { get; set; }
        public string? ModeName { get; set; }
        public bool Enabled { get; set; }
        /// <summary>Ngưỡng cảnh báo lệch TB (điểm %).</summary>
        public decimal AlertDeviationPoints { get; set; }
        public int CountWaiting { get; set; }
        public int CountPosted { get; set; }
        public int CountMissing { get; set; }
        /// <summary>Phiếu Nháp của ngày (chờ cân sau).</summary>
        public List<PrepOrderModel> ListWaiting { get; set; } = [];
        /// <summary>Phiếu Nháp của ngày trước chưa cân (thiếu số cân).</summary>
        public List<PrepOrderModel> ListMissing { get; set; } = [];
        /// <summary>Phiếu đã nhập kho trong ngày.</summary>
        public List<PrepOrderModel> ListPosted { get; set; } = [];
    }
}
