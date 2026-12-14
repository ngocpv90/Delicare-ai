using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// WH2-E15-1 (UAT-FULL-2): phiếu xuất Nháp gắn sẵn lô L1; trước khi ghi sổ, L1 bị phiếu khác xuất bớt → ghi sổ tự chuyển phần thiếu sang lô L2
    /// (FEFO), báo "Đổi lô …"; không còn lô thay đủ → báo lỗi với số phiếu và số kiểu vi-VN (không mã máy, không "192.28").
    /// </summary>
    public class IssueRebalanceUf2Tests : IClassFixture<InMemoryApiFactory>
    {
        private static readonly DateTime Today = new(2026, 12, 20);
        private readonly InMemoryApiFactory _factory;

        public IssueRebalanceUf2Tests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = Today.AddHours(9);
        }

        private async Task<(Guid Warehouse, Guid Rice, Guid L1, Guid L2)> SeedAsync(string code, decimal l2Qty)
        {
            Guid warehouse = Guid.NewGuid(), kg = Guid.NewGuid(), rice = Guid.NewGuid(), l1 = Guid.NewGuid(), l2 = Guid.NewGuid();
            await _factory.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = warehouse, Code = code, Name = "Kho khô " + code, Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-" + code, Name = "kg", DecimalPrecision = 3 });
                db.Ingredient.Add(new Ingredient { Id = rice, Code = "GAO-" + code, Name = "Gạo " + code, BaseUnitId = kg });
                var ledger = new InventoryLedgerService(db);
                foreach (var (name, id, qty, days) in new[] { ("L1", l1, 10m, 5), ("L2", l2, l2Qty, 30) })
                {
                    db.MaterialLot.Add(new MaterialLot
                    {
                        Id = id, IngredientId = rice, LotNumber = name + "-" + code, LotNo = name + "-" + code, ExpiryDate = Today.AddDays(days),
                        ReceivedDate = Today.AddDays(-3), QcStatus = "DAT", QualityStatus = "DAT", Status = "Available", UnitCost = 20000,
                    });
                    await ledger.PostAsync(new InventoryPostRequest
                    {
                        TransactionType = "RECEIPT", TransactionNumber = "NK-" + name + code, WarehouseId = warehouse, IngredientId = rice, MaterialLotId = id, UnitId = kg, QuantityIn = qty, UnitCost = 20000,
                    });
                }
            });
            return (warehouse, rice, l1, l2);
        }

        private static async Task<LegacyResult> Json(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private static object Other(Guid wh, Guid rice, Guid lot, decimal qty) => new
        {
            warehouseId = wh, issueKind = "OTHER", reason = "[DEMO] thử đổi lô",
            listLine = new[] { new { ingredientId = rice, quantity = qty, materialLotId = (Guid?)lot } },
        };

        [Fact]
        public async Task Post_moves_shortage_of_pinned_lot_to_next_lot()
        {
            var (wh, rice, l1, l2) = await SeedAsync("RB1", 20m);
            using var c = _factory.CreateAuthorizedClient();
            Guid draft = (await Json(c, "/api/MaterialIssue/Create", Other(wh, rice, l1, 7.5m))).Ok().GetProperty("materialIssue").GetProperty("id").GetGuid();
            // Phiếu khác xuất bớt L1 (tạo + ghi sổ) → L1 còn 10 − 7,5 (phiếu nháp chưa trừ) … ghi sổ phiếu thứ hai lấy 5 → L1 còn 5 < 7,5.
            Guid other = (await Json(c, "/api/MaterialIssue/Create", Other(wh, rice, l1, 5m))).Ok().GetProperty("materialIssue").GetProperty("id").GetGuid();
            (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", other))).Ok();

            var posted = (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", draft))).Ok();
            posted.GetProperty("materialIssue").GetProperty("status").GetString().Should().Be("Issued");
            posted.GetProperty("listWarning").EnumerateArray().Select(w => w.GetString()).Should().Contain(w => w!.Contains("Đổi lô L1-RB1 → L2-RB1") && w.Contains("2,5"));
            var lines = await _factory.QueryAsync(db => db.MaterialIssueLine.AsNoTracking().Where(l => l.MaterialIssueId == draft && !l.IsDeleted).ToListAsync());
            lines.Should().HaveCount(2);
            lines.Single(l => l.MaterialLotId == l1).Quantity.Should().Be(5m);
            lines.Single(l => l.MaterialLotId == l2).Quantity.Should().Be(2.5m);
            decimal l1Left = await _factory.QueryAsync(db => db.InventoryBalance.AsNoTracking().Where(b => b.MaterialLotId == l1).SumAsync(b => b.OnHandQuantity));
            l1Left.Should().Be(0m);
        }

        [Fact]
        public async Task Post_without_replacement_lot_reports_issue_number_and_vi_numbers()
        {
            var (wh, rice, l1, _) = await SeedAsync("RB2", 0.5m);
            using var c = _factory.CreateAuthorizedClient();
            var created = (await Json(c, "/api/MaterialIssue/Create", Other(wh, rice, l1, 7.5m))).Ok().GetProperty("materialIssue");
            Guid draft = created.GetProperty("id").GetGuid();
            Guid other = (await Json(c, "/api/MaterialIssue/Create", Other(wh, rice, l1, 5m))).Ok().GetProperty("materialIssue").GetProperty("id").GetGuid();
            (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", other))).Ok();

            // L1 còn 5, L2 chỉ 0,5 → thiếu 2,5 không đủ lô thay → không đổi gì, báo lỗi số kiểu vi-VN.
            (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", draft))).Fail("còn 5, cần 7,5");
            var lines = await _factory.QueryAsync(db => db.MaterialIssueLine.AsNoTracking().Where(l => l.MaterialIssueId == draft && !l.IsDeleted).ToListAsync());
            lines.Should().ContainSingle().Which.Quantity.Should().Be(7.5m);
        }
    }
}
