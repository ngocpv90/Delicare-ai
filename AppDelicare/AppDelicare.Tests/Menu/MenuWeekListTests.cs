using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// MENU-SET-6 (D-209): Thực đơn tuần = danh sách các tuần (Menu/GetWeeks – tab, năm, trạng thái, tìm món + ô khớp) → chi tiết.
    /// Tuần đã qua đọc cả thực đơn Hết hiệu lực (đủ 28 ô, chỉ xem, chặn sửa); Gợi ý cả tuần vẫn tránh menu tuần trước.
    /// </summary>
    public class MenuWeekListTests
    {
        private static readonly DateTime Week = MenuWeekSetTests.Week;

        private static async Task<Guid> PublishedWeekAsync(HttpClient c, DateTime monday)
        {
            Guid menuId = (await c.PostFormAsync("/api/Menu/CreateWeek", ("weekStart", monday.ToString("yyyy-MM-dd")))).Ok().GetProperty("menuId").GetGuid();
            (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Ok();
            (await c.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Ok();
            return menuId;
        }

        private static List<JsonElement> Rows(JsonElement list) => [.. list.GetProperty("listData").EnumerateArray()];

        [Fact]
        public async Task Past_week_reads_expired_menu_with_28_cells_read_only_and_list_finds_it_by_dish()
        {
            var s = await MenuWeekSetTests.SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                Guid menuId = await PublishedWeekAsync(c, Week);
                var before = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
                before.GetProperty("isPast").GetBoolean().Should().BeFalse();
                string dish = MenuWeekSetTests.Cells(before).First(x => x.GetProperty("mealType").GetString() == "TRUA" && x.GetProperty("day").GetInt32() == 3)
                    .GetProperty("listDish")[0].GetProperty("dishName").GetString()!;

                // Đang lập / đang áp dụng: tuần sau đã công bố → tab Đang áp dụng.
                var active = (await c.GetResultAsync("/api/Menu/GetWeeks?Tab=active")).Ok();
                Rows(active).Select(r => r.GetProperty("menuId").GetGuid()).Should().Contain(menuId);
                Rows(active).Single(r => r.GetProperty("menuId").GetGuid() == menuId).GetProperty("filledCells").GetInt32().Should().Be(28);

                // Tuần trôi qua, job cho Hết hiệu lực (như WeeklyJobs 00:30).
                s.F.Clock.FixedNow = Week.AddDays(15).AddHours(9);
                await s.F.SeedAsync(async db =>
                {
                    var m = await db.Menu.SingleAsync(x => x.Id == menuId);
                    m.Status = MenuStatus.Expired;
                });

                var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
                w.GetProperty("menuId").GetGuid().Should().Be(menuId, "tuần đã qua đọc cả thực đơn Hết hiệu lực");
                w.GetProperty("weekState").GetString().Should().Be("EXPIRED");
                w.GetProperty("isPast").GetBoolean().Should().BeTrue();
                w.GetProperty("editable").GetBoolean().Should().BeFalse();
                w.GetProperty("emptyCells").GetInt32().Should().Be(0);
                MenuWeekSetTests.Cells(w).Should().HaveCount(28).And.OnlyContain(x => x.GetProperty("listDish").GetArrayLength() > 0);

                var setCell = await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Menu/SetCell", new { menuId, mealType = "TRUA", day = 1, setId = (Guid?)null }));
                setCell.Fail("chỉ đọc");

                // Danh sách: tab Đã qua có tuần với trạng thái Đã qua; tìm theo tên món (không dấu) → đúng tuần + ô khớp đầu tiên.
                var past = (await c.GetResultAsync($"/api/Menu/GetWeeks?Tab=past&Year={Week.Year}")).Ok();
                var row = Rows(past).Single(r => r.GetProperty("menuId").GetGuid() == menuId);
                row.GetProperty("weekState").GetString().Should().Be("PAST");
                row.GetProperty("weekStateName").GetString().Should().Be("Đã qua");
                row.GetProperty("filledCells").GetInt32().Should().Be(28);
                row.GetProperty("approvedBy").GetString().Should().NotBeNullOrEmpty();
                past.GetProperty("countPast").GetInt32().Should().BeGreaterThanOrEqualTo(1);

                string q = dish.Replace("Món", "mon");
                var found = (await c.GetResultAsync($"/api/Menu/GetWeeks?SearchText={Uri.EscapeDataString(q)}")).Ok();
                var hit = Rows(found).Single();
                hit.GetProperty("menuId").GetGuid().Should().Be(menuId);
                hit.GetProperty("match").GetString().Should().EndWith(": " + dish).And.MatchRegex("^(T[2-7]|CN) (Sáng|Trưa|Tối|Đêm): ");
                (await c.GetResultAsync("/api/Menu/GetWeeks?SearchText=khong-co-mon-nay")).Ok().GetProperty("totalRecords").GetInt32().Should().Be(0);
            }
        }

        [Fact]
        public async Task Suggest_week_still_avoids_previous_week_menus_and_next_new_week_skips_existing()
        {
            var s = await MenuWeekSetTests.SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                // Tuần 1 khung trống, chỉ Trưa T2 = menu 0 rồi công bố (như tuần đang áp dụng).
                Guid w1 = (await c.PostFormAsync("/api/Menu/CreateWeek", ("weekStart", Week.ToString("yyyy-MM-dd")), ("blank", "true"))).Ok().GetProperty("menuId").GetGuid();
                (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Menu/SetCell", new { menuId = w1, mealType = "TRUA", day = 1, setId = s.Sets[0] }))).Ok();
                await s.F.SeedAsync(async db => { (await db.Menu.SingleAsync(x => x.Id == w1)).Status = MenuStatus.Published; });

                s.F.Clock.FixedNow = Week.AddHours(9); // tuần 1 = tuần này
                var list = (await c.GetResultAsync("/api/Menu/GetWeeks")).Ok();
                list.GetProperty("nextNewWeek").GetDateTime().Should().Be(Week.AddDays(7), "tuần sau chưa có thực đơn");
                Rows(list).Single(r => r.GetProperty("menuId").GetGuid() == w1).GetProperty("isCurrent").GetBoolean().Should().BeTrue();

                (await c.PostFormAsync("/api/Menu/CreateWeek", ("weekStart", Week.AddDays(7).ToString("yyyy-MM-dd")))).Ok();
                var w2 = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week.AddDays(7):yyyy-MM-dd}")).Ok();
                MenuWeekSetTests.SetOf(w2, "TRUA", 1).Should().NotBe(s.Sets[0], "Gợi ý cả tuần tránh menu đã dùng tuần trước");
                MenuWeekSetTests.Cells(w2).Where(x => x.GetProperty("setId").ValueKind == JsonValueKind.String && x.GetProperty("setId").GetGuid() == s.Sets[0])
                    .Should().OnlyContain(x => x.GetProperty("usedRecently").GetBoolean(), "nếu buộc phải dùng lại thì gắn nhãn dùng tuần trước");
                (await c.GetResultAsync("/api/Menu/GetWeeks")).Ok().GetProperty("nextNewWeek").GetDateTime().Should().Be(Week.AddDays(14));
                (await c.GetResultAsync("/api/Menu/GetWeeks?Tab=making")).Ok().GetProperty("countMaking").GetInt32().Should().Be(1);

                // Mặc định (anh 21/12): ngày tạo sớm nhất lên trước → tuần lập trước đứng trên tuần lập sau.
                var all = (await c.GetResultAsync("/api/Menu/GetWeeks")).Ok().GetProperty("listData").EnumerateArray().ToList();
                all.Select(r => r.GetProperty("weekStart").GetDateTime()).Should().ContainInOrder(Week, Week.AddDays(7));
                all.Select(r => r.GetProperty("createdDate").GetDateTime()).Should().BeInAscendingOrder();
                all.Should().OnlyContain(r => r.GetProperty("updatedDate").GetDateTime() >= r.GetProperty("createdDate").GetDateTime());
            }
        }
    }
}
