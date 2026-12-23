using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// UI-6.18 C (D-99): quy tắc gợi ý nhà cung cấp – MỘT hàm dùng chung cho form đề nghị mua, tự lập PO khi duyệt, màn Chọn nhà cung cấp (tính khi gọi, không lưu – GAP-MRP-02).
    /// 1. Đủ điều kiện: NCC đang hoạt động; giá Active phủ ngày cần, &gt; 0; giao kịp (LeadTimeDays ≤ số ngày tới ngày cần); không có sự cố nặng đang mở; quy đổi được đơn vị.
    /// 2. MH-1.3 (D-217 f – thay thứ tự D-99 d / D-166), trong các NCC đạt chuẩn (đúng hẹn ≥ SupplierOnTimeMinPct, chưa có lịch sử = đạt, không sự cố mở):
    ///    ① chỉ 1 NCC → điền; ② ngày giao đó đã có đơn (chờ duyệt / đã duyệt / đã gửi / đang nhận) cùng mặt hàng → theo NCC đang giao;
    ///    ③ đã khai tỷ lệ chia (AllocationPct) → chia như cũ; ④ có NCC chính (IsPreferred) → điền (tăng giá ≥ ApprovalFlagPricePct vẫn điền, kèm cảnh báo);
    ///    ⑤ còn lại chọn NGẪU NHIÊN 1 NCC ("Hệ thống tự đề xuất" + chênh giá so NCC rẻ nhất) – băm ổn định (hạt giống, nguyên liệu, ngày):
    ///    cùng hạt giống = cùng NCC (tải lại / sửa số không đổi), mỗi lần mở phiếu một hạt giống mới.
    /// 3. Dưới MinimumOrderQuantity → làm tròn lên. Không NCC nào đủ điều kiện → "Cần chọn NCC" kèm lý do.
    /// </summary>
    public static class SupplierPick
    {
        public sealed record Need(Guid Key, Guid IngredientId, decimal Quantity, Guid UnitId, DateTime NeedDate);

        private static readonly string[] HeavySeverity = ["High", "HIGH", "Critical", "CRITICAL", "Nặng"];
        private static readonly string[] OpenIssue = ["Open", "OPEN", "InProgress", "IN_PROGRESS"];

        public static async Task<Dictionary<Guid, SupplierPickLineModel>> SuggestAsync(DatabaseContext db, IUomConversionService uom, BusinessRulesOptions rules, DateTime today, IReadOnlyCollection<Need> needs,
            decimal splitMaxCorrectionPct = 15m, int pickSeed = 0)
        {
            var result = new Dictionary<Guid, SupplierPickLineModel>();
            if (needs.Count == 0)
            {
                return result;
            }
            var ingIds = needs.Select(n => n.IngredientId).Distinct().ToList();
            var prices = await db.SupplierMaterial.AsNoTracking().Where(m => !m.IsDeleted && ingIds.Contains(m.IngredientId)).ToListAsync();
            var supIds = prices.Select(p => p.SupplierId).Distinct().ToList();
            var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id) && !s.IsDeleted).ToDictionaryAsync(s => s.Id);
            DateTime since = today.AddDays(-Math.Max(1, rules.SupplierOnTimeLookbackDays));
            var issues = await db.SupplierIssue.AsNoTracking().Where(i => !i.IsDeleted && supIds.Contains(i.SupplierId)).Select(i => new { i.SupplierId, i.Severity, i.IssueStatus, i.CreatedDate }).ToListAsync();
            var onTime = await SupplierMaterialService.OnTimeAsync(db, supIds, today, rules.SupplierOnTimeLookbackDays);
            var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
            var unitNames = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Symbol ?? u.Code ?? u.Name ?? string.Empty);
            // UI-6.51 (D-137 g): chia NCC – chỉ khi nguyên liệu có NCC khai tỷ lệ; lũy kế tháng theo số lượng PO không hủy.
            var splitIngs = prices.Where(p => p.AllocationPct > 0).Select(p => p.IngredientId).Distinct().ToList();
            var monthQty = splitIngs.Count == 0 ? [] : await PurchasePlan.SupplierSplit.MonthQuantitiesAsync(db, splitIngs, today);
            // UI-6.54 (D-149 g): phần chia người mua sửa "Chỉ lần này" – đọc 1 lần cho mọi dòng (kể cả nguyên liệu chưa khai tỷ lệ).
            var manuals = await PurchasePlan.SupplierSplit.ManualMapAsync(db, needs.Select(n => (n.NeedDate.Date, n.IngredientId)).ToList());
            var sameDay = await SameDayOrdersAsync(db, needs);
            foreach (var n in needs)
            {
                var line = new SupplierPickLineModel { Key = n.Key, IngredientId = n.IngredientId, IngredientName = ings.GetValueOrDefault(n.IngredientId)?.Name, Quantity = n.Quantity, UnitId = n.UnitId,
                    UnitName = unitNames.GetValueOrDefault(n.UnitId), NeedDate = n.NeedDate.Date };
                int daysLeft = (n.NeedDate.Date - today).Days;
                var cards = new List<SupplierPickCardModel>();
                var allocation = new Dictionary<Guid, (decimal Pct, decimal? MinQty)>();
                foreach (var g in prices.Where(p => p.IngredientId == n.IngredientId).GroupBy(p => p.SupplierId))
                {
                    var sup = sups.GetValueOrDefault(g.Key);
                    var cur = g.Where(p => p.Status is null or "Active" && (p.EffectiveFrom == null || p.EffectiveFrom.Value.Date <= n.NeedDate.Date) && (p.EffectiveTo == null || p.EffectiveTo.Value.Date >= n.NeedDate.Date))
                        .OrderByDescending(p => p.EffectiveFrom).FirstOrDefault();
                    var card = new SupplierPickCardModel { SupplierId = g.Key, SupplierName = sup?.Name ?? sup?.Code, OnTimePct = onTime.GetValueOrDefault(g.Key),
                        IssueCount90 = issues.Count(i => i.SupplierId == g.Key && i.CreatedDate >= since) };
                    string? reason = null;
                    if (sup == null || (sup.Status != null && sup.Status != "Active")) reason = "NCC ngừng hoạt động";
                    else if (cur == null) reason = "Hết hiệu lực giá";
                    else if (!(cur.UnitPrice > 0)) reason = "Chưa có đơn giá";
                    if (cur != null)
                    {
                        card.PriceId = cur.Id; card.IsPreferred = cur.IsPreferred; card.LeadTimeDays = cur.LeadTimeDays; card.UnitPrice = cur.UnitPrice;
                        card.PriceUnitName = cur.PurchaseUomId is { } pu ? unitNames.GetValueOrDefault(pu) : line.UnitName;
                        // Giá quy về đơn vị của dòng: 1 đơn vị dòng = f đơn vị giá.
                        decimal? f = cur.PurchaseUomId is { } pu2 && pu2 != n.UnitId ? await uom.ConvertAsync(1m, n.UnitId, pu2, n.NeedDate) : 1m;
                        decimal? moqAlloc = cur.MinimumOrderQuantity ?? cur.MinimumOrderQty;
                        card.AllocationPct = cur.AllocationPct is > 0 ? cur.AllocationPct : null;
                        card.MinQuantity = f is > 0 && moqAlloc is > 0 ? Math.Round(moqAlloc.Value / f.Value, 4) : null;
                        if (f is > 0 && cur.AllocationPct is { } ap && ap > 0)
                        {
                            allocation[g.Key] = (ap, card.MinQuantity);
                        }
                        if (f == null) reason ??= "Không quy đổi được đơn vị";
                        else if (cur.UnitPrice is { } up)
                        {
                            card.PricePerLineUnit = Math.Round(up * f.Value, 2);
                            decimal? moq = cur.MinimumOrderQuantity ?? cur.MinimumOrderQty;
                            decimal qtyInPriceUnit = n.Quantity * f.Value;
                            card.OrderQuantity = moq is > 0 && qtyInPriceUnit < moq.Value ? Math.Round(moq.Value / f.Value, 4) : n.Quantity;
                            if (card.OrderQuantity > n.Quantity)
                            {
                                card.Note = $"Cần {n.Quantity:0.###} – mua tối thiểu {card.OrderQuantity:0.###}";
                            }
                            card.Amount = Math.Round(card.OrderQuantity * card.PricePerLineUnit.Value, 0);
                            var prev = g.Where(p => p.Id != cur.Id && p.EffectiveFrom < cur.EffectiveFrom && p.UnitPrice > 0).OrderByDescending(p => p.EffectiveFrom).FirstOrDefault();
                            if (prev != null && prev.PurchaseUomId == cur.PurchaseUomId)
                            {
                                card.ChangePct = Math.Round((up - prev.UnitPrice!.Value) / prev.UnitPrice.Value * 100m, 1);
                            }
                        }
                        if (reason == null && cur.LeadTimeDays is { } lt && lt > daysLeft) reason = $"Không giao kịp (cần {lt} ngày)";
                    }
                    if (reason == null && issues.Any(i => i.SupplierId == g.Key && HeavySeverity.Contains(i.Severity) && OpenIssue.Contains(i.IssueStatus))) reason = "Có sự cố nặng đang mở";
                    card.Eligible = reason == null;
                    card.Reason = reason;
                    cards.Add(card);
                }
                bool Ok(SupplierPickCardModel c) => c.Eligible && (c.OnTimePct ?? 100m) >= rules.SupplierOnTimeMinPct && !issues.Any(i => i.SupplierId == c.SupplierId && OpenIssue.Contains(i.IssueStatus));
                var pool = cards.Where(Ok).OrderBy(c => c.SupplierId).ToList();
                var cheapest = pool.Where(c => c.PricePerLineUnit != null).MinBy(c => c.PricePerLineUnit);
                var pref = cards.FirstOrDefault(c => c.IsPreferred && c.Eligible);
                var delivering = sameDay.GetValueOrDefault((n.NeedDate.Date, n.IngredientId));
                var sameCard = delivering == null ? null : cards.FirstOrDefault(c => c.Eligible && delivering.Any(d => d.SupplierId == c.SupplierId));
                SupplierPickCardModel? pick;
                (string Code, string Text) basis;
                if (pool.Count == 1)
                {
                    pick = pool[0]; basis = (PickBasis.Only, "Chỉ có 1 NCC đủ điều kiện");
                }
                else if (sameCard != null)
                {
                    var no = delivering!.First(d => d.SupplierId == sameCard.SupplierId).OrderNo;
                    pick = sameCard; basis = (PickBasis.SameDay, $"Theo đơn đang giao ngày {n.NeedDate:dd/MM}" + (string.IsNullOrEmpty(no) ? string.Empty : $" ({no})"));
                }
                else if (pref != null)
                {
                    // ③ chia tỷ lệ (nếu có) xử lý ở dưới và thắng ④; không chia được thì còn NCC chính.
                    pick = pref; basis = (PickBasis.Preferred, "NCC chính");
                }
                else if (pool.Count > 0)
                {
                    pick = pool[Slot(pickSeed, n.IngredientId, n.NeedDate, pool.Count)];
                    basis = (PickBasis.Auto, "Hệ thống tự đề xuất");
                }
                else
                {
                    pick = null; basis = (string.Empty, string.Empty);
                }
                if (pick != null)
                {
                    pick.Suggested = true;
                    line.SupplierId = pick.SupplierId;
                    line.SupplierName = pick.SupplierName;
                    line.PriceId = pick.PriceId;
                    line.UnitPrice = pick.PricePerLineUnit;
                    line.OrderQuantity = pick.OrderQuantity;
                    line.PickBasis = basis.Code;
                    line.PickBasisText = basis.Text;
                    Mark(line, pick, cheapest, rules);
                }
                else
                {
                    line.Reason = cards.Count == 0 ? "Chưa có NCC" : string.Join(" · ", cards.Where(c => c.Reason != null).Select(c => c.Reason).Distinct());
                    if (string.IsNullOrEmpty(line.Reason)) line.Reason = "NCC chưa đạt chuẩn đúng hẹn";
                }
                var manual = manuals.GetValueOrDefault((n.NeedDate.Date, n.IngredientId));
                // D-217 f: ① một NCC / ② theo NCC đang giao thắng ③ chia tỷ lệ; phần người mua sửa tay ("Chỉ lần này") luôn giữ.
                if ((allocation.Count > 0 && basis.Code is not (PickBasis.Only or PickBasis.SameDay)) || manual != null)
                {
                    // Lũy kế tháng quy về đơn vị của dòng (thiếu quy đổi → bỏ dòng PO đó khỏi lũy kế).
                    var cum = new Dictionary<Guid, decimal>();
                    foreach (var mq in monthQty.Where(x => x.IngredientId == n.IngredientId && allocation.ContainsKey(x.SupplierId)))
                    {
                        decimal? q = mq.UnitId == n.UnitId ? mq.Quantity : await uom.ConvertAsync(mq.Quantity, mq.UnitId, n.UnitId, n.NeedDate);
                        cum[mq.SupplierId] = cum.GetValueOrDefault(mq.SupplierId) + (q ?? 0m);
                    }
                    // UI-6.54 (D-149 h): sửa tay nhận cả NCC có giá nhưng chưa có tỷ lệ cố định (mục tiêu 0%).
                    var inputs = cards.Where(c => allocation.ContainsKey(c.SupplierId) || manual?.GetValueOrDefault(c.SupplierId) > 0).Select(c => new PurchasePlan.SupplierSplit.Input(c.SupplierId, c.SupplierName,
                        c.PriceId, c.PricePerLineUnit, c.LeadTimeDays, c.IsPreferred, allocation.TryGetValue(c.SupplierId, out var al) ? al.Pct : 0m, cum.GetValueOrDefault(c.SupplierId), c.MinQuantity,
                        c.Eligible && c.PricePerLineUnit != null, c.Reason)).ToList();
                    line.ListSplit = PurchasePlan.SupplierSplit.Split(n.Quantity, inputs, splitMaxCorrectionPct, manual);
                    line.SplitManual = manual != null && line.ListSplit.Count > 0;
                    if (line.ListSplit.Count > 0)
                    {
                        var main = line.ListSplit.OrderByDescending(s => s.Pct).First();
                        foreach (var c in cards)
                        {
                            c.Suggested = line.ListSplit.Any(s => s.SupplierId == c.SupplierId);
                        }
                        line.SupplierId = main.SupplierId;
                        line.SupplierName = string.Join(" · ", line.ListSplit.Select(s => $"{s.SupplierName} {s.Quantity:0.##}"));
                        line.PriceId = main.PriceId;
                        line.UnitPrice = main.UnitPrice;
                        line.OrderQuantity = n.Quantity;
                        line.Reason = line.SplitManual ? "Người mua sửa phần chia NCC" : line.Reason;
                        line.PickBasis = line.SplitManual ? PickBasis.ManualSplit : PickBasis.Split;
                        line.PickBasisText = line.SplitManual ? "Người mua sửa phần chia NCC" : "Chia theo tỷ lệ đã khai";
                        line.PriceWarning = null; line.PriceOverCheapestPct = null;
                    }
                }
                line.ListAllCard = [.. cards.OrderByDescending(c => c.Suggested).ThenByDescending(c => c.Eligible).ThenBy(c => c.PricePerLineUnit ?? decimal.MaxValue)];
                line.ListCard = [.. line.ListAllCard.Take(3)];
                result[n.Key] = line;
            }
            return result;
        }

        /// <summary>MH-1.3: mã căn cứ điền NCC (giao diện hiện chữ <c>PickBasisText</c>).</summary>
        public static class PickBasis
        {
            public const string Only = "ONLY";
            public const string SameDay = "SAME_DAY";
            public const string Split = "SPLIT";
            public const string ManualSplit = "MANUAL_SPLIT";
            public const string Preferred = "PREFERRED";
            public const string Auto = "AUTO";
        }

        private const string BasisPrefix = "NCC: ";

        /// <summary>MH-1.3: ghi căn cứ vào Note của dòng phiếu (không thêm cột – D-217 f, nhãn hiện cả ở trang CEO duyệt).
        /// NCC của dòng = NCC hệ thống điền → căn cứ + chênh giá; khác → "Người lập chọn" (kèm chênh so NCC rẻ nhất nếu có).</summary>
        public static string? BasisNote(SupplierPickLineModel? pick, Guid supplierId)
        {
            if (pick == null)
            {
                return null;
            }
            var vi = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
            string text;
            decimal? over = null;
            if (pick.ListSplit.Any(s => s.SupplierId == supplierId))
            {
                text = pick.PickBasisText ?? "Chia theo tỷ lệ đã khai";
            }
            else if (pick.SupplierId == supplierId && pick.PickBasisText != null)
            {
                text = pick.PickBasisText;
                over = pick.PriceOverCheapestPct;
            }
            else
            {
                text = "Người lập chọn";
                var cards = pick.ListAllCard.Concat(pick.ListCard).Where(c => c.Eligible && c.PricePerLineUnit > 0).ToList();
                var mine = cards.FirstOrDefault(c => c.SupplierId == supplierId)?.PricePerLineUnit;
                var low = cards.Count == 0 ? null : cards.Min(c => c.PricePerLineUnit);
                if (mine is > 0 && low is > 0 && mine > low) over = Math.Round((mine.Value - low.Value) / low.Value * 100m, 1);
            }
            if (over is > 0) text += $" · đắt hơn NCC rẻ nhất {over.Value.ToString("0.#", vi)}%";
            if (pick.SupplierId == supplierId && pick.PriceWarning != null) text += " · " + pick.PriceWarning;
            return BasisPrefix + text;
        }

        /// <summary>Đọc lại căn cứ từ Note dòng phiếu (phiếu lập trước MH-1.3 → null).</summary>
        public static string? BasisOfNote(string? note) => note != null && note.StartsWith(BasisPrefix, StringComparison.Ordinal) ? note[BasisPrefix.Length..] : null;

        /// <summary>MH-1.3: chênh giá so NCC rẻ nhất + cảnh báo NCC tăng giá ≥ ApprovalFlagPricePct (vẫn điền).</summary>
        private static void Mark(SupplierPickLineModel line, SupplierPickCardModel pick, SupplierPickCardModel? cheapest, BusinessRulesOptions rules)
        {
            if (cheapest?.PricePerLineUnit is > 0 && pick.PricePerLineUnit is { } p && p > cheapest.PricePerLineUnit && cheapest.SupplierId != pick.SupplierId)
            {
                line.PriceOverCheapestPct = Math.Round((p - cheapest.PricePerLineUnit.Value) / cheapest.PricePerLineUnit.Value * 100m, 1);
            }
            if (pick.ChangePct is { } ch && rules.ApprovalFlagPricePct > 0 && ch >= rules.ApprovalFlagPricePct)
            {
                line.PriceWarning = $"{pick.SupplierName} tăng giá {ch.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"))}% so lần trước";
            }
        }

        /// <summary>Băm ổn định (không dùng string.GetHashCode – đổi theo tiến trình): cùng hạt giống + nguyên liệu + ngày → cùng ô.</summary>
        internal static int Slot(int seed, Guid ingredientId, DateTime date, int count)
        {
            ulong h = 1469598103934665603UL;
            void Mix(ulong v) { for (int i = 0; i < 8; i++) { h ^= (v >> (i * 8)) & 0xFF; h *= 1099511628211UL; } }
            var bytes = ingredientId.ToByteArray();
            Mix(BitConverter.ToUInt64(bytes, 0)); Mix(BitConverter.ToUInt64(bytes, 8)); Mix((ulong)date.Date.Ticks); Mix((uint)seed);
            h ^= h >> 33; h *= 0xff51afd7ed558ccdUL; h ^= h >> 33;
            return (int)(h % (ulong)count);
        }

        /// <summary>② Đơn mua còn hiệu lực (chờ duyệt → đang nhận) có cùng mặt hàng, giao đúng ngày cần.</summary>
        private static async Task<Dictionary<(DateTime, Guid), List<(Guid SupplierId, string? OrderNo)>>> SameDayOrdersAsync(DatabaseContext db, IReadOnlyCollection<Need> needs)
        {
            var days = needs.Select(n => n.NeedDate.Date).Distinct().ToList();
            var ingIds = needs.Select(n => n.IngredientId).Distinct().ToList();
            DateTime dFrom = days.Min(), dTo = days.Max().AddDays(1);
            string[] open = [PurchaseOrderStatus.PendingApproval, .. PurchaseOrderStatus.Receivable];
            var rows = await (from po in db.PurchaseOrder.AsNoTracking()
                              join l in db.PurchaseOrderLine.AsNoTracking() on po.Id equals l.PurchaseOrderId
                              where !po.IsDeleted && !l.IsDeleted && po.Status != null && open.Contains(po.Status) && ingIds.Contains(l.IngredientId)
                                    && (po.ExpectedDeliveryDate ?? po.ExpectedDate) >= dFrom && (po.ExpectedDeliveryDate ?? po.ExpectedDate) < dTo
                              select new { po.SupplierId, No = po.PurchaseOrderNumber ?? po.PONo, Day = (po.ExpectedDeliveryDate ?? po.ExpectedDate)!.Value, l.IngredientId }).ToListAsync();
            return rows.GroupBy(r => (r.Day.Date, r.IngredientId)).ToDictionary(g => g.Key, g => g.Select(r => (r.SupplierId, r.No)).Distinct().ToList());
        }
    }
}
