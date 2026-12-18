namespace AppDelicare.Model.Model
{
    /// <summary>ACC-2 (D-131 d, e): loại chứng từ gửi MISA AMIS (tính khi đọc từ nghiệp vụ đã xong – không bảng mới).</summary>
    public static class VoucherType
    {
        public const string Sale = "SALE";               // Bán hàng tháng × khách × loại suất (bảng kê khách đã xác nhận)
        public const string Purchase = "PURCHASE";       // Nhập mua qua kho (phiếu nhận đã ghi sổ: số đạt × giá PO)
        public const string PurchaseReturn = "PURCHASE_RETURN"; // Trả lại hàng mua – phiếu trả NCC đã ghi sổ (ACC-5, D-131 i), đối tượng = NCC
        public const string Issue = "ISSUE";             // Xuất NVL cho sản xuất theo phiếu xuất (ca → buổi → thành phẩm = đối tượng THCP)
        public const string Packaging = "PACKAGING";     // Xuất bao bì theo buổi (ACC-6)
        public const string FinishedIn = "FG_IN";        // Nhập kho thành phẩm theo ngày × buổi
        public const string FinishedOut = "FG_OUT";      // Xuất thành phẩm khác (suất bù, hủy / dư) theo ngày × buổi
        public const string StockOther = "STOCK_OTHER";  // Kho khác: điều chỉnh / kiểm kê đã duyệt, hủy lô, trả hàng NCC (ACC-5)
        public const string Timesheet = "TIMESHEET";     // Bảng công tháng (chỉ Excel)

        public static string Label(string? t) => t switch
        {
            Sale => "Bán hàng (tháng)", Purchase => "Nhập mua", PurchaseReturn => "Trả lại hàng mua", Issue => "Xuất NVL", Packaging => "Xuất bao bì", FinishedIn => "Nhập kho thành phẩm",
            FinishedOut => "Xuất thành phẩm khác", StockOther => "Kho khác", Timesheet => "Bảng công", _ => t ?? string.Empty,
        };

        /// <summary>Tab màn Chứng từ kế toán.</summary>
        public static string Tab(string t) => t switch { Sale => "sale", Purchase or PurchaseReturn => "purchase", Timesheet => "timesheet", _ => "stock" };
    }

    public static class VoucherStatus
    {
        public const string Ready = "READY";
        public const string Pending = "PENDING_SOURCE";   // nghiệp vụ gốc chưa xong (vd. bảng kê chưa được khách xác nhận)
        public const string Waiting = "WAITING_AMIS";     // đã gửi / tải Excel, kế toán chưa lập trên AMIS
        public const string Created = "CREATED_ON_AMIS";
        public const string Error = "ERROR";
        public const string Changed = "CHANGED";          // nghiệp vụ gốc đổi / hủy sau khi gửi – cần điều chỉnh

        public static string Label(string? s) => s switch
        {
            Ready => "Sẵn sàng", Pending => "Chờ nghiệp vụ gốc", Waiting => "Chờ lập trên AMIS", Created => "Đã lập trên AMIS", Error => "Lỗi",
            Changed => "Đã sửa – cần điều chỉnh", _ => s ?? string.Empty,
        };
    }

    /// <summary>
    /// ACC-UI-1 (D-204 c, bảng A ①): mã nguyên nhân của chứng từ Lỗi / Chờ nghiệp vụ gốc / Sửa sau khi gửi – trường model trả về (không cột DB).
    /// Mỗi nguyên nhân: tên, ai sửa (Kế toán tự xử lý / bộ phận khác), nhóm nhận việc khi Giao việc (D-202), link đi sửa.
    /// </summary>
    public static class VoucherCause
    {
        public const string NoCatalog = "NO_CATALOG";
        public const string AmisCodeMissing = "AMIS_CODE_MISSING";
        public const string GrNoPrice = "GR_NO_PRICE";
        public const string IssueNoShift = "ISSUE_NO_SHIFT";
        public const string BillingUnconfirmed = "BILLING_UNCONFIRMED";
        public const string ReconPending = "RECON_PENDING";
        public const string ChangedAfterSend = "CHANGED_AFTER_SEND";
        public const string Other = "OTHER";

        /// <summary>Link "Khớp mã" – D-201: Mã AMIS là thẻ của Danh mục (đường cũ #/acc-amis-code vẫn mở).</summary>
        public const string AmisCatalogLink = "#/sys-catalog?card=amis";

        public sealed record Info(string Name, string Owner, bool Self, string? AssignRole, string? Link, string? LinkLabel, int Order);

        public static Info Of(string? cause) => cause switch
        {
            NoCatalog => new("Chưa nhận danh mục AMIS", "Kế toán", true, null, AmisCatalogLink, "Nhập danh mục", 1),
            AmisCodeMissing => new("Mã chưa có trên AMIS", "Kế toán", true, null, AmisCatalogLink, "Ghép mã", 2),
            ChangedAfterSend => new("Sửa sau khi gửi – cần điều chỉnh", "Kế toán", true, null, null, null, 3),
            BillingUnconfirmed => new("Bảng kê chưa được khách xác nhận", "Kế toán", true, null, "#/crm-billing", "Bảng kê", 4),
            ReconPending => new("Còn đơn chờ đối soát", "NV kinh doanh", false, "SAL-SALES", "#/crm-reconciliation", "Đối soát", 5),
            GrNoPrice => new("Phiếu nhận thiếu đơn giá", "NV kinh doanh", false, "SAL-SALES", "#/scm-docs?tab=gr", "Phiếu nhận", 6),
            IssueNoShift => new("Phiếu xuất không gắn ca / buổi", "NV kho", false, "OPS-WH", "#/scm-docs?tab=issue", "Phiếu xuất", 7),
            _ => new("Nguyên nhân khác", "Kế toán", true, null, null, null, 9),
        };
    }

    /// <summary>ACC-UI-1 (D-204 c): một dòng "Cần xử lý" = một nguyên nhân (gộp mọi chứng từ cùng nguyên nhân).</summary>
    public sealed class VoucherCauseModel
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>Chi tiết: mã thiếu (đếm), khách, số phiếu… (tối đa vài mục).</summary>
        public string? Detail { get; set; }
        public int Count { get; set; }
        public decimal Amount { get; set; }
        /// <summary>Ai sửa (Kế toán / NV kinh doanh / NV kho).</summary>
        public string Owner { get; set; } = string.Empty;
        /// <summary>true = Kế toán tự xử lý; false = chờ bộ phận khác (có Giao việc).</summary>
        public bool Self { get; set; }
        /// <summary>Mã nhóm nhận việc khi Giao việc (D-202) – chỉ gợi ý, người giao chọn trong hộp thoại.</summary>
        public string? AssignRole { get; set; }
        public string? Link { get; set; }
        public string? LinkLabel { get; set; }
        /// <summary>Mã còn thiếu trên AMIS (nguyên nhân AMIS_CODE_MISSING) – "Xuất danh sách mã cần tạo".</summary>
        public List<string> ListCode { get; set; } = [];
    }

    /// <summary>ACC-UI-1 (D-204 d): một lượt tải Excel / đánh dấu (AuditChange "Exported" / "MarkedCreated" cùng giờ, cùng người).</summary>
    public sealed class VoucherBatchModel
    {
        public DateTime At { get; set; }
        /// <summary>Exported (Tải Excel) · MarkedCreated (Đánh dấu đã lập).</summary>
        public string Action { get; set; } = string.Empty;
        public string ActionName { get; set; } = string.Empty;
        public string? ByName { get; set; }
        public int Count { get; set; }
        /// <summary>Số chứng từ của lượt tải còn "Chờ lập trên AMIS".</summary>
        public int WaitingCount { get; set; }
        public decimal Amount { get; set; }
        /// <summary>Theo loại: "Nhập mua 18 · Xuất NVL 54".</summary>
        public string? TypeSummary { get; set; }
    }

    /// <summary>ACC-UI-1 (D-204 f): GetMonth có phân trang – Page &gt; 0 bật chế độ mới (tab theo bước); Page trống = chế độ cũ (agent ACC, link Chốt sổ tháng).</summary>
    public sealed class VoucherMonthRequest
    {
        public string? Month { get; set; }
        /// <summary>Mới: need · ready · waiting · created · all. Cũ: need · sale · purchase · stock · timesheet · all.</summary>
        public string? Tab { get; set; }
        public int Page { get; set; }
        public int Size { get; set; } = 20;
        public string? Q { get; set; }
        public List<string> Types { get; set; } = [];
        public string? Cause { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
    }

    public sealed class VoucherLineModel
    {
        public string? Code { get; set; }
        public string? Name { get; set; }
        public string? Unit { get; set; }
        public decimal Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal? Amount { get; set; }
        public decimal? VatPct { get; set; }
        /// <summary>Đối tượng tập hợp chi phí / kho / lý do (theo loại chứng từ).</summary>
        public string? Target { get; set; }
        public string? Note { get; set; }
    }

    public sealed class VoucherModel
    {
        /// <summary>Khóa ổn định của chứng từ (loại + nguồn) – theo dõi trạng thái gửi qua AuditChange.</summary>
        public string Key { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string TypeName { get; set; } = string.Empty;
        public string Tab { get; set; } = string.Empty;
        public string Number { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public string? ObjectCode { get; set; }
        public string? ObjectName { get; set; }
        public string? Source { get; set; }
        public decimal? Amount { get; set; }
        public decimal? Quantity { get; set; }
        public string Status { get; set; } = string.Empty;
        public string StatusName { get; set; } = string.Empty;
        public string? Note { get; set; }
        /// <summary>Đi tới chỗ sửa (hash màn FE) khi lỗi / chờ nghiệp vụ gốc.</summary>
        public string? FixLink { get; set; }
        public string? FixLabel { get; set; }
        public DateTime? SentAt { get; set; }
        public string? Hash { get; set; }
        /// <summary>ACC-UI-1 (D-204 c): mã nguyên nhân (VoucherCause) khi Lỗi / Chờ nghiệp vụ gốc / Sửa sau khi gửi – không cột DB.</summary>
        public string? Cause { get; set; }
        public string? CauseName { get; set; }
        /// <summary>Ai sửa nguyên nhân (Kế toán / NV kinh doanh / NV kho).</summary>
        public string? Owner { get; set; }
        /// <summary>Mã còn thiếu trên AMIS (gắn nhãn ở dòng hàng trang chi tiết).</summary>
        public List<string> ListMissingCode { get; set; } = [];
        public List<VoucherLineModel> ListLine { get; set; } = [];
    }

    public sealed class VoucherMonthModel
    {
        public string Month { get; set; } = string.Empty;
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public bool HasAmisCatalog { get; set; }
        public decimal SaleAmount { get; set; }
        public int SaleCount { get; set; }
        public decimal IssueAmount { get; set; }
        public int IssueCount { get; set; }
        public int CreatedCount { get; set; }
        public int Total { get; set; }
        public int NeedsAction { get; set; }
        public int ErrorCount { get; set; }
        public int ChangedCount { get; set; }
        public int ReadyCount { get; set; }
        public Dictionary<string, int> TabCount { get; set; } = [];
        public List<VoucherModel> ListVoucher { get; set; } = [];

        // ---- ACC-UI-1 (D-204 b, c, f): tóm tắt theo bước + nhóm nguyên nhân + một trang
        /// <summary>Đếm 5 tab theo bước: need · ready · waiting · created · all (không tính Bảng công).</summary>
        public Dictionary<string, int> StepCount { get; set; } = [];
        /// <summary>Đếm theo loại chứng từ (bộ lọc thả xuống) trong tab đang xem.</summary>
        public Dictionary<string, int> TypeCount { get; set; } = [];
        public int WaitingCount { get; set; }
        public int PendingCount { get; set; }
        public decimal ReadyAmount { get; set; }
        public List<VoucherCauseModel> ListCause { get; set; } = [];
        public int Page { get; set; }
        public int Size { get; set; }
        /// <summary>Số dòng sau lọc (phân trang).</summary>
        public int TotalRows { get; set; }
        /// <summary>Khóa mọi chứng từ Sẵn sàng sau lọc ("Chọn cả n sẵn sàng").</summary>
        public List<string> ListReadyKey { get; set; } = [];
        /// <summary>Hạn chốt sổ của kỳ (Integration:Misa:CloseDueDay tháng sau) – dải tiến độ.</summary>
        public DateTime DueDate { get; set; }
        /// <summary>Kỳ đã khóa (Chốt sổ tháng).</summary>
        public bool PeriodLocked { get; set; }
    }

    public sealed class VoucherActionRequest
    {
        public string? Month { get; set; }
        public List<string> ListKey { get; set; } = [];
        /// <summary>ACC-UI-1 (D-204 d): giờ lượt tải (GetBatches) – đánh dấu / tải lại cả lượt.</summary>
        public DateTime? BatchAt { get; set; }
    }
}
