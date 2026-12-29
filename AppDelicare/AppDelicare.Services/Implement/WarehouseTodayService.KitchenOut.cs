using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHO-5.2 (D-188 c, h, k, l): API đọc cho màn "Việc kho hôm nay" một màn tab theo bước đi của hàng – ghép từ dữ liệu sẵn có, không bảng / cột mới.
    /// <list type="bullet">
    /// <item><see cref="GetSetup"/>: cờ màn (Prep:Mode, có kho bảo quản trong phạm vi, KitchenStore / Leftover, Hoàn tác) + số dòng bếp nhận lệch hôm nay.</item>
    /// <item><see cref="GetKitchenOut"/>: tab "Xuất cho bếp" – mẻ của ngày theo ca × nguyên liệu: ① kho bảo quản đã cấp (bút toán KitchenSupply của mẻ) ·
    /// ② dòng phiếu Kho của lệnh (Nháp / đã ghi sổ, lô, đã quét) · bếp nhận (<c>MaterialIssueLine.ReceivedQuantity</c>, lệch theo Prep:KitchenReceiveTolerancePercent).
    /// Phiếu ↔ mẻ nối theo <c>ProductionOrderId</c> (phiếu xuất ca lập theo lệnh × kho). Kèm khóa nhóm ca còn Nháp cho <c>MaterialIssue/PostShift</c>.</item>
    /// <item><see cref="GetDone"/>: tab "Đã xong" – việc kho đã làm trong ngày: phiếu nhận, cân sau, nhập kho sau sơ chế, bút toán kho theo chứng từ (xuất kho,
    /// cấp cho mẻ, nhận dư, chuyển kho, kiểm kê, hủy) – người làm = người tạo bút toán / chứng từ.</item>
    /// </list>
    /// </summary>
    public partial class WarehouseTodayService
    {
        /// <summary>UF2-Y (WH2-E15-2): phiếu xuất đã ghi sổ quá số ngày này trước ngày xem không hiện ở Xuất cho bếp (phiếu ca lập trước tối đa 1–2 ngày).</summary>
        private const int IssueLookbackDays = 3;

        /// <summary>Số trong tiêu đề việc "Đã xong" viết kiểu Việt (1,35).</summary>
        private static readonly System.Globalization.CultureInfo ViNum = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");

        public async Task<IResult<WarehouseTodaySetupModel>> GetSetup()
        {
            try
            {
                var db = unitOfWork.DbContext;
                Guid userId = currentActor.RequireActor().UserId;
                var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
                DateTime now = clock.Now, today = clock.Today;
                var model = new WarehouseTodaySetupModel
                {
                    Date = today, Now = now, PrepMode = _rules.Prep.Mode, KitchenStoreEnabled = _rules.KitchenStore.Enabled, LeftoverEnabled = _rules.Leftover.Enabled,
                    UndoSeconds = _rules.Ui.UndoSeconds, PrepOverdueHours = _rules.Prep.OverdueHours, KitchenReceiveTolerancePercent = _rules.Prep.KitchenReceiveTolerancePercent,
                    HasKitchenStore = await WarehouseScope.Apply(db.Warehouse.AsNoTracking().Where(w => !w.IsDeleted && w.WarehouseType == KitchenStoreType), allowed, w => w.Id).AnyAsync(),
                };
                var received = await WarehouseScope.Apply(
                        from i in db.MaterialIssue.AsNoTracking()
                        join l in db.MaterialIssueLine.AsNoTracking() on i.Id equals l.MaterialIssueId
                        where !i.IsDeleted && !l.IsDeleted && i.Status == MaterialIssueStatus.Issued && l.ReceivedQuantity != null && i.IssueDate >= today.AddDays(-1)
                        select new { i.WarehouseId, l.Id, l.Quantity, l.ReceivedQuantity }, allowed, x => x.WarehouseId)
                    .ToListAsync();
                var resolved = await KitchenDiffResolvedAsync(db, [.. received.Select(x => x.Id)]);
                model.KitchenDeviationCount = received.Count(x => !resolved.Contains(x.Id) && IsKitchenDeviation(x.Quantity, x.ReceivedQuantity));
                return new Result<WarehouseTodaySetupModel> { ResponseCode = 200, Data = model };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSetup: ", ex.ToString()));
                return new Result<WarehouseTodaySetupModel> { ResponseCode = 500, ResponseMessage = ConstantHelper.Message.InternalServer };
            }
        }

        /// <summary>XNK-1.3 (làn B – yêu cầu chéo): dòng bếp nhận lệch kho đã xử lý (Hao hụt / Kho xuất sai) ghi 1 dòng AuditChange
        /// (EntityName "MaterialIssueLine", IdChange = dòng phiếu, Action "KitchenDiffResolved" – MaterialIssueService.DiffEntity / DiffResolvedAction ở nhánh làn B) → không còn đếm là lệch.</summary>
        private const string KitchenDiffEntity = MaterialIssueService.DiffEntity; // XNK-1.8: dùng hằng của làn B sau khi gộp
        private const string KitchenDiffResolvedAction = MaterialIssueService.DiffResolvedAction;

        private static async Task<HashSet<Guid>> KitchenDiffResolvedAsync(AppDelicare.Data.Connection.DatabaseContext db, List<Guid> lineIds)
            => lineIds.Count == 0 ? [] : [.. await db.AuditChange.AsNoTracking()
                .Where(a => !a.IsDeleted && a.EntityName == KitchenDiffEntity && a.Action == KitchenDiffResolvedAction && a.IdChange != null && lineIds.Contains(a.IdChange.Value))
                .Select(a => a.IdChange!.Value).Distinct().ToListAsync()];

        private bool IsKitchenDeviation(decimal issued, decimal? received)
            => received is { } r && issued > 0 && Math.Abs(r - issued) / issued * 100m > Math.Max(0m, _rules.Prep.KitchenReceiveTolerancePercent);

        public async Task<IResult<WarehouseKitchenOutModel>> GetKitchenOut(DateTime? date, string? shiftCode)
        {
            try
            {
                var db = unitOfWork.DbContext;
                Guid userId = currentActor.RequireActor().UserId;
                var perms = await permissionService.GetAsync(userId);
                var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
                DateTime day = (date ?? clock.Today).Date, end = day.AddDays(1);
                var model = new WarehouseKitchenOutModel
                {
                    Date = day, ShiftCode = string.IsNullOrWhiteSpace(shiftCode) ? null : shiftCode.Trim(), KitchenStoreEnabled = _rules.KitchenStore.Enabled,
                    TolerancePercent = _rules.Prep.KitchenReceiveTolerancePercent,
                    CanPost = permissionService.IsAllowed(perms, "scm-issue", PermissionAction.Edit),
                    CanSupply = permissionService.IsAllowed(perms, "scm-kstore", PermissionAction.Edit),
                    HasKitchenStore = await WarehouseScope.Apply(db.Warehouse.AsNoTracking().Where(w => !w.IsDeleted && w.WarehouseType == KitchenStoreType), allowed, w => w.Id).AnyAsync(),
                };

                // Mẻ của ngày, thuộc lệnh có phiếu xuất ở kho trong phạm vi. XNK-1.2: người xem mọi kho thấy cả lệnh chưa có phiếu nào (hàng chưa về) – phần đó vẫn cần cả ca.
                bool allStores = allowed == null;
                var scopedOrders = WarehouseScope.Apply(db.MaterialIssue.AsNoTracking().Where(i => !i.IsDeleted), allowed, i => i.WarehouseId).Select(i => i.ProductionOrderId);
                var batches = await (from b in db.ProductionBatch.AsNoTracking()
                                     join o in db.ProductionOrder.AsNoTracking() on b.ProductionOrderId equals o.Id
                                     join d in db.Dish.AsNoTracking() on b.DishId equals d.Id into dj
                                     from d in dj.DefaultIfEmpty()
                                     join s in db.Shift.AsNoTracking() on o.ShiftId equals s.Id into sj
                                     from s in sj.DefaultIfEmpty()
                                     where !b.IsDeleted && !o.IsDeleted && b.Status != ProductionBatchStatus.Cancelled && b.StartDate >= day && b.StartDate < end
                                           && (allStores || scopedOrders.Contains(o.Id))
                                     select new
                                     {
                                         b.Id, No = b.BatchNumber ?? b.BatchNo, b.ProductionOrderId, OrderNo = o.ProductionOrderNumber ?? o.ProductionOrderNo, o.ProductionPlanId,
                                         DishName = d != null ? d.Name : null, b.Status, At = b.StartTime ?? b.StartDate, Planned = b.PlannedQuantity ?? b.PlannedQty ?? 0m,
                                         ShiftCode = s != null ? s.Code : null, ShiftName = s != null ? s.Name : null, ShiftStart = s != null ? s.StartTime : null,
                                     }).ToListAsync();
                var orderIds = batches.Select(b => b.ProductionOrderId).Distinct().ToList();
                // KHO-FIX-2: kế hoạch phát hành / ghi sổ sớm (> 3 ngày trước ngày nấu) vẫn thấy phiếu – mốc lọc tính từ ngày sớm hơn giữa hôm nay và ngày xem.
                DateTime lookFrom = (day < clock.Today.Date ? day : clock.Today.Date).AddDays(-IssueLookbackDays);
                var lines = orderIds.Count == 0 ? [] : await WarehouseScope.Apply(
                        from i in db.MaterialIssue.AsNoTracking()
                        join l in db.MaterialIssueLine.AsNoTracking() on i.Id equals l.MaterialIssueId
                        where orderIds.Contains(i.ProductionOrderId) && !i.IsDeleted && !l.IsDeleted
                              && (i.Status == MaterialIssueStatus.Draft || i.Status == MaterialIssueStatus.Issued)
                              // UF2-Y (WH2-E15-2): phiếu đã ghi sổ từ lâu (lệnh SX cũ có mẻ dời ngày) không hiện lẫn vào ngày đang xem.
                              && (i.Status == MaterialIssueStatus.Draft || i.IssueDate >= lookFrom)
                        select new
                        {
                            i.WarehouseId, i.ProductionOrderId, i.ProductionPlanId, i.IssueKind, i.ShiftCode, IssueId = i.Id, IssueNo = i.IssueNumber ?? i.IssueNo, i.Status,
                            l.IngredientId, l.Quantity, l.UnitId, LotId = l.MaterialLotId ?? l.LotId, l.LotConfirmed, l.FefoDeviationReason, l.ReceivedQuantity, LineNote = l.Note, IssueNote = i.Note, LineId = l.Id,
                        }, allowed, x => x.WarehouseId).ToListAsync();
                var batchIds = batches.Select(b => b.Id).ToList();
                var diffResolved = await KitchenDiffResolvedAsync(db, [.. lines.Where(l => l.ReceivedQuantity != null).Select(l => l.LineId)]);
                var supplied = batchIds.Count == 0 ? [] : await db.InventoryTransaction.AsNoTracking()
                    .Where(t => !t.IsDeleted && t.ReferenceType == InventoryReferenceType.KitchenSupply && t.ReferenceId != null && batchIds.Contains(t.ReferenceId.Value))
                    .GroupBy(t => new { Batch = t.ReferenceId!.Value, t.IngredientId, t.UnitId })
                    .Select(g => new { g.Key.Batch, g.Key.IngredientId, g.Key.UnitId, Qty = g.Sum(x => x.QuantityOut - x.QuantityIn) }).ToListAsync();
                // XNK-1.2 (D-218 e): "Cần" = công thức × suất theo đúng hàm mẻ đang dùng (ShiftNeedRules → ReservationRules.OrderNeedsAsync), không còn = phiếu + đã cấp.
                var needs = orderIds.Count == 0 ? [] : await issues.XnkOrderNeedsAsync(orderIds);
                var ingIds = lines.Select(l => l.IngredientId).Concat(supplied.Select(s => s.IngredientId)).Concat(needs.Select(n => n.IngredientId)).Distinct().ToList();
                var ings = await db.Ingredient.AsNoTracking().Where(g => ingIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id, g => new { g.Name, g.SourceIngredientId });
                var unitIds = lines.Select(l => l.UnitId).Concat(supplied.Select(s => s.UnitId)).Concat(needs.Select(n => n.UnitId)).Distinct().ToList();
                var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
                var lotIds = lines.Where(l => l.LotId != null).Select(l => l.LotId!.Value).Distinct().ToList();
                var lotNos = await db.MaterialLot.AsNoTracking().Where(m => lotIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.LotNumber ?? m.LotNo);

                // Danh sách ca của ngày (đếm mẻ + dòng Nháp) – trước khi lọc theo ca.
                model.ListShift = [.. batches.GroupBy(b => b.ShiftCode ?? string.Empty)
                    .Select(g => new WarehouseKitchenOutShiftModel
                    {
                        ShiftCode = g.Key.Length == 0 ? null : g.Key, ShiftName = g.First().ShiftName ?? "Ngoài ca", BatchCount = g.Count(),
                        DraftLineCount = lines.Count(l => l.Status == MaterialIssueStatus.Draft && g.Any(b => b.ProductionOrderId == l.ProductionOrderId)),
                        PendingItemCount = lines.Where(l => l.Status == MaterialIssueStatus.Draft && l.IssueKind == MaterialIssueKind.Shift && l.Quantity > 0 && g.Any(b => b.ProductionOrderId == l.ProductionOrderId))
                            .Select(l => (l.WarehouseId, l.IngredientId)).Distinct().Count(),
                    })
                    .OrderBy(s => batches.Where(b => (b.ShiftCode ?? string.Empty) == (s.ShiftCode ?? string.Empty)).Min(b => b.ShiftStart ?? TimeSpan.MaxValue))
                    .ThenBy(s => s.ShiftName)];
                model.ShiftCode ??= model.ListShift.FirstOrDefault(s => s.DraftLineCount > 0)?.ShiftCode ?? model.ListShift.FirstOrDefault()?.ShiftCode;
                var pick = batches.Where(b => (b.ShiftCode ?? string.Empty) == (model.ShiftCode ?? string.Empty)).OrderBy(b => b.At).ThenBy(b => b.No).ToList();

                // KBEP-1 (D-194 gói 1): một lệnh nhiều mẻ – phiếu xuất ca (lập theo lệnh) chia cho từng mẻ theo tỷ lệ suất (ProductionRules.ShiftShare),
                // cùng số Bếp hôm nay thấy; phiếu riêng của mẻ (số mẻ trong Note) giữ cho đúng mẻ đó. Mẻ của món không cần nguyên liệu (công thức không có dòng) không hiện.
                var orderBatches = batches.GroupBy(b => b.ProductionOrderId).ToDictionary(g => g.Key, g => (Total: g.Sum(x => x.Planned), Count: g.Count()));
                var issueNotes = lines.Count == 0 ? [] : await db.MaterialIssue.AsNoTracking().Where(i => orderIds.Contains(i.ProductionOrderId) && !i.IsDeleted && i.IssueKind != MaterialIssueKind.Shift)
                    .Select(i => new { i.Id, i.Note }).ToDictionaryAsync(i => i.Id, i => i.Note ?? string.Empty);
                var countUnits = await ProductionRules.CountUnitIdsAsync(db);
                var snapshots = await db.ProductionOrder.AsNoTracking().Where(o => orderIds.Contains(o.Id)).Select(o => new { o.Id, o.RecipeSnapshotJson }).ToListAsync();
                var noMaterial = snapshots.Where(o => !ProductionRules.ParseSnapshot(o.RecipeSnapshotJson).Any(l => l.Quantity > 0)).Select(o => o.Id).ToHashSet();
                foreach (var b in pick)
                {
                    decimal share = orderBatches.TryGetValue(b.ProductionOrderId, out var ob) ? ProductionRules.ShiftShare(b.Planned, ob.Total, ob.Count) : 1m;
                    var bm = new WarehouseKitchenOutBatchModel
                    {
                        ProductionBatchId = b.Id, BatchNumber = b.No, DishName = b.DishName, Status = b.Status, StartAt = b.At, ShiftCode = b.ShiftCode, ShiftName = b.ShiftName,
                        ProductionOrderId = b.ProductionOrderId, ProductionOrderNumber = b.OrderNo,
                    };
                    string no = b.No ?? b.Id.ToString();
                    var own = lines.Where(l => l.ProductionOrderId == b.ProductionOrderId
                        && (l.IssueKind == MaterialIssueKind.Shift || issueNotes.GetValueOrDefault(l.IssueId, string.Empty).Contains(no))).ToList();
                    var sup = supplied.Where(s => s.Batch == b.Id).ToList();
                    if (own.Count == 0 && sup.Count == 0 && noMaterial.Contains(b.ProductionOrderId))
                    {
                        continue;
                    }
                    decimal Part(decimal qty, string kind, Guid unit)
                        => kind != MaterialIssueKind.Shift || share >= 1m ? qty
                            : countUnits.Contains(unit) ? Math.Round(qty * share, 0, MidpointRounding.AwayFromZero) : ProductionRules.Round4(qty * share);
                    // Phần cần của mẻ = cần của lệnh × tỷ lệ suất mẻ (như phiếu ca chia cho mẻ); không có số cần theo công thức → giữ cách cũ (phiếu + đã cấp).
                    var orderNeeds = needs.Where(n => n.ProductionOrderId == b.ProductionOrderId && !n.UnitMissing && n.NeedQuantity > 0).ToList();
                    decimal? NeedOf(Guid ingredientId)
                    {
                        var rows = orderNeeds.Where(n => n.IngredientId == ingredientId).ToList();
                        return rows.Count == 0 ? null : rows.Sum(n => Part(n.NeedQuantity, MaterialIssueKind.Shift, n.UnitId));
                    }
                    foreach (var g in own.GroupBy(l => l.IngredientId))
                    {
                        var f = g.OrderBy(x => x.Status == MaterialIssueStatus.Draft ? 0 : 1).First();
                        decimal issue = g.Sum(x => Part(x.Quantity, x.IssueKind, x.UnitId));
                        decimal sq = sup.Where(s => s.IngredientId == g.Key).Sum(s => s.Qty);
                        bool resolvedDiff = g.Any(x => diffResolved.Contains(x.LineId));
                        decimal? recv = g.All(x => x.ReceivedQuantity != null) ? g.Sum(x => Part(x.ReceivedQuantity!.Value, x.IssueKind, x.UnitId)) : null;
                        decimal issuedQty = g.Where(x => x.Status == MaterialIssueStatus.Issued).Sum(x => Part(x.Quantity, x.IssueKind, x.UnitId));
                        var lm = new WarehouseKitchenOutLineModel
                        {
                            IngredientId = g.Key, IngredientName = ings.GetValueOrDefault(g.Key)?.Name, UnitName = units.GetValueOrDefault(f.UnitId),
                            IssueQuantity = issue, SuppliedQuantity = sq, NeedQuantity = NeedOf(g.Key) ?? issue + sq,
                            MaterialIssueId = f.IssueId, MaterialIssueNumber = f.IssueNo, IssueStatus = g.Any(x => x.Status == MaterialIssueStatus.Draft) ? MaterialIssueStatus.Draft : MaterialIssueStatus.Issued,
                            LotNumber = string.Join(", ", g.Where(x => x.LotId != null).Select(x => lotNos.GetValueOrDefault(x.LotId!.Value)).Where(x => x != null).Distinct()),
                            LotConfirmed = g.All(x => x.LotId == null || x.LotConfirmed), FefoDeviationReason = g.Select(x => x.FefoDeviationReason).FirstOrDefault(x => x != null),
                            ReceivedQuantity = recv,
                            SharedBatchCount = share < 1m && g.Any(x => x.IssueKind == MaterialIssueKind.Shift) ? ob.Count : 0,
                        };
                        if (recv is { } r && issuedQty > 0)
                        {
                            lm.DeviationPercent = Math.Round((r - issuedQty) / issuedQty * 100m, 1);
                            lm.Deviation = !resolvedDiff && IsKitchenDeviation(issuedQty, r);
                        }
                        bm.ListLine.Add(lm);
                    }
                    // Kho bảo quản cấp mã khác (vd. thành phẩm đã nấu thay mã sơ chế) hoặc cấp đủ cả dòng → dòng chỉ có ①.
                    foreach (var s in sup.Where(s => !bm.ListLine.Any(l => l.IngredientId == s.IngredientId)))
                    {
                        bm.ListLine.Add(new WarehouseKitchenOutLineModel
                        {
                            IngredientId = s.IngredientId, IngredientName = ings.GetValueOrDefault(s.IngredientId)?.Name, UnitName = units.GetValueOrDefault(s.UnitId),
                            SuppliedQuantity = s.Qty, NeedQuantity = NeedOf(s.IngredientId) ?? s.Qty,
                        });
                    }
                    // XNK-1.2: nguyên liệu công thức chưa có phiếu nào (hàng chưa về / chưa giữ chỗ) vẫn hiện với số cần.
                    foreach (var n in orderNeeds.Where(n => !bm.ListLine.Any(l => l.IngredientId == n.IngredientId)).GroupBy(n => n.IngredientId))
                    {
                        bm.ListLine.Add(new WarehouseKitchenOutLineModel
                        {
                            IngredientId = n.Key, IngredientName = ings.GetValueOrDefault(n.Key)?.Name, UnitName = units.GetValueOrDefault(n.First().UnitId), NeedQuantity = NeedOf(n.Key) ?? 0m,
                        });
                    }
                    bm.ListLine = [.. bm.ListLine.OrderBy(l => l.IngredientName)];
                    model.ListBatch.Add(bm);
                }

                // Nhóm phiếu xuất ca còn Nháp của ca đang chọn → nút "Ghi sổ xuất ca" (PostShift theo khóa nhóm kế hoạch × ca).
                var pickOrders = pick.Select(b => b.ProductionOrderId).ToHashSet();
                var drafts = lines.Where(l => l.Status == MaterialIssueStatus.Draft && l.IssueKind == MaterialIssueKind.Shift && pickOrders.Contains(l.ProductionOrderId)).ToList();
                // KHO-FIX-2: cả phiếu ca đã ghi sổ (khóa "Hủy lần xuất này" khi không còn phiếu Nháp).
                var planIds = lines.Where(l => l.IssueKind == MaterialIssueKind.Shift && l.ProductionPlanId != null && pickOrders.Contains(l.ProductionOrderId)).Select(l => l.ProductionPlanId!.Value).Distinct().ToList();
                var planNos = await db.ProductionPlan.AsNoTracking().Where(p => planIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.PlanNumber ?? p.PlanNo);
                model.ListPost = [.. drafts.GroupBy(l => (l.ProductionPlanId, l.ShiftCode))
                    .Select(g =>
                    {
                        string? plan = g.Key.ProductionPlanId is { } pid ? planNos.GetValueOrDefault(pid) : null;
                        return new WarehouseKitchenOutPostModel
                        {
                            Tag = ProductionPlanService.ShiftIssueTag(plan, g.Key.ShiftCode), PlanNumber = plan, DraftCount = g.Select(x => x.IssueId).Distinct().Count(),
                            DraftLineCount = g.Count(), UnconfirmedLineCount = g.Count(x => x.LotId != null && !x.LotConfirmed),
                        };
                    }).Where(p => p.Tag != null)];
                await FillShiftItemsAsync(db, model, [.. pick.Select(b => (b.Id, b.ProductionOrderId, b.ProductionPlanId))],
                    [.. lines.Select(l => new KitchenOutLineRow(l.WarehouseId, l.ProductionOrderId, l.ProductionPlanId, l.IssueKind, l.ShiftCode, l.IssueId, l.IssueNo, l.Status,
                        l.IngredientId, l.Quantity, l.UnitId, l.LotId, l.LotConfirmed, l.LineNote, l.IssueNote))],
                    [.. supplied.Select(x => (x.Batch, x.IngredientId, x.UnitId, x.Qty))], needs, planNos,
                    id => ings.GetValueOrDefault(id)?.Name, id => units.GetValueOrDefault(id), id => lotNos.GetValueOrDefault(id));
                // XK-1 (D-195 e): bếp xin xuất thêm còn chờ kho + phiếu Bổ sung / Khác lập trong ngày (phạm vi kho).
                var scopedIssues = WarehouseScope.Apply(db.MaterialIssue.AsNoTracking(), allowed, i => i.WarehouseId);
                // Khối "Bếp xin xuất thêm" chỉ lấy phiếu Nháp do bếp xin (Ghi chú có "Bếp xin xuất thêm"); phiếu Bổ sung kho tự lập (kể cả Nháp) vào "Phiếu xuất bổ sung / khác hôm nay".
                model.ListExtraRequest = [.. (await IssueExtraRules.ListAsync(db, scopedIssues.Where(i => i.Status == MaterialIssueStatus.Draft && i.IssueKind == MaterialIssueKind.Extra))).Where(r => r.IsKitchenRequest)];
                model.ListExtraToday = [.. (await IssueExtraRules.ListAsync(db, scopedIssues.Where(i => i.IssueDate >= day && i.IssueDate < end))).Where(r => !(r.Status == MaterialIssueStatus.Draft && r.IsKitchenRequest))];
                return new Result<WarehouseKitchenOutModel> { ResponseCode = 200, Data = model };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetKitchenOut: ", ex.ToString()));
                return new Result<WarehouseKitchenOutModel> { ResponseCode = 500, ResponseMessage = ConstantHelper.Message.InternalServer };
            }
        }

        public async Task<IResults<WarehouseDoneModel>> GetDone(DateTime? date)
        {
            try
            {
                var db = unitOfWork.DbContext;
                Guid userId = currentActor.RequireActor().UserId;
                var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
                DateTime day = (date ?? clock.Today).Date, end = day.AddDays(1);
                var whs = await WarehouseScope.Apply(db.Warehouse.AsNoTracking().Where(w => !w.IsDeleted), allowed, w => w.Id)
                    .ToDictionaryAsync(w => w.Id, w => new { w.Name, Kitchen = w.WarehouseType == KitchenStoreType });
                var whIds = whs.Keys.ToList();
                var list = new List<(WarehouseDoneModel Row, Guid? By)>();
                void Add(DateTime at, string kind, string title, Guid? wh, Guid? by, string? link)
                {
                    var w = wh is { } id ? whs.GetValueOrDefault(id) : null;
                    list.Add((new WarehouseDoneModel { At = at, Kind = kind, Title = title, WarehouseName = w?.Name, KitchenStore = w?.Kitchen == true, Link = link }, by));
                }

                // 1) Phiếu nhận hàng lập trong ngày.
                var receipts = await (from r in db.GoodsReceipt.AsNoTracking()
                                      join s in db.Supplier.AsNoTracking() on r.SupplierId equals s.Id into sj
                                      from s in sj.DefaultIfEmpty()
                                      where !r.IsDeleted && r.Status != GoodsReceiptStatus.Cancelled && r.CreatedDate >= day && r.CreatedDate < end && whIds.Contains(r.WarehouseId)
                                      select new { r.Id, No = r.ReceiptNumber ?? r.ReceiptNo, r.WarehouseId, r.CreatedDate, r.CreatedBy, Supplier = s != null ? s.Name : null }).ToListAsync();
                var rIds = receipts.Select(r => r.Id).ToList();
                var rItems = (await (from l in db.GoodsReceiptLine.AsNoTracking()
                                     join g in db.Ingredient.AsNoTracking() on l.IngredientId equals g.Id
                                     where rIds.Contains(l.GoodsReceiptId) && !l.IsDeleted
                                     select new { l.GoodsReceiptId, g.Name }).ToListAsync())
                    .GroupBy(x => x.GoodsReceiptId).ToDictionary(g => g.Key, g => g.Select(x => x.Name).Distinct().ToList());
                foreach (var r in receipts)
                {
                    var items = rItems.GetValueOrDefault(r.Id) ?? [];
                    string what = items.Count == 0 ? string.Empty : string.Join(", ", items.Take(3)) + (items.Count > 3 ? $" +{items.Count - 3}" : string.Empty);
                    Add(r.CreatedDate, "RECEIVE", $"Nhận hàng {r.No}{(r.Supplier != null ? " – " + r.Supplier : string.Empty)}{(what.Length > 0 ? ": " + what : string.Empty)}", r.WarehouseId, r.CreatedBy, "#/scm-gr-detail?id=" + r.Id);
                }

                // 2) Sơ chế: cân sau (phiếu còn Nháp đã có số cân) + nhập kho sau sơ chế.
                var preps = await (from p in db.PrepOrder.AsNoTracking()
                                   join g in db.Ingredient.AsNoTracking() on (p.PreppedIngredientId ?? p.IngredientId) equals g.Id into gj
                                   from g in gj.DefaultIfEmpty()
                                   where !p.IsDeleted && p.OutputQuantity != null && p.WarehouseId != null && whIds.Contains(p.WarehouseId.Value)
                                         && ((p.PostedAt >= day && p.PostedAt < end) || (p.PostedAt == null && p.ModifiedDate >= day && p.ModifiedDate < end))
                                   select new { p.PrepOrderNumber, p.WarehouseId, p.OutputQuantity, p.WastePercent, p.PostedAt, p.PostedBy, p.ModifiedDate, p.ModifiedBy, Name = g != null ? g.Name : null }).ToListAsync();
                foreach (var p in preps)
                {
                    if (p.PostedAt is { } pa)
                    {
                        Add(pa, "POST", string.Create(ViNum, $"Nhập kho {p.Name} {p.OutputQuantity:0.###} – {p.PrepOrderNumber}"), p.WarehouseId, p.PostedBy, "#/scm-today?tab=post");
                    }
                    else if (p.ModifiedDate is { } md)
                    {
                        Add(md, "WEIGH", string.Create(ViNum, $"Cân sau {p.PrepOrderNumber} {p.Name} {p.OutputQuantity:0.###}{(p.WastePercent is { } wp ? string.Create(ViNum, $" (hao hụt {wp:0.#} %)") : string.Empty)}"), p.WarehouseId, p.ModifiedBy, "#/scm-today?tab=prep");
                    }
                }

                // 3) Bút toán kho theo chứng từ (không gồm phiếu nhận / phiếu sơ chế – đã có ở trên).
                var refTypes = new[] { InventoryReferenceType.MaterialIssue, InventoryReferenceType.KitchenSupply, InventoryReferenceType.KitchenReturn, InventoryReferenceType.KitchenLeftover,
                    InventoryReferenceType.StockTransfer, InventoryReferenceType.StockCount, StockDisposalStatus.ReferenceType };
                var txns = await db.InventoryTransaction.AsNoTracking()
                    .Where(t => !t.IsDeleted && t.CreatedDate >= day && t.CreatedDate < end && t.ReferenceType != null && refTypes.Contains(t.ReferenceType) && whIds.Contains(t.WarehouseId))
                    .GroupBy(t => new { t.ReferenceType, t.ReferenceId, t.WarehouseId, t.CreatedBy })
                    .Select(g => new { g.Key.ReferenceType, g.Key.ReferenceId, g.Key.WarehouseId, g.Key.CreatedBy, At = g.Max(x => x.CreatedDate), N = g.Count() }).ToListAsync();
                var refIds = txns.Where(t => t.ReferenceId != null).Select(t => t.ReferenceId!.Value).Distinct().ToList();
                var issueNos = await db.MaterialIssue.AsNoTracking().Where(i => refIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.IssueNumber ?? i.IssueNo);
                var batchNos = await db.ProductionBatch.AsNoTracking().Where(b => refIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.BatchNumber ?? b.BatchNo);
                var transferNos = await db.StockTransfer.AsNoTracking().Where(s => refIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.TransferNumber);
                var countNos = await db.StockCount.AsNoTracking().Where(s => refIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.CountNumber ?? s.CountNo);
                foreach (var t in txns)
                {
                    Guid rid = t.ReferenceId ?? Guid.Empty;
                    string lines = $"{t.N} dòng";
                    (string kind, string title, string? link) = t.ReferenceType switch
                    {
                        InventoryReferenceType.MaterialIssue => ("ISSUE", $"Ghi sổ xuất kho {issueNos.GetValueOrDefault(rid)} ({lines})", (string?)"#/scm-issue?id=" + rid),
                        InventoryReferenceType.KitchenSupply => ("SUPPLY", $"Cấp cho mẻ {batchNos.GetValueOrDefault(rid)} ({lines})", "#/scm-today?tab=out"),
                        InventoryReferenceType.KitchenReturn or InventoryReferenceType.KitchenLeftover => ("LEFTOVER", $"Nhận dư mẻ {batchNos.GetValueOrDefault(rid)} ({lines})", "#/scm-today?tab=keep"),
                        InventoryReferenceType.StockTransfer => ("TRANSFER", $"Chuyển kho {transferNos.GetValueOrDefault(rid)} ({lines})", "#/scm-transfer?id=" + rid),
                        InventoryReferenceType.StockCount => ("COUNT", $"Ghi sổ kiểm kê {countNos.GetValueOrDefault(rid)} ({lines})", "#/scm-stockcount-detail?id=" + rid),
                        _ => ("DISPOSAL", $"Xác nhận hủy hàng ({lines})", "#/scm-docs?tab=disposal"),
                    };
                    Add(t.At, kind, title, t.WarehouseId, t.CreatedBy, link);
                }

                var names = await CommonAccess.UserNamesAsync(db, list.Select(x => x.By));
                var rows = list.Select(x => { x.Row.ByName = x.By is { } b ? names.GetValueOrDefault(b) : null; return x.Row; })
                    .OrderByDescending(x => x.At).ToList();
                return new Results<WarehouseDoneModel> { ResponseCode = 200, ListData = rows, TotalRecords = rows.Count };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDone: ", ex.ToString()));
                return new Results<WarehouseDoneModel> { ResponseCode = 500, ResponseMessage = ConstantHelper.Message.InternalServer };
            }
        }
    }
}
