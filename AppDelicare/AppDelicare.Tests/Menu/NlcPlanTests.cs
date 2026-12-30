using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// NLC-1 (D-229 a, b, c, d, f): thực đơn tuần nhiều lựa chọn – lưu, menu phụ lấy theo menu chính, đồ uống cả ngày, thêm / bỏ lựa chọn,
    /// số mua / nấu theo từng lựa chọn (AC 4, AC 5).
    /// </summary>
    public class NlcPlanTests
    {
        internal static readonly DateTime Week = new(2035, 6, 4);   // thứ Hai

        internal sealed record Seed(InMemoryApiFactory F, Dictionary<string, Guid> D);

        /// <summary>Nhóm món thật (tên như DB dev) + món có công thức khóa và giá thành chuẩn.</summary>
        internal static async Task<Seed> SeedAsync(bool weekPlan = false)
        {
            var f = new InMemoryApiFactory();
            if (weekPlan)
            {
                f.Settings["BusinessRules:WeekPlan:Enabled"] = "true";
            }
            f.Clock.FixedNow = Week.AddDays(-7).AddHours(9);
            string k = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            var d = new Dictionary<string, Guid>();
            var cats = new Dictionary<string, Guid>();
            (string Key, string Cat, decimal Cost)[] plan = new (string Key, string Cat, decimal Cost)[]
            {
                ("chinhA", "Món chính", 9000), ("chinhB", "Món chính", 9500), ("chinhC", "Món chính", 8800), ("chinhD", "Món chính", 9900),
                ("canhA", "Món canh", 1500), ("canhB", "Món canh", 1600), ("canhC", "Món canh", 1700),
                ("rauA", "Món rau", 1200), ("com", "Món cơm", 2000),
                ("banh1", "Món ăn sáng", 5200), ("banh3", "Món ăn sáng", 6800), ("cha", "Món ăn sáng", 3600),
                ("sua", "Đồ uống", 4100), ("sua2", "Đồ uống", 4300),
            }.Concat(Enumerable.Range(1, 8).Select(i => ($"sang{i}", "Món ăn sáng", 5000m + i * 100)))
             .Concat(Enumerable.Range(1, 6).Select(i => ($"dem{i}", "Món ăn đêm", 6000m + i * 100)))
             .Concat(Enumerable.Range(1, 12).Select(i => ($"chinh{i}", "Món chính", 8000m + i * 100)))
             .Concat(Enumerable.Range(1, 6).Select(i => ($"phu{i}", "Món phụ", 2500m + i * 10)))
             .Concat(Enumerable.Range(1, 4).Select(i => ($"rau{i}", "Món rau", 1200m + i * 10)))
             .Concat(Enumerable.Range(1, 4).Select(i => ($"canh{i}", "Món canh", 1500m + i * 10)))
             .Concat(Enumerable.Range(1, 3).Select(i => ($"tm{i}", "Món tráng miệng", 1800m + i * 10)))
             .Concat([("sua3", "Đồ uống", 4200m)]).Select(x => (x.Item1, x.Item2, x.Item3)).ToArray();
            await f.SeedAsync(db =>
            {
                foreach (var cat in plan.Select(p => p.Cat).Distinct())
                {
                    cats[cat] = Guid.NewGuid();
                    db.DishCategory.Add(new DishCategory { Id = cats[cat], Code = "NC" + cats.Count + k, Name = cat });
                }
                int i = 0;
                foreach (var (key, cat, cost) in plan)
                {
                    d[key] = Guid.NewGuid();
                    db.Dish.Add(new Dish { Id = d[key], Code = $"NL{i++:00}{k}", Name = $"{key} {k}", DishCategoryId = cats[cat], StandardCost = cost, Status = "Active" });
                    db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = d[key], VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                }
                return Task.CompletedTask;
            });
            return new Seed(f, d);
        }

        internal static async Task<Guid> CreateLcAsync(HttpClient c)
            => (await c.PostFormAsync("/api/Menu/CreateWeek", ("weekStart", Week.ToString("yyyy-MM-dd")), ("Mode", "LC"))).Ok().GetProperty("menuId").GetGuid();

        internal static async Task<JsonElement> Cell(HttpClient c, Guid menuId, string meal, int option, int row, int day, Guid? dish)
            => (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Menu/SaveCell", new { menuId, mealType = meal, optionNo = option, slot = row, day, dishId = dish }))).Ok();

        internal static JsonElement Meal(JsonElement w, string meal) => w.GetProperty("listMeal").EnumerateArray().Single(m => m.GetProperty("mealType").GetString() == meal);

        internal static JsonElement Option(JsonElement w, string meal, int no) => Meal(w, meal).GetProperty("listOption").EnumerateArray().Single(o => o.GetProperty("optionNo").GetInt32() == no);

        internal static JsonElement CellOf(JsonElement w, string meal, int option, int row, int day)
            => Option(w, meal, option).GetProperty("listRow").EnumerateArray().Single(r => r.GetProperty("rowNo").GetInt32() == row).GetProperty("listCell")[day - 1];

        private Task<List<MenuLine>> LinesAsync(Seed s, Guid menuId, string meal, int day)
            => s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == meal && l.DayOfWeek == day).ToListAsync());

        [Fact]
        public async Task Copy_previous_week_replaces_dishes_keeps_customer_menu_and_no_serve_and_reports_when_empty()
        {
            var s = await SeedAsync();
            using var c = s.F.CreateAuthorizedClient();
            Guid prev = await CreateLcAsync(c);
            await Cell(c, prev, "SANG", 1, 9, 1, s.D["sua"]);
            await Cell(c, prev, "SANG", 1, 1, 1, s.D["banh1"]);
            await Cell(c, prev, "SANG", 3, 1, 1, s.D["banh3"]);
            await Cell(c, prev, "TRUA", 1, 1, 2, s.D["chinhA"]);
            await Cell(c, prev, "TRUA", 1, 5, 2, s.D["canhA"]);
            await Cell(c, prev, "TRUA", 2, 1, 2, s.D["chinhB"]);
            await Cell(c, prev, "TRUA", 1, 1, 4, s.D["chinhC"]);
            DateTime next = Week.AddDays(7);
            Guid id = (await c.PostFormAsync("/api/Menu/CreateWeek", ("weekStart", next.ToString("yyyy-MM-dd")), ("Mode", "LC"))).Ok().GetProperty("menuId").GetGuid();
            await Cell(c, id, "TRUA", 1, 1, 5, s.D["chinhB"]);
            await s.F.SeedAsync(db => { db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = id, DishId = s.D["chinhC"], MealType = "TRUA", DayOfWeek = 2, SequenceNo = 6, SortOrder = 201, PortionQty = 1 }); return Task.CompletedTask; });
            (await c.PostFormAsync("/api/Menu/SetNoServe", ("Id", id), ("MealType", "TRUA"), ("Day", 4), ("NoServe", true))).Ok();

            var w = (await c.PostFormAsync("/api/Menu/CopyPreviousWeek", ("Id", id))).Ok();
            CellOf(w, "SANG", 1, 1, 1).GetProperty("dishId").GetGuid().Should().Be(s.D["banh1"]);
            CellOf(w, "SANG", 3, 1, 1).GetProperty("dishId").GetGuid().Should().Be(s.D["banh3"]);
            CellOf(w, "TRUA", 2, 1, 2).GetProperty("dishId").GetGuid().Should().Be(s.D["chinhB"]);
            CellOf(w, "TRUA", 2, 5, 2).GetProperty("inherited").GetBoolean().Should().BeTrue("menu phụ vẫn theo canh của menu chính");
            CellOf(w, "TRUA", 1, 1, 5).GetProperty("dishId").ValueKind.Should().Be(JsonValueKind.Null, "món đang có được thay bằng tuần trước");
            (await LinesAsync(s, id, "SANG", 1)).Where(l => l.SequenceNo == 3).Select(l => l.DishId).Should().BeEquivalentTo([s.D["banh3"], s.D["sua"]], "đồ uống cả ngày áp cho mọi lựa chọn");
            (await LinesAsync(s, id, "TRUA", 4)).Should().BeEmpty("bữa Không phục vụ của tuần này giữ nguyên");
            (await LinesAsync(s, id, "TRUA", 2)).Should().Contain(l => l.SequenceNo == 6 && l.DishId == s.D["chinhC"], "menu riêng của khách giữ nguyên");
            int n = (await LinesAsync(s, id, "TRUA", 2)).Count;
            (await c.PostFormAsync("/api/Menu/CopyPreviousWeek", ("Id", id))).Ok();
            (await LinesAsync(s, id, "TRUA", 2)).Should().HaveCount(n, "chép lại không nhân đôi món");
            (await LinesAsync(s, prev, "TRUA", 2)).Should().HaveCount(4, "tuần nguồn không đổi");

            (await c.PostFormAsync("/api/Menu/CopyPreviousWeek", ("Id", prev))).Fail("chưa có thực đơn để chép");
        }

        [Fact]
        public async Task Lc_week_has_options_per_meal_sub_menus_follow_main_and_drink_applies_to_every_option()
        {
            var s = await SeedAsync();
            using var c = s.F.CreateAuthorizedClient();
            Guid menuId = await CreateLcAsync(c);
            var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
            w.GetProperty("buildMode").GetString().Should().Be("LC");
            w.GetProperty("buildModeName").GetString().Should().Be("Nhiều lựa chọn");
            Meal(w, "SANG").GetProperty("listOption").EnumerateArray().Select(o => o.GetProperty("name").GetString()).Should().Equal(["Lựa chọn 1", "Lựa chọn 2", "Lựa chọn 3"], "D-232 (a): bữa Sáng mở sẵn 3 lựa chọn");
            Meal(w, "TRUA").GetProperty("listOption").EnumerateArray().Select(o => o.GetProperty("name").GetString()).Should().Equal("Menu chính", "Menu phụ 1", "Menu phụ 2");
            Meal(w, "TOI").GetProperty("listOption").GetArrayLength().Should().Be(2);
            Meal(w, "DEM").GetProperty("listOption").GetArrayLength().Should().Be(2, "D-232 (a): bữa Đêm mở sẵn 2 lựa chọn");
            Option(w, "TRUA", 1).GetProperty("listRow").EnumerateArray().Select(r => r.GetProperty("categoryName").GetString())
                .Should().Equal("Món chính 1", "Món chính 2", "Món phụ", "Món rau", "Món canh", "Cơm", "Tráng miệng");
            Option(w, "TRUA", 2).GetProperty("listRow").EnumerateArray().Select(r => r.GetProperty("rowNo").GetInt32()).Should().Equal(1, 3, 4, 5);
            Meal(w, "SANG").GetProperty("drinkRow").GetProperty("categoryName").GetString().Should().Be("Đồ uống cả ngày");
            Meal(w, "TRUA").GetProperty("drinkRow").ValueKind.Should().Be(JsonValueKind.Null);

            // AC 4: menu phụ chỉ khai món khác; dòng còn lại theo menu chính, sửa menu chính → menu phụ đổi theo; menu phụ tự khai canh → không đổi.
            await Cell(c, menuId, "TRUA", 1, 1, 2, s.D["chinhA"]);
            await Cell(c, menuId, "TRUA", 1, 5, 2, s.D["canhA"]);
            w = await Cell(c, menuId, "TRUA", 2, 1, 2, s.D["chinhB"]);
            CellOf(w, "TRUA", 2, 5, 2).GetProperty("inherited").GetBoolean().Should().BeTrue();
            CellOf(w, "TRUA", 2, 5, 2).GetProperty("dishId").GetGuid().Should().Be(s.D["canhA"]);
            await Cell(c, menuId, "TRUA", 3, 1, 2, s.D["chinhC"]);
            await Cell(c, menuId, "TRUA", 3, 5, 2, s.D["canhC"]);
            w = await Cell(c, menuId, "TRUA", 1, 5, 2, s.D["canhB"]);
            CellOf(w, "TRUA", 2, 5, 2).GetProperty("dishId").GetGuid().Should().Be(s.D["canhB"], "menu phụ 1 đang theo menu chính");
            CellOf(w, "TRUA", 3, 5, 2).GetProperty("dishId").GetGuid().Should().Be(s.D["canhC"], "menu phụ 2 đã khai canh riêng");
            CellOf(w, "TRUA", 3, 5, 2).GetProperty("inherited").GetBoolean().Should().BeFalse();
            var lines = await LinesAsync(s, menuId, "TRUA", 2);
            lines.Where(l => l.SequenceNo == 2).Select(l => l.DishId).Should().BeEquivalentTo([s.D["chinhB"], s.D["canhB"]], "lưu đủ món của menu phụ để mua, nấu (D-229 c)");
            lines.Where(l => l.SequenceNo == 3).Select(l => l.DishId).Should().BeEquivalentTo([s.D["chinhC"], s.D["canhC"]]);
            Option(w, "TRUA", 2).GetProperty("listCost")[1].GetDecimal().Should().Be(9500 + 1600, "giá thành menu phụ gồm món lấy theo menu chính");

            // Bỏ món tự khai cuối cùng của menu phụ trong ngày → menu phụ không còn ngày đó (không giữ bản chép).
            await Cell(c, menuId, "TRUA", 2, 1, 2, null);
            (await LinesAsync(s, menuId, "TRUA", 2)).Should().NotContain(l => l.SequenceNo == 2);

            // D-229 a: đồ uống cả ngày áp cho mọi lựa chọn có món; món kèm để trống không báo thiếu (AC 1).
            await Cell(c, menuId, "SANG", 1, 9, 1, s.D["sua"]);
            await Cell(c, menuId, "SANG", 1, 1, 1, s.D["banh1"]);
            w = await Cell(c, menuId, "SANG", 3, 1, 1, s.D["banh3"]);
            var sang = await LinesAsync(s, menuId, "SANG", 1);
            sang.Where(l => l.SequenceNo == 3).Select(l => l.DishId).Should().BeEquivalentTo([s.D["banh3"], s.D["sua"]]);
            sang.Where(l => l.SequenceNo == 2).Should().BeEmpty("lựa chọn chưa có món trong ngày không nhận đồ uống");
            CellOf(w, "SANG", 1, 2, 1).GetProperty("flag").ValueKind.Should().Be(JsonValueKind.Null, "món kèm được để trống");
            CellOf(w, "SANG", 3, 2, 1).GetProperty("flag").ValueKind.Should().Be(JsonValueKind.Null);
            await Cell(c, menuId, "SANG", 3, 9, 1, s.D["sua2"]);   // dòng đồ uống của lựa chọn nào cũng là đồ uống cả ngày
            sang = await LinesAsync(s, menuId, "SANG", 1);
            sang.Where(l => l.SortOrder == 9).Select(l => (l.SequenceNo, l.DishId)).Should().BeEquivalentTo(new[] { ((int?)1, s.D["sua2"]), ((int?)3, s.D["sua2"]) });
        }

        private static List<(int, string?, int?, int?, Guid)> Snap(List<MenuLine> l) => [.. l.Select(x => (x.SortOrder, x.MealType, x.SequenceNo, x.DayOfWeek, x.DishId)).OrderBy(x => x.ToString())];

        [Fact]
        public async Task Suggest_fills_every_option_without_same_day_main_repeats_and_only_touches_the_open_meal()
        {
            var s = await SeedAsync();
            using var c = s.F.CreateAuthorizedClient();
            Guid menuId = await CreateLcAsync(c);
            (await c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId))).Ok();
            var all = await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted).ToListAsync());
            for (int day = 1; day <= 7; day++)
            {
                // D-229 e, D-232 a: 3 lựa chọn sáng mỗi ngày, món chính không trùng nhau trong ngày; đồ uống không lặp ngày liền trước.
                var sangMains = all.Where(l => l.MealType == "SANG" && l.DayOfWeek == day && l.SortOrder == 1).ToList();
                sangMains.Select(l => l.SequenceNo).Should().BeEquivalentTo(new int?[] { 1, 2, 3 });
                sangMains.Select(l => l.DishId).Should().OnlyHaveUniqueItems();
                var drink = all.Where(l => l.MealType == "SANG" && l.DayOfWeek == day && l.SortOrder == 9 && l.Note == null).Should().ContainSingle().Subject;
                all.Where(l => l.MealType == "SANG" && l.DayOfWeek == day && l.SortOrder == 9 && l.Note == "[Đồ uống cả ngày]").Should().HaveCount(2, "đồ uống chép cho 2 lựa chọn còn lại");
                if (day > 1)
                {
                    drink.DishId.Should().NotBe(all.Single(l => l.MealType == "SANG" && l.DayOfWeek == day - 1 && l.SortOrder == 9 && l.Note == null).DishId);
                }
                var trua = all.Where(l => l.MealType == "TRUA" && l.DayOfWeek == day && l.SequenceNo == 1).ToList();
                trua.Select(l => l.SortOrder).Should().BeEquivalentTo(new[] { 101, 102, 103, 104, 105, 106, 107 }, "menu chính 7 dòng");
                var subMain = all.Where(l => l.MealType == "TRUA" && l.DayOfWeek == day && l.SequenceNo > 1 && l.SortOrder == 101 && l.Note == null).Select(l => l.DishId).ToList();
                subMain.Should().HaveCount(2).And.OnlyHaveUniqueItems();
                subMain.Should().NotIntersectWith(trua.Where(l => l.SortOrder is 101 or 102).Select(l => l.DishId), "menu phụ khác món chính của menu chính");
            }
            var mains = all.Where(l => l.MealType == "TRUA" && l.SortOrder is 101 or 102 && l.Note == null).Select(l => l.DishId).ToList();
            mains.Count.Should().BeGreaterThan(12, "đủ dòng món chính trưa cả tuần");

            // AC 3: gợi ý bữa Trưa (gợi ý lại) → ba bữa kia không đổi một dòng nào; chỉ điền ô trống → ô đã có món không đổi.
            var others = Snap(all.Where(l => l.MealType != "TRUA").ToList());
            (await c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId), ("MealType", "TRUA"))).Ok();
            var after = await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted).ToListAsync());
            Snap(after.Where(l => l.MealType != "TRUA").ToList()).Should().Equal(others);
            await Cell(c, menuId, "SANG", 3, 1, 4, null);
            var before = Snap(after.Where(l => !(l.MealType == "SANG" && l.SequenceNo == 3 && l.DayOfWeek == 4)).ToList());
            var w = (await c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId), ("OnlyEmpty", true))).Ok();
            var refill = await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted).ToListAsync());
            Snap(refill.Where(l => !(l.MealType == "SANG" && l.SequenceNo == 3 && l.DayOfWeek == 4)).ToList()).Should().Equal(before);
            refill.Should().Contain(l => l.MealType == "SANG" && l.SequenceNo == 3 && l.DayOfWeek == 4 && l.SortOrder == 1, "ô trống được điền lại");

            // Cảnh báo ghi rõ lựa chọn: bỏ món chính Lựa chọn 2 thứ Ba (còn món kèm) → "Sáng T3 · Lựa chọn 2: còn trống Món chính".
            await Cell(c, menuId, "SANG", 2, 2, 2, s.D["cha"]);
            w = await Cell(c, menuId, "SANG", 2, 1, 2, null);
            w.GetProperty("listWarn").EnumerateArray().Select(x => x.GetProperty("text").GetString()).Should().Contain(t => t!.Contains("· Lựa chọn 2: còn trống Món chính"));
        }

        [Fact]
        public async Task Options_add_until_full_remove_moves_portions_to_main_and_demand_counts_each_option()
        {
            var s = await SeedAsync();
            using var c = s.F.CreateAuthorizedClient();
            Guid menuId = await CreateLcAsync(c);
            (await c.PostFormAsync("/api/Menu/AddOption", ("Id", menuId), ("MealType", "TRUA"))).Fail("đã đủ 3 lựa chọn");
            (await c.PostFormAsync("/api/Menu/RemoveOption", ("Id", menuId), ("MealType", "TRUA"), ("OptionNo", 1))).Fail("Không bỏ được Menu chính");
            await Cell(c, menuId, "TRUA", 1, 1, 1, s.D["chinhA"]);
            await Cell(c, menuId, "TRUA", 1, 4, 1, s.D["rauA"]);
            await Cell(c, menuId, "TRUA", 1, 5, 1, s.D["canhA"]);
            await Cell(c, menuId, "TRUA", 1, 6, 1, s.D["com"]);
            await Cell(c, menuId, "TRUA", 2, 1, 1, s.D["chinhB"]);

            // AC 5: 100 suất menu chính + 20 suất menu phụ 1 → món chính A 100, món chính B 20, canh / rau / cơm 120.
            Guid orderId = Guid.NewGuid(), main = Guid.NewGuid(), sub = Guid.NewGuid(), shift = Guid.NewGuid();
            await s.F.SeedAsync(db =>
            {
                db.Order.Add(new Order { Id = orderId, CustomerId = Guid.NewGuid(), MealDate = Week, Status = "Confirmed", OrderNumber = "DH-NLC1", TotalQuantity = 120 });
                db.OrderLine.Add(new OrderLine { Id = main, OrderId = orderId, MealType = "TRUA", Quantity = 100, MenuId = menuId, MenuOptionNo = 1, ShiftId = shift });
                db.OrderLine.Add(new OrderLine { Id = sub, OrderId = orderId, MealType = "TRUA", Quantity = 20, MenuId = menuId, MenuOptionNo = 2, ShiftId = shift });
                return Task.CompletedTask;
            });
            var demand = await s.F.QueryAsync(db => ProductionRules.DishDemandsAsync(db, Week, ["Confirmed"], new BusinessRulesOptions()));
            decimal Portions(string key) => demand.Demands.Where(x => x.DishId == s.D[key] && x.OrderId == orderId).Sum(x => x.Quantity);
            Portions("chinhA").Should().Be(100);
            Portions("chinhB").Should().Be(20);
            Portions("canhA").Should().Be(120, "canh có ở menu chính và menu phụ (lấy theo)");
            Portions("rauA").Should().Be(120);
            Portions("com").Should().Be(120);

            (await c.PostFormAsync("/api/Menu/RemoveOption", ("Id", menuId), ("MealType", "TRUA"), ("OptionNo", 2))).Fail("20 suất");
            var removed = (await c.PostFormAsync("/api/Menu/RemoveOption", ("Id", menuId), ("MealType", "TRUA"), ("OptionNo", 2), ("Confirm", true))).Ok();
            Meal(removed, "TRUA").GetProperty("listOption").EnumerateArray().Select(o => o.GetProperty("optionNo").GetInt32()).Should().Equal(1, 3);
            var after = await s.F.QueryAsync(db => db.OrderLine.AsNoTracking().Where(l => l.OrderId == orderId && !l.IsDeleted).ToListAsync());
            after.Should().ContainSingle().Which.Quantity.Should().Be(120, "suất menu phụ 1 chuyển về menu chính, tổng không đổi");
            (await c.PostFormAsync("/api/Menu/AddOption", ("Id", menuId), ("MealType", "TRUA"))).Ok().Let(w => Meal(w, "TRUA").GetProperty("listOption").GetArrayLength()).Should().Be(3);
        }
    }

    internal static class NlcTestExt
    {
        public static T Let<TIn, T>(this TIn x, Func<TIn, T> f) => f(x);
    }
}
