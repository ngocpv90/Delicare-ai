using System.Text.Json;
using System.Text.Json.Nodes;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Production
{
    /// <summary>GYSD-1: bảng và phiếu chia suất ghi tên lựa chọn của bữa Sáng, Đêm; mọi con số giữ nguyên.</summary>
    public class GysdPackingOptionTests
    {
        private static readonly DateTime Day = new(2035, 6, 5);

        private sealed record Extra(DishPortionDlmTests.World W, Guid Shift);

        /// <summary>Khách A: Lựa chọn 1 × 80, Lựa chọn 2 × 20; Khách B: Lựa chọn 1 × 50. Đồ uống có ở cả hai lựa chọn.</summary>
        private static async Task<Extra> SeedAsync(string meal, DateTime day, string? note = "[Kiểu lập] LC", bool enabled = true, bool lunchSameShift = false)
        {
            var w = await DishPortionDlmTests.SeedAsync(enabled);
            Guid shift = lunchSameShift ? w.Shift : Guid.NewGuid(), menu = Guid.NewGuid();
            await w.F.SeedAsync(db =>
            {
                if (!lunchSameShift)
                {
                    db.Shift.Add(new Shift { Id = shift, Code = "CA1", Name = "Ca 1", StartTime = new TimeSpan(5, 0, 0), Status = "Active" });
                }
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "NULC", Name = "Thực đơn", VersionNo = 1, Status = "Published", MenuType = "COMMON", Note = note, EffectiveFrom = day.AddDays(-1), EffectiveTo = day.AddDays(5) });
                Guid xoi = Guid.NewGuid(), pho = Guid.NewGuid(), sua = Guid.NewGuid();
                db.Dish.AddRange(new Dish { Id = xoi, Code = "XOI", Name = "1 Xôi ruốc", Status = "Active", StandardServingSize = 200 }, new Dish { Id = pho, Code = "PHO", Name = "2 Phở xào", Status = "Active", StandardServingSize = 300 },
                    new Dish { Id = sua, Code = "SUA", Name = "3 Sữa", Status = "Active", StandardServingSize = 180 });
                foreach (var (dish, option, sort) in new[] { (xoi, 1, 1), (sua, 1, 9), (pho, 2, 1), (sua, 2, 9) })
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish, MealType = meal, DayOfWeek = 2, SequenceNo = option, SortOrder = sort, PortionQty = 1 });
                }
                foreach (var (order, option, qty) in new[] { (w.OrderA, 1, 80m), (w.OrderA, 2, 20m), (w.OrderB, 1, 50m) })
                {
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = menu, MenuOptionNo = option, MealType = meal, ShiftId = shift, Quantity = qty, UnitPrice = 20000 });
                }
                return Task.CompletedTask;
            });
            return new Extra(w, shift);
        }

        private static async Task<JsonElement> BoardAsync(Extra x)
        {
            using var c = x.W.F.CreateAuthorizedClient();
            return (await c.GetResultAsync($"/api/PackingOrder/GetBoard?date={Day:yyyy-MM-dd}&shiftId={x.Shift}")).Ok();
        }

        private static string? Text(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetString() : null;

        private static List<(string?, string?)> Pairs(JsonElement b, string list, string name) => [.. b.GetProperty(list).EnumerateArray().Select(d => (Text(d, name), Text(d, "optionText")))];

        [Theory]
        [InlineData("SANG")]
        [InlineData("DEM")]
        public async Task Board_and_sheet_name_the_options_with_portions_from_the_order(string meal)
        {
            var b = await BoardAsync(await SeedAsync(meal, Day));
            Pairs(b, "listDish", "dishName").Should().Equal(("1 Xôi ruốc", "Lựa chọn 1"), ("2 Phở xào", "Lựa chọn 2"), ("3 Sữa", "Lựa chọn 1, Lựa chọn 2"));
            Pairs(b, "listRow", "customerName").Should().Equal(("Khách A", "Lựa chọn 1: 80 · Lựa chọn 2: 20"), ("Khách B", "Lựa chọn 1"));
            Pairs(b, "listServe", "dishName").Should().Equal(("1 Xôi ruốc", "Lựa chọn 1"), ("2 Phở xào", "Lựa chọn 2"), ("3 Sữa", "Lựa chọn 1: 130 · Lựa chọn 2: 20"));
            var milk = b.GetProperty("listServe")[2];
            milk.GetProperty("meals").GetDecimal().Should().Be(150);
            Pairs(milk, "listPoint", "customerName").Should().Equal(("Khách A", "Lựa chọn 1: 80 · Lựa chọn 2: 20"), ("Khách B", "Lựa chọn 1"));
        }

        [Fact]
        public async Task Only_names_are_added_no_number_changes()
        {
            // Cùng dữ liệu, chỉ khác dấu kiểu lập: phản hồi giống hệt sau khi bỏ tên lựa chọn và mã ngẫu nhiên.
            async Task<string> Numbers(string? note)
            {
                var node = JsonNode.Parse((await BoardAsync(await SeedAsync("SANG", Day, note))).GetRawText())!;
                void Strip(JsonNode? n)
                {
                    if (n is JsonObject o)
                    {
                        foreach (string k in o.Select(p => p.Key).Where(k => k == "optionText" || k == "orderNumber" || k == "id" || k.EndsWith("Id", StringComparison.Ordinal)).ToList()) o.Remove(k);
                        foreach (var p in o) Strip(p.Value);
                    }
                    else if (n is JsonArray a) foreach (var i in a) Strip(i);
                }
                Strip(node);
                return node.ToJsonString();
            }
            string named = await Numbers("[Kiểu lập] LC");
            named.Should().Be(await Numbers(null)).And.Contain("\"portionsTotal\":300");
        }

        [Fact]
        public async Task Old_menus_lunch_and_switched_off_portion_sheet()
        {
            var old = await BoardAsync(await SeedAsync("SANG", Day, null));
            Pairs(old, "listDish", "dishName").Concat(Pairs(old, "listRow", "customerName")).Concat(Pairs(old, "listServe", "dishName")).Should().OnlyContain(p => p.Item2 == null, "thực đơn cũ không chia lựa chọn");
            var lunch = await BoardAsync(await SeedAsync("TRUA", Day));
            Pairs(lunch, "listDish", "dishName").Concat(Pairs(lunch, "listRow", "customerName")).Should().OnlyContain(p => p.Item2 == null, "chỉ bữa Sáng, Đêm");
            var off = await BoardAsync(await SeedAsync("SANG", Day, enabled: false));
            Text(off.GetProperty("listDish")[0], "optionText").Should().Be("Lựa chọn 1", "tên lựa chọn không phụ thuộc công tắc định lượng");
            (off.TryGetProperty("listServe", out var s) && s.ValueKind != JsonValueKind.Null).Should().BeFalse();
        }

        [Fact]
        public async Task Shift_with_two_meals_names_the_meal()
        {
            var b = await BoardAsync(await SeedAsync("SANG", Day, lunchSameShift: true));
            Pairs(b, "listRow", "customerName").Should().Equal(("Khách A", "Lựa chọn 1 (Sáng): 80 · Lựa chọn 2 (Sáng): 20"), ("Khách B", "Lựa chọn 1 (Sáng)"));
        }
    }
}
