using System.Globalization;
using System.Text.RegularExpressions;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// XNK-1.1 (làn A – D-218 c, d, f): phiếu xuất theo ca tự cập nhật.
    /// <list type="bullet">
    /// <item><b>Lưu trữ:</b> phiếu xuất ca vẫn là phiếu theo <b>lệnh SX × kho</b> (<c>MaterialIssue.ProductionOrderId</c> – giá vốn, truy xuất, giữ chỗ theo lệnh dùng cột này);
    /// "mỗi kho một phiếu cho ca" (D-218 d) = nhóm kế hoạch × ca × kho trên màn Xuất cho bếp + Ghi sổ theo kho (<c>MaterialIssue/PostShiftByWarehouse</c>).
    /// Nguyên liệu nằm ở kho nào thì vào phiếu kho đó (một nguyên liệu ở hai kho → hai phiếu); thiếu một món không làm hỏng cả phiếu.</item>
    /// <item><b>Hàng vào tồn</b> (<see cref="OnStockArrivedAsync"/>, làn C gọi sau commit) / <b>chạy bù</b> (<see cref="SyncOpenShiftsAsync"/>): phần còn thiếu của các lệnh
    /// chưa nấu xong (hôm nay + ngày mai) giữ chỗ bù bằng <see cref="ReservationRules.ReserveAsync"/> (một luật giữ chỗ – chế độ <see cref="ReserveTopUp"/>), lệnh nấu sớm hơn trước;
    /// <b>chỉ phần vừa giữ thêm</b> được thêm vào phiếu Nháp (số người dùng đã sửa trên phiếu không bị ghi đè); phiếu đã ghi sổ → phiếu Nháp mới. Dòng thêm ghi vết
    /// <see cref="ConstantHelper.Message.XnkShiftAutoAdded"/>. Gọi lại không cộng trùng (giữ chỗ đã đủ → không có phần thêm).</item>
    /// <item><b>Cùng lúc:</b> <see cref="ReservationRules.TopUpGate"/> (trong tiến trình) + <c>sp_getapplock</c> <see cref="ReservationRules.TopUpLock"/> (nhiều tiến trình).</item>
    /// <item><b>Giảm suất sau chốt</b> (D-218 f): <see cref="ProductionPlanService"/> ghi AuditChange <see cref="DecreaseAction"/> trên lệnh; số cần = công thức × (suất mẻ chưa hủy − giảm);
    /// kho chọn Lấy số mới / Giữ số cũ (<see cref="ResolveDecreaseAsync"/>).</item>
    /// </list>
    /// </summary>
    public partial class ShiftIssueSyncService(IUnitOfWork unitOfWork, IUomConversionService conversion, IClock clock, IOptions<BusinessRulesOptions> rules,
        IDocumentNumberService documentNumberService, ICurrentActor currentActor) : IShiftIssueSyncService
    {
        private readonly BusinessRulesOptions _rules = rules.Value;
        /// <summary>Hôm nay + n ngày tới còn tự thêm vào phiếu ca (<c>BusinessRules:Issue:ShiftTopUpDaysAhead</c>, tối thiểu 0).</summary>
        private int DaysAhead => Math.Max(0, _rules.Issue.ShiftTopUpDaysAhead);
        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

        /// <summary>AuditChange.Action ghi phần giảm suất sau chốt của lệnh SX (Changes: "- Giảm suất sau chốt: 13 phần – đơn …").</summary>
        public const string DecreaseAction = "XnkPortionDecrease";
        public const string DecreaseEntity = "ProductionOrder";
        private static readonly Regex DecreaseRx = new(@"Giảm suất sau chốt: ([0-9]+(?:\.[0-9]+)?) phần", RegexOptions.Compiled);
        /// <summary>Ghi chú phiếu xuất Nháp khi kho chọn Giữ số cũ (D-218 f) – kèm giờ để biết có lần giảm mới sau đó.</summary>
        public const string KeepText = "Giữ số cũ khi giảm suất";
        private static readonly Regex KeepRx = new(KeepText + @" – (\d{2}/\d{2}/\d{4} \d{2}:\d{2}:\d{2})", RegexOptions.Compiled);

        public static string DecreaseChange(decimal portions, string? orderNo, string? reason)
            => $"- Giảm suất sau chốt: {portions.ToString("0.####", CultureInfo.InvariantCulture)} phần – đơn {orderNo}" + (string.IsNullOrWhiteSpace(reason) ? string.Empty : " – " + reason.Trim());

        /// <summary>Giờ "Giữ số cũ" mới nhất trên ghi chú phiếu (null = chưa giữ).</summary>
        public static DateTime? KeptAt(string? note)
            => note == null ? null : KeepRx.Matches(note)
                .Select(m => DateTime.TryParseExact(m.Groups[1].Value, "dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : (DateTime?)null)
                .Where(d => d != null).DefaultIfEmpty(null).Max();

        // ------------------------------------------------------------------ hợp đồng XNK-1.0

        public async Task<ShiftIssueSyncResult> OnStockArrivedAsync(IReadOnlyCollection<Guid> ingredientIds, string sourceType, Guid? sourceId, string? sourceNumber)
        {
            if (!_rules.Issue.ShiftAutoTopUp || ingredientIds.Count == 0)
            {
                return new ShiftIssueSyncResult();
            }
            DateTime today = clock.Today;
            var orders = await OpenOrdersAsync(today, today.AddDays(DaysAhead + 1));
            string source = sourceType == StockArrivalSource.PrepIntake ? "vừa nhập kho sau sơ chế" : "vừa nhập kho";
            string number = string.IsNullOrWhiteSpace(sourceNumber) ? clock.Now.ToString("HH:mm", Vi) : sourceNumber.Trim();
            return await TopUpAsync(orders, [.. ingredientIds], string.Format(ConstantHelper.Message.XnkShiftAutoAdded, source, number));
        }

        public async Task<ShiftIssueSyncResult> SyncOpenShiftsAsync(DateTime date)
        {
            if (!_rules.Issue.ShiftAutoTopUp)
            {
                return new ShiftIssueSyncResult();
            }
            DateTime today = clock.Today, from = date.Date < today ? today : date.Date;
            if (from > today.AddDays(DaysAhead))
            {
                return new ShiftIssueSyncResult();
            }
            var orders = await OpenOrdersAsync(from, from == today ? today.AddDays(DaysAhead + 1) : from.AddDays(1));
            return await TopUpAsync(orders, null, string.Format(ConstantHelper.Message.XnkShiftAutoAdded, "vừa nhập kho", "chạy bù " + clock.Now.ToString("HH:mm", Vi)));
        }

        // ------------------------------------------------------------------ phát hành lệnh (ProductionPlanService.Issue)

        /// <summary>Phát hành / lệnh bổ sung: đưa giữ chỗ đang có của từng lệnh vào phiếu xuất ca Nháp – mỗi kho đang có hàng một phiếu (D-218 d).</summary>
        public async Task<ShiftIssueSyncResult> CreateShiftDraftsAsync(IReadOnlyCollection<Guid> productionOrderIds)
        {
            var result = new ShiftIssueSyncResult();
            var db = unitOfWork.DbContext;
            var orders = await db.ProductionOrder.AsNoTracking().Where(o => productionOrderIds.Contains(o.Id) && !o.IsDeleted).ToListAsync();
            if (orders.Count == 0)
            {
                return result;
            }
            await ReservationRules.TopUpGate.WaitAsync();
            try
            {
                using var tran = await unitOfWork.OpenTransaction();
                try
                {
                    await DbLocks.AcquireAsync(db, ReservationRules.TopUpLock);
                    var ctx = await PlaceContext.LoadAsync(db, orders);
                    var touched = new HashSet<Guid>();
                    foreach (var order in await SortAsync(db, orders))
                    {
                        var held = (await ReservationRules.Open(db).AsNoTracking().Where(r => r.ProductionOrderId == order.Id && r.ReservedQuantity > 0).ToListAsync())
                            .GroupBy(r => (r.IngredientId, r.UnitId)).Select(g => (g.Key.IngredientId, g.Key.UnitId, Qty: g.Sum(r => r.ReservedQuantity))).ToList();
                        var onDraft = await DraftQuantitiesAsync(db, order.Id);
                        foreach (var (ingredientId, unitId, qty) in held)
                        {
                            decimal need = qty - onDraft.GetValueOrDefault((ingredientId, unitId));
                            if (need <= 0)
                            {
                                continue;
                            }
                            decimal placed = await PlaceAsync(db, ctx, order, ingredientId, unitId, need, null, creating: true, result);
                            if (placed < need)
                            {
                                await UnreserveAsync(db, order.Id, ingredientId, unitId, need - placed);
                                touched.Add(ingredientId);
                                result.ListWarning.Add(string.Format(ConstantHelper.Message.XnkShiftNotPlaced, ctx.OrderNo(order), ctx.IngredientName(ingredientId),
                                    ProductionRules.NumVi(need - placed), ctx.UnitName(unitId)));
                            }
                        }
                    }
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Insert);
                    await ReservationRules.ReallocateAsync(db, touched, clock.Today);
                    unitOfWork.CommitTransaction();
                }
                catch
                {
                    unitOfWork.RollbackTransaction();
                    db.ChangeTracker.Clear();
                    throw;
                }
            }
            finally
            {
                ReservationRules.TopUpGate.Release();
            }
            result.ListIssueNumber = [.. result.ListIssueNumber.Distinct()];
            return result;
        }

        // ------------------------------------------------------------------ giữ chỗ bù + thêm vào phiếu

        private async Task<ShiftIssueSyncResult> TopUpAsync(List<ProductionOrder> orders, HashSet<Guid>? only, string lineNote)
        {
            var result = new ShiftIssueSyncResult();
            if (orders.Count == 0)
            {
                return result;
            }
            var db = unitOfWork.DbContext;
            currentActor.RequireActor();
            await ReservationRules.TopUpGate.WaitAsync();
            try
            {
                using var tran = await unitOfWork.OpenTransaction();
                try
                {
                    await DbLocks.AcquireAsync(db, ReservationRules.TopUpLock);
                    DateTime today = clock.Today;
                    var sorted = await SortAsync(db, orders);
                    var ids = sorted.Select(o => o.Id).ToList();
                    var state = await ShiftNeedRules.LoadAsync(db, conversion, _rules, today, sorted);
                    if (only != null)
                    {
                        state.Rows.RemoveAll(r => !only.Contains(r.IngredientId));
                    }
                    if (!state.Rows.Any(r => r.Need > 0))
                    {
                        unitOfWork.RollbackTransaction();
                        return result;
                    }
                    var before = await HeldAsync(db, ids);
                    var touched = new HashSet<Guid>();
                    var covered = state.Rows.GroupBy(r => (r.OrderId, r.IngredientId, r.UnitId)).ToDictionary(g => g.Key, g => g.Sum(r => r.Issued + r.Supplied));
                    // Lệnh nấu sớm hơn trước (D-218 c): ReserveAsync giữ theo thứ tự danh sách lệnh; mỗi ngày SX một lượt (lô dùng được theo ngày).
                    foreach (var day in sorted.GroupBy(o => o.PlannedStartDate.Date).OrderBy(g => g.Key))
                    {
                        var (t, w) = await ReservationRules.ReserveAsync(db, conversion, [.. day], day.Key, today, _rules, r => db.MaterialReservation.Add(r),
                            new ReserveTopUp { Covered = covered, Portions = state.Portions, Ingredients = only });
                        touched.UnionWith(t);
                        if (only != null)
                        {
                            result.ListWarning.AddRange(w);
                        }
                    }
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                    var after = await HeldAsync(db, ids);
                    var ctx = await PlaceContext.LoadAsync(db, sorted);
                    foreach (var order in sorted)
                    {
                        foreach (var ((orderId, ingredientId, unitId), held) in after.Where(a => a.Key.OrderId == order.Id))
                        {
                            decimal delta = held - before.GetValueOrDefault((orderId, ingredientId, unitId));
                            if (delta <= 0)
                            {
                                continue;
                            }
                            decimal placed = await PlaceAsync(db, ctx, order, ingredientId, unitId, delta, lineNote, creating: false, result);
                            if (placed < delta)
                            {
                                // Không đặt được lên phiếu (lô bị chặn / chỉ có ở kho bảo quản) → trả phần giữ đó, lượt sau thử lại – giữ chỗ luôn khớp phiếu.
                                await UnreserveAsync(db, order.Id, ingredientId, unitId, delta - placed);
                            }
                            touched.Add(ingredientId);
                        }
                    }
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Insert);
                    await ReservationRules.ReallocateAsync(db, touched, today);
                    unitOfWork.CommitTransaction();
                }
                catch
                {
                    unitOfWork.RollbackTransaction();
                    db.ChangeTracker.Clear();
                    throw;
                }
            }
            finally
            {
                ReservationRules.TopUpGate.Release();
            }
            result.ListIssueNumber = [.. result.ListIssueNumber.Where(n => n.Length != 0).Distinct()];
            result.ListWarning = [.. result.ListWarning.Distinct()];
            return result;
        }

        /// <summary>Lệnh SX còn nấu (Phát hành / Đang SX) của kế hoạch đã duyệt / phát hành, có ca, ngày SX trong [from, to), còn mẻ chưa nấu xong (hoặc chưa có mẻ).</summary>
        private async Task<List<ProductionOrder>> OpenOrdersAsync(DateTime fromDate, DateTime toDate)
        {
            var db = unitOfWork.DbContext;
            var orders = await (from o in db.ProductionOrder.AsNoTracking()
                                join p in db.ProductionPlan.AsNoTracking() on o.ProductionPlanId equals p.Id
                                where !o.IsDeleted && !p.IsDeleted && (o.Status == ProductionOrderStatus.Released || o.Status == ProductionOrderStatus.InProgress)
                                      && (p.Status == ProductionPlanStatus.Approved || p.Status == ProductionPlanStatus.Released)
                                      && o.ShiftId != null && o.PlannedStartDate >= fromDate && o.PlannedStartDate < toDate
                                select o).ToListAsync();
            var ids = orders.Select(o => o.Id).ToList();
            var batches = await db.ProductionBatch.AsNoTracking().Where(b => ids.Contains(b.ProductionOrderId) && !b.IsDeleted && b.Status != ProductionBatchStatus.Cancelled)
                .Select(b => new { b.ProductionOrderId, b.Status }).ToListAsync();
            return [.. orders.Where(o => !batches.Any(b => b.ProductionOrderId == o.Id)
                || batches.Any(b => b.ProductionOrderId == o.Id && (b.Status == ProductionBatchStatus.Planned || b.Status == ProductionBatchStatus.Cooking)))];
        }

        /// <summary>Ca nấu sớm hơn trước: giờ bắt đầu mẻ sớm nhất (chưa hủy) → giờ bắt đầu lệnh → số lệnh.</summary>
        private static async Task<List<ProductionOrder>> SortAsync(DatabaseContext db, IReadOnlyCollection<ProductionOrder> orders)
        {
            var ids = orders.Select(o => o.Id).ToList();
            var starts = (await db.ProductionBatch.AsNoTracking().Where(b => ids.Contains(b.ProductionOrderId) && !b.IsDeleted && b.Status != ProductionBatchStatus.Cancelled)
                    .Select(b => new { b.ProductionOrderId, At = b.StartTime ?? b.StartDate }).ToListAsync())
                .GroupBy(b => b.ProductionOrderId).ToDictionary(g => g.Key, g => g.Min(b => b.At));
            return [.. orders.OrderBy(o => starts.TryGetValue(o.Id, out var s) ? s : o.StartTime ?? o.PlannedStartDate)
                .ThenBy(o => o.ProductionOrderNumber ?? o.ProductionOrderNo, StringComparer.Ordinal)];
        }

        private static async Task<Dictionary<(Guid OrderId, Guid IngredientId, Guid UnitId), decimal>> HeldAsync(DatabaseContext db, List<Guid> orderIds)
            => (await ReservationRules.Open(db).AsNoTracking().Where(r => orderIds.Contains(r.ProductionOrderId))
                    .Select(r => new { r.ProductionOrderId, r.IngredientId, r.UnitId, r.ReservedQuantity }).ToListAsync())
                .GroupBy(r => (r.ProductionOrderId, r.IngredientId, r.UnitId)).ToDictionary(g => g.Key, g => g.Sum(r => r.ReservedQuantity));

        private static async Task<Dictionary<(Guid IngredientId, Guid UnitId), decimal>> DraftQuantitiesAsync(DatabaseContext db, Guid orderId)
            => (await (from i in db.MaterialIssue.AsNoTracking()
                       join l in db.MaterialIssueLine.AsNoTracking() on i.Id equals l.MaterialIssueId
                       where !i.IsDeleted && !l.IsDeleted && i.ProductionOrderId == orderId && i.Status == MaterialIssueStatus.Draft
                       select new { l.IngredientId, l.UnitId, l.Quantity }).ToListAsync())
                .GroupBy(x => (x.IngredientId, x.UnitId)).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

        /// <summary>Giảm số đang giữ của lệnh (phần không đặt được lên phiếu / Lấy số mới). Chỉ sửa entity.</summary>
        private static async Task UnreserveAsync(DatabaseContext db, Guid orderId, Guid ingredientId, Guid unitId, decimal quantity)
        {
            foreach (var row in await ReservationRules.Open(db).Where(r => r.ProductionOrderId == orderId && r.IngredientId == ingredientId && r.UnitId == unitId).ToListAsync())
            {
                if (quantity <= 0)
                {
                    break;
                }
                decimal take = Math.Min(row.ReservedQuantity, quantity);
                row.ReservedQuantity = row.ReservedQty = row.ReservedQuantity - take;
                quantity -= take;
                if (row.ReservedQuantity <= 0 && row.Status == MaterialReservationStatus.PartiallyIssued)
                {
                    row.Status = MaterialReservationStatus.Issued;
                }
            }
        }

        /// <summary>Tên / số dùng khi lập phiếu (đọc một lần cho lượt chạy).</summary>
        private sealed class PlaceContext
        {
            public Dictionary<Guid, string> Shifts { get; private init; } = [];
            public Dictionary<Guid, string?> ShiftCodes { get; private init; } = [];
            public Dictionary<Guid, string> Ingredients { get; private init; } = [];
            public Dictionary<Guid, string> Units { get; private init; } = [];
            public HashSet<Guid> KitchenStores { get; private init; } = [];
            /// <summary>Phiếu Nháp đã mở trong lượt (lệnh, kho) → phiếu.</summary>
            public Dictionary<(Guid OrderId, Guid WarehouseId), MaterialIssue> Drafts { get; } = [];

            public string OrderNo(ProductionOrder o) => o.ProductionOrderNumber ?? o.ProductionOrderNo ?? o.Id.ToString("N")[..8];
            public string IngredientName(Guid id) => Ingredients.GetValueOrDefault(id) ?? string.Empty;
            public string UnitName(Guid id) => Units.GetValueOrDefault(id) ?? string.Empty;

            public static async Task<PlaceContext> LoadAsync(DatabaseContext db, IReadOnlyCollection<ProductionOrder> orders)
            {
                var shiftIds = orders.Where(o => o.ShiftId != null).Select(o => o.ShiftId!.Value).Distinct().ToList();
                var shifts = await db.Shift.AsNoTracking().Where(s => shiftIds.Contains(s.Id)).ToListAsync();
                var orderIds = orders.Select(o => o.Id).ToList();
                var ingIds = await ReservationRules.Open(db).AsNoTracking().Where(r => orderIds.Contains(r.ProductionOrderId)).Select(r => r.IngredientId).Distinct().ToListAsync();
                return new PlaceContext
                {
                    Shifts = shifts.ToDictionary(s => s.Id, s => s.Name ?? s.Code ?? string.Empty),
                    ShiftCodes = shifts.ToDictionary(s => s.Id, s => s.Code),
                    Ingredients = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name ?? i.Code ?? string.Empty),
                    Units = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code ?? string.Empty),
                    KitchenStores = [.. await db.Warehouse.AsNoTracking().Where(w => w.WarehouseType == WarehouseTodayService.KitchenStoreType).Select(w => w.Id).ToListAsync()],
                };
            }
        }

        private sealed record DraftUse(Guid WarehouseId, Guid? MaterialLotId, decimal Quantity);

        /// <summary>
        /// Đặt <paramref name="quantity"/> (đã giữ chỗ cho lệnh) lên phiếu xuất ca Nháp của lệnh theo kho đang có hàng: kho đã có phiếu Nháp của lệnh trước, rồi kho nhiều khả dụng;
        /// trong kho chọn lô FEFO / FIFO (khả dụng của lệnh = tồn − giữ chỗ lệnh khác − phần phiếu Nháp của lệnh đã dùng). Kho bảo quản không xuất theo phiếu ca. Trả số đã đặt.
        /// </summary>
        private async Task<decimal> PlaceAsync(DatabaseContext db, PlaceContext ctx, ProductionOrder order, Guid ingredientId, Guid unitId, decimal quantity, string? lineNote, bool creating, ShiftIssueSyncResult result)
        {
            DateTime today = clock.Today;
            var warehouses = (await db.InventoryBalance.AsNoTracking()
                    .Where(b => !b.IsDeleted && b.IngredientId == ingredientId && b.UnitId == unitId && b.OnHandQuantity > 0).Select(b => b.WarehouseId).Distinct().ToListAsync())
                .Where(w => !ctx.KitchenStores.Contains(w)).ToList();
            if (warehouses.Count == 0)
            {
                return 0m;
            }
            var own = await ReservationRules.AvailableForOrderAsync(db, [ingredientId], today, order.Id);
            // Lô đã nằm trên phiếu Nháp của lệnh (kể cả dòng vừa thêm trong lượt) – phần đó đã dùng.
            var uses = await (from i in db.MaterialIssue.AsNoTracking()
                              join l in db.MaterialIssueLine.AsNoTracking() on i.Id equals l.MaterialIssueId
                              where !i.IsDeleted && !l.IsDeleted && i.ProductionOrderId == order.Id && i.Status == MaterialIssueStatus.Draft && l.IngredientId == ingredientId
                              select new DraftUse(i.WarehouseId, l.MaterialLotId, l.Quantity)).ToListAsync();
            foreach (var e in db.ChangeTracker.Entries<MaterialIssueLine>().Where(e => e.State == EntityState.Added && e.Entity.IngredientId == ingredientId))
            {
                if (ctx.Drafts.Values.FirstOrDefault(d => d.Id == e.Entity.MaterialIssueId) is { } d && d.ProductionOrderId == order.Id)
                {
                    uses.Add(new DraftUse(d.WarehouseId, e.Entity.MaterialLotId, e.Entity.Quantity));
                }
            }
            var stock = new List<(Guid Warehouse, List<InventoryLotBalanceModel> Rows, decimal Available)>();
            foreach (Guid wh in warehouses)
            {
                var rows = await InventoryLotRules.LoadAsync(db, today, _rules.ExpiringLotDays, wh, ingredientId, prepFull: _rules.Prep.IsFull, fullSince: _rules.Prep.FullSince, issueRules: _rules.Issue);
                if (own != null)
                {
                    foreach (var r in rows.Where(r => own.ContainsKey(r.BalanceId)))
                    {
                        r.AvailableQuantity = own[r.BalanceId];
                        r.ReservedQuantity = r.OnHandQuantity - r.AvailableQuantity;
                    }
                }
                decimal usedHere = uses.Where(d => d.WarehouseId == wh).Sum(d => d.Quantity);
                stock.Add((wh, rows, rows.Where(r => r.UnitId == unitId).Sum(r => Math.Max(r.AvailableQuantity, 0)) - usedHere));
            }
            var hasDraft = await db.MaterialIssue.AsNoTracking()
                .Where(i => !i.IsDeleted && i.ProductionOrderId == order.Id && i.Status == MaterialIssueStatus.Draft && i.IssueKind == MaterialIssueKind.Shift)
                .Select(i => i.WarehouseId).ToListAsync();
            decimal remaining = quantity;
            foreach (var (wh, rows, available) in stock.OrderByDescending(s => hasDraft.Contains(s.Warehouse) || ctx.Drafts.ContainsKey((order.Id, s.Warehouse))).ThenByDescending(s => s.Available))
            {
                if (remaining <= 0)
                {
                    break;
                }
                if (available <= 0)
                {
                    continue;
                }
                var used = uses.Where(d => d.WarehouseId == wh).GroupBy(d => d.MaterialLotId ?? Guid.Empty).ToDictionary(g => g.Key, g => g.Sum(d => d.Quantity));
                bool useFefo = await InventoryLotRules.UseFefoAsync(db, wh, ingredientId);
                var suggestion = InventoryLotRules.Suggest(rows, wh, ingredientId, Math.Min(remaining, available), useFefo, used);
                var picks = suggestion.ListPick.Where(p => p.Quantity > 0 && p.UnitId == unitId).ToList();
                if (picks.Count == 0)
                {
                    continue;
                }
                var issue = await DraftForAsync(db, ctx, order, wh, creating, result);
                foreach (var pick in picks)
                {
                    db.MaterialIssueLine.Add(new MaterialIssueLine
                    {
                        Id = Guid.NewGuid(), MaterialIssueId = issue.Id, IngredientId = ingredientId, MaterialLotId = pick.MaterialLotId, LotId = pick.MaterialLotId,
                        Quantity = pick.Quantity, UnitId = unitId, UomId = unitId, Note = lineNote,
                    });
                    remaining -= pick.Quantity;
                    if (!creating)
                    {
                        result.AddedLineCount++;
                    }
                }
                result.ListIssueNumber.Add(issue.IssueNumber ?? issue.IssueNo ?? string.Empty);
            }
            return quantity - Math.Max(remaining, 0m);
        }

        /// <summary>Phiếu xuất ca Nháp của (lệnh, kho): phiếu Nháp đang có; không có (chưa lập / đã ghi sổ) → phiếu Nháp mới cùng kế hoạch × ca.</summary>
        private async Task<MaterialIssue> DraftForAsync(DatabaseContext db, PlaceContext ctx, ProductionOrder order, Guid warehouseId, bool creating, ShiftIssueSyncResult result)
        {
            if (ctx.Drafts.TryGetValue((order.Id, warehouseId), out var open))
            {
                return open;
            }
            var draft = await db.MaterialIssue.Where(i => !i.IsDeleted && i.ProductionOrderId == order.Id && i.WarehouseId == warehouseId
                    && i.Status == MaterialIssueStatus.Draft && i.IssueKind == MaterialIssueKind.Shift).OrderBy(i => i.CreatedDate).FirstOrDefaultAsync();
            if (draft != null)
            {
                await DbLocks.DocumentAsync(db, "MaterialIssue", draft.Id); // cùng khóa với Sửa phiếu / Ghi sổ – không mất dòng vừa thêm.
                ctx.Drafts[(order.Id, warehouseId)] = draft;
                return draft;
            }
            string number = await documentNumberService.NextAsync(DocumentKind.MaterialIssue, clock.Today);
            string shift = order.ShiftId is { } sid ? ctx.Shifts.GetValueOrDefault(sid) ?? string.Empty : string.Empty;
            draft = new MaterialIssue
            {
                Id = Guid.NewGuid(), IssueNumber = number, IssueNo = number, WarehouseId = warehouseId, ProductionOrderId = order.Id, IssueDate = clock.Now,
                Status = MaterialIssueStatus.Draft, IssueKind = MaterialIssueKind.Shift, ProductionPlanId = order.ProductionPlanId,
                ShiftCode = order.ShiftId is { } s2 ? ctx.ShiftCodes.GetValueOrDefault(s2) : null,
                Note = creating
                    ? $"Phiếu xuất ca {shift} – lệnh {ctx.OrderNo(order)} – hệ thống tạo nháp khi phát hành, kho kiểm rồi Ghi sổ cả ca"
                    : $"Phiếu xuất ca {shift} – lệnh {ctx.OrderNo(order)} – hệ thống tự lập phần còn thiếu khi hàng vào kho, kho kiểm rồi Ghi sổ cả ca",
            };
            db.MaterialIssue.Add(draft);
            ctx.Drafts[(order.Id, warehouseId)] = draft;
            if (!creating)
            {
                result.NewDraftCount++;
            }
            return draft;
        }

        // ------------------------------------------------------------------ đọc cho màn Xuất cho bếp

        public async Task<List<XnkOrderNeedModel>> GetOrderNeedsAsync(IReadOnlyCollection<Guid> productionOrderIds)
        {
            var db = unitOfWork.DbContext;
            var orders = await db.ProductionOrder.AsNoTracking().Where(o => productionOrderIds.Contains(o.Id) && !o.IsDeleted).ToListAsync();
            var state = await ShiftNeedRules.LoadAsync(db, conversion, _rules, clock.Today, orders);
            return [.. state.Rows.Select(r => new XnkOrderNeedModel
            {
                ProductionOrderId = r.OrderId, IngredientId = r.IngredientId, UnitId = r.UnitId, NeedQuantity = r.Need, SuppliedQuantity = r.Supplied,
                IssuedQuantity = r.Issued, DraftQuantity = r.Draft, HeldQuantity = r.Held, UnitMissing = r.UnitMissing,
                Portions = state.Portions.GetValueOrDefault(r.OrderId), DecreasedPortions = state.Decreased.GetValueOrDefault(r.OrderId), DecreasedAt = state.DecreasedAt.GetValueOrDefault(r.OrderId),
            })];
        }

        // ------------------------------------------------------------------ giảm suất sau chốt: Lấy số mới / Giữ số cũ (D-218 f)

        public async Task<IResult<int>> ResolveDecreaseAsync(XnkShiftDecreaseRequest request)
        {
            var db = unitOfWork.DbContext;
            var actor = currentActor.RequireActor();
            string shiftCode = request.ShiftCode?.Trim() ?? string.Empty;
            var shiftIds = await db.Shift.AsNoTracking().Where(s => s.Code == shiftCode).Select(s => (Guid?)s.Id).ToListAsync();
            var orders = request.ProductionPlanId == null ? [] : await db.ProductionOrder.AsNoTracking()
                .Where(o => !o.IsDeleted && o.ProductionPlanId == request.ProductionPlanId && shiftIds.Contains(o.ShiftId) && o.Status != ProductionOrderStatus.Cancelled).ToListAsync();
            if (orders.Count == 0)
            {
                return Result<int>.Fail(ConstantHelper.Message.XnkDecreaseNothing, 0);
            }
            await ReservationRules.TopUpGate.WaitAsync();
            try
            {
                using var tran = await unitOfWork.OpenTransaction();
                try
                {
                    await DbLocks.AcquireAsync(db, ReservationRules.TopUpLock);
                    var state = await ShiftNeedRules.LoadAsync(db, conversion, _rules, clock.Today, orders);
                    string userName = (await CommonAccess.UserNamesAsync(db, [actor.UserId])).GetValueOrDefault(actor.UserId) ?? string.Empty;
                    string stamp = $"{clock.Now.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture)} – {userName}";
                    var touchedIssues = new HashSet<Guid>();
                    var touchedIngredients = new HashSet<Guid>();
                    int count = 0;
                    foreach (var row in state.Rows.Where(r => state.Decreased.GetValueOrDefault(r.OrderId) > 0 && r.Draft > 0 && r.Excess > ShiftNeedRules.Epsilon))
                    {
                        var drafts = (await (from i in db.MaterialIssue
                                             join l in db.MaterialIssueLine on i.Id equals l.MaterialIssueId
                                             where !i.IsDeleted && !l.IsDeleted && i.ProductionOrderId == row.OrderId && i.Status == MaterialIssueStatus.Draft
                                                   && l.IngredientId == row.IngredientId && l.UnitId == row.UnitId && l.Quantity > 0
                                             select new { Issue = i, Line = l }).ToListAsync())
                            .OrderByDescending(d => d.Issue.IssueKind == MaterialIssueKind.Shift).ThenByDescending(d => d.Line.CreatedDate).ToList();
                        if (drafts.Count == 0)
                        {
                            continue;
                        }
                        count++;
                        if (request.Keep)
                        {
                            drafts.ForEach(d => touchedIssues.Add(d.Issue.Id));
                            continue;
                        }
                        decimal cut = Math.Min(row.Excess, row.Draft);
                        foreach (var d in drafts)
                        {
                            if (cut <= 0)
                            {
                                break;
                            }
                            await DbLocks.DocumentAsync(db, "MaterialIssue", d.Issue.Id);
                            decimal take = Math.Min(d.Line.Quantity, cut);
                            d.Line.Quantity -= take;
                            cut -= take;
                            if (d.Line.Quantity <= 0)
                            {
                                d.Line.IsDeleted = true;
                            }
                            touchedIssues.Add(d.Issue.Id);
                        }
                        // Giữ chỗ còn lại không vượt phần bếp còn cần (cần − kho bảo quản cấp − đã xuất).
                        decimal keepHeld = Math.Max(0m, row.Need - row.Supplied - row.Issued);
                        if (row.Held > keepHeld)
                        {
                            await UnreserveAsync(db, row.OrderId, row.IngredientId, row.UnitId, row.Held - keepHeld);
                            touchedIngredients.Add(row.IngredientId);
                        }
                    }
                    if (count == 0)
                    {
                        unitOfWork.RollbackTransaction();
                        return Result<int>.Fail(ConstantHelper.Message.XnkDecreaseNothing, 0);
                    }
                    foreach (var issue in await db.MaterialIssue.Where(i => touchedIssues.Contains(i.Id)).ToListAsync())
                    {
                        issue.Note = PurchasingRules.AppendNote(issue.Note, request.Keep ? $"{KeepText} – {stamp}" : $"Lấy số mới khi giảm suất – {stamp}");
                    }
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                    await ReservationRules.ReallocateAsync(db, touchedIngredients, clock.Today);
                    unitOfWork.CommitTransaction();
                    return Result<int>.Success(count, string.Format(request.Keep ? ConstantHelper.Message.XnkDecreaseKept : ConstantHelper.Message.XnkDecreaseApplied, count));
                }
                catch
                {
                    unitOfWork.RollbackTransaction();
                    db.ChangeTracker.Clear();
                    throw;
                }
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ResolveDecreaseAsync: ", ex.ToString()));
                throw;
            }
            finally
            {
                ReservationRules.TopUpGate.Release();
            }
        }

        /// <summary>Giảm suất sau chốt (ProductionPlanService.Supplement): ghi phần giảm lên các lệnh (món, ca) của kế hoạch – lệnh nhiều suất trước. Chỉ thêm entity; trả số dòng ghi.</summary>
        public static async Task<int> RecordDecreaseAsync(DatabaseContext db, Guid planId, Guid dishId, Guid shiftId, decimal portions, string? orderNo, string? reason, Guid userId, DateTime now)
        {
            var orders = await db.ProductionOrder.AsNoTracking()
                .Where(o => !o.IsDeleted && o.ProductionPlanId == planId && o.DishId == dishId && o.ShiftId == shiftId
                    && o.Status != ProductionOrderStatus.Cancelled && o.Status != ProductionOrderStatus.Closed)
                .OrderByDescending(o => o.PlannedQty).ToListAsync();
            var (already, _) = await ShiftNeedRules.DecreasesAsync(db, [.. orders.Select(o => o.Id)]);
            int written = 0;
            decimal left = portions;
            foreach (var o in orders)
            {
                if (left <= 0)
                {
                    break;
                }
                decimal take = Math.Min(Math.Max(0m, o.PlannedQty - already.GetValueOrDefault(o.Id)), left);
                if (take <= 0)
                {
                    continue;
                }
                db.AuditChange.Add(new AuditChange
                {
                    Id = Guid.NewGuid(), IdChange = o.Id, EntityName = DecreaseEntity, Action = DecreaseAction, Changes = DecreaseChange(take, orderNo, reason),
                    CreatedDate = now, CreatedBy = userId, IsDeleted = false,
                });
                left -= take;
                written++;
            }
            return written;
        }

        internal static (decimal Sum, DateTime? At) ParseDecreases(IEnumerable<(string? Changes, DateTime At)> rows)
        {
            decimal sum = 0m;
            DateTime? at = null;
            foreach (var (changes, when) in rows)
            {
                if (changes != null && DecreaseRx.Match(changes) is { Success: true } m && decimal.TryParse(m.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var q))
                {
                    sum += q;
                    at = at == null || when > at ? when : at;
                }
            }
            return (sum, at);
        }
    }

    /// <summary>
    /// XNK-1.1 / 1.2: số cần của lệnh SX theo <b>hàm mẻ đang dùng</b> (<see cref="ReservationRules.OrderNeedsAsync"/> – định lượng ảnh chụp × suất ÷ suất chuẩn, hao hụt 2 tầng,
    /// mã sơ chế như mẻ) với suất = Σ suất kế hoạch mẻ chưa hủy (không có mẻ → suất lệnh) − giảm suất sau chốt; quy về đơn vị tồn như giữ chỗ.
    /// Kèm đã xuất (phiếu Đã xuất mọi loại của lệnh), đang Nháp, kho bảo quản đã cấp (bút toán KitchenSupply của mẻ, cùng mã), đang giữ chỗ.
    /// </summary>
    public static class ShiftNeedRules
    {
        public const decimal Epsilon = 0.0005m;

        public sealed class Row
        {
            public Guid OrderId { get; init; }
            public Guid IngredientId { get; init; }
            public Guid UnitId { get; init; }
            public decimal Need { get; set; }
            public decimal Supplied { get; set; }
            public decimal Issued { get; set; }
            public decimal Draft { get; set; }
            public decimal Held { get; set; }
            public bool UnitMissing { get; set; }
            /// <summary>Phiếu (đã xuất + Nháp) vượt phần bếp còn cần từ kho (cần − kho bảo quản cấp).</summary>
            public decimal Excess => Issued + Draft - Math.Max(0m, Need - Supplied);
        }

        public sealed class State
        {
            public List<Row> Rows { get; } = [];
            public Dictionary<Guid, decimal> Portions { get; } = [];
            public Dictionary<Guid, decimal> Decreased { get; } = [];
            public Dictionary<Guid, DateTime?> DecreasedAt { get; } = [];
        }

        public static async Task<(Dictionary<Guid, decimal> Sum, Dictionary<Guid, DateTime?> At)> DecreasesAsync(DatabaseContext db, IReadOnlyCollection<Guid> orderIds)
        {
            var rows = await db.AuditChange.AsNoTracking()
                .Where(a => a.EntityName == ShiftIssueSyncService.DecreaseEntity && a.Action == ShiftIssueSyncService.DecreaseAction && a.IdChange != null && orderIds.Contains(a.IdChange.Value))
                .Select(a => new { Id = a.IdChange!.Value, a.Changes, a.CreatedDate }).ToListAsync();
            var parsed = rows.GroupBy(r => r.Id).ToDictionary(g => g.Key, g => ShiftIssueSyncService.ParseDecreases(g.Select(r => (r.Changes, r.CreatedDate))));
            return (parsed.ToDictionary(p => p.Key, p => p.Value.Sum), parsed.ToDictionary(p => p.Key, p => p.Value.At));
        }

        public static async Task<State> LoadAsync(DatabaseContext db, IUomConversionService conversion, BusinessRulesOptions rules, DateTime today, IReadOnlyCollection<ProductionOrder> orders)
        {
            var state = new State();
            if (orders.Count == 0)
            {
                return state;
            }
            var ids = orders.Select(o => o.Id).ToList();
            var batches = await db.ProductionBatch.AsNoTracking().Where(b => ids.Contains(b.ProductionOrderId) && !b.IsDeleted && b.Status != ProductionBatchStatus.Cancelled)
                .Select(b => new { b.Id, b.ProductionOrderId, Qty = b.PlannedQuantity ?? b.PlannedQty ?? 0m }).ToListAsync();
            var (decreased, decreasedAt) = await DecreasesAsync(db, ids);
            var countUnits = await ProductionRules.CountUnitIdsAsync(db);
            var rows = new Dictionary<(Guid, Guid, Guid), Row>();
            Row RowOf(Guid order, Guid ing, Guid unit)
            {
                if (!rows.TryGetValue((order, ing, unit), out var r))
                {
                    rows[(order, ing, unit)] = r = new Row { OrderId = order, IngredientId = ing, UnitId = unit };
                }
                return r;
            }
            foreach (var order in orders)
            {
                var mine = batches.Where(b => b.ProductionOrderId == order.Id).ToList();
                decimal portions = Math.Max(0m, (mine.Count != 0 ? mine.Sum(b => b.Qty) : order.PlannedQty) - decreased.GetValueOrDefault(order.Id));
                state.Portions[order.Id] = portions;
                state.Decreased[order.Id] = decreased.GetValueOrDefault(order.Id);
                state.DecreasedAt[order.Id] = decreasedAt.GetValueOrDefault(order.Id);
                var needs = await ReservationRules.OrderNeedsAsync(db, order, rules, portions);
                var ingIds = needs.Select(n => n.IngredientId).Distinct().ToList();
                var ingredients = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
                foreach (var group in needs.GroupBy(n => n.IngredientId))
                {
                    if (!ingredients.TryGetValue(group.Key, out var ingredient))
                    {
                        continue;
                    }
                    Guid stockUnit = await ReservationRules.StockUnitAsync(db, ingredient) ?? group.First().RecipeUnitId;
                    decimal total = 0m;
                    bool missing = false;
                    foreach (var n in group)
                    {
                        decimal? q = await ProductionRules.ToUnitAsync(conversion, n.Quantity, n.RecipeUnitId, stockUnit, today);
                        if (q == null)
                        {
                            missing = true;
                            continue;
                        }
                        total += q.Value;
                    }
                    var row = RowOf(order.Id, group.Key, stockUnit);
                    row.Need = ProductionRules.CeilForUnit(total, countUnits.Contains(stockUnit));
                    row.UnitMissing = missing;
                }
            }
            var lines = await (from i in db.MaterialIssue.AsNoTracking()
                               join l in db.MaterialIssueLine.AsNoTracking() on i.Id equals l.MaterialIssueId
                               where !i.IsDeleted && !l.IsDeleted && ids.Contains(i.ProductionOrderId) && (i.Status == MaterialIssueStatus.Issued || i.Status == MaterialIssueStatus.Draft)
                               select new { i.ProductionOrderId, i.Status, l.IngredientId, l.UnitId, l.Quantity }).ToListAsync();
            foreach (var g in lines.GroupBy(l => (l.ProductionOrderId, l.IngredientId, l.UnitId)))
            {
                var row = RowOf(g.Key.ProductionOrderId, g.Key.IngredientId, g.Key.UnitId);
                row.Issued = g.Where(l => l.Status == MaterialIssueStatus.Issued).Sum(l => l.Quantity);
                row.Draft = g.Where(l => l.Status == MaterialIssueStatus.Draft).Sum(l => l.Quantity);
            }
            var batchIds = batches.Select(b => b.Id).ToList();
            var orderOf = batches.ToDictionary(b => b.Id, b => b.ProductionOrderId);
            var supplied = await db.InventoryTransaction.AsNoTracking()
                .Where(t => !t.IsDeleted && t.ReferenceType == InventoryReferenceType.KitchenSupply && t.ReferenceId != null && batchIds.Contains(t.ReferenceId.Value))
                .Select(t => new { Batch = t.ReferenceId!.Value, t.IngredientId, t.UnitId, Qty = t.QuantityOut - t.QuantityIn }).ToListAsync();
            foreach (var g in supplied.GroupBy(s => (orderOf[s.Batch], s.IngredientId, s.UnitId)))
            {
                // Kho bảo quản cấp mã khác (thành phẩm thay mã sơ chế) không trừ vào dòng cần – chỉ cùng mã, cùng đơn vị.
                if (rows.TryGetValue(g.Key, out var row))
                {
                    row.Supplied = g.Sum(s => s.Qty);
                }
            }
            foreach (var g in (await ReservationRules.Open(db).AsNoTracking().Where(r => ids.Contains(r.ProductionOrderId)).ToListAsync())
                .GroupBy(r => (r.ProductionOrderId, r.IngredientId, r.UnitId)))
            {
                if (rows.TryGetValue(g.Key, out var row))
                {
                    row.Held = g.Sum(r => r.ReservedQuantity);
                }
            }
            state.Rows.AddRange(rows.Values);
            return state;
        }

        /// <summary>
        /// XNK-1.2 (D-218 e): phần còn thiếu đang ở đâu – theo mã cần và mã gốc (hàng sơ chế mua theo mã thô). Đơn mua còn chờ giao dùng quy tắc "đang về" của MH-1.1
        /// (<see cref="PurchasingRules.CountsAsIncoming"/>); đã nhận một phần → Chờ giao bù; phiếu sơ chế chưa cân → Đang sơ chế, đã cân chưa nhập kho → Chờ nhập kho;
        /// phiếu nhận chưa ghi sổ → Chờ nhập kho. Không có gì → Chưa có nguồn. Trả mã nguyên liệu → danh sách (chữ, màu).
        /// </summary>
        public static async Task<Dictionary<Guid, List<(string Text, string Tone)>>> WhereAsync(DatabaseContext db, IReadOnlyCollection<Guid> ingredientIds, DateTime today)
        {
            var result = ingredientIds.Distinct().ToDictionary(id => id, _ => new List<(string Text, string Tone)>());
            if (result.Count == 0)
            {
                return result;
            }
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            var ids = result.Keys.ToList();
            var roots = await db.Ingredient.AsNoTracking().Where(i => ids.Contains(i.Id) && i.SourceIngredientId != null).ToDictionaryAsync(i => i.Id, i => i.SourceIngredientId!.Value);
            var all = ids.Concat(roots.Values).Distinct().ToList();
            bool Matches(Guid need, Guid candidate) => candidate == need || (roots.TryGetValue(need, out var r) && r == candidate);
            string Num(decimal q) => q.ToString("#,##0.##", vi);
            var units = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code ?? string.Empty);

            var preps = await db.PrepOrder.AsNoTracking()
                .Where(p => !p.IsDeleted && p.Status == PrepOrderStatus.Draft && p.PrepDate >= today.AddDays(-2)
                    && (all.Contains(p.IngredientId) || (p.PreppedIngredientId != null && all.Contains(p.PreppedIngredientId.Value))))
                .Select(p => new { p.IngredientId, p.PreppedIngredientId, p.InputQuantity, p.OutputQuantity }).ToListAsync();
            var receipts = await (from r in db.GoodsReceipt.AsNoTracking()
                                  join l in db.GoodsReceiptLine.AsNoTracking() on r.Id equals l.GoodsReceiptId
                                  where !r.IsDeleted && !l.IsDeleted && r.Status != GoodsReceiptStatus.Posted && r.Status != GoodsReceiptStatus.Cancelled && r.Status != GoodsReceiptStatus.Rejected
                                        && all.Contains(l.IngredientId) && r.ReceiptDate >= today.AddDays(-3)
                                  select l.IngredientId).ToListAsync();
            var receivable = PurchaseOrderStatus.Receivable.ToList();
            var pos = await (from p in db.PurchaseOrder.AsNoTracking()
                             join l in db.PurchaseOrderLine.AsNoTracking() on p.Id equals l.PurchaseOrderId
                             where !p.IsDeleted && !l.IsDeleted && p.Status != null && receivable.Contains(p.Status) && all.Contains(l.IngredientId)
                             select new { p.Id, Expected = p.ExpectedDeliveryDate ?? p.ExpectedDate, l.IngredientId, l.Quantity, l.UnitId }).ToListAsync();
            var totals = await PurchasingRules.ReceiptTotalsAsync(db, [.. pos.Select(p => p.Id).Distinct()]);
            foreach (Guid id in ids)
            {
                var list = result[id];
                foreach (var p in preps.Where(p => Matches(id, p.IngredientId) || (p.PreppedIngredientId is { } pp && Matches(id, pp))))
                {
                    list.Add(p.OutputQuantity == null ? ($"Đang sơ chế {Num(p.InputQuantity ?? 0m)}", "purple") : ($"Chờ nhập kho {Num(p.OutputQuantity.Value)}", "blue"));
                }
                if (receipts.Any(r => Matches(id, r)))
                {
                    list.Add(("Chờ nhập kho (phiếu nhận chưa ghi sổ)", "blue"));
                }
                foreach (var p in pos.Where(p => Matches(id, p.IngredientId)))
                {
                    var t = totals.GetValueOrDefault(p.Id)?.GetValueOrDefault(p.IngredientId) ?? (0m, 0m);
                    decimal remaining = p.Quantity - t.Received;
                    if (remaining <= 0)
                    {
                        continue;
                    }
                    if (t.Received > 0)
                    {
                        list.Add(($"Chờ giao bù {Num(remaining)} {units.GetValueOrDefault(p.UnitId)}".TrimEnd(), "orange"));
                    }
                    else if (PurchasingRules.CountsAsIncoming(p.Expected, today))
                    {
                        list.Add(($"Chờ NCC giao, hẹn {p.Expected!.Value.ToString("dd/MM", CultureInfo.InvariantCulture)}", "orange"));
                    }
                    else if (p.Expected != null)
                    {
                        list.Add(($"NCC quá hẹn giao {p.Expected.Value.ToString("dd/MM", CultureInfo.InvariantCulture)}", "red"));
                    }
                }
                if (list.Count == 0)
                {
                    list.Add(("Chưa có nguồn, báo Kinh doanh", "red"));
                }
                result[id] = [.. list.Distinct()];
            }
            return result;
        }
    }
}
