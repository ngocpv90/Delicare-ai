using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Services.Implement.IngredientService;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-2.4 (D-161 b): dòng công thức trỏ <b>dạng Đã sơ chế</b> (PREPPED). Một chỗ quy đổi nhu cầu dùng chung cho MRP, nguyên liệu của mẻ, nhu cầu lệnh SX
    /// (giữ chỗ / phiếu xuất) và giá vốn công thức:
    /// <list type="bullet">
    /// <item>Lượng sơ chế = định lượng tinh ÷ (1 − % chế biến) – <b>không</b> áp % hao hụt sơ chế cố định lên mã sơ chế.</item>
    /// <item>Quy về mã gốc (thô) khi cần mua / xuất hàng thô: lượng thô = lượng sơ chế ÷ (1 − hao hụt sơ chế), hao hụt sơ chế = <b>đo</b> (bình quân khối lượng phiếu sơ chế
    /// đã ghi sổ trong <c>Waste:AvgDays</c> ngày, chỉ khi bật sơ chế) → thiếu → % cũ của dòng công thức (<c>RecipeLine.WastePercent</c>) → % chuẩn của mã gốc.</item>
    /// </list>
    /// Chỉ mã sơ chế <b>có mã gốc</b> và <b>không có giá NCC riêng</b> (không mua sẵn dạng sơ chế) mới quy đổi; mã khác giữ cách tính cũ (WasteRules).
    /// Hao hụt đo tính chung các NCC (bình quân theo khối lượng) – PROPOSED – BA/PO CONFIRM (D-161 b ghi "theo NCC"; nhu cầu chưa biết NCC nào giao).
    /// </summary>
    public static class PrepDemandRules
    {
        public sealed record PrepForm(Guid RootId, decimal? MeasuredLossPct, decimal? RootStandardWastePct, Guid? RootBaseUnitId);

        /// <summary>Mã sơ chế (trong danh sách) quy về mã gốc được – kèm hao hụt đo / chuẩn của mã gốc.</summary>
        public static async Task<Dictionary<Guid, PrepForm>> LoadAsync(DatabaseContext db, IEnumerable<Guid> ingredientIds, BusinessRulesOptions rules, DateTime today)
        {
            var ids = ingredientIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return [];
            }
            var forms = await db.Ingredient.AsNoTracking()
                .Where(i => ids.Contains(i.Id) && i.ProcessState == ProcessStates.Prepped && i.SourceIngredientId != null)
                .Select(i => new { i.Id, Root = i.SourceIngredientId!.Value }).ToListAsync();
            if (forms.Count == 0)
            {
                return [];
            }
            var formIds = forms.Select(f => f.Id).ToList();
            var bought = await db.SupplierMaterial.AsNoTracking()
                .Where(m => !m.IsDeleted && formIds.Contains(m.IngredientId) && (m.EffectiveTo == null || m.EffectiveTo >= today))
                .Select(m => m.IngredientId).Distinct().ToListAsync();
            forms = [.. forms.Where(f => !bought.Contains(f.Id))];
            var rootIds = forms.Select(f => f.Root).Distinct().ToList();
            var roots = await db.Ingredient.AsNoTracking().Where(i => rootIds.Contains(i.Id))
                .Select(i => new { i.Id, i.StandardWastePercent, i.BaseUnitId, i.BaseUomId }).ToDictionaryAsync(i => i.Id);
            var measured = rules.Prep.Enabled ? await MeasuredLossAsync(db, rootIds, rules, today) : [];
            return forms.Where(f => roots.ContainsKey(f.Root)).ToDictionary(f => f.Id, f =>
            {
                var r = roots[f.Root];
                Guid? unit = r.BaseUnitId is { } b && b != Guid.Empty ? b : r.BaseUomId is { } o && o != Guid.Empty ? o : null;
                return new PrepForm(f.Root, measured.TryGetValue(f.Root, out var m) ? m : null, r.StandardWastePercent, unit);
            });
        }

        /// <summary>Hao hụt sơ chế đo theo mã gốc = (Σ trước − Σ sau) ÷ Σ trước × 100 trên phiếu sơ chế đã ghi sổ trong N ngày (giống TB trên màn Sơ chế hôm nay).</summary>
        public static async Task<Dictionary<Guid, decimal>> MeasuredLossAsync(DatabaseContext db, List<Guid> rootIds, BusinessRulesOptions rules, DateTime today)
        {
            if (rootIds.Count == 0)
            {
                return [];
            }
            DateTime from = today.Date.AddDays(-Math.Max(rules.Waste.AvgDays, 1));
            var rows = await db.PrepOrder.AsNoTracking()
                .Where(p => !p.IsDeleted && p.Status == PrepOrderStatus.Posted && rootIds.Contains(p.IngredientId) && p.PrepDate >= from && p.PrepDate < today.Date.AddDays(1)
                    && p.InputQuantity > 0 && p.OutputQuantity != null)
                .GroupBy(p => p.IngredientId)
                .Select(g => new { Id = g.Key, In = g.Sum(p => p.InputQuantity!.Value), Out = g.Sum(p => p.OutputQuantity!.Value) })
                .ToListAsync();
            return rows.Where(r => r.In > 0 && r.Out >= 0 && r.Out <= r.In).ToDictionary(r => r.Id, r => Math.Round((r.In - r.Out) / r.In * 100m, 4));
        }

        /// <summary>% hao hụt sơ chế dùng để quy mã sơ chế → mã gốc: đo → % dòng công thức → % chuẩn mã gốc.</summary>
        public static decimal? LossPct(PrepForm form, decimal? lineWastePct) => form.MeasuredLossPct ?? lineWastePct ?? form.RootStandardWastePct;

        /// <summary>
        /// Nhu cầu của 1 dòng công thức. <paramref name="rollToRoot"/> = quy mã sơ chế về mã gốc (mua / xuất hàng thô); false = giữ mã sơ chế (xuất lô sơ chế – Prep FULL).
        /// Trả (mã nguyên liệu cần, lượng theo đơn vị của dòng công thức).
        /// </summary>
        public static (Guid IngredientId, decimal Quantity) Need(Guid lineIngredientId, decimal net, decimal? linePrepPct, decimal? cookPct,
            Ingredient? ingredient, IReadOnlyDictionary<Guid, PrepForm> forms, bool rollToRoot)
        {
            if (!forms.TryGetValue(lineIngredientId, out var form))
            {
                return (lineIngredientId, WasteRules.Gross(net, linePrepPct ?? ingredient?.StandardWastePercent, cookPct));
            }
            decimal prepped = WasteRules.AfterPrep(net, cookPct);
            return rollToRoot ? (form.RootId, WasteRules.Gross(prepped, LossPct(form, linePrepPct), null)) : (lineIngredientId, prepped);
        }

        /// <summary>Nguyên liệu của mẻ / nhu cầu lệnh SX: Prep FULL xuất lô sơ chế (giữ mã sơ chế); chế độ khác Kho xuất hàng thô (quy về mã gốc).</summary>
        public static bool IssueRollsToRoot(BusinessRulesOptions rules) => !rules.Prep.IsFull;
    }
}
