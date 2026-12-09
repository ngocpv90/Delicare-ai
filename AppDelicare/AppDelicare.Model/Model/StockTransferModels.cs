namespace AppDelicare.Model.Model
{
    /// <summary>
    /// KHO-2.5 (D-164 f, l – GAP-SCB-08): phiếu chuyển kho 2 bước. Nháp (kho đi soạn + quét tem) → Xuất chuyển (trừ kho đi, hàng "Đang chuyển" –
    /// không thuộc kho nào để xuất) → Nhận chuyển (kho đến cân, cộng theo số nhận; chênh lệch = hao hụt vận chuyển). Trạng thái
    /// <see cref="Helper.StockTransferStatus"/>.
    /// </summary>
    public sealed class StockTransferListRequest
    {
        public string? SearchText { get; set; }
        public string? Status { get; set; }
        /// <summary>Kho đi hoặc kho đến.</summary>
        public Guid? WarehouseId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    public class StockTransferListModel
    {
        public int STT { get; set; }
        public Guid Id { get; set; }
        public string? TransferNumber { get; set; }
        public Guid FromWarehouseId { get; set; }
        public string? FromWarehouseName { get; set; }
        public string? FromWarehouseType { get; set; }
        public Guid ToWarehouseId { get; set; }
        public string? ToWarehouseName { get; set; }
        public string? ToWarehouseType { get; set; }
        public string? Status { get; set; }
        /// <summary>RETURN = hàng nguyên bao kho bảo quản trả về Kho ("Nhận lại"); TRANSFER = chuyển thường.</summary>
        public string Kind { get; set; } = "TRANSFER";
        public int LineCount { get; set; }
        public string? ItemSummary { get; set; }
        public decimal TotalShipped { get; set; }
        public decimal? TotalReceived { get; set; }
        public decimal? LossValue { get; set; }
        public DateTime CreatedDate { get; set; }
        public string? CreatedByName { get; set; }
        public DateTime? ShippedAt { get; set; }
        public string? ShippedByName { get; set; }
        public DateTime? ReceivedAt { get; set; }
        public string? ReceivedByName { get; set; }
        public string? Note { get; set; }
        /// <summary>Người đang đăng nhập làm được: soạn / xuất / hủy (kho đi trong phạm vi + quyền Sửa) · nhận (kho đến trong phạm vi + quyền Sửa).</summary>
        public bool CanEdit { get; set; }
        public bool CanReceive { get; set; }
        public int TotalRow { get; set; }
    }

    public sealed class StockTransferDetailModel : StockTransferListModel
    {
        public List<StockTransferLineModel> ListLine { get; set; } = [];
    }

    public sealed class StockTransferLineModel
    {
        public Guid Id { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public Guid? LotId { get; set; }
        public string? LotNumber { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public decimal ShippedQuantity { get; set; }
        public decimal? ReceivedQuantity { get; set; }
        /// <summary>Hao hụt vận chuyển = SL xuất − SL nhận (khi đã nhận).</summary>
        public decimal? LossQuantity { get; set; }
        public decimal? UnitCost { get; set; }
        public Guid? UnitOfMeasureId { get; set; }
        public string? UnitName { get; set; }
        /// <summary>Phiếu Nháp: khả dụng hiện tại của lô ở kho đi (cảnh báo trước khi xuất).</summary>
        public decimal? AvailableQuantity { get; set; }
        public string? Note { get; set; }
    }

    /// <summary>Tạo phiếu (JSON – có danh sách dòng). <c>Ship = true</c>: tạo xong xuất chuyển luôn (vd kho bảo quản trả nguyên bao về Kho).</summary>
    public sealed class StockTransferCreateRequest
    {
        public Guid FromWarehouseId { get; set; }
        public Guid ToWarehouseId { get; set; }
        public string? Note { get; set; }
        public bool Ship { get; set; }
        public List<StockTransferLineInput> ListLine { get; set; } = [];
    }

    public sealed class StockTransferLineInput
    {
        public Guid IngredientId { get; set; }
        /// <summary>Trống = khi xuất chọn lô theo FEFO (tách dòng theo lô).</summary>
        public Guid? LotId { get; set; }
        public decimal Quantity { get; set; }
        public Guid? UnitId { get; set; }
        public string? Note { get; set; }
    }

    /// <summary>
    /// Thêm / sửa 1 dòng phiếu Nháp (form): quét tem (<c>Code</c> – mã lô / đường dẫn tem) hoặc chọn nguyên liệu (+ lô). <c>Quantity</c> trống khi quét
    /// = toàn bộ khả dụng của lô ở kho đi. Lô đã có dòng → cập nhật số lượng (quét lại không cộng dồn). <c>LineId</c> = sửa số lượng dòng có sẵn.
    /// </summary>
    public sealed class StockTransferLineSaveRequest
    {
        public Guid Id { get; set; }
        public Guid? LineId { get; set; }
        public string? Code { get; set; }
        public Guid? IngredientId { get; set; }
        public Guid? LotId { get; set; }
        public decimal? Quantity { get; set; }
        public string? Note { get; set; }
    }

    public sealed class StockTransferReceiveRequest
    {
        public Guid Id { get; set; }
        public string? Note { get; set; }
        /// <summary>Dòng không gửi = nhận đủ số xuất.</summary>
        public List<StockTransferReceiveLineInput> ListLine { get; set; } = [];
    }

    public sealed class StockTransferReceiveLineInput
    {
        public Guid LineId { get; set; }
        public decimal ReceivedQuantity { get; set; }
    }

    public sealed class StockTransferCancelRequest
    {
        public Guid Id { get; set; }
        public string? Reason { get; set; }
    }

    /// <summary>Ô chọn kho của màn: kho đi = kho trong phạm vi nhà máy; kho đến = mọi kho đang dùng (chuyển giữa nhà máy).</summary>
    public sealed class StockTransferWarehouseModel
    {
        public Guid Id { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        public string? WarehouseType { get; set; }
        public bool InScope { get; set; }
    }

    /// <summary>Dòng cần chuyển nội bộ (gọi trong transaction của nghiệp vụ khác – vd Nhận dư kho bảo quản chọn "Trả về Kho").</summary>
    public sealed record StockTransferShipLine(Guid IngredientId, Guid LotId, decimal Quantity, Guid UnitId, string? Note);
}
