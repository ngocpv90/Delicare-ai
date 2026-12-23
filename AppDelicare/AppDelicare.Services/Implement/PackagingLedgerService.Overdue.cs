using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement.Messaging;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// UI-6.35 (D-116): khay quá hạn thu (phiếu Chờ thu hồi quá ContainerReturnDueDays ngày) → 1 tin gộp / ngày cho kinh doanh + giao hàng.
    /// GV-1.3 (D-213 k): gộp theo ĐIỂM GIAO (thu một phần → phiếu còn lại giữ ngày cũ nên vẫn quá hạn). Giữ mã tin ROUTE_READY (điều phối) như cũ – không thêm mã mới.
    /// </summary>
    public partial class PackagingLedgerService
    {
        public async Task<int> RemindOverdueReturnsAsync(DateTime now)
        {
            var db = _unitOfWork.DbContext;
            DateTime due = now.Date.AddDays(-_rules.ContainerReturnDueDays);
            var late = await (from c in db.ContainerReturn.AsNoTracking()
                              join cu in db.Customer.AsNoTracking() on c.CustomerId equals cu.Id
                              join d in db.DeliveryOrder.AsNoTracking() on c.DeliveryOrderId equals d.Id into dj
                              from d in dj.DefaultIfEmpty()
                              join l in db.CustomerDeliveryLocation.AsNoTracking() on (d.CustomerDeliveryLocationId ?? d.DeliveryLocationId) equals (Guid?)l.Id into lj
                              from l in lj.DefaultIfEmpty()
                              where !c.IsDeleted && c.Status == ContainerReturnStatus.Expected && c.ReturnDate < due && c.ExpectedQuantity > 0
                              group c by new { cu.Id, Name = cu.DisplayName ?? cu.Name, Location = l == null ? null : l.Name } into g
                              select new { g.Key.Name, g.Key.Location, Qty = g.Sum(x => x.ExpectedQuantity), Oldest = g.Min(x => x.ReturnDate) }).ToListAsync();
            if (late.Count == 0)
            {
                return 0;
            }
            return await BusinessNotifier.ToMenusAsync(_notifications, db, NotificationCatalog.RouteReady, ["#/log-packaging-ledger", "#/crm-customer"],
                new
                {
                    title = $"{late.Count} điểm giao còn khay quá hạn thu (> {_rules.ContainerReturnDueDays} ngày)",
                    detail = "Mở Giao hàng hôm nay › Khay chờ thu – giao tài xế lấy khay ở chuyến tới",
                    lines = late.OrderByDescending(x => x.Qty).Take(15).Select(x => $"📦 {x.Name}{(x.Location != null ? " – " + x.Location : " – chưa rõ điểm giao")}: {x.Qty} khay (từ {x.Oldest:dd/MM})").ToList(),
                },
                $"{NotificationCatalog.RouteReady}:TRAY:{now:yyyyMMdd}");
        }
    }
}
