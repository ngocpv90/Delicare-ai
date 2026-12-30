using AppDelicare.Data.Share;
using AppDelicare.Services.Interface;
using System.Net;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using AppDelicare.Services.Implement.CustomerChannel;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// UI-6.15 (D-96): màn "Đơn hàng theo ngày" – theo dõi 1 ngày ăn + xử lý việc phát sinh. Một bảng: khách → điểm giao (cả điểm chưa có đơn, ô dự báo) → đơn
    /// (số theo buổi + lựa chọn, tiến độ, cần chú ý); 4 chỉ số; giờ chốt. Đơn phát sinh nhận biết qua dấu <c>[PHAT_SINH:lý do]</c> trong ghi chú (do
    /// <c>Order/CreateExtra</c> ghi) – đơn cũ không có dấu coi là đơn tuần. Không thêm bảng / cột.
    /// </summary>
    public partial class OrderService
    {
        public static readonly string[] ExtraReasons = ["EVENT", "ADDON", "COMPENSATION", "OTHER"];

        public static string ExtraReasonLabel(string? code) => code switch
        {
            "EVENT" => "Sự kiện / tiệc",
            "ADDON" => "Khách đặt thêm",
            "COMPENSATION" => "Đơn bù do phản ánh",
            _ => "Khác",
        };

        /// <summary>Lý do đơn phát sinh – cột Order.ExtraReasonCode (GAP-COL-1 P2, trước là thẻ "[PHAT_SINH:…]" trong ghi chú); null = đơn tuần.</summary>
        public static string? ExtraReasonOf(Model.Entity.Order order) => order.ExtraReasonCode;

        private static int ProgressOf(string? status) => status switch
        {
            OrderStatus.Confirmed => 1,
            OrderStatus.Locked => 2,
            OrderStatus.InProduction => 3,
            OrderStatus.Delivered => 4,
            OrderStatus.Reconciled => 5,
            OrderStatus.Cancelled => -1,
            _ => 0,
        };

        /// <summary>KD-1.0 (D-165 ③): mã nhãn Cần chú ý – yêu cầu sửa sau chốt quá hạn duyệt / bot khách từ chối sau giờ chốt.</summary>
        public const string AttentionExpired = "APPROVAL_EXPIRED", AttentionBotRefused = "BOT_REFUSED";

        public async Task<IResult<OrderDayModel>> GetDay(OrderDayRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime day = (request.MealDate ?? _clock.Today.AddDays(1)).Date;
                DateTime now = _clock.Now;
                var model = new OrderDayModel
                {
                    MealDate = day, WeekStart = MondayOf(day), CutoffAt = CutoffOf(day),
                    ReminderSent = now >= day.AddDays(-1).AddHours(18),
                    ChangeWindow = ChangeWindowOf(day), ClosedAt = OrderChangeWindow.ClosedAt(day),
                    Now = now, WeekLockAt = WeekLockOf(day), WeekLocked = !DayWeekOpen(day),
                };
                var (points, contracts) = await WeekPointsAsync(day, request.BranchId);
                // WeekPointsAsync lấy hợp đồng giao với [day, day + 7) – chỉ giữ khách có hợp đồng phủ đúng ngày.
                points = points.Where(p => (contracts.GetValueOrDefault(p.CustomerId) ?? []).Any(r => r.From.Date <= day && (r.To == null || r.To.Value.Date >= day))).ToList();
                var customerIds = points.Select(p => p.CustomerId).Distinct().ToList();
                var orders = await db.Order.AsNoTracking()
                    .Where(o => !o.IsDeleted && o.MealDate == day && (request.BranchId == null || db.Customer.Any(c => c.Id == o.CustomerId && c.BranchId == request.BranchId)))
                    .Select(o => new { o.Id, o.CustomerId, o.DeliveryLocationId, o.Status, Qty = o.TotalQuantity ?? 0m, Amount = o.TotalAmount ?? 0m, No = o.OrderNumber ?? o.OrderNo, o.Note, o.ExtraReasonCode, o.CreatedDate })
                    .ToListAsync();
                var orderIds = orders.Select(o => o.Id).ToList();
                var lines = await db.OrderLine.AsNoTracking().Where(l => orderIds.Contains(l.OrderId) && !l.IsDeleted && l.Quantity > 0)
                    .Select(l => new { l.OrderId, l.MealType, l.MenuOptionNo, l.Quantity, l.MenuId, l.UnitPrice, l.ContractMealId }).ToListAsync();
                // MENU-SET-3 (D-207 g): tên menu theo lựa chọn của ngày (Menu trong ngày, ▸ số theo menu, báo FC theo giá khách).
                // DHN-1: áp cả đổi món đã duyệt sau công bố → tên món trên màn đúng món bếp nấu (như bước 3, bước 4, bảng Tuần).
                var commonMenu = await WeekPlanRules.CommonMenuAsync(db, model.WeekStart, IsPastOrderWeek(model.WeekStart));
                var dayOptions = (await MenuOptionRules.ForDaysAsync(db, lines.Select(l => l.MenuId).Append(WeekPlanRules.Published(commonMenu) ? commonMenu!.Id : null).Where(m => m != null).Select(m => m!.Value), [day], true))[day];
                // TDM-6 (AC 11, TDM-QĐ20): chỉ tuần kiểu Chọn từng món hiện món chính ở cột Menu; tuần Theo menu / tuần cũ chưa ghi kiểu giữ chữ như trước.
                var lineMenuIds = lines.Where(l => l.MenuId != null).Select(l => l.MenuId!.Value).Distinct().ToList();
                var dishModeMenus = (await db.Menu.AsNoTracking().Where(m => lineMenuIds.Contains(m.Id)).ToListAsync())
                    .Where(m => MenuService.ModeOf(m) == MenuService.ModeDish).Select(m => m.Id).ToHashSet();
                var pending = await db.ApprovalRequest.AsNoTracking()
                    .Where(a => !a.IsDeleted && a.BusinessId != null && orderIds.Contains(a.BusinessId.Value) && (a.RequestStatus == "Pending" || a.RequestStatus == "InProgress"))
                    .Select(a => new { a.Id, a.BusinessId, a.BusinessType, a.RequestedBy }).ToListAsync();
                // APR-SELF-1: người gửi không tự duyệt (BusinessRules:ApprovalBlockSelfApproval, admin theo ApprovalAdminSelfApproveAllowed) – cùng luật hộp Phê duyệt.
                Guid? meId = (_services.GetService(typeof(ICurrentActor)) as ICurrentActor)?.Actor?.UserId;
                bool meAdmin = meId is { } mid && _services.GetService(typeof(IPermissionService)) is IPermissionService ps && (await ps.GetAsync(mid)).IsAdmin;
                bool SelfBlocked(Guid? requestedBy) => _rules.ApprovalBlockSelfApproval && requestedBy != null && requestedBy == meId && (!meAdmin || !_rules.ApprovalAdminSelfApproveAllowed);
                // KD-1.0 (D-165 ③): yêu cầu sửa sau chốt quá hạn duyệt (engine FIX-E2E-1.2 → Expired) + bot khách đã từ chối sau giờ chốt – cùng hàm cho cột Cần chú ý và thẻ việc.
                var expired = await db.ApprovalRequest.AsNoTracking()
                    .Where(a => !a.IsDeleted && a.BusinessId != null && orderIds.Contains(a.BusinessId.Value) && a.BusinessType == OrderStatus.ChangeAfterCutoffBusinessType && a.RequestStatus == "Expired")
                    .Select(a => a.BusinessId!.Value).Distinct().ToListAsync();
                var botRefused = await BotRefusalLog.OrdersAsync(db, orderIds, day.AddDays(-2));
                var owners = await db.Customer.AsNoTracking().Where(c => customerIds.Contains(c.Id) || orders.Select(o => o.CustomerId).Contains(c.Id)).Select(c => new { c.Id, c.UserAssignId }).ToDictionaryAsync(c => c.Id, c => c.UserAssignId);
                var forecasts = await db.Forecast.AsNoTracking()
                    .Where(f => !f.IsDeleted && f.Status == ForecastPublished && customerIds.Contains(f.CustomerId) && f.ForecastDate.Date == day)
                    .GroupBy(f => new { f.CustomerId, f.DeliveryLocationId })
                    .Select(g => new { g.Key.CustomerId, g.Key.DeliveryLocationId, Qty = g.Sum(x => x.ForecastQuantity) }).ToListAsync();
                // DNG-1.1 (D-170 e): so tuần trước – đơn tuần (không phát sinh, không hủy) cùng thứ tuần trước theo điểm giao.
                DateTime prevDay = day.AddDays(-7);
                var prevOrders = await db.Order.AsNoTracking()
                    .Where(o => !o.IsDeleted && o.MealDate == prevDay && o.Status != OrderStatus.Cancelled && o.DeliveryLocationId != null && customerIds.Contains(o.CustomerId))
                    .Select(o => new { o.Id, o.DeliveryLocationId, Qty = o.TotalQuantity ?? 0m, o.ExtraReasonCode }).ToListAsync();
                var lastWeek = prevOrders.Where(o => o.ExtraReasonCode == null).GroupBy(o => o.DeliveryLocationId!.Value).ToDictionary(g => g.Key, g => g.Sum(x => x.Qty));
                // DHN-1 (D-233 c): số cùng thứ tuần trước theo từng bữa, số gợi ý theo bữa, số chờ duyệt theo bữa, bữa Không phục vụ, tổng 7 ngày của thanh ngày.
                var prevWeekIds = prevOrders.Where(o => o.ExtraReasonCode == null).ToDictionary(o => o.Id, o => o.DeliveryLocationId!.Value);
                var prevKeys = prevWeekIds.Keys.ToList();
                var lastWeekMeal = (await db.OrderLine.AsNoTracking().Where(l => prevKeys.Contains(l.OrderId) && !l.IsDeleted && l.Quantity > 0)
                        .GroupBy(l => new { l.OrderId, l.MealType }).Select(g => new { g.Key.OrderId, g.Key.MealType, Qty = g.Sum(x => x.Quantity) }).ToListAsync())
                    .GroupBy(l => (prevWeekIds[l.OrderId], ProductionRules.OptionKey.Meal(l.MealType))).ToDictionary(g => g.Key, g => g.Sum(x => x.Qty));
                var suggestMeal = day < _clock.Today ? [] : (await db.Forecast.AsNoTracking()
                        .Where(f => !f.IsDeleted && f.Status == ForecastPublished && customerIds.Contains(f.CustomerId) && f.ForecastDate.Date == day && f.MealType != null && f.DeliveryLocationId != null)
                        .GroupBy(f => new { f.DeliveryLocationId, f.MealType }).Select(g => new { g.Key.DeliveryLocationId, g.Key.MealType, Qty = g.Sum(x => x.ForecastQuantity) }).ToListAsync())
                    .GroupBy(f => (f.DeliveryLocationId!.Value, ProductionRules.OptionKey.Meal(f.MealType))).ToDictionary(g => g.Key, g => g.Sum(x => x.Qty));
                var pendingMeals = await PendingMealChangesAsync(db, orderIds);
                await FillWeekDaysAsync(model, commonMenu, request.BranchId);
                var noServe = await _services.GetRequiredService<IMenuService>().NoServeMealsAsync(day);
                // DNG-1.1 (D-169 g): trạng thái gửi khách của tuần chứa ngày (nhật ký tuần) cho điểm chưa có đơn.
                DateTime dayMonday = MondayOf(day);
                var weekSent = await OrderWeekLog.StateAsync(db, points.Select(p => p.LocationId).Distinct().ToList(), dayMonday, [OrderWeekLog.Sent], dayMonday);
                var activeContractIds = await db.Contract.AsNoTracking()
                    .Where(c => !c.IsDeleted && c.Status == ContractStatus.Active && customerIds.Contains(c.CustomerId) && c.EffectiveFrom <= day && (c.EffectiveTo == null || c.EffectiveTo >= day))
                    .Select(c => new { c.Id, c.CustomerId }).ToListAsync();
                var contractIds = activeContractIds.Select(c => c.Id).ToList();
                var customerMeals = (await db.ContractMeal.AsNoTracking()
                        .Where(m => contractIds.Contains(m.ContractId) && !m.IsDeleted && m.MealType != null).Select(m => new { m.Id, m.ContractId, m.MealType, m.Status }).ToListAsync())
                    .Join(activeContractIds, m => m.ContractId, c => c.Id, (m, c) => (c.CustomerId, m.Id, Meal: ProductionRules.OptionKey.Meal(m.MealType), Active: m.Status == null || m.Status == ActiveStatus)).ToList();
                var contractMeals = customerMeals.Select(m => m.Meal).Distinct().ToList();
                var mealsOfCustomer = customerMeals.Where(m => m.Active).ToLookup(m => m.CustomerId);
                bool dayOpen = model.ChangeWindow == OrderChangeWindow.Free && model.WeekLocked;

                // Ô trống theo hợp đồng: suất hợp đồng, số tuần trước, gợi ý, món chính của thực đơn tuần.
                List<OrderDayMealModel> EmptyMeals(Guid customerId, Guid locationId, IEnumerable<string> have, bool noOrder) => [.. mealsOfCustomer[customerId]
                    .Where(m => !have.Contains(m.Meal) && !noServe.Contains(m.Meal)).GroupBy(m => m.Meal).OrderBy(g => MealRank(g.Key)).Select(g =>
                    {
                        var main = MenuOptionRules.Of(dayOptions, commonMenu?.Id, g.Key).OrderBy(o => o.OptionNo).FirstOrDefault();
                        return new OrderDayMealModel
                        {
                            MealType = g.Key, ContractMealId = g.Select(m => m.Id).Distinct().Count() == 1 ? g.First().Id : null,
                            LastWeek = lastWeekMeal.TryGetValue((locationId, g.Key), out decimal lwm) ? lwm : null,
                            Suggestion = noOrder && suggestMeal.TryGetValue((locationId, g.Key), out decimal sg) && sg > 0 ? sg : null,
                            ListOption = main == null || main.ListDish.Count == 0 ? [] : [new OrderDayOptionModel { OptionNo = main.OptionNo, IsDefault = true, MainName = MainTextOf(main), DishText = main.DishText, OptionName = main.OptionName }],
                        };
                    })];
                string[] order = ["SANG", "TRUA", "TOI", "DEM"];
                model.ListMealType = order.Where(m => contractMeals.Contains(m) || lines.Any(l => l.MealType == m)).ToList();
                foreach (var m in model.ListMealType)
                {
                    model.MealTotal[m] = 0m;
                }
                bool locked = now >= model.CutoffAt;
                // Khách có đơn nhưng điểm giao ngoài danh sách (vd. hợp đồng đã hết) – vẫn hiện đơn.
                // DHN-1: đơn không có điểm giao cũng hiện, để tổng ngày bằng cột ngày của bảng Tuần.
                var knownPoints = points.Select(p => p.LocationId).ToHashSet();
                var extraPoints = orders.Where(o => !knownPoints.Contains(o.DeliveryLocationId ?? Guid.Empty)).Select(o => (o.CustomerId, Location: o.DeliveryLocationId ?? Guid.Empty)).Distinct().ToList();
                if (extraPoints.Count > 0)
                {
                    var locIds = extraPoints.Select(x => x.Location).ToList();
                    var cusIds = extraPoints.Select(x => x.CustomerId).Distinct().ToList();
                    var locs = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => locIds.Contains(l.Id)).Select(l => new { l.Id, l.CustomerId, l.Code, l.Name }).ToDictionaryAsync(l => l.Id);
                    var cus = await db.Customer.AsNoTracking().Where(c => cusIds.Contains(c.Id)).Select(c => new { c.Id, c.Code, Name = c.DisplayName ?? c.Name }).ToDictionaryAsync(c => c.Id);
                    points.AddRange(extraPoints.Select(x => new WeekPoint(x.CustomerId, cus.GetValueOrDefault(x.CustomerId)?.Code, cus.GetValueOrDefault(x.CustomerId)?.Name ?? "Khách đã xóa", x.Location,
                        locs.GetValueOrDefault(x.Location)?.Code, locs.GetValueOrDefault(x.Location)?.Name ?? "Không có điểm giao")));
                }
                foreach (var group in points.GroupBy(p => p.CustomerId))
                {
                    var first = group.First();
                    var customer = new OrderDayCustomerModel { CustomerId = first.CustomerId, CustomerCode = first.CustomerCode, CustomerName = first.CustomerName, UserAssignId = owners.GetValueOrDefault(first.CustomerId) };
                    foreach (var m in model.ListMealType)
                    {
                        customer.MealTotal[m] = 0m;
                    }
                    foreach (var p in group)
                    {
                        decimal? fc = forecasts.Where(f => f.CustomerId == p.CustomerId && f.DeliveryLocationId == p.LocationId).Select(f => (decimal?)f.Qty).FirstOrDefault();
                        var pointOrders = orders.Where(o => (o.DeliveryLocationId ?? Guid.Empty) == p.LocationId && (o.CustomerId == p.CustomerId || knownPoints.Contains(p.LocationId))).OrderBy(o => o.ExtraReasonCode == null ? 0 : 1).ThenBy(o => o.CreatedDate).ToList();
                        customer.PointCount++;
                        model.PointCount++;
                        if (pointOrders.Any(o => o.Status != OrderStatus.Cancelled))
                        {
                            model.PointsWithOrder++;
                        }
                        // DHN-1: đơn tuần đã hủy (kể cả hủy do Hoàn tác) → vẫn còn dòng trống để nhập lại; không nhắc "Chưa có số" vì đơn đã được xử lý.
                        bool onlyCancelled = pointOrders.Count > 0 && pointOrders.All(o => o.Status == OrderStatus.Cancelled) && dayOpen && knownPoints.Contains(p.LocationId);
                        if (pointOrders.Count == 0 || onlyCancelled)
                        {
                            var row = new OrderDayRowModel
                            {
                                DeliveryLocationId = p.LocationId, LocationCode = p.LocationCode, LocationName = p.LocationName, Forecast = fc, Progress = 0,
                                Suggestion = fc is > 0 ? fc : null, LastWeek = lastWeek.TryGetValue(p.LocationId, out var lwNo) ? lwNo : null,
                            };
                            (row.WeekState, row.WeekStateText) = weekSent.ContainsKey(p.LocationId) ? ("WAIT", "Chờ khách – tự xác nhận 20:00 Thứ 6")
                                : row.Suggestion != null ? ("UNSENT", "Chưa gửi khách") : ("NEW", "Chưa có số");
                            row.ListEmptyMeal = EmptyMeals(p.CustomerId, p.LocationId, [], true);
                            row.Editable = dayOpen && row.ListEmptyMeal.Count > 0;
                            if (onlyCancelled)
                            {
                                row.ListAttention.Add(new OrderDayAttentionModel { Code = "NO_NUMBER", Label = "Đơn cũ đã hủy", Tone = "info" });
                            }
                            else if (!locked)
                            {
                                row.ListAttention.Add(new OrderDayAttentionModel { Code = "NO_NUMBER", Label = model.ReminderSent ? "Chưa có số – 18:00 đã nhắc" : "Chưa có số", Action = "INPUT" });
                            }
                            else
                            {
                                row.ListAttention.Add(new OrderDayAttentionModel { Code = "NO_NUMBER", Label = "Không có đơn (đã chốt)", Tone = "info" });
                            }
                            customer.ListRow.Add(row);
                        }
                        bool firstWeekOrder = true;
                        foreach (var o in pointOrders)
                        {
                            string? extra = o.ExtraReasonCode;
                            var row = new OrderDayRowModel
                            {
                                DeliveryLocationId = p.LocationId, LocationCode = p.LocationCode, LocationName = p.LocationName,
                                OrderId = o.Id, OrderNumber = o.No, Source = extra == null ? "WEEK" : "EXTRA", ExtraReason = extra == null ? null : ExtraReasonLabel(extra),
                                Status = o.Status, StatusName = OrderStatus.Label(o.Status), Progress = ProgressOf(o.Status),
                                Total = o.Qty, Amount = o.Amount, Forecast = extra == null && firstWeekOrder ? fc : null,
                                LastWeek = extra == null && firstWeekOrder && o.Status != OrderStatus.Cancelled && lastWeek.TryGetValue(p.LocationId, out var lw) ? lw : null,
                            };
                            bool weekOrder = extra == null && firstWeekOrder && o.Status != OrderStatus.Cancelled;
                            if (weekOrder)
                            {
                                firstWeekOrder = false;
                            }
                            var dishMeals = new HashSet<string>();
                            foreach (var mg in lines.Where(l => l.OrderId == o.Id).GroupBy(l => l.MealType ?? string.Empty))
                            {
                                if (mg.First().MenuId is { } lineMenuId && dishModeMenus.Contains(lineMenuId))
                                {
                                    dishMeals.Add(mg.Key);
                                }
                                var opts = MenuOptionRules.Of(dayOptions, mg.First().MenuId, mg.Key);
                                int defNo = opts.Count > 0 ? opts.Min(x => x.OptionNo) : 1;
                                var meal = new OrderDayMealModel
                                {
                                    MealType = mg.Key, Quantity = mg.Sum(x => x.Quantity),
                                    ContractMealId = mg.Select(x => x.ContractMealId).Distinct().Count() == 1 && mealsOfCustomer[o.CustomerId].Count(m => m.Meal == ProductionRules.OptionKey.Meal(mg.Key)) <= 1 ? mg.First().ContractMealId : null,
                                    LastWeek = weekOrder && lastWeekMeal.TryGetValue((p.LocationId, ProductionRules.OptionKey.Meal(mg.Key)), out decimal lwm) ? lwm : null,
                                    ListOption = [.. mg.GroupBy(x => x.MenuOptionNo ?? defNo).OrderBy(x => x.Key).Select(x =>
                                    {
                                        var info = opts.FirstOrDefault(y => y.OptionNo == x.Key);
                                        decimal? price = x.Select(y => y.UnitPrice).FirstOrDefault(y => y is > 0);
                                        decimal? fcPct = price is > 0 && info?.Cost > 0 ? Math.Round(info.Cost / price.Value * 100m, 1) : null;
                                        return new OrderDayOptionModel
                                        {
                                            OptionNo = x.Key, Quantity = x.Sum(y => y.Quantity), SetName = info?.SetName ?? info?.DishText, SetCode = info?.SetCode,
                                            IsDefault = x.Key == defNo, FcPct = fcPct, FcOver = fcPct > _rules.KpiIngredientToRevenueMaxPct,
                                            OtherMenu = x.Key != defNo && MenuOptionNeedsApproval(mg.Key, x.Key, info), MainName = info == null ? null : MainTextOf(info), OptionName = info?.OptionName ?? info?.SetName,
                                            DishText = info?.DishText, NoDish = (info == null || info.ListDish.Count == 0) && x.Sum(y => y.Quantity) > 0,
                                            MainText = info == null || info.ListDish.Count == 0 ? null : string.Join(" · ", (info.ListDish.Any(d => d.IsMain) ? info.ListDish.Where(d => d.IsMain) : info.ListDish.Take(1)).Select(d => d.DishName)),
                                        };
                                    })],
                                };
                                row.ListMeal.Add(meal);
                            }
                            if (weekOrder)
                            {
                                row.ListEmptyMeal = EmptyMeals(o.CustomerId, p.LocationId, row.ListMeal.Select(m => ProductionRules.OptionKey.Meal(m.MealType)), false);
                                row.Editable = dayOpen && o.Status is OrderStatus.Draft or OrderStatus.Submitted or OrderStatus.Confirmed && pending.All(a => a.BusinessId != o.Id) && knownPoints.Contains(p.LocationId);
                            }
                            row.ListPending = [.. (pendingMeals.GetValueOrDefault(o.Id) ?? []).Select(x => new OrderDayPendingModel { MealType = x.MealType, OldQuantity = x.Old, NewQuantity = x.New })];
                            row.HasExtra = row.ListMeal.Any(m => m.ListOption.Any(x => !x.IsDefault));
                            // TDM-4 (D-224): cột Menu = món chính từng bữa (bấm ▸ Menu xem đủ món); bữa có suất mà chưa có món → "chưa có món" + cảnh báo đỏ.
                            row.MenuText = string.Join(" · ", row.ListMeal.Where(m => m.ListOption.Any(x => x.MainText != null || x.NoDish || x.SetCode != null))
                                .OrderBy(m => MenuService.MealRank(m.MealType))
                                .Select(m => MenuService.MealName(m.MealType) + ": " + string.Join(dishMeals.Contains(m.MealType) ? " / " : " · ", m.ListOption.Select(x => x.NoDish ? "chưa có món"
                                    : x.SetCode != null || !dishMeals.Contains(m.MealType) ? $"{x.SetName} {DeliveryRules.Num(x.Quantity)}" // kiểu Theo menu / tuần cũ: tên menu (hoặc các món) + số suất như cũ (AC 11)
                                    : m.ListOption.Count > 1 ? $"{x.MainText} {DeliveryRules.Num(x.Quantity)}" : x.MainText))));
                            var noDishMeals = row.ListMeal.Where(m => m.ListOption.Any(x => x.NoDish)).OrderBy(m => MenuService.MealRank(m.MealType)).Select(m => MenuService.MealName(m.MealType)).ToList();
                            if (noDishMeals.Count > 0 && o.Status != OrderStatus.Cancelled)
                            {
                                row.ListAttention.Add(new OrderDayAttentionModel { Code = "NO_DISH", Label = $"{string.Join(", ", noDishMeals)} chưa có món", Tone = "bad" });
                            }
                            if (row.HasExtra)
                            {
                                row.ListAttention.Add(new OrderDayAttentionModel { Code = "MENU_EXTRA", Label = "Có menu thêm", Tone = "info" });
                            }
                            int fcOver = row.ListMeal.Sum(m => m.ListOption.Count(x => x.FcOver));
                            if (fcOver > 0)
                            {
                                row.ListAttention.Add(new OrderDayAttentionModel { Code = "FC_OVER", Label = $"Vượt FC theo giá khách ({fcOver} menu)", Tone = "info" });
                            }
                            if (o.Status == OrderStatus.Cancelled)
                            {
                                model.CancelledCount++;
                                customer.ListRow.Add(row);
                                continue;
                            }
                            foreach (var ml in row.ListMeal)
                            {
                                if (model.MealTotal.ContainsKey(ml.MealType))
                                {
                                    model.MealTotal[ml.MealType] += ml.Quantity;
                                    customer.MealTotal[ml.MealType] += ml.Quantity;
                                }
                            }
                            customer.Total += o.Qty;
                            model.TotalQuantity += o.Qty;
                            model.TotalAmount += o.Amount;
                            if (extra != null)
                            {
                                model.ExtraCount++;
                                row.ListAttention.Add(new OrderDayAttentionModel { Code = "EXTRA", Label = "Đơn phát sinh", Tone = "info" });
                            }
                            var appr = pending.FirstOrDefault(a => a.BusinessId == o.Id);
                            if (appr != null)
                            {
                                row.ListAttention.Add(new OrderDayAttentionModel
                                {
                                    Code = "PENDING_APPROVAL", Action = SelfBlocked(appr.RequestedBy) ? null : "APPROVE", ApprovalRequestId = appr.Id,
                                    Label = (appr.BusinessType == OrderStatus.DeviationBusinessType ? "Lệch số – chờ duyệt"
                                        : appr.BusinessType == OrderStatus.ChangeAfterCutoffBusinessType ? (o.Status == OrderStatus.Draft ? "Thêm đơn sau chốt – chờ duyệt" : "Sửa sau chốt – chờ duyệt") : "Chờ duyệt")
                                        + (SelfBlocked(appr.RequestedBy) ? " (bạn là người gửi – người khác duyệt)" : string.Empty),
                                });
                            }
                            else if (o.Status is OrderStatus.Draft or OrderStatus.Submitted)
                            {
                                row.ListAttention.Add(new OrderDayAttentionModel { Code = "UNCONFIRMED", Label = "Chưa xác nhận", Action = locked ? null : "CONFIRM" });
                            }
                            if (appr == null && expired.Contains(o.Id))
                            {
                                row.ListAttention.Add(new OrderDayAttentionModel { Code = AttentionExpired, Label = "Hết hạn duyệt" });
                            }
                            if (botRefused.Contains(o.Id))
                            {
                                row.ListAttention.Add(new OrderDayAttentionModel { Code = AttentionBotRefused, Label = "Bot đã từ chối" });
                            }
                            // DNG-1.1 (D-170 e): lệch so tuần trước (thay so dự báo) – ngưỡng ForecastVariancePctWarning giữ nguyên.
                            if (row.LastWeek is > 0 && extra == null)
                            {
                                decimal pct = Math.Round((o.Qty - row.LastWeek.Value) / row.LastWeek.Value * 100m, 0);
                                if (Math.Abs(pct) > _rules.ForecastVariancePctWarning && appr == null)
                                {
                                    row.ListAttention.Add(new OrderDayAttentionModel { Code = "DEVIATION", Label = $"Lệch {(pct > 0 ? "+" : "−")}{Math.Abs(pct):0}% so tuần trước" });
                                }
                            }
                            customer.ListRow.Add(row);
                        }
                    }
                    customer.AttentionCount = customer.ListRow.Count(r => r.ListAttention.Any(a => a.Tone == "warn"));
                    model.AttentionCount += customer.AttentionCount;
                    model.ListCustomer.Add(customer);
                }
                model.CustomerCount = model.ListCustomer.Count(c => c.ListRow.Any(r => r.OrderId != null && r.Status != OrderStatus.Cancelled));
                decimal fcTotal = forecasts.Sum(f => f.Qty);
                model.ForecastTotal = fcTotal > 0 ? fcTotal : null;
                decimal weekQty = model.ListCustomer.SelectMany(c => c.ListRow).Where(r => r.Source == "WEEK" && r.Status != OrderStatus.Cancelled).Sum(r => r.Total);
                model.ForecastDeviationPct = fcTotal > 0 ? Math.Round((weekQty - fcTotal) / fcTotal * 100m, 1) : null;
                var shownPoints = points.Select(p => p.LocationId).ToHashSet();
                decimal lwTotal = lastWeek.Where(kv => shownPoints.Contains(kv.Key)).Sum(kv => kv.Value);
                model.LastWeekTotal = lwTotal > 0 ? lwTotal : null;
                model.LastWeekDeviationPct = lwTotal > 0 ? Math.Round((weekQty - lwTotal) / lwTotal * 100m, 1) : null;
                var live = orders.Where(o => o.Status != OrderStatus.Cancelled).ToList();
                // FIX-E2E-1.1 (D-163 h, #15): "Đã chốt" theo trạng thái đơn thật (job 20:00 / chốt tay), không theo giờ – quá giờ mà còn đơn chưa chốt → OVERDUE (báo đỏ).
                model.UnlockedCount = live.Count(o => o.Status is not (OrderStatus.Locked or OrderStatus.InProduction or OrderStatus.Delivered or OrderStatus.Reconciled));
                model.DayState = live.Count > 0 && live.All(o => o.Status is OrderStatus.Delivered or OrderStatus.Reconciled) ? "DELIVERED"
                    : (live.Count > 0 && model.UnlockedCount == 0) || (live.Count == 0 && locked) ? "LOCKED"
                    : locked && model.UnlockedCount > 0 ? "OVERDUE"
                    : "OPEN";
                return Result<OrderDayModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDay: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// "Thêm đơn phát sinh": tạo đơn (cùng luật <c>Order/Create</c>, cho phép điểm đã có đơn tuần – chỉ cảnh báo) + ghi dấu lý do; trước giờ chốt
        /// tự Xác nhận luôn (đơn vào thẳng kế hoạch); sau giờ chốt: lý do làm lý do sửa sau chốt → luồng duyệt hiện có.
        /// </summary>
        public async Task<IResult<OrderDetailModel>> CreateExtra(OrderExtraRequest request)
        {
            try
            {
                string reason = (request.Reason ?? "OTHER").Trim().ToUpperInvariant();
                if (!ExtraReasons.Contains(reason))
                {
                    return Result<OrderDetailModel>.Fail(ConstantHelper.Message.OrderExtraReasonInvalid);
                }
                string text = ExtraReasonLabel(reason) + (string.IsNullOrWhiteSpace(request.Note) ? string.Empty : " – " + request.Note.Trim());
                var created = await CreateCoreAsync(new OrderCreateRequest
                {
                    CustomerId = request.CustomerId, DeliveryLocationId = request.DeliveryLocationId, MealDate = request.MealDate,
                    Note = text, ListLine = request.ListLine ?? [],
                    AfterCutoffReason = IsAfterCutoff(request.MealDate.Date) ? "Đơn phát sinh: " + text : null,
                }, reason);
                if (created.ResponseCode != (int)HttpStatusCode.OK || created.Data?.Order == null || created.Data.ApprovalRequested)
                {
                    return created;
                }
                var warnings = created.Data.ListWarning;
                var confirmed = await Confirm(new OrderActionRequest { Id = created.Data.Order.Id });
                if (confirmed.ResponseCode != (int)HttpStatusCode.OK || confirmed.Data == null)
                {
                    // Không xác nhận được (vd. lệch dự báo cần duyệt) → đơn vẫn tạo, trả về kèm lý do.
                    created.ResponseMessage = confirmed.ResponseMessage;
                    return created;
                }
                confirmed.Data.ListWarning.InsertRange(0, warnings);
                return confirmed;
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateExtra: ", ex.ToString()));
                throw;
            }
        }
    }
}
