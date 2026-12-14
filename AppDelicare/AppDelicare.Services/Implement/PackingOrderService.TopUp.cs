#nullable enable
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// UAT-FULL-2 (E18): ô điểm giao × món còn "chờ" dù món đã đủ mẻ (đơn nhỏ bị làm tròn 0 phần khi chia từng mẻ) → khi bấm "Xong món này" / "Xong điểm giao",
    /// chuyển phần dư của đơn được chia thừa (lệnh chia còn Kế hoạch, chưa đóng gói) sang đơn thiếu: giảm lệnh cũ, lập lệnh mới cùng mẻ cho đơn thiếu.
    /// Không có phần dư chưa đóng gói → giữ "chờ" (thiếu thật). Không bảng / cột mới.
    /// </summary>
    public partial class PackingOrderService
    {
        /// <summary>Lấp ô chờ của <paramref name="cell"/> từ lệnh chia thừa cùng món / ca – true khi đã chuyển được phần.</summary>
        private async Task<bool> TopUpAsync(DatabaseContext db, DateTime day, PackingReadiness.Cell cell)
        {
            var states = await PackingReadiness.DishStatesAsync(db, day);
            if (!states.TryGetValue((cell.DishId, cell.ShiftId), out var st) || !st.Ready)
            {
                return false;
            }
            var demand = (await PackingReadiness.CellsAsync(db, _rules, day)).Where(c => c.DishId == cell.DishId && c.ShiftId == cell.ShiftId)
                .GroupBy(c => c.OrderId).ToDictionary(g => g.Key, g => g.Sum(c => c.Quantity));
            var orderIds = demand.Keys.ToList();
            var packs = await (from p in db.PackingOrder.AsNoTracking()
                               join b in db.ProductionBatch.AsNoTracking() on p.ProductionBatchId equals b.Id
                               join po in db.ProductionOrder.AsNoTracking() on b.ProductionOrderId equals po.Id
                               where !p.IsDeleted && p.OrderId != null && orderIds.Contains(p.OrderId.Value) && b.DishId == cell.DishId && po.ShiftId == cell.ShiftId
                                     && PackingOrderStatus.Active.Contains(p.Status!)
                               select new { p.Id, OrderId = p.OrderId!.Value, p.Status, Qty = p.PlannedQty ?? 0m, p.ProductionBatchId }).ToListAsync();
            var given = packs.GroupBy(p => p.OrderId).ToDictionary(g => g.Key, g => g.Sum(p => p.Qty));
            decimal deficit = demand.GetValueOrDefault(cell.OrderId) - given.GetValueOrDefault(cell.OrderId);
            bool whole = packs.All(p => p.Qty == Math.Floor(p.Qty));
            if (whole)
            {
                deficit = Math.Ceiling(deficit);
            }
            if (deficit <= 0)
            {
                return false;
            }
            var target = await db.Order.AsNoTracking().FirstAsync(o => o.Id == cell.OrderId);
            DateTime now = _clock.Now;
            var moves = new List<(Guid BatchId, decimal Qty, string From)>();
            foreach (var donor in given.Where(g => g.Key != cell.OrderId).Select(g => (g.Key, Surplus: g.Value - demand.GetValueOrDefault(g.Key))).Where(x => x.Surplus > 0).OrderByDescending(x => x.Surplus))
            {
                decimal surplus = whole ? Math.Floor(donor.Surplus) : donor.Surplus;
                foreach (var p in packs.Where(x => x.OrderId == donor.Key && x.Status == PackingOrderStatus.Planned).OrderByDescending(x => x.Qty))
                {
                    decimal take = Math.Min(Math.Min(deficit, surplus), p.Qty);
                    if (take <= 0)
                    {
                        break;
                    }
                    var tracked = _unitOfWork.PackingOrderRepository.GetSingle(x => x.Id == p.Id && !x.IsDeleted)!;
                    tracked.PlannedQty = (tracked.PlannedQty ?? 0m) - take;
                    if (tracked.PlannedQty <= 0)
                    {
                        tracked.Status = PackingOrderStatus.Cancelled;
                    }
                    tracked.Note = Trim($"{tracked.Note} – chuyển {DeliveryRules.Num(take)} phần sang đơn {target.OrderNumber ?? target.OrderNo} (đơn nhỏ chưa được chia) {now:dd/MM HH:mm}");
                    _unitOfWork.PackingOrderRepository.Update(tracked);
                    moves.Add((p.ProductionBatchId, take, Number(tracked)));
                    deficit -= take;
                    surplus -= take;
                    if (deficit <= 0 || surplus <= 0)
                    {
                        break;
                    }
                }
                if (deficit <= 0)
                {
                    break;
                }
            }
            if (moves.Count == 0)
            {
                return false;
            }
            await _unitOfWork.PackingOrderRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            foreach (var m in moves)
            {
                var batch = await db.ProductionBatch.AsNoTracking().FirstAsync(b => b.Id == m.BatchId);
                NewPackingOrder(await _documentNumberService.NextAsync(DocumentKind.PackingOrder, now), batch, target, m.Qty, now, $"chuyển từ lệnh {m.From} (đơn được chia thừa)");
                await _unitOfWork.PackingOrderRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
            }
            db.ChangeTracker.Clear();
            return true;
        }

        private static string Trim(string s) => s.Length <= 500 ? s : s[^500..];
    }
}
