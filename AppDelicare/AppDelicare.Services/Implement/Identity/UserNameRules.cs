#nullable enable
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AppDelicare.Services.Implement.Identity
{
    /// <summary>
    /// UI-6.55 (D-150 c): tên đăng nhập gợi ý cho nhân viên = tên + chữ cái đầu của họ và tên đệm, bỏ dấu, đ→d, chữ thường
    /// (Phạm Văn Ngọc → <c>ngocpv</c>; Nguyễn Thị Thu Hà → <c>hantt</c>); trùng bất kỳ tên đã có (kể cả tài khoản đã khóa / xóa mềm) → thêm số nhỏ nhất còn trống
    /// (<c>ngocpv1</c>, <c>ngocpv2</c>…). Định dạng <c>^[a-z0-9._-]{3,30}$</c>; tên dành riêng không dùng. Tài khoản đã có giữ nguyên tên (kể cả <c>uat.*</c>).
    /// </summary>
    public static partial class UserNameRules
    {
        public static readonly string[] Reserved = ["admin", "root", "system", "administrator", "support"];

        [GeneratedRegex("^[a-z0-9._-]{3,30}$")]
        private static partial Regex FormatRx();

        [GeneratedRegex(@"\[[^\]]*\]|\([^)]*\)")]
        private static partial Regex BracketRx();

        /// <summary>FIX-E2E-1.6 #65: bỏ phần trong ngoặc vuông / tròn (vd "[UAT-E2E] Nguyễn Văn A (Kế toán)" → "Nguyễn Văn A") trước khi sinh tên đăng nhập.</summary>
        public static string StripBrackets(string? text) => BracketRx().Replace(text ?? string.Empty, " ").Trim();

        /// <summary>Bỏ dấu tiếng Việt, đ→d, chữ thường, chỉ giữ a–z 0–9 . _ - (khoảng trắng bỏ).</summary>
        public static string Plain(string? text)
        {
            string s = (text ?? string.Empty).Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c);
                }
            }
            return sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
        }

        /// <summary>Phần gốc của gợi ý (chưa thêm số): tên + chữ đầu họ / đệm. Tên 1 chữ → chính chữ đó. Rỗng khi không có chữ cái / số.</summary>
        public static string Base(string? fullName)
        {
            var words = Plain(StripBrackets(fullName)).Split([' ', '\t', '-', '.', '_'], StringSplitOptions.RemoveEmptyEntries)
                .Select(w => new string([.. w.Where(char.IsAsciiLetterOrDigit)])).Where(w => w.Length > 0).ToList();
            if (words.Count == 0)
            {
                return string.Empty;
            }
            string b = words[^1] + string.Concat(words.Take(words.Count - 1).Select(w => w[0]));
            if (b.Length > 26)
            {
                b = b[..26]; // chừa chỗ cho số thứ tự (tối đa 30 ký tự)
            }
            return b.Length >= 3 ? b : (b + "nv").PadRight(3, '0');
        }

        /// <summary>Gợi ý: gốc, trùng / dành riêng → gốc + số nhỏ nhất còn trống. <paramref name="taken"/> so sánh chữ thường không dấu.</summary>
        public static string Suggest(string? fullName, Func<string, bool> taken)
        {
            string b = Base(fullName);
            if (b.Length == 0)
            {
                return string.Empty;
            }
            string u = b;
            for (int i = 1; taken(u) || Reserved.Contains(u); i++)
            {
                u = b + i.ToString(CultureInfo.InvariantCulture);
            }
            return u;
        }

        /// <summary>Kiểm định dạng / dành riêng (không kiểm trùng). null = hợp lệ.</summary>
        public static string? FormatError(string? userName)
        {
            string u = (userName ?? string.Empty).Trim();
            if (u.Length == 0)
            {
                return "Nhập tên đăng nhập";
            }
            if (!FormatRx().IsMatch(u))
            {
                return "Tên đăng nhập chỉ gồm chữ thường không dấu, số, dấu . _ - ; dài 3–30 ký tự";
            }
            return Reserved.Contains(u) ? "Tên dành riêng cho hệ thống – chọn tên khác" : null;
        }

        /// <summary>Khóa so trùng: chữ thường, bỏ dấu (tài khoản cũ có thể còn chữ hoa / dấu).</summary>
        public static string Key(string? userName) => Plain(userName).Trim();
    }
}
