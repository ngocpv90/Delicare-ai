using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHT-FIX-3 (D-232 m, n): MỘT nguồn số cho bước 4, danh sách Kế hoạch tuần, xuất Excel, ảnh chụp khi trình và FC tuần ở bước 1.
    /// Suất = đúng các ô đang hiện ở bước 2 (<see cref="OrderWeekOverviewModel.ListPart"/>); doanh thu = suất × giá dòng đơn; nguyên liệu = suất × giá thành lựa chọn đúng ngày ăn
    /// + định lượng riêng đã duyệt. Suất chưa có món không tính tiền. Đơn không hiện ở bước 2 (phát sinh, trùng, ngừng, hết hợp đồng) nằm riêng ở <see cref="WeekBoardModel.Off"/>.
    /// </summary>
    public partial class OrderService
    {
        private sealed class Acc
        {
            public decimal Q, Rev, Cost, NoDish;
            public readonly HashSet<Guid> Missing = [];

            public void Add(decimal q, decimal price, MenuOptionModel? opt)
            {
                Q += q;
                if (opt == null)
                {
                    NoDish += q;
                    return;
                }
                Rev += q * price;
                Cost += q * opt.Cost;
                Missing.UnionWith(opt.ListDish.Where(d => d.Cost == null).Select(d => d.DishId));
            }

            /// <param name="strict">Ô của đúng một lựa chọn: thiếu giá món → không hiện FC (D-232 l). Nhóm lớn: vẫn hiện, kèm số món thiếu giá.</param>
            public T To<T>(bool strict = false, T? into = null) where T : WeekMoneyModel, new()
            {
                var m = into ?? new T();
                (m.Portions, m.Revenue, m.Cost, m.Profit, m.NoDish, m.MissingCost) = (Q, Rev, Cost, Rev - Cost, NoDish, Missing.Count);
                m.FcPct = Rev > 0 && !(strict && Missing.Count > 0) ? Math.Round(Cost / Rev * 100m, 1) : null;
                return m;
            }
        }

        private static string? MainTextOf(MenuOptionModel o)
        {
            var main = o.ListDish.Where(d => d.IsMain && !d.IsDrink).Select(d => d.DishName).ToList();
            return main.Count > 0 ? main[0] : o.ListDish.Where(d => !d.IsDrink).Select(d => d.DishName).FirstOrDefault() ?? o.DishText;
        }

        /// <param name="full">false = chỉ số tổng (danh sách tuần, tuần trước, FC bước 1).</param>
        public async Task<WeekBoardModel> GetWeekBoardAsync(DateTime weekStart, OrderWeekOverviewModel? overview = null, bool full = true)
        {
            var db = _unitOfWork.DbContext;
            DateTime monday = MondayOf(weekStart);
            var ov = overview ?? (await WeekOverviewCoreAsync(new OrderWeekOverviewRequest { WeekStart = monday }, null, true, true)).Data!;
            var menu = await WeekPlanRules.CommonMenuAsync(db, monday, IsPastOrderWeek(monday));
            var days = Enumerable.Range(0, 7).Select(i => monday.AddDays(i)).ToList();
            decimal target = _rules.Menu.FcWarnPct;
            var board = new WeekBoardModel { WeekStart = monday, MenuId = menu?.Id, Published = WeekPlanRules.Published(menu), FcTargetPct = target };
            // Dữ liệu cũ lập thực đơn theo TỪNG NGÀY: số gợi ý chưa gắn thực đơn lấy thực đơn chung phủ đúng ngày đó.
            DateTime sunday = monday.AddDays(6);
            var dayMenus = await db.Menu.AsNoTracking().Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common && m.EffectiveFrom >= monday && m.EffectiveFrom <= sunday && m.EffectiveTo != null && m.EffectiveTo < sunday
                    && (m.Status == MenuStatus.Published || m.Status == MenuStatus.Expired))
                .OrderByDescending(m => m.CreatedDate).Select(m => new { m.Id, m.EffectiveFrom, m.EffectiveTo }).ToListAsync();
            var maps = await MenuOptionRules.ForDaysAsync(db, ov.ListPart.Select(p => p.MenuId).Append(menu?.Id).Concat(dayMenus.Select(m => (Guid?)m.Id)).Where(m => m != null).Select(m => m!.Value), days, true);

            // Lựa chọn của phần suất: dòng đơn chưa gắn thực đơn → thực đơn chung của tuần; không chọn → lựa chọn nhỏ nhất; lựa chọn không có món ngày đó → chưa có món.
            (Guid? MenuId, MenuOptionModel? Option, bool Custom) Resolve(Guid? menuId, string meal, int? no, DateTime day)
            {
                foreach (Guid? id in new[] { menuId, menu?.Id, dayMenus.FirstOrDefault(m => m.EffectiveFrom <= day && m.EffectiveTo >= day)?.Id }.Distinct())
                {
                    var opts = MenuOptionRules.Of(maps[day], id, meal);
                    if (opts.Count > 0)
                    {
                        int def = opts.Min(o => o.OptionNo);
                        var hit = opts.FirstOrDefault(o => o.OptionNo == (no ?? def));
                        return (id, hit, hit != null && hit.OptionNo != def);
                    }
                }
                return (menuId ?? menu?.Id, null, false);
            }

            var parts = ov.ListPart.Select(p => (P: p, R: Resolve(p.MenuId, p.MealType, p.OptionNo, days[p.Day]))).ToList();
            var special = _services.GetService(typeof(IMealSpecialRequestService)) is IMealSpecialRequestService sp ? await sp.ApprovedPortionsAsync(monday) : [];
            // Phần nguyên liệu thêm phân theo đúng điểm giao × ngày × bữa, không vượt số suất đang hiện ở bước 2.
            var cellQty = parts.GroupBy(x => (x.P.DeliveryLocationId, x.P.Day, x.P.MealType)).ToDictionary(g => g.Key, g => g.Sum(x => x.P.Quantity));
            var extras = special.Where(s => s.DeliveryLocationId != null)
                .Select(s => (S: s, Key: (s.DeliveryLocationId!.Value, (int)(s.MealDate - monday).TotalDays, s.MealType)))
                .Select(x => (x.S, x.Key, Meals: Math.Min(x.S.Portions ?? decimal.MaxValue, cellQty.GetValueOrDefault(x.Key))))
                .Where(x => x.Meals > 0).ToList();

            var total = new Acc();
            var dayAcc = Enumerable.Range(0, 7).Select(_ => new Acc()).ToArray();
            foreach (var (p, r) in parts)
            {
                total.Add(p.Quantity, p.Price, r.Option);
                dayAcc[p.Day].Add(p.Quantity, p.Price, r.Option);
            }
            foreach (var x in extras)
            {
                total.Cost += x.Meals * x.S.ExtraPerMeal;
                dayAcc[x.Key.Item2].Cost += x.Meals * x.S.ExtraPerMeal;
            }
            total.To(into: board);
            board.SpecialCost = extras.Sum(x => x.Meals * x.S.ExtraPerMeal);
            board.NoDishRevenue = parts.Where(x => x.R.Option == null).Sum(x => x.P.Quantity * x.P.Price);
            board.ListDay = [.. dayAcc.Select(a => a.To<WeekMoneyModel>())];
            var points = ov.ListCustomer.SelectMany(c => c.ListPoint.Select(p => (Customer: c, Point: p))).ToList();
            var confirmed = points.Where(x => x.Point.ConfirmState == "CONFIRMED").Select(x => x.Point.DeliveryLocationId).ToHashSet();
            board.ConfirmedPct = total.Q > 0 ? Math.Round(parts.Where(x => confirmed.Contains(x.P.DeliveryLocationId)).Sum(x => x.P.Quantity) / total.Q * 100m, 0) : 0m;
            if (!full)
            {
                return board;
            }
            // Đổi menu đã duyệt đã nằm sẵn trong tổng nguyên liệu – chỉ cộng vào dòng "gồm … yêu cầu đặc biệt" cho khớp tab Yêu cầu đặc biệt.
            board.SpecialCost += _services.GetService(typeof(IMealSpecialRequestService)) is IMealSpecialRequestService swap ? await swap.ApprovedMenuExtraAsync(monday) : 0m;

            var noServe = MenuService.NoServeOf(menu);
            string KeyOf(Guid? menuId, int day, string meal, int no) => $"{menuId}|{day}|{meal}|{no}";

            // ---- Theo menu: từng lựa chọn, từng ngày
            foreach (var g in parts.Where(x => x.R.Option != null).GroupBy(x => (x.R.MenuId, x.P.Day, x.P.MealType, x.R.Option!.OptionNo)))
            {
                var opt = g.First().R.Option!;
                var a = new Acc();
                foreach (var x in g)
                {
                    a.Add(x.P.Quantity, x.P.Price, opt);
                }
                foreach (var x in extras.Where(x => x.Key.Item2 == g.Key.Day && x.Key.MealType == g.Key.MealType))
                {
                    // Suất định lượng riêng nằm ở lựa chọn có món đó của điểm giao; điểm chia nhiều lựa chọn cùng món thì theo tỉ lệ số suất.
                    a.Cost += x.S.ExtraPerMeal * x.Meals * ShareOf(x.S.DishId, x.Key, g.Key.OptionNo, g.Key.MenuId);
                }
                board.ListMenu.Add(a.To(true, new WeekBoardMenuModel
                {
                    Key = KeyOf(g.Key.MenuId, g.Key.Day, g.Key.MealType, opt.OptionNo), Day = g.Key.Day, MealType = g.Key.MealType, MealName = MenuService.MealName(g.Key.MealType), OptionNo = opt.OptionNo,
                    Name = NameOf(opt, g.Key.MealType), MainText = MainTextOf(opt), DishText = opt.DishText, Custom = g.First().R.Custom, UnitCost = opt.Cost, AvgPrice = a.Q > 0 ? a.Rev / a.Q : null,
                    ListDish = [.. opt.ListDish.Select(d => new WeekBoardDishModel { DishId = d.DishId, Name = d.DishName, Cost = d.Cost, Missing = d.Cost == null })],
                }));
            }
            board.ListMenu = [.. board.ListMenu.OrderBy(m => m.Day).ThenBy(m => MenuService.MealRank(m.MealType)).ThenBy(m => m.OptionNo)];

            // Phần của lựa chọn trong số suất định lượng riêng: chia theo số suất của các lựa chọn CÓ món đó tại điểm giao.
            decimal ShareOf(Guid dish, (Guid Loc, int Day, string Meal) key, int option, Guid? menuId)
            {
                var mine = parts.Where(x => x.P.DeliveryLocationId == key.Loc && x.P.Day == key.Day && x.P.MealType == key.Meal && x.R.Option != null).ToList();
                var has = mine.Where(x => x.R.Option!.ListDish.Any(d => d.DishId == dish)).ToList();
                var pool = has.Count > 0 ? has : mine;
                decimal sum = pool.Sum(x => x.P.Quantity);
                return sum <= 0 ? 0m : pool.Where(x => x.R.Option!.OptionNo == option && x.R.MenuId == menuId).Sum(x => x.P.Quantity) / sum;
            }

            // ---- Kế hoạch cả tuần: bữa × ngày, từng lựa chọn một dòng nhỏ, định lượng riêng tách dòng
            foreach (string meal in MenuSetRules.Meals.OrderBy(MenuService.MealRank))
            {
                var row = new WeekBoardMealModel { MealType = meal, MealName = MenuService.MealName(meal), Portions = parts.Where(x => x.P.MealType == meal).Sum(x => x.P.Quantity) };
                for (int i = 0; i < 7; i++)
                {
                    var here = parts.Where(x => x.P.MealType == meal && x.P.Day == i).ToList();
                    var cell = new WeekBoardMealCellModel
                    {
                        Portions = here.Sum(x => x.P.Quantity), NoDish = here.Where(x => x.R.Option == null).Sum(x => x.P.Quantity), NoServe = noServe.Contains($"{i + 1}|{meal}"),
                    };
                    var sizes = extras.Where(x => x.Key.Item2 == i && x.Key.MealType == meal).GroupBy(x => x.Key.Item1)
                        .Select(g => (Loc: g.Key, Meals: g.Max(x => x.Meals), Text: string.Join(", ", g.OrderBy(x => x.S.DishName).Select(x => $"{x.S.DishName} {x.S.SizeText}")), Dish: g.First().S.DishId)).ToList();
                    foreach (var g in here.Where(x => x.R.Option != null).GroupBy(x => (x.R.MenuId, x.R.Option!.OptionNo)).OrderBy(g => g.Key.OptionNo))
                    {
                        var opt = g.First().R.Option!;
                        decimal sized = sizes.Sum(s => s.Meals * ShareOf(s.Dish, (s.Loc, i, meal), opt.OptionNo, g.Key.MenuId));
                        decimal qty = g.Sum(x => x.P.Quantity) - sized;
                        if (qty > 0)
                        {
                            cell.ListItem.Add(new WeekBoardItemModel
                            {
                                Text = MenuService.IsChoiceMeal(meal) && opt.IsWeekOption ? $"{opt.OptionName}: {MainTextOf(opt)}" : MainTextOf(opt),
                                Quantity = qty, Custom = g.First().R.Custom, Key = KeyOf(g.Key.MenuId, i, meal, opt.OptionNo),
                            });
                        }
                    }
                    if (!MenuService.IsChoiceMeal(meal))
                    {
                        cell.ListItem = [.. cell.ListItem.OrderBy(x => x.Custom).ThenByDescending(x => x.Quantity)];
                    }
                    cell.ListItem.AddRange(sizes.GroupBy(s => s.Text).Select(g => new WeekBoardItemModel { Text = g.Key, Quantity = g.Sum(s => s.Meals), Custom = true, Size = true }));
                    row.ListCell.Add(cell);
                }
                board.ListMeal.Add(row);
            }

            // ---- Theo khách hàng: khách → điểm giao → bữa × ngày
            var byPoint = parts.ToLookup(x => x.P.DeliveryLocationId);
            var over = new List<WeekBoardAttentionModel>();
            foreach (var c in ov.ListCustomer)
            {
                var cAcc = new Acc();
                var cDay = Enumerable.Range(0, 7).Select(_ => new Acc()).ToArray();
                var cm = new WeekBoardCustomerModel { CustomerId = c.CustomerId, Name = c.CustomerName };
                foreach (var p in c.ListPoint)
                {
                    var pAcc = new Acc();
                    var pm = new WeekBoardPointModel { DeliveryLocationId = p.DeliveryLocationId, Name = p.LocationName, Confirmed = p.ConfirmState == "CONFIRMED" };
                    foreach (var g in byPoint[p.DeliveryLocationId].GroupBy(x => x.P.MealType).OrderBy(g => MenuService.MealRank(g.Key)))
                    {
                        var mAcc = new Acc();
                        var mm = new WeekBoardPointMealModel { MealType = g.Key, MealName = MenuService.MealName(g.Key), Price = g.First().P.Price };
                        for (int i = 0; i < 7; i++)
                        {
                            var a = new Acc();
                            var cell = new WeekBoardPointCellModel();
                            var ex = extras.Where(x => x.Key == (p.DeliveryLocationId, i, g.Key)).ToList();
                            foreach (var o in g.Where(x => x.P.Day == i).GroupBy(x => (x.R.MenuId, No: x.R.Option?.OptionNo ?? x.P.OptionNo ?? 0, x.P.Price)).OrderBy(o => o.Key.No))
                            {
                                var opt = o.First().R.Option;
                                var oa = new Acc();
                                foreach (var x in o)
                                {
                                    foreach (var t in new[] { oa, a, mAcc, pAcc, cAcc, cDay[i] })
                                    {
                                        t.Add(x.P.Quantity, x.P.Price, opt);
                                    }
                                    cell.Suggested |= x.P.Suggested;
                                }
                                decimal add = opt == null ? 0m : ex.Sum(x => x.S.ExtraPerMeal * x.Meals * ShareOf(x.S.DishId, x.Key, opt.OptionNo, o.Key.MenuId))
                                    * (o.Sum(x => x.P.Quantity) / Math.Max(1m, g.Where(x => x.P.Day == i && x.R.Option?.OptionNo == opt.OptionNo && x.R.MenuId == o.Key.MenuId).Sum(x => x.P.Quantity)));
                                foreach (var t in new[] { oa, a, mAcc, pAcc, cAcc, cDay[i] })
                                {
                                    t.Cost += add;
                                }
                                var part = oa.To(true, new WeekBoardPartModel
                                {
                                    Key = opt == null ? null : KeyOf(o.Key.MenuId, i, g.Key, opt.OptionNo), OptionNo = o.Key.No, Name = opt == null ? null : NameOf(opt, g.Key), MainText = opt == null ? null : MainTextOf(opt),
                                    Custom = o.First().R.Custom, Price = o.Key.Price, UnitCost = opt?.Cost,
                                    SizeText = add == 0m && ex.Count == 0 ? null : string.Join(", ", ex.Where(x => opt != null && opt.ListDish.Any(d => d.DishId == x.S.DishId)).Select(x => $"{x.S.DishName} {x.S.SizeText}")) is { Length: > 0 } st ? st : null,
                                });
                                cell.ListPart.Add(part);
                                if (part.FcPct > target)
                                {
                                    over.Add(new WeekBoardAttentionModel
                                    {
                                        Kind = "FC", Text = $"{c.CustomerName}, {p.LocationName}, {MenuService.MealName(g.Key).ToLowerInvariant()} {DayCodes[i]} {days[i]:dd/MM}: {part.SizeText ?? part.MainText}",
                                        FcPct = part.FcPct, Excess = part.Cost - part.Revenue * target / 100m, DeliveryLocationId = p.DeliveryLocationId, Day = i, MealType = g.Key,
                                    });
                                }
                            }
                            mm.ListCell.Add(a.To(into: cell));
                        }
                        pm.ListMeal.Add(mAcc.To(into: mm));
                    }
                    cm.ListPoint.Add(pAcc.To(into: pm));
                }
                cm.ListDay = [.. cDay.Select(a => a.To<WeekMoneyModel>())];
                board.ListCustomer.Add(cAcc.To(into: cm));
            }

            // ---- Cần chú ý: suất chưa có món trước, rồi chỗ vượt FC nặng nhất trước, cuối cùng món thiếu giá
            board.ListAttention.AddRange(parts.Where(x => x.R.Option == null).GroupBy(x => (x.P.Day, x.P.MealType)).OrderBy(g => g.Key.Day).ThenBy(g => MenuService.MealRank(g.Key.MealType)).Select(g => new WeekBoardAttentionModel
            {
                Kind = "NO_DISH", Day = g.Key.Day, MealType = g.Key.MealType,
                Text = $"{MenuService.MealName(g.Key.MealType)} {DayCodes[g.Key.Day]} {days[g.Key.Day]:dd/MM}: {ProductionRules.NumVi(g.Sum(x => x.P.Quantity))} suất chưa có món, chưa tính được giá thành",
            }));
            board.ListAttention.AddRange(over.OrderByDescending(x => x.Excess));
            var missing = board.ListMenu.SelectMany(m => m.ListDish).Where(d => d.Missing).GroupBy(d => d.DishId).Select(g => g.First().Name).ToList();
            if (missing.Count > 0)
            {
                board.ListAttention.Add(new WeekBoardAttentionModel
                {
                    Kind = "MISSING_COST", Text = $"{missing.Count} món chưa có giá, tiền nguyên liệu thấp hơn thật: {string.Join(", ", missing.Take(3))}{(missing.Count > 3 ? $" và {missing.Count - 3} món khác" : string.Empty)}",
                });
            }

            board.Off = await OffBoardAsync(monday, ov, menu?.Id);
            var prev = await GetWeekBoardAsync(monday.AddDays(-7), null, false);
            board.Prev = prev.Portions > 0 ? new WeekMoneyModel { Portions = prev.Portions, Revenue = prev.Revenue, Cost = prev.Cost, FcPct = prev.FcPct, Profit = prev.Profit, NoDish = prev.NoDish, MissingCost = prev.MissingCost } : null;
            return board;

            string NameOf(MenuOptionModel o, string meal) => o.OptionName ?? o.SetName ?? (o.OptionNo <= 1 ? "Menu mặc định" : MenuService.OptionName(meal, o.OptionNo));
        }

        /// <summary>D-232 (n): đơn của tuần không nằm trong bảng bước 2 – chia theo lý do. Chỉ đọc.</summary>
        private async Task<WeekBoardOffModel> OffBoardAsync(DateTime monday, OrderWeekOverviewModel ov, Guid? commonMenuId)
        {
            var db = _unitOfWork.DbContext;
            DateTime end = monday.AddDays(7);
            var shown = ov.ListCustomer.SelectMany(c => c.ListPoint).SelectMany(p => p.ListCell).Where(c => c.OrderId != null).Select(c => c.OrderId!.Value).ToHashSet();
            var orders = (await (from o in db.Order.AsNoTracking()
                                 join c in db.Customer.AsNoTracking() on o.CustomerId equals c.Id into cj
                                 from c in cj.DefaultIfEmpty()
                                 join l in db.CustomerDeliveryLocation.AsNoTracking() on o.DeliveryLocationId equals (Guid?)l.Id into lj
                                 from l in lj.DefaultIfEmpty()
                                 where !o.IsDeleted && o.Status != OrderStatus.Cancelled && o.MealDate >= monday && o.MealDate < end
                                 select new
                                 {
                                     o.Id, No = o.OrderNumber ?? o.OrderNo, o.MealDate, o.Status, o.CustomerId, o.DeliveryLocationId, o.ExtraReasonCode,
                                     Customer = c != null ? c.DisplayName ?? c.Name : null, CustomerOff = c == null || c.IsDeleted || (c.Status != null && c.Status != ActiveStatus),
                                     Location = l != null ? l.Name : null, LocationOff = l == null || l.IsDeleted || (l.Status != null && l.Status != ActiveStatus),
                                 }).ToListAsync()).Where(o => !shown.Contains(o.Id)).ToList();
            var off = new WeekBoardOffModel();
            if (orders.Count == 0)
            {
                return new Acc().To(into: off);
            }
            var ids = orders.Select(o => o.Id).ToList();
            var lines = (await db.OrderLine.AsNoTracking().Where(l => ids.Contains(l.OrderId) && !l.IsDeleted && l.Quantity > 0)
                .Select(l => new { l.OrderId, l.MenuId, l.MealType, l.MenuOptionNo, l.Quantity, l.UnitPrice }).ToListAsync()).ToLookup(l => l.OrderId);
            var maps = await MenuOptionRules.ForDaysAsync(db, lines.SelectMany(g => g).Select(l => l.MenuId ?? commonMenuId).Where(m => m != null).Select(m => m!.Value), orders.Select(o => o.MealDate.Date).Distinct().ToList(), true);
            var customers = ov.ListCustomer.Select(c => c.CustomerId).ToHashSet();
            var all = new Acc();
            foreach (var g in orders.GroupBy(o =>
                    o.ExtraReasonCode != null ? (1, "EXTRA", "Đơn phát sinh")
                    : o.DeliveryLocationId == null ? (6, "NO_LOCATION", "Đơn không có điểm giao")
                    : o.CustomerOff ? (4, "CUSTOMER_OFF", "Khách đã ngừng")
                    : o.LocationOff ? (3, "LOCATION_OFF", "Điểm giao đã ngừng")
                    : !customers.Contains(o.CustomerId) ? (5, "NO_CONTRACT", "Hết hợp đồng")
                    : (2, "DUPLICATE", "Đơn trùng điểm giao, trùng ngày")).OrderBy(g => g.Key.Item1))
            {
                var ra = new Acc();
                var reason = new WeekBoardOffReasonModel { Code = g.Key.Item2, Name = g.Key.Item3 };
                foreach (var o in g.OrderBy(o => o.MealDate).ThenBy(o => o.Customer))
                {
                    var oa = new Acc();
                    foreach (var l in lines[o.Id])
                    {
                        var opts = MenuOptionRules.Of(maps[o.MealDate.Date], l.MenuId ?? commonMenuId, l.MealType);
                        var opt = opts.Count == 0 ? null : opts.FirstOrDefault(x => x.OptionNo == (l.MenuOptionNo ?? opts.Min(y => y.OptionNo)));
                        // Ngoài đăng ký: doanh thu tính cả suất chưa có món (đơn thật, chỉ để xem) – nguyên liệu chỉ tính khi có món.
                        foreach (var a in new[] { oa, ra, all })
                        {
                            a.Add(l.Quantity, l.UnitPrice ?? 0m, opt);
                            a.Rev += opt == null ? l.Quantity * (l.UnitPrice ?? 0m) : 0m;
                        }
                    }
                    reason.ListOrder.Add(new WeekBoardOffOrderModel
                    {
                        OrderId = o.Id, OrderNumber = o.No, MealDate = o.MealDate, CustomerName = o.Customer, LocationName = o.Location, StatusName = OrderStatus.Label(o.Status), Portions = oa.Q, Revenue = oa.Rev, Cost = oa.Cost,
                    });
                }
                off.ListReason.Add(ra.To(into: reason));
            }
            return all.To(into: off);
        }

        /// <summary>D-228 (l), D-232: người xem không có quyền tiền, hoặc thực đơn chưa công bố → bỏ mọi con số tiền khỏi dữ liệu trả về (không chỉ ẩn trên màn).</summary>
        public static void StripBoardMoney(WeekBoardModel b)
        {
            static void Clear(WeekMoneyModel? m)
            {
                if (m != null)
                {
                    (m.Revenue, m.Cost, m.FcPct, m.Profit) = (null, null, null, null);
                }
            }
            Clear(b);
            Clear(b.Prev);
            Clear(b.Off);
            (b.SpecialCost, b.NoDishRevenue) = (null, null);
            b.ListDay.ForEach(Clear);
            foreach (var m in b.ListMenu)
            {
                Clear(m);
                (m.UnitCost, m.AvgPrice) = (null, null);
                m.ListDish.ForEach(d => d.Cost = null);
            }
            foreach (var c in b.ListCustomer)
            {
                Clear(c);
                c.ListDay.ForEach(Clear);
                foreach (var p in c.ListPoint)
                {
                    Clear(p);
                    foreach (var m in p.ListMeal)
                    {
                        Clear(m);
                        m.Price = null;
                        foreach (var cell in m.ListCell)
                        {
                            Clear(cell);
                            foreach (var x in cell.ListPart)
                            {
                                Clear(x);
                                (x.Price, x.UnitCost) = (null, null);
                            }
                        }
                    }
                }
            }
            b.ListAttention.RemoveAll(a => a.Kind != "NO_DISH");
            foreach (var r in b.Off.ListReason)
            {
                Clear(r);
                r.ListOrder.ForEach(o => (o.Revenue, o.Cost) = (null, null));
            }
        }
    }
}
