using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using World = AppDelicare.Tests.Production.DishPortionDlmTests.World;

namespace AppDelicare.Tests.Production
{
    /// <summary>
    /// DLM-3, 4, 5, 6 (D-230): lưu định lượng ở tab Công thức, khóa đường ghi khác, chi phí tính đúng khách, vòng đời yêu cầu riêng.
    /// Số tính tay: khách A 200 suất xin 350 g: nguyên liệu 35.000 ₫ thay 30.000 ₫ → thêm 200 × 5.000 = 1.000.000 ₫; FC 30.000 / 50.000 = 60 % → 70 %.
    /// </summary>
    public class MealSpecialRequestDlmTests
    {
        private static readonly DateTime Today = new(2035, 6, 4, 9, 0, 0);
        private static readonly DateTime Day = Today.Date.AddDays(1);

        private static async Task<LegacyResult> Post(HttpClient c, string action, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/" + action, body));

        private static object Ask(World w, decimal size, string? reason = "Làm ca nặng", Guid? loc = null, decimal? portions = null, DateTime? day = null, Guid? dish = null) => new
        {
            customerId = w.CustA, requestType = "PORTION", reason,
            listItem = new[] { new { deliveryLocationId = loc ?? w.LocA, mealDate = day ?? Day, mealType = "TRUA", dishId = dish ?? w.Dish, requestedSize = size, portions } },
        };

        private static async Task<decimal> FishAsync(World w)
        {
            using var c = w.F.CreateAuthorizedClient();
            var data = (await c.GetResultAsync($"/api/MaterialRequirement/GetHorizon?FromDate={Day:yyyy-MM-dd}&Days=1")).Ok();
            return Math.Round(data.GetProperty("listItem").EnumerateArray().Single(i => i.GetProperty("ingredientId").GetGuid() == w.Fish).GetProperty("totalRequired").GetDecimal(), 1);
        }

        private static async Task<List<MealSpecialRequest>> RowsAsync(World w) => await w.F.QueryAsync(db => db.MealSpecialRequest.AsNoTracking().OrderBy(r => r.CreatedDate).ToListAsync());

        [Fact]
        public async Task Preview_submit_approve_undo_and_withdraw_follow_the_numbers()
        {
            var w = await DishPortionDlmTests.SeedAsync();
            using var c = w.F.CreateAuthorizedClient();
            var p = (await Post(c, "MealSpecialRequest/Preview", Ask(w, 350, reason: null))).Ok();
            p.GetProperty("extraCost").GetDecimal().Should().BeApproximately(1_000_000, 100);
            p.GetProperty("meals").GetDecimal().Should().Be(200);
            p.GetProperty("fcBefore").GetDecimal().Should().Be(60);
            p.GetProperty("fcAfter").GetDecimal().Should().Be(70);
            p.GetProperty("fcOver").GetBoolean().Should().BeTrue();
            p.GetProperty("weeksInRow").GetInt32().Should().Be(1);
            (await RowsAsync(w)).Should().BeEmpty("tính thử không ghi");

            (await Post(c, "MealSpecialRequest/Submit", Ask(w, 350, reason: " "))).Fail("lý do");
            Guid sub = (await Post(c, "MealSpecialRequest/Submit", Ask(w, 350))).Ok().GetProperty("submissionId").GetGuid();
            (await FishAsync(w)).Should().Be(500, "chờ duyệt → theo chuẩn");
            (await Post(c, "MealSpecialRequest/Decide", new { submissionId = sub, approve = false })).Fail("câu trả lời");
            (await Post(c, "MealSpecialRequest/Decide", new { submissionId = sub, approve = true })).Ok();
            (await FishAsync(w)).Should().Be(516.7m);
            (await Post(c, "MealSpecialRequest/Decide", new { submissionId = sub, approve = true })).Fail("đã duyệt");
            (await RowsAsync(w)).Single().StandardSize.Should().Be(300);

            (await Post(c, "MealSpecialRequest/Undo", new { submissionId = sub })).Ok();
            (await FishAsync(w)).Should().Be(500);
            (await Post(c, "MealSpecialRequest/Decide", new { submissionId = sub, approve = true })).Ok();
            // Sửa 350 → 400: dòng đã duyệt còn hiệu lực tới khi dòng mới được duyệt.
            Guid second = (await Post(c, "MealSpecialRequest/Submit", Ask(w, 400))).Ok().GetProperty("submissionId").GetGuid();
            (await FishAsync(w)).Should().Be(516.7m);
            (await Post(c, "MealSpecialRequest/Decide", new { submissionId = second, approve = true })).Ok();
            (await FishAsync(w)).Should().Be(533.3m, "200 × 400 + 800 × 300 = 320 kg chín");
            (await RowsAsync(w)).Select(r => r.Status).Should().BeEquivalentTo("SUPERSEDED", "APPROVED");
            (await Post(c, "MealSpecialRequest/Withdraw", new { submissionId = second })).Ok();
            (await FishAsync(w)).Should().Be(500);
        }

        [Fact]
        public async Task Requests_are_validated_on_the_server()
        {
            var w = await DishPortionDlmTests.SeedAsync();
            using var c = w.F.CreateAuthorizedClient();
            (await Post(c, "MealSpecialRequest/Submit", Ask(w, 3000))).Fail("150 g đến 600 g");
            (await Post(c, "MealSpecialRequest/Submit", Ask(w, 300))).Fail("đúng định lượng chuẩn");
            (await Post(c, "MealSpecialRequest/Submit", Ask(w, 350, loc: w.LocB))).Fail("không thuộc khách");
            (await Post(c, "MealSpecialRequest/Submit", Ask(w, 350, portions: 500))).Fail("đến 200");
            (await Post(c, "MealSpecialRequest/Submit", Ask(w, 350, day: Day.AddDays(1)))).Fail("Chưa có suất");
            (await Post(c, "MealSpecialRequest/Submit", new { customerId = w.CustA, requestType = "MENU", reason = "x", listItem = new[] { new { deliveryLocationId = w.LocA, mealDate = Day, mealType = "TRUA", targetOptionNo = 2 } } })).Fail("Chưa bật đổi menu");
            await w.F.SeedAsync(async db => (await db.DishCategory.SingleAsync()).Name = "Món canh");
            (await Post(c, "MealSpecialRequest/Submit", Ask(w, 350))).Fail("món chính, món phụ");
        }

        [Fact]
        public async Task After_twenty_hours_nothing_can_be_sent_or_approved_and_pending_expires()
        {
            var w = await DishPortionDlmTests.SeedAsync();
            using var c = w.F.CreateAuthorizedClient();
            Guid sub = (await Post(c, "MealSpecialRequest/Submit", Ask(w, 350))).Ok().GetProperty("submissionId").GetGuid();
            async Task<int> Expire()
            {
                using var scope = w.F.Services.CreateScope();
                using var actor = scope.ServiceProvider.GetRequiredService<Data.Share.ICurrentActor>().BeginScope(Data.Share.ActorInfo.ForSystem(Guid.NewGuid()), "test");
                return (await scope.ServiceProvider.GetRequiredService<IMealSpecialRequestService>().ExpireAsync()).Count;
            }
            w.F.Clock.FixedNow = Today.Date.AddHours(19).AddMinutes(59);
            (await Expire()).Should().Be(0);
            w.F.Clock.FixedNow = Today.Date.AddHours(20);
            (await Post(c, "MealSpecialRequest/Decide", new { submissionId = sub, approve = true })).Fail("quá hạn");
            (await Post(c, "MealSpecialRequest/Submit", Ask(w, 400))).Fail("quá hạn");
            (await Expire()).Should().Be(1);
            (await Expire()).Should().Be(0);
            (await RowsAsync(w)).Single().Status.Should().Be("EXPIRED");
            (await FishAsync(w)).Should().Be(500);
        }

        [Fact]
        public async Task Expired_menu_and_portion_requests_of_one_customer_are_reported_separately()
        {
            // KHT-ALL U13: cùng KD, cùng khách, 1 yêu cầu đổi menu 06/09 + 1 yêu cầu định lượng 30/09 hết hạn cùng lúc → 2 tin, mỗi tin đúng loại / ngày.
            var w = await DishPortionDlmTests.SeedAsync();
            w.F.CreateAuthorizedClient().Dispose();
            var rows = new List<MealSpecialRequest>
            {
                new() { Id = Guid.NewGuid(), SubmissionId = Guid.NewGuid(), RequestType = "MENU", MealDate = new DateTime(2035, 5, 7), MealType = "TRUA", CustomerId = w.CustA, DeliveryLocationId = w.LocA, CreatedBy = InMemoryApiFactory.UserId, Status = "EXPIRED" },
                new() { Id = Guid.NewGuid(), SubmissionId = Guid.NewGuid(), RequestType = "PORTION", MealDate = Day, MealType = "TRUA", CustomerId = w.CustA, DeliveryLocationId = w.LocA, DishId = w.Dish, StandardSize = 300, RequestedSize = 350, CreatedBy = InMemoryApiFactory.UserId, Status = "EXPIRED" },
            };
            await w.F.SeedAsync(db =>
            {
                if (!db.IntegrationChannel.Any(c => c.ChannelCode == "WEB")) db.IntegrationChannel.Add(new IntegrationChannel { Id = Guid.NewGuid(), ChannelCode = "WEB", ChannelName = "Thông báo web", ProviderCode = "WEB", EnvironmentCode = "Development", ChannelStatus = "Active", ConfigJson = "{}" });
                return Task.CompletedTask;
            });
            using (var scope = w.F.Services.CreateScope())
            {
                using var actor = scope.ServiceProvider.GetRequiredService<Data.Share.ICurrentActor>().BeginScope(Data.Share.ActorInfo.ForSystem(Guid.NewGuid()), "test");
                await scope.ServiceProvider.GetRequiredService<IMealSpecialRequestService>().NotifyExpiredAsync(rows);
            }
            var msgs = await w.F.QueryAsync(db => db.OutboundMessage.AsNoTracking().Where(m => m.IdempotencyKey != null && m.IdempotencyKey.StartsWith("MSR_EXPIRED:")).ToListAsync());
            string Text(Guid id) => System.Text.RegularExpressions.Regex.Unescape(msgs.Single(m => m.IdempotencyKey!.StartsWith("MSR_EXPIRED:" + id.ToString("N"))).PayloadJson!);
            Text(rows[0].Id).Should().Contain(MealSpecialRequestType.Label("MENU")).And.Contain("07/05").And.NotContain(Day.ToString("dd/MM"));
            Text(rows[1].Id).Should().Contain(MealSpecialRequestType.Label("PORTION")).And.Contain(Day.ToString("dd/MM")).And.NotContain("07/05");
        }

        [Fact]
        public async Task Released_day_refuses_approval()
        {
            var w = await DishPortionDlmTests.SeedAsync();
            using var c = w.F.CreateAuthorizedClient();
            Guid sub = (await Post(c, "MealSpecialRequest/Submit", Ask(w, 350))).Ok().GetProperty("submissionId").GetGuid();
            await w.F.SeedAsync(db =>
            {
                Guid plan = Guid.NewGuid();
                db.ProductionPlan.Add(new ProductionPlan { Id = plan, PlanNumber = "KH1", PlanNo = "KH1", ProductionDate = Day, PlanDate = Day, Status = "Released" });
                db.ProductionOrder.Add(new ProductionOrder { Id = Guid.NewGuid(), ProductionPlanId = plan, DishId = w.Dish, RecipeId = w.Recipe, ProductionOrderNumber = "L1", ProductionOrderNo = "L1", Status = "Released", PlannedQty = 1000 });
                return Task.CompletedTask;
            });
            (await Post(c, "MealSpecialRequest/Decide", new { submissionId = sub, approve = true })).Fail("đã phát hành");
            (await Post(c, "MealSpecialRequest/Decide", new { submissionId = sub, approve = false, note = "Bếp đã nấu" })).Ok();
        }

        [Fact]
        public async Task Same_ask_for_many_locations_is_one_card_and_weeks_in_a_row_are_counted()
        {
            var w = await DishPortionDlmTests.SeedAsync();
            Guid loc2 = Guid.NewGuid();
            await w.F.SeedAsync(db =>
            {
                Guid order = Guid.NewGuid();
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = loc2, CustomerId = w.CustA, Code = "DGA2", Name = "Xưởng A2" });
                db.Order.Add(new Order { Id = order, OrderNumber = "DH-A2", OrderNo = "DH-A2", CustomerId = w.CustA, DeliveryLocationId = loc2, OrderDate = Today.Date, MealDate = Day, DeliveryDate = Day, Status = "Draft" });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = w.Menu, MealType = "TRUA", ShiftId = w.Shift, Quantity = 100, UnitPrice = 50000 });
                foreach (int back in new[] { 7, 14, 28 })
                {
                    db.MealSpecialRequest.Add(new MealSpecialRequest { Id = Guid.NewGuid(), SubmissionId = Guid.NewGuid(), RequestType = "PORTION", WeekStart = Today.Date.AddDays(-back), MealDate = Day.AddDays(-back), MealType = "TRUA",
                        CustomerId = w.CustA, DeliveryLocationId = w.LocA, DishId = w.Dish, StandardSize = 300, RequestedSize = 350, Reason = "Ca nặng", Status = "APPROVED" });
                }
                return Task.CompletedTask;
            });
            using var c = w.F.CreateAuthorizedClient();
            (await Post(c, "MealSpecialRequest/Submit", new
            {
                customerId = w.CustA, requestType = "PORTION", reason = "Ca nặng",
                listItem = new[] { w.LocA, loc2 }.Select(l => new { deliveryLocationId = l, mealDate = Day, mealType = "TRUA", dishId = w.Dish, requestedSize = 350 }),
            })).Ok().GetProperty("count").GetInt32().Should().Be(2);
            var list = await LegacyResult.ReadAsync(await c.GetAsync($"/api/MealSpecialRequest/GetList?WeekStart={Today:yyyy-MM-dd}"));
            var card = list.ListData.EnumerateArray().Single();
            card.GetProperty("weeksInRow").GetInt32().Should().Be(3);
            card.GetProperty("meals").GetDecimal().Should().Be(300);
            card.GetProperty("extraCost").GetDecimal().Should().BeApproximately(1_500_000, 150);
            var line = card.GetProperty("listLine").EnumerateArray().Single();
            line.GetProperty("listLocation").GetArrayLength().Should().Be(2);
        }

        /// <summary>D-230 x: phiếu chia tách dòng, dòng riêng đứng trên; số suất giữ nguyên; tắt công tắc không có phiếu.</summary>
        [Fact]
        public async Task Serving_sheet_puts_the_special_point_first_and_keeps_portions()
        {
            var w = await DishPortionDlmTests.SeedAsync();
            await DishPortionDlmTests.RequestAsync(w, 350);
            using var c = w.F.CreateAuthorizedClient();
            var b = (await c.GetResultAsync($"/api/PackingOrder/GetBoard?date={Day:yyyy-MM-dd}")).Ok();
            b.GetProperty("portionsTotal").GetDecimal().Should().Be(1000);
            var rows = b.GetProperty("listServe").EnumerateArray().ToList();
            rows.Select(r => (r.GetProperty("special").GetBoolean(), r.GetProperty("sizeText").GetString(), r.GetProperty("meals").GetDecimal(), r.GetProperty("totalText").GetString()))
                .Should().Equal((true, "350 g", 200m, "70 kg"), (false, "300 g", 800m, "240 kg"));
            rows[0].GetProperty("listPoint")[0].GetProperty("customerName").GetString().Should().Be("Khách A");
            rows[1].GetProperty("allPoints").GetBoolean().Should().BeFalse();
            b.GetProperty("listRow").EnumerateArray().SelectMany(r => r.GetProperty("listCell").EnumerateArray()).Select(x => x.TryGetProperty("sizeText", out var t) ? t.GetString() : null)
                .Should().BeEquivalentTo("350 g", null);

            var off = await DishPortionDlmTests.SeedAsync(enabled: false);
            using var c2 = off.F.CreateAuthorizedClient();
            var o = (await c2.GetResultAsync($"/api/PackingOrder/GetBoard?date={Day:yyyy-MM-dd}")).Ok();
            (o.TryGetProperty("listServe", out var x2) && x2.ValueKind != JsonValueKind.Null).Should().BeFalse();
        }

        /// <summary>AC 4: chi phí tăng nằm đúng ở khách xin, tổng nguyên liệu thực tế không đổi.</summary>
        [Fact]
        public async Task Extra_cost_lands_on_the_right_customer()
        {
            var w = await DishPortionDlmTests.SeedAsync();
            await DishPortionDlmTests.RequestAsync(w, 350);
            await w.F.SeedAsync(async db =>
            {
                foreach (var o in await db.Order.ToListAsync()) o.Status = "Delivered";
            });
            using var c = w.F.CreateAuthorizedClient();
            async Task<decimal> Cost(Guid order) => (await c.PostFormAsync("/api/MealCost/Calculate", ("OrderId", order))).Ok().GetProperty("listLine")[0].GetProperty("totalActualCost").GetDecimal();
            (await Cost(w.OrderA)).Should().BeApproximately(200 * 35000, 100, "chưa có giá thành thực tế → giá chuẩn + nguyên liệu thêm");
            (await Cost(w.OrderB)).Should().Be(800 * 30000);

            // Có giá thành thực tế 31 triệu nguyên liệu + 2 triệu nhân công → nguyên liệu chia theo chi phí từng cỡ, nhân công chia theo suất.
            await w.F.SeedAsync(db =>
            {
                Guid plan = Guid.NewGuid(), po = Guid.NewGuid(), batch = Guid.NewGuid();
                db.ProductionPlan.Add(new ProductionPlan { Id = plan, PlanNumber = "KH1", PlanNo = "KH1", ProductionDate = Day, PlanDate = Day, Status = "Released" });
                db.ProductionOrder.Add(new ProductionOrder { Id = po, ProductionPlanId = plan, DishId = w.Dish, RecipeId = w.Recipe, ShiftId = w.Shift, ProductionOrderNumber = "L1", ProductionOrderNo = "L1", Status = "Completed", PlannedQty = 1000 });
                db.ProductionBatch.Add(new ProductionBatch { Id = batch, ProductionOrderId = po, BatchNumber = "M1", BatchNo = "M1", Status = "Passed", PlannedQuantity = 1000, ActualQuantity = 1000 });
                db.ActualCost.Add(new ActualCost { Id = Guid.NewGuid(), ProductionOrderId = po, ProductionBatchId = batch, MaterialCost = 31_000_000, LaborCost = 2_000_000, TotalCost = 33_000_000 });
                return Task.CompletedTask;
            });
            decimal a = await Cost(w.OrderA), b = await Cost(w.OrderB);
            a.Should().BeApproximately(7_000_000 + 400_000, 200);
            b.Should().BeApproximately(24_000_000 + 1_600_000, 200);
            (a + b).Should().BeApproximately(33_000_000, 1);
        }

        [Fact]
        public async Task Serving_size_cannot_be_written_through_the_dish_form()
        {
            foreach (bool on in new[] { true, false })
            {
                var w = await DishPortionDlmTests.SeedAsync(enabled: on);
                using var c = w.F.CreateAuthorizedClient();
                var dish = await w.F.QueryAsync(db => db.Dish.AsNoTracking().SingleAsync());
                async Task<LegacyResult> Put(params (string, object?)[] extra) => await LegacyResult.ReadAsync(await c.PutAsync("/api/Dish/Update", new FormUrlEncodedContent(
                    new[] { ("Id", (object?)dish.Id), ("Name", dish.Name), ("DishCategoryId", dish.DishCategoryId), ("Status", "Active") }.Concat(extra).ToDictionary(x => x.Item1, x => x.Item2?.ToString() ?? ""))));
                var changed = await Put(("StandardServingSize", 350));
                if (on) changed.Fail("tab Công thức"); else changed.Ok();
                (await Put()).Ok();
                (await w.F.QueryAsync(db => db.Dish.AsNoTracking().SingleAsync())).StandardServingSize.Should().Be(on ? 300 : null, "tắt công tắc: y như trước");
            }
        }

        [Fact]
        public async Task Recipe_tab_edits_lines_swell_and_reuses_the_open_draft()
        {
            var w = await DishPortionDlmTests.SeedAsync();
            using var c = w.F.CreateAuthorizedClient();
            object Body(decimal size, object line) => new { dishId = w.Dish, size, listLine = new[] { line } };
            var p = (await Post(c, "Recipe/PreviewPortion", Body(300, new { ingredientId = w.Fish, cookWastePercent = 40 }))).Ok();
            p.GetProperty("rawWeight").GetDecimal().Should().Be(625, "300 ÷ 0,6 ÷ 0,8");
            p.GetProperty("changed").GetBoolean().Should().BeTrue();
            (await Post(c, "Recipe/PreviewPortion", Body(300, new { ingredientId = w.Fish, cookWastePercent = 95 }))).Fail("hao hụt");
            (await Post(c, "Recipe/PreviewPortion", Body(300, new { ingredientId = w.Fish, swell = 6 }))).Fail("tỷ lệ nở");
            p = (await Post(c, "Recipe/PreviewPortion", Body(300, new { ingredientId = w.Fish, swell = 2.4, prepWastePercent = 0 }))).Ok();
            p.GetProperty("rawWeight").GetDecimal().Should().Be(125, "300 ÷ 2,4");

            Guid one = (await Post(c, "Recipe/SavePortion", Body(350, new { ingredientId = w.Fish, swell = 2.4, prepWastePercent = 0 }))).Ok().GetGuid();
            Guid two = (await Post(c, "Recipe/SavePortion", new { dishId = w.Dish, size = 280 })).Ok().GetGuid();
            two.Should().Be(one, "đang có bản nháp thì sửa đúng bản đó");
            var line = await w.F.QueryAsync(db => db.RecipeLine.AsNoTracking().SingleAsync(l => l.RecipeId == one));
            line.Quantity.Should().BeApproximately(28m, 0.0001m);
            line.YieldPercent.Should().Be(240);
            await w.F.SeedAsync(async db => (await db.Recipe.SingleAsync(r => r.Id == one)).Status = "PendingApproval");
            (await Post(c, "Recipe/SavePortion", new { dishId = w.Dish, size = 320 })).Fail("chờ duyệt");
            (await c.GetResultAsync($"/api/Recipe/GetPortion?dishId={w.Dish}")).Ok().GetProperty("size").GetDecimal().Should().Be(280, "mở đúng bản đang chờ duyệt");
        }
    }
}
