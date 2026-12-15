using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Model
{
    /// <summary>QA-1.1 (D-190 j): kết quả chuyển đổi một lần các việc đang "Chờ QA" sang luồng hậu kiểm (chạy thử / chạy thật).</summary>
    public sealed class QcReleasePendingModel
    {
        public bool DryRun { get; set; }
        /// <summary>Số việc đang chờ QA tìm thấy.</summary>
        public int Total { get; set; }
        /// <summary>Số việc đã (hoặc sẽ – chạy thử) đi tiếp.</summary>
        public int Released { get; set; }
        public List<string> ListItem { get; set; } = [];
        public List<string> ListError { get; set; } = [];
    }

    /// <summary>QA-1.2 (D-190 – mockup qa-hau-kiem): bảng Hậu kiểm QA – 8 loại bản ghi vận hành tự kiểm, QA hậu kiểm sau.</summary>
    public class QcReviewBoardModel
    {
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        /// <summary>Số dòng chờ hậu kiểm.</summary>
        public int Pending { get; set; }
        /// <summary>Số dòng chờ đã quá hạn (hết ca + Qc:ReviewHours).</summary>
        public int Overdue { get; set; }
        /// <summary>Tỷ lệ đã hậu kiểm trong 7 ngày (%), null khi không có bản ghi.</summary>
        public decimal? Rate7d { get; set; }
        /// <summary>Số dòng ngoài ngưỡng / có khắc phục (tab 2).</summary>
        public int FixCount { get; set; }
        /// <summary>Số sự cố / phản ánh / tạm giữ đang mở (tab 3).</summary>
        public int IssueCount { get; set; }
        public bool CanReview { get; set; }
        /// <summary>COO / CEO: quyết Thả / Đề xuất hủy tạm giữ khẩn cấp.</summary>
        public bool CanDecideHold { get; set; }
        public int UndoSeconds { get; set; }
        public int HoldDecideHours { get; set; }
        public List<QcReviewRowModel> ListRow { get; set; } = [];
        public List<QcReviewIssueModel> ListIssue { get; set; } = [];
        /// <summary>Nhóm người dùng nhận việc khắc phục theo khu (nhóm có quyền Sửa màn của khu).</summary>
        public List<QcReviewAssigneeModel> ListAssignee { get; set; } = [];
        public Dictionary<string, string> Kinds { get; set; } = [];
    }

    public class QcReviewRowModel
    {
        /// <summary>Khóa dòng = Kind + id đầu (duy nhất trên bảng).</summary>
        public string Key { get; set; } = string.Empty;
        /// <summary>GR · PREP · BATCH · SAMPLE · CHECK · TEMP · TRAY · DLV.</summary>
        public string Kind { get; set; } = string.Empty;
        public string KindName { get; set; } = string.Empty;
        /// <summary>Id bản ghi của dòng (dòng gộp có nhiều id) – gửi lại khi Đạt / Không đạt.</summary>
        public List<Guid> ListId { get; set; } = [];
        public string Item { get; set; } = string.Empty;
        public string? Value { get; set; }
        public string? Fix { get; set; }
        public string? By { get; set; }
        public Guid? ByUserId { get; set; }
        public DateTime At { get; set; }
        public string? Priority { get; set; }
        public string? FlowStatus { get; set; }
        public DateTime DueAt { get; set; }
        public bool IsOverdue { get; set; }
        /// <summary>Ngoài ngưỡng / có khắc phục (tab "Ngoài ngưỡng & khắc phục").</summary>
        public bool IsFix { get; set; }
        /// <summary>null = chờ hậu kiểm · PASS · FAIL.</summary>
        public string? Result { get; set; }
        public string? ReviewedBy { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public string? ReviewNote { get; set; }
        /// <summary>Người đăng nhập là người ghi → không tự hậu kiểm.</summary>
        public bool IsMine { get; set; }
        /// <summary>Đạt vừa ghi của chính mình còn trong thời gian Hoàn tác.</summary>
        public bool CanUndo { get; set; }
        /// <summary>Khu (kho / bếp / khay / giao) – chọn nhóm giao việc khắc phục.</summary>
        public string Area { get; set; } = string.Empty;
        /// <summary>Lô (GR / PREP) hoặc mẻ (BATCH) để tạm giữ khẩn cấp / truy xuất.</summary>
        public Guid? LotId { get; set; }
        public Guid? BatchId { get; set; }
        public Guid? SupplierId { get; set; }
        public Guid? GoodsReceiptId { get; set; }
        public string? Link { get; set; }
    }

    public class QcReviewIssueModel
    {
        /// <summary>NCC · KH · HOLD.</summary>
        public string Kind { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public string Item { get; set; } = string.Empty;
        public string? Who { get; set; }
        public string Status { get; set; } = string.Empty;
        /// <summary>b (xanh) · o (cam) · r (đỏ).</summary>
        public string Tone { get; set; } = "b";
        public DateTime At { get; set; }
        public DateTime? DueAt { get; set; }
        public bool IsOverdue { get; set; }
        /// <summary>HOLD: LOT / BATCH.</summary>
        public string? TargetType { get; set; }
        public string? Link { get; set; }
        public List<string> ListTrace { get; set; } = [];
    }

    public class QcReviewAssigneeModel
    {
        public string Area { get; set; } = string.Empty;
        public Guid UserGroupId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class QcReviewActResultModel
    {
        public int Done { get; set; }
        /// <summary>Dòng bỏ qua: tự ghi / đã hậu kiểm / không tìm thấy.</summary>
        public List<string> ListSkip { get; set; } = [];
        public Guid? SupplierIssueId { get; set; }
        public Guid? SupplierReturnId { get; set; }
        public List<string> ListTrace { get; set; } = [];
        public int UndoSeconds { get; set; }
    }

    /// <summary>Việc khắc phục QA giao cho nhóm (dấu AuditChange QaFixTask) – hiện ở Việc của tôi.</summary>
    public class QcFixTaskModel
    {
        public Guid Id { get; set; }
        public string Kind { get; set; } = string.Empty;
        public string Item { get; set; } = string.Empty;
        public string? Reason { get; set; }
        public string? From { get; set; }
        public DateTime At { get; set; }
        public DateTime DueAt { get; set; }
    }

    public class QcReviewBoardRequest
    {
        /// <summary>Ngày cuối (mặc định hôm nay); khoảng = Qc:ReviewDays ngày.</summary>
        public DateTime? Date { get; set; }
    }

    public class QcReviewItemRequest
    {
        [Required]
        public string Kind { get; set; } = string.Empty;
        public List<Guid> ListId { get; set; } = [];
    }

    /// <summary>Đạt / Hoàn tác 1 hoặc nhiều dòng (JSON – danh sách lồng nhau).</summary>
    public class QcReviewPassRequest
    {
        public List<QcReviewItemRequest> ListItem { get; set; } = [];
    }

    /// <summary>Không đạt 1 dòng: lý do bắt buộc + hành động (JSON – danh sách id lồng nhau).</summary>
    public class QcReviewFailRequest
    {
        [Required]
        public QcReviewItemRequest Item { get; set; } = new();
        [MaxLength(1000)]
        public string? Reason { get; set; }
        /// <summary>GR / PREP: lập (nối) sự cố NCC + lô phần còn lại Tạm giữ.</summary>
        public bool SupplierIssue { get; set; }
        /// <summary>GR: lập phiếu trả NCC Nháp phần còn lại của lô.</summary>
        public bool SupplierReturn { get; set; }
        /// <summary>Giao việc khắc phục cho nhóm (UserGroup có quyền Sửa màn của khu).</summary>
        public Guid? AssigneeGroupId { get; set; }
        /// <summary>Hạn khắc phục: số giờ; 0 = hết ca.</summary>
        public int DueHours { get; set; } = 2;
        /// <summary>Tạm giữ khẩn cấp lô (GR / PREP) hoặc mẻ (BATCH) – báo COO.</summary>
        public bool EmergencyHold { get; set; }
    }

    public class QcHoldDecideRequest
    {
        /// <summary>Lô / mẻ đang tạm giữ khẩn cấp.</summary>
        [Required]
        public Guid Id { get; set; }
        /// <summary>RELEASE (thả) · DISPOSE (đề xuất hủy).</summary>
        [Required]
        public string Decision { get; set; } = string.Empty;
        [MaxLength(1000)]
        public string? Note { get; set; }
    }

    public class QcFixDoneRequest
    {
        /// <summary>Id dấu giao việc (AuditChange.Id của QaFixTask).</summary>
        [Required]
        public Guid Id { get; set; }
        [MaxLength(1000)]
        public string? Note { get; set; }
    }
}
