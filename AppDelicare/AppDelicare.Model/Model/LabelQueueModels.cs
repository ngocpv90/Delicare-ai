namespace AppDelicare.Model.Model
{
    /// <summary>KHO-2.3 (D-164 k): màn "Chờ in tem" – lô chưa in tem (<c>MaterialLot.LabelPrintedAt</c> null) hoặc đã in hôm nay, nhóm theo phiên.</summary>
    public sealed class LabelQueueModel
    {
        /// <summary>pending (Chờ in) / printed (Đã in hôm nay).</summary>
        public string Tab { get; set; } = "pending";
        public int PendingCount { get; set; }
        public int PrintedTodayCount { get; set; }
        /// <summary>Đếm theo nguồn (chip lọc): RECEIPT · PREP · KSTORE · OTHER.</summary>
        public List<LabelQueueSourceModel> ListSource { get; set; } = [];
        public List<LabelQueueGroupModel> ListGroup { get; set; } = [];
        public int MaxLabels { get; set; }
    }

    public sealed class LabelQueueSourceModel
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public sealed class LabelQueueGroupModel
    {
        public string Key { get; set; } = string.Empty;
        /// <summary>vd "Nhận hàng · NCC Sơn Lâm · 05:42", "Sau sơ chế · 08:12".</summary>
        public string Name { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public DateTime At { get; set; }
        public List<LabelQueueItemModel> ListItem { get; set; } = [];
    }

    public sealed class LabelQueueItemModel
    {
        public Guid MaterialLotId { get; set; }
        public string? LotNumber { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public string? WarehouseName { get; set; }
        public decimal Quantity { get; set; }
        public string? UnitName { get; set; }
        public string? CreatedByName { get; set; }
        public DateTime CreatedDate { get; set; }
        public DateTime? LabelPrintedAt { get; set; }
        public int LabelPrintCount { get; set; }
        /// <summary>Số tem gợi ý (mặc định 1 – người dùng sửa).</summary>
        public int SuggestedCopies { get; set; } = 1;
    }
}
