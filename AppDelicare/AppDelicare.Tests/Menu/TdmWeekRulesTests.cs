using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// TDM-2 (D-224 a–i): luật máy chủ của lập thực đơn tuần – tuần bất kỳ (cả tuần 53), chặn tuần / ngày đã qua, một kiểu lập mỗi tuần,
    /// giới hạn dòng theo nhóm món, dòng thêm luôn lựa chọn 1, Không phục vụ, cảnh báo + "đã xem", thiếu công thức khóa chặn và nêu tên món,
    /// người lập không tự duyệt, CEO duyệt thay từ 15:00 thứ Sáu tuần trước, bấm tạo hai lần chỉ ra một thực đơn.
    /// </summary>
    public class TdmWeekRulesTests
    {
        private static readonly DateTime Week = new(2034, 10, 9);   // thứ Hai

        internal sealed record Seed(InMemoryApiFactory F, Dictionary<string, Guid> Cat, Dictionary<string, List<Guid>> Dishes, Guid NoRecipe, string NoRecipeName);

        internal static readonly string[] CatNames = ["Món ăn sáng", "Món chính", "Món phụ", "Món rau", "Món canh", "Món cơm", "Món tráng miệng", "Món ăn đêm"];

        /// <summary>8 nhóm món theo tên trên DB thật, mỗi nhóm 10 món có công thức khóa + 1 món chính chưa khóa công thức.</summary>
        internal static async Task<Seed> SeedAsync(DateTime? now = null)
        {
            var f = new InMemoryApiFactory();
            // KHT-FINAL (D-231): test viết theo luồng khi công tắc TẮT (quay lui khẩn cấp) – đặt rõ, không dựa mặc định (nay là bật).
            f.Settings["BusinessRules:WeekPlan:Enabled"] = "false";
            f.Clock.FixedNow = now ?? Week.AddDays(-7).AddHours(9);
            string k = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            var cat = CatNames.ToDictionary(n => n, _ => Guid.NewGuid());
            var dishes = CatNames.ToDictionary(n => n, _ => Enumerable.Range(0, 10).Select(_ => Guid.NewGuid()).ToList());
            Guid noRecipe = Guid.NewGuid();
            string noRecipeName = "Bò chưa khóa " + k;
            await f.SeedAsync(db =>
            {
                int n = 0;
                foreach (var name in CatNames)
                {
                    db.DishCategory.Add(new DishCategory { Id = cat[name], Code = $"TC{n}{k}", Name = name });
                    for (int i = 0; i < dishes[name].Count; i++)
                    {
                        db.Dish.Add(new Dish { Id = dishes[name][i], Code = $"T{n}{i}{k}", Name = $"{name} {i} {k}", DishCategoryId = cat[name], StandardCost = 3000m, Status = "Active" });
                        db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dishes[name][i], VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                    }
                    n++;
                }
                db.Dish.Add(new Dish { Id = noRecipe, Code = "TX" + k, Name = noRecipeName, DishCategoryId = cat["Món chính"], StandardCost = 3000m, Status = "Active" });
                return Task.CompletedTask;
            });
            return new Seed(f, cat, dishes, noRecipe, noRecipeName);
        }

        private static async Task<Guid> CreateDishWeekAsync(HttpClient c, DateTime monday)
            => (await c.PostFormAsync("/api/Menu/CreateWeek", ("WeekStart", monday.ToString("yyyy-MM-dd")), ("Mode", "DISH"))).Ok().GetProperty("menuId").GetGuid();

        private static async Task<LegacyResult> SaveCell(HttpClient c, Guid menuId, string meal, Guid cat, int day, Guid? dish, int slot = 0, int option = 1)
            => await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Menu/SaveCell", new { menuId, mealType = meal, optionNo = option, categoryId = cat, day, slot, dishId = dish }));

        private static Task<JsonElement> WeekAsync(HttpClient c, DateTime monday) => c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={monday:yyyy-MM-dd}").ContinueWith(t => t.Result.Ok());

        [Fact]
        public async Task Any_future_week_including_week_53_and_past_week_rejected()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                (await c.PostFormAsync("/api/Menu/CreateWeek", ("WeekStart", Week.AddDays(-14).ToString("yyyy-MM-dd")), ("Mode", "BLANK"))).Fail("đã qua");
                // Tuần đang chạy vẫn lập được (ngày đã qua khóa riêng).
                (await c.PostFormAsync("/api/Menu/CreateWeek", ("WeekStart", Week.AddDays(-7).ToString("yyyy-MM-dd")), ("Mode", "BLANK"))).Ok().GetProperty("created").GetBoolean().Should().BeTrue();
                // Tuần 53 (ISO) của năm 2037: thứ Hai 28/12/2037 → chủ nhật 03/01/2038.
                var w53 = new DateTime(2037, 12, 28);
                System.Globalization.ISOWeek.GetWeekOfYear(w53).Should().Be(53);
                (await c.PostFormAsync("/api/Menu/CreateWeek", ("WeekStart", w53.ToString("yyyy-MM-dd")), ("Mode", "DISH"))).Ok().GetProperty("created").GetBoolean().Should().BeTrue();
                var w = await WeekAsync(c, w53);
                w.GetProperty("buildMode").GetString().Should().Be("MON");
                var menu = await s.F.QueryAsync(db => db.Menu.AsNoTracking().SingleAsync(m => m.EffectiveFrom == w53 && !m.IsDeleted));
                menu.EffectiveTo.Should().Be(new DateTime(2038, 1, 3));
            }
        }

        [Fact]
        public async Task Dish_mode_row_limits_extra_rows_option_one_and_extra_empty_not_flagged()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                Guid menuId = await CreateDishWeekAsync(c, Week);
                var w = await WeekAsync(c, Week);
                var trua = w.GetProperty("listMeal").EnumerateArray().Single(m => m.GetProperty("mealType").GetString() == "TRUA");
                var rows = trua.GetProperty("listOption").EnumerateArray().Single().GetProperty("listRow").EnumerateArray().ToList();
                rows.Select(r => r.GetProperty("categoryName").GetString()).Should().Equal("Món chính", "Món phụ", "Món rau", "Món canh", "Món cơm", "Món tráng miệng");
                rows.Single(r => r.GetProperty("categoryName").GetString() == "Món chính").GetProperty("max").GetInt32().Should().Be(3);
                rows.Single(r => r.GetProperty("categoryName").GetString() == "Món canh").GetProperty("canAdd").GetBoolean().Should().BeFalse("canh / cơm / tráng miệng không có +");
                var sang = w.GetProperty("listMeal").EnumerateArray().Single(m => m.GetProperty("mealType").GetString() == "SANG");
                sang.GetProperty("listOption")[0].GetProperty("listRow").EnumerateArray().Count().Should().Be(3, "Sáng mặc định 3 dòng");
                var dem = w.GetProperty("listMeal").EnumerateArray().Single(m => m.GetProperty("mealType").GetString() == "DEM");
                dem.GetProperty("listOption")[0].GetProperty("listRow").EnumerateArray().Count().Should().Be(2, "Đêm mặc định 2 dòng");

                // Gợi ý: điền đủ dòng mặc định của 28 bữa.
                (await c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId))).Ok();
                w = await WeekAsync(c, Week);
                w.GetProperty("emptyCells").GetInt32().Should().Be(0);

                Guid main = s.Cat["Món chính"];
                // Thêm 2 dòng Món chính (tối đa 3) ở thứ 2, 3 – gửi lựa chọn 2 vẫn ghi lựa chọn 1.
                (await SaveCell(c, menuId, "TRUA", main, 1, s.Dishes["Món chính"][8], slot: 1, option: 2)).Ok();
                (await SaveCell(c, menuId, "TRUA", main, 1, s.Dishes["Món chính"][9], slot: 2)).Ok();
                (await SaveCell(c, menuId, "TRUA", main, 2, s.Dishes["Món chính"][9], slot: 1)).Ok();
                (await SaveCell(c, menuId, "TRUA", main, 1, s.Dishes["Món chính"][7], slot: 3)).Fail("đủ 3 dòng");
                (await SaveCell(c, menuId, "TRUA", s.Cat["Món canh"], 1, s.Dishes["Món canh"][9], slot: 1)).Fail("đủ 1 dòng");
                (await SaveCell(c, menuId, "TRUA", s.Cat["Món ăn sáng"], 1, s.Dishes["Món ăn sáng"][9])).Fail("không thuộc bữa");
                (await SaveCell(c, menuId, "SANG", s.Cat["Món ăn sáng"], 1, s.Dishes["Món ăn sáng"][9], slot: 4)).Ok();
                (await SaveCell(c, menuId, "DEM", s.Cat["Món ăn đêm"], 1, s.Dishes["Món ăn đêm"][9], slot: 4)).Fail("đủ 4 dòng");

                var lines = await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted).ToListAsync());
                lines.Should().OnlyContain(l => l.SequenceNo == 1, "D-224 d: mọi suất ăn đủ các món của bữa – dòng thêm cũng lựa chọn 1");
                lines.Count(l => l.MealType == "TRUA" && l.DayOfWeek == 1 && s.Dishes["Món chính"].Contains(l.DishId)).Should().Be(3);

                w = await WeekAsync(c, Week);
                w.GetProperty("emptyCells").GetInt32().Should().Be(0, "dòng thêm chỉ có món ở 2 ngày – 5 ngày còn lại không báo thiếu");
                w.GetProperty("listWarn").EnumerateArray().Should().NotContain(x => x.GetProperty("kind").GetString() == "EMPTY");
            }
        }

        [Fact]
        public async Task One_style_per_week_and_style_change_needs_confirm_in_draft()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                Guid menuId = await CreateDishWeekAsync(c, Week);
                (await SaveCell(c, menuId, "TRUA", s.Cat["Món chính"], 1, s.Dishes["Món chính"][0])).Ok();
                (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Menu/SetCell", new { menuId, mealType = "TRUA", day = 2, setId = Guid.NewGuid() }))).Fail("theo từng món");

                (await c.PostFormAsync("/api/Menu/ChangeWeekMode", ("Id", menuId), ("Mode", "MENU"))).Fail("xác nhận");
                (await c.PostFormAsync("/api/Menu/ChangeWeekMode", ("Id", menuId), ("Mode", "MENU"), ("Confirm", true))).Ok();
                var w = await WeekAsync(c, Week);
                w.GetProperty("buildMode").GetString().Should().Be("MENU");
                (await s.F.QueryAsync(db => db.MenuLine.CountAsync(l => l.MenuId == menuId && !l.IsDeleted))).Should().Be(0);
                // Kiểu menu: SaveCell (chọn từng món) vẫn giữ cho dữ liệu cũ; kiểu lập chỉ đổi ở Nháp.
                (await c.PostFormAsync("/api/Menu/ChangeWeekMode", ("Id", menuId), ("Mode", "MON"))).Ok();
                (await SaveCell(c, menuId, "TRUA", s.Cat["Món chính"], 1, s.Dishes["Món chính"][0])).Ok();
                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Ok();
                (await c.PostFormAsync("/api/Menu/ChangeWeekMode", ("Id", menuId), ("Mode", "MENU"), ("Confirm", true))).Fail("Rút lại để sửa");
            }
        }

        [Fact]
        public async Task Running_week_locks_today_and_past_days()
        {
            // Hôm nay thứ Tư của tuần đang chạy → thứ 2, 3, 4 khóa.
            var s = await SeedAsync(Week.AddDays(2).AddHours(9));
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                Guid menuId = await CreateDishWeekAsync(c, Week);
                var w = await WeekAsync(c, Week);
                w.GetProperty("lockedDays").GetInt32().Should().Be(3);
                (await SaveCell(c, menuId, "TRUA", s.Cat["Món chính"], 3, s.Dishes["Món chính"][0])).Fail("hôm nay");
                (await SaveCell(c, menuId, "TRUA", s.Cat["Món chính"], 1, s.Dishes["Món chính"][0])).Fail("đã qua");
                (await SaveCell(c, menuId, "TRUA", s.Cat["Món chính"], 4, s.Dishes["Món chính"][0])).Ok();
                (await c.PostFormAsync("/api/Menu/SetNoServe", ("Id", menuId), ("Day", 2), ("MealType", "TOI"), ("NoServe", true))).Fail("đã qua");
                // Gợi ý không điền ngày khóa; ngày khóa không báo "chưa có món".
                (await c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId))).Ok();
                var lines = await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted).ToListAsync());
                lines.Should().OnlyContain(l => l.DayOfWeek >= 4);
                w = await WeekAsync(c, Week);
                w.GetProperty("listWarn").EnumerateArray().Should().NotContain(x => x.GetProperty("kind").GetString() == "NO_DISH" && x.GetProperty("day").GetInt32() <= 3);
            }
        }

        [Fact]
        public async Task No_serve_meal_blocks_cells_and_warns()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                Guid menuId = await CreateDishWeekAsync(c, Week);
                (await SaveCell(c, menuId, "TOI", s.Cat["Món chính"], 4, s.Dishes["Món chính"][0])).Ok();
                var set = (await c.PostFormAsync("/api/Menu/SetNoServe", ("Id", menuId), ("Day", 4), ("MealType", "TOI"), ("NoServe", true))).Ok();
                set.GetProperty("listNoServe").EnumerateArray().Select(x => x.GetString()).Should().Contain("4|TOI");
                (await s.F.QueryAsync(db => db.MenuLine.CountAsync(l => l.MenuId == menuId && !l.IsDeleted && l.DayOfWeek == 4 && l.MealType == "TOI"))).Should().Be(0, "đặt Không phục vụ bỏ món của bữa");
                (await SaveCell(c, menuId, "TOI", s.Cat["Món chính"], 4, s.Dishes["Món chính"][0])).Fail("Không phục vụ");
                var w = await WeekAsync(c, Week);
                w.GetProperty("listWarn").EnumerateArray().Should().Contain(x => x.GetProperty("kind").GetString() == "NO_SERVE" && x.GetProperty("day").GetInt32() == 4);
                (await c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId))).Ok();
                (await s.F.QueryAsync(db => db.MenuLine.CountAsync(l => l.MenuId == menuId && !l.IsDeleted && l.DayOfWeek == 4 && l.MealType == "TOI"))).Should().Be(0, "gợi ý bỏ qua bữa Không phục vụ");
                (await c.PostFormAsync("/api/Menu/SetNoServe", ("Id", menuId), ("Day", 4), ("MealType", "TOI"), ("NoServe", false))).Ok()
                    .GetProperty("listNoServe").GetArrayLength().Should().Be(0);
            }
        }

        [Fact]
        public async Task Double_create_yields_one_menu()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c1 = s.F.CreateAuthorizedClient();
                using var c2 = s.F.CreateAuthorizedClient();
                var a = c1.PostFormAsync("/api/Menu/CreateWeek", ("WeekStart", Week.ToString("yyyy-MM-dd")), ("Mode", "DISH"));
                var b = c2.PostFormAsync("/api/Menu/CreateWeek", ("WeekStart", Week.ToString("yyyy-MM-dd")), ("Mode", "BLANK"));
                var both = await Task.WhenAll(a, b);
                both.Select(r => r.Ok().GetProperty("created").GetBoolean()).Should().BeEquivalentTo([true, false]);
                (await s.F.QueryAsync(db => db.Menu.CountAsync(m => m.EffectiveFrom == Week && m.MenuType == "COMMON" && !m.IsDeleted))).Should().Be(1);
            }
        }

        [Fact]
        public async Task Missing_locked_recipe_blocks_and_names_dish_other_warnings_need_seen()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                Guid menuId = await CreateDishWeekAsync(c, Week);
                (await c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId))).Ok();
                (await SaveCell(c, menuId, "TRUA", s.Cat["Món chính"], 2, s.NoRecipe)).Ok();
                var w = await WeekAsync(c, Week);
                w.GetProperty("canSubmit").GetBoolean().Should().BeFalse();
                w.GetProperty("listMissingRecipe").EnumerateArray().Select(x => x.GetString()).Should().Equal(s.NoRecipeName);
                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Fail(s.NoRecipeName);

                // Bỏ món thiếu công thức; Đêm thứ 7 + Chủ nhật bỏ trống → cảnh báo, chỉ cần đánh dấu đã xem.
                (await SaveCell(c, menuId, "TRUA", s.Cat["Món chính"], 2, s.Dishes["Món chính"][9])).Ok();
                foreach (int day in new[] { 6, 7 })
                {
                    (await SaveCell(c, menuId, "DEM", s.Cat["Món ăn đêm"], day, null, slot: 1)).Ok();
                    (await SaveCell(c, menuId, "DEM", s.Cat["Món ăn đêm"], day, null, slot: 0)).Ok();
                }
                w = await WeekAsync(c, Week);
                w.GetProperty("canSubmit").GetBoolean().Should().BeTrue();
                w.GetProperty("listWarn").EnumerateArray().Count(x => x.GetProperty("kind").GetString() == "NO_DISH").Should().Be(2);
                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId))).Fail("đã xem");
                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Ok();
                (await c.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId))).Fail("đã xem");
                (await c.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Ok();
                w = await WeekAsync(c, Week);
                w.GetProperty("weekState").GetString().Should().Be("PUBLISHED");
                string note = await s.F.QueryAsync(db => db.Menu.Where(m => m.Id == menuId).Select(m => m.Note!).SingleAsync());
                note.Should().Contain("Đã xem cảnh báo: 2 bữa chưa có món");
            }
        }

        /// <summary>Người dùng thường thuộc nhóm <paramref name="groupCode"/> có quyền Thực đơn tuần (Vào / Thêm / Sửa) và (tùy chọn) Duyệt thực đơn tuần.</summary>
        internal static async Task<Guid> UserAsync(InMemoryApiFactory f, string groupCode, bool approve)
        {
            Guid user = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = user, UserName = "tdm-" + groupCode.ToLowerInvariant() + "-" + user.ToString("N")[..6], IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Code = groupCode, Name = "Nhóm " + groupCode + " " + group.ToString("N")[..4] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                async Task<ObjectMenu> MenuOf(string link)
                {
                    var m = await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(x => x.MetaLink == link);
                    if (m == null)
                    {
                        m = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true, LevelShow = 2 };
                        db.ObjectMenu.Add(m);
                    }
                    return m;
                }
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = (await MenuOf("#/menu-menu")).Id, AllowAccess = true, AllowAdd = true, AllowEdit = true });
                if (approve)
                {
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = (await MenuOf(IPermissionService.ApproveMenuPrefix + IPermissionService.ApproveScreenOf("menu-menu"))).Id, AllowAccess = true, AllowEdit = true });
                }
            });
            return user;
        }

        [Fact]
        public async Task Creator_cannot_approve_own_and_ceo_only_from_friday_15h()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                Guid kd = await UserAsync(s.F, "SAL-SALES", approve: true);
                Guid coo = await UserAsync(s.F, "COO", approve: true);
                Guid ceo = await UserAsync(s.F, "CEO", approve: true);
                using var ck = s.F.CreateAuthorizedClient(kd);
                Guid menuId = await CreateDishWeekAsync(ck, Week);
                (await ck.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId))).Ok();
                (await ck.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Ok();
                var w = await WeekAsync(ck, Week);
                w.GetProperty("actorCanApprove").GetBoolean().Should().BeFalse();
                (await ck.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Fail("không tự duyệt");
                (await ck.PostFormAsync("/api/Menu/Approve", ("Id", menuId))).Fail("không tự duyệt");

                using var cc = s.F.CreateAuthorizedClient(ceo);
                // Thứ Hai tuần trước 09:00 → CEO chưa được duyệt thay; 15:00 thứ Sáu tuần trước → được.
                (await cc.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Fail("Chỉ duyệt thay");
                s.F.Clock.FixedNow = Week.AddDays(-3).AddHours(14).AddMinutes(59);
                (await cc.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Fail("Chỉ duyệt thay");
                s.F.Clock.FixedNow = Week.AddDays(-3).AddHours(15);
                (await cc.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Ok();
                (await WeekAsync(cc, Week)).GetProperty("weekState").GetString().Should().Be("PUBLISHED");

                // COO duyệt bất cứ lúc nào (tuần khác, do KD lập).
                s.F.Clock.FixedNow = Week.AddDays(-7).AddHours(9);
                Guid next = await CreateDishWeekAsync(ck, Week.AddDays(7));
                (await ck.PostFormAsync("/api/Menu/SuggestWeek", ("Id", next))).Ok();
                (await ck.PostFormAsync("/api/Menu/SubmitWeek", ("Id", next), ("Seen", true))).Ok();
                using var co = s.F.CreateAuthorizedClient(coo);
                (await co.PostFormAsync("/api/Menu/ApprovePublish", ("Id", next), ("Seen", true))).Ok();

                // Vai trò khác chỉ xem: không có quyền Duyệt → 403.
                Guid kho = await UserAsync(s.F, "WH-STAFF", approve: false);
                using var cw = s.F.CreateAuthorizedClient(kho);
                (await cw.PostAsync("/api/Menu/ApprovePublish", new FormUrlEncodedContent([new("Id", menuId.ToString())]))).StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
            }
        }
    }
}
