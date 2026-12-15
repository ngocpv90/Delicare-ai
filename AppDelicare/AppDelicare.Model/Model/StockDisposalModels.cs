namespace AppDelicare.Model.Model
{
    /// <summary>KHO-2.4b (D-164 g): nhân viên của kho đề xuất hủy (lý do, số lượng; ảnh đính kèm sau khi gửi – DocumentFile/Upload Resource = ApprovalRequest).</summary>
    public class StockDisposalProposeRequest
    {
        public Guid WarehouseId { get; set; }
        public Guid IngredientId { get; set; }
        public Guid? MaterialLotId { get; set; }
        public Guid? StorageLocationId { get; set; }
        public decimal Quantity { get; set; }
        public string? Reason { get; set; }
        public string? Note { get; set; }
    }

    public class StockDisposalActionRequest
    {
        /// <summary>ApprovalRequest.Id của đề xuất.</summary>
        public Guid Id { get; set; }
        public string? Note { get; set; }
    }

    /// <summary>Nội dung đề xuất lưu ở ApprovalRequest.PayloadJson (phần đề xuất).</summary>
    public class StockDisposalProposal
    {
        public Guid WarehouseId { get; set; }
        public Guid? StorageLocationId { get; set; }
        public Guid IngredientId { get; set; }
        public Guid? MaterialLotId { get; set; }
        public Guid UnitId { get; set; }
        public decimal Quantity { get; set; }
        public decimal? UnitCost { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string? Note { get; set; }
    }

    public class StockDisposalItemModel
    {
        public Guid Id { get; set; }
        public Guid ReferenceId { get; set; }
        public string? RequestNo { get; set; }
        /// <summary>Pending · Approved (Chờ hủy) · Done (Đã hủy) · Rejected · Cancelled.</summary>
        public string Status { get; set; } = string.Empty;
        public string? StatusName { get; set; }
        public Guid WarehouseId { get; set; }
        public string? WarehouseName { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public Guid? MaterialLotId { get; set; }
        public string? LotNumber { get; set; }
        public decimal Quantity { get; set; }
        public string? UnitName { get; set; }
        public decimal? UnitCost { get; set; }
        public decimal? Amount { get; set; }
        public string? Reason { get; set; }
        public string? RequestedByName { get; set; }
        public DateTime RequestedAt { get; set; }
        public DateTime? DoneAt { get; set; }
        public string? TransactionNumber { get; set; }
        public bool CanConfirm { get; set; }
        public bool CanCancel { get; set; }
    }

    public class StockDisposalListModel
    {
        public int PendingCount { get; set; }
        public int ApprovedCount { get; set; }
        public List<StockDisposalItemModel> ListItem { get; set; } = [];
    }
}
