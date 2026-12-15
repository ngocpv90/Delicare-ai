using System.Text.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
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
    /// KD-1.7 (D-165 bổ sung 2): đặt NCC theo T−2, muộn nhất 20:00 ngày trước ngày giao. Ngày ăn 03/03/2027, NCC giao 1 ngày + đệm 1 ngày → đặt 01/03 (T−2).
    /// 19:30 02/03 bổ sung khi khách tăng; 20:15 02/03 không lập đề nghị cho 03/03 (thẻ thiếu); MRP 20:30 không lập đề nghị; khách giảm → đề xuất giảm dòng PO đã gửi + API;
    /// thẻ duyệt sửa sau chốt hiện đủ từ tồn / thiếu. PM-1 (D-180 b, i): hạn 20:00 giữ; job chỉ tính + nhắc – Mua hàng lập phiếu mua (T−2, bổ sung trước 20:00).
    /// </summary>
    public class PurchaseCutoffKd17Tests
    {
        private static readonly DateTime Today = new(2027, 3, 1), Need = Today.AddDays(2);

        private sealed record World(Guid Kg, Guid Vai, Guid Sup, Guid Order, Guid Line, Guid Menu);

        private static async Task<(InMemoryApiFactory F, World W)> SetupAsync(decimal meals = 100m)
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(10);
            f.CreateAuthorizedClient().Dispose();
            var w = new World(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            await f.SeedAsync(db =>
            {
                Guid dish = Guid.NewGuid(), cust = Guid.NewGuid();
                db.UnitMeasure.Add(new UnitMeasure { Id = w.Kg, Code = "KG", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = w.Vai, Code = "NL-VAI17", Name = "Thịt vai KD17", BaseUnitId = w.Kg, PurchaseUomId = w.Kg });
                db.Dish.Add(new Dish { Id = dish, Code = "M-17", Name = "Thịt kho 17" });
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dish, VersionNo = 1, Status = "Locked", IsActive = true, StandardOutputQty = 100, EffectiveFrom = new DateTime(2027, 1, 1),
                    LockedAt = new DateTime(2027, 1, 1), SnapshotJson = JsonSerializer.Serialize(new[] { new { IngredientId = w.Vai, Quantity = 10m, UnitId = w.Kg, WastePercent = 0m, SequenceNo = 1 } }) });
                db.Menu.Add(new Model.Entity.Menu { Id = w.Menu, Code = "TD-17", Name = "Thực đơn 17", VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = new DateTime(2027, 1, 1) });
                for (int i = 1; i <= 7; i++)
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = w.Menu, DishId = dish, MealType = "TRUA", DayOfWeek = i, SequenceNo = 1 });
                }
                db.Customer.Add(new Customer { Id = cust, Code = "K17", Name = "Khách 17", CIF = "K17CIF01", DisplayName = "Khách 17", CustomerType = "FACTORY", Status = "Active" });
                db.Order.Add(new Order { Id = w.Order, OrderNumber = "DH-17", CustomerId = cust, OrderDate = Today, MealDate = Need, DeliveryDate = Need, Status = "Locked", TotalQuantity = meals });
                db.OrderLine.Add(new OrderLine { Id = w.Line, OrderId = w.Order, MenuId = w.Menu, MealType = "TRUA", Quantity = meals });
                db.Supplier.Add(new Supplier { Id = w.Sup, Code = "NCC-17", Name = "Thịt sạch 17", Status = "Active" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = w.Sup, IngredientId = w.Vai, IsPreferred = true, UnitPrice = 100_000m, PurchaseUomId = w.Kg, LeadTimeDays = 1, EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active" });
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

        private static Task SetMealsAsync(InMemoryApiFactory f, World w, decimal meals) => f.SeedAsync(async db =>
        {
            (await db.OrderLine.SingleAsync(l => l.Id == w.Line)).Quantity = meals;
            (await db.Order.SingleAsync(o => o.Id == w.Order)).TotalQuantity = meals;
        });

        private static List<JsonElement> Tasks(JsonElement board) => board.GetProperty("listTask").EnumerateArray().ToList();

        [Fact]
        public async Task T_minus_2_order_then_1930_supplement_then_2015_and_mrp_do_not_order_for_tomorrow()
        {
            var (f, w) = await SetupAsync();
            using var _ = f;
            using var c = f.CreateAuthorizedClient();
            // D-2 14:00: Mua hàng lập phiếu 10 kg cho ngày ăn 03/03 (job chỉ tính, không lập).
            f.Clock.FixedNow = Today.AddHours(14);
            (await AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().RunJobAsync(true))).Created.Should().Be(0);
            await c.CreateApprovedSlipAsync(new PurchaseSlipTestHelpers.SlipLine(w.Vai, Need, 10m, w.Kg, w.Sup));
            (await f.QueryAsync(db => db.PurchaseOrderLine.SumAsync(l => l.Quantity))).Should().Be(10m);

            // D-1 15:00 khách tăng 100 → 130; 19:30 tính lại: thiếu 3 kg (nhắc), Mua hàng lập phiếu bổ sung trước 20:00.
            await SetMealsAsync(f, w, 130m);
            f.Clock.FixedNow = Today.AddDays(1).AddHours(19).AddMinutes(30);
            var sup = await AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().RunSupplementAsync());
            sup.Created.Should().Be(0, sup.Summary);
            var gap = await AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().TomorrowGapAsync());
            gap.Should().ContainSingle().Which.Short.Should().Be(3m);
            await c.CreateApprovedSlipAsync(new PurchaseSlipTestHelpers.SlipLine(w.Vai, Need, 3m, w.Kg, w.Sup));
            (await f.QueryAsync(db => db.PurchaseOrderLine.Where(l => !l.IsDeleted).SumAsync(l => l.Quantity))).Should().Be(13m);

            // 19:50 khách tăng tiếp 130 → 150 (duyệt sau 21:00): 20:15 không lập đề nghị cho 03/03, ghi thiếu 2 kg → thẻ Mua hàng.
            await SetMealsAsync(f, w, 150m);
            f.Clock.FixedNow = Today.AddDays(1).AddHours(20).AddMinutes(15);
            int prBefore = await f.QueryAsync(db => db.PurchaseRequest.CountAsync());
            var late = await AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().RunJobAsync(false));
            (late.Created + late.Updated).Should().Be(0, "đã qua giờ chốt NCC của ngày mai");
            (await f.QueryAsync(db => db.PurchaseRequest.CountAsync())).Should().Be(prBefore);
            late.ListLate.Should().ContainSingle().Which.Quantity.Should().Be(2m);
            (await c.CreateSlipAsyncRaw(new PurchaseSlipTestHelpers.SlipLine(w.Vai, Need, 2m, w.Kg, w.Sup))).Fail("giờ");
            Tasks((await c.GetResultAsync("/api/MyTask/GetMine")).Ok()).Should().Contain(t => t.GetProperty("kind").GetString() == "PURCHASE_LATE_SHORTAGE");

            // 20:30 MRP: kế hoạch ngày 03/03 tính bình thường nhưng KHÔNG lập đề nghị mua.
            f.Clock.FixedNow = Today.AddDays(1).AddHours(20).AddMinutes(30);
            var mrp = await AsSystemAsync(f, sp => sp.GetRequiredService<IMaterialRequirementService>().Calculate(new MaterialRequirementCalculateRequest { ProductionDate = Need, NoPurchaseRequest = true }));
            mrp.ResponseCode.Should().Be(200, mrp.ResponseMessage);
            mrp.Data!.PurchaseRequest.Should().BeNull();
            (await f.QueryAsync(db => db.PurchaseRequest.CountAsync())).Should().Be(prBefore);
        }

        [Fact]
        public async Task Customer_decrease_suggests_lowering_sent_po_line_and_api_lowers_it_with_reason()
        {
            var (f, w) = await SetupAsync();
            using var _ = f;
            f.Clock.FixedNow = Today.AddHours(14);
            using var c = f.CreateAuthorizedClient();
            await c.CreateApprovedSlipAsync(new PurchaseSlipTestHelpers.SlipLine(w.Vai, Need, 10m, w.Kg, w.Sup));
            var po = await f.QueryAsync(db => db.PurchaseOrder.SingleAsync());
            (await c.PostFormAsync("/api/PurchaseOrder/MarkSent", ("Id", po.Id), ("Channel", "ZALO"))).Ok();

            // Khách giảm 20 % (100 → 80): 19:30 đề xuất giảm 2 kg dòng đơn đã gửi.
            await SetMealsAsync(f, w, 80m);
            f.Clock.FixedNow = Today.AddDays(1).AddHours(19).AddMinutes(30);
            var r = await AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().RunSupplementAsync());
            var dec = r.ListDecrease.Should().ContainSingle().Subject;
            (dec.OrderedQuantity, dec.DecreaseQuantity, dec.NewQuantity).Should().Be((10m, 2m, 8m));
            var all = Tasks((await c.GetResultAsync("/api/MyTask/GetMine")).Ok());
            var card = all.Should().ContainSingle(t => t.GetProperty("kind").GetString() == "PO_DECREASE", string.Join(" | ", all.Select(t => t.GetProperty("kind").GetString() + ":" + t.GetProperty("title").GetString()))).Subject;
            card.GetProperty("title").GetString().Should().Contain("trước 20:00");
            Guid lineId = card.GetProperty("objectId").GetGuid();

            (await c.PostFormAsync("/api/PurchaseOrder/DecreaseLine", ("Id", lineId), ("Quantity", "8"))).Fail("lý do");
            (await c.PostFormAsync("/api/PurchaseOrder/DecreaseLine", ("Id", lineId), ("Quantity", "12"), ("Reason", "Khách giảm 20%"))).Fail("nhỏ hơn số đang đặt");
            var ok = (await c.PostFormAsync("/api/PurchaseOrder/DecreaseLine", ("Id", lineId), ("Quantity", "8"), ("Reason", "Khách giảm 20%"))).Ok();
            ok.GetProperty("purchaseOrder").GetProperty("totalAmount").GetDecimal().Should().Be(800_000m);
            (await f.QueryAsync(db => db.PurchaseOrderLine.SingleAsync(l => l.Id == lineId))).Quantity.Should().Be(8m);
            (await f.QueryAsync(db => db.AuditChange.CountAsync(a => a.EntityName == "PurchaseOrderLine" && a.IdChange == lineId))).Should().BeGreaterThan(0, "AuditChange tự ghi");
            Tasks((await c.GetResultAsync("/api/MyTask/GetMine")).Ok()).Should().NotContain(t => t.GetProperty("kind").GetString() == "PO_DECREASE", "đã giảm → hết thẻ");
        }

        [Fact]
        public async Task Order_change_after_cutoff_card_shows_enough_from_stock_or_shortage()
        {
            var (f, w) = await SetupAsync();
            using var _ = f;
            f.Clock.FixedNow = Today.AddHours(14);
            using (var c = f.CreateAuthorizedClient())
            {
                await c.CreateApprovedSlipAsync(new PurchaseSlipTestHelpers.SlipLine(w.Vai, Need, 10m, w.Kg, w.Sup)); // đơn mua 10 kg về 03/03
            }
            f.Clock.FixedNow = Today.AddDays(1).AddHours(21);
            var up = await AsSystemAsync(f, sp => sp.GetRequiredService<IMaterialRequirementService>().OrderChangeImpactAsync(w.Order, JsonSerializer.Serialize(new { Kind = "CHANGE", Lines = new[] { new { Id = w.Line, Quantity = 120m } } })));
            up!.Sufficient.Should().BeFalse();
            up.Text.Should().Contain("Thiếu").And.Contain("Thịt vai KD17 2");
            var down = await AsSystemAsync(f, sp => sp.GetRequiredService<IMaterialRequirementService>().OrderChangeImpactAsync(w.Order, JsonSerializer.Serialize(new { Kind = "CHANGE", Lines = new[] { new { Id = w.Line, Quantity = 90m } } })));
            down!.Sufficient.Should().BeTrue();
            down.Text.Should().Be("Đủ từ tồn");
            (await f.QueryAsync(db => db.PurchaseRequest.CountAsync())).Should().Be(1, "không lập đề nghị mua khi đánh giá (chỉ phiếu mua đã có)");
        }
    }
}
