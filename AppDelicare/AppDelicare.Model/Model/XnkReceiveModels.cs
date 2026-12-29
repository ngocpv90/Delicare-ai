namespace AppDelicare.Model.Model
{
    // XNK-1.5 / XNK-1.6 (làn C – D-218 b, i, l, m, n): mẫu dữ liệu nhận hàng · sửa số nhận · tem. Làn D (chi tiết / in phiếu) đọc các trường người làm ở đây.

    /// <summary>Một mặt hàng khai sai danh mục sơ chế (D-218 b) – <c>GoodsReceipt/GetCatalogProblems</c>, việc cho người quản danh mục.</summary>
    public sealed class CatalogPrepProblemModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public string? CategoryName { get; set; }
        public string? StorageType { get; set; }
        /// <summary><c>MISSING_FLAG</c> (hàng tươi chưa đánh dấu Cần sơ chế) / <c>MISSING_PREPPED</c> (đánh dấu Cần sơ chế nhưng chưa có mã đã sơ chế).</summary>
        public string Problem { get; set; } = string.Empty;
        public string? ProblemText { get; set; }
        /// <summary>Số lô đang giữ lại chờ khai lại danh mục (đã nhận, chưa vào tồn dùng được).</summary>
        public int HeldLotCount { get; set; }
    }

    /// <summary>Kết quả sửa số nhận (D-218 m) – <c>GoodsReceipt/AdjustReceived</c>.</summary>
    public sealed class GoodsReceiptAdjustResultModel
    {
        public Guid GoodsReceiptLineId { get; set; }
        public string? ReceiptNumber { get; set; }
        public string? IngredientName { get; set; }
        public string? UnitName { get; set; }
        public decimal OldQuantity { get; set; }
        public decimal NewQuantity { get; set; }
        public decimal Delta { get; set; }
        public string? LotNumber { get; set; }
        /// <summary>Đơn mua sau khi tính lại (Nhận một phần / Đã nhận đủ / Đã đóng).</summary>
        public string? PurchaseOrderStatus { get; set; }
        public string? PurchaseOrderStatusName { get; set; }
        public XnkActorModel? AdjustedBy { get; set; }
        public List<string> ListWarning { get; set; } = [];
    }

    /// <summary>Một lần sửa số nhận (lịch sử số cũ → mới) – chi tiết phiếu nhận (làn D) / màn Kho hôm nay.</summary>
    public sealed class GoodsReceiptAdjustLogModel
    {
        public Guid GoodsReceiptLineId { get; set; }
        public decimal OldQuantity { get; set; }
        public decimal NewQuantity { get; set; }
        public string? Reason { get; set; }
        public XnkActorModel? By { get; set; }
    }

    /// <summary>Người làm từng bước nhận hàng của một dòng phiếu nhận (D-218 i) – tên, vai trò, giờ; thiếu dữ liệu = null (giao diện hiện "–").</summary>
    public sealed class GoodsReceiptLineActorsModel
    {
        public Guid GoodsReceiptLineId { get; set; }
        /// <summary>Người nhận từ NCC (lập phiếu nhận).</summary>
        public XnkActorModel? ReceivedBy { get; set; }
        /// <summary>Người sửa số nhận gần nhất.</summary>
        public XnkActorModel? AdjustedBy { get; set; }
        /// <summary>Người cân sau sơ chế (hàng sơ chế).</summary>
        public XnkActorModel? WeighedBy { get; set; }
        /// <summary>Người nhập kho sau sơ chế (hàng sơ chế) – hàng khô = người nhận.</summary>
        public XnkActorModel? PostedBy { get; set; }
        public List<GoodsReceiptAdjustLogModel> ListAdjust { get; set; } = [];
    }
}

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>XNK-1.6 (D-218 m): sửa số nhận một dòng phiếu nhận đã ghi sổ – bút toán điều chỉnh, bắt buộc lý do.</summary>
    public sealed class GoodsReceiptAdjustRequest
    {
        public Guid GoodsReceiptLineId { get; set; }
        /// <summary>Số nhận đúng (đơn vị của dòng phiếu nhận = đơn vị mua).</summary>
        public decimal NewQuantity { get; set; }
        public string? Reason { get; set; }
    }

    /// <summary>XNK-1.6 (D-218 n): người dùng xác nhận tem đã ra đủ → mới ghi "Đã in".</summary>
    public sealed class LotLabelConfirmRequest
    {
        public List<AppDelicare.Model.Model.LotLabelItemRequest> ListItem { get; set; } = [];
    }

    /// <summary>XNK-1.5 (D-218 b): kho gỡ giữ lô khai sai sau khi danh mục đã khai lại (cần sơ chế → giao sơ chế; không cần → vào tồn).</summary>
    public sealed class GoodsReceiptCatalogReleaseRequest
    {
        public List<Guid> ListMaterialLotId { get; set; } = [];
    }
}
