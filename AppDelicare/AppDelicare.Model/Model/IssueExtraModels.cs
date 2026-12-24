namespace AppDelicare.Model.Model
{
    /// <summary>XK-1 (D-195 b, d): kết quả kiểm mẻ cho phiếu xuất Bổ sung (EXTRA).</summary>
    public class BatchExtraCheckModel
    {
        public Guid BatchId { get; set; }
        public Guid ProductionOrderId { get; set; }
        public string? BatchNumber { get; set; }
        public string? OrderNumber { get; set; }
        public bool CanIssue { get; set; }
        public string? BatchStatusName { get; set; }
        /// <summary>Các dòng vượt định mức mẻ × (1 + Issue:ExtraWarnPercent) – câu đọc được, vd "Gạo Nhật +3,5 kg (định mức 42 kg)".</summary>
        public List<string> ListOver { get; set; } = [];
    }

    /// <summary>XK-1 (D-195 e): một yêu cầu "Xin xuất thêm" của bếp = phiếu xuất Bổ sung Nháp (chưa chọn lô) – hiển thị ở Bếp hôm nay / Việc kho hôm nay.</summary>
    public class IssueExtraRequestModel
    {
        public Guid Id { get; set; }
        public string? IssueNumber { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        public Guid? BatchId { get; set; }
        public string? BatchNumber { get; set; }
        public string? DishName { get; set; }
        /// <summary>KHO-FIX-2.1 b: ngày nấu (mẻ) + ca – yêu cầu của ngày khác không lẫn vào hôm nay.</summary>
        public DateTime? BatchDate { get; set; }
        public string? ShiftCode { get; set; }
        public string? ShiftName { get; set; }
        public Guid WarehouseId { get; set; }
        public string? WarehouseName { get; set; }
        /// <summary>"Gạo Nhật 5 kg, Dầu ăn 1 lít".</summary>
        public string? Items { get; set; }
        public string? Reason { get; set; }
        /// <summary>Lý do kho không xuất (phiếu Hủy).</summary>
        public string? RejectReason { get; set; }
        public bool IsOverNorm { get; set; }
        /// <summary>Do bếp xin (Bếp hôm nay › Xin xuất thêm) – khác phiếu kho tự lập.</summary>
        public bool IsKitchenRequest { get; set; }
        /// <summary>EXTRA / OTHER và nhãn "Bổ sung" / "Khác".</summary>
        public string? Kind { get; set; }
        public string? KindName { get; set; }
        public string? RequestedByName { get; set; }
        public DateTime RequestedAt { get; set; }
        public DateTime? DoneAt { get; set; }
        public List<IssueExtraRequestLineModel> ListLine { get; set; } = [];
    }

    /// <summary>XK-1 (D-195 e): bếp "Xin xuất thêm" trên mẻ – nguyên liệu, số, lý do (JSON – dòng lồng nhau). Người xin không tự ghi sổ.</summary>
    public class BatchExtraRequest
    {
        public Guid Id { get; set; }
        [System.ComponentModel.DataAnnotations.MaxLength(500)]
        public string? Reason { get; set; }
        public List<BatchIssueShortageLine> ListLine { get; set; } = [];
    }

    public class IssueExtraRequestLineModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public decimal Quantity { get; set; }
        public Guid UnitId { get; set; }
        public string? UnitName { get; set; }
    }
}
