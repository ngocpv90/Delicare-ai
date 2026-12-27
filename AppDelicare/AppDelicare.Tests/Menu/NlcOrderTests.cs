using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using Microsoft.Extensions.DependencyInjection;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Menu.MktTestSeed;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// NLC-4 (D-229 g, h, i): đăng ký suất tuần nhiều lựa chọn – mặc định menu chính; hộp Đổi menu D-227 có lựa chọn của tuần đứng đầu (Menu phụ 1),
    /// chuyển suất sang đúng lựa chọn của tuần (không tạo menu riêng 6 – 9), Hoàn tác, một phần suất; Thêm menu ở trang điểm giao; "Lấy menu riêng tuần trước"
    /// không chép lựa chọn của tuần; màn Thực đơn tuần không đếm suất lựa chọn của tuần là "menu thêm theo khách"; tối đa 5 menu / bữa.
    /// </summary>
    public class NlcOrderTests
    {
        /// <summary>Thực đơn chung MKT chuyển thành tuần nhiều lựa chọn: Trưa menu chính (món A + cơm) + Menu phụ 1 T2 – T6 (món B, cơm chép từ menu chính).</summary>
        private static async Task<Seed> LcSeedAsync()
        {
            var s = await SeedAsync(points: 3);
            await s.F.SeedAsync(async db =>
            {
                var week = await db.Menu.FirstAsync(m => m.Id == s.Week);
                week.Note = "[Kiểu lập] LC";
                foreach (var l in await db.MenuLine.Where(l => l.MenuId == s.Week).ToListAsync())
                {
                    l.SortOrder = 200 + (l.DishId == s.Rice ? 6 : 1);
                    l.SourceMenuId = null;
                }
                for (int day = 1; day <= 5; day++)
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = s.Week, DishId = s.DishB, MealType = "TRUA", SequenceNo = 2, DayOfWeek = day, SortOrder = 201, PortionQty = 1 });
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = s.Week, DishId = s.Rice, MealType = "TRUA", SequenceNo = 2, DayOfWeek = day, SortOrder = 206, PortionQty = 1, Note = "[Theo menu chính]" });
                }
            });
            return s;
        }

        private static async Task<HttpClient> HundredAsync(Seed s)
        {
            var c = s.F.CreateAuthorizedClient();
            for (int p = 0; p < 2; p++)
            {
                var cells = Enumerable.Range(0, 5).Select(i => new { mealDate = Monday.AddDays(i), contractMealId = s.MealTrua, menuOptionNo = 1, quantity = 100m }).ToArray();
                (await PostJson(c, "/api/Order/SaveWeek", new { customerId = s.Customer, deliveryLocationId = s.Loc[p], weekStart = Monday, listCell = cells })).Ok();
            }
            return c;
        }

        private static object Body(Seed s, Guid set, int days, Guid[] locs, string mode = "ALL", object[]? parts = null, bool toDefault = false)
            => new
            {
                customerId = s.Customer, weekStart = Monday, mealType = "TRUA", mode, overwrite = false,
                listDay = Enumerable.Range(0, days).Select(i => new { mealDate = Monday.AddDays(i), setId = toDefault ? (Guid?)null : set, toDefault }).ToArray(),
                listPart = parts ?? [], listLocationId = locs,
            };

        private static Task<int> CustomerOptionLinesAsync(Seed s) => s.F.QueryAsync(db => db.MenuLine.CountAsync(l => l.MenuId == s.Week && !l.IsDeleted && l.SequenceNo >= 6));

        [Fact]
        public async Task Change_menu_lists_week_options_first_moves_portions_to_menu_phu_1_without_customer_menus_undo_and_part()
        {
            var s = await LcSeedAsync();
            using (s.F)
            {
                using var c = await HundredAsync(s);

                // D-229 h: lựa chọn của tuần đứng đầu danh sách; ngày không có menu phụ 1 (T7, CN) không cho chọn.
                var meta = (await PostJson(c, "/api/Order/PreviewChangeMenu", new { customerId = s.Customer, weekStart = Monday, mealType = "TRUA" })).Ok();
                meta.GetProperty("lcWeek").GetBoolean().Should().BeTrue();
                var first = meta.GetProperty("listSet").EnumerateArray().First();
                (first.GetProperty("name").GetString(), first.GetProperty("isWeekOption").GetBoolean(), first.GetProperty("optionNo").GetInt32()).Should().Be(("Menu phụ 1", true, 2));
                Guid key = first.GetProperty("setId").GetGuid();
                var days = meta.GetProperty("listDay").EnumerateArray().ToList();
                days[0].GetProperty("defaultSetName").GetString().Should().Be("Menu chính");
                days[0].GetProperty("listWeekOptionKey").EnumerateArray().Select(x => x.GetGuid()).Should().Equal(key);
                days[5].GetProperty("listWeekOptionKey").GetArrayLength().Should().Be(0);

                var pv = (await PostJson(c, "/api/Order/PreviewChangeMenu", Body(s, key, 7, [s.Loc[0]]))).Ok();
                pv.GetProperty("changeCount").GetInt32().Should().Be(5);
                pv.GetProperty("listDay").EnumerateArray().ElementAt(5).GetProperty("reason").GetString().Should().Be("Thực đơn tuần ngày này không có Menu phụ 1");
                pv.GetProperty("listDay").EnumerateArray().First().GetProperty("setDishText").GetString().Should().Contain("Bò sốt vang");

                var ap = (await PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, key, 5, [s.Loc[0]]))).Ok();
                ap.GetProperty("appliedCount").GetInt32().Should().Be(5);
                var mon = await LinesAsync(s, s.Loc[0]);
                (mon.Qty(1), mon.Qty(2)).Should().Be((0m, 100m), "toàn bộ suất sang Menu phụ 1 – đúng số lựa chọn của tuần");
                (await CustomerOptionLinesAsync(s)).Should().Be(0, "không tạo menu riêng 6 – 9 cho lựa chọn của tuần");
                (await s.F.QueryAsync(db => db.MenuLine.CountAsync(l => l.MenuId == s.Week && !l.IsDeleted && l.SequenceNo == 2))).Should().Be(10, "lựa chọn của tuần còn nguyên");
                (await LinesAsync(s, s.Loc[1])).Qty(1).Should().Be(100, "điểm khác giữ menu chính");

                // Danh sách: chữ cam dưới số = tên lựa chọn; lọc "Có đổi menu" dùng cùng số.
                var ov = (await c.GetResultAsync($"/api/Order/GetWeekOverview?WeekStart={Monday:yyyy-MM-dd}")).Ok();
                ov.GetProperty("lcWeek").GetBoolean().Should().BeTrue();
                var p0 = ov.GetProperty("listCustomer").EnumerateArray().Single(x => x.GetProperty("customerId").GetGuid() == s.Customer)
                    .GetProperty("listPoint").EnumerateArray().Single(p => p.GetProperty("deliveryLocationId").GetGuid() == s.Loc[0]);
                p0.GetProperty("extraSets").GetInt32().Should().Be(5);
                p0.GetProperty("listMealRow").EnumerateArray().First().GetProperty("listCell").EnumerateArray().First().GetProperty("listSet").EnumerateArray().Single()
                    .GetProperty("name").GetString().Should().Be("Menu phụ 1");

                // Hoàn tác: về menu chính đúng như trước.
                (await PostFormAsync(c, "/api/Order/UndoChangeMenu", ap.GetProperty("batchId").GetGuid())).Ok();
                (await LinesAsync(s, s.Loc[0])).Qty(1).Should().Be(100);

                // Một phần suất (30 / 100) cho điểm 2 T2 → menu chính 70.
                (await PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, key, 1, [s.Loc[1]], "PART", [new { deliveryLocationId = s.Loc[1], quantity = 30m }]))).Ok();
                var m1 = await LinesAsync(s, s.Loc[1]);
                (m1.Qty(1), m1.Qty(2)).Should().Be((70m, 30m));
                // Về menu chính.
                (await PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, key, 1, [s.Loc[1]], toDefault: true))).Ok();
                m1 = await LinesAsync(s, s.Loc[1]);
                (m1.Qty(1), m1.Qty(2)).Should().Be((100m, 0m));
                (await s.F.QueryAsync(db => db.MenuLine.CountAsync(l => l.MenuId == s.Week && !l.IsDeleted && l.SequenceNo == 2))).Should().Be(10, "0 suất không xóa lựa chọn của tuần (D-229 f)");
            }
        }

        private static async Task<LegacyResult> PostFormAsync(HttpClient c, string url, Guid batchId)
            => await LegacyResult.ReadAsync(await c.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string> { ["batchId"] = batchId.ToString() })));

        [Fact]
        public async Task Add_menu_lists_week_options_first_copy_previous_skips_week_options_menu_week_counts_only_customer_menus_and_max_five()
        {
            var s = await LcSeedAsync();
            using (s.F)
            {
                using var c = await HundredAsync(s);
                var opts = (await c.GetResultAsync($"/api/Order/GetWeekSetOptions?customerId={s.Customer}&deliveryLocationId={s.LocA}&mealDate={Monday:yyyy-MM-dd}&contractMealId={s.MealTrua}")).ListData.EnumerateArray().ToList();
                opts[0].GetProperty("name").GetString().Should().Be("Menu phụ 1");
                opts[0].GetProperty("isWeekOption").GetBoolean().Should().BeTrue();
                Guid key = opts[0].GetProperty("setId").GetGuid();

                // Trang điểm giao "+ Thêm menu": lựa chọn của tuần → chuyển 40 suất từ menu chính.
                (await AddSet(c, s, s.LocA, key, 40)).Ok();
                var mon = await LinesAsync(s, s.LocA);
                (mon.Qty(1), mon.Qty(2)).Should().Be((60m, 40m));
                (await AddSet(c, s, s.LocA, key, 10)).Ok();
                (await LinesAsync(s, s.LocA)).Qty(2).Should().Be(50, "chọn lại cộng thêm suất");
                // Menu riêng của khách (menu soạn sẵn C) → số lựa chọn 6 – 9.
                (await AddSet(c, s, s.LocA, s.SetC, 10)).Ok();
                mon = await LinesAsync(s, s.LocA);
                mon.Should().Contain(l => l.Quantity == 10 && l.MenuOptionNo >= 6);
                (await AddSet(c, s, s.LocA, key, 10, Monday.AddDays(5))).Fail("không có Menu phụ 1");

                var week = (await c.GetResultAsync($"/api/Order/GetWeek?customerId={s.Customer}&deliveryLocationId={s.LocA}&weekStart={Monday:yyyy-MM-dd}")).Ok();
                week.GetProperty("lcWeek").GetBoolean().Should().BeTrue();
                week.GetProperty("maxSetsPerMeal").GetInt32().Should().Be(5, "D-229 i");
                var rows = week.GetProperty("listRow").EnumerateArray().ToList();
                rows.Single(r => r.GetProperty("menuOptionNo").GetInt32() == 1).GetProperty("listCell")[0].GetProperty("setName").GetString().Should().Be("Menu chính");
                var r2 = rows.Single(r => r.GetProperty("menuOptionNo").GetInt32() == 2).GetProperty("listCell")[0];
                (r2.GetProperty("setName").GetString(), r2.GetProperty("isWeekOption").GetBoolean()).Should().Be(("Menu phụ 1", true));

                // Màn Thực đơn tuần: chỉ menu riêng 6 – 9 là "menu thêm theo khách".
                var mw = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Monday:yyyy-MM-dd}")).Ok();
                mw.GetProperty("listExtra").EnumerateArray().Should().ContainSingle().Which.GetProperty("quantity").GetDecimal().Should().Be(10);
                mw.GetProperty("extraCount").GetInt32().Should().Be(1);
                mw.GetProperty("listOverSets").GetArrayLength().Should().Be(0);

                // Tuần sau: "Lấy menu riêng tuần trước" chỉ có menu C, không có Menu phụ 1.
                var next = (await c.GetResultAsync($"/api/Order/GetCopyPreviousSets?customerId={s.Customer}&deliveryLocationId={s.LocA}&weekStart={Monday.AddDays(7):yyyy-MM-dd}")).Ok();
                next.GetProperty("listItem").EnumerateArray().Select(x => x.GetProperty("setId").GetGuid()).Should().Equal(s.SetC);
                var meta = (await PostJson(c, "/api/Order/PreviewChangeMenu", new { customerId = s.Customer, weekStart = Monday.AddDays(7), mealType = "TRUA" })).Ok();
                meta.GetProperty("listPrevious").EnumerateArray().Select(x => x.GetProperty("setId").GetGuid()).Should().OnlyContain(g => g == s.SetC);
            }
        }

        [Fact]
        public async Task Plan_snapshot_names_the_option_whose_dish_changed()
        {
            var s = await LcSeedAsync();
            using var scope = s.F.Services.CreateScope();
            var plan = scope.ServiceProvider.GetRequiredService<AppDelicare.Services.Interface.IWeekPlanService>();
            var before = Newtonsoft.Json.JsonConvert.DeserializeObject<WeekPlanService.PlanSnap>((await plan.BuildPlanStateAsync(s.Week))!);
            await s.F.SeedAsync(async db =>
            {
                var l = await db.MenuLine.FirstAsync(x => x.MenuId == s.Week && x.SequenceNo == 2 && x.DayOfWeek == 3 && x.DishId == s.DishB);
                l.DishId = s.DishC;
            });
            var after = Newtonsoft.Json.JsonConvert.DeserializeObject<WeekPlanService.PlanSnap>((await plan.BuildPlanStateAsync(s.Week))!);

            var diff = WeekPlanService.Diff(before, after);
            diff.Should().ContainSingle(x => x.Kind == "Thực đơn", "D-229 n: chỉ lựa chọn bị đổi món").Which.Where.Should().Be("Menu phụ 1, Trưa T4");
        }

        [Fact]
        public void Diff_on_lc_week_names_the_option_and_old_weeks_keep_the_old_label()
        {
            WeekPlanService.PlanSnap Snap(string dish, int? o) => new() { Menu = [new() { D = 3, M = "TRUA", O = o, Dishes = dish }] };
            WeekPlanService.Diff(Snap("Cá kho", 3), Snap("Gà rang", 3)).Single().Where.Should().Be("Menu phụ 2, Trưa T4");
            WeekPlanService.Diff(Snap("Cá kho", null), Snap("Gà rang", null)).Single().Where.Should().Be("Thứ Tư · Bữa trưa", "tuần cũ giữ nhãn cũ (D-229 o)");
            Newtonsoft.Json.JsonConvert.SerializeObject(Snap("Cá kho", null)).Should().NotContain("\"O\"", "tuần cũ: ảnh chụp không đổi");
        }

        [Fact]
        public async Task Lock_cooks_each_dish_for_the_portions_of_the_options_that_have_it()
        {
            var s = await LcSeedAsync();
            using (s.F)
            {
                await s.F.SeedAsync(async db =>
                {
                    foreach (var sh in await db.Shift.ToListAsync())
                    {
                        sh.StartTime ??= new TimeSpan(10, 30, 0);
                    }
                    Guid kg = Guid.NewGuid(), ing = Guid.NewGuid();
                    db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-NLC6", Name = "kg" });
                    db.Ingredient.Add(new Ingredient { Id = ing, Code = "NL-NLC6", Name = "NL NLC6", BaseUnitId = kg });
                    foreach (var dish in new[] { s.DishA, s.DishB, s.Rice })
                    {
                        db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dish, VersionNo = 1, Status = "Locked", IsActive = true, StandardOutputQty = 100, EffectiveFrom = Monday.AddDays(-30),
                            LockedAt = Monday.AddDays(-30), SnapshotJson = System.Text.Json.JsonSerializer.Serialize(new[] { new { IngredientId = ing, Quantity = 10m, UnitId = kg, SequenceNo = 1 } }) });
                    }
                });
                using var c = await HundredAsync(s);
                var meta = (await PostJson(c, "/api/Order/PreviewChangeMenu", new { customerId = s.Customer, weekStart = Monday, mealType = "TRUA" })).Ok();
                Guid key = meta.GetProperty("listSet").EnumerateArray().First().GetProperty("setId").GetGuid();
                var days = meta.GetProperty("listDay").EnumerateArray().ToList();
                days[0].GetProperty("listLocationWithQty").EnumerateArray().Select(x => x.GetGuid()).Should().Contain(s.Loc[0], "D-229 h: điền sẵn các ngày có suất");
                days[5].GetProperty("listLocationWithQty").GetArrayLength().Should().Be(0, "thứ Bảy không có suất → không điền sẵn");
                (await PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, key, 1, [s.Loc[0]], "PART", [new { deliveryLocationId = s.Loc[0], quantity = 20m }]))).Ok();

                (await PostJson(c, "/api/Order/ConfirmWeekPoints", new { weekStart = Monday, listDeliveryLocationId = new[] { s.Loc[0], s.Loc[1] }, channel = "PHONE", fillSuggestion = false })).Ok();
                s.F.Clock.FixedNow = Monday.AddDays(-1).AddHours(20).AddMinutes(5);
                var lk = (await c.PostFormAsync("/api/Order/LockByMealDate", ("MealDate", Monday))).Ok();
                lk.GetProperty("lockedCount").GetInt32().Should().Be(2);
                var auto = lk.GetProperty("autoPlan");
                auto.GetProperty("status").GetString().Should().Be("RELEASED", string.Join("; ", auto.GetProperty("listReason").EnumerateArray().Select(x => x.GetString())));

                var planned = await s.F.QueryAsync(db => db.ProductionOrder.AsNoTracking()
                    .Where(p => !p.IsDeleted && p.Status != "Cancelled" && db.ProductionPlan.Any(pl => pl.Id == p.ProductionPlanId && pl.ProductionDate == Monday && !pl.IsDeleted))
                    .GroupBy(p => p.DishId).Select(g => new { g.Key, Qty = g.Sum(p => p.PlannedQty) }).ToDictionaryAsync(x => x.Key, x => x.Qty));
                // Tính tay: 2 điểm × 100 = 200 suất; điểm 1 chuyển 20 sang Menu phụ 1 → menu chính 180 (món A), Menu phụ 1 20 (món B), cơm chép theo menu chính 200.
                (planned.GetValueOrDefault(s.DishA), planned.GetValueOrDefault(s.DishB), planned.GetValueOrDefault(s.Rice)).Should().Be((180m, 20m, 200m), "D-229 f, AC 5: nấu đúng số suất của các lựa chọn có món đó");
            }
        }
    }
}
