#nullable enable
using System.Text.RegularExpressions;
using AppDelicare.Model.Entity;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// TDM-1 (D-224 l; TDM-QĐ3): bữa + lựa chọn + phạm vi của yêu cầu đổi món lưu bằng nhãn đầu <c>MenuChangeRequest.Reason</c>
    /// (bảng không có cột bữa – GAP-TDM-3 PROPOSED): <c>[Bữa TOI/1/*] lý do</c>. <c>*</c> = mọi suất hiện có của bữa / lựa chọn (đổi trên ô,
    /// đổi theo đơn không nhập số suất) – số suất tăng sau khi đổi vẫn dùng món mới; không <c>*</c> = đổi đúng <c>Quantity</c> suất.
    /// Nhãn ghi lúc tạo (trước khi gửi duyệt) nên không phá dấu băm duyệt; màn hình / tin duyệt hiện lý do đã bỏ nhãn (<see cref="Strip"/>).
    /// </summary>
    public static partial class MenuChangeScope
    {
        [GeneratedRegex(@"^\s*\[Bữa ([A-Za-z]+)/(\d+)(/\*)?\]\s?")]
        private static partial Regex TagRx();

        public static string Tag(string mealType, int optionNo, bool allPortions)
            => $"[Bữa {mealType.Trim().ToUpperInvariant()}/{(optionNo > 0 ? optionNo : 1)}{(allPortions ? "/*" : string.Empty)}] ";

        /// <summary>Đọc nhãn: (bữa, lựa chọn, mọi suất). Không nhãn (yêu cầu cũ) → (null, null, false).</summary>
        public static (string? MealType, int? OptionNo, bool AllPortions) Parse(string? reason)
        {
            var m = TagRx().Match(reason ?? string.Empty);
            return m.Success ? (m.Groups[1].Value.ToUpperInvariant(), int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), m.Groups[3].Success) : (null, null, false);
        }

        [GeneratedRegex(@"\[Đổi menu (\S+) → (\S+)\]\s?")]
        private static partial Regex SwapRx();

        /// <summary>TDM-8 (D-224 o): dấu yêu cầu đổi cả menu của bữa (mã menu cũ → mã menu mới), sau nhãn bữa. Yêu cầu này không có món cũ / mới.</summary>
        public static string SwapTag(string? fromCode, string toCode) => $"[Đổi menu {(string.IsNullOrWhiteSpace(fromCode) ? "-" : fromCode)} → {toCode}] ";

        public static (string From, string To)? ParseSwap(string? reason)
        {
            var m = SwapRx().Match(reason ?? string.Empty);
            return m.Success ? (m.Groups[1].Value, m.Groups[2].Value) : null;
        }

        /// <summary>Lý do hiển thị (bỏ nhãn bữa).</summary>
        public static string? Strip(string? reason) => reason == null ? null : TagRx().Replace(reason, string.Empty);

        /// <summary>Yêu cầu có áp vào ô (bữa, lựa chọn) này không: có nhãn → đúng bữa + lựa chọn; yêu cầu cũ (không nhãn) → mọi ô có món cũ.</summary>
        public static bool Matches(string? reason, string? mealType, int optionNo)
        {
            var (meal, option, _) = Parse(reason);
            return meal == null || (string.Equals(meal, (mealType ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase) && (option ?? 1) == (optionNo > 0 ? optionNo : 1));
        }

        /// <summary>
        /// Yêu cầu cũ không nhãn: bữa + lựa chọn duy nhất của món cũ trong thực đơn ngày đó (<paramref name="dayLines"/> = MenuLine đúng thứ);
        /// món nằm ở 0 hoặc nhiều bữa → null (áp như cũ, tab Đổi món ghi "Chưa rõ bữa").
        /// </summary>
        public static (string MealType, int OptionNo)? ResolveLegacy(IEnumerable<MenuLine> dayLines, Guid? menuId, Guid originalDishId)
        {
            var spots = dayLines.Where(l => !l.IsDeleted && l.DishId == originalDishId && (menuId == null || l.MenuId == menuId))
                .Select(l => ((l.MealType ?? string.Empty).Trim().ToUpperInvariant(), l.SequenceNo is > 0 ? l.SequenceNo.Value : 1)).Distinct().ToList();
            return spots.Count == 1 ? spots[0] : null;
        }
    }
}
