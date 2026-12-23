using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// MH-1.6 (D-217 c): màn Mua hàng = danh sách phiếu mua – tab Tất cả · Chờ duyệt · Cần gửi NCC · NCC trễ hẹn; chi tiết phiếu làm gửi / xác nhận / báo thiếu /
    /// hẹn lại / đóng đơn. Đơn của phiếu = <see cref="PurchaseOrderMerge.LinksAsync"/> (đầu đơn + đơn đã gộp); cần gửi = <see cref="PurchaseOrderService.ToSendKindsAsync"/>;
    /// trễ hẹn = đã gửi NCC (hoặc nhận dở), quá ngày giao, chưa đóng phần thiếu.
    /// </summary>
    public partial class PurchaseRequestService
    {
        internal sealed record SlipOrderState(PurchaseOrder Po, string? SendKind, bool Late, bool HasReceipt);

        /// <summary>Đơn mua (chưa xóa) của từng phiếu + cần gửi / trễ hẹn.</summary>
        internal static async Task<Dictionary<Guid, List<SlipOrderState>>> SlipOrdersAsync(DatabaseContext db, IReadOnlyCollection<Guid> slipIds, DateTime today)
        {
            var map = new Dictionary<Guid, List<SlipOrderState>>();
            if (slipIds.Count == 0)
            {
                return map;
            }
            var links = await PurchaseOrderMerge.LinksAsync(db, slipIds, includeCancelled: true);
            var poIds = links.Select(l => l.PurchaseOrderId).Distinct().ToList();
            var pos = await db.PurchaseOrder.AsNoTracking().Where(o => poIds.Contains(o.Id) && !o.IsDeleted).ToDictionaryAsync(o => o.Id);
            var kinds = await PurchaseOrderService.ToSendKindsAsync(db, today);
            var receipts = (await db.GoodsReceipt.AsNoTracking().Where(g => g.PurchaseOrderId != null && poIds.Contains(g.PurchaseOrderId.Value) && !g.IsDeleted && g.Status != GoodsReceiptStatus.Cancelled)
                .Select(g => g.PurchaseOrderId!.Value).Distinct().ToListAsync()).ToHashSet();
            foreach (var g in links.GroupBy(l => l.PurchaseRequestId))
            {
                map[g.Key] = [.. g.Select(l => l.PurchaseOrderId).Distinct().Where(pos.ContainsKey).Select(id =>
                {
                    var po = pos[id];
                    DateTime? day = PurchaseOrderMerge.DeliveryDay(po);
                    bool late = (po.Status == PurchaseOrderStatus.Sent || po.Status == PurchaseOrderStatus.PartiallyReceived) && !po.ShortClosed && day != null && day.Value < today;
                    return new SlipOrderState(po, kinds.GetValueOrDefault(id), late, receipts.Contains(id));
                })];
            }
            return map;
        }

        public async Task<IResult<PurchaseSlipTabsModel>> GetSlipTabs()
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var prs = await db.PurchaseRequest.AsNoTracking().Where(p => !p.IsDeleted && p.RequestKind == PurchaseRequestKind.Slip).Select(p => new { p.Id, p.Status }).ToListAsync();
                var orders = await SlipOrdersAsync(db, [.. prs.Select(p => p.Id)], _clock.Today);
                return Result<PurchaseSlipTabsModel>.Success(new PurchaseSlipTabsModel
                {
                    All = prs.Count,
                    Pending = prs.Count(p => p.Status == PurchaseRequestStatus.PendingApproval),
                    ToSend = orders.Count(o => o.Value.Any(x => x.SendKind != null)),
                    Late = orders.Count(o => o.Value.Any(x => x.Late)),
                    Store = await (from l in db.PurchaseRequestLine.AsNoTracking()
                                   join p in db.PurchaseRequest.AsNoTracking() on l.PurchaseRequestId equals p.Id
                                   where !l.IsDeleted && !p.IsDeleted && p.RequestKind == PurchaseRequestKind.Request && p.Status == PurchaseRequestStatus.Draft && l.Quantity > 0
                                         && l.LineKind != PurchaseLineKind.Decrease && l.SlipRequestId == null && (l.DecisionStatus == null || l.DecisionStatus != PurchaseSlipRules.Rejected)
                                   select l.Id).CountAsync(),
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSlipTabs: ", ex.ToString()));
                throw;
            }
        }
    }
}
