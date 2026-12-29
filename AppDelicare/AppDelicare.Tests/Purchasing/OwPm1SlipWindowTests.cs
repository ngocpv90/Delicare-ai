using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using static AppDelicare.Tests.Integration.PurchaseSlipTestHelpers;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// OW-PM-1: Đăng ký suất tuần báo "Thiếu n nguyên liệu · Lập phiếu mua" nhưng bấm vào ra bảng rỗng (anh báo 23/12/2026, PM-261223-0001).
    /// Nguyên nhân: trang Lập phiếu luôn lấy 9 ngày từ ngày mai, ô thiếu của tuần nằm ngoài khoảng đó bị bỏ; dải báo không tách phần đã lên phiếu
    /// chờ duyệt và phần đã quá giờ chốt. Hôm nay (đồng hồ test) = thứ Hai 01/03/2027 10:00, món 10 kg / 100 suất, không tồn.
    /// </summary>
    public class OwPm1SlipWindowTests
    {
        private static readonly DateTime Today = new(2027, 3, 1);

        private static int DayOf(DateTime d) => d.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)d.DayOfWeek;

        private sealed record Setup(Guid Kg, Guid Ingredient, Guid Supplier);

        /// <summary>1 nguyên liệu, giá NCC; mỗi ngày trong <paramref name="days"/> một đơn Đã chốt 100 suất (cần 10 kg / ngày).</summary>
        private static async Task<Setup> SeedAsync(InMemoryApiFactory f, params DateTime[] days)
        {
            string code = "OW" + Guid.NewGuid().ToString("N")[..5];
            var s = new Setup(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            await f.SeedAsync(db =>
            {
                Guid dish = Guid.NewGuid(), menu = Guid.NewGuid(), customer = Guid.NewGuid();
                db.Warehouse.Add(new Warehouse { Id = Guid.NewGuid(), Code = code, Name = "Kho " + code, Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = s.Kg, Code = "KG-" + code, Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = s.Ingredient, Code = "NL-" + code, Name = "Thịt " + code, BaseUnitId = s.Kg });
                db.Dish.Add(new Dish { Id = dish, Code = "M-" + code, Name = "Món " + code });
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dish, VersionNo = 1, Status = "Locked", IsActive = true, StandardOutputQty = 100, EffectiveFrom = new DateTime(2027, 1, 1),
                    LockedAt = new DateTime(2027, 1, 1), SnapshotJson = JsonSerializer.Serialize(new[] { new { IngredientId = s.Ingredient, Quantity = 10m, UnitId = s.Kg, SequenceNo = 1 } }) });
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "TD-" + code, Name = "Thực đơn " + code, VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = new DateTime(2027, 1, 1) });
                foreach (int dow in days.Select(DayOf).Distinct())
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish, MealType = "TRUA", DayOfWeek = dow, SequenceNo = 1 });
                }
                db.Customer.Add(new Customer { Id = customer, Code = code, Name = "Khách " + code, CIF = code, CustomerType = "FACTORY", DisplayName = code, Status = "Active" });
                db.MenuAssignment.Add(new MenuAssignment { Id = Guid.NewGuid(), CustomerId = customer, MenuId = menu, MealType = "TRUA", EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active" });
                foreach (var day in days)
                {
                    Guid order = Guid.NewGuid();
                    db.Order.Add(new Order { Id = order, OrderNumber = $"DH-{code}-{day:ddMM}", OrderNo = $"DH-{code}-{day:ddMM}", CustomerId = customer, OrderDate = Today, MealDate = day, DeliveryDate = day, Status = "Locked", TotalQuantity = 100 });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = menu, MealType = "TRUA", Quantity = 100 });
                }
                db.Supplier.Add(new Supplier { Id = s.Supplier, Code = "NCC-" + code, Name = "NCC " + code, Status = "Active" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = s.Supplier, IngredientId = s.Ingredient, IsPreferred = true, UnitPrice = 100, PurchaseUomId = s.Kg, LeadTimeDays = 1, EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active" });
                return Task.CompletedTask;
            });
            return s;
        }

        private static async Task<JsonElement> GapAsync(HttpClient c, DateTime from, DateTime to)
            => (await c.GetResultAsync($"/api/PurchasePlan/GetMaterialShortage?FromDate={from:yyyy-MM-dd}&ToDate={to:yyyy-MM-dd}")).Ok();

        private static async Task<JsonElement> DraftAsync(HttpClient c, object body)
            => (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/PurchasePlan/GetSlipDraft", body))).Ok();

        private static List<string> Cells(JsonElement gap) => [.. gap.GetProperty("listItem").EnumerateArray()
            .SelectMany(i => i.GetProperty("listDay").EnumerateArray().Where(d => d.GetProperty("short").GetDecimal() > 0)
                .Select(d => i.GetProperty("ingredientId").GetGuid() + "|" + d.GetProperty("date").GetDateTime().ToString("yyyy-MM-dd")))];

        [Fact]
        public async Task Slip_page_from_a_week_after_the_default_nine_days_has_the_short_lines_of_that_week()
        {
            // Tuần 15/03 – 21/03 (ngoài 9 ngày từ mai 02/03 – 10/03): thiếu 10 kg ngày 16/03 → trang Lập phiếu phải có đúng ô đó, cột = các ngày của tuần.
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(10);
            DateTime d = Today.AddDays(15), wFrom = Today.AddDays(14), wTo = Today.AddDays(20);
            var s = await SeedAsync(f, d);
            using var c = f.CreateAuthorizedClient();
            var gap = await GapAsync(c, wFrom, wTo);
            gap.GetProperty("shortCount").GetInt32().Should().Be(1);
            var cells = Cells(gap);
            cells.Should().ContainSingle();

            var oldLink = await DraftAsync(c, new { scope = "CELLS", listCellKey = cells });
            oldLink.GetProperty("listLine").EnumerateArray().Should().ContainSingle(l => l.GetProperty("ingredientId").GetGuid() == s.Ingredient
                && l.GetProperty("date").GetDateTime() == d && l.GetProperty("quantity").GetDecimal() == 10m, "đường dẫn cũ (chỉ có ô) vẫn ra đúng dòng – máy chủ tự mở khoảng ngày theo ô");

            var week = await DraftAsync(c, new { scope = "CELLS", listCellKey = cells, fromDate = wFrom, days = 7 });
            week.GetProperty("listLine").EnumerateArray().Should().ContainSingle(l => l.GetProperty("quantity").GetDecimal() == 10m);
            week.GetProperty("listDay").EnumerateArray().Select(x => x.GetProperty("date").GetDateTime()).Should().Equal(Enumerable.Range(0, 7).Select(i => wFrom.AddDays(i)),
                "cột ngày của trang Lập phiếu = các ngày của tuần đang xem");
        }

        [Fact]
        public async Task Pending_slip_is_reported_apart_and_does_not_keep_the_buy_button()
        {
            // Thiếu 10 kg ngày 03/03 + 10 kg ngày 04/03. Lập phiếu chờ duyệt cho 03/03 → dải báo: còn thiếu 1 nguyên liệu (04/03), 1 nguyên liệu đã lên phiếu chờ duyệt (số phiếu).
            // Lập tiếp cho 04/03 → không còn thiếu → không còn nút Lập phiếu mua; phiếu chờ duyệt vẫn được nêu.
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(10);
            DateTime d2 = Today.AddDays(2), d3 = Today.AddDays(3);
            var s = await SeedAsync(f, d2, d3);
            using var c = f.CreateAuthorizedClient();
            var before = await GapAsync(c, d2, d3);
            before.GetProperty("shortCount").GetInt32().Should().Be(1);
            before.GetProperty("pendingCount").GetInt32().Should().Be(0);

            var slip = await c.CreateSlipAsync(new SlipLine(s.Ingredient, d2, 10m, s.Kg, s.Supplier));
            slip.GetProperty("slip").GetProperty("status").GetString().Should().Be("PENDING");
            string number = slip.GetProperty("slip").GetProperty("number").GetString()!;

            var mid = await GapAsync(c, d2, d3);
            mid.GetProperty("shortCount").GetInt32().Should().Be(1, "04/03 vẫn thiếu");
            mid.GetProperty("pendingCount").GetInt32().Should().Be(1);
            mid.GetProperty("listPendingSlip").EnumerateArray().Select(p => p.GetProperty("number").GetString()).Should().Equal(number);
            var cells = Cells(mid);
            cells.Should().Equal(new[] { $"{s.Ingredient}|{d3:yyyy-MM-dd}" }, "ô 03/03 đã có phiếu chờ duyệt phủ – không lập lại");

            (await c.CreateSlipAsync(new SlipLine(s.Ingredient, d3, 10m, s.Kg, s.Supplier))).GetProperty("slip").GetProperty("status").GetString().Should().Be("PENDING");
            var after = await GapAsync(c, d2, d3);
            after.GetProperty("shortCount").GetInt32().Should().Be(0, "đã lên phiếu hết → không còn nút Lập phiếu mua");
            after.GetProperty("pendingCount").GetInt32().Should().Be(1, "1 nguyên liệu đang chờ duyệt");
            after.GetProperty("listPendingSlip").EnumerateArray().Should().HaveCount(2);
        }

        [Fact]
        public async Task Shortage_only_on_days_past_the_supplier_cutoff_has_no_buy_button()
        {
            // 21:00 (sau giờ chốt 20:00): thiếu ngày mai 02/03 không lập phiếu được nữa → không đếm vào shortCount, đếm riêng lateShortCount; ngày kia vẫn lập được.
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(21);
            DateTime d1 = Today.AddDays(1), d2 = Today.AddDays(2);
            await SeedAsync(f, d1);
            using var c = f.CreateAuthorizedClient();
            var gap = await GapAsync(c, d1, d2);
            gap.GetProperty("shortCount").GetInt32().Should().Be(0, "ô quá giờ chốt không còn lập phiếu được");
            gap.GetProperty("lateShortCount").GetInt32().Should().Be(1);
            var day = gap.GetProperty("listItem").EnumerateArray().Single().GetProperty("listDay").EnumerateArray().Single(x => x.GetProperty("date").GetDateTime() == d1);
            day.GetProperty("isLate").GetBoolean().Should().BeTrue();
        }
    }
}
