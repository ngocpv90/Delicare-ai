namespace AppDelicare.Model.Model
{
    /// <summary>ROLE-MULTI-1.3: tài khoản có cặp vai trò xung đột (User/GetRoleConflicts).</summary>
    public class UserRoleConflictModel
    {
        public Guid UserId { get; set; }
        public List<string> ListConflict { get; set; } = [];
    }
}
