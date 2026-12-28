using AppDelicare.Model.Entity;

namespace AppDelicare.Model.Model
{
    /// <summary>T16 (spec 7.6 summary): tồn 1 nguyên liệu tại 1 kho.</summary>
    public class InventorySummaryModel
    {
        public int STT { get; set; }
        /// <summary>KHO-3: lượng Đang nhập – sơ chế (chỉ khi lọc Intake).</summary>
        public decimal IntakeQuantity { get; set; }
        public Guid WarehouseId { get; set; }
        public string? WarehouseName { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public Guid UnitId { get; set; }
        public string? UnitName { get; set; }
        /// <summary>Tồn thực tế (Σ OnHandQuantity).</summary>
        public decimal OnHandQuantity { get; set; }
        public decimal ReservedQuantity { get; set; }
        /// <summary>Khả dụng theo sổ = tồn − giữ chỗ (Σ AvailableQuantity).</summary>
        public decimal AvailableQuantity { get; set; }
        /// <summary>Xuất được = khả dụng của các lô không bị chặn (không hết hạn, không QC KHONG_DAT / REJECT / HOLD, không tạm giữ).</summary>
        public decimal UsableQuantity { get; set; }
        /// <summary>Tồn nằm ở lô bị chặn (hết hạn / QC / tạm giữ).</summary>
        public decimal BlockedQuantity { get; set; }
        public decimal ExpiredQuantity { get; set; }
        public int LotCount { get; set; }
        /// <summary>Số lô còn tồn sắp hết hạn (≤ ExpiryWarningDays của chính sách, mặc định BusinessRules:ExpiringLotDays).</summary>
        public int ExpiringLotCount { get; set; }
        public int ExpiredLotCount { get; set; }
        public DateTime? NearestExpiryDate { get; set; }
        public decimal? MinimumStock { get; set; }
        public decimal? SafetyStock { get; set; }
        public decimal? ReorderPoint { get; set; }
        public decimal? CriticalLevel { get; set; }
        /// <summary>critical / reorder / ok (PROPOSED – so UsableQuantity với chính sách tồn).</summary>
        public string Level { get; set; } = "ok";
        /// <summary>true = FEFO, false = FIFO (InventoryPolicie.UseFefo; không có chính sách = FEFO, D-24).</summary>
        public bool UseFefo { get; set; }
        /// <summary>KHO-4.6 (D-187 c): loại kho (KITCHEN = kho bảo quản) – lọc Kho hàng hóa / Kho bảo quản.</summary>
        public string? WarehouseType { get; set; }
        /// <summary>KHO-4.6: nhóm hàng (IngredientCategoryId → CategoryId cũ).</summary>
        public Guid? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        /// <summary>KHO-4.6: RAW / PREPPED (Sau sơ chế) / COOKED (Đã nấu).</summary>
        public string? ProcessState { get; set; }
        /// <summary>KHO-4.6 (D-187 i): giá trị tồn = Σ tồn thực × đơn giá nhập của lô – null khi người xem không có quyền xem giá (Xem "Bảng giá nhà cung cấp").</summary>
        public decimal? StockValue { get; set; }
        /// <summary>KHO-4.6 (D-187 d): còn phải nhận của đơn mua đang mở (Đã duyệt / Đã gửi / Nhận một phần) – theo nguyên liệu, mọi kho.</summary>
        public decimal IncomingQuantity { get; set; }
        /// <summary>KHO-4.6: true = mức tối thiểu lấy từ mức chung của nguyên liệu (kho không đặt mức riêng).</summary>
        public bool MinimumIsGeneral { get; set; }
    }

    /// <summary>KHO-4.6 (D-187 d): trang chi tiết mặt hàng tồn (kho × nguyên liệu) – InventoryBalance/GetItemOverview?id=&lt;kho&gt;_&lt;nguyên liệu&gt;.</summary>
    public class InventoryItemOverviewModel
    {
        public InventorySummaryModel Item { get; set; } = new();
        public bool CanSeeValue { get; set; }
        public List<InventoryLotBalanceModel> ListLot { get; set; } = [];
        public List<InventoryIncomingModel> ListIncoming { get; set; } = [];
        /// <summary>Mức chung của nguyên liệu (Ingredient.MinimumStock / SafetyStock).</summary>
        public decimal? GeneralMinimumStock { get; set; }
        public decimal? GeneralSafetyStock { get; set; }
        /// <summary>Mức riêng của kho (InventoryPolicie mới nhất) – null = chưa đặt.</summary>
        public Guid? PolicyId { get; set; }
        public decimal? PolicyMinimumStock { get; set; }
        public decimal? PolicySafetyStock { get; set; }
        public decimal? PolicyReorderPoint { get; set; }
        public decimal? PolicyMaximumStock { get; set; }
    }

    /// <summary>KHO-4.6: dòng đơn mua đang mở có nguyên liệu (còn phải nhận &gt; 0).</summary>
    public class InventoryIncomingModel
    {
        public Guid PurchaseOrderId { get; set; }
        public string? PurchaseOrderNumber { get; set; }
        public string? SupplierName { get; set; }
        public DateTime? ExpectedDate { get; set; }
        public string? Status { get; set; }
        public decimal Ordered { get; set; }
        public decimal Remaining { get; set; }
    }

    /// <summary>T16 (spec 7.6 by-lot / 7.5 lots): 1 dòng tồn theo (kho, vị trí, nguyên liệu, lô) + thông tin lô.</summary>
    public class InventoryLotBalanceModel
    {
        public int STT { get; set; }
        public Guid BalanceId { get; set; }
        public Guid WarehouseId { get; set; }
        public string? WarehouseName { get; set; }
        /// <summary>KHO-4.1 (D-185 b): loại kho (RAW / COLD / KITCHEN…) – lọc Kho hàng hóa / Kho bảo quản ở Tồn kho.</summary>
        public string? WarehouseType { get; set; }
        /// <summary>KHO-4.1: NCC của lô (MaterialLot.SupplierId) – Trả NCC chỉ khi các lô chọn cùng 1 NCC; lô sản xuất (đã nấu) = null.</summary>
        public Guid? SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public Guid? StorageLocationId { get; set; }
        public string? StorageLocationName { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        /// <summary>KHO-5.4 (D-188 m): Dạng hàng của mã (Ingredient.ProcessState RAW / PREPPED / COOKED) – lọc Dạng hàng ở Tình trạng kho.</summary>
        public string? ProcessState { get; set; }
        public Guid? MaterialLotId { get; set; }
        public string? LotNumber { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public DateTime? ReceivedDate { get; set; }
        public string? QcStatus { get; set; }
        public string? LotStatus { get; set; }
        public string? LotStatusName { get; set; }
        public decimal? UnitCost { get; set; }
        public Guid UnitId { get; set; }
        public string? UnitName { get; set; }
        public decimal OnHandQuantity { get; set; }
        public decimal ReservedQuantity { get; set; }
        public decimal AvailableQuantity { get; set; }
        /// <summary>KHO-2.2 (D-164 h): phần của dòng tồn đang ở khu sơ chế (phiếu sơ chế Nháp, chế độ Đầy đủ) – đã trừ khỏi khả dụng, không xuất / không kiểm kê.</summary>
        public decimal InPrepQuantity { get; set; }
        /// <summary>KHO-3 (D-182 b): lượng "Đang nhập – sơ chế" (lô mã thô cần sơ chế khi FULL) – không khả dụng, không vào tồn hiển thị.</summary>
        public decimal IntakeQuantity { get; set; }
        public bool IsIntake { get; set; }
        /// <summary>U22 (KHT-ALL): lô đã nhận nhưng giữ chờ khai lại danh mục (<c>[CHO_DANH_MUC]</c>, OnHold) – hàng đã về kho chờ sơ chế: kế hoạch mua tính là "đang về", không mua lại.</summary>
        public bool CatalogHeld { get; set; }
        /// <summary>KHO-2.3 (D-164 k): lô chưa in tem (LabelPrintedAt null) – xuất vẫn được, có cảnh báo.</summary>
        public bool LabelPending { get; set; }
        public int? DaysToExpiry { get; set; }
        public bool IsExpired { get; set; }
        public bool IsExpiring { get; set; }
        /// <summary>Lý do không được xuất (null = xuất được).</summary>
        public string? BlockReason { get; set; }
        public bool IsBlocked => BlockReason != null;
        /// <summary>Thứ tự xuất theo FEFO / FIFO trong (kho, nguyên liệu), 1 = xuất trước. Lô bị chặn không có thứ tự.</summary>
        public int? PickRank { get; set; }
        public bool UseFefo { get; set; }
        /// <summary>LOTX-1 (D-197): bảo quản của nguyên liệu (DRY / CHILLED / FROZEN) – nhóm tươi / khô.</summary>
        public string? StorageType { get; set; }
        /// <summary>LOTX-1 (D-197 f): số / kiện lúc nhập (GAP-LOTX-1 – thẻ trong ghi chú lô), chưa biết → null.</summary>
        public decimal? PackSize { get; set; }
        /// <summary>LOTX-1 (D-197 f): lô có kiện đã mở (tồn không chia hết số / kiện) – gợi ý "Lấy bao dở trước".</summary>
        public bool OpenPack { get; set; }
    }

    /// <summary>T16 (spec 7.7 suggest): gợi ý lô xuất cho 1 nguyên liệu.</summary>
    public class LotSuggestionModel
    {
        public Guid WarehouseId { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public decimal RequestedQuantity { get; set; }
        public bool UseFefo { get; set; }
        /// <summary>FEFO hoặc FIFO.</summary>
        public string Method => UseFefo ? "FEFO" : "FIFO";
        public List<LotPickModel> ListPick { get; set; } = [];
        public decimal PickedQuantity { get; set; }
        /// <summary>Phần còn thiếu (&gt; 0 = không đủ tồn xuất được).</summary>
        public decimal ShortQuantity { get; set; }
        /// <summary>Lô còn tồn nhưng không được xuất (hết hạn, QC không đạt / tạm giữ, lô tạm giữ) – để hiển thị.</summary>
        public List<InventoryLotBalanceModel> ListBlocked { get; set; } = [];
    }

    public class LotPickModel
    {
        public Guid? MaterialLotId { get; set; }
        /// <summary>KHO-2.3 (D-164 k): lô chưa in tem – vẫn xuất được, giao diện cảnh báo.</summary>
        public bool LabelPending { get; set; }
        public string? LotNumber { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public DateTime? ReceivedDate { get; set; }
        public Guid UnitId { get; set; }
        public decimal AvailableQuantity { get; set; }
        public decimal Quantity { get; set; }
        public int PickRank { get; set; }
        /// <summary>LOTX-1 (D-197 f): lô có bao dở – lấy trước.</summary>
        public bool OpenPack { get; set; }
    }

    /// <summary>T16: chi tiết phiếu xuất kho + dòng + thao tác được phép + cảnh báo (FEFO).</summary>
    public partial class MaterialIssueDetailModel
    {
        public MaterialIssue? MaterialIssue { get; set; }
        public string? StatusName { get; set; }
        public string? WarehouseName { get; set; }
        public List<MaterialIssueLineDetailModel> ListLine { get; set; } = [];
        /// <summary>post, cancel (theo trạng thái).</summary>
        public List<string> AllowedActions { get; set; } = [];
        /// <summary>Bút toán kho đã ghi cho phiếu (ISSUE và bút toán đảo khi hủy).</summary>
        public List<InventoryTransaction> ListTransaction { get; set; } = [];
        /// <summary>Cảnh báo không chặn (vd. còn lô nên xuất trước theo FEFO / FIFO).</summary>
        public List<string> ListWarning { get; set; } = [];
    }

    public partial class MaterialIssueLineDetailModel
    {
        public Guid Id { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public Guid? MaterialLotId { get; set; }
        public string? LotNumber { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public string? QcStatus { get; set; }
        public decimal Quantity { get; set; }
        public Guid UnitId { get; set; }
        public string? UnitName { get; set; }
        public string? Note { get; set; }
        /// <summary>LOT-TAG-1 (D-152 e): kho đã quét tem đúng lô của dòng.</summary>
        public bool LotConfirmed { get; set; }
        /// <summary>LOT-TAG-1 (D-152 f): lý do xuất lệch FEFO khi quét lô khác lô gợi ý (null = không lệch).</summary>
        public string? LotDeviation { get; set; }
        /// <summary>LOTX-1 (D-197 e): hàng tươi / sơ chế / mát / đông – bắt quét trước ghi sổ.</summary>
        public bool Fresh { get; set; }
        /// <summary>LOTX-1 (D-197 e): đã ghi sổ mà không quét → trừ tự động theo lô gợi ý FEFO.</summary>
        public bool LotAuto { get; set; }
        /// <summary>LOTX-1 (D-197 f): số / kiện của lô lúc nhập (null = chưa biết).</summary>
        public decimal? PackSize { get; set; }
        /// <summary>LOTX-1 (D-197 f): sau lần xuất này lô còn kiện dở (Nháp: dự kiến; đã ghi sổ: tồn hiện tại) → gợi ý "In tem bao dở".</summary>
        public bool OpenPackAfter { get; set; }
    }

    /// <summary>T16: chi tiết phiếu kiểm kê + dòng + % chênh lệch (GAP-C-06: không có cột % – tính khi trả về).</summary>
    public class StockCountDetailModel
    {
        public StockCount? StockCount { get; set; }
        public string? StatusName { get; set; }
        public string? WarehouseName { get; set; }
        public List<StockCountLineDetailModel> ListLine { get; set; } = [];
        /// <summary>KHO-3 (D-182 b): hàng "Đang nhập – sơ chế" trong kho (Prep FULL, phiếu còn mở) – đếm riêng, chỉ đọc, không ghi chênh lệch.</summary>
        public List<InventoryLotBalanceModel> ListIntake { get; set; } = [];
        /// <summary>% chênh lệch lớn nhất trong các dòng.</summary>
        public decimal MaxVariancePercent { get; set; }
        /// <summary>Ngưỡng BusinessRules:StockCountVariancePctNeedApproval.</summary>
        public decimal VarianceThresholdPercent { get; set; }
        /// <summary>true = có dòng lệch vượt ngưỡng → BE2.3: phải gửi duyệt STOCK_COUNT (StockCount/Submit) và duyệt xong mới ghi sổ.</summary>
        public bool NeedsApproval { get; set; }
        /// <summary>BE2.3: đã duyệt đủ các cấp (ApprovedBy có giá trị, phiếu còn Chờ duyệt) → chờ ghi sổ.</summary>
        public bool IsApproved { get; set; }
        public decimal TotalVarianceValue { get; set; }
        /// <summary>recordCounts, submit, approve, reject, post (theo trạng thái).</summary>
        public List<string> AllowedActions { get; set; } = [];
        public List<InventoryTransaction> ListTransaction { get; set; } = [];
        /// <summary>BE2.3: yêu cầu duyệt đang mở (cấp đang chờ / tổng số cấp, mục quyền, hạn).</summary>
        public ApprovalProgressModel? PendingApproval { get; set; }
    }

    /// <summary>
    /// BE2.3 (spec 7.6 adjust, GAP-F-04): kết quả điều chỉnh tồn tay – ghi ngay (<see cref="Transaction"/>) hoặc đã gửi duyệt STOCK_ADJUSTMENT
    /// (<see cref="PendingApproval"/> = true, bút toán ghi khi duyệt với <c>ReferenceId</c> = <see cref="ReferenceId"/>).
    /// </summary>
    public class InventoryAdjustResultModel
    {
        public InventoryTransaction? Transaction { get; set; }
        public bool PendingApproval { get; set; }
        public Guid? ApprovalRequestId { get; set; }
        public string? ApprovalRequestNo { get; set; }
        /// <summary>Khóa nối yêu cầu duyệt ↔ bút toán (ApprovalRequest.BusinessId = InventoryTransaction.ReferenceId).</summary>
        public Guid? ReferenceId { get; set; }
    }

    public class StockCountLineDetailModel
    {
        public Guid Id { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public Guid? MaterialLotId { get; set; }
        public string? LotNumber { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public Guid UnitId { get; set; }
        public string? UnitName { get; set; }
        public decimal SystemQuantity { get; set; }
        public decimal PhysicalQuantity { get; set; }
        public decimal VarianceQuantity { get; set; }
        public decimal? VarianceValue { get; set; }
        public decimal VariancePercent { get; set; }
        public bool OverThreshold { get; set; }
        public string? VarianceReason { get; set; }
    }

    /// <summary>T16: kết quả tính lại InventoryBalance từ sổ cái.</summary>
    public class InventoryRebuildModel
    {
        /// <summary>Số dòng tồn sau khi tính (kể cả dòng = 0).</summary>
        public int Rows { get; set; }
        /// <summary>Số dòng tồn có giá trị thay đổi hoặc mới tạo.</summary>
        public int Changed { get; set; }
    }
}
