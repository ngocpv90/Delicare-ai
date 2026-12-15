using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Services.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// GH-1.1 ⑨ (D-194 gói 3): chuyển đổi một lần chuyến / đơn giao cũ (gộp cả ngày, chưa có <c>DeliveryOrder.ShiftId</c>) sang giao theo ca.
    /// Không thêm bảng; cột duy nhất anh duyệt: DeliveryOrder.ShiftId.
    /// </summary>
    public partial class DeliveryRouteService
    {
        /// <summary>
        /// Chuyển đổi 1 ngày giao (DryRun = chạy thử trong transaction rồi hoàn tác):
        /// <list type="number">
        /// <item>Đơn giao chưa có ca, đơn hàng chỉ 1 ca → ghi ca (mọi trạng thái còn hiệu lực).</item>
        /// <item>Đơn giao chưa có ca, đơn hàng nhiều ca, còn Kế hoạch + chưa xếp lên xe + chuyến (nếu có) còn Kế hoạch → tách theo ca (ca sớm trước, mỗi ca tối đa phần còn thiếu của ca):
        /// phần đầu giữ đơn giao gốc (+ điểm dừng), các phần sau là đơn giao PH- mới chưa gán chuyến. Đã chạy / đã xếp → giữ nguyên, ghi vào danh sách.</item>
        /// <item>Chuyến Kế hoạch còn lẫn nhiều ca → giữ ca nhiều suất nhất; điểm của ca khác bỏ khỏi chuyến (chờ Lập tự động theo ca).</item>
        /// </list>
        /// </summary>
        public async Task<IResult<DeliveryShiftConvertModel>> ConvertToShifts(DeliveryShiftConvertRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                _currentActor.RequireActor();
                var db = _unitOfWork.DbContext;
                DateTime date = request.DeliveryDate.Date, next = date.AddDays(1);
                var model = new DeliveryShiftConvertModel { DeliveryDate = date, DryRun = request.DryRun };
                // Chạy thử: điểm lưu (savepoint) để hoàn tác cả khi đang nằm trong transaction ngoài (service lồng / test) – RollbackTransaction lồng không hoàn tác.
                var efTran = db.Database.CurrentTransaction;
                if (request.DryRun && efTran != null)
                {
                    await efTran.CreateSavepointAsync("Gh1ConvertDry");
                }
                Guid? fallback = await DeliveryRules.DefaultShiftIdAsync(db, _rules);
                var shifts = await db.Shift.AsNoTracking().Where(s => !s.IsDeleted).ToDictionaryAsync(s => s.Id);
                string ShiftName(Guid? id) => id is { } k && shifts.TryGetValue(k, out var s) ? s.Name ?? s.Code ?? string.Empty : "không ca";

                var dos = _unitOfWork.DeliveryOrderRepository.GetAll()
                    .Where(d => !d.IsDeleted && d.DeliveryDate >= date && d.DeliveryDate < next && DeliveryOrderStatus.Active.Contains(d.Status!)).ToList();
                var orderIds = dos.Select(d => d.OrderId).Distinct().ToList();
                var lines = await db.OrderLine.AsNoTracking().Where(l => !l.IsDeleted && orderIds.Contains(l.OrderId)).ToListAsync();
                var meals = await DeliveryRules.DeliveryOrderMealsAsync(db, dos);
                var loaded = (await db.DeliveryLoading.AsNoTracking().Where(l => !l.IsDeleted && l.Status == DeliveryLoadingStatus.Loaded).Select(l => l.DeliveryOrderId).ToListAsync()).ToHashSet();
                var routeIds = dos.Where(d => d.DeliveryRouteId != null).Select(d => d.DeliveryRouteId!.Value).Distinct().ToList();
                var routes = _unitOfWork.DeliveryRouteRepository.GetAll().Where(r => routeIds.Contains(r.Id) && !r.IsDeleted).ToList().ToDictionary(r => r.Id);
                string? firstNumber = null;
                int created = 0;

                foreach (var d in dos.Where(d => d.ShiftId == null).OrderBy(d => d.DeliveryNumber).ToList())
                {
                    string number = d.DeliveryNumber ?? d.DeliveryNo ?? d.Id.ToString("N")[..8];
                    var byShift = lines.Where(l => l.OrderId == d.OrderId).GroupBy(l => l.ShiftId ?? fallback)
                        .Select(g => (ShiftId: g.Key, Quantity: g.Sum(l => l.Quantity)))
                        .OrderBy(g => g.ShiftId is { } k && shifts.TryGetValue(k, out var s) ? s.StartTime ?? TimeSpan.MaxValue : TimeSpan.MaxValue).ToList();
                    if (byShift.Count <= 1)
                    {
                        d.ShiftId = byShift.Count == 1 ? byShift[0].ShiftId : fallback;
                        _unitOfWork.DeliveryOrderRepository.Update(d);
                        model.DeliveryOrderSet++;
                        continue;
                    }
                    var route = d.DeliveryRouteId is { } rid ? routes.GetValueOrDefault(rid) : null;
                    if (d.Status != DeliveryOrderStatus.Planned || loaded.Contains(d.Id) || (route != null && route.Status != DeliveryRouteStatus.Planned))
                    {
                        model.ListMessage.Add($"{number}: đơn nhiều ca nhưng đã xếp xe / đang giao – giữ nguyên");
                        model.Skipped++;
                        continue;
                    }
                    // Phần còn thiếu của từng ca = suất ca − đơn giao khác đã có ca đó.
                    decimal left = meals[d.Id];
                    var parts = new List<(Guid? ShiftId, decimal Quantity)>();
                    foreach (var g in byShift)
                    {
                        decimal taken = dos.Where(x => x.Id != d.Id && x.OrderId == d.OrderId && x.ShiftId == g.ShiftId).Sum(x => meals.GetValueOrDefault(x.Id, x.MealQuantity ?? 0m));
                        decimal q = Math.Min(left, Math.Max(0m, g.Quantity - taken));
                        if (q > 0)
                        {
                            parts.Add((g.ShiftId, q));
                            left -= q;
                        }
                    }
                    if (left > 0)
                    {
                        parts.Add(parts.Count == 0 ? (byShift[0].ShiftId, left) : (parts[^1].ShiftId, parts[^1].Quantity + left));
                        if (parts.Count > 1 && parts[^1].ShiftId == parts[^2].ShiftId)
                        {
                            parts[^2] = (parts[^2].ShiftId, parts[^2].Quantity + parts[^1].Quantity);
                            parts.RemoveAt(parts.Count - 1);
                        }
                    }
                    d.ShiftId = parts[0].ShiftId;
                    d.MealQuantity = parts[0].Quantity;
                    _unitOfWork.DeliveryOrderRepository.Update(d);
                    var stop = _unitOfWork.DeliveryStopRepository.GetSingle(s => s.DeliveryOrderId == d.Id && !s.IsDeleted && s.StopStatus != DeliveryStopStatus.Failed);
                    if (stop != null)
                    {
                        stop.PlannedMealQty = parts[0].Quantity;
                        _unitOfWork.DeliveryStopRepository.Update(stop);
                    }
                    meals[d.Id] = parts[0].Quantity;
                    for (int i = 1; i < parts.Count; i++)
                    {
                        firstNumber ??= await _documentNumberService.NextAsync(DocumentKind.DeliveryOrder, date);
                        string no = ProductionRules.Increment(firstNumber, created++);
                        var part = new DeliveryOrder
                        {
                            Id = Guid.NewGuid(), DeliveryNumber = no, DeliveryNo = no, OrderId = d.OrderId, CustomerId = d.CustomerId,
                            DeliveryLocationId = d.DeliveryLocationId, CustomerDeliveryLocationId = d.CustomerDeliveryLocationId, DeliveryDate = date,
                            PlannedDeliveryTime = DeliveryRules.ShiftArrival(date, parts[i].ShiftId is { } k ? shifts.GetValueOrDefault(k) : null, null, _rules) ?? date,
                            Status = DeliveryOrderStatus.Planned, Note = $"Tách theo ca từ {number}", MealQuantity = parts[i].Quantity, ShiftId = parts[i].ShiftId,
                        };
                        _unitOfWork.DeliveryOrderRepository.Add(part);
                        dos.Add(part);
                        meals[part.Id] = parts[i].Quantity;
                    }
                    model.DeliveryOrderSplit++;
                    model.ListMessage.Add($"{number}: tách theo ca – " + string.Join(", ", parts.Select(p => $"{ShiftName(p.ShiftId)} {DeliveryRules.Num(p.Quantity)} suất")));
                }
                await _unitOfWork.DeliveryOrderRepository.CommitAsync(ConstantHelper.TypeSave.Update);

                foreach (var route in routes.Values.Where(r => r.Status == DeliveryRouteStatus.Planned).OrderBy(r => r.RouteNo))
                {
                    var onRoute = dos.Where(d => d.DeliveryRouteId == route.Id).ToList();
                    var groups = onRoute.GroupBy(d => d.ShiftId).Select(g => (ShiftId: g.Key, Meals: g.Sum(d => meals.GetValueOrDefault(d.Id)), Items: g.ToList()))
                        .OrderByDescending(g => g.Meals).ToList();
                    if (groups.Count <= 1)
                    {
                        continue;
                    }
                    model.RouteMixed++;
                    var detach = groups.Skip(1).SelectMany(g => g.Items).Where(d => !loaded.Contains(d.Id)).ToList();
                    var removed = new List<DeliveryStop>();
                    foreach (var d in detach)
                    {
                        var stop = _unitOfWork.DeliveryStopRepository.GetSingle(s => s.DeliveryOrderId == d.Id && s.DeliveryRouteId == route.Id && !s.IsDeleted);
                        if (stop != null)
                        {
                            removed.Add(stop);
                        }
                        d.DeliveryRouteId = null;
                        d.Note = DeliveryRules.Clean($"Bỏ khỏi chuyến {DeliveryRules.RouteNumber(route)} (khác ca) – {DeliveryRules.NoteText(d.Note)}");
                        _unitOfWork.DeliveryOrderRepository.Update(d);
                        model.PointDetached++;
                    }
                    if (removed.Count != 0)
                    {
                        var others = _unitOfWork.DeliveryStopRepository.GetAll().Where(s => s.DeliveryRouteId == route.Id && !s.IsDeleted).ToList()
                            .Where(s => removed.All(r => r.Id != s.Id)).OrderBy(s => s.SequenceNo).ToList();
                        await DeliveryRules.ResequenceAsync(_unitOfWork, route.Id, others, removed);
                        foreach (var s in removed)
                        {
                            _unitOfWork.DeliveryStopRepository.Update(s);
                        }
                        await _unitOfWork.DeliveryStopRepository.CommitAsync(ConstantHelper.TypeSave.Delete);
                    }
                    var keep = groups[0].ShiftId is { } ks ? shifts.GetValueOrDefault(ks) : null;
                    if (keep != null && (route.Name ?? string.Empty).StartsWith("Chuyến ", StringComparison.Ordinal) && !(route.Name ?? string.Empty).Contains(keep.Code ?? "\u0000", StringComparison.Ordinal) && !(route.Name ?? string.Empty).Contains("Chuyến " + (keep.Name ?? "\u0000") + " ", StringComparison.Ordinal))
                    {
                        route.Name = $"Chuyến {keep.Name ?? keep.Code} {date:dd/MM} – {route.Name![(route.Name.IndexOf('–') + 1)..].Trim()}";
                        _unitOfWork.DeliveryRouteRepository.Update(route);
                    }
                    model.ListMessage.Add($"Chuyến {DeliveryRules.RouteNumber(route)}: giữ {ShiftName(groups[0].ShiftId)}, bỏ {detach.Count} điểm ca khác (chờ lập chuyến theo ca)");
                }
                await _unitOfWork.DeliveryOrderRepository.CommitAsync(ConstantHelper.TypeSave.Update);

                if (request.DryRun)
                {
                    if (efTran != null)
                    {
                        await efTran.RollbackToSavepointAsync("Gh1ConvertDry");
                    }
                    _unitOfWork.RollbackTransaction();
                    _unitOfWork.DbContext.ChangeTracker.Clear();
                }
                else
                {
                    _unitOfWork.CommitTransaction();
                }
                return Result<DeliveryShiftConvertModel>.Success(model, request.DryRun ? ConstantHelper.Message.GetAllSuccessfully : ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ConvertToShifts: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }
        }
    }
}
