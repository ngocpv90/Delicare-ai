using AppDelicare.Data.Connection;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Messaging;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AppDelicare.Services.Implement.PurchasePlan
{
    /// <summary>
    /// KD-1.7 (D-165 bổ sung 2): đặt NCC theo T−2, muộn nhất 20:00 ngày trước ngày giao.
    /// <list type="bullet">
    /// <item>s2 – lần chạy 19:30 (<c>PurchasePlan:RunTimes[2]</c>): như lần 14:00 (khách tăng sau 14:00 → đề nghị / đơn mua bổ sung) + nhắc Mua gửi bổ sung trước 20:00.</item>
    /// <item>s4 – sau giờ chốt (<c>PurchasePlan:SupplierCutoffTime</c>): job 20:15 / MRP 20:30 không lập đề nghị gửi NCC cho ngày mai; phần thiếu → bot Bếp trưởng + Mua và thẻ việc Mua.</item>
    /// <item>s5 – dòng đơn mua đã gửi dư ≥ <c>DecreaseNotifyPct</c> so với nhu cầu tính lại → thẻ việc "báo NCC giảm trước 20:00" (PurchaseOrder/DecreaseLine).</item>
    /// </list>
    /// Kết quả thiếu / đề xuất giảm lưu trong bản ghi lần chạy (AuditChange PurchasePlanRun – sẵn có), thẻ Việc của tôi đọc lại – không thêm bảng / cột.
    /// </summary>
    public sealed partial class PurchasePlanService
    {
        private static readonly string[] ChefBuyerMenus = ["#/menu-recipe", "#/scm-requirement"];

        private TimeSpan SupplierCutoff => PurchasePlanRules.ParseTime(_plan.SupplierCutoffTime, new TimeSpan(20, 0, 0));

        private bool AfterSupplierCutoff => clock.Now.TimeOfDay >= SupplierCutoff;

        public async Task<PurchasePlanRunResultModel> RunSupplementAsync()
        {
            var (result, error) = await RunCoreAsync(new PurchasePlanRunRequest { OnlyDue = true, SuggestDecrease = true, MinNeedDate = AfterSupplierCutoff ? clock.Today.AddDays(2) : null },
                "Job " + _plan.RunTime(2), skip: await WeeklySkipAsync());
            if (error != null)
            {
                throw new InvalidOperationException(error);
            }
            var db = unitOfWork.DbContext;
            DateTime tomorrow = clock.Today.AddDays(1);
            var toSend = await db.PurchaseOrder.AsNoTracking()
                .Where(o => !o.IsDeleted && o.Status == PurchaseOrderStatus.Approved && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= tomorrow && (o.ExpectedDeliveryDate ?? o.ExpectedDate) < tomorrow.AddDays(1))
                .Select(o => o.PurchaseOrderNumber ?? o.PONo).ToListAsync();
            string cut = _plan.SupplierCutoffTime;
            if (toSend.Count > 0)
            {
                await BusinessNotifier.ToMenusAsync(notifications, db, NotificationCatalog.PurchaseSendFailed, BuyerMenus, new
                {
                    title = $"Gửi bổ sung {toSend.Count} đơn mua giao {Day(tomorrow)} trước {cut}",
                    detail = "Sau giờ chốt không đặt NCC cho ngày mai nữa – mở Kế hoạch mua › khối NCC → Xem tin & gửi NCC",
                    lines = toSend.Take(10).Select(n => "📦 " + n).ToList(),
                    link = $"#/scm-requirement?day={tomorrow:yyyy-MM-dd}",
                }, $"{NotificationCatalog.PurchaseSendFailed}:SUPPLEMENT:{clock.Today:yyyyMMdd}", buttons: BlockButtons(null, tomorrow), requireAdd: true);
            }
            if (result!.ListDecrease.Count > 0)
            {
                await BusinessNotifier.ToMenusAsync(notifications, db, NotificationCatalog.PurchaseSendFailed, BuyerMenus, new
                {
                    title = $"{result.ListDecrease.Count} dòng đơn mua đã gửi đang dư – báo NCC giảm trước {cut}",
                    lines = result.ListDecrease.Take(10).Select(x => $"➖ {x.PurchaseOrderNumber} · {x.SupplierName}: {x.IngredientName} giảm {Qty(x.DecreaseQuantity)} {x.UnitName} ({Qty(x.Pct)} %)").ToList(),
                }, $"{NotificationCatalog.PurchaseSendFailed}:DECREASE:{clock.Today:yyyyMMdd}", requireAdd: true);
            }
            await AlertLateAsync(result);
            return result;
        }

        /// <summary>s4: phần thiếu của ngày đã quá giờ chốt NCC → Bếp trưởng (thay thế / điều chỉnh) + Mua hàng (1 tin / ngày).</summary>
        private async Task AlertLateAsync(PurchasePlanRunResultModel result)
        {
            foreach (var g in result.ListLate.GroupBy(x => x.Date))
            {
                await BusinessNotifier.ToMenusAsync(notifications, unitOfWork.DbContext, NotificationCatalog.ShortageMrp, ChefBuyerMenus, new
                {
                    title = $"Ngày {Day(g.Key)} thiếu {g.Count()} nguyên liệu sau giờ chốt đặt NCC {_plan.SupplierCutoffTime}",
                    detail = "Không lập đề nghị gửi NCC nữa – Bếp trưởng dùng tồn / thay thế, Mua hàng mua ngoài nếu cần",
                    lines = g.OrderByDescending(x => x.Quantity).Take(10).Select(x => $"⚠️ {x.IngredientName}: thiếu {Qty(x.Quantity)} {x.UnitName}").ToList(),
                }, $"{NotificationCatalog.ShortageMrp}:LATE:{g.Key:yyyyMMdd}:{clock.Today:yyyyMMdd}", requireAdd: true);
            }
        }

        /// <summary>
        /// s5: dư của nguyên liệu tại ngày giao d = min(t ≥ d) max(0, tồn + hàng về + đề nghị mở − nhu cầu lũy kế − tồn an toàn) (cùng số của Kế hoạch mua);
        /// so với tổng dòng đơn mua Đã gửi NCC (chưa nhận hàng) giao ngày d → ≥ ngưỡng thì đề xuất giảm dòng lớn nhất (đơn vị của dòng).
        /// </summary>
        private async Task<List<PurchasePlanDecreaseModel>> DecreaseSuggestionsAsync(MaterialHorizonModel model)
        {
            var db = unitOfWork.DbContext;
            var list = new List<PurchasePlanDecreaseModel>();
            DateTime fromDay = clock.Today.AddDays(1);
            var lines = await (from l in db.PurchaseOrderLine.AsNoTracking()
                               join o in db.PurchaseOrder.AsNoTracking() on l.PurchaseOrderId equals o.Id
                               where !l.IsDeleted && !o.IsDeleted && o.Status == PurchaseOrderStatus.Sent && l.Quantity > 0 && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= fromDay
                               select new { l.Id, l.PurchaseOrderId, l.IngredientId, l.Quantity, l.UnitId, o.SupplierId, No = o.PurchaseOrderNumber ?? o.PONo, Day = (o.ExpectedDeliveryDate ?? o.ExpectedDate)!.Value }).ToListAsync();
            if (lines.Count == 0)
            {
                return [];
            }
            var poIds = lines.Select(l => l.PurchaseOrderId).Distinct().ToList();
            var received = await db.GoodsReceipt.AsNoTracking().Where(r => r.PurchaseOrderId != null && poIds.Contains(r.PurchaseOrderId.Value) && !r.IsDeleted && r.Status != GoodsReceiptStatus.Cancelled)
                .Select(r => r.PurchaseOrderId!.Value).Distinct().ToListAsync();
            var supIds = lines.Select(l => l.SupplierId).Distinct().ToList();
            var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
            var unitIds = lines.Select(l => l.UnitId).Distinct().ToList();
            var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
            var items = model.ListItem.ToDictionary(i => i.IngredientId);
            decimal threshold = Math.Max(0m, _plan.DecreaseNotifyPct);
            foreach (var g in lines.Where(l => !received.Contains(l.PurchaseOrderId)).GroupBy(l => (l.IngredientId, Day: l.Day.Date)))
            {
                if (!items.TryGetValue(g.Key.IngredientId, out var item))
                {
                    continue;
                }
                var cells = item.ListDay.Where(c => c.Date.Date >= g.Key.Day).ToList();
                if (cells.Count == 0)
                {
                    continue;
                }
                decimal spare = cells.Min(c => Math.Max(0m, c.Available + c.Incoming + c.Requested - c.CumRequired - c.SafetyStock));
                decimal ordered = 0m;
                foreach (var l in g)
                {
                    ordered += l.UnitId == item.UnitId ? l.Quantity : await uomConversionService.ConvertAsync(l.Quantity, l.UnitId, item.UnitId, g.Key.Day) ?? l.Quantity;
                }
                decimal surplus = Math.Min(spare, ordered);
                if (ordered <= 0 || surplus <= 0 || surplus / ordered * 100m < threshold)
                {
                    continue;
                }
                var big = g.OrderByDescending(l => l.Quantity).First();
                decimal factor = big.UnitId == item.UnitId ? 1m : (await uomConversionService.ConvertAsync(1m, item.UnitId, big.UnitId, g.Key.Day) ?? 1m);
                decimal dec = Math.Min(big.Quantity, Math.Floor(surplus * factor * 100m) / 100m);
                if (dec <= 0)
                {
                    continue;
                }
                list.Add(new PurchasePlanDecreaseModel
                {
                    PurchaseOrderId = big.PurchaseOrderId, PurchaseOrderLineId = big.Id, PurchaseOrderNumber = big.No, SupplierName = sups.GetValueOrDefault(big.SupplierId), DeliveryDate = g.Key.Day,
                    IngredientName = item.IngredientName, OrderedQuantity = big.Quantity, DecreaseQuantity = dec, NewQuantity = big.Quantity - dec, UnitName = units.GetValueOrDefault(big.UnitId),
                    Pct = Math.Round(surplus / ordered * 100m, 1),
                });
            }
            return [.. list.OrderBy(x => x.DeliveryDate).ThenByDescending(x => x.Pct)];
        }

    }

    /// <summary>KD-1.7: đọc kết quả lần chạy kế hoạch mua gần nhất hôm nay (thiếu sau giờ chốt, đề xuất giảm) cho thẻ Việc của tôi.</summary>
    public static class PurchasePlanRunLog
    {
        public const string EntityName = "PurchasePlanRun";

        public static async Task<(List<PurchasePlanLateModel> Late, List<PurchasePlanDecreaseModel> Decrease)> TodayAsync(DatabaseContext db, DateTime today)
        {
            // CreatedDate do DbContext gán giờ máy – lọc ngày theo trường "at" (giờ nghiệp vụ IClock) ghi trong Changes.
            var rows = await db.AuditChange.AsNoTracking().Where(a => a.EntityName == EntityName && !a.IsDeleted)
                .OrderByDescending(a => a.CreatedDate).Select(a => a.Changes).Take(20).ToListAsync();
            List<PurchasePlanLateModel>? late = null;
            List<PurchasePlanDecreaseModel>? decrease = null;
            foreach (string? json in rows)
            {
                JObject? o = null;
                try
                {
                    o = string.IsNullOrWhiteSpace(json) ? null : JObject.Parse(json);
                }
                catch (JsonException)
                {
                }
                if (o == null || o["at"]?.Type != JTokenType.Date || o["at"]!.Value<DateTime>().Date != today.Date)
                {
                    continue;
                }
                // Lần chạy gần nhất hôm nay có thiếu / có đề xuất giảm (lần chạy không có → bỏ qua).
                if (late == null && o["late"] is JArray l && l.Count > 0)
                {
                    late = l.ToObject<List<PurchasePlanLateModel>>() ?? [];
                }
                if (decrease == null && o["decrease"] is JArray d && d.Count > 0)
                {
                    decrease = d.ToObject<List<PurchasePlanDecreaseModel>>() ?? [];
                }
            }
            return (late ?? [], decrease ?? []);
        }
    }
}
