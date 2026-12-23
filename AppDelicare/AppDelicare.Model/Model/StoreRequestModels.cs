namespace AppDelicare.Model.Model
{
    /// <summary>MH-1.8 (D-217 j): một dòng đề nghị mua hàng của kho (PurchaseRequest Nháp RequestKind = REQUEST) – trạng thái đi theo chuỗi.</summary>
    public sealed class StoreRequestRowModel
    {
        public Guid RequestId { get; set; }
        public string? RequestNumber { get; set; }
        public Guid LineId { get; set; }
        public DateTime CreatedDate { get; set; }
        public Guid? RequesterId { get; set; }
        public string? RequesterName { get; set; }
        public string? SourceName { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public decimal Quantity { get; set; }
        public Guid UnitId { get; set; }
        public string? UnitName { get; set; }
        /// <summary>Ngày cần (null = đề nghị cũ chưa có ngày – chọn ngày khi đưa vào phiếu, không tự sửa dữ liệu).</summary>
        public DateTime? RequiredDate { get; set; }
        public string? Note { get; set; }
        /// <summary>WAIT_SALES · WAIT_CEO · CEO_APPROVED · INCOMING · RECEIVED · REJECTED · CEO_REJECTED.</summary>
        public string Status { get; set; } = string.Empty;
        public string StatusName { get; set; } = string.Empty;
        /// <summary>Lý do từ chối (kinh doanh hoặc CEO).</summary>
        public string? Reason { get; set; }
        public Guid? SlipId { get; set; }
        public string? SlipNumber { get; set; }
        public bool CanReject { get; set; }
    }

    public sealed class StoreRequestListModel
    {
        public List<StoreRequestRowModel> ListRow { get; set; } = [];
        /// <summary>Số dòng chờ kinh doanh tiếp nhận.</summary>
        public int WaitCount { get; set; }
        /// <summary>D-217 i: mặt hàng dưới ngưỡng an toàn (chỉ cảnh báo – không soạn sẵn đề nghị).</summary>
        public List<MinStockItemModel> ListBelow { get; set; } = [];
    }

    public sealed class StoreRequestSearchRequest
    {
        /// <summary>WAIT (chờ kinh doanh) · OPEN (chưa nhận xong) · ALL (mặc định – 30 ngày gần nhất + mọi dòng còn mở).</summary>
        public string? Status { get; set; }
        /// <summary>Chỉ đề nghị của người đang đăng nhập.</summary>
        public bool Mine { get; set; }
        /// <summary>Lọc theo danh sách dòng (trang lập phiếu từ đề nghị).</summary>
        public List<Guid>? ListLineId { get; set; }
        public bool IncludeBelow { get; set; }
    }

    /// <summary>MH-1.8: kinh doanh từ chối đề nghị của kho (từng dòng; trống = mọi dòng còn chờ) – bắt buộc lý do, báo lại người gửi.</summary>
    public sealed class StoreRequestRejectRequest
    {
        public Guid Id { get; set; }
        public List<Guid> ListLineId { get; set; } = [];
        public string? Reason { get; set; }
    }
}
