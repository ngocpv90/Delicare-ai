using System.Globalization;
using System.Net;
using ClosedXML.Excel;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// MKT-4 (D-227 k, l, m): Đơn hàng theo ngày – chế độ Tuần. Một API cho cả tuần: mỗi ngày gọi <b>cùng hàm món sau đổi</b> của kế hoạch sản xuất
    /// (<see cref="ProductionRules.DishDemandsFullAsync"/> – đổi món / đổi cả menu đã duyệt, lựa chọn của dòng, PortionQty) → số truy vấn theo ngày, không theo điểm giao.
    /// Đơn phát sinh tính vào tổng (nhãn riêng), đơn hủy không tính. Chỉ xem – không trả thành tiền.
    /// </summary>
    public partial class OrderService
    {
        private static readonly string[] WeekMealsConfirmed = [OrderStatus.Confirmed, OrderStatus.Locked, OrderStatus.InProduction, OrderStatus.Delivered, OrderStatus.Reconciled];
        private static readonly string[] WeekMealsUnconfirmed = [OrderStatus.Draft, OrderStatus.Submitted];
        private static readonly string[] MealOrder = ["SANG", "TRUA", "TOI", "DEM"];

        private sealed record WmFact(int Day, Guid LineId, Guid CustomerId, Guid? LocationId, string Meal, string MenuKey, Guid? SetId, string? SetName, bool IsDefault,
            decimal Quantity, bool ExtraOrder, bool Unconfirmed, bool NoDish);

        private sealed record WmDish(int Day, Guid LineId, Guid DishId, decimal Quantity);

        private static async Task<decimal> PreviousWeekTotalAsync(DatabaseContext db, DateTime start, string[] statuses, Guid? customerId, string meal, Guid? branchId)
        {
            DateTime end = start.AddDays(7);
            var lines = from o in db.Order.AsNoTracking()
                        join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                        where !o.IsDeleted && !l.IsDeleted && o.MealDate >= start && o.MealDate < end && statuses.Contains(o.Status!)
                            && (customerId == null || o.CustomerId == customerId)
                        select new { o.CustomerId, l.MealType, l.Quantity };
            if (branchId != null)
            {
                var ids = db.Customer.AsNoTracking().Where(c => c.BranchId == branchId).Select(c => c.Id);
                lines = lines.Where(x => ids.Contains(x.CustomerId));
            }
            var list = await lines.ToListAsync();
            return list.Where(x => meal.Length == 0 || ProductionRules.OptionKey.Meal(x.MealType) == meal).Sum(x => x.Quantity);
        }

        public async Task<IResult<OrderWeekMealsModel>> GetWeekMeals(OrderWeekMealsRequest request)
        {
            var db = _unitOfWork.DbContext;
            DateTime monday = MondayOf(request.WeekStart == default ? _clock.Today : request.WeekStart);
            var model = new OrderWeekMealsModel { WeekStart = monday, ListDate = [.. Enumerable.Range(0, 7).Select(i => monday.AddDays(i))] };
            var facts = new List<WmFact>();
            var dishes = new List<WmDish>();
            var noServe = new List<HashSet<string>>();
            var dishOrder = new Dictionary<Guid, int>();
            string[] statuses = [.. WeekMealsConfirmed, .. WeekMealsUnconfirmed];
            for (int i = 0; i < 7; i++)
            {
                DateTime date = monday.AddDays(i);
                noServe.Add(await MenuSvc.NoServeMealsAsync(date));
                var r = await ProductionRules.DishDemandsFullAsync(db, date, statuses, _rules);
                if (r.Lines.Count == 0)
                {
                    continue;
                }
                var orders = r.Orders.ToDictionary(o => o.Id);
                var skipped = r.Skipped.Select(l => l.Id).ToHashSet();
                var map = await MenuOptionRules.ForMenusAsync(db, r.Lines.Where(l => l.MenuId != null).Select(l => l.MenuId!.Value).Distinct(), date);
                foreach (var line in r.Lines)
                {
                    if (!orders.TryGetValue(line.OrderId, out var order) || order.CustomerId == Guid.Empty)
                    {
                        continue;
                    }
                    string meal = ProductionRules.OptionKey.Meal(line.MealType);
                    var options = MenuOptionRules.Of(map, line.MenuId, meal);
                    int opt = ProductionRules.OptionKey.Of(line, r.MenuLines);
                    bool isDefault = options.Count == 0 || opt == options.Min(o => o.OptionNo);
                    var o = options.FirstOrDefault(x => x.OptionNo == opt);
                    string key = o?.SetId?.ToString() ?? (isDefault ? "DEF" : "LC" + opt.ToString(CultureInfo.InvariantCulture));
                    facts.Add(new WmFact(i, line.Id, order.CustomerId, order.DeliveryLocationId, meal, key, o?.SetId, o?.SetName, isDefault, line.Quantity,
                        order.ExtraReasonCode != null, WeekMealsUnconfirmed.Contains(order.Status), skipped.Contains(line.Id)));
                }
                foreach (var d in r.Demands)
                {
                    dishes.Add(new WmDish(i, d.OrderLineId, d.DishId, d.Quantity));
                    dishOrder.TryAdd(d.DishId, dishOrder.Count);
                }
            }
            // Tên khách / điểm giao / món – một lần cho cả tuần.
            var cusIds = facts.Select(f => f.CustomerId).Distinct().ToList();
            var customers = (await db.Customer.AsNoTracking().Where(c => cusIds.Contains(c.Id)).Select(c => new { c.Id, Name = c.DisplayName ?? c.Name, c.BranchId }).ToListAsync()).ToDictionary(c => c.Id);
            var locIds = facts.Where(f => f.LocationId != null).Select(f => f.LocationId!.Value).Distinct().ToList();
            var locations = (await db.CustomerDeliveryLocation.AsNoTracking().Where(l => locIds.Contains(l.Id)).Select(l => new { l.Id, l.Name }).ToListAsync()).ToDictionary(l => l.Id, l => l.Name);
            string CusName(Guid id) => customers.GetValueOrDefault(id)?.Name ?? string.Empty;
            string LocName(Guid? id) => id is { } x ? locations.GetValueOrDefault(x) ?? string.Empty : "Không có điểm giao";

            facts = [.. facts.Where(f => request.BranchId == null || customers.GetValueOrDefault(f.CustomerId)?.BranchId == request.BranchId)];
            model.ListCustomerOption = [.. facts.Select(f => f.CustomerId).Distinct().Select(id => new OrderWeekMealsCustomerOptionModel { CustomerId = id, Name = CusName(id) })
                .OrderBy(c => c.Name, StringComparer.CurrentCulture)];
            model.ListMealType = [.. facts.Select(f => f.Meal).Distinct().OrderBy(MealRank).Select(m => new OrderWeekMealTypeModel { Code = m, Name = MenuService.MealName(m) })];
            string meal0 = (request.MealType ?? string.Empty).Trim().ToUpperInvariant();
            string q = CommonService.Fold(request.Search ?? string.Empty).Trim();
            // Lọc phạm vi (khách, bữa, tìm) → chỉ số "chưa xác nhận" tính trên phạm vi này; sau đó lọc trạng thái + menu khác mặc định cho bảng.
            var scope = facts.Where(f => (request.CustomerId == null || f.CustomerId == request.CustomerId) && (meal0.Length == 0 || f.Meal == meal0)
                && (q.Length == 0 || CommonService.Fold(CusName(f.CustomerId) + " " + LocName(f.LocationId)).Contains(q, StringComparison.Ordinal))).ToList();
            var unconf = scope.Where(f => f.Unconfirmed).ToList();
            model.UnconfirmedPortions = unconf.Sum(f => f.Quantity);
            model.UnconfirmedPoints = unconf.Select(f => (f.CustomerId, f.LocationId)).Distinct().Count();
            var rows = scope.Where(f => (request.WithUnconfirmed || !f.Unconfirmed) && (!request.OnlyExtra || !f.IsDefault)).ToList();
            var lineIds = rows.Select(f => f.LineId).ToHashSet();
            var dishRows = dishes.Where(d => lineIds.Contains(d.LineId)).ToList();

            model.TotalPortions = rows.Sum(f => f.Quantity);
            // Mockup MKT: dưới tên ngày "Đã chốt / Còn sửa được" (giờ chốt chung CutoffOf) + thẻ Tổng suất kèm số tuần trước (cùng phạm vi khách / bữa / chi nhánh / trạng thái; có ô tìm hoặc chỉ menu khác thì không so).
            model.ListDayLocked = [.. model.ListDate.Select(IsAfterCutoff)];
            if (q.Length == 0 && !request.OnlyExtra)
            {
                model.PreviousWeekTotal = await PreviousWeekTotalAsync(db, monday.AddDays(-7), request.WithUnconfirmed ? statuses : WeekMealsConfirmed, request.CustomerId, meal0, request.BranchId);
            }
            model.ExtraOrderPortions = rows.Where(f => f.ExtraOrder).Sum(f => f.Quantity);
            model.CustomerCount = rows.Select(f => f.CustomerId).Distinct().Count();
            model.PointCount = rows.Select(f => (f.CustomerId, f.LocationId)).Distinct().Count();
            var noDish = rows.Where(f => f.NoDish).GroupBy(f => (f.Meal, f.Day)).OrderBy(g => g.Key.Day).ThenBy(g => MealRank(g.Key.Meal)).ToList();
            model.NoDishMeals = noDish.Count;
            model.NoDishPortions = noDish.Sum(g => g.Sum(f => f.Quantity));
            model.NoDishText = noDish.Count == 0 ? null : string.Join(" · ", noDish.Take(2).Select(g => $"{MenuService.MealName(g.Key.Meal)} {DayCodes[g.Key.Day]} {monday.AddDays(g.Key.Day):dd/MM}"))
                + (noDish.Count > 2 ? $" và {noDish.Count - 2} bữa khác" : string.Empty);

            List<OrderWeekMealsMenuModel> Menus(IEnumerable<WmFact> cell) => [.. cell.GroupBy(f => f.MenuKey).Select(g =>
            {
                var ids = g.Select(f => f.LineId).ToHashSet();
                return new OrderWeekMealsMenuModel
                {
                    SetId = g.First().SetId, Name = g.First().SetName, IsDefault = g.First().IsDefault, Quantity = g.Sum(f => f.Quantity),
                    ListDish = [.. dishRows.Where(d => ids.Contains(d.LineId)).Select(d => d.DishId).Distinct().OrderBy(d => dishOrder.GetValueOrDefault(d)).Select(d => d.ToString())],
                };
            }).OrderBy(m => !m.IsDefault).ThenByDescending(m => m.Quantity)];

            // Tên món, nhóm món.
            var dishIds = dishRows.Select(d => d.DishId).Distinct().ToList();
            var dishInfo = (await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).Select(d => new { d.Id, d.Name, d.DishCategoryId }).ToListAsync()).ToDictionary(d => d.Id);
            var catIds = dishInfo.Values.Where(d => d.DishCategoryId != null).Select(d => d.DishCategoryId!.Value).Distinct().ToList();
            var cats = (await db.DishCategory.AsNoTracking().Where(c => catIds.Contains(c.Id)).Select(c => new { c.Id, c.Name }).ToListAsync()).ToDictionary(c => c.Id, c => c.Name);
            string DishName(Guid id) => dishInfo.GetValueOrDefault(id)?.Name ?? string.Empty;

            foreach (var g in rows.GroupBy(f => f.Meal).OrderBy(g => MealRank(g.Key)))
            {
                var mm = new OrderWeekMealsMealModel { MealType = g.Key, MealName = MenuService.MealName(g.Key), Total = g.Sum(f => f.Quantity) };
                for (int i = 0; i < 7; i++)
                {
                    var cell = g.Where(f => f.Day == i).ToList();
                    var dm = new OrderWeekMealsMealDayModel
                    {
                        Date = monday.AddDays(i), Total = cell.Sum(f => f.Quantity), ExtraOrder = cell.Where(f => f.ExtraOrder).Sum(f => f.Quantity), NoServe = noServe[i].Contains(g.Key),
                        NoDish = cell.Any(f => f.NoDish), NoDishQuantity = cell.Where(f => f.NoDish).Sum(f => f.Quantity), ListMenu = Menus(cell.Where(f => !f.NoDish)),
                    };
                    dm.ListMenu.ForEach(m => m.ListDish = [.. m.ListDish.Select(id => DishName(Guid.Parse(id)))]);
                    mm.ListDay.Add(dm);
                }
                model.ListMeal.Add(mm);
            }

            var rank = dishOrder;
            foreach (var g in dishRows.GroupBy(d => dishInfo.GetValueOrDefault(d.DishId)?.DishCategoryId).OrderBy(g => g.Min(d => rank.GetValueOrDefault(d.DishId))))
            {
                var dg = new OrderWeekMealsDishGroupModel { Name = g.Key is { } c ? cats.GetValueOrDefault(c) ?? "Món khác" : "Món khác" };
                foreach (var d in g.GroupBy(x => x.DishId))
                {
                    var qty = Enumerable.Range(0, 7).Select(i => d.Where(x => x.Day == i).Sum(x => x.Quantity)).ToList();
                    dg.ListDish.Add(new OrderWeekMealsDishModel { DishId = d.Key, Name = DishName(d.Key), ListQuantity = qty, Total = qty.Sum() });
                }
                dg.ListDish = [.. dg.ListDish.OrderByDescending(x => x.Total).ThenBy(x => x.Name, StringComparer.CurrentCulture)];
                model.ListDishGroup.Add(dg);
            }

            foreach (var c in rows.GroupBy(f => f.CustomerId).OrderBy(g => CusName(g.Key), StringComparer.CurrentCulture))
            {
                var cm = new OrderWeekMealsCustomerModel
                {
                    CustomerId = c.Key, Name = CusName(c.Key), Total = c.Sum(f => f.Quantity),
                    ListQuantity = [.. Enumerable.Range(0, 7).Select(i => c.Where(f => f.Day == i).Sum(f => f.Quantity))],
                };
                foreach (var p in c.GroupBy(f => f.LocationId).OrderBy(g => LocName(g.Key), StringComparer.CurrentCulture))
                {
                    var pm = new OrderWeekMealsPointModel { DeliveryLocationId = p.Key ?? Guid.Empty, Name = LocName(p.Key), Total = p.Sum(f => f.Quantity), Unconfirmed = p.Any(f => f.Unconfirmed) };
                    foreach (var m in p.GroupBy(f => f.Meal).OrderBy(g => MealRank(g.Key)))
                    {
                        var ml = new OrderWeekMealsPointMealModel { MealType = m.Key, MealName = MenuService.MealName(m.Key), Total = m.Sum(f => f.Quantity) };
                        for (int i = 0; i < 7; i++)
                        {
                            var cell = m.Where(f => f.Day == i).ToList();
                            ml.ListCell.Add(new OrderWeekMealsPointCellModel
                            {
                                Date = monday.AddDays(i), Quantity = cell.Sum(f => f.Quantity), ExtraOrder = cell.Where(f => f.ExtraOrder).Sum(f => f.Quantity),
                                Unconfirmed = cell.Any(f => f.Unconfirmed), NoDish = cell.Any(f => f.NoDish),
                                ListMenu = [.. Menus(cell.Where(f => !f.NoDish)).Select(x => { x.ListDish = []; return x; })],
                            });
                        }
                        pm.ListMeal.Add(ml);
                    }
                    cm.ListPoint.Add(pm);
                }
                model.ListCustomer.Add(cm);
            }
            return Result<OrderWeekMealsModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
        }

        /// <summary>MKT-4: Excel bảng tuần đang xem (cùng bộ lọc) – 3 trang: Bữa và món, Theo món, Theo khách hàng; in A3 ngang, vừa một trang ngang.</summary>
        public async Task<IResult<FileContentModel>> ExportWeekMeals(OrderWeekMealsRequest request)
        {
            var res = await GetWeekMeals(request);
            var m = res.Data!;
            using var wb = new XLWorkbook();
            string[] days = [.. m.ListDate.Select((d, i) => $"{DayCodes[i]} {d:dd/MM}")];
            string title = $"Đơn hàng tuần {m.WeekStart:dd/MM} – {m.WeekStart.AddDays(6):dd/MM/yyyy}"
                + (request.OnlyExtra ? " · chỉ menu khác mặc định" : string.Empty) + (request.WithUnconfirmed ? string.Empty : " · chỉ suất đã xác nhận");
            IXLWorksheet Sheet(string name, string first)
            {
                var ws = wb.Worksheets.Add(name);
                ws.Cell(1, 1).Value = title;
                ws.Cell(1, 1).Style.Font.Bold = true;
                ws.Cell(1, 1).Style.Font.FontSize = 13;
                ws.Cell(3, 1).Value = first;
                for (int i = 0; i < 7; i++) ws.Cell(3, 2 + i).Value = days[i];
                ws.Cell(3, 9).Value = "Cả tuần";
                var h = ws.Range(3, 1, 3, 9);
                h.Style.Font.Bold = true;
                h.Style.Fill.BackgroundColor = XLColor.FromHtml("#EFF5E5");
                ws.PageSetup.PaperSize = XLPaperSize.A3Paper;
                ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
                ws.PageSetup.FitToPages(1, 0);
                ws.SheetView.FreezeRows(3);
                return ws;
            }
            static void Finish(IXLWorksheet ws, int last)
            {
                ws.Range(3, 1, Math.Max(3, last), 9).Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                ws.Range(3, 1, Math.Max(3, last), 9).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                ws.Range(4, 2, Math.Max(4, last), 9).Style.NumberFormat.Format = "#,##0";
                ws.Column(1).Width = 42;
                for (int c = 2; c <= 8; c++) ws.Column(c).Width = 30;
                ws.Column(9).Width = 12;
                ws.Range(4, 1, Math.Max(4, last), 9).Style.Alignment.WrapText = true;
                ws.Range(4, 1, Math.Max(4, last), 9).Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
            }
            string MenuText(OrderWeekMealsMenuModel x) => (x.Name ?? string.Join(" · ", x.ListDish)) + (x.IsDefault ? string.Empty : " (menu khác)") + ": " + DeliveryRules.Num(x.Quantity);

            var s1 = Sheet("Bữa và món", "Bữa");
            int r = 4;
            foreach (var meal in m.ListMeal)
            {
                s1.Cell(r, 1).Value = meal.MealName;
                s1.Cell(r, 1).Style.Font.Bold = true;
                for (int i = 0; i < 7; i++)
                {
                    var d = meal.ListDay[i];
                    var lines = new List<string> { d.NoServe && d.Total == 0 ? "Không phục vụ" : DeliveryRules.Num(d.Total) + " suất" + (d.ExtraOrder > 0 ? $" (phát sinh {DeliveryRules.Num(d.ExtraOrder)})" : string.Empty) };
                    if (d.NoDish) lines.Add($"Chưa có món: {DeliveryRules.Num(d.NoDishQuantity)} suất");
                    foreach (var x in d.ListMenu) lines.Add(MenuText(x) + (x.Name != null && x.ListDish.Count > 0 ? " – " + string.Join(", ", x.ListDish) : string.Empty));
                    s1.Cell(r, 2 + i).Value = string.Join("\n", lines);
                    if (d.NoDish) s1.Cell(r, 2 + i).Style.Font.FontColor = XLColor.FromHtml("#C62828");
                }
                s1.Cell(r, 9).Value = meal.Total;
                r++;
            }
            s1.Cell(r, 1).Value = "Tổng suất";
            for (int i = 0; i < 7; i++) s1.Cell(r, 2 + i).Value = m.ListMeal.Sum(x => x.ListDay[i].Total);
            s1.Cell(r, 9).Value = m.TotalPortions;
            s1.Row(r).Style.Font.Bold = true;
            Finish(s1, r);

            var s2 = Sheet("Theo món", "Món ăn");
            r = 4;
            foreach (var g in m.ListDishGroup)
            {
                s2.Cell(r, 1).Value = $"{g.Name} · {g.ListDish.Count} món";
                s2.Range(r, 1, r, 9).Style.Font.Bold = true;
                s2.Range(r, 1, r, 9).Style.Fill.BackgroundColor = XLColor.FromHtml("#F6F8F4");
                r++;
                foreach (var d in g.ListDish)
                {
                    s2.Cell(r, 1).Value = d.Name;
                    for (int i = 0; i < 7; i++) if (d.ListQuantity[i] != 0) s2.Cell(r, 2 + i).Value = d.ListQuantity[i];
                    s2.Cell(r, 9).Value = d.Total;
                    r++;
                }
            }
            Finish(s2, r - 1);

            var s3 = Sheet("Theo khách hàng", "Khách hàng / điểm giao / bữa");
            r = 4;
            foreach (var c in m.ListCustomer)
            {
                s3.Cell(r, 1).Value = $"{c.Name} · {c.ListPoint.Count} điểm";
                for (int i = 0; i < 7; i++) s3.Cell(r, 2 + i).Value = c.ListQuantity[i];
                s3.Cell(r, 9).Value = c.Total;
                s3.Range(r, 1, r, 9).Style.Font.Bold = true;
                s3.Range(r, 1, r, 9).Style.Fill.BackgroundColor = XLColor.FromHtml("#F6F8F4");
                r++;
                foreach (var p in c.ListPoint)
                {
                    foreach (var ml in p.ListMeal)
                    {
                        s3.Cell(r, 1).Value = $"   {p.Name} · {ml.MealName}" + (p.Unconfirmed ? " (còn suất chưa xác nhận)" : string.Empty);
                        for (int i = 0; i < 7; i++)
                        {
                            var x = ml.ListCell[i];
                            if (x.Quantity == 0) continue;
                            var parts = new List<string> { DeliveryRules.Num(x.Quantity) };
                            if (x.NoDish) parts.Add("Chưa có món");
                            parts.AddRange(x.ListMenu.Where(y => !y.IsDefault || x.ListMenu.Count > 1).Select(MenuText));
                            if (x.ExtraOrder > 0) parts.Add($"phát sinh {DeliveryRules.Num(x.ExtraOrder)}");
                            s3.Cell(r, 2 + i).Value = string.Join("\n", parts);
                        }
                        s3.Cell(r, 9).Value = ml.Total;
                        r++;
                    }
                }
            }
            Finish(s3, r - 1);
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return Result<FileContentModel>.Success(new FileContentModel
            {
                Content = ms.ToArray(), ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", FileName = $"Don-hang-tuan-{m.WeekStart:yyyy-MM-dd}.xlsx",
            }, ConstantHelper.Message.GetAllSuccessfully);
        }

        private static int MealRank(string meal) => Array.IndexOf(MealOrder, meal) is var i && i >= 0 ? i : MealOrder.Length;
    }
}
