using AppDelicare.Data.Connection;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KTS-1 (D-194 gói 7, ACC-3.17-1): một định nghĩa "đơn chờ đối soát" dùng chung cho Bảng kê thanh toán và Khóa kỳ (trước đây Khóa kỳ chỉ đếm đơn Đã giao).
    /// Đơn trong tháng (không Hủy / Nháp) được xếp: đơn bù giá 0 (không tính tiền) · chưa tới ngày ăn (chưa có đối soát, ngày ăn &gt; hôm nay) ·
    /// chờ đối soát (đối soát mới nhất chưa Chốt) · đã chốt (vào bảng kê).
    /// </summary>
    public static class ReconciliationPendingRules
    {
        public enum Kind { Compensation, Upcoming, Pending, Closed }

        public static Kind Classify(Model.Entity.Order order, Model.Entity.OrderReconciliation? latest, DateTime today)
        {
            if (order.CustomerComplaintId != null && (order.TotalAmount ?? 0m) == 0m)
            {
                return Kind.Compensation;
            }
            if (latest != null && latest.Status == ReconciliationStatus.Closed)
            {
                return Kind.Closed;
            }
            return latest == null && order.MealDate.Date > today.Date ? Kind.Upcoming : Kind.Pending;
        }

        /// <summary>Đơn tính tiền được (không Hủy / Nháp) có ngày ăn trong [from, to] – lọc khách / hợp đồng tùy chọn.</summary>
        public static IQueryable<Model.Entity.Order> Billable(DatabaseContext db, DateTime from, DateTime to, Guid? customerId = null, Guid? contractId = null)
        {
            DateTime end = to.Date.AddDays(1);
            return db.Order.AsNoTracking().Where(o => !o.IsDeleted && o.MealDate >= from.Date && o.MealDate < end && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Draft
                && (customerId == null || o.CustomerId == customerId) && (contractId == null || o.ContractId == contractId));
        }

        /// <summary>Đối soát mới nhất của từng đơn.</summary>
        public static async Task<Dictionary<Guid, Model.Entity.OrderReconciliation>> LatestAsync(DatabaseContext db, IReadOnlyCollection<Guid> orderIds)
        {
            return (await db.OrderReconciliation.AsNoTracking().Where(r => !r.IsDeleted && orderIds.Contains(r.OrderId)).ToListAsync())
                .GroupBy(r => r.OrderId).ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.ReconciliationDate).First());
        }

        /// <summary>Mọi đơn tính tiền của khoảng ngày kèm phân loại – Khóa kỳ đếm chờ đối soát / khách phát sinh từ đây (cùng nguồn Bảng kê).</summary>
        public static async Task<List<(Guid OrderId, Guid CustomerId, Kind Kind)>> ClassifyAsync(DatabaseContext db, DateTime from, DateTime to, DateTime today)
        {
            var orders = await Billable(db, from, to).ToListAsync();
            var latest = await LatestAsync(db, orders.Select(o => o.Id).ToList());
            return [.. orders.Select(o => (o.Id, o.CustomerId, Classify(o, latest.GetValueOrDefault(o.Id), today)))];
        }
    }
}
