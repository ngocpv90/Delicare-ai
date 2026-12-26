using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using static AppDelicare.Tests.Menu.MktTestSeed;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// MKT-0 / MKT-1 (D-227 c): tăng / giảm suất sau khi đổi menu – đã đổi toàn bộ thì suất thêm đi theo menu đã đổi (không rơi về mặc định);
    /// đổi một phần thì suất thêm vào mặc định. Cùng một quy tắc cho mọi đường sửa số (ô tổng ngày, ô bữa, sửa ô menu thêm, chép tuần trước, bot).
    /// </summary>
    public class MktMealSplitTests
    {
        [Theory]
        // mặc định, menu thêm, tổng mới → mặc định, menu thêm
        [InlineData(0, new[] { 100 }, 120, 0, new[] { 120 })]          // đổi toàn bộ, tăng → theo menu đã đổi (lỗi cũ: 20 vào mặc định)
        [InlineData(0, new[] { 100 }, 80, 0, new[] { 80 })]            // đổi toàn bộ, giảm
        [InlineData(0, new[] { 60, 40 }, 125, 0, new[] { 75, 50 })]    // hai menu thêm, chia theo tỉ lệ
        [InlineData(0, new[] { 50, 50 }, 101, 0, new[] { 51, 50 })]    // phần dư vào menu nhiều nhất (bằng nhau → menu đầu)
        [InlineData(0, new[] { 30, 70 }, 99, 0, new[] { 29, 70 })]     // giảm, phần dư vào menu nhiều nhất – không rơi về mặc định
        [InlineData(70, new[] { 30 }, 120, 90, new[] { 30 })]          // đổi một phần, tăng → mặc định
        [InlineData(70, new[] { 30 }, 50, 20, new[] { 30 })]           // đổi một phần, giảm → trừ mặc định trước
        [InlineData(70, new[] { 30 }, 20, 0, new[] { 20 })]            // giảm dưới số menu thêm → menu thêm giảm theo tỉ lệ
        [InlineData(100, new int[0], 120, 120, new int[0])]           // chưa đổi menu
        [InlineData(0, new int[0], 120, 120, new int[0])]             // bữa về 0 rồi nhập lại → mặc định
        public void Distribute_follows_D227c(int def, int[] extras, int total, int expDef, int[] expExtras)
        {
            var r = MealSplitRules.Distribute(def, extras.Select(x => (decimal)x).ToList(), total);
            r.Default.Should().Be(expDef);
            r.Extras.Should().Equal(expExtras.Select(x => (decimal)x));
            (r.Default + r.Extras.Sum()).Should().Be(total, "tổng bữa luôn bằng số mới");
        }

        [Fact]
        public async Task Raising_portions_after_full_switch_follows_switched_menu_on_every_path()
        {
            var s = await SeedAsync(points: 3);
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                // Điểm A: đổi toàn bộ 100 suất sang menu B.
                (await SaveDefault(c, s, s.LocA, 100)).Ok();
                (await AddSet(c, s, s.LocA, s.SetB, 100)).Ok();
                var a = await LinesAsync(s, s.LocA);
                a.Qty(1).Should().Be(0);
                a.Qty(2).Should().Be(100);

                // Đường 1 – ô tổng ngày (Đăng ký suất tuần / Việc của tôi / khách nhắn Zalo cùng hàm).
                (await SaveTotals(c, s, s.LocA, 120)).Ok();
                a = await LinesAsync(s, s.LocA);
                a.Qty(2).Should().Be(120, "đã đổi toàn bộ → suất thêm đi theo menu đã đổi");
                a.Qty(1).Should().Be(0);

                // Đường 2 – ô bữa × ngày (SaveWeek.ListMealTotal).
                (await SaveMealTotal(c, s, s.LocA, 130)).Ok();
                a = await LinesAsync(s, s.LocA);
                a.Qty(2).Should().Be(130);
                a.Qty(1).Should().Be(0);

                // Đường 3 – sửa ô menu thêm ở trang điểm giao (mặc định 0 → tổng bữa tăng theo, không báo "mặc định không đủ").
                (await SetQty(c, s, s.LocA, 2, 140)).Ok();
                a = await LinesAsync(s, s.LocA);
                a.Qty(2).Should().Be(140);
                a.Qty(1).Should().Be(0);

                // Điểm B: đổi một phần 30 / 100, tăng lên 120 → menu thêm 30, mặc định 90 (AC 3).
                (await SaveDefault(c, s, s.LocB, 100)).Ok();
                (await AddSet(c, s, s.LocB, s.SetC, 30)).Ok();
                (await SaveTotals(c, s, s.LocB, 120)).Ok();
                var b = await LinesAsync(s, s.LocB);
                b.Qty(1).Should().Be(90);
                b.Where(l => l.MenuOptionNo > 1).Sum(l => l.Quantity).Should().Be(30);

                // Điểm C: hai menu thêm, đổi toàn bộ 60 / 40 → tăng 125 chia theo tỉ lệ 75 / 50.
                Guid locC = s.Loc[2];
                (await SaveDefault(c, s, locC, 100)).Ok();
                (await AddSet(c, s, locC, s.SetB, 60)).Ok();
                (await AddSet(c, s, locC, s.SetC, 40)).Ok();
                (await SaveTotals(c, s, locC, 125)).Ok();
                var cc = await LinesAsync(s, locC);
                cc.Qty(1).Should().Be(0);
                cc.Sum(l => l.Quantity).Should().Be(125);
                cc.Where(l => l.MenuOptionNo > 1).Select(l => l.Quantity).OrderBy(x => x).Should().Equal(50m, 75m);
            }
        }

        [Fact]
        public async Task Copy_previous_week_keeps_this_weeks_switched_menu()
        {
            var s = await SeedAsync(points: 1);
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                DateTime next = Monday.AddDays(7);
                (await SaveDefault(c, s, s.LocA, 120)).Ok();
                // Tuần sau khách đã đổi toàn bộ thứ Hai sang menu B (50 suất); chép số tuần này (120) sang → cả 120 theo menu B.
                (await SaveDefault(c, s, s.LocA, 50, next)).Ok();
                (await AddSet(c, s, s.LocA, s.SetB, 50, next)).Ok();
                var week = (await c.GetResultAsync($"/api/Order/CopyPreviousWeek?customerId={s.Customer}&deliveryLocationId={s.LocA}&weekStart={next:yyyy-MM-dd}")).Ok();
                var rows = week.GetProperty("listRow").EnumerateArray().Where(r => r.GetProperty("mealType").GetString() == "TRUA").ToList();
                rows.Single(r => r.GetProperty("isDefault").GetBoolean()).GetProperty("listCell")[0].GetProperty("quantity").GetDecimal().Should().Be(0);
                rows.Single(r => !r.GetProperty("isDefault").GetBoolean()).GetProperty("listCell")[0].GetProperty("quantity").GetDecimal().Should().Be(120);
            }
        }
    }
}
