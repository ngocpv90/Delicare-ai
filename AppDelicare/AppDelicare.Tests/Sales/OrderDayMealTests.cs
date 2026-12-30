using System.Text.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Menu.KhtFix3Tests;
using Seed = AppDelicare.Tests.Menu.KhtFix3Tests.Fix;

namespace AppDelicare.Tests.Sales
{
    /// <summary>DHN-1 (D-233 d, e) – số tính tay mục 5 A của DHN_1.md: gõ số tại ô, Hoàn tác, không đè số người khác, mốc 20:00 hôm trước và mốc chốt tuần.</summary>
    public class OrderDayMealTests
    {
        private static readonly DateTime LockAt = Mon.AddDays(-3).AddHours(20); // Thứ Sáu tuần trước 20:00

        private static object Opt(params decimal[] q) => q.Select((v, i) => new { optionNo = i + 1, quantity = v }).Where(x => x.quantity > 0).ToArray();

        private static async Task<Seed> SeedDayAsync(decimal[]? qty = null)
        {
            var s = await SeedAAsync(qty: qty);
            s.F.Clock.FixedNow = Mon.AddDays(-1).AddHours(10); // Chủ nhật 10:00: tuần đã chốt, trước 20:00 hôm trước
            return s;
        }

        private static Task<LegacyResult> SaveAsync(HttpClient c, Seed s, decimal qty, decimal old, object? seen = null, int day = 0)
            => c.PostJsonAsync("/api/Order/SaveDayMeal", new { deliveryLocationId = s.Loc, mealDate = Mon.AddDays(day).ToString("yyyy-MM-dd"), contractMealId = s.Meal, quantity = qty, oldQuantity = old, listSeen = seen });

        private static Task<LegacyResult> UndoAsync(HttpClient c, JsonElement saved) => c.PostJsonAsync("/api/Order/UndoDayMeal", new { undoId = saved.GetProperty("undoId").GetGuid() });

        private static async Task ShouldBeAsync(Seed s, params decimal[] qty)
        {
            var lines = await s.F.QueryAsync(db => db.OrderLine.AsNoTracking().Where(l => l.OrderId == s.Order && !l.IsDeleted).ToListAsync());
            for (int i = 0; i < 5; i++)
            {
                lines.Where(l => (l.MenuOptionNo ?? 1) == i + 1).Sum(l => l.Quantity).Should().Be(i < qty.Length ? qty[i] : 0m, "Lựa chọn " + (i + 1));
            }
            var o = await s.F.QueryAsync(db => db.Order.AsNoTracking().FirstAsync(x => x.Id == s.Order));
            (o.TotalQuantity, o.TotalAmount, o.Status).Should().Be((qty.Sum(), qty.Sum() * 20000, "Draft"));
        }

        [Fact]
        public async Task Typing_a_total_splits_options_and_undo_restores_every_option()
        {
            var s = await SeedDayAsync();
            using var c = s.F.CreateAuthorizedClient();
            var r = (await SaveAsync(c, s, 350, 300, Opt(170, 80, 50))).Ok();
            r.GetProperty("quantity").GetDecimal().Should().Be(350);
            await ShouldBeAsync(s, 220, 80, 50);
            (await UndoAsync(c, r)).Ok();
            await ShouldBeAsync(s, 170, 80, 50);

            r = (await SaveAsync(c, s, 100, 300)).Ok();
            await ShouldBeAsync(s, 1, 61, 38);
            (await UndoAsync(c, r)).Ok().GetProperty("quantity").GetDecimal().Should().Be(300);
            await ShouldBeAsync(s, 170, 80, 50);
            (await UndoAsync(c, r)).Fail("Hết thời gian hoàn tác"); // một lần lưu chỉ hoàn tác một lần
        }

        [Fact]
        public async Task Eating_only_option_3_keeps_new_portions_on_option_3()
        {
            var s = await SeedDayAsync([0, 0, 200]);
            using var c = s.F.CreateAuthorizedClient();
            (await SaveAsync(c, s, 260, 200)).Ok();
            await ShouldBeAsync(s, 0, 0, 260);
        }

        [Fact]
        public async Task Number_changed_by_someone_else_is_never_overwritten()
        {
            var s = await SeedDayAsync();
            using var c = s.F.CreateAuthorizedClient();
            var mine = (await SaveAsync(c, s, 320, 300)).Ok();
            var no = await SaveAsync(c, s, 350, 300);
            no.Fail("Số vừa được người khác đổi thành 320");
            no.Data.GetProperty("code").GetString().Should().Be("CONFLICT");
            no.Data.GetProperty("quantity").GetDecimal().Should().Be(320);
            await ShouldBeAsync(s, 190, 80, 50);
            // Tổng giữ nguyên nhưng chia khác số đang thấy → cũng không đè.
            (await SaveAsync(c, s, 330, 320, Opt(170, 100, 50))).Code.Should().NotBe(200);
            await ShouldBeAsync(s, 190, 80, 50);
            // Người khác sửa tiếp sau lần lưu → không hoàn tác đè.
            (await SaveAsync(c, s, 340, 320)).Ok();
            (await UndoAsync(c, mine)).Fail("người khác đổi thành 340");
            await ShouldBeAsync(s, 210, 80, 50);
        }

        [Fact]
        public async Task Week_waiting_for_approval_does_not_block_tomorrow()
        {
            var s = await SeedDayAsync();
            using var c = s.F.CreateAuthorizedClient();
            await s.F.SeedAsync(db =>
            {
                db.ApprovalRequest.Add(new ApprovalRequest { Id = Guid.NewGuid(), RequestNo = "PD-DHN1", BusinessType = "WEEK_PLAN", BusinessId = s.Menu, RequestStatus = "Pending", RequestedAt = Mon.AddDays(-4) });
                return Task.CompletedTask;
            });
            (await SaveAsync(c, s, 310, 300)).Ok();
            await ShouldBeAsync(s, 180, 80, 50);
        }

        [Fact]
        public async Task Order_waiting_for_approval_is_refused()
        {
            var s = await SeedDayAsync();
            using var c = s.F.CreateAuthorizedClient();
            await s.F.SeedAsync(db =>
            {
                db.ApprovalRequest.Add(new ApprovalRequest { Id = Guid.NewGuid(), RequestNo = "PD-DHN2", BusinessType = "ORDER_DEVIATION", BusinessId = s.Order, RequestStatus = "Pending", RequestedAt = Mon.AddDays(-4) });
                return Task.CompletedTask;
            });
            var no = await SaveAsync(c, s, 310, 300);
            no.Fail("PD-DHN2");
            no.Data.GetProperty("code").GetString().Should().Be("PENDING");
            await ShouldBeAsync(s, 170, 80, 50);
        }

        [Fact]
        public async Task Time_gates_week_lock_cutoff_and_closed()
        {
            var s = await SeedDayAsync();
            using var c = s.F.CreateAuthorizedClient();
            async Task RefusedAsync(DateTime now, string code)
            {
                s.F.Clock.FixedNow = now;
                var r = await SaveAsync(c, s, 310, 300);
                r.Code.Should().NotBe(200);
                r.Data.GetProperty("code").GetString().Should().Be(code, now.ToString("dd/MM HH:mm:ss"));
                var row = Row((await c.GetResultAsync($"/api/Order/GetDay?MealDate={Mon:yyyy-MM-dd}")).Ok(), s.Loc);
                row.GetProperty("editable").GetBoolean().Should().BeFalse();
                await ShouldBeAsync(s, 170, 80, 50);
            }
            await RefusedAsync(LockAt.AddSeconds(-1), "WEEK_OPEN");
            await RefusedAsync(Mon.AddHours(-4), "AFTER_CUTOFF");
            await RefusedAsync(Mon.AddSeconds(-1), "AFTER_CUTOFF");
            await RefusedAsync(Mon, "CLOSED");
            s.F.Clock.FixedNow = LockAt; // đúng 20:00 Thứ Sáu: sang màn Ngày
            Row((await c.GetResultAsync($"/api/Order/GetDay?MealDate={Mon:yyyy-MM-dd}")).Ok(), s.Loc).GetProperty("editable").GetBoolean().Should().BeTrue();
            s.F.Clock.FixedNow = Mon.AddHours(-4).AddSeconds(-1); // 19:59:59
            var saved = (await SaveAsync(c, s, 310, 300)).Ok();
            s.F.Clock.FixedNow = Mon.AddHours(-4);
            (await UndoAsync(c, saved)).Fail("Đã quá giờ chốt");
            await ShouldBeAsync(s, 180, 80, 50);
        }

        [Fact]
        public async Task Point_without_order_creates_a_draft_and_undo_cancels_it()
        {
            var s = await SeedDayAsync();
            using var c = s.F.CreateAuthorizedClient();
            var row = Row((await c.GetResultAsync($"/api/Order/GetDay?MealDate={Mon.AddDays(1):yyyy-MM-dd}")).Ok(), s.Loc);
            row.GetProperty("orderId").ValueKind.Should().Be(JsonValueKind.Null);
            row.GetProperty("editable").GetBoolean().Should().BeTrue();
            var empty = row.GetProperty("listEmptyMeal").EnumerateArray().Single();
            empty.GetProperty("contractMealId").GetGuid().Should().Be(s.Meal);
            var saved = (await SaveAsync(c, s, 90, 0, day: 1)).Ok();
            saved.GetProperty("created").GetBoolean().Should().BeTrue();
            Guid id = saved.GetProperty("orderId").GetGuid();
            (await s.F.QueryAsync(db => db.Order.AsNoTracking().FirstAsync(o => o.Id == id))).Status.Should().Be("Draft", "gõ số không tự xác nhận");
            (await UndoAsync(c, saved)).Ok();
            (await s.F.QueryAsync(db => db.Order.AsNoTracking().FirstAsync(o => o.Id == id))).Status.Should().Be("Cancelled");
            // Điểm vẫn còn ô trống để nhập lại.
            var rows = Rows((await c.GetResultAsync($"/api/Order/GetDay?MealDate={Mon.AddDays(1):yyyy-MM-dd}")).Ok(), s.Loc);
            rows.Should().Contain(r => r.GetProperty("editable").GetBoolean() && r.GetProperty("orderId").ValueKind == JsonValueKind.Null);
            (await SaveAsync(c, s, 70, 0, day: 1)).Ok().GetProperty("quantity").GetDecimal().Should().Be(70);
        }

        [Theory]
        [InlineData(0, "ít nhất một bữa")]
        [InlineData(10.5, "số nguyên")]
        public async Task Bad_numbers_are_refused(double qty, string text)
        {
            var s = await SeedDayAsync();
            using var c = s.F.CreateAuthorizedClient();
            (await SaveAsync(c, s, (decimal)qty, 300)).Fail(text);
            await ShouldBeAsync(s, 170, 80, 50);
        }

        [Fact]
        public async Task Day_strip_and_rows_carry_clock_options_and_last_week()
        {
            var s = await SeedDayAsync();
            using var c = s.F.CreateAuthorizedClient();
            var day = (await c.GetResultAsync($"/api/Order/GetDay?MealDate={Mon:yyyy-MM-dd}")).Ok();
            day.GetProperty("now").GetDateTime().Should().Be(Mon.AddDays(-1).AddHours(10));
            day.GetProperty("weekLocked").GetBoolean().Should().BeTrue();
            day.GetProperty("weekLockAt").GetDateTime().Should().Be(LockAt);
            day.GetProperty("listWeekDay").EnumerateArray().Select(x => x.GetProperty("quantity").GetDecimal()).Should().Equal(300, 0, 0, 0, 0, 0, 0);
            var meal = Row(day, s.Loc).GetProperty("listMeal").EnumerateArray().Single();
            meal.GetProperty("listOption").EnumerateArray().Select(o => (o.GetProperty("mainName").GetString(), o.GetProperty("quantity").GetDecimal(), o.GetProperty("otherMenu").GetBoolean()))
                .Should().Equal(("Món 1", 170m, false), ("Món 2", 80m, false), ("Món 3", 50m, false)); // Lựa chọn 1–5 Sáng, Đêm không tính khác thực đơn
        }

        /// <summary>Mục 5 C: Sáng 170 / 80 / 50 (lựa chọn của tuần) + Trưa 40 suất Menu phụ 1 → khác thực đơn chính = đúng 40, ở cả hai màn.</summary>
        [Fact]
        public async Task Sample_C_only_lunch_side_menu_counts_as_other_menu()
        {
            var s = await SeedDayAsync();
            using var c = s.F.CreateAuthorizedClient();
            await s.F.SeedAsync(async db =>
            {
                foreach (int o in new[] { 1, 2 })
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = s.Menu, DishId = s.Dish[3 + o], MealType = "TRUA", SequenceNo = o, DayOfWeek = 1, SortOrder = 1, PortionQty = 1 });
                }
                var lunch = new ContractMeal { Id = Guid.NewGuid(), ContractId = (await db.ContractMeal.FirstAsync(m => m.Id == s.Meal)).ContractId, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 30000 };
                db.ContractMeal.Add(lunch);
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = s.Order, ContractMealId = lunch.Id, MenuId = s.Menu, MealType = "TRUA", MenuOptionNo = 2, Quantity = 40, UnitPrice = 30000, ShiftId = s.Shift });
                (await db.Order.FirstAsync(o => o.Id == s.Order)).TotalQuantity = 340;
            });
            var week = (await c.GetResultAsync($"/api/Order/GetWeekMeals?weekStart={Mon:yyyy-MM-dd}&filter=OTHER")).Ok();
            week.GetProperty("totalPortions").GetDecimal().Should().Be(40);
            week.GetProperty("weekTotal").GetDecimal().Should().Be(340);
            week.GetProperty("listMeal").EnumerateArray().Single().GetProperty("mealType").GetString().Should().Be("TRUA");
            var all = (await c.GetResultAsync($"/api/Order/GetWeekMeals?weekStart={Mon:yyyy-MM-dd}")).Ok();
            all.GetProperty("listMeal")[0].GetProperty("listDay")[0].GetProperty("listMenu").EnumerateArray().Select(x => (x.GetProperty("mainName").GetString(), x.GetProperty("quantity").GetDecimal()))
                .Should().Equal(("Món 1", 170m), ("Món 2", 80m), ("Món 3", 50m));
            Row((await c.GetResultAsync($"/api/Order/GetDay?MealDate={Mon:yyyy-MM-dd}")).Ok(), s.Loc).GetProperty("listMeal").EnumerateArray().SelectMany(m => m.GetProperty("listOption").EnumerateArray())
                .Where(o => o.GetProperty("otherMenu").GetBoolean()).Sum(o => o.GetProperty("quantity").GetDecimal()).Should().Be(40);
        }

        private static List<JsonElement> Rows(JsonElement day, Guid loc)
            => [.. day.GetProperty("listCustomer").EnumerateArray().SelectMany(x => x.GetProperty("listRow").EnumerateArray()).Where(r => r.GetProperty("deliveryLocationId").GetGuid() == loc)];

        private static JsonElement Row(JsonElement day, Guid loc) => Rows(day, loc)[0];
    }
}
