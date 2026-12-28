using System.Globalization;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Messaging;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-2.3 / 2.4b (D-161 e, D-162 g, D-164 e): màn "Bếp hôm nay" (prod-kitchen-today) của tổ bếp – mỗi mẻ một dòng, nút theo bước:
    /// ① Nhận hàng cho mẻ (điểm cân D, chỉ khi bật Prep:KitchenReceiveWeigh) → ② Bắt đầu nấu (Start – chưa xuất đủ hỏi lý do, D-163 c)
    /// → ③ Kết thúc mẻ (Complete + RecordYield + khai dư) → ④ Nhân viên kho bảo quản cân và nhận dư (màn Kho bảo quản hôm nay).
    /// Lưu số cân / bản khai: xem <see cref="KitchenReceiveTags"/>, <see cref="KitchenLeftoverLog"/> (GAP-SCB-11 PROPOSED).
    /// </summary>
    public partial class ProductionBatchService
    {
        private static readonly string[] KitchenFinished = [ProductionBatchStatus.QcPending, ProductionBatchStatus.Passed, ProductionBatchStatus.Failed, ProductionBatchStatus.Packed];

        public async Task<IResult<KitchenTodayModel>> GetKitchenToday(ProductionBoardRequest request)
        {
            try
            {
                var shift = request.ShiftId is { } s && s != Guid.Empty ? s : (Guid?)null;
                // Cả ngày để có danh sách ca + số mẻ mỗi ca; tiến độ từng bước chỉ tính cho ca đang xem (mỗi mẻ đọc bảng nguyên liệu).
                var full = await GetBoard(new ProductionBoardRequest { ProductionDate = request.ProductionDate, Status = request.Status, LineCode = request.LineCode });
                if (full.ResponseCode != 200 || full.Data == null)
                {
                    return Result<KitchenTodayModel>.Fail(full.ResponseMessage);
                }
                var board = full.Data;
                if (shift != null)
                {
                    board.ListBatch = [.. board.ListBatch.Where(b => b.ShiftId == shift)];
                }
                var model = new KitchenTodayModel
                {
                    Board = board, ReceiveWeigh = _rules.Prep.KitchenReceiveWeigh, ReceiveTolerancePercent = _rules.Prep.KitchenReceiveTolerancePercent,
                };
                var db = _unitOfWork.DbContext;
                var ids = board.ListBatch.Where(b => b.Status != ProductionBatchStatus.Cancelled).Select(b => b.Id).ToList();
                var declared = await KitchenLeftoverLog.DeclaredAsync(db, ids);
                var done = await KitchenLeftoverLog.DoneAsync(db, ids);
                var entities = await db.ProductionBatch.AsNoTracking().Where(b => ids.Contains(b.Id)).ToDictionaryAsync(b => b.Id);
                var startedShort = (await db.AuditChange.AsNoTracking().Where(a => a.EntityName == "ProductionBatche" && a.Action == "StartNotIssued" && a.IdChange != null && ids.Contains(a.IdChange.Value))
                    .Select(a => a.IdChange!.Value).ToListAsync()).ToHashSet();
                HashSet<Guid> frozenIds = [], checkedIds = [];
                foreach (var id in ids)
                {
                    var step = new KitchenTodayStepModel { ProductionBatchId = id, StartedShort = startedShort.Contains(id) };
                    var mat = await MaterialBoardAsync(id);
                    if (mat != null)
                    {
                        step.LinesTotal = mat.CountTotal;
                        step.LinesIssued = mat.CountReceived;
                    }
                    if (entities.TryGetValue(id, out var batch))
                    {
                        var lines = await IssuedLinesAsync(batch);
                        step.IssueLines = lines.Count;
                        step.LinesReceived = lines.Count(l => KitchenReceiveTags.Received(l) != null);
                        step.LinesDeviation = lines.Count(l => IsDeviation(l.Quantity, KitchenReceiveTags.Received(l)));
                        // XNK-1.3 (D-218 g): bếp nhận cả ca – phần rã đông (hàng đông lạnh) còn làm theo mẻ ở bước Nấu.
                        var unknown = lines.Select(l => l.IngredientId).Distinct().Where(i => !checkedIds.Contains(i)).ToList();
                        if (unknown.Count != 0)
                        {
                            foreach (var ing in await db.Ingredient.AsNoTracking().Where(i => unknown.Contains(i.Id)).Select(i => new { i.Id, i.StorageType }).ToListAsync())
                            {
                                if (KitchenReceiveTags.IsFrozen(ing.StorageType)) frozenIds.Add(ing.Id);
                            }
                            checkedIds.UnionWith(unknown);
                        }
                        var frozen = lines.Where(l => frozenIds.Contains(l.IngredientId)).ToList();
                        step.FrozenLines = frozen.Count;
                        step.FrozenThawed = frozen.Count(l => KitchenReceiveTags.Thawed(l) != null);
                    }
                    if (done.Contains(id))
                    {
                        step.Leftover = "DONE";
                        step.LeftoverText = "Kho bảo quản đã nhận dư / không có dư";
                    }
                    else if (declared.TryGetValue(id, out var d))
                    {
                        step.Leftover = "DECLARED";
                        step.LeftoverText = $"Đã giao dư {d.Lines.Count} mặt hàng lúc {d.At:HH:mm} – chờ kho bảo quản cân";
                    }
                    model.ListStep.Add(step);
                }
                model.ListWaitRecipe = await WaitRecipeDishesAsync(board.ProductionDate, shift);
                // XK-1 (D-195 e): yêu cầu xin xuất thêm của tôi trong 24 giờ.
                if (_currentActor.Actor?.UserId is { } me)
                {
                    DateTime since = _clock.Now.AddHours(-24);
                    model.ListMyExtra = await IssueExtraRules.ListAsync(db, db.MaterialIssue.AsNoTracking().Where(i => i.CreatedBy == me && i.IssueDate >= since && i.IssueKind == MaterialIssueKind.Extra), 30);
                }
                return Result<KitchenTodayModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetKitchenToday: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// SX-1.2 (D-191 b): món trong kế hoạch ngày (chưa hủy) chưa có lệnh SX nào vì chưa có công thức khóa – hiện ở tab Nấu "Món chờ công thức".
        /// </summary>
        private async Task<List<KitchenWaitDishModel>> WaitRecipeDishesAsync(DateTime date, Guid? shift)
        {
            var db = _unitOfWork.DbContext;
            DateTime day = date.Date, next = day.AddDays(1);
            var planIds = await db.ProductionPlan.AsNoTracking()
                .Where(p => !p.IsDeleted && p.ProductionDate >= day && p.ProductionDate < next)
                .Select(p => p.Id).ToListAsync();
            if (planIds.Count == 0)
            {
                return [];
            }
            var lines = await db.ProductionPlanLine.AsNoTracking()
                .Where(l => planIds.Contains(l.ProductionPlanId) && !l.IsDeleted && l.PlannedQuantity > 0)
                .Select(l => new { l.DishId, l.ShiftId, l.PlannedQuantity }).ToListAsync();
            var ordered = (await db.ProductionOrder.AsNoTracking()
                .Where(o => planIds.Contains(o.ProductionPlanId) && !o.IsDeleted && o.Status != ProductionOrderStatus.Cancelled)
                .Select(o => o.DishId).Distinct().ToListAsync()).ToHashSet();
            var result = new List<KitchenWaitDishModel>();
            foreach (var g in lines.Where(l => !ordered.Contains(l.DishId) && (shift == null || l.ShiftId == null || l.ShiftId == shift)).GroupBy(l => l.DishId))
            {
                var (recipe, _, snapshot) = await ProductionRules.SelectRecipeAsync(db, g.Key, day, _rules.DishPortion.Enabled);
                if (recipe != null && snapshot.Count > 0)
                {
                    continue;
                }
                var shifts = g.Select(l => l.ShiftId).Distinct().ToList();
                result.Add(new KitchenWaitDishModel { DishId = g.Key, ShiftId = shifts.Count == 1 ? shifts[0] : null, Meals = g.Sum(l => l.PlannedQuantity) });
            }
            if (result.Count != 0)
            {
                var ids = result.Select(r => r.DishId).ToList();
                var names = await db.Dish.AsNoTracking().Where(d => ids.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
                result.ForEach(r => r.DishName = names.GetValueOrDefault(r.DishId));
            }
            return result;
        }

        /// <summary>Bước ① – dòng phiếu xuất đã ghi sổ của mẻ (số bếp cân lần trước nếu có) + hàng kho bảo quản đã cấp.</summary>
        public async Task<IResult<KitchenReceiveModel>> GetKitchenReceive(Guid id)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var batch = await db.ProductionBatch.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id && !b.IsDeleted);
                if (batch == null)
                {
                    return Result<KitchenReceiveModel>.Fail(ConstantHelper.Message.BatchNotFound);
                }
                var model = new KitchenReceiveModel
                {
                    ProductionBatchId = batch.Id, BatchNumber = Number(batch), LeftoverEnabled = _rules.Leftover.Enabled, PlannedPortions = batch.PlannedQuantity ?? batch.PlannedQty ?? 0m,
                    DishName = await db.Dish.AsNoTracking().Where(d => d.Id == batch.DishId).Select(d => d.Name).FirstOrDefaultAsync(),
                    TolerancePercent = _rules.Prep.KitchenReceiveTolerancePercent,
                };
                var issues = await ProductionRules.IssuesOf(db, batch).Where(i => i.Status == MaterialIssueStatus.Issued).ToListAsync();
                model.ListIssueNumber = [.. issues.Select(i => i.IssueNumber ?? i.IssueNo ?? string.Empty).Where(x => x.Length > 0)];
                // KBEP-1: phiếu xuất ca của lệnh – bếp nhận một lần cho mọi mẻ của lệnh; phần của mẻ = số × tỷ lệ suất (trần trả dư).
                var shares = await ProductionRules.IssueSharesAsync(db, batch, issues);
                if (shares.Values.Any(v => v < 1m))
                {
                    int batchCount = await db.ProductionBatch.AsNoTracking().CountAsync(b => b.ProductionOrderId == batch.ProductionOrderId && !b.IsDeleted && b.Status != ProductionBatchStatus.Cancelled);
                    string? orderNo = await db.ProductionOrder.AsNoTracking().Where(o => o.Id == batch.ProductionOrderId).Select(o => o.ProductionOrderNumber ?? o.ProductionOrderNo).FirstOrDefaultAsync();
                    model.SharedNote = string.Format(ConstantHelper.Message.KitchenReceiveShared, orderNo, batchCount);
                }
                var countUnits = await ProductionRules.CountUnitIdsAsync(db);
                var lines = await IssuedLinesAsync(batch);
                var ingIds = lines.Select(l => l.IngredientId).Distinct().ToList();
                var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => new { i.Name, i.StorageType });
                var lotIds = lines.Select(l => l.MaterialLotId ?? l.LotId).Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
                var lots = await db.MaterialLot.AsNoTracking().Where(l => lotIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.LotNumber ?? l.LotNo);
                var unitIds = lines.Select(l => l.UnitId != Guid.Empty ? l.UnitId : l.UomId).Distinct().ToList();
                var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
                var whIds = issues.Select(i => i.WarehouseId).Distinct().ToList();
                var whs = await db.Warehouse.AsNoTracking().Where(w => whIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.Name ?? w.Code);
                var issueWh = issues.ToDictionary(i => i.Id, i => i.WarehouseId);
                foreach (var l in lines)
                {
                    var ing = ings.GetValueOrDefault(l.IngredientId);
                    Guid? lot = l.MaterialLotId ?? l.LotId;
                    model.ListLine.Add(new KitchenReceiveLineModel
                    {
                        MaterialIssueLineId = l.Id, IngredientId = l.IngredientId, IngredientName = ing?.Name, StorageType = ing?.StorageType,
                        Frozen = KitchenReceiveTags.IsFrozen(ing?.StorageType), LotNumber = lot != null ? lots.GetValueOrDefault(lot.Value) : null,
                        WarehouseName = issueWh.TryGetValue(l.MaterialIssueId, out var wh) ? whs.GetValueOrDefault(wh) : null,
                        IssuedQuantity = l.Quantity, UnitName = units.GetValueOrDefault(l.UnitId != Guid.Empty ? l.UnitId : l.UomId),
                        IsCountUnit = countUnits.Contains(l.UnitId != Guid.Empty ? l.UnitId : l.UomId),
                        BatchQuantity = BatchPart(l.Quantity, shares.GetValueOrDefault(l.MaterialIssueId, 1m), countUnits.Contains(l.UnitId != Guid.Empty ? l.UnitId : l.UomId)),
                        ReceivedQuantity = KitchenReceiveTags.Received(l), ThawedQuantity = KitchenReceiveTags.Thawed(l),
                    });
                }
                model.ListLine = [.. model.ListLine.OrderBy(x => x.Frozen).ThenBy(x => x.IngredientName)];
                model.ListSupply = await (from t in db.InventoryTransaction.AsNoTracking()
                                          join i in db.Ingredient.AsNoTracking() on t.IngredientId equals i.Id
                                          join m in db.MaterialLot.AsNoTracking() on t.MaterialLotId equals m.Id into mj
                                          from m in mj.DefaultIfEmpty()
                                          join u in db.UnitMeasure.AsNoTracking() on t.UnitId equals u.Id into uj
                                          from u in uj.DefaultIfEmpty()
                                          where !t.IsDeleted && t.ReferenceType == InventoryReferenceType.KitchenSupply && t.ReferenceId == batch.Id
                                          select new KitchenReceiveSupplyModel
                                          {
                                              IngredientName = i.Name, LotNumber = m != null ? m.LotNumber ?? m.LotNo : null, Quantity = t.QuantityOut,
                                              UnitName = u != null ? u.Name : null, ExpiryDate = m != null ? m.ExpiryDate : null,
                                          }).ToListAsync();
                return Result<KitchenReceiveModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetKitchenReceive: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// Bước ① ghi số bếp cân (điểm D): mỗi dòng phiếu xuất đã ghi sổ của mẻ – kg nhận (+ sau rã đông hàng đông lạnh). Không đổi tồn kho (số Kho xuất giữ nguyên);
        /// lệch quá <c>Prep:KitchenReceiveTolerancePercent</c> → cảnh báo + báo nhóm <c>Prep:KitchenReceiveAlertGroups</c>. Hao hụt rã đông lên Hao hụt &amp; NCC (khâu Rã đông).
        /// </summary>
        public async Task<IResult<KitchenReceiveResultModel>> KitchenReceive(KitchenReceiveRequest request)
        {
            if (!_rules.Prep.KitchenReceiveWeigh)
            {
                return Result<KitchenReceiveResultModel>.Fail(ConstantHelper.Message.KitchenReceiveOff);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                currentActor.RequireActor();
                var db = _unitOfWork.DbContext;
                var batch = await db.ProductionBatch.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.ProductionBatchId && !b.IsDeleted);
                if (batch == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<KitchenReceiveResultModel>.Fail(ConstantHelper.Message.BatchNotFound);
                }
                var input = (request.ListLine ?? []).GroupBy(l => l.MaterialIssueLineId).Select(g => g.Last()).ToList();
                if (input.Count == 0)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<KitchenReceiveResultModel>.Fail(ConstantHelper.Message.KitchenStoreNoLines);
                }
                var allowed = (await IssuedLinesAsync(batch)).Select(l => l.Id).ToHashSet();
                if (input.Any(l => !allowed.Contains(l.MaterialIssueLineId)))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<KitchenReceiveResultModel>.Fail(ConstantHelper.Message.KitchenReceiveLineInvalid);
                }
                if (input.Any(l => l.ReceivedQuantity <= 0))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<KitchenReceiveResultModel>.Fail(ConstantHelper.Message.KitchenStoreQtyInvalid);
                }
                if (input.Any(l => l.ThawedQuantity is { } t && (t <= 0 || t > l.ReceivedQuantity)))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<KitchenReceiveResultModel>.Fail(ConstantHelper.Message.KitchenReceiveThawInvalid);
                }
                var ids = input.Select(l => l.MaterialIssueLineId).ToList();
                var rows = await db.MaterialIssueLine.Where(l => ids.Contains(l.Id)).ToListAsync();
                var ingIds = rows.Select(r => r.IngredientId).Distinct().ToList();
                var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => new { i.Name, i.StorageType });
                var unitIds = rows.Select(r => r.UnitId).Distinct().ToList();
                var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
                var result = new KitchenReceiveResultModel { Lines = rows.Count };
                var vi = CultureInfo.GetCultureInfo("vi-VN");
                foreach (var row in rows)
                {
                    var x = input.First(l => l.MaterialIssueLineId == row.Id);
                    var ing = ings.GetValueOrDefault(row.IngredientId);
                    decimal? thawed = KitchenReceiveTags.IsFrozen(ing?.StorageType) ? x.ThawedQuantity : null;
                    KitchenReceiveTags.Write(row, x.ReceivedQuantity, thawed);
                    if (IsDeviation(row.Quantity, x.ReceivedQuantity))
                    {
                        result.Deviations++;
                        decimal pct = (x.ReceivedQuantity - row.Quantity) / row.Quantity * 100m;
                        result.ListWarning.Add(string.Format(ConstantHelper.Message.KitchenReceiveDeviation, ing?.Name, x.ReceivedQuantity.ToString("#,0.##", vi),
                            row.Quantity.ToString("#,0.##", vi), units.GetValueOrDefault(row.UnitId), (pct > 0 ? "+" : "") + pct.ToString("0.#", vi)));
                    }
                }
                await db.SaveChangesAsync();
                _unitOfWork.CommitTransaction();
                if (result.ListWarning.Count != 0)
                {
                    var users = await RecipientResolver.UsersInGroupsAsync(db, _rules.Prep.KitchenReceiveAlertGroups ?? []);
                    if (users.Count != 0)
                    {
                        await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
                        {
                            Template = NotificationCatalog.ManualText, UserIds = users, BotCode = MessagingCode.BotVanHanh,
                            Data = new { text = $"⚖️ Bếp cân lệch khi nhận hàng cho mẻ {Number(batch)}:\n- " + string.Join("\n- ", result.ListWarning) },
                            IdempotencyKey = $"KRECV:{batch.Id:N}:{_clock.Now:yyyyMMddHHmm}", CorrelationId = $"krecv:{batch.Id:N}",
                        });
                    }
                }
                return Result<KitchenReceiveResultModel>.Success(result, string.Format(ConstantHelper.Message.KitchenReceiveDone, Number(batch), rows.Count));
            }
            catch (Exception ex)
            {
                _unitOfWork.RollbackTransaction();
                Log.Error(string.Concat("[", GetType().Name, "]", " KitchenReceive: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// Bước ③ (sau Kết thúc mẻ): bếp khai hàng dư – trống = không có dư (đóng việc Nhận dư ngay, như KitchenStore/MarkNoLeftover);
        /// có dòng → nhật ký bản khai + báo Nhân viên kho bảo quản (nhóm KitchenStore:AlertGroups); hàng chỉ vào tồn khi kho bảo quản cân và nhận (D-164 e).
        /// </summary>
        public async Task<IResult<string>> DeclareLeftover(KitchenLeftoverDeclareRequest request)
        {
            try
            {
                Guid userId = currentActor.RequireActor().UserId;
                var db = _unitOfWork.DbContext;
                var batch = await db.ProductionBatch.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.ProductionBatchId && !b.IsDeleted);
                if (batch == null)
                {
                    return Result<string>.Fail(ConstantHelper.Message.BatchNotFound);
                }
                if (batch.Status == null || !KitchenFinished.Contains(batch.Status))
                {
                    return Result<string>.Fail(string.Format(ConstantHelper.Message.KitchenLeftoverNotFinished, Number(batch)));
                }
                if ((await KitchenLeftoverLog.DoneAsync(db, [batch.Id])).Count != 0)
                {
                    return Result<string>.Fail(string.Format(ConstantHelper.Message.KitchenLeftoverAlreadyDone, Number(batch)));
                }
                var lines = (request.ListLine ?? []).Where(l => l.Quantity != 0).ToList();
                if (lines.Any(l => l.Quantity < 0 || (l.Kind != KitchenStoreService.KindReturn && l.Kind != KitchenStoreService.KindCooked)))
                {
                    return Result<string>.Fail(ConstantHelper.Message.KitchenStoreQtyInvalid);
                }
                // UF2-Y (KSTORE2-E17-1): chưa bật nhận thành phẩm dư (BusinessRules:Leftover:Enabled) → không nhận khai thành phẩm dư (kho bảo quản không có chỗ nhận, số dư mất).
                if (!_rules.Leftover.Enabled && lines.Any(l => l.Kind == KitchenStoreService.KindCooked))
                {
                    return Result<string>.Fail(ConstantHelper.Message.KitchenStoreLeftoverOff);
                }
                var ingIds = lines.Select(l => l.IngredientId).Distinct().ToList();
                if (await db.Ingredient.AsNoTracking().CountAsync(i => ingIds.Contains(i.Id)) != ingIds.Count)
                {
                    return Result<string>.Fail(ConstantHelper.Message.KitchenStoreNoLines);
                }
                // KBEP-1 (D-194 d ③): nguyên liệu trả dư ≤ phần đã xuất cho mẻ (phiếu xuất ca × tỷ lệ suất); đơn vị đếm được không nhận số lẻ.
                string? leftoverError = await LeftoverErrorAsync(db, batch, lines);
                if (leftoverError != null)
                {
                    return Result<string>.Fail(leftoverError);
                }
                DateTime now = _clock.Now;
                db.AuditChange.Add(new AuditChange
                {
                    Id = Guid.NewGuid(), IdChange = batch.Id, EntityName = KitchenLeftoverLog.Entity,
                    Action = lines.Count == 0 ? KitchenLeftoverLog.ActionNoLeftover : KitchenLeftoverLog.ActionDeclared,
                    Changes = lines.Count == 0 ? $"- Bếp ghi: mẻ {Number(batch)} không có hàng dư" : KitchenLeftoverLog.Serialize(lines),
                    CreatedDate = now, CreatedBy = userId, IsDeleted = false,
                });
                await db.SaveChangesAsync();
                if (lines.Count == 0)
                {
                    return Result<string>.Success(batch.Id.ToString(), string.Format(ConstantHelper.Message.KitchenLeftoverNone, Number(batch)));
                }
                var users = await RecipientResolver.UsersInGroupsAsync(db, _rules.KitchenStore.AlertGroups ?? []);
                if (users.Count != 0)
                {
                    await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
                    {
                        Template = NotificationCatalog.ManualText, UserIds = users, BotCode = MessagingCode.BotVanHanh,
                        Data = new { text = $"📦 Bếp giao dư mẻ {Number(batch)}: {lines.Count} mặt hàng – cân và nhận ở Việc kho hôm nay › Nhận dư & hạn giữ." },
                        IdempotencyKey = $"KLEFT:{batch.Id:N}:{now:yyyyMMddHHmm}", CorrelationId = $"kleft:{batch.Id:N}",
                    });
                }
                return Result<string>.Success(batch.Id.ToString(), string.Format(ConstantHelper.Message.KitchenLeftoverDeclared, Number(batch), lines.Count));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DeclareLeftover: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>KBEP-1: phần của mẻ trong một dòng phiếu (đơn vị đếm làm tròn số nguyên).</summary>
        private static decimal BatchPart(decimal quantity, decimal share, bool countUnit)
            => countUnit && share < 1m ? Math.Round(quantity * share, 0, MidpointRounding.AwayFromZero) : ProductionRules.Round4(quantity * share);

        private async Task<string?> LeftoverErrorAsync(DatabaseContext db, ProductionBatch batch, List<KitchenLeftoverDeclareLine> lines)
        {
            if (lines.Count == 0)
            {
                return null;
            }
            var issues = await ProductionRules.IssuesOf(db, batch).Where(i => i.Status == MaterialIssueStatus.Issued).ToListAsync();
            var shares = await ProductionRules.IssueSharesAsync(db, batch, issues);
            var issued = await IssuedLinesAsync(batch);
            var countUnits = await ProductionRules.CountUnitIdsAsync(db);
            var ingIds = lines.Select(l => l.IngredientId).Distinct().ToList();
            var names = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name);
            var unitIds = issued.Select(l => l.UnitId).Distinct().ToList();
            var unitNames = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            foreach (var g in lines.Where(l => l.Kind == KitchenStoreService.KindReturn).GroupBy(l => l.IngredientId))
            {
                var mine = issued.Where(l => l.IngredientId == g.Key).ToList();
                if (mine.Count == 0)
                {
                    continue;
                }
                Guid unit = mine[0].UnitId;
                bool count = countUnits.Contains(unit);
                decimal qty = g.Sum(l => l.Quantity);
                if (ProductionRules.FractionalCountError(qty, count, names.GetValueOrDefault(g.Key), unitNames.GetValueOrDefault(unit)) is { } fraction)
                {
                    return fraction;
                }
                decimal part = mine.Sum(l => BatchPart(l.Quantity, shares.GetValueOrDefault(l.MaterialIssueId, 1m), count));
                if (qty > part)
                {
                    return string.Format(ConstantHelper.Message.KitchenLeftoverOverIssued, names.GetValueOrDefault(g.Key), qty.ToString("#,0.####", vi), unitNames.GetValueOrDefault(unit), part.ToString("#,0.####", vi));
                }
            }
            return null;
        }

        private async Task<List<MaterialIssueLine>> IssuedLinesAsync(ProductionBatch batch)
        {
            var db = _unitOfWork.DbContext;
            var issueIds = await ProductionRules.IssuesOf(db, batch).Where(i => i.Status == MaterialIssueStatus.Issued).Select(i => i.Id).ToListAsync();
            return await db.MaterialIssueLine.AsNoTracking().Where(l => issueIds.Contains(l.MaterialIssueId) && !l.IsDeleted && l.Quantity > 0).ToListAsync();
        }

        /// <summary>XNK-1.3 (D-218 i): người thao tác hiện tại cho MaterialIssueService (ghi người bếp nhận / người xử lý lệch – không gõ tay tên người).</summary>
        public Guid RequireActorUserId() => _currentActor.RequireActor().UserId;

        private bool IsDeviation(decimal issued, decimal? received)
            => received is { } r && issued > 0 && Math.Abs(r - issued) / issued * 100m > Math.Max(0m, _rules.Prep.KitchenReceiveTolerancePercent);
    }
}
