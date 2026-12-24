namespace AppDelicare.Model.Model
{
    /// <summary>NAP-1: trạng thái một lần nạp (lưu ở AuditChange, không có bảng riêng – GAP-NAP-1).</summary>
    public static class MasterImportStatus
    {
        /// <summary>Đã kiểm, còn lỗi hoặc còn số chưa xác nhận, hoặc đủ điều kiện (xem CanSubmit / CanLoad).</summary>
        public const string Checked = "CHECKED";
        /// <summary>Đã gửi, chờ Giám đốc vận hành duyệt.</summary>
        public const string Pending = "PENDING";
        /// <summary>Người duyệt trả lại kèm lý do.</summary>
        public const string Returned = "RETURNED";
        /// <summary>Lúc duyệt / nạp kiểm lại thấy lỗi mới vì dữ liệu hệ thống đã đổi – không ghi dòng nào.</summary>
        public const string Recheck = "RECHECK";
        public const string Loaded = "LOADED";
        /// <summary>Có tệp mới hơn của cùng đợt thay thế.</summary>
        public const string Replaced = "REPLACED";
    }

    public static class MasterImportGroup
    {
        public const string Error = "ERROR", Warn = "WARN", Add = "ADD", Edit = "EDIT";
    }

    public class MasterImportOverviewModel
    {
        /// <summary>Production → true ("Hệ thống chạy thật").</summary>
        public bool IsLive { get; set; }
        public string? EnvironmentLabel { get; set; }
        public bool InitialLoadEnabled { get; set; }
        /// <summary>Tải tệp lên / gửi duyệt / nạp đợt 1 – 2.</summary>
        public bool CanImport { get; set; }
        /// <summary>Duyệt đợt 3 – 4 (quyền Duyệt mục Phê duyệt › Nhập dữ liệu gốc).</summary>
        public bool CanApprove { get; set; }
        /// <summary>Ngày phục vụ đầu tiên đọc ở tệp gần nhất (HUONG_DAN!C5).</summary>
        public DateTime? GoLiveDate { get; set; }
        public int LoadedTableCount { get; set; }
        public int TotalTableCount { get; set; }
        public int MaxFileMb { get; set; }
        /// <summary>Đợt tới lượt (1 – 4); null = đã nạp đủ.</summary>
        public int? CurrentWave { get; set; }
        /// <summary>Lần kiểm / chờ duyệt đang mở của đợt tới lượt.</summary>
        public MasterImportBatchModel? CurrentBatch { get; set; }
        public List<MasterImportWaveModel> ListWave { get; set; } = [];
    }

    public class MasterImportWaveModel
    {
        public int Wave { get; set; }
        public string? Name { get; set; }
        public string? Need { get; set; }
        public bool NeedsApproval { get; set; }
        /// <summary>LOADED · PENDING · CHECKING · READY (tới lượt, chưa có tệp) · LOCKED (chờ đợt trước) · OFF (đã tắt nạp lần đầu).</summary>
        public string? State { get; set; }
        public DateTime? LoadedAt { get; set; }
        public int LoadedRows { get; set; }
        public List<MasterImportTableModel> ListTable { get; set; } = [];
    }

    public class MasterImportTableModel
    {
        /// <summary>"01" … "23".</summary>
        public string Code { get; set; } = string.Empty;
        public string? Name { get; set; }
        public string? Owner { get; set; }
        /// <summary>Màn dùng để kiểm quyền Nhập của bảng.</summary>
        public string? ScreenId { get; set; }
        public int FileRows { get; set; }
        public int LoadedRows { get; set; }
        public int ErrorCount { get; set; }
        public int WarnCount { get; set; }
    }

    public class MasterImportBatchModel
    {
        public Guid BatchId { get; set; }
        public int Wave { get; set; }
        /// <summary><see cref="MasterImportStatus"/>.</summary>
        public string? Status { get; set; }
        public string? FileName { get; set; }
        public DateTime UploadedAt { get; set; }
        public string? UploadedByName { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public DateTime? DecidedAt { get; set; }
        public string? DecidedByName { get; set; }
        /// <summary>Lý do trả lại, hoặc câu báo dữ liệu đã đổi khi kiểm lại.</summary>
        public string? ReturnReason { get; set; }
        public Guid? ApprovalRequestId { get; set; }
        public int TotalRows { get; set; }
        public int ErrorCount { get; set; }
        public int WarnCount { get; set; }
        /// <summary>Số khác thường chưa có lý do.</summary>
        public int WarnOpenCount { get; set; }
        public int AddCount { get; set; }
        public int EditCount { get; set; }
        /// <summary>Dòng trùng khớp dữ liệu đang có (không làm gì).</summary>
        public int SameCount { get; set; }
        /// <summary>Đủ điều kiện gửi duyệt (đợt 3, 4) và người đang xem được gửi.</summary>
        public bool CanSubmit { get; set; }
        /// <summary>Đủ điều kiện nạp thẳng (đợt 1, 2) và người đang xem được nạp.</summary>
        public bool CanLoad { get; set; }
        /// <summary>Người đang xem duyệt / trả lại được (khác người nạp).</summary>
        public bool CanDecide { get; set; }
        /// <summary>Câu báo phần chưa xử lý, vd "Tệp có thêm 512 dòng của đợt 4 – chưa nạp, chờ đợt 3".</summary>
        public List<string> ListNote { get; set; } = [];
        public List<MasterImportTableModel> ListTable { get; set; } = [];
    }

    /// <summary>Một dòng ở tab Lỗi / Cần xác nhận / Thêm mới / Sửa.</summary>
    public class MasterImportRowModel
    {
        public string Group { get; set; } = string.Empty;
        public string Table { get; set; } = string.Empty;
        public string? TableName { get; set; }
        /// <summary>Số dòng trong Excel.</summary>
        public int Row { get; set; }
        public string? Column { get; set; }
        /// <summary>Dữ liệu là gì, vd "MON001 · Cải ngọt".</summary>
        public string? Subject { get; set; }
        /// <summary>Mã quy tắc ổn định, vd PORTION_HIGH (danh sách ở NAP1_HOP_DONG.md).</summary>
        public string? Rule { get; set; }
        /// <summary>Giá trị trong tệp (EDIT: giá trị mới).</summary>
        public string? Value { get; set; }
        /// <summary>EDIT: giá trị đang có trong hệ thống.</summary>
        public string? OldValue { get; set; }
        /// <summary>Lỗi / vì sao cần xem / nội dung sẽ ghi.</summary>
        public string? Message { get; set; }
        /// <summary>ERROR: cách sửa.</summary>
        public string? Fix { get; set; }
        /// <summary>WARN: khóa để gọi Confirm.</summary>
        public string? Key { get; set; }
        /// <summary>WARN: lý do đã ghi.</summary>
        public string? Reason { get; set; }
        public string? ReasonByName { get; set; }
    }

    public class MasterImportLoadResultModel
    {
        public Guid BatchId { get; set; }
        public int Wave { get; set; }
        /// <summary>false = không ghi dòng nào (xem Message, mở lại bước Kiểm tra).</summary>
        public bool Loaded { get; set; }
        public DateTime? LoadedAt { get; set; }
        public string? LoadedByName { get; set; }
        public string? ApprovedByName { get; set; }
        public int TotalRows { get; set; }
        public int Inserted { get; set; }
        public int Updated { get; set; }
        public List<MasterImportCountModel> ListTable { get; set; } = [];
        public List<string> ListNote { get; set; } = [];
    }

    /// <summary>Đếm lại từ DB so với tệp.</summary>
    public class MasterImportCountModel
    {
        public string Table { get; set; } = string.Empty;
        public string? Name { get; set; }
        public int FileRows { get; set; }
        public int DbRows { get; set; }
        public bool Match => FileRows == DbRows;
    }

    /// <summary>NAP-1.7: tab Đối chiếu.</summary>
    public class MasterImportReconcileModel
    {
        public int FailedCount { get; set; }
        public decimal? BookValue { get; set; }
        public string? BookValueNote { get; set; }
        public List<MasterImportReconcileRowModel> ListRow { get; set; } = [];
    }

    public class MasterImportReconcileRowModel
    {
        /// <summary>ROW_COUNT · RECIPE_LOCKED · INGREDIENT_PRICE · CUSTOMER_READY · PREPPED_CODE · UNIT_CONVERT · OPENING_VALUE · USER_ACCOUNT.</summary>
        public string Code { get; set; } = string.Empty;
        public string? Name { get; set; }
        public string? Requirement { get; set; }
        public string? Current { get; set; }
        /// <summary>PASS · FAIL · WAIT.</summary>
        public string? Result { get; set; }
        /// <summary>Tối đa 200 dòng chưa đạt để mở danh sách.</summary>
        public List<string> ListDetail { get; set; } = [];
    }

    public class MasterImportHistoryModel
    {
        public Guid BatchId { get; set; }
        public DateTime At { get; set; }
        public int Wave { get; set; }
        public int TotalRows { get; set; }
        public int ErrorCount { get; set; }
        public string? Status { get; set; }
        public string? UploadedByName { get; set; }
        public string? ApprovedByName { get; set; }
        public bool NeedsApproval { get; set; }
        public bool CanDownload { get; set; }
    }
}
