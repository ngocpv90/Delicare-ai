using System.Text.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Implement.PurchasePlan;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// UI-6.51 (D-137) – kế hoạch mua tự động → PM-1 (D-180): job / "Tính lại" CHỈ TÍNH + NHẮC, Mua hàng lập phiếu mua (gợi ý NCC, chia NCC, thay thế giữ). Hôm nay (đồng hồ test) = thứ Hai 01/03/2027 10:00. Món 100 suất / ngày, công thức 10 kg / 100 suất.
    /// NCC giao 1 ngày + đệm 1 ngày → ngày cần 03/03 phải đặt hôm nay; 04/03 chưa tới hạn.
    /// (a) job lập đề nghị đúng ngày đến hạn, chạy 2 lần không trùng; Calculate trừ đề nghị đang mở;
    /// (b) thay thế theo giá dùng được: rẻ hơn 8,5% → 50%; 3% → giữ chuẩn; khách chỉ dùng chuẩn không bị thay; NCC thay thế không đạt → giữ chuẩn; sản xuất áp đúng tỷ lệ đã mua;
    /// (c) chia NCC 60/40 bù lệch lũy kế trong ±15; dưới mức tối thiểu dồn NCC khác; NCC bị loại chia lại; tổng tỷ lệ ≠ 100 → lỗi; lập 2 PO;
    /// (d) duyệt theo rủi ro: đúng định mức tự duyệt + tự PO; vượt → 1 cấp; ≥ ngưỡng GĐ → 2 cấp; đề nghị lập tay vẫn 2 cấp;
    /// (e) gửi NCC: không kênh → chờ gửi tay; kênh LOG → đã gửi.
    /// </summary>
    public class PurchasePlanUi651Tests
    {
        private static readonly DateTime Today = new(2027, 3, 1);
        private static readonly DateTime Need = Today.AddDays(2);

        private sealed class World
        {
            public Guid Kg = Guid.NewGuid(), Dish = Guid.NewGuid(), Menu = Guid.NewGuid(), CustomerA = Guid.NewGuid(), CustomerB = Guid.NewGuid();
            public Guid Vai = Guid.NewGuid(), Mong = Guid.NewGuid(), SupVai = Guid.NewGuid(), SupMong = Guid.NewGuid(), SupVai2 = Guid.NewGuid();
        }

        private static async Task<(InMemoryApiFactory F, World W)> SetupAsync(decimal vaiPrice = 128_000m, decimal? mongPrice = 112_000m, int mongLead = 1, bool substitute = true,
            decimal customerBMeals = 0m, bool customerBStandardOnly = false, params (string, string?)[] settings)
        {
            var f = new InMemoryApiFactory();
            foreach (var (k, v) in settings)
            {
                f.Settings[k] = v;
            }
            f.Clock.FixedNow = Today.AddHours(10);
            f.CreateAuthorizedClient().Dispose(); // tạo admin test
            var w = new World();
            static int DayOf(DateTime d) => d.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)d.DayOfWeek;
            await f.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = w.Kg, Code = "KG", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = w.Vai, Code = "NL-VAI", Name = "Thịt lợn vai", BaseUnitId = w.Kg, PurchaseUomId = w.Kg });
                db.Ingredient.Add(new Ingredient { Id = w.Mong, Code = "NL-MONG", Name = "Thịt lợn mông", BaseUnitId = w.Kg, PurchaseUomId = w.Kg });
                db.Dish.Add(new Dish { Id = w.Dish, Code = "M-KT", Name = "Thịt kho tàu" });
                var lines = new List<object> { new { IngredientId = w.Vai, Quantity = 10m, UnitId = w.Kg, WastePercent = 8m, SequenceNo = 1, SubstituteGroup = substitute ? "THIT" : null } };
                if (substitute)
                {
                    lines.Add(new { IngredientId = w.Mong, Quantity = 0m, UnitId = w.Kg, WastePercent = 12m, SequenceNo = 2, SubstituteGroup = "THIT", MaxSharePct = 50m });
                }
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = w.Dish, VersionNo = 1, Status = "Locked", IsActive = true, StandardOutputQty = 100, EffectiveFrom = new DateTime(2027, 1, 1),
                    LockedAt = new DateTime(2027, 1, 1), SnapshotJson = JsonSerializer.Serialize(lines) });
                db.Menu.Add(new Model.Entity.Menu { Id = w.Menu, Code = "TD-651", Name = "Thực đơn 651", VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = new DateTime(2027, 1, 1) });
                for (int i = 1; i <= 7; i++)
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = w.Menu, DishId = w.Dish, MealType = "TRUA", DayOfWeek = i, SequenceNo = 1 });
                }
                foreach (var (cust, meals) in new[] { (w.CustomerA, 100m), (w.CustomerB, customerBMeals) }.Where(x => x.Item2 > 0))
                {
                    db.Customer.Add(new Customer { Id = cust, Code = "K" + cust.ToString("N")[..4], Name = "Khách " + cust.ToString("N")[..4], CIF = cust.ToString("N")[..8], DisplayName = "Khách", CustomerType = "FACTORY", Status = "Active" });
                    Guid order = Guid.NewGuid();
                    db.Order.Add(new Order { Id = order, OrderNumber = "DH-" + order.ToString("N")[..6], CustomerId = cust, OrderDate = Today, MealDate = Need, DeliveryDate = Need, Status = "Locked", TotalQuantity = meals });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = w.Menu, MealType = "TRUA", Quantity = meals });
                }
                if (customerBStandardOnly)
                {
                    db.Contract.Add(new Contract { Id = Guid.NewGuid(), CustomerId = w.CustomerB, ContractNumber = "HD-STD", EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active", StandardIngredientOnly = true });
                }
                db.Supplier.Add(new Supplier { Id = w.SupVai, Code = "NCC-HN", Name = "Thịt sạch Hà Nội", Status = "Active" });
                db.Supplier.Add(new Supplier { Id = w.SupMong, Code = "NCC-HY", Name = "Thịt sạch Hưng Yên", Status = "Active" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = w.SupVai, IngredientId = w.Vai, IsPreferred = true, UnitPrice = vaiPrice, PurchaseUomId = w.Kg, LeadTimeDays = 1, EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active" });
                if (mongPrice != null)
                {
                    db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = w.SupMong, IngredientId = w.Mong, IsPreferred = true, UnitPrice = mongPrice, PurchaseUomId = w.Kg, LeadTimeDays = mongLead, EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active" });
                }
                return Task.CompletedTask;
            });
            return (f, w);
        }

        private static async Task<T> AsSystemAsync<T>(InMemoryApiFactory f, Func<IServiceProvider, Task<T>> run)
        {
            using var scope = f.Services.CreateScope();
            using var actor = scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(InMemoryApiFactory.UserId));
            return await run(scope.ServiceProvider);
        }

        private static Task<PurchasePlanRunResultModel> RunJobAsync(InMemoryApiFactory f) => AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().RunJobAsync(true));

        private static Task<MaterialHorizonModel> HorizonAsync(InMemoryApiFactory f)
            => AsSystemAsync(f, async sp => (await sp.GetRequiredService<IMaterialRequirementService>().PlanHorizonAsync(new MaterialHorizonRequest())).Model!);

        // ---------------------------------------------------------------- (a)

        [Fact]
        public async Task Job_only_computes_and_reminds_never_creates_request_or_order()
        {
            // PM-1 (D-180 i): job 14:00 / 19:30 / 20:15 chỉ tính + nhắc – phần thiếu hiện ở Kế hoạch mua tuần, Mua hàng lập phiếu.
            var (f, w) = await SetupAsync(substitute: false);
            using var _ = f;
            var r1 = await RunJobAsync(f);
            (r1.Created, r1.AutoApproved, r1.Submitted, r1.PurchaseOrders).Should().Be((0, 0, 0, 0));
            (await RunJobAsync(f)).Created.Should().Be(0);
            (await f.QueryAsync(db => db.PurchaseRequest.CountAsync())).Should().Be(0);
            (await f.QueryAsync(db => db.PurchaseOrder.CountAsync())).Should().Be(0);
            var week = await AsSystemAsync(f, async sp => (await sp.GetRequiredService<IPurchasePlanService>().GetWeekPlan(new PurchaseWeekPlanRequest())).Data!);
            var cell = week.ListRow.Single(r => r.IngredientId == w.Vai).ListCell.Single(c => c.Date == Need);
            cell.Status.Should().Be("SHORT");
            cell.Short.Should().BeApproximately(10m / 0.92m, 0.001m, "10 kg tinh ÷ (1 − 8% sơ chế)");
        }

        [Fact]
        public async Task Week_navigation_shows_past_days_read_only_with_need_and_no_shortage()
        {
            // SCM-WEEK-NAV (anh chốt 18/12): kỳ từng tuần – xem tuần đã qua: ngày đã qua chỉ hiện cần · đã đặt · đã nhận, không thiếu / dư; ngày sau hôm nay vẫn tính thiếu.
            var (f, w) = await SetupAsync(substitute: false);
            using var _ = f;
            var before = await AsSystemAsync(f, async sp => (await sp.GetRequiredService<IPurchasePlanService>().GetWeekPlan(new PurchaseWeekPlanRequest { FromDate = Today.AddDays(-3), Days = 7 })).Data!);
            before.ListDay.Where(d => d.IsPast).Select(d => d.Date).Should().Equal(Today.AddDays(-3), Today.AddDays(-2), Today.AddDays(-1), Today);
            before.ListRow.Single(r => r.IngredientId == w.Vai).ListCell.Single(c => c.Date == Need).Status.Should().Be("SHORT", "ngày sau hôm nay vẫn tính thiếu");
            f.Clock.FixedNow = Need.AddDays(1).AddHours(9);
            var week = await AsSystemAsync(f, async sp => (await sp.GetRequiredService<IPurchasePlanService>().GetWeekPlan(new PurchaseWeekPlanRequest { FromDate = Today, Days = 7 })).Data!);
            week.FromDate.Should().Be(Today, "không còn ép ngày bắt đầu từ ngày mai");
            var cell = week.ListRow.Single(r => r.IngredientId == w.Vai).ListCell.Single(c => c.Date == Need);
            (cell.Status, cell.Short, cell.Surplus).Should().Be(("PAST", 0m, 0m));
            cell.Need.Should().BeApproximately(10m / 0.92m, 0.001m);
            week.GapCount.Should().Be(0, "ngày đã qua không tính ô thiếu");
        }

        [Fact]
        public async Task Pending_slip_is_counted_once_and_calculate_subtracts_it()
        {
            // D-180 j: phiếu chờ duyệt = "chờ duyệt" trên kế hoạch; MRP chính thức trừ phần đã lên phiếu – không lập đề nghị trùng.
            var (f, w) = await SetupAsync(substitute: false);
            using var _ = f;
            using var c = f.CreateAuthorizedClient();
            await c.CreateSlipAsync(new PurchaseSlipTestHelpers.SlipLine(w.Vai, Need, Math.Ceiling(10m / 0.92m * 100m) / 100m, w.Kg, w.SupVai));
            var week = await AsSystemAsync(f, async sp => (await sp.GetRequiredService<IPurchasePlanService>().GetWeekPlan(new PurchaseWeekPlanRequest())).Data!);
            var cell = week.ListRow.Single(r => r.IngredientId == w.Vai).ListCell.Single(x => x.Date == Need);
            (cell.Status, cell.Short).Should().Be(("PENDING", 0m));
            var calc = await AsSystemAsync(f, sp => sp.GetRequiredService<IMaterialRequirementService>().Calculate(new MaterialRequirementCalculateRequest { ProductionDate = Need }));
            calc.ResponseCode.Should().Be(200, calc.ResponseMessage);
            (await f.QueryAsync(db => db.PurchaseRequest.CountAsync())).Should().Be(1, "Calculate trừ phiếu đang chờ duyệt");
            (await f.QueryAsync(db => db.MaterialRequirement.SingleAsync(r => r.IngredientId == w.Vai))).PurchaseQuantity.Should().Be(0);
        }

        // ---------------------------------------------------------------- (b)

        [Theory]
        [InlineData(112_000, 50, 8.5)]  // 112.000 ÷ 0,88 = 127.273 vs 128.000 ÷ 0,92 = 139.130 → rẻ hơn 8,5% → dùng tới 50%
        [InlineData(118_800, 0, 3.0)]   // 118.800 ÷ 0,88 = 135.000 → rẻ hơn 3% (< 5%) → giữ chuẩn
        public async Task Substitute_by_usable_price(int mongPrice, int expectedShare, double saving)
        {
            var (f, w) = await SetupAsync(mongPrice: mongPrice);
            using var _ = f;
            var hz = await HorizonAsync(f);
            var s = hz.ListSubstitution.Single(x => x.Date == Need);
            s.SavingPct.Should().BeApproximately((decimal)saving, 0.1m);
            s.SharePct.Should().Be(expectedShare);
            var mong = hz.ListItem.SingleOrDefault(i => i.IngredientId == w.Mong)?.ListDay.Single(c => c.Date == Need).Required ?? 0m;
            var vai = hz.ListItem.Single(i => i.IngredientId == w.Vai).ListDay.Single(c => c.Date == Need).Required;
            if (expectedShare == 50)
            {
                vai.Should().BeApproximately(5m / 0.92m, 0.001m);
                mong.Should().BeApproximately(5m / 0.88m, 0.001m, "phần dùng được 5 kg ÷ (1 − 12% hao của thịt mông)");
            }
            else
            {
                vai.Should().BeApproximately(10m / 0.92m, 0.001m);
                mong.Should().Be(0);
            }
        }

        [Fact]
        public async Task Standard_only_customer_is_never_substituted_and_production_uses_purchased_ratio()
        {
            var (f, w) = await SetupAsync(customerBMeals: 100m, customerBStandardOnly: true);
            using var _ = f;
            var hz = await HorizonAsync(f);
            var s = hz.ListSubstitution.Single(x => x.Date == Need);
            var dish = s.ListDish.Single();
            (dish.Portions, dish.StdOnlyPortions, dish.EffectivePct).Should().Be((200m, 100m, 25m), "chỉ 100 suất của khách thường được thay 50%");
            dish.SubGross.Should().BeApproximately(20m * 0.25m / 0.88m, 0.001m, "lượng mua thịt mông = phần tinh 5 kg ÷ (1 − 12%)");

            // PM-1: Mua hàng lập phiếu theo gợi ý (Tất cả còn thiếu) → lưu quyết định thay thế của ngày → sản xuất (chọn công thức) áp đúng tỷ lệ đã mua.
            await RunJobAsync(f);
            var draft = await AsSystemAsync(f, async sp => (await sp.GetRequiredService<IPurchasePlanService>().GetSlipDraft(new PurchaseSlipDraftRequest { Scope = "ALL" })).Data!);
            using var c = f.CreateAuthorizedClient();
            await c.CreateSlipAsync([.. draft.ListLine.Where(l => l.Date == Need && l.Quantity > 0).Select(l => new PurchaseSlipTestHelpers.SlipLine(l.IngredientId, l.Date, l.Quantity, l.UnitId, l.SupplierId!.Value))]);
            var lines = await f.QueryAsync(db => ProductionRules.SelectRecipeAsync(db, w.Dish, Need, dishPortionOn: false));
            lines.Lines.Single(l => l.IngredientId == w.Vai).Quantity.Should().BeApproximately(7.5m, 0.0001m);
            lines.Lines.Single(l => l.IngredientId == w.Mong && l.Substituted).Quantity.Should().BeApproximately(2.5m, 0.0001m);
            (await f.QueryAsync(db => db.PurchaseRequestLine.CountAsync(l => l.IngredientId == w.Mong && !l.IsDeleted))).Should().Be(1);
        }

        [Fact]
        public async Task Substitute_supplier_not_eligible_keeps_standard()
        {
            var (f, w) = await SetupAsync(mongLead: 5); // NCC thịt mông giao 5 ngày – không kịp ngày cần 03/03
            using var _ = f;
            var s = (await HorizonAsync(f)).ListSubstitution.Single(x => x.Date == Need);
            s.SharePct.Should().Be(0);
            s.Reason.Should().Contain("không đạt");
            var lines = await f.QueryAsync(db => ProductionRules.SelectRecipeAsync(db, w.Dish, Need, dishPortionOn: false));
            lines.Lines.Should().ContainSingle().Which.IngredientId.Should().Be(w.Vai, "chưa có quyết định đã lưu / giữ chuẩn – dòng khai thay thế không vào sản xuất");
        }

        // ---------------------------------------------------------------- (c)

        private static SupplierSplit.Input In(string name, decimal target, decimal cum, decimal? min = null, bool eligible = true)
            => new(Guid.NewGuid(), name, Guid.NewGuid(), 100m, 1, false, target, cum, min, eligible, eligible ? null : "Không giao kịp");

        [Fact]
        public void Split_corrects_cumulative_drift_within_limit_and_handles_minimum_and_excluded()
        {
            var parts = SupplierSplit.Split(100m, [In("Hà Nội", 60, 68), In("Đông Anh", 40, 32)], 15m);
            parts.Select(p => (p.SupplierName, p.Pct, p.Quantity)).Should().Equal(("Hà Nội", 52m, 52m), ("Đông Anh", 48m, 48m));
            parts[0].CumPct.Should().Be(68m);

            var clamped = SupplierSplit.Split(100m, [In("Hà Nội", 60, 100), In("Đông Anh", 40, 0)], 15m);
            clamped.Select(p => p.Pct).Should().Equal(45m, 55m); // 60 − 40 → chặn 45; 40 + 40 → chặn 55

            var under = SupplierSplit.Split(50m, [In("Hà Nội", 60, 0), In("Đông Anh", 40, 0, min: 25m)], 15m);
            under.Should().ContainSingle().Which.Quantity.Should().Be(50m, "phần 20 < mức tối thiểu 25 → dồn NCC còn lại");
            under[0].Note.Should().Contain("dưới mức tối thiểu");

            var excluded = SupplierSplit.Split(90m, [In("Hà Nội", 50, 0), In("Đông Anh", 30, 0, eligible: false), In("Văn Nội", 20, 0)], 15m);
            excluded.Select(p => p.SupplierName).Should().Equal("Hà Nội", "Văn Nội");
            excluded[0].Quantity.Should().BeApproximately(90m * 50m / 70m, 0.01m, "phần 30% của NCC bị loại chia lại theo tỷ lệ 50 : 20");
            excluded.Sum(p => p.Quantity).Should().Be(90m);
            excluded[0].Note.Should().Contain("bị loại");
        }

        [Fact]
        public async Task Allocation_must_total_100_and_slip_draft_splits_lines_per_supplier_one_order_each()
        {
            var (f, w) = await SetupAsync(substitute: false);
            using var _ = f;
            Guid p1 = await f.QueryAsync(db => db.SupplierMaterial.Where(m => m.IngredientId == w.Vai).Select(m => m.Id).SingleAsync()), p2 = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Supplier.Add(new Supplier { Id = w.SupVai2, Code = "NCC-DA", Name = "HTX Đông Anh", Status = "Active" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = p2, SupplierId = w.SupVai2, IngredientId = w.Vai, UnitPrice = 126_000m, PurchaseUomId = w.Kg, LeadTimeDays = 1, EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active" });
                return Task.CompletedTask;
            });
            var bad = await AsSystemAsync(f, sp => sp.GetRequiredService<ISupplierMaterialService>().SaveAllocation(new SupplierMaterialAllocationRequest { IngredientId = w.Vai, Pct = new() { [p1] = 60m, [p2] = 30m } }));
            bad.ResponseCode.Should().NotBe(200);
            bad.ResponseMessage.Should().Contain("100%");
            var ok = await AsSystemAsync(f, sp => sp.GetRequiredService<ISupplierMaterialService>().SaveAllocation(new SupplierMaterialAllocationRequest { IngredientId = w.Vai, Pct = new() { [p1] = 60m, [p2] = 40m } }));
            ok.ResponseCode.Should().Be(200, ok.ResponseMessage);

            // PM-1 (D-180 c): trang Lập phiếu tách dòng theo phần chia NCC 60/40; lập phiếu → mỗi NCC × ngày giao một đơn Nháp.
            var draft = await AsSystemAsync(f, async sp => (await sp.GetRequiredService<IPurchasePlanService>().GetSlipDraft(new PurchaseSlipDraftRequest { Scope = "ALL" })).Data!);
            var vai = draft.ListLine.Where(l => l.IngredientId == w.Vai && l.Date == Need).ToList();
            vai.Select(l => l.SupplierId).Should().BeEquivalentTo(new Guid?[] { w.SupVai, w.SupVai2 });
            vai.Sum(l => l.Quantity).Should().BeApproximately(10m / 0.92m, 0.01m);
            vai.Single(l => l.SupplierId == w.SupVai).Quantity.Should().BeApproximately(10m / 0.92m * 0.6m, 0.01m);
            using var c = f.CreateAuthorizedClient();
            await c.CreateSlipAsync([.. vai.Select(l => new PurchaseSlipTestHelpers.SlipLine(l.IngredientId, l.Date, l.Quantity, l.UnitId, l.SupplierId!.Value))]);
            var pos = await f.QueryAsync(db => db.PurchaseOrder.ToListAsync());
            pos.Select(p => p.SupplierId).Should().BeEquivalentTo([w.SupVai, w.SupVai2], "mỗi NCC một đơn mua");
            pos.Should().OnlyContain(p => p.Status == PurchaseOrderStatus.Draft, "đơn Nháp chờ duyệt phiếu");
        }

        // ---------------------------------------------------------------- (d)

        [Fact]
        public async Task Slip_is_one_level_whatever_price_or_amount_and_legacy_manual_request_keeps_two_levels()
        {
            // PM-1 (D-180 d): bỏ duyệt theo rủi ro / ngưỡng Giám đốc – phiếu mua luôn 1 cấp "Phê duyệt › Phiếu mua".
            var (g, w2) = await SetupAsync(substitute: false, settings: ("BusinessRules:PurchaseOrderDirectorApprovalAmount", "1000000"));
            using var __ = g;
            await g.SeedAsync(db =>
            {
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = w2.SupVai, IngredientId = w2.Vai, IsPreferred = true, UnitPrice = 153_600m, PurchaseUomId = w2.Kg, LeadTimeDays = 1, EffectiveFrom = new DateTime(2027, 2, 1), Status = "Active" });
                return Task.CompletedTask;
            });
            using var c = g.CreateAuthorizedClient();
            var slip = await c.CreateSlipAsync(new PurchaseSlipTestHelpers.SlipLine(w2.Vai, Need, 50m, w2.Kg, w2.SupVai)); // 50 × 153.600 ≈ 7,7 triệu ≥ ngưỡng GĐ cũ 1 triệu
            (await StepsAsync(g, slip.SlipId())).Should().Equal(PurchaseSlipRules.ApprovalScreenId);

            // Đề nghị lập tay cũ (không phải phiếu) giữ 2 cấp cho yêu cầu còn đang chờ trước PM-1.
            Guid manual = Guid.NewGuid();
            await g.SeedAsync(db =>
            {
                db.PurchaseRequest.Add(new PurchaseRequest { Id = manual, RequestNumber = "PH-TAY", RequestDate = Today, RequiredDate = Need, Status = PurchaseRequestStatus.Draft, Note = "Lập tay" });
                db.PurchaseRequestLine.Add(new PurchaseRequestLine { Id = Guid.NewGuid(), PurchaseRequestId = manual, IngredientId = w2.Vai, Quantity = 1m, UnitId = w2.Kg, UomId = w2.Kg, RequiredDate = Need });
                return Task.CompletedTask;
            });
            (await AsSystemAsync(g, sp => sp.GetRequiredService<IPurchaseRequestService>().ApprovalStepScreenIdsAsync(manual))).Should().Equal(PurchaseRequestStatus.Level1ScreenId, PurchaseRequestStatus.Level2ScreenId);
        }

        private static async Task<List<string>> StepsAsync(InMemoryApiFactory f, Guid prId)
        {
            var req = await f.QueryAsync(db => db.ApprovalRequest.SingleAsync(a => a.BusinessId == prId && a.BusinessType == PurchaseRequestStatus.BusinessType));
            int steps = await f.QueryAsync(db => db.ApprovalStep.CountAsync(s => s.ApprovalRequestId == req.Id));
            string payload = string.Join(" ", await f.QueryAsync(db => db.ApprovalItem.Where(i => i.ApprovalRequestId == req.Id).Select(i => i.PayloadJson).ToListAsync()));
            var screens = new[] { PurchaseSlipRules.ApprovalScreenId, PurchaseRequestStatus.Level1ScreenId, PurchaseRequestStatus.Level2ScreenId }.Where(s => payload.Contains("\"" + s + "\"")).ToList();
            screens.Should().HaveCount(steps, payload);
            return screens;
        }

        // ---------------------------------------------------------------- (e)

        [Fact]
        public async Task Send_job_only_reminds_and_never_marks_sent()
        {
            // KD-1.6 → PM-1 (D-180 e): job 15:00 chỉ nhắc nhóm NCC × ngày đã duyệt chưa gửi (tab Gửi NCC); không tự gửi, không giả lập – Mua hàng gửi + ghi đã gửi.
            var (f, w) = await SetupAsync(substitute: false);
            using var _ = f;
            using var c = f.CreateAuthorizedClient();
            await c.CreateApprovedSlipAsync(new PurchaseSlipTestHelpers.SlipLine(w.Vai, Need, 11m, w.Kg, w.SupVai));
            await f.SeedAsync(async db =>
            {
                db.IntegrationChannel.Add(new IntegrationChannel { Id = Guid.NewGuid(), ChannelCode = SupplierOrderSendService.EmailChannel, ChannelName = "Email NCC", ProviderCode = "LOG", ChannelStatus = "Active" });
                (await db.Supplier.SingleAsync(x => x.Id == w.SupVai)).Email = "ncc-test@example.invalid";
            });
            var first = await AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().SendDueAsync());
            (first.Reminded, first.Simulated).Should().Be((1, 0));
            (await f.QueryAsync(db => db.PurchaseOrder.SingleAsync())).Status.Should().Be(PurchaseOrderStatus.Approved, "không tự gửi – giữ Chờ gửi NCC");
            (await f.QueryAsync(db => db.IntegrationLog.CountAsync(l => l.OperationCode == "PO_SEND_SUPPLIER"))).Should().Be(0);
        }

        // ---------------------------------------------------------------- màn Kế hoạch mua (API)

        [Fact]
        public async Task Board_cell_detail_and_override_through_api()
        {
            var (f, w) = await SetupAsync();
            using var _ = f;
            using var c = f.CreateAuthorizedClient();
            var board = (await c.GetResultAsync("/api/PurchasePlan/GetBoard")).Ok();
            board.GetProperty("listDay").GetArrayLength().Should().Be(7);
            board.GetProperty("dueCount").GetInt32().Should().Be(2, "thịt vai + thịt mông cần 03/03 phải đặt hôm nay");
            var rows = board.GetProperty("listRow").EnumerateArray().ToList();
            rows.Select(r => r.GetProperty("ingredientId").GetGuid()).Should().Equal(w.Vai, w.Mong);
            rows[0].GetProperty("hasSubstitute").GetBoolean().Should().BeTrue();
            rows[1].GetProperty("isSubstitute").GetBoolean().Should().BeTrue();
            rows[0].GetProperty("listCell").EnumerateArray().Single(x => x.GetProperty("date").GetDateTime() == Need).GetProperty("status").GetString().Should().Be("DUE_TODAY");
            board.GetProperty("kpi").GetProperty("dueToday").GetInt32().Should().Be(2);

            var cell = (await c.GetResultAsync($"/api/PurchasePlan/GetCell?IngredientId={w.Vai}&NeedDate={Need:yyyy-MM-dd}")).Ok();
            cell.GetProperty("substitution").GetProperty("sharePct").GetDecimal().Should().Be(50);
            cell.GetProperty("listDish").GetArrayLength().Should().BeGreaterThan(0);
            cell.GetProperty("listNet").GetArrayLength().Should().Be(2);
            cell.GetProperty("listSplit").GetArrayLength().Should().Be(2);
            cell.GetProperty("canOrder").GetBoolean().Should().BeTrue();

            // Giữ 100% chuẩn: bắt buộc lý do; sau đó kế hoạch không còn thịt mông.
            (await LegacyResult.ReadAsync(await System.Net.Http.Json.HttpClientJsonExtensions.PostAsJsonAsync(c, "/api/PurchasePlan/OverrideSubstitute",
                new { needDate = Need, stdIngredientId = w.Vai, subIngredientId = w.Mong, sharePct = 0 }))).Fail("lý do");
            (await LegacyResult.ReadAsync(await System.Net.Http.Json.HttpClientJsonExtensions.PostAsJsonAsync(c, "/api/PurchasePlan/OverrideSubstitute",
                new { needDate = Need, stdIngredientId = w.Vai, subIngredientId = w.Mong, sharePct = 0, reason = "Khách phản ánh độ mềm" }))).Ok();
            var hz = await HorizonAsync(f);
            hz.ListItem.SingleOrDefault(i => i.IngredientId == w.Mong)?.ListDay.Single(x => x.Date == Need).Required.Should().Be(0);
            hz.ListItem.Single(i => i.IngredientId == w.Vai).ListDay.Single(x => x.Date == Need).Required.Should().BeApproximately(10m / 0.92m, 0.001m);

            // PM-1 (D-180 h): "Đặt hôm nay" chỉ tính lại – không lập đề nghị (Mua hàng lập phiếu ở màn Mua hàng).
            var run = (await LegacyResult.ReadAsync(await System.Net.Http.Json.HttpClientJsonExtensions.PostAsJsonAsync(c, "/api/PurchasePlan/OrderToday", new { }))).Ok();
            run.GetProperty("created").GetInt32().Should().Be(0);
            (await f.QueryAsync(db => db.PurchaseRequest.CountAsync())).Should().Be(0);
        }
    }
}
