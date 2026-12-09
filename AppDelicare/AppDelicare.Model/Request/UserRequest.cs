namespace AppDelicare.Model.Request
{
    public class UserRequest : BaseRequest
    {
        public string? UserName { get; set; }
        public Guid? PersonId { get; set; }
        public bool IsActive { get; set; }
        public bool IsAdmin { get; set; }
        public bool IsDefault { get; set; }
        public string? ListUserGroupId { get; set; }
        /// <summary>ROLE-MULTI-1.1: vai trò chính – phải thuộc ListUserGroupId (không thì giữ / về nhóm đầu).</summary>
        public Guid? PrimaryGroupId { get; set; }
        /// <summary>ROLE-MULTI-1.3: lý do khi gán tạo cặp vai trò xung đột (bắt buộc khi có cặp mới).</summary>
        public string? ConflictReason { get; set; }
    }
}
