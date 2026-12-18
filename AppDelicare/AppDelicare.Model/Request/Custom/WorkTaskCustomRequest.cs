#nullable enable
using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>HOME-1 (D-200 e): "+ Giao việc" – người nhận là người (AssigneeUserId) hoặc vai (AssigneeGroupId).</summary>
    public class WorkTaskCreateRequest
    {
        [Required]
        [MaxLength(500)]
        public string? Title { get; set; }
        public string? Description { get; set; }
        public Guid? AssigneeUserId { get; set; }
        public Guid? AssigneeGroupId { get; set; }
        [Required]
        public DateTime? DueAt { get; set; }
        /// <summary>NORMAL (mặc định) / WARN / HOT.</summary>
        public string? Severity { get; set; }
        /// <summary>HHN-1 (D-203 i): việc giao từ một bất thường (vd <c>WASTE:PREP:SC-…:&lt;nguyên liệu&gt;</c>) – chống giao trùng khi việc cũ chưa xong.</summary>
        [MaxLength(300)]
        public string? SourceKey { get; set; }
        /// <summary>Màn mở lại nguồn (vd <c>#/dash-waste?tab=ov</c>).</summary>
        [MaxLength(500)]
        public string? SourceRoute { get; set; }
    }

    /// <summary>Nhận làm / Báo xong (Note = kết quả) / Hủy (Note = lý do) / Nhắc.</summary>
    public class WorkTaskActionRequest
    {
        [Required]
        public Guid? Id { get; set; }
        public string? Note { get; set; }
    }

    /// <summary>Danh sách đủ "Giao việc" (wf-task): Tab = mine · sent · all · done.</summary>
    public class WorkTaskListRequest
    {
        public string? Tab { get; set; }
        public string? SearchText { get; set; }
        public Guid? OrganizationUnitId { get; set; }
        public Guid? AssigneeUserId { get; set; }
        public string? Severity { get; set; }
        /// <summary>overdue · today · week.</summary>
        public string? Due { get; set; }
        public string? SourceType { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    /// <summary>Chuyển sổ việc kho tri thức thư mục 98 sang WorkTask – DryRun = true chỉ đếm, không ghi.</summary>
    public class WorkTaskImportRequest
    {
        public bool DryRun { get; set; } = true;
    }
}
