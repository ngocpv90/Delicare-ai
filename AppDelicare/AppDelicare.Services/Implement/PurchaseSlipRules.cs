#nullable enable
using System.Globalization;
using System.Text.RegularExpressions;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// PM-1 (D-180, anh chốt 2026-12-10) – phiếu mua; GAP-COL-1 (anh duyệt 12/12/2026) chuyển các thẻ ghi chú sang cột thật:
    /// <list type="bullet">
    /// <item><b>Phiếu mua</b> = <c>PurchaseRequest.RequestKind = SLIP</c>, số PM-YYMMDD-NNNN; mỗi dòng có <c>SupplierId</c> + <c>UnitPrice</c>
    ///   (đơn giá bảng giá quy về đơn vị dòng lúc lập) → nhóm NCC × ngày giao (<c>RequiredDate</c> của dòng) tính lại được.</item>
    /// <item><b>Dòng giảm</b> = <c>LineKind = DECREASE</c>, <c>Quantity</c> luôn dương; API vẫn trả số âm cho dòng giảm (<see cref="Signed"/>).</item>
    /// <item><b>Quyết định nhóm</b>: <c>DecisionStatus</c> / <c>DecidedBy</c> / <c>DecidedDate</c> trên dòng; lý do từ chối ghi Note phiếu.</item>
    /// <item><b>Yêu cầu mua</b> (D-180 i) = PurchaseRequest Nháp <c>RequestKind = REQUEST</c>; dòng đã đưa vào phiếu có <c>SlipRequestId</c>.</item>
    /// <item>Đơn mua đã gửi bị giảm theo phiếu → <c>PurchaseOrder.DecreasePending</c> (tab Gửi NCC "Báo giảm"); ghi đã gửi xóa cờ.</item>
    /// </list>
    /// Các hằng thẻ dưới đây chỉ còn để đọc / làm sạch dữ liệu cũ (<see cref="Clean"/>); không ghi thẻ mới.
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
        /// <summary>Màn "Mua hàng" (MH-1.6, D-217 c: tab Tất cả · Chờ duyệt · Cần gửi NCC · NCC trễ hẹn; chi tiết phiếu = gửi / xác nhận / hẹn lại / đóng đơn).</summary>
        public const string ScreenId = "scm-purchase";
        /// <summary>MH-1.6 (D-217 b): "Xem kế hoạch mua" – tab Nguyên liệu của Đơn hàng theo ngày (một ngày giao). FE chuyển về Mua hàng khi người mở không có quyền màn đó.</summary>
        public static string NeedDayLink(DateTime day) => $"#/crm-order?date={day:yyyy-MM-dd}&tab=nl";
        /// <summary>MH-1.6 (D-217 b): tab Nguyên liệu của Đăng ký suất tuần (chi tiết tuần bắt đầu thứ Hai <paramref name="monday"/>; null = tuần sau).</summary>
        public static string NeedWeekLink(DateTime? monday = null) => monday is { } m ? $"#/crm-order-week?week={m:yyyy-MM-dd}&tab=nl" : "#/crm-order-week?tab=nl";

        public const string Pending = "PENDING";
        public const string Approved = "APPROVED";
        public const string Partial = "PARTIAL";
        public const string Rejected = "REJECTED";

        [GeneratedRegex(@"[ \t]*\[(?:NCC:[0-9a-fA-F-]{36}|GIA:-?[0-9.]+|DUYET|TU_CHOI|PHIEU_MUA|BAO_GIAM|LEN_PHIEU:[^\]]*)\]")]
        private static partial Regex TagStripRx();

        /// <summary>GAP-COL-1: phiếu mua = <c>RequestKind = SLIP</c> (thay thẻ <see cref="Marker"/> đầu Note).</summary>
        public static bool IsSlip(PurchaseRequest? pr) => pr?.RequestKind == PurchaseRequestKind.Slip;

        public static Guid? SupplierOf(PurchaseRequestLine l) => l.SupplierId;

        public static decimal? PriceOf(PurchaseRequestLine l) => l.UnitPrice;

        public static bool IsDecrease(PurchaseRequestLine l) => l.LineKind == PurchaseLineKind.Decrease;

        /// <summary>Số lượng có dấu (dòng giảm âm) – để cộng tổng tiền / số đặt của phiếu.</summary>
        public static decimal Signed(PurchaseRequestLine l) => IsDecrease(l) ? -l.Quantity : l.Quantity;

        /// <summary>PENDING / APPROVED / REJECTED của một dòng phiếu (cột DecisionStatus).</summary>
        public static string DecisionOf(PurchaseRequestLine l) => l.DecisionStatus ?? Pending;

        /// <summary>Ghi quyết định lên dòng phiếu (người / giờ quyết định).</summary>
        public static void Decide(PurchaseRequestLine l, string decision, Guid? by, DateTime at)
        {
            l.DecisionStatus = decision;
            l.DecidedBy = by;
            l.DecidedDate = at;
        }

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
        public static string StatusOf(string? prStatus, IEnumerable<PurchaseRequestLine> lines)
        {
            if (prStatus == PurchaseRequestStatus.PendingApproval)
            {
                return Pending;
            }
            var ds = lines.Select(DecisionOf).ToList();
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
        public static string SourceName(string? requestKind, string? requestNote)
        {
            string n = requestNote ?? string.Empty;
            return requestKind == PurchaseRequestKind.PlanAuto ? "Kế hoạch mua"
                : requestKind == PurchaseRequestKind.Packaging ? "Bao bì thiếu"
                : n.Contains("bao bì", StringComparison.OrdinalIgnoreCase) ? "Bao bì thiếu"
                : n.Contains("thay thế", StringComparison.OrdinalIgnoreCase) ? "Thay thế nguyên liệu"
                : n.Contains("tồn tối thiểu", StringComparison.OrdinalIgnoreCase) ? "Dưới ngưỡng an toàn"
                : n.Contains("nhu cầu", StringComparison.OrdinalIgnoreCase) || n.StartsWith("Kế hoạch mua theo ngày", StringComparison.Ordinal) ? "Kế hoạch nguyên liệu"
                : "Yêu cầu lập tay";
        }
    }
}
