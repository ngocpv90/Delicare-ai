using System.Globalization;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KD-1.7 s6 (D-165 bổ sung 2): yêu cầu sửa / thêm đơn sau giờ chốt – nguyên liệu của ngày ăn có đủ từ tồn (và hàng đã đặt về trước ngày đó) không.
    /// Tính 2 lần cùng nguồn Kế hoạch mua (đơn đã chốt → xác nhận → dự báo của ngày): trước và sau khi áp đề xuất; phần thiếu tăng thêm = thiếu.
    /// KHÔNG lập đề nghị mua (sau 20:00 ngày trước ngày giao không đặt NCC) – duyệt khi thiếu → báo Bếp trưởng + Mua hàng.
    /// </summary>
    public partial class MaterialRequirementService
    {
        public async Task<OrderChangeImpactModel?> OrderChangeImpactAsync(Guid orderId, string? proposalJson)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var order = await db.Order.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId && !o.IsDeleted);
                if (order == null)
                {
                    return null;
                }
                DateTime d = order.MealDate.Date;
                var (lines, labels, customers, _, locations) = await HorizonDemandAsync(db, d);
                var (before, _) = await ComputeAsync(d, null, null, null, null, (lines, labels), customers, demandLocations: locations);

                JToken? root = null;
                try
                {
                    root = string.IsNullOrWhiteSpace(proposalJson) ? null : JToken.Parse(proposalJson);
                }
                catch (Newtonsoft.Json.JsonException)
                {
                }
                var p = root as JObject;
                var changes = (p?.GetValue("Lines", StringComparison.OrdinalIgnoreCase) as JArray ?? root as JArray ?? [])
                    .Select(t => (Id: (Guid?)t["Id"] ?? (Guid?)t["id"], Qty: (decimal?)t["Quantity"] ?? (decimal?)t["quantity"]))
                    .Where(x => x.Id != null && x.Qty != null).ToDictionary(x => x.Id!.Value, x => x.Qty!.Value);
                var newLines = (p?.GetValue("NewLines", StringComparison.OrdinalIgnoreCase) as JArray ?? [])
                    .Select(t => (Meal: (Guid?)t["ContractMealId"] ?? (Guid?)t["contractMealId"], Qty: (decimal?)t["Quantity"] ?? (decimal?)t["quantity"] ?? 0m)).ToList();

                var own = await db.OrderLine.AsNoTracking().Where(l => l.OrderId == orderId && !l.IsDeleted).ToListAsync();
                var after = lines.Where(l => l.OrderId != orderId).ToList();
                after.AddRange(own.Select(l => Copy(l, changes.TryGetValue(l.Id, out var q) ? q : l.Quantity)).Where(l => l.Quantity > 0));
                int skipped = 0;
                foreach (var (meal, qty) in newLines.Where(n => n.Qty > 0))
                {
                    var tpl = own.FirstOrDefault(l => l.ContractMealId == meal && l.MenuId != null);
                    if (tpl == null)
                    {
                        skipped++;
                        continue;
                    }
                    var copy = Copy(tpl, qty);
                    copy.Id = Guid.NewGuid();
                    after.Add(copy);
                }
                var labelsAfter = new Dictionary<Guid, string>(labels) { [orderId] = order.OrderNumber ?? order.OrderNo ?? orderId.ToString("N")[..8] };
                var customersAfter = new Dictionary<Guid, Guid>(customers) { [orderId] = order.CustomerId };
                var (calc, _) = await ComputeAsync(d, null, null, null, null, (after, labelsAfter), customersAfter, demandLocations: new Dictionary<Guid, Guid?>(locations) { [orderId] = order.DeliveryLocationId });
                var model = new OrderChangeImpactModel { MealDate = d };
                if (calc == null)
                {
                    model.Text = "Chưa tính được nguyên liệu (thực đơn / công thức chưa đủ)";
                    return model;
                }
                foreach (var item in calc.Items.Values.OrderByDescending(i => i.Shortage))
                {
                    decimal extra = item.Shortage - (before?.Items.GetValueOrDefault(item.IngredientId)?.Shortage ?? 0m);
                    if (extra > 0.0001m)
                    {
                        string name = calc.Ingredients.GetValueOrDefault(item.IngredientId)?.Name ?? item.IngredientId.ToString("N")[..8];
                        model.ListShort.Add($"{name} {Math.Round(extra, 2).ToString("0.##", CultureInfo.GetCultureInfo("vi-VN"))} {calc.UnitNames.GetValueOrDefault(item.UnitId)}".Trim());
                    }
                }
                model.Sufficient = model.ListShort.Count == 0;
                model.Text = model.Sufficient ? "Đủ từ tồn" : "Thiếu " + string.Join(", ", model.ListShort.Take(5)) + (model.ListShort.Count > 5 ? $" (+{model.ListShort.Count - 5})" : string.Empty);
                if (skipped > 0)
                {
                    model.Text += $" · {skipped} dòng suất mới chưa tính được";
                }
                return model;
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " OrderChangeImpactAsync: ", ex.ToString()));
                return null;
            }
        }

        private static OrderLine Copy(OrderLine l, decimal qty) => new()
        {
            Id = l.Id, OrderId = l.OrderId, ContractMealId = l.ContractMealId, MenuId = l.MenuId, MealType = l.MealType, MenuOptionNo = l.MenuOptionNo, ShiftId = l.ShiftId, Quantity = qty,
        };
    }
}
