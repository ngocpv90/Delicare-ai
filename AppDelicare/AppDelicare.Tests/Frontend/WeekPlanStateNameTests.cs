using System.Text.RegularExpressions;
using FluentAssertions;

namespace AppDelicare.Tests.Frontend
{
    /// <summary>Ô lọc Tình trạng của Kế hoạch tuần (anh báo 2026-12-29): mọi mã tình trạng máy chủ trả về phải có tên tiếng Việt, kể cả khi chưa có tuần nào ở tình trạng đó.</summary>
    public class WeekPlanStateNameTests
    {
        private static string? Read(params string[] parts)
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            {
                string p = Path.Combine(new[] { d.FullName }.Concat(parts).ToArray());
                if (File.Exists(p)) return File.ReadAllText(p);
            }
            return null;
        }

        [Fact]
        public void Every_week_plan_state_has_a_vietnamese_name_in_the_filter()
        {
            string? js = Read("app-delicare-client", "src", "assets", "delicare", "js", "modules", "week-plan.js");
            string? cs = Read("AppDelicare", "AppDelicare.Services", "Implement", "WeekPlanService.cs");
            if (js == null || cs == null) return; // bản build không kèm mã nguồn

            var server = Regex.Matches(cs, @"\bSet\(it,[^;]*?;", RegexOptions.Singleline)
                .SelectMany(m => Regex.Matches(m.Value, "\"((?:MENU|PLAN)_[A-Z]+|PORTION|RUN|PAST)\"").Select(x => x.Groups[1].Value)).Distinct().ToList();
            var order = Regex.Matches(Regex.Match(js, @"const STATE_ORDER = \[(.*?)\]", RegexOptions.Singleline).Groups[1].Value, "'([A-Z_]+)'").Select(m => m.Groups[1].Value).ToList();
            var names = Regex.Matches(Regex.Match(js, @"const STATE_NAME = \{(.*?)\}", RegexOptions.Singleline).Groups[1].Value, "([A-Z_]+): '([^']+)'").ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);

            server.Should().HaveCount(11);
            order.Should().BeEquivalentTo(server);
            names.Keys.Should().BeEquivalentTo(server);
            names.Values.Should().OnlyHaveUniqueItems().And.NotContain(v => Regex.IsMatch(v, "^[A-Z_]+$"));
        }
    }
}
