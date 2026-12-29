using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Integration.PurchaseSlipTestHelpers;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// MUA-01 (PM-261223-0001: 10.431 lọ sa tế): công thức đã khóa "Sa tế 100 Lọ / 100 suất" ở món nhiều dòng đi thẳng vào phiếu mua mà không ai được báo.
    /// Kiểm: bảng thiếu, trang Lập phiếu, chi tiết phiếu, hộp duyệt đều nêu món + định lượng / suất + ngưỡng; duyệt không lý do bị từ chối ở mọi đường;
    /// phiếu bình thường không thêm bước nào.
    /// </summary>
    public class Mua01PortionToSlipTests
    {
        private static readonly DateTime Today = new(2027, 3, 1); // Thứ Hai
        private static readonly DateTime D2 = Today.AddDays(2), D3 = Today.AddDays(3);

        private sealed record Setup(Guid Lo, Guid Kg, Guid Sate, Guid Fish, Guid SupSate, Guid SupFish);

        /// <summary>Món "Cá basa rim sa tế": cá 8 kg + sa tế <paramref name="sateQty"/> lọ / 100 suất; mỗi ngày một đơn Đã chốt 10.000 suất.</summary>
        private static async Task<Setup> SeedAsync(InMemoryApiFactory f, decimal sateQty, params DateTime[] days)
        {
            var s = new Setup(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            await f.SeedAsync(db =>
            {
                Guid dish = Guid.NewGuid(), menu = Guid.NewGuid(), customer = Guid.NewGuid();
                db.Warehouse.Add(new Warehouse { Id = Guid.NewGuid(), Code = "MUA01", Name = "Kho MUA01", Status = "Active" });
                db.UnitMeasure.AddRange(new UnitMeasure { Id = s.Lo, Code = "LO", Name = "lọ", DecimalPrecision = 0 }, new UnitMeasure { Id = s.Kg, Code = "KG", Name = "kg", DecimalPrecision = 3 });
                db.Ingredient.AddRange(new Ingredient { Id = s.Sate, Code = "SATE", Name = "Sa tế", BaseUnitId = s.Lo }, new Ingredient { Id = s.Fish, Code = "CABASA", Name = "Cá basa", BaseUnitId = s.Kg });
                db.Dish.Add(new Dish { Id = dish, Code = "MON-0087", Name = "Cá basa rim sa tế" });
                db.Recipe.Add(new Recipe
                {
                    Id = Guid.NewGuid(), DishId = dish, VersionNo = 1, VersionCode = "V1", Status = "Locked", IsActive = true, StandardOutputQty = 100, EffectiveFrom = new DateTime(2027, 1, 1), LockedAt = new DateTime(2027, 1, 1),
                    SnapshotJson = JsonSerializer.Serialize(new[] { new { IngredientId = s.Fish, Quantity = 8m, UnitId = s.Kg, SequenceNo = 1 }, new { IngredientId = s.Sate, Quantity = sateQty, UnitId = s.Lo, SequenceNo = 2 } }),
                });
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "TD-MUA01", Name = "Thực đơn", VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = new DateTime(2027, 1, 1) });
                db.Customer.Add(new Customer { Id = customer, Code = "KH-MUA01", Name = "Khách", CIF = "KH-MUA01", CustomerType = "FACTORY", DisplayName = "Khách", Status = "Active" });
                db.MenuAssignment.Add(new MenuAssignment { Id = Guid.NewGuid(), CustomerId = customer, MenuId = menu, MealType = "TRUA", EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active" });
                foreach (var day in days)
                {
                    Guid order = Guid.NewGuid();
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish, MealType = "TRUA", DayOfWeek = (int)day.DayOfWeek, SequenceNo = 1 });
                    db.Order.Add(new Order { Id = order, OrderNumber = $"DH-{day:ddMM}", OrderNo = $"DH-{day:ddMM}", CustomerId = customer, OrderDate = Today, MealDate = day, DeliveryDate = day, Status = "Locked", TotalQuantity = 10_000 });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = menu, MealType = "TRUA", Quantity = 10_000 });
                }
                foreach (var (sup, ing, unit, name) in new[] { (s.SupSate, s.Sate, s.Lo, "NCC gia vị"), (s.SupFish, s.Fish, s.Kg, "NCC cá") })
                {
                    db.Supplier.Add(new Supplier { Id = sup, Code = name, Name = name, Status = "Active" });
                    db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = sup, IngredientId = ing, IsPreferred = true, UnitPrice = 100, PurchaseUomId = unit, LeadTimeDays = 1, EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active" });
                }
                return Task.CompletedTask;
            });
            return s;
        }

        private static InMemoryApiFactory NewFactory()
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(10);
            return f;
        }

        private static async Task<Guid> ApprovalIdAsync(InMemoryApiFactory f, Guid slip)
            => (await f.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessId == slip))).Id;

        [Fact]
        public async Task Abnormal_portion_is_named_on_shortage_draft_slip_and_approval()
        {
            using var f = NewFactory();
            var s = await SeedAsync(f, 100m, D2);
            using var c = f.CreateAuthorizedClient();
            const string text = "Cá basa rim sa tế: Sa tế 1 lọ / suất, thường ≤ 0,2";

            var gap = (await c.GetResultAsync($"/api/PurchasePlan/GetMaterialShortage?FromDate={D2:yyyy-MM-dd}&ToDate={D2:yyyy-MM-dd}")).Ok();
            var items = gap.GetProperty("listItem").EnumerateArray().ToList();
            items.Single(i => i.GetProperty("ingredientId").GetGuid() == s.Sate).GetProperty("portionWarning").GetString().Should().Contain(text);
            items.Single(i => i.GetProperty("ingredientId").GetGuid() == s.Fish).GetProperty("portionWarning").ValueKind.Should().Be(JsonValueKind.Null);

            var draft = (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/PurchasePlan/GetSlipDraft", new { scope = "ALL" }))).Ok();
            var line = draft.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientId").GetGuid() == s.Sate);
            line.GetProperty("quantity").GetDecimal().Should().Be(10_000m, "tái hiện: 1 lọ × 10.000 suất – hệ thống không tự sửa số");
            line.GetProperty("portionWarning").GetString().Should().Contain(text);

            var created = await c.CreateSlipAsyncRaw(new SlipLine(s.Sate, D2, 10_000m, s.Lo, s.SupSate), new SlipLine(s.Fish, D2, 800m, s.Kg, s.SupFish));
            created.Message.Should().Contain(text);
            var detail = (await c.GetResultAsync($"/api/PurchaseRequest/GetSlip?id={created.Ok().SlipId()}")).Ok();
            detail.GetProperty("listWarning").EnumerateArray().Select(x => x.GetString()).Should().Contain(w => w!.Contains(text));
            var groups = detail.Groups();
            groups.Single(g => g.GetProperty("supplierId").GetGuid() == s.SupSate).GetProperty("listReasonLine").EnumerateArray().Should().ContainSingle(x => x.GetString()!.Contains(text));
            groups.Single(g => g.GetProperty("supplierId").GetGuid() == s.SupFish).GetProperty("listReasonLine").GetArrayLength().Should().Be(0);
            var summary = (await c.GetResultAsync($"/api/ApprovalRequest/GetDetail?id={await ApprovalIdAsync(f, created.Data.SlipId())}")).Ok().GetProperty("summary");
            summary.GetProperty("flags").EnumerateArray().Select(x => x.GetProperty("text").GetString()).Should().Contain(t => t!.Contains(text));
            summary.GetProperty("listReasonLine").EnumerateArray().Should().ContainSingle(x => x.GetString()!.Contains(text));
        }

        [Fact]
        public async Task Approving_abnormal_line_without_reason_is_refused_on_every_path()
        {
            using var f = NewFactory();
            var s = await SeedAsync(f, 100m, D2, D3);
            using var c = f.CreateAuthorizedClient();
            var slip = await c.CreateSlipAsync(new SlipLine(s.Sate, D2, 10_000m, s.Lo, s.SupSate), new SlipLine(s.Sate, D3, 10_000m, s.Lo, s.SupSate), new SlipLine(s.Fish, D2, 800m, s.Kg, s.SupFish));
            Guid id = slip.SlipId(), approval = await ApprovalIdAsync(f, id);
            string sate2 = slip.Groups().Single(g => g.GetProperty("supplierId").GetGuid() == s.SupSate && g.GetProperty("date").GetDateTime() == D2).GetProperty("key").GetString()!;
            string fish = slip.Groups().Single(g => g.GetProperty("supplierId").GetGuid() == s.SupFish).GetProperty("key").GetString()!;

            (await c.DecideSlipAsync(id, true)).Fail("lý do");                       // Duyệt tất cả
            (await c.DecideSlipAsync(id, true, [sate2])).Fail("lý do");              // Duyệt phần đã chọn
            (await c.DecideSlipAsync(id, true, [sate2], "  a ")).Fail("lý do");      // lý do quá ngắn
            (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", approval), ("Approve", true))).Fail("lý do");  // Phê duyệt
            (await c.PostFormAsync("/api/PurchaseRequest/Approve", ("Id", id))).Fail("lý do");                          // đường cũ
            var bulk = await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/ApprovalRequest/DecideBulk", new { listId = new[] { approval }, approve = true, acknowledgeWarnings = true }));
            bulk.ListData[0].GetProperty("ok").GetBoolean().Should().BeFalse("hàng loạt, dù đã tích đã xem");
            bulk.ListData[0].GetProperty("message").GetString().Should().Contain("lý do");
            (await f.QueryAsync(db => db.PurchaseRequest.AsNoTracking().SingleAsync(p => p.Id == id))).Status.Should().Be("PendingApproval");
            (await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().CountAsync(p => p.Status == "Approved"))).Should().Be(0);

            (await c.DecideSlipAsync(id, true, [fish])).Ok();                        // nhóm bình thường không cần lý do
            (await c.DecideSlipAsync(id, true, [sate2], "Bếp trưởng xác nhận mua dự trữ")).Ok();
            (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", approval), ("Approve", true), ("Note", "Đã hỏi lại bếp"))).Ok();
            var pr = await f.QueryAsync(db => db.PurchaseRequest.AsNoTracking().SingleAsync(p => p.Id == id));
            pr.Status.Should().Be("Approved");
            pr.Note.Should().Contain("Bếp trưởng xác nhận mua dự trữ").And.Contain("Đã hỏi lại bếp");
        }

        [Fact]
        public async Task Normal_slip_is_approved_without_reason_and_without_warning()
        {
            using var f = NewFactory();
            var s = await SeedAsync(f, 1m, D2); // 1 lọ / 100 suất
            using var c = f.CreateAuthorizedClient();
            var slip = await c.CreateSlipAsync(new SlipLine(s.Sate, D2, 100m, s.Lo, s.SupSate), new SlipLine(s.Fish, D2, 800m, s.Kg, s.SupFish));
            slip.GetProperty("listWarning").GetArrayLength().Should().Be(0);
            slip.Groups().SelectMany(g => g.GetProperty("listReasonLine").EnumerateArray()).Should().BeEmpty();
            (await c.DecideSlipAsync(slip.SlipId(), true)).Ok();
        }

        [Fact]
        public async Task Line_amount_many_times_history_needs_reason_and_is_not_auto_approved()
        {
            using var f = NewFactory();
            f.Settings["BusinessRules:PurchaseSlipAutoApproveMaxAmount"] = "999999999";
            var s = await SeedAsync(f, 1m, D2);
            using var c = f.CreateAuthorizedClient();
            (await c.CreateSlipAsync(new SlipLine(s.Fish, D2, 10m, s.Kg, s.SupFish))).GetProperty("slip").GetProperty("status").GetString().Should().Be("APPROVED", "phiếu bình thường dưới ngưỡng vẫn tự duyệt");
            var big = await c.CreateSlipAsync(new SlipLine(s.Fish, D3, 100m, s.Kg, s.SupFish)); // gấp 10 lần
            big.GetProperty("slip").GetProperty("status").GetString().Should().Be("PENDING", "dòng bất thường không được tự duyệt");
            var no = await c.DecideSlipAsync(big.SlipId(), true);
            no.Fail("lý do");
            no.Message.Should().Contain("gấp 10 lần").And.Contain("kiểm tra định lượng công thức, đơn vị và giá");
            (await c.DecideSlipAsync(big.SlipId(), true, null, "Mua cho tiệc")).Ok();
        }
    }
}
