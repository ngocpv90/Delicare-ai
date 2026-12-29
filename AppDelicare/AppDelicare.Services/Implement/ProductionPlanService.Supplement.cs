using System.Globalization;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// D-78 (1) – anh chốt 2026-11-23: đơn chốt SAU khi kế hoạch của ngày đã duyệt / phát hành (duyệt sửa / thêm đơn sau giờ chốt, đơn bù BIZ-3.1) →
    /// giữ 1 KH / ngày, hệ thống tự sinh <b>lệnh SX + mẻ bổ sung</b> gắn kế hoạch đó cho riêng đơn này (công thức khóa tại ngày, lịch ngược theo giờ xuất bếp của ca;
    /// không kịp → bắt đầu ngay), cộng vào dòng kế hoạch, giữ chỗ nguyên liệu, phiếu xuất Nháp theo ca, đơn → Đang sản xuất. Lệnh ghi
    /// cột <c>ProductionOrder.SourceOrderId</c> (GAP-COL-1 P2 – trước là thẻ [BO_SUNG:] trong Note) + nhãn 🔴 (Đơn bù / Bổ sung sau chốt) – bảng điều độ hiện nhãn, xếp ưu tiên. Kế hoạch còn Nháp / chưa có → tự lập như sau chốt (BIZ-2.4).
    /// Thiếu công thức khóa → không sinh, bot 🔴 báo Kế hoạch + COO.
    /// </summary>
    public partial class ProductionPlanService
    {
        /// <summary>SALES3-E05-1: duyệt GIẢM suất đơn đang sản xuất – không tự cắt lệnh / mẻ / giữ chỗ / phiếu xuất đã phát hành (PROPOSED – BA/PO CONFIRM);
        /// báo Kế hoạch + Bếp (người xem Kế hoạch SX / Mẻ) số phần món giảm theo ca để giảm mẻ chưa nấu.</summary>
        private async Task NotifyDecreaseAsync(DatabaseContext db, DateTime date, string orderNo, List<(Guid DishId, Guid ShiftId, decimal Quantity)> decreases, int removedLines, string? reason)
        {
            var dishIds = decreases.Select(d => d.DishId).Distinct().ToList();
            var shiftIds = decreases.Select(d => d.ShiftId).Distinct().ToList();
            var dishes = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name ?? d.Code ?? string.Empty);
            var shifts = await db.Shift.AsNoTracking().Where(s => shiftIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code ?? string.Empty);
            var lines = decreases.OrderBy(d => shifts.GetValueOrDefault(d.ShiftId)).ThenBy(d => dishes.GetValueOrDefault(d.DishId))
                .Select(d => $"➖ {dishes.GetValueOrDefault(d.DishId)} · {shifts.GetValueOrDefault(d.ShiftId)} · giảm {ProductionRules.Num(d.Quantity)} phần").ToList();
            if (removedLines > 0)
            {
                lines.Add($"➖ {removedLines} dòng đơn về 0 suất");
            }
            await BusinessNotifier.ToMenusAsync(_notifications, db, NotificationCatalog.PlanReady, ["#/prod-plan", "#/prod-batch"],
                new
                {
                    title = $"🔻 Giảm suất sau chốt – đơn {orderNo} ngày {date:dd/MM}: giảm mẻ chưa nấu nếu còn kịp",
                    lines = lines.Take(15).Append(string.IsNullOrWhiteSpace(reason) ? "Số đơn đã ghi mới – lệnh sản xuất giữ nguyên, bếp tự giảm mẻ" : "Lý do: " + reason.Trim()).ToList(),
                },
                $"{NotificationCatalog.PlanReady}:GIAM:{orderNo}:{_clock.Now:yyyyMMddHHmmss}");
        }


        /// <param name="linesBefore">SALES3-E05-1 (UAT-FULL-3): số suất từng dòng TRƯỚC khi duyệt sửa (nội dung được duyệt). Đơn Đang sản xuất (đã có lệnh theo kế hoạch)
        /// → chỉ sinh lệnh cho PHẦN TĂNG của từng (món, ca); phần giảm không tự cắt lệnh đã phát hành – báo Kế hoạch + Bếp giảm mẻ (PROPOSED – BA/PO CONFIRM).</param>
        public async Task<ProductionAutoPlanModel> SupplementForOrderAsync(Guid orderId, string? reason, IReadOnlyDictionary<Guid, decimal>? linesBefore = null)
        {
            var db = _unitOfWork.DbContext;
            var result = new ProductionAutoPlanModel();
            try
            {
                var order = await db.Order.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId && !o.IsDeleted);
                bool delta = order?.Status == OrderStatus.InProduction && linesBefore != null;
                if (order == null || (order.Status != OrderStatus.Locked && !delta))
                {
                    result.ListReason.Add(ConstantHelper.Message.SupplementOrderNotLocked);
                    return result;
                }
                DateTime date = order.MealDate.Date, next = date.AddDays(1);
                result.ProductionDate = date;
                string orderNo = order.OrderNumber ?? order.OrderNo ?? order.Id.ToString("N")[..8];
                var plan = await db.ProductionPlan.AsNoTracking()
                    .Where(p => !p.IsDeleted && p.ProductionDate >= date && p.ProductionDate < next && p.OrganizationUnitId == null && p.ShiftId == null)
                    .OrderBy(p => p.CreatedDate).FirstOrDefaultAsync();
                if (delta && (plan == null || plan.Status == ProductionPlanStatus.Draft))
                {
                    // Đơn Đang sản xuất mà kế hoạch không còn ở trạng thái phát hành – không tự sinh, Kế hoạch lập lại.
                    result.Status = AutoSkipped;
                    result.ListReason.Add(string.Format(ConstantHelper.Message.SupplementDeltaNoPlan, orderNo));
                    return result;
                }
                if (plan == null || plan.Status == ProductionPlanStatus.Draft)
                {
                    // Chưa có / còn Nháp → lập lại cả ngày như sau chốt (đơn mới nằm trong kế hoạch).
                    return _rules.ProductionAutoReleaseAfterLock ? await AutoPlanAfterLockAsync(date) : result;
                }
                (result.PlanId, result.PlanNumber) = (plan.Id, plan.PlanNumber ?? plan.PlanNo);
                if (plan.Status is not (ProductionPlanStatus.Approved or ProductionPlanStatus.Released))
                {
                    result.Status = AutoSkipped;
                    result.ListReason.Add(string.Format(ConstantHelper.Message.AutoPlanAlreadyApproved, result.PlanNumber, ProductionPlanStatus.Label(plan.Status)));
                    return result;
                }
                if (!delta && await db.ProductionOrder.AsNoTracking().AnyAsync(p => !p.IsDeleted && p.SourceOrderId == order.Id && p.Status != ProductionOrderStatus.Cancelled))
                {
                    result.Status = AutoSkipped;
                    result.ListReason.Add(string.Format(ConstantHelper.Message.SupplementExists, orderNo));
                    return result;
                }
                var (demands, demandOrders, _, fallback) = await ProductionRules.DishDemandsAsync(db, date, [delta ? OrderStatus.InProduction : OrderStatus.Locked], _rules);
                var own = demands.Where(d => d.OrderId == orderId).ToList();
                List<(Guid DishId, Guid ShiftId, decimal Quantity)> decreases = [];
                if (delta)
                {
                    // Nhu cầu món tỷ lệ thuận số suất dòng → phần đổi của dòng = nhu cầu hiện tại × (mới − cũ) ÷ mới (giữ đổi món đã duyệt, lựa chọn, dự phòng).
                    var now0 = await db.OrderLine.AsNoTracking().Where(l => l.OrderId == orderId && !l.IsDeleted).ToDictionaryAsync(l => l.Id, l => l.Quantity);
                    var changed = own.Select(d =>
                    {
                        decimal after = now0.GetValueOrDefault(d.OrderLineId), before = linesBefore!.GetValueOrDefault(d.OrderLineId);
                        return d with { Quantity = after > 0 ? d.Quantity * (after - before) / after : 0m };
                    }).ToList();
                    decreases = [.. changed.Where(d => d.Quantity < 0).GroupBy(d => (d.DishId, d.ShiftId))
                        .Select(g => (g.Key.DishId, g.Key.ShiftId, Quantity: ProductionRules.Round4(-g.Sum(x => x.Quantity))))];
                    int removed = linesBefore!.Count(kv => kv.Value > 0 && now0.GetValueOrDefault(kv.Key) == 0);
                    own = [.. changed.Where(d => d.Quantity > 0)];
                    if (decreases.Count != 0 || removed != 0)
                    {
                        await NotifyDecreaseAsync(db, date, orderNo, decreases, removed, reason);
                        // XNK-1.1 (D-218 f): ghi phần giảm lên lệnh SX (AuditChange, chỉ ghi thêm) – màn Xuất cho bếp hiện "bếp cần X, phiếu đang Y", kho chọn Lấy số mới / Giữ số cũ.
                        if (decreases.Count != 0)
                        {
                            var actor = _currentActor.RequireActor();
                            foreach (var (dishId, shiftId, qty) in decreases)
                            {
                                await ShiftIssueSyncService.RecordDecreaseAsync(db, plan.Id, dishId, shiftId, qty, orderNo, reason, actor.UserId, _clock.Now);
                            }
                            await db.SaveChangesAsync(ConstantHelper.TypeSave.Insert);
                        }
                        result.ListWarning.Add(string.Format(ConstantHelper.Message.SupplementDecreaseNotified, orderNo));
                    }
                }
                var mine = own.GroupBy(d => (d.DishId, d.ShiftId))
                    .Select(g => (g.Key.DishId, g.Key.ShiftId, Quantity: ProductionRules.Round4(g.Sum(x => x.Quantity)))).Where(x => x.Quantity > 0).ToList();
                if (mine.Count == 0)
                {
                    result.Status = AutoNone;
                    if (!delta)
                    {
                        result.ListReason.Add(ConstantHelper.Message.SupplementNoDemand); // chế độ chênh lệch: chỉ giảm suất → không có lệnh mới, đã báo giảm ở trên
                    }
                    return result;
                }
                var dishIds = mine.Select(m => m.DishId).Distinct().ToList();
                var dishNames = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name ?? d.Code ?? string.Empty);
                var recipes = new Dictionary<Guid, (Recipe Recipe, string Snapshot)>();
                var missing = new List<string>();
                foreach (Guid dishId in dishIds)
                {
                    var (recipe, locked, snapshot) = await ProductionRules.SelectRecipeAsync(db, dishId, date, _rules.DishPortion.Enabled);
                    if (recipe == null || !locked || snapshot.Count == 0)
                    {
                        missing.Add(dishNames.GetValueOrDefault(dishId) ?? dishId.ToString());
                        continue;
                    }
                    recipes[dishId] = (recipe, !snapshot.Any(l => l.Substituted) && ProductionRules.ParseSnapshot(recipe.SnapshotJson).Count != 0 && (_rules.DishPortion.Enabled || ProductionRules.ParseSnapshot(recipe.SnapshotJson).All(l => l.YieldPercent is null or <= 100m)) ? recipe.SnapshotJson! : Newtonsoft.Json.JsonConvert.SerializeObject(snapshot));
                }
                bool compensation = order.CustomerComplaintId != null;
                string label = compensation ? "🔴 Đơn bù" : delta ? "🔴 Tăng suất sau chốt" : "🔴 Bổ sung sau chốt";
                // SX-1 (D-191 b ①): món thiếu công thức chỉ món đó chờ (báo Bếp trưởng + COO), món khác vẫn bổ sung lệnh.
                if (missing.Count != 0)
                {
                    result.ListReason.Add(string.Format(ConstantHelper.Message.AutoPlanDishWaitRecipe, string.Join(", ", missing)) + $" – {label} {orderNo}");
                    await NotifyWaitingRecipeAsync(date, missing, $"SUP:{orderId:N}");
                    mine = [.. mine.Where(m => recipes.ContainsKey(m.DishId))];
                    if (mine.Count == 0)
                    {
                        result.Status = AutoHeld;
                        return result;
                    }
                }

                // DLM-5: phần định lượng riêng của suất bổ sung – chênh lệch sau chốt chỉ áp yêu cầu toàn bộ suất (phần một phần đã nằm ở lệnh trước).
                var special = await SpecialPortions.LoadAsync(db, _rules, date, own, SpecialPortions.OwnerOf(demandOrders), allPortionsOnly: delta);
                var dishUnits = await special.DishUnitsAsync(db, dishIds);
                var newOrders = new List<ProductionOrder>();
                var shiftCodes = new Dictionary<Guid, string?>();
                var warnings = new List<string>();
                using (var tran = await _unitOfWork.OpenTransaction())
                {
                    try
                    {
                        DateTime now = _clock.Now;
                        string firstOrderNo = await _documentNumberService.NextAsync(DocumentKind.ProductionOrder, _clock.Today);
                        int orderIndex = 0;
                        int minutes = _rules.ProductionDefaultMinutesPerBatch;
                        // UI-6.26 (D-107): cùng cách chọn dây chuyền theo nhóm món như Ra lệnh kế hoạch.
                        var dishLines = await ProductionLineRules.ForDishesAsync(db, [.. mine.Select(m => m.DishId).Distinct()]);
                        warnings.AddRange(mine.Select(m => dishLines.GetValueOrDefault(m.DishId)).Where(x => x?.Line == null && x?.Warning != null).Select(x => x!.Warning!).Distinct());
                        var planLines = _unitOfWork.ProductionPlanLineRepository.GetAll().Where(l => l.ProductionPlanId == plan.Id && !l.IsDeleted).ToList();
                        foreach (var byShift in mine.GroupBy(m => m.ShiftId))
                        {
                            var shift = await db.Shift.AsNoTracking().FirstOrDefaultAsync(s => s.Id == byShift.Key) ?? fallback;
                            if (shift == null)
                            {
                                continue;
                            }
                            shiftCodes[shift.Id] = shift.Code;
                            var (dispatchAt, _) = await ProductionRules.ResolveDispatchAsync(db, date, shift, null, _rules, fallback?.Id);
                            DateTime cookEnd = (dispatchAt ?? now.AddMinutes(minutes + _rules.ProductionPackingMinutes)).AddMinutes(-_rules.ProductionPackingMinutes);
                            string firstBatchNo = await _documentNumberService.NextAsync(DocumentKind.ProductionBatch, date, shift.Code);
                            int batchIndex = 0;
                            foreach (var item in byShift.OrderBy(m => dishNames.GetValueOrDefault(m.DishId)))
                            {
                                var (recipe, snapshot) = recipes[item.DishId];
                                var itemLine = dishLines.GetValueOrDefault(item.DishId)?.Line;
                                int itemMinutes = ProductionLineRules.Minutes(itemLine, minutes);
                                var batches = ProductionRules.Schedule(item.Quantity, itemLine?.CapacityMealPerBatch, itemMinutes, cookEnd);
                                if (batches.Min(b => b.Start) < now)
                                {
                                    // Không kịp lịch ngược → ưu tiên bắt đầu ngay.
                                    batches = ProductionRules.Schedule(item.Quantity, itemLine?.CapacityMealPerBatch, itemMinutes, now.AddMinutes(itemMinutes * batches.Count));
                                }
                                string number = ProductionRules.Increment(firstOrderNo, orderIndex++);
                                var po = new ProductionOrder
                                {
                                    Id = Guid.NewGuid(), ProductionOrderNumber = number, ProductionOrderNo = number, ProductionPlanId = plan.Id, DishId = item.DishId, RecipeId = recipe.Id,
                                    ShiftId = shift.Id, ProductionLineId = itemLine?.Id, PlannedQty = item.Quantity, Status = ProductionOrderStatus.Released,
                                    PlannedStartDate = batches.Min(b => b.Start), StartTime = batches.Min(b => b.Start), EndTime = batches.Max(b => b.End),
                                    RecipeSnapshotJson = special.Snapshot(item.DishId, item.ShiftId, item.Quantity, recipe, dishUnits.GetValueOrDefault(item.DishId), snapshot, _rules),
                                    SourceOrderId = order.Id,
                                    Note = $"{label} – đơn {orderNo} – ca {shift.Name ?? shift.Code} – kế hoạch {result.PlanNumber}" + (string.IsNullOrWhiteSpace(reason) ? string.Empty : " – " + reason.Trim()),
                                };
                                _unitOfWork.ProductionOrderRepository.Add(po);
                                newOrders.Add(po);
                                foreach (var b in batches)
                                {
                                    string batchNo = ProductionRules.Increment(firstBatchNo, batchIndex++);
                                    _unitOfWork.ProductionBatchRepository.Add(new ProductionBatch
                                    {
                                        Id = Guid.NewGuid(), BatchNumber = batchNo, BatchNo = batchNo, ProductionOrderId = po.Id, DishId = po.DishId, RecipeId = po.RecipeId,
                                        PlannedQty = b.Quantity, PlannedQuantity = b.Quantity, StartDate = b.Start, EndDate = b.End, Status = ProductionBatchStatus.Planned,
                                    });
                                }
                                var line = planLines.FirstOrDefault(l => l.DishId == item.DishId);
                                if (line == null)
                                {
                                    line = new ProductionPlanLine { Id = Guid.NewGuid(), ProductionPlanId = plan.Id, DishId = item.DishId, ShiftId = shift.Id, Status = ProductionPlanStatus.Released };
                                    _unitOfWork.ProductionPlanLineRepository.Add(line);
                                    planLines.Add(line);
                                }
                                else
                                {
                                    _unitOfWork.ProductionPlanLineRepository.Update(line);
                                }
                                line.PlannedQuantity += item.Quantity;
                                line.PlannedQty = line.PlannedQuantity;
                            }
                        }
                        var customerOrder = _unitOfWork.OrderRepository.GetSingle(o => o.Id == orderId && !o.IsDeleted);
                        if (customerOrder != null && newOrders.Count != 0)
                        {
                            customerOrder.Status = OrderStatus.InProduction;
                            _unitOfWork.OrderRepository.Update(customerOrder);
                        }
                        HashSet<Guid> reserved = [];
                        if (_rules.ProductionReserveOnRelease && newOrders.Count != 0)
                        {
                            var (touched, reserveWarnings) = await ReservationRules.ReserveAsync(db, _uomConversionService, newOrders, date, _clock.Today, _rules,
                                r => _unitOfWork.MaterialReservationRepository.Add(r));
                            reserved = touched;
                            warnings.AddRange(reserveWarnings);
                        }
                        await _unitOfWork.ProductionOrderRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                        await ReservationRules.ReallocateAsync(db, reserved, _clock.Today);
                        _unitOfWork.CommitTransaction();
                    }
                    catch
                    {
                        _unitOfWork.RollbackTransaction();
                        db.ChangeTracker.Clear();
                        throw;
                    }
                }
                warnings.AddRange(await CreateShiftIssueDraftsAsync(result.PlanNumber, [.. newOrders.Select(o => (o.Id, o.ShiftId ?? Guid.Empty, shiftCodes.GetValueOrDefault(o.ShiftId ?? Guid.Empty), o.ProductionOrderNumber))]));
                result.Status = AutoReleased;
                result.ProductionOrderCount = newOrders.Count;
                result.ListWarning.AddRange(warnings);
                await BusinessNotifier.ToMenusAsync(_notifications, db, NotificationCatalog.PlanReady, ["#/prod-plan", "#/prod-batch", "#/log-route"],
                    new
                    {
                        title = $"{label} {orderNo}: {newOrders.Count} lệnh SX bổ sung – nấu ưu tiên",
                        lines = newOrders.Select(o => $"{o.ProductionOrderNumber} · {dishNames.GetValueOrDefault(o.DishId)} · {ProductionRules.Num(o.PlannedQty)} phần · bắt đầu {o.StartTime?.ToString("HH:mm", CultureInfo.InvariantCulture)}").Concat(warnings.Take(3)).ToList(),
                    },
                    delta ? $"{NotificationCatalog.PlanReady}:BO_SUNG:{orderNo}:{_clock.Now:yyyyMMddHHmmss}" : $"{NotificationCatalog.PlanReady}:BO_SUNG:{orderNo}");
                return result;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[ProductionPlanService] SupplementForOrderAsync {Order}", orderId);
                result.Status = AutoHeld;
                result.ListReason.Add(ConstantHelper.Message.AutoPlanError);
                return result;
            }
        }
    }
}
