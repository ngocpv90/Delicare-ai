using AppDelicare.Data.Connection;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// XNK-1.2 (D-218 d, e, f – làn A): tab "Xuất cho bếp" theo tổng nguyên liệu cả ca. Mỗi nguyên liệu một dòng: Cần cả ca (công thức × suất theo hàm mẻ,
    /// đã trừ kho bảo quản cấp) · Đã xuất · Xuất lần này (phiếu Nháp) · Lô · Còn thiếu + đang ở đâu (<see cref="ShiftNeedRules.WhereAsync"/>).
    /// Dòng xếp vào khối kho đang giữ phiếu (mỗi kho một khối, Ghi sổ theo kho); kèm dòng hệ thống tự thêm và giảm suất sau chốt chưa xử lý. Chỉ đọc.
    /// </summary>
    public partial class WarehouseTodayService
    {
        private sealed record KitchenOutLineRow(Guid WarehouseId, Guid ProductionOrderId, Guid? ProductionPlanId, string? IssueKind, string? ShiftCode, Guid IssueId, string? IssueNo,
            string? Status, Guid IngredientId, decimal Quantity, Guid UnitId, Guid? LotId, bool LotConfirmed, string? LineNote, string? IssueNote);

        private async Task FillShiftItemsAsync(DatabaseContext db, WarehouseKitchenOutModel model, List<(Guid BatchId, Guid OrderId, Guid? PlanId)> pick,
            List<KitchenOutLineRow> lines, List<(Guid Batch, Guid IngredientId, Guid UnitId, decimal Qty)> supplied, List<XnkOrderNeedModel> needs,
            Dictionary<Guid, string?> planNos, Func<Guid, string?> ingredientName, Func<Guid, string?> unitName, Func<Guid, string?> lotNo)
        {
            const decimal eps = ShiftNeedRules.Epsilon;
            var orderIds = pick.Select(p => p.OrderId).ToHashSet();
            var batchIds = pick.Select(p => p.BatchId).ToHashSet();
            model.ProductionPlanId = pick.Select(p => p.PlanId).FirstOrDefault(p => p != null);
            var ownLines = lines.Where(l => orderIds.Contains(l.ProductionOrderId)).ToList();
            var ownNeeds = needs.Where(n => orderIds.Contains(n.ProductionOrderId)).ToList();
            var whIds = ownLines.Select(l => l.WarehouseId).Distinct().ToList();
            var whNames = await db.Warehouse.AsNoTracking().Where(w => whIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.Name);
            // KHO-FIX-2.2: hàng phải quét tem (D-197 e), món dùng nguyên liệu, dòng tự thêm khi hàng vào kho.
            var ingIds = ownNeeds.Select(n => n.IngredientId).Concat(ownLines.Select(l => l.IngredientId)).Distinct().ToList();
            var fresh = (await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).Select(i => new { i.Id, i.StorageType, i.ProcessState }).ToListAsync())
                .ToDictionary(i => i.Id, i => LotPackRules.IsFresh(i.StorageType, i.ProcessState));
            var dishOf = await (from o in db.ProductionOrder.AsNoTracking()
                                join d in db.Dish.AsNoTracking() on o.DishId equals d.Id
                                where orderIds.Contains(o.Id)
                                select new { o.Id, d.Name }).ToDictionaryAsync(x => x.Id, x => x.Name);
            string autoPrefix = ConstantHelper.Message.XnkShiftAutoAdded[..ConstantHelper.Message.XnkShiftAutoAdded.IndexOf('{')];

            var keys = ownNeeds.Where(n => !n.UnitMissing && n.NeedQuantity > 0).Select(n => (n.IngredientId, n.UnitId))
                .Concat(ownLines.Select(l => (l.IngredientId, l.UnitId)))
                .Concat(supplied.Where(x => batchIds.Contains(x.Batch)).Select(x => (x.IngredientId, x.UnitId)))
                .Distinct().ToList();
            foreach (var (ingredientId, unitId) in keys)
            {
                var nr = ownNeeds.Where(n => n.IngredientId == ingredientId && n.UnitId == unitId).ToList();
                var ls = ownLines.Where(l => l.IngredientId == ingredientId && l.UnitId == unitId).ToList();
                bool hasNeed = nr.Any(n => !n.UnitMissing && n.NeedQuantity > 0);
                decimal sup = hasNeed ? nr.Sum(n => n.SuppliedQuantity) : supplied.Where(x => batchIds.Contains(x.Batch) && x.IngredientId == ingredientId && x.UnitId == unitId).Sum(x => x.Qty);
                decimal issued = hasNeed ? nr.Sum(n => n.IssuedQuantity) : ls.Where(l => l.Status == MaterialIssueStatus.Issued).Sum(l => l.Quantity);
                decimal draft = hasNeed ? nr.Sum(n => n.DraftQuantity) : ls.Where(l => l.Status == MaterialIssueStatus.Draft).Sum(l => l.Quantity);
                decimal need = hasNeed ? Math.Max(0m, nr.Sum(n => n.NeedQuantity) - sup) : issued + draft;
                var drafts = ls.Where(l => l.Status == MaterialIssueStatus.Draft && l.Quantity > 0).ToList();
                var shown = drafts.Count != 0 ? drafts : ls.Where(l => l.Status == MaterialIssueStatus.Issued).ToList();
                var byStore = shown.GroupBy(l => l.WarehouseId).Select(g => (Id: g.Key, Qty: g.Sum(l => l.Quantity))).OrderByDescending(g => g.Qty).ToList();
                Guid? main = byStore.Count == 0 ? null : byStore[0].Id;
                var item = new WarehouseKitchenOutItemModel
                {
                    IngredientId = ingredientId, IngredientName = ingredientName(ingredientId), UnitName = unitName(unitId),
                    WarehouseId = main, WarehouseName = main is { } m ? whNames.GetValueOrDefault(m) : null,
                    NeedQuantity = need, SuppliedQuantity = sup, IssuedQuantity = issued, DraftQuantity = draft,
                    ShortQuantity = Math.Max(0m, need - issued - draft) is var sh && sh > eps ? sh : 0m,
                    OverQuantity = hasNeed && issued - need > eps ? issued - need : 0m,
                    UnitMissing = nr.Any(n => n.UnitMissing),
                    LotNumber = string.Join(", ", shown.Where(l => l.LotId != null).Select(l => lotNo(l.LotId!.Value)).Where(x => x != null).Distinct()),
                    LotConfirmed = drafts.All(l => l.LotId == null || l.LotConfirmed),
                    PartText = byStore.Count > 1
                        ? string.Join(" · ", byStore.Select(g => $"{whNames.GetValueOrDefault(g.Id)} {g.Qty.ToString("0.###", ViNum)}"))
                        : null,
                    ListDraftIssue = [.. drafts.GroupBy(l => l.IssueId).Select(g => new WarehouseKitchenOutIssueRefModel { Id = g.Key, IssueNumber = g.First().IssueNo })],
                    MustScan = fresh.GetValueOrDefault(ingredientId),
                    UnscannedQuantity = drafts.Where(l => l.LotId != null && !l.LotConfirmed).Sum(l => l.Quantity),
                    DishText = string.Join(" · ", nr.Where(n => n.NeedQuantity > 0).Select(n => n.ProductionOrderId).Concat(ls.Select(l => l.ProductionOrderId)).Distinct()
                        .Select(o => dishOf.GetValueOrDefault(o)).Where(n => !string.IsNullOrEmpty(n)).Distinct()),
                    AutoAdded = drafts.Any(l => l.LineNote != null && l.LineNote.StartsWith(autoPrefix, StringComparison.Ordinal)),
                };
                model.ListItem.Add(item);
            }
            var shortIds = model.ListItem.Where(i => i.ShortQuantity > 0).Select(i => i.IngredientId).Distinct().ToList();
            var where = await ShiftNeedRules.WhereAsync(db, shortIds, clock.Today);
            foreach (var item in model.ListItem.Where(i => i.ShortQuantity > 0))
            {
                item.ListWhere = [.. (where.GetValueOrDefault(item.IngredientId) ?? []).Select(w => new WarehouseKitchenOutWhereModel { Text = w.Text, Tone = w.Tone })];
            }
            model.ListItem = [.. model.ListItem.OrderBy(i => i.WarehouseName == null).ThenBy(i => i.WarehouseName).ThenBy(i => i.IngredientName)];

            // Mỗi kho một khối (phiếu xuất ca Nháp của ca) – nút Ghi sổ theo kho.
            var shiftDrafts = ownLines.Where(l => l.Status == MaterialIssueStatus.Draft && l.IssueKind == MaterialIssueKind.Shift).ToList();
            model.ListStore = [.. shiftDrafts.GroupBy(l => l.WarehouseId)
                .Select(g =>
                {
                    var first = g.First();
                    string? plan = first.ProductionPlanId is { } pid ? planNos.GetValueOrDefault(pid) : null;
                    return new WarehouseKitchenOutStoreModel
                    {
                        WarehouseId = g.Key, WarehouseName = whNames.GetValueOrDefault(g.Key), Tag = ProductionPlanService.ShiftIssueTag(plan, first.ShiftCode),
                        DraftCount = g.Select(x => x.IssueId).Distinct().Count(), DraftLineCount = g.Count(), UnconfirmedLineCount = g.Count(x => x.LotId != null && !x.LotConfirmed),
                        ItemCount = g.Where(x => x.Quantity > 0).Select(x => x.IngredientId).Distinct().Count(),
                        UnscannedItemCount = g.Where(x => x.Quantity > 0 && x.LotId != null && !x.LotConfirmed && fresh.GetValueOrDefault(x.IngredientId)).Select(x => x.IngredientId).Distinct().Count(),
                    };
                })
                .OrderBy(s => s.WarehouseName)];

            // Dòng hệ thống tự thêm khi hàng vào kho (D-218 c).
            model.ListAutoAdded = [.. ownLines.Where(l => l.Status == MaterialIssueStatus.Draft && l.LineNote != null && l.LineNote.StartsWith(autoPrefix, StringComparison.Ordinal))
                .GroupBy(l => (l.IngredientId, l.UnitId, l.LineNote))
                .Select(g => new WarehouseKitchenOutNoteModel
                {
                    IngredientName = ingredientName(g.Key.IngredientId),
                    Text = $"{ingredientName(g.Key.IngredientId)} {g.Sum(x => x.Quantity).ToString("0.###", ViNum)} {unitName(g.Key.UnitId)} – {g.Key.LineNote}",
                })];

            // Giảm suất sau chốt (D-218 f): phiếu Nháp còn nhiều hơn số bếp cần, chưa chọn Lấy số mới / Giữ số cũ sau lần giảm mới nhất.
            model.DecreasedPortions = ownNeeds.GroupBy(n => n.ProductionOrderId).Sum(g => g.First().DecreasedPortions);
            var decreases = new List<WarehouseKitchenOutDecreaseModel>();
            foreach (var g in ownNeeds.Where(n => n.DecreasedPortions > 0 && !n.UnitMissing).GroupBy(n => (n.IngredientId, n.UnitId)))
            {
                var open = g.Where(n =>
                {
                    decimal left = Math.Max(0m, n.NeedQuantity - n.SuppliedQuantity);
                    if (n.DraftQuantity <= eps || n.IssuedQuantity + n.DraftQuantity - left <= eps)
                    {
                        return false;
                    }
                    var kept = ownLines.Where(l => l.ProductionOrderId == n.ProductionOrderId && l.Status == MaterialIssueStatus.Draft)
                        .Select(l => ShiftIssueSyncService.KeptAt(l.IssueNote)).Where(k => k != null).DefaultIfEmpty(null).Max();
                    return kept == null || (n.DecreasedAt != null && n.DecreasedAt > kept);
                }).ToList();
                if (open.Count == 0)
                {
                    continue;
                }
                decreases.Add(new WarehouseKitchenOutDecreaseModel
                {
                    IngredientId = g.Key.IngredientId, IngredientName = ingredientName(g.Key.IngredientId), UnitName = unitName(g.Key.UnitId),
                    NeedQuantity = open.Sum(n => Math.Max(0m, n.NeedQuantity - n.SuppliedQuantity - n.IssuedQuantity)), OnIssueQuantity = open.Sum(n => n.DraftQuantity),
                });
            }
            model.ListDecrease = [.. decreases.OrderBy(d => d.IngredientName)];
            foreach (var item in model.ListItem)
            {
                var d = decreases.FirstOrDefault(x => x.IngredientId == item.IngredientId);
                item.ExcessQuantity = d != null && d.OnIssueQuantity - d.NeedQuantity > eps ? d.OnIssueQuantity - d.NeedQuantity : 0m;
            }

            // KHO-FIX-2.2: lần ghi sổ xuất ca gần nhất (dải xanh + Hủy lần xuất này – MaterialIssue/CancelShift kiểm lại ở máy chủ).
            var postedIds = ownLines.Where(l => l.Status == MaterialIssueStatus.Issued && l.IssueKind == MaterialIssueKind.Shift).Select(l => l.IssueId).Distinct().ToList();
            if (postedIds.Count != 0)
            {
                var posted = await db.MaterialIssue.AsNoTracking().Where(i => postedIds.Contains(i.Id)).ToListAsync();
                var last = posted.OrderByDescending(i => i.ModifiedDate ?? i.IssueDate).First();
                var names = await CommonAccess.UserNamesAsync(db, [last.ModifiedBy]);
                string? blocked = null;
                foreach (var i in posted)
                {
                    blocked ??= await MaterialIssueService.CancelBlockedAsync(db, i);
                }
                string? plan = last.ProductionPlanId is { } lp ? planNos.GetValueOrDefault(lp) : null;
                model.LastPosted = new WarehouseKitchenOutPostedModel
                {
                    Tag = ProductionPlanService.ShiftIssueTag(plan, last.ShiftCode), PostedAt = last.ModifiedDate ?? last.IssueDate,
                    PostedByName = last.ModifiedBy is { } mb ? names.GetValueOrDefault(mb) : null, IssueCount = posted.Count,
                    ItemCount = ownLines.Where(l => postedIds.Contains(l.IssueId) && l.Quantity > 0).Select(l => (l.WarehouseId, l.IngredientId)).Distinct().Count(),
                    KitchenReceived = posted.Any(i => i.KitchenReceivedDate != null), CancelBlockedReason = blocked,
                };
            }
        }
    }
}
