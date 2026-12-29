using System.Globalization;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// T16 – quy tắc lô dùng chung cho tồn kho, gợi ý / xuất kho, kiểm kê (BUSINESS_RULES §4–5, D-24).
    /// <list type="bullet">
    /// <item><b>Chặn xuất</b>: lô đã hết hạn (ExpiryDate &lt; hôm nay), QC KHONG_DAT / REJECT / HOLD, lô tạm giữ (OnHold) / Expired.</item>
    /// <item><b>Thứ tự xuất</b>: FEFO (hạn dùng gần nhất trước) hoặc FIFO (ngày nhận sớm nhất trước) theo <c>InventoryPolicie.UseFefo</c>
    /// của (kho, nguyên liệu); không có chính sách → FEFO (D-24). Tồn không gắn lô xếp cuối.</item>
    /// <item><b>Cảnh báo</b> (không chặn): chọn lô trong khi còn lô xuất được có hạn (FEFO) / ngày nhận (FIFO) sớm hơn.</item>
    /// </list>
    /// Lớp tĩnh (không phải service) – đọc qua <see cref="DatabaseContext"/> của service gọi để dùng chung transaction.
    /// </summary>
    public static class InventoryLotRules
    {
        /// <summary>Lý do lô không được xuất tại ngày <paramref name="today"/>; null = xuất được (tồn không gắn lô luôn xuất được).</summary>
        public static string? BlockReason(MaterialLot? lot, DateTime today)
        {
            if (lot == null)
            {
                return null;
            }
            string number = lot.LotNumber ?? lot.LotNo ?? lot.Id.ToString("N")[..8];
            if (lot.IsDeleted)
            {
                return $"Lô {number} đã bị xóa";
            }
            if (lot.ExpiryDate is { } expiry && expiry.Date < today.Date)
            {
                return $"Lô {number} đã hết hạn ({expiry.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)})";
            }
            string? qc = lot.QcStatus ?? lot.QualityStatus;
            if (LotQcStatus.IsBlocked(qc))
            {
                return $"Lô {number} có kết quả QC {qc!.Trim().ToUpperInvariant()} – không được xuất";
            }
            if (string.Equals(lot.Status, MaterialLotStatus.OnHold, StringComparison.OrdinalIgnoreCase))
            {
                return $"Lô {number} đang tạm giữ";
            }
            if (string.Equals(lot.Status, MaterialLotStatus.Expired, StringComparison.OrdinalIgnoreCase))
            {
                return $"Lô {number} đã hết hạn";
            }
            return null;
        }

        /// <summary>FEFO (true) / FIFO (false) theo InventoryPolicie của (kho, nguyên liệu); không có chính sách → FEFO (D-24).</summary>
        public static async Task<bool> UseFefoAsync(DatabaseContext db, Guid warehouseId, Guid ingredientId)
        {
            var policy = await db.InventoryPolicy.AsNoTracking()
                .Where(p => !p.IsDeleted && p.WarehouseId == warehouseId && p.IngredientId == ingredientId)
                .OrderByDescending(p => p.CreatedDate)
                .Select(p => (bool?)p.UseFefo)
                .FirstOrDefaultAsync();
            return policy ?? true;
        }

        /// <summary>Khóa sắp xếp thứ tự xuất (nhỏ hơn = xuất trước).</summary>
        private static (int NoLot, DateTime First, DateTime Second, string Lot) SortKey(InventoryLotBalanceModel row, bool useFefo)
        {
            DateTime expiry = row.ExpiryDate?.Date ?? DateTime.MaxValue;
            DateTime received = row.ReceivedDate ?? DateTime.MaxValue;
            return (row.MaterialLotId == null ? 1 : 0, useFefo ? expiry : received, useFefo ? received : expiry, row.LotNumber ?? string.Empty);
        }

        public static IOrderedEnumerable<InventoryLotBalanceModel> OrderForPick(IEnumerable<InventoryLotBalanceModel> rows, bool useFefo)
            => rows.OrderBy(r => SortKey(r, useFefo).NoLot)
                .ThenBy(r => r.OpenPack ? 0 : 1) // LOTX-1 (D-197 f): bao dở trước
                .ThenBy(r => SortKey(r, useFefo).First)
                .ThenBy(r => SortKey(r, useFefo).Second)
                .ThenBy(r => SortKey(r, useFefo).Lot, StringComparer.Ordinal);

        /// <summary><paramref name="other"/> nên xuất trước <paramref name="chosen"/>: hạn dùng (FEFO) / ngày nhận (FIFO) sớm hơn hẳn (theo ngày).</summary>
        public static bool IsEarlier(InventoryLotBalanceModel other, InventoryLotBalanceModel chosen, bool useFefo)
        {
            DateTime? a = useFefo ? other.ExpiryDate?.Date : other.ReceivedDate?.Date;
            DateTime? b = useFefo ? chosen.ExpiryDate?.Date : chosen.ReceivedDate?.Date;
            return a != null && (b == null || a < b);
        }

        /// <summary>
        /// Tồn theo dòng InventoryBalance + thông tin lô + lý do chặn + thứ tự xuất (PickRank theo lô trong từng (kho, nguyên liệu)).
        /// <paramref name="defaultExpiringDays"/> = BusinessRules:ExpiringLotDays (chính sách tồn có ExpiryWarningDays thì dùng số đó).
        /// <paramref name="issueRules"/> = BusinessRules:Issue (ngưỡng ưu tiên bao dở – LOTX-1b); null → giá trị mặc định (khô 30 · tươi 1).
        /// </summary>
        public static async Task<List<InventoryLotBalanceModel>> LoadAsync(DatabaseContext db, DateTime today, int defaultExpiringDays,
            Guid? warehouseId = null, Guid? ingredientId = null, Guid? materialLotId = null, bool includeZero = false, bool prepFull = false, DateTime? fullSince = null,
            AppDelicare.Model.Option.IssueRulesOptions? issueRules = null)
        {
            today = today.Date;
            var balances = await db.InventoryBalance.AsNoTracking()
                .Where(b => !b.IsDeleted
                    && (warehouseId == null || b.WarehouseId == warehouseId)
                    && (ingredientId == null || b.IngredientId == ingredientId)
                    && (materialLotId == null || b.MaterialLotId == materialLotId)
                    && (includeZero || b.OnHandQuantity != 0))
                .ToListAsync();
            if (balances.Count == 0)
            {
                return [];
            }
            var lotIds = balances.Where(b => b.MaterialLotId != null).Select(b => b.MaterialLotId!.Value).Distinct().ToList();
            var ingredientIds = balances.Select(b => b.IngredientId).Distinct().ToList();
            var warehouseIds = balances.Select(b => b.WarehouseId).Distinct().ToList();
            var locationIds = balances.Where(b => b.StorageLocationId != null).Select(b => b.StorageLocationId!.Value).Distinct().ToList();
            var unitIds = balances.Select(b => b.UnitId).Distinct().ToList();

            var lots = await db.MaterialLot.AsNoTracking().Where(l => lotIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id);
            var ingredients = await db.Ingredient.AsNoTracking().Where(i => ingredientIds.Contains(i.Id))
                .Select(i => new { i.Id, i.Code, i.Name, i.ProcessState, i.StorageType }).ToDictionaryAsync(i => i.Id);
            var warehouses = await db.Warehouse.AsNoTracking().Where(w => warehouseIds.Contains(w.Id))
                .Select(w => new { w.Id, w.Name, w.WarehouseType }).ToDictionaryAsync(w => w.Id);
            var supplierIds = lots.Values.Where(l => l.SupplierId != null).Select(l => l.SupplierId!.Value).Distinct().ToList();
            var suppliers = await db.Supplier.AsNoTracking().Where(x => supplierIds.Contains(x.Id)).Select(x => new { x.Id, x.Name }).ToDictionaryAsync(x => x.Id);
            var locations = await db.StorageLocation.AsNoTracking().Where(s => locationIds.Contains(s.Id))
                .Select(s => new { s.Id, s.Name }).ToDictionaryAsync(s => s.Id);
            var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id))
                .Select(u => new { u.Id, u.Name }).ToDictionaryAsync(u => u.Id);
            var policies = (await db.InventoryPolicy.AsNoTracking()
                    .Where(p => !p.IsDeleted && ingredientIds.Contains(p.IngredientId) && warehouseIds.Contains(p.WarehouseId))
                    .OrderByDescending(p => p.CreatedDate)
                    .ToListAsync())
                .GroupBy(p => (p.WarehouseId, p.IngredientId))
                .ToDictionary(g => g.Key, g => g.First());

            var rows = new List<InventoryLotBalanceModel>(balances.Count);
            foreach (var b in balances)
            {
                MaterialLot? lot = b.MaterialLotId != null && lots.TryGetValue(b.MaterialLotId.Value, out var l) ? l : null;
                policies.TryGetValue((b.WarehouseId, b.IngredientId), out var policy);
                int warnDays = policy?.ExpiryWarningDays ?? defaultExpiringDays;
                DateTime? expiry = lot?.ExpiryDate?.Date;
                bool expired = expiry != null && expiry < today;
                var ingredient = ingredients.GetValueOrDefault(b.IngredientId);
                rows.Add(new InventoryLotBalanceModel
                {
                    BalanceId = b.Id,
                    WarehouseId = b.WarehouseId,
                    WarehouseName = warehouses.GetValueOrDefault(b.WarehouseId)?.Name,
                    WarehouseType = warehouses.GetValueOrDefault(b.WarehouseId)?.WarehouseType,
                    SupplierId = lot?.SupplierId,
                    SupplierName = lot?.SupplierId != null ? suppliers.GetValueOrDefault(lot.SupplierId.Value)?.Name : null,
                    StorageLocationId = b.StorageLocationId,
                    StorageLocationName = b.StorageLocationId != null ? locations.GetValueOrDefault(b.StorageLocationId.Value)?.Name : null,
                    IngredientId = b.IngredientId,
                    IngredientCode = ingredient?.Code,
                    IngredientName = ingredient?.Name,
                    ProcessState = ingredient?.ProcessState,
                    StorageType = ingredient?.StorageType,
                    PackSize = LotPackRules.PackSize(lot?.Note),
                    MaterialLotId = b.MaterialLotId,
                    LotNumber = lot?.LotNumber ?? lot?.LotNo,
                    ExpiryDate = lot?.ExpiryDate,
                    ReceivedDate = lot?.ReceivedDate ?? (lot != null ? (DateTime?)lot.CreatedDate : null),
                    QcStatus = lot?.QcStatus ?? lot?.QualityStatus,
                    LotStatus = lot?.Status,
                    LotStatusName = MaterialLotStatus.Label(lot?.Status),
                    UnitCost = lot?.UnitCost,
                    UnitId = b.UnitId,
                    UnitName = units.GetValueOrDefault(b.UnitId)?.Name,
                    OnHandQuantity = b.OnHandQuantity,
                    ReservedQuantity = b.ReservedQuantity,
                    AvailableQuantity = b.AvailableQuantity,
                    DaysToExpiry = expiry != null ? (expiry.Value - today).Days : null,
                    IsExpired = expired,
                    IsExpiring = expiry != null && !expired && expiry <= today.AddDays(warnDays),
                    BlockReason = BlockReason(lot, today) ?? (b.MaterialLotId != null && lot == null ? "Không tìm thấy lô" : null),
                    UseFefo = policy?.UseFefo ?? true,
                    LabelPending = lot != null && lot.LabelPrintedAt == null,
                    CatalogHeld = lot != null && !lot.IsDeleted && string.Equals(lot.Status, MaterialLotStatus.OnHold, StringComparison.OrdinalIgnoreCase) && ReceivingCatalogRules.IsHeld(lot),
                });
            }

            // KHO-2.2 (D-164 h): hàng đang sơ chế (phiếu Nháp, chế độ Đầy đủ) vẫn nằm trong sổ tới khi nhập kho sau sơ chế – trừ khỏi khả dụng;
            // hết khả dụng → chặn "Đang sơ chế" (không xuất được). Chế độ Chỉ đo không trừ (tồn không đổi, lô vẫn xuất cho sản xuất).
            var inPrep = await InPrepByLotAsync(db, warehouseId, lotIds);
            foreach (var group in rows.Where(r => r.MaterialLotId != null).GroupBy(r => (r.WarehouseId, Lot: r.MaterialLotId!.Value)))
            {
                if (!inPrep.TryGetValue(group.Key, out decimal remaining) || remaining <= 0)
                {
                    continue;
                }
                foreach (var row in group.OrderByDescending(r => r.AvailableQuantity))
                {
                    decimal take = Math.Min(Math.Max(row.AvailableQuantity, 0), remaining);
                    row.InPrepQuantity = take;
                    row.AvailableQuantity -= take;
                    remaining -= take;
                    if (row.AvailableQuantity <= 0 && row.BlockReason == null)
                    {
                        row.BlockReason = PrepBlockReason;
                    }
                }
            }

            // KHO-3 (D-182 b): chế độ Đầy đủ – lô mã thô cần sơ chế (có mã sơ chế) = "Đang nhập – sơ chế": chưa nhập kho, không khả dụng.
            if (prepFull)
            {
                var intake = await IntakeIngredientIdsAsync(db, ingredientIds);
                // KHO-6 (D-192 e): lô nhận trước ngày bật FULL = tồn thô cũ, không chuyển ngược.
                foreach (var row in rows.Where(r => intake.Contains(r.IngredientId) && (fullSince == null || r.ReceivedDate is { } rd && rd >= fullSince.Value.Date)))
                {
                    row.IsIntake = true;
                    row.IntakeQuantity = row.OnHandQuantity - row.InPrepQuantity;
                    row.AvailableQuantity = 0;
                    row.BlockReason ??= IntakeBlockReason;
                }
            }

            // LOTX-1 (D-197 f): lô có kiện đã mở (tồn cả kho không chia hết số / kiện) → lấy trước.
            foreach (var group in rows.Where(r => r.MaterialLotId != null && r.PackSize != null).GroupBy(r => (r.WarehouseId, Lot: r.MaterialLotId!.Value)))
            {
                bool open = LotPackRules.HasOpenPack(group.Sum(r => r.OnHandQuantity), group.First().PackSize);
                foreach (var row in group)
                {
                    row.OpenPack = open;
                }
            }
            // Bao dở chỉ được ưu tiên khi hạn dùng không muộn hơn lô hạn sớm nhất quá ngưỡng hỏi lý do (BusinessRules:Issue:FefoToleranceDaysDry /
            // FefoToleranceDaysFresh – cùng ngưỡng với lúc quét) – tránh gợi ý bao dở hạn muộn làm lô hạn sớm quá hạn.
            var tol = issueRules ?? new AppDelicare.Model.Option.IssueRulesOptions();
            foreach (var group in rows.Where(r => r.BlockReason == null && r.MaterialLotId != null).GroupBy(r => (r.WarehouseId, r.IngredientId)))
            {
                DateTime? earliest = group.Min(r => r.ExpiryDate?.Date);
                foreach (var row in group.Where(r => r.OpenPack && earliest != null && r.ExpiryDate != null))
                {
                    int later = (row.ExpiryDate!.Value.Date - earliest!.Value).Days;
                    if (LotPackRules.NeedReason(later, LotPackRules.IsFresh(row.StorageType, row.ProcessState), tol.FefoToleranceDaysDry, tol.FefoToleranceDaysFresh))
                    {
                        row.OpenPack = false;
                    }
                }
            }

            // Thứ tự xuất theo lô trong từng (kho, nguyên liệu): các dòng cùng lô (khác vị trí) cùng thứ tự.
            foreach (var group in rows.Where(r => r.BlockReason == null).GroupBy(r => (r.WarehouseId, r.IngredientId)))
            {
                bool useFefo = group.First().UseFefo;
                int rank = 0;
                object? previous = null;
                foreach (var row in OrderForPick(group, useFefo))
                {
                    object key = (object?)row.MaterialLotId ?? "no-lot";
                    if (!Equals(key, previous))
                    {
                        rank++;
                        previous = key;
                    }
                    row.PickRank = rank;
                }
            }
            return [.. rows
                .OrderBy(r => r.WarehouseName).ThenBy(r => r.IngredientName)
                .ThenBy(r => r.PickRank ?? int.MaxValue)
                .ThenBy(r => r.ExpiryDate ?? DateTime.MaxValue)];
        }

        /// <summary>
        /// Gợi ý lô xuất: lấy lô xuất được (không bị chặn, khả dụng &gt; 0) theo thứ tự FEFO / FIFO cho tới đủ số lượng.
        /// <paramref name="allocated"/>: số đã phân bổ trước đó trong cùng phiếu theo lô (Guid.Empty = tồn không gắn lô), trừ khỏi khả dụng.
        /// </summary>
        public static LotSuggestionModel Suggest(IReadOnlyCollection<InventoryLotBalanceModel> rows, Guid warehouseId, Guid ingredientId, decimal quantity,
            bool useFefo, IReadOnlyDictionary<Guid, decimal>? allocated = null)
        {
            var mine = rows.Where(r => r.WarehouseId == warehouseId && r.IngredientId == ingredientId).ToList();
            var result = new LotSuggestionModel
            {
                WarehouseId = warehouseId,
                IngredientId = ingredientId,
                IngredientName = mine.FirstOrDefault()?.IngredientName,
                RequestedQuantity = quantity,
                UseFefo = useFefo,
                ListBlocked = [.. mine.Where(r => r.BlockReason != null && r.OnHandQuantity > 0)],
            };
            decimal remaining = quantity;
            foreach (var lot in LotsInPickOrder(mine, useFefo))
            {
                decimal available = lot.Available - (allocated != null && allocated.TryGetValue(lot.Row.MaterialLotId ?? Guid.Empty, out var used) ? used : 0);
                if (remaining <= 0)
                {
                    break;
                }
                if (available <= 0)
                {
                    continue;
                }
                decimal take = Math.Min(available, remaining);
                result.ListPick.Add(new LotPickModel
                {
                    MaterialLotId = lot.Row.MaterialLotId,
                    LabelPending = lot.Row.LabelPending,
                    LotNumber = lot.Row.LotNumber,
                    ExpiryDate = lot.Row.ExpiryDate,
                    ReceivedDate = lot.Row.ReceivedDate,
                    UnitId = lot.Row.UnitId,
                    AvailableQuantity = available,
                    Quantity = take,
                    PickRank = lot.Row.PickRank ?? 0,
                    OpenPack = lot.Row.OpenPack,
                });
                remaining -= take;
            }
            result.PickedQuantity = quantity - Math.Max(remaining, 0);
            result.ShortQuantity = Math.Max(remaining, 0);
            return result;
        }

        /// <summary>KHO-3 (D-182 b): lý do chặn lô hàng nhận chưa nhập kho (chế độ Đầy đủ).</summary>
        public const string IntakeBlockReason = "Đang nhập – sơ chế";

        /// <summary>
        /// KHO-3 (D-182 b): nguyên liệu mà lô của nó là "Đang nhập – sơ chế" khi chế độ Đầy đủ = mã thô (RAW) có <c>RequiresPrep</c> và đã có mã
        /// sơ chế (PREPPED trỏ về qua <c>SourceIngredientId</c>). Suy ra từ dữ liệu sẵn có – không cột trạng thái.
        /// </summary>
        public static async Task<HashSet<Guid>> IntakeIngredientIdsAsync(DatabaseContext db, IReadOnlyCollection<Guid>? ingredientIds = null)
        {
            // G2-HN-1: 2 truy vấn đơn giản trên danh mục nguyên liệu + lọc trong bộ nhớ (trước: 1 câu lồng IN (OPENJSON danh sách dài) ~60 ms / lần, gọi mỗi ngày khi tính nhu cầu).
            var withPrepped = (await db.Ingredient.AsNoTracking()
                .Where(p => !p.IsDeleted && p.ProcessState == "PREPPED" && p.SourceIngredientId != null)
                .Select(p => p.SourceIngredientId!.Value).Distinct().ToListAsync()).ToHashSet();
            if (withPrepped.Count == 0)
            {
                return [];
            }
            var raw = await db.Ingredient.AsNoTracking()
                .Where(i => !i.IsDeleted && i.RequiresPrep && i.ProcessState == "RAW")
                .Select(i => i.Id).ToListAsync();
            var filter = ingredientIds as ISet<Guid> ?? ingredientIds?.ToHashSet();
            return [.. raw.Where(id => withPrepped.Contains(id) && (filter == null || filter.Contains(id)))];
        }

        /// <summary>
        /// KHO-3 (D-182 b, j): khả dụng theo (kho, nguyên liệu) qua cùng quy tắc <see cref="LoadAsync"/> (trừ Đang sơ chế, chặn lô hết hạn / QC /
        /// Đang nhập – sơ chế). Một hàm cho chuyển kho, hủy hàng, dưới ngưỡng an toàn, kế hoạch mua – thay cộng thẳng <c>InventoryBalance.AvailableQuantity</c>.
        /// </summary>
        public static async Task<Dictionary<(Guid WarehouseId, Guid IngredientId), StockAvailability>> AvailabilityAsync(DatabaseContext db, DateTime today,
            int defaultExpiringDays, bool prepFull, Guid? warehouseId = null, IReadOnlyCollection<Guid>? ingredientIds = null, DateTime? fullSince = null)
        {
            var rows = await LoadAsync(db, today, defaultExpiringDays, warehouseId, prepFull: prepFull, fullSince: fullSince);
            return rows.Where(r => ingredientIds == null || ingredientIds.Contains(r.IngredientId))
                .GroupBy(r => (r.WarehouseId, r.IngredientId))
                .ToDictionary(g => g.Key, g => new StockAvailability(
                    g.Where(r => r.BlockReason == null).Sum(r => r.AvailableQuantity),
                    g.Sum(r => r.IntakeQuantity),
                    g.Sum(r => r.InPrepQuantity),
                    g.Where(r => !r.IsIntake).Sum(r => r.OnHandQuantity - r.InPrepQuantity)));
        }

        /// <summary>KHO-2.2: lý do chặn lô đang ở khu sơ chế.</summary>
        public const string PrepBlockReason = "Đang sơ chế";

        /// <summary>
        /// KHO-2.2 (D-164 h): lượng đang sơ chế theo (kho, lô) = Σ SL đưa vào của dòng phiếu sơ chế Nháp chế độ Đầy đủ (FULL). Một hàm dùng cho
        /// tồn khả dụng (<see cref="LoadAsync"/>), kiểm kê (bỏ phần đang sơ chế) và Kho hôm nay.
        /// </summary>
        public static async Task<Dictionary<(Guid WarehouseId, Guid LotId), decimal>> InPrepByLotAsync(DatabaseContext db, Guid? warehouseId, IReadOnlyCollection<Guid>? lotIds = null)
        {
            var rows = await (from l in db.PrepOrderLine.AsNoTracking()
                              join p in db.PrepOrder.AsNoTracking() on l.PrepOrderId equals p.Id
                              where !l.IsDeleted && !p.IsDeleted && p.Status == PrepOrderStatus.Draft && (p.Mode == null || p.Mode == "FULL")
                                  && l.LotId != null && p.WarehouseId != null && (warehouseId == null || p.WarehouseId == warehouseId)
                                  && (lotIds == null || lotIds.Contains(l.LotId!.Value))
                              select new { Warehouse = p.WarehouseId!.Value, Lot = l.LotId!.Value, l.InputQuantity }).ToListAsync();
            return rows.GroupBy(r => (r.Warehouse, r.Lot)).ToDictionary(g => g.Key, g => g.Sum(x => x.InputQuantity));
        }

        /// <summary>
        /// KHO-FIX-1 (D-220): MỘT hàm chung cho mọi đường trừ tồn – phần lô đang nằm trong phiếu sơ chế Nháp (FULL) không được xuất / hủy / chuyển / trả /
        /// điều chỉnh / đảo. Trả câu báo (null = trừ được <paramref name="quantityOut"/>). <paramref name="exceptPrepOrderId"/>: phiếu đang tự nhập kho (bỏ khỏi phần giữ).
        /// Đọc tồn từ sổ (đã lưu trong cùng giao dịch – sổ kho lưu ngay sau mỗi bút toán).
        /// </summary>
        public static async Task<string?> PrepGuardAsync(DatabaseContext db, Guid warehouseId, Guid lotId, decimal quantityOut, Guid? exceptPrepOrderId = null)
        {
            if (quantityOut <= 0m)
            {
                return null;
            }
            var hold = await PrepHoldAsync(db, warehouseId, lotId, exceptPrepOrderId);
            if (hold.InPrep <= 0m || hold.OnHand - quantityOut + 0.0005m >= hold.InPrep)
            {
                return null;
            }
            var lot = await db.MaterialLot.AsNoTracking().Where(l => l.Id == lotId).Select(l => new { No = l.LotNumber ?? l.LotNo, l.IngredientId }).FirstOrDefaultAsync();
            string unit = await (from b in db.InventoryBalance.AsNoTracking()
                                 join u in db.UnitMeasure.AsNoTracking() on b.UnitId equals u.Id
                                 where !b.IsDeleted && b.WarehouseId == warehouseId && b.MaterialLotId == lotId
                                 select u.Name).FirstOrDefaultAsync() ?? string.Empty;
            string N(decimal v) => v.ToString("0.###", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));
            return string.Format(ConstantHelper.Message.LotInPrepGuard, lot?.No ?? string.Empty, N(hold.InPrep), unit, string.Join(", ", hold.Orders),
                N(Math.Max(0m, hold.OnHand - hold.InPrep)), N(hold.OnHand));
        }

        /// <summary>KHO-FIX-1 (D-220): tồn của lô trong kho (mọi vị trí), lượng đang sơ chế (phiếu Nháp FULL) và số các phiếu đó.</summary>
        public static async Task<(decimal OnHand, decimal InPrep, List<string> Orders)> PrepHoldAsync(DatabaseContext db, Guid warehouseId, Guid lotId, Guid? exceptPrepOrderId = null)
        {
            var prep = await (from l in db.PrepOrderLine.AsNoTracking()
                              join p in db.PrepOrder.AsNoTracking() on l.PrepOrderId equals p.Id
                              where !l.IsDeleted && !p.IsDeleted && p.Status == PrepOrderStatus.Draft && (p.Mode == null || p.Mode == "FULL")
                                  && l.LotId == lotId && p.WarehouseId == warehouseId && (exceptPrepOrderId == null || p.Id != exceptPrepOrderId)
                              select new { p.PrepOrderNumber, l.InputQuantity }).ToListAsync();
            if (prep.Count == 0)
            {
                return (0m, 0m, []);
            }
            decimal onHand = await db.InventoryBalance.AsNoTracking().Where(b => !b.IsDeleted && b.WarehouseId == warehouseId && b.MaterialLotId == lotId)
                .SumAsync(b => (decimal?)b.OnHandQuantity) ?? 0m;
            return (onHand, prep.Sum(x => x.InputQuantity), [.. prep.Select(x => x.PrepOrderNumber ?? string.Empty).Distinct()]);
        }

        /// <summary>KHO-FIX-1.3: tồn từng lô trong 1 kho (cộng mọi vị trí).</summary>
        public static async Task<Dictionary<Guid, decimal>> LotOnHandAsync(DatabaseContext db, Guid warehouseId, IReadOnlyCollection<Guid> lotIds)
            => lotIds.Count == 0 ? [] : await db.InventoryBalance.AsNoTracking()
                .Where(b => !b.IsDeleted && b.WarehouseId == warehouseId && b.MaterialLotId != null && lotIds.Contains(b.MaterialLotId.Value))
                .GroupBy(b => b.MaterialLotId!.Value).Select(g => new { g.Key, Qty = g.Sum(b => b.OnHandQuantity) }).ToDictionaryAsync(x => x.Key, x => x.Qty);

        /// <summary>KHO-FIX-1.3: bút toán xuất gần nhất đã trừ lô (ngoài chứng từ <paramref name="exceptReferenceId"/>) – "Hủy lô hết hạn GD-… lúc 00:15 22/12"; null = không tìm thấy.</summary>
        public static async Task<string?> LastOutWhyAsync(DatabaseContext db, Guid warehouseId, Guid lotId, Guid? exceptReferenceId = null)
        {
            var t = await db.InventoryTransaction.AsNoTracking()
                .Where(x => x.MaterialLotId == lotId && x.WarehouseId == warehouseId && x.QuantityOut > 0 && (exceptReferenceId == null || x.ReferenceId != exceptReferenceId))
                .OrderByDescending(x => x.TransactionDate).ThenByDescending(x => x.CreatedDate)
                .Select(x => new { x.TransactionNumber, x.TransactionType, x.ReferenceType, x.TransactionDate, x.QuantityOut }).FirstOrDefaultAsync();
            if (t == null)
            {
                return null;
            }
            string label = t.ReferenceType switch
            {
                InventoryReferenceType.LotExpiry => "hủy lô hết hạn",
                StockDisposalStatus.ReferenceType => "hủy hàng",
                InventoryLedgerService.ReversalReferenceType => "bút toán đảo",
                "StockCount" => "kiểm kê",
                _ => t.TransactionType switch
                {
                    "ISSUE" => "xuất kho", "TRANSFER_OUT" => "chuyển kho", "RETURN" => "trả NCC", "LOSS" => "hao hụt", "WASTE" => "hủy hàng", _ => "điều chỉnh tồn",
                },
            };
            return string.Format(ConstantHelper.Message.PrepLotWhyLedger, label, t.TransactionNumber,
                t.TransactionDate.ToString("HH:mm dd/MM", System.Globalization.CultureInfo.InvariantCulture), t.QuantityOut.ToString("0.###", System.Globalization.CultureInfo.GetCultureInfo("vi-VN")));
        }

        /// <summary>KHO-FIX-1.2 (D-220): lô thô quá hạn còn nằm trong phiếu sơ chế Nháp (FULL) = "chờ QA kết luận" (tính, không lưu cột trạng thái).</summary>
        public sealed record ExpiredInPrepItem(Guid LotId, string LotNo, Guid IngredientId, string? IngredientName, DateTime ExpiryDate, decimal Quantity, string? UnitName, List<string> Orders);

        public static async Task<List<ExpiredInPrepItem>> ExpiredInPrepAsync(DatabaseContext db, DateTime today, IReadOnlyCollection<Guid>? lotIds = null)
        {
            var rows = await (from l in db.PrepOrderLine.AsNoTracking()
                              join p in db.PrepOrder.AsNoTracking() on l.PrepOrderId equals p.Id
                              join m in db.MaterialLot.AsNoTracking() on l.LotId equals m.Id
                              join i in db.Ingredient.AsNoTracking() on m.IngredientId equals i.Id into ij
                              from i in ij.DefaultIfEmpty()
                              join u in db.UnitMeasure.AsNoTracking() on i.BaseUnitId equals u.Id into uj
                              from u in uj.DefaultIfEmpty()
                              where !l.IsDeleted && !p.IsDeleted && p.Status == PrepOrderStatus.Draft && (p.Mode == null || p.Mode == "FULL")
                                  && !m.IsDeleted && m.ExpiryDate != null && m.ExpiryDate < today && (lotIds == null || lotIds.Contains(m.Id))
                              select new { m.Id, No = m.LotNumber ?? m.LotNo, m.IngredientId, Ing = i != null ? i.Name : null, Unit = u != null ? u.Name : null, Exp = m.ExpiryDate!.Value, l.InputQuantity, p.PrepOrderNumber })
                              .ToListAsync();
            return [.. rows.GroupBy(r => r.Id).Select(g => new ExpiredInPrepItem(g.Key, g.First().No ?? string.Empty, g.First().IngredientId, g.First().Ing, g.First().Exp,
                g.Sum(r => r.InputQuantity), g.First().Unit, [.. g.Select(r => r.PrepOrderNumber ?? string.Empty).Distinct()])).OrderBy(x => x.ExpiryDate)];
        }

        /// <summary>Lô xuất được của 1 (kho, nguyên liệu) theo thứ tự xuất, cộng khả dụng các vị trí.</summary>
        public static List<(InventoryLotBalanceModel Row, decimal Available)> LotsInPickOrder(IEnumerable<InventoryLotBalanceModel> rows, bool useFefo)
            => [.. OrderForPick(rows.Where(r => r.BlockReason == null), useFefo)
                .GroupBy(r => r.MaterialLotId)
                .Select(g => (Row: g.First(), Available: g.Sum(x => x.AvailableQuantity)))];

        // ---------------- Kiểm tra dữ liệu đầu vào dùng chung (trả thông báo lỗi tiếng Việt, null = hợp lệ) ----------------

        /// <summary>Kho tồn tại; vị trí (nếu có) thuộc kho.</summary>
        public static async Task<string?> CheckPlaceAsync(DatabaseContext db, Guid warehouseId, Guid? storageLocationId)
        {
            if (!await db.Warehouse.AsNoTracking().AnyAsync(w => w.Id == warehouseId && !w.IsDeleted))
            {
                return ConstantHelper.Message.WarehouseNotFound;
            }
            if (storageLocationId != null
                && !await db.StorageLocation.AsNoTracking().AnyAsync(s => s.Id == storageLocationId && !s.IsDeleted && s.WarehouseId == warehouseId))
            {
                return ConstantHelper.Message.StorageLocationNotInWarehouse;
            }
            return null;
        }

        /// <summary>Nguyên liệu tồn tại; lô (nếu có) tồn tại và thuộc nguyên liệu.</summary>
        public static async Task<(Ingredient? Ingredient, MaterialLot? Lot, string? Error)> CheckIngredientLotAsync(DatabaseContext db, Guid ingredientId, Guid? lotId)
        {
            var ingredient = await db.Ingredient.AsNoTracking().FirstOrDefaultAsync(i => i.Id == ingredientId && !i.IsDeleted);
            if (ingredient == null)
            {
                return (null, null, ConstantHelper.Message.IngredientNotFound);
            }
            if (lotId == null)
            {
                return (ingredient, null, null);
            }
            var lot = await db.MaterialLot.AsNoTracking().FirstOrDefaultAsync(l => l.Id == lotId && !l.IsDeleted);
            if (lot == null)
            {
                return (ingredient, null, ConstantHelper.Message.LotNotFound);
            }
            if (lot.IngredientId != ingredientId)
            {
                return (ingredient, lot, string.Format(ConstantHelper.Message.LotIngredientMismatch, lot.LotNumber ?? lot.LotNo));
            }
            return (ingredient, lot, null);
        }

        /// <summary>
        /// Đơn vị ghi sổ: đơn vị của dòng tồn đang có cho (kho, nguyên liệu, lô) – ưu tiên đúng vị trí; chưa có tồn thì đơn vị yêu cầu,
        /// rồi đơn vị cơ sở của nguyên liệu (BaseUnitId, cột cũ BaseUomId). Yêu cầu khác đơn vị tồn → lỗi (Pilot chưa quy đổi).
        /// </summary>
        public static async Task<(Guid UnitId, string? Error)> ResolveUnitAsync(DatabaseContext db, Guid warehouseId, Guid? storageLocationId,
            Ingredient ingredient, Guid? lotId, Guid? requestedUnitId)
        {
            var units = await db.InventoryBalance.AsNoTracking()
                .Where(b => !b.IsDeleted && b.WarehouseId == warehouseId && b.IngredientId == ingredient.Id && b.MaterialLotId == lotId)
                .Select(b => new { b.StorageLocationId, b.UnitId })
                .ToListAsync();
            Guid? existing = units.FirstOrDefault(u => u.StorageLocationId == storageLocationId)?.UnitId ?? units.FirstOrDefault()?.UnitId;
            if (existing != null)
            {
                if (requestedUnitId != null && requestedUnitId != existing)
                {
                    string? name = await db.UnitMeasure.AsNoTracking().Where(u => u.Id == existing).Select(u => u.Name).FirstOrDefaultAsync();
                    return (Guid.Empty, string.Format(ConstantHelper.Message.UnitMismatch, name ?? existing.ToString()));
                }
                return (existing.Value, null);
            }
            Guid? unit = requestedUnitId ?? ingredient.BaseUnitId ?? ingredient.BaseUomId;
            return unit == null || unit == Guid.Empty ? (Guid.Empty, ConstantHelper.Message.UnitRequired) : (unit.Value, null);
        }

        /// <summary>Phân bổ lượng xuất trên các dòng tồn (vị trí) của 1 (kho, nguyên liệu, lô): vị trí có nhiều khả dụng trước.</summary>
        public static List<(Guid? StorageLocationId, Guid UnitId, decimal Quantity)> AllocateOverLocations(IEnumerable<InventoryBalance> balances, decimal quantity)
        {
            var result = new List<(Guid?, Guid, decimal)>();
            decimal remaining = quantity;
            foreach (var b in balances.Where(b => b.AvailableQuantity > 0).OrderByDescending(b => b.AvailableQuantity))
            {
                if (remaining <= 0)
                {
                    break;
                }
                decimal take = Math.Min(b.AvailableQuantity, remaining);
                result.Add((b.StorageLocationId, b.UnitId, take));
                remaining -= take;
            }
            return remaining > 0 ? [] : result;
        }
    }

    /// <summary>KHO-3: khả dụng (xuất được) · Đang nhập – sơ chế · Đang sơ chế · tồn hiển thị (không gồm Đang nhập).</summary>
    public readonly record struct StockAvailability(decimal Available, decimal Intake, decimal InPrep, decimal OnHand);
}
