using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Menu.NlcPlanTests;

namespace AppDelicare.Tests.Menu
{
    /// <summary>KHT-FIX-3 (D-232): số tính tay mục 5 – tiền bước 4 (A), bỏ lựa chọn giữ tiền (B), một nguồn số, một kiểu lập, quyền xem tiền, tuần chạy chưa duyệt.</summary>
    public class KhtFix3Tests
    {
        internal static readonly DateTime Mon = new(2035, 6, 4);

        internal sealed record Fix(InMemoryApiFactory F, Guid Customer, Guid Loc, Guid Meal, Guid Menu, Guid Order, Guid[] Dish, Guid Shift);

        /// <summary>Một điểm, Sáng T2 giá 20.000: Lựa chọn 1 170 × 8.000, Lựa chọn 2 80 × 9.000, Lựa chọn 3 50 × 10.000, đồ uống 4.000 mỗi suất.</summary>
        internal static async Task<Fix> SeedAAsync(int options = 3, decimal[]? qty = null, string status = "Published")
        {
            var f = new InMemoryApiFactory();
            f.Settings["BusinessRules:WeekPlan:Enabled"] = "true";
            f.Clock.FixedNow = Mon.AddDays(-10).AddHours(9);
            Guid cus = Guid.NewGuid(), loc = Guid.NewGuid(), contract = Guid.NewGuid(), meal = Guid.NewGuid(), menu = Guid.NewGuid(), order = Guid.NewGuid(), catMain = Guid.NewGuid(), catDrink = Guid.NewGuid();
            Guid shift = Guid.Empty;
            var dish = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToArray(); // [0] = đồ uống
            decimal[] q = qty ?? [170, 80, 50];
            await f.SeedAsync(async db =>
            {
                var sh = await db.Shift.FirstOrDefaultAsync(x => x.Code == "SANG_6H");
                if (sh == null)
                {
                    db.Shift.Add(sh = new Shift { Id = Guid.NewGuid(), Code = "SANG_6H", Name = "Ca sáng" });
                }
                shift = sh.Id;
                db.Customer.Add(new Customer { Id = cus, Code = "KF3", Name = "Khách KF3", CIF = "KF3", CustomerType = "BUSINESS", DisplayName = "Khách KF3", Status = "Active" });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = loc, CustomerId = cus, Code = "KF3-A", Name = "Xưởng A" });
                db.Contract.Add(new Contract { Id = contract, CustomerId = cus, ContractNumber = "HD-KF3", Status = "Active", EffectiveFrom = new DateTime(2030, 1, 1) });
                db.ContractMeal.Add(new ContractMeal { Id = meal, ContractId = contract, MealType = "SANG", MealName = "Suất sáng", UnitPrice = 20000 });
                db.DishCategory.Add(new DishCategory { Id = catMain, Code = "KF3M", Name = "Món ăn sáng" });
                db.DishCategory.Add(new DishCategory { Id = catDrink, Code = "KF3D", Name = "Đồ uống" });
                db.Dish.Add(new Dish { Id = dish[0], Code = "KF3-U", Name = "Sữa KF3", DishCategoryId = catDrink, StandardCost = 4000, Status = "Active" });
                for (int i = 1; i <= 5; i++)
                {
                    db.Dish.Add(new Dish { Id = dish[i], Code = "KF3-" + i, Name = "Món " + i, DishCategoryId = catMain, StandardCost = 7000 + i * 1000, Status = "Active" });
                }
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "NU-KF3", Name = "Thực đơn KF3", VersionNo = 1, Status = status, MenuType = "COMMON", EffectiveFrom = Mon, EffectiveTo = Mon.AddDays(6),
                    Note = "[Kiểu lập] LC\n[Lựa chọn] SANG:" + string.Join(',', Enumerable.Range(1, options)) + " TRUA:1 TOI:1 DEM:1,2" });
                for (int day = 1; day <= 7; day++)
                {
                    for (int o = 1; o <= options; o++)
                    {
                        db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish[o], MealType = "SANG", SequenceNo = o, DayOfWeek = day, SortOrder = 1, PortionQty = 1 });
                        db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish[0], MealType = "SANG", SequenceNo = o, DayOfWeek = day, SortOrder = 9, PortionQty = 1, Note = o == 1 ? null : "[Đồ uống cả ngày]" });
                    }
                }
                db.Order.Add(new Order { Id = order, OrderNumber = "DH-KF3-1", OrderNo = "DH-KF3-1", CustomerId = cus, ContractId = contract, DeliveryLocationId = loc, OrderDate = Mon.AddDays(-10), MealDate = Mon, DeliveryDate = Mon, Status = "Draft",
                    TotalQuantity = q.Sum(), TotalAmount = q.Sum() * 20000 });
                for (int i = 0; i < q.Length; i++)
                {
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, ContractMealId = meal, MenuId = menu, MealType = "SANG", ShiftId = shift, MenuOptionNo = i + 1, Quantity = q[i], UnitPrice = 20000, LineAmount = q[i] * 20000, Amount = q[i] * 20000 });
                }
            });
            return new Fix(f, cus, loc, meal, menu, order, dish, shift);
        }

        /// <summary>nlc-6-flow: đơn nhập khi tuần chưa có thực đơn (dòng không ghi số lựa chọn), công bố xong nhập lại – không được nhân đôi suất; dữ liệu cũ lỡ có hai dòng thì dồn về một.</summary>
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public async Task Portions_entered_before_the_menu_exists_are_not_doubled_after_publishing(bool alreadyDoubled, bool sendBothKeys)
        {
            var x = await SeedAAsync(qty: alreadyDoubled ? [100, 0] : [100]);
            using var f = x.F;
            await f.SeedAsync(async db =>
            {
                foreach (var l in await db.OrderLine.ToListAsync())
                {
                    l.MenuOptionNo = l.Quantity == 0 ? 1 : null;
                    l.Quantity = 100;
                }
                foreach (var o in await db.Order.ToListAsync())
                {
                    o.TotalQuantity = alreadyDoubled ? 200 : 100;
                }
            });
            using var c = f.CreateAuthorizedClient();
            async Task<List<JsonElement>> RowsAsync() => [.. (await c.GetResultAsync($"/api/Order/GetWeek?CustomerId={x.Customer}&DeliveryLocationId={x.Loc}&WeekStart={Mon:yyyy-MM-dd}")).Ok().GetProperty("listRow").EnumerateArray()
                .Where(r => r.GetProperty("mealType").GetString() == "SANG")];
            var rows = await RowsAsync();
            rows.Should().HaveCount(3).And.OnlyContain(r => r.GetProperty("menuOptionNo").ValueKind == JsonValueKind.Number, "ba lựa chọn, không có hàng mặc định thứ hai");
            Num(rows[0].GetProperty("listCell")[0], "quantity").Should().Be(alreadyDoubled ? 200 : 100);

            var cells = new List<object> { new { mealDate = Mon, contractMealId = x.Meal, shiftId = (Guid?)x.Shift, menuOptionNo = (int?)1, quantity = 120m } };
            if (sendBothKeys)
            {
                cells.Insert(0, new { mealDate = Mon, contractMealId = x.Meal, shiftId = (Guid?)x.Shift, menuOptionNo = (int?)null, quantity = 120m });
            }
            var saved = await c.PostAsJsonAsync("/api/Order/SaveWeek", new { customerId = x.Customer, deliveryLocationId = x.Loc, weekStart = Mon, listCell = cells });
            saved.EnsureSuccessStatusCode();
            var left = await f.QueryAsync(db => db.OrderLine.AsNoTracking().Where(l => !l.IsDeleted && l.Quantity > 0).ToListAsync());
            left.Should().ContainSingle().Which.Quantity.Should().Be(120);
            (await f.QueryAsync(db => db.Order.AsNoTracking().Select(o => o.TotalQuantity).SingleAsync())).Should().Be(120);
            Num((await RowsAsync())[0].GetProperty("listCell")[0], "quantity").Should().Be(120);
            (await Detail(c)).GetProperty("board").GetProperty("portions").GetDecimal().Should().Be(120, "bước 4 cùng số");
        }

        private static decimal Num(JsonElement e, string p) => e.GetProperty(p).GetDecimal();

        private static async Task<JsonElement> Detail(HttpClient c) => (await c.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={Mon:yyyy-MM-dd}")).Ok();

        private static void ShouldBeSampleA(JsonElement b)
        {
            Num(b, "portions").Should().Be(300);
            Num(b, "revenue").Should().Be(6_000_000);
            Num(b, "cost").Should().Be(3_780_000);
            Num(b, "fcPct").Should().Be(63m);
            Num(b, "profit").Should().Be(2_220_000);
        }

        /// <summary>Cân số (mục 6.3): thẻ = Σ 7 ngày = Σ khách = Σ điểm giao = Σ menu = Σ bữa.</summary>
        internal static void ShouldBalance(JsonElement b)
        {
            foreach (string p in new[] { "portions", "revenue", "cost", "profit" })
            {
                decimal card = Num(b, p);
                b.GetProperty("listDay").EnumerateArray().Sum(x => Num(x, p)).Should().Be(card, p + " theo ngày");
                b.GetProperty("listCustomer").EnumerateArray().Sum(x => Num(x, p)).Should().Be(card, p + " theo khách");
                b.GetProperty("listCustomer").EnumerateArray().SelectMany(x => x.GetProperty("listPoint").EnumerateArray()).Sum(x => Num(x, p)).Should().Be(card, p + " theo điểm giao");
                b.GetProperty("listMenu").EnumerateArray().Sum(x => Num(x, p)).Should().Be(p == "portions" ? card - Num(b, "noDish") : card, p + " theo menu");
            }
            b.GetProperty("listMeal").EnumerateArray().Sum(x => Num(x, "portions")).Should().Be(Num(b, "portions"));
        }

        [Fact]
        public async Task Sample_A_money_is_right_everywhere_and_an_extra_order_only_shows_as_off_registration()
        {
            var s = await SeedAAsync();
            using var c = s.F.CreateAuthorizedClient();
            var d = await Detail(c);
            ShouldBeSampleA(d.GetProperty("board"));
            ShouldBalance(d.GetProperty("board"));
            ShouldBeSampleA(d.GetProperty("item"));
            d.GetProperty("board").GetProperty("off").GetProperty("listReason").GetArrayLength().Should().Be(0);
            var menus = d.GetProperty("board").GetProperty("listMenu").EnumerateArray().ToList();
            menus.Select(m => (m.GetProperty("name").GetString(), Num(m, "portions"), Num(m, "unitCost"))).Should().Equal(("Lựa chọn 1", 170, 12000), ("Lựa chọn 2", 80, 13000), ("Lựa chọn 3", 50, 14000));

            // Đơn phát sinh 50 suất + một đơn tuần trùng điểm trùng ngày 40 suất → bốn số không đổi, dòng Ngoài đăng ký nêu từng lý do.
            Guid extra = Guid.NewGuid(), dup = Guid.NewGuid();
            await s.F.SeedAsync(db =>
            {
                foreach (var (id, no, qty, reason) in new[] { (extra, "DH-KF3-X", 50m, "CUSTOMER_REQUEST"), (dup, "DH-KF3-D", 40m, (string?)null) })
                {
                    db.Order.Add(new Order { Id = id, OrderNumber = no, OrderNo = no, CustomerId = s.Customer, DeliveryLocationId = s.Loc, OrderDate = Mon.AddDays(-9), MealDate = Mon, DeliveryDate = Mon, Status = "Confirmed", ExtraReasonCode = reason, CreatedDate = DateTime.Now.AddDays(1), TotalQuantity = qty, TotalAmount = qty * 20000 });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = id, ContractMealId = s.Meal, MenuId = s.Menu, MealType = "SANG", ShiftId = s.Shift, MenuOptionNo = 1, Quantity = qty, UnitPrice = 20000 });
                }
                return Task.CompletedTask;
            });
            d = await Detail(c);
            ShouldBeSampleA(d.GetProperty("board"));
            ShouldBalance(d.GetProperty("board"));
            var off = d.GetProperty("board").GetProperty("off");
            Num(off, "portions").Should().Be(90);
            var by = off.GetProperty("listReason").EnumerateArray().ToDictionary(r => r.GetProperty("name").GetString()!, r => (Num(r, "portions"), Num(r, "revenue"), Num(r, "cost")));
            by["Đơn phát sinh"].Should().Be((50, 1_000_000, 600_000));
            by["Đơn trùng điểm giao, trùng ngày"].Should().Be((40, 800_000, 480_000));

            // Danh sách tuần cùng số.
            var row = (await c.GetResultAsync("/api/WeekPlan/GetList")).Ok().GetProperty("listData").EnumerateArray().Single(x => x.GetProperty("weekStart").GetDateTime() == Mon);
            ShouldBeSampleA(row);
            // Bước 1: giá thành riêng từng lựa chọn, FC cả tuần theo số suất.
            var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Mon:yyyy-MM-dd}")).Ok();
            Option(w, "SANG", 1).GetProperty("listCost")[0].GetDecimal().Should().Be(12000);
            Option(w, "SANG", 1).GetProperty("listFcPct")[0].GetDecimal().Should().Be(60);
            Option(w, "SANG", 3).GetProperty("listFcPct")[0].GetDecimal().Should().Be(70);
            w.GetProperty("avgFcPct").GetDecimal().Should().Be(63);
            w.GetProperty("fcByPortions").GetBoolean().Should().BeTrue();
        }

        [Fact]
        public async Task Dish_without_cost_hides_the_fc_of_its_option_and_portions_without_dishes_carry_no_money()
        {
            var s = await SeedAAsync();
            await s.F.SeedAsync(async db =>
            {
                (await db.Dish.FirstAsync(d => d.Id == s.Dish[2])).StandardCost = 0;
                db.MenuLine.RemoveRange(await db.MenuLine.Where(l => l.MenuId == s.Menu && l.SequenceNo == 3 && l.DayOfWeek == 1).ToListAsync());
            });
            using var c = s.F.CreateAuthorizedClient();
            var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Mon:yyyy-MM-dd}")).Ok();
            Option(w, "SANG", 2).GetProperty("listMissingCost")[0].GetInt32().Should().Be(1);
            Option(w, "SANG", 2).GetProperty("listFcPct")[0].ValueKind.Should().Be(JsonValueKind.Null);
            var b = (await Detail(c)).GetProperty("board");
            Num(b, "portions").Should().Be(300, "thẻ suất vẫn đủ số bước 2");
            Num(b, "noDish").Should().Be(50);
            Num(b, "revenue").Should().Be(250 * 20000);
            Num(b, "noDishRevenue").Should().Be(50 * 20000);
            b.GetProperty("missingCost").GetInt32().Should().Be(1);
            var kinds = b.GetProperty("listAttention").EnumerateArray().Select(a => (a.GetProperty("kind").GetString(), a.GetProperty("text").GetString())).ToList();
            kinds.Should().Contain(("NO_DISH", "Sáng T2 04/06: 50 suất chưa có món, chưa tính được giá thành"));
            kinds.Should().Contain(k => k.Item1 == "MISSING_COST" && k.Item2!.Contains("Món 2"));
            b.GetProperty("listMenu").EnumerateArray().Single(m => m.GetProperty("optionNo").GetInt32() == 2).GetProperty("fcPct").ValueKind.Should().Be(JsonValueKind.Null);
        }

        [Fact]
        public async Task Removing_an_option_moves_its_portions_to_option_1_and_keeps_quantity_and_money()
        {
            // Mục 5 B: bỏ Lựa chọn 5 đang 30 suất → 30 suất về Lựa chọn 1; tổng suất, thành tiền không đổi.
            var s = await SeedAAsync(5, [100, 40, 20, 10, 30], "Draft");
            using var c = s.F.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/Menu/RemoveOption", ("Id", s.Menu), ("MealType", "SANG"), ("OptionNo", 5), ("Confirm", true))).Ok();
            var lines = await s.F.QueryAsync(db => db.OrderLine.AsNoTracking().Where(l => l.OrderId == s.Order && !l.IsDeleted).OrderBy(l => l.MenuOptionNo).ToListAsync());
            lines.Select(l => (l.MenuOptionNo, l.Quantity, l.LineAmount, l.Amount)).Should().Equal((1, 130, 2_600_000, 2_600_000), (2, 40, 800_000, 800_000), (3, 20, 400_000, 400_000), (4, 10, 200_000, 200_000));
            var o = await s.F.QueryAsync(db => db.Order.AsNoTracking().FirstAsync(x => x.Id == s.Order));
            (o.TotalQuantity, o.TotalAmount).Should().Be((200, 4_000_000));
        }

        [Fact]
        public async Task Viewer_without_money_right_gets_no_money_in_the_data_and_unpublished_week_shows_portions_only()
        {
            var s = await SeedAAsync();
            Guid user = Guid.NewGuid(), group = Guid.NewGuid();
            await s.F.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = user, UserName = "bep-kf3", IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Code = "BEP-KF3", Name = "Bếp KF3" });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                var m = await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == "#/week-plan");
                if (m == null)
                {
                    db.ObjectMenu.Add(m = new ObjectMenu { Id = Guid.NewGuid(), Name = "Kế hoạch tuần", MetaLink = "#/week-plan", IsActive = true, LevelShow = 2 });
                }
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = m.Id, AllowAccess = true });
            });
            using var c = s.F.CreateAuthorizedClient(user);
            var d = await Detail(c);
            Num(d.GetProperty("board"), "portions").Should().Be(300);
            NoMoney(d);
            await s.F.SeedAsync(async db => (await db.Menu.FirstAsync(m => m.Id == s.Menu)).Status = "Draft");
            using var admin = s.F.CreateAuthorizedClient();
            d = await Detail(admin);
            Num(d.GetProperty("board"), "portions").Should().Be(300);
            NoMoney(d);

            static void NoMoney(JsonElement e)
            {
                switch (e.ValueKind)
                {
                    case JsonValueKind.Object:
                        foreach (var p in e.EnumerateObject())
                        {
                            if (p.Name is "revenue" or "cost" or "profit" or "fcPct" or "price" or "unitCost" or "avgPrice" or "excess" or "specialCost" or "noDishRevenue")
                            {
                                p.Value.ValueKind.Should().Be(JsonValueKind.Null, p.Name + " không được trả ra");
                            }
                            NoMoney(p.Value);
                        }
                        break;
                    case JsonValueKind.Array:
                        foreach (var x in e.EnumerateArray())
                        {
                            NoMoney(x);
                        }
                        break;
                }
            }
        }

        [Fact]
        public async Task Running_week_without_plan_approval_is_flagged_and_cannot_be_submitted()
        {
            var s = await SeedAAsync();
            s.F.Clock.FixedNow = Mon.AddDays(1).AddHours(9);
            using var c = s.F.CreateAuthorizedClient();
            var d = await Detail(c);
            d.GetProperty("item").GetProperty("stateName").GetString().Should().Be("Đang chạy, chưa duyệt kế hoạch");
            d.GetProperty("item").GetProperty("runUnapproved").GetBoolean().Should().BeTrue();
            d.GetProperty("listStep")[3].GetProperty("state").GetString().Should().Be("warn");
            d.GetProperty("canSubmit").GetBoolean().Should().BeFalse();
            (await c.PostFormAsync("/api/WeekPlan/Submit", ("WeekStart", Mon.ToString("yyyy-MM-dd")), ("WarningsSeen", "true"))).Fail("Tuần đang chạy");
        }

        [Fact]
        public async Task Approved_plan_with_split_portions_shows_no_false_change_and_adjusting_restarts_the_stages()
        {
            var s = await SeedAAsync();
            using var c = s.F.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/WeekPlan/Submit", ("WeekStart", Mon.ToString("yyyy-MM-dd")), ("WarningsSeen", "true"))).Ok();
            await s.F.SeedAsync(async db =>
            {
                var r = await db.ApprovalRequest.SingleAsync(x => x.BusinessId == s.Menu);
                (r.RequestStatus, r.CompletedAt) = ("Approved", s.F.Clock.FixedNow);
            });
            var ok = await Detail(c);
            ok.GetProperty("item").GetProperty("state").GetString().Should().Be("PLAN_OK");
            ok.GetProperty("listDiff").GetArrayLength().Should().Be(0, "chưa sửa gì thì không báo thay đổi menu của khách");

            await s.F.SeedAsync(async db => (await db.OrderLine.SingleAsync(l => l.OrderId == s.Order && l.MenuOptionNo == 2)).Quantity = 90);
            var adj = await Detail(c);
            adj.GetProperty("item").GetProperty("state").GetString().Should().Be("PLAN_ADJ");
            adj.GetProperty("listDiff").GetArrayLength().Should().BeGreaterThan(0);
            adj.GetProperty("listStage").EnumerateArray().Select(x => x.GetProperty("state").GetString()).Should().Equal("doing", "wait", "wait");
        }

        [Fact]
        public async Task Every_new_week_is_multi_option_and_an_old_draft_converts_without_losing_a_dish()
        {
            var s = await SeedAsync(true);
            using var c = s.F.CreateAuthorizedClient();
            Guid menuId = Guid.NewGuid();
            string[] sang = ["sang1", "sang2", "sang3", "sua"], trua = ["chinhA", "phu1", "rauA", "canhA", "com"];
            await s.F.SeedAsync(db =>
            {
                db.Menu.Add(new Model.Entity.Menu { Id = menuId, Code = "NU-OLD", Name = "Tuần kiểu cũ", VersionNo = 1, Status = "Draft", MenuType = "COMMON", EffectiveFrom = Week, EffectiveTo = Week.AddDays(6), Note = "[Kiểu lập] MON" });
                foreach (var (meal, keys, b) in new[] { ("SANG", sang, 0), ("TRUA", trua, 100) })
                {
                    for (int i = 0; i < keys.Length; i++)
                    {
                        db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menuId, DishId = s.D[keys[i]], MealType = meal, SequenceNo = 1, DayOfWeek = 2, SortOrder = b + i + 1, PortionQty = 1 });
                    }
                }
                return Task.CompletedTask;
            });
            var w = (await c.PostFormAsync("/api/Menu/ChangeWeekMode", ("Id", menuId), ("Mode", "LC"))).Ok();
            w.GetProperty("buildMode").GetString().Should().Be("LC");
            for (int o = 1; o <= 3; o++)
            {
                CellOf(w, "SANG", o, 1, 2).GetProperty("dishId").GetGuid().Should().Be(s.D["sang" + o]);
            }
            Meal(w, "SANG").GetProperty("drinkRow").GetProperty("listCell")[1].GetProperty("dishId").GetGuid().Should().Be(s.D["sua"]);
            foreach (var (row, key) in new[] { (1, "chinhA"), (3, "phu1"), (4, "rauA"), (5, "canhA"), (6, "com") })
            {
                CellOf(w, "TRUA", 1, row, 2).GetProperty("dishId").GetGuid().Should().Be(s.D[key]);
            }
            (await c.PostFormAsync("/api/Menu/ChangeWeekMode", ("Id", menuId), ("Mode", "MON"))).Fail("không hợp lệ"); // D-232 (k): chỉ còn một kiểu lập
            // Nhân bản tuần → tuần mới cũng nhiều lựa chọn, giữ số lựa chọn của tuần nguồn.
            (await c.PostFormAsync("/api/Menu/CreateWeek", ("weekStart", Week.AddDays(7).ToString("yyyy-MM-dd")), ("Mode", "COPY"), ("SourceId", menuId))).Ok();
            var copy = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week.AddDays(7):yyyy-MM-dd}")).Ok();
            Meal(copy, "SANG").GetProperty("listOption").GetArrayLength().Should().Be(3);
            copy.GetProperty("buildMode").GetString().Should().Be("LC");
            CellOf(copy, "SANG", 2, 1, 2).GetProperty("dishId").GetGuid().Should().Be(s.D["sang2"]);
        }
    }
}
