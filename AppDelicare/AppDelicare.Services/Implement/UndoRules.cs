using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHO-3.2 (D-182 b, e): Hoàn tác thay hộp "Bạn chắc chắn?" khi ghi sổ. Dùng chung cho mọi API Undo:
    /// <list type="bullet">
    /// <item>chỉ trong <c>Ui:UndoSeconds</c> + 20 giây trễ mạng tính từ giờ ghi (so cùng đồng hồ DbContext đóng dấu CreatedDate / ModifiedDate);</item>
    /// <item>chỉ người vừa thao tác (admin cũng chỉ hoàn tác việc của mình – không hoàn tác hộ);</item>
    /// <item>chưa có bước sau: lô / mã hàng của các bút toán chưa có bút toán nào khác ghi sau;</item>
    /// <item>sổ kho chỉ ghi thêm: đảo từng bút toán bằng <see cref="IInventoryLedgerService.ReverseAsync"/>.</item>
    /// </list>
    /// </summary>
    public static class UndoRules
    {
        public const string Reason = "Hoàn tác ngay sau thao tác";

        public static bool InWindow(DateTime? stamped, UiRulesOptions ui)
            => stamped is { } s && (DateTime.Now - s).TotalSeconds <= Math.Max(ui.UndoSeconds, 0) + UiRulesOptions.UndoGraceSeconds;

        /// <summary>Lỗi chung (rỗng = được hoàn tác): quá giờ / không phải người thao tác.</summary>
        public static string Check(DateTime? stamped, Guid? doneBy, Guid actor, UiRulesOptions ui)
        {
            if (doneBy != actor)
            {
                return ConstantHelper.Message.UndoNotOwner;
            }
            return InWindow(stamped, ui) ? string.Empty : string.Format(ConstantHelper.Message.UndoExpired, Math.Max(ui.UndoSeconds, 0));
        }

        /// <summary>Bút toán của chứng từ chưa bị đảo.</summary>
        public static async Task<List<InventoryTransaction>> OpenRowsAsync(DatabaseContext db, string referenceType, Guid referenceId, DateTime? since = null)
        {
            var rows = await db.InventoryTransaction.AsNoTracking()
                .Where(t => !t.IsDeleted && t.ReferenceType == referenceType && t.ReferenceId == referenceId && (since == null || t.CreatedDate >= since)).ToListAsync();
            var ids = rows.Select(r => r.Id).ToList();
            var reversed = await db.InventoryTransaction.AsNoTracking()
                .Where(t => !t.IsDeleted && t.ReferenceType == InventoryLedgerService.ReversalReferenceType && t.ReferenceId != null && ids.Contains(t.ReferenceId.Value))
                .Select(t => t.ReferenceId!.Value).ToListAsync();
            return [.. rows.Where(r => !reversed.Contains(r.Id))];
        }

        /// <summary>Có bút toán khác (không thuộc <paramref name="rows"/>) ghi sau trên cùng lô / cùng mã hàng không lô ở cùng kho → đã có bước sau.</summary>
        public static async Task<bool> HasLaterMovementAsync(DatabaseContext db, IReadOnlyCollection<InventoryTransaction> rows)
        {
            if (rows.Count == 0)
            {
                return false;
            }
            var own = rows.Select(r => r.Id).ToList();
            DateTime first = rows.Min(r => r.CreatedDate);
            var lotIds = rows.Select(r => r.MaterialLotId ?? r.LotId).Where(l => l != null).Select(l => l!.Value).Distinct().ToList();
            if (lotIds.Count != 0 && await db.InventoryTransaction.AsNoTracking().AnyAsync(t => !t.IsDeleted && !own.Contains(t.Id) && t.CreatedDate >= first
                    && ((t.MaterialLotId != null && lotIds.Contains(t.MaterialLotId.Value)) || (t.LotId != null && lotIds.Contains(t.LotId.Value)))))
            {
                return true;
            }
            foreach (var r in rows.Where(r => (r.MaterialLotId ?? r.LotId) == null).Select(r => new { r.WarehouseId, r.IngredientId }).Distinct())
            {
                if (await db.InventoryTransaction.AsNoTracking().AnyAsync(t => !t.IsDeleted && !own.Contains(t.Id) && t.CreatedDate >= first
                        && t.WarehouseId == r.WarehouseId && t.IngredientId == r.IngredientId && t.MaterialLotId == null && t.LotId == null))
                {
                    return true;
                }
            }
            return false;
        }

        public static async Task ReverseAllAsync(IInventoryLedgerService ledger, IEnumerable<InventoryTransaction> rows, string? reason = null)
        {
            foreach (var r in rows.OrderByDescending(r => r.CreatedDate))
            {
                await ledger.ReverseAsync(r.Id, reason ?? Reason);
            }
        }
    }
}
