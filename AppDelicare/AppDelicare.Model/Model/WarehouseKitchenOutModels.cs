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
        /// <summary>XNK-1.2 (D-218 e): ca đang chọn theo tổng nguyên liệu cả ca (mặc định của tab) – mỗi nguyên liệu một dòng, xếp vào khối kho đang giữ phiếu.</summary>
        public List<WarehouseKitchenOutItemModel> ListItem { get; set; } = [];
        /// <summary>XNK-1.2 (D-218 d): kho có phiếu xuất ca Nháp của ca đang chọn – mỗi kho một khối, nút "Ghi sổ xuất" theo kho (MaterialIssue/PostShiftByWarehouse).</summary>
        public List<WarehouseKitchenOutStoreModel> ListStore { get; set; } = [];
        /// <summary>XNK-1.1 (D-218 c): dòng phiếu do hệ thống tự thêm khi hàng vào kho (ca đang chọn).</summary>
        public List<WarehouseKitchenOutNoteModel> ListAutoAdded { get; set; } = [];
        /// <summary>XNK-1.1 (D-218 f): ca đã giảm suất sau chốt mà phiếu Nháp còn nhiều hơn số bếp cần (chưa chọn Lấy số mới / Giữ số cũ sau lần giảm mới nhất).</summary>
        public List<WarehouseKitchenOutDecreaseModel> ListDecrease { get; set; } = [];
        /// <summary>KHO-FIX-2.2: lần ghi sổ xuất ca gần nhất của ca đang chọn (dải xanh "Đã xuất n mặt hàng lúc … – Hủy lần xuất này"); null = chưa ghi sổ.</summary>
        public WarehouseKitchenOutPostedModel? LastPosted { get; set; }
        /// <summary>Kế hoạch SX của ca đang chọn (nút Lấy số mới / Giữ số cũ – MaterialIssue/ResolveShiftDecrease).</summary>
        public Guid? ProductionPlanId { get; set; }
        /// <summary>Số suất đã giảm sau chốt của ca đang chọn (0 = không giảm).</summary>
        public decimal DecreasedPortions { get; set; }
    }

    /// <summary>XNK-1.2 (D-218 e): một nguyên liệu của ca – Cần cả ca · Đã xuất · Xuất lần này · Lô · Còn thiếu + đang ở đâu.</summary>
    public sealed class WarehouseKitchenOutItemModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public string? UnitName { get; set; }
        /// <summary>Kho chính của dòng (kho giữ phần phiếu lớn nhất); null = chưa có phiếu ở kho nào (còn thiếu cả).</summary>
        public Guid? WarehouseId { get; set; }
        public string? WarehouseName { get; set; }
        /// <summary>Cần cả ca = công thức × suất (hàm mẻ, đơn vị tồn) − kho bảo quản đã cấp.</summary>
        public decimal NeedQuantity { get; set; }
        /// <summary>Kho bảo quản đã cấp cho mẻ của ca (đã trừ khỏi Cần cả ca).</summary>
        public decimal SuppliedQuantity { get; set; }
        /// <summary>Đã xuất (phiếu đã ghi sổ của lệnh, mọi loại).</summary>
        public decimal IssuedQuantity { get; set; }
        /// <summary>Xuất lần này (phiếu Nháp của lệnh).</summary>
        public decimal DraftQuantity { get; set; }
        /// <summary>Còn thiếu = Cần cả ca − Đã xuất − Xuất lần này (≥ 0).</summary>
        public decimal ShortQuantity { get; set; }
        /// <summary>Đã xuất dư so với Cần cả ca (nhận lại qua Giao dư).</summary>
        public decimal OverQuantity { get; set; }
        /// <summary>Công thức có nguyên liệu nhưng không quy được về đơn vị tồn – Cần cả ca lấy theo phiếu.</summary>
        public bool UnitMissing { get; set; }
        public string? LotNumber { get; set; }
        public bool LotConfirmed { get; set; }
        /// <summary>Phần chia nhiều kho, vd "Kho khô 2 · Kho mát 1" (rỗng = một kho).</summary>
        public string? PartText { get; set; }
        /// <summary>Phiếu Nháp chứa dòng (nút Quét tem / Sửa phiếu).</summary>
        public List<WarehouseKitchenOutIssueRefModel> ListDraftIssue { get; set; } = [];
        /// <summary>Phần còn thiếu đang ở đâu (Chờ NCC giao, hẹn … / Đang sơ chế / Chờ nhập kho / Chờ giao bù / Chưa có nguồn).</summary>
        public List<WarehouseKitchenOutWhereModel> ListWhere { get; set; } = [];
        /// <summary>KHO-FIX-2.2 (D-197 e): hàng tươi / sơ chế / mát / đông – phải quét tem trước khi ghi sổ (không có đường chọn tay).</summary>
        public bool MustScan { get; set; }
        /// <summary>Số "Xuất lần này" chưa quét tem (dòng có lô chưa xác nhận).</summary>
        public decimal UnscannedQuantity { get; set; }
        /// <summary>Món dùng nguyên liệu trong ca, vd "Gà kho · Gà rang".</summary>
        public string? DishText { get; set; }
        /// <summary>Có dòng hệ thống vừa tự thêm khi hàng vào kho.</summary>
        public bool AutoAdded { get; set; }
        /// <summary>KHO-FIX-2.2: phiếu Nháp nhiều hơn bếp cần sau giảm suất (số dư theo dòng).</summary>
        public decimal ExcessQuantity { get; set; }
    }

    public sealed class WarehouseKitchenOutIssueRefModel
    {
        public Guid Id { get; set; }
        public string? IssueNumber { get; set; }
    }

    public sealed class WarehouseKitchenOutWhereModel
    {
        public string? Text { get; set; }
        /// <summary>Màu nhãn: orange · purple · blue · red.</summary>
        public string? Tone { get; set; }
    }

    public sealed class WarehouseKitchenOutStoreModel
    {
        public Guid WarehouseId { get; set; }
        public string? WarehouseName { get; set; }
        /// <summary>Khóa nhóm kế hoạch × ca cho MaterialIssue/PostShiftByWarehouse.</summary>
        public string? Tag { get; set; }
        public int DraftCount { get; set; }
        public int DraftLineCount { get; set; }
        public int UnconfirmedLineCount { get; set; }
        /// <summary>KHO-FIX-2.2: số mặt hàng chờ xuất của kho / số mặt hàng phải quét mà chưa quét.</summary>
        public int ItemCount { get; set; }
        public int UnscannedItemCount { get; set; }
    }

    public sealed class WarehouseKitchenOutNoteModel
    {
        public string? IngredientName { get; set; }
        public string? Text { get; set; }
    }

    public sealed class WarehouseKitchenOutPostedModel
    {
        public string? Tag { get; set; }
        public DateTime? PostedAt { get; set; }
        public string? PostedByName { get; set; }
        public int IssueCount { get; set; }
        public int ItemCount { get; set; }
        public bool KitchenReceived { get; set; }
        /// <summary>Lý do không hủy được (bếp đã nhận / mẻ đã nấu); null = hủy được (MaterialIssue/CancelShift).</summary>
        public string? CancelBlockedReason { get; set; }
    }

    public sealed class WarehouseKitchenOutDecreaseModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public string? UnitName { get; set; }
        /// <summary>Bếp cần (sau giảm suất, đã trừ kho bảo quản cấp và đã xuất).</summary>
        public decimal NeedQuantity { get; set; }
        /// <summary>Phiếu Nháp đang.</summary>
        public decimal OnIssueQuantity { get; set; }
    }

    public sealed class WarehouseKitchenOutShiftModel
    {
        public string? ShiftCode { get; set; }
        public string? ShiftName { get; set; }
        public int BatchCount { get; set; }
        public int DraftLineCount { get; set; }
        /// <summary>KHO-FIX-2.1 c: số MẶT HÀNG (kho × nguyên liệu) còn chờ xuất của ca – số trên thẻ ca / tab, khớp bảng.</summary>
        public int PendingItemCount { get; set; }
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
