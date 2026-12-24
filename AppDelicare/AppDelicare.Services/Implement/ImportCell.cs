#nullable enable
using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// NAP-1.1 (D-222): đọc ô Excel dùng chung cho mọi chỗ nhập. Ô số đọc đúng giá trị; số gõ dạng chữ mà dấu phân cách hiểu được hai cách
    /// ("125.000" = 125 nghìn hay 125?) → không đọc (báo người dùng gõ lại dạng số). Phần trăm ghi 15 = 15 %, 0,5 = 0,5 %.
    /// </summary>
    public static partial class ImportCell
    {
        public static string Text(IXLCell cell) => Text(cell.Value, cell);

        public static string Text(XLCellValue v, IXLCell cell)
        {
            if (v.IsBlank || v.IsError) return string.Empty;
            if (v.IsNumber)
            {
                if (IsPercentFormat(cell)) return Number(Dec(v.GetNumber()) * 100m) + "%";
                return Number(Dec(v.GetNumber()));
            }
            if (v.IsDateTime) return v.GetDateTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            if (v.IsTimeSpan) return v.GetTimeSpan().ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            if (v.IsBoolean) return v.GetBoolean() ? "true" : "false";
            return v.GetText();
        }

        public static decimal Dec(double d) => Math.Abs(d) < 7.9e27 ? (decimal)d : 0m;

        public static bool IsPercentFormat(IXLCell cell)
            => cell.Style.NumberFormat.Format is { Length: > 0 } f ? f.Contains('%') : cell.Style.NumberFormat.NumberFormatId is 9 or 10;

        /// <summary>Số của ô số → chữ; đúng 3 số lẻ thì thêm số 0 để <see cref="TryDecimal"/> không coi là mơ hồ (12.345 → "12.3450").</summary>
        private static string Number(decimal d)
        {
            string s = d.ToString(CultureInfo.InvariantCulture);
            if (s.Contains('.')) s = s.TrimEnd('0').TrimEnd('.');
            return Ambiguous().IsMatch(s) ? s + "0" : s;
        }

        /// <summary>Số gõ dạng chữ có dấu phân cách hiểu được hai cách, hoặc phân cách hàng nghìn.</summary>
        public static bool IsAmbiguous(string? raw)
        {
            string s = (raw ?? string.Empty).Trim();
            return Ambiguous().IsMatch(s) || SpaceGroup().IsMatch(s);
        }

        /// <summary>Trống → true, null. Mơ hồ hoặc không phải số → false.</summary>
        public static bool TryDecimal(string? raw, out decimal? value)
        {
            value = null;
            if (string.IsNullOrWhiteSpace(raw)) return true;
            string s = raw.Trim();
            if (IsAmbiguous(s)) return false;
            int dot = s.LastIndexOf('.'), comma = s.LastIndexOf(',');
            if (dot >= 0 && comma >= 0)
            {
                // Có cả hai dấu: dấu đứng sau là dấu lẻ, dấu trước phải tách đúng nhóm 3 số.
                (char group, char dec) = dot > comma ? (',', '.') : ('.', ',');
                string whole = s[..Math.Max(dot, comma)], frac = s[(Math.Max(dot, comma) + 1)..];
                if (whole.Contains(dec) || !Grouped().IsMatch(whole.Replace(group, '.'))) return false;
                s = whole.Replace(group.ToString(), string.Empty) + "." + frac;
            }
            else s = s.Replace(',', '.');
            if (!decimal.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var d)) return false;
            value = d;
            return true;
        }

        /// <summary>Phần trăm: ghi sao đọc vậy (15 = 15 %, 0,5 = 0,5 %, "15%" = 15 %). Ô Excel định dạng % đã được <see cref="Text(IXLCell)"/> đổi về số phần trăm.</summary>
        public static bool TryPercent(string? raw, out decimal? value) => TryDecimal(raw?.Replace("%", string.Empty), out value);

        [GeneratedRegex(@"^[+-]?[1-9]\d{0,2}([.,]\d{3})+$")]
        private static partial Regex Ambiguous();
        [GeneratedRegex(@"\d\s+\d")]
        private static partial Regex SpaceGroup();
        [GeneratedRegex(@"^[+-]?\d{1,3}(\.\d{3})+$")]
        private static partial Regex Grouped();
    }
}
