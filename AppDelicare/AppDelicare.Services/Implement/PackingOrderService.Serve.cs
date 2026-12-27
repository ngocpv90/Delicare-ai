using AppDelicare.Data.Connection;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    public partial class PackingOrderService
    {
        /// <summary>
        /// DLM-7 (D-230 r, x): phiếu chia suất của ca đang xem – mỗi món tách dòng theo định lượng 1 suất, dòng điểm giao xin riêng (đã duyệt) đứng trên dòng chuẩn.
        /// Số suất lấy từ đơn, không nhân theo định lượng. Công tắc tắt → không truy vấn, bảng như trước.
        /// </summary>
        private async Task AddServeAsync(DatabaseContext db, PackingBoardModel model)
        {
            if (!_rules.DishPortion.Enabled || model.ShiftId is not { } shift)
            {
                return;
            }
            var (demands, orders, _, _) = await ProductionRules.DishDemandsAsync(db, model.Date, PackingReadiness.BoardOrderStatus, _rules);
            var special = await SpecialPortions.LoadAsync(db, _rules, model.Date, demands, SpecialPortions.OwnerOf(orders), withUnits: true);
            var parts = special.Parts.Where(p => p.ShiftId == shift && p.Quantity > 0).ToList();
            var dishIds = parts.Select(p => p.DishId).Distinct().ToList();
            var sizes = await DishPortionRules.SizesAsync(db, dishIds, model.Date);
            var dishes = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).Select(d => new { d.Id, Name = d.Name ?? d.Code, d.DefaultUnitId, d.StandardServingSize }).ToDictionaryAsync(d => d.Id);
            var unitNames = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code ?? string.Empty);
            var points = model.ListRow.ToDictionary(r => r.OrderId);
            model.ListServe = [];
            foreach (var g in parts.GroupBy(p => p.DishId).OrderBy(g => dishes.GetValueOrDefault(g.Key)?.Name))
            {
                if (!dishes.TryGetValue(g.Key, out var dish))
                {
                    continue;
                }
                bool byPiece = special.Units.IsCount(dish.DefaultUnitId);
                string unit = byPiece ? unitNames.GetValueOrDefault(dish.DefaultUnitId!.Value, "cái").ToLowerInvariant() : "g";
                decimal? one = sizes.TryGetValue(g.Key, out decimal s) ? s : dish.StandardServingSize is > 0 ? dish.StandardServingSize : byPiece ? 1m : null;
                var rows = g.GroupBy(p => (Special: p.Size != null, Size: p.Size ?? (one is { } o ? DishPortionRules.MealSize(o, byPiece, p.PerMeal) : (decimal?)null)))
                    .OrderByDescending(r => r.Key.Special).ThenByDescending(r => r.Key.Size).ToList();
                foreach (var r in rows)
                {
                    string? Total(decimal meals) => r.Key.Size is not { } z ? null
                        : byPiece ? ProductionRules.NumVi(z * meals) + " " + unit : ProductionRules.NumVi(Math.Round(z * meals / 1000m, 1)) + " kg";
                    var list = r.GroupBy(p => p.OrderId).Select(p => new PackingServePointModel
                    {
                        OrderId = p.Key, CustomerName = points.GetValueOrDefault(p.Key)?.CustomerName, LocationName = points.GetValueOrDefault(p.Key)?.LocationName,
                        Meals = ProductionRules.Round4(p.Sum(x => x.Meals)), TotalText = Total(p.Sum(x => x.Meals)),
                    }).OrderBy(p => p.CustomerName).ThenBy(p => p.LocationName).ToList();
                    model.ListServe.Add(new PackingServeRowModel
                    {
                        DishId = g.Key, DishName = dish.Name, Size = r.Key.Size, SizeText = r.Key.Size is { } size ? DishPortionRules.Text(size, unit) : null, Meals = ProductionRules.Round4(list.Sum(p => p.Meals)),
                        TotalText = Total(list.Sum(p => p.Meals)), Special = r.Key.Special, AllPoints = !r.Key.Special && rows.All(x => !x.Key.Special), ListPoint = list,
                    });
                    if (r.Key.Special)
                    {
                        foreach (var p in list.Where(p => points.ContainsKey(p.OrderId)))
                        {
                            var cell = points[p.OrderId].ListCell.FirstOrDefault(c => c.DishId == g.Key);
                            if (cell != null)
                            {
                                string text = DishPortionRules.Text(r.Key.Size!.Value, unit);
                                // Chỉ một phần suất của ô xin riêng → ghi kèm số suất.
                                decimal all = g.Where(x => x.OrderId == p.OrderId).Sum(x => x.Meals);
                                text = p.Meals < all ? ProductionRules.NumVi(p.Meals) + " suất " + text : text;
                                cell.SizeText = cell.SizeText == null ? text : cell.SizeText + ", " + text;
                            }
                        }
                    }
                }
            }
        }
    }
}
