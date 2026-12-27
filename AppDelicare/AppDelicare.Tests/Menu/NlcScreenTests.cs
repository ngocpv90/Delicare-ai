using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Menu.NlcPlanTests;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// NLC-3 (D-229 d): màn lập nhiều lựa chọn – hộp chọn món lọc theo vị trí dòng, Excel theo dạng tệp thực đơn (mỗi bữa một sheet, cột Thứ · Món · Lựa chọn 1 … 5),
    /// đổi món / đổi cả menu / bổ sung món sau công bố đúng lựa chọn (menu phụ đang chép món của menu chính đổi theo).
    /// </summary>
    public class NlcScreenTests
    {
        private static async Task<HashSet<Guid>> SuggestIdsAsync(HttpClient c, Guid menuId, string meal, int option, int slot, int day)
        {
            var r = await c.GetResultAsync($"/api/Menu/SuggestDish?MenuId={menuId}&WeekStart={Week:yyyy-MM-dd}&MealType={meal}&OptionNo={option}&Slot={slot}&Day={day}&Limit=200");
            return [.. r.ListData.EnumerateArray().Select(x => x.GetProperty("dishId").GetGuid())];
        }

        [Fact]
        public async Task Dish_picker_lists_dishes_of_the_row_side_row_accepts_breakfast_and_side_groups_drink_row_only_drinks()
        {
            var s = await SeedAsync();
            using var c = s.F.CreateAuthorizedClient();
            Guid menuId = await CreateLcAsync(c);
            var main = await SuggestIdsAsync(c, menuId, "SANG", 2, 1, 3);
            main.Should().Contain(s.D["banh1"]).And.NotContain(s.D["sua"]).And.NotContain(s.D["phu1"]).And.NotContain(s.D["chinh1"]);
            var side = await SuggestIdsAsync(c, menuId, "SANG", 2, 2, 3);
            side.Should().Contain(s.D["cha"]).And.Contain(s.D["phu1"]).And.NotContain(s.D["sua"]).And.NotContain(s.D["canh1"]);
            var drink = await SuggestIdsAsync(c, menuId, "SANG", 1, 9, 3);
            drink.Should().Contain(s.D["sua"]).And.Contain(s.D["sua2"]).And.NotContain(s.D["banh1"]);
            var canh = await SuggestIdsAsync(c, menuId, "TRUA", 2, 5, 3);
            canh.Should().Contain(s.D["canhA"]).And.NotContain(s.D["rauA"]).And.NotContain(s.D["chinhA"]);
        }

        [Fact]
        public async Task Excel_in_menu_file_layout_imports_breakfast_five_options_without_missing_side_warnings_and_round_trips()
        {
            var s = await SeedAsync();
            using var c = s.F.CreateAuthorizedClient();
            Guid menuId = await CreateLcAsync(c);
            string N(string key) => (s.F.QueryAsync(db => db.Dish.Where(d => d.Id == s.D[key]).Select(d => d.Name!).FirstAsync())).GetAwaiter().GetResult();
            // AC 1: dạng tệp thật – Thứ 2, Thứ 3 bữa sáng 5 lựa chọn; Thứ 3 lựa chọn 1 và 4 chỉ có món chính (và sữa chung cả ngày). Ô Thứ gộp = để trống.
            using (var wb = new XLWorkbook())
            {
                var ws = wb.Worksheets.Add("Sáng");
                string[] head = ["Thứ", "Món", "Lựa chọn 1", "Lựa chọn 2", "Lựa chọn 3", "Lựa chọn 4", "Lựa chọn 5"];
                for (int i = 0; i < head.Length; i++)
                {
                    ws.Cell(1, i + 1).Value = head[i];
                }
                string[][] rows =
                [
                    ["Thứ 2", "Món chính", N("sang1"), N("sang2"), N("sang3"), N("sang4"), N("sang5")],
                    ["", "Món kèm", N("cha"), N("phu1"), N("phu2"), N("cha"), N("phu3")],
                    ["", "Đồ uống", N("sua"), "", "", "", ""],
                    ["Thứ 3", "Món chính", N("sang6"), N("sang7"), N("sang8"), N("banh1"), N("banh3")],
                    ["", "Món kèm", "", N("phu1"), N("cha"), "", N("phu4")],
                    ["", "Đồ uống", N("sua2"), "", "", "", ""],
                ];
                for (int r = 0; r < rows.Length; r++)
                {
                    for (int col = 0; col < rows[r].Length; col++)
                    {
                        ws.Cell(r + 2, col + 1).Value = rows[r][col];
                    }
                }
                ws.Cell(9, 1).Value = "Thứ 4";
                ws.Cell(9, 2).Value = "Món chính";
                ws.Cell(9, 3).Value = "Món không có trong danh mục";
                using var ms = new MemoryStream();
                wb.SaveAs(ms);
                var pre = (await SendAsync(c, menuId, ms.ToArray(), false)).Ok();
                pre.GetProperty("matched").GetInt32().Should().Be(20, "T2: 5 món chính + 5 món kèm + sữa; T3: 5 món chính + 3 món kèm + sữa");
                pre.GetProperty("unmatched").GetInt32().Should().Be(1);
                (await SendAsync(c, menuId, ms.ToArray(), true)).Ok().GetProperty("written").GetInt32().Should().Be(20);
            }
            var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
            for (int day = 1; day <= 2; day++)
            {
                for (int o = 1; o <= 5; o++)
                {
                    CellOf(w, "SANG", o, 1, day).GetProperty("dishId").ValueKind.Should().NotBe(System.Text.Json.JsonValueKind.Null);
                }
                Meal(w, "SANG").GetProperty("drinkRow").GetProperty("listCell")[day - 1].GetProperty("dishId").GetGuid().Should().Be(day == 1 ? s.D["sua"] : s.D["sua2"]);
            }
            CellOf(w, "SANG", 1, 2, 2).GetProperty("dishId").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
            CellOf(w, "SANG", 1, 2, 2).GetProperty("flag").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null, "món kèm để trống không báo thiếu");
            CellOf(w, "SANG", 4, 2, 2).GetProperty("flag").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
            w.GetProperty("listWarn").EnumerateArray().Where(x => x.GetProperty("mealType").GetString() == "SANG" && x.GetProperty("day").GetInt32() <= 2)
                .Select(x => x.GetProperty("kind").GetString()).Should().NotContain("EMPTY");

            // Xuất theo đúng dạng đó rồi nhập lại vào tuần khác → cùng món ở từng lựa chọn.
            var bytes = await c.GetByteArrayAsync($"/api/Menu/GetWeekTemplate?WeekStart={Week:yyyy-MM-dd}");
            using (var input = new MemoryStream(bytes))
            using (var wb = new XLWorkbook(input))
            {
                wb.Worksheets.Select(x => x.Name).Should().StartWith(new[] { "Sáng", "Trưa", "Tối", "Đêm" });
                var ws = wb.Worksheet("Sáng");
                ws.Cell(1, 3).GetString().Should().Be("Lựa chọn 1");
                ws.Cell(1, 7).GetString().Should().Be("Lựa chọn 5");
                ws.Cell(2, 1).GetString().Should().StartWith("Thứ 2");
                ws.Cell(2, 2).GetString().Should().Be("Món chính");
                ws.Cell(2, 4).GetString().Should().Be(N("sang2"));
                ws.Cell(4, 2).GetString().Should().Be("Đồ uống");
                wb.Worksheet("Trưa").Cell(1, 4).GetString().Should().Be("Menu phụ 1");
            }
            var src = await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == "SANG" && l.Note == null).ToListAsync());
            var shifted = Week.AddDays(7);
            Guid other = (await c.PostFormAsync("/api/Menu/CreateWeek", ("weekStart", shifted.ToString("yyyy-MM-dd")), ("Mode", "LC"))).Ok().GetProperty("menuId").GetGuid();
            (await SendAsync(c, other, bytes, true)).Ok();
            var copy = await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == other && !l.IsDeleted && l.MealType == "SANG" && l.Note == null).ToListAsync());
            copy.Select(l => (l.SequenceNo, l.DayOfWeek, l.SortOrder, l.DishId)).Should().BeEquivalentTo(src.Select(l => (l.SequenceNo, l.DayOfWeek, l.SortOrder, l.DishId)));
        }

        private static async Task<LegacyResult> SendAsync(HttpClient c, Guid menuId, byte[] file, bool apply)
        {
            using var form = new MultipartFormDataContent { { new StringContent(menuId.ToString()), "menuId" }, { new StringContent(apply ? "true" : "false"), "apply" }, { new ByteArrayContent(file), "file", "menu.xlsx" } };
            return await LegacyResult.ReadAsync(await c.PostAsync("/api/Menu/ImportWeek", form));
        }

        [Fact]
        public async Task After_publish_changes_hit_the_chosen_option_and_sub_menus_copying_the_main_dish_follow()
        {
            var s = await SeedAsync();
            using var c = s.F.CreateAuthorizedClient();
            Guid menuId = await CreateLcAsync(c);
            const int Tue = 2;
            await Cell(c, menuId, "TRUA", 1, 1, Tue, s.D["chinh1"]);
            await Cell(c, menuId, "TRUA", 1, 5, Tue, s.D["canh1"]);
            await Cell(c, menuId, "TRUA", 1, 6, Tue, s.D["com"]);
            await Cell(c, menuId, "TRUA", 2, 1, Tue, s.D["chinh2"]);
            Guid orderId = Guid.NewGuid(), shift = Guid.NewGuid(), set = Guid.NewGuid();
            await s.F.SeedAsync(async db =>
            {
                var m = await db.Menu.FirstAsync(x => x.Id == menuId);
                m.Status = "Published";
                db.Order.Add(new Order { Id = orderId, CustomerId = Guid.NewGuid(), MealDate = Week.AddDays(Tue - 1), Status = "Confirmed", OrderNumber = "DH-NLC3", TotalQuantity = 120 });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = orderId, MealType = "TRUA", Quantity = 100, MenuId = menuId, MenuOptionNo = 1, ShiftId = shift });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = orderId, MealType = "TRUA", Quantity = 20, MenuId = menuId, MenuOptionNo = 2, ShiftId = shift });
                db.Menu.Add(new Model.Entity.Menu { Id = set, Code = "MS-NLC3", Name = "Menu NLC3", VersionNo = 1, Status = "Active", MenuType = "SET", MealTypes = "TRUA,TOI" });
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = set, DishId = s.D["chinh3"], MealType = "TRUA", SortOrder = 0, PortionQty = 1 });
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = set, DishId = s.D["rau1"], MealType = "TRUA", SortOrder = 1, PortionQty = 1 });
            });
            string preview(string extra) => $"/api/MenuChangeRequest/GetCellPreview?MenuId={menuId}&WeekStart={Week:yyyy-MM-dd}&MealType=TRUA&Day={Tue}&{extra}";

            // Đổi canh của menu chính: menu phụ 1 đang chép canh → 120 suất đổi; nấu canh mới 120, canh cũ 0.
            (await c.GetResultAsync(preview($"OptionNo=1&OriginalDishId={s.D["canh1"]}&RequestedDishId={s.D["canh2"]}"))).Ok().GetProperty("quantity").GetDecimal().Should().Be(120);
            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/MenuChangeRequest/CreateForCell", new { menuId, weekStart = Week, mealType = "TRUA", optionNo = 1, day = Tue, originalDishId = s.D["canh1"], requestedDishId = s.D["canh2"], reasonCode = "SHORTAGE" }))).Ok();
            var demand = await s.F.QueryAsync(db => ProductionRules.DishDemandsAsync(db, Week.AddDays(Tue - 1), ["Confirmed"], new BusinessRulesOptions()));
            decimal P(string key) => demand.Demands.Where(x => x.DishId == s.D[key] && x.OrderId == orderId).Sum(x => x.Quantity);
            P("canh2").Should().Be(120);
            P("canh1").Should().Be(0);
            P("chinh1").Should().Be(100);
            P("chinh2").Should().Be(20);
            var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
            CellOf(w, "TRUA", 2, 5, Tue).GetProperty("changedDishName").GetString().Should().NotBeNullOrEmpty("ô menu phụ theo menu chính hiện món đã đổi");

            // Đổi cả menu cho menu phụ 1: món của menu vào đúng dòng, menu chính không đổi; dòng còn lại vẫn theo menu chính.
            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/MenuChangeRequest/CreateForCell", new { menuId, weekStart = Week, mealType = "TRUA", optionNo = 2, day = Tue, requestedSetId = set, reasonCode = "SHORTAGE" }))).Ok();
            var lines = await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == "TRUA" && l.DayOfWeek == Tue).ToListAsync());
            lines.Where(l => l.SequenceNo == 1).Select(l => (l.SortOrder, l.DishId)).Should().BeEquivalentTo(new[] { (101, s.D["chinh1"]), (105, s.D["canh1"]), (106, s.D["com"]) });
            var sub = lines.Where(l => l.SequenceNo == 2).ToList();
            sub.Where(l => l.Note == null).Select(l => (l.SortOrder, l.DishId)).Should().BeEquivalentTo(new[] { (101, s.D["chinh3"]), (104, s.D["rau1"]) });
            sub.Where(l => l.Note == "[Theo menu chính]").Select(l => l.SortOrder).Should().BeEquivalentTo(new[] { 105, 106 });

            // Bổ sung món cho menu chính: dòng món thêm (≥ 10), menu phụ chép theo.
            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/MenuChangeRequest/CreateForCell", new { menuId, weekStart = Week, mealType = "TRUA", optionNo = 1, day = Tue, requestedDishId = s.D["tm1"], addDish = true }))).Ok();
            var req = await s.F.QueryAsync(db => db.MenuChangeRequest.AsNoTracking().OrderByDescending(r => r.CreatedDate).FirstAsync(r => r.MenuId == menuId));
            if (req.RequestStatus != "Approved")
            {
                (await c.PostFormAsync("/api/MenuChangeRequest/Approve", ("Id", req.Id))).Ok();
            }
            lines = await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == "TRUA" && l.DayOfWeek == Tue && l.DishId == s.D["tm1"]).ToListAsync());
            lines.Select(l => (l.SequenceNo, l.SortOrder, l.Note == "[Theo menu chính]")).Should().BeEquivalentTo(new[] { ((int?)1, 110, false), ((int?)2, 110, true) });
        }
    }
}
