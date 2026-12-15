using AppDelicare.Data.Connection;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-2.3 (D-161 e; D-164 e): hệ số chín = Σ kg sau nấu ÷ Σ kg sơ chế vào (KitchenYieldLog, <paramref name="days"/> ngày gần nhất) theo nguyên liệu
    /// dạng Đã sơ chế. Chưa có số cân → hệ số mặc định (KitchenStore:DefaultYieldRatio). Dùng quy đổi thành phẩm dư ↔ nguyên liệu sơ chế khi Cấp cho mẻ
    /// và giá vốn thành phẩm dư.
    /// </summary>
    public static class KitchenYieldRules
    {
        public static async Task<Dictionary<Guid, decimal>> RatiosAsync(DatabaseContext db, IReadOnlyCollection<Guid> ingredientIds, DateTime now, int days, decimal fallback)
        {
            var result = ingredientIds.Distinct().ToDictionary(i => i, _ => fallback <= 0 ? 1m : fallback);
            if (ingredientIds.Count == 0)
            {
                return result;
            }
            DateTime from = now.AddDays(-Math.Max(1, days));
            var rows = await db.KitchenYieldLog.AsNoTracking()
                .Where(y => !y.IsDeleted && ingredientIds.Contains(y.IngredientId) && y.MeasuredAt >= from && y.InputQuantity > 0)
                .GroupBy(y => y.IngredientId).Select(g => new { g.Key, In = g.Sum(x => x.InputQuantity), Out = g.Sum(x => x.OutputQuantity) }).ToListAsync();
            foreach (var r in rows.Where(r => r.In > 0 && r.Out > 0))
            {
                result[r.Key] = Math.Round(r.Out / r.In, 4);
            }
            return result;
        }
    }
}
