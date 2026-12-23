using AppDelicare.Data.Connection;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHO-2.4 (D-164 i, thay quy tắc chuông BE-3 p): <b>một hàm</b> "tồn so mức" dùng chung cho chuông (CommonService.GetAlerts / Bảng điều hành), Việc của tôi,
    /// đầu màn Kho hôm nay, báo cáo Excel Dưới ngưỡng an toàn, công cụ agent <c>get_ton_kho</c> (bản tin kho sáng) và tin báo 1 lần.
    /// <list type="bullet">
    /// <item>Gom theo <b>mã gốc</b>: nguyên liệu đã sơ chế (<c>SourceIngredientId</c>) cộng vào mã thô; <b>COOKED</b> (thành phẩm đã nấu) không tính.</item>
    /// <item>Tồn = khả dụng ở Kho (mọi kho không phải kho bảo quản) + khả dụng chưa nấu ở kho bảo quản (<c>WarehouseType = KITCHEN</c>) – trong phạm vi kho người xem.</item>
    /// <item>Mức: có <c>InventoryPolicie</c> (bản mới nhất mỗi kho) của mã gốc ở Kho trong phạm vi → tối thiểu = Σ MinimumStock (MinStock cũ), tối đa = Σ MaximumStock
    /// (MaxStock cũ, thiếu ở kho nào → không có tối đa); không có → <c>Ingredient.MinimumStock</c>, không có tối đa. PROPOSED – BA/PO CONFIRM (cộng mức nhiều Kho).</item>
    /// <item>Dưới mức: tồn &lt; tối thiểu. MH-1.1 (D-217 i, l4 – thay "có đơn mở → không báo"): còn cảnh báo <b>đến khi tồn thực đạt mức</b>; đơn mua đang chờ giao
    /// (Đã duyệt / Đã gửi NCC / Nhận một phần) chứa mã gốc / dạng sơ chế, đúng hẹn (<see cref="PurchasingRules.CountsAsIncoming"/> – đơn quá hẹn không tính)
    /// → ghi số đang về bên cạnh (<c>IncomingQuantity</c>, <c>OrderedDetail</c>), không tắt cảnh báo.</item>
    /// <item>Đơn vị: dạng sơ chế quy về kg nhận = kg ÷ (1 − hao hụt sơ chế) khi có cấu hình (KHO-3); cùng đơn vị cơ bản của mã gốc (PROPOSED – kg / bó…).</item>
    /// </list>
    /// </summary>
    public static class MinStockRules
    {
        public const string StatusBelow = "Dưới ngưỡng an toàn";

        /// <summary>
        /// MH-1.8 (D-217 i): <b>ngưỡng an toàn</b> – một hàm cho chuông, Việc cần làm, Việc kho hôm nay, Tình trạng kho, Tồn kho, Excel, bản tin sáng:
        /// tồn an toàn (<c>SafetyStock</c>) &gt; 0 → dùng; chưa khai → tồn tối thiểu (<c>MinimumStock</c> / <c>MinStock</c> cũ). Định mức theo kho trước, mức chung của nguyên liệu sau.
        /// </summary>
        public static decimal? Threshold(decimal? safetyStock, decimal? minimumStock) => safetyStock is > 0m ? safetyStock : minimumStock is > 0m ? minimumStock : null;
        private const string Cooked = "COOKED";
        private const string Inactive = "Inactive";
        private const string ReceiptType = "RECEIPT";

        /// <param name="allowed">Kho trong phạm vi (WarehouseScope); null = mọi kho.</param>
        /// <param name="onlyBelow">Chỉ trả dòng dưới ngưỡng an toàn.</param>
        /// <param name="rules">KHO-3 (D-182 b, r): có cấu hình → tồn = khả dụng theo hàm lô dùng chung (<see cref="InventoryLotRules.AvailabilityAsync"/> –
        /// không tính "Đang nhập – sơ chế", Đang sơ chế, lô bị chặn); dạng sơ chế quy về kg nhận = kg ÷ (1 − hao hụt) (<see cref="WasteRules.Gross"/>, hao hụt đo
        /// TB N ngày → chuẩn của mã gốc); hàng Đang nhập của mã gốc = "đang về". Không có cấu hình → cách cũ (KHO-2.4).</param>
        public static async Task<List<MinStockItemModel>> LoadAsync(DatabaseContext db, IReadOnlyCollection<Guid>? allowed, bool onlyBelow = true,
            BusinessRulesOptions? rules = null, DateTime? today = null)
        {
            var ings = await db.Ingredient.AsNoTracking().Where(i => !i.IsDeleted)
                .Select(i => new { i.Id, i.Code, i.Name, i.ProcessState, i.SourceIngredientId, i.MinimumStock, i.SafetyStock, i.BaseUnitId, i.Status }).ToDictionaryAsync(i => i.Id);
            Guid RootOf(Guid id)
            {
                Guid cur = id;
                for (int k = 0; k < 5 && ings.TryGetValue(cur, out var x) && x.SourceIngredientId is { } s && s != cur && ings.ContainsKey(s); k++) cur = s;
                return cur;
            }
            var roots = ings.Values.Where(i => !string.Equals(i.ProcessState, Cooked, StringComparison.OrdinalIgnoreCase)).ToDictionary(i => i.Id, i => RootOf(i.Id));

            var whs = await db.Warehouse.AsNoTracking().Where(w => !w.IsDeleted).Select(w => new { w.Id, w.WarehouseType }).ToListAsync();
            var inScope = whs.Where(w => allowed == null || allowed.Contains(w.Id)).ToList();
            var kitchen = inScope.Where(w => string.Equals(w.WarehouseType, WarehouseTodayService.KitchenStoreType, StringComparison.OrdinalIgnoreCase)).Select(w => w.Id).ToHashSet();
            var scopeIds = inScope.Select(w => w.Id).ToList();
            var mainIds = scopeIds.Where(id => !kitchen.Contains(id)).ToHashSet();

            var scopeSet = scopeIds.ToHashSet();
            List<(Guid WarehouseId, Guid IngredientId, decimal Qty, decimal Intake)> balances;
            DateTime day = (today ?? DateTime.Today).Date;
            if (rules != null)
            {
                var avail = await InventoryLotRules.AvailabilityAsync(db, day, rules.ExpiringLotDays, rules.Prep.IsFull, fullSince: rules.Prep.FullSince);
                balances = [.. avail.Where(a => scopeSet.Contains(a.Key.WarehouseId)).Select(a => (a.Key.WarehouseId, a.Key.IngredientId, a.Value.Available, a.Value.Intake))];
            }
            else
            {
                balances = [.. (await db.InventoryBalance.AsNoTracking().Where(b => !b.IsDeleted && scopeIds.Contains(b.WarehouseId))
                    .GroupBy(b => new { b.WarehouseId, b.IngredientId }).Select(g => new { g.Key.WarehouseId, g.Key.IngredientId, Qty = g.Sum(b => b.AvailableQuantity) }).ToListAsync())
                    .Select(b => (b.WarehouseId, b.IngredientId, b.Qty, 0m))];
            }
            // Dạng sơ chế → kg nhận tương đương (chỉ khi có cấu hình; mã sơ chế mua thẳng từ NCC giữ 1:1 – PrepDemandRules).
            var forms = rules != null
                ? await PrepDemandRules.LoadAsync(db, balances.Select(b => b.IngredientId).Where(id => roots.TryGetValue(id, out var r) && r != id), rules, day)
                : [];
            var main = new Dictionary<Guid, decimal>();
            var kit = new Dictionary<Guid, decimal>();
            var intake = new Dictionary<Guid, decimal>();
            foreach (var b in balances)
            {
                if (!roots.TryGetValue(b.IngredientId, out var root)) continue; // đã nấu / nguyên liệu đã xóa
                decimal qty = forms.TryGetValue(b.IngredientId, out var form) ? WasteRules.Gross(b.Qty, PrepDemandRules.LossPct(form, null), null) : b.Qty;
                var bucket = kitchen.Contains(b.WarehouseId) ? kit : main;
                bucket[root] = bucket.GetValueOrDefault(root) + qty;
                if (b.Intake > 0) intake[root] = intake.GetValueOrDefault(root) + b.Intake;
            }

            var policies = (await db.InventoryPolicy.AsNoTracking().Where(p => !p.IsDeleted)
                    .Select(p => new { p.WarehouseId, p.IngredientId, Safety = p.SafetyStock, Min0 = p.MinimumStock ?? p.MinStock, Max = p.MaximumStock ?? p.MaxStock, p.CreatedDate }).ToListAsync())
                .Select(p => new { p.WarehouseId, p.IngredientId, Min = Threshold(p.Safety, p.Min0), p.Max, p.CreatedDate })
                .Where(p => mainIds.Contains(p.WarehouseId))
                .GroupBy(p => (p.WarehouseId, p.IngredientId)).Select(g => g.OrderByDescending(p => p.CreatedDate).First())
                .Where(p => p.Min != null).GroupBy(p => p.IngredientId).ToDictionary(g => g.Key, g => g.ToList());

            var list = new List<MinStockItemModel>();
            foreach (var root in roots.Values.Distinct())
            {
                var ing = ings[root];
                if (string.Equals(ing.Status, Inactive, StringComparison.OrdinalIgnoreCase)) continue;
                decimal? min; decimal? max;
                if (policies.TryGetValue(root, out var ps))
                {
                    min = ps.Sum(p => p.Min!.Value);
                    max = ps.All(p => p.Max != null) ? ps.Sum(p => p.Max!.Value) : null;
                }
                else
                {
                    min = Threshold(ing.SafetyStock, ing.MinimumStock); max = null;
                }
                if (min is not > 0m) continue;
                decimal m = main.GetValueOrDefault(root), k = kit.GetValueOrDefault(root), q = m + k;
                bool below = q < min.Value;
                if (onlyBelow && !below) continue;
                list.Add(new MinStockItemModel
                {
                    IngredientId = root, IngredientCode = ing.Code, IngredientName = ing.Name, UnitId = ing.BaseUnitId,
                    MainQuantity = m, KitchenQuantity = k, Quantity = q, MinimumStock = min.Value, MaximumStock = max, BelowMin = below,
                    SuggestedQuantity = max != null && max.Value > q ? max.Value - q : null,
                });
            }
            if (list.Count == 0) return list;

            // Đơn mua đang chờ giao của mã gốc / dạng sơ chế.
            var ids = list.Select(x => x.IngredientId).ToHashSet();
            var variants = roots.Where(r => ids.Contains(r.Value)).Select(r => r.Key).ToList();
            var receivable = PurchaseOrderStatus.Receivable.ToList();
            var open = await (from l in db.PurchaseOrderLine.AsNoTracking()
                              join p in db.PurchaseOrder.AsNoTracking() on l.PurchaseOrderId equals p.Id
                              where !l.IsDeleted && !p.IsDeleted && p.Status != null && receivable.Contains(p.Status) && variants.Contains(l.IngredientId)
                              select new { l.IngredientId, l.PurchaseOrderId, l.Quantity, Unit = l.UnitId != Guid.Empty ? l.UnitId : l.UomId, No = p.PurchaseOrderNumber ?? p.PONo, Expected = p.ExpectedDeliveryDate ?? p.ExpectedDate }).ToListAsync();
            open = [.. open.Where(o => PurchasingRules.CountsAsIncoming(o.Expected, day))];
            var received = await PurchasingRules.ReceiptTotalsAsync(db, open.Select(o => o.PurchaseOrderId).Distinct().ToList());
            var openByRoot = open.GroupBy(o => roots[o.IngredientId]).ToDictionary(g => g.Key, g => g.OrderBy(o => o.Expected).ToList());
            var unitIds = list.Where(x => x.UnitId != null).Select(x => x.UnitId!.Value).Distinct().ToList();
            var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
            var preferred = (await (from sm in db.SupplierMaterial.AsNoTracking()
                                    join s in db.Supplier.AsNoTracking() on sm.SupplierId equals s.Id
                                    where !sm.IsDeleted && ids.Contains(sm.IngredientId) && (sm.Status == null || sm.Status == "Active")
                                    select new { sm.IngredientId, sm.IsPreferred, sm.UnitPrice, s.Name }).ToListAsync())
                .GroupBy(x => x.IngredientId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.IsPreferred).ThenBy(x => x.UnitPrice ?? decimal.MaxValue).First().Name);
            foreach (var x in list)
            {
                x.UnitName = x.UnitId is { } u ? units.GetValueOrDefault(u) : null;
                x.PreferredSupplierName = preferred.GetValueOrDefault(x.IngredientId);
                var parts = new List<string>();
                if (intake.TryGetValue(x.IngredientId, out var inQty) && inQty > 0)
                {
                    // KHO-3: hàng đã nhận đang sơ chế / chờ nhập kho = "đang về" (không báo dưới mức, không đề nghị mua thêm).
                    x.Ordered = true;
                    parts.Add($"Đang nhập – sơ chế {Math.Round(inQty, 3):0.###} {x.UnitName}".TrimEnd());
                }
                if (openByRoot.TryGetValue(x.IngredientId, out var po))
                {
                    x.Ordered = true;
                    // Số đang về = đặt − đã nhận đạt, chỉ dòng cùng đơn vị cơ bản của mã gốc (khác đơn vị → chỉ ghi số đơn ở chi tiết). PROPOSED – BA/PO CONFIRM.
                    x.IncomingQuantity = po.Where(o => o.Unit == x.UnitId)
                        .Sum(o => Math.Max(0m, o.Quantity - (received.GetValueOrDefault(o.PurchaseOrderId)?.GetValueOrDefault(o.IngredientId).Received ?? 0m)));
                    if (x.IncomingQuantity > 0)
                    {
                        parts.Add($"Đang về {Math.Round(x.IncomingQuantity, 3):0.###} {x.UnitName}".TrimEnd());
                    }
                    parts.AddRange(po.Select(o => o.Expected != null ? $"{o.No} (giao {o.Expected:dd/MM})" : o.No ?? string.Empty).Where(t => t.Length > 0).Distinct().Take(3));
                }
                if (parts.Count > 0) x.OrderedDetail = string.Join(" · ", parts);
                x.StatusText = !x.BelowMin ? null : StatusBelow;
            }
            list = [.. list.OrderBy(x => x.Quantity / x.MinimumStock).ThenBy(x => x.IngredientName)];
            int i = 0;
            list.ForEach(x => x.STT = ++i);
            return list;
        }

        /// <summary>
        /// Báo <b>1 lần khi vừa chạm ngưỡng</b> (D-164 i): mỗi mã gốc dưới ngưỡng an toàn, chưa có đơn mua chờ giao → tin bot Vận hành cho nhóm <c>Inventory:MinStockAlertGroups</c>.
        /// Khóa chống trùng = mã gốc + lần nhập kho (RECEIPT) gần nhất của mã gốc / dạng sơ chế: còn dưới mức thì không báo lại; nhập hàng rồi lại tụt dưới mức → báo lần mới.
        /// Không thêm bảng / cột (khóa nằm ở OutboundMessage sẵn có). Gọi sau ghi sổ xuất kho và bằng job hằng ngày; chạy lại không gửi trùng. Trả số mã gốc đã báo.
        /// </summary>
        public static async Task<int> NotifyNewAsync(DatabaseContext db, INotificationService notifications, IReadOnlyCollection<string> groups, CancellationToken ct = default,
            BusinessRulesOptions? rules = null, DateTime? today = null)
        {
            var items = await LoadAsync(db, null, true, rules, today); // MH-1.1 (D-217 i): có đơn đang về vẫn báo (1 lần / lần chạm ngưỡng)
            if (items.Count == 0 || groups.Count == 0) return 0;
            var users = await RecipientResolver.UsersInGroupsAsync(db, groups, ct);
            if (users.Count == 0) return 0;
            var ids = items.Select(x => x.IngredientId).ToHashSet();
            var ings = await db.Ingredient.AsNoTracking().Where(i => !i.IsDeleted).Select(i => new { i.Id, i.SourceIngredientId }).ToListAsync(ct);
            var variantRoot = ings.ToDictionary(i => i.Id, i => i.SourceIngredientId is { } s && ids.Contains(s) ? s : i.Id);
            var variants = variantRoot.Where(v => ids.Contains(v.Value)).Select(v => v.Key).ToList();
            var lastReceipt = (await db.InventoryTransaction.AsNoTracking().Where(t => t.TransactionType == ReceiptType && t.QuantityIn > 0 && variants.Contains(t.IngredientId))
                    .GroupBy(t => t.IngredientId).Select(g => new { g.Key, Last = g.Max(t => t.TransactionDate) }).ToListAsync(ct))
                .GroupBy(x => variantRoot[x.Key]).ToDictionary(g => g.Key, g => g.Max(x => x.Last));
            int sent = 0;
            foreach (var x in items)
            {
                string episode = lastReceipt.TryGetValue(x.IngredientId, out var at) ? at.ToString("yyyyMMddHHmmss") : "0";
                int n = await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
                {
                    Template = NotificationCatalog.ManualText, UserIds = users, BotCode = MessagingCode.BotVanHanh,
                    Data = new
                    {
                        text = $"⚠️ {x.IngredientName} dưới ngưỡng an toàn: còn {x.Quantity:0.###} {x.UnitName} (Kho {x.MainQuantity:0.###} + kho bảo quản {x.KitchenQuantity:0.###}) / tối thiểu {x.MinimumStock:0.###}."
                            + (x.SuggestedQuantity is { } s ? $" Gợi ý mua {s:0.###} {x.UnitName}." : string.Empty),
                    },
                    IdempotencyKey = $"MINSTOCK:{x.IngredientId:N}:{episode}",
                    CorrelationId = $"minstock:{x.IngredientId:N}",
                });
                if (n > 0) sent++;
            }
            return sent;
        }
    }
}
