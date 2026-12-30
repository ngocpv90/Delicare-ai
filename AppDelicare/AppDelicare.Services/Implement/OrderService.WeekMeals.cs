using System.Globalization;
using System.Net;
using ClosedXML.Excel;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// MKT-4 (D-227 k), DHN-1 (D-233 h, k, l): Đơn hàng theo ngày – bảng Tuần. Món từng dòng đơn theo <b>cùng hàm món sau đổi</b> của kế hoạch sản xuất
    /// (<see cref="ProductionRules.DishDemandsFullAsync"/>); tên món chính, cờ khác thực đơn cùng cách với Kế hoạch tuần và danh sách Ngày.
    /// Đơn phát sinh tính vào tổng (nhãn riêng), đơn hủy không tính. Chỉ xem – không trả thành tiền.
    /// </summary>
    public partial class OrderService
    {
        private static readonly string[] WeekMealsConfirmed = [OrderStatus.Confirmed, OrderStatus.Locked, OrderStatus.InProduction, OrderStatus.Delivered, OrderStatus.Reconciled];
        private static readonly string[] WeekMealsUnconfirmed = [OrderStatus.Draft, OrderStatus.Submitted];
        private static readonly string[] MealOrder = ["SANG", "TRUA", "TOI", "DEM"];

        /// <summary>D-233 (f, k): mã lọc Tình trạng của bảng Tuần.</summary>
        private static readonly (string Code, string Name)[] WmFilters =
            [("", "Mọi suất"), ("WAIT", "Chưa xác nhận"), ("NONE", "Chưa có số"), ("APPR", "Chờ duyệt"), ("OTHER", "Khác thực đơn chính"), ("EXTRA", "Đơn phát sinh")];

        private sealed record WmFact(int Day, Guid? LineId, Guid OrderId, Guid CustomerId, Guid? LocationId, string Meal, Guid? MenuId, int OptionNo, MenuOptionModel? Option, bool Other,
            decimal Quantity, bool ExtraOrder, bool Unconfirmed, bool NoDish, bool NotCooked)
        {
            /// <summary>Ô chưa có đơn (Quantity = 0).</summary>
            public bool NoNumber { get; init; }
            public bool Pending { get; init; }
            public decimal? PendingQuantity { get; init; }

            public bool Is(string filter) => filter switch
            {
                "WAIT" => Unconfirmed && !Pending, "NONE" => NoNumber, "APPR" => Pending, "OTHER" => Other, "EXTRA" => ExtraOrder, _ => true,
            };
        }

        private sealed record WmDish(int Day, Guid LineId, Guid DishId, decimal Quantity);

        private sealed record WmDay(int Day, List<ProductionRules.DishDemand> Demands, List<Order> Orders, HashSet<Guid> Skipped, List<OrderLine> Lines, List<MenuLine> MenuLines);

        private sealed record WmOrder(int Day, Guid? DeliveryLocationId, string? Status);

        /// <summary>Đơn của tuần + suất từng dòng đơn, món bếp nấu sau khi áp đổi món đã duyệt – cùng hàm với kế hoạch sản xuất.</summary>
        private async Task<(List<WmOrder> WithOrders, List<WmDay> PerDay)> WeekMealDaysAsync(DatabaseContext db, DateTime monday, List<DateTime> days, string[] statuses)
        {
            DateTime end = monday.AddDays(7);
            var withOrders = (await db.Order.AsNoTracking().Where(o => !o.IsDeleted && o.MealDate >= monday && o.MealDate < end)
                .Select(o => new { o.MealDate, o.DeliveryLocationId, o.Status }).ToListAsync()).Select(o => new WmOrder((o.MealDate.Date - monday).Days, o.DeliveryLocationId, o.Status)).ToList();
            var perDay = new List<WmDay>();
            foreach (int i in withOrders.Where(o => o.Status != OrderStatus.Cancelled).Select(o => o.Day).Distinct().Order())
            {
                var r = await ProductionRules.DishDemandsFullAsync(db, days[i], statuses, _rules);
                perDay.Add(new WmDay(i, r.Demands, r.Orders, [.. r.Skipped.Select(l => l.Id)], r.Lines, r.MenuLines));
            }
            return (withOrders, perDay);
        }

        public async Task<IResult<OrderWeekMealsModel>> GetWeekMeals(OrderWeekMealsRequest request)
        {
            var db = _unitOfWork.DbContext;
            DateTime monday = MondayOf(request.WeekStart == default ? _clock.Today : request.WeekStart), end = monday.AddDays(7);
            var days = Enumerable.Range(0, 7).Select(i => monday.AddDays(i)).ToList();
            var model = new OrderWeekMealsModel { WeekStart = monday, Now = _clock.Now };
            var noServeOf = new Dictionary<DateTime, HashSet<string>>();
            string[] statuses = [.. WeekMealsConfirmed, .. WeekMealsUnconfirmed];
            // Hai phần độc lập, chỉ đọc, chạy song song (cùng cách danh sách Kế hoạch tuần đang dùng: phần thứ hai ở scope riêng, kết nối riêng).
            var scopes = _services.GetService<IServiceScopeFactory>();
            using var scope = scopes?.CreateScope();
            var daysTask = scope != null ? WeekMealDaysAsync(scope.ServiceProvider.GetRequiredService<IUnitOfWork>().DbContext, monday, days, statuses) : null;
            OrderWeekOverviewModel ov;
            HashSet<Guid> off;
            try
            {
                // Bảng bước 2 của Kế hoạch tuần + suất ngoài bảng đó: đúng hai hàm bước 4 đang dùng (D-232 n) – tổng tuần đối chiếu được với Kế hoạch tuần, điểm chưa có đơn lấy theo hợp đồng.
                ov = (await WeekOverviewCoreAsync(new OrderWeekOverviewRequest { WeekStart = monday, BranchId = request.BranchId }, null, true, true, noServeOf)).Data!;
                off = (await OffBoardAsync(monday, ov, null)).ListReason.SelectMany(r => r.ListOrder).Select(o => o.OrderId).ToHashSet();
            }
            finally
            {
                if (daysTask != null)
                {
                    await Task.WhenAny(daysTask); // không hủy scope khi nhánh còn chạy
                }
            }
            var noServe = days.Select(d => noServeOf[d]).ToList();
            var (withOrders, perDay) = await (daysTask ?? WeekMealDaysAsync(db, monday, days, statuses));
            var maps = await MenuOptionRules.ForDaysAsync(db, perDay.SelectMany(p => p.Lines).Where(l => l.MenuId != null).Select(l => l.MenuId!.Value), days, true);
            var orderIds = perDay.SelectMany(p => p.Orders).Select(o => o.Id).ToList();
            var openOrders = (await db.ApprovalRequest.AsNoTracking()
                .Where(a => !a.IsDeleted && a.BusinessId != null && ApprovalRequestService.OpenStatuses.Contains(a.RequestStatus) && db.Order.Any(o => o.Id == a.BusinessId && o.MealDate >= monday && o.MealDate < end))
                .Select(a => a.BusinessId!.Value).ToListAsync()).ToHashSet();
            var pendingMeals = openOrders.Count == 0 ? [] : await PendingMealChangesAsync(db, [.. orderIds.Where(openOrders.Contains)]);
            var facts = new List<WmFact>();
            var dishes = new List<WmDish>();
            var dishOrder = new Dictionary<Guid, int>();
            foreach (var (day, demands, dayOrders, skipped, lines, menuLines) in perDay)
            {
                var orders = dayOrders.ToDictionary(o => o.Id);
                foreach (var line in lines)
                {
                    if (!orders.TryGetValue(line.OrderId, out var order))
                    {
                        continue;
                    }
                    string meal = ProductionRules.OptionKey.Meal(line.MealType);
                    var options = MenuOptionRules.Of(maps[days[day]], line.MenuId, meal);
                    int first = options.Count == 0 ? 1 : options.Min(o => o.OptionNo), opt = line.MenuOptionNo ?? first;
                    var o = options.FirstOrDefault(x => x.OptionNo == opt);
                    bool notCooked = skipped.Contains(line.Id);
                    facts.Add(new WmFact(day, line.Id, order.Id, order.CustomerId, order.DeliveryLocationId, meal, line.MenuId, opt, o, opt != first && MenuOptionNeedsApproval(meal, opt, o), line.Quantity,
                        order.ExtraReasonCode != null, WeekMealsUnconfirmed.Contains(order.Status), notCooked || o == null, notCooked));
                }
                // Số đang chờ duyệt theo bữa (sau giờ chốt); yêu cầu khác (lệch số, vượt công nợ…) báo "Chờ duyệt" cho cả đơn.
                foreach (var order in dayOrders.Where(o => openOrders.Contains(o.Id)))
                {
                    var changes = pendingMeals.GetValueOrDefault(order.Id) ?? [];
                    for (int k = 0; k < facts.Count; k++)
                    {
                        if (facts[k].OrderId == order.Id && (changes.Count == 0 || changes.Any(x => x.MealType == facts[k].Meal)))
                        {
                            facts[k] = facts[k] with { Pending = true, PendingQuantity = changes.Where(x => x.MealType == facts[k].Meal).Select(x => (decimal?)x.New).FirstOrDefault() };
                        }
                    }
                    facts.AddRange(changes.Where(x => !facts.Any(f => f.OrderId == order.Id && f.Meal == x.MealType)).Select(x => new WmFact(day, null, order.Id, order.CustomerId, order.DeliveryLocationId, x.MealType, null, 1, null, false,
                        0m, order.ExtraReasonCode != null, WeekMealsUnconfirmed.Contains(order.Status), false, false) { Pending = true, PendingQuantity = x.New }).ToList());
                }
                foreach (var d in demands)
                {
                    dishes.Add(new WmDish(day, d.OrderLineId, d.DishId, d.Quantity));
                    dishOrder.TryAdd(d.DishId, dishOrder.Count);
                }
            }
            // Điểm còn hợp đồng mà chưa có đơn, ngày còn sửa được → "Chưa có số" (cùng nghĩa với danh sách Ngày; đơn đã hủy không nhắc lại).
            var touched = withOrders.Where(o => o.DeliveryLocationId != null).Select(o => (o.Day, o.DeliveryLocationId!.Value)).ToHashSet();
            for (int i = 0; i < 7; i++)
            {
                if (IsAfterCutoff(days[i]))
                {
                    continue;
                }
                foreach (var c in ov.ListCustomer)
                {
                    foreach (var p in c.ListPoint.Where(p => p.ListCell[i].Status == CellNone && !touched.Contains((i, p.DeliveryLocationId))))
                    {
                        facts.AddRange(p.ListMealRow.Select(m => ProductionRules.OptionKey.Meal(m.MealType)).Distinct().Where(m => m.Length > 0 && !noServe[i].Contains(m))
                            .Select(m => new WmFact(i, null, Guid.Empty, c.CustomerId, p.DeliveryLocationId, m, null, 1, null, false, 0m, false, false, false, false) { NoNumber = true }));
                    }
                }
            }
            // Tên khách / điểm giao / món – một lần cho cả tuần.
            var cusIds = facts.Select(f => f.CustomerId).Distinct().ToList();
            var customers = (await db.Customer.AsNoTracking().Where(c => cusIds.Contains(c.Id)).Select(c => new { c.Id, Name = c.DisplayName ?? c.Name, c.BranchId }).ToListAsync()).ToDictionary(c => c.Id);
            var locIds = facts.Where(f => f.LocationId != null).Select(f => f.LocationId!.Value).Distinct().ToList();
            var locations = (await db.CustomerDeliveryLocation.AsNoTracking().Where(l => locIds.Contains(l.Id)).Select(l => new { l.Id, l.Name }).ToListAsync()).ToDictionary(l => l.Id, l => l.Name);
            string CusName(Guid id) => customers.GetValueOrDefault(id)?.Name ?? "Khách đã xóa";
            string LocName(Guid? id) => id is { } x ? locations.GetValueOrDefault(x) ?? "Không có điểm giao" : "Không có điểm giao";

            facts = [.. facts.Where(f => request.BranchId == null || customers.GetValueOrDefault(f.CustomerId)?.BranchId == request.BranchId)];
            model.WeekTotal = facts.Sum(f => f.Quantity);
            model.OffPortions = facts.Where(f => off.Contains(f.OrderId)).Sum(f => f.Quantity);
            model.SuggestedPortions = ov.ListPart.Where(p => p.Suggested).Sum(p => p.Quantity);
            model.PreviousWeekTotal = await PreviousWeekTotalAsync(db, monday.AddDays(-7), statuses, request.BranchId);
            model.ListDay = [.. days.Select((d, i) => new OrderWeekMealsDayModel
            {
                Date = d, CutoffAt = CutoffOf(d), Quantity = facts.Where(f => f.Day == i).Sum(f => f.Quantity), NoServe = MenuSetRules.Meals.All(noServe[i].Contains),
                Delivered = withOrders.Any(o => o.Day == i && o.Status != OrderStatus.Cancelled) && withOrders.Where(o => o.Day == i && o.Status != OrderStatus.Cancelled).All(o => o.Status is OrderStatus.Delivered or OrderStatus.Reconciled),
            })];
            model.ListFilter = [.. WmFilters.Select(w => new OrderWeekMealsFilterModel { Code = w.Code, Name = w.Name, PointCount = facts.Where(f => f.Is(w.Code)).Select(f => (f.CustomerId, f.LocationId)).Distinct().Count() })];
            model.ListMealType = [.. facts.Select(f => f.Meal).Distinct().OrderBy(MealRank).Select(m => new OrderWeekMealTypeModel { Code = m, Name = MenuService.MealName(m) })];

            string meal0 = (request.MealType ?? string.Empty).Trim().ToUpperInvariant(), filter = (request.Filter ?? string.Empty).Trim().ToUpperInvariant();
            string q = CommonService.Fold(request.Search ?? string.Empty).Trim();
            var rows = facts.Where(f => f.Is(filter) && (request.CustomerId == null || f.CustomerId == request.CustomerId) && (meal0.Length == 0 || f.Meal == meal0)
                && (q.Length == 0 || CommonService.Fold(CusName(f.CustomerId) + " " + LocName(f.LocationId)).Contains(q, StringComparison.Ordinal))).ToList();
            var lineIds = rows.Where(f => f.LineId != null).Select(f => f.LineId!.Value).ToHashSet();
            var dishRows = dishes.Where(d => lineIds.Contains(d.LineId)).ToList();
            var dishOfLine = dishRows.ToLookup(d => d.LineId, d => d.DishId);

            model.TotalPortions = rows.Sum(f => f.Quantity);
            var noDish = rows.Where(f => f.NotCooked).ToList();
            model.NoDishPortions = noDish.Sum(f => f.Quantity);
            model.ListNoDish = [.. noDish.Select(f => (f.Day, f.Meal)).Distinct().OrderBy(x => MealRank(x.Meal)).ThenBy(x => x.Day).Select(x => $"{MenuService.MealName(x.Meal)} {DayCodes[x.Day]}")];

            // Tên món, nhóm món.
            var dishIds = dishRows.Select(d => d.DishId).Distinct().ToList();
            var dishInfo = (await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).Select(d => new { d.Id, d.Name, d.DishCategoryId }).ToListAsync()).ToDictionary(d => d.Id);
            var catIds = dishInfo.Values.Where(d => d.DishCategoryId != null).Select(d => d.DishCategoryId!.Value).Distinct().ToList();
            var cats = (await db.DishCategory.AsNoTracking().Where(c => catIds.Contains(c.Id)).Select(c => new { c.Id, c.Name }).ToListAsync()).ToDictionary(c => c.Id, c => c.Name);
            string DishName(Guid id) => dishInfo.GetValueOrDefault(id)?.Name ?? string.Empty;

            var menuIndex = new Dictionary<(string Meal, int Day, Guid? MenuId, int OptionNo), int>();
            foreach (var g in rows.GroupBy(f => f.Meal).OrderBy(g => MealRank(g.Key)))
            {
                var mm = new OrderWeekMealsMealModel { MealType = g.Key, MealName = MenuService.MealName(g.Key), Total = g.Sum(f => f.Quantity) };
                var byDay = g.ToLookup(f => f.Day);
                for (int i = 0; i < 7; i++)
                {
                    var cell = byDay[i].ToList();
                    var dm = new OrderWeekMealsMealDayModel
                    {
                        Date = days[i], Total = cell.Sum(f => f.Quantity), ExtraOrder = cell.Where(f => f.ExtraOrder).Sum(f => f.Quantity), NoServe = noServe[i].Contains(g.Key),
                        NoDish = cell.Any(f => f.NoDish), NoDishQuantity = cell.Where(f => f.NoDish).Sum(f => f.Quantity),
                    };
                    foreach (var x in cell.Where(f => f.Quantity > 0 && f.Option != null).GroupBy(f => (f.MenuId, f.OptionNo)).OrderBy(x => x.Key.OptionNo).ThenByDescending(x => x.Sum(f => f.Quantity)))
                    {
                        var o = x.First().Option!;
                        menuIndex[(g.Key, i, x.Key.MenuId, x.Key.OptionNo)] = dm.ListMenu.Count;
                        dm.ListMenu.Add(new OrderWeekMealsMenuModel
                        {
                            OptionNo = x.Key.OptionNo, Name = o.OptionName ?? o.SetName ?? MenuService.OptionName(g.Key, x.Key.OptionNo), MainName = MainTextOf(o), OtherMenu = x.First().Other, Quantity = x.Sum(f => f.Quantity),
                            ListDish = [.. x.SelectMany(f => dishOfLine[f.LineId!.Value]).Distinct().OrderBy(d => dishOrder.GetValueOrDefault(d)).Select(DishName)],
                        });
                    }
                    mm.ListDay.Add(dm);
                }
                model.ListMeal.Add(mm);
            }

            foreach (var g in dishRows.GroupBy(d => dishInfo.GetValueOrDefault(d.DishId)?.DishCategoryId).OrderBy(g => GroupRank(g.Key is { } k ? cats.GetValueOrDefault(k) : null)).ThenBy(g => g.Min(d => dishOrder.GetValueOrDefault(d.DishId))))
            {
                var dg = new OrderWeekMealsDishGroupModel { Name = g.Key is { } c ? cats.GetValueOrDefault(c) ?? "Món khác" : "Món khác" };
                foreach (var d in g.GroupBy(x => x.DishId))
                {
                    var qty = new decimal[7];
                    foreach (var x in d) qty[x.Day] += x.Quantity;
                    dg.ListDish.Add(new OrderWeekMealsDishModel { DishId = d.Key, Name = DishName(d.Key), ListQuantity = [.. qty], Total = qty.Sum() });
                }
                dg.ListDish = [.. dg.ListDish.OrderByDescending(x => x.Total).ThenBy(x => x.Name, StringComparer.CurrentCulture)];
                model.ListDishGroup.Add(dg);
            }

            foreach (var c in rows.GroupBy(f => f.CustomerId).OrderBy(g => CusName(g.Key), StringComparer.CurrentCulture))
            {
                var cusDay = c.ToLookup(f => f.Day);
                var cm = new OrderWeekMealsCustomerModel
                {
                    CustomerId = c.Key, Name = CusName(c.Key), Total = c.Sum(f => f.Quantity),
                    ListDay = [.. Enumerable.Range(0, 7).Select(i => new OrderWeekMealsSumCellModel
                    {
                        Quantity = cusDay[i].Sum(f => f.Quantity), Unconfirmed = cusDay[i].Any(f => f.Unconfirmed), NoNumber = cusDay[i].Any(f => f.NoNumber), Pending = cusDay[i].Any(f => f.Pending),
                    })],
                };
                foreach (var p in c.GroupBy(f => f.LocationId).OrderBy(g => LocName(g.Key), StringComparer.CurrentCulture))
                {
                    var pm = new OrderWeekMealsPointModel { DeliveryLocationId = p.Key ?? Guid.Empty, Name = LocName(p.Key), Total = p.Sum(f => f.Quantity), UnconfirmedDays = p.Where(f => f.Unconfirmed).Select(f => f.Day).Distinct().Count() };
                    foreach (var m in p.GroupBy(f => f.Meal).OrderBy(g => MealRank(g.Key)))
                    {
                        var byDay = m.ToLookup(f => f.Day);
                        pm.ListMeal.Add(new OrderWeekMealsPointMealModel
                        {
                            MealType = m.Key, MealName = MenuService.MealName(m.Key), Total = m.Sum(f => f.Quantity),
                            ListCell = [.. Enumerable.Range(0, 7).Select(i =>
                            {
                                var cell = byDay[i].ToList();
                                return cell.Count == 0 ? null : new OrderWeekMealsPointCellModel
                                {
                                    Quantity = cell.Sum(f => f.Quantity), ExtraOrder = cell.Where(f => f.ExtraOrder).Sum(f => f.Quantity), Unconfirmed = cell.Any(f => f.Unconfirmed), NoNumber = cell.Any(f => f.NoNumber),
                                    Pending = cell.Any(f => f.Pending), PendingQuantity = cell.Select(f => f.PendingQuantity).FirstOrDefault(x => x != null), NoDish = cell.Any(f => f.NoDish),
                                    ListMenu = [.. cell.Where(f => f.Quantity > 0 && f.Option != null).GroupBy(f => menuIndex[(m.Key, i, f.MenuId, f.OptionNo)]).OrderBy(x => x.Key)
                                        .Select(x => new OrderWeekMealsCellMenuModel { Index = x.Key, Quantity = x.Sum(f => f.Quantity) })],
                                };
                            })],
                        });
                    }
                    cm.ListPoint.Add(pm);
                }
                model.ListCustomer.Add(cm);
            }
            return Result<OrderWeekMealsModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
        }

        private static async Task<decimal> PreviousWeekTotalAsync(DatabaseContext db, DateTime start, string[] statuses, Guid? branchId)
        {
            DateTime end = start.AddDays(7);
            return await (from o in db.Order.AsNoTracking()
                          join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                          where !o.IsDeleted && !l.IsDeleted && o.MealDate >= start && o.MealDate < end && statuses.Contains(o.Status!)
                              && (branchId == null || db.Customer.Any(c => c.Id == o.CustomerId && c.BranchId == branchId))
                          select (decimal?)l.Quantity).SumAsync() ?? 0m;
        }

        /// <summary>DHN-1 (D-233 k): Excel bảng Tuần đang xem (cùng bộ lọc, cùng số) – 2 trang: Theo khách hàng (tổng từng bữa ở đầu), Theo món; in A3 ngang, vừa một trang ngang.</summary>
        public async Task<IResult<FileContentModel>> ExportWeekMeals(OrderWeekMealsRequest request)
        {
            var m = (await GetWeekMeals(request)).Data!;
            using var wb = new XLWorkbook();
            string filter = (request.Filter ?? string.Empty).Trim().ToUpperInvariant(), meal0 = (request.MealType ?? string.Empty).Trim().ToUpperInvariant();
            string[] scope = [meal0.Length == 0 ? "" : MenuService.MealName(meal0), filter.Length == 0 ? "" : WmFilters.FirstOrDefault(f => f.Code == filter).Name ?? "", string.IsNullOrWhiteSpace(request.Search) ? "" : $"tìm “{request.Search.Trim()}”"];
            string title = $"Đơn hàng tuần {m.WeekStart:dd/MM} – {m.WeekStart.AddDays(6):dd/MM/yyyy}" + string.Concat(scope.Where(x => x.Length > 0).Select(x => " · " + x));
            string sub = $"Cả tuần {DeliveryRules.Num(m.WeekTotal)} suất" + (m.OffPortions > 0 ? $", gồm {DeliveryRules.Num(m.OffPortions)} ngoài đăng ký" : string.Empty)
                + (m.SuggestedPortions > 0 ? $". Chưa gồm {DeliveryRules.Num(m.SuggestedPortions)} suất gợi ý của điểm chưa có đơn" : string.Empty);
            IXLWorksheet Sheet(string name, string first, int head)
            {
                var ws = wb.Worksheets.Add(name);
                ws.Cell(1, 1).Value = title;
                ws.Cell(1, 1).Style.Font.Bold = true;
                ws.Cell(1, 1).Style.Font.FontSize = 13;
                ws.Cell(2, 1).Value = sub;
                ws.Cell(3, 1).Value = first;
                if (head == 2) ws.Cell(3, 2).Value = "Bữa";
                for (int i = 0; i < 7; i++) ws.Cell(3, head + 1 + i).Value = $"{DayCodes[i]} {m.ListDay[i].Date:dd/MM}";
                ws.Cell(3, head + 8).Value = "Cả tuần";
                var h = ws.Range(3, 1, 3, head + 8);
                h.Style.Font.Bold = true;
                h.Style.Fill.BackgroundColor = XLColor.FromHtml("#EFF5E5");
                h.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.PageSetup.PaperSize = XLPaperSize.A3Paper;
                ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
                ws.PageSetup.FitToPages(1, 0);
                ws.PageSetup.SetRowsToRepeatAtTop(3, 3);
                ws.SheetView.FreezeRows(3);
                return ws;
            }
            static void Finish(IXLWorksheet ws, int last, int head)
            {
                last = Math.Max(4, last);
                ws.Range(3, 1, last, head + 8).Style.Border.InsideBorder = XLBorderStyleValues.Hair;
                ws.Range(3, 1, last, head + 8).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                ws.Range(4, head + 1, last, head + 8).Style.NumberFormat.Format = "#,##0";
                ws.Range(4, 1, last, head + 8).Style.Alignment.WrapText = true;
                ws.Range(4, 1, last, head + 8).Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
                ws.Range(4, head + 1, last, head + 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                ws.Column(1).Width = 38;
                if (head == 2) ws.Column(2).Width = 8;
                for (int c = head + 1; c <= head + 7; c++) ws.Column(c).Width = 26;
                ws.Column(head + 8).Width = 12;
            }

            var s1 = Sheet("Theo khách hàng", "Khách hàng, điểm giao", 2);
            int r = 4;
            // Mỗi bữa hai hàng: số (kiểu số, cộng được trong Excel) rồi tên món chính và tình trạng.
            void Pair(string name, string meal, decimal total, Func<int, (decimal Qty, bool Italic, List<string> Notes, bool Bad)> cell, bool bold)
            {
                s1.Cell(r, 1).Value = name;
                s1.Cell(r, 2).Value = meal;
                bool notes = false;
                for (int i = 0; i < 7; i++)
                {
                    var x = cell(i);
                    if (x.Qty != 0) s1.Cell(r, 3 + i).Value = x.Qty;
                    if (x.Italic) s1.Cell(r, 3 + i).Style.Font.Italic = true;
                    if (x.Notes.Count > 0)
                    {
                        notes = true;
                        s1.Cell(r + 1, 3 + i).Value = string.Join("\n", x.Notes);
                        s1.Cell(r + 1, 3 + i).Style.Font.FontSize = 9;
                        s1.Cell(r + 1, 3 + i).Style.Font.FontColor = XLColor.FromHtml(x.Bad ? "#B3281D" : "#5B6670");
                    }
                }
                s1.Cell(r, 10).Value = total;
                if (bold) s1.Range(r, 1, r, 10).Style.Font.Bold = true;
                r += notes ? 2 : 1;
            }
            string MenuNote(OrderWeekMealsMenuModel x, decimal qty, bool many) => (x.MainName ?? x.Name) + (many ? " " + DeliveryRules.Num(qty) : string.Empty) + (x.OtherMenu ? " (khác thực đơn chính)" : string.Empty);
            foreach (var meal in m.ListMeal)
            {
                Pair(meal == m.ListMeal[0] ? (scope.All(x => x.Length == 0) ? "Tổng cả tuần" : "Tổng đang lọc") : string.Empty, meal.MealName ?? string.Empty, meal.Total, i =>
                {
                    var d = meal.ListDay[i];
                    var notes = d.ListMenu.Select(x => MenuNote(x, x.Quantity, true)).ToList();
                    if (d.NoDish) notes.Add($"Chưa có món {DeliveryRules.Num(d.NoDishQuantity)}");
                    if (d.ExtraOrder > 0) notes.Add($"gồm {DeliveryRules.Num(d.ExtraOrder)} phát sinh");
                    return (d.Total, false, notes, d.NoDish);
                }, true);
            }
            s1.Cell(r, 2).Value = "Cộng";
            for (int i = 0; i < 7; i++) s1.Cell(r, 3 + i).Value = m.ListMeal.Sum(x => x.ListDay[i].Total);
            s1.Cell(r, 10).Value = m.TotalPortions;
            s1.Range(r, 1, r, 10).Style.Font.Bold = true;
            s1.Range(r, 1, r, 10).Style.Fill.BackgroundColor = XLColor.FromHtml("#EFF5E5");
            r++;
            foreach (var c in m.ListCustomer)
            {
                s1.Cell(r, 1).Value = $"{c.Name} · {c.ListPoint.Count} điểm giao";
                for (int i = 0; i < 7; i++) if (c.ListDay[i].Quantity != 0) s1.Cell(r, 3 + i).Value = c.ListDay[i].Quantity;
                s1.Cell(r, 10).Value = c.Total;
                s1.Range(r, 1, r, 10).Style.Font.Bold = true;
                s1.Range(r, 1, r, 10).Style.Fill.BackgroundColor = XLColor.FromHtml("#F3F7EE");
                r++;
                foreach (var p in c.ListPoint)
                {
                    foreach (var ml in p.ListMeal)
                    {
                        var dayMenus = m.ListMeal.First(x => x.MealType == ml.MealType).ListDay;
                        Pair("   " + p.Name, ml.MealName ?? string.Empty, ml.Total, i =>
                        {
                            if (ml.ListCell[i] is not { } x) return (0m, false, [], false);
                            if (x.NoNumber) return (0m, false, ["Chưa có số"], true);
                            var notes = x.ListMenu.Select(y => MenuNote(dayMenus[i].ListMenu[y.Index], y.Quantity, x.ListMenu.Count > 1)).ToList();
                            if (x.NoDish) notes.Add("Chưa có món");
                            if (x.Unconfirmed) notes.Add("Chưa xác nhận");
                            if (x.Pending) notes.Add("Chờ duyệt" + (x.PendingQuantity is { } pq ? " " + DeliveryRules.Num(pq) : string.Empty));
                            if (x.ExtraOrder > 0) notes.Add($"gồm {DeliveryRules.Num(x.ExtraOrder)} phát sinh");
                            return (x.Quantity, x.Unconfirmed, notes, x.NoDish);
                        }, false);
                    }
                }
            }
            Finish(s1, r - 1, 2);

            var s2 = Sheet("Theo món", "Món ăn", 1);
            r = 4;
            foreach (var g in m.ListDishGroup)
            {
                s2.Cell(r, 1).Value = $"{g.Name} · {g.ListDish.Count} món";
                s2.Range(r, 1, r, 9).Style.Font.Bold = true;
                s2.Range(r, 1, r, 9).Style.Fill.BackgroundColor = XLColor.FromHtml("#F3F7EE");
                r++;
                foreach (var d in g.ListDish)
                {
                    s2.Cell(r, 1).Value = d.Name;
                    for (int i = 0; i < 7; i++) if (d.ListQuantity[i] != 0) s2.Cell(r, 2 + i).Value = d.ListQuantity[i];
                    s2.Cell(r, 9).Value = d.Total;
                    r++;
                }
            }
            Finish(s2, r - 1, 1);
            if (m.NoDishPortions > 0)
            {
                s2.Cell(Math.Max(5, r + 1), 1).Value = $"Chưa tính {DeliveryRules.Num(m.NoDishPortions)} suất vì bữa chưa có món: {string.Join(", ", m.ListNoDish)}";
                s2.Cell(Math.Max(5, r + 1), 1).Style.Font.FontColor = XLColor.FromHtml("#B3281D");
            }
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return Result<FileContentModel>.Success(new FileContentModel
            {
                Content = ms.ToArray(), ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", FileName = $"Don-hang-tuan-{m.WeekStart:yyyy-MM-dd}.xlsx",
            }, ConstantHelper.Message.GetAllSuccessfully);
        }

        private static int MealRank(string meal) => Array.IndexOf(MealOrder, meal) is var i && i >= 0 ? i : MealOrder.Length;

        /// <summary>Thứ tự nhóm món của tab Theo món (D-233 k); nhóm khác xếp sau, theo thứ tự món trong thực đơn.</summary>
        private static readonly string[] WmGroupOrder = ["món ăn sáng", "món ăn đêm", "món chính", "món phụ", "món rau", "món canh", "món cơm", "món tráng miệng", "đồ uống"];

        private static int GroupRank(string? name)
        {
            int i = Array.IndexOf(WmGroupOrder, (name ?? string.Empty).Trim().ToLowerInvariant());
            return i < 0 ? WmGroupOrder.Length : i;
        }
    }
}
