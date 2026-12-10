#nullable enable
using System.Globalization;
using System.Text.RegularExpressions;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// PM-1 (D-180, anh chốt 2026-12-10) – quy ước phiếu mua trên bảng sẵn có (không thêm cột – D-180 k):
    /// <list type="bullet">
    /// <item><b>Phiếu mua</b> = <c>PurchaseRequest</c> có <see cref="Marker"/> đầu Note, số PM-YYMMDD-NNNN; mỗi dòng ghi NCC <c>[NCC:&lt;Id&gt;]</c> + đơn giá <c>[GIA:&lt;số&gt;]</c>
    ///   (đơn giá bảng giá quy về đơn vị dòng lúc lập) → nhóm NCC × ngày giao (<c>RequiredDate</c> của dòng) tính lại được.</item>
    /// <item><b>Dòng giảm</b> = số âm (không có CHECK trên PurchaseRequestLine.Quantity); mọi chỗ tính "đề nghị mở" chỉ cộng dòng &gt; 0.</item>
    /// <item><b>Quyết định nhóm</b>: thẻ <see cref="ApprovedTag"/> / <see cref="RejectedTag"/> trên dòng; lý do từ chối ghi Note phiếu.</item>
    /// <item><b>Yêu cầu mua</b> (D-180 i) = PurchaseRequest Nháp không có Marker; dòng đã đưa vào phiếu ghi <c>[LEN_PHIEU:PM-…]</c>.</item>
    /// <item>Đơn mua đã gửi bị giảm theo phiếu → thẻ <see cref="DecreaseTag"/> trên Note đơn (tab Gửi NCC "Báo giảm"); ghi đã gửi gỡ thẻ.</item>
    /// </list>
    /// PROPOSED – BA/PO CONFIRM (GAP-PM-01: thẻ ghi chú thay cột NCC / đơn giá / quyết định trên dòng phiếu).
    /// </summary>
    public static partial class PurchaseSlipRules
    {
        public const string Marker = "[PHIEU_MUA]";
        public const string ApprovedTag = "[DUYET]";
        public const string RejectedTag = "[TU_CHOI]";
        public const string ConsumedPrefix = "[LEN_PHIEU:";
        public const string DecreaseTag = "[BAO_GIAM]";

        /// <summary>Mục quyền duyệt "Phê duyệt › Phiếu mua" (ObjectMenu.MetaLink = <c>#/wf-inbox?type=scm-pm</c>).</summary>
        public const string ApprovalScreenId = "scm-pm";
        /// <summary>Màn "Mua hàng" (3 tab: Kế hoạch mua tuần · Phiếu mua · Gửi NCC).</summary>
        public const string ScreenId = "scm-purchase";

        public const string Pending = "PENDING";
        public const string Approved = "APPROVED";
        public const string Partial = "PARTIAL";
        public const string Rejected = "REJECTED";

        [GeneratedRegex(@"\[NCC:([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\]")]
        private static partial Regex SupplierRx();

        [GeneratedRegex(@"\[GIA:(-?[0-9]+(?:\.[0-9]+)?)\]")]
        private static partial Regex PriceRx();

        [GeneratedRegex(@"[ \t]*\[(?:NCC:[0-9a-fA-F-]{36}|GIA:-?[0-9.]+|DUYET|TU_CHOI|PHIEU_MUA|BAO_GIAM|LEN_PHIEU:[^\]]*)\]")]
        private static partial Regex TagStripRx();

        public static bool IsSlip(PurchaseRequest? pr) => pr?.Note?.StartsWith(Marker, StringComparison.Ordinal) == true;

        public static bool IsSlipNote(string? note) => note?.StartsWith(Marker, StringComparison.Ordinal) == true;

        public static string LineNote(Guid supplierId, decimal unitPrice, string? text)
            => $"[NCC:{supplierId}] [GIA:{Math.Round(unitPrice, 4).ToString("0.####", CultureInfo.InvariantCulture)}]" + (string.IsNullOrWhiteSpace(text) ? string.Empty : " " + text.Trim());

        public static Guid? SupplierOf(string? lineNote)
        {
            var m = lineNote == null ? null : SupplierRx().Match(lineNote);
            return m is { Success: true } ? Guid.Parse(m.Groups[1].Value) : null;
        }

        public static decimal? PriceOf(string? lineNote)
        {
            var m = lineNote == null ? null : PriceRx().Match(lineNote);
            return m is { Success: true } && decimal.TryParse(m.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : null;
        }

        /// <summary>PENDING / APPROVED / REJECTED của một dòng phiếu.</summary>
        public static string DecisionOf(string? lineNote)
            => lineNote?.Contains(RejectedTag, StringComparison.Ordinal) == true ? Rejected
                : lineNote?.Contains(ApprovedTag, StringComparison.Ordinal) == true ? Approved : Pending;

        public static string WithTag(string? note, string tag)
            => string.IsNullOrWhiteSpace(note) ? tag : note.Contains(tag, StringComparison.Ordinal) ? note : $"{note.TrimEnd()} {tag}";

        /// <summary>Ghi chú để hiển thị (bỏ thẻ máy).</summary>
        public static string? Clean(string? note)
        {
            if (string.IsNullOrEmpty(note))
            {
                return note;
            }
            string s = TagStripRx().Replace(note, string.Empty).Trim().TrimStart('–', '-', ' ');
            return s.Length == 0 ? null : s;
        }

        [GeneratedRegex(@"\[LEN_PHIEU:([^\]]+)\]")]
        private static partial Regex ConsumedRx();

        /// <summary>Số phiếu mua (PM-…) đã nhận các dòng yêu cầu mua này (thẻ [LEN_PHIEU:PM-…]).</summary>
        public static List<string> ConsumedSlipNumbers(IEnumerable<string?> lineNotes)
            => [.. lineNotes.Where(n => n != null).SelectMany(n => ConsumedRx().Matches(n!).Select(m => m.Groups[1].Value.Trim())).Distinct()];

        public static string Key(Guid supplierId, DateTime day) => $"{supplierId:N}|{day:yyyy-MM-dd}";

        public static (Guid SupplierId, DateTime Day)? ParseKey(string? key)
        {
            var parts = (key ?? string.Empty).Split('|');
            return parts.Length == 2 && Guid.TryParse(parts[0], out var s) && DateTime.TryParseExact(parts[1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? (s, d.Date) : null;
        }

        /// <summary>Hạn gửi NCC của hàng giao ngày <paramref name="day"/> = giờ chốt ngày hôm trước (D-180 b – một hạn duy nhất 20:00).</summary>
        public static DateTime DeadlineOf(DateTime day, TimeSpan cutoff) => day.Date.AddDays(-1) + cutoff;

        /// <summary>Trạng thái hiển thị của phiếu (PARTIAL là nhãn tính – cột Status giữ giá trị STATUS_CATALOG).</summary>
        public static string StatusOf(string? prStatus, IEnumerable<string?> lineNotes)
        {
            if (prStatus == PurchaseRequestStatus.PendingApproval)
            {
                return Pending;
            }
            var ds = lineNotes.Select(DecisionOf).ToList();
            if (prStatus == PurchaseRequestStatus.Rejected || prStatus == PurchaseRequestStatus.Cancelled || (ds.Count > 0 && ds.All(d => d == Rejected)))
            {
                return Rejected;
            }
            return ds.Any(d => d == Rejected) ? Partial : Approved;
        }

        public static string StatusName(string code) => code switch
        {
            Pending => "Chờ duyệt",
            Approved => "Đã duyệt",
            Partial => "Duyệt một phần",
            Rejected => "Từ chối",
            _ => code,
        };

        /// <summary>Nguồn của yêu cầu mua (đề nghị Nháp) – đọc từ ghi chú sẵn có (D-180 i).</summary>
        public static string SourceName(string? requestNote)
        {
            string n = requestNote ?? string.Empty;
            return n.StartsWith(PurchasePlan.PurchasePlanRules.Marker, StringComparison.Ordinal) ? "Kế hoạch mua"
                : n.Contains("bao bì", StringComparison.OrdinalIgnoreCase) ? "Bao bì thiếu"
                : n.Contains("thay thế", StringComparison.OrdinalIgnoreCase) ? "Thay thế nguyên liệu"
                : n.Contains("tồn tối thiểu", StringComparison.OrdinalIgnoreCase) ? "Dưới tồn tối thiểu"
                : n.Contains("nhu cầu", StringComparison.OrdinalIgnoreCase) || n.StartsWith("Kế hoạch mua theo ngày", StringComparison.Ordinal) ? "Kế hoạch nguyên liệu"
                : "Yêu cầu lập tay";
        }
    }
}
