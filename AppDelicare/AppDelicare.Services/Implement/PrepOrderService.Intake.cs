using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHO-3 (D-182 c): giao sơ chế là một phần của nhập hàng – tự giao khi phiếu nhận ghi sổ (lưu tự đạt / QA Đạt), trừ dòng Kho bỏ tích "Giao sơ chế"
    /// (<see cref="PrepHoldLog"/>); hàng để lại giao sau bằng <see cref="GiveLines"/> (nút trên dòng / chọn nhiều / quét tem).
    /// </summary>
    public partial class PrepOrderService
    {
        public async Task<IResult<PrepSendResultModel>?> GiveAfterReceiptPost(Guid goodsReceiptId)
        {
            if (!_rules.Prep.IsFull) // KHO-3: tự giao chỉ ở FULL; MEASURE giữ nút Giao sơ chế tay
            {
                return null;
            }
            var db = _unitOfWork.DbContext;
            var ids = await PendingLineIdsAsync(db, [goodsReceiptId]);
            var held = await PrepHoldLog.HeldAsync(db, ids);
            ids = [.. ids.Where(id => !held.Contains(id))];
            if (ids.Count == 0)
            {
                return null;
            }
            try
            {
                return await CreateFromReceipt(new GoodsReceiptSendToPrepRequest { Id = goodsReceiptId, ListGoodsReceiptLineId = ids });
            }
            catch (Exception ex)
            {
                // Phiếu nhận đã ghi sổ – giao sơ chế lỗi không làm hỏng lần nhận: Kho giao lại bằng nút trên dòng.
                Log.Error(string.Concat("[", GetType().Name, "]", " GiveAfterReceiptPost: ", ex.ToString()));
                return null;
            }
        }

        public async Task<IResult<PrepSendResultModel>> GiveLines(PrepGiveLinesRequest request)
        {
            if (!_rules.Prep.Enabled)
            {
                return Result<PrepSendResultModel>.Fail(ConstantHelper.Message.PrepModeOff);
            }
            var db = _unitOfWork.DbContext;
            var lineIds = (request.ListGoodsReceiptLineId ?? []).ToHashSet();
            var lotIds = (request.ListMaterialLotId ?? []).Distinct().ToList();
            if (lotIds.Count > 0)
            {
                var fromLots = await db.GoodsReceiptLine.AsNoTracking().Where(l => !l.IsDeleted && l.LotId != null && lotIds.Contains(l.LotId.Value)).Select(l => l.Id).ToListAsync();
                lineIds.UnionWith(fromLots);
            }
            // NAP-1.5: lô thô của tồn đầu kỳ không có dòng phiếu nhận → giao thẳng theo lô.
            var openingIds = lotIds.Count == 0 ? [] : (await OpeningPrepRules.LotsAsync(db, _rules.Prep, lotIds)).Select(l => l.Id).ToList();
            var receipts = await db.GoodsReceiptLine.AsNoTracking().Where(l => lineIds.Contains(l.Id)).Select(l => new { l.Id, l.GoodsReceiptId }).ToListAsync();
            var pending = (await PendingLineIdsAsync(db, [.. receipts.Select(r => r.GoodsReceiptId).Distinct()])).ToHashSet();
            // KHO-FIX-1.3: dòng được chọn mà lô đã hết tồn → nêu đúng lý do (bút toán đã trừ) thay cho "không có gì để giao".
            var notPending = receipts.Where(r => !pending.Contains(r.Id)).Select(r => r.Id).ToList();
            if (notPending.Count > 0 && !receipts.Any(r => pending.Contains(r.Id)))
            {
                var empty = await (from l in db.GoodsReceiptLine.AsNoTracking()
                                   join r in db.GoodsReceipt.AsNoTracking() on l.GoodsReceiptId equals r.Id
                                   join m in db.MaterialLot.AsNoTracking() on l.LotId equals m.Id
                                   join i in db.Ingredient.AsNoTracking() on l.IngredientId equals i.Id
                                   where notPending.Contains(l.Id) && l.AcceptedQuantity > ReceivingService.DefaultRules.RoundingQuantity
                                       && !db.PrepOrderLine.Any(pl => pl.GoodsReceiptLineId == l.Id && !pl.IsDeleted && db.PrepOrder.Any(po => po.Id == pl.PrepOrderId && !po.IsDeleted && po.Status != PrepOrderStatus.Cancelled))
                                       && (db.InventoryBalance.Where(b => !b.IsDeleted && b.MaterialLotId == l.LotId && b.WarehouseId == r.WarehouseId).Sum(b => (decimal?)b.OnHandQuantity) ?? 0m) <= ReceivingService.DefaultRules.RoundingQuantity
                                   select new { r.WarehouseId, LotId = m.Id, No = m.LotNumber ?? m.LotNo, i.Name }).FirstOrDefaultAsync();
                if (empty != null)
                {
                    string why = await InventoryLotRules.LastOutWhyAsync(db, empty.WarehouseId, empty.LotId) ?? ConstantHelper.Message.PrepLotNoStockWhyUnknown;
                    return Result<PrepSendResultModel>.Fail(string.Format(ConstantHelper.Message.PrepLotNoStockGive, empty.No, empty.Name, why));
                }
            }
            var model = new PrepSendResultModel();
            foreach (var g in receipts.Where(r => pending.Contains(r.Id)).GroupBy(r => r.GoodsReceiptId))
            {
                var r = await CreateFromReceipt(new GoodsReceiptSendToPrepRequest { Id = g.Key, ListGoodsReceiptLineId = [.. g.Select(x => x.Id)] });
                if (r.ResponseCode != 200 || r.Data == null)
                {
                    return r;
                }
                model.LineCount += r.Data.LineCount;
                foreach (var (id, i) in r.Data.ListPrepOrderId.Select((id, i) => (id, i)).Where(x => !model.ListPrepOrderId.Contains(x.id)))
                {
                    model.ListPrepOrderId.Add(id);
                    model.ListPrepOrderNumber.Add(r.Data.ListPrepOrderNumber[i]);
                }
            }
            if (openingIds.Count > 0)
            {
                var r = await CreateFromOpeningLots(openingIds);
                if (r.ResponseCode != 200 || r.Data == null)
                {
                    return r;
                }
                model.LineCount += r.Data.LineCount;
                foreach (var (id, i) in r.Data.ListPrepOrderId.Select((id, i) => (id, i)).Where(x => !model.ListPrepOrderId.Contains(x.id)))
                {
                    model.ListPrepOrderId.Add(id);
                    model.ListPrepOrderNumber.Add(r.Data.ListPrepOrderNumber[i]);
                }
            }
            return model.LineCount == 0
                ? Result<PrepSendResultModel>.Fail(ConstantHelper.Message.PrepGiveNothing)
                : Result<PrepSendResultModel>.Success(model, string.Format(ConstantHelper.Message.PrepSent, model.LineCount, string.Join(", ", model.ListPrepOrderNumber)));
        }

        /// <summary>Dòng phiếu nhận (đã ghi sổ) chờ giao sơ chế: mã thô cần sơ chế có mã sơ chế, có lô, số đạt &gt; 0, chưa nằm trong phiếu sơ chế chưa hủy.</summary>
        internal static async Task<List<Guid>> PendingLineIdsAsync(DatabaseContext db, IReadOnlyCollection<Guid> receiptIds)
        {
            var intake = await InventoryLotRules.IntakeIngredientIdsAsync(db);
            decimal dust = ReceivingService.DefaultRules.RoundingQuantity; // PREP-2.1: dòng số lẻ không giao sơ chế
            var sent = from pl in db.PrepOrderLine
                       join po in db.PrepOrder on pl.PrepOrderId equals po.Id
                       where !pl.IsDeleted && !po.IsDeleted && po.Status != PrepOrderStatus.Cancelled && pl.GoodsReceiptLineId != null
                       select pl.GoodsReceiptLineId!.Value;
            var rows = await (from l in db.GoodsReceiptLine.AsNoTracking()
                              join r in db.GoodsReceipt.AsNoTracking() on l.GoodsReceiptId equals r.Id
                              where receiptIds.Contains(r.Id) && !l.IsDeleted && !r.IsDeleted && r.Status == GoodsReceiptStatus.Posted
                                  && l.LotId != null && l.AcceptedQuantity > dust && !sent.Contains(l.Id)
                                  // KHO-FIX-1.3: lô còn tồn ở kho nhận (lô đã bị hủy / xuất hết không quay lại hàng chờ giao).
                                  && db.InventoryBalance.Where(b => !b.IsDeleted && b.MaterialLotId == l.LotId && b.WarehouseId == r.WarehouseId).Sum(b => (decimal?)b.OnHandQuantity) > dust
                              select new { l.Id, l.IngredientId }).ToListAsync();
            return [.. rows.Where(r => intake.Contains(r.IngredientId)).Select(r => r.Id)];
        }
    }

    /// <summary>
    /// KHO-3 (D-182 c): Kho bỏ tích "Giao sơ chế" ở dòng có QA (để lại, vd. đông lạnh dự trữ) – ý định phải giữ tới lúc QA Đạt.
    /// GAP-COL-1 (D-182 q – anh duyệt 12/12/2026): cột <c>GoodsReceiptLine.PrepHeld</c> (bit, 0 = giao sơ chế như mặc định) là nguồn tính;
    /// nhật ký <c>AuditChange</c> (EntityName "GoodsReceiptLine", Action <see cref="Action"/>) giữ để tra lại ai / lúc nào để lại.
    /// </summary>
    public static class PrepHoldLog
    {
        public const string Entity = "GoodsReceiptLine", Action = "PrepHold";

        public static async Task AddAsync(DatabaseContext db, IEnumerable<Guid> lineIds, Guid? userId, DateTime now)
        {
            var ids = lineIds.Distinct().ToList();
            foreach (var line in await db.GoodsReceiptLine.Where(l => ids.Contains(l.Id)).ToListAsync())
            {
                line.PrepHeld = true;
            }
            foreach (var id in ids)
            {
                db.AuditChange.Add(new AuditChange
                {
                    Id = Guid.NewGuid(), IdChange = id, EntityName = Entity, Action = Action,
                    Changes = "- Kho để lại, chưa giao sơ chế (bỏ tích Giao sơ chế khi nhận hàng)",
                    CreatedDate = now, CreatedBy = userId, IsDeleted = false,
                });
            }
        }

        public static async Task<HashSet<Guid>> HeldAsync(DatabaseContext db, IReadOnlyCollection<Guid> lineIds)
        {
            if (lineIds.Count == 0)
            {
                return [];
            }
            var ids = await db.GoodsReceiptLine.AsNoTracking().Where(l => l.PrepHeld && lineIds.Contains(l.Id)).Select(l => l.Id).ToListAsync();
            return [.. ids];
        }
    }
}
