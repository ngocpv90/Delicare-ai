#nullable enable
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// NAP-1.5 (D-222): đường đi của hàng thô cần sơ chế có trong tồn đầu kỳ khi Prep:Mode = FULL. Lô này không có phiếu nhận nên luồng giao sơ chế theo dòng phiếu
    /// nhận không thấy, trong khi tồn bị chặn xuất ("Đang nhập – sơ chế"). Lớp này tìm phần còn chờ giao theo lô + kho; Kho giao bằng nút Giao sơ chế như hàng mới nhận.
    /// </summary>
    public static class OpeningPrepRules
    {
        public const string SourceName = "Tồn đầu kỳ";

        public sealed record Item(MaterialLot Lot, Guid WarehouseId, decimal Quantity);

        /// <summary>Id các lô thô đầu kỳ thuộc luồng sơ chế (nhận từ ngày bật FULL, hoặc mọi lô khi chưa khai ngày).</summary>
        public static async Task<List<MaterialLot>> LotsAsync(DatabaseContext db, PrepRulesOptions prep, IReadOnlyCollection<Guid>? lotIds = null)
        {
            var ids = await db.InventoryTransaction.AsNoTracking().Where(t => !t.IsDeleted && t.ReferenceType == InventoryOpeningRules.ReferenceType && t.MaterialLotId != null)
                .Select(t => t.MaterialLotId!.Value).Distinct().ToListAsync();
            if (lotIds != null) ids = [.. ids.Intersect(lotIds)];
            if (ids.Count == 0) return [];
            var intake = await InventoryLotRules.IntakeIngredientIdsAsync(db);
            DateTime? since = prep.IsFull ? prep.FullSince?.Date : null;
            return [.. (await db.MaterialLot.AsNoTracking().Where(m => ids.Contains(m.Id) && !m.IsDeleted).ToListAsync())
                .Where(m => intake.Contains(m.IngredientId) && (since == null || m.ReceivedDate >= since))];
        }

        /// <summary>Phần còn chờ giao = tồn của lô trong kho − số đang nằm ở phiếu sơ chế Nháp (giao một phần thì phần còn lại vẫn hiện).</summary>
        public static async Task<List<Item>> PendingAsync(DatabaseContext db, IReadOnlyCollection<MaterialLot> lots, decimal dust, Guid? warehouseId = null)
        {
            var ids = lots.Select(l => l.Id).ToList();
            if (ids.Count == 0) return [];
            var stock = await db.InventoryBalance.AsNoTracking().Where(b => !b.IsDeleted && b.MaterialLotId != null && ids.Contains(b.MaterialLotId.Value) && (warehouseId == null || b.WarehouseId == warehouseId))
                .GroupBy(b => new { b.WarehouseId, Lot = b.MaterialLotId!.Value }).Select(g => new { g.Key.WarehouseId, g.Key.Lot, Qty = g.Sum(b => b.OnHandQuantity) }).ToListAsync();
            var given = (await (from l in db.PrepOrderLine.AsNoTracking()
                                join p in db.PrepOrder.AsNoTracking() on l.PrepOrderId equals p.Id
                                where !l.IsDeleted && !p.IsDeleted && p.Status == PrepOrderStatus.Draft && p.WarehouseId != null && l.LotId != null && ids.Contains(l.LotId.Value)
                                select new { WarehouseId = p.WarehouseId!.Value, Lot = l.LotId!.Value, l.InputQuantity }).ToListAsync())
                .GroupBy(x => (x.WarehouseId, x.Lot)).ToDictionary(g => g.Key, g => g.Sum(x => x.InputQuantity));
            var byId = lots.ToDictionary(l => l.Id);
            return [.. stock.Select(s => new Item(byId[s.Lot], s.WarehouseId, s.Qty - given.GetValueOrDefault((s.WarehouseId, s.Lot)))).Where(x => x.Quantity > dust)];
        }
    }
}
