#nullable enable
namespace AppDelicare.Model.Model
{
    /// <summary>HOME-1 (D-200 e): mã nguồn / mức / trạng thái của bảng việc chung WorkTask.</summary>
    public static class WorkTaskCode
    {
        public const string Agent = "AGENT";
        public const string Manual = "MANUAL";
        public const string QaAsk = "QA_ASK";

        public const string Hot = "HOT";
        public const string Warn = "WARN";
        public const string Normal = "NORMAL";

        public const string New = "NEW";
        public const string Doing = "DOING";
        public const string Done = "DONE";
        public const string AutoClosed = "AUTO_CLOSED";
        public const string Cancelled = "CANCELLED";

        public static readonly string[] OpenStatuses = [New, Doing];
        public static readonly string[] Severities = [Hot, Warn, Normal];
        /// <summary>HHN-1 (D-203 i): tiền tố khóa nguồn người dùng được gửi khi giao việc tay (Giao xử lý bất thường hao hụt).</summary>
        // HHN-1 (hao hụt) + ACC-UI-1 (Kế toán: nguyên nhân chứng từ, đối soát, điều kiện chốt sổ) – tiền tố nguồn việc người giao tay được dùng.
        public static readonly string[] ManualSourcePrefixes = ["WASTE:", "ACC-CAUSE:", "ACC-RECON:", "ACC-PERIOD:"];

        public static bool IsOpen(string? status) => status is New or Doing;
    }

    /// <summary>1 việc được giao (Trang chủ khối ④, màn Giao việc, tab Giao việc của Trung tâm Agent).</summary>
    public class WorkTaskItemModel
    {
        public Guid Id { get; set; }
        public string? TaskNo { get; set; }
        public string SourceType { get; set; } = WorkTaskCode.Manual;
        public string? SourceKey { get; set; }
        public string? SourceRoute { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? TodoText { get; set; }
        public string Severity { get; set; } = WorkTaskCode.Normal;
        public Guid? AssigneeUserId { get; set; }
        public string? AssigneeUserName { get; set; }
        public Guid? AssigneeGroupId { get; set; }
        public string? AssigneeGroupName { get; set; }
        public Guid? AssignedByUserId { get; set; }
        /// <summary>Người giao; null = Agent.</summary>
        public string? AssignedByName { get; set; }
        public Guid? OrganizationUnitId { get; set; }
        /// <summary>Bộ phận hiển thị: đơn vị của việc, không có thì tên vai nhận.</summary>
        public string? DeptName { get; set; }
        public DateTime? DueAt { get; set; }
        public string Status { get; set; } = WorkTaskCode.New;
        public string? CloseCondition { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? AcceptedAt { get; set; }
        public DateTime? DoneAt { get; set; }
        public string? DoneByName { get; set; }
        public string? ResultNote { get; set; }
        public bool IsOverdue { get; set; }
        public int FileCount { get; set; }
        /// <summary>Người xem là người nhận (đích danh / thành viên vai trong phạm vi).</summary>
        public bool IsMine { get; set; }
        /// <summary>Người xem là người giao.</summary>
        public bool IsSent { get; set; }
        public bool CanAccept { get; set; }
        public bool CanDone { get; set; }
        public bool CanCancel { get; set; }
        public bool CanNudge { get; set; }
        /// <summary>Lần nhắc gần nhất (tin bot) – Nhắc ≤ 1 lần / 2 giờ.</summary>
        public DateTime? LastNudgedAt { get; set; }
    }

    public class WorkTaskDeptModel
    {
        public string Dept { get; set; } = string.Empty;
        public int Count { get; set; }
        public int Overdue { get; set; }
    }

    /// <summary>Khối ④ Việc được giao trên Trang chủ.</summary>
    public class WorkTaskBoardModel
    {
        /// <summary>Có quyền Thêm "Giao việc" và có phạm vi giao (trưởng đơn vị / toàn công ty).</summary>
        public bool CanAssign { get; set; }
        /// <summary>Toàn công ty (tab "Toàn công ty"); false + có đơn vị quản lý → tab "Đơn vị của tôi".</summary>
        public bool Company { get; set; }
        public bool HasUnit { get; set; }
        /// <summary>Tên phạm vi giao: "Toàn công ty" / tên đơn vị quản lý.</summary>
        public string? ScopeName { get; set; }
        public int CountMine { get; set; }
        public int CountSent { get; set; }
        public int CountAll { get; set; }
        public int OverdueMine { get; set; }
        public List<WorkTaskItemModel> ListMine { get; set; } = [];
        public List<WorkTaskItemModel> ListSent { get; set; } = [];
        public List<WorkTaskItemModel> ListAll { get; set; } = [];
        public List<WorkTaskDeptModel> ListDept { get; set; } = [];
    }

    public class WorkTaskOptionModel
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Sub { get; set; }
    }

    /// <summary>Người / vai được giao trong phạm vi của người giao.</summary>
    public class WorkTaskAssignOptionsModel
    {
        public bool CanAssign { get; set; }
        public bool Company { get; set; }
        public string? ScopeName { get; set; }
        public List<WorkTaskOptionModel> ListUser { get; set; } = [];
        public List<WorkTaskOptionModel> ListGroup { get; set; } = [];
        public List<WorkTaskOptionModel> ListUnit { get; set; } = [];
    }

    /// <summary>Kết quả chuyển sổ việc kho tri thức thư mục 98 sang WorkTask (HOME-1.2).</summary>
    public class WorkTaskImportModel
    {
        public bool DryRun { get; set; }
        public int LedgerDays { get; set; }
        public int LedgerKeys { get; set; }
        public int NoteTasks { get; set; }
        public int Created { get; set; }
        public int CreatedOpen { get; set; }
        public int CreatedDone { get; set; }
        public int CreatedAutoClosed { get; set; }
        public int Skipped { get; set; }
        public int NoGroup { get; set; }
        public List<string> ListLine { get; set; } = [];
    }

    /// <summary>Việc Agent cần có (cảnh báo / bước luồng) – đầu vào đồng bộ WorkTask theo SourceKey.</summary>
    public sealed record WorkTaskAgentSeed(string Key, string Title, string? Detail, string? Todo, string Severity, string? Route, string? CloseWhen,
        string? OwnerGroupCode, DateTime? DueAt, string? Agent);
}
