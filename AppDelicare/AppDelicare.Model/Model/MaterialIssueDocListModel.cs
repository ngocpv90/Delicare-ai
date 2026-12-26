namespace AppDelicare.Model.Model
{
    /// <summary>
    /// PERF-1 đợt 3: Chứng từ kho › Xuất kho – phiếu xuất trong kỳ (mặc định 90 ngày) + dòng của các phiếu đó + lệnh sản xuất được tham chiếu.
    /// Thay cho việc màn tải nguyên 3 bảng MaterialIssue / MaterialIssueLine / ProductionOrder (lớn dần theo thời gian). Chỉ các cột màn danh sách dùng,
    /// cùng tên cột với bảng (giao diện đổi qua Store.fromApi như dòng bảng).
    /// </summary>
    public sealed class MaterialIssueDocListModel
    {
        public DateTime FromDate { get; set; }
        public List<MaterialIssueDocRowModel> ListIssue { get; set; } = [];
        public List<MaterialIssueDocLineModel> ListLine { get; set; } = [];
        public List<MaterialIssueDocOrderModel> ListProductionOrder { get; set; } = [];
    }

    public sealed class MaterialIssueDocRowModel
    {
        public Guid Id { get; set; }
        public string? IssueNumber { get; set; }
        public string? IssueNo { get; set; }
        public DateTime IssueDate { get; set; }
        public DateTime CreatedDate { get; set; }
        public Guid ProductionOrderId { get; set; }
        public Guid WarehouseId { get; set; }
        public string? Status { get; set; }
        public string? IssueKind { get; set; }
        public string? Note { get; set; }
    }

    public sealed class MaterialIssueDocLineModel
    {
        public Guid Id { get; set; }
        public Guid MaterialIssueId { get; set; }
        public Guid IngredientId { get; set; }
        public Guid? MaterialLotId { get; set; }
        public decimal Quantity { get; set; }
    }

    /// <summary>Lệnh sản xuất – đủ cột cho nhãn (Store.label: ProductionOrderNumber).</summary>
    public sealed class MaterialIssueDocOrderModel
    {
        public Guid Id { get; set; }
        public string? ProductionOrderNumber { get; set; }
    }
}
