using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// G2-HN-1 (UAT-FULL-2: Mua hàng mở 3,6 – 4,2 s): tính nhu cầu nhiều ngày gom truy vấn – bản gộp phải cho cùng kết quả như bản cũ.
    /// (1) số đã nhận theo PO: 1 truy vấn cho nhiều PO = gọi từng PO; (2) nguyên liệu "Đang nhập – sơ chế": lọc trong bộ nhớ = câu lồng cũ.
    /// </summary>
    public class G2Hn1BatchTotalsTests
    {
        [Fact]
        public async Task Batch_receipt_totals_equal_per_po_totals()
        {
            using var f = new InMemoryApiFactory();
            Guid po1 = Guid.NewGuid(), po2 = Guid.NewGuid(), po3 = Guid.NewGuid(), a = Guid.NewGuid(), b = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                void Receipt(Guid po, string status, params (Guid Ing, decimal Rec, decimal Acc)[] lines)
                {
                    var r = new GoodsReceipt { Id = Guid.NewGuid(), PurchaseOrderId = po, Status = status, ReceiptNo = "GR-" + Guid.NewGuid().ToString("N")[..6] };
                    db.GoodsReceipt.Add(r);
                    foreach (var (ing, rec, acc) in lines)
                    {
                        db.GoodsReceiptLine.Add(new GoodsReceiptLine { Id = Guid.NewGuid(), GoodsReceiptId = r.Id, IngredientId = ing, ReceivedQuantity = rec, AcceptedQuantity = acc });
                    }
                }
                Receipt(po1, GoodsReceiptStatus.Posted, (a, 10m, 9m), (b, 5m, 5m));
                Receipt(po1, GoodsReceiptStatus.QcPending, (a, 3m, 0m));
                Receipt(po1, GoodsReceiptStatus.Cancelled, (a, 100m, 100m));
                Receipt(po2, GoodsReceiptStatus.Posted, (b, 7m, 6.5m));
                return Task.CompletedTask;
            });
            await f.QueryAsync(async db =>
            {
                var batch = await PurchasingRules.ReceiptTotalsAsync(db, [po1, po2, po3]);
                foreach (var po in new[] { po1, po2, po3 })
                {
                    var single = await PurchasingRules.ReceiptTotalsAsync(db, po);
                    (batch.GetValueOrDefault(po) ?? []).Should().BeEquivalentTo(single, $"PO {po}");
                }
                batch[po1][a].Should().Be((9m, 3m));
                return true;
            });
        }

        [Fact]
        public async Task Intake_ingredient_ids_keep_raw_with_prepped_form_only()
        {
            using var f = new InMemoryApiFactory();
            Guid rawWith = Guid.NewGuid(), rawWithout = Guid.NewGuid(), rawNoPrep = Guid.NewGuid(), prepped = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Ingredient.Add(new Ingredient { Id = rawWith, Code = "G2A", Name = "Thô có mã sơ chế", RequiresPrep = true, ProcessState = "RAW" });
                db.Ingredient.Add(new Ingredient { Id = rawWithout, Code = "G2B", Name = "Thô chưa có mã sơ chế", RequiresPrep = true, ProcessState = "RAW" });
                db.Ingredient.Add(new Ingredient { Id = rawNoPrep, Code = "G2C", Name = "Không cần sơ chế", RequiresPrep = false, ProcessState = "RAW" });
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "G2D", Name = "Đã sơ chế", ProcessState = "PREPPED", SourceIngredientId = rawWith });
                return Task.CompletedTask;
            });
            await f.QueryAsync(async db =>
            {
                (await InventoryLotRules.IntakeIngredientIdsAsync(db, [rawWith, rawWithout, rawNoPrep])).Should().BeEquivalentTo([rawWith]);
                (await InventoryLotRules.IntakeIngredientIdsAsync(db, [rawWithout])).Should().BeEmpty();
                (await InventoryLotRules.IntakeIngredientIdsAsync(db)).Should().Contain(rawWith).And.NotContain(rawWithout);
                return true;
            });
        }
    }
}
