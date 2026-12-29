#nullable enable
namespace AppDelicare.Model.Model
{
    /// <summary>LOT-TAG-1 (D-152 d): MaterialLot/PrintLabels – mỗi lô một dòng, số kiện = số tem (mọi kiện của lô dùng chung 1 mã).</summary>
    public class LotLabelRequest
    {
        public List<LotLabelItemRequest> ListItem { get; set; } = [];
        /// <summary>Địa chỉ web đang mở (vd https://app.delicare.vn) – dùng khi chưa cấu hình BusinessRules:LotLabel:BaseUrl.</summary>
        public string? BaseUrl { get; set; }
        /// <summary>
        /// XNK-1.6 (D-218 n): <c>false</c> = chỉ tạo PDF, <b>chưa</b> ghi "Đã in" – giao diện hỏi "tem đã ra đủ?" rồi gọi <c>MaterialLot/ConfirmLabelsPrinted</c>.
        /// Trống / <c>true</c> = ghi luôn như cũ (bot / màn chưa chuyển – yêu cầu chéo).
        /// </summary>
        public bool? MarkPrinted { get; set; }
    }

    public class LotLabelItemRequest
    {
        public Guid MaterialLotId { get; set; }
        public int Copies { get; set; } = 1;
        /// <summary>LOTX-1 (D-197 f): tem bao dở – cùng mã lô / QR, ghi "BAO DỞ – mở ngày", không in số kg.</summary>
        public bool OpenPack { get; set; }
    }

    /// <summary>Nội dung 1 tem (D-152 c).</summary>
    public class LotLabelModel
    {
        public Guid MaterialLotId { get; set; }
        public string LotNumber { get; set; } = string.Empty;
        /// <summary>Link trong QR: &lt;BaseUrl&gt;/l/&lt;mã lô&gt;.</summary>
        public string Link { get; set; } = string.Empty;
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public string? SupplierName { get; set; }
        public DateTime? ReceivedDate { get; set; }
        public DateTime? ExpiryDate { get; set; }
        /// <summary>Khối lượng / kiện (số nhận đạt ÷ số kiện) – chữ, vd "12,5 kg / kiện".</summary>
        public string? QuantityText { get; set; }
        /// <summary>CHILLED · FROZEN · DRY / AMBIENT (Ingredient.StorageType).</summary>
        public string? StorageType { get; set; }
        /// <summary>Mát · Đông · Khô.</summary>
        public string? StorageName { get; set; }
        /// <summary>Vị trí kệ gợi ý (vị trí đang có tồn của lô).</summary>
        public string? LocationName { get; set; }
        /// <summary>Lô nhận có điều kiện – "Ưu tiên dùng trước" (GAP-PUR-10).</summary>
        public bool UseFirst { get; set; }
        public int CopyNo { get; set; }
        public int Copies { get; set; }
        /// <summary>LOTX-1 (D-197 f): chữ tem bao dở ("BAO DỞ – mở ngày dd/MM"); có → không in số kg.</summary>
        public string? OpenPackText { get; set; }
        /// <summary>LOTX-1 (D-197 f): số / kiện tính lúc in (số nhận ÷ số tem) – ghi vào lô ở lần in đầu (GAP-LOTX-1).</summary>
        public decimal? PackQuantity { get; set; }
    }

    /// <summary>Tra lô theo mã / link QR (route /l/&lt;mã lô&gt;, ô quét).</summary>
    public class LotCodeModel
    {
        public Guid Id { get; set; }
        public string? LotNumber { get; set; }
        public Guid IngredientId { get; set; }
        /// <summary>Mã nguyên liệu – hiện cùng tên khi quét tem.</summary>
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        /// <summary>Đơn vị tồn của nguyên liệu.</summary>
        public string? UnitName { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public string? Status { get; set; }
        /// <summary>Lý do không xuất được (hết hạn / tạm giữ / QC không đạt), null = xuất được.</summary>
        public string? BlockReason { get; set; }
        public List<LotCodeBalanceModel> ListBalance { get; set; } = [];
    }

    public class LotCodeBalanceModel
    {
        public Guid WarehouseId { get; set; }
        public string? WarehouseName { get; set; }
        public Guid? StorageLocationId { get; set; }
        public string? StorageLocationName { get; set; }
        public decimal AvailableQuantity { get; set; }
        public decimal OnHandQuantity { get; set; }
    }

    /// <summary>LOT-TAG-1 (D-152 e, f): MaterialIssue/ScanLot – quét tem trên phiếu xuất Nháp.</summary>
    public class MaterialIssueScanRequest
    {
        public Guid Id { get; set; }
        /// <summary>Mã lô hoặc link QR (máy quét gõ cả link).</summary>
        public string? Code { get; set; }
        /// <summary>Lý do lệch FEFO khi còn lô hạn sớm hơn: BROKEN (lô gợi ý hỏng) · NOT_FOUND (không tìm thấy) · OTHER.</summary>
        public string? Reason { get; set; }
        public string? ReasonNote { get; set; }
        /// <summary>LOTX-1 (D-197 b): số lấy từ lô vừa quét (cân / đếm). Trống = phần còn lại của dòng. Nhỏ hơn số dòng → tách dòng theo lô.</summary>
        public decimal? Quantity { get; set; }
    }

    public class MaterialIssueScanModel
    {
        /// <summary>OK (đã xác nhận) · NEED_REASON (còn lô hạn sớm hơn – chọn lý do rồi quét lại).</summary>
        public string Status { get; set; } = "OK";
        public string? Message { get; set; }
        public string? LotNumber { get; set; }
        /// <summary>Lô nên xuất trước (khi NEED_REASON).</summary>
        public string? EarlierLotNumber { get; set; }
        public DateTime? EarlierExpiryDate { get; set; }
        public string? EarlierLocationName { get; set; }
        public MaterialIssueDetailModel? Detail { get; set; }
    }

    /// <summary>Thống kê xác nhận lô trên phiếu xuất (màn Xuất kho).</summary>
    public class LotScanStatsModel
    {
        public int Days { get; set; }
        public int IssuedLines { get; set; }
        public int UnconfirmedLines { get; set; }
        public int DeviationLines { get; set; }
        /// <summary>Phiếu Nháp còn dòng chưa quét.</summary>
        public int DraftUnconfirmedLines { get; set; }
    }

    /// <summary>LOT-TAG-1 (D-152 g): StockCount/ScanLot – dòng kiểm kê của lô vừa quét.</summary>
    public class StockCountScanModel
    {
        public Guid LineId { get; set; }
        public Guid MaterialLotId { get; set; }
        public string? LotNumber { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public decimal SystemQuantity { get; set; }
        public string? UnitName { get; set; }
    }
}
