using Microsoft.Extensions.DependencyInjection;
using AppDelicare.Services.Interface;
using AppDelicare.Model.Helper;
using AppDelicare.Data.Share;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Production
{
    /// <summary>
    /// DLM-2 … DLM-5 (D-230): định lượng 1 suất chín → nguyên liệu, giá vốn; yêu cầu định lượng riêng đã duyệt chỉ đổi số gam, KHÔNG đổi số suất.
    /// Bộ số tính tay: cá 300 g chín, hao nấu 25 %, hao sơ chế 20 % → 500 g sống, 60.000 ₫/kg → 30.000 ₫; 350 g → 583,33 g → 35.000 ₫.
    /// 1.000 suất, 200 suất duyệt 350 g → 200 × 350 + 800 × 300 = 310 kg chín → 516,67 kg cá sống.
    /// </summary>
    public class DishPortionDlmTests
    {
        private static readonly DateTime Today = new(2035, 6, 4, 9, 0, 0);     // thứ Hai
        private static readonly DateTime Day = Today.Date.AddDays(1);            // thứ Ba

        private static DishPortionRules.Units Units(Guid count, Guid kg, decimal? each = null)
        {
            var grams = new Dictionary<Guid, decimal> { [kg] = 1000m };
            if (each != null) grams[count] = each.Value;
            return new DishPortionRules.Units { Count = [count], Grams = grams };
        }

        [Fact]
        public void Waste_then_swell_give_raw_quantity_per_serving()
        {
            WasteRules.Gross(300m, 20m, 25m).Should().Be(500m);
            Math.Round(WasteRules.Gross(350m, 20m, 25m), 1).Should().Be(583.3m);
            // D-230 d: cơm 250 g nở 2,3 lần → 108,7 g gạo (109).
            Math.Round(WasteRules.Gross(250m, 0m, WasteRules.CookPct(0m, 230m)), 0).Should().Be(109m);
            WasteRules.CookPct(25m, null).Should().Be(25m);
            WasteRules.CookPct(25m, 100m).Should().Be(25m, "100 = không nở, giữ hao hụt nấu như trước");
            WasteRules.Gross(100m, null, -5m).Should().Be(100m, "% âm nhập sai vẫn bị bỏ qua như trước, không hiểu là tỷ lệ nở");
            WasteRules.Gross(100m, -5m, null).Should().Be(100m, "hao sơ chế ngoài 0–100 bỏ qua như trước");
        }

        [Fact]
        public void Counted_ingredient_keeps_its_number_when_the_dish_is_by_weight()
        {
            Guid egg = Guid.NewGuid(), kg = Guid.NewGuid();
            // Thịt kho trứng 140 g / suất, 100 suất: thịt 9 kg, trứng 100 quả.
            DishPortionRules.Line[] lines = [new(9m, kg), new(100m, egg)];
            var ratio = DishPortionRules.Factors(lines, 100, 140, 170, null, Units(egg, kg));
            ratio[1].Should().Be(1m);
            ratio[0].Should().Be(170m / 140m, "chưa biết khối lượng một quả trứng → nhân tỷ lệ định lượng");
            var known = DishPortionRules.Factors(lines, 100, 140, 170, null, Units(egg, kg, each: 50m));
            known[1].Should().Be(1m);
            known[0].Should().Be(120m / 90m, "biết quả trứng 50 g → 30 g tăng dồn hết vào thịt: 90 → 120 g");
        }

        [Fact]
        public void Dish_by_piece_scales_everything_and_menu_piece_count_is_not_multiplied_twice()
        {
            Guid piece = Guid.NewGuid(), kg = Guid.NewGuid();
            DishPortionRules.Line[] lines = [new(8m, kg), new(200m, piece)];
            DishPortionRules.Factors(lines, 100, 2, 3, piece, Units(piece, kg)).Should().Equal(1.5m, 1.5m);
            DishPortionRules.MealSize(2, true, 2).Should().Be(2m, "thực đơn ghi 2 cái / suất và công thức ghi 2 cái / suất vẫn là 2 cái");
            DishPortionRules.MealSize(1, true, 2).Should().Be(2m);
            DishPortionRules.MealSize(300, false, 1).Should().Be(300m);
        }

        internal sealed record World(InMemoryApiFactory F, Guid Kg, Guid Egg, Guid Fish, Guid Sauce, Guid Dish, Guid Recipe, Guid CustA, Guid CustB, Guid LocA, Guid LocB, Guid OrderA, Guid OrderB, Guid Menu, Guid Shift, Guid User);

        /// <summary>1.000 suất trưa (A 200, B 800) món cá kho 300 g; cá 30 kg chín / 100 suất, hao nấu 25 %, hao sơ chế 20 %, 60.000 ₫/kg.</summary>
        internal static async Task<World> SeedAsync(bool enabled = true, decimal portionQty = 1m, bool byPiece = false, decimal? size = 300m)
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today;
            f.Settings["BusinessRules:DishPortion:Enabled"] = enabled ? "true" : "false";
            f.Settings["BusinessRules:WeekPlan:Enabled"] = "false"; // KHT-FINAL (D-231): bộ test Định lượng chạy riêng, Kế hoạch tuần tắt – đặt rõ, không dựa mặc định.
            f.Settings["BusinessRules:MrpIncludeSafetyStock"] = "false";
            string k = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            var w = new World(f, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            await f.SeedAsync(db =>
            {
                db.UnitMeasure.AddRange(new UnitMeasure { Id = w.Kg, Code = "KG", Name = "kg", DecimalPrecision = 3 }, new UnitMeasure { Id = w.Egg, Code = "CAI", Name = "Cái", DecimalPrecision = 0 });
                db.Ingredient.AddRange(new Ingredient { Id = w.Fish, Code = "CA" + k, Name = "Cá basa", BaseUnitId = w.Kg, StandardWastePercent = 20 },
                    new Ingredient { Id = w.Sauce, Code = "TR" + k, Name = "Trứng", BaseUnitId = w.Egg });
                Guid supplier = Guid.NewGuid(), cat = Guid.NewGuid();
                db.Supplier.Add(new Supplier { Id = supplier, Code = "NCC" + k, Name = "NCC", Status = "Active" });
                db.SupplierMaterial.AddRange(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = supplier, IngredientId = w.Fish, IsPreferred = true, UnitPrice = 60000, PurchaseUomId = w.Kg },
                    new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = supplier, IngredientId = w.Sauce, IsPreferred = true, UnitPrice = 2000, PurchaseUomId = w.Egg });
                db.DishCategory.Add(new DishCategory { Id = cat, Code = "MC" + k, Name = "Món chính" });
                db.Dish.Add(new Dish { Id = w.Dish, Code = "CK" + k, Name = "Cá kho " + k, DishCategoryId = cat, Status = "Active", StandardCost = 30000, DefaultUnitId = byPiece ? w.Egg : null, StandardServingSize = size });
                db.Recipe.Add(new Recipe { Id = w.Recipe, DishId = w.Dish, VersionNo = 1, VersionCode = "V1", Status = "Locked", LockedAt = Today.AddDays(-30), IsActive = true, YieldQuantity = 100, StandardOutputQty = 100, PortionSize = size });
                db.RecipeLine.Add(new RecipeLine { Id = Guid.NewGuid(), RecipeId = w.Recipe, IngredientId = w.Fish, Quantity = 30, UnitId = w.Kg, UomId = w.Kg, ExpectedWasteRate = 25, WastePercent = 20, SequenceNo = 1, SortOrder = 1 });
                db.Shift.Add(new Shift { Id = w.Shift, Code = "TRUA", Name = "Trưa", StartTime = new TimeSpan(11, 0, 0), Status = "Active" });
                db.Warehouse.Add(new Warehouse { Id = Guid.NewGuid(), Code = "K" + k, Name = "Kho", Status = "Active" });
                db.Menu.Add(new Model.Entity.Menu { Id = w.Menu, Code = "NU" + k, Name = "Thực đơn tuần", VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = Today.Date, EffectiveTo = Today.Date.AddDays(6) });
                for (byte d = 1; d <= 7; d++)
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = w.Menu, DishId = w.Dish, MealType = "TRUA", DayOfWeek = d, SequenceNo = 1, SortOrder = 1, PortionQty = portionQty });
                }
                foreach (var (cust, loc, order, qty, name) in new[] { (w.CustA, w.LocA, w.OrderA, 200m, "Khách A"), (w.CustB, w.LocB, w.OrderB, 800m, "Khách B") })
                {
                    db.Customer.Add(new Customer { Id = cust, Code = name[^1] + k, Name = name, CIF = name[^1] + k, CustomerType = "BUSINESS", DisplayName = name, Status = "Active" });
                    db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = loc, CustomerId = cust, Code = "DG" + name[^1] + k, Name = "Xưởng " + name[^1], DeliveryWindowFrom = new TimeSpan(11, 0, 0) });
                    db.Order.Add(new Order { Id = order, OrderNumber = "DH-" + name[^1] + k, OrderNo = "DH-" + name[^1] + k, CustomerId = cust, DeliveryLocationId = loc, OrderDate = Today.Date, MealDate = Day, DeliveryDate = Day, Status = "Locked" });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = w.Menu, MealType = "TRUA", ShiftId = w.Shift, Quantity = qty, UnitPrice = 50000 });
                }
                return Task.CompletedTask;
            });
            return w;
        }

        internal static Task RequestAsync(World w, decimal size, string status = "APPROVED", decimal? portions = null, DateTime? day = null, Guid? dish = null) => w.F.SeedAsync(db =>
        {
            db.MealSpecialRequest.Add(new MealSpecialRequest
            {
                Id = Guid.NewGuid(), SubmissionId = Guid.NewGuid(), RequestType = "PORTION", WeekStart = Today.Date, MealDate = day ?? Day, MealType = "TRUA", CustomerId = w.CustA, DeliveryLocationId = w.LocA,
                DishId = dish ?? w.Dish, StandardSize = 300, RequestedSize = size, Portions = portions, Reason = "Làm ca nặng", Status = status, DecidedAt = status == "APPROVED" ? Today : null,
            });
            return Task.CompletedTask;
        });

        private static async Task<(decimal Fish, decimal Portions, JsonElement Data)> HorizonAsync(World w)
        {
            using var c = w.F.CreateAuthorizedClient();
            var data = (await c.GetResultAsync($"/api/MaterialRequirement/GetHorizon?FromDate={Day:yyyy-MM-dd}&Days=1")).Ok();
            var day = data.GetProperty("listDay")[0];
            var item = data.GetProperty("listItem").EnumerateArray().Single(i => i.GetProperty("ingredientId").GetGuid() == w.Fish);
            return (item.GetProperty("totalRequired").GetDecimal(), day.GetProperty("lockedMeals").GetDecimal(), data);
        }

        [Fact]
        public async Task Same_number_on_screen_standard_cost_and_purchase_need_for_300_and_350_grams()
        {
            var w = await SeedAsync();
            using var c = w.F.CreateAuthorizedClient();
            var p = (await c.GetResultAsync($"/api/Recipe/GetPortion?dishId={w.Dish}")).Ok();
            p.GetProperty("size").GetDecimal().Should().Be(300);
            p.GetProperty("rawWeight").GetDecimal().Should().Be(500);
            p.GetProperty("costPerServing").GetDecimal().Should().Be(30000);
            p.GetProperty("changed").GetBoolean().Should().BeFalse();
            (await HorizonAsync(w)).Fish.Should().Be(500, "1.000 suất × 500 g");

            p = (await c.GetResultAsync($"/api/Recipe/GetPortion?dishId={w.Dish}&size=350")).Ok();
            Math.Round(p.GetProperty("rawWeight").GetDecimal(), 0).Should().Be(583);
            Math.Round(p.GetProperty("costPerServing").GetDecimal(), 0).Should().Be(35000);
            p.GetProperty("currentSize").GetDecimal().Should().Be(300);
            p.GetProperty("currentRawWeight").GetDecimal().Should().Be(500);
            p.GetProperty("currentCostPerServing").GetDecimal().Should().Be(30000);
            p.GetProperty("changed").GetBoolean().Should().BeTrue();

            // Lưu → bản nháp mới; chưa áp dụng thì số mua giữ nguyên; áp dụng từ ngày kia → ngày trước giữ số cũ (AC 6).
            var saved = (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Recipe/SavePortion", new { dishId = w.Dish, size = 350 }))).Ok().GetGuid();
            (await HorizonAsync(w)).Fish.Should().Be(500);
            (await c.PostFormAsync("/api/Recipe/ApplyNow", ("Id", saved), ("EffectiveFrom", Day.AddDays(1).ToString("yyyy-MM-dd")), ("Reason", "Khách yêu cầu tăng"))).Ok();
            (await HorizonAsync(w)).Fish.Should().Be(500, "áp dụng từ ngày D: ngày trước D giữ số cũ");
            var recipe = await w.F.QueryAsync(db => db.Recipe.AsNoTracking().SingleAsync(r => r.Id == saved));
            recipe.PortionSize.Should().Be(350);
            var cost = await w.F.QueryAsync(db => db.StandardCost.AsNoTracking().SingleAsync(s => s.RecipeId == saved));
            Math.Round(cost.MaterialCost ?? 0, 0).Should().Be(35000);
            (await w.F.QueryAsync(db => db.Dish.AsNoTracking().SingleAsync(d => d.Id == w.Dish))).StandardServingSize.Should().Be(300, "chưa tới ngày áp dụng");
        }

        [Fact]
        public async Task Week_margin_puts_the_approved_extra_material_on_that_customer_only()
        {
            var w = await SeedAsync();
            using (w.F)
            {
                using var c = w.F.CreateAuthorizedClient();
                static Dictionary<Guid, (decimal Portions, decimal Cost)> ByCustomer(System.Text.Json.JsonElement d)
                    => d.GetProperty("listByCustomer").EnumerateArray().ToDictionary(x => x.GetProperty("id").GetGuid(), x => (x.GetProperty("portions").GetDecimal(), x.GetProperty("cost").GetDecimal()));
                var before = ByCustomer((await c.GetResultAsync($"/api/Menu/GetWeekMargin?WeekStart={Today:yyyy-MM-dd}")).Ok());
                await RequestAsync(w, 350m);
                var after = ByCustomer((await c.GetResultAsync($"/api/Menu/GetWeekMargin?WeekStart={Today:yyyy-MM-dd}")).Ok());
                // KHT-ALL U12 (D-230 t): 200 suất × (583,33 − 500) g × 60 ₫/g = 1.000.000 ₫ chỉ ở khách A; số suất không đổi.
                (after[w.CustA].Cost - before[w.CustA].Cost).Should().Be(1_000_000m);
                after[w.CustB].Should().Be(before[w.CustB]);
                (after[w.CustA].Portions, after[w.CustB].Portions).Should().Be((200m, 800m));
            }
        }

        [Fact]
        public async Task Week_margin_uses_the_standard_cost_in_force_on_each_meal_day()
        {
            // KHT-ALL U19 (U17): bản mới duyệt hôm nay, áp dụng từ thứ Tư → thứ Ba vẫn tính giá vốn bản cũ 30.000, thứ Tư 36.000.
            var w = await SeedAsync();
            using (w.F)
            {
                DateTime wed = Day.AddDays(1);
                Guid order = Guid.NewGuid();
                await w.F.SeedAsync(async db =>
                {
                    db.StandardCost.AddRange(
                        new StandardCost { Id = Guid.NewGuid(), DishId = w.Dish, RecipeId = w.Recipe, TotalCost = 30000, CostPerServing = 30000, EffectiveFrom = Today.Date.AddDays(-30), EffectiveTo = Day, Status = "Inactive" },
                        new StandardCost { Id = Guid.NewGuid(), DishId = w.Dish, RecipeId = w.Recipe, TotalCost = 36000, CostPerServing = 36000, EffectiveFrom = wed, Status = "Active" });
                    (await db.Dish.SingleAsync(d => d.Id == w.Dish)).StandardCost = 36000;
                    db.Order.Add(new Order { Id = order, OrderNumber = "DH-W" + order.ToString("N")[..4], OrderNo = "DH-W" + order.ToString("N")[..4], CustomerId = w.CustA, DeliveryLocationId = w.LocA, OrderDate = Today.Date, MealDate = wed, DeliveryDate = wed, Status = "Confirmed" });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = w.Menu, MealType = "TRUA", ShiftId = w.Shift, Quantity = 200, UnitPrice = 50000 });
                });
                using var c = w.F.CreateAuthorizedClient();
                var d = (await c.GetResultAsync($"/api/Menu/GetWeekMargin?WeekStart={Today:yyyy-MM-dd}")).Ok();
                var by = d.GetProperty("listByCustomer").EnumerateArray().ToDictionary(x => x.GetProperty("id").GetGuid(), x => x.GetProperty("cost").GetDecimal());
                by[w.CustA].Should().Be(200 * 30000m + 200 * 36000m);
                by[w.CustB].Should().Be(800 * 30000m);
                d.GetProperty("cost").GetDecimal().Should().Be(37_200_000m);
            }
        }

        [Fact]
        public async Task Provisional_meal_cost_uses_the_standard_cost_in_force_on_the_meal_day()
        {
            // KHT-ALL U25 (U17): giá vốn tạm tính theo giá chuẩn (Giá vốn & lãi gộp) lấy bản có hiệu lực ĐÚNG ngày ăn – thứ Ba 30.000 (bản cũ đã hết hạn), thứ Tư 36.000;
            // không truyền ngày thì như cũ (bản đang hiệu lực mới nhất).
            var w = await SeedAsync();
            using (w.F)
            {
                DateTime wed = Day.AddDays(1);
                await w.F.SeedAsync(async db =>
                {
                    db.StandardCost.AddRange(
                        new StandardCost { Id = Guid.NewGuid(), DishId = w.Dish, RecipeId = w.Recipe, TotalCost = 30000, CostPerServing = 30000, EffectiveFrom = Today.Date.AddDays(-30), EffectiveTo = Day, Status = "Inactive" },
                        new StandardCost { Id = Guid.NewGuid(), DishId = w.Dish, RecipeId = w.Recipe, TotalCost = 36000, CostPerServing = 36000, EffectiveFrom = wed, Status = "Active" });
                    (await db.Dish.SingleAsync(d => d.Id == w.Dish)).StandardCost = 36000;
                    await Task.CompletedTask;
                });
                (await w.F.QueryAsync(db => CostingRules.StandardPerPortionAsync(db, w.Dish, Day))).Should().Be(30000m);
                (await w.F.QueryAsync(db => CostingRules.StandardPerPortionAsync(db, w.Dish, wed))).Should().Be(36000m);
                (await w.F.QueryAsync(db => CostingRules.StandardPerPortionAsync(db, w.Dish))).Should().Be(36000m);
            }
        }

        [Fact]
        public async Task Approved_request_adds_material_but_never_changes_portions()
        {
            var w = await SeedAsync();
            await RequestAsync(w, 350);
            var h = await HorizonAsync(w);
            Math.Round(h.Fish, 1).Should().Be(516.7m, "310 kg chín ÷ 0,75 ÷ 0,8");
            h.Portions.Should().Be(1000, "D-230 r: 200 suất × 350 g vẫn là 200 suất");
            var demand = await w.F.QueryAsync(db => ProductionRules.DishDemandsAsync(db, Day, ["Locked"], new BusinessRulesOptions { DishPortion = new() { Enabled = true } }));
            demand.Demands.Sum(d => d.Quantity).Should().Be(1000);
            var special = await w.F.QueryAsync(db => SpecialPortions.LoadForProductionAsync(db, new BusinessRulesOptions { DishPortion = new() { Enabled = true } }, Day));
            special.Parts.Sum(p => p.Quantity).Should().Be(1000);
            special.Parts.Sum(p => p.Meals * (p.Size ?? 300m)).Should().Be(310_000m, "thành phẩm 310 kg");
        }

        [Theory]
        [InlineData("PENDING")]
        [InlineData("REJECTED")]
        [InlineData("EXPIRED")]
        [InlineData("WITHDRAWN")]
        [InlineData("SUPERSEDED")]
        public async Task Request_not_approved_keeps_the_standard(string status)
        {
            var w = await SeedAsync();
            await RequestAsync(w, 350, status);
            (await HorizonAsync(w)).Fish.Should().Be(500);
        }

        [Fact]
        public async Task Discarding_the_draft_returns_to_the_active_recipe()
        {
            var w = await SeedAsync();
            using var c = w.F.CreateAuthorizedClient();
            (await LegacyResult.ReadAsync(await c.GetAsync("/api/Recipe/GetPortionConfig"))).Ok().GetProperty("enabled").GetBoolean().Should().BeTrue();
            var saved = (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Recipe/SavePortion", new { dishId = w.Dish, size = 350 }))).Ok().GetGuid();
            (await LegacyResult.ReadAsync(await c.PostAsync("/api/Recipe/DiscardPortion?dishId=" + w.Dish, null))).Ok();
            var p = (await c.GetResultAsync($"/api/Recipe/GetPortion?dishId={w.Dish}")).Ok();
            p.GetProperty("size").GetDecimal().Should().Be(300);
            p.GetProperty("status").GetString().Should().Be("Locked");
            (await w.F.QueryAsync(db => db.RecipeLine.AsNoTracking().CountAsync(l => l.RecipeId == saved && !l.IsDeleted))).Should().Be(0);
            (await LegacyResult.ReadAsync(await c.PostAsync("/api/Recipe/DiscardPortion?dishId=" + w.Dish, null))).Code.Should().Be(400, "không còn bản nháp để bỏ");
        }

        /// <summary>AC 7 (D-230 g): nhập Excel không ghi được định lượng món, cũng không ghi được công thức của món đã khai định lượng; tắt công tắc → nhập như trước.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Excel_cannot_write_portion_or_recipe_when_switch_is_on(bool enabled)
        {
            var w = await SeedAsync(enabled);
            await using var _ = w.F;
            using var scope = w.F.Services.CreateScope();
            using var actor = scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(InMemoryApiFactory.UserId));
            var import = scope.ServiceProvider.GetRequiredService<IMasterDataImportService>();
            var dish = await w.F.QueryAsync(db => db.Dish.AsNoTracking().SingleAsync(d => d.Id == w.Dish));
            string fish = (await w.F.QueryAsync(db => db.Ingredient.AsNoTracking().SingleAsync(i => i.Id == w.Fish))).Code!;
            async Task<string> Run(string table, params string[] cells)
            {
                using var wb = new ClosedXML.Excel.XLWorkbook(new MemoryStream(import.BuildTemplate(table)!));
                var ws = wb.Worksheet("DuLieu");
                ws.Row(2).Clear();
                for (int i = 0; i < cells.Length; i++)
                {
                    ws.Cell(2, i + 1).Value = cells[i];
                }
                using var ms = new MemoryStream();
                wb.SaveAs(ms);
                var r = await import.Import(table, new MemoryStream(ms.ToArray()));
                return r.ResponseMessage + JsonSerializer.Serialize(r.Data, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            }

            string dishResult = await Run("Dish", dish.Code!, dish.Name!, (await w.F.QueryAsync(db => db.DishCategory.AsNoTracking().SingleAsync())).Name!, "350");
            string lineResult = await Run("RecipeLine", dish.Code!, fish, "50", "KG");

            var after = await w.F.QueryAsync(db => db.Dish.AsNoTracking().SingleAsync(d => d.Id == w.Dish));
            int recipes = await w.F.QueryAsync(db => db.Recipe.CountAsync(r => r.DishId == w.Dish && !r.IsDeleted));
            if (enabled)
            {
                dishResult.Should().Contain(ConstantHelper.Message.DishPortionInRecipe);
                lineResult.Should().Contain(string.Format(ConstantHelper.Message.DishPortionExcel, dish.Code));
                after.StandardPortion.Should().Be(dish.StandardPortion);
                recipes.Should().Be(1);
            }
            else
            {
                after.StandardPortion.Should().Be(350);
                lineResult.Should().NotContain(string.Format(ConstantHelper.Message.DishPortionExcel, dish.Code));
            }
        }

        [Fact]
        public async Task Switch_off_ignores_requests_and_blocks_saving()
        {
            var w = await SeedAsync(enabled: false);
            await RequestAsync(w, 350);
            (await HorizonAsync(w)).Fish.Should().Be(500);
            using var c = w.F.CreateAuthorizedClient();
            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Recipe/SavePortion", new { dishId = w.Dish, size = 350 }))).Fail("Chưa bật");
        }

        [Fact]
        public async Task Part_of_the_meals_and_dish_gone()
        {
            var w = await SeedAsync();
            await RequestAsync(w, 350, portions: 50);
            Math.Round((await HorizonAsync(w)).Fish, 2).Should().Be(Math.Round((50 * 350m + 950 * 300m) / 1000m / 0.75m / 0.8m, 2));
            await RequestAsync(w, 400, dish: Guid.NewGuid());
            var h = await HorizonAsync(w);
            h.Data.GetRawText().Should().Contain("không còn trong bữa", "món đã đổi → không áp, có báo");
        }

        [Fact]
        public async Task Dish_by_piece_with_two_per_meal_grows_by_half_when_three_are_requested()
        {
            // Bánh mì: công thức ghi 2 cái / suất (30 kg cho 100 suất), thực đơn PortionQty = 2 → 1.000 suất cần đúng 1.000 suất × 2 cái, không phải 4 cái.
            var w = await SeedAsync(portionQty: 2, byPiece: true, size: 2);
            var before = await HorizonAsync(w);
            before.Fish.Should().Be(500);
            await RequestAsync(w, 3);
            var after = await HorizonAsync(w);
            after.Fish.Should().Be(500 + 200 * 0.5m * 0.5m, "200 suất từ 2 lên 3 cái = thêm đúng 50 % nguyên liệu của 200 suất");
            after.Portions.Should().Be(1000);
        }

        [Fact]
        public async Task Released_order_carries_extra_material_and_later_requests_do_not_change_it()
        {
            var w = await SeedAsync();
            await RequestAsync(w, 350);
            Guid plan = Guid.NewGuid();
            await w.F.SeedAsync(db =>
            {
                db.ProductionPlan.Add(new ProductionPlan { Id = plan, PlanNumber = "KH-DLM", PlanNo = "KH-DLM", ProductionDate = Day, PlanDate = Day, Status = "Approved" });
                db.ProductionPlanLine.Add(new ProductionPlanLine { Id = Guid.NewGuid(), ProductionPlanId = plan, DishId = w.Dish, PlannedQuantity = 1000, PlannedQty = 1000, Status = "Draft" });
                return Task.CompletedTask;
            });
            using var c = w.F.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/ProductionPlan/Release", ("Id", plan))).Ok();
            var rules = new BusinessRulesOptions { DishPortion = new() { Enabled = true } };
            var order = await w.F.QueryAsync(db => db.ProductionOrder.AsNoTracking().SingleAsync(o => o.ProductionPlanId == plan));
            order.PlannedQty.Should().Be(1000);
            var needs = await w.F.QueryAsync(db => ReservationRules.OrderNeedsAsync(db, order, rules));
            Math.Round(needs.Single().Quantity, 1).Should().Be(516.7m);
            var batches = await w.F.QueryAsync(db => db.ProductionBatch.AsNoTracking().Where(b => b.ProductionOrderId == order.Id).ToListAsync());
            batches.Sum(b => b.PlannedQuantity).Should().Be(1000);
            var materials = await w.F.QueryAsync(db => ProductionRules.MaterialsAsync(db, order, batches[0], rules));
            materials.Single().QuantityPerServing.Should().Be(0.3m, "màn bếp vẫn hiện định lượng chuẩn 1 suất");
            await RequestAsync(w, 400);
            var again = await w.F.QueryAsync(db => db.ProductionOrder.AsNoTracking().SingleAsync(o => o.Id == order.Id));
            again.RecipeSnapshotJson.Should().Be(order.RecipeSnapshotJson, "ngày đã phát hành giữ số cũ");
        }
    }
}
