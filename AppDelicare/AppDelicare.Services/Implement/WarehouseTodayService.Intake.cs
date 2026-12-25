using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHO-3 (D-182 a, c): bảng "Kho hôm nay" – mỗi dòng = mặt hàng NCC (dòng đơn mua chưa nhận hoặc dòng phiếu nhập) × chặng tiến độ, suy ra từ dữ liệu sẵn có
    /// (không thêm cột): phiếu nhập Chờ QA / Đã nhập; dòng phiếu sơ chế (Nháp chưa cân / đã cân / đã nhập kho). Chặng sơ chế chỉ khi Prep:Mode = FULL.
    /// Phiếu nhập các ngày trước còn dở (chưa nhập kho sau sơ chế) vẫn hiện để không sót việc.
    /// </summary>
    public partial class WarehouseTodayService
    {
        private const int CarryOverDays = 7;

        public async Task<IResult<WarehouseIntakeModel>> GetIntake(DateTime? date, Guid? warehouseId)
        {
            try
            {
                var db = unitOfWork.DbContext;
                Guid userId = currentActor.RequireActor().UserId;
                var perms = await permissionService.GetAsync(userId);
                DateTime now = clock.Now, day = (date ?? now).Date, end = day.AddDays(1);
                bool full = _rules.Prep.IsFull;
                var model = new WarehouseIntakeModel
                {
                    Date = day, Now = now, PrepFull = full, ScanAfterPrep = full && _rules.Prep.ScanAfterPrep, UndoSeconds = _rules.Ui.UndoSeconds,
                    CanReceive = permissionService.IsAllowed(perms, "scm-gr", PermissionAction.Add),
                    CanGive = permissionService.IsAllowed(perms, "scm-today", PermissionAction.Edit) || permissionService.IsAllowed(perms, "scm-gr", PermissionAction.Edit),
                    CanPost = permissionService.IsAllowed(perms, "scm-today", PermissionAction.Edit),
                };
                var rows = model.ListRow;

                // 1) Chờ nhận: dòng đơn mua còn phải nhận, hẹn giao tới hết ngày.
                var receivable = PurchaseOrderStatus.Receivable.ToList();
                var pos = await db.PurchaseOrder.AsNoTracking().Where(p => !p.IsDeleted && p.Status != null && receivable.Contains(p.Status)
                    && ((p.ExpectedDeliveryDate ?? p.ExpectedDate) == null || (p.ExpectedDeliveryDate ?? p.ExpectedDate) < end)).ToListAsync();
                var open = (await ReceivingService.OpenLinesAsync(db, [.. pos.Select(p => p.Id)], _rules.Receiving)).Where(l => l.Remaining > 0).ToList();
                var poById = pos.ToDictionary(p => p.Id);
                foreach (var l in open)
                {
                    var po = poById[l.PurchaseOrderId];
                    rows.Add(new WarehouseIntakeRowModel
                    {
                        Key = l.LineId, Stage = WarehouseIntakeModel.WaitReceive, SupplierId = po.SupplierId, PurchaseOrderId = po.Id,
                        PurchaseOrderNumber = po.PurchaseOrderNumber ?? po.PONo, IngredientId = l.IngredientId, OrderedQuantity = l.Remaining,
                        ExpectedAt = po.ExpectedDeliveryDate ?? po.ExpectedDate, LabelPrinted = null,
                    });
                }

                // 2) Dòng phiếu nhập: hôm nay + các ngày trước còn dở.
                var fromDay = day.AddDays(-CarryOverDays);
                var lines = await (from r in db.GoodsReceipt.AsNoTracking()
                                   join gl in db.GoodsReceiptLine.AsNoTracking() on r.Id equals gl.GoodsReceiptId
                                   where !r.IsDeleted && !gl.IsDeleted && r.Status != GoodsReceiptStatus.Cancelled && r.ReceiptDate >= fromDay && r.ReceiptDate < end
                                       && (warehouseId == null || r.WarehouseId == warehouseId)
                                   select new
                                   {
                                       Line = gl, r.SupplierId, r.PurchaseOrderId, ReceiptId = r.Id, No = r.ReceiptNumber ?? r.ReceiptNo, r.Status, r.ReceiptDate, r.CreatedDate, r.WarehouseId,
                                   }).ToListAsync();
                var lineIds = lines.Select(x => x.Line.Id).ToList();
                var ingIds = lines.Select(x => x.Line.IngredientId).Concat(open.Select(o => o.IngredientId)).Distinct().ToList();
                var intake = full ? await InventoryLotRules.IntakeIngredientIdsAsync(db, ingIds) : [];
                var held = full ? await PrepHoldLog.HeldAsync(db, lineIds) : [];
                var prepLines = await (from pl in db.PrepOrderLine.AsNoTracking()
                                       join po in db.PrepOrder.AsNoTracking() on pl.PrepOrderId equals po.Id
                                       where !pl.IsDeleted && !po.IsDeleted && po.Status != PrepOrderStatus.Cancelled && pl.GoodsReceiptLineId != null && lineIds.Contains(pl.GoodsReceiptLineId.Value)
                                       select new { Line = pl, Order = po }).ToListAsync();
                var prepByLine = prepLines.Where(x => x.Line.GoodsReceiptLineId != null).GroupBy(x => x.Line.GoodsReceiptLineId!.Value).ToDictionary(g => g.Key, g => g.First());
                // NAP-1.5: lô thô đầu kỳ cần sơ chế (không có phiếu nhận) – phần chờ giao + phần đã giao.
                var openingLots = full ? await OpeningPrepRules.LotsAsync(db, _rules.Prep) : [];
                var openingIds = openingLots.Select(l => l.Id).ToList();
                var openingPending = await OpeningPrepRules.PendingAsync(db, openingLots, _rules.Receiving.RoundingQuantity, warehouseId);
                if (openingIds.Count > 0)
                {
                    prepLines.AddRange(await (from pl in db.PrepOrderLine.AsNoTracking()
                                              join po in db.PrepOrder.AsNoTracking() on pl.PrepOrderId equals po.Id
                                              where !pl.IsDeleted && !po.IsDeleted && po.Status != PrepOrderStatus.Cancelled && pl.GoodsReceiptLineId == null && pl.LotId != null && openingIds.Contains(pl.LotId.Value)
                                                  && (warehouseId == null || po.WarehouseId == warehouseId) && (po.Status == PrepOrderStatus.Draft || (po.PostedAt >= day && po.PostedAt < end))
                                              select new { Line = pl, Order = po }).ToListAsync());
                }
                var lotIds = lines.Where(x => x.Line.LotId != null).Select(x => x.Line.LotId!.Value).Concat(openingIds)
                    .Concat(prepLines.Where(x => x.Order.OutputLotId != null).Select(x => x.Order.OutputLotId!.Value)).Distinct().ToList();
                var printed = await db.MaterialLot.AsNoTracking().Where(m => lotIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.LabelPrintedAt != null);
                // KHO-FIX-1.3: tồn + hạn lô thô của từng dòng (theo kho nhận) – báo sớm "Lô hết tồn" / "Quá hạn – chờ QA" ngay trên dòng.
                var rawLotIds = lines.Where(x => x.Line.LotId != null).Select(x => x.Line.LotId!.Value).Concat(openingIds).Distinct().ToList();
                var rawExpiry = await db.MaterialLot.AsNoTracking().Where(m => rawLotIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.ExpiryDate);
                var rawStock = (await db.InventoryBalance.AsNoTracking().Where(b => !b.IsDeleted && b.MaterialLotId != null && rawLotIds.Contains(b.MaterialLotId.Value))
                        .GroupBy(b => new { b.WarehouseId, Lot = b.MaterialLotId!.Value }).Select(g => new { g.Key.WarehouseId, g.Key.Lot, Qty = g.Sum(b => b.OnHandQuantity) }).ToListAsync())
                    .ToDictionary(x => (x.WarehouseId, x.Lot), x => x.Qty);
                decimal StockOf(Guid wh, Guid? lot) => lot is { } id ? rawStock.GetValueOrDefault((wh, id)) : 0m;
                string? BlockOf(Guid wh, Guid? lot, decimal input)
                {
                    if (lot is { } id && rawExpiry.GetValueOrDefault(id) is { } exp && exp < clock.Today)
                        return string.Format(ConstantHelper.Message.IntakeLotExpiredQa, exp.ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture));
                    decimal have = StockOf(wh, lot);
                    return have <= _rules.Receiving.RoundingQuantity ? ConstantHelper.Message.IntakeLotEmpty
                        : have + 0.0005m < input ? string.Format(ConstantHelper.Message.IntakeLotShort, have.ToString("0.###", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"))) : null;
                }
                // TB hao hụt N ngày theo nguyên liệu (giống PrepOrderService.BuildAsync).
                DateTime avgFrom = day.AddDays(-Math.Max(_rules.Waste.AvgDays, 1));
                var prepIngIds = prepLines.Select(x => x.Order.IngredientId).Distinct().ToList();
                var avg = await db.PrepOrder.AsNoTracking()
                    .Where(p => !p.IsDeleted && p.Status == PrepOrderStatus.Posted && prepIngIds.Contains(p.IngredientId) && p.PrepDate >= avgFrom && p.PrepDate < end
                        && p.InputQuantity > 0 && p.OutputQuantity != null)
                    .GroupBy(p => p.IngredientId)
                    .Select(g => new { g.Key, In = g.Sum(p => p.InputQuantity!.Value), Out = g.Sum(p => p.OutputQuantity!.Value) })
                    .ToDictionaryAsync(x => x.Key, x => x.In > 0 ? Math.Round((x.In - x.Out) / x.In * 100m, 2) : (decimal?)null);
                var standards = await db.Ingredient.AsNoTracking().Where(i => prepIngIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.StandardWastePercent);
                var weighers = await CommonAccess.UserNamesAsync(db, prepLines.Where(x => x.Order.OutputQuantity != null).Select(x => x.Order.ModifiedBy));

                // Chặng của dòng đã giao sơ chế – chung cho hàng mới nhận và tồn đầu kỳ.
                void FillPrep(WarehouseIntakeRowModel row, PrepOrder order, PrepOrderLine line, Guid wh, Guid? lot)
                {
                    row.PrepOrderId = order.Id;
                    row.PrepOrderNumber = order.PrepOrderNumber;
                    row.GivenAt = line.CreatedDate;
                    row.OutputQuantity = line.OutputQuantity;
                    row.WastePercent = line.WastePercent;
                    row.AverageWastePercent = avg.GetValueOrDefault(order.IngredientId);
                    if (order.Status == PrepOrderStatus.Posted)
                    {
                        row.Stage = WarehouseIntakeModel.Posted;
                        row.LabelLotId = order.OutputLotId;
                        row.LabelPrinted = order.OutputLotId is { } ol && printed.TryGetValue(ol, out var op) ? op : null;
                        return;
                    }
                    row.BlockReason = BlockOf(wh, lot, line.InputQuantity);
                    if (order.OutputQuantity == null)
                    {
                        row.Stage = WarehouseIntakeModel.InPrep;
                        if ((now - line.CreatedDate).TotalHours > _rules.Prep.OverdueHours)
                            row.ListAttention.Add($"Giao > {_rules.Prep.OverdueHours} giờ chưa cân");
                        return;
                    }
                    row.Stage = WarehouseIntakeModel.WaitPost;
                    row.WeighedAt = order.ModifiedDate;
                    row.WeighedByName = order.ModifiedBy is { } wb ? weighers.GetValueOrDefault(wb) : null;
                    // PREP-2.1 (WH-E13-3): chưa có lịch sử → so hao hụt định mức / ngưỡng chung (cùng quy tắc chặn nhập kho).
                    var chk = order.WastePercent is { } w ? PrepOrderService.CheckBaseline(w, row.AverageWastePercent, standards.GetValueOrDefault(order.IngredientId), _rules) : null;
                    row.NeedsCheck = chk != null;
                    if (chk is { } c) row.ListAttention.Add($"Hao hụt {(c.Basis.StartsWith("ngưỡng") ? "vượt" : "lệch")} {c.Basis} {Math.Round(c.Baseline, 1).ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"))} % – cân kiểm");
                    row.LabelPrinted = null;
                }

                foreach (var x in lines)
                {
                    var gl = x.Line;
                    // KHO-6 (D-192 e): dòng nhận trước Prep:FullSince = tồn thô cũ (đã dùng được) – không đưa vào luồng giao sơ chế, trừ dòng Kho đã giao.
                    bool needPrep = intake.Contains(gl.IngredientId)
                        && (_rules.Prep.FullSince == null || x.ReceiptDate >= _rules.Prep.FullSince.Value.Date || prepByLine.ContainsKey(gl.Id));
                    var row = new WarehouseIntakeRowModel
                    {
                        Key = gl.Id, SupplierId = x.SupplierId, PurchaseOrderId = x.PurchaseOrderId, IngredientId = gl.IngredientId, RequiresPrep = needPrep,
                        OrderedQuantity = gl.Quantity, ReceivedQuantity = x.Status == GoodsReceiptStatus.Posted ? gl.AcceptedQuantity : gl.ReceivedQuantity,
                        GoodsReceiptId = x.ReceiptId, GoodsReceiptNumber = x.No, GoodsReceiptLineId = gl.Id, ReceivedAt = x.CreatedDate, LotId = gl.LotId,
                        QcPending = x.Status == GoodsReceiptStatus.QcPending, LabelLotId = gl.LotId,
                        LabelPrinted = gl.LotId is { } lid && printed.TryGetValue(lid, out var pr) ? pr : null,
                    };
                    if (row.QcPending)
                    {
                        row.Stage = needPrep ? WarehouseIntakeModel.WaitGive : WarehouseIntakeModel.WaitPost;
                        row.ListAttention.Add("Chờ QA kết luận");
                    }
                    else if (!needPrep || gl.AcceptedQuantity <= _rules.Receiving.RoundingQuantity && !prepByLine.ContainsKey(gl.Id))
                    {
                        // PREP-2.1 (WH-E13-1): dòng nhận số lẻ (≤ Receiving:RoundingQuantity) không đi luồng sơ chế – coi như xong.
                        row.Stage = WarehouseIntakeModel.Posted;
                        if (gl.AcceptedQuantity <= 0) row.ListAttention.Add("Không đạt – trả NCC");
                    }
                    else if (prepByLine.TryGetValue(gl.Id, out var p))
                    {
                        FillPrep(row, p.Order, p.Line, x.WarehouseId, gl.LotId);
                    }
                    else if (StockOf(x.WarehouseId, gl.LotId) <= _rules.Receiving.RoundingQuantity)
                    {
                        // KHO-FIX-1.3: lô đã hết tồn (bị hủy / xuất sau khi nhận, kể cả phiếu sơ chế đã hủy) – không quay lại "Chờ giao sơ chế".
                        row.Stage = WarehouseIntakeModel.Posted;
                        row.BlockReason = ConstantHelper.Message.IntakeLotEmpty;
                        row.ListAttention.Add(ConstantHelper.Message.IntakeLotEmpty);
                    }
                    else
                    {
                        row.Stage = WarehouseIntakeModel.WaitGive;
                        row.Held = held.Contains(gl.Id);
                        if ((now - x.CreatedDate).TotalHours > (double)_rules.Prep.UnsentAlertHours)
                            row.ListAttention.Add($"Nhận > {_rules.Prep.UnsentAlertHours:0.#} giờ chưa giao sơ chế");
                    }
                    if (row.BlockReason != null && !row.ListAttention.Contains(row.BlockReason))
                    {
                        row.ListAttention.Insert(0, row.BlockReason);
                    }
                    // Phiếu ngày trước: chỉ giữ dòng còn dở.
                    if (x.ReceiptDate < day && row.Stage == WarehouseIntakeModel.Posted)
                    {
                        continue;
                    }
                    rows.Add(row);
                }

                // 2b) NAP-1.5: tồn đầu kỳ cần sơ chế – mỗi lô chờ giao 1 dòng (khóa = lô), mỗi dòng phiếu sơ chế đã giao 1 dòng (khóa = dòng phiếu sơ chế).
                var openingById = openingLots.ToDictionary(l => l.Id);
                WarehouseIntakeRowModel OpeningRow(MaterialLot lot, Guid key, decimal qty) => new()
                {
                    Key = key, IsOpening = true, SupplierId = lot.SupplierId ?? Guid.Empty, IngredientId = lot.IngredientId, RequiresPrep = true, ReceivedQuantity = qty,
                    ReceivedAt = lot.ReceivedDate, LotId = lot.Id, LabelLotId = lot.Id, LabelPrinted = lot.LabelPrintedAt != null,
                };
                foreach (var g in openingPending.GroupBy(p => p.Lot.Id))
                {
                    var lot = g.First().Lot;
                    var row = OpeningRow(lot, lot.Id, g.Sum(p => p.Quantity));
                    row.Stage = WarehouseIntakeModel.WaitGive;
                    row.BlockReason = InventoryLotRules.BlockReason(lot, clock.Today);
                    if (row.BlockReason != null) row.ListAttention.Add(row.BlockReason);
                    rows.Add(row);
                }
                foreach (var p in prepLines.Where(p => p.Line.GoodsReceiptLineId == null && p.Order.WarehouseId != null))
                {
                    var row = OpeningRow(openingById[p.Line.LotId!.Value], p.Line.Id, p.Line.InputQuantity);
                    FillPrep(row, p.Order, p.Line, p.Order.WarehouseId!.Value, p.Line.LotId);
                    if (row.BlockReason != null) row.ListAttention.Insert(0, row.BlockReason);
                    rows.Add(row);
                }

                // 3) Tên + nhóm NCC + đếm tab.
                var supIds = rows.Select(r => r.SupplierId).Distinct().ToList();
                var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
                var allIng = rows.Select(r => r.IngredientId).Distinct().ToList();
                var ings = await db.Ingredient.AsNoTracking().Where(i => allIng.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => new { i.Name, i.BaseUnitId, i.RequiresPrep });
                var units = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Name);
                var poNos = await db.PurchaseOrder.AsNoTracking().Where(p => rows.Select(r => r.PurchaseOrderId).Contains(p.Id))
                    .ToDictionaryAsync(p => p.Id, p => p.PurchaseOrderNumber ?? p.PONo);
                foreach (var r in rows)
                {
                    r.SupplierName = sups.GetValueOrDefault(r.SupplierId) ?? (r.IsOpening ? OpeningPrepRules.SourceName : null);
                    var ing = ings.GetValueOrDefault(r.IngredientId);
                    r.IngredientName = ing?.Name;
                    r.UnitName = ing?.BaseUnitId is { } u ? units.GetValueOrDefault(u) : null;
                    if (r.Stage == WarehouseIntakeModel.WaitReceive) r.RequiresPrep = full && intake.Contains(r.IngredientId);
                    r.PurchaseOrderNumber ??= r.PurchaseOrderId is { } pid ? poNos.GetValueOrDefault(pid) : null;
                    r.StageName = StageLabel(r.Stage);
                }
                // XNK-1.5 / 1.6 (D-218 i, m, b): người làm từng bước + còn sửa số nhận được + lô giữ chờ danh mục.
                {
                    var grIds = rows.Where(r => r.GoodsReceiptId != null).Select(r => r.GoodsReceiptId!.Value).Distinct().ToList();
                    var actors = grIds.Count == 0 ? [] : (await XnkActors.LineActorsAsync(db, grIds)).ToDictionary(a => a.GoodsReceiptLineId);
                    var postedIds = lines.Where(x => x.Status == GoodsReceiptStatus.Posted).Select(x => x.Line.Id).ToHashSet();
                    var heldLots = await db.MaterialLot.AsNoTracking().Where(m => lotIds.Contains(m.Id) && m.Status == MaterialLotStatus.OnHold && m.Note != null && m.Note.Contains(ReceivingCatalogRules.HoldTag))
                        .Select(m => m.Id).ToListAsync();
                    foreach (var r in rows.Where(r => r.GoodsReceiptLineId != null))
                    {
                        if (actors.TryGetValue(r.GoodsReceiptLineId!.Value, out var a))
                        {
                            (r.ReceivedBy, r.AdjustedBy, r.WeighedBy, r.PostedBy) = (a.ReceivedBy, a.AdjustedBy, a.WeighedBy, a.PostedBy);
                            r.WeighedByName ??= a.WeighedBy?.FullName;
                        }
                        var ln = lines.First(x => x.Line.Id == r.GoodsReceiptLineId).Line;
                        r.CanAdjust = postedIds.Contains(ln.Id) && ln.LotId != null && IncomingQcResult.Normalize(ln.QualityStatus) != IncomingQcResult.KhongDat
                            && (r.PrepOrderId == null || (r.OutputQuantity == null && r.Stage == WarehouseIntakeModel.InPrep) || r.Stage == WarehouseIntakeModel.WaitGive);
                        r.CatalogHeld = ln.LotId is { } hl && heldLots.Contains(hl);
                        if (r.CatalogHeld)
                        {
                            r.ListAttention.Add(ConstantHelper.Message.XnkCatalogHeldShort);
                        }
                    }
                }
                foreach (var g in rows.GroupBy(r => r.SupplierId))
                {
                    var wait = g.Where(r => r.Stage == WarehouseIntakeModel.WaitReceive).ToList();
                    DateTime? earliest = wait.Select(r => r.ExpectedAt).Where(e => e != null).Min();
                    int? overdue = null;
                    if (earliest is { } e)
                    {
                        bool dateOnly = e.TimeOfDay == TimeSpan.Zero;
                        if (dateOnly ? e.Date < now.Date : e < now) overdue = (int)Math.Max(1, (now - (dateOnly ? e.Date.AddDays(1) : e)).TotalMinutes);
                    }
                    model.ListSupplier.Add(new WarehouseIntakeSupplierModel
                    {
                        SupplierId = g.Key, SupplierName = g.First().SupplierName, EarliestExpected = earliest, OverdueMinutes = overdue,
                        LineCount = g.Count(), WaitReceiveCount = wait.Count,
                    });
                }
                model.ListSupplier = [.. model.ListSupplier.OrderBy(s => s.WaitReceiveCount == 0).ThenByDescending(s => s.OverdueMinutes ?? -1).ThenBy(s => s.EarliestExpected ?? DateTime.MaxValue).ThenBy(s => s.SupplierName)];
                var order = model.ListSupplier.Select((s, i) => (s.SupplierId, i)).ToDictionary(t => t.SupplierId, t => t.i);
                model.ListRow = [.. rows.OrderBy(r => order[r.SupplierId]).ThenBy(r => StageOrder(r.Stage)).ThenBy(r => r.IngredientName)];
                model.CountWaitReceive = rows.Count(r => r.Stage == WarehouseIntakeModel.WaitReceive);
                model.CountWaitGive = rows.Count(r => r.Stage == WarehouseIntakeModel.WaitGive);
                model.CountInPrep = rows.Count(r => r.Stage == WarehouseIntakeModel.InPrep);
                model.CountWaitPost = rows.Count(r => r.Stage == WarehouseIntakeModel.WaitPost);
                model.CountPosted = rows.Count(r => r.Stage == WarehouseIntakeModel.Posted);
                model.CountAll = rows.Count;
                return Result<WarehouseIntakeModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetIntake: ", ex.ToString()));
                throw;
            }
        }

        public static string StageLabel(string? stage) => stage switch
        {
            WarehouseIntakeModel.WaitReceive => "Chờ nhận",
            WarehouseIntakeModel.WaitGive => "Chờ giao sơ chế",
            WarehouseIntakeModel.InPrep => "Đang sơ chế",
            WarehouseIntakeModel.WaitPost => "Chờ nhập kho",
            WarehouseIntakeModel.Posted => "Đã nhập kho",
            _ => string.Empty,
        };

        private static int StageOrder(string? stage) => stage switch
        {
            WarehouseIntakeModel.WaitReceive => 0, WarehouseIntakeModel.WaitGive => 1, WarehouseIntakeModel.InPrep => 2, WarehouseIntakeModel.WaitPost => 3, _ => 4,
        };
    }
}
