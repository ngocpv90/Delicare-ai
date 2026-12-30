using AppDelicare.Model.Entity;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHT-FIX-3 (D-232, FIX3-1.4): hàm tính tiền dùng chung của dòng đơn và đơn – mọi nơi đổi số suất đều đi qua đây
    /// (sửa số, chia lựa chọn, bỏ lựa chọn) để thành tiền luôn = số suất × đơn giá và tổng đơn luôn = tổng các dòng còn lại.
    /// </summary>
    public static class OrderMoney
    {
        public static void SetQuantity(OrderLine line, decimal quantity)
        {
            line.Quantity = quantity;
            line.LineAmount = Math.Round(quantity * (line.UnitPrice ?? 0m), 2);
            line.Amount = line.LineAmount;
        }

        public static void Retotal(Order order, IEnumerable<OrderLine> lines)
        {
            var live = lines.Where(l => !l.IsDeleted).ToList();
            order.TotalQuantity = live.Sum(l => l.Quantity);
            order.TotalAmount = live.Sum(l => l.LineAmount);
        }
    }
}
