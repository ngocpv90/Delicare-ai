using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// KHO-2.4b (D-164 g): đề xuất hủy chung STOCK_DISPOSAL – nhân viên của kho đề xuất (lý do, SL ≤ tồn) → yêu cầu duyệt (chưa ghi sổ) → duyệt → Chờ hủy
    /// (thẻ việc WH_DISPOSE ở Kho hôm nay + Việc của tôi) → xác nhận hủy → bút toán WASTE có giá vốn, ReferenceType StockDisposal; xác nhận lần 2 bị chặn;
    /// chưa duyệt không hủy được; kho ngoài phạm vi bị chặn; từ chối → không ghi gì.
    /// </summary>
    public class StockDisposalTests
    {
        private static readonly DateTime Today = new(2034, 11, 20);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        [Fact]
        public async Task Propose_approve_then_staff_confirms_waste_with_cost()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            f.Settings["BusinessRules:ApprovalBlockSelfApproval"] = "false"; // tài khoản test là admin – vừa đề xuất vừa duyệt
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), ing = Guid.NewGuid(), lot = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "K24B", Name = "Kho 24b", WarehouseType = "COLD", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-24B", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "RAU24B", Name = "Rau cải 24b", BaseUnitId = kg, LotControl = true, Status = "Active" });
                db.MaterialLot.Add(new MaterialLot { Id = lot, IngredientId = ing, LotNumber = "LT-24B", LotNo = "LT-24B", ExpiryDate = Today.AddDays(2), ReceivedDate = Today, QcStatus = "DAT", QualityStatus = "DAT", Status = "Available", UnitCost = 25_000m });
                await new InventoryLedgerService(db).PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK-24B", WarehouseId = wh, IngredientId = ing, MaterialLotId = lot, UnitId = kg, QuantityIn = 20m, UnitCost = 25_000m });
            });
            using var c = f.CreateAuthorizedClient();

            (await PostJson(c, "/api/StockDisposal/Propose", new { warehouseId = wh, ingredientId = ing, materialLotId = lot, quantity = 25m, reason = "Rau dập nát" })).Fail("Không đủ");
            (await PostJson(c, "/api/StockDisposal/Propose", new { warehouseId = wh, ingredientId = ing, materialLotId = lot, quantity = 4m, reason = "x" })).Fail();
            var item = (await PostJson(c, "/api/StockDisposal/Propose", new { warehouseId = wh, ingredientId = ing, materialLotId = lot, quantity = 4m, reason = "Rau dập nát, úng" })).Ok();
            item.GetProperty("status").GetString().Should().Be(StockDisposalStatus.Pending);
            item.GetProperty("amount").GetDecimal().Should().Be(100_000m, "4 kg × 25.000");
            Guid id = item.GetProperty("id").GetGuid();
            (await f.QueryAsync(db => db.InventoryTransaction.CountAsync(t => t.TransactionType == "WASTE"))).Should().Be(0, "chưa duyệt chưa ghi sổ");

            // Chưa duyệt → không xác nhận hủy được.
            (await c.PostFormAsync("/api/StockDisposal/Confirm", ("Id", id))).Fail("chưa được duyệt");

            // Hộp duyệt chung: loại scm-disposal, mô tả có tiền.
            var pending = (await c.GetResultAsync("/api/ApprovalRequest/GetMyPending?type=scm-disposal")).ListData.EnumerateArray().ToList();
            pending.Should().ContainSingle(p => p.GetProperty("id").GetGuid() == id);
            (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", id), ("Approve", true), ("Note", "Đồng ý"))).Ok();

            var list = (await c.GetResultAsync("/api/StockDisposal/GetList")).Ok();
            list.GetProperty("approvedCount").GetInt32().Should().Be(1);
            var mine = (await c.GetResultAsync("/api/MyTask/GetMine")).Ok().GetProperty("listTask").EnumerateArray().Select(t => t.GetProperty("kind").GetString()).ToList();
            mine.Should().Contain("WH_DISPOSE");
            (await c.GetResultAsync("/api/WarehouseToday/GetToday")).Ok().GetProperty("listNow")[0].GetProperty("kind").GetString().Should().Be("WH_DISPOSE");

            var done = (await c.PostFormAsync("/api/StockDisposal/Confirm", ("Id", id), ("Note", "Đã đổ bỏ"))).Ok();
            done.GetProperty("status").GetString().Should().Be(StockDisposalStatus.Done);
            var waste = await f.QueryAsync(db => db.InventoryTransaction.AsNoTracking().SingleAsync(t => t.TransactionType == "WASTE"));
            waste.QuantityOut.Should().Be(4m);
            waste.UnitCost.Should().Be(25_000m);
            waste.ReferenceType.Should().Be(StockDisposalStatus.ReferenceType);
            waste.MaterialLotId.Should().Be(lot);
            (await f.QueryAsync(db => db.InventoryBalance.AsNoTracking().Where(b => b.MaterialLotId == lot).SumAsync(b => b.OnHandQuantity))).Should().Be(16m);
            (await c.PostFormAsync("/api/StockDisposal/Confirm", ("Id", id))).Fail();
            (await c.GetResultAsync("/api/MyTask/GetMine")).Ok().GetProperty("listTask").EnumerateArray().Select(t => t.GetProperty("kind").GetString()).Should().NotContain("WH_DISPOSE");

            // Từ chối → không ghi gì.
            Guid id2 = (await PostJson(c, "/api/StockDisposal/Propose", new { warehouseId = wh, ingredientId = ing, materialLotId = lot, quantity = 2m, reason = "Nghi hỏng" })).Ok().GetProperty("id").GetGuid();
            (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", id2), ("Approve", false), ("Note", "Kiểm lại, còn dùng được"))).Ok();
            var rejected = (await c.GetResultAsync("/api/StockDisposal/GetList?status=Rejected")).Ok().GetProperty("listItem").EnumerateArray().ToList();
            rejected.Should().ContainSingle(r => r.GetProperty("id").GetGuid() == id2);
            (await f.QueryAsync(db => db.InventoryTransaction.CountAsync(t => t.TransactionType == "WASTE"))).Should().Be(1);
        }
    }
}
