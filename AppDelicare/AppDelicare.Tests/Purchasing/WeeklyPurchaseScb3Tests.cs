using System.Text.Json;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Common;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// SCB-3.4 (D-161 f, g; D-162 h, i): đơn mua tuần + đơn phát sinh + báo giá tháng + khóa thực đơn + điều chỉnh % dự kiến.
    /// Thứ 7 06/03/2027; tuần giao 08 – 14/03. Thịt vai (NCC A) + rau (NCC B), 10 kg / 100 suất mỗi thứ; đơn chốt T2 100 suất, T4 50 suất.
    /// </summary>
    public class WeeklyPurchaseScb3Tests
    {
        private static readonly DateTime Sat = new(2027, 3, 6), Mon = Sat.AddDays(2), Wed = Sat.AddDays(4);

        private sealed record World(Guid Kg, Guid Vai, Guid Rau, Guid SupA, Guid SupB, Guid Cust, Guid Menu, Guid Dish, Guid WedLine);

        private static async Task<(InMemoryApiFactory F, World W)> SetupAsync(bool weekly = true, Action<InMemoryApiFactory>? settings = null, bool orders = true)
        {
            var f = new InMemoryApiFactory();
            f.Settings["BusinessRules:Purchase:WeeklyOrder"] = weekly ? "true" : "false";
            f.Settings["BusinessRules:Purchase:WeeklyCutoff"] = "Saturday 17:00";
            settings?.Invoke(f);
            f.Clock.FixedNow = Sat.AddHours(10);
            f.CreateAuthorizedClient().Dispose();
            var w = new World(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            await f.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = w.Kg, Code = "KG", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = w.Vai, Code = "NL-VAI3", Name = "Thịt vai SCB3", BaseUnitId = w.Kg, PurchaseUomId = w.Kg });
                db.Ingredient.Add(new Ingredient { Id = w.Rau, Code = "NL-RAU3", Name = "Rau cải SCB3", BaseUnitId = w.Kg, PurchaseUomId = w.Kg });
                db.Dish.Add(new Dish { Id = w.Dish, Code = "M-S3", Name = "Thịt xào rau S3" });
                db.Recipe.Add(new Recipe
                {
                    Id = Guid.NewGuid(), DishId = w.Dish, VersionNo = 1, Status = "Locked", IsActive = true, StandardOutputQty = 100, EffectiveFrom = new DateTime(2027, 1, 1), LockedAt = new DateTime(2027, 1, 1),
                    SnapshotJson = JsonSerializer.Serialize(new[]
                    {
                        new { IngredientId = w.Vai, Quantity = 10m, UnitId = w.Kg, WastePercent = 0m, SequenceNo = 1 },
                        new { IngredientId = w.Rau, Quantity = 10m, UnitId = w.Kg, WastePercent = 0m, SequenceNo = 2 },
                    }),
                });
                db.Menu.Add(new Model.Entity.Menu { Id = w.Menu, Code = "TD-S3", Name = "Thực đơn S3", VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = new DateTime(2027, 1, 1) });
                for (int i = 1; i <= 7; i++)
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = w.Menu, DishId = w.Dish, MealType = "TRUA", DayOfWeek = i, SequenceNo = 1 });
                }
                db.Customer.Add(new Customer { Id = w.Cust, Code = "KS3", Name = "Khách Samsung S3", CIF = "KS3CIF01", DisplayName = "Khách Samsung S3", CustomerType = "FACTORY", Status = "Active" });
                if (orders)
                {
                    Guid o1 = Guid.NewGuid(), o2 = Guid.NewGuid();
                    db.Order.Add(new Order { Id = o1, OrderNumber = "DH-S3-1", CustomerId = w.Cust, OrderDate = Sat, MealDate = Mon, DeliveryDate = Mon, Status = "Locked", TotalQuantity = 100 });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = o1, MenuId = w.Menu, MealType = "TRUA", Quantity = 100 });
                    db.Order.Add(new Order { Id = o2, OrderNumber = "DH-S3-2", CustomerId = w.Cust, OrderDate = Sat, MealDate = Wed, DeliveryDate = Wed, Status = "Locked", TotalQuantity = 50 });
                    db.OrderLine.Add(new OrderLine { Id = w.WedLine, OrderId = o2, MenuId = w.Menu, MealType = "TRUA", Quantity = 50 });
                }
                db.Supplier.Add(new Supplier { Id = w.SupA, Code = "NCC-S3A", Name = "Thịt sạch S3", Status = "Active" });
                db.Supplier.Add(new Supplier { Id = w.SupB, Code = "NCC-S3B", Name = "Rau xanh S3", Status = "Active" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = w.SupA, IngredientId = w.Vai, IsPreferred = true, UnitPrice = 100_000m, PurchaseUomId = w.Kg, LeadTimeDays = 1, EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = w.SupB, IngredientId = w.Rau, IsPreferred = true, UnitPrice = 20_000m, PurchaseUomId = w.Kg, LeadTimeDays = 1, EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active" });
                return Task.CompletedTask;
            });
            return (f, w);
        }

        private static async Task<T> AsSystemAsync<T>(InMemoryApiFactory f, Func<IServiceProvider, Task<T>> run)
        {
            using var scope = f.Services.CreateScope();
            using var actor = scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(InMemoryApiFactory.UserId));
            return await run(scope.ServiceProvider);
        }

        private static Task<IResult<PurchaseWeeklyOrderModel>> WeekAsync(InMemoryApiFactory f)
            => AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().GetWeeklyOrder(new PurchaseWeeklyOrderRequest { WeekStart = Mon }));

        [Fact]
        public async Task Saturday_lock_makes_daily_pos_per_supplier_and_day_then_midweek_increase_is_adhoc_with_reason()
        {
            var (f, w) = await SetupAsync();
            using var _ = f;

            // 14:00 Thứ 7 (trước giờ chốt 17:00): job ngày không đặt cho tuần sau – để đơn tuần lập.
            f.Clock.FixedNow = Sat.AddHours(14);
            await AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().RunJobAsync(true));
            (await f.QueryAsync(db => db.PurchaseOrder.CountAsync())).Should().Be(0);
            var preview = (await WeekAsync(f)).Data!;
            preview.Locked.Should().BeFalse();
            preview.ListSupplier.Should().HaveCount(2);
            var vai = preview.ListSupplier.Single(s => s.SupplierName == "Thịt sạch S3").ListLine.Single();
            (vai.ListQuantity[0], vai.ListQuantity[2], vai.Total).Should().Be((10m, 5m, 15m));
            vai.Amount.Should().Be(1_500_000m);
            vai.Explain.Should().Contain("nhu cầu thô lũy kế");

            // 17:00 job chốt đơn tuần → PO theo NCC × ngày giao (2 NCC × 2 ngày), cùng số đơn tuần.
            f.Clock.FixedNow = Sat.AddHours(17);
            var (done, summary) = await AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().LockWeekJobAsync());
            done.Should().BeTrue(summary);
            var pos = await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().ToListAsync());
            pos.Should().HaveCount(4);
            pos.Should().OnlyContain(p => p.OrderKind == PurchaseOrderKind.Weekly && p.WeeklyOrderNo == "DT-270308-001");
            pos.Select(p => (p.SupplierId, p.ExpectedDeliveryDate!.Value.Date)).Should().BeEquivalentTo(new[] { (w.SupA, Mon), (w.SupA, Wed), (w.SupB, Mon), (w.SupB, Wed) });
            (await AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().LockWeekJobAsync())).Done.Should().BeFalse("đã chốt – chạy lại không lập số thứ hai");
            var week = (await WeekAsync(f)).Data!;
            (week.Locked, week.WeeklyOrderNo, week.ListSupplier.Count).Should().Be((true, "DT-270308-001", 2));
            week.TotalAmount.Should().Be(1_800_000m);

            // Gửi NCC hàng loạt (đơn Đã duyệt).
            using var c = f.CreateAuthorizedClient();
            int approved = pos.Count(p => p.Status == PurchaseOrderStatus.Approved);
            approved.Should().Be(4, "đúng định mức → hệ thống tự duyệt");
            (await c.PostFormAsync("/api/PurchasePlan/MarkWeekSent", ("WeekStart", Mon.ToString("yyyy-MM-dd")), ("Channel", "ZALO"))).Ok().GetInt32().Should().Be(4);
            (await f.QueryAsync(db => db.PurchaseOrder.CountAsync(p => p.Status == PurchaseOrderStatus.Sent))).Should().Be(4);

            // Thứ 3 14:00: khách tăng T4 50 → 80 suất → đơn phát sinh 3 kg mỗi NCC, cùng số tuần, nêu lý do.
            await f.SeedAsync(async db =>
            {
                (await db.OrderLine.SingleAsync(l => l.Id == w.WedLine)).Quantity = 80;
                // Hàng thứ 2 đã nhận đủ và dùng hết trong ngày (không còn là hàng sắp về).
                foreach (var p in await db.PurchaseOrder.Where(p => p.ExpectedDeliveryDate == Mon).ToListAsync())
                {
                    p.Status = PurchaseOrderStatus.Received;
                }
            });
            f.Clock.FixedNow = Mon.AddDays(1).AddHours(14);
            var mid = await AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().RunJobAsync(true));
            var adhoc = await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().Where(p => p.OrderKind == PurchaseOrderKind.Adhoc).ToListAsync());
            adhoc.Should().HaveCount(2, mid.Summary);
            adhoc.Should().OnlyContain(p => p.WeeklyOrderNo == "DT-270308-001" && p.ExpectedDeliveryDate!.Value.Date == Wed && p.Note!.Contains("Khách Samsung S3 +30 suất"));
            var after = (await WeekAsync(f)).Data!;
            after.ListAdhoc.Where(a => !a.IsDecrease).Should().HaveCount(2).And.OnlyContain(a => a.Reason!.Contains("+30 suất"));
            after.ListSupplier.Sum(s => s.ListLine.Sum(l => l.Total)).Should().Be(30m, "bảng đơn tuần giữ số đã chốt – phần tăng nằm ở đơn phát sinh");
        }

        [Fact]
        public async Task Switch_off_keeps_rolling_daily_orders_and_weekly_api_refuses()
        {
            var (f, _) = await SetupAsync(weekly: false);
            using var x = f;
            f.Clock.FixedNow = Sat.AddHours(14);
            await AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().RunJobAsync(true));
            var pos = await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().ToListAsync());
            pos.Should().NotBeEmpty("cuốn chiếu D-137: thứ 2 đến hạn đặt hôm nay");
            pos.Should().OnlyContain(p => p.OrderKind == PurchaseOrderKind.Daily && p.WeeklyOrderNo == null);
            using var c = f.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/PurchasePlan/LockWeek", ("WeekStart", Mon.ToString("yyyy-MM-dd")))).Fail("đang tắt");
            (await AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().LockWeekJobAsync())).Done.Should().BeFalse();
        }

        [Fact]
        public async Task Forecast_adjust_pct_scales_forecast_demand_requires_reason_and_is_logged()
        {
            var (f, w) = await SetupAsync(orders: false);
            using var _ = f;
            await f.SeedAsync(db =>
            {
                db.Forecast.Add(new Forecast { Id = Guid.NewGuid(), CustomerId = w.Cust, ForecastDate = Mon, MealType = "TRUA", ForecastQuantity = 100, Quantity = 100, VersionNo = 1, Status = ForecastStatus.Published });
                return Task.CompletedTask;
            });
            (await WeekAsync(f)).Data!.ListSupplier.SelectMany(s => s.ListLine).Should().OnlyContain(l => l.ListQuantity[0] == 10m);
            using var c = f.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/PurchasePlan/SetForecastAdjust", ("WeekStart", Mon.ToString("yyyy-MM-dd")), ("CustomerId", w.Cust), ("Pct", "20"))).Fail("lý do");
            (await c.PostFormAsync("/api/PurchasePlan/SetForecastAdjust", ("WeekStart", Mon.ToString("yyyy-MM-dd")), ("CustomerId", w.Cust), ("Pct", "150"), ("Reason", "x"))).Fail("−100 %");
            (await c.PostFormAsync("/api/PurchasePlan/SetForecastAdjust", ("WeekStart", Mon.ToString("yyyy-MM-dd")), ("CustomerId", w.Cust), ("Pct", "20"), ("Reason", "Khách báo tăng ca"))).Ok();
            var week = (await WeekAsync(f)).Data!;
            week.ListSupplier.SelectMany(s => s.ListLine).Should().OnlyContain(l => l.ListQuantity[0] == 12m, "dự báo 100 × 1,2 = 120 suất");
            var adj = week.ListAdjust.Single(a => a.CustomerId == w.Cust);
            (adj.Pct, adj.Reason, adj.ForecastPortions).Should().Be((20m, "Khách báo tăng ca", 120m));
            (await f.QueryAsync(db => db.AuditChange.CountAsync(a => a.EntityName == "ForecastAdjust"))).Should().Be(1);
        }

        [Fact]
        public async Task Menu_week_lock_blocks_cell_edit_after_lock_time()
        {
            var (f, w) = await SetupAsync(settings: x =>
            {
                x.Settings["BusinessRules:Menu:WeeklyLockEnabled"] = "true";
                x.Settings["BusinessRules:Menu:WeeklyLockTime"] = "Friday 17:00";
            }, orders: false);
            using var _ = f;
            Guid draft = Guid.NewGuid();
            DateTime next = Mon.AddDays(7); // tuần 15/03 – khóa 17:00 Thứ 6 12/03
            await f.SeedAsync(db =>
            {
                db.Menu.Add(new Model.Entity.Menu { Id = draft, Code = "NU-S3B", Name = "Thực đơn nháp S3", VersionNo = 1, Status = MenuStatus.Draft, MenuType = "COMMON", EffectiveFrom = next });
                return Task.CompletedTask;
            });
            var req = new MenuCellRequest { MenuId = draft, MealType = "TRUA", Day = 1, DishId = w.Dish };
            f.Clock.FixedNow = new DateTime(2027, 3, 12, 16, 0, 0);
            var before = await AsSystemAsync(f, sp => sp.GetRequiredService<IMenuService>().SaveCell(req));
            (before.ResponseMessage ?? string.Empty).Should().NotContain("đã khóa");
            (await AsSystemAsync(f, sp => sp.GetRequiredService<IMenuService>().GetWeek(new MenuWeekRequest { WeekStart = next }))).Data!.LockAt.Should().Be(new DateTime(2027, 3, 12, 17, 0, 0));

            f.Clock.FixedNow = new DateTime(2027, 3, 12, 17, 0, 0);
            var after = await AsSystemAsync(f, sp => sp.GetRequiredService<IMenuService>().SaveCell(req));
            after.ResponseCode.Should().Be(400);
            after.ResponseMessage.Should().Contain("đã khóa").And.Contain("Đề xuất đổi món");
            var wk = (await AsSystemAsync(f, sp => sp.GetRequiredService<IMenuService>().GetWeek(new MenuWeekRequest { WeekStart = next }))).Data!;
            (wk.Editable, wk.LockNote).Should().Match<(bool, string?)>(t => !t.Item1 && t.Item2 != null);
        }

        [Fact]
        public async Task Quote_month_compares_prev_month_locks_and_blocks_price_change_until_unlocked()
        {
            var (f, w) = await SetupAsync(orders: false);
            using var _ = f;
            f.Clock.FixedNow = new DateTime(2027, 3, 26, 9, 0, 0); // sau ngày nhắc 25 → mặc định tháng 4
            using var c = f.CreateAuthorizedClient();
            var m = (await c.GetResultAsync("/api/SupplierMaterial/GetQuoteMonth")).Ok();
            m.GetProperty("label").GetString().Should().Be("tháng 04/2027");
            m.GetProperty("same").GetInt32().Should().Be(2);

            (await c.PostFormAsync("/api/SupplierMaterial/SaveNewPrice", ("SupplierId", w.SupA), ("IngredientId", w.Vai), ("UnitPrice", "120000"), ("PurchaseUomId", w.Kg),
                ("EffectiveFrom", "2027-04-01"), ("IsPreferred", "true"), ("Status", "Active"))).Ok();
            m = (await c.GetResultAsync("/api/SupplierMaterial/GetQuoteMonth?Month=2027-04-01")).Ok();
            var up = m.GetProperty("listRow").EnumerateArray().Single(r => r.GetProperty("change").GetString() == "UP");
            up.GetProperty("changePct").GetDecimal().Should().Be(20m);

            (await c.PostFormAsync("/api/SupplierMaterial/LockQuoteMonth", ("Month", "2027-04-01"))).Ok().GetProperty("locked").GetBoolean().Should().BeTrue();
            (await c.PostFormAsync("/api/SupplierMaterial/LockQuoteMonth", ("Month", "2027-04-01"))).Fail("đã chốt");
            (await c.PostFormAsync("/api/SupplierMaterial/SaveNewPrice", ("SupplierId", w.SupB), ("IngredientId", w.Rau), ("UnitPrice", "25000"), ("PurchaseUomId", w.Kg),
                ("EffectiveFrom", "2027-04-10"), ("Status", "Active"))).Fail("đã chốt");
            (await c.PostFormAsync("/api/SupplierMaterial/UnlockQuoteMonth", ("Month", "2027-04-01"))).Fail("lý do");
            (await c.PostFormAsync("/api/SupplierMaterial/UnlockQuoteMonth", ("Month", "2027-04-01"), ("Note", "NCC B báo tăng giữa tháng"))).Ok();
            (await c.PostFormAsync("/api/SupplierMaterial/SaveNewPrice", ("SupplierId", w.SupB), ("IngredientId", w.Rau), ("UnitPrice", "25000"), ("PurchaseUomId", w.Kg),
                ("EffectiveFrom", "2027-04-10"), ("Status", "Active"))).Ok();
            (await f.QueryAsync(db => db.AuditChange.CountAsync(a => a.EntityName == "SupplierPriceMonth"))).Should().Be(2);
        }
    }
}
