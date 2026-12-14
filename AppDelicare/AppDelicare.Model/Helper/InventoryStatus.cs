namespace AppDelicare.Model.Helper
{
    /// <summary>T16 – trạng thái lô nguyên liệu (STATUS_CATALOG: MaterialLot.Status, PROPOSED – BA/PO CONFIRM).</summary>
    public static class MaterialLotStatus
    {
        public const string Available = "Available";
        public const string OnHold = "OnHold";
        public const string Expired = "Expired";
        public const string Consumed = "Consumed";

        public static string Label(string? status) => status switch
        {
            Available => "Khả dụng",
            OnHold => "Tạm giữ",
            Expired => "Hết hạn",
            Consumed => "Đã dùng hết",
            _ => status ?? string.Empty,
        };
    }

    /// <summary>
    /// T16 – kết quả QC của lô (<c>MaterialLot.QcStatus</c>). Nguồn: STATUS_CATALOG (PASS / HOLD / REJECT) và BUSINESS_RULES §4
    /// (DAT / DAT_MOT_PHAN / KHONG_DAT). Lô bị chặn xuất: KHONG_DAT, REJECT, HOLD (PROPOSED – BA/PO CONFIRM: HOLD = đang tạm giữ chờ QC).
    /// </summary>
    public static class LotQcStatus
    {
        public const string Pass = "PASS";
        public const string Hold = "HOLD";
        public const string Reject = "REJECT";
        public const string Dat = "DAT";
        public const string DatMotPhan = "DAT_MOT_PHAN";
        public const string KhongDat = "KHONG_DAT";

        /// <summary>Kết quả QC không cho xuất (so sánh không phân biệt hoa thường).</summary>
        public static readonly IReadOnlySet<string> Blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { KhongDat, Reject, Hold };

        /// <summary>Kết quả QC "không đạt" – không được sửa ngược lại qua CRUD (chỉ qua luồng QC T15).</summary>
        public static readonly IReadOnlySet<string> Failed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { KhongDat, Reject };

        public static bool IsBlocked(string? qcStatus) => !string.IsNullOrWhiteSpace(qcStatus) && Blocked.Contains(qcStatus.Trim());
    }

    /// <summary>GAP-COL-1 P2: loại phiếu xuất kho (cột MaterialIssue.IssueKind – thay thẻ [XUAT_CA:] / [XUAT_BB:] trong Note).</summary>
    public static class MaterialIssueKind
    {
        public const string Normal = "NORMAL";
        public const string Shift = "SHIFT";
        public const string Packaging = "PACKAGING";
        /// <summary>XK-1 (D-195 b): Bổ sung cho bếp – gắn lệnh + mẻ, tính vào giá thành mẻ; bếp "Xin xuất thêm" = phiếu EXTRA Nháp.</summary>
        public const string Extra = "EXTRA";
        /// <summary>XK-1 (D-195 b): Khác – không gắn mẻ, lý do bắt buộc, không tính giá thành mẻ.</summary>
        public const string Other = "OTHER";

        /// <summary>Các loại lập tay được (hộp Lập phiếu xuất kho dùng chung).</summary>
        public static readonly IReadOnlySet<string> Manual = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Extra, Other };

        /// <summary>Nhãn "Nguồn" ở Chứng từ kho › Xuất kho (D-195 f). Phiếu cũ NORMAL: có lệnh → "Theo lệnh", không lệnh → "Khác".</summary>
        public static string Label(string? kind, bool hasOrder = true) => kind switch
        {
            Shift => "Theo ca",
            Extra => "Bổ sung",
            Other => "Khác",
            Packaging => "Bao bì",
            _ => hasOrder ? "Theo lệnh" : "Khác",
        };
    }

    /// <summary>T16 – trạng thái phiếu xuất kho (STATUS_CATALOG: MaterialIssue.Status, PROPOSED – BA/PO CONFIRM).</summary>
    public static class MaterialIssueStatus
    {
        public const string Draft = "Draft";
        public const string Issued = "Issued";
        public const string Cancelled = "Cancelled";

        public static string Label(string? status) => status switch
        {
            Draft => "Nháp",
            Issued => "Đã xuất",
            Cancelled => "Hủy",
            _ => status ?? string.Empty,
        };
    }

    /// <summary>T16 – phiếu kiểm kê (STATUS_CATALOG: StockCount.Status / CountType, PROPOSED – BA/PO CONFIRM).</summary>
    public static class StockCountStatus
    {
        public const string Draft = "Draft";
        public const string Counting = "Counting";
        public const string PendingApproval = "PendingApproval";
        public const string Posted = "Posted";

        /// <summary>BE2.3 (spec 7.8 submit, 2.3): BusinessType của ApprovalRequest khi duyệt kiểm kê lệch &gt; ngưỡng.</summary>
        public const string BusinessType = "STOCK_COUNT";
        /// <summary>Cấp 1 – Quản lý kho (mục <c>#/wf-inbox?type=scm-stockcount</c>, đã có từ T07).</summary>
        public const string ScreenId = "scm-stockcount";
        /// <summary>Cấp 2 – Kế toán (mục <c>#/wf-inbox?type=scm-stockcount-l2</c>, spec 2.3) – PROPOSED.</summary>
        public const string Level2ScreenId = "scm-stockcount-l2";

        public static readonly IReadOnlyList<string> CountTypes = ["DAILY", "WEEKLY", "MONTHLY", "ADHOC"];

        public static string Label(string? status) => status switch
        {
            Draft => "Nháp",
            Counting => "Đang kiểm",
            PendingApproval => "Chờ duyệt",
            Posted => "Đã ghi sổ",
            _ => status ?? string.Empty,
        };
    }

    /// <summary>BE2.3 (spec 7.6 adjust, GAP-F-04): duyệt điều chỉnh tồn tay STOCK_ADJUSTMENT (không có bảng phiếu điều chỉnh).</summary>
    public static class StockAdjustmentStatus
    {
        public const string BusinessType = "STOCK_ADJUSTMENT";
        /// <summary>Mục quyền duyệt <c>#/wf-inbox?type=scm-adjustment</c> "Phê duyệt › Phiếu điều chỉnh tồn" (đã có từ T07).</summary>
        public const string ScreenId = "scm-adjustment";
    }

    /// <summary>
    /// KHO-2.4b (D-164 g): đề xuất hủy hàng chung cho mọi kho (Kho, kho bảo quản – thay KITCHEN_DISPOSAL dự kiến ở SCB-2.2). Không có bảng phiếu hủy:
    /// nội dung ở đề xuất của ApprovalRequest (BusinessId = khóa nối = <c>InventoryTransaction.ReferenceId</c> khi hủy). Duyệt (mặc định COO) → Chờ hủy;
    /// nhân viên kho xác nhận hủy → bút toán WASTE có giá vốn.
    /// </summary>
    public static class StockDisposalStatus
    {
        public const string BusinessType = "STOCK_DISPOSAL";
        /// <summary>Mục quyền duyệt <c>#/wf-inbox?type=scm-disposal</c> "Phê duyệt › Đề xuất hủy hàng".</summary>
        public const string ScreenId = "scm-disposal";
        public const string ReferenceType = "StockDisposal";
        public const string WasteType = "WASTE";
        /// <summary>Trạng thái hiển thị (tính từ yêu cầu duyệt + bút toán): Chờ duyệt · Chờ hủy · Đã hủy · Từ chối · Đã hủy đề xuất.</summary>
        public const string Pending = "Pending", Approved = "Approved", Done = "Done", Rejected = "Rejected", Cancelled = "Cancelled";
    }

    /// <summary>T16 – loại chứng từ nguồn của bút toán kho (<c>InventoryTransaction.ReferenceType</c>, PROPOSED – BA/PO CONFIRM).</summary>
    public static class InventoryReferenceType
    {
        public const string MaterialIssue = "MaterialIssue";
        public const string StockCount = "StockCount";
        public const string ManualAdjustment = "ManualAdjustment";
        public const string Transfer = "Transfer";
        /// <summary>BE2.4 (spec 7.5 LotExpiryJob → thao tác tay <c>MaterialLot/ProcessExpired</c>, D-45): bút toán WASTE hủy tồn lô hết hạn, ReferenceId = lô.</summary>
        public const string LotExpiry = "LotExpiry";
        // SCB-2.1 (D-161 d, e; D-164 e) – loại giao dịch kho bảo quản: TransactionType giữ bộ mã chuẩn (STATUS_CATALOG), phân biệt bằng ReferenceType
        // (ReferenceId = mẻ nấu ProductionBatche.Id). PROPOSED – BA/PO CONFIRM.
        /// <summary>Trả dư: nguyên liệu đã xuất cho mẻ dùng không hết → bếp giao lại, Nhân viên kho bảo quản cân + nhận (TransactionType RETURN, vào kho KITCHEN).</summary>
        public const string KitchenReturn = "KitchenReturn";
        /// <summary>Nhập thành phẩm dư: món đã nấu chưa chia hết (mã COOKED, kg) → kho bảo quản (TransactionType RECEIPT).</summary>
        public const string KitchenLeftover = "KitchenLeftover";
        /// <summary>Cấp cho mẻ: Nhân viên kho bảo quản giao hàng đang giữ cho mẻ (TransactionType ISSUE từ kho KITCHEN).</summary>
        public const string KitchenSupply = "KitchenSupply";
        /// <summary>KHO-2.5 (D-164 l): phiếu chuyển kho 2 bước – TRANSFER_OUT lúc Xuất chuyển, TRANSFER_IN lúc Nhận chuyển, WASTE = hao hụt vận chuyển (ReferenceId = StockTransfer.Id).</summary>
        public const string StockTransfer = "StockTransfer";
    }

    /// <summary>
    /// KHO-2.5 (D-164 l – GAP-SCB-08, CHECK CK_StockTransfer_Status): Draft (Nháp – kho đi soạn) → InTransit (Đang chuyển – đã trừ kho đi)
    /// → Received (Đã nhận – đã cộng kho đến). Hủy: Draft → Cancelled; InTransit → Cancelled (hàng về lại kho đi).
    /// </summary>
    public static class StockTransferStatus
    {
        public const string Draft = "Draft";
        public const string InTransit = "InTransit";
        public const string Received = "Received";
        public const string Cancelled = "Cancelled";
    }

    /// <summary>
    /// BE2.4 – giữ chỗ nguyên liệu cho lệnh SX (STATUS_CATALOG: MaterialReservation.Status, PROPOSED – BA/PO CONFIRM):
    /// Reserved → PartiallyIssued → Issued → Released. <c>ReservedQuantity</c> = số còn đang giữ (giảm dần khi xuất); <c>RequiredQty</c> = số cần lúc giữ.
    /// </summary>
    public static class MaterialReservationStatus
    {
        public const string Reserved = "Reserved";
        public const string PartiallyIssued = "PartiallyIssued";
        public const string Issued = "Issued";
        public const string Released = "Released";

        /// <summary>Giữ chỗ còn hiệu lực (tính vào InventoryBalance.ReservedQuantity).</summary>
        public static readonly IReadOnlyList<string> Open = [Reserved, PartiallyIssued];

        public static string Label(string? status) => status switch
        {
            Reserved => "Đã giữ",
            PartiallyIssued => "Đã xuất một phần",
            Issued => "Đã xuất",
            Released => "Đã giải phóng",
            _ => status ?? string.Empty,
        };
    }
}
