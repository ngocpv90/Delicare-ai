using AppDelicare.Data.Connection;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCM4-E08-1 (UAT-FULL-4): cảnh báo dòng mua bất thường – dùng chung cho trang Lập phiếu (<c>PurchasePlan/GetSlipDraft</c>), lúc lập (<c>CreateSlip</c>),
    /// chi tiết phiếu / hộp duyệt Phiếu mua (<c>GetSlip</c>) và tóm tắt duyệt chung (<c>ApprovalSummaries</c>). Chỉ cảnh báo, không chặn. PROPOSED – BA/PO CONFIRM.
    /// MUA-01.2: dòng có định lượng công thức khác thường hoặc tiền ≥ <c>PurchaseLineAmountMultiple</c> lần → DUYỆT bắt buộc lý do (<see cref="ReasonLine"/>).
    /// <list type="number">
    /// <item>Mốc = đơn mua Đã duyệt trở đi (không Nháp / Chờ duyệt / Hủy) trong <c>PurchaseLineCheckLookbackDays</c> ngày, cùng nguyên liệu × đơn vị dòng (không quy đổi).</item>
    /// <item>Đơn giá lệch giá bình quân ≥ <c>PurchaseLinePriceDeviationPct</c> % (tăng hoặc giảm) → nghi giá theo đơn vị khác (kg / hộp).</item>
    /// <item>Tiền dòng ≥ <c>PurchaseLineAmountMultiple</c> × tiền dòng bình quân; hoặc ≥ <c>PurchaseLineAmountWarnMax</c> đ (kể cả chưa có lịch sử).</item>
    /// </list>
    /// </summary>
    public static class PurchaseLineCheck
    {
        /// <summary>Mốc của một nguyên liệu × đơn vị: giá bình quân, giá lần gần nhất, tiền dòng bình quân, số lần mua.</summary>
        public sealed record Ref(decimal AvgPrice, decimal LastPrice, decimal AvgAmount, int Count);

        private static readonly string[] Counted = [PurchaseOrderStatus.Approved, PurchaseOrderStatus.Sent, PurchaseOrderStatus.PartiallyReceived, PurchaseOrderStatus.Received, PurchaseOrderStatus.Closed];

        /// <summary>Mốc lịch sử theo (nguyên liệu, đơn vị); bỏ đơn mua thuộc phiếu <paramref name="excludeSlipId"/> (phiếu đang xem không tự làm mốc cho mình).</summary>
        public static async Task<Dictionary<(Guid IngredientId, Guid UnitId), Ref>> HistoryAsync(DatabaseContext db, BusinessRulesOptions rules, IEnumerable<Guid> ingredientIds, DateTime today, Guid? excludeSlipId = null)
        {
            var ids = ingredientIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return [];
            }
            DateTime since = today.Date.AddDays(-Math.Max(1, rules.PurchaseLineCheckLookbackDays));
            var rows = await (from l in db.PurchaseOrderLine.AsNoTracking()
                              join o in db.PurchaseOrder.AsNoTracking() on l.PurchaseOrderId equals o.Id
                              where !l.IsDeleted && !o.IsDeleted && ids.Contains(l.IngredientId) && Counted.Contains(o.Status) && o.OrderDate >= since && l.Quantity > 0 && l.UnitPrice > 0
                                    && (excludeSlipId == null || ((l.PurchaseRequestId == null || l.PurchaseRequestId != excludeSlipId) && (o.PurchaseRequestId == null || o.PurchaseRequestId != excludeSlipId)))
                              select new { l.IngredientId, l.UnitId, l.UomId, l.UnitPrice, l.Quantity, l.LineAmount, o.OrderDate, l.CreatedDate }).ToListAsync();
            return rows.GroupBy(r => (r.IngredientId, Unit: r.UnitId != Guid.Empty ? r.UnitId : r.UomId))
                .ToDictionary(g => g.Key, g => new Ref(
                    Math.Round(g.Average(r => r.UnitPrice), 2),
                    g.OrderByDescending(r => r.OrderDate).ThenByDescending(r => r.CreatedDate).First().UnitPrice,
                    Math.Round(g.Average(r => r.LineAmount > 0 ? r.LineAmount : r.Quantity * r.UnitPrice), 0),
                    g.Count()));
        }

        private const string CheckHint = "kiểm tra định lượng công thức, đơn vị và giá";

        // ---- MUA-01.1: cảnh báo định lượng đi theo dòng phiếu (PurchaseRequestLine.Note – không thêm cột), chụp lúc lập phiếu: bếp sửa công thức sau đó thì số trên phiếu vẫn sai.
        private const string PortionMark = " ⚠ Định lượng: ";

        /// <summary>Ghi cảnh báo định lượng vào cuối ghi chú dòng phiếu.</summary>
        public static string? WithPortion(string? note, string? portion) => string.IsNullOrWhiteSpace(portion) ? note : note + PortionMark + portion.Trim();

        /// <summary>Đọc cảnh báo định lượng từ ghi chú dòng phiếu (null = không có / phiếu lập trước MUA-01).</summary>
        public static string? PortionOf(string? note)
        {
            int i = note?.IndexOf(PortionMark, StringComparison.Ordinal) ?? -1;
            return i < 0 ? null : note![(i + PortionMark.Length)..];
        }

        /// <summary>Ghi chú dòng phiếu bỏ phần cảnh báo định lượng.</summary>
        public static string? WithoutPortion(string? note)
        {
            int i = note?.IndexOf(PortionMark, StringComparison.Ordinal) ?? -1;
            return i < 0 ? note : note![..i];
        }

        private static bool IsMultiple(decimal amount, Ref? r, BusinessRulesOptions rules)
            => r != null && r.AvgAmount > 0 && rules.PurchaseLineAmountMultiple > 0 && amount >= r.AvgAmount * rules.PurchaseLineAmountMultiple;

        /// <summary>MUA-01.2: dòng khiến duyệt phải ghi lý do (định lượng công thức khác thường, hoặc tiền ≥ N lần bình quân); dòng thường / dòng giảm → null.</summary>
        public static string? ReasonLine(string? ingredientName, DateTime day, decimal quantity, decimal? unitPrice, string? unitName, Ref? r, BusinessRulesOptions rules, string? portion)
        {
            bool multiple = unitPrice is > 0 && IsMultiple(Math.Round(quantity * unitPrice.Value, 0, MidpointRounding.AwayFromZero), r, rules);
            return quantity <= 0 || (!multiple && string.IsNullOrWhiteSpace(portion)) ? null : Warning(ingredientName, day, quantity, unitPrice, unitName, r, rules, portion);
        }

        /// <summary>Lý do cảnh báo của một dòng (rỗng = bình thường). Dòng giảm / số ≤ 0 / chưa có giá không kiểm.</summary>
        public static List<string> Reasons(decimal quantity, decimal? unitPrice, string? unitName, Ref? r, BusinessRulesOptions rules)
        {
            var list = new List<string>();
            if (quantity <= 0 || unitPrice is not > 0)
            {
                return list;
            }
            decimal price = unitPrice.Value, amount = Math.Round(quantity * price, 0, MidpointRounding.AwayFromZero);
            string per = string.IsNullOrWhiteSpace(unitName) ? string.Empty : "/" + unitName;
            if (r != null && r.AvgPrice > 0 && rules.PurchaseLinePriceDeviationPct > 0)
            {
                decimal pct = Math.Round((price - r.AvgPrice) / r.AvgPrice * 100m, 1);
                if (Math.Abs(pct) >= rules.PurchaseLinePriceDeviationPct)
                {
                    list.Add($"đơn giá {PurchasingRules.Money(price)} đ{per} {(pct > 0 ? "cao hơn" : "thấp hơn")} giá bình quân {PurchasingRules.Money(r.AvgPrice)} đ{per} "
                        + $"{PurchasingRules.Qty(Math.Abs(pct))} % – kiểm tra đơn vị tính của giá NCC");
                }
            }
            bool big = false;
            if (r != null && IsMultiple(amount, r, rules))
            {
                big = true;
                list.Add($"tiền dòng {PurchasingRules.Money(amount)} đ gấp {PurchasingRules.Qty(Math.Round(amount / r.AvgAmount, 1))} lần bình quân {PurchasingRules.Money(r.AvgAmount)} đ của {r.Count} lần mua trước – {CheckHint}");
            }
            if (!big && rules.PurchaseLineAmountWarnMax > 0 && amount >= rules.PurchaseLineAmountWarnMax)
            {
                list.Add($"tiền dòng {PurchasingRules.Money(amount)} đ ≥ ngưỡng cảnh báo {PurchasingRules.Money(rules.PurchaseLineAmountWarnMax)} đ – {CheckHint}");
            }
            return list;
        }

        /// <summary>Câu cảnh báo đầy đủ cho một dòng ("Nem rán giao 20/12: …"), null khi bình thường.</summary>
        public static string? Warning(string? ingredientName, DateTime? day, decimal quantity, decimal? unitPrice, string? unitName, Ref? r, BusinessRulesOptions rules, string? portion = null)
        {
            var reasons = Reasons(quantity, unitPrice, unitName, r, rules);
            if (quantity > 0 && !string.IsNullOrWhiteSpace(portion))
            {
                reasons.Insert(0, portion);
            }
            if (reasons.Count == 0)
            {
                return null;
            }
            string head = (ingredientName ?? "Nguyên liệu") + (day is { } d ? " giao " + d.ToString("dd/MM") : string.Empty) + $" ({PurchasingRules.Qty(quantity)} {unitName})".Replace(" )", ")");
            return head + ": " + string.Join("; ", reasons);
        }
    }
}
