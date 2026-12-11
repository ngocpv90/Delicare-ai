namespace AppDelicare.Model.Model
{
    /// <summary>
    /// SCB-2.2 / 2.3 (D-161 d, e; D-164 d, e, f, j): "Kho bảo quản hôm nay" của Nhân viên kho bảo quản – chuỗi 4 chặng Nhận dư · Cấp cho mẻ · Hạn giữ · Cuối ngày,
    /// bảng Đang giữ. Hạn giữ = <c>MaterialLot.ExpiryDate</c> của lô trong kho bảo quản (hàng dư đã mở / thành phẩm: lô mới, hạn = giờ nhận + KitchenHoldHours;
    /// hàng nguyên bao: giữ lô gốc – hạn gốc).
    /// </summary>
    public sealed class KitchenStoreTodayModel
    {
        public DateTime Date { get; set; }
        public DateTime Now { get; set; }
        public string? FullName { get; set; }
        public string? PlantName { get; set; }
        public Guid? WarehouseId { get; set; }
        public List<WarehouseTodayOptionModel> ListWarehouse { get; set; } = [];
        public bool KitchenStoreEnabled { get; set; }
        public bool LeftoverEnabled { get; set; }
        public bool CanReceive { get; set; }
        public bool CanSupply { get; set; }
        public bool CanDispose { get; set; }
        public bool CanCount { get; set; }
        public int OverdueCount { get; set; }
        public int SoonCount { get; set; }
        /// <summary>Giờ coi là "sắp hết hạn giữ" (cấu hình KitchenStore:SoonHours).</summary>
        public int SoonHours { get; set; }
        public int LabelPendingCount { get; set; }
        public List<KitchenStoreStageModel> ListStage { get; set; } = [];
        public List<MyTaskModel> ListNow { get; set; } = [];
        public List<KitchenHoldingModel> ListHolding { get; set; } = [];
        public List<KitchenReturnTaskModel> ListReturn { get; set; } = [];
        public List<KitchenSupplyTaskModel> ListSupply { get; set; } = [];
    }

    public sealed class KitchenStoreStageModel
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int Done { get; set; }
        public int Total { get; set; }
    }

    /// <summary>Một lô đang giữ trong kho bảo quản.</summary>
    public sealed class KitchenHoldingModel
    {
        public Guid WarehouseId { get; set; }
        public Guid MaterialLotId { get; set; }
        public string? LotNumber { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        /// <summary>RAW / PREPPED / COOKED.</summary>
        public string? ProcessState { get; set; }
        /// <summary>COOKED = Thành phẩm đã nấu · LEFTOVER = Nguyên liệu dư.</summary>
        public string Kind { get; set; } = "LEFTOVER";
        public decimal Quantity { get; set; }
        public Guid? UnitId { get; set; }
        public string? UnitName { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public DateTime? ReceivedDate { get; set; }
        /// <summary>OVERDUE (quá hạn giữ) · SOON (sắp hết) · OK · LOT (nguyên bao – theo hạn gốc lô).</summary>
        public string HoldState { get; set; } = "OK";
        public string? HoldText { get; set; }
        public decimal? UnitCost { get; set; }
        /// <summary>Đã có đề xuất hủy đang chờ duyệt / chờ hủy cho lô này.</summary>
        public bool DisposalPending { get; set; }
    }

    /// <summary>Nhận dư theo ca: các mẻ đã nấu xong trong ngày – bếp giao lại, Nhân viên kho bảo quản cân + nhận.</summary>
    public sealed class KitchenReturnTaskModel
    {
        public string Key { get; set; } = string.Empty;
        public string? ShiftCode { get; set; }
        public string? ShiftName { get; set; }
        public DateTime? At { get; set; }
        public bool Done { get; set; }
        public List<KitchenReturnBatchModel> ListBatch { get; set; } = [];
    }

    public sealed class KitchenReturnBatchModel
    {
        public Guid ProductionBatchId { get; set; }
        public string? BatchNumber { get; set; }
        public Guid DishId { get; set; }
        public string? DishName { get; set; }
        public decimal? Portions { get; set; }
        public DateTime? EndTime { get; set; }
        /// <summary>Đã nhận dư (có bút toán) hoặc đã ghi "không có dư".</summary>
        public bool Done { get; set; }
        public string? DoneText { get; set; }
        /// <summary>SCB-2.3: bếp đã khai dư (màn Bếp hôm nay) – giờ khai; số khai điền sẵn ở DeclaredQuantity từng dòng.</summary>
        public DateTime? DeclaredAt { get; set; }
        public List<KitchenReturnLineModel> ListLine { get; set; } = [];
    }

    /// <summary>Dòng gợi ý nhận dư: nguyên liệu đã xuất cho mẻ (Trả dư) hoặc thành phẩm đã nấu (Nhập thành phẩm dư – mã COOKED, kg).</summary>
    public sealed class KitchenReturnLineModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public string? ProcessState { get; set; }
        /// <summary>RETURN = nguyên liệu dư · COOKED = thành phẩm dư (IngredientId là mã gốc / sơ chế – máy chủ tạo mã COOKED khi nhận).</summary>
        public string Kind { get; set; } = "RETURN";
        public Guid? UnitId { get; set; }
        public string? UnitName { get; set; }
        public decimal? IssuedQuantity { get; set; }
        public Guid? SourceLotId { get; set; }
        public string? SourceLotNumber { get; set; }
        public DateTime? SourceExpiryDate { get; set; }
        public int HoldHours { get; set; }
        /// <summary>SCB-2.3: số bếp khai (kho bảo quản cân lại rồi nhận); null = bếp chưa khai dòng này.</summary>
        public decimal? DeclaredQuantity { get; set; }
        public bool DeclaredUnopened { get; set; }
    }

    /// <summary>Cấp cho mẻ: mẻ sắp nấu cần nguyên liệu đang có ở kho bảo quản (cùng mã, hoặc thành phẩm quy đổi theo hệ số chín).</summary>
    public sealed class KitchenSupplyTaskModel
    {
        public Guid ProductionBatchId { get; set; }
        public string? BatchNumber { get; set; }
        public string? DishName { get; set; }
        public string? ShiftName { get; set; }
        public DateTime? At { get; set; }
        public decimal? Portions { get; set; }
        public bool Done { get; set; }
        public string? DoneText { get; set; }
        public List<KitchenSupplyLineModel> ListLine { get; set; } = [];
    }

    public sealed class KitchenSupplyLineModel
    {
        /// <summary>Nguyên liệu mẻ cần (dòng phiếu xuất Nháp của Kho).</summary>
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public decimal NeedQuantity { get; set; }
        public string? UnitName { get; set; }
        public Guid? MaterialIssueId { get; set; }
        public string? MaterialIssueNumber { get; set; }
        public List<KitchenSupplyLotModel> ListLot { get; set; } = [];
    }

    public sealed class KitchenSupplyLotModel
    {
        public Guid MaterialLotId { get; set; }
        public string? LotNumber { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public string? ProcessState { get; set; }
        public decimal Available { get; set; }
        public string? UnitName { get; set; }
        public DateTime? ExpiryDate { get; set; }
        /// <summary>Hệ số chín TB (kg sau nấu ÷ kg sơ chế) – chỉ với thành phẩm; 1 với cùng mã.</summary>
        public decimal Ratio { get; set; } = 1m;
        /// <summary>Số cấp gợi ý (đơn vị của lô).</summary>
        public decimal Suggest { get; set; }
        /// <summary>Phần trừ khỏi số Kho xuất (đơn vị nguyên liệu mẻ cần) = Suggest ÷ Ratio.</summary>
        public decimal Covers { get; set; }
    }

    // ---------- yêu cầu ----------

    public sealed class KitchenLeftoverRequest
    {
        public Guid WarehouseId { get; set; }
        public List<KitchenLeftoverLineRequest> ListLine { get; set; } = [];
    }

    public sealed class KitchenLeftoverLineRequest
    {
        public Guid ProductionBatchId { get; set; }
        /// <summary>Nguyên liệu (RETURN) hoặc mã gốc / sơ chế của thành phẩm (COOKED – máy chủ lấy / tạo mã Đã nấu).</summary>
        public Guid IngredientId { get; set; }
        public string Kind { get; set; } = "RETURN";
        public decimal Quantity { get; set; }
        /// <summary>Hàng nguyên bao chưa mở → giữ lô gốc (hạn gốc), không áp hạn giữ ngắn.</summary>
        public bool Unopened { get; set; }
        /// <summary>KHO-2.5 (D-164 f): hàng nguyên bao chọn "Trả về Kho" (mặc định false = Giữ tại bếp theo hạn gốc) → phiếu chuyển 2 bước, Kho bấm "Nhận lại".</summary>
        public bool ReturnToMain { get; set; }
        public Guid? SourceLotId { get; set; }
        public Guid? UnitId { get; set; }
    }

    public sealed class KitchenNoLeftoverRequest
    {
        public List<Guid> ListProductionBatchId { get; set; } = [];
    }

    public sealed class KitchenSupplyRequest
    {
        public Guid WarehouseId { get; set; }
        public Guid ProductionBatchId { get; set; }
        public List<KitchenSupplyLineRequest> ListLine { get; set; } = [];
    }

    public sealed class KitchenSupplyLineRequest
    {
        public Guid MaterialLotId { get; set; }
        public decimal Quantity { get; set; }
        /// <summary>Nguyên liệu mẻ cần mà lần cấp này thay (để trừ dòng phiếu xuất Nháp của Kho). Null = cùng mã lô.</summary>
        public Guid? ForIngredientId { get; set; }
    }

    /// <summary>SCB-2.3: kết thúc mẻ – cân tỷ lệ chín (điểm cân E) → KitchenYieldLog.</summary>
    public sealed class BatchYieldRequest
    {
        public Guid ProductionBatchId { get; set; }
        public List<BatchYieldLineRequest> ListLine { get; set; } = [];
        public string? Note { get; set; }
    }

    public sealed class BatchYieldLineRequest
    {
        public Guid IngredientId { get; set; }
        public decimal InputQuantity { get; set; }
        public decimal OutputQuantity { get; set; }
    }
}
