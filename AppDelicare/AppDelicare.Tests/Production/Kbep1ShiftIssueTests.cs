using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Production
{
    /// <summary>
    /// KBEP-1 (D-194 gói 1 – UAT 13/12 KIT-E17-1, KIT-E16-1/3/6, KIT-E15-2, WH-E15-1, KSTORE-E17-2, KIT-E16-2/5): phiếu xuất ca lập theo lệnh (không số mẻ)
    /// tính cho mọi mẻ của lệnh theo tỷ lệ suất – Kho (Xuất cho bếp) và Bếp (Nguyên liệu &amp; xuất kho, Nhận hàng, Giao dư) thấy cùng số;
    /// bắt đầu nấu không bị báo thiếu sai; đơn vị đếm được không nhận số lẻ; lần đo lõi dưới ngưỡng + lần đo lại đều lưu.
    /// </summary>
    public class Kbep1ShiftIssueTests
    {
        private static readonly DateTime Today = new(2034, 12, 13);

        private sealed record Ctx(Guid Main, Guid Rice, Guid Milk, Guid Box, Guid Order, Guid B1, Guid B2, Guid B3);

        private static async Task<Ctx> SeedAsync(InMemoryApiFactory f)
        {
            Guid main = Guid.NewGuid(), kg = Guid.NewGuid(), box = Guid.NewGuid(), rice = Guid.NewGuid(), milk = Guid.NewGuid(), dish = Guid.NewGuid(), recipe = Guid.NewGuid();
            Guid shift = Guid.NewGuid(), plan = Guid.NewGuid(), order = Guid.NewGuid(), b1 = Guid.NewGuid(), b2 = Guid.NewGuid(), b3 = Guid.NewGuid();
            Guid issue = Guid.NewGuid(), lotR = Guid.NewGuid(), lotM = Guid.NewGuid();
            string snapshot = $"[{{\"IngredientId\":\"{rice}\",\"Quantity\":10,\"UnitId\":\"{kg}\",\"WastePercent\":0}},{{\"IngredientId\":\"{milk}\",\"Quantity\":100,\"UnitId\":\"{box}\",\"WastePercent\":0}}]";
            await f.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = main, Code = "KB-HH", Name = "Kho hàng hóa KB", WarehouseType = "DRY", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-KB", Name = "kg", DecimalPrecision = 3 });
                db.UnitMeasure.Add(new UnitMeasure { Id = box, Code = "HOP-KB", Name = "Hộp", DecimalPrecision = 0 });
                db.Ingredient.Add(new Ingredient { Id = rice, Code = "GAO-KB", Name = "Gạo KB", BaseUnitId = kg, ProcessState = "RAW", Status = "Active", StandardWastePercent = 0 });
                db.Ingredient.Add(new Ingredient { Id = milk, Code = "SUA-KB", Name = "Sữa KB", BaseUnitId = box, ProcessState = "RAW", Status = "Active", StandardWastePercent = 0 });
                db.MaterialLot.Add(new MaterialLot { Id = lotR, IngredientId = rice, LotNumber = "LO-KB-GAO", LotNo = "LO-KB-GAO", ExpiryDate = Today.AddDays(90), Status = "Available" });
                db.MaterialLot.Add(new MaterialLot { Id = lotM, IngredientId = milk, LotNumber = "LO-KB-SUA", LotNo = "LO-KB-SUA", ExpiryDate = Today.AddDays(30), Status = "Available" });
                db.InventoryBalance.Add(new InventoryBalance { Id = Guid.NewGuid(), WarehouseId = main, IngredientId = milk, MaterialLotId = lotM, UnitId = box, OnHandQuantity = 500, AvailableQuantity = 500 });
                db.Dish.Add(new Dish { Id = dish, Code = "MON-KB", Name = "Cơm sữa KB" });
                db.Recipe.Add(new Recipe { Id = recipe, DishId = dish, VersionNo = 1, Status = "Locked", StandardOutputQty = 100 });
                db.Shift.Add(new Shift { Id = shift, Code = "SANG-KB", Name = "Ca sáng KB", StartTime = new TimeSpan(6, 0, 0), Status = "Active" });
                db.ProductionPlan.Add(new ProductionPlan { Id = plan, PlanNumber = "KH-KB", PlanNo = "KH-KB", PlanDate = Today, Status = "Released" });
                db.ProductionOrder.Add(new ProductionOrder { Id = order, ProductionOrderNumber = "LS-KB-1", ProductionPlanId = plan, DishId = dish, RecipeId = recipe, ShiftId = shift, PlannedQty = 250, PlannedStartDate = Today, Status = "InProgress", RecipeSnapshotJson = snapshot });
                db.ProductionBatch.Add(new ProductionBatch { Id = b1, BatchNumber = "ME-KB-01", ProductionOrderId = order, DishId = dish, RecipeId = recipe, Status = ProductionBatchStatus.Planned, StartDate = Today.AddHours(4), PlannedQuantity = 100 });
                db.ProductionBatch.Add(new ProductionBatch { Id = b2, BatchNumber = "ME-KB-02", ProductionOrderId = order, DishId = dish, RecipeId = recipe, Status = ProductionBatchStatus.Cooking, StartDate = Today.AddHours(5), StartTime = Today.AddHours(5), PlannedQuantity = 100 });
                db.ProductionBatch.Add(new ProductionBatch { Id = b3, BatchNumber = "ME-KB-03", ProductionOrderId = order, DishId = dish, RecipeId = recipe, Status = ProductionBatchStatus.QcPending, StartDate = Today.AddHours(6), EndTime = Today.AddHours(7), PlannedQuantity = 50 });
                // Phiếu xuất ca đã ghi sổ: gắn lệnh, Note không có số mẻ (như PX-261213-0026 → 0028).
                db.MaterialIssue.Add(new MaterialIssue { Id = issue, IssueNumber = "PX-KB-1", IssueNo = "PX-KB-1", ProductionOrderId = order, WarehouseId = main, IssueDate = Today, Status = MaterialIssueStatus.Issued,
                    IssueKind = MaterialIssueKind.Shift, ShiftCode = "SANG-KB", ProductionPlanId = plan, Note = "Phiếu xuất ca SANG-KB – lệnh LS-KB-1 – hệ thống tạo nháp khi phát hành, kho kiểm rồi Ghi sổ cả ca" });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = issue, IngredientId = rice, Quantity = 25m, UnitId = kg, UomId = kg, MaterialLotId = lotR, LotConfirmed = true });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = issue, IngredientId = milk, Quantity = 250m, UnitId = box, UomId = box, MaterialLotId = lotM, LotConfirmed = true });
                await Task.CompletedTask;
            });
            return new Ctx(main, rice, milk, box, order, b1, b2, b3);
        }

        private static InMemoryApiFactory New()
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(4.5);
            f.Settings["BusinessRules:Prep:Mode"] = "MEASURE";
            f.Settings["BusinessRules:ProductionRequireSampleBeforeRelease"] = "false";
            return f;
        }

        [Fact]
        public async Task Warehouse_and_kitchen_see_the_same_share_of_the_shift_issue()
        {
            using var f = New();
            var x = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient();

            // Kho – Xuất cho bếp: mỗi mẻ một phần theo suất (100 / 100 / 50), không còn mẻ đầu ôm cả phiếu, mẻ sau "rỗng" (KIT-E15-2).
            var d = (await c.GetResultAsync("/api/WarehouseToday/GetKitchenOut?date=2034-12-13")).Ok();
            var batches = d.GetProperty("listBatch").EnumerateArray().ToList();
            batches.Select(b => b.GetProperty("batchNumber").GetString()).Should().Equal("ME-KB-01", "ME-KB-02", "ME-KB-03");
            decimal Qty(int i, string ing) => batches[i].GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientName").GetString() == ing).GetProperty("issueQuantity").GetDecimal();
            Qty(0, "Gạo KB").Should().Be(10m);
            Qty(1, "Gạo KB").Should().Be(10m);
            Qty(2, "Gạo KB").Should().Be(5m);
            Qty(2, "Sữa KB").Should().Be(50m);
            batches[0].GetProperty("listLine").EnumerateArray().First().GetProperty("sharedBatchCount").GetInt32().Should().Be(3);

            // Bếp – Nguyên liệu & xuất kho của mẻ 3: đã xuất 5 kg / 50 hộp = đủ (không còn "Chờ Kho xuất 0/1", KIT-E16-3 / KIT-E16-6).
            var board = (await c.GetResultAsync($"/api/ProductionBatch/GetMaterialBoard?id={x.B3}")).Ok();
            var lines = board.GetProperty("listLine").EnumerateArray().ToList();
            lines.Single(l => l.GetProperty("ingredientName").GetString() == "Gạo KB").GetProperty("issued").GetDecimal().Should().Be(5m);
            lines.Single(l => l.GetProperty("ingredientName").GetString() == "Sữa KB").GetProperty("issued").GetDecimal().Should().Be(50m);
            lines.Should().OnlyContain(l => l.GetProperty("status").GetString() == "ok");

            // Bước ① Nhận hàng: phiếu ca hiện cho mẻ, ghi rõ nhận một lần cho 3 mẻ; phần của mẻ = trần trả dư.
            var recv = (await c.GetResultAsync($"/api/ProductionBatch/GetKitchenReceive?id={x.B1}")).Ok();
            recv.GetProperty("sharedNote").GetString().Should().Contain("3 mẻ");
            var rl = recv.GetProperty("listLine").EnumerateArray().ToList();
            rl.Should().HaveCount(2);
            rl.Single(l => l.GetProperty("ingredientName").GetString() == "Gạo KB").GetProperty("batchQuantity").GetDecimal().Should().Be(10m);
            rl.Single(l => l.GetProperty("ingredientName").GetString() == "Sữa KB").GetProperty("isCountUnit").GetBoolean().Should().BeTrue();
        }

        [Fact]
        public async Task Start_needs_no_reason_when_shift_issue_covers_the_batch_and_reports_time()
        {
            using var f = New();
            var x = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient();
            var r = await c.PostFormAsync("/api/ProductionBatch/Start", ("Id", x.B1));
            r.Code.Should().Be(200, r.Message);
            r.Message.Should().Be("Đã bắt đầu nấu mẻ ME-KB-01 lúc 04:30");
            (await f.QueryAsync(db => db.AuditChange.AnyAsync(a => a.IdChange == x.B1 && a.Action == "StartNotIssued"))).Should().BeFalse();
        }

        [Fact]
        public async Task Leftover_is_capped_by_batch_share_and_count_units_reject_fractions()
        {
            using var f = New();
            var x = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient();
            async Task<LegacyResult> Declare(decimal qty) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/ProductionBatch/DeclareLeftover",
                new { productionBatchId = x.B3, listLine = new[] { new { ingredientId = x.Milk, kind = "RETURN", quantity = qty, unopened = true } } }));
            (await Declare(60m)).Fail("nhiều hơn số đã xuất cho mẻ");
            (await Declare(1.5m)).Fail("không nhận số lẻ");
            (await Declare(5m)).Code.Should().Be(200);

            var issue = await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/MaterialIssue/Create",
                new { warehouseId = x.Main, productionOrderId = x.Order, listLine = new[] { new { ingredientId = x.Milk, quantity = 2.5m, unitId = x.Box } } }));
            issue.Fail("không nhận số lẻ");
        }

        [Fact]
        public async Task Core_below_threshold_and_recheck_are_both_logged()
        {
            using var f = New();
            var x = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient();
            var r = await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/ProductionBatch/Complete",
                new { id = x.B2, coreTemperatureC = 65m, correctiveAction = "Gia nhiệt lại 10 phút", recheckTemperatureC = 75m, producedQuantity = 98m, listWaste = Array.Empty<object>() }));
            r.Code.Should().Be(200, r.Message);
            var logs = await f.QueryAsync(db => db.TemperatureLog.Where(t => t.ProductionBatchId == x.B2).OrderBy(t => t.MeasuredAt).ToListAsync());
            logs.Select(t => t.TemperatureC).Should().Equal(65m, 75m);
            logs[0].IsWithinRange.Should().BeFalse();
            logs[0].CorrectiveAction.Should().Be("Gia nhiệt lại 10 phút");
            logs[1].IsWithinRange.Should().BeTrue();
        }
    }
}
