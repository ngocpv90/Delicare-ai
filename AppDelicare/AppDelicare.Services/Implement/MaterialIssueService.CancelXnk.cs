using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// XNK-1.4 (làn B – D-218 j): hàm phụ trợ của <see cref="MaterialIssueService.Cancel"/> cho phiếu đã xuất –
    /// chặn khi bếp đã nhận (<c>KitchenReceivedDate</c> / số bếp nhận trên dòng) hoặc mẻ của phiếu đã nấu; hủy được thì giữ chỗ lại cho lệnh SX (ca) của phiếu.
    /// </summary>
    public partial class MaterialIssueService
    {
        /// <summary>Mẻ đã bắt đầu nấu trở đi – nguyên liệu đã vào nồi, không hủy phiếu (trả qua Giao dư).</summary>
        private static readonly string[] CookedStatuses = [ProductionBatchStatus.Cooking, ProductionBatchStatus.QcPending, ProductionBatchStatus.Passed, ProductionBatchStatus.Failed, ProductionBatchStatus.Packed];

        /// <summary>Lý do không hủy được phiếu đã xuất; null = hủy được.</summary>
        internal static async Task<string?> CancelBlockedAsync(DatabaseContext db, MaterialIssue issue)
        {
            if (issue.KitchenReceivedDate != null
                || await db.MaterialIssueLine.AsNoTracking().AnyAsync(l => l.MaterialIssueId == issue.Id && !l.IsDeleted && l.ReceivedQuantity != null))
            {
                return ConstantHelper.Message.XnkIssueCancelReceived;
            }
            if (issue.ProductionOrderId == Guid.Empty)
            {
                return null;
            }
            // Phiếu của mẻ (xuất thêm / phiếu riêng – số mẻ ở Ghi chú) → chỉ mẻ đó; phiếu theo ca / theo lệnh → mọi mẻ của lệnh.
            string? batchNumber = issue.IssueKind == MaterialIssueKind.Shift ? null : BatchOf(issue);
            bool cooked = await db.ProductionBatch.AsNoTracking().AnyAsync(b => b.ProductionOrderId == issue.ProductionOrderId && !b.IsDeleted
                && (batchNumber == null || b.BatchNumber == batchNumber || b.BatchNo == batchNumber) && b.Status != null && CookedStatuses.Contains(b.Status));
            return cooked ? ConstantHelper.Message.XnkIssueCancelCooked : null;
        }

        /// <summary>
        /// Sau khi hủy phiếu đã xuất (đã đảo bút toán): số giữ chỗ của lệnh = Số cần − số đã xuất của các phiếu còn hiệu lực (chỉ tăng, không giảm),
        /// rồi phân bổ lại tồn giữ chỗ (FEFO) – hàng vừa về tồn được giữ lại cho ca.
        /// </summary>
        private async Task RestoreReservationsAfterCancelAsync(DatabaseContext db, MaterialIssue issue)
        {
            if (issue.ProductionOrderId == Guid.Empty)
            {
                return;
            }
            var ingIds = await db.MaterialIssueLine.AsNoTracking().Where(l => l.MaterialIssueId == issue.Id && !l.IsDeleted).Select(l => l.IngredientId).Distinct().ToListAsync();
            var rows = await db.MaterialReservation
                .Where(r => !r.IsDeleted && r.ProductionOrderId == issue.ProductionOrderId && ingIds.Contains(r.IngredientId) && r.Status != MaterialReservationStatus.Released)
                .ToListAsync();
            if (rows.Count != 0)
            {
                var issued = await ReservationRules.IssuedQuantitiesAsync(db, [issue.ProductionOrderId]);
                foreach (var group in rows.GroupBy(r => (r.IngredientId, r.UnitId)))
                {
                    decimal left = issued.GetValueOrDefault((issue.ProductionOrderId, group.Key.IngredientId, group.Key.UnitId));
                    foreach (var row in group.OrderBy(r => r.CreatedDate))
                    {
                        decimal used = Math.Min(left, row.RequiredQty);
                        left -= used;
                        decimal target = Math.Max(0m, row.RequiredQty - used);
                        if (target <= row.ReservedQuantity)
                        {
                            continue;
                        }
                        row.ReservedQuantity = row.ReservedQty = target;
                        row.Status = target >= row.RequiredQty ? MaterialReservationStatus.Reserved : MaterialReservationStatus.PartiallyIssued;
                    }
                }
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
            }
            await ReservationRules.ReallocateAsync(db, ingIds, _clock.Today);
        }
    }
}
