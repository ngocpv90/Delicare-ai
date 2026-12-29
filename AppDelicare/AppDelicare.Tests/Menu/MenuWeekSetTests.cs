using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// MENU-SET-2 (D-207 c, d): thực đơn tuần = 7 ngày × 4 bữa chọn menu. Tạo tuần = khung + Gợi ý cả tuần (đúng bữa, không trùng trong ngày, không trùng trong tuần
    /// – thiếu menu thì báo buộc lặp); chọn ô chép món của menu vào lựa chọn 1 + SourceMenuId (chặn sai bữa / trùng bữa khác cùng ngày); Gửi duyệt khóa sửa → Rút lại /
    /// Trả lại (lý do bắt buộc) → Duyệt &amp; công bố một lần bấm; Excel tuần theo mã menu.
    /// </summary>
    public class MenuWeekSetTests
    {
        internal static readonly DateTime Week = new(2034, 10, 9);   // thứ Hai

        internal sealed record Seed(InMemoryApiFactory F, List<Guid> Sets, Guid LunchOnly, Guid UnlockedDish);

        /// <summary>8 menu gắn cả 4 bữa (mỗi menu 2 món khác nhau, có công thức khóa) + 1 menu chỉ Trưa.</summary>
        internal static async Task<Seed> SeedAsync()
        {
            var f = new InMemoryApiFactory();
            // KHT-FINAL (D-231): test viết theo luồng khi công tắc TẮT (quay lui khẩn cấp) – đặt rõ, không dựa mặc định (nay là bật).
            f.Settings["BusinessRules:WeekPlan:Enabled"] = "false";
            f.Clock.FixedNow = Week.AddDays(-7).AddHours(9);
            string k = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            Guid main = Guid.NewGuid(), side = Guid.NewGuid(), unlocked = Guid.NewGuid();
            var dishes = Enumerable.Range(0, 18).Select(_ => Guid.NewGuid()).ToList();
            await f.SeedAsync(db =>
            {
                db.DishCategory.Add(new DishCategory { Id = main, Code = "WM" + k, Name = "Món chính" });
                db.DishCategory.Add(new DishCategory { Id = side, Code = "WS" + k, Name = "Rau" });
                for (int i = 0; i < dishes.Count; i++)
                {
                    db.Dish.Add(new Dish { Id = dishes[i], Code = $"W{i:00}{k}", Name = $"Món {i} {k}", DishCategoryId = i % 2 == 0 ? main : side, StandardCost = 5000m + i * 100, Status = "Active" });
                    db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dishes[i], VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                }
                db.Dish.Add(new Dish { Id = unlocked, Code = "WX" + k, Name = "Món chưa khóa " + k, DishCategoryId = main, StandardCost = 5000m, Status = "Active" });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            var sets = new List<Guid>();
            for (int i = 0; i < 8; i++)
            {
                sets.Add((await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Menu/InsertSet",
                    new { name = $"Menu {i} {k}", mealTypes = "SANG,TRUA,TOI,DEM", active = true, lines = new[] { new { dishId = dishes[2 * i] }, new { dishId = dishes[2 * i + 1] } } }))).Ok().GetGuid());
            }
            Guid lunch = (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Menu/InsertSet",
                new { name = "Chỉ trưa " + k, mealTypes = "TRUA", active = true, lines = new[] { new { dishId = dishes[16] }, new { dishId = dishes[17] } } }))).Ok().GetGuid();
            return new Seed(f, sets, lunch, unlocked);
        }

        internal static List<JsonElement> Cells(JsonElement w) => [.. w.GetProperty("listSetCell").EnumerateArray()];

        internal static Guid? SetOf(JsonElement w, string meal, int day)
            => Cells(w).Single(x => x.GetProperty("mealType").GetString() == meal && x.GetProperty("day").GetInt32() == day).GetProperty("setId") is { ValueKind: JsonValueKind.String } v ? v.GetGuid() : null;

        [Fact]
        public async Task Create_week_suggests_28_cells_without_same_day_repeats_and_reports_forced_repeats()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                var draft = (await c.PostFormAsync("/api/Menu/CreateWeek", ("weekStart", Week.ToString("yyyy-MM-dd")))).Ok();
                draft.GetProperty("created").GetBoolean().Should().BeTrue();
                draft.GetProperty("message").GetString().Should().Contain("gợi ý 28/28 ô").And.Contain("buộc lặp 19 ô",
                    "Trưa + Tối có 9 menu → 5 ô lặp; Sáng + Đêm không còn menu chưa dùng trong tuần → 14 ô lặp");
                var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
                var cells = Cells(w);
                cells.Should().HaveCount(28);
                w.GetProperty("emptyCells").GetInt32().Should().Be(0);
                w.GetProperty("weekState").GetString().Should().Be("DRAFT");
                w.GetProperty("canSubmit").GetBoolean().Should().BeTrue();
                foreach (var day in cells.GroupBy(x => x.GetProperty("day").GetInt32()))
                {
                    day.Select(x => x.GetProperty("setId").GetGuid()).Should().OnlyHaveUniqueItems("không trùng menu giữa các bữa trong ngày");
                }
                cells.Where(x => x.GetProperty("mealType").GetString() is "SANG" or "DEM").Select(x => x.GetProperty("setId").GetGuid()).Should().NotContain(s.LunchOnly, "đúng bữa");
                w.GetProperty("repeatCells").GetInt32().Should().Be(19);
                cells.First().GetProperty("listDish").GetArrayLength().Should().Be(2);
                w.GetProperty("listHistory").EnumerateArray().First().GetProperty("action").GetString().Should().Be("Gợi ý cả tuần");
                Guid menuId = w.GetProperty("menuId").GetGuid();
                var lines = await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted).ToListAsync());
                lines.Should().HaveCount(56).And.OnlyContain(l => l.SourceMenuId != null && l.SequenceNo == 1);
            }
        }

        [Fact]
        public async Task Set_cell_checks_meal_and_same_day_then_submit_locks_recall_return_and_approve_publish()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                Guid menuId = (await c.PostFormAsync("/api/Menu/CreateWeek", ("weekStart", Week.ToString("yyyy-MM-dd")))).Ok().GetProperty("menuId").GetGuid();
                var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
                Guid sang1 = SetOf(w, "SANG", 1)!.Value;

                async Task<LegacyResult> SetCell(string meal, int day, Guid? set)
                    => await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Menu/SetCell", new { menuId, mealType = meal, day, setId = set }));
                (await SetCell("SANG", 2, s.LunchOnly)).Fail("không gắn bữa Sáng");
                (await SetCell("TRUA", 1, sang1)).Fail("bữa khác trong ngày");
                var cleared = (await SetCell("TRUA", 1, null)).Ok();
                cleared.GetProperty("emptyCells").GetInt32().Should().Be(1);
                cleared.GetProperty("canSubmit").GetBoolean().Should().BeTrue("D-224 g: ô trống chỉ cảnh báo");
                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId))).Fail("đã xem");

                var opts = (await c.GetResultAsync($"/api/Menu/GetCellSets?MenuId={menuId}&MealType=TRUA&Day=1")).ListData.EnumerateArray().ToList();
                opts.Single(o => o.GetProperty("setId").GetGuid() == sang1).GetProperty("usedSameDay").GetBoolean().Should().BeTrue();
                opts.Select(o => o.GetProperty("setId").GetGuid()).Should().Contain(s.LunchOnly);
                var set = (await SetCell("TRUA", 1, s.LunchOnly)).Ok();
                SetOf(set, "TRUA", 1).Should().Be(s.LunchOnly);
                set.GetProperty("emptyCells").GetInt32().Should().Be(0);

                // Gửi duyệt → khóa sửa; gửi lại bị chặn; Rút lại → sửa được.
                var sub = await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Note", "Tuần lễ"), ("Seen", true));
                sub.Ok().GetProperty("weekState").GetString().Should().Be("SUBMITTED");
                (await SetCell("TRUA", 1, null)).Fail("Rút lại để sửa");
                (await c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId))).Fail("Rút lại để sửa");
                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId))).Fail("đã gửi duyệt");
                (await c.PostFormAsync("/api/Menu/RecallWeek", ("Id", menuId))).Ok().GetProperty("weekState").GetString().Should().Be("DRAFT");
                (await c.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId))).Fail("Nháp");

                // Gửi lại → COO trả lại (lý do bắt buộc) → người lập sửa, gửi lại → Duyệt & công bố.
                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Ok();
                (await c.PostFormAsync("/api/Menu/ReturnWeek", ("Id", menuId))).Fail("lý do");
                var ret = (await c.PostFormAsync("/api/Menu/ReturnWeek", ("Id", menuId), ("Note", "Trùng món gà"))).Ok();
                ret.GetProperty("weekState").GetString().Should().Be("RETURNED");
                ret.GetProperty("returnReason").GetString().Should().Be("Trùng món gà");
                ret.GetProperty("canSubmit").GetBoolean().Should().BeTrue("bị trả lại → sửa / gửi lại được");
                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Ok().GetProperty("canApprove").GetBoolean().Should().BeTrue();
                (await c.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Ok();
                var pub = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
                pub.GetProperty("status").GetString().Should().Be("Published");
                pub.GetProperty("weekState").GetString().Should().Be("PUBLISHED");
                pub.GetProperty("listHistory").EnumerateArray().Select(h => h.GetProperty("action").GetString())
                    .Should().ContainInOrder("Duyệt & công bố", "Gửi duyệt", "Trả lại", "Gửi duyệt", "Rút lại để sửa", "Gửi duyệt", "Gợi ý cả tuần");
                (await SetCell("TRUA", 1, null)).Fail("không còn ở Nháp");
            }
        }

        [Fact]
        public async Task Excel_week_by_menu_code_previews_errors_writes_valid_cells_and_rejects_old_template()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                Guid menuId = (await c.PostFormAsync("/api/Menu/CreateWeek", ("weekStart", Week.ToString("yyyy-MM-dd")), ("blank", true))).Ok().GetProperty("menuId").GetGuid();
                var bytes = await c.GetByteArrayAsync($"/api/Menu/GetWeekTemplate?WeekStart={Week:yyyy-MM-dd}");
                string code0 = await s.F.QueryAsync(db => db.Menu.Where(m => m.Id == s.Sets[0]).Select(m => m.Code!).FirstAsync());
                string lunchCode = await s.F.QueryAsync(db => db.Menu.Where(m => m.Id == s.LunchOnly).Select(m => m.Code!).FirstAsync());
                using var input = new MemoryStream(bytes);
                using var wb = new ClosedXML.Excel.XLWorkbook(input);
                wb.Worksheet("2. Menu món ăn").Column(1).CellsUsed().Select(x => x.GetString()).Should().Contain(code0);
                var ws = wb.Worksheet("1. Menu");
                ws.Cell(2, 2).GetString().Should().Be("SANG");
                ws.Cell(3, 3).Value = code0 + " · tên cũ không cần đúng";   // Trưa T2
                ws.Cell(2, 3).Value = lunchCode;                              // Sáng T2 – menu chỉ Trưa → lỗi
                ws.Cell(4, 4).Value = "MS-99999";                             // Tối T3 – không có
                using var output = new MemoryStream();
                wb.SaveAs(output);
                async Task<LegacyResult> Send(byte[] file, bool apply)
                {
                    using var form = new MultipartFormDataContent { { new StringContent(menuId.ToString()), "menuId" }, { new StringContent(apply ? "true" : "false"), "apply" }, { new ByteArrayContent(file), "file", "menu.xlsx" } };
                    return await LegacyResult.ReadAsync(await c.PostAsync("/api/Menu/ImportWeek", form));
                }
                var pre = (await Send(output.ToArray(), false)).Ok();
                pre.GetProperty("matched").GetInt32().Should().Be(1);
                pre.GetProperty("unmatched").GetInt32().Should().Be(2);
                (await Send(output.ToArray(), true)).Ok().GetProperty("written").GetInt32().Should().Be(1);
                var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
                SetOf(w, "TRUA", 1).Should().Be(s.Sets[0]);
                SetOf(w, "SANG", 1).Should().BeNull();

                using var old = new ClosedXML.Excel.XLWorkbook();
                var ows = old.AddWorksheet("1. Menu");
                ows.Cell(1, 1).Value = "Buổi"; ows.Cell(1, 2).Value = "Lựa chọn";
                using var oldOut = new MemoryStream();
                old.SaveAs(oldOut);
                (await Send(oldOut.ToArray(), false)).Fail("mẫu cũ");
            }
        }
    }
}
