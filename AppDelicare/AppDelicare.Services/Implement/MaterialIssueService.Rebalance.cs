using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// WH2-E15-1 (UAT-FULL-2): phiếu xuất Nháp lập từ hôm trước (phiếu ca khi ra lệnh) giữ phân bổ lô cũ – tới lúc ghi sổ lô đó có thể đã
    /// thiếu khả dụng (giữ chỗ cho kế hoạch khác, đã xuất ở phiếu khác). Trước khi kiểm tồn, phần thiếu của lô được chuyển sang lô khả dụng
    /// khác của cùng nguyên liệu / kho / đơn vị theo FEFO / FIFO (tách dòng như Quét lô). Lô bị chặn (hết hạn, QC, tạm giữ) giữ nguyên để
    /// báo lỗi như cũ; không có lô thay đủ thì không đổi gì. Chỉ sửa dòng phiếu Nháp – không bảng / cột mới.
    /// </summary>
    public partial class MaterialIssueService
    {
        /// <summary>Trả các câu "Đổi lô …" đã làm (rỗng = không đổi). Gọi trong transaction của Post, trước bước kiểm.</summary>
        private async Task<List<string>> RebalanceShortLotsAsync(DatabaseContext db, MaterialIssue issue, List<MaterialIssueLine> lines,
            IReadOnlyDictionary<Guid, decimal>? own, DateTime today)
        {
            var notes = new List<string>();
            var added = new List<MaterialIssueLine>();
            foreach (var group in lines.Where(l => l.MaterialLotId != null).GroupBy(l => (l.IngredientId, LotId: l.MaterialLotId!.Value)).ToList())
            {
                var lot = await db.MaterialLot.AsNoTracking().FirstOrDefaultAsync(x => x.Id == group.Key.LotId);
                if (lot == null || InventoryLotRules.BlockReason(lot, today) != null)
                {
                    continue;
                }
                var balances = await db.InventoryBalance.AsNoTracking()
                    .Where(b => !b.IsDeleted && b.WarehouseId == issue.WarehouseId && b.IngredientId == group.Key.IngredientId && b.MaterialLotId == group.Key.LotId)
                    .ToListAsync();
                decimal available = balances.Sum(b => Math.Max(own != null && own.TryGetValue(b.Id, out var o) ? o : b.AvailableQuantity, 0));
                decimal need = group.Sum(l => l.Quantity);
                if (available >= need)
                {
                    continue;
                }
                decimal shortage = need - available;
                Guid unitId = group.First().UnitId;
                var rows = await InventoryLotRules.LoadAsync(db, today, _rules.ExpiringLotDays, issue.WarehouseId, group.Key.IngredientId,
                    prepFull: _rules.Prep.IsFull, fullSince: _rules.Prep.FullSince, issueRules: _rules.Issue);
                if (own != null)
                {
                    foreach (var r in rows.Where(r => own.ContainsKey(r.BalanceId)))
                    {
                        r.AvailableQuantity = own[r.BalanceId];
                    }
                }
                // Lô khác của cùng nguyên liệu đã nằm trên phiếu: phần đó đã dùng; lô đang thiếu: loại khỏi gợi ý.
                var used = lines.Concat(added).Where(l => !l.IsDeleted &&  l.IngredientId == group.Key.IngredientId && l.MaterialLotId != null)
                    .GroupBy(l => l.MaterialLotId!.Value).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
                used[group.Key.LotId] = decimal.MaxValue / 4;
                bool useFefo = await InventoryLotRules.UseFefoAsync(db, issue.WarehouseId, group.Key.IngredientId);
                var suggestion = InventoryLotRules.Suggest(rows, issue.WarehouseId, group.Key.IngredientId, shortage, useFefo, used);
                if (suggestion.ShortQuantity > 0 || suggestion.ListPick.Count == 0 || suggestion.ListPick.Any(p => p.MaterialLotId == null || p.UnitId != unitId))
                {
                    continue;
                }
                // Giảm dòng của lô thiếu (dòng lớn trước), thêm dòng lô thay.
                var ids = group.Select(l => l.Id).ToList();
                var tracked = await db.MaterialIssueLine.Where(l => ids.Contains(l.Id)).ToListAsync();
                decimal cut = shortage;
                foreach (var l in tracked.OrderByDescending(l => l.Quantity))
                {
                    if (cut <= 0)
                    {
                        break;
                    }
                    decimal d = Math.Min(l.Quantity, cut);
                    l.Quantity -= d;
                    cut -= d;
                    if (l.Quantity <= 0)
                    {
                        l.IsDeleted = true;
                    }
                }
                string oldLot = lot.LotNumber ?? lot.LotNo ?? string.Empty;
                foreach (var pick in suggestion.ListPick.Where(p => p.Quantity > 0))
                {
                    string swap = $"Đổi lô {oldLot} → {pick.LotNumber} ({ProductionRules.NumVi(pick.Quantity)}) khi ghi sổ – lô cũ thiếu khả dụng";
                    var line = NewLine(issue.Id, group.Key.IngredientId, pick.MaterialLotId, pick.Quantity, unitId, swap);
                    db.MaterialIssueLine.Add(line);
                    added.Add(line);
                    notes.Add(swap);
                }
            }
            if (notes.Count != 0)
            {
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
            }
            return notes;
        }
    }
}
