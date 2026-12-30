using System.Globalization;
using System.Net;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// MENU-SET-3 (D-207 e, f, g): đăng ký suất theo menu – mỗi điểm giao có hàng Mặc định (LC1 của thực đơn tuần) + tối đa <c>MaxSetsPerMeal</c> − 1 menu thêm / bữa.
    /// Thêm menu = chuyển suất từ Mặc định sang lựa chọn của menu đó (tổng bữa không đổi); về 0 → suất trở về Mặc định, lựa chọn không còn ai dùng tự bỏ.
    /// Chặn theo giờ chốt D-1 (sau đó dùng Đổi món). Báo FC theo giá suất của khách – chỉ báo.
    /// </summary>
    public partial class OrderService
    {
        private IMenuService MenuSvc => (IMenuService)_services.GetService(typeof(IMenuService))!;

        /// <summary>Menu thêm được cho (điểm giao, ngày, bữa): menu Đang dùng gắn bữa; FC theo giá khách; <c>Current</c> = menu mặc định của ô; <c>UsedSameDay</c> = điểm đã có menu này.</summary>
        public async Task<IResults<MenuWeekSetOptionModel>> GetWeekSetOptions(OrderWeekSetRequest request)
        {
            try
            {
                DateTime date = request.MealDate.Date;
                var (week, error) = await BuildWeekAsync(request.CustomerId, request.DeliveryLocationId, date);
                if (error != null)
                {
                    return Results<MenuWeekSetOptionModel>.Fail(error);
                }
                int idx = (int)(date - week!.WeekStart).TotalDays;
                var group = week.ListRow.Where(x => x.ContractMealId == request.ContractMealId && (request.ShiftId == null || x.ShiftId == request.ShiftId)).ToList();
                var def = group.FirstOrDefault(x => x.IsDefault && x.ListCell[idx].Available);
                if (def == null)
                {
                    return Results<MenuWeekSetOptionModel>.Fail(string.Format(ConstantHelper.Message.OrderSetNoMenu, Day(date)));
                }
                decimal? price = def.ListCell[idx].UnitPrice;
                var list = await MenuSvc.SetOptionsForMealAsync(def.MealType ?? string.Empty);
                if (week.LcWeek)
                {
                    // NLC-4 (D-229 h): lựa chọn của tuần ngày đó đứng đầu (khóa theo số lựa chọn) – menu chính là hàng mặc định.
                    var menu = await _menuAssignmentService.ResolveAsync(request.CustomerId, request.DeliveryLocationId, def.MealType, date);
                    var opts = await MenuOptionRules.OptionsAsync(_unitOfWork.DbContext, menu?.MenuId, def.MealType, date);
                    var weekOpts = opts.Where(o => o.IsWeekOption && o.OptionNo != def.MenuOptionNo).Select(o => new MenuWeekSetOptionModel
                    {
                        SetId = WeekOptionKey(o.OptionNo), OptionNo = o.OptionNo, IsWeekOption = true, Name = o.SetName, ListDish = [.. o.ListDish.Select(d => d.DishName ?? string.Empty)], Cost = o.Cost > 0 ? o.Cost : null,
                        UsedSameDay = group.Any(x => !x.IsDefault && x.MenuOptionNo == o.OptionNo && x.ListCell[idx].Quantity > 0),
                    }).ToList();
                    foreach (var o in weekOpts)
                    {
                        o.FcPct = price is > 0 && o.Cost is > 0 ? Math.Round(o.Cost.Value / price.Value * 100m, 1) : null;
                        o.Over = o.FcPct > week.FcTargetPct;
                    }
                    list = list.Where(o => !opts.Any(w => w.IsWeekOption && w.SetId == o.SetId)).ToList();
                    foreach (var o in list)
                    {
                        o.Current = def.ListCell[idx].SetId == o.SetId && !def.ListCell[idx].IsWeekOption;
                        o.UsedSameDay = group.Any(x => !x.IsDefault && x.ListCell[idx].SetId == o.SetId && x.ListCell[idx].Quantity > 0);
                        o.FcPct = price is > 0 && o.Cost is > 0 ? Math.Round(o.Cost.Value / price.Value * 100m, 1) : null;
                        o.Over = o.FcPct > week.FcTargetPct;
                    }
                    list = [.. weekOpts, .. list.OrderBy(o => o.UsedSameDay).ThenBy(o => o.Over).ThenBy(o => o.Name, StringComparer.CurrentCulture)];
                    return Results<MenuWeekSetOptionModel>.Success(list, ConstantHelper.Message.GetAllSuccessfully);
                }
                foreach (var o in list)
                {
                    o.Current = def.ListCell[idx].SetId == o.SetId;
                    o.UsedSameDay = group.Any(x => !x.IsDefault && x.ListCell[idx].SetId == o.SetId && x.ListCell[idx].Quantity > 0);
                    o.FcPct = price is > 0 && o.Cost is > 0 ? Math.Round(o.Cost.Value / price.Value * 100m, 1) : null;
                    o.Over = o.FcPct > week.FcTargetPct;
                }
                list = [.. list.OrderBy(o => o.Current || o.UsedSameDay).ThenBy(o => o.Over).ThenBy(o => o.Name, StringComparer.CurrentCulture)];
                return Results<MenuWeekSetOptionModel>.Success(list, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeekSetOptions: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Thêm menu (<c>SetId</c>, số suất chuyển từ Mặc định) hoặc sửa số menu thêm (<c>MenuOptionNo</c>, số mới; 0 = bỏ) – lưu như SaveWeek (đơn Nháp / duyệt lệch như cũ).</summary>
        public async Task<IResult<OrderWeekSaveModel>> SaveWeekSet(OrderWeekSetRequest request)
        {
            try
            {
                // KHT-4 / KHT-5 (D-228 e): thêm / đổi menu của khách chỉ khi thực đơn tuần đã công bố; kế hoạch chờ duyệt → khóa.
                if ((await WeekPlanRules.CustomerMenuBlockAsync(_unitOfWork.DbContext, _rules, MondayOf(request.MealDate), "thêm / đổi menu của khách") ?? await WeekPlanRules.SalesEditBlockAsync(_unitOfWork.DbContext, _rules, MondayOf(request.MealDate))) is { } planBlock)
                {
                    return Result<OrderWeekSaveModel>.Fail(planBlock);
                }
                DateTime date = request.MealDate.Date;
                if (IsPastOrderWeek(date))
                {
                    return Result<OrderWeekSaveModel>.Fail(ConstantHelper.Message.OrderWeekPast);
                }
                if (request.Quantity < 0)
                {
                    return Result<OrderWeekSaveModel>.Fail(ConstantHelper.Message.OrderQuantityNegative);
                }
                var (week, error) = await BuildWeekAsync(request.CustomerId, request.DeliveryLocationId, date);
                if (error != null)
                {
                    return Result<OrderWeekSaveModel>.Fail(error);
                }
                int idx = (int)(date - week!.WeekStart).TotalDays;
                var dayModel = week.ListDay[idx];
                if (dayModel.Locked)
                {
                    return Result<OrderWeekSaveModel>.Fail(string.Format(ConstantHelper.Message.OrderSetDayLocked, dayModel.LockReason));
                }
                var group = week.ListRow.Where(x => x.ContractMealId == request.ContractMealId && (request.ShiftId == null || x.ShiftId == request.ShiftId)).ToList();
                var def = group.FirstOrDefault(x => x.IsDefault && x.ListCell[idx].Available && x.MenuOptionNo != null);
                var menu = def == null ? null : await _menuAssignmentService.ResolveAsync(request.CustomerId, request.DeliveryLocationId, def.MealType, date);
                if (def == null || menu == null)
                {
                    return Result<OrderWeekSaveModel>.Fail(string.Format(ConstantHelper.Message.OrderSetNoMenu, Day(date)));
                }
                string meal = def.MealType!;
                // YCD-1 (D-230 m, s): thêm / tăng menu phải Tổng giám đốc duyệt → gửi yêu cầu, đơn chưa đổi.
                if (await WeekSetAsRequestAsync(request, week, idx, group, def, menu.MenuId, meal) is { } asRequest)
                {
                    return asRequest;
                }
                int optionNo;
                decimal current;
                string? setName;
                bool created = false;
                // NLC-4 (D-229 h): chọn lựa chọn của tuần (khóa theo số lựa chọn) – chuyển suất từ menu chính sang lựa chọn đó.
                bool addWeek = false;
                if (week.LcWeek && request.SetId is { } wk && WeekOptionOfKey(wk) is int wno)
                {
                    var opts = await MenuOptionRules.OptionsAsync(_unitOfWork.DbContext, menu.MenuId, meal, date);
                    var wopt = opts.FirstOrDefault(o => o.OptionNo == wno && o.IsWeekOption);
                    if (wopt == null || wno == def.MenuOptionNo)
                    {
                        return Result<OrderWeekSaveModel>.Fail(string.Format(ConstantHelper.Message.OrderMenuChangeNoWeekOption, MenuService.OptionName(meal, wno)));
                    }
                    if (request.Quantity <= 0)
                    {
                        return Result<OrderWeekSaveModel>.Fail(ConstantHelper.Message.OrderQuantityNegative);
                    }
                    var have = group.FirstOrDefault(x => !x.IsDefault && x.MenuOptionNo == wno);
                    if (have == null || have.ListCell[idx].Quantity <= 0)
                    {
                        int extras = group.Count(x => !x.IsDefault && x.ListCell[idx].Available && x.ListCell[idx].Quantity > 0);
                        if (extras + 2 > week.MaxSetsPerMeal)
                        {
                            return Result<OrderWeekSaveModel>.Fail(string.Format(ConstantHelper.Message.OrderSetMaxPerMeal, week.MaxSetsPerMeal));
                        }
                    }
                    addWeek = true;
                    request.SetId = null;
                    request.MenuOptionNo = wno;
                }
                if (addWeek)
                {
                    optionNo = request.MenuOptionNo!.Value;
                    current = group.FirstOrDefault(x => !x.IsDefault && x.MenuOptionNo == optionNo)?.ListCell[idx].Quantity ?? 0m;
                    setName = MenuService.OptionName(meal, optionNo);
                }
                else if (request.SetId is { } setId)
                {
                    var found = group.FirstOrDefault(x => !x.IsDefault && x.ListCell[idx].SetId == setId && x.ListCell[idx].Quantity > 0);
                    if (found != null)
                    {
                        optionNo = found.MenuOptionNo!.Value;
                        current = found.ListCell[idx].Quantity;
                        setName = found.ListCell[idx].SetName;
                    }
                    else
                    {
                        if (request.Quantity <= 0)
                        {
                            return Result<OrderWeekSaveModel>.Fail(ConstantHelper.Message.OrderQuantityNegative);
                        }
                        int extras = group.Count(x => !x.IsDefault && x.ListCell[idx].Available && x.ListCell[idx].Quantity > 0);
                        if (extras + 2 > week.MaxSetsPerMeal)
                        {
                            return Result<OrderWeekSaveModel>.Fail(string.Format(ConstantHelper.Message.OrderSetMaxPerMeal, week.MaxSetsPerMeal));
                        }
                        var (opt, isNew, optError) = await MenuSvc.EnsureSetOptionAsync(menu.MenuId, meal, date, setId);
                        if (optError != null)
                        {
                            return Result<OrderWeekSaveModel>.Fail(optError);
                        }
                        optionNo = opt!.Value;
                        created = isNew;
                        current = 0m;
                        setName = await _unitOfWork.DbContext.Menu.AsNoTracking().Where(m => m.Id == setId).Select(m => m.Name).FirstOrDefaultAsync();
                    }
                }
                else if (request.MenuOptionNo is { } no)
                {
                    var row = group.FirstOrDefault(x => !x.IsDefault && x.MenuOptionNo == no && x.ListCell[idx].Available);
                    if (row == null)
                    {
                        return Result<OrderWeekSaveModel>.Fail(ConstantHelper.Message.OrderSetNotFound);
                    }
                    optionNo = no;
                    current = row.ListCell[idx].Quantity;
                    setName = row.ListCell[idx].SetName;
                }
                else
                {
                    return Result<OrderWeekSaveModel>.Fail(ConstantHelper.Message.OrderSetNeedSet);
                }
                decimal newQty = request.SetId != null || addWeek ? current + request.Quantity : request.Quantity;
                decimal defQty = def.ListCell[idx].Quantity - (newQty - current);
                // MKT-1 (D-227 c): khách đã đổi toàn bộ (mặc định 0) mà tăng ô menu thêm → suất thêm đi theo menu đó (tổng bữa tăng), không báo "mặc định không đủ".
                if (defQty < 0 && request.MenuOptionNo != null && def.ListCell[idx].Quantity == 0)
                {
                    defQty = 0;
                }
                if (defQty < 0)
                {
                    if (created)
                    {
                        await MenuSvc.CleanupSetOptionsAsync(menu.MenuId, date);
                    }
                    return Result<OrderWeekSaveModel>.Fail(string.Format(ConstantHelper.Message.OrderSetDefaultShort, DeliveryRules.Num(def.ListCell[idx].Quantity), DeliveryRules.Num(newQty - current)));
                }
                var saved = await SaveWeek(new OrderWeekSaveRequest
                {
                    CustomerId = request.CustomerId, DeliveryLocationId = request.DeliveryLocationId, WeekStart = week.WeekStart,
                    ListCell =
                    [
                        new OrderWeekCellRequest { MealDate = date, ContractMealId = def.ContractMealId, ShiftId = def.ShiftId, MenuOptionNo = def.MenuOptionNo, Quantity = defQty },
                        new OrderWeekCellRequest { MealDate = date, ContractMealId = def.ContractMealId, ShiftId = def.ShiftId, MenuOptionNo = optionNo, Quantity = newQty },
                    ],
                });
                await MenuSvc.CleanupSetOptionsAsync(menu.MenuId, date);
                if (saved.ResponseCode != (int)HttpStatusCode.OK || saved.Data == null)
                {
                    return saved;
                }
                var dayResult = saved.Data.ListDay.FirstOrDefault(d => d.MealDate == date);
                if (dayResult?.Action == WeekError)
                {
                    (saved.Data.Week, _) = await BuildWeekAsync(request.CustomerId, request.DeliveryLocationId, date);
                    return Result<OrderWeekSaveModel>.Fail(dayResult.Message ?? ConstantHelper.Message.InternalServer);
                }
                string message = dayResult?.Action == WeekApproval ? dayResult.Message ?? string.Empty
                    : newQty == 0 ? string.Format(ConstantHelper.Message.OrderSetRemoved, DeliveryRules.Num(current))
                    : string.Format(ConstantHelper.Message.OrderSetSaved, setName, DeliveryRules.Num(newQty), DeliveryRules.Num(defQty));
                return Result<OrderWeekSaveModel>.Success(saved.Data, message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveWeekSet: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// TDM-7 (D-224 o, TDM-QĐ18): lấy menu riêng (menu thêm, lựa chọn ≥ 2) của điểm giao từ tuần trước. <paramref name="apply"/> = false → chỉ liệt kê
        /// (dòng chép được / không + lý do); true → chép các dòng chép được bằng chính <see cref="SaveWeekSet"/> (chuyển suất từ Mặc định, giờ chốt, duyệt lệch như cũ).
        /// Không chép: ngày đã chốt, bữa Không phục vụ, bữa không còn trong hợp đồng / chưa có thực đơn, menu ngừng dùng hoặc có món chưa khóa công thức,
        /// menu đã có / là mặc định tuần này, Mặc định không đủ suất. Ngày tuần này chưa nhập suất nào → lấy luôn số suất tuần trước của bữa đó vào Mặc định rồi chuyển.
        /// </summary>
        public async Task<IResult<OrderWeekCopySetModel>> CopyPreviousSets(OrderWeekRequest request, bool apply)
        {
            try
            {
                // KHT-4 / KHT-5 (D-228 e): lấy menu riêng tuần trước chỉ khi thực đơn tuần đã công bố; áp dụng khi kế hoạch chờ duyệt → khóa.
                if ((await WeekPlanRules.CustomerMenuBlockAsync(_unitOfWork.DbContext, _rules, MondayOf(request.WeekStart), "lấy menu riêng tuần trước") ?? (apply ? await WeekPlanRules.SalesEditBlockAsync(_unitOfWork.DbContext, _rules, MondayOf(request.WeekStart)) : null)) is { } planBlock)
                {
                    return Result<OrderWeekCopySetModel>.Fail(planBlock);
                }
                DateTime monday = MondayOf(request.WeekStart);
                if (IsPastOrderWeek(monday))
                {
                    return Result<OrderWeekCopySetModel>.Fail(ConstantHelper.Message.OrderWeekPast);
                }
                var (week, error) = await BuildWeekAsync(request.CustomerId, request.DeliveryLocationId, monday);
                if (error != null)
                {
                    return Result<OrderWeekCopySetModel>.Fail(error);
                }
                var (prev, _) = await BuildWeekAsync(request.CustomerId, request.DeliveryLocationId, monday.AddDays(-7));
                var model = new OrderWeekCopySetModel { WeekStart = monday, PreviousWeekStart = monday.AddDays(-7) };
                // NLC-4 / NLC-5 (ROADMAP): lựa chọn 1 – 5 của tuần nhiều lựa chọn không phải menu riêng của khách – không chép.
                var sources = (prev?.ListRow ?? []).Where(r => !r.IsDefault)
                    .SelectMany(r => r.ListCell.Select((c, i) => (Row: r, Cell: c, Day: i))).Where(x => x.Cell.SetId != null && x.Cell.Quantity > 0 && !x.Cell.IsWeekOption).ToList();
                if (sources.Count == 0)
                {
                    return Result<OrderWeekCopySetModel>.Success(model, ConstantHelper.Message.OrderCopySetNone);
                }
                var check = await MenuSvc.SetCopyCheckAsync(sources.Select(x => x.Cell.SetId!.Value));
                // Suất Mặc định còn chuyển được theo (ngày, suất hợp đồng, ca) – trừ dần khi nhiều menu cùng bữa.
                var avail = new Dictionary<(int, Guid, Guid?), decimal>();
                var fill = new Dictionary<(int, Guid, Guid?), decimal>();
                var planned = new HashSet<(int, Guid, Guid?, Guid)>();
                foreach (var (row, cell, i) in sources.OrderBy(x => x.Day).ThenBy(x => MenuService.MealRank(x.Row.MealType)))
                {
                    DateTime date = monday.AddDays(i);
                    var item = new OrderWeekCopySetItemModel
                    {
                        MealDate = date, DayName = MenuService.DayLabel(week!.ListDay[i].DayOfWeek), MealType = row.MealType, MealName = row.MealName ?? MenuService.MealName(row.MealType), ShiftName = row.ShiftName,
                        SetId = cell.SetId!.Value, SetName = cell.SetName ?? check.GetValueOrDefault(cell.SetId!.Value).Name, Quantity = cell.Quantity,
                    };
                    model.ListItem.Add(item);
                    var group = week.ListRow.Where(r => r.ContractMealId == row.ContractMealId && r.ShiftId == row.ShiftId).ToList();
                    if (group.Count == 0)
                    {
                        group = week.ListRow.Where(r => string.Equals(r.MealType, row.MealType, StringComparison.OrdinalIgnoreCase) && r.ShiftId == row.ShiftId).ToList();
                    }
                    var def = group.FirstOrDefault(r => r.IsDefault && r.ListCell[i].Available);
                    var (name, meals, setReason) = check.GetValueOrDefault(item.SetId);
                    string meal = (row.MealType ?? string.Empty).ToUpperInvariant();
                    string? reason = week.ListDay[i].Locked ? string.Format(ConstantHelper.Message.OrderCopySetDayLocked, week.ListDay[i].LockReason)
                        : group.Any(r => r.ListCell[i].NoServe) ? ConstantHelper.Message.OrderCopySetNoServe
                        : group.Count == 0 || group.All(r => !r.ListCell[i].Available) ? ConstantHelper.Message.OrderCopySetNoMeal
                        : def == null || def.MenuOptionNo == null || def.ListCell[i].Locked || def.ListCell[i].NoDish ? ConstantHelper.Message.OrderCopySetNoMenu
                        : setReason
                        ?? (meals.Count > 0 && !meals.Contains(meal) ? string.Format(ConstantHelper.Message.MenuWeekSetWrongMeal, name, MenuService.MealName(meal)) : null)
                        ?? (def.ListCell[i].SetId == item.SetId ? ConstantHelper.Message.OrderCopySetIsDefault : null)
                        ?? (group.Any(r => !r.IsDefault && r.ListCell[i].SetId == item.SetId && r.ListCell[i].Quantity > 0) || planned.Contains((i, def.ContractMealId, def.ShiftId, item.SetId)) ? ConstantHelper.Message.OrderCopySetExists : null);
                    if (reason == null)
                    {
                        var key = (i, def!.ContractMealId, def.ShiftId);
                        if (!avail.TryGetValue(key, out decimal left))
                        {
                            decimal total = group.Sum(r => r.ListCell[i].Quantity);
                            left = def.ListCell[i].Quantity;
                            if (total == 0)
                            {
                                var prevGroup = prev!.ListRow.Where(r => r.ContractMealId == row.ContractMealId && r.ShiftId == row.ShiftId).ToList();
                                left = prevGroup.Sum(r => r.ListCell[i].Quantity);
                                fill[key] = left;
                            }
                        }
                        if (left < item.Quantity)
                        {
                            reason = string.Format(ConstantHelper.Message.OrderCopySetShort, DeliveryRules.Num(left), DeliveryRules.Num(item.Quantity));
                            avail[key] = left;
                        }
                        else
                        {
                            avail[key] = left - item.Quantity;
                            planned.Add((i, def.ContractMealId, def.ShiftId, item.SetId));
                            item.ContractMealId = def.ContractMealId;
                            item.ShiftId = def.ShiftId;
                            if (fill.TryGetValue(key, out var f))
                            {
                                item.Reason = string.Format(ConstantHelper.Message.OrderCopySetFill, DeliveryRules.Num(f));
                            }
                        }
                    }
                    item.CanCopy = reason == null;
                    if (reason != null)
                    {
                        item.Reason = reason;
                    }
                }
                model.CanCopyCount = model.ListItem.Count(x => x.CanCopy);
                if (!apply)
                {
                    return Result<OrderWeekCopySetModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
                }
                if (model.CanCopyCount == 0)
                {
                    return Result<OrderWeekCopySetModel>.Fail(ConstantHelper.Message.OrderCopySetNothing);
                }
                // Ngày tuần này chưa nhập suất → Mặc định = số suất tuần trước của bữa (một lần lưu cả tuần), rồi chuyển từng menu.
                var fillKeys = fill.Where(kv => model.ListItem.Any(x => x.CanCopy && (int)(x.MealDate - monday).TotalDays == kv.Key.Item1 && x.ContractMealId == kv.Key.Item2 && x.ShiftId == kv.Key.Item3)).ToList();
                if (fillKeys.Count > 0)
                {
                    var cells = fillKeys.Select(kv =>
                    {
                        var def = week!.ListRow.First(r => r.IsDefault && r.ContractMealId == kv.Key.Item2 && r.ShiftId == kv.Key.Item3 && r.ListCell[kv.Key.Item1].Available);
                        return new OrderWeekCellRequest { MealDate = monday.AddDays(kv.Key.Item1), ContractMealId = def.ContractMealId, ShiftId = def.ShiftId, MenuOptionNo = def.MenuOptionNo, Quantity = kv.Value };
                    }).ToList();
                    var filled = await SaveWeek(new OrderWeekSaveRequest { CustomerId = request.CustomerId, DeliveryLocationId = request.DeliveryLocationId, WeekStart = monday, ListCell = cells });
                    if (filled.ResponseCode != (int)HttpStatusCode.OK)
                    {
                        return Result<OrderWeekCopySetModel>.Fail(filled.ResponseMessage ?? ConstantHelper.Message.InternalServer);
                    }
                }
                foreach (var item in model.ListItem.Where(x => x.CanCopy))
                {
                    var saved = await SaveWeekSet(new OrderWeekSetRequest
                    {
                        CustomerId = request.CustomerId, DeliveryLocationId = request.DeliveryLocationId, MealDate = item.MealDate,
                        ContractMealId = item.ContractMealId, ShiftId = item.ShiftId, SetId = item.SetId, Quantity = item.Quantity,
                        Reason = string.IsNullOrWhiteSpace(request.Reason) ? ConstantHelper.Message.MenuChangeCopyReason : request.Reason,
                    });
                    item.Copied = saved.ResponseCode == (int)HttpStatusCode.OK;
                    model.PendingCount += saved.Data?.PendingCount ?? 0;
                    if (!item.Copied)
                    {
                        item.CanCopy = false;
                        item.Reason = saved.ResponseMessage;
                    }
                }
                model.CopiedCount = model.ListItem.Count(x => x.Copied);
                model.CanCopyCount = model.CopiedCount;
                string copied = string.Format(ConstantHelper.Message.OrderCopySetDone, model.CopiedCount, model.ListItem.Count);
                return Result<OrderWeekCopySetModel>.Success(model, model.PendingCount > 0 ? copied + " " + string.Format(ConstantHelper.Message.MenuChangeSent, model.PendingCount) : copied);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CopyPreviousSets: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Sau khi lưu tuần: ngày có ô menu thêm về 0 → bỏ lựa chọn không còn dòng đơn nào dùng (mọi thực đơn của các dòng đơn ngày đó).</summary>
        private async Task CleanupWeekSetOptionsAsync(Guid locationId, IEnumerable<DateTime> days)
        {
            foreach (var day in days.Select(d => d.Date).Distinct())
            {
                DateTime next = day.AddDays(1);
                var menuIds = await (from o in _unitOfWork.DbContext.Order.AsNoTracking()
                                     join l in _unitOfWork.DbContext.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                                     where o.DeliveryLocationId == locationId && o.MealDate >= day && o.MealDate < next && l.MenuId != null
                                     select l.MenuId!.Value).Distinct().ToListAsync();
                foreach (var menuId in menuIds)
                {
                    await MenuSvc.CleanupSetOptionsAsync(menuId, day);
                }
            }
        }

        /// <summary>Danh sách Đăng ký suất tuần (D-207 e): mỗi điểm giao – số ô có menu thêm, số ô vượt FC theo giá khách, chữ "T2 Trưa: Menu 10"; MKT-3: tên menu khác từng ô bữa.</summary>
        private async Task AttachMenuSetStatsAsync(OrderWeekOverviewModel model)
        {
            var db = _unitOfWork.DbContext;
            var orderIds = model.ListCustomer.SelectMany(c => c.ListPoint).SelectMany(p => p.ListCell).Where(c => c.OrderId != null).Select(c => c.OrderId!.Value).Distinct().ToList();
            if (orderIds.Count == 0)
            {
                return;
            }
            var lines = await db.OrderLine.AsNoTracking().Where(l => orderIds.Contains(l.OrderId) && !l.IsDeleted && l.Quantity > 0 && l.MenuId != null && l.MealType != null)
                .Select(l => new { l.OrderId, MenuId = l.MenuId!.Value, l.MealType, l.MenuOptionNo, l.Quantity, l.UnitPrice }).ToListAsync();
            var byOrder = lines.GroupBy(l => l.OrderId).ToDictionary(g => g.Key, g => g.ToList());
            decimal target = _rules.Menu.FcWarnPct;
            for (int i = 0; i < 7; i++)
            {
                DateTime day = model.WeekStart.AddDays(i);
                var dayCells = model.ListCustomer.SelectMany(c => c.ListPoint).Select(p => (Point: p, Cell: p.ListCell[i])).Where(x => x.Cell.OrderId != null).ToList();
                var menuIds = dayCells.SelectMany(x => byOrder.GetValueOrDefault(x.Cell.OrderId!.Value) ?? []).Select(l => l.MenuId).Distinct().ToList();
                if (menuIds.Count == 0)
                {
                    continue;
                }
                var map = (await MenuOptionRules.ForDaysAsync(db, menuIds, [day], true))[day];
                foreach (var (point, cell) in dayCells)
                {
                    foreach (var l in byOrder.GetValueOrDefault(cell.OrderId!.Value) ?? [])
                    {
                        var options = MenuOptionRules.Of(map, l.MenuId, l.MealType);
                        if (options.Count == 0)
                        {
                            continue;
                        }
                        int no = l.MenuOptionNo ?? options.Min(o => o.OptionNo);
                        var opt = options.FirstOrDefault(o => o.OptionNo == no);
                        if (opt == null)
                        {
                            continue;
                        }
                        if (no != options.Min(o => o.OptionNo))
                        {
                            point.ExtraSets++;
                            point.ListExtraText.Add($"{DayCodes[i]} {MenuService.MealName(l.MealType)}: {opt.SetName ?? opt.DishText} {DeliveryRules.Num(l.Quantity)}");
                            var mc = point.ListMealRow.FirstOrDefault(r => string.Equals(r.MealType?.Trim(), l.MealType?.Trim(), StringComparison.OrdinalIgnoreCase))?.ListCell.ElementAtOrDefault(i);
                            if (mc != null)
                            {
                                var name = opt.SetName ?? opt.DishText;
                                var have = mc.ListSet.FirstOrDefault(x => x.Name == name);
                                if (have != null) have.Quantity += l.Quantity; else mc.ListSet.Add(new OrderWeekCellSetModel { Name = name, DishText = opt.DishText, Quantity = l.Quantity });
                            }
                        }
                        if (l.UnitPrice is > 0 && opt.Cost > 0 && opt.Cost / l.UnitPrice.Value * 100m > target)
                        {
                            point.FcOverCells++;
                        }
                    }
                }
            }
        }
    }
}
