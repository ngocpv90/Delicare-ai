using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Purchasing.Xnk1CKit;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// XNK-1.6 (làn C – D-218 i, m, n): sửa số nhận bằng bút toán điều chỉnh (không xóa bút toán cũ), bắt buộc lý do, lịch sử cũ → mới; đơn mua tính lại trạng thái;
    /// hàng sơ chế sửa tới khi bếp cân (giá vốn lô sau sơ chế đúng); hàng khô sửa tới khi lô đã xuất; đã chuyển chứng từ MISA → chặn; số tăng → cập nhật phiếu xuất ca;
    /// quyền NV kho / quản lý kho; tem = số kiện, chỉ ghi "đã in" khi người dùng xác nhận.
    /// </summary>
    public class Xnk1CAdjustTests
    {
        private static Task<LegacyResult> Adjust(HttpClient c, Guid line, decimal qty, string? reason = "NCC giao thêm, cân lại")
            => c.PostFormAsync("/api/GoodsReceipt/AdjustReceived", ("GoodsReceiptLineId", line), ("NewQuantity", qty), ("Reason", reason));

        private static async Task<(Guid Ing, Guid Po, GoodsReceiptLine Line)> ReceivedDryAsync(Xnk1CKit k, HttpClient c, decimal ordered, decimal received, string code)
        {
            Guid ing = await k.IngredientAsync(code);
            var (po, lines) = await k.PoAsync("PO-" + code, (ing, ordered, k.Kg, 10_000));
            (await k.ReceiveAsync(c, ing, lines[0], received, shortDecision: "TOP_UP")).Ok();
            return (ing, po, await k.QueryAsync(db => db.GoodsReceiptLine.AsNoTracking().SingleAsync(l => l.IngredientId == ing)));
        }

        [Fact]
        public async Task Increase_posts_adjusting_entry_keeps_history_refreshes_order_and_syncs_shift_issue()
        {
            using var k = new Xnk1CKit();
            using var c = k.Client();
            var (ing, po, line) = await ReceivedDryAsync(k, c, 12, 10, "XC-A1");
            (await k.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.Id == po))).Status.Should().Be("PartiallyReceived");
            k.Spy.Calls.Clear();

            (await Adjust(c, line.Id, 12m, null)).Fail("lý do");
            (await Adjust(c, line.Id, 10m)).Fail("bằng số đang ghi");
            var res = (await Adjust(c, line.Id, 12m)).Ok();
            (res.GetProperty("oldQuantity").GetDecimal(), res.GetProperty("newQuantity").GetDecimal(), res.GetProperty("purchaseOrderStatus").GetString()).Should().Be((10m, 12m, "Received"));
            res.GetProperty("adjustedBy").GetProperty("userId").GetGuid().Should().Be(InMemoryApiFactory.UserId);

            var rows = await k.QueryAsync(db => db.InventoryTransaction.AsNoTracking().Where(t => t.IngredientId == ing).OrderBy(t => t.CreatedDate).ToListAsync());
            rows.Should().HaveCount(2, "bút toán gốc giữ nguyên + 1 bút toán điều chỉnh");
            (rows[0].TransactionType, rows[0].QuantityIn).Should().Be(("RECEIPT", 10m));
            (rows[1].TransactionType, rows[1].QuantityIn, rows[1].UnitCost, rows[1].ReferenceType, rows[1].ReferenceId).Should().Be(("ADJUSTMENT", 2m, (decimal?)10_000m, "GoodsReceipt", (Guid?)line.GoodsReceiptId));
            rows[1].Reason.Should().Be("NCC giao thêm, cân lại");
            var after = await k.QueryAsync(db => db.GoodsReceiptLine.AsNoTracking().SingleAsync(l => l.Id == line.Id));
            (after.ReceivedQuantity, after.AcceptedQuantity).Should().Be((12m, 12m));
            var log = await k.QueryAsync(db => db.AuditChange.AsNoTracking().SingleAsync(a => a.IdChange == line.Id && a.Action == "ReceiveAdjust"));
            log.Changes.Should().Contain("10 → 12").And.Contain("NCC giao thêm");
            (await k.QueryAsync(db => db.AuditChange.AnyAsync(a => a.IdChange == line.Id && a.EntityName == "GoodsReceiptLine" && a.Changes!.Contains("ReceivedQuantity"))))
                .Should().BeTrue("AuditChange tự động của DbContext giữ số cũ → mới (làn D đọc người sửa)");
            k.Spy.Calls.Should().ContainSingle().Which.IngredientIds.Should().Equal(ing);

            var actors = (await c.GetResultAsync($"/api/GoodsReceipt/GetLineActors?id={line.GoodsReceiptId}")).ListData.EnumerateArray().Single();
            actors.GetProperty("receivedBy").GetProperty("userId").GetGuid().Should().Be(InMemoryApiFactory.UserId);
            actors.GetProperty("listAdjust").EnumerateArray().Single().GetProperty("reason").GetString().Should().Be("NCC giao thêm, cân lại");
        }

        [Fact]
        public async Task Decrease_takes_stock_out_and_reopens_received_order()
        {
            using var k = new Xnk1CKit();
            using var c = k.Client();
            var (ing, po, line) = await ReceivedDryAsync(k, c, 10, 10, "XC-A2");
            (await k.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.Id == po))).Status.Should().Be("Received");

            (await Adjust(c, line.Id, 8m, "Cân lại thiếu 2 kg")).Ok().GetProperty("purchaseOrderStatus").GetString().Should().Be("PartiallyReceived");
            var adj = await k.QueryAsync(db => db.InventoryTransaction.AsNoTracking().SingleAsync(t => t.IngredientId == ing && t.TransactionType == "ADJUSTMENT"));
            adj.QuantityOut.Should().Be(2m);
            (await k.QueryAsync(db => db.InventoryBalance.AsNoTracking().Where(b => b.IngredientId == ing).SumAsync(b => b.OnHandQuantity))).Should().Be(8m);
            k.Spy.Calls.Should().HaveCount(1, "giảm số không gọi cập nhật phiếu xuất ca");
        }

        [Fact]
        public async Task Issued_lot_and_misa_exported_receipt_cannot_be_adjusted()
        {
            using var k = new Xnk1CKit();
            using var c = k.Client();
            var (ing, _, line) = await ReceivedDryAsync(k, c, 10, 10, "XC-A3");
            await k.SeedAsync(db =>
            {
                db.InventoryTransaction.Add(new InventoryTransaction
                {
                    Id = Guid.NewGuid(), TransactionType = "ISSUE", TransactionNumber = "XC-XK", WarehouseId = k.Wh, IngredientId = ing, MaterialLotId = line.LotId, UnitId = k.Kg,
                    QuantityOut = 1m, TransactionDate = Today.AddHours(9), CreatedDate = DateTime.Now.AddMinutes(5),
                });
                return Task.CompletedTask;
            });
            (await Adjust(c, line.Id, 9m)).Fail("dùng kiểm kê");

            var (_, _, line2) = await ReceivedDryAsync(k, c, 10, 10, "XC-B3");
            Guid key = new(MD5.HashData(Encoding.UTF8.GetBytes($"PURCHASE|{line2.GoodsReceiptId:N}")));
            await k.SeedAsync(db =>
            {
                db.AuditChange.Add(new AuditChange { Id = Guid.NewGuid(), IdChange = key, EntityName = "AccountingVoucher", Action = "Exported", CreatedDate = Today.AddHours(10), Changes = "[DEMO] XC" });
                return Task.CompletedTask;
            });
            (await Adjust(c, line2.Id, 11m)).Fail("MISA");
        }

        [Fact]
        public async Task Prep_line_adjusts_prep_input_until_kitchen_weighs()
        {
            using var k = new Xnk1CKit("FULL");
            using var c = k.Client();
            Guid meat = await k.IngredientAsync("XC-THIT4", requiresPrep: true, withPrepped: true);
            var (_, lines) = await k.PoAsync("PO-XC-A4", (meat, 10, k.Kg, 100_000));
            (await k.ReceiveAsync(c, meat, lines[0], 10m)).Ok();
            var line = await k.QueryAsync(db => db.GoodsReceiptLine.AsNoTracking().SingleAsync(l => l.IngredientId == meat));

            (await Adjust(c, line.Id, 8m, "Cân lại tại kho")).Ok();
            var order = await k.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync(p => p.IngredientId == meat));
            (order.InputQuantity, order.InputAmount).Should().Be(((decimal?)8m, (decimal?)800_000m));
            var pl = await k.QueryAsync(db => db.PrepOrderLine.AsNoTracking().SingleAsync(p => p.PrepOrderId == order.Id && !p.IsDeleted));
            (pl.InputQuantity, pl.InputAmount).Should().Be((8m, (decimal?)800_000m));

            (await PostJson(c, "/api/PrepOrder/SetOutput", new { id = order.Id, outputQuantity = 6m })).Ok();
            (await Adjust(c, line.Id, 9m)).Fail("đã ghi số cân");
            (await PostJson(c, "/api/PrepOrder/Post", new { id = order.Id })).Ok();
            var prepLot = await k.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(m => m.LotNumber!.Contains("SC")));
            prepLot.UnitCost.Should().Be(Math.Round(800_000m / 6m, 2), "giá vốn lô sau sơ chế theo số đã sửa");
        }

        [Fact]
        public async Task Only_warehouse_editors_can_adjust()
        {
            using var k = new Xnk1CKit();
            using var c = k.Client();
            var (_, _, line) = await ReceivedDryAsync(k, c, 10, 10, "XC-A5");
            Guid viewer = Guid.NewGuid(), group = Guid.NewGuid();
            await k.SeedAsync(db =>
            {
                db.User.Add(new User { Id = viewer, UserName = "xc-viewer", IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "XC xem", Code = "XC-VIEW" });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = viewer, UserGroupId = group });
                var menu = new ObjectMenu { Id = Guid.NewGuid(), Name = "Nhận hàng", MetaLink = "#/scm-gr", IsActive = true };
                db.ObjectMenu.Add(menu);
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true });
                return Task.CompletedTask;
            });
            using var v = k.Client(viewer);
            var resp = await v.PostAsync("/api/GoodsReceipt/AdjustReceived", LegacyHttp.Form(("GoodsReceiptLineId", line.Id), ("NewQuantity", 9m), ("Reason", "thử quyền")));
            resp.StatusCode.Should().Be(HttpStatusCode.Forbidden, "chỉ xem – không sửa số nhận");
        }

        [Fact]
        public async Task Labels_default_to_pack_count_and_are_marked_printed_only_after_confirm()
        {
            using var k = new Xnk1CKit();
            using var c = k.Client();
            Guid noodle = await k.IngredientAsync("XC-MI6", baseUnit: k.Pack);
            var (_, lines) = await k.PoAsync("PO-XC-A6", (noodle, 5, k.Pack, 10_000));
            (await k.ReceiveAsync(c, noodle, lines[0], 5m)).Ok();
            var lot = await k.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(m => m.IngredientId == noodle));

            var queue = (await c.GetResultAsync("/api/MaterialLot/GetLabelQueue?tab=pending")).Ok();
            var item = queue.GetProperty("listGroup").EnumerateArray().SelectMany(g => g.GetProperty("listItem").EnumerateArray()).Single(i => i.GetProperty("materialLotId").GetGuid() == lot.Id);
            item.GetProperty("suggestedCopies").GetInt32().Should().Be(5, "5 gói → 5 tem");

            var pdf = await c.PostAsJsonAsync("/api/MaterialLot/PrintLabels", new { listItem = new[] { new { materialLotId = lot.Id, copies = 5 } }, markPrinted = false });
            pdf.StatusCode.Should().Be(HttpStatusCode.OK);
            (await k.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(m => m.Id == lot.Id))).LabelPrintedAt.Should().BeNull("chưa xác nhận tem ra đủ");

            (await PostJson(c, "/api/MaterialLot/ConfirmLabelsPrinted", new { listItem = new[] { new { materialLotId = lot.Id, copies = 5 } } })).Ok().GetInt32().Should().Be(5);
            (await k.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(m => m.Id == lot.Id))).LabelPrintedAt.Should().NotBeNull();
            (await PostJson(c, "/api/MaterialLot/ConfirmLabelsPrinted", new { listItem = Array.Empty<object>() })).Fail();
        }
    }
}
