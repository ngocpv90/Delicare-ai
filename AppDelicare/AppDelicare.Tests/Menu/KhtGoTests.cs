using AppDelicare.Tests.Integration;
using ClosedXML.Excel;
using FluentAssertions;
using static AppDelicare.Tests.Menu.MktTestSeed;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// KHT-GO-2, 3 (D-228 v): máy chủ báo công tắc Kế hoạch tuần cho giao diện (ẩn hai mục cũ, chuyển địa chỉ cũ – tắt thì trở lại như cũ);
    /// xuất Excel danh sách Kế hoạch tuần có cột Đã phục vụ; KHT-GO-1: quyền Kế hoạch tuần cho các vai đang có quyền ở màn cũ (chỉ Xem, không xem tiền).
    /// </summary>
    public class KhtGoTests
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Current_user_carries_the_week_plan_switch(bool on)
        {
            var s = await SeedAsync(f => f.Settings["BusinessRules:WeekPlan:Enabled"] = on ? "true" : "false", points: 1);
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                (await c.GetResultAsync("/api/User/GetCurrent")).Ok().GetProperty("weekPlanOn").GetBoolean().Should().Be(on);
            }
        }

        [Fact]
        public async Task Week_plan_list_exports_to_excel_with_served_column()
        {
            var s = await SeedAsync(f => f.Settings["BusinessRules:WeekPlan:Enabled"] = "true", points: 1);
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                var res = await c.GetAsync($"/api/WeekPlan/ExportList?Year={Monday.Year}");
                res.IsSuccessStatusCode.Should().BeTrue();
                res.Content.Headers.ContentType!.MediaType.Should().Contain("spreadsheetml");
                using var wb = new XLWorkbook(new MemoryStream(await res.Content.ReadAsByteArrayAsync()));
                var head = wb.Worksheet(1).Row(1).CellsUsed().Select(x => x.GetString()).ToList();
                head.Should().ContainInOrder("Tuần", "Từ ngày", "Đến ngày", "Tình trạng", "Việc tiếp theo", "Suất", "Điểm giao", "Điểm đã chốt", "Đã phục vụ", "Chênh lệch");
            }
        }

        [Fact]
        public void Roles_with_an_old_screen_can_view_week_plan_without_money()
        {
            var m = Services.Implement.PermissionStandard.Matrix;
            foreach (var role in new[] { "OPS-PLAN", "OPS-SCM", "OPS-POS", "SAL-CON", "SAL-CS" })
            {
                m[role].TryGetValue("#/week-plan", out var flags).Should().BeTrue($"{role} có quyền ở màn cũ → có dòng Kế hoạch tuần");
                (flags![0], flags[2]).Should().Be(('1', '0'), $"{role}: Xem, không trình kế hoạch");
                m[role].ContainsKey("#/week-plan-money").Should().BeFalse("D-228 l: chỉ 4 vai xem tiền");
            }
        }
    }
}
