using System.Net.Http.Json;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// MH-1.5 (D-217 g) – SQL Server dev: hai phiếu chọn "Gộp" vào cùng một đơn đã gửi NCC được duyệt cùng lúc → khóa <c>PoMerge</c> (NCC × ngày)
    /// tuần tự hóa: dòng đơn = 40 + 10 + 5 = 55, không mất phần nào, không sinh đơn thứ hai. Dữ liệu test gắn [DEMO], NCC / nguyên liệu riêng mỗi lần chạy.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public class Mh15MergeParallelSqlTests(ApiFactory factory)
    {
        [SkippableFact]
        public async Task Two_merge_slips_approved_in_parallel_both_land_on_the_sent_order()
        {
            Skip.If(factory.SkipReason != null, factory.SkipReason);
            string code = "M15P" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
            Guid sup = Guid.NewGuid(), ing = Guid.NewGuid();
            Guid unit;
            using (var s = factory.Services.CreateScope())
            {
                var db = s.ServiceProvider.GetRequiredService<DatabaseContext>();
                Guid adminId = await db.User.Where(u => u.UserName == "admin").Select(u => u.Id).SingleAsync();
                using var actor = s.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(adminId));
                unit = await db.UnitMeasure.Where(u => !u.IsDeleted).OrderBy(u => u.Code).Select(u => u.Id).FirstAsync();
                db.Supplier.Add(new Supplier { Id = sup, CreatedDate = DateTime.Now, CreatedBy = adminId, Code = code, Name = "[DEMO] NCC " + code, Status = "Active", Phone = "0900000000" });
                db.Ingredient.Add(new Ingredient { Id = ing, CreatedDate = DateTime.Now, CreatedBy = adminId, Code = code, Name = "[DEMO] Nguyên liệu " + code, BaseUnitId = unit });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), CreatedDate = DateTime.Now, CreatedBy = adminId, SupplierId = sup, IngredientId = ing, IsPreferred = true, UnitPrice = 10000m, PurchaseUomId = unit, Status = "Active", EffectiveFrom = DateTime.Today.AddDays(-1) });
                await db.SaveChangesAsync();
            }
            var day = DateTime.Today.AddDays(5);
            object Body(decimal q, string choice) => new
            {
                note = "[DEMO] MH-1.5 song song",
                listLine = new[] { new { ingredientId = ing, requiredDate = day.ToString("yyyy-MM-dd"), quantity = q, unitId = unit, supplierId = sup } },
                listMerge = new[] { new { supplierId = sup, day = day.ToString("yyyy-MM-dd"), choice } },
            };
            using var admin = factory.CreateAuthorizedClient();
            var first = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", Body(40m, "SPLIT")))).Ok();
            (await admin.DecideSlipAsync(first.SlipId(), true)).Ok();
            Guid poId;
            using (var s = factory.Services.CreateScope())
            {
                poId = await s.ServiceProvider.GetRequiredService<DatabaseContext>().PurchaseOrder.AsNoTracking()
                    .Where(p => p.SupplierId == sup && !p.IsDeleted).Select(p => p.Id).SingleAsync();
            }
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseOrder/MarkSentGroup", new { listPurchaseOrderId = new[] { poId }, channel = "ZALO", note = "[DEMO]" }))).Ok();

            var a = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", Body(10m, "MERGE")))).Ok();
            var b = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", Body(5m, "MERGE")))).Ok();
            using var c1 = factory.CreateAuthorizedClient();
            using var c2 = factory.CreateAuthorizedClient();
            var results = await Task.WhenAll(c1.DecideSlipAsync(a.SlipId(), true), c2.DecideSlipAsync(b.SlipId(), true));
            results.Should().OnlyContain(r => r.Code == 200);

            using (var s = factory.Services.CreateScope())
            {
                var db = s.ServiceProvider.GetRequiredService<DatabaseContext>();
                var pos = await db.PurchaseOrder.AsNoTracking().Where(p => p.SupplierId == sup && !p.IsDeleted && p.Status != "Cancelled").ToListAsync();
                pos.Should().ContainSingle(p => p.Id == poId, "gộp: không sinh đơn thứ hai");
                pos.Single().Status.Should().Be("Sent");
                pos.Single().DecreasePending.Should().BeTrue();
                (await db.PurchaseOrderLine.AsNoTracking().Where(l => l.PurchaseOrderId == poId && !l.IsDeleted).SumAsync(l => l.Quantity)).Should().Be(55m);
            }
        }
    }
}
