namespace AppDelicare.Model.Model
{
    /// <summary>
    /// SCB-2.3 / 2.4b (D-161 e, D-162 g, D-164 e): màn "Bếp hôm nay" (prod-kitchen-today) – mỗi mẻ một dòng, nút đổi theo bước
    /// ① Nhận hàng cho mẻ (điểm cân D) → ② Bắt đầu nấu → ③ Kết thúc mẻ → ④ Giao dư cho kho bảo quản. Danh sách mẻ lấy từ GetBoard; model này thêm tiến độ từng bước.
    /// </summary>
    public class KitchenTodayModel
    {
        public ProductionBoardModel Board { get; set; } = new();
        /// <summary>Prep:KitchenReceiveWeigh – bật mới có bước ① Nhận hàng.</summary>
        public bool ReceiveWeigh { get; set; }
        public decimal ReceiveTolerancePercent { get; set; }
        public List<KitchenTodayStepModel> ListStep { get; set; } = [];
        /// <summary>SX-1.2 (D-191 b): món của kế hoạch ngày chưa ra lệnh vì chưa có công thức khóa – chỉ món đó chờ (Bếp trưởng khóa công thức → tự ra lệnh).</summary>
        public List<KitchenWaitDishModel> ListWaitRecipe { get; set; } = [];
        /// <summary>XK-1 (D-195 e): "Yêu cầu xin thêm của tôi" – phiếu Bổ sung do mình xin, trong 24 giờ (Chờ kho / Đã xuất / Kho không xuất + lý do).</summary>
        public List<IssueExtraRequestModel> ListMyExtra { get; set; } = [];
    }

    public class KitchenWaitDishModel
    {
        public Guid DishId { get; set; }
        public string? DishName { get; set; }
        public Guid? ShiftId { get; set; }
        public decimal Meals { get; set; }
    }

    public class KitchenTodayStepModel
    {
        public Guid ProductionBatchId { get; set; }
        /// <summary>Số nguyên liệu theo định mức / đã xuất đủ (gồm kho bảo quản cấp) / bếp đã cân nhận / lệch quá ngưỡng.</summary>
        public int LinesTotal { get; set; }
        public int LinesIssued { get; set; }
        public int LinesReceived { get; set; }
        public int LinesDeviation { get; set; }
        /// <summary>Dòng phiếu xuất đã ghi sổ của mẻ (đích của bước ① Nhận hàng).</summary>
        public int IssueLines { get; set; }
        /// <summary>NONE (chưa khai) · DECLARED (bếp đã khai dư – chờ kho bảo quản cân) · DONE (kho bảo quản đã nhận / không có dư).</summary>
        public string Leftover { get; set; } = "NONE";
        public string? LeftoverText { get; set; }
        /// <summary>KBEP-1 (KIT-E16-1): mẻ đã bắt đầu nấu khi chưa xuất đủ nguyên liệu (nhật ký StartNotIssued) – không tính "đã nhận đủ".</summary>
        public bool StartedShort { get; set; }
        /// <summary>XNK-1.3 (D-218 g): dòng hàng đông lạnh đã xuất của mẻ / số dòng đã cân sau rã đông – phần rã đông làm ở bước Nấu (khi bật Prep:KitchenReceiveWeigh).</summary>
        public int FrozenLines { get; set; }
        public int FrozenThawed { get; set; }
    }

    /// <summary>Bước ① – dòng phiếu xuất đã ghi sổ của mẻ + hàng kho bảo quản đã cấp.</summary>
    public class KitchenReceiveModel
    {
        public Guid ProductionBatchId { get; set; }
        public string? BatchNumber { get; set; }
        public string? DishName { get; set; }
        public decimal PlannedPortions { get; set; }
        public decimal TolerancePercent { get; set; }
        public List<string> ListIssueNumber { get; set; } = [];
        /// <summary>KBEP-1: phiếu xuất cả ca dùng chung cho các mẻ của lệnh – câu ghi chú cho hộp nhận hàng (null = phiếu riêng của mẻ).</summary>
        public string? SharedNote { get; set; }
        public List<KitchenReceiveLineModel> ListLine { get; set; } = [];
        public List<KitchenReceiveSupplyModel> ListSupply { get; set; } = [];
        /// <summary>UF2-Y (KSTORE2-E17-1): kho bảo quản có nhận thành phẩm dư không – false thì hộp Giao dư ẩn ô Thành phẩm dư.</summary>
        public bool LeftoverEnabled { get; set; }
    }

    public class KitchenReceiveLineModel
    {
        public Guid MaterialIssueLineId { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public string? LotNumber { get; set; }
        public string? WarehouseName { get; set; }
        public string? StorageType { get; set; }
        /// <summary>Hàng đông lạnh → thêm ô "Sau rã đông".</summary>
        public bool Frozen { get; set; }
        public decimal IssuedQuantity { get; set; }
        /// <summary>KBEP-1: phần của mẻ này (phiếu xuất ca × tỷ lệ suất; phiếu riêng = IssuedQuantity) – trần số trả dư.</summary>
        public decimal BatchQuantity { get; set; }
        /// <summary>Đơn vị đếm được (không nhận số lẻ).</summary>
        public bool IsCountUnit { get; set; }
        public string? UnitName { get; set; }
        public decimal? ReceivedQuantity { get; set; }
        public decimal? ThawedQuantity { get; set; }
    }

    public class KitchenReceiveSupplyModel
    {
        public string? IngredientName { get; set; }
        public string? LotNumber { get; set; }
        public decimal Quantity { get; set; }
        public string? UnitName { get; set; }
        public DateTime? ExpiryDate { get; set; }
    }

    /// <summary>Bước ① ghi số bếp cân (JSON – danh sách lồng nhau).</summary>
    public class KitchenReceiveRequest
    {
        public Guid ProductionBatchId { get; set; }
        public List<KitchenReceiveLineRequest> ListLine { get; set; } = [];
    }

    public class KitchenReceiveLineRequest
    {
        public Guid MaterialIssueLineId { get; set; }
        public decimal ReceivedQuantity { get; set; }
        public decimal? ThawedQuantity { get; set; }
    }

    public class KitchenReceiveResultModel
    {
        public int Lines { get; set; }
        public int Deviations { get; set; }
        public List<string> ListWarning { get; set; } = [];
    }

    /// <summary>Bước ③ – bếp khai hàng dư cuối mẻ (trống = không có dư → đóng việc Nhận dư ngay).</summary>
    public class KitchenLeftoverDeclareRequest
    {
        public Guid ProductionBatchId { get; set; }
        public List<KitchenLeftoverDeclareLine> ListLine { get; set; } = [];
        public string? Note { get; set; }
    }

    public class KitchenLeftoverDeclareLine
    {
        public Guid IngredientId { get; set; }
        /// <summary>RETURN = nguyên liệu dư · COOKED = thành phẩm dư (kg).</summary>
        public string Kind { get; set; } = "RETURN";
        public decimal Quantity { get; set; }
        public bool Unopened { get; set; }
    }
}
