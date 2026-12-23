#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHO-2.3 (D-164 k): "Chờ in tem" – lô còn tồn chưa in tem (<c>LabelPrintedAt</c> null; lô có trước KHO-2.1 đã đánh dấu đã in) và lô đã in hôm nay,
    /// nhóm theo phiên (phiếu nhận hàng · lần nhập sau sơ chế · kho bảo quản), lọc kho / nguồn / nguyên liệu; phạm vi nhà máy (<see cref="WarehouseScope"/>).
    /// In loạt dùng <see cref="PrintLabels"/> (một PDF) – in xong ghi <c>LabelPrintedAt</c> (lần đầu) + cộng <c>LabelPrintCount</c>; in lại cộng tiếp.
    /// </summary>
    public partial class MaterialLotService
    {
        public const string LabelSourceReceipt = "RECEIPT", LabelSourcePrep = "PREP", LabelSourceKitchen = "KSTORE", LabelSourceOther = "OTHER";
        private static readonly Dictionary<string, string> LabelSourceNames = new()
        {
            [LabelSourceReceipt] = "Nhận hàng", [LabelSourcePrep] = "Sau sơ chế", [LabelSourceKitchen] = "Kho bảo quản", [LabelSourceOther] = "Khác",
        };

        /// <summary>Số lô chờ in tem trong phạm vi người dùng (Kho hôm nay nhắc "Còn X tem chưa in").</summary>
        public async Task<int> CountLabelPendingAsync(Guid userId)
        {
            var db = _unitOfWork.DbContext;
            var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
            var lots = await db.MaterialLot.AsNoTracking().Where(l => !l.IsDeleted && l.LabelPrintedAt == null).Select(l => l.Id).ToListAsync();
            if (lots.Count == 0)
            {
                return 0;
            }
            var stocked = WarehouseScope.Apply(db.InventoryBalance.AsNoTracking().Where(b => !b.IsDeleted && b.OnHandQuantity > 0 && b.MaterialLotId != null && lots.Contains(b.MaterialLotId.Value)),
                allowed, b => b.WarehouseId);
            return await stocked.Select(b => b.MaterialLotId).Distinct().CountAsync();
        }

        public async Task<IResult<LabelQueueModel>> GetLabelQueue(string? tab, string? source, Guid? warehouseId, string? keyword)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                Guid userId = _currentActor.RequireActor().UserId;
                var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
                DateTime today = _clock.Today, tomorrow = today.AddDays(1);
                bool printedTab = string.Equals(tab, "printed", StringComparison.OrdinalIgnoreCase);

                var pendingIds = await db.MaterialLot.AsNoTracking().Where(l => !l.IsDeleted && l.LabelPrintedAt == null).Select(l => l.Id).ToListAsync();
                var printedIds = await db.MaterialLot.AsNoTracking().Where(l => !l.IsDeleted && l.LabelPrintedAt >= today && l.LabelPrintedAt < tomorrow).Select(l => l.Id).ToListAsync();
                var all = pendingIds.Concat(printedIds).Distinct().ToList();
                var balances = await WarehouseScope.Apply(db.InventoryBalance.AsNoTracking().Where(b => !b.IsDeleted && b.MaterialLotId != null && all.Contains(b.MaterialLotId.Value)), allowed, b => b.WarehouseId)
                    .Select(b => new { Lot = b.MaterialLotId!.Value, b.WarehouseId, b.OnHandQuantity, b.UnitId }).ToListAsync();
                // Chờ in: còn tồn trong phạm vi. Đã in hôm nay: có dòng tồn trong phạm vi (kể cả đã xuất hết) hoặc người xem thấy mọi kho.
                var pendingSet = balances.Where(b => b.OnHandQuantity > 0).Select(b => b.Lot).ToHashSet();
                pendingSet.IntersectWith(pendingIds);
                var printedSet = printedIds.Where(id => allowed == null || balances.Any(b => b.Lot == id)).ToHashSet();
                var ids = (printedTab ? printedSet : pendingSet).ToList();

                var lots = await db.MaterialLot.AsNoTracking().Where(l => ids.Contains(l.Id)).ToListAsync();
                var whIds = balances.Select(b => b.WarehouseId).Distinct().ToList();
                var whs = await db.Warehouse.AsNoTracking().Where(w => whIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => new { w.Name, w.Code, w.WarehouseType });
                var ingIds = lots.Select(l => l.IngredientId).Distinct().ToList();
                var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name ?? i.Code);
                var unitIds = balances.Select(b => b.UnitId).Distinct().ToList();
                var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
                var prepOut = await db.PrepOrder.AsNoTracking().Where(p => !p.IsDeleted && p.OutputLotId != null && ids.Contains(p.OutputLotId.Value))
                    .Select(p => new { Lot = p.OutputLotId!.Value, p.PostedAt, p.PrepOrderNumber }).ToListAsync();
                var prepOf = prepOut.GroupBy(p => p.Lot).ToDictionary(g => g.Key, g => g.First());
                var grlIds = lots.Where(l => l.GoodsReceiptLineId != null).Select(l => l.GoodsReceiptLineId!.Value).Distinct().ToList();
                var grl = await db.GoodsReceiptLine.AsNoTracking().Where(g => grlIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id, g => g.GoodsReceiptId);
                // XNK-1.6 (D-218 n): số tem điền sẵn = số kiện (LotLabelRenderer.PackCount).
                var packCopies = await LabelPackCopiesAsync(db, lots);
                var grIds = grl.Values.Distinct().ToList();
                var grs = await db.GoodsReceipt.AsNoTracking().Where(r => grIds.Contains(r.Id))
                    .Select(r => new { r.Id, No = r.ReceiptNumber ?? r.ReceiptNo, r.SupplierId, r.ReceiptDate, r.CreatedDate }).ToDictionaryAsync(r => r.Id);
                var supIds = grs.Values.Select(r => r.SupplierId).Distinct().ToList();
                var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code);
                var creators = lots.Where(l => l.CreatedBy != null).Select(l => l.CreatedBy!.Value).Distinct().ToList();
                var names = await (from u in db.User.AsNoTracking()
                                   join p in db.Person.AsNoTracking() on u.PersonId equals p.Id into pj
                                   from p in pj.DefaultIfEmpty()
                                   where creators.Contains(u.Id)
                                   select new { u.Id, Name = p != null ? p.FullName : u.UserName }).ToDictionaryAsync(x => x.Id, x => x.Name);

                var rows = new List<(string Source, string GroupKey, string GroupName, DateTime At, LabelQueueItemModel Item)>();
                foreach (var l in lots)
                {
                    var stock = balances.Where(b => b.Lot == l.Id).ToList();
                    var main = stock.OrderByDescending(b => b.OnHandQuantity).FirstOrDefault();
                    var wh = main != null ? whs.GetValueOrDefault(main.WarehouseId) : null;
                    string src; string key; string name; DateTime at;
                    if (prepOf.TryGetValue(l.Id, out var po))
                    {
                        at = po.PostedAt ?? l.CreatedDate;
                        src = LabelSourcePrep; key = "prep:" + at.ToString("yyyyMMddHHmm"); name = $"Sau sơ chế · {at:HH:mm}";
                    }
                    else if (string.Equals(wh?.WarehouseType, WarehouseTodayService.KitchenStoreType, StringComparison.OrdinalIgnoreCase))
                    {
                        at = l.CreatedDate;
                        src = LabelSourceKitchen; key = "ks:" + main!.WarehouseId + ":" + at.ToString("yyyyMMddHH"); name = $"Kho bảo quản · {wh!.Name ?? wh.Code} · {at:HH:mm}";
                    }
                    else if (l.GoodsReceiptLineId is { } gl && grl.TryGetValue(gl, out var grId) && grs.TryGetValue(grId, out var gr))
                    {
                        at = gr.CreatedDate;
                        src = LabelSourceReceipt; key = "gr:" + gr.Id; name = $"Nhận hàng · {sups.GetValueOrDefault(gr.SupplierId) ?? "NCC"} · {gr.No} · {at:HH:mm}";
                    }
                    else
                    {
                        at = l.CreatedDate;
                        src = LabelSourceOther; key = "ot:" + at.ToString("yyyyMMdd"); name = $"Khác · {at:dd/MM}";
                    }
                    rows.Add((src, key, name, at, new LabelQueueItemModel
                    {
                        MaterialLotId = l.Id, LotNumber = LotCodeRules.LotNumberOf(l), IngredientId = l.IngredientId, IngredientName = ings.GetValueOrDefault(l.IngredientId),
                        WarehouseName = wh?.Name ?? wh?.Code, Quantity = stock.Sum(b => b.OnHandQuantity), UnitName = main != null ? units.GetValueOrDefault(main.UnitId) : null,
                        CreatedByName = l.CreatedBy is { } cb ? names.GetValueOrDefault(cb) : null, CreatedDate = l.CreatedDate,
                        LabelPrintedAt = l.LabelPrintedAt, LabelPrintCount = l.LabelPrintCount, SuggestedCopies = packCopies.GetValueOrDefault(l.Id, 1),
                    }));
                }

                var model = new LabelQueueModel
                {
                    Tab = printedTab ? "printed" : "pending", PendingCount = pendingSet.Count, PrintedTodayCount = printedSet.Count, MaxLabels = Math.Max(1, _rules.LotLabel.MaxLabels),
                    ListSource = [.. LabelSourceNames.Select(kv => new LabelQueueSourceModel { Code = kv.Key, Name = kv.Value, Count = rows.Count(r => r.Source == kv.Key) }).Where(s => s.Count > 0)],
                };
                string? q = keyword?.Trim();
                var shown = rows.Where(r => string.IsNullOrEmpty(source) || source == "all" || r.Source == source)
                    .Where(r => warehouseId == null || balances.Any(b => b.Lot == r.Item.MaterialLotId && b.WarehouseId == warehouseId))
                    .Where(r => string.IsNullOrEmpty(q) || new[] { r.Item.LotNumber, r.Item.IngredientName, r.GroupName }.Any(s => s != null && s.Contains(q, StringComparison.OrdinalIgnoreCase)));
                model.ListGroup = [.. shown.GroupBy(r => r.GroupKey).Select(g => new LabelQueueGroupModel
                {
                    Key = g.Key, Name = g.First().GroupName, Source = g.First().Source, At = g.Min(x => x.At),
                    ListItem = [.. g.Select(x => x.Item).OrderBy(i => i.IngredientName).ThenBy(i => i.LotNumber)],
                }).OrderByDescending(g => g.At)];
                return Result<LabelQueueModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetLabelQueue: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Ghi đã in: lần đầu đặt <c>LabelPrintedAt</c>, mỗi lần in cộng <c>LabelPrintCount</c> (AuditChange tự động).</summary>
        private async Task MarkPrintedAsync(IEnumerable<LotLabelItemRequest> items, IReadOnlyDictionary<Guid, decimal>? packs = null)
        {
            var copies = items.GroupBy(i => i.MaterialLotId).ToDictionary(g => g.Key, g => g.Sum(x => x.Copies));
            var ids = copies.Keys.ToList();
            var db = _unitOfWork.DbContext;
            var lots = await db.MaterialLot.Where(l => ids.Contains(l.Id)).ToListAsync();
            DateTime now = _clock.Now;
            foreach (var l in lots)
            {
                l.LabelPrintedAt ??= now;
                l.LabelPrintCount += copies[l.Id];
                // LOTX-1 (D-197 f, GAP-LOTX-1): lần in đầu có nhiều tem → ghi số / kiện vào ghi chú lô (thẻ [KIEN:x]) – biết bao dở khi xuất lẻ.
                if (packs != null && packs.TryGetValue(l.Id, out var pack) && LotPackRules.PackSize(l.Note) == null)
                {
                    l.Note = LotPackRules.WithPackSize(l.Note, pack);
                }
            }
            await db.SaveChangesAsync();
        }
    }
}
