using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Menu.KhtFix3Tests;

namespace AppDelicare.Tests.Menu
{
    /// <summary>KHT-FIX-3 (D-232 b – f, i): chia suất Sáng, Đêm ở bước 2 – số tính tay mục 5 B, không đè số người khác, phiếu Excel, tin Zalo, đơn trùng.</summary>
    public class KhtFix3SplitTests
    {
        private static object Opt(params decimal[] q) => q.Select((v, i) => new { optionNo = i + 1, quantity = v }).Where(x => x.quantity > 0).ToArray();

        private static async Task<LegacyResult> SaveAsync(HttpClient c, KhtFix3Tests.Fix s, object? split = null, object? total = null)
            => await c.PostJsonAsync("/api/Order/SaveWeek", new
            {
                customerId = s.Customer, deliveryLocationId = s.Loc, weekStart = Mon.ToString("yyyy-MM-dd"),
                listSplit = split == null ? [] : new[] { split }, listMealTotal = total == null ? [] : new[] { total },
            });

        private static object Total(KhtFix3Tests.Fix s, decimal qty, object? seen = null) => new { mealDate = Mon.ToString("yyyy-MM-dd"), contractMealId = s.Meal, quantity = qty, listSeen = seen };

        private static object Split(KhtFix3Tests.Fix s, decimal total, object options, object? seen = null, bool undo = false, int day = 0)
            => new { mealDate = Mon.AddDays(day).ToString("yyyy-MM-dd"), contractMealId = s.Meal, total, listOption = options, listSeen = seen, undo };

        private static async Task ShouldBeAsync(KhtFix3Tests.Fix s, params decimal[] qty)
        {
            var lines = await s.F.QueryAsync(db => db.OrderLine.AsNoTracking().Where(l => l.OrderId == s.Order && !l.IsDeleted).ToListAsync());
            for (int i = 0; i < 5; i++)
            {
                lines.Where(l => (l.MenuOptionNo ?? 1) == i + 1).Sum(l => l.Quantity).Should().Be(i < qty.Length ? qty[i] : 0m, "Lựa chọn " + (i + 1));
            }
            lines.Should().OnlyContain(l => l.LineAmount == l.Quantity * 20000 && l.Amount == l.LineAmount);
            var o = await s.F.QueryAsync(db => db.Order.AsNoTracking().FirstAsync(x => x.Id == s.Order));
            (o.TotalQuantity, o.TotalAmount).Should().Be((qty.Sum(), qty.Sum() * 20000));
        }

        [Fact]
        public async Task Sample_B_total_changes_follow_one_rule_and_a_split_over_the_total_is_refused()
        {
            var s = await SeedAAsync(status: "Published");
            using var c = s.F.CreateAuthorizedClient();
            (await SaveAsync(c, s, total: Total(s, 350, Opt(170, 80, 50)))).Ok();
            await ShouldBeAsync(s, 220, 80, 50);
            (await SaveAsync(c, s, split: Split(s, 300, Opt(170, 80, 50), undo: true))).Ok(); // Hoàn tác
            await ShouldBeAsync(s, 170, 80, 50);
            (await SaveAsync(c, s, total: Total(s, 100))).Ok();
            await ShouldBeAsync(s, 1, 61, 38);
            (await SaveAsync(c, s, split: Split(s, 300, Opt(170, 80, 50), Opt(1, 61, 38), true))).Ok();
            await ShouldBeAsync(s, 170, 80, 50);

            // Lựa chọn 2 = 999: báo lỗi, giữ nguyên.
            (await SaveAsync(c, s, split: Split(s, 300, Opt(0, 999, 50)))).Fail("các lựa chọn cộng lại 1.049 suất, tổng bữa là 300 suất");
            (await SaveAsync(c, s, split: Split(s, 1049, Opt(0, 999, 50)))).Fail("tổng suất đang là 300, không phải 1.049");
            await ShouldBeAsync(s, 170, 80, 50);

            // Dồn vào Lựa chọn 3 rồi tăng tổng: khách ăn trọn Lựa chọn 3 thì suất thêm đi theo.
            (await SaveAsync(c, s, split: Split(s, 300, Opt(0, 0, 300)))).Ok();
            (await SaveAsync(c, s, total: Total(s, 200))).Ok();
            await ShouldBeAsync(s, 0, 0, 200);
            (await SaveAsync(c, s, total: Total(s, 260))).Ok();
            await ShouldBeAsync(s, 0, 0, 260);
        }

        [Fact]
        public async Task Split_needs_a_dish_that_day_and_never_overwrites_someone_elses_number()
        {
            var s = await SeedAAsync();
            await s.F.SeedAsync(async db => db.MenuLine.RemoveRange(await db.MenuLine.Where(l => l.MenuId == s.Menu && l.SequenceNo == 2 && l.DayOfWeek == 2).ToListAsync()));
            using var c = s.F.CreateAuthorizedClient();
            (await SaveAsync(c, s, split: Split(s, 100, Opt(60, 40), day: 1))).Fail("T3 05/06 Sáng: Lựa chọn 2 chưa có món");
            (await SaveAsync(c, s, split: Split(s, 100, Opt(60, 0, 40), day: 1))).Ok(); // ngày chưa có đơn: chia số gợi ý rồi lưu Nháp
            // Người khác vừa sửa 170 / 80 / 50; màn còn thấy 200 / 50 / 50 → không ghi đè, nói rõ cũ → mới.
            (await SaveAsync(c, s, split: Split(s, 300, Opt(100, 150, 50), Opt(200, 50, 50)))).Fail("vừa được người khác sửa (200 / 50 / 50 → 170 / 80 / 50)");
            (await SaveAsync(c, s, total: Total(s, 400, Opt(200, 50, 50)))).Fail("vừa được người khác sửa");
            await ShouldBeAsync(s, 170, 80, 50);
        }

        [Fact]
        public async Task Week_returns_every_option_with_dishes_even_at_zero()
        {
            var s = await SeedAAsync(5, [300]);
            using var c = s.F.CreateAuthorizedClient();
            var w = (await c.GetResultAsync($"/api/Order/GetWeek?customerId={s.Customer}&deliveryLocationId={s.Loc}&weekStart={Mon:yyyy-MM-dd}")).Ok();
            w.GetProperty("listRow").EnumerateArray().Select(r => (r.GetProperty("menuOptionNo").GetInt32(), r.GetProperty("listCell")[0].GetProperty("quantity").GetDecimal())).Should().Equal((1, 300), (2, 0), (3, 0), (4, 0), (5, 0));
            var o = (await c.GetResultAsync($"/api/Order/GetWeekOverview?WeekStart={Mon:yyyy-MM-dd}")).Ok();
            o.GetProperty("listMealOption").EnumerateArray().Where(x => x.GetProperty("mealType").GetString() == "SANG").Select(x => x.GetProperty("name").GetString())
                .Should().Equal("Lựa chọn 1", "Lựa chọn 2", "Lựa chọn 3", "Lựa chọn 4", "Lựa chọn 5", "Đồ uống cả ngày");
        }

        // ------------------------------------------------------------ phiếu Excel (D-232 i)
        private static async Task<byte[]> SlipAsync(HttpClient c, KhtFix3Tests.Fix s)
        {
            var r = await c.GetAsync($"/api/Order/ExportWeekSlip?customerId={s.Customer}&deliveryLocationId={s.Loc}&weekStart={Mon:yyyy-MM-dd}");
            r.IsSuccessStatusCode.Should().BeTrue();
            return await r.Content.ReadAsByteArrayAsync();
        }

        private static byte[] Edit(byte[] slip, Action<IXLWorksheet> edit)
        {
            using var wb = new XLWorkbook(new MemoryStream(slip));
            edit(wb.Worksheets.First());
            using var m = new MemoryStream();
            wb.SaveAs(m);
            return m.ToArray();
        }

        private static async Task<JsonElement> UploadAsync(HttpClient c, byte[] slip)
        {
            using var form = new MultipartFormDataContent { { new StringContent(Mon.ToString("yyyy-MM-dd")), "weekStart" }, { new ByteArrayContent(slip), "files", "phieu.xlsx" } };
            return (await LegacyResult.ReadAsync(await c.PostAsync("/api/Order/ImportWeekSlips", form))).Ok().GetProperty("listFile")[0];
        }

        [Fact]
        public async Task Slip_lists_every_option_and_reads_each_one_back_with_the_total_change()
        {
            var s = await SeedAAsync();
            using var c = s.F.CreateAuthorizedClient();
            byte[] slip = await SlipAsync(c, s);
            using (var wb = new XLWorkbook(new MemoryStream(slip)))
            {
                var ws = wb.Worksheets.First();
                new[] { ws.Cell(10, 2).GetString(), ws.Cell(12, 2).GetString(), ws.Cell(14, 2).GetString() }.Should().Equal("Lựa chọn 1", "Lựa chọn 2", "Lựa chọn 3");
                new[] { ws.Cell(11, 3).GetValue<decimal>(), ws.Cell(13, 3).GetValue<decimal>(), ws.Cell(15, 3).GetValue<decimal>() }.Should().Equal(170, 80, 50);
                ws.Cell(8, 1).GetString().Should().Contain("ghi số suất từng lựa chọn");
            }
            // Khách sửa Lựa chọn 2 thành 130, xóa trắng Lựa chọn 3 → 170 / 130 / 0, tổng không đổi: không báo.
            var f = await UploadAsync(c, Edit(slip, ws => { ws.Cell(13, 3).Value = 130; ws.Cell(15, 3).Clear(XLClearOptions.Contents); }));
            f.GetProperty("listWarning").GetArrayLength().Should().Be(0);
            await ShouldBeAsync(s, 170, 130);
            // Tổng đổi → báo rõ cũ → mới.
            f = await UploadAsync(c, Edit(slip, ws => { ws.Cell(11, 3).Value = 200; ws.Cell(13, 3).Value = 100; ws.Cell(15, 3).Value = 50; }));
            f.GetProperty("listWarning").EnumerateArray().Select(x => x.GetString()).Should().Contain("T2 04/06 Sáng: tổng 300 → 350 suất");
            await ShouldBeAsync(s, 200, 100, 50);
        }

        [Fact]
        public async Task Old_slip_with_one_row_is_read_as_the_new_meal_total()
        {
            var s = await SeedAAsync();
            using var c = s.F.CreateAuthorizedClient();
            // Phiếu mẫu cũ chỉ có hàng Lựa chọn 1; điểm đã chia 170 / 80 / 50, khách ghi 350 = tổng mới → 220 / 80 / 50 (D-227 c), không cộng thành 480.
            byte[] old = Edit(await SlipAsync(c, s), ws => { ws.Rows(12, 15).Delete(); ws.Cell(11, 3).Value = 350; });
            var f = await UploadAsync(c, old);
            f.GetProperty("listWarning").EnumerateArray().Select(x => x.GetString()).Should().Contain("T2 04/06 Sáng: tổng 300 → 350 suất");
            await ShouldBeAsync(s, 220, 80, 50);
        }

        // ------------------------------------------------------------ đơn trùng (FIX3-5)
        [Fact]
        public async Task Second_week_order_is_refused_but_an_extra_order_never_blocks_the_week_order()
        {
            var s = await SeedAAsync();
            using var c = s.F.CreateAuthorizedClient();
            object Line(decimal q) => new[] { new { contractMealId = s.Meal, quantity = q } };
            var dup = await c.PostJsonAsync("/api/Order/Create", new { customerId = s.Customer, deliveryLocationId = s.Loc, mealDate = Mon.ToString("yyyy-MM-dd"), listLine = Line(10) });
            dup.Fail("Đã có đơn DH-KF3-1");
            string wed = Mon.AddDays(2).ToString("yyyy-MM-dd");
            var extra = (await c.PostJsonAsync("/api/Order/CreateExtra", new { customerId = s.Customer, deliveryLocationId = s.Loc, mealDate = wed, reason = "OTHER", listLine = Line(20) })).Ok();
            extra.GetProperty("order").GetProperty("extraReasonCode").GetString().Should().Be("OTHER");
            (await SaveAsync(c, s, split: Split(s, 100, Opt(100), day: 2))).Ok(); // ngày mới có đơn phát sinh vẫn đăng ký suất tuần được
            var day = await s.F.QueryAsync(db => db.Order.AsNoTracking().Where(o => o.DeliveryLocationId == s.Loc && o.MealDate == Mon.AddDays(2)).ToListAsync());
            day.Select(o => (o.ExtraReasonCode, o.TotalQuantity)).Should().BeEquivalentTo(new (string?, decimal?)[] { ("OTHER", 20), (null, 100) });
        }
    }
}
