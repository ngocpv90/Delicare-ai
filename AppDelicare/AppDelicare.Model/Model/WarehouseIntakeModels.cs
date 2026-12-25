namespace AppDelicare.Model.Model
{
    /// <summary>KHO-3 (D-182 a): bảng "Kho hôm nay" – mặt hàng NCC × tiến độ (Chờ nhận → Chờ giao sơ chế → Đang sơ chế → Chờ nhập kho → Đã nhập kho).</summary>
    public sealed class WarehouseIntakeModel
    {
        public const string WaitReceive = "WAIT_RECEIVE", WaitGive = "WAIT_GIVE", InPrep = "IN_PREP", WaitPost = "WAIT_POST", Posted = "POSTED";
        public DateTime Date { get; set; }
        public DateTime Now { get; set; }
        /// <summary>Chế độ sơ chế FULL (có các chặng sơ chế); khác FULL: Chờ nhận → Đã nhập kho.</summary>
        public bool PrepFull { get; set; }
        /// <summary>KHO-FIX-2.8: BusinessRules:Prep:ScanAfterPrep – tab Nhập kho có ô quét tem (mặc định tắt).</summary>
        public bool ScanAfterPrep { get; set; }
        public int UndoSeconds { get; set; }
        public bool CanReceive { get; set; }
        public bool CanGive { get; set; }
        public bool CanPost { get; set; }
        public int CountWaitReceive { get; set; }
        public int CountWaitGive { get; set; }
        public int CountInPrep { get; set; }
        public int CountWaitPost { get; set; }
        public int CountPosted { get; set; }
        public int CountAll { get; set; }
        public List<WarehouseIntakeSupplierModel> ListSupplier { get; set; } = [];
        public List<WarehouseIntakeRowModel> ListRow { get; set; } = [];
    }

    public sealed class WarehouseIntakeSupplierModel
    {
        public Guid SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public DateTime? EarliestExpected { get; set; }
        public int? OverdueMinutes { get; set; }
        public int LineCount { get; set; }
        public int WaitReceiveCount { get; set; }
    }

    public sealed class WarehouseIntakeRowModel
    {
        /// <summary>Khóa dòng: Id dòng phiếu nhập; dòng chưa nhận = Id dòng đơn mua.</summary>
        public Guid Key { get; set; }
        public string? Stage { get; set; }
        public string? StageName { get; set; }
        public Guid SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public Guid? PurchaseOrderId { get; set; }
        public string? PurchaseOrderNumber { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public string? UnitName { get; set; }
        public bool RequiresPrep { get; set; }
        public decimal? OrderedQuantity { get; set; }
        public decimal? ReceivedQuantity { get; set; }
        public decimal? OutputQuantity { get; set; }
        public decimal? WastePercent { get; set; }
        public DateTime? ExpectedAt { get; set; }
        public Guid? GoodsReceiptId { get; set; }
        public string? GoodsReceiptNumber { get; set; }
        public Guid? GoodsReceiptLineId { get; set; }
        public DateTime? ReceivedAt { get; set; }
        public bool QcPending { get; set; }
        public Guid? LotId { get; set; }
        public Guid? PrepOrderId { get; set; }
        public string? PrepOrderNumber { get; set; }
        public DateTime? GivenAt { get; set; }
        public DateTime? WeighedAt { get; set; }
        public string? WeighedByName { get; set; }
        /// <summary>Lô của tem cần in ở chặng hiện tại (lô nhận / lô sau sơ chế).</summary>
        public Guid? LabelLotId { get; set; }
        /// <summary>null = chưa có lô để in; true / false = đã / chưa in tem.</summary>
        public bool? LabelPrinted { get; set; }
        /// <summary>Hao hụt lệch TB – nhập kho phải cân kiểm.</summary>
        public bool NeedsCheck { get; set; }
        public decimal? AverageWastePercent { get; set; }
        /// <summary>Kho bỏ tích "giao sơ chế" khi nhận (để lại).</summary>
        public bool Held { get; set; }
        public List<string> ListAttention { get; set; } = [];
        /// <summary>KHO-FIX-1.3: dòng không nhập kho được (lô hết tồn / quá hạn chờ QA) – không mở hộp cân kiểm, nhập kho hàng loạt bỏ qua và nêu lý do.</summary>
        public string? BlockReason { get; set; }
        /// <summary>XNK-1.5 (D-218 i): người nhận từ NCC · người sửa số nhận gần nhất · người cân sau sơ chế · người nhập kho (tên, vai trò, giờ).</summary>
        public XnkActorModel? ReceivedBy { get; set; }
        public XnkActorModel? AdjustedBy { get; set; }
        public XnkActorModel? WeighedBy { get; set; }
        public XnkActorModel? PostedBy { get; set; }
        /// <summary>XNK-1.6 (D-218 m): còn sửa số nhận được (phiếu đã ghi sổ, dòng đạt, chưa cân sau sơ chế) – máy chủ kiểm lại lúc sửa (lô đã xuất → kiểm kê).</summary>
        public bool CanAdjust { get; set; }
        /// <summary>XNK-1.5 (D-218 b): lô đang giữ chờ khai lại danh mục sơ chế.</summary>
        public bool CatalogHeld { get; set; }
        /// <summary>NAP-1.5: hàng của tồn đầu kỳ (không có đơn mua / phiếu nhận).</summary>
        public bool IsOpening { get; set; }
    }
}

namespace AppDelicare.Model.Model
{
    /// <summary>KHO-3.2 (D-182 i): màn Tình trạng kho (Trưởng kho / COO) – 4 câu hỏi, mỗi câu 1 danh sách ngắn.</summary>
    public sealed class WarehouseStatusModel
    {
        public DateTime Now { get; set; }
        public int ExpiryHours { get; set; }
        /// <summary>1. Hàng sắp hết hạn / quá hạn giữ.</summary>
        public List<WarehouseStatusItemModel> ListExpiry { get; set; } = [];
        /// <summary>2. Hàng nhập bị kẹt (quá hẹn chưa nhận, chưa giao sơ chế, giao chưa cân, cân chưa nhập kho).</summary>
        public List<WarehouseStatusItemModel> ListStuck { get; set; } = [];
        /// <summary>3. Dưới ngưỡng an toàn (kèm hẹn giao + đang nhập – sơ chế).</summary>
        public List<WarehouseStatusItemModel> ListMinStock { get; set; } = [];
        /// <summary>4. Hao hụt sơ chế lệch TB + sự cố NCC trong 7 ngày.</summary>
        public List<WarehouseStatusItemModel> ListWaste { get; set; } = [];
        public int SupplierIssueCount7 { get; set; }
        /// <summary>
        /// 5. KHO-3.7 (D-186 d): cách ghi số cân 7 ngày theo người nhận (đọc nhật ký cách nhập) – % dòng cân "xác nhận theo đặt", chênh lệch TB của dòng Cân thật;
        /// Tone danger = "nghi không cân" (dòng Cân thật hay lệch mà dòng xác nhận luôn khớp).
        /// </summary>
        public List<WarehouseStatusItemModel> ListWeighing { get; set; } = [];
    }

    public sealed class WarehouseStatusItemModel
    {
        public string? Title { get; set; }
        public string? Detail { get; set; }
        /// <summary>danger / warn / ok.</summary>
        public string? Tone { get; set; }
        public string? Link { get; set; }
        public DateTime? At { get; set; }
    }
}
