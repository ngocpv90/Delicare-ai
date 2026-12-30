using AppDelicare.Data.Connection;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    public partial class PackingOrderService
    {
        /// <summary>GYSD-1: tên lựa chọn của một dòng đơn trong ca; <see cref="Order"/> = thứ tự hiện (bữa, số lựa chọn).</summary>
        private sealed record LineOption(string Name, int Order);

        /// <summary>
        /// GYSD-1 (D-229 a, D-232 b): ghi tên lựa chọn bữa Sáng / Đêm lên món và điểm giao của bảng chia. Chỉ thêm chữ: số suất đọc nguyên từ dòng đơn, không tính lại, không đổi số nào.
        /// Chỉ thực đơn tuần nhiều lựa chọn; Trưa / Tối và thực đơn cũ không có tên. Ca có từ hai bữa → tên kèm bữa.
        /// </summary>
        private static async Task<Dictionary<Guid, LineOption>> AddOptionNamesAsync(DatabaseContext db, PackingBoardModel model, List<ProductionRules.DishDemand> demands)
        {
            var mine = demands.Where(d => d.ShiftId == model.ShiftId && d.Quantity > 0).ToList();
            var choice = mine.Where(d => MenuService.IsChoiceMeal(d.MealType)).ToList();
            if (choice.Count == 0)
            {
                return [];
            }
            var lineIds = choice.Select(d => d.OrderLineId).Distinct().ToList();
            var lines = await (from l in db.OrderLine.AsNoTracking()
                               join m in db.Menu.AsNoTracking() on l.MenuId equals (Guid?)m.Id
                               where lineIds.Contains(l.Id)
                               select new { l.Id, l.OrderId, l.Quantity, m.Note }).ToListAsync();
            var optionOf = choice.GroupBy(d => d.OrderLineId).ToDictionary(g => g.Key, g => (Meal: g.First().MealType!, No: g.First().OptionNo));
            bool manyMeals = mine.Select(d => d.MealType).Distinct().Count() > 1;
            var result = new Dictionary<Guid, LineOption>();
            foreach (var l in lines.Where(l => MenuService.IsLcNote(l.Note)))
            {
                var (meal, no) = optionOf[l.Id];
                string name = MenuService.OptionName(meal, no);
                result[l.Id] = new LineOption(manyMeals ? $"{name} ({MenuService.MealName(meal)})" : name, (meal == "SANG" ? 0 : 100) + no);
            }
            foreach (var row in model.ListRow)
            {
                row.OptionText = OptionText(lines.Where(l => l.OrderId == row.OrderId).Select(l => (l.Id, l.Quantity)), result, true);
            }
            foreach (var dish in model.ListDish)
            {
                dish.OptionText = OptionText(choice.Where(d => d.DishId == dish.DishId).Select(d => (d.OrderLineId, d.Quantity)), result, false);
            }
            return result;
        }

        /// <summary>"Lựa chọn 1"; từ 2 lựa chọn: "Lựa chọn 1: 80 · Lựa chọn 2: 20" (<paramref name="withMeals"/>) hoặc "Lựa chọn 1, Lựa chọn 2".</summary>
        private static string? OptionText(IEnumerable<(Guid LineId, decimal Meals)> parts, Dictionary<Guid, LineOption> options, bool withMeals)
        {
            var groups = parts.Where(p => options.ContainsKey(p.LineId)).GroupBy(p => options[p.LineId]).OrderBy(g => g.Key.Order).ToList();
            return groups.Count == 0 ? null
                : groups.Count == 1 || !withMeals ? string.Join(", ", groups.Select(g => g.Key.Name))
                : string.Join(" · ", groups.Select(g => $"{g.Key.Name}: {ProductionRules.NumVi(ProductionRules.Round4(g.Sum(p => p.Meals)))}"));
        }

        /// <summary>
        /// DLM-7 (D-230 r, x): phiếu chia suất của ca đang xem – mỗi món tách dòng theo định lượng 1 suất, dòng điểm giao xin riêng (đã duyệt) đứng trên dòng chuẩn.
        /// Số suất lấy từ đơn, không nhân theo định lượng. Công tắc tắt → không truy vấn, bảng như trước.
        /// </summary>
        private async Task AddServeAsync(DatabaseContext db, PackingBoardModel model, List<ProductionRules.DishDemand> demands, List<Order> orders, Dictionary<Guid, LineOption> options)
        {
            if (!_rules.DishPortion.Enabled || model.ShiftId is not { } shift)
            {
                return;
            }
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
                        OptionText = OptionText(p.Select(x => (x.OrderLineId, x.Meals)), options, true),
                    }).OrderBy(p => p.CustomerName).ThenBy(p => p.LocationName).ToList();
                    model.ListServe.Add(new PackingServeRowModel
                    {
                        DishId = g.Key, DishName = dish.Name, Size = r.Key.Size, SizeText = r.Key.Size is { } size ? DishPortionRules.Text(size, unit) : null, Meals = ProductionRules.Round4(list.Sum(p => p.Meals)),
                        TotalText = Total(list.Sum(p => p.Meals)), Special = r.Key.Special, AllPoints = !r.Key.Special && rows.All(x => !x.Key.Special), ListPoint = list,
                        OptionText = OptionText(r.Select(x => (x.OrderLineId, x.Meals)), options, true),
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
