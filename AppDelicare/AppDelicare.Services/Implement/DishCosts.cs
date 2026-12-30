using AppDelicare.Data.Connection;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHT-FIX-3 (D-232 l, n): giá thành món theo NGÀY ĂN – một cách tính cho bảng thực đơn (bước 1), giá thành lựa chọn và số liệu bước 4:
    /// bản StandardCost hiệu lực đúng ngày, không có thì Dish.StandardCost; 0 hoặc trống = chưa có giá (null).
    /// </summary>
    public sealed class DishCosts
    {
        private readonly Dictionary<Guid, List<(DateTime? From, DateTime? To, decimal Cost)>> _dated;

        private DishCosts(Dictionary<Guid, List<(DateTime?, DateTime?, decimal)>> dated) => _dated = dated;

        public static async Task<DishCosts> LoadAsync(DatabaseContext db, IEnumerable<Guid> dishIds, DateTime from, DateTime to)
        {
            var ids = dishIds.Distinct().ToList();
            DateTime a = from.Date, b = to.Date;
            var rows = ids.Count == 0 ? [] : await db.StandardCost.AsNoTracking()
                .Where(s => !s.IsDeleted && ids.Contains(s.DishId) && (s.EffectiveFrom == null || s.EffectiveFrom <= b) && (s.EffectiveTo == null || s.EffectiveTo >= a))
                .Select(s => new { s.DishId, s.EffectiveFrom, s.EffectiveTo, s.CreatedDate, s.CostPerServing, s.TotalCost }).ToListAsync();
            return new DishCosts(rows.GroupBy(s => s.DishId).ToDictionary(g => g.Key,
                g => g.OrderByDescending(s => s.EffectiveFrom).ThenByDescending(s => s.CreatedDate).Select(s => (s.EffectiveFrom, s.EffectiveTo, s.CostPerServing != 0 ? s.CostPerServing : s.TotalCost ?? 0m)).ToList()));
        }

        public decimal? On(Guid dishId, DateTime day, decimal? standard)
        {
            decimal cost = standard ?? 0m;
            foreach (var (from, to, c) in _dated.GetValueOrDefault(dishId) ?? [])
            {
                if ((from == null || from <= day.Date) && (to == null || to >= day.Date))
                {
                    cost = c;
                    break;
                }
            }
            return cost > 0 ? cost : null;
        }
    }
}
