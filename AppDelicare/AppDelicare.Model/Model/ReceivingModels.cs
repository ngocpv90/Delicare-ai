namespace AppDelicare.Model.Model
{
    /// <summary>UI-6.50 (D-132): thẻ nhà cung cấp trên màn Nhận hàng.</summary>
    public sealed class ReceivingSupplierCardModel
    {
        public Guid SupplierId { get; set; }
        public string? SupplierCode { get; set; }
        public string? SupplierName { get; set; }
        public int OrderCount { get; set; }
        public int LineCount { get; set; }
        public DateTime? EarliestExpected { get; set; }
        /// <summary>Quá giờ hẹn sớm nhất bao nhiêu phút (null = chưa quá).</summary>
        public int? OverdueMinutes { get; set; }
        public List<string> ListOrderNumber { get; set; } = [];
        /// <summary>Đã nhận đủ trong ngày (không còn dòng chờ) – thẻ làm mờ + "Xem phiếu".</summary>
        public bool ReceivedFull { get; set; }
        public int ReceiptCount { get; set; }
        public Guid? LastReceiptId { get; set; }
    }

    public sealed class ReceivingDueModel
    {
        public DateTime Date { get; set; }
        public int SupplierCount { get; set; }
        public int OrderCount { get; set; }
        public int LineCount { get; set; }
        public int ReceivedFullCount { get; set; }
        public int OverdueCount { get; set; }
        public int QcPendingCount { get; set; }
        public List<ReceivingSupplierCardModel> ListSupplier { get; set; } = [];
    }

    public sealed class ReceivingOrderModel
    {
        public Guid PurchaseOrderId { get; set; }
        public string? PurchaseOrderNumber { get; set; }
        public DateTime? ExpectedDate { get; set; }
        public int LineCount { get; set; }
        /// <summary>Hẹn giao ≤ ngày xem (mặc định chọn); false = đơn hẹn ngày khác được gom thêm.</summary>
        public bool Due { get; set; }
        /// <summary>Đơn được tìm / quét (QR) – luôn chọn.</summary>
        public bool Matched { get; set; }
        /// <summary>MH-1.7 (D-217 h): đơn tách (giao chuyến khác) – nhận riêng, dòng không gộp với đơn khác.</summary>
        public bool IsSplit { get; set; }
        /// <summary>MH-1.7: số đơn gốc của đơn tách (hiển thị "Đơn tách khỏi …").</summary>
        public string? SplitOfNumber { get; set; }
    }

    public sealed class ReceivingPartModel
    {
        public Guid PurchaseOrderId { get; set; }
        public string? PurchaseOrderNumber { get; set; }
        public Guid PurchaseOrderLineId { get; set; }
        public decimal Ordered { get; set; }
        public decimal Remaining { get; set; }
    }

    public sealed class ReceivingLineModel
    {
        public string Key { get; set; } = string.Empty;
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public string? SupplierMaterialCode { get; set; }
        public Guid UnitId { get; set; }
        public string? UnitName { get; set; }
        public string? StorageType { get; set; }
        public bool LotControl { get; set; }
        public bool ExpiryControl { get; set; }
        public bool QcRequired { get; set; }
        public int? ShelfLifeDays { get; set; }
        public decimal? TempAcceptMax { get; set; }
        public decimal? TempConditionalMax { get; set; }
        public decimal Ordered { get; set; }
        public decimal Remaining { get; set; }
        /// <summary>SCB-1.3: phần còn phải nhận của các đơn đã đến hẹn (ngày hẹn ≤ hôm nay hoặc chưa hẹn) – nhận ít hơn số này = giao thiếu.</summary>
        public decimal DueRemaining { get; set; }
        /// <summary>SCB-1.3 (D-163 c #6): kho nhận mặc định theo kiểu bảo quản (BusinessRules:ReceivingWarehouseByStorage → loại / tên kho).</summary>
        public Guid? DefaultWarehouseId { get; set; }
        /// <summary>SCB-1.3: nguyên liệu thô có đánh dấu Cần sơ chế (nút Giao sơ chế sau khi nhập kho – khi bật Prep:Mode).</summary>
        public bool RequiresPrep { get; set; }
        /// <summary>KHO-3.7 (D-186 a): hàng cân (Cần sơ chế / đơn vị khối lượng / thiếu đơn vị) – false = hàng đóng gói / đếm.</summary>
        public bool Weigh { get; set; }
        /// <summary>KHO-3.7 (D-186 c): dòng "Cân thật" do máy chủ chọn ngẫu nhiên – bắt buộc gõ số cân (không "xác nhận theo đặt").</summary>
        public bool SpotCheck { get; set; }
        /// <summary>Dòng đơn mua – đơn cũ trước.</summary>
        public List<ReceivingPartModel> ListPart { get; set; } = [];
        /// <summary>MH-1.7 (D-217 h): dòng của đơn tách – nhận riêng (null = dòng gộp như cũ).</summary>
        public Guid? SplitOrderId { get; set; }
        public string? SplitOrderNumber { get; set; }
        /// <summary>MH-1.7: phần đã cộng vào đơn (gộp) nhưng chưa báo NCC – NCC có thể chưa giao; điền sẵn "thực nhận" không tính phần này.</summary>
        public decimal NotNotified { get; set; }
        /// <summary>MH-1.7: phần phiếu mua đang chờ CEO duyệt sẽ gộp vào đơn này (chưa nằm trong "còn phải nhận").</summary>
        public decimal PendingApprove { get; set; }
        /// <summary>MH-1.7: dòng giải thích "Đang chờ thêm …" (null = không có).</summary>
        public string? WaitText { get; set; }
        /// <summary>XNK-1.5 (D-218 b): loại hàng ghi rõ trên dòng – <c>PREP</c> Cần sơ chế (nhận → sơ chế → cân lại → kho Nhập kho mới vào tồn) / <c>DRY</c> Không cần sơ chế (lưu phiếu là vào tồn).</summary>
        public string PrepKind { get; set; } = "DRY";
        public string? PrepKindName { get; set; }
        /// <summary>XNK-1.5 (D-218 b): hàng tươi khai thiếu cờ Cần sơ chế / thiếu mã đã sơ chế – câu báo trên dòng (null = khai đúng).</summary>
        public string? CatalogProblem { get; set; }
        /// <summary>XNK-1.5 (D-218 l): đơn vị kho (đơn vị tồn của nguyên liệu) – khác đơn vị mua thì máy chủ quy đổi khi nhập kho.</summary>
        public Guid? StockUnitId { get; set; }
        public string? StockUnitName { get; set; }
        /// <summary>1 đơn vị mua = <c>StockFactor</c> đơn vị kho (null = cùng đơn vị hoặc chưa khai quy đổi).</summary>
        public decimal? StockFactor { get; set; }
        /// <summary>Đơn vị mua khác đơn vị kho và chưa khai quy đổi → bắt buộc nhập số theo đơn vị kho (<c>ReceivingLineInput.StockQuantity</c>).</summary>
        public bool NeedsStockQuantity { get; set; }
    }

    public sealed class ReceivingBundleModel
    {
        public Guid SupplierId { get; set; }
        public string? SupplierCode { get; set; }
        public string? SupplierName { get; set; }
        /// <summary>supplier | order | invoice | keyword (cách tìm ra NCC).</summary>
        public string? MatchedBy { get; set; }
        public string? MatchedText { get; set; }
        public Guid? DefaultWarehouseId { get; set; }
        public bool NeedsVehicleTemperature { get; set; }
        /// <summary>QA-1.1 (D-190 b ②): QA hậu kiểm (Qc:Mode POST_REVIEW) – vùng nhiệt độ có điều kiện bắt buộc ghi khắc phục, lưu = ghi sổ ngay.</summary>
        public bool QcPostReview { get; set; }
        /// <summary>KHO-3 (D-182 c): chế độ sơ chế đầy đủ – form nhận hiện ô "Giao sơ chế" ở dòng cần sơ chế (mặc định tích).</summary>
        public bool PrepFull { get; set; }
        /// <summary>KHO-3.7 (D-186 c): <c>Receiving:SpotCheckCount</c>.</summary>
        public int SpotCheckCount { get; set; }
        public List<ReceivingOrderModel> ListOrder { get; set; } = [];
        public List<ReceivingLineModel> ListLine { get; set; } = [];
    }

    public sealed class ReceivingManyResultModel
    {
        public List<GoodsReceiptDetailModel> ListReceipt { get; set; } = [];
        public int PostedCount { get; set; }
        public int QcPendingCount { get; set; }
        public int IssueCount { get; set; }
        /// <summary>SCB-1.3: sự cố NCC đã lập trong lần nhận (chất lượng / nhiệt độ / giao thiếu) – FE chỉ báo "đã lập sự cố" theo danh sách này.</summary>
        public List<ReceivingIssueModel> ListIssue { get; set; } = [];
        /// <summary>SCB-1.3: bản cài bật sơ chế (Prep:Mode ≠ OFF) và có dòng Cần sơ chế đã nhập kho → FE gợi ý "Giao sơ chế".</summary>
        public bool PrepSuggested { get; set; }
        public List<string> ListWarning { get; set; } = [];
        /// <summary>XNK-1.5 (D-218 b): mặt hàng khai sai danh mục (hàng giữ lại, chưa vào tồn dùng được – đã giao việc người quản danh mục).</summary>
        public List<string> ListCatalogProblem { get; set; } = [];
        /// <summary>XNK-1.5 (D-218 c): số phiếu xuất ca được tự cập nhật sau khi hàng vào tồn.</summary>
        public List<string> ListShiftIssueNumber { get; set; } = [];
    }

    public sealed class ReceivingIssueModel
    {
        public Guid Id { get; set; }
        public string? IssueType { get; set; }
        public string? IssueTypeName { get; set; }
        public Guid? GoodsReceiptId { get; set; }
        public string? PurchaseOrderNumber { get; set; }
    }

    /// <summary>SCB-1.3: kết quả giao sơ chế từ phiếu nhập.</summary>
    public sealed class PrepSendResultModel
    {
        public int LineCount { get; set; }
        public List<Guid> ListPrepOrderId { get; set; } = [];
        public List<string> ListPrepOrderNumber { get; set; } = [];
    }

    /// <summary>Excel "Phiếu giao hàng" NCC tải lên → dòng điền form (không lưu tệp).</summary>
    public sealed class DeliveryNoteRowModel
    {
        public int Row { get; set; }
        public string? PurchaseOrderNumber { get; set; }
        public string? ItemCode { get; set; }
        public string? ItemName { get; set; }
        public decimal? Quantity { get; set; }
        public string? SupplierLotNumber { get; set; }
        public DateTime? ManufactureDate { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public Guid? IngredientId { get; set; }
        public Guid? PurchaseOrderLineId { get; set; }
        public string? Problem { get; set; }
    }
}

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>UI-6.50 (D-132): 1 dòng gộp theo nguyên liệu – máy chủ chia về từng dòng đơn mua (đơn cũ trước).</summary>
    public sealed class ReceivingLineInput
    {
        public Guid IngredientId { get; set; }
        /// <summary>KHO-3 (D-182 c): ô "Giao sơ chế" của dòng cần sơ chế – mặc định có (null / true); false = Kho để lại, giao sau.</summary>
        public bool? SendToPrep { get; set; }
        public List<Guid> ListPurchaseOrderLineId { get; set; } = [];
        public decimal ReceivedQuantity { get; set; }
        public string? SupplierLotNumber { get; set; }
        public DateTime? ManufactureDate { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public decimal? TemperatureC { get; set; }
        /// <summary>DAT / DAT_MOT_PHAN / KHONG_DAT – chỉ dùng khi <c>Conclude</c> (người có quyền Duyệt Kiểm tra hàng nhập).</summary>
        public string? Result { get; set; }
        public decimal? AcceptedQuantity { get; set; }
        public string? Appearance { get; set; }
        public string? Packaging { get; set; }
        public string? Remark { get; set; }
        public bool? NoThawConfirmed { get; set; }
        /// <summary>SCB-1.3 (D-161 h – điểm A): số trên phiếu giao NCC (tùy chọn) – chia về từng đơn theo tỷ lệ số nhận.</summary>
        public decimal? SupplierDeclaredQuantity { get; set; }
        /// <summary>SCB-1.3 (D-163 c #6): kho nhận của dòng (trống = kho chung của form). Mặc định FE = kho theo kiểu bảo quản (ReceivingLineModel.DefaultWarehouseId).</summary>
        public Guid? WarehouseId { get; set; }
        /// <summary>
        /// KHO-3.7 (D-186 b, c, d): cách nhập số – <c>TYPED</c> (gõ số / cân) hoặc <c>CONFIRMED</c> (xác nhận số điền sẵn theo đặt / phiếu giao). Trống = gõ số.
        /// Dòng "Cân thật" gửi <c>CONFIRMED</c> → máy chủ từ chối. Ghi vào nhật ký (AuditChange).
        /// </summary>
        public string? EntryMethod { get; set; }
        /// <summary>XNK-1.5 (D-218 l): số theo đơn vị kho – bắt buộc khi đơn vị mua khác đơn vị kho mà chưa khai quy đổi (có quy đổi → máy chủ tự tính, bỏ qua số này).</summary>
        public decimal? StockQuantity { get; set; }
        /// <summary>XNK-1.5 (D-218 l): giao thiếu – chọn <b>từng món</b> <c>TOP_UP</c> (chờ giao bù) / <c>CLOSE</c> (đóng phần thiếu của món này). Trống = theo <c>GoodsReceiptCreateManyRequest.ShortDecision</c> (mặc định TOP_UP).</summary>
        public string? ShortDecision { get; set; }
    }

    public sealed class GoodsReceiptCreateManyRequest
    {
        public Guid WarehouseId { get; set; }
        public DateTime? ReceiptDate { get; set; }
        /// <summary>Nhiệt độ thùng xe – áp cho dòng mát / đông lạnh không đo riêng.</summary>
        public decimal? VehicleTemperatureC { get; set; }
        /// <summary>Số hóa đơn / phiếu giao NCC – cột GoodsReceipt.SupplierInvoiceNo của mỗi phiếu nhập (GAP-COL-1).</summary>
        public string? SupplierInvoiceNo { get; set; }
        public string? Note { get; set; }
        /// <summary>true = kết luận kiểm tra ngay (QA tại cửa kho – quyền Duyệt qc-inspection); false = gửi QA như UI-6.29.</summary>
        public bool Conclude { get; set; }
        /// <summary>
        /// SCB-1.3 (D-163 c #24): nhận ít hơn số còn phải nhận của đơn đã đến hẹn → <c>TOP_UP</c> (chờ NCC giao bù – đơn còn mở) hoặc <c>CLOSE</c> (đóng phần thiếu:
        /// đơn mua tự Đóng khi các phiếu của đơn đã ghi sổ). Cả hai đều lập sự cố NCC "Giao thiếu". Trống = TOP_UP.
        /// </summary>
        public string? ShortDecision { get; set; }
        public List<ReceivingLineInput> ListLine { get; set; } = [];
    }
}

namespace AppDelicare.Model.Model
{
    /// <summary>PREP-2.1: kết quả chuyển đổi gỡ dòng trùng / số lẻ trong phiếu sơ chế.</summary>
    public class PrepRepairModel
    {
        public bool DryRun { get; set; }
        public int DuplicateRemoved { get; set; }
        public int DustRemoved { get; set; }
        public int OrderCancelled { get; set; }
        public int Skipped { get; set; }
        public List<string> ListMessage { get; set; } = [];
    }

    /// <summary>PREP-2.1: kết quả đóng dòng đơn mua còn số lẻ.</summary>
    public class PurchaseOrderSettleModel
    {
        public bool DryRun { get; set; }
        public int OrderClosed { get; set; }
        public List<string> ListMessage { get; set; } = [];
    }
}
