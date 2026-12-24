using AppDelicare.Model.Entity;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AppDelicare.Tests.Import.MasterImportKit;
using static AppDelicare.Tests.Import.MasterImportLoadTests;

namespace AppDelicare.Tests.Import
{
    /// <summary>NAP-1.4: đợt 3 – giá NCC, món, công thức khóa, khách, hợp đồng Hiệu lực (AC 1, 5, 6).</summary>
    public class MasterImportLinkedTests
    {
        private static void Tick(MasterImportKit k) => k.Factory.Clock.FixedNow = k.Factory.Clock.Now.AddMinutes(1);

        /// <summary>Tải tệp đợt 3, ghi lý do mọi số khác thường, gửi duyệt, người khác duyệt.</summary>
        internal static async Task<System.Text.Json.JsonElement> ApproveAsync(MasterImportKit k, HttpClient importer, HttpClient approver, MasterImportBook book)
        {
            Tick(k);
            var b = await CheckAsync(importer, book);
            Int(b, "wave").Should().Be(3);
            Int(b, "errorCount").Should().Be(0, string.Join("\n", await RowsAsync(importer, Id(b), "ERROR")));
            foreach (var w in await RowsAsync(importer, Id(b), "WARN"))
            {
                (await importer.PostFormAsync("/api/MasterImport/Confirm", ("BatchId", Id(b)), ("Key", w.GetProperty("key").GetString()!), ("Reason", "[DEMO] đã hỏi bộ phận"))).Ok();
            }
            Tick(k);
            (await importer.PostFormAsync("/api/MasterImport/Submit", ("BatchId", Id(b)))).Ok();
            Tick(k);
            var r = await approver.PostFormAsync("/api/MasterImport/Approve", ("BatchId", Id(b)), ("BackedUp", true));
            r.Ok().GetProperty("loaded").GetBoolean().Should().BeTrue(r.Message);
            (await approver.PostFormAsync("/api/MasterImport/Approve", ("BatchId", Id(b)), ("BackedUp", true))).Fail("đã nạp xong");
            return r.Data;
        }

        [Theory, InlineData("OFF"), InlineData("MEASURE"), InlineData("FULL")]
        public async Task Wave_3_is_ready_to_run_and_prep_waste_counts_once(string prep)
        {
            using var k = new MasterImportKit(true, ("BusinessRules:Prep:Mode", prep));
            using var it = await k.UserAsync("it", ["sys-import"]);
            using var coo = await k.UserAsync("coo", [], "sys-import"); // người duyệt không cần quyền Nhập từng màn
            using var admin = k.Admin();
            await SeedCompanyAsync(k);
            await LoadAsync(k, it, new MasterImportBook().Wave1(), 1);
            await LoadAsync(k, it, new MasterImportBook().Wave2(), 2);
            var done = await ApproveAsync(k, it, coo, new MasterImportBook().Wave3());
            Int(done, "inserted").Should().Be(16);
            string.Join(" ", done.GetProperty("listNote").EnumerateArray()).Should().Contain("NV002", "nhân viên chưa có tài khoản nên chưa gán phụ trách");

            var (customer, recipe, raw, dish) = await k.Factory.QueryAsync(async db =>
            {
                var it1 = await db.User.SingleAsync(u => u.UserName == "coo");
                var d = await db.Dish.SingleAsync(x => x.Code == "MON001");
                var r = await db.Recipe.SingleAsync(x => x.DishId == d.Id);
                (r.Status, r.IsActive, r.VersionNo, r.LockedBy, r.StandardOutputQty).Should().Be(("Locked", true, 1, it1.Id, 100m));
                r.SnapshotJson.Should().NotBeNullOrEmpty();
                (await db.StandardCost.CountAsync(s => s.DishId == d.Id && s.Status == "Active")).Should().Be(1);
                d.StandardCost.Should().BeGreaterThan(0);
                var root = await db.Ingredient.SingleAsync(x => x.Code == "MLOP5.4B");
                var form = await db.Ingredient.SingleAsync(x => x.SourceIngredientId == root.Id);
                var line = await db.RecipeLine.SingleAsync(l => l.RecipeId == r.Id && l.SortOrder == 1);
                (line.IngredientId, line.WastePercent, line.Quantity).Should().Be((prep == "OFF" ? root.Id : form.Id, 15m, 12m), "OFF trỏ mã thô, bật sơ chế trỏ mã Đã sơ chế");

                var c = await db.Customer.SingleAsync(x => x.Code == "KH001");
                (c.CustomerType, c.TaxCode, c.UserAssignId).Should().Be(("BUSINESS", "0200000001", (Guid?)null), "không gán người duyệt làm nhân viên phụ trách");
                var person = await db.Customer.SingleAsync(x => x.Code == "KH002");
                (person.IdentityNumber, person.TaxCode).Should().Be(("001090000001", (string)null!));
                var contact = await db.CustomerContact.SingleAsync(x => x.CustomerId == c.Id);
                (contact.IsPrimary, contact.Phone).Should().Be((true, "0930000001"));
                contact.Roles.Should().Contain("LEGAL_REP").And.Contain("CONTACT").And.NotContain("OWNER");
                var place = await db.CustomerDeliveryLocation.SingleAsync(x => x.CustomerId == c.Id);
                (place.Code, place.IsDefault, place.DeliveryWindowFrom).Should().Be(("DG001", true, new TimeSpan(10, 30, 0)));
                var contract = await db.Contract.SingleAsync(x => x.CustomerId == c.Id);
                contract.Status.Should().Be("Active");
                (await db.ContractMeal.Where(m => m.ContractId == contract.Id).OrderBy(m => m.UnitPrice).Select(m => m.MealType + m.UnitPrice).ToListAsync()).Should().HaveCount(2);
                (await db.ContractMeal.AllAsync(m => m.Status == "Active")).Should().BeTrue();
                return (c.Id, r.Id, root.Id, d.Id);
            });

            // AC 6: mua thùng 24 chai giá 720.000 đ → 30.000 đ / chai; 100 suất dùng 2 chai.
            var goLive = MasterImportBook.GoLive;
            using (var scope = k.Factory.Services.CreateScope())
            {
                var cost = await scope.ServiceProvider.GetRequiredService<IRecipeService>().CalculateCostAsync(recipe, 1000, goLive);
                cost!.Complete.Should().BeTrue("mọi nguyên liệu có giá ngày 28/12");
                var bottle = cost.ListLine.Single(l => l.IngredientId != raw && l.PrepWastePercent is null or 0);
                (bottle.GrossQuantity, bottle.Amount).Should().Be((2m, 60000m), "từng dòng tính trên 100 suất chuẩn");
                // (12 / 0,85 × 20.000 + 2 × 30.000) × 10
                cost.TotalMaterialCost.Should().BeApproximately(3423529.41m, 10m);
            }

            // AC 5: 12 kg tinh / 100 suất, hao hụt sơ chế 15 % → 1.000 suất mua 141,18 kg ở cả ba chế độ.
            var serve = goLive.AddDays(1);
            var menu = Guid.NewGuid();
            await k.Factory.SeedAsync(async db =>
            {
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "TD-1", Name = "[DEMO] Thực đơn", VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = goLive });
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish, MealType = "TRUA", DayOfWeek = (int)serve.DayOfWeek, SequenceNo = 1 });
                db.MenuAssignment.Add(new MenuAssignment { Id = Guid.NewGuid(), CustomerId = customer, MenuId = menu, MealType = "TRUA", EffectiveFrom = goLive, Status = "Active" });
                var order = Guid.NewGuid();
                db.Order.Add(new Order { Id = order, OrderNumber = "DH-1", OrderNo = "DH-1", CustomerId = customer, OrderDate = goLive, MealDate = serve, DeliveryDate = serve, Status = "Confirmed", TotalQuantity = 1000 });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = menu, MealType = "TRUA", Quantity = 1000 });
                await Task.CompletedTask;
            });
            var warehouse = await k.Factory.QueryAsync(db => db.Warehouse.Where(w => w.Code == "KHO01").Select(w => w.Id).SingleAsync());
            var plan = (await admin.GetResultAsync($"/api/MaterialRequirement/GetHorizon?FromDate={serve:yyyy-MM-dd}&Days=1&WarehouseId={warehouse}")).Ok();
            var items = plan.GetProperty("listItem").EnumerateArray().ToList();
            var potato = items.Where(i => i.GetProperty("ingredientName").GetString()!.Contains("Khoai tây")).Should().ContainSingle().Subject;
            potato.GetProperty("ingredientId").GetGuid().Should().Be(raw, "mua luôn là mã thô");
            Math.Round(potato.GetProperty("listDay").EnumerateArray().Single().GetProperty("required").GetDecimal(), 2).Should().Be(141.18m);
            Math.Round(potato.GetProperty("totalShortage").GetDecimal(), 2).Should().Be(146.18m, "cộng 5 kg tồn an toàn khai ở bảng 12, kho đang trống");

            // AC 1: nạp lại cùng tệp → 0 thêm, 0 sửa.
            Tick(k);
            var again = await CheckAsync(it, new MasterImportBook().Wave3());
            (Int(again, "errorCount"), Int(again, "addCount"), Int(again, "editCount")).Should().Be((0, 0, 0), string.Join("\n", (await RowsAsync(it, Id(again), "EDIT")).Concat(await RowsAsync(it, Id(again), "ERROR")).Concat(await RowsAsync(it, Id(again), "ADD"))));
        }

        [Fact]
        public async Task Reload_makes_new_recipe_version_new_price_row_and_keeps_other_contacts()
        {
            using var k = new MasterImportKit();
            using var it = await k.UserAsync("it", ["sys-import"]);
            using var coo = await k.UserAsync("coo", [], "sys-import");
            await SeedCompanyAsync(k);
            await LoadAsync(k, it, new MasterImportBook().Wave1(), 1);
            await LoadAsync(k, it, new MasterImportBook().Wave2(), 2);
            await ApproveAsync(k, it, coo, new MasterImportBook().Wave3());

            // Đổi định lượng một dòng, giá mới từ 28/12, thêm một liên hệ và một điểm giao thành mặc định.
            var file = new MasterImportBook().Wave3().Set("16", 0, "Lượng tinh / 100 suất", 11).Set("13", 0, "Đơn giá chưa VAT (đ)", 21000).Set("13", 0, "Áp dụng từ", MasterImportBook.GoLive).Set("19", 0, "Mặc định", "Không")
                .Add("18", "KH001", "[DEMO] Người Hai", "Kế toán", "0930000002", null, "Không", "Không", "Có", "Không")
                .Add("19", "KH001", "DG002", "[DEMO] Căng tin B", "[DEMO] Cổng 2", "[DEMO] Người Hai", "0930000002", null, null, 10.5, 106.5, "Có");
            await ApproveAsync(k, it, coo, file);
            await k.Factory.QueryAsync(async db =>
            {
                var d = await db.Dish.SingleAsync(x => x.Code == "MON001");
                var versions = await db.Recipe.Where(x => x.DishId == d.Id).OrderBy(x => x.VersionNo).ToListAsync();
                versions.Select(v => (v.VersionNo, v.Status, v.IsActive)).Should().Equal((1, "Obsolete", false), (2, "Locked", true));
                (await db.RecipeLine.Where(l => l.RecipeId == versions[1].Id).OrderBy(l => l.SortOrder).Select(l => l.Quantity).ToListAsync()).Should().Equal(11m, 2m);
                var other = await db.Dish.SingleAsync(x => x.Code == "MON031");
                (await db.Recipe.CountAsync(x => x.DishId == other.Id)).Should().Be(1, "món không đổi giữ phiên bản cũ");
                var potato = await db.Ingredient.SingleAsync(x => x.Code == "MLOP5.4B");
                var prices = await db.SupplierMaterial.Where(x => x.IngredientId == potato.Id).OrderBy(x => x.EffectiveFrom).ToListAsync();
                prices.Select(p => (p.UnitPrice, p.EffectiveTo)).Should().Equal((20000m, MasterImportBook.GoLive.AddDays(-1)), (21000m, null));
                (await db.CustomerContact.CountAsync(x => !x.IsDeleted)).Should().Be(2);
                var places = await db.CustomerDeliveryLocation.Where(x => !x.IsDeleted).OrderBy(x => x.Code).ToListAsync();
                places.Select(p => (p.Code, p.IsDefault, p.Latitude)).Should().Equal(("DG001", false, null), ("DG002", true, 10.5m));
                (await db.Contract.CountAsync()).Should().Be(1);
                return 0;
            });
        }

        [Fact]
        public async Task Ac10_with_initial_load_off_catalogs_and_customers_load_but_the_rest_is_refused()
        {
            using var k = new MasterImportKit(false);
            using var admin = k.Admin();
            await SeedCompanyAsync(k);
            await LoadAsync(k, admin, new MasterImportBook().Wave1(), 1);
            await LoadAsync(k, admin, new MasterImportBook().Wave2(), 2);
            Tick(k);
            foreach (string table in new[] { "13", "16", "20", "22", "23" })
            {
                var book = new MasterImportBook().All();
                foreach (var t in Services.Implement.MasterImportSchema.Tables.Where(t => t.Code != table)) book.Remove(t.Code);
                (await LegacyResult.ReadAsync(await UploadAsync(admin, book.Bytes()))).Fail("nạp lần đầu");
            }
            var customers = new MasterImportBook().Wave3().Remove("13").Remove("15").Remove("16").Remove("20").Remove("21");
            await LoadAsync(k, admin, customers, 3);
            (await k.Factory.QueryAsync(db => db.Customer.CountAsync())).Should().Be(2);
            (await k.Factory.QueryAsync(db => db.Contract.CountAsync())).Should().Be(0);
        }
    }
}
