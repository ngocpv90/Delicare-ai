using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-4.2 (D-162 d): mẫu hao hụt đo + thống kê bền (trung vị, độ lệch tuyệt đối trung vị – MAD) + dải bình thường. Dùng chung cho đề xuất chuẩn,
    /// cảnh báo trên Hao hụt &amp; nhà cung cấp và job cảnh báo hằng ngày.
    /// <list type="bullet">
    /// <item>Sơ chế: 1 mẫu / phiếu sơ chế đã ghi số (khóa NCC = null – hao hụt chung của nguyên liệu); thêm 1 mẫu / NCC nếu phiếu chỉ 1 NCC hoặc đo đối chứng (D-162 c).</item>
    /// <item>Giao: 1 mẫu / dòng phiếu nhập có số trên phiếu giao NCC = (giao − nhận) ÷ giao; khóa NCC và khóa chung.</item>
    /// </list>
    /// Dải: có chuẩn đã duyệt → chuẩn ± max(K × MAD, MinBandPct) khi đủ mẫu, chưa đủ mẫu → chuẩn ± AlertDeltaPct; chưa có chuẩn → trung vị ± max(K × MAD, MinBandPct)
    /// khi đủ mẫu; còn lại → TB 30 ngày ± AlertDeltaPct (như SCB-1.5). PROPOSED – BA/PO CONFIRM (MinBandPct).
    /// </summary>
    public static class WasteStats
    {
        public sealed record Sample(Guid IngredientId, Guid? SupplierId, string Stage, DateTime Date, decimal Value, decimal Weight, Guid DocumentId);

        public sealed record Stats(int Count, decimal? Weighted, decimal? Median, decimal? Mad);

        public sealed record BandResult(decimal? Low, decimal? High, decimal? Center, string Basis);

        public static async Task<List<Sample>> SamplesAsync(DatabaseContext db, DateTime from, DateTime to)
        {
            var orders = await db.PrepOrder.AsNoTracking()
                .Where(p => !p.IsDeleted && p.Status == PrepOrderStatus.Posted && p.PrepDate >= from && p.PrepDate < to && p.InputQuantity > 0 && p.OutputQuantity != null)
                .Select(p => new { p.Id, p.PrepDate, p.IngredientId, In = p.InputQuantity!.Value, Out = p.OutputQuantity!.Value, p.IsControl }).ToListAsync();
            var result = orders.Select(o => new Sample(o.IngredientId, null, WasteStandardStatus.Prep, o.PrepDate.Date, (o.In - o.Out) / o.In * 100m, o.In, o.Id)).ToList();
            var ids = orders.Select(o => o.Id).ToList();
            var lines = await db.PrepOrderLine.AsNoTracking().Where(l => !l.IsDeleted && ids.Contains(l.PrepOrderId))
                .Select(l => new { l.PrepOrderId, l.SupplierId, l.InputQuantity, l.OutputQuantity }).ToListAsync();
            var byOrder = orders.ToDictionary(o => o.Id);
            foreach (var g in lines.GroupBy(l => l.PrepOrderId))
            {
                var o = byOrder[g.Key];
                if (!o.IsControl && g.Select(l => l.SupplierId).Distinct().Count() > 1)
                {
                    continue;
                }
                foreach (var s in g.Where(l => l.SupplierId != null && l.OutputQuantity != null).GroupBy(l => l.SupplierId!.Value))
                {
                    decimal inQ = s.Sum(l => l.InputQuantity), outQ = s.Sum(l => l.OutputQuantity!.Value);
                    if (inQ > 0)
                    {
                        result.Add(new Sample(o.IngredientId, s.Key, WasteStandardStatus.Prep, o.PrepDate.Date, (inQ - outQ) / inQ * 100m, inQ, o.Id));
                    }
                }
            }
            var gr = await (from l in db.GoodsReceiptLine.AsNoTracking()
                            join r in db.GoodsReceipt.AsNoTracking() on l.GoodsReceiptId equals r.Id
                            where !l.IsDeleted && !r.IsDeleted && r.Status != GoodsReceiptStatus.Cancelled && r.ReceiptDate >= @from && r.ReceiptDate < to
                                && l.SupplierDeclaredQuantity != null && l.SupplierDeclaredQuantity > 0
                            select new { r.Id, r.ReceiptDate, r.SupplierId, l.IngredientId, Declared = l.SupplierDeclaredQuantity!.Value, l.ReceivedQuantity }).ToListAsync();
            foreach (var x in gr)
            {
                decimal v = (x.Declared - x.ReceivedQuantity) / x.Declared * 100m;
                result.Add(new Sample(x.IngredientId, x.SupplierId, WasteStandardStatus.Delivery, x.ReceiptDate.Date, v, x.Declared, x.Id));
                result.Add(new Sample(x.IngredientId, null, WasteStandardStatus.Delivery, x.ReceiptDate.Date, v, x.Declared, x.Id));
            }
            foreach (var t in await ThawRowsAsync(db, from, to))
            {
                result.Add(new Sample(t.IngredientId, t.SupplierId, WasteStandardStatus.Thaw, t.Date, t.Value, t.Received, t.IssueId));
                result.Add(new Sample(t.IngredientId, null, WasteStandardStatus.Thaw, t.Date, t.Value, t.Received, t.IssueId));
            }
            return result;
        }

        public sealed record ThawRow(Guid IssueId, string? IssueNumber, DateTime Date, Guid IngredientId, Guid? SupplierId, decimal Received, decimal Thawed, decimal Value);

        /// <summary>SCB-2.4b: dòng phiếu xuất đã ghi sổ có thẻ bếp cân + sau rã đông (KitchenReceiveTags) – hao hụt rã đông = (nhận − sau rã đông) ÷ nhận.</summary>
        public static async Task<List<ThawRow>> ThawRowsAsync(DatabaseContext db, DateTime from, DateTime to)
        {
            var rows = await (from l in db.MaterialIssueLine.AsNoTracking()
                              join i in db.MaterialIssue.AsNoTracking() on l.MaterialIssueId equals i.Id
                              join m in db.MaterialLot.AsNoTracking() on l.MaterialLotId equals m.Id into mj
                              from m in mj.DefaultIfEmpty()
                              where !l.IsDeleted && !i.IsDeleted && i.Status == MaterialIssueStatus.Issued && i.IssueDate >= @from && i.IssueDate < to
                                    && l.Note != null && l.Note.Contains(KitchenReceiveTags.ThawedPrefix)
                              select new { IssueId = i.Id, No = i.IssueNumber ?? i.IssueNo, i.IssueDate, l.IngredientId, SupplierId = m != null ? m.SupplierId : null, l.Note }).ToListAsync();
            var result = new List<ThawRow>();
            foreach (var r in rows)
            {
                decimal? rec = KitchenReceiveTags.Received(r.Note), th = KitchenReceiveTags.Thawed(r.Note);
                if (rec is not > 0 || th == null) continue;
                result.Add(new ThawRow(r.IssueId, r.No, r.IssueDate.Date, r.IngredientId, r.SupplierId, rec.Value, th.Value, (rec.Value - th.Value) / rec.Value * 100m));
            }
            return result;
        }

        public static Stats Compute(IEnumerable<Sample> samples)
        {
            var list = samples.ToList();
            if (list.Count == 0)
            {
                return new Stats(0, null, null, null);
            }
            decimal w = list.Sum(s => s.Weight);
            decimal? weighted = w > 0 ? list.Sum(s => s.Value * s.Weight) / w : null;
            decimal median = Median(list.Select(s => s.Value));
            decimal mad = Median(list.Select(s => Math.Abs(s.Value - median)));
            return new Stats(list.Count, weighted, median, mad);
        }

        public static decimal Median(IEnumerable<decimal> values)
        {
            var v = values.OrderBy(x => x).ToList();
            if (v.Count == 0)
            {
                return 0m;
            }
            int m = v.Count / 2;
            return v.Count % 2 == 1 ? v[m] : (v[m - 1] + v[m]) / 2m;
        }

        /// <summary>Dải bình thường của 1 khóa tại 1 thời điểm (xem mô tả lớp). <paramref name="fallbackAvg"/> = TB 30 ngày (chưa chuẩn, chưa đủ mẫu).</summary>
        public static BandResult? Band(decimal? standard, Stats? stats, WasteRulesOptions o, decimal? fallbackAvg)
        {
            bool enough = stats != null && stats.Count >= Math.Max(o.MinSamples, 1) && stats.Mad != null;
            decimal spread = enough ? Math.Max(o.AlertK * stats!.Mad!.Value, o.MinBandPct) : o.AlertDeltaPct;
            if (standard != null)
            {
                return new BandResult(Floor0(standard - spread), standard + spread, standard, $"chuẩn {F(standard.Value)}% ± {F(spread)}");
            }
            if (enough)
            {
                return new BandResult(Floor0(stats!.Median - spread), stats.Median + spread, stats.Median, $"trung vị {F(stats.Median!.Value)}% ± {F(spread)} ({stats.Count} phiếu)");
            }
            return fallbackAvg == null ? null : new BandResult(Floor0(fallbackAvg - spread), fallbackAvg + spread, fallbackAvg, $"TB {o.AvgDays} ngày {F(fallbackAvg.Value)}% ± {F(spread)}");
        }

        /// <summary>Hao hụt không âm: cận dưới của dải dừng ở 0 (cảnh báo chỉ xét phía trên – SCB-4-Q1).</summary>
        private static decimal? Floor0(decimal? x) => x < 0 ? 0 : x;

        /// <summary>Chuẩn đã duyệt còn hiệu lực ngày <paramref name="day"/>: ưu tiên đúng NCC, không có → chuẩn chung (NCC null).</summary>
        public static decimal? StandardOf(IReadOnlyList<WasteStandard> standards, Guid ingredientId, Guid? supplierId, string stage, DateTime day)
        {
            WasteStandard? Pick(Guid? sup) => standards.Where(s => s.IngredientId == ingredientId && s.SupplierId == sup && s.StageCode == stage
                    && s.EffectiveFrom.Date <= day && (s.EffectiveTo == null || s.EffectiveTo.Value.Date >= day))
                .OrderByDescending(s => s.EffectiveFrom).FirstOrDefault();
            return (supplierId != null ? Pick(supplierId) : null)?.StandardPercent ?? Pick(null)?.StandardPercent;
        }

        public static async Task<List<WasteStandard>> StandardsAsync(DatabaseContext db, DateTime from, DateTime to)
            => await db.WasteStandard.AsNoTracking().Where(s => !s.IsDeleted && s.EffectiveFrom < to && (s.EffectiveTo == null || s.EffectiveTo >= from)).ToListAsync();

        private static readonly System.Globalization.CultureInfo Vi = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");

        public static string F(decimal v) => Math.Round(v, 1).ToString("0.#", Vi);
    }
}
