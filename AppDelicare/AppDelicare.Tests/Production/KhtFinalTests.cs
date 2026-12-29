using System.Text.RegularExpressions;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Production
{
    /// <summary>KHT-FINAL: Kế hoạch tuần + định lượng 1 suất là tính năng chính thức (bật mặc định, không tham số .env); job luôn chạy; nhắc món chưa khai hao nấu / nở.</summary>
    public class KhtFinalTests
    {
        private static string Read(string path)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "docker-compose.yml")))
            {
                dir = dir.Parent;
            }
            return File.ReadAllText(Path.Combine(dir!.FullName, path)).Replace("\r\n", "\n");
        }

        [Fact]
        public void Week_plan_and_dish_portion_are_on_by_default()
        {
            new WeekPlanOptions().Enabled.Should().BeTrue();
            new DishPortionOptions().Enabled.Should().BeTrue();
            string json = Read("AppDelicare/AppDelicare.WebApi/appsettings.json");
            json.Should().Contain("\"WeekPlan\": { \"Enabled\": true").And.Contain("\"DishPortion\": { \"Enabled\": true");
        }

        [Theory]
        [InlineData("docker-compose.yml")]
        [InlineData("deploy/docker/docker-compose.staging.yml")]
        [InlineData("deploy/docker/docker-compose.production.yml")]
        [InlineData(".env.example")]
        [InlineData("deploy/docker/staging.env.example")]
        [InlineData("deploy/docker/production.env.example")]
        public void Deploy_files_do_not_override_the_two_features(string file)
            => Regex.IsMatch(Read(file), "WeekPlan__Enabled|DishPortion__Enabled|WEEKPLAN_ENABLED|DISHPORTION_ENABLED").Should().BeFalse("ghi mặc định ở đây sẽ tắt tính năng chính thức");

        [Fact]
        public void Job_always_starts_with_compose_up_and_deploy_script_checks_it()
        {
            string compose = Read("docker-compose.yml");
            var job = Regex.Match(compose, @"\n  job:\n(?<b>(?:    .*\n|\n)+)");
            job.Success.Should().BeTrue();
            job.Groups["b"].Value.Should().NotContain("profiles:").And.Contain("container_name: delicare-job").And.Contain("restart: unless-stopped");
            string deploy = Read("deploy/ci/deploy-server.sh");
            deploy.Should().Contain("docker compose ps -q --status running job").And.Contain("\"healthy\" ] || job_fail");
        }

        [Theory]
        [InlineData("Thịt lợn mông", "Thịt lợn", 0, null, "COOK")]
        [InlineData("Cá basa", "Thủy hải sản", null, null, "COOK")]
        [InlineData("Cá basa", null, 0, null, "COOK")]
        [InlineData("Thịt lợn mông", "Thịt lợn", 25, null, null)]
        [InlineData("Gạo tẻ", "Gạo", 0, null, "SWELL")]
        [InlineData("Gạo tẻ", null, 0, 230, null)]
        [InlineData("Miến dong", null, 0, null, "SWELL")]
        [InlineData("Bún tươi", "Bún, phở, mì", 0, null, null)]
        [InlineData("Cá khô", "Thủy hải sản", 0, null, "SWELL")]
        [InlineData("Hành khô", "Rau củ quả", 0, null, null)]
        [InlineData("Cà chua", null, 0, null, null)]
        [InlineData("Nước mắm cá", "Gia vị & đồ khô", 0, null, null)]
        [InlineData("Rau cải", "Rau củ quả", 0, null, null)]
        public void Cook_gap_rule(string name, string? category, int? cook, int? swell, string? expected)
            => DishPortionRules.CookGap(name, category, false, cook, swell).Should().Be(expected);

        [Fact]
        public void Counted_ingredient_has_no_cook_gap() => DishPortionRules.CookGap("Gà góc tư", "Thịt gia cầm", true, 0, null).Should().BeNull();

        [Fact]
        public async Task Missing_cook_loss_is_listed_and_warned_but_saving_is_not_blocked()
        {
            var w = await DishPortionDlmTests.SeedAsync();
            using var c = w.F.CreateAuthorizedClient();
            (await c.GetResultAsync("/api/Recipe/GetCookGaps")).ListData.GetArrayLength().Should().Be(0, "cá đã khai hao nấu 25 %");
            await w.F.SeedAsync(async db => (await db.RecipeLine.SingleAsync(l => l.IngredientId == w.Fish)).ExpectedWasteRate = 0);

            var row = (await c.GetResultAsync("/api/Recipe/GetCookGaps")).ListData.EnumerateArray().Single();
            row.GetProperty("dishId").GetGuid().Should().Be(w.Dish);
            row.GetProperty("listCook").EnumerateArray().Select(x => x.GetString()).Should().Equal("Cá basa");
            var p = (await c.GetResultAsync($"/api/Recipe/GetPortion?dishId={w.Dish}")).Ok();
            var fish = p.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientId").GetGuid() == w.Fish);
            fish.GetProperty("cookGap").GetString().Should().Be("COOK");
            fish.GetProperty("cookWastePercent").GetDecimal().Should().Be(0, "không tự điền số");
            (await c.PostJsonAsync("/api/Recipe/SavePortion", new { dishId = w.Dish, size = 320 })).Ok();
        }

        [Fact]
        public async Task Cook_gap_list_is_empty_when_rolled_back()
        {
            var w = await DishPortionDlmTests.SeedAsync(enabled: false);
            await w.F.SeedAsync(async db => (await db.RecipeLine.SingleAsync(l => l.IngredientId == w.Fish)).ExpectedWasteRate = 0);
            using var c = w.F.CreateAuthorizedClient();
            (await c.GetResultAsync("/api/Recipe/GetCookGaps")).ListData.GetArrayLength().Should().Be(0);
        }
    }
}
