using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// MENU-FC (D-196) → MENU-SET-2 (D-207 k): FC vượt của thực đơn tuần chỉ cảnh báo (cờ <c>BusinessRules:MenuFcBlocksSubmit</c> thôi dùng) –
    /// gửi duyệt được khi đủ 28 ô và mọi món có công thức khóa; COO thấy câu FC vượt + ghi chú người gửi.
    /// </summary>
    public class MenuFcWarnTests
    {
        private static readonly DateTime Week = new(2034, 9, 11);   // thứ Hai

        private static async Task<(InMemoryApiFactory F, Guid MenuId)> SeedAsync(bool? block, int days = 7)
        {
            var f = new InMemoryApiFactory();
            // KHT-FINAL (D-231): test viết theo luồng khi công tắc TẮT (quay lui khẩn cấp) – đặt rõ, không dựa mặc định (nay là bật).
            f.Settings["BusinessRules:WeekPlan:Enabled"] = "false";
            if (block is { } b)
            {
                f.Settings["BusinessRules:MenuFcBlocksSubmit"] = b ? "true" : "false";
            }
            f.Clock.FixedNow = Week.AddDays(-7).AddHours(6);
            string k = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            Guid cat = Guid.NewGuid(), dish = Guid.NewGuid(), cus = Guid.NewGuid(), menu = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.DishCategory.Add(new DishCategory { Id = cat, Code = "FC" + k, Name = "Món chính " + k });
                // Giá vốn 30.000 / giá bán 40.000 = 75 % > 65 % (D-224 f).
                db.Dish.Add(new Dish { Id = dish, Code = "DFC" + k, Name = "Bò nướng " + k, DishCategoryId = cat, StandardCost = 30000m, Status = "Active" });
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dish, VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                db.Customer.Add(new Customer { Id = cus, Code = "FC" + k, Name = "Khách " + k, DisplayName = "Khách " + k, CIF = "FC" + k, CustomerType = "BUSINESS", Status = "Active" });
                var ct = new Contract { Id = Guid.NewGuid(), CustomerId = cus, ContractNumber = "HD-FC" + k, Status = "Active", EffectiveFrom = new DateTime(2034, 1, 1) };
                db.Contract.Add(ct);
                db.ContractMeal.Add(new ContractMeal { Id = Guid.NewGuid(), ContractId = ct.Id, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 });
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "NU-FC-" + k, Name = "Tuần FC", VersionNo = 1, Status = "Draft", MenuType = "COMMON", EffectiveFrom = Week, EffectiveTo = Week.AddDays(6) });
                // MENU-SET-2: đủ 4 bữa × ngày (28 ô) – chỉ Trưa có giá bán nên chỉ Trưa tính FC.
                foreach (string meal in new[] { "SANG", "TRUA", "TOI", "DEM" })
                {
                    for (int day = 1; day <= days; day++)
                    {
                        db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish, MealType = meal, SequenceNo = 1, DayOfWeek = day, SortOrder = 0, PortionQty = 1 });
                    }
                }
                return Task.CompletedTask;
            });
            return (f, menu);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Fc_over_target_only_warns_even_when_old_flag_on(bool block)
        {
            var (f, menuId) = await SeedAsync(block);
            using (f)
            {
                using var c = f.CreateAuthorizedClient();
                var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
                w.GetProperty("emptyCells").GetInt32().Should().Be(0);
                w.GetProperty("missingRecipe").GetInt32().Should().Be(0);
                w.GetProperty("fcOver").GetInt32().Should().BeGreaterThan(0, "75 % > 65 % (D-224 f) – vẫn đếm để cảnh báo");
                // MENU-SET-2 (D-207 k): bỏ dùng MenuFcBlocksSubmit – trần nằm ở Danh sách menu, FC tuần chỉ cảnh báo.
                w.GetProperty("canSubmit").GetBoolean().Should().BeTrue();
                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId))).Fail("đã xem");
                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Ok();
            }
        }

        /// <summary>MENU-FC-1 (D-196): mặc định (không cấu hình) FC vượt chỉ cảnh báo – gửi kèm ghi chú, COO thấy tóm tắt + chi tiết + ghi chú, duyệt được và có lưu vết.</summary>
        [Fact]
        public async Task Default_fc_over_warns_only_and_coo_sees_summary_detail_note_and_trace()
        {
            var (f, menuId) = await SeedAsync(null);
            using (f)
            {
                using var c = f.CreateAuthorizedClient();
                var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
                w.GetProperty("canSubmit").GetBoolean().Should().BeTrue("mặc định MenuFcBlocksSubmit = false");
                w.GetProperty("fcOver").GetInt32().Should().Be(7);
                w.GetProperty("fcOverMaxPct").GetDecimal().Should().Be(75m);
                w.GetProperty("listFcOver").GetArrayLength().Should().Be(7);
                var top = w.GetProperty("listFcOver")[0];
                top.GetProperty("cost").GetDecimal().Should().Be(30000m);
                top.GetProperty("price").GetDecimal().Should().Be(40000m);
                top.GetProperty("diffPct").GetDecimal().Should().Be(75m - w.GetProperty("fcTargetPct").GetDecimal());
                string summary = w.GetProperty("fcOverSummary").GetString()!;
                summary.Should().StartWith("7 suất FC vượt mục tiêu").And.Contain("cao nhất 75 %");

                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Note", "Bò nướng là món đặc biệt tuần này"), ("Seen", true))).Ok();
                w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
                w.GetProperty("submitNote").GetString().Should().StartWith("Bò nướng là món đặc biệt tuần này").And.Contain("Đã xem cảnh báo");
                w.GetProperty("submittedAt").ValueKind.Should().NotBe(System.Text.Json.JsonValueKind.Null);

                // Việc của tôi (người có quyền Duyệt thực đơn tuần): cùng câu FC vượt + ghi chú người gửi, mở màn lọc sẵn FC.
                var board = (await c.GetResultAsync("/api/MyTask/GetMine")).Ok();
                var card = board.GetProperty("listTask").EnumerateArray().Single(t => t.GetProperty("kind").GetString() == "APPROVE_MENU_WEEK");
                card.GetProperty("description").GetString().Should().Contain("FC vượt: " + summary).And.Contain("Ghi chú: Bò nướng là món đặc biệt tuần này");
                card.GetProperty("link").GetString().Should().Be($"#/menu-menu?week={Week:yyyy-MM-dd}");

                // TDM-QĐ7: đường cũ Menu/Approve qua cùng kiểm tra người duyệt (tự duyệt / CEO), "đã xem" chỉ ở màn tuần.
                (await c.PostFormAsync("/api/Menu/Approve", ("Id", menuId))).Ok();
                var note = await f.QueryAsync(db => Task.FromResult(db.Menu.Single(m => m.Id == menuId).Note));
                note.Should().Contain("Duyệt với " + summary);
            }
        }

        /// <summary>D-224 g, h: bữa chưa có món không chặn – cảnh báo đỏ, gửi duyệt phải đánh dấu đã xem; câu cảnh báo không nhắc FC khi FC trong mục tiêu.</summary>
        [Fact]
        public async Task Meal_without_dish_only_warns_and_needs_seen()
        {
            var (f, menuId) = await SeedAsync(null, days: 6);
            using (f)
            {
                using var c = f.CreateAuthorizedClient();
                var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
                w.GetProperty("emptyCells").GetInt32().Should().BeGreaterThan(0);
                w.GetProperty("canSubmit").GetBoolean().Should().BeTrue();
                w.GetProperty("listWarn").EnumerateArray().Should().Contain(x => x.GetProperty("kind").GetString() == "NO_DISH" && x.GetProperty("day").GetInt32() == 7);
                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId))).Fail("đã xem");
                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Ok();
                var note = await f.QueryAsync(db => Task.FromResult(db.Menu.Single(m => m.Id == menuId).Note));
                note.Should().Contain("Đã xem cảnh báo: 4 bữa chưa có món");
            }
        }

        /// <summary>MENU-FC-1: tin bot / chuông báo COO dùng cùng câu FC vượt với màn duyệt + ghi chú người gửi.</summary>
        [Fact]
        public void Submit_bot_text_carries_fc_summary_and_sender_note()
        {
            var w = new Model.Model.MenuWeekModel
            {
                WeekStart = Week, PublishDeadline = Week.AddDays(-4), FcOver = 3, FcTargetPct = 55m, SubmitNote = "Món đặc biệt",
                ListFcOver = [new() { Date = Week.AddDays(2), MealName = "TRƯA", OptionNo = 1, Cost = 30000m, Price = 40000m, FcPct = 75m, DiffPct = 20m }],
            };
            w.FcOverSummary = Services.Implement.MenuService.FcOverText(w);
            w.FcOverSummary.Should().Be("3 suất FC vượt mục tiêu 55 % (cao nhất 75 % – Trưa thứ Tư 13/09)");
            Services.Implement.MenuService.SubmitText(w, "NU-X").Should().Contain("FC vượt: " + w.FcOverSummary).And.Contain("Ghi chú người gửi: Món đặc biệt");
        }
    }
}
