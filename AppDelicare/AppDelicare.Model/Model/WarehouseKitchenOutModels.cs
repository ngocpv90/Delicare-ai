namespace AppDelicare.Model.Model
{
    /// <summary>
    /// KHO-5.2 (D-188 c, l): cờ dùng chung của màn "Việc kho hôm nay" (một màn tab theo bước) + chỉ số cạnh tên màn.
    /// Chỉ đọc – không bảng / cột mới.
    /// </summary>
    public sealed class WarehouseTodaySetupModel
    {
        public DateTime Date { get; set; }
        public DateTime Now { get; set; }
        /// <summary>Prep:Mode – OFF / MEASURE / FULL.</summary>
        public string PrepMode { get; set; } = "OFF";
        /// <summary>Có kho bảo quản (WarehouseType KITCHEN) trong phạm vi kho của người dùng.</summary>
        public bool HasKitchenStore { get; set; }
        /// <summary>KitchenStore:Enabled – kho bảo quản cấp xong thì trừ dòng phiếu xuất Nháp của Kho.</summary>
        public bool KitchenStoreEnabled { get; set; }
        public bool LeftoverEnabled { get; set; }
        public int UndoSeconds { get; set; }
        public int PrepOverdueHours { get; set; }
        /// <summary>Số dòng bếp cân nhận lệch quá ngưỡng hôm nay (theo phạm vi kho).</summary>
        public int KitchenDeviationCount { get; set; }
        public decimal KitchenReceiveTolerancePercent { get; set; }
    }

    /// <summary>KHO-5.2 (D-188 h): tab "Xuất cho bếp" – mẻ của ngày theo ca × nguyên liệu (kho bảo quản cấp · phiếu Kho + lô · bếp nhận).</summary>
    public sealed class WarehouseKitchenOutModel
    {
        public DateTime Date { get; set; }
        public string? ShiftCode { get; set; }
        public bool HasKitchenStore { get; set; }
        public bool KitchenStoreEnabled { get; set; }
        public decimal TolerancePercent { get; set; }
        public bool CanPost { get; set; }
        public bool CanSupply { get; set; }
        public List<WarehouseKitchenOutShiftModel> ListShift { get; set; } = [];
        public List<WarehouseKitchenOutBatchModel> ListBatch { get; set; } = [];
        /// <summary>Nhóm phiếu xuất ca còn Nháp của ca đang chọn – khóa cho <c>MaterialIssue/PostShift</c>.</summary>
        public List<WarehouseKitchenOutPostModel> ListPost { get; set; } = [];
        /// <summary>XK-1 (D-195 e): bếp xin xuất thêm còn chờ kho (phiếu Bổ sung Nháp) – trong phạm vi kho.</summary>
        public List<IssueExtraRequestModel> ListExtraRequest { get; set; } = [];
        /// <summary>XK-1: phiếu xuất Bổ sung / Khác lập trong ngày (đã ghi sổ / nháp kho tự lập / không xuất).</summary>
        public List<IssueExtraRequestModel> ListExtraToday { get; set; } = [];
    }

    public sealed class WarehouseKitchenOutShiftModel
    {
        public string? ShiftCode { get; set; }
        public string? ShiftName { get; set; }
        public int BatchCount { get; set; }
        public int DraftLineCount { get; set; }
    }

    public sealed class WarehouseKitchenOutPostModel
    {
        public string? Tag { get; set; }
        public string? PlanNumber { get; set; }
        public int DraftCount { get; set; }
        public int DraftLineCount { get; set; }
        public int UnconfirmedLineCount { get; set; }
    }

    public sealed class WarehouseKitchenOutBatchModel
    {
        public Guid ProductionBatchId { get; set; }
        public string? BatchNumber { get; set; }
        public string? DishName { get; set; }
        public string? Status { get; set; }
        public DateTime? StartAt { get; set; }
        public string? ShiftCode { get; set; }
        public string? ShiftName { get; set; }
        public Guid ProductionOrderId { get; set; }
        public string? ProductionOrderNumber { get; set; }
        public List<WarehouseKitchenOutLineModel> ListLine { get; set; } = [];
    }

    public sealed class WarehouseKitchenOutLineModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public string? UnitName { get; set; }
        /// <summary>Cần cho mẻ = phần kho bảo quản đã cấp (quy về mã cần) + dòng phiếu Kho (Nháp / đã ghi sổ).</summary>
        public decimal NeedQuantity { get; set; }
        /// <summary>① Kho bảo quản đã cấp cho mẻ (bút toán KitchenSupply, cùng mã nguyên liệu).</summary>
        public decimal SuppliedQuantity { get; set; }
        /// <summary>② Phần Kho xuất (dòng phiếu xuất của lệnh).</summary>
        public decimal IssueQuantity { get; set; }
        /// <summary>KBEP-1: phiếu xuất ca dùng chung cho n mẻ của lệnh (số trên dòng = phần của mẻ theo tỷ lệ suất); 0 = phiếu riêng.</summary>
        public int SharedBatchCount { get; set; }
        public Guid? MaterialIssueId { get; set; }
        public string? MaterialIssueNumber { get; set; }
        /// <summary>Draft / Issued (trạng thái phiếu Kho của dòng).</summary>
        public string? IssueStatus { get; set; }
        public string? LotNumber { get; set; }
        public bool LotConfirmed { get; set; }
        public string? FefoDeviationReason { get; set; }
        /// <summary>Bếp cân nhận (null = chưa cân).</summary>
        public decimal? ReceivedQuantity { get; set; }
        public decimal? DeviationPercent { get; set; }
        public bool Deviation { get; set; }
    }

    /// <summary>KHO-5.2 (D-188 k): tab "Đã xong" – việc kho đã làm trong ngày (lúc · việc · kho · người làm).</summary>
    public sealed class WarehouseDoneModel
    {
        public DateTime At { get; set; }
        /// <summary>RECEIVE · WEIGH · POST · ISSUE · SUPPLY · LEFTOVER · TRANSFER · COUNT · DISPOSAL · OTHER.</summary>
        public string? Kind { get; set; }
        public string? Title { get; set; }
        public string? WarehouseName { get; set; }
        public bool KitchenStore { get; set; }
        public string? ByName { get; set; }
        public string? Link { get; set; }
    }
}
