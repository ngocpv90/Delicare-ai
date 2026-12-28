using AppDelicare.Model.ViewModels;

namespace AppDelicare.Model.Model
{
    /// <summary>T45R: thông tin người đang đăng nhập (spec 2.2 /meta/me): tài khoản + nhóm + menu theo quyền hiệu lực.</summary>
    public class CurrentUserModel
    {
        public UserModel? User { get; set; }
        /// <summary>Menu 2 cấp user được truy cập, kèm cờ quyền (ẩn / hiện nút).</summary>
        public List<UserRoleViewModel> ListMenu { get; set; } = [];
        /// <summary>T45R.8 (D-39): tài khoản đang dùng mật khẩu tạm → frontend chuyển thẳng màn Đổi mật khẩu.</summary>
        public bool MustChangePassword { get; set; }
        /// <summary>ROLE-MULTI-1.4 (D-163 k): vai trò chính + trang đầu theo vai trò chính (null = thứ tự mặc định).</summary>
        public Guid? PrimaryGroupId { get; set; }
        public string? PrimaryGroupName { get; set; }
        public string? HomeScreen { get; set; }
        /// <summary>KHT-GO-2 (D-228 v): công tắc <c>BusinessRules:WeekPlan:Enabled</c> – bật thì hai màn cũ không lên menu, địa chỉ cũ mở Kế hoạch tuần.</summary>
        public bool WeekPlanOn { get; set; }
    }
}
