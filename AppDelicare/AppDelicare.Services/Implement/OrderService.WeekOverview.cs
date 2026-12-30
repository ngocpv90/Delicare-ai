using System.Globalization;
using System.Net;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using AppDelicare.Services.Interface;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// UI-6.6 (D-85): đăng ký suất tuần theo mẫu chuẩn – tổng quan mọi khách / điểm giao × 7 ngày, xác nhận nhiều điểm một lần,
    /// lấy số dự báo cho ô trống (MENU-SET-3: dồn vào menu mặc định – hàng menu thêm chỉ có khi điểm đã đặt), tải nhiều phiếu một lần (tự nhận điểm qua mã ẩn). Không thêm bảng / cột.
    /// </summary>
    public partial class OrderService
    {
        public const string CellNone = "NONE", CellDraft = "DRAFT", CellSubmitted = "SUBMITTED", CellConfirmed = "CONFIRMED", CellLocked = "LOCKED", CellNoContract = "NOCONTRACT";
        private const string ForecastPublished = "Published";

        private static string CellStatusOf(string? orderStatus) => orderStatus switch
        {
            null => CellNone,
            OrderStatus.Draft => CellDraft,
            OrderStatus.Submitted => CellSubmitted,
            OrderStatus.Confirmed => CellConfirmed,
            _ => CellLocked,
        };

        private DateTime WeekOf(DateTime? any) => MondayOf(any ?? _clock.Now.Date.AddDays(7));

        private sealed record WeekPoint(Guid CustomerId, string? CustomerCode, string? CustomerName, Guid LocationId, string? LocationCode, string? LocationName);

        /// <summary>Khách có hợp đồng Hiệu lực giao với tuần × điểm giao đang hoạt động; kèm khoảng hiệu lực hợp đồng để khóa ngày ngoài hợp đồng.</summary>
        private async Task<(List<WeekPoint> Points, Dictionary<Guid, List<(DateTime From, DateTime? To)>> Contracts)> WeekPointsAsync(DateTime monday, Guid? branchId)
        {
            var db = _unitOfWork.DbContext;
            DateTime end = monday.AddDays(7);
            var contracts = await (from ct in db.Contract.AsNoTracking()
                                   join c in db.Customer.AsNoTracking() on ct.CustomerId equals c.Id
                                   where !ct.IsDeleted && !c.IsDeleted && ct.Status == ContractStatus.Active && ct.EffectiveFrom < end && (ct.EffectiveTo == null || ct.EffectiveTo >= monday)
                                         && (branchId == null || c.BranchId == branchId)
                                   select new { ct.CustomerId, ct.EffectiveFrom, ct.EffectiveTo, c.Code, Name = c.DisplayName ?? c.Name }).ToListAsync();
            var ids = contracts.Select(c => c.CustomerId).Distinct().ToList();
            var locations = await db.CustomerDeliveryLocation.AsNoTracking()
                .Where(l => ids.Contains(l.CustomerId) && !l.IsDeleted && (l.Status == null || l.Status == ActiveStatus))
                .Select(l => new { l.Id, l.CustomerId, l.Code, l.Name }).ToListAsync();
            var names = contracts.GroupBy(c => c.CustomerId).ToDictionary(g => g.Key, g => g.First());
            var points = locations
                .Select(l => new WeekPoint(l.CustomerId, names[l.CustomerId].Code, names[l.CustomerId].Name, l.Id, l.Code, l.Name))
                .OrderBy(p => p.CustomerName, StringComparer.CurrentCulture).ThenBy(p => p.LocationName, StringComparer.CurrentCulture).ToList();
            var ranges = contracts.GroupBy(c => c.CustomerId).ToDictionary(g => g.Key, g => g.Select(c => (c.EffectiveFrom, c.EffectiveTo)).ToList());
            return (points, ranges);
        }

        /// <summary>
        /// DKT-3.1b (D-211 l, m): hàng theo bữa của điểm giao – mỗi suất hợp đồng một hàng (giá riêng), 7 ô: số đơn của bữa (Σ dòng đơn), gợi ý theo buổi (dự báo – gán cho hàng đầu của buổi),
        /// khóa khi ngoài hợp đồng / đơn đã chốt / chờ duyệt sửa / quá giờ chốt ngày; tổng + thành tiền = Σ số hiện (số đơn, chưa có đơn lấy gợi ý) × đơn giá bữa.
        /// </summary>
        private static void BuildMealRows(OrderWeekOverviewPointModel point, List<(Guid Id, string? MealType, string? MealName, decimal? UnitPrice)> meals,
            List<List<(Guid ContractMealId, decimal Qty, decimal? Price, int? Option)>?> linesPerDay, Func<Guid, (string? MealType, string? MealName, decimal? UnitPrice)?> otherMeal,
            Func<DateTime, List<(string MealType, decimal Qty)>> fMealsOf, string[] mealOrder, Func<DateTime, string?, bool>? noServe = null)
        {
            var all = meals.ToList();
            foreach (var id in linesPerDay.Where(l => l != null).SelectMany(l => l!).Select(l => l.ContractMealId).Distinct().Where(id => all.All(m => m.Id != id)))
            {
                var om = otherMeal(id);
                all.Add((id, om?.MealType, om?.MealName, om?.UnitPrice));
            }
            int Rank(string? t) { int k = Array.IndexOf(mealOrder, (t ?? string.Empty).ToUpperInvariant()); return k < 0 ? 99 : k; }
            all = all.OrderBy(m => Rank(m.MealType)).ThenBy(m => m.MealName, StringComparer.CurrentCulture).ToList();
            var firstOfType = all.GroupBy(m => (m.MealType ?? string.Empty).ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First().Id);
            foreach (var m in all)
            {
                var row = new OrderWeekMealRowModel { ContractMealId = m.Id, MealType = m.MealType, MealName = m.MealName, UnitPrice = m.UnitPrice };
                bool takesForecast = firstOfType[(m.MealType ?? string.Empty).ToUpperInvariant()] == m.Id;
                for (int i = 0; i < point.ListCell.Count; i++)
                {
                    var c = point.ListCell[i];
                    var lines = linesPerDay[i];
                    decimal? qty = lines == null ? null : lines.Where(l => l.ContractMealId == m.Id).Sum(l => l.Qty);
                    var fm = takesForecast ? fMealsOf(c.Date).Where(x => string.Equals(x.MealType, m.MealType, StringComparison.OrdinalIgnoreCase)).ToList() : [];
                    decimal? fc = fm.Count > 0 ? fm.Sum(x => x.Qty) : null;
                    string? lockReason = c.Status == CellNoContract ? "Ngoài hợp đồng"
                        : c.Status == CellLocked ? "Đơn đã chốt / đang sản xuất"
                        : c.PendingQuantity != null ? "Đang chờ duyệt sửa sau chốt – xem ở Đơn hàng theo ngày"
                        : c.AfterCutoff ? "Đã qua giờ chốt ngày – sửa ở Đơn hàng theo ngày"
                        : noServe != null && noServe(c.Date, m.MealType) ? "Bữa Không phục vụ (thực đơn tuần)" : null; // TDM-4 (D-224 g)
                    row.ListCell.Add(new OrderWeekMealCellModel
                    {
                        Date = c.Date, Quantity = qty, Forecast = fc, Locked = lockReason != null, LockReason = lockReason,
                        ListOption = lines == null ? [] : [.. lines.Where(l => l.ContractMealId == m.Id && l.Qty > 0).GroupBy(l => MenuOptionRules.OptionOf(l.Option)).OrderBy(g => g.Key)
                            .Select(g => new OrderWeekOptionQtyModel { OptionNo = g.Key, Quantity = g.Sum(x => x.Qty) })],
                    });
                    decimal shown = c.Status == CellNoContract ? 0m : qty ?? fc ?? 0m;
                    row.Total += shown;
                    // KHT-FIX-3 (D-232 n): tiền = Σ từng dòng (số × giá của dòng đó) – cùng phép tính với bước 4.
                    row.Amount += c.Status == CellNoContract ? 0m : lines != null ? lines.Where(l => l.ContractMealId == m.Id).Sum(l => l.Qty * (l.Price ?? m.UnitPrice ?? 0m)) : shown * (m.UnitPrice ?? 0m);
                }
                point.ListMealRow.Add(row);
            }
            point.Amount = point.ListMealRow.Sum(r => r.Amount);
        }

        /// <summary>KHT-FIX-3 (D-232 n): ghi từng phần suất đang hiện của điểm giao (đúng số ở bảng bước 2) – số đơn theo từng dòng, ô chưa có đơn theo số gợi ý.</summary>
        private static void AddParts(OrderWeekOverviewModel model, WeekPoint p, OrderWeekOverviewPointModel point, Func<Guid, List<(Guid Cm, decimal Qty, decimal? Price, int? Option, Guid? MenuId)>> linesOf)
        {
            for (int i = 0; i < point.ListCell.Count; i++)
            {
                var cell = point.ListCell[i];
                if (cell.Status == CellNoContract)
                {
                    continue;
                }
                var lines = cell.OrderId is { } oid ? linesOf(oid) : null;
                foreach (var row in point.ListMealRow)
                {
                    string meal = (row.MealType ?? string.Empty).Trim().ToUpperInvariant();
                    if (lines != null)
                    {
                        model.ListPart.AddRange(lines.Where(l => l.Cm == row.ContractMealId && l.Qty > 0).Select(l => new OrderWeekPartModel
                        {
                            CustomerId = p.CustomerId, DeliveryLocationId = p.LocationId, Day = i, ContractMealId = l.Cm, MealType = meal, OptionNo = l.Option, Quantity = l.Qty,
                            Price = l.Price ?? row.UnitPrice ?? 0m, MenuId = l.MenuId, OrderId = cell.OrderId,
                        }));
                    }
                    else if (row.ListCell[i].Forecast is > 0 and { } fc)
                    {
                        model.ListPart.Add(new OrderWeekPartModel
                        {
                            CustomerId = p.CustomerId, DeliveryLocationId = p.LocationId, Day = i, ContractMealId = row.ContractMealId, MealType = meal, Quantity = fc, Price = row.UnitPrice ?? 0m, Suggested = true,
                        });
                    }
                }
            }
        }

        /// <summary>D-232 (b, c): lựa chọn Sáng, Đêm bước 1 đã mở, món từng ngày (đã áp đổi món sau công bố) + đồ uống cả ngày (OptionNo = 0).</summary>
        private async Task<List<OrderWeekMealOptionModel>> ChoiceOptionsAsync(AppDelicare.Model.Entity.Menu? menu, DateTime monday)
        {
            if (menu == null || !MenuService.IsLc(menu))
            {
                return [];
            }
            var days = Enumerable.Range(0, 7).Select(i => monday.AddDays(i)).ToList();
            var maps = await MenuOptionRules.ForDaysAsync(_unitOfWork.DbContext, [menu.Id], days, true);
            var opened = MenuService.OptionsOf(menu);
            var list = new List<OrderWeekMealOptionModel>();
            foreach (string meal in new[] { "SANG", "DEM" })
            {
                var byDay = days.Select(d => MenuOptionRules.Of(maps[d], menu.Id, meal)).ToList();
                foreach (int no in opened[meal].Union(byDay.SelectMany(o => o).Select(o => o.OptionNo).Where(n => n < MenuService.CustomerOptionMin)).OrderBy(n => n))
                {
                    list.Add(new OrderWeekMealOptionModel
                    {
                        MealType = meal, OptionNo = no, Name = MenuService.OptionName(meal, no),
                        ListDish = [.. byDay.Select(o => string.Join(" + ", o.Where(x => x.OptionNo == no).SelectMany(x => x.ListDish).Where(d => !d.IsDrink).Select(d => d.DishName)) is { Length: > 0 } t ? t : null)],
                    });
                }
                list.Add(new OrderWeekMealOptionModel
                {
                    MealType = meal, OptionNo = 0, Name = "Đồ uống cả ngày",
                    ListDish = [.. byDay.Select(o => o.Where(x => x.OptionNo < MenuService.CustomerOptionMin).SelectMany(x => x.ListDish).Where(d => d.IsDrink).Select(d => d.DishName).FirstOrDefault())],
                });
            }
            return list;
        }

        public Task<IResult<OrderWeekOverviewModel>> GetWeekOverview(OrderWeekOverviewRequest request) => WeekOverviewCoreAsync(request, null, false, false);

        /// <summary>
        /// PERF-1: <paramref name="forList"/> = gọi từ danh sách tuần (GetWeeks) – bỏ số menu thêm / ô vượt FC từng điểm (danh sách không hiện);
        /// <paramref name="skipMeta"/> = GetWeeks tự gắn Lập / Cập nhật / Chốt theo phạm vi khách (lọc người phụ trách) – không tính 2 lần;
        /// <paramref name="closedLogs"/> = nhật ký chốt tuần đã đọc một lần cho mọi tuần của danh sách;
        /// <paramref name="boardOnly"/> (DHN-1) = bảng Tuần của Đơn hàng theo ngày: chỉ cần điểm giao và số suất – bỏ trạng thái gửi khách, câu chặn gửi, mã thực đơn; nhận lại bữa không phục vụ đã đọc.
        /// </summary>
        private async Task<IResult<OrderWeekOverviewModel>> WeekOverviewCoreAsync(OrderWeekOverviewRequest request, Dictionary<DateTime, (DateTime At, int? Auto)>? closedLogs, bool forList, bool skipMeta,
            Dictionary<DateTime, HashSet<string>>? boardOnly = null)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime monday = WeekOf(request.WeekStart), end = monday.AddDays(7);
                var model = new OrderWeekOverviewModel { WeekStart = monday, ListDate = Enumerable.Range(0, 7).Select(i => monday.AddDays(i)).ToList(), ListTotal = [.. new decimal[7]] };
                var (points, contracts) = await WeekPointsAsync(monday, request.BranchId);
                var menuSvc = _services.GetRequiredService<IMenuService>();
                var noServeDays = new Dictionary<DateTime, HashSet<string>>();
                for (int d = 0; d < 7; d++) noServeDays[monday.AddDays(d)] = await menuSvc.NoServeMealsAsync(monday.AddDays(d));
                foreach (var (k, v) in noServeDays) boardOnly?.TryAdd(k, v);
                var customerIds = points.Select(p => p.CustomerId).Distinct().ToList();
                var orders = await db.Order.AsNoTracking()
                    .Where(o => !o.IsDeleted && customerIds.Contains(o.CustomerId) && o.MealDate >= monday && o.MealDate < end && o.Status != OrderStatus.Cancelled)
                    .Select(o => new { o.Id, o.CustomerId, o.DeliveryLocationId, o.MealDate, o.Status, TotalQuantity = o.TotalQuantity ?? 0m, TotalAmount = o.TotalAmount ?? 0m, No = o.OrderNumber ?? o.OrderNo, o.CreatedDate, o.ExtraReasonCode })
                    .ToListAsync();
                // DKT-3.1b (D-211 o): ô tuần = đơn tuần (ExtraReasonCode null) – trước đây lấy đơn mới nhất của ngày nên đơn phát sinh tạo sau đè số đăng ký; phát sinh báo riêng.
                var extras = orders.Where(o => o.ExtraReasonCode != null).GroupBy(o => (o.DeliveryLocationId, Day: o.MealDate.Date)).ToDictionary(g => g.Key, g => g.Sum(o => o.TotalQuantity));
                orders = orders.Where(o => o.ExtraReasonCode == null).ToList();
                var forecasts = await db.Forecast.AsNoTracking()
                    .Where(f => !f.IsDeleted && f.Status == ForecastPublished && customerIds.Contains(f.CustomerId) && f.ForecastDate >= monday && f.ForecastDate < end)
                    .GroupBy(f => new { f.CustomerId, f.DeliveryLocationId, Day = f.ForecastDate.Date })
                    .Select(g => new { g.Key.CustomerId, g.Key.DeliveryLocationId, g.Key.Day, Qty = g.Sum(x => x.ForecastQuantity) })
                    .ToListAsync();
                var pendingChange = await PendingChangesAsync(db, orders.Select(o => o.Id).ToList());
                // DKT-2.2: số suất theo buổi (dòng đơn) cho bộ lọc Buổi – chỉ đọc, không đổi số cả ngày.
                var weekOrderIds = orders.Select(o => o.Id).ToList();
                var mealLines = await db.OrderLine.AsNoTracking()
                    .Where(l => weekOrderIds.Contains(l.OrderId) && !l.IsDeleted && l.Quantity > 0 && l.MealType != null)
                    .GroupBy(l => new { l.OrderId, l.MealType })
                    .Select(g => new { g.Key.OrderId, MealType = g.Key.MealType!, Qty = g.Sum(x => x.Quantity) })
                    .ToListAsync();
                var mealsByOrder = mealLines.GroupBy(l => l.OrderId).ToDictionary(g => g.Key, g => g.ToList());
                var mealForecasts = await db.Forecast.AsNoTracking()
                    .Where(f => !f.IsDeleted && f.Status == ForecastPublished && customerIds.Contains(f.CustomerId) && f.ForecastDate >= monday && f.ForecastDate < end && f.MealType != null)
                    .GroupBy(f => new { f.DeliveryLocationId, Day = f.ForecastDate.Date, MealType = f.MealType! })
                    .Select(g => new { g.Key.DeliveryLocationId, g.Key.Day, g.Key.MealType, Qty = g.Sum(x => x.ForecastQuantity) })
                    .ToListAsync();
                var contractRows = await db.Contract.AsNoTracking()
                    .Where(c => !c.IsDeleted && c.Status == ContractStatus.Active && customerIds.Contains(c.CustomerId) && c.EffectiveFrom < end && (c.EffectiveTo == null || c.EffectiveTo >= monday))
                    .Select(c => new { c.Id, c.CustomerId }).ToListAsync();
                var contractIds = contractRows.Select(c => c.Id).ToList();
                // DKT-3.1b (D-211 l, m): hàng theo bữa – suất hợp đồng (giá riêng) của khách + dòng đơn theo suất hợp đồng.
                var contractMeals = await db.ContractMeal.AsNoTracking()
                    .Where(m => contractIds.Contains(m.ContractId) && !m.IsDeleted)
                    .Select(m => new { m.Id, m.ContractId, m.MealType, m.MealName, m.UnitPrice }).ToListAsync();
                var mealsOfCustomer = contractMeals.Join(contractRows, m => m.ContractId, c => c.Id, (m, c) => new { c.CustomerId, m.Id, m.MealType, m.MealName, m.UnitPrice })
                    .GroupBy(m => m.CustomerId).ToDictionary(g => g.Key, g => g.GroupBy(x => x.Id).Select(x => x.First()).ToList());
                var cmLines = await db.OrderLine.AsNoTracking()
                    .Where(l => weekOrderIds.Contains(l.OrderId) && !l.IsDeleted && l.ContractMealId != null)
                    .Select(l => new { l.OrderId, ContractMealId = l.ContractMealId!.Value, Qty = l.Quantity, Price = l.UnitPrice, Option = l.MenuOptionNo, l.MenuId, l.MealType })
                    .ToListAsync();
                var cmByOrder = cmLines.GroupBy(l => l.OrderId).ToDictionary(g => g.Key, g => g.ToList());
                var lineMealIds = cmLines.Select(l => l.ContractMealId).Except(contractMeals.Select(m => m.Id)).Distinct().ToList();
                var lineMeals = await db.ContractMeal.AsNoTracking().Where(m => lineMealIds.Contains(m.Id))
                    .Select(m => new { m.Id, m.MealType, m.MealName, m.UnitPrice }).ToDictionaryAsync(m => m.Id);
                var contractMealTypes = await db.ContractMeal.AsNoTracking()
                    .Where(m => contractIds.Contains(m.ContractId) && !m.IsDeleted && m.MealType != null).Select(m => m.MealType!).Distinct().ToListAsync();
                string[] mealOrder = ["SANG", "TRUA", "TOI", "DEM"];
                model.ListMealType = mealOrder.Where(m => contractMealTypes.Contains(m) || mealLines.Any(l => l.MealType == m) || mealForecasts.Any(f => f.MealType == m)).ToList();
                decimal regSum = 0m, fcSum = 0m;
                // PERF (DHN-1): tra theo khóa thay vì quét cả danh sách cho từng ô – cùng kết quả.
                var orderOf = orders.ToLookup(o => (o.DeliveryLocationId, o.MealDate.Date));
                var forecastOf = forecasts.ToLookup(f => (f.CustomerId, f.DeliveryLocationId, f.Day));
                var mealForecastOf = mealForecasts.ToLookup(f => (f.DeliveryLocationId, f.Day));
                foreach (var group in points.GroupBy(p => p.CustomerId))
                {
                    var first = group.First();
                    var customer = new OrderWeekOverviewCustomerModel { CustomerId = first.CustomerId, CustomerCode = first.CustomerCode, CustomerName = first.CustomerName, ListTotal = [.. new decimal[7]] };
                    var ranges = contracts.GetValueOrDefault(first.CustomerId) ?? [];
                    foreach (var p in group)
                    {
                        var point = new OrderWeekOverviewPointModel { DeliveryLocationId = p.LocationId, LocationCode = p.LocationCode, LocationName = p.LocationName };
                        for (int i = 0; i < 7; i++)
                        {
                            DateTime day = monday.AddDays(i);
                            var order = orderOf[(p.LocationId, day)].OrderBy(o => o.CreatedDate).FirstOrDefault();
                            decimal? fc = forecastOf[(p.CustomerId, p.LocationId, day)].Select(f => (decimal?)f.Qty).FirstOrDefault();
                            // KHT-FIX-3 (quyết định tự chọn, D-232 n): ngày đã qua mà không có đơn thì số gợi ý không còn là suất sẽ phục vụ.
                            bool suggestGone = order == null && day < _clock.Today;
                            if (suggestGone)
                            {
                                fc = null;
                            }
                            bool inContract = ranges.Any(r => r.From.Date <= day && (r.To == null || r.To.Value.Date >= day));
                            var cell = new OrderWeekOverviewCellModel
                            {
                                Date = day, Forecast = fc, AfterCutoff = IsAfterCutoff(day), LateOpen = ChangeWindowOf(day) == OrderChangeWindow.AfterCutoff,
                                Status = order != null ? CellStatusOf(order.Status) : inContract ? CellNone : CellNoContract,
                                Quantity = order?.TotalQuantity, Amount = order?.TotalAmount, OrderId = order?.Id, OrderNumber = order?.No,
                            };
                            var oMeals = order != null && mealsByOrder.TryGetValue(order.Id, out var om) ? om : [];
                            var fMeals = suggestGone ? [] : mealForecastOf[(p.LocationId, day)].Where(x => !(order == null && noServeDays[day].Contains(x.MealType.Trim().ToUpperInvariant()))).ToList();
                            if (order == null && fc != null && mealForecastOf[(p.LocationId, day)].Any())
                            {
                                fc = fMeals.Count == 0 ? null : fMeals.Sum(x => x.Qty); // bữa Không phục vụ không tính số gợi ý
                            }
                            cell.ListMeal = oMeals.Select(m => m.MealType).Union(fMeals.Select(x => x.MealType))
                                .OrderBy(m => Array.IndexOf(mealOrder, m) < 0 ? 99 : Array.IndexOf(mealOrder, m))
                                .Select(m => new OrderWeekMealQtyModel
                                {
                                    MealType = m,
                                    Quantity = order == null ? null : oMeals.Where(x => x.MealType == m).Sum(x => x.Qty),
                                    Forecast = fMeals.Where(x => x.MealType == m).Select(x => (decimal?)x.Qty).FirstOrDefault(),
                                }).ToList();
                            if (order != null && pendingChange.TryGetValue(order.Id, out var pc))
                            {
                                (cell.PendingQuantity, cell.PendingDueAt, cell.PendingRequestNo) = pc;
                            }
                            if (extras.TryGetValue((p.LocationId, day), out var ex) && ex > 0)
                            {
                                cell.ExtraQuantity = ex;
                                point.ExtraTotal += ex;
                            }
                            point.ListCell.Add(cell);
                            if (order != null)
                            {
                                point.TotalWeek += order.TotalQuantity;
                                customer.ListTotal[i] += order.TotalQuantity;
                                model.ListTotal[i] += order.TotalQuantity;
                                model.TotalAmount += order.TotalAmount;
                                if (fc is > 0)
                                {
                                    regSum += order.TotalQuantity;
                                    fcSum += fc.Value;
                                }
                            }
                        }
                        BuildMealRows(point, (mealsOfCustomer.GetValueOrDefault(p.CustomerId) ?? []).Select(m => (m.Id, m.MealType, m.MealName, m.UnitPrice)).ToList(),
                            point.ListCell.Select(c => c.OrderId is { } oid && cmByOrder.TryGetValue(oid, out var ls) ? ls.Select(l => (l.ContractMealId, l.Qty, l.Price, l.Option)).ToList() : c.OrderId != null ? [] : null).ToList(),
                            id => lineMeals.TryGetValue(id, out var lm) ? (lm.MealType, lm.MealName, lm.UnitPrice) : null,
                            fMealsOf: day => point.ListCell.First(c => c.Date == day).ListMeal.Where(x => x.Forecast != null).Select(x => (x.MealType, x.Forecast!.Value)).ToList(), mealOrder,
                            (day, meal) => meal != null && noServeDays.TryGetValue(day.Date, out var ns) && ns.Contains(meal.Trim().ToUpperInvariant()));
                        AddParts(model, p, point, oid => cmByOrder.TryGetValue(oid, out var ls) ? ls.Select(l => (l.ContractMealId, l.Qty, l.Price, l.Option, l.MenuId)).ToList() : []);
                        var states = point.ListCell.Where(c => c.Status is not (CellNone or CellNoContract)).Select(c => c.Status).Distinct().ToList();
                        point.Status = states.Count == 0 ? CellNone : states.Count == 1 ? states[0] : "MIXED";
                        model.PointCount++;
                        if (states.Count == 0)
                        {
                            model.UnregisteredPoints++;
                        }
                        else
                        {
                            model.RegisteredPoints++;
                        }
                        if (point.ListCell.Any(c => c.Status is CellDraft or CellSubmitted && !c.AfterCutoff))
                        {
                            model.PendingPoints++;
                        }
                        customer.ListPoint.Add(point);
                    }
                    model.ListCustomer.Add(customer);
                }
                model.TotalWeek = model.ListTotal.Sum();
                var allPts = model.ListCustomer.SelectMany(c => c.ListPoint).ToList();
                model.WeekAmount = allPts.Sum(x => x.Amount);
                model.ShownTotal = model.ListPart.Sum(x => x.Quantity);
                model.ExtraTotal = allPts.Sum(x => x.ExtraTotal);
                model.ForecastDeviationPct = fcSum > 0 ? Math.Round((regSum - fcSum) / fcSum * 100m, 1) : null;
                DateTime now = _clock.Now;
                model.NextCutoff = Enumerable.Range(0, 8).Select(i => CutoffOf(now.Date.AddDays(i))).First(c => c > now);
                model.WeekLockAt = WeekLockOf(monday);
                model.WeekLocked = model.WeekLockAt is { } wl && now >= wl;
                if (boardOnly != null)
                {
                    return Result<OrderWeekOverviewModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
                }
                model.SendBlock = await WeekPlanRules.CustomerMenuBlockAsync(db, _rules, monday, "gửi khách");
                var menus = await db.Menu.AsNoTracking()
                    .Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common && m.Status == MenuStatus.Published
                        && (m.EffectiveFrom == null || m.EffectiveFrom < end) && (m.EffectiveTo == null || m.EffectiveTo >= monday))
                    .OrderByDescending(m => m.EffectiveFrom).Select(m => m.Code).ToListAsync();
                model.ListMenuCode = menus.Where(c => c != null).Select(c => c!).Distinct().Take(5).ToList();
                if (!forList)
                {
                    await AttachMenuSetStatsAsync(model);
                    // NLC-4 (D-229 h): thực đơn chung của tuần lập kiểu nhiều lựa chọn → nút Đổi menu ở điểm giao, Đổi cả khách ở dòng khách.
                    var common = await WeekPlanRules.CommonMenuAsync(db, monday, IsPastOrderWeek(monday));
                    model.LcWeek = MenuService.IsLc(common);
                    model.ListMealOption = await ChoiceOptionsAsync(common, monday);
                }
                await AttachConfirmStateAsync(model);
                if (!skipMeta)
                {
                    await AttachWeekMetaAsync(model, null, closedLogs);
                }
                return Result<OrderWeekOverviewModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeekOverview: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Xác nhận nhiều điểm: mọi đơn Nháp / Đã gửi của tuần, chưa quá giờ chốt → Gửi + Xác nhận (cùng luật / cảnh báo như nút Xác nhận). Đơn lỗi báo lại, không chặn đơn khác.</summary>
        public async Task<IResult<OrderWeekConfirmResultModel>> ConfirmWeekPoints(OrderWeekConfirmRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime monday = WeekOf(request.WeekStart), end = monday.AddDays(7);
                if (IsPastOrderWeek(monday))
                {
                    return Result<OrderWeekConfirmResultModel>.Fail(ConstantHelper.Message.OrderWeekPast);
                }
                var locIds = request.ListDeliveryLocationId ?? [];
                var (points, _) = await WeekPointsAsync(monday, request.BranchId);
                var allowed = points.Select(p => p.LocationId).Where(id => locIds.Count == 0 || locIds.Contains(id)).ToHashSet();
                var fillWarnings = new List<string>();
                if (request.FillSuggestion && locIds.Count > 0)
                {
                    // DKT-LATE: khách báo muộn (kể cả sau chốt tuần) – ngày còn trống lấy gợi ý; ngày đã qua giờ chốt ngày không đụng (đi Thêm đơn phát sinh – có duyệt).
                    foreach (var p in points.Where(p => allowed.Contains(p.LocationId)))
                    {
                        string? fillError = await FillEmptyDaysAsync(p.CustomerId, p.LocationId, monday, fillWarnings, _ => { });
                        if (fillError != null)
                        {
                            fillWarnings.Add($"{p.LocationName}: {fillError}");
                        }
                    }
                }
                var orders = await db.Order.AsNoTracking()
                    .Where(o => !o.IsDeleted && o.DeliveryLocationId != null && o.MealDate >= monday && o.MealDate < end && (o.Status == OrderStatus.Draft || o.Status == OrderStatus.Submitted))
                    .Select(o => new { o.Id, o.DeliveryLocationId, o.MealDate, o.Status, No = o.OrderNumber ?? o.OrderNo })
                    .ToListAsync();
                orders = orders.Where(o => allowed.Contains(o.DeliveryLocationId!.Value) && !IsAfterCutoff(o.MealDate)).OrderBy(o => o.MealDate).ToList();
                var result = new OrderWeekConfirmResultModel { Points = orders.Select(o => o.DeliveryLocationId).Distinct().Count() };
                result.ListWarning.AddRange(fillWarnings);
                if (request.FillSuggestion && locIds.Count > 0)
                {
                    // DKT-LATE-4: ngày đã qua giờ chốt 20:00 nhưng chưa tới 00:00 → tạo đơn từ gợi ý + yêu cầu lãnh đạo duyệt (thay vì bỏ trống).
                    foreach (var p in points.Where(p => allowed.Contains(p.LocationId)))
                    {
                        result.ApprovalRequested += await RequestAfterCutoffDaysAsync(p.CustomerId, p.LocationId, p.LocationName, monday, result.ListWarning, result.ListError);
                    }
                }
                if (orders.Count == 0 && result.ApprovalRequested > 0)
                {
                    return Result<OrderWeekConfirmResultModel>.Success(result, string.Format(ConstantHelper.Message.OrderWeekAfterCutoffRequested, result.ApprovalRequested));
                }
                if (orders.Count == 0)
                {
                    return Result<OrderWeekConfirmResultModel>.Fail(ConstantHelper.Message.OrderWeekNothingToConfirm);
                }
                foreach (var o in orders)
                {
                    if (o.Status == OrderStatus.Draft)
                    {
                        var submitted = await Submit(new OrderActionRequest { Id = o.Id });
                        if (submitted.ResponseCode != (int)HttpStatusCode.OK)
                        {
                            result.Failed++;
                            result.ListError.Add($"{o.No} ({Day(o.MealDate)}): {submitted.ResponseMessage}");
                            continue;
                        }
                    }
                    var confirmed = await Confirm(new OrderActionRequest { Id = o.Id });
                    if (confirmed.ResponseCode == (int)HttpStatusCode.OK)
                    {
                        result.Confirmed++;
                        result.ListWarning.AddRange((confirmed.Data?.ListWarning ?? []).Select(w => $"{o.No}: {w}"));
                    }
                    else
                    {
                        result.Failed++;
                        result.ListError.Add($"{o.No} ({Day(o.MealDate)}): {confirmed.ResponseMessage}");
                    }
                }
                // DKT-1.4 (D-169 g): KD xác nhận thay khách – ghi ai / kênh / giờ theo điểm (nhật ký tuần).
                var by = ((AppDelicare.Data.Share.ICurrentActor)_services.GetService(typeof(AppDelicare.Data.Share.ICurrentActor))!).RequireActor().UserId;
                string channel = string.IsNullOrWhiteSpace(request.Channel) ? "PHONE" : request.Channel.Trim().ToUpperInvariant();
                foreach (Guid loc in orders.Select(o => o.DeliveryLocationId!.Value).Distinct())
                {
                    OrderWeekLog.Record(db, loc, monday, OrderWeekLog.Kd, channel, _clock.Now, by);
                }
                await db.SaveChangesAsync();
                return Result<OrderWeekConfirmResultModel>.Success(result, string.Format(ConstantHelper.Message.OrderWeekPointsConfirmed, result.Confirmed, result.Points, result.Failed)
                    + (result.ApprovalRequested > 0 ? " " + string.Format(ConstantHelper.Message.OrderWeekAfterCutoffRequested, result.ApprovalRequested) : string.Empty));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ConfirmWeekPoints: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// "Lấy số dự báo" – chỉ trả về, không lưu: buổi còn trống (mọi lựa chọn = 0, ngày chưa khóa) nhận số dự báo Đã công bố của (khách, điểm, ngày, loại suất),
        /// chia các lựa chọn theo tỉ lệ suất đặt 4 tuần gần nhất cùng thứ (không có lịch sử → dồn vào lựa chọn đầu); phần lẻ vào lựa chọn lớn nhất.
        /// </summary>
        public Task<IResult<OrderWeekModel>> FillWeekFromForecast(OrderWeekRequest request) => FillWeekFromForecastCoreAsync(request, null);

        /// <summary>DKT-LATE-4: <paramref name="alsoDay"/> = ngày đã qua giờ chốt nhưng còn sửa được có duyệt (tới 23:59 hôm trước) – vẫn lấy gợi ý cho ngày đó.</summary>
        private async Task<IResult<OrderWeekModel>> FillWeekFromForecastCoreAsync(OrderWeekRequest request, DateTime? alsoDay)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime monday = MondayOf(request.WeekStart), end = monday.AddDays(7);
                var (week, error) = await BuildWeekAsync(request.CustomerId, request.DeliveryLocationId, monday);
                if (error != null)
                {
                    return Result<OrderWeekModel>.Fail(error);
                }
                var forecasts = await db.Forecast.AsNoTracking()
                    .Where(f => !f.IsDeleted && f.Status == ForecastPublished && f.CustomerId == request.CustomerId && f.DeliveryLocationId == request.DeliveryLocationId
                        && f.ForecastDate >= monday && f.ForecastDate < end)
                    .Select(f => new { Day = f.ForecastDate.Date, f.MealType, f.ForecastQuantity }).ToListAsync();
                DateTime since = monday.AddDays(-28);
                var history = await (from o in db.Order.AsNoTracking()
                                     join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                                     where !o.IsDeleted && !l.IsDeleted && o.DeliveryLocationId == request.DeliveryLocationId && o.Status != OrderStatus.Cancelled
                                           && o.MealDate >= since && o.MealDate < monday
                                     select new { o.MealDate, l.MealType, l.MenuOptionNo, l.Quantity }).ToListAsync();
                int filled = 0;
                for (int i = 0; i < 7; i++)
                {
                    DateTime day = monday.AddDays(i);
                    foreach (var group in week!.ListRow.GroupBy(r => (r.MealType ?? string.Empty).ToUpperInvariant()))
                    {
                        var rows = group.Where(r => r.ListCell[i].Available && (!r.ListCell[i].Locked || day == alsoDay)).ToList();
                        // D-232 (b): mặc định mọi khách ăn Lựa chọn 1 – số gợi ý không tự chia sang lựa chọn khác.
                        if (rows.Any(r => r.IsDefault))
                        {
                            rows = rows.Where(r => r.IsDefault).ToList();
                        }
                        if (rows.Count == 0 || group.Any(r => r.ListCell[i].Quantity > 0))
                        {
                            continue;
                        }
                        decimal fc = Math.Ceiling(forecasts.Where(f => f.Day == day && string.Equals(f.MealType, group.Key, StringComparison.OrdinalIgnoreCase)).Sum(f => f.ForecastQuantity));
                        if (fc <= 0)
                        {
                            continue;
                        }
                        var weights = rows.Select(r => history.Where(h => h.MealDate.DayOfWeek == day.DayOfWeek && string.Equals(h.MealType, group.Key, StringComparison.OrdinalIgnoreCase)
                            && h.MenuOptionNo == r.MenuOptionNo).Sum(h => h.Quantity)).ToList();
                        decimal total = weights.Sum();
                        if (total <= 0)
                        {
                            weights = rows.Select((_, k) => k == 0 ? 1m : 0m).ToList();
                            total = 1m;
                        }
                        decimal given = 0m;
                        for (int k = 0; k < rows.Count; k++)
                        {
                            decimal q = Math.Floor(fc * weights[k] / total);
                            rows[k].ListCell[i].Quantity = q;
                            given += q;
                        }
                        int top = weights.IndexOf(weights.Max());
                        rows[top].ListCell[i].Quantity += fc - given;
                        filled++;
                    }
                }
                if (filled == 0)
                {
                    week!.ListWarning.Add(ConstantHelper.Message.OrderWeekNoForecast);
                }
                return Result<OrderWeekModel>.Success(week!, string.Format(ConstantHelper.Message.OrderWeekForecastFilled, filled));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " FillWeekFromForecast: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Đọc mã ẩn ô A1 của phiếu: khách | điểm giao | thứ Hai.</summary>
        private static (Guid Customer, Guid Location, DateTime Week)? ReadSlipMarker(Stream file)
        {
            try
            {
                using var wb = new XLWorkbook(file);
                string[] m = (wb.Worksheets.FirstOrDefault()?.Cell(1, 1).GetString() ?? string.Empty).Split('|');
                return m.Length == 4 && m[0] == SlipMarker && Guid.TryParse(m[1], out var c) && Guid.TryParse(m[2], out var l)
                    && DateTime.TryParseExact(m[3], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var w) ? (c, l, w.Date) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Tải nhiều phiếu một lần: mỗi phiếu tự nhận khách / điểm giao / tuần qua mã ẩn → đọc như <see cref="ImportWeekSlip"/> → lưu Nháp (<see cref="SaveWeek"/>, Confirm = false).
        /// Phiếu sai mẫu / khác tuần đang mở → báo lỗi phiếu đó, phiếu khác vẫn lưu.
        /// </summary>
        public async Task<IResult<OrderWeekSlipBatchResultModel>> ImportWeekSlips(DateTime? weekStart, IReadOnlyList<(string Name, Stream File)> files)
        {
            try
            {
                // KHT-5 (D-228): kế hoạch tuần chờ duyệt → khóa nhập phiếu của Kinh doanh.
                if (weekStart != null && await WeekPlanRules.SalesEditBlockAsync(_unitOfWork.DbContext, _rules, MondayOf(weekStart.Value)) is { } planLock)
                {
                    return Result<OrderWeekSlipBatchResultModel>.Fail(planLock);
                }
                DateTime? monday = weekStart == null ? null : MondayOf(weekStart.Value);
                if (monday is { } pastCheck && IsPastOrderWeek(pastCheck))
                {
                    return Result<OrderWeekSlipBatchResultModel>.Fail(ConstantHelper.Message.OrderWeekPast);
                }
                var result = new OrderWeekSlipBatchResultModel { Files = files.Count };
                foreach (var (name, file) in files)
                {
                    var item = new OrderWeekSlipFileResultModel { FileName = name };
                    result.ListFile.Add(item);
                    using var copy = new MemoryStream();
                    await file.CopyToAsync(copy);
                    copy.Position = 0;
                    var marker = ReadSlipMarker(copy);
                    if (marker == null)
                    {
                        item.Message = ConstantHelper.Message.OrderSlipInvalid;
                        result.Failed++;
                        continue;
                    }
                    var (customerId, locationId, week) = marker.Value;
                    item.CustomerId = customerId;
                    item.DeliveryLocationId = locationId;
                    var names = await _unitOfWork.DbContext.CustomerDeliveryLocation.AsNoTracking().Where(l => l.Id == locationId)
                        .Select(l => new { l.Name, Customer = _unitOfWork.DbContext.Customer.Where(c => c.Id == l.CustomerId).Select(c => c.DisplayName ?? c.Name).FirstOrDefault() }).FirstOrDefaultAsync();
                    item.LocationName = names?.Name;
                    item.CustomerName = names?.Customer;
                    if (monday != null && week != monday)
                    {
                        item.Message = string.Format(ConstantHelper.Message.OrderSlipWrongWeek, Day(week), Day(monday.Value));
                        result.Failed++;
                        continue;
                    }
                    copy.Position = 0;
                    var read = await ImportWeekSlip(customerId, locationId, week, copy);
                    if (read.ResponseCode != (int)HttpStatusCode.OK || read.Data == null)
                    {
                        item.Message = read.ResponseMessage;
                        result.Failed++;
                        continue;
                    }
                    item.ListError = read.Data.ListError;
                    item.Cells = read.Data.ListCell.Count;
                    if (item.Cells == 0)
                    {
                        item.Message = read.Data.ListError.Count == 0 ? ConstantHelper.Message.OrderSlipEmpty : read.ResponseMessage;
                        item.Ok = read.Data.ListError.Count == 0;
                        if (!item.Ok)
                        {
                            result.Failed++;
                        }
                        continue;
                    }
                    var saved = await SaveWeek(new OrderWeekSaveRequest
                    {
                        CustomerId = customerId, DeliveryLocationId = locationId, WeekStart = week, Confirm = false, Note = ConstantHelper.Message.OrderSlipNote, MenuRequestReason = ConstantHelper.Message.MenuChangeExcelReason,
                        ListCell = read.Data.ListCell.Select(c => new OrderWeekCellRequest { MealDate = c.MealDate, ContractMealId = c.ContractMealId, ShiftId = c.ShiftId, MenuOptionNo = c.MenuOptionNo, Quantity = c.Quantity }).ToList(),
                    });
                    if (saved.ResponseCode != (int)HttpStatusCode.OK || saved.Data == null)
                    {
                        item.Message = saved.ResponseMessage;
                        result.Failed++;
                        continue;
                    }
                    item.Created = saved.Data.Created;
                    item.Updated = saved.Data.Updated;
                    item.ListError.AddRange(saved.Data.ListDay.Where(d => d.Action is WeekError or WeekSkipped or WeekApproval && d.Message != null).Select(d => $"{Day(d.MealDate)}: {d.Message}"));
                    item.Message = saved.ResponseMessage;
                    // U11 (YCD-1 W5): báo ngay trong kết quả tải phiếu phần menu đã gửi Tổng giám đốc duyệt.
                    item.ListWarning.AddRange(read.Data.ListChange);
                    item.ListWarning.AddRange(saved.Data.ListWarning);
                    item.Ok = item.Created + item.Updated > 0 || item.ListError.Count == 0;
                    if (item.Ok)
                    {
                        result.Saved++;
                    }
                    else
                    {
                        result.Failed++;
                    }
                }
                return Result<OrderWeekSlipBatchResultModel>.Success(result, string.Format(ConstantHelper.Message.OrderSlipBatchRead, result.Saved, result.Files, result.Failed));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ImportWeekSlips: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>D-85 c: điểm giao (khách hợp đồng hiệu lực tại ngày, điểm đang hoạt động) chưa có đơn (chưa hủy) cho ngày ăn – dùng cho job 18:00 / 20:00.</summary>
        public static async Task<List<(Guid CustomerId, string? CustomerName, Guid? UserAssignId, string? LocationName)>> PointsWithoutOrderAsync(IUnitOfWork unitOfWork, DateTime mealDate)
        {
            var db = unitOfWork.DbContext;
            DateTime day = mealDate.Date, next = day.AddDays(1);
            var customers = await (from ct in db.Contract.AsNoTracking()
                                   join c in db.Customer.AsNoTracking() on ct.CustomerId equals c.Id
                                   where !ct.IsDeleted && !c.IsDeleted && ct.Status == ContractStatus.Active && ct.EffectiveFrom <= day && (ct.EffectiveTo == null || ct.EffectiveTo >= day)
                                   select new { c.Id, Name = c.DisplayName ?? c.Name, c.UserAssignId }).Distinct().ToListAsync();
            var ids = customers.Select(c => c.Id).ToList();
            var locations = await db.CustomerDeliveryLocation.AsNoTracking()
                .Where(l => ids.Contains(l.CustomerId) && !l.IsDeleted && (l.Status == null || l.Status == ActiveStatus)).Select(l => new { l.Id, l.CustomerId, l.Name }).ToListAsync();
            var ordered = (await db.Order.AsNoTracking().Where(o => !o.IsDeleted && o.MealDate >= day && o.MealDate < next && o.Status != OrderStatus.Cancelled && o.DeliveryLocationId != null)
                .Select(o => o.DeliveryLocationId!.Value).Distinct().ToListAsync()).ToHashSet();
            var byId = customers.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            return locations.Where(l => !ordered.Contains(l.Id))
                .Select(l => (CustomerId: l.CustomerId, CustomerName: byId[l.CustomerId].Name, UserAssignId: byId[l.CustomerId].UserAssignId, LocationName: l.Name))
                .OrderBy(x => x.CustomerName).ThenBy(x => x.LocationName).ToList();
        }
    }
}
