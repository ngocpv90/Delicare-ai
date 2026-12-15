using System.Net;
using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// SCB-4 (D-161 j, D-162 d): chuẩn hao hụt – số liệu đề xuất (trung vị, MAD, đủ mẫu), đề xuất → lãnh đạo duyệt → ghi WasteStandard (đóng / thay chuẩn cũ),
    /// cảnh báo theo dải (chuẩn ± K × MAD / trung vị ± K × MAD / TB 30 ngày ± ngưỡng), job WasteAlertDaily, quyền đề xuất;
    /// báo cáo định mức vs thực xuất và kiểm kê &amp; hủy hàng khớp tính tay.
    /// </summary>
    public class WasteStandardScb4Tests
    {
        private static readonly DateTime Today = new(2034, 10, 15);

        private sealed record Ctx(InMemoryApiFactory F, Guid Ing, Guid Sup, Guid Last);

        /// <summary>
        /// 20 phiếu sơ chế 1 NCC trong 60 ngày (mỗi phiếu 100 kg): 7 × 9,5 % · 7 × 10 % · 6 × 10,5 % → trung vị 10, MAD 0,5 → dải 8,5 – 11,5 (K = 3).
        /// Hôm qua 13 % – lệch TB 30 ngày chỉ 3 điểm (≤ 5, quy tắc cũ không báo) nhưng ngoài dải trung vị → cảnh báo.
        /// </summary>
        private static async Task<Ctx> ArrangeAsync(decimal? seededStandard = null)
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            f.Settings["BusinessRules:ApprovalBlockSelfApproval"] = "false"; // tài khoản test là admin – vừa đề xuất vừa duyệt
            f.Settings["BusinessRules:Waste:AlertK"] = "3";
            f.Settings["BusinessRules:Waste:MinSamples"] = "8";
            f.Settings["BusinessRules:Waste:StandardDays"] = "60";
            f.Settings["BusinessRules:Waste:MinBandPct"] = "1";
            Guid kg = Guid.NewGuid(), sup = Guid.NewGuid(), ing = Guid.NewGuid(), last = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-S4", Name = "kg" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "S4A", Name = "NCC rau S4", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "CAI-S4", Name = "Cải ngọt S4", BaseUnitId = kg, Status = "Active", RequiresPrep = true });
                decimal[] waste = [9.5m, 10m, 10.5m];
                int[] counts = [7, 7, 6];
                int day = 3;
                for (int g = 0; g < 3; g++)
                {
                    for (int i = 0; i < counts[g]; i++, day += 2)
                    {
                        AddPrep(db, Guid.NewGuid(), ing, sup, Today.AddDays(-day), 100m, 100m - waste[g]);
                    }
                }
                AddPrep(db, last, ing, sup, Today.AddDays(-1), 100m, 87m);
                if (seededStandard != null)
                {
                    db.WasteStandard.Add(new WasteStandard { Id = Guid.NewGuid(), IngredientId = ing, StageCode = WasteStandardStatus.Prep, StandardPercent = seededStandard.Value, EffectiveFrom = Today.AddDays(-90), ApprovedAt = Today.AddDays(-90) });
                }
                return Task.CompletedTask;
            });
            return new Ctx(f, ing, sup, last);
        }

        private static void AddPrep(AppDelicare.Data.Connection.DatabaseContext db, Guid id, Guid ing, Guid sup, DateTime date, decimal input, decimal output)
        {
            db.PrepOrder.Add(new PrepOrder { Id = id, PrepOrderNumber = "SC-S4-" + date.ToString("MMdd"), PrepDate = date, IngredientId = ing, Mode = "MEASURE", Status = PrepOrderStatus.Posted, InputQuantity = input, OutputQuantity = output, InputAmount = input * 20_000m });
            db.PrepOrderLine.Add(new PrepOrderLine { Id = Guid.NewGuid(), PrepOrderId = id, SupplierId = sup, InputQuantity = input, OutputQuantity = output, InputAmount = input * 20_000m });
        }

        private static async Task<LegacyResult> Propose(HttpClient c, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/WasteStandard/Propose", body));

        [Fact]
        public async Task Proposal_stats_use_median_and_mad_and_band_alert_catches_what_fixed_delta_missed()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();

            var p = (await c.GetResultAsync("/api/WasteStandard/GetProposal?stage=PREP")).Ok();
            p.GetProperty("minSamples").GetInt32().Should().Be(8);
            var rows = p.GetProperty("listRow").EnumerateArray().ToList();
            rows.Should().HaveCount(2, "chuẩn chung (NCC trống) + chuẩn theo NCC – phiếu 1 NCC");
            var common = rows.Single(r => r.GetProperty("supplierId").ValueKind == System.Text.Json.JsonValueKind.Null);
            common.GetProperty("sampleCount").GetInt32().Should().Be(21);
            common.GetProperty("medianPercent").GetDecimal().Should().Be(10m);
            common.GetProperty("madPercent").GetDecimal().Should().Be(0.5m);
            common.GetProperty("suggestedPercent").GetDecimal().Should().Be(10m, "đề xuất = trung vị (bền với phiếu cân sai 13 %)");
            common.GetProperty("eligible").GetBoolean().Should().BeTrue();
            common.GetProperty("bandLow").GetDecimal().Should().Be(8.5m);
            common.GetProperty("bandHigh").GetDecimal().Should().Be(11.5m);

            var d = (await c.GetResultAsync("/api/WasteReport/GetDashboard")).Ok();
            var alert = d.GetProperty("listAlert").EnumerateArray().Single();
            alert.GetProperty("documentId").GetGuid().Should().Be(x.Last, "13 % ngoài dải 8,5 – 11,5 (20 phiếu trước) dù chỉ lệch TB 3 điểm");
            alert.GetProperty("bandHigh").GetDecimal().Should().Be(11.5m);
            alert.GetProperty("basis").GetString().Should().StartWith("trung vị 10%");

            // Job hằng sáng: đúng 1 cảnh báo của hôm qua; chưa có người trong nhóm nhận → chạy xong, không gửi.
            using var scope = f.Services.CreateScope();
            (await scope.ServiceProvider.GetRequiredService<IWasteReportService>().AlertsOnAsync(Today.AddDays(-1))).Should().ContainSingle();
            var job = scope.ServiceProvider.GetServices<AppDelicare.Services.Jobs.IScheduledJob>().Single(j => j.Code == "WasteAlertDaily");
            var outcome = await job.RunAsync(Today.AddHours(7.5), CancellationToken.None);
            outcome.Status.Should().Be(AppDelicare.Services.Jobs.JobRunStatus.Succeeded);
        }

        [Fact]
        public async Task Approved_standard_replaces_median_band_and_silences_alert()
        {
            var x = await ArrangeAsync(seededStandard: 12m);
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var d = (await c.GetResultAsync("/api/WasteReport/GetDashboard")).Ok();
            d.GetProperty("listAlert").GetArrayLength().Should().Be(0, "chuẩn đã duyệt 12 % ± 1,5 → 13 % trong dải; phiếu 9,5 % thấp hơn dải không báo");
            d.GetProperty("standardPercent").GetDecimal().Should().Be(12m);
            d.GetProperty("bandLow").GetDecimal().Should().Be(10.5m);
            d.GetProperty("bandHigh").GetDecimal().Should().Be(13.5m);
        }

        [Fact]
        public async Task Propose_then_leadership_approves_writes_standard_and_second_approval_replaces_it()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            object Line(decimal pct, string stage = "PREP", Guid? sup = null) => new { ingredientId = x.Ing, supplierId = sup, stageCode = stage, standardPercent = pct };

            (await Propose(c, new { listLine = Array.Empty<object>() })).Fail("Chưa chọn");
            (await Propose(c, new { effectiveFrom = Today.AddDays(-1), listLine = new[] { Line(10m) } })).Fail("trước hôm nay");
            (await Propose(c, new { listLine = new[] { Line(120m) } })).Fail("dưới 100%");
            (await Propose(c, new { listLine = new[] { Line(5m, "DELIVERY") } })).Fail("Chưa đủ 8 phiếu");
            (await Propose(c, new { listLine = new[] { Line(10m), Line(11m) } })).Fail("một lần");

            (await Propose(c, new { effectiveFrom = Today, note = "Theo số đo 60 ngày", listLine = new[] { Line(10m), Line(10.5m, sup: x.Sup) } })).Ok();
            (await f.QueryAsync(db => db.WasteStandard.CountAsync())).Should().Be(0, "chưa duyệt chưa ghi chuẩn");
            (await Propose(c, new { listLine = new[] { Line(9m) } })).Fail("chờ duyệt");
            var rows = (await c.GetResultAsync("/api/WasteStandard/GetProposal")).Ok().GetProperty("listRow").EnumerateArray().ToList();
            rows.Should().OnlyContain(r => r.GetProperty("pending").GetBoolean());

            var pending = (await c.GetResultAsync("/api/ApprovalRequest/GetMyPending?type=dash-waste-std")).ListData.EnumerateArray().ToList();
            var req = pending.Should().ContainSingle().Subject;
            req.GetProperty("title").GetString().Should().Contain("Cải ngọt S4").And.Contain("chưa có chuẩn").And.Contain("21 phiếu");
            Guid id = req.GetProperty("id").GetGuid();
            (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", id), ("Approve", true), ("Note", "Đồng ý"))).Ok();

            var std = await f.QueryAsync(db => db.WasteStandard.AsNoTracking().Where(s => !s.IsDeleted).ToListAsync());
            std.Should().HaveCount(2);
            var general = std.Single(s => s.SupplierId == null);
            general.StandardPercent.Should().Be(10m);
            general.EffectiveFrom.Should().Be(Today);
            general.EffectiveTo.Should().BeNull();
            general.ApprovedBy.Should().NotBeNull();
            general.Note.Should().Contain("21 phiếu").And.Contain("Theo số đo 60 ngày");
            var cur = (await c.GetResultAsync("/api/WasteStandard/GetProposal?stage=PREP")).Ok().GetProperty("listRow").EnumerateArray()
                .Single(r => r.GetProperty("supplierId").ValueKind == System.Text.Json.JsonValueKind.Null);
            cur.GetProperty("currentPercent").GetDecimal().Should().Be(10m);
            cur.GetProperty("pending").GetBoolean().Should().BeFalse();

            // Đề xuất lại cùng ngày hiệu lực → chuẩn cũ (chưa dùng ngày nào trước đó) bị thay; ngày hiệu lực sau → chuẩn cũ đóng ở hôm trước.
            (await Propose(c, new { effectiveFrom = Today.AddDays(5), listLine = new[] { Line(11m) } })).Ok();
            Guid id2 = (await c.GetResultAsync("/api/ApprovalRequest/GetMyPending?type=dash-waste-std")).ListData.EnumerateArray().Single().GetProperty("id").GetGuid();
            (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", id2), ("Approve", true), ("Note", "Đồng ý"))).Ok();
            var gen = await f.QueryAsync(db => db.WasteStandard.AsNoTracking().Where(s => !s.IsDeleted && s.SupplierId == null).OrderBy(s => s.EffectiveFrom).ToListAsync());
            gen.Should().HaveCount(2);
            gen[0].EffectiveTo.Should().Be(Today.AddDays(4));
            gen[1].StandardPercent.Should().Be(11m);
            gen[1].EffectiveFrom.Should().Be(Today.AddDays(5));

            // Từ chối → không ghi gì.
            (await Propose(c, new { effectiveFrom = Today.AddDays(10), listLine = new[] { Line(12m) } })).Ok();
            Guid id3 = (await c.GetResultAsync("/api/ApprovalRequest/GetMyPending?type=dash-waste-std")).ListData.EnumerateArray().Single().GetProperty("id").GetGuid();
            (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", id3), ("Approve", false), ("Note", "Chưa đủ căn cứ"))).Ok();
            (await f.QueryAsync(db => db.WasteStandard.CountAsync(s => !s.IsDeleted))).Should().Be(3);
        }

        [Fact]
        public async Task Viewer_without_add_right_cannot_propose()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            Guid user = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = user, UserName = "w4-" + user.ToString("N")[..6], IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "W4-" + group.ToString("N")[..6] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/dash-waste");
                if (menu == null)
                {
                    menu = new ObjectMenu { Id = Guid.NewGuid(), Name = "Hao hụt & nhà cung cấp", MetaLink = "#/dash-waste", IsActive = true, LevelShow = 2 };
                    db.ObjectMenu.Add(menu);
                }
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true });
            });
            using var viewer = f.CreateAuthorizedClient(user);
            (await viewer.GetAsync("/api/WasteStandard/GetProposal")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await viewer.PostAsJsonAsync("/api/WasteStandard/Propose", new { listLine = new[] { new { ingredientId = x.Ing, stageCode = "PREP", standardPercent = 10m } } }))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await viewer.GetAsync("/api/WasteStandard/Insert")).StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
        }

        [Fact]
        public async Task Issue_variance_and_stock_loss_match_hand_calculation()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            Guid kg = Guid.NewGuid(), wh = Guid.NewGuid(), ks = Guid.NewGuid(), ing = Guid.NewGuid(), ing2 = Guid.NewGuid(), dish = Guid.NewGuid(), recipe = Guid.NewGuid(), order = Guid.NewGuid(), batch = Guid.NewGuid(), issue = Guid.NewGuid(), cat = Guid.NewGuid(), sc = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-S43", Name = "kg" });
                db.Warehouse.AddRange(new Warehouse { Id = wh, Code = "K43", Name = "Kho chính 43", WarehouseType = "COLD", Status = "Active" },
                    new Warehouse { Id = ks, Code = "KS43", Name = "Kho bảo quản 43", WarehouseType = "KITCHEN", Status = "Active" });
                db.IngredientCategory.Add(new IngredientCategory { Id = cat, Code = "THIT43", Name = "Thịt 43" });
                db.Ingredient.AddRange(new Ingredient { Id = ing, Code = "THIT43", Name = "Thịt heo 43", BaseUnitId = kg, Status = "Active", StandardWastePercent = 0m, IngredientCategoryId = cat },
                    new Ingredient { Id = ing2, Code = "HANH43", Name = "Hành 43", BaseUnitId = kg, Status = "Active", StandardWastePercent = 0m });
                db.Dish.Add(new Dish { Id = dish, Code = "MON43", Name = "Thịt kho 43" });
                db.Recipe.Add(new Recipe { Id = recipe, DishId = dish, StandardOutputQty = 100m, Status = "Approved" });
                // 10 kg thịt / 100 suất, mẻ 200 suất → định mức 20 kg.
                string snapshot = Newtonsoft.Json.JsonConvert.SerializeObject(new[] { new { IngredientId = ing, Quantity = 10m, UnitId = kg, WastePercent = 0m, ExpectedWasteRate = 0m } });
                db.ProductionOrder.Add(new ProductionOrder { Id = order, ProductionOrderNumber = "LSX-43", ProductionPlanId = Guid.NewGuid(), DishId = dish, RecipeId = recipe, PlannedQty = 200m, Status = ProductionOrderStatus.Completed, PlannedStartDate = Today.AddDays(-2), RecipeSnapshotJson = snapshot });
                db.ProductionBatch.Add(new ProductionBatch { Id = batch, ProductionOrderId = order, DishId = dish, RecipeId = recipe, BatchNumber = "ME-43-1", StartDate = Today.AddDays(-2), PlannedQuantity = 200m, Status = ProductionBatchStatus.Packed });
                // Xuất kho 22 kg; cấp thêm từ kho bảo quản 1 kg (thịt) + 0,3 kg hành (ngoài công thức); trả lại 0,5 kg → thực 22,5 kg thịt.
                db.MaterialIssue.Add(new MaterialIssue { Id = issue, IssueNumber = "XK-43", ProductionOrderId = order, WarehouseId = wh, IssueDate = Today.AddDays(-2), Status = MaterialIssueStatus.Issued, Note = "Xuất cho mẻ ME-43-1" });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = issue, IngredientId = ing, Quantity = 22m, UnitId = kg, UomId = kg });
                db.InventoryTransaction.AddRange(
                    new InventoryTransaction { Id = Guid.NewGuid(), TransactionType = "ISSUE", WarehouseId = ks, IngredientId = ing, UnitId = kg, UomId = kg, QuantityOut = 1m, ReferenceType = InventoryReferenceType.KitchenSupply, ReferenceId = batch, TransactionDate = Today.AddDays(-2) },
                    new InventoryTransaction { Id = Guid.NewGuid(), TransactionType = "ISSUE", WarehouseId = ks, IngredientId = ing2, UnitId = kg, UomId = kg, QuantityOut = 0.3m, ReferenceType = InventoryReferenceType.KitchenSupply, ReferenceId = batch, TransactionDate = Today.AddDays(-2) },
                    new InventoryTransaction { Id = Guid.NewGuid(), TransactionType = "RECEIPT", WarehouseId = ks, IngredientId = ing, UnitId = kg, UomId = kg, QuantityIn = 0.5m, ReferenceType = InventoryReferenceType.KitchenReturn, ReferenceId = batch, TransactionDate = Today.AddDays(-2) },
                    // Hủy hàng trong tháng: 2 kg × 120.000.
                    new InventoryTransaction { Id = Guid.NewGuid(), TransactionType = "WASTE", WarehouseId = wh, IngredientId = ing, UnitId = kg, UomId = kg, QuantityOut = 2m, UnitCost = 120_000m, ReferenceType = "StockDisposal", ReferenceId = Guid.NewGuid(), TransactionDate = Today.AddDays(-3) });
                // Kiểm kê đã ghi sổ: thiếu 1,5 kg thịt (−180.000), thừa 0,2 kg hành (+4.000).
                db.StockCount.Add(new StockCount { Id = sc, CountNumber = "KK-43", WarehouseId = wh, CountDate = Today.AddDays(-4), Status = StockCountStatus.Posted });
                db.StockCountLine.AddRange(
                    new StockCountLine { Id = Guid.NewGuid(), StockCountId = sc, IngredientId = ing, UnitId = kg, SystemQuantity = 10m, PhysicalQuantity = 8.5m, VarianceQuantity = -1.5m, VarianceValue = -180_000m },
                    new StockCountLine { Id = Guid.NewGuid(), StockCountId = sc, IngredientId = ing2, UnitId = kg, SystemQuantity = 1m, PhysicalQuantity = 1.2m, VarianceQuantity = 0.2m, VarianceValue = 4_000m });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();

            var iv = (await c.GetResultAsync($"/api/WasteReport/GetIssueVariance?fromDate={Today.AddDays(-7):yyyy-MM-dd}&toDate={Today:yyyy-MM-dd}")).Ok();
            iv.GetProperty("batchCount").GetInt32().Should().Be(1);
            var meat = iv.GetProperty("listIngredient").EnumerateArray().Single(r => r.GetProperty("ingredientId").GetGuid() == ing);
            meat.GetProperty("requiredQuantity").GetDecimal().Should().Be(20m);
            meat.GetProperty("actualQuantity").GetDecimal().Should().Be(22.5m, "22 xuất + 1 cấp − 0,5 trả");
            meat.GetProperty("varianceQuantity").GetDecimal().Should().Be(2.5m);
            meat.GetProperty("variancePercent").GetDecimal().Should().Be(12.5m);
            var onion = iv.GetProperty("listIngredient").EnumerateArray().Single(r => r.GetProperty("ingredientId").GetGuid() == ing2);
            onion.GetProperty("requiredQuantity").GetDecimal().Should().Be(0m, "ngoài công thức");
            onion.GetProperty("actualQuantity").GetDecimal().Should().Be(0.3m);
            iv.GetProperty("listDish").EnumerateArray().Should().OnlyContain(r => r.GetProperty("dishName").GetString() == "Thịt kho 43");

            var loss = (await c.GetResultAsync("/api/WasteReport/GetStockLoss")).Ok();
            loss.GetProperty("countVarianceValue").GetDecimal().Should().Be(-176_000m);
            loss.GetProperty("countShortValue").GetDecimal().Should().Be(-180_000m);
            loss.GetProperty("disposalValue").GetDecimal().Should().Be(240_000m);
            loss.GetProperty("stockCountCount").GetInt32().Should().Be(1);
            loss.GetProperty("listCategory").EnumerateArray().Select(r => r.GetProperty("name").GetString()).Should().BeEquivalentTo("Thịt 43", "Chưa phân nhóm");
            loss.GetProperty("listTopItem")[0].GetProperty("name").GetString().Should().Be("Thịt heo 43", "thiếu nhiều nhất lên đầu");

            var res = await c.GetAsync($"/api/WasteReport/Export?month={Today:yyyy-MM}-01");
            res.StatusCode.Should().Be(HttpStatusCode.OK);
            using var wb = new ClosedXML.Excel.XLWorkbook(await res.Content.ReadAsStreamAsync());
            wb.Worksheets.Select(w => w.Name).Should().Contain(["Dinh muc vs thuc xuat", "Theo mon", "Kiem ke theo kho", "Kiem ke theo nhom", "Kiem ke mat hang", "Huy hang"]);
            wb.Worksheet("Dinh muc vs thuc xuat").RowsUsed().Count().Should().Be(3);
        }
        [Fact]
        public async Task Issue_variance_subtracts_cooked_leftover_converted_by_yield_ratio()
        {
            // SCB-4.3 (anh đồng ý 10/12/2026 – PROPOSED): thành phẩm dư 1,4 kg sườn đã nấu, hệ số chín 0,7 → quy về 2 kg sườn, trừ khỏi thực xuất.
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            Guid kg = Guid.NewGuid(), wh = Guid.NewGuid(), ks = Guid.NewGuid(), raw = Guid.NewGuid(), cooked = Guid.NewGuid(), dish = Guid.NewGuid(), recipe = Guid.NewGuid(), order = Guid.NewGuid(), batch = Guid.NewGuid(), issue = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-S44", Name = "kg" });
                db.Warehouse.AddRange(new Warehouse { Id = wh, Code = "K44", Name = "Kho chính 44", WarehouseType = "COLD", Status = "Active" },
                    new Warehouse { Id = ks, Code = "KS44", Name = "Kho bảo quản 44", WarehouseType = "KITCHEN", Status = "Active" });
                db.Ingredient.AddRange(new Ingredient { Id = raw, Code = "SUON44", Name = "Sườn 44", BaseUnitId = kg, Status = "Active", StandardWastePercent = 0m, ProcessState = AppDelicare.Services.Implement.IngredientService.ProcessStates.Raw },
                    new Ingredient { Id = cooked, Code = "SUON44-CHIN", Name = "Sườn 44 (đã nấu)", BaseUnitId = kg, Status = "Active", ProcessState = AppDelicare.Services.Implement.IngredientService.ProcessStates.Cooked, SourceIngredientId = raw });
                db.Dish.Add(new Dish { Id = dish, Code = "MON44", Name = "Sườn ram 44" });
                db.Recipe.Add(new Recipe { Id = recipe, DishId = dish, StandardOutputQty = 100m, Status = "Approved" });
                string snapshot = Newtonsoft.Json.JsonConvert.SerializeObject(new[] { new { IngredientId = raw, Quantity = 10m, UnitId = kg, WastePercent = 0m, ExpectedWasteRate = 0m } });
                db.ProductionOrder.Add(new ProductionOrder { Id = order, ProductionOrderNumber = "LSX-44", ProductionPlanId = Guid.NewGuid(), DishId = dish, RecipeId = recipe, PlannedQty = 200m, Status = ProductionOrderStatus.Completed, PlannedStartDate = Today.AddDays(-2), RecipeSnapshotJson = snapshot });
                db.ProductionBatch.Add(new ProductionBatch { Id = batch, ProductionOrderId = order, DishId = dish, RecipeId = recipe, BatchNumber = "ME-44-1", StartDate = Today.AddDays(-2), PlannedQuantity = 200m, Status = ProductionBatchStatus.Packed });
                db.MaterialIssue.Add(new MaterialIssue { Id = issue, IssueNumber = "XK-44", ProductionOrderId = order, WarehouseId = wh, IssueDate = Today.AddDays(-2), Status = MaterialIssueStatus.Issued, Note = "Xuất cho mẻ ME-44-1" });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = issue, IngredientId = raw, Quantity = 23m, UnitId = kg, UomId = kg });
                db.KitchenYieldLog.Add(new KitchenYieldLog { Id = Guid.NewGuid(), ProductionBatchId = batch, DishId = dish, IngredientId = raw, InputQuantity = 10m, OutputQuantity = 7m, MeasuredAt = Today.AddDays(-2) });
                db.InventoryTransaction.Add(new InventoryTransaction { Id = Guid.NewGuid(), TransactionType = "RECEIPT", WarehouseId = ks, IngredientId = cooked, UnitId = kg, UomId = kg, QuantityIn = 1.4m, ReferenceType = InventoryReferenceType.KitchenLeftover, ReferenceId = batch, TransactionDate = Today.AddDays(-2) });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            var iv = (await c.GetResultAsync($"/api/WasteReport/GetIssueVariance?fromDate={Today.AddDays(-7):yyyy-MM-dd}&toDate={Today:yyyy-MM-dd}")).Ok();
            var row = iv.GetProperty("listIngredient").EnumerateArray().Single(r => r.GetProperty("ingredientId").GetGuid() == raw);
            row.GetProperty("requiredQuantity").GetDecimal().Should().Be(20m);
            row.GetProperty("leftoverQuantity").GetDecimal().Should().Be(2m, "1,4 kg chín ÷ 0,7");
            row.GetProperty("actualQuantity").GetDecimal().Should().Be(21m, "23 xuất − 2 quy đổi");
            row.GetProperty("variancePercent").GetDecimal().Should().Be(5m);
            iv.GetProperty("listIngredient").EnumerateArray().Should().NotContain(r => r.GetProperty("ingredientId").GetGuid() == cooked, "mã Đã nấu không thành dòng riêng");
        }
    }
}
