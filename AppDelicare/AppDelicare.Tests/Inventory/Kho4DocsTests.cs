using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// KHO-4 (D-185): tab "Lô & hạn dùng" của Tồn kho cần biết lô thuộc loại kho nào (Kho hàng hóa / Kho bảo quản) và NCC của lô
    /// (nút Trả NCC chỉ khi các lô chọn cùng 1 NCC). GetByLot trả thêm WarehouseType, SupplierId, SupplierName (chỉ đọc, không thêm cột).
    /// </summary>
    public class Kho4DocsTests
    {
        private static readonly DateTime Today = new(2034, 12, 6);

        [Fact]
        public async Task GetByLot_returns_warehouse_type_and_supplier()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            Guid raw = Guid.NewGuid(), kit = Guid.NewGuid(), kg = Guid.NewGuid(), ing = Guid.NewGuid(), sup = Guid.NewGuid(), l1 = Guid.NewGuid(), l2 = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = raw, Code = "KH-K4", Name = "Kho hàng K4", WarehouseType = "RAW", Status = "Active" });
                db.Warehouse.Add(new Warehouse { Id = kit, Code = "BQ-K4", Name = "Kho bảo quản K4", WarehouseType = "KITCHEN", Status = "Active" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "NCC-K4", Name = "NCC Rau K4" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-K4", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "RAU-K4", Name = "Rau K4", BaseUnitId = kg, ProcessState = "RAW", LotControl = true, Status = "Active" });
                db.MaterialLot.Add(new MaterialLot { Id = l1, IngredientId = ing, SupplierId = sup, LotNumber = "LO-K4-1", LotNo = "LO-K4-1", ExpiryDate = Today.AddDays(1), ReceivedDate = Today.AddDays(-1), QcStatus = "DAT" });
                db.MaterialLot.Add(new MaterialLot { Id = l2, IngredientId = ing, LotNumber = "LO-K4-2", LotNo = "LO-K4-2", ExpiryDate = Today.AddDays(5), ReceivedDate = Today.AddDays(-1), QcStatus = "DAT" });
                await db.SaveChangesAsync();
                var ledger = new InventoryLedgerService(db);
                await ledger.PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK-K4-1", WarehouseId = raw, IngredientId = ing, MaterialLotId = l1, UnitId = kg, QuantityIn = 5m, UnitCost = 10_000m });
                await ledger.PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK-K4-2", WarehouseId = kit, IngredientId = ing, MaterialLotId = l2, UnitId = kg, QuantityIn = 3m, UnitCost = 10_000m });
            });
            using var c = f.CreateAuthorizedClient();

            var r = await c.GetResultAsync($"/api/InventoryBalance/GetByLot?ingredientId={ing}");
            r.Code.Should().Be(200, r.Message);
            var rows = r.ListData.EnumerateArray().ToList();
            var a = rows.Single(x => x.GetProperty("lotNumber").GetString() == "LO-K4-1");
            a.GetProperty("warehouseType").GetString().Should().Be("RAW");
            a.GetProperty("supplierId").GetGuid().Should().Be(sup);
            a.GetProperty("supplierName").GetString().Should().Be("NCC Rau K4");
            var b = rows.Single(x => x.GetProperty("lotNumber").GetString() == "LO-K4-2");
            b.GetProperty("warehouseType").GetString().Should().Be("KITCHEN");
            b.GetProperty("supplierName").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null, "lô không có NCC");
        }
    }
}
