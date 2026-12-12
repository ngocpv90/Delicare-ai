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
    /// KHO-2.3 (D-164 d): Chờ in tem – lô còn tồn chưa in tem vào hàng chờ, nhóm theo đợt (Nhận hàng theo phiếu · Sau sơ chế · Kho bảo quản);
    /// lô hết tồn không vào; In tem (MaterialLot/PrintLabels) ghi LabelPrintedAt (lần đầu) + cộng LabelPrintCount, lô chuyển sang "Đã in hôm nay";
    /// cờ "Chưa in tem" trên gợi ý lô xuất; Kho hôm nay + Việc của tôi có thẻ việc WH_LABEL (cùng một hàm).
    /// </summary>
    public class LabelQueueTests
    {
        private static readonly DateTime Today = new(2034, 10, 3);

        [Fact]
        public async Task Pending_lots_group_by_session_print_marks_printed_and_feeds_today_tasks()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            Guid wh = Guid.NewGuid(), ks = Guid.NewGuid(), kg = Guid.NewGuid(), sup = Guid.NewGuid(), raw = Guid.NewGuid(), prepped = Guid.NewGuid();
            Guid gr = Guid.NewGuid(), grl = Guid.NewGuid();
            Guid lotRcv = Guid.NewGuid(), lotPrep = Guid.NewGuid(), lotKs = Guid.NewGuid(), lotEmpty = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Warehouse.AddRange(new Warehouse { Id = wh, Code = "K23", Name = "Kho mát 23", WarehouseType = "COLD", Status = "Active" },
                    new Warehouse { Id = ks, Code = "KS23", Name = "Kho bảo quản 23", WarehouseType = WarehouseTodayService.KitchenStoreType, Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-23", Name = "kg" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "S23", Name = "NCC Thịt 23", Status = "Active" });
                db.Ingredient.AddRange(new Ingredient { Id = raw, Code = "TH23", Name = "Thịt heo 23", BaseUnitId = kg, StorageType = "CHILLED", LotControl = true, Status = "Active" },
                    new Ingredient { Id = prepped, Code = "TH23-SC", Name = "Thịt heo 23 (sơ chế)", BaseUnitId = kg, StorageType = "CHILLED", ProcessState = "PREPPED", SourceIngredientId = raw, Status = "Active" });
                db.GoodsReceipt.Add(new GoodsReceipt { Id = gr, ReceiptNumber = "NH-23", ReceiptNo = "NH-23", SupplierId = sup, WarehouseId = wh, ReceiptDate = Today, Status = "Posted" });
                db.GoodsReceiptLine.Add(new GoodsReceiptLine { Id = grl, GoodsReceiptId = gr, IngredientId = raw, Quantity = 20, ReceivedQuantity = 20, AcceptedQuantity = 20, UomId = kg, UnitId = kg });
                db.PrepOrder.Add(new PrepOrder { Id = Guid.NewGuid(), PrepOrderNumber = "SC-23", PrepDate = Today, WarehouseId = wh, IngredientId = raw, PreppedIngredientId = prepped, Status = "Posted", OutputLotId = lotPrep, PostedAt = Today.AddHours(8) });
                var ledger = new InventoryLedgerService(db);
                foreach (var (id, ing, w, no, qty, line) in new[] { (lotRcv, raw, wh, "LT-23-R", 20m, (Guid?)grl), (lotPrep, prepped, wh, "LT-23-P", 8m, null), (lotKs, prepped, ks, "LT-23-K", 3m, null), (lotEmpty, raw, wh, "LT-23-E", 0m, null) })
                {
                    db.MaterialLot.Add(new MaterialLot { Id = id, IngredientId = ing, LotNumber = no, LotNo = no, ExpiryDate = Today.AddDays(5), ReceivedDate = Today, QcStatus = "DAT", QualityStatus = "DAT", Status = "Available", UnitCost = 1000, GoodsReceiptLineId = line });
                    if (qty > 0)
                        await ledger.PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK-" + no, WarehouseId = w, IngredientId = ing, MaterialLotId = id, UnitId = kg, QuantityIn = qty, UnitCost = 1000 });
                }
            });
            using var c = f.CreateAuthorizedClient();

            var q = (await c.GetResultAsync("/api/MaterialLot/GetLabelQueue")).Ok();
            q.GetProperty("pendingCount").GetInt32().Should().Be(3, "lô hết tồn không cần in tem");
            q.GetProperty("listSource").EnumerateArray().Select(s => s.GetProperty("code").GetString()).Should().BeEquivalentTo(["RECEIPT", "PREP", "KSTORE"]);
            var groups = q.GetProperty("listGroup").EnumerateArray().ToList();
            groups.Should().HaveCount(3);
            var rcv = groups.Single(g => g.GetProperty("source").GetString() == "RECEIPT");
            rcv.GetProperty("name").GetString().Should().Contain("NCC Thịt 23").And.Contain("NH-23");
            rcv.GetProperty("listItem")[0].GetProperty("materialLotId").GetGuid().Should().Be(lotRcv);
            groups.Single(g => g.GetProperty("source").GetString() == "PREP").GetProperty("name").GetString().Should().StartWith("Sau sơ chế · 08:00");
            groups.Single(g => g.GetProperty("source").GetString() == "KSTORE").GetProperty("listItem")[0].GetProperty("warehouseName").GetString().Should().Be("Kho bảo quản 23");
            (await c.GetResultAsync("/api/MaterialLot/GetLabelQueue?source=PREP")).Ok().GetProperty("listGroup").GetArrayLength().Should().Be(1);

            // Gợi ý lô xuất: lô chưa in tem có cờ LabelPending.
            var rows = await f.QueryAsync(db => InventoryLotRules.LoadAsync(db, Today, 7, wh, raw));
            rows.Single(r => r.MaterialLotId == lotRcv).LabelPending.Should().BeTrue();

            // Kho hôm nay + Việc của tôi: thẻ việc WH_LABEL.
            var today = (await c.GetResultAsync("/api/WarehouseToday/GetToday")).Ok();
            today.GetProperty("labelPendingCount").GetInt32().Should().Be(3);
            today.GetProperty("canPrintLabel").GetBoolean().Should().BeTrue();
            today.GetProperty("listNow").EnumerateArray().Select(t => t.GetProperty("kind").GetString()).Should().Contain("WH_LABEL");
            (await c.GetResultAsync("/api/MyTask/GetMine")).Ok().GetProperty("listTask").EnumerateArray()
                .Should().Contain(t => t.GetProperty("kind").GetString() == "WH_LABEL" && t.GetProperty("link").GetString() == "#/scm-today?tab=rcv"); // KHO-3.2 / KHO-5.2: in tem ở Việc kho hôm nay › Nhận hàng

            // In loạt: lô nhận hàng 2 tem + lô sơ chế 1 tem → ghi đã in, rời hàng chờ.
            var pdf = await c.PostAsJsonAsync("/api/MaterialLot/PrintLabels", new { baseUrl = "https://app.test", listItem = new object[] { new { materialLotId = lotRcv, copies = 2 }, new { materialLotId = lotPrep, copies = 1 } } });
            pdf.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
            var first = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(l => l.Id == lotRcv));
            first.LabelPrintedAt.Should().NotBeNull();
            first.LabelPrintCount.Should().Be(2);
            var after = (await c.GetResultAsync("/api/MaterialLot/GetLabelQueue")).Ok();
            after.GetProperty("pendingCount").GetInt32().Should().Be(1);
            after.GetProperty("printedTodayCount").GetInt32().Should().Be(2);
            (await c.GetResultAsync("/api/WarehouseToday/GetToday")).Ok().GetProperty("labelPendingCount").GetInt32().Should().Be(1);

            // In lại (tab Đã in hôm nay): cộng số tem, giữ thời điểm in lần đầu.
            var printed = (await c.GetResultAsync("/api/MaterialLot/GetLabelQueue?tab=printed")).Ok();
            printed.GetProperty("listGroup").EnumerateArray().SelectMany(g => g.GetProperty("listItem").EnumerateArray()).Select(i => i.GetProperty("materialLotId").GetGuid())
                .Should().BeEquivalentTo([lotRcv, lotPrep]);
            f.Clock.FixedNow = Today.AddHours(10);
            await c.PostAsJsonAsync("/api/MaterialLot/PrintLabels", new { listItem = new object[] { new { materialLotId = lotRcv, copies = 1 } } });
            var again = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(l => l.Id == lotRcv));
            again.LabelPrintCount.Should().Be(3);
            again.LabelPrintedAt.Should().Be(first.LabelPrintedAt);

            // In hết → không còn thẻ việc.
            await c.PostAsJsonAsync("/api/MaterialLot/PrintLabels", new { listItem = new object[] { new { materialLotId = lotKs, copies = 1 } } });
            var done = (await c.GetResultAsync("/api/WarehouseToday/GetToday")).Ok();
            done.GetProperty("labelPendingCount").GetInt32().Should().Be(0);
            done.GetProperty("listNow").EnumerateArray().Select(t => t.GetProperty("kind").GetString()).Should().NotContain("WH_LABEL");
        }
    }
}
