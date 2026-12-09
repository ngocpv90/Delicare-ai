using System.Net;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// SCB-1.5 (D-161 i – mockup M6): Điều hành › Hao hụt &amp; nhà cung cấp – hao hụt bình quân theo khối lượng, so NCC theo giá thực sau sơ chế (R13),
    /// rẻ nhất / ít mẫu, cảnh báo sơ chế lệch TB 30 ngày &gt; ngưỡng và giao thiếu so phiếu giao NCC, phiếu thiếu số cân, Xuất Excel, quyền xem / xuất.
    /// </summary>
    public class WasteReportScb15Tests
    {
        private static readonly DateTime Today = new(2034, 8, 12);

        private sealed record Ctx(InMemoryApiFactory F, Guid Chicken, Guid SupA, Guid SupB, Guid P1, Guid Receipt);

        /// <summary>
        /// P0 (02/08): A 100 → 90 kg (10 %), 7.000.000 đ. P1 (11/08): A 50 → 45 (3.500.000 đ) + B 30 → 11 (2.280.000 đ) = 80 → 56 (30 %).
        /// Phiếu Nháp 10/08 chưa cân. Phiếu nhập 11/08: phiếu giao NCC 20 kg, cân 18 kg × 50.000.
        /// </summary>
        private static async Task<Ctx> ArrangeAsync()
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            f.Settings["BusinessRules:Waste:AlertDeltaPct"] = "5";
            f.Settings["BusinessRules:Waste:FewSamplesPerMonth"] = "2";
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), a = Guid.NewGuid(), b = Guid.NewGuid(), chicken = Guid.NewGuid(), p0 = Guid.NewGuid(), p1 = Guid.NewGuid(), gr = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "K15", Name = "Kho mát 15", WarehouseType = "COLD", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-15", Name = "kg" });
                db.Supplier.AddRange(new Supplier { Id = a, Code = "S15A", Name = "NCC A", Status = "Active" }, new Supplier { Id = b, Code = "S15B", Name = "NCC B", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = chicken, Code = "GA15", Name = "Gà ta 15", BaseUnitId = kg, Status = "Active", RequiresPrep = true });
                db.PrepOrder.AddRange(
                    new PrepOrder { Id = p0, PrepOrderNumber = "SC-15-0", PrepDate = Today.AddDays(-10), IngredientId = chicken, Mode = "MEASURE", Status = PrepOrderStatus.Posted, InputQuantity = 100m, OutputQuantity = 90m, InputAmount = 7_000_000m },
                    new PrepOrder { Id = p1, PrepOrderNumber = "SC-15-1", PrepDate = Today.AddDays(-1), IngredientId = chicken, Mode = "MEASURE", Status = PrepOrderStatus.Posted, IsControl = true /* D-162 c: phiếu 2 NCC chỉ vào so NCC khi đo đối chứng */, InputQuantity = 80m, OutputQuantity = 56m, InputAmount = 5_780_000m },
                    new PrepOrder { Id = Guid.NewGuid(), PrepOrderNumber = "SC-15-2", PrepDate = Today.AddDays(-2), IngredientId = chicken, Mode = "MEASURE", Status = PrepOrderStatus.Draft, InputQuantity = 20m });
                db.PrepOrderLine.AddRange(
                    new PrepOrderLine { Id = Guid.NewGuid(), PrepOrderId = p0, SupplierId = a, InputQuantity = 100m, InputAmount = 7_000_000m, OutputQuantity = 90m },
                    new PrepOrderLine { Id = Guid.NewGuid(), PrepOrderId = p1, SupplierId = a, InputQuantity = 50m, InputAmount = 3_500_000m, OutputQuantity = 45m },
                    new PrepOrderLine { Id = Guid.NewGuid(), PrepOrderId = p1, SupplierId = b, InputQuantity = 30m, InputAmount = 2_280_000m, OutputQuantity = 11m });
                db.GoodsReceipt.Add(new GoodsReceipt { Id = gr, ReceiptNumber = "PN-15", ReceiptNo = "PN-15", SupplierId = b, WarehouseId = wh, ReceiptDate = Today.AddDays(-1), Status = "Posted" });
                db.GoodsReceiptLine.Add(new GoodsReceiptLine { Id = Guid.NewGuid(), GoodsReceiptId = gr, IngredientId = chicken, ReceivedQuantity = 18m, SupplierDeclaredQuantity = 20m, UnitCost = 50_000m });
                return Task.CompletedTask;
            });
            return new Ctx(f, chicken, a, b, p1, gr);
        }

        [Fact]
        public async Task Dashboard_weights_by_mass_ranks_real_price_and_raises_alerts()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var d = (await c.GetResultAsync("/api/WasteReport/GetDashboard")).Ok();

            d.GetProperty("prepOrderCount").GetInt32().Should().Be(2);
            d.GetProperty("prepWastePercent").GetDecimal().Should().BeApproximately(34m / 180m * 100m, 0.0001m, "bình quân theo khối lượng, không cộng trung bình %");
            d.GetProperty("prepWasteAmount").GetDecimal().Should().Be(Math.Round(7_000_000m * 0.1m + 5_780_000m * 0.3m, 0));
            d.GetProperty("missingWeighCount").GetInt32().Should().Be(1, "phiếu Nháp ngày trước chưa cân");
            d.GetProperty("deliveryShortAmount").GetDecimal().Should().Be(100_000m, "2 kg × 50.000");
            d.GetProperty("deliveryShortPercent").GetDecimal().Should().Be(10m);

            var sup = d.GetProperty("listSupplier").EnumerateArray().ToDictionary(r => r.GetProperty("supplierName").GetString()!);
            sup["NCC A"].GetProperty("purchasePrice").GetDecimal().Should().Be(70_000m);
            sup["NCC A"].GetProperty("wastePercent").GetDecimal().Should().Be(10m);
            sup["NCC A"].GetProperty("realPrice").GetDecimal().Should().Be(77_778m, "R13: 10.500.000 ÷ 135 kg");
            sup["NCC A"].GetProperty("isBest").GetBoolean().Should().BeTrue();
            sup["NCC A"].GetProperty("fewSamples").GetBoolean().Should().BeFalse();
            sup["NCC B"].GetProperty("realPrice").GetDecimal().Should().Be(207_273m, "2.280.000 ÷ 11 kg – giá mua rẻ hơn không có nghĩa rẻ hơn sau sơ chế");
            sup["NCC B"].GetProperty("isBest").GetBoolean().Should().BeFalse();
            sup["NCC B"].GetProperty("fewSamples").GetBoolean().Should().BeTrue();

            d.GetProperty("ingredientId").GetGuid().Should().Be(x.Chicken);
            d.GetProperty("listMonth").EnumerateArray().Select(m => m.GetString()).Should().Equal("T3", "T4", "T5", "T6", "T7", "T8");
            d.GetProperty("listSeries").GetArrayLength().Should().Be(2);
            d.GetProperty("overall").GetProperty("listValue")[5].GetDecimal().Should().BeApproximately(34m / 180m * 100m, 0.0001m);

            var alerts = d.GetProperty("listAlert").EnumerateArray().ToList();
            alerts.Should().HaveCount(2);
            var prep = alerts.Single(a => a.GetProperty("stage").GetString() == "PREP");
            prep.GetProperty("documentId").GetGuid().Should().Be(x.P1, "P1 30 % lệch TB 30 ngày (10 %) > 5 điểm; P0 không có số trước để so");
            prep.GetProperty("average").GetDecimal().Should().Be(10m);
            var del = alerts.Single(a => a.GetProperty("stage").GetString() == "DELIVERY");
            del.GetProperty("documentId").GetGuid().Should().Be(x.Receipt);
            del.GetProperty("supplierName").GetString().Should().Be("NCC B");

            // Tháng trước không có phiếu → không có số, không cảnh báo.
            var prev = (await c.GetResultAsync("/api/WasteReport/GetDashboard?month=2034-07-01")).Ok();
            prev.GetProperty("prepOrderCount").GetInt32().Should().Be(0);
            prev.GetProperty("listAlert").GetArrayLength().Should().Be(0);
            d.GetProperty("prevPrepWastePercent").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        }

        [Fact]
        public async Task Export_returns_excel_with_four_sheets()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var res = await c.GetAsync("/api/WasteReport/Export?month=2034-08-01");
            res.StatusCode.Should().Be(HttpStatusCode.OK);
            res.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            res.Content.Headers.ContentDisposition!.FileNameStar.Should().Be("Hao_hut_NCC_2034_08.xlsx");
            using var wb = new ClosedXML.Excel.XLWorkbook(await res.Content.ReadAsStreamAsync());
            wb.Worksheets.Select(w => w.Name).Should().StartWith(["Tong hop", "So NCC", "Canh bao", "Phieu so che"]); // SCB-4.3: + sheet định mức, kiểm kê
            wb.Worksheet("So NCC").RowsUsed().Count().Should().Be(3);
            wb.Worksheet("Phieu so che").RowsUsed().Count().Should().Be(3);
        }

        [Fact]
        public async Task Viewer_reads_but_cannot_export_and_others_are_denied()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            async Task<Guid> UserAsync(bool view, bool export)
            {
                Guid user = Guid.NewGuid(), group = Guid.NewGuid();
                await f.SeedAsync(async db =>
                {
                    db.User.Add(new User { Id = user, UserName = "w15-" + user.ToString("N")[..6], IsActive = true });
                    db.UserGroup.Add(new UserGroup { Id = group, Name = "W15-" + group.ToString("N")[..6] });
                    db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/dash-waste");
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = "Hao hụt & nhà cung cấp", MetaLink = "#/dash-waste", IsActive = true, LevelShow = 2 };
                        db.ObjectMenu.Add(menu);
                    }
                    if (view) db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowExport = export });
                });
                return user;
            }

            using var viewer = f.CreateAuthorizedClient(await UserAsync(true, false));
            (await viewer.GetAsync("/api/WasteReport/GetDashboard")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await viewer.GetAsync("/api/WasteReport/Export")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            using var exporter = f.CreateAuthorizedClient(await UserAsync(true, true));
            (await exporter.GetAsync("/api/WasteReport/Export")).StatusCode.Should().Be(HttpStatusCode.OK);
            using var nobody = f.CreateAuthorizedClient(await UserAsync(false, false));
            (await nobody.GetAsync("/api/WasteReport/GetDashboard")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }
}
