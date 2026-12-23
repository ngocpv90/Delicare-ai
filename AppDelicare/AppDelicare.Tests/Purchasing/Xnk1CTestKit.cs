using System.Net.Http.Headers;
using System.Net.Http.Json;
using Autofac;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using AppDelicare.WebApi;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>XNK-1 làn C: bản ghi giả hợp đồng "hàng vừa vào tồn" (IShiftIssueSyncService – làn A) để kiểm việc gọi sau commit.</summary>
    public sealed class XnkSyncSpy : IShiftIssueSyncService
    {
        public sealed record Call(List<Guid> IngredientIds, string Source, Guid? SourceId, string? SourceNumber);

        public List<Call> Calls { get; } = [];
        public bool Throw { get; set; }

        public Task<ShiftIssueSyncResult> OnStockArrivedAsync(IReadOnlyCollection<Guid> ingredientIds, string sourceType, Guid? sourceId, string? sourceNumber)
        {
            lock (Calls)
            {
                Calls.Add(new Call([.. ingredientIds], sourceType, sourceId, sourceNumber));
            }
            if (Throw)
            {
                throw new InvalidOperationException("XC lỗi giả");
            }
            return Task.FromResult(new ShiftIssueSyncResult { AddedLineCount = 1, ListIssueNumber = ["XC-XK-0001"] });
        }

        public Task<ShiftIssueSyncResult> SyncOpenShiftsAsync(DateTime date) => Task.FromResult(new ShiftIssueSyncResult());

        // XNK-1.8 (gộp làn): làn A thêm 3 hàm vào hợp đồng (IShiftIssueSyncService.XnkA.cs) – bản giả của làn C chỉ kiểm việc gọi OnStockArrivedAsync, các hàm khác trả rỗng.
        public Task<ShiftIssueSyncResult> CreateShiftDraftsAsync(IReadOnlyCollection<Guid> productionOrderIds) => Task.FromResult(new ShiftIssueSyncResult());
        public Task<List<XnkOrderNeedModel>> GetOrderNeedsAsync(IReadOnlyCollection<Guid> productionOrderIds) => Task.FromResult(new List<XnkOrderNeedModel>());
        public Task<AppDelicare.Data.Interface.IResult<int>> ResolveDecreaseAsync(XnkShiftDecreaseRequest request)
            => Task.FromResult<AppDelicare.Data.Interface.IResult<int>>(AppDelicare.Data.Repositories.Result<int>.Fail("XC bản giả", 0));
    }

    /// <summary>Máy chủ thử làn C: InMemoryApiFactory + thay IShiftIssueSyncService bằng <see cref="XnkSyncSpy"/> (Autofac – ConfigureTestContainer).</summary>
    public sealed class Xnk1CKit : IDisposable
    {
        public static readonly DateTime Today = new(2035, 3, 12);

        public InMemoryApiFactory Factory { get; }
        public WebApplicationFactory<Program> App { get; }
        public XnkSyncSpy Spy { get; } = new();
        public Guid Wh { get; } = Guid.NewGuid();
        public Guid Kg { get; } = Guid.NewGuid();
        public Guid Box { get; } = Guid.NewGuid();
        public Guid Pack { get; } = Guid.NewGuid();
        public Guid Sup { get; } = Guid.NewGuid();

        public Xnk1CKit(string prepMode = "OFF")
        {
            Factory = new InMemoryApiFactory();
            Factory.Clock.FixedNow = Today.AddHours(8);
            Factory.Settings["BusinessRules:GoodsReceiptAutoPostAfterQc"] = "true";
            Factory.Settings["BusinessRules:Qc:Mode"] = "GATE";
            Factory.Settings["BusinessRules:Prep:Mode"] = prepMode;
            Factory.Settings["BusinessRules:Waste:ControlDaysPerWeek"] = "0";
            Factory.Settings["BusinessRules:Receiving:SpotCheckCount"] = "0";
            // Decorator: áp bất kể thứ tự đăng ký (Startup.ConfigureContainer chạy sau hành động của host).
            Factory.ConfigureTestContainer = cb => cb.RegisterDecorator<IShiftIssueSyncService>((_, _, _) => Spy);
            App = Factory;
            SeedAsync(db =>
            {
                db.User.Add(new User { Id = InMemoryApiFactory.UserId, UserName = "test-admin", IsAdmin = true, IsActive = true });
                db.Warehouse.Add(new Warehouse { Id = Wh, Code = "XC-KHO", Name = "Kho nhận XC", WarehouseType = "RAW", Status = "Active" });
                db.UnitMeasure.AddRange(new UnitMeasure { Id = Kg, Code = "KG", Name = "kg" }, new UnitMeasure { Id = Box, Code = "THUNG-XC", Name = "thùng" },
                    new UnitMeasure { Id = Pack, Code = "GOI-XC", Name = "gói" });
                db.Supplier.Add(new Supplier { Id = Sup, Code = "XC", Name = "NCC XC", Status = "Active" });
                return Task.CompletedTask;
            }).GetAwaiter().GetResult();
        }

        public HttpClient Client(Guid? user = null)
        {
            var c = App.CreateClient();
            c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", InMemoryApiFactory.CreateToken(user ?? InMemoryApiFactory.UserId));
            return c;
        }

        public async Task SeedAsync(Func<DatabaseContext, Task> seed)
        {
            using var scope = App.Services.CreateScope();
            var actor = scope.ServiceProvider.GetRequiredService<ICurrentActor>();
            var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            using (actor.BeginScope(ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
            {
                await seed(db);
                await db.SaveChangesAsync();
            }
        }

        public async Task<T> QueryAsync<T>(Func<DatabaseContext, Task<T>> query)
        {
            using var scope = App.Services.CreateScope();
            return await query(scope.ServiceProvider.GetRequiredService<DatabaseContext>());
        }

        public async Task<Guid> IngredientAsync(string code, bool requiresPrep = false, Guid? baseUnit = null, bool expiry = false, int? shelfLife = null, bool withPrepped = false)
        {
            Guid id = Guid.NewGuid();
            await SeedAsync(db =>
            {
                db.Ingredient.Add(new Ingredient
                {
                    Id = id, Code = code, Name = "NL " + code, BaseUnitId = baseUnit ?? Kg, StorageType = "DRY", QcRequired = false, LotControl = true, ExpiryControl = expiry,
                    ShelfLifeDays = shelfLife, Status = "Active", ProcessState = "RAW", RequiresPrep = requiresPrep,
                });
                if (withPrepped)
                {
                    db.Ingredient.Add(new Ingredient { Id = Guid.NewGuid(), Code = code + "-SC", Name = "NL " + code + " (sơ chế)", BaseUnitId = Kg, StorageType = "DRY", ProcessState = "PREPPED", SourceIngredientId = id, Status = "Active", ShelfLifeDays = 1 });
                }
                return Task.CompletedTask;
            });
            return id;
        }

        public async Task<(Guid Po, List<Guid> Lines)> PoAsync(string no, params (Guid Ing, decimal Qty, Guid Unit, decimal Price)[] lines)
        {
            Guid po = Guid.NewGuid();
            var ids = lines.Select(_ => Guid.NewGuid()).ToList();
            await SeedAsync(db =>
            {
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = no, PONo = no, SupplierId = Sup, OrderDate = Today.AddDays(-2), ExpectedDeliveryDate = Today.AddHours(7), Status = "Approved" });
                for (int i = 0; i < lines.Length; i++)
                {
                    var l = lines[i];
                    db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = ids[i], PurchaseOrderId = po, IngredientId = l.Ing, Quantity = l.Qty, UnitId = l.Unit, UomId = l.Unit, UnitPrice = l.Price, LineAmount = l.Qty * l.Price, Amount = l.Qty * l.Price });
                }
                return Task.CompletedTask;
            });
            return (po, ids);
        }

        public static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        /// <summary>Nhận một dòng (CreateMany) – trả kết quả.</summary>
        public Task<LegacyResult> ReceiveAsync(HttpClient c, Guid ing, Guid poLine, decimal qty, DateTime? expiry = null, decimal? stockQuantity = null, string? shortDecision = null)
            => PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = Wh,
                listLine = new object[] { new { ingredientId = ing, listPurchaseOrderLineId = new[] { poLine }, receivedQuantity = qty, entryMethod = "TYPED", expiryDate = expiry?.ToString("yyyy-MM-dd"), stockQuantity, shortDecision } },
            });

        public void Dispose()
        {

            Factory.Dispose();
        }
    }
}
