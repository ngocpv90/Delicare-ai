using System.Globalization;
using System.Net;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request.Custom;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using AppDelicare.Services.Interface;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// ORD-OPT-1.4 / 1.5 (D-74 g, h): đăng ký suất tuần theo lựa chọn – lưới (buổi × lựa chọn) × 7 ngày cho 1 điểm giao; mỗi ngày = 1 đơn.
    /// Lưu / xác nhận đi qua đúng các nghiệp vụ đơn đang có (Create / UpdateLines / Submit / Confirm) – cùng kiểm tra giờ chốt, duyệt lệch, cảnh báo lệch dự báo.
    /// Phiếu đăng ký Excel mang mã ẩn để tải lên đọc lại đúng ô.
    /// </summary>
    public partial class OrderService
    {
        public const string WeekCreated = "CREATED", WeekUpdated = "UPDATED", WeekUnchanged = "UNCHANGED", WeekSkipped = "SKIPPED",
            WeekError = "ERROR", WeekApproval = "APPROVAL";

        /// <summary>Đánh dấu phiếu đăng ký (ô A1 ẩn): <c>DELICARE_SLIP|khách|điểm giao|thứ Hai yyyy-MM-dd</c>.</summary>
        public const string SlipMarker = "DELICARE_SLIP";

        public static DateTime MondayOf(DateTime date)
        {
            DateTime day = date.Date;
            return day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        }

        private static string Day(DateTime d) => d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        private sealed record WeekKey(Guid ContractMealId, Guid? ShiftId, int? Option);

        public async Task<IResult<OrderWeekModel>> GetWeek(OrderWeekRequest request)
        {
            try
            {
                var (model, error) = await BuildWeekAsync(request.CustomerId, request.DeliveryLocationId, request.WeekStart);
                if (model != null)
                {
                    await FillAveragesAsync(model);
                }
                return error != null ? Result<OrderWeekModel>.Fail(error) : Result<OrderWeekModel>.Success(model!, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeek: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>UI-6.6: TB 4 tuần cùng thứ (chỉ tuần có đơn) theo (buổi, lựa chọn) của điểm giao – cảnh báo lệch, không chặn.</summary>
        private async Task FillAveragesAsync(OrderWeekModel model)
        {
            DateTime since = model.WeekStart.AddDays(-28);
            var lines = await (from o in _unitOfWork.DbContext.Order.AsNoTracking()
                               join l in _unitOfWork.DbContext.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                               where !o.IsDeleted && !l.IsDeleted && o.DeliveryLocationId == model.DeliveryLocationId && o.Status != OrderStatus.Cancelled
                                     && o.MealDate >= since && o.MealDate < model.WeekStart
                               select new { o.MealDate, l.MealType, l.MenuOptionNo, l.Quantity }).ToListAsync();
            foreach (var row in model.ListRow)
            {
                foreach (var cell in row.ListCell)
                {
                    var perWeek = lines.Where(x => x.MealDate.DayOfWeek == cell.MealDate.DayOfWeek && x.MenuOptionNo == row.MenuOptionNo
                            && string.Equals(x.MealType, row.MealType, StringComparison.OrdinalIgnoreCase))
                        .GroupBy(x => x.MealDate.Date).Select(g => g.Sum(x => x.Quantity)).ToList();
                    cell.Average4Weeks = perWeek.Count == 0 ? null : Math.Round(perWeek.Average(), 0);
                }
            }
        }

        /// <summary>
        /// Lưới tuần: hợp đồng Active từng ngày → suất hợp đồng × ca mặc định × lựa chọn của thực đơn áp dụng (điểm giao → khách → thực đơn chung);
        /// đơn đã có của ngày (khách, điểm giao) điền số theo (suất hợp đồng, ca, lựa chọn). Ngày khóa: quá giờ chốt / đơn đã chốt trở đi / đang chờ duyệt / không có hợp đồng.
        /// </summary>
        private async Task<(OrderWeekModel? Model, string? Error)> BuildWeekAsync(Guid customerId, Guid locationId, DateTime anyDay)
        {
            var db = _unitOfWork.DbContext;
            var customer = await db.Customer.AsNoTracking().FirstOrDefaultAsync(c => c.Id == customerId && !c.IsDeleted);
            if (customer == null)
            {
                return (null, string.Format(ConstantHelper.Message.NotExist, "Khách hàng").Trim());
            }
            var location = await db.CustomerDeliveryLocation.AsNoTracking().FirstOrDefaultAsync(l => l.Id == locationId && l.CustomerId == customerId && !l.IsDeleted);
            if (location == null)
            {
                return (null, ConstantHelper.Message.MenuAssignmentLocationMismatch);
            }
            DateTime monday = MondayOf(anyDay), sunday = monday.AddDays(6);
            var model = new OrderWeekModel
            {
                CustomerId = customerId, CustomerName = customer.DisplayName ?? customer.Name, DeliveryLocationId = locationId,
                LocationCode = location.Code, LocationName = location.Name, WeekStart = monday, WeekEnd = sunday, Deadline = CutoffOf(monday),
                MaxSetsPerMeal = Math.Max(1, _rules.Menu.MaxSetsPerMeal), FcTargetPct = _rules.Menu.FcWarnPct,
            };
            DateTime next = sunday.AddDays(1);
            // DKT-3.1b (D-211 o): lưới tuần = đơn tuần (ExtraReasonCode null, sớm nhất mỗi ngày); đơn phát sinh (Đơn hàng theo ngày) không đè số đăng ký, chỉ báo riêng.
            var allOrders = await db.Order.AsNoTracking()
                .Where(o => !o.IsDeleted && o.CustomerId == customerId && o.DeliveryLocationId == locationId && o.MealDate >= monday && o.MealDate < next && o.Status != OrderStatus.Cancelled)
                .ToListAsync();
            var orders = allOrders.Where(o => o.ExtraReasonCode == null).OrderBy(o => o.CreatedDate).ToList();
            var extraByDay = allOrders.Where(o => o.ExtraReasonCode != null).GroupBy(o => o.MealDate.Date).ToDictionary(g => g.Key, g => g.Sum(o => o.TotalQuantity ?? 0m));
            var orderIds = orders.Select(o => o.Id).ToList();
            var orderLines = await db.OrderLine.AsNoTracking().Where(l => orderIds.Contains(l.OrderId) && !l.IsDeleted).ToListAsync();
            // KD-1.4 (D-165 i, ②): mốc chốt lịch tuần (nhãn) + yêu cầu sửa sau chốt đang chờ theo ngày.
            model.WeekLockAt = WeekLockOf(monday);
            model.WeekLocked = model.WeekLockAt is { } wl && _clock.Now >= wl;
            var pendingChange = await PendingChangesAsync(db, orderIds);
            var mealIdsOfLines = orderLines.Where(l => l.ContractMealId != null).Select(l => l.ContractMealId!.Value).Distinct().ToList();
            var mealsById = await db.ContractMeal.AsNoTracking().Where(m => mealIdsOfLines.Contains(m.Id)).ToDictionaryAsync(m => m.Id);
            var shiftNames = await db.Shift.AsNoTracking().Where(s => !s.IsDeleted).ToDictionaryAsync(s => s.Id, s => s.Name);
            var rows = new Dictionary<WeekKey, OrderWeekRowModel>();
            var defaultShift = new Dictionary<string, Shift?>(StringComparer.OrdinalIgnoreCase);

            OrderWeekRowModel RowOf(WeekKey key, ContractMeal meal)
            {
                if (!rows.TryGetValue(key, out var row))
                {
                    row = new OrderWeekRowModel
                    {
                        ContractMealId = meal.Id, MealType = meal.MealType, MealName = meal.MealName, ShiftId = key.ShiftId,
                        ShiftName = key.ShiftId is { } s ? shiftNames.GetValueOrDefault(s) : null, MenuOptionNo = key.Option, IsDefault = key.Option is null or 1,
                        ListCell = Enumerable.Range(0, 7).Select(i => new OrderWeekCellModel { MealDate = monday.AddDays(i) }).ToList(),
                    };
                    rows[key] = row;
                }
                return row;
            }

            for (int i = 0; i < 7; i++)
            {
                DateTime date = monday.AddDays(i);
                var order = orders.FirstOrDefault(o => o.MealDate.Date == date);
                var day = new OrderWeekDayModel
                {
                    MealDate = date, DayOfWeek = MenuService.MenuDayOf(date), CutoffAt = CutoffOf(date),
                    OrderId = order?.Id, OrderNumber = order?.OrderNumber ?? order?.OrderNo, Status = order?.Status, StatusName = order == null ? null : OrderStatus.Label(order.Status),
                    TotalQuantity = order?.TotalQuantity ?? 0m, TotalAmount = order?.TotalAmount ?? 0m,
                    ExtraQuantity = extraByDay.TryGetValue(date, out var ex) ? ex : null,
                };
                if (order != null && pendingChange.TryGetValue(order.Id, out var pc))
                {
                    (day.PendingQuantity, day.PendingDueAt, day.PendingRequestNo) = pc;
                }
                var pending = order == null ? null : await PendingDeviationAsync(order.Id);
                day.LockReason = order != null && order.Status is not (OrderStatus.Draft or OrderStatus.Submitted or OrderStatus.Confirmed)
                        ? string.Format(ConstantHelper.Message.OrderWeekDayLockedStatus, day.OrderNumber, day.StatusName)
                    : IsAfterCutoff(date) ? string.Format(ConstantHelper.Message.OrderWeekDayLockedCutoff, CutoffOf(date).ToString("HH:mm dd/MM", CultureInfo.InvariantCulture))
                    : pending != null ? string.Format(ConstantHelper.Message.OrderApprovalPending, pending.RequestNo)
                    : null;
                var contract = await ActiveContractAsync(customerId, date, null);
                if (contract == null)
                {
                    day.LockReason ??= string.Format(ConstantHelper.Message.NoActiveContract, Day(date));
                }
                else
                {
                    model.ContractNumber ??= contract.ContractNumber ?? contract.ContractNo;
                    var meals = await db.ContractMeal.AsNoTracking()
                        .Where(m => m.ContractId == contract.Id && !m.IsDeleted && (m.Status == null || m.Status == ActiveStatus) && m.MealType != null).ToListAsync();
                    var noServe = await _services.GetRequiredService<IMenuService>().NoServeMealsAsync(date);
                    foreach (var meal in meals)
                    {
                        mealsById.TryAdd(meal.Id, meal);
                        bool mealNoServe = noServe.Contains(meal.MealType!.Trim().ToUpperInvariant());
                        if (!defaultShift.TryGetValue(meal.MealType!, out var shift))
                        {
                            shift = await DefaultShiftAsync(meal.MealType);
                            defaultShift[meal.MealType!] = shift;
                        }
                        var price = await _pricePolicyService.Resolve(new PriceResolveRequest { CustomerId = customerId, ContractId = contract.Id, MealType = meal.MealType, Date = date });
                        decimal? unitPrice = price.ResponseCode == (int)HttpStatusCode.OK ? price.Data?.UnitPrice : null;
                        if (model.ListPrice.All(p => !string.Equals(p.MealType, meal.MealType, StringComparison.OrdinalIgnoreCase)))
                        {
                            model.ListPrice.Add(new OrderWeekPriceModel { MealType = meal.MealType, MealName = meal.MealName, UnitPrice = unitPrice });
                        }
                        var menu = await _menuAssignmentService.ResolveAsync(customerId, locationId, meal.MealType, date);
                        // KHT-FIX-3: món đã được duyệt đổi sau công bố → ô điểm giao, phiếu gửi khách cùng món với bếp và bước 3, bước 4.
                        var options = await MenuOptionRules.OptionsAsync(db, menu?.MenuId, meal.MealType, date, true);
                        if (options.Count == 0)
                        {
                            // Chưa có thực đơn / thực đơn không có món cho loại suất → 1 ô không theo lựa chọn (như tạo đơn hiện nay).
                            var cell = RowOf(new WeekKey(meal.Id, shift?.Id, null), meal).ListCell[i];
                            cell.Available = true;
                            cell.UnitPrice = unitPrice;
                            cell.MenuCode = menu?.MenuCode;
                            cell.MenuLevel = menu?.Level;
                            cell.NoServe = mealNoServe;
                            cell.NoDish = !mealNoServe;
                            continue;
                        }
                        // MENU-SET-3 (D-207 f): hàng Mặc định = LC1 (lựa chọn nhỏ nhất); lựa chọn khác = menu thêm của khách khác → chỉ hiện ngày điểm này có suất.
                        int defaultNo = options.Min(o => o.OptionNo);
                        foreach (var option in options)
                        {
                            // KHT-FIX-3 (D-232 b, i): Sáng, Đêm của tuần nhiều lựa chọn trả đủ mọi lựa chọn đã có món, kể cả 0 suất.
                            if (option.OptionNo != defaultNo && !(option.IsWeekOption && IsChoiceMeal(meal.MealType)) && !(order != null && orderLines.Any(l => l.OrderId == order.Id && l.ContractMealId == meal.Id && l.MenuOptionNo == option.OptionNo && l.Quantity > 0)))
                            {
                                continue;
                            }
                            var row = RowOf(new WeekKey(meal.Id, shift?.Id, option.OptionNo), meal);
                            row.IsDefault |= option.OptionNo == defaultNo;
                            var cell = row.ListCell[i];
                            cell.Available = true;
                            cell.DishText = option.DishText;
                            cell.UnitPrice = unitPrice;
                            cell.MenuCode = menu!.MenuCode;
                            cell.MenuLevel = menu.Level;
                            cell.SetId = option.SetId;
                            cell.SetCode = option.SetCode;
                            cell.SetName = option.SetName;
                            cell.IsWeekOption = option.IsWeekOption;
                            model.LcWeek |= option.IsWeekOption;
                            cell.SetCost = option.Cost > 0 ? option.Cost : null;
                            // Báo FC theo giá suất của khách (giá NL menu ÷ đơn giá) – chỉ báo, không chặn.
                            cell.FcPct = unitPrice is > 0 && option.Cost > 0 ? Math.Round(option.Cost / unitPrice.Value * 100m, 1) : null;
                            cell.FcOver = cell.FcPct > model.FcTargetPct;
                            cell.NoServe = mealNoServe;
                        }
                    }
                }
                if (order != null)
                {
                    foreach (var line in orderLines.Where(l => l.OrderId == order.Id && l.ContractMealId != null))
                    {
                        if (!mealsById.TryGetValue(line.ContractMealId!.Value, out var meal))
                        {
                            continue;
                        }
                        var cell = RowOf(new WeekKey(meal.Id, line.ShiftId, line.MenuOptionNo), meal).ListCell[i];
                        cell.Available = true;
                        cell.Quantity += line.Quantity;
                        cell.OrderLineId = line.Id;
                        cell.UnitPrice ??= line.UnitPrice;
                    }
                }
                day.Locked = day.LockReason != null;
                foreach (var row in rows.Values)
                {
                    row.ListCell[i].Locked = day.Locked || row.ListCell[i].NoServe;
                }
                model.ListDay.Add(day);
            }
            if (model.LcWeek)
            {
                // NLC-4 (D-229 i): tuần nhiều lựa chọn – tối đa 5 menu một bữa của một điểm giao (gồm menu chính).
                model.MaxSetsPerMeal = Math.Max(model.MaxSetsPerMeal, MenuService.WeekOptionMax);
            }
            FoldPlainRows(rows);
            // Hàng tạo sau (ngày sau) cũng phải khóa đúng các ngày trước.
            foreach (var row in rows.Values)
            {
                for (int i = 0; i < 7; i++)
                {
                    row.ListCell[i].Locked = model.ListDay[i].Locked || row.ListCell[i].NoServe;
                    // Ô có dòng đơn mà thực đơn không có món ngày đó (dòng lựa chọn khác / dòng chưa gắn thực đơn) cũng là "chưa có món".
                    var cl = row.ListCell[i];
                    // KHT-FIX-3: dòng đơn không ghi số lựa chọn = lựa chọn mặc định → lấy món của hàng mặc định, không báo "chưa có món".
                    if (row.MenuOptionNo == null && cl.OrderLineId != null && string.IsNullOrWhiteSpace(cl.DishText))
                    {
                        cl.DishText = rows.Values.FirstOrDefault(r => r.ContractMealId == row.ContractMealId && r.MenuOptionNo != null && r.IsDefault && !string.IsNullOrWhiteSpace(r.ListCell[i].DishText))?.ListCell[i].DishText;
                    }
                    cl.NoDish = cl.Available && !cl.NoServe && string.IsNullOrWhiteSpace(cl.DishText) && string.IsNullOrWhiteSpace(cl.SetName);
                }
            }
            // TDM-4 (D-224 g, AC 8): bữa chưa có món (ngày còn sửa được) → cảnh báo đỏ đầu phiếu; vẫn cho nhập suất.
            var noDish = rows.Values.OrderBy(r => MenuService.MealRank(r.MealType)).SelectMany(r => r.ListCell.Select((c, idx) => (r, c, idx))).Where(x => x.c.NoDish && !model.ListDay[x.idx].Locked)
                .GroupBy(x => x.idx).OrderBy(g => g.Key)
                .Select(g => $"{string.Join(", ", g.Select(x => MenuService.MealName(x.r.MealType)).Distinct())} {model.ListDay[g.Key].MealDate:dd/MM}").ToList();
            if (noDish.Count > 0)
            {
                model.ListNoDish = noDish;
            }
            model.ListRow = rows.Values.OrderBy(r => MenuService.MealRank(r.MealType)).ThenBy(r => r.MealName).ThenBy(r => r.ShiftName)
                .ThenBy(r => r.MenuOptionNo ?? 0).ToList();
            if (model.ListRow.Count == 0)
            {
                model.ListWarning.Add(string.Format(ConstantHelper.Message.NoActiveContract, $"{Day(monday)} – {Day(sunday)}"));
            }
            return (model, null);
        }

        /// <summary>
        /// ORD-OPT-1.4: lưu nháp / xác nhận cả tuần – từng ngày độc lập: chưa có đơn → Create (dòng số &gt; 0); có đơn sửa được → thêm dòng mới + UpdateLines
        /// (0 = bỏ dòng; đơn Đã xác nhận lệch &gt; ngưỡng → gửi duyệt như sửa đơn thường). Ngày khóa bỏ qua và báo lại. Confirm → Nháp: gửi + xác nhận; Đã gửi: xác nhận.
        /// </summary>
        /// <summary>Bữa chia suất theo lựa chọn (Sáng, Đêm – D-232 b).</summary>
        private static bool IsChoiceMeal(string? mealType) => MenuService.IsChoiceMeal(mealType);

        /// <summary>
        /// KHT-5 (D-228): Kinh doanh nhập / sửa số trên màn (Order/SaveWeek) – kế hoạch tuần đang chờ duyệt thì khóa. <see cref="SaveWeek"/> là hàm lõi
        /// (khách trả lời, chép tuần, gửi khách, đổi menu) nên KHÔNG đặt khóa ở đó.
        /// </summary>
        public async Task<IResult<OrderWeekSaveModel>> SaveWeekManual(OrderWeekSaveRequest request)
        {
            if (await WeekPlanRules.SalesEditBlockAsync(_unitOfWork.DbContext, _rules, MondayOf(request.WeekStart)) is { } planLock)
            {
                return Result<OrderWeekSaveModel>.Fail(planLock);
            }
            return await SaveWeek(request);
        }

        /// <summary>
        /// KHT-FIX-3 (D-232 d, e): sửa tổng bữa / chia suất trên màn = một giao dịch cho mọi ô gửi lên (dồn cả tuần, Hoàn tác): một ô không ghi được thì không ô nào đổi.
        /// Lưu cả tuần theo ListCell (gửi khách, phiếu, nhập từ lưới) giữ cách cũ: từng ngày độc lập, mỗi ngày một giao dịch.
        /// </summary>
        public async Task<IResult<OrderWeekSaveModel>> SaveWeek(OrderWeekSaveRequest request)
        {
            var db = _unitOfWork.DbContext;
            if (request.ListSplit is not { Count: > 0 } && request.ListMealTotal is not { Count: > 0 } || !db.Database.IsRelational() || db.Database.CurrentTransaction != null)
            {
                return OneShot(request, await SaveWeekCoreAsync(request));
            }
            await using var tran = await db.Database.BeginTransactionAsync();
            var saved = OneShot(request, await SaveWeekCoreAsync(request));
            if (saved.ResponseCode != (int)HttpStatusCode.OK)
            {
                await tran.RollbackAsync();
                db.ChangeTracker.Clear();
                return saved;
            }
            await tran.CommitAsync();
            return saved;
        }

        /// <summary>Lưu một lần mà có ngày lỗi → trả lỗi (không báo "đã lưu" một phần).</summary>
        private static IResult<OrderWeekSaveModel> OneShot(OrderWeekSaveRequest request, IResult<OrderWeekSaveModel> saved)
        {
            if (request.ListSplit is not { Count: > 0 } && request.ListMealTotal is not { Count: > 0 } || saved.ResponseCode != (int)HttpStatusCode.OK)
            {
                return saved;
            }
            var failed = (saved.Data?.ListDay ?? []).Where(d => d.Action is WeekError or WeekSkipped).Select(d => d.Message).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct().ToList();
            return failed.Count == 0 ? saved : Result<OrderWeekSaveModel>.Fail(string.Join(" ", failed));
        }

        /// <summary>D-232: số lựa chọn người dùng đang thấy khác số đang lưu → câu báo (không ghi đè). null = khớp / không kiểm.</summary>
        private static string? SeenConflict(OrderWeekModel week, int index, Guid contractMealId, List<OrderWeekSplitOptionRequest>? seen)
        {
            if (seen == null)
            {
                return null;
            }
            var now = OptionQuantities(week, index, contractMealId);
            var old = seen.Where(s => s.Quantity > 0).GroupBy(s => s.OptionNo).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
            return now.Count == old.Count && now.All(kv => old.GetValueOrDefault(kv.Key) == kv.Value) ? null
                : string.Format(ConstantHelper.Message.OrderWeekConflict, CellName(week, index, contractMealId), SplitText(old), SplitText(now));
        }

        private static string SplitText(Dictionary<int, decimal> q) => q.Count == 0 ? "0" : string.Join(" / ", q.OrderBy(kv => kv.Key).Select(kv => ProductionRules.NumVi(kv.Value)));

        private static Dictionary<int, decimal> OptionQuantities(OrderWeekModel week, int index, Guid contractMealId)
            => week.ListRow.Where(r => r.ContractMealId == contractMealId && r.ListCell[index].Quantity > 0).GroupBy(r => MenuOptionRules.OptionOf(r.MenuOptionNo)).ToDictionary(g => g.Key, g => g.Sum(r => r.ListCell[index].Quantity));

        /// <summary>
        /// KHT-FIX-3 (nlc-6-flow): đơn nhập khi tuần chưa có thực đơn không ghi số lựa chọn = lựa chọn mặc định. Thực đơn công bố rồi thì gộp vào hàng mặc định của bữa –
        /// trước đây bữa có HAI hàng mặc định, lưu lại số ở hàng mới là nhân đôi suất.
        /// </summary>
        private static void FoldPlainRows(Dictionary<WeekKey, OrderWeekRowModel> rows)
        {
            foreach (var (key, plain) in rows.Where(r => r.Key.Option == null).ToList())
            {
                var main = rows.Values.Where(r => r.ContractMealId == plain.ContractMealId && r.MenuOptionNo != null && r.IsDefault && (key.ShiftId == null || r.ShiftId == key.ShiftId)).OrderBy(r => r.MenuOptionNo).FirstOrDefault();
                if (main == null)
                {
                    continue;
                }
                for (int i = 0; i < 7; i++)
                {
                    var from = plain.ListCell[i];
                    var to = main.ListCell[i];
                    if (!from.Available)
                    {
                        continue;
                    }
                    if (!to.Available)
                    {
                        main.ListCell[i] = from;
                        continue;
                    }
                    to.Quantity += from.Quantity;
                    to.OrderLineId ??= from.OrderLineId;
                    to.UnitPrice ??= from.UnitPrice;
                }
                rows.Remove(key);
            }
        }

        /// <summary>Số lựa chọn thật của dòng / ô không ghi số lựa chọn: hàng mặc định của bữa trong tuần (chưa có thực đơn → giữ trống).</summary>
        private static int? OptionNoOf(OrderWeekModel week, Guid? contractMealId, int? optionNo)
            => optionNo ?? week.ListRow.Where(r => r.ContractMealId == contractMealId && r.IsDefault && r.MenuOptionNo != null).Min(r => r.MenuOptionNo);

        /// <summary>"T2 11/01 Sáng" – gọi tên ô trong câu báo.</summary>
        private static string CellName(OrderWeekModel week, int index, Guid contractMealId)
            => $"{DayCodes[index]} {week.WeekStart.AddDays(index):dd/MM} {MenuService.MealName(week.ListRow.FirstOrDefault(r => r.ContractMealId == contractMealId)?.MealType)}".TrimEnd();

        /// <summary>D-232 (b, c, d): chia suất một bữa → dòng của từng lựa chọn. Kiểm: tổng lựa chọn = tổng bữa; tổng không đổi (trừ Hoàn tác); lựa chọn có món ngày đó.</summary>
        private static (List<OrderWeekCellRequest> Cells, string? Error) SplitToCells(OrderWeekModel week, int index, OrderWeekMealSplitRequest split)
        {
            string name = CellName(week, index, split.ContractMealId);
            var rows = week.ListRow.Where(r => r.ContractMealId == split.ContractMealId).ToList();
            var want = split.ListOption.GroupBy(o => o.OptionNo).ToDictionary(g => g.Key, g => g.Last().Quantity);
            if (want.Values.Any(q => q < 0) || split.Total < 0)
            {
                return ([], ConstantHelper.Message.OrderQuantityNegative);
            }
            if (want.Values.Sum() != split.Total)
            {
                return ([], string.Format(ConstantHelper.Message.OrderSplitOver, name, ProductionRules.NumVi(want.Values.Sum()), ProductionRules.NumVi(split.Total)));
            }
            var now = OptionQuantities(week, index, split.ContractMealId);
            if (!split.Undo && week.ListDay[index].OrderId != null && now.Values.Sum() != split.Total)
            {
                return ([], string.Format(ConstantHelper.Message.OrderSplitTotalChanged, name, ProductionRules.NumVi(now.Values.Sum()), ProductionRules.NumVi(split.Total)));
            }
            Guid? shift = rows.FirstOrDefault(r => r.IsDefault)?.ShiftId ?? rows.FirstOrDefault()?.ShiftId;
            var cells = new List<OrderWeekCellRequest>();
            foreach (int no in want.Keys.Union(now.Keys).OrderBy(n => n))
            {
                decimal qty = want.GetValueOrDefault(no), had = now.GetValueOrDefault(no);
                var row = rows.Where(r => MenuOptionRules.OptionOf(r.MenuOptionNo) == no).OrderByDescending(r => r.ListCell[index].Quantity)
                    .ThenByDescending(r => r.ListCell[index].Available && !r.ListCell[index].NoDish).ThenByDescending(r => r.ShiftId == shift).FirstOrDefault();
                var cell = row?.ListCell[index];
                if (qty > had && !(no == 1 && rows.All(r => r.MenuOptionNo == null)) && (cell == null || !cell.Available || cell.NoDish))
                {
                    return ([], string.Format(ConstantHelper.Message.OrderSplitNoDish, name, MenuService.OptionName(rows.FirstOrDefault()?.MealType, no)));
                }
                if (row != null)
                {
                    cells.Add(new OrderWeekCellRequest { MealDate = week.WeekStart.AddDays(index), ContractMealId = split.ContractMealId, ShiftId = row.ShiftId, MenuOptionNo = row.MenuOptionNo, Quantity = qty });
                }
            }
            return (cells, null);
        }

        /// <summary>KHT-FIX-3: ngày chưa có đơn đang hiện số gợi ý cho cả bốn bữa – sửa một bữa thì đơn mới giữ số gợi ý của các bữa kia (trước đây ba bữa còn lại về 0).</summary>
        private async Task<List<OrderWeekCellRequest>> KeepSuggestedMealsAsync(OrderWeekSaveRequest request, OrderWeekModel week, DateTime monday)
        {
            var touched = (request.ListSplit ?? []).Select(s => (Day: s.MealDate.Date, s.ContractMealId)).Concat((request.ListMealTotal ?? []).Select(m => (Day: m.MealDate.Date, m.ContractMealId))).ToHashSet();
            var fresh = week.ListDay.Where(d => d.OrderId == null && !d.Locked).Select(d => d.MealDate.Date).Where(d => touched.Any(t => t.Day == d)).ToHashSet();
            if (fresh.Count == 0)
            {
                return [];
            }
            var filled = await FillWeekFromForecast(new OrderWeekRequest { CustomerId = request.CustomerId, DeliveryLocationId = request.DeliveryLocationId, WeekStart = monday });
            return filled.Data == null ? [] : [.. filled.Data.ListRow.SelectMany(r => r.ListCell
                .Where(c => fresh.Contains(c.MealDate.Date) && c.Quantity > 0 && !c.Locked && !touched.Contains((c.MealDate.Date, r.ContractMealId)))
                .Select(c => new OrderWeekCellRequest { MealDate = c.MealDate.Date, ContractMealId = r.ContractMealId, ShiftId = r.ShiftId, MenuOptionNo = r.MenuOptionNo, Quantity = c.Quantity }))];
        }

        private async Task<IResult<OrderWeekSaveModel>> SaveWeekCoreAsync(OrderWeekSaveRequest request)
        {
            try
            {
                DateTime monday = MondayOf(request.WeekStart), next = monday.AddDays(7);
                if (IsPastOrderWeek(monday))
                {
                    return Result<OrderWeekSaveModel>.Fail(ConstantHelper.Message.OrderWeekPast);
                }
                var mealNotes = new List<string>();
                // DKT-3.1b (D-211 l, m): ô bữa × ngày của màn tuần → dòng của chính bữa đó (menu thêm giữ, Mặc định bù); ngày quá giờ chốt / khóa → sửa ở Đơn hàng theo ngày.
                OrderWeekModel? prebuilt = null;
                if ((request.ListMealTotal ?? []).Count > 0 || (request.ListSplit ?? []).Count > 0)
                {
                    var (mw, mErr) = await BuildWeekAsync(request.CustomerId, request.DeliveryLocationId, monday);
                    if (mErr != null)
                    {
                        return Result<OrderWeekSaveModel>.Fail(mErr);
                    }
                    prebuilt = mw;
                    var expanded = (request.ListCell ?? []).ToList();
                    var mealLocked = new List<string>();
                    foreach (var s in request.ListSplit ?? [])
                    {
                        int idx = (int)(s.MealDate.Date - monday).TotalDays;
                        if (idx < 0 || idx > 6)
                        {
                            return Result<OrderWeekSaveModel>.Fail(string.Format(ConstantHelper.Message.OrderWeekCellOutside, Day(monday), Day(next.AddDays(-1))));
                        }
                        if (IsAfterCutoff(s.MealDate.Date) || mw!.ListDay[idx].Locked || !mw.ListRow.Any(r => r.ContractMealId == s.ContractMealId && r.ListCell[idx].Available && !r.ListCell[idx].Locked))
                        {
                            mealLocked.Add(DayCodes[idx]);
                            continue;
                        }
                        if (SeenConflict(mw, idx, s.ContractMealId, s.ListSeen) is { } conflict)
                        {
                            return Result<OrderWeekSaveModel>.Fail(conflict);
                        }
                        var (splitCells, splitError) = SplitToCells(mw, idx, s);
                        if (splitError != null)
                        {
                            return Result<OrderWeekSaveModel>.Fail(splitError);
                        }
                        expanded.RemoveAll(x => x.MealDate.Date == s.MealDate.Date && x.ContractMealId == s.ContractMealId);
                        expanded.AddRange(splitCells);
                    }
                    foreach (var m in request.ListMealTotal ?? [])
                    {
                        int idx = (int)(m.MealDate.Date - monday).TotalDays;
                        if (idx < 0 || idx > 6)
                        {
                            return Result<OrderWeekSaveModel>.Fail(string.Format(ConstantHelper.Message.OrderWeekCellOutside, Day(monday), Day(next.AddDays(-1))));
                        }
                        if (m.Quantity < 0)
                        {
                            return Result<OrderWeekSaveModel>.Fail(ConstantHelper.Message.OrderQuantityNegative);
                        }
                        var mc = IsAfterCutoff(m.MealDate.Date) || mw!.ListDay[idx].Locked ? null : MealTotalToCells(mw, idx, m.ContractMealId, m.Quantity);
                        if (mc == null)
                        {
                            mealLocked.Add(DayCodes[idx]);
                            continue;
                        }
                        if (SeenConflict(mw!, idx, m.ContractMealId, m.ListSeen) is { } conflict)
                        {
                            return Result<OrderWeekSaveModel>.Fail(conflict);
                        }
                        expanded.RemoveAll(x => x.MealDate.Date == m.MealDate.Date && x.ContractMealId == m.ContractMealId);
                        expanded.AddRange(mc);
                        // MKT-1 (D-227 c): bữa đã về 0 (menu thêm đã bỏ) rồi nhập lại mà khách có ăn menu khác ngày khác → báo rõ số đang tính vào menu mặc định.
                        var mealRows = mw.ListRow.Where(r => r.ContractMealId == m.ContractMealId).ToList();
                        if (m.Quantity > 0 && mealRows.Sum(r => r.ListCell[idx].Quantity) == 0 && mealRows.Any(r => !r.IsDefault && r.ListCell.Any(c => c.Quantity > 0)))
                        {
                            var defRow = mealRows.FirstOrDefault(r => r.IsDefault);
                            mealNotes.Add(string.Format(ConstantHelper.Message.OrderMealZeroToDefault, DayCodes[idx], MenuService.MealName(defRow?.MealType ?? mealRows[0].MealType),
                                DeliveryRules.Num(m.Quantity), defRow?.ListCell[idx].SetName ?? defRow?.ListCell[idx].DishText ?? "–"));
                        }
                    }
                    if (mealLocked.Count > 0)
                    {
                        return Result<OrderWeekSaveModel>.Fail(string.Format(ConstantHelper.Message.OrderWeekTotalsLocked, string.Join(", ", mealLocked)));
                    }
                    expanded.AddRange(await KeepSuggestedMealsAsync(request, mw!, monday));
                    request.ListCell = expanded;
                }
                var cells = request.ListCell ?? [];
                if (cells.Any(c => c.MealDate.Date < monday || c.MealDate.Date >= next))
                {
                    return Result<OrderWeekSaveModel>.Fail(string.Format(ConstantHelper.Message.OrderWeekCellOutside, Day(monday), Day(next.AddDays(-1))));
                }
                if (cells.Any(c => c.Quantity < 0))
                {
                    return Result<OrderWeekSaveModel>.Fail(ConstantHelper.Message.OrderQuantityNegative);
                }
                var (week, error) = prebuilt != null ? (prebuilt, null) : await BuildWeekAsync(request.CustomerId, request.DeliveryLocationId, monday);
                if (error != null)
                {
                    return Result<OrderWeekSaveModel>.Fail(error);
                }
                // YCD-1 (D-230 s): phiếu Excel của khách – suất menu phải duyệt nhận vào menu chính, phần đổi menu thành yêu cầu chờ Tổng giám đốc.
                var (menuRequests, menuMoved) = string.IsNullOrWhiteSpace(request.MenuRequestReason) ? ([], 0m) : CellsToMenuRequests(request, week!, monday);
                cells = request.ListCell ?? [];
                // FIX-E2E-1.4 (#51): xác nhận điểm mà cả tuần (ngày chưa khóa) 0 suất → bắt chọn lý do (ReferenceLists:OrderZeroWeekReason), ghi nhật ký điểm giao.
                string? zeroReason = null;
                if (request.Confirm && cells.Sum(c => c.Quantity) == 0
                    && !week!.ListDay.Any(d => !d.Locked && d.OrderId != null && !cells.Any(c => c.MealDate.Date == d.MealDate)))
                {
                    var lists = _services.GetService(typeof(IOptions<ReferenceListsOptions>)) as IOptions<ReferenceListsOptions>;
                    if (string.IsNullOrWhiteSpace(request.ZeroReasonCode))
                    {
                        return Result<OrderWeekSaveModel>.Fail(ConstantHelper.Message.OrderWeekZeroReasonRequired);
                    }
                    var (code, reasonError) = ReferenceCatalogs.Check(lists?.Value, OrderZeroWeekReasonList, "Lý do tuần 0 suất", request.ZeroReasonCode);
                    if (reasonError != null)
                    {
                        return Result<OrderWeekSaveModel>.Fail(reasonError);
                    }
                    zeroReason = ReferenceCatalogs.LabelOf(lists?.Value, OrderZeroWeekReasonList, code) ?? code;
                }
                var result = new OrderWeekSaveModel();
                foreach (var day in week!.ListDay)
                {
                    var dayCells = cells.Where(c => c.MealDate.Date == day.MealDate)
                        .GroupBy(c => new WeekKey(c.ContractMealId, c.ShiftId, OptionNoOf(week, c.ContractMealId, c.MenuOptionNo))).Select(g => g.Last()).ToList();
                    if (dayCells.Count == 0 && !(request.Confirm && day.OrderId != null))
                    {
                        continue;
                    }
                    var item = new OrderWeekSaveDayModel { MealDate = day.MealDate, OrderId = day.OrderId, OrderNumber = day.OrderNumber, Status = day.Status, StatusName = day.StatusName };
                    if (day.Locked)
                    {
                        if (day.OrderId != null || dayCells.Any(c => c.Quantity > 0))
                        {
                            item.Action = WeekSkipped;
                            item.Message = day.LockReason;
                            result.Skipped++;
                            result.ListDay.Add(item);
                        }
                        continue;
                    }
                    if (day.OrderId == null)
                    {
                        var input = dayCells.Where(c => c.Quantity > 0).ToList();
                        if (input.Count == 0)
                        {
                            continue;
                        }
                        var created = await Create(new OrderCreateRequest
                        {
                            CustomerId = request.CustomerId, DeliveryLocationId = request.DeliveryLocationId, MealDate = day.MealDate, Note = request.Note,
                            ListLine = input.Select(c => new OrderCreateLineRequest { ContractMealId = c.ContractMealId, ShiftId = c.ShiftId, MenuOptionNo = c.MenuOptionNo, Quantity = c.Quantity }).ToList(),
                        });
                        if (created.ResponseCode != (int)HttpStatusCode.OK || created.Data?.Order == null)
                        {
                            item.Action = WeekError;
                            item.Message = created.ResponseMessage;
                            result.ListDay.Add(item);
                            continue;
                        }
                        item.Action = WeekCreated;
                        item.OrderId = created.Data.Order.Id;
                        item.OrderNumber = created.Data.Order.OrderNumber ?? created.Data.Order.OrderNo;
                        item.Status = created.Data.Order.Status;
                        result.Created++;
                        result.ListWarning.AddRange(created.Data.ListWarning.Select(w => $"{Day(day.MealDate)}: {w}"));
                    }
                    else
                    {
                        var (action, message) = await SaveWeekDayAsync(day.OrderId.Value, dayCells, week);
                        item.Action = action;
                        item.Message = message;
                        if (action == WeekUpdated)
                        {
                            result.Updated++;
                        }
                        if (action is WeekError or WeekApproval)
                        {
                            result.ListDay.Add(item);
                            continue;
                        }
                    }
                    if (request.Confirm && item.OrderId is { } orderId)
                    {
                        string? status = await _unitOfWork.OrderRepository.GetAll().AsNoTracking().Where(o => o.Id == orderId).Select(o => o.Status).FirstOrDefaultAsync();
                        if (status == OrderStatus.Draft)
                        {
                            var submitted = await Submit(new OrderActionRequest { Id = orderId });
                            if (submitted.ResponseCode != (int)HttpStatusCode.OK)
                            {
                                item.Message = submitted.ResponseMessage;
                            }
                            else
                            {
                                status = OrderStatus.Submitted;
                            }
                        }
                        if (status == OrderStatus.Submitted)
                        {
                            var confirmed = await Confirm(new OrderActionRequest { Id = orderId });
                            if (confirmed.ResponseCode == (int)HttpStatusCode.OK)
                            {
                                status = OrderStatus.Confirmed;
                                result.Confirmed++;
                                result.ListWarning.AddRange((confirmed.Data?.ListWarning ?? []).Select(w => $"{Day(day.MealDate)}: {w}"));
                            }
                            else
                            {
                                item.Message = confirmed.ResponseMessage;
                            }
                        }
                        item.Status = status;
                    }
                    item.Status ??= day.Status;
                    item.StatusName = OrderStatus.Label(item.Status);
                    result.ListDay.Add(item);
                }
                // MENU-SET-3: menu thêm về 0 → lựa chọn không còn ai dùng tự bỏ khỏi thực đơn.
                var zeroDays = cells.Where(c => c.MenuOptionNo > 1 && c.Quantity == 0 && !week.ListRow.Any(r => r.ContractMealId == c.ContractMealId && r.MenuOptionNo == c.MenuOptionNo && r.ListCell[(int)(c.MealDate.Date - monday).TotalDays].IsWeekOption)).Select(c => c.MealDate).ToList();
                if (zeroDays.Count != 0)
                {
                    await CleanupWeekSetOptionsAsync(request.DeliveryLocationId, zeroDays);
                }
                result.ListWarning.AddRange(mealNotes);
                if (menuRequests.Count > 0)
                {
                    var (pending, submission, sendError) = await SubmitMenuRequestsAsync(request.CustomerId, request.MenuRequestReason, menuRequests);
                    result.PendingCount = pending;
                    result.SubmissionId = submission;
                    result.ListWarning.Add(sendError ?? string.Format(ConstantHelper.Message.MenuChangeExcelPending, DeliveryRules.Num(menuMoved), pending));
                }
                (result.Week, _) = await BuildWeekAsync(request.CustomerId, request.DeliveryLocationId, monday);
                if (zeroReason != null)
                {
                    await LogZeroWeekAsync(request, monday, zeroReason);
                    return Result<OrderWeekSaveModel>.Success(result, string.Format(ConstantHelper.Message.OrderWeekZeroConfirmed, Day(monday), zeroReason));
                }
                string summary = string.Format(ConstantHelper.Message.OrderWeekSaved, result.Created, result.Updated, result.Confirmed, result.Skipped);
                return Result<OrderWeekSaveModel>.Success(result, summary);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveWeek: ", ex.ToString()));
                throw;
            }
        }

        public const string OrderZeroWeekReasonList = "OrderZeroWeekReason";

        /// <summary>FIX-E2E-1.4 (#51): ghi nhật ký điểm giao (AuditChange – sổ chỉ ghi thêm) "tuần … 0 suất – lý do …"; xem ở lịch sử điểm giao. PROPOSED – BA/PO CONFIRM.</summary>
        private async Task LogZeroWeekAsync(OrderWeekSaveRequest request, DateTime monday, string reason)
        {
            var actor = _services.GetService(typeof(ICurrentActor)) as ICurrentActor;
            var db = _unitOfWork.DbContext;
            db.AuditChange.Add(new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = request.DeliveryLocationId, EntityName = nameof(CustomerDeliveryLocation), Action = "WEEK_ZERO",
                Changes = string.Format(ConstantHelper.Message.OrderWeekZeroNote, Day(monday), Day(monday.AddDays(6)), reason),
                CreatedDate = _clock.Now, CreatedBy = actor?.Actor.UserId, IsDeleted = false,
            });
            await db.SaveChangesAsync();
        }

        /// <summary>
        /// Ngày đã có đơn: ghi dòng mới, dòng đổi số, dòng về 0 trong MỘT giao dịch (KHT-FIX-3, D-232 – trước đây thêm dòng xong mới giảm dòng cũ, lần sau lỗi thì dư suất).
        /// Khóa điểm × ngày rồi đọc lại đơn: số từng lựa chọn khác lúc người dùng mở (<paramref name="week"/>) → không ghi đè, báo số mới.
        /// </summary>
        private async Task<(string Action, string? Message)> SaveWeekDayAsync(Guid orderId, List<OrderWeekCellRequest> cells, OrderWeekModel week)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            (string, string?) Stop(string? error)
            {
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                return (WeekError, error);
            }
            try
            {
                await LockOrderDayAsync(orderId);
                var order = _unitOfWork.OrderRepository.GetSingle(o => o.Id == orderId && !o.IsDeleted);
                var current = await _unitOfWork.OrderLineRepository.GetAll().AsNoTracking().Where(l => l.OrderId == orderId && !l.IsDeleted).ToListAsync();
                if (order == null)
                {
                    return Stop(ConstantHelper.Message.RecordNotFoundMessage);
                }
                int index = (int)(order.MealDate.Date - week.WeekStart).TotalDays;
                foreach (Guid mealId in cells.Select(c => c.ContractMealId).Distinct())
                {
                    var now = current.Where(l => l.ContractMealId == mealId && l.Quantity > 0).GroupBy(l => MenuOptionRules.OptionOf(OptionNoOf(week, mealId, l.MenuOptionNo))).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
                    var seen = OptionQuantities(week, index, mealId);
                    if (now.Count != seen.Count || now.Any(kv => seen.GetValueOrDefault(kv.Key) != kv.Value))
                    {
                        return Stop(string.Format(ConstantHelper.Message.OrderWeekConflict, CellName(week, index, mealId), SplitText(seen), SplitText(now)));
                    }
                }
                var changes = new List<OrderLineQuantityRequest>();
                var added = new List<OrderWeekCellRequest>();
                foreach (var cell in cells)
                {
                    // Dòng không ghi số lựa chọn = dòng mặc định; dữ liệu cũ lỡ có hai dòng cùng lựa chọn → dồn về một dòng, dòng thừa về 0.
                    int option = MenuOptionRules.OptionOf(OptionNoOf(week, cell.ContractMealId, cell.MenuOptionNo));
                    var same = current.Where(l => l.ContractMealId == cell.ContractMealId && MenuOptionRules.OptionOf(OptionNoOf(week, l.ContractMealId, l.MenuOptionNo)) == option
                        && (cell.ShiftId == null || l.ShiftId == null || l.ShiftId == cell.ShiftId)).OrderBy(l => l.MenuOptionNo == null).ThenBy(l => l.CreatedDate).ToList();
                    if (cell.ShiftId == null && same.Count > 0)
                    {
                        same = [.. same.Where(l => l.ShiftId == same[0].ShiftId)];
                    }
                    var line = same.FirstOrDefault();
                    changes.AddRange(same.Skip(1).Where(l => l.Quantity != 0).Select(l => new OrderLineQuantityRequest { Id = l.Id, Quantity = 0 }));
                    if (line == null)
                    {
                        if (cell.Quantity > 0)
                        {
                            added.Add(cell);
                        }
                    }
                    else if (line.Quantity != cell.Quantity)
                    {
                        changes.Add(new OrderLineQuantityRequest { Id = line.Id, Quantity = cell.Quantity });
                    }
                }
                if (added.Count == 0 && changes.Count == 0)
                {
                    _unitOfWork.RollbackTransaction();
                    return (WeekUnchanged, null);
                }
                string? error = order.Status is not (OrderStatus.Draft or OrderStatus.Submitted or OrderStatus.Confirmed)
                        ? InvalidStatus(order, "sửa số suất", OrderStatus.Draft, OrderStatus.Submitted, OrderStatus.Confirmed)
                    : IsClosed(order.MealDate) ? ClosedMessage(order.MealDate)
                    : IsAfterCutoff(order.MealDate) ? AfterCutoff(order.MealDate, "sửa số suất")
                    : await PendingDeviationAsync(orderId) is { } pending ? string.Format(ConstantHelper.Message.OrderApprovalPending, pending.RequestNo)
                    : null;
                if (error != null)
                {
                    return Stop(error);
                }
                var lines = new List<OrderLine>();
                foreach (var cell in added)
                {
                    var (line, lineError) = await BuildNewLineAsync(order, new OrderCreateLineRequest
                    {
                        ContractMealId = cell.ContractMealId, ShiftId = cell.ShiftId, MenuOptionNo = cell.MenuOptionNo, Quantity = cell.Quantity,
                    }, [.. current, .. lines]);
                    if (lineError != null)
                    {
                        return Stop(lineError);
                    }
                    lines.Add(line!);
                }
                decimal before = current.Sum(l => l.Quantity), after = before + lines.Sum(l => l.Quantity) + changes.Sum(c => c.Quantity - current.First(l => l.Id == c.Id).Quantity);
                // BIZ-2.1 (D-77 – B1): lệch so trung bình 4 tuần chỉ ghi lịch sử đơn; chia lại lựa chọn (tổng không đổi) thì không nhắc.
                if (after != before && await HistoryDeviationWarningAsync(order, after) is { } history)
                {
                    AddOrderLog(orderId, LogHistoryVariance, history);
                }
                if (await ApplyLinesAsync(orderId, changes, lines) is { } applyError)
                {
                    return Stop(applyError);
                }
                _unitOfWork.CommitTransaction();
                return (WeekUpdated, null);
            }
            catch
            {
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }
        }

        /// <summary>
        /// D-232 (i): phiếu khách gửi lại, xét từng bữa của từng ngày. Khách đã ghi ít nhất một lựa chọn → ô để trống của lựa chọn khác là 0;
        /// lựa chọn đang có suất mà phiếu không có hàng (phiếu mẫu cũ, phiếu tải trước khi chia) → số trên phiếu là tổng mới, chia theo D-227 (c). Tổng khác số đang lưu → báo cũ → mới.
        /// </summary>
        private static void SettleSlipMeals(OrderWeekModel week, DateTime monday, OrderWeekSlipModel model, HashSet<(Guid Meal, DateTime Day, int Option)> slipOptions)
        {
            foreach (var g in model.ListCell.GroupBy(c => (c.ContractMealId, Day: c.MealDate.Date, c.ShiftId)).ToList())
            {
                int index = (int)(g.Key.Day - monday).TotalDays;
                var rows = week.ListRow.Where(r => r.ContractMealId == g.Key.ContractMealId && r.ShiftId == g.Key.ShiftId && r.ListCell[index].Available && !r.ListCell[index].Locked).ToList();
                var written = g.Select(c => MenuOptionRules.OptionOf(c.MenuOptionNo)).ToHashSet();
                var blank = rows.Where(r => r.ListCell[index].Quantity > 0 && !written.Contains(MenuOptionRules.OptionOf(r.MenuOptionNo))).ToList();
                decimal old = rows.Sum(r => r.ListCell[index].Quantity), total = g.Sum(c => c.Quantity);
                if (blank.Any(r => !slipOptions.Contains((g.Key.ContractMealId, g.Key.Day, MenuOptionRules.OptionOf(r.MenuOptionNo)))))
                {
                    model.ListCell.RemoveAll(c => g.Contains(c));
                    model.ListCell.AddRange((MealTotalToCells(week, index, g.Key.ContractMealId, total) ?? []).Select(c => new OrderWeekSlipCellModel { MealDate = c.MealDate, ContractMealId = c.ContractMealId, ShiftId = c.ShiftId, MenuOptionNo = c.MenuOptionNo, Quantity = c.Quantity }));
                }
                else
                {
                    model.ListCell.AddRange(blank.Select(r => new OrderWeekSlipCellModel { MealDate = g.Key.Day, ContractMealId = r.ContractMealId, ShiftId = r.ShiftId, MenuOptionNo = r.MenuOptionNo, Quantity = 0m }));
                }
                if (old > 0 && total != old)
                {
                    model.ListChange.Add(string.Format(ConstantHelper.Message.OrderSlipTotalChanged, CellName(week, index, g.Key.ContractMealId), ProductionRules.NumVi(old), ProductionRules.NumVi(total)));
                }
            }
        }

        /// <summary>ORD-OPT-1.4: số tuần trước (cùng thứ, suất hợp đồng, ca) làm gợi ý cho tuần này – chỉ trả về, không lưu; ô khóa bỏ qua.
        /// MENU-SET-3 (D-207 f): tổng mọi lựa chọn tuần trước của bữa **dồn vào hàng Mặc định** (menu thêm tuần trước không chép – mỗi tuần thực đơn khác).</summary>
        public async Task<IResult<OrderWeekModel>> CopyPreviousWeek(OrderWeekRequest request)
        {
            try
            {
                DateTime monday = MondayOf(request.WeekStart);
                if (IsPastOrderWeek(monday))
                {
                    return Result<OrderWeekModel>.Fail(ConstantHelper.Message.OrderWeekPast);
                }
                var (week, error) = await BuildWeekAsync(request.CustomerId, request.DeliveryLocationId, monday);
                if (error != null)
                {
                    return Result<OrderWeekModel>.Fail(error);
                }
                // NLC-5 (D-229 k, l, m): tuần gần nhất có số theo từng bữa, từng thứ – hàm chung với số gợi ý ban đêm (LatestWeekRules); tổng mọi menu → menu chính.
                var latest = await LatestWeekRules.LatestAsync(_unitOfWork.DbContext, monday, [request.CustomerId], [request.DeliveryLocationId]);
                bool any = latest.Count > 0;
                int copied = 0;
                var picked = new List<(OrderWeekCellModel Cell, DateTime Source)>();
                // MKT-1 (D-227 c): số cả bữa chia vào các hàng của bữa tuần này bằng hàm chung – tuần này đã đổi toàn bộ sang menu khác thì số đi theo menu đó.
                var groups = week!.ListRow.GroupBy(r => (r.ContractMealId, r.ShiftId)).ToList();
                foreach (var group in groups)
                {
                    var rows = group.OrderByDescending(r => r.IsDefault).ToList();
                    string meal = (rows[0].MealType ?? string.Empty).Trim().ToUpperInvariant();
                    bool oneShift = groups.Count(g => string.Equals((g.First().MealType ?? string.Empty).Trim(), meal, StringComparison.OrdinalIgnoreCase)) == 1;
                    for (int i = 0; i < 7; i++)
                    {
                        var open = rows.Where(r => !r.ListCell[i].Locked && r.ListCell[i].Available).ToList();
                        if (open.Count == 0)
                        {
                            continue;
                        }
                        var pick = latest.GetValueOrDefault(new LatestWeekRules.Key(request.CustomerId, request.DeliveryLocationId, meal, i));
                        // Bữa một ca: lấy tổng bữa; nhiều ca: theo đúng ca.
                        decimal source = pick == null ? 0m : oneShift ? pick.Total : pick.ByShift.GetValueOrDefault(group.Key.ShiftId ?? Guid.Empty);
                        var def = open.FirstOrDefault(r => r.IsDefault);
                        var extras = open.Where(r => !r.IsDefault).ToList();
                        var split = MealSplitRules.Distribute(def?.ListCell[i].Quantity ?? 0m, extras.Select(r => r.ListCell[i].Quantity).ToList(), source, def != null);
                        if (pick != null && source > 0)
                        {
                            picked.Add(((def ?? open[0]).ListCell[i], pick.SourceDate));
                        }
                        if (def != null)
                        {
                            def.ListCell[i].Quantity = split.Default;
                        }
                        for (int e = 0; e < extras.Count; e++)
                        {
                            extras[e].ListCell[i].Quantity = split.Extras[e];
                        }
                        copied += open.Count(r => r.ListCell[i].Quantity > 0);
                    }
                }
                // D-229 k: ô lấy từ tuần cũ hơn tuần nguồn mới nhất → ghi tuần nguồn (chữ nhỏ dưới ô) để người dùng biết số đó từ tuần nào.
                if (picked.Count > 0)
                {
                    DateTime newest = picked.Max(p => MondayOf(p.Source));
                    foreach (var (cell, src) in picked.Where(p => MondayOf(p.Source) < newest))
                    {
                        cell.CopySourceDate = src;
                    }
                }
                if (!any || copied == 0)
                {
                    week.ListWarning.Add(ConstantHelper.Message.OrderWeekNothingToCopy);
                }
                return Result<OrderWeekModel>.Success(week, string.Format(ConstantHelper.Message.OrderWeekCopied, copied));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CopyPreviousWeek: ", ex.ToString()));
                throw;
            }
        }

        // ============================================================ ORD-OPT-1.5 – phiếu đăng ký suất (Excel có mã ẩn)

        /// <summary>
        /// D-74 h: "Phiếu đăng ký suất" của khách + điểm giao + tuần (từ mẫu Thực đơn gửi khách): mỗi (buổi, lựa chọn) 2 hàng – món trong set / ô Số suất (tô vàng) dưới từng ngày.
        /// Mã ẩn: ô A1 (<see cref="SlipMarker"/>|khách|điểm|thứ Hai), hàng 2 ẩn = ngày yyyy-MM-dd từng cột, cột J ẩn = suất hợp đồng|ca|lựa chọn của hàng Số suất.
        /// </summary>
        public async Task<IResult<FileContentModel>> ExportWeekSlip(OrderWeekRequest request)
        {
            try
            {
                // KHT-4 (D-228 d): tải phiếu gửi khách chỉ khi thực đơn tuần đã công bố.
                if (await WeekPlanRules.CustomerMenuBlockAsync(_unitOfWork.DbContext, _rules, MondayOf(request.WeekStart), "tải phiếu gửi khách") is { } planBlock)
                {
                    return Result<FileContentModel>.Fail(planBlock);
                }
                var (week, error) = await BuildWeekAsync(request.CustomerId, request.DeliveryLocationId, request.WeekStart);
                if (error != null)
                {
                    return Result<FileContentModel>.Fail(error);
                }
                if (week!.ListRow.Count == 0)
                {
                    return Result<FileContentModel>.Fail(week.ListWarning.FirstOrDefault() ?? ConstantHelper.Message.OrderNeedsLine);
                }
                var company = await _unitOfWork.DbContext.Company.AsNoTracking().Where(c => !c.IsDeleted).OrderBy(c => c.CreatedDate).FirstOrDefaultAsync();
                const string brand = "#91AF42";
                const int firstDayCol = 3, codeCol = 10;
                using var wb = new XLWorkbook();
                var ws = wb.Worksheets.Add("Phieu dang ky");
                ws.Cell(1, 1).Value = $"{SlipMarker}|{week.CustomerId:D}|{week.DeliveryLocationId:D}|{week.WeekStart:yyyy-MM-dd}";
                for (int i = 0; i < 7; i++)
                {
                    ws.Cell(2, firstDayCol + i).Value = week.ListDay[i].MealDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                }
                ws.Row(1).Hide();
                ws.Row(2).Hide();
                ws.Cell(3, 1).Value = company?.Name ?? "DELICARE";
                ws.Cell(3, 1).Style.Font.Bold = true;
                ws.Range(5, 1, 5, 9).Merge().Value = "PHIẾU ĐĂNG KÝ SUẤT ĂN";
                ws.Range(5, 1, 5, 9).Style.Font.SetBold().Font.SetFontSize(14).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
                ws.Cell(6, 1).Value = $"Khách: {week.CustomerName} · Điểm giao: {week.LocationName} · Tuần {Day(week.WeekStart)} – {Day(week.WeekEnd)}";
                // Phiếu trắng (2026-12-08): ghi rõ khách cần làm gì – hàng "Số suất" có nhãn, ô vàng / xám có chú thích, tuần chưa có thực đơn báo rõ.
                bool hasMenu = week.ListRow.Any(x => x.MenuOptionNo != null || x.ListCell.Any(c => !string.IsNullOrWhiteSpace(c.DishText)));
                ws.Cell(7, 1).Value = $"Hạn gửi lại: {week.Deadline:HH:mm dd/MM/yyyy}. Cách ghi: điền SỐ SUẤT vào các ô tô vàng ở hàng \"Số suất\" dưới từng ngày (để trống hoặc 0 = không đặt), rồi gửi lại nguyên tệp này.";
                ws.Cell(8, 1).Value = hasMenu
                    ? "Ô vàng: ghi số suất · Ô xám: ngày không phục vụ / đã chốt, không sửa được · Không thêm, xóa hay đổi chỗ hàng, cột."
                    : "Thực đơn tuần này chưa lập – Quý khách vẫn ghi số suất theo buổi; thực đơn sẽ gửi sau. Ô vàng: ghi số suất · Ô xám: ngày không phục vụ / đã chốt.";
                if (week.LcWeek && week.ListRow.Any(x => IsChoiceMeal(x.MealType) && x.MenuOptionNo > 1))
                {
                    ws.Cell(8, 1).Value += " · Bữa có nhiều lựa chọn: ghi số suất từng lựa chọn, cộng lại là tổng suất của bữa.";
                }
                ws.Range(7, 1, 8, 1).Style.Font.SetFontSize(10);
                ws.Cell(7, 1).Style.Font.SetBold();
                if (!hasMenu)
                {
                    ws.Cell(8, 1).Style.Font.SetFontColor(XLColor.FromHtml("#B45309"));
                }
                int header = 9;
                ws.Cell(header, 1).Value = "Buổi";
                ws.Cell(header, 2).Value = "Nội dung";
                for (int i = 0; i < 7; i++)
                {
                    ws.Cell(header, firstDayCol + i).Value = $"{MenuService.DayLabel(week.ListDay[i].DayOfWeek)} {week.ListDay[i].MealDate:dd/MM}";
                }
                ws.Range(header, 1, header, 9).Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(XLColor.FromHtml(brand))
                    .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Alignment.SetWrapText(true);
                int r = header + 1;
                foreach (var row in week.ListRow)
                {
                    string meal = MenuService.MealLabel(row.MealType);
                    bool sameShift = string.IsNullOrWhiteSpace(row.ShiftName) || MenuService.NormName(row.ShiftName) == MenuService.NormName(meal);
                    ws.Range(r, 1, r + 1, 1).Merge().Value = meal + (sameShift ? string.Empty : $" ({row.ShiftName})");
                    // NLC-4 (D-229): tuần nhiều lựa chọn – ghi đúng tên lựa chọn (Menu chính, Menu phụ 1, Lựa chọn 3, Menu riêng 6).
                    ws.Cell(r, 2).Value = row.MenuOptionNo == null ? "Món" : week.LcWeek && row.MenuOptionNo is int lcNo ? MenuService.OptionName(row.MealType, lcNo) : row.IsDefault ? "Menu mặc định" : "Menu thêm";
                    ws.Cell(r + 1, 2).Value = "Số suất ✎";
                    ws.Cell(r + 1, 2).Style.Font.SetFontColor(XLColor.FromHtml("#6F9131"));
                    // MENU-SET-3 (D-207 f): mã ẩn = suất hợp đồng|ca|lựa chọn|mã menu 7 ngày (đọc lại theo mã menu – số lựa chọn có thể đổi khi khách khác thêm / bỏ menu).
                    ws.Cell(r + 1, codeCol).Value = $"{row.ContractMealId:D}|{row.ShiftId?.ToString("D") ?? string.Empty}|{row.MenuOptionNo?.ToString(CultureInfo.InvariantCulture) ?? string.Empty}|{string.Join(",", row.ListCell.Select(c => c.Available ? c.SetCode ?? string.Empty : string.Empty))}";
                    for (int i = 0; i < 7; i++)
                    {
                        var cell = row.ListCell[i];
                        var dish = ws.Cell(r, firstDayCol + i);
                        if (!cell.Available)
                        {
                            // D-232 (c): lựa chọn chưa có món ngày đó, bữa vẫn phục vụ ở lựa chọn khác.
                            dish.Value = week.LcWeek && row.MenuOptionNo != null && week.ListRow.Any(x => x.ContractMealId == row.ContractMealId && x.ListCell[i].Available) ? "Chưa có món" : "Không phục vụ";
                            dish.Style.Font.SetFontColor(XLColor.FromHtml("#9CA3AF"));
                        }
                        else if (string.IsNullOrWhiteSpace(cell.DishText))
                        {
                            dish.Value = "Chưa có thực đơn";
                            dish.Style.Font.SetItalic().Font.SetFontColor(XLColor.FromHtml("#9CA3AF"));
                        }
                        else
                        {
                            dish.Value = string.IsNullOrWhiteSpace(cell.SetName) ? cell.DishText : $"{cell.SetName}: {cell.DishText}";
                        }
                        var qty = ws.Cell(r + 1, firstDayCol + i);
                        if (cell.Available && !cell.Locked)
                        {
                            if (cell.Quantity > 0)
                            {
                                qty.Value = cell.Quantity;
                            }
                            qty.Style.Fill.SetBackgroundColor(XLColor.FromHtml("#FFF5CC"));
                        }
                        else
                        {
                            if (cell.Locked && cell.Quantity > 0)
                            {
                                qty.Value = cell.Quantity;
                            }
                            qty.Style.Fill.SetBackgroundColor(XLColor.FromHtml("#EEEEEE"));
                        }
                        qty.Style.NumberFormat.Format = "#,##0";
                    }
                    ws.Range(r, 1, r + 1, 2).Style.Font.SetBold().Alignment.SetVertical(XLAlignmentVerticalValues.Center);
                    ws.Range(r, firstDayCol, r, 9).Style.Alignment.SetWrapText(true).Alignment.SetVertical(XLAlignmentVerticalValues.Top).Font.SetFontSize(9);
                    r += 2;
                }
                ws.Range(header, 1, r - 1, 9).Style.Border.SetInsideBorder(XLBorderStyleValues.Thin).Border.SetOutsideBorder(XLBorderStyleValues.Thin);
                ws.Column(1).Width = 14;
                ws.Column(2).Width = 17;
                for (int i = 0; i < 7; i++)
                {
                    ws.Column(firstDayCol + i).Width = 20;
                }
                ws.Column(codeCol).Hide();
                ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
                ws.PageSetup.FitToPages(1, 0);
                using var stream = new MemoryStream();
                wb.SaveAs(stream);
                // FIX-WEEKSLIP-2: tên tệp phân biệt từng khách / điểm giao / tuần (không phải mở từng tệp để đổi tên).
                string fileName = DocumentStorageRules.SafeFileName($"Phiếu đăng ký suất - {week.CustomerName} - {week.LocationName} - tuần {week.WeekStart:dd.MM}-{week.WeekEnd:dd.MM.yyyy}.xlsx");
                return Result<FileContentModel>.Success(new FileContentModel { Content = stream.ToArray(), ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", FileName = fileName }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportWeekSlip: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// D-74 h: đọc phiếu đăng ký Excel (mẫu <see cref="ExportWeekSlip"/>) vào lưới – chưa lưu. Sai mẫu / khác khách, điểm giao, tuần → lỗi;
        /// ô lựa chọn không còn trong thực đơn / ngày đã khóa / số không hợp lệ → dòng lỗi, bỏ ô đó.
        /// </summary>
        public async Task<IResult<OrderWeekSlipModel>> ImportWeekSlip(Guid customerId, Guid locationId, DateTime weekStart, Stream file)
        {
            try
            {
                DateTime monday = MondayOf(weekStart);
                if (IsPastOrderWeek(monday))
                {
                    return Result<OrderWeekSlipModel>.Fail(ConstantHelper.Message.OrderWeekPast);
                }
                var (week, error) = await BuildWeekAsync(customerId, locationId, monday);
                if (error != null)
                {
                    return Result<OrderWeekSlipModel>.Fail(error);
                }
                XLWorkbook wb;
                try
                {
                    wb = new XLWorkbook(file);
                }
                catch (Exception)
                {
                    return Result<OrderWeekSlipModel>.Fail(ConstantHelper.Message.OrderSlipInvalid);
                }
                using (wb)
                {
                    var ws = wb.Worksheets.FirstOrDefault();
                    string[] marker = (ws?.Cell(1, 1).GetString() ?? string.Empty).Split('|');
                    if (ws == null || marker.Length != 4 || marker[0] != SlipMarker)
                    {
                        return Result<OrderWeekSlipModel>.Fail(ConstantHelper.Message.OrderSlipInvalid);
                    }
                    if (!Guid.TryParse(marker[1], out var slipCustomer) || slipCustomer != customerId || !Guid.TryParse(marker[2], out var slipLocation) || slipLocation != locationId
                        || !DateTime.TryParseExact(marker[3], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var slipWeek) || slipWeek.Date != monday)
                    {
                        return Result<OrderWeekSlipModel>.Fail(string.Format(ConstantHelper.Message.OrderSlipOtherWeek, week!.CustomerName, week.LocationName, Day(monday)));
                    }
                    const int firstDayCol = 3, codeCol = 10;
                    var model = new OrderWeekSlipModel { CustomerId = customerId, DeliveryLocationId = locationId, WeekStart = monday };
                    var dates = new DateTime?[7];
                    for (int i = 0; i < 7; i++)
                    {
                        dates[i] = DateTime.TryParseExact(ws.Cell(2, firstDayCol + i).GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.Date : null;
                    }
                    int lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
                    var slipOptions = new HashSet<(Guid Meal, DateTime Day, int Option)>();
                    for (int r = 3; r <= lastRow; r++)
                    {
                        string code = ws.Cell(r, codeCol).GetString().Trim();
                        if (code.Length == 0)
                        {
                            continue;
                        }
                        string[] parts = code.Split('|');
                        if (parts.Length is not (3 or 4) || !Guid.TryParse(parts[0], out var mealId))
                        {
                            model.ListError.Add(string.Format(ConstantHelper.Message.OrderSlipRowInvalid, r));
                            continue;
                        }
                        Guid? shiftId = Guid.TryParse(parts[1], out var s) ? s : null;
                        // Phiếu tải khi chưa có thực đơn không ghi số lựa chọn → hàng mặc định của tuần.
                        int? option = OptionNoOf(week!, mealId, int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var o) ? o : null);
                        var row = week!.ListRow.FirstOrDefault(x => x.ContractMealId == mealId && x.ShiftId == shiftId && x.MenuOptionNo == option);
                        string[] setCodes = parts.Length == 4 ? parts[3].Split(',') : [];
                        foreach (var d in dates.Where(d => d != null))
                        {
                            slipOptions.Add((mealId, d!.Value, MenuOptionRules.OptionOf(option)));
                        }
                        string label = $"{MenuService.MealLabel(ws.Cell(r - 1, 1).GetString())} {(option is { } n ? "lựa chọn " + n : string.Empty)}".Trim();
                        for (int i = 0; i < 7; i++)
                        {
                            var cell = ws.Cell(r, firstDayCol + i);
                            if (cell.IsEmpty() || dates[i] is not { } date)
                            {
                                continue;
                            }
                            if (!cell.TryGetValue(out decimal qty) || qty < 0)
                            {
                                model.ListError.Add(string.Format(ConstantHelper.Message.OrderSlipQuantityInvalid, cell.Address.ToStringRelative(), cell.GetString()));
                                continue;
                            }
                            var target = row?.ListCell.FirstOrDefault(c => c.MealDate == date);
                            int? cellOption = option;
                            // Mã menu của ngày khác lựa chọn hiện tại (khách khác thêm / bỏ menu) → tìm lại hàng theo mã menu.
                            string setCode = i < setCodes.Length ? setCodes[i].Trim() : string.Empty;
                            if (setCode.Length > 0 && !string.Equals(target?.SetCode, setCode, StringComparison.OrdinalIgnoreCase))
                            {
                                var byCode = week.ListRow.FirstOrDefault(x => x.ContractMealId == mealId && x.ShiftId == shiftId && x.ListCell[i].Available
                                    && string.Equals(x.ListCell[i].SetCode, setCode, StringComparison.OrdinalIgnoreCase));
                                target = byCode?.ListCell[i];
                                cellOption = byCode?.MenuOptionNo;
                            }
                            if (target == null || !target.Available)
                            {
                                if (qty > 0)
                                {
                                    model.ListError.Add(string.Format(ConstantHelper.Message.OrderSlipOptionGone, cell.Address.ToStringRelative(), label, Day(date)));
                                }
                                continue;
                            }
                            if (target.Locked)
                            {
                                if (qty != target.Quantity)
                                {
                                    model.ListError.Add(string.Format(ConstantHelper.Message.OrderSlipDayLocked, cell.Address.ToStringRelative(), Day(date)));
                                }
                                continue;
                            }
                            model.ListCell.Add(new OrderWeekSlipCellModel { MealDate = date, ContractMealId = mealId, ShiftId = shiftId, MenuOptionNo = cellOption, Quantity = qty });
                        }
                    }
                    SettleSlipMeals(week!, monday, model, slipOptions);
                    return Result<OrderWeekSlipModel>.Success(model, string.Format(ConstantHelper.Message.OrderSlipRead, model.ListCell.Count, model.ListError.Count));
                }
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ImportWeekSlip: ", ex.ToString()));
                throw;
            }
        }
    }
}
