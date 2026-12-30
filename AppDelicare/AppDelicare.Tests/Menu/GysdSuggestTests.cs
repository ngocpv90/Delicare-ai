using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using static AppDelicare.Tests.Menu.NlcPlanTests;

namespace AppDelicare.Tests.Menu
{
    /// <summary>GYSD-1: gợi ý Sáng, Đêm xoay món theo các tuần trước; món kèm (giò lụa, chả mỡ…) không làm món chính (GAP-NLC-01).</summary>
    public class GysdSuggestTests
    {
        private const string LcNote = "[Kiểu lập] LC";

        private static Task AddMenuAsync(Seed s, DateTime monday, string status, params (string Meal, int Option, int Sort, int Day, Guid Dish)[] lines) => s.F.SeedAsync(db =>
        {
            Guid id = Guid.NewGuid();
            db.Menu.Add(new Model.Entity.Menu { Id = id, Code = "GY" + id.ToString("N")[..8], Name = "Thực đơn tuần", VersionNo = 1, Status = status, MenuType = "COMMON", Note = LcNote, EffectiveFrom = monday, EffectiveTo = monday.AddDays(6), CreatedDate = monday });
            foreach (var l in lines)
            {
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = id, DishId = l.Dish, MealType = l.Meal, DayOfWeek = l.Day, SequenceNo = l.Option, SortOrder = l.Sort, PortionQty = 1 });
            }
            return Task.CompletedTask;
        });

        /// <summary>Menu soạn sẵn bữa sáng: món đầu là món chính, còn lại là món kèm.</summary>
        private static Task AddSetAsync(Seed s, params Guid[] dishes) => s.F.SeedAsync(db =>
        {
            Guid id = Guid.NewGuid();
            db.Menu.Add(new Model.Entity.Menu { Id = id, Code = "MS" + id.ToString("N")[..8], Name = "Menu sáng", VersionNo = 1, Status = "Published", MenuType = MenuSetRules.Type, MealTypes = "SANG" });
            for (int i = 0; i < dishes.Length; i++)
            {
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = id, DishId = dishes[i], SortOrder = i + 1, PortionQty = 1 });
            }
            return Task.CompletedTask;
        });

        private static async Task<Guid> AddDishAsync(Seed s, string name, string group = "Món ăn sáng")
        {
            Guid id = Guid.NewGuid();
            await s.F.SeedAsync(async db =>
            {
                Guid cat = await db.DishCategory.Where(c => c.Name == group).Select(c => c.Id).FirstAsync();
                db.Dish.Add(new Dish { Id = id, Code = "GD" + id.ToString("N")[..8], Name = name, DishCategoryId = cat, StandardCost = 3000, Status = "Active" });
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = id, VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
            });
            return id;
        }

        private static async Task<List<MenuLine>> SuggestAsync(Seed s, HttpClient c, Guid menuId, string? meal = null)
        {
            (await (meal == null ? c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId)) : c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId), ("MealType", meal)))).Ok();
            return await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted).ToListAsync());
        }

        private static List<Guid> Mains(IEnumerable<MenuLine> lines, string meal, int sort)
            => [.. lines.Where(l => l.MealType == meal && l.SortOrder == sort).OrderBy(l => l.DayOfWeek).ThenBy(l => l.SequenceNo).Select(l => l.DishId)];

        [Theory]
        [InlineData("SANG", 1)]
        [InlineData("DEM", 301)]
        public async Task Dishes_unused_the_longest_come_first(string meal, int sort)
        {
            var s = await SeedAsync();
            Guid last1 = s.D["sang1"], last2 = s.D["sang2"], older = s.D["sang3"], replaced = s.D["sang4"];
            await AddMenuAsync(s, Week.AddDays(-7), "Published", (meal, 1, sort, 7, last1), (meal, 2, sort, 7, last2), (meal, 1, sort + 8, 7, s.D["sua"]));
            await AddMenuAsync(s, Week.AddDays(-7), "Expired", (meal, 1, sort, 6, replaced));   // bản bị thay của tuần đang chạy – không ai ăn
            await AddMenuAsync(s, Week.AddDays(-21), "Expired", (meal, 1, sort, 2, older), (meal, 1, sort + 8, 2, s.D["sua2"]));
            using var c = s.F.CreateAuthorizedClient();
            Guid menuId = await CreateLcAsync(c);
            if (meal == "DEM")
            {
                (await c.PostFormAsync("/api/Menu/AddOption", ("Id", menuId), ("MealType", meal))).Ok();   // 21 ô cho 17 món
            }
            var lines = await SuggestAsync(s, c, menuId, meal);

            var firstUse = Mains(lines, meal, sort).Distinct().ToList();
            firstUse.Should().Contain([last1, last2, older, replaced], "đủ chỗ cho mọi món của nhóm");
            firstUse.TakeLast(3).Should().Equal([older, last1, last2], "món ba tuần trước rồi mới tới món tuần trước, cũ hơn đứng trước");
            var drinks = lines.Where(l => l.MealType == meal && l.SortOrder == sort + 8 && l.Note == null).OrderBy(l => l.DayOfWeek).Select(l => l.DishId).ToList();
            drinks.Take(3).Should().Equal(s.D["sua3"], s.D["sua2"], s.D["sua"]);
        }

        [Fact]
        public async Task Next_week_differs_from_this_week_on_every_day_and_running_again_gives_the_same_result()
        {
            var s = await SeedAsync();
            using var c = s.F.CreateAuthorizedClient();
            var first = await SuggestAsync(s, c, await CreateLcAsync(c));
            Guid next = (await c.PostFormAsync("/api/Menu/CreateWeek", ("weekStart", Week.AddDays(7).ToString("yyyy-MM-dd")), ("Mode", "LC"))).Ok().GetProperty("menuId").GetGuid();
            var second = await SuggestAsync(s, c, next);
            foreach (var (meal, sort) in new[] { ("SANG", 1), ("DEM", 301) })
            {
                for (int day = 1; day <= 7; day++)
                {
                    var a = Mains(first.Where(l => l.DayOfWeek == day), meal, sort);
                    var b = Mains(second.Where(l => l.DayOfWeek == day), meal, sort);
                    b.Should().HaveCount(a.Count).And.OnlyHaveUniqueItems().And.NotBeEquivalentTo(a, $"{meal} thứ {day + 1} không lặp nguyên tuần trước");
                }
            }
            var again = await SuggestAsync(s, c, next);
            Mains(again, "SANG", 1).Should().Equal(Mains(second, "SANG", 1));
            Mains(again, "DEM", 301).Should().Equal(Mains(second, "DEM", 301));
        }

        [Fact]
        public async Task Side_dishes_are_never_suggested_as_the_main_dish()
        {
            var s = await SeedAsync();
            Guid gio = await AddDishAsync(s, "Giò lụa"), cha = await AddDishAsync(s, "Chả mỡ rim tiêu"), banh = await AddDishAsync(s, "Bánh mì giò lụa");
            Guid learned = await AddDishAsync(s, "Nem nướng"), both = await AddDishAsync(s, "Bánh bao"), once = await AddDishAsync(s, "Khoai luộc");
            await AddMenuAsync(s, Week.AddDays(-7), "Published", ("SANG", 1, 2, 3, once));
            await AddMenuAsync(s, Week.AddDays(-14), "Expired", ("SANG", 1, 2, 3, once));   // thực đơn tuần không phải bằng chứng: nút gợi ý tự điền món kèm
            await AddSetAsync(s, s.D["sang1"], learned);
            await AddSetAsync(s, s.D["sang2"], learned, both);
            await AddSetAsync(s, s.D["sang3"], both);
            await AddSetAsync(s, both, s.D["cha"]);
            Task<string> DishesAsync() => s.F.QueryAsync(async db => JsonSerializer.Serialize(await db.Dish.AsNoTracking().OrderBy(d => d.Id).ToListAsync()));
            string before = await DishesAsync();
            using var c = s.F.CreateAuthorizedClient();
            Guid menuId = await CreateLcAsync(c);
            (await c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId), ("MealType", "SANG"), ("OnlyEmpty", true))).Ok();   // chỉ điền ô trống: không điền món kèm
            Mains(await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted).ToListAsync()), "SANG", 1)
                .Should().Contain([banh, both, once], "tên có giò lụa ở giữa, món từng là món chính ở menu soạn sẵn, món chỉ làm món kèm ở thực đơn tuần");

            var lines = await SuggestAsync(s, c, menuId);
            Mains(lines, "SANG", 1).Should().HaveCount(21).And.NotContain([gio, cha, learned]);
            Mains(lines, "DEM", 301).Should().HaveCount(14).And.NotContain([gio, cha, learned]);
            lines.Where(l => l.MealType == "SANG" && l.SortOrder == 2).Select(l => l.DishId).Should().Contain(learned, "vẫn gợi ý được ở dòng món kèm");
            (await DishesAsync()).Should().Be(before, "không sửa danh mục món");

            // Hộp chọn món: món kèm xuống cuối dòng món chính, vẫn chọn tay được.
            var r = await c.GetResultAsync($"/api/Menu/SuggestDish?MenuId={menuId}&WeekStart={Week:yyyy-MM-dd}&MealType=SANG&OptionNo=1&Slot=1&Day=1&Limit=200");
            r.ListData.EnumerateArray().Select(x => x.GetProperty("dishId").GetGuid()).TakeLast(3).Should().BeEquivalentTo([gio, cha, learned]);
            CellOf(await Cell(c, menuId, "SANG", 1, 1, 1, gio), "SANG", 1, 1, 1).GetProperty("dishId").GetGuid().Should().Be(gio);
        }

        [Theory]
        [InlineData("Giò lụa", true)]
        [InlineData("  CHẢ  MỠ rim tiêu", true)]
        [InlineData("Trứng luộc (1 quả)", true)]
        [InlineData("Bánh mì giò lụa", false)]
        [InlineData("Chả mỡng", false)]
        [InlineData("Xôi xúc xích", false)]
        [InlineData(null, false)]
        public void Side_dish_name_must_start_the_dish_name(string? name, bool side)
        {
            MenuService.IsSideDishName(name, new BusinessRulesOptions().Menu.SideDishNames).Should().Be(side);
            MenuService.IsSideDishName(name?.Normalize(System.Text.NormalizationForm.FormD), new BusinessRulesOptions().Menu.SideDishNames).Should().Be(side);
        }

        [Fact]
        public void Side_dish_names_can_be_extended_by_configuration()
        {
            var o = new BusinessRulesOptions();
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Menu:SideDishNames:0"] = "Nem chua" }).Build().Bind(o);
            o.Menu.SideDishNames.Should().Equal("Giò lụa", "Chả mỡ", "Xúc xích", "Trứng luộc", "Nem chua");
        }
    }
}
