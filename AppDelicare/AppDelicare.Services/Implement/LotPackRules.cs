#nullable enable
using System.Globalization;
using System.Text.RegularExpressions;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// LOTX-1 (D-197): luật dùng chung của xuất kho theo lô thực lấy + tem bao dở.
    /// – Nhóm hàng (D-197 c, e): <b>tươi</b> = bảo quản mát / đông (<c>Ingredient.StorageType</c> CHILLED / FROZEN) hoặc mã đã sơ chế
    ///   (<c>Ingredient.ProcessState</c> PREPPED); <b>khô</b> = còn lại (DRY, chưa sơ chế).
    /// – Số / kiện của lô: GAP-LOTX-1 (PROPOSED – BA/PO CONFIRM) – chưa có cột; tạm ghi thẻ <c>[KIEN:x]</c> trong <c>MaterialLot.Note</c> (cột sẵn có)
    ///   ở lần in tem đầu có nhiều tem (x = số nhận ÷ số tem). Hiển thị ghi chú phải bỏ thẻ (<see cref="CleanNote"/>).
    /// – "Đã mở kiện" (D-197 f): không lưu riêng – lô có tồn không chia hết số / kiện = có bao dở.
    /// </summary>
    public static class LotPackRules
    {
        public const string PackTagPrefix = "[KIEN:";
        private static readonly Regex PackTag = new(@"\[KIEN:([0-9]+(?:\.[0-9]+)?)\]", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>Hàng tươi / sơ chế / mát / đông (bắt quét, ngưỡng lệch FEFO ngắn).</summary>
        public static bool IsFresh(string? storageType, string? processState)
        {
            string st = (storageType ?? string.Empty).Trim().ToUpperInvariant();
            string ps = (processState ?? string.Empty).Trim().ToUpperInvariant();
            return st is "CHILLED" or "FROZEN" or "COLD" or "COOL" or "DONG" or "MAT" || ps == "PREPPED";
        }

        /// <summary>Lô quét có hạn muộn hơn lô cũ nhất còn khả dụng <paramref name="daysLater"/> ngày → có cần hỏi lý do lệch FEFO không.</summary>
        public static bool NeedReason(int daysLater, bool fresh, int toleranceDry, int toleranceFresh)
            => fresh ? daysLater >= Math.Max(toleranceFresh, 0) && daysLater > 0 : daysLater > Math.Max(toleranceDry, 0);

        /// <summary>Số / kiện ghi trong ghi chú lô (thẻ <c>[KIEN:x]</c>), không có → null.</summary>
        public static decimal? PackSize(string? note)
        {
            if (string.IsNullOrEmpty(note))
            {
                return null;
            }
            var m = PackTag.Match(note);
            return m.Success && decimal.TryParse(m.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) && v > 0 ? v : null;
        }

        /// <summary>Ghi chú lô kèm thẻ số / kiện (thay thẻ cũ nếu có).</summary>
        public static string WithPackSize(string? note, decimal size)
        {
            string tag = PackTagPrefix + Math.Round(size, 3).ToString("0.###", CultureInfo.InvariantCulture) + "]";
            string rest = CleanNote(note) ?? string.Empty;
            string text = rest.Length == 0 ? tag : tag + " " + rest;
            return text.Length > 1000 ? text[..1000] : text;
        }

        /// <summary>Ghi chú lô bỏ thẻ kỹ thuật (hiển thị).</summary>
        public static string? CleanNote(string? note)
        {
            if (string.IsNullOrEmpty(note))
            {
                return note;
            }
            string t = PackTag.Replace(note, string.Empty).Trim();
            return t.Length == 0 ? null : t;
        }

        /// <summary>Lô có kiện đã mở: tồn &gt; 0 và không chia hết số / kiện (sai số 0,001).</summary>
        public static bool HasOpenPack(decimal onHand, decimal? packSize)
        {
            if (packSize is not { } p || p <= 0 || onHand <= 0)
            {
                return false;
            }
            decimal rest = onHand % p;
            return rest > 0.001m && p - rest > 0.001m;
        }

        /// <summary>Xuất <paramref name="taken"/> từ lô có tồn trước <paramref name="onHandBefore"/> → sau xuất còn kiện dở (gợi ý In tem bao dở).</summary>
        public static bool LeavesOpenPack(decimal onHandBefore, decimal taken, decimal? packSize)
            => HasOpenPack(onHandBefore - taken, packSize);
    }
}
