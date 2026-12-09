namespace AppDelicare.Model.Model
{
    /// <summary>
    /// UI-6.56 (D-154): tab "Nguyên liệu &amp; xuất kho" của trang chi tiết mẻ – đối chiếu Cần / Đã xuất cùng đơn vị kho, lô theo dòng, phiếu xuất của mẻ.
    /// Trạng thái dòng: short (Thiếu) · none (Chưa xuất) · draft (Phiếu nháp) · dev (Lệch FEFO) · over (Dư) · ok (Đủ) · unit (Thiếu quy đổi đơn vị).
    /// </summary>
    public class BatchMaterialBoardModel
    {
        public Guid BatchId { get; set; }
        public string? BatchNumber { get; set; }
        public string? BatchStatus { get; set; }
        public decimal PlannedPortions { get; set; }
        public string? RecipeVersion { get; set; }
        public DateTime? PlannedStart { get; set; }
        /// <summary>Mẻ còn xuất nguyên liệu được (Kế hoạch / Đang nấu) – Hủy / Hỏng / Đã đóng gói… chỉ xem.</summary>
        public bool CanIssue { get; set; }
        public decimal TolerancePercent { get; set; }
        public int CountTotal { get; set; }
        /// <summary>Đủ + Lệch FEFO + Dư (đã nhận đủ).</summary>
        public int CountReceived { get; set; }
        public int CountShort { get; set; }
        public int CountNone { get; set; }
        public int CountDraft { get; set; }
        public int CountDeviation { get; set; }
        public int CountOver { get; set; }
        public int CountOk { get; set; }
        public int CountUnitMissing { get; set; }
        public int LotsConfirmed { get; set; }
        /// <summary>Chưa xuất gì: số kho cần lấy hàng.</summary>
        public int WarehouseCount { get; set; }
        public List<BatchMaterialLineModel> ListLine { get; set; } = [];
        public List<BatchMaterialIssueModel> ListIssue { get; set; } = [];
    }

    public class BatchMaterialLineModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        /// <summary>CHILLED / FROZEN / DRY (Mát / Đông / Khô).</summary>
        public string? StorageType { get; set; }
        public string? StorageName { get; set; }
        public decimal QuantityPerServing { get; set; }
        public string? RecipeUnitName { get; set; }
        public Guid? WarehouseId { get; set; }
        public string? WarehouseName { get; set; }
        public Guid? UnitId { get; set; }
        public string? UnitName { get; set; }
        /// <summary>Đơn vị đếm (quả, cái…: số lẻ 0) – so số nguyên, không báo Dư.</summary>
        public bool IsCountUnit { get; set; }
        /// <summary>Cần (đơn vị kho, đã cộng hao hụt sơ chế).</summary>
        public decimal Required { get; set; }
        /// <summary>Đã xuất (phiếu Đã xuất, quy về đơn vị kho).</summary>
        public decimal Issued { get; set; }
        /// <summary>Đang nằm trong phiếu nháp (chưa ghi sổ).</summary>
        public decimal Draft { get; set; }
        public decimal Difference { get; set; }
        /// <summary>Thiếu = cần − đã xuất (≥ 0) – số đề xuất khi "Xuất phần còn thiếu".</summary>
        public decimal Shortage { get; set; }
        public string Status { get; set; } = "none";
        public string? StatusName { get; set; }
        public int SortOrder { get; set; }
        public string? DraftIssueNumber { get; set; }
        public Guid? DraftIssueId { get; set; }
        /// <summary>Lô gợi ý FEFO khi chưa xuất ("LO-… · HSD dd/MM · còn x kg").</summary>
        public string? SuggestedLot { get; set; }
        public string? Message { get; set; }
        public List<BatchMaterialLotModel> ListLot { get; set; } = [];
    }

    public class BatchMaterialLotModel
    {
        public Guid? MaterialLotId { get; set; }
        public string? LotNumber { get; set; }
        public string? SupplierName { get; set; }
        public DateTime? ReceivedDate { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public decimal Quantity { get; set; }
        public Guid IssueId { get; set; }
        public string? IssueNumber { get; set; }
        /// <summary>ok (✓ Đúng lô) · dev (⚠ Lệch FEFO + lý do) · none (Chưa quét).</summary>
        public string Scan { get; set; } = "none";
        public string? ScanReason { get; set; }
    }

    public class BatchMaterialIssueModel
    {
        public Guid Id { get; set; }
        public string? IssueNumber { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        public Guid? WarehouseId { get; set; }
        public string? WarehouseName { get; set; }
        public int LineCount { get; set; }
        /// <summary>Người ghi sổ (Đã xuất) hoặc null = chờ nhân viên kho.</summary>
        public string? IssuedBy { get; set; }
        public DateTime At { get; set; }
    }

    /// <summary>UI-6.56 (D-154 h): chi phí nguyên liệu của mẻ – chỉ người xem được Giá vốn (cost-meal).</summary>
    public class BatchMaterialCostModel
    {
        /// <summary>true = chưa xuất – số dự kiến theo giá thành chuẩn.</summary>
        public bool Estimated { get; set; }
        public decimal? IssuedCost { get; set; }
        public decimal? PerServing { get; set; }
        public decimal? StandardPerServing { get; set; }
        public decimal? StandardTotal { get; set; }
        public decimal? DifferencePercent { get; set; }
        public string? Reason { get; set; }
        public int LinesWithoutPrice { get; set; }
    }

    /// <summary>UI-6.56 (D-154 g): Xuất phần còn thiếu – mỗi kho 1 phiếu nháp, FEFO tự phân bổ lô, không tự ghi sổ.</summary>
    public class BatchIssueShortageRequest
    {
        public Guid Id { get; set; }
        public List<BatchIssueShortageLine> ListLine { get; set; } = [];
    }

    public class BatchIssueShortageLine
    {
        public Guid IngredientId { get; set; }
        public decimal Quantity { get; set; }
        public Guid? WarehouseId { get; set; }
    }

    public class BatchIssueShortageResult
    {
        public List<BatchMaterialIssueModel> ListCreated { get; set; } = [];
        public List<string> ListSkipped { get; set; } = [];
    }
}
