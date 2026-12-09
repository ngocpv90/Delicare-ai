using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Approval;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-3.3b (D-162 h): khóa thực đơn tuần sau lúc <c>BusinessRules:Menu:WeeklyLockTime</c> (mặc định 17:00 Thứ 6 trước tuần áp dụng) khi bật
    /// <c>Menu:WeeklyLockEnabled</c>. Khóa theo giờ (không thêm cột): sau giờ khóa không sửa ô / chép ngày / nhập Excel thực đơn của tuần đó nữa –
    /// gửi duyệt thực đơn rồi đổi món qua <b>Đề xuất đổi món</b> (có duyệt). Đơn mua tuần lập từ thực đơn đã khóa; chưa khóa → cảnh báo.
    /// </summary>
    public static class MenuWeekLock
    {
        public static bool Enabled(BusinessRulesOptions rules) => rules.Menu?.WeeklyLockEnabled == true && !string.IsNullOrWhiteSpace(rules.Menu.WeeklyLockTime);

        public static DateTime MondayOf(DateTime d) => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7));

        /// <summary>Giờ khóa thực đơn của tuần bắt đầu <paramref name="monday"/> (lần gần nhất của "&lt;thứ&gt; HH:mm" trước Thứ 2 đó).</summary>
        public static DateTime? LockAtOf(BusinessRulesOptions rules, DateTime monday)
        {
            DateTime start = MondayOf(monday);
            DateTime? at = ApprovalMilestones.NextWeekly(rules.Menu?.WeeklyLockTime, start.AddDays(-7));
            return at != null && at < start ? at : null;
        }

        public static bool IsLocked(BusinessRulesOptions rules, DateTime now, DateTime monday)
            => Enabled(rules) && LockAtOf(rules, monday) is { } at && now >= at;
    }
}
