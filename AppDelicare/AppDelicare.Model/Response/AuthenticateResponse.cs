using AppDelicare.Model.ViewModels;

namespace AppDelicare.Model.Response
{
    public sealed class AuthenticateResponse : AuthenticateViewModel
    {
        public string? UserId { get; set; }
        public string? Token { get; set; }
        public int ExpireTime { get; set; }
        /// <summary>T45R.8 (D-39): đăng nhập bằng mật khẩu tạm → phải đổi mật khẩu trước khi dùng chức năng khác (trường thêm, không đổi trường cũ).</summary>
        public bool MustChangePassword { get; set; }
        /// <summary>ROLE-MULTI-1.4 (D-163 k): vai trò chính + trang đầu theo vai trò chính (trường thêm).</summary>
        public Guid? PrimaryGroupId { get; set; }
        public string? PrimaryGroupName { get; set; }
        public string? HomeScreen { get; set; }
        /// <summary>KHT-GO-2 (D-228 v): công tắc Kế hoạch tuần (trường thêm).</summary>
        public bool WeekPlanOn { get; set; }
    }
}
