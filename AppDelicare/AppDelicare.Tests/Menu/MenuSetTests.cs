using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// MENU-SET-1 (D-207 a, b): Danh sách menu – mã MS- máy chủ cấp, chỉ món có công thức khóa, giá NL = Σ giá thành chuẩn × khẩu phần,
    /// trần = giá suất chuẩn × FC mục tiêu (chưa đặt giá chuẩn → không chặn), vượt trần không lưu được ở trạng thái Đang dùng, sao chép, ngừng / dùng lại,
    /// menu SET không lẫn vào Menu/GetAllData (thực đơn tuần cũ).
    /// </summary>
    public class MenuSetTests
    {
        private sealed record Seed(InMemoryApiFactory F, Guid Main, Guid Side, Guid NoRecipe, Guid Pricey);

        private static async Task<Seed> SeedAsync(decimal? lunchPrice = null)
        {
            var f = new InMemoryApiFactory();
            if (lunchPrice is { } p)
            {
                f.Settings["BusinessRules:Menu:StandardPriceTrua"] = p.ToString(System.Globalization.CultureInfo.InvariantCulture);
                f.Settings["BusinessRules:Menu:StandardPriceToi"] = p.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            f.Clock.FixedNow = new DateTime(2034, 9, 4, 8, 0, 0);
            string k = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            Guid cat = Guid.NewGuid(), main = Guid.NewGuid(), side = Guid.NewGuid(), noRecipe = Guid.NewGuid(), pricey = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.DishCategory.Add(new DishCategory { Id = cat, Code = "MS" + k, Name = "Món chính" });
                db.Dish.Add(new Dish { Id = main, Code = "MA" + k, Name = "Cá kho " + k, DishCategoryId = cat, StandardCost = 15000m, Status = "Active" });
                db.Dish.Add(new Dish { Id = side, Code = "MB" + k, Name = "Rau muống " + k, DishCategoryId = cat, StandardCost = 4000m, Status = "Active" });
                db.Dish.Add(new Dish { Id = noRecipe, Code = "MC" + k, Name = "Bánh xèo " + k, DishCategoryId = cat, StandardCost = 5000m, Status = "Active" });
                db.Dish.Add(new Dish { Id = pricey, Code = "MD" + k, Name = "Bò bít tết " + k, DishCategoryId = cat, StandardCost = 40000m, Status = "Active" });
                foreach (var d in new[] { main, side, pricey })
                {
                    db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = d, VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                }
                return Task.CompletedTask;
            });
            return new Seed(f, main, side, noRecipe, pricey);
        }

        private static object Body(string name, string meals, bool active, params Guid[] dishes)
            => new { name, mealTypes = meals, active, lines = dishes.Select(d => new { dishId = d }).ToArray() };

        private static async Task<LegacyResult> Insert(HttpClient c, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Menu/InsertSet", body));

        [Fact]
        public async Task Insert_gets_ms_code_cost_sum_and_lists_without_leaking_into_week_menus()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                var id = (await Insert(c, Body("Cá kho tộ", "TRUA,toi", true, s.Main, s.Side))).Ok().GetGuid();
                var list = (await c.GetResultAsync("/api/Menu/GetSetList?Status=ALL")).Ok();
                var row = list.GetProperty("listData").EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == id);
                row.GetProperty("code").GetString().Should().MatchRegex("^MS-\\d{5}$");
                row.GetProperty("cost").GetDecimal().Should().Be(19000m, "15.000 + 4.000");
                row.GetProperty("mealTypes").EnumerateArray().Select(x => x.GetString()).Should().Equal("TRUA", "TOI");
                row.GetProperty("status").GetString().Should().Be("Active");
                row.GetProperty("listFc").EnumerateArray().All(x => x.GetProperty("fcPct").ValueKind == System.Text.Json.JsonValueKind.Null)
                    .Should().BeTrue("chưa đặt giá suất chuẩn → chỉ hiện giá NL, không tính FC / trần");
                list.GetProperty("pairLunchDinner").GetInt32().Should().Be(1);

                var all = await c.GetResultAsync("/api/Menu/GetAllData");
                all.ListData.EnumerateArray().Any(m => m.GetProperty("id").GetGuid() == id).Should().BeFalse("menu SET không lẫn vào ô chọn thực đơn cũ");
            }
        }

        [Fact]
        public async Task Dish_without_locked_recipe_duplicate_and_missing_meal_are_blocked()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                (await Insert(c, Body("Bánh xèo", "TRUA", true, s.NoRecipe))).Fail("chưa có công thức khóa");
                (await Insert(c, Body("Trùng", "TRUA", true, s.Main, s.Main))).Fail("chọn 2 lần");
                (await Insert(c, Body("Không bữa", "", true, s.Main))).Fail("bữa gắn");
                (await Insert(c, Body("", "TRUA", true, s.Main))).Fail("tên menu");
            }
        }

        [Fact]
        public async Task Over_cap_only_warns_and_can_be_active()
        {
            // D-224 f: FC 65 % chỉ cảnh báo. Giá suất chuẩn Trưa / Tối 40.000 × 65 % = trần 26.000; bò bít tết 40.000 vượt nhưng vẫn bật được.
            var s = await SeedAsync(40000m);
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                var over = (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Menu/PreviewSet", Body("Bò bít tết", "TRUA", true, s.Pricey)))).Ok();
                over.GetProperty("listWarning").EnumerateArray().Select(x => x.GetString()).Should().Contain(x => x!.Contains("Vượt trần"));
                var id = (await Insert(c, Body("Bò bít tết", "TRUA", false, s.Pricey))).Ok().GetGuid();
                (await c.PostFormAsync("/api/Menu/SaveSetActive", ("id", id), ("active", true))).Ok();

                var ok = (await Insert(c, Body("Cá kho tộ", "TRUA,TOI", true, s.Main, s.Side))).Ok().GetGuid();
                var preview = (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Menu/PreviewSet", Body("x", "TRUA", true, s.Main, s.Side)))).Ok();
                var fc = preview.GetProperty("listFc").EnumerateArray().Single();
                fc.GetProperty("cap").GetDecimal().Should().Be(26000m);
                fc.GetProperty("fcPct").GetDecimal().Should().Be(47.5m, "19.000 / 40.000");
                fc.GetProperty("over").GetBoolean().Should().BeFalse();

                // Giá món tăng (đổi giá NCC / khóa công thức mới) → danh sách gắn Vượt trần ngay, hàm tính lại chuyển trạng thái.
                await s.F.SeedAsync(async db => { var d = await db.Dish.SingleAsync(x => x.Id == s.Main); d.StandardCost = 30000m; });
                var row = (await c.GetResultAsync("/api/Menu/GetSetList")).Ok().GetProperty("listData").EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == ok);
                row.GetProperty("status").GetString().Should().Be("OverCap");
            }
        }

        [Fact]
        public async Task Copy_creates_stopped_menu_with_same_dishes_and_stop_then_reactivate()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                var id = (await Insert(c, Body("Cá kho tộ", "TRUA", true, s.Main, s.Side))).Ok().GetGuid();
                var copy = (await c.PostFormAsync("/api/Menu/CopySet", ("id", id))).Ok().GetGuid();
                var d = (await c.GetResultAsync($"/api/Menu/GetSetDetail?id={copy}")).Ok().GetProperty("set");
                d.GetProperty("status").GetString().Should().Be("Inactive");
                d.GetProperty("name").GetString().Should().Contain("bản sao");
                d.GetProperty("listDish").GetArrayLength().Should().Be(2);

                (await c.PostFormAsync("/api/Menu/SaveSetActive", ("id", id), ("active", false))).Ok();
                (await c.GetResultAsync($"/api/Menu/GetSetDetail?id={id}")).Ok().GetProperty("set").GetProperty("status").GetString().Should().Be("Inactive");
                (await c.PostFormAsync("/api/Menu/SaveSetActive", ("id", id), ("active", true))).Ok();

                // Sửa: bỏ một món, đổi tên.
                (await LegacyResult.ReadAsync(await c.PutAsJsonAsync("/api/Menu/UpdateSet", new { id, name = "Cá kho tộ mới", mealTypes = "TRUA", active = true, lines = new[] { new { dishId = s.Main } } }))).Ok();
                var u = (await c.GetResultAsync($"/api/Menu/GetSetDetail?id={id}")).Ok().GetProperty("set");
                u.GetProperty("name").GetString().Should().Be("Cá kho tộ mới");
                u.GetProperty("cost").GetDecimal().Should().Be(15000m);
            }
        }
    }
}
