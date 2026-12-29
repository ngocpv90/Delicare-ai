using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-1.4 (D-161 c, R3 / R4 / R13 GAP_PROD_PREP): bếp cân 1 số sau sơ chế → hao hụt = (trước − sau) / trước; phiếu gộp nhiều NCC → chia số sau theo tỷ lệ khối lượng
    /// từng dòng (R4) – đo đối chứng thì cân riêng từng dòng; nhập kho (Post): FULL = xuất lô thô (ISSUE) + nhập 1 lô mã Đã sơ chế (RECEIPT) với đơn giá = tiền mua ÷ kg sau
    /// (giữ tổng tiền – R13); MEASURE = chỉ ghi số, tồn không đổi. Post chỉ từ Nháp → bấm 2 lần không nhân đôi. Quyền theo màn <c>scm-prep</c>
    /// (chưa có cơ chế quyền theo từng kho – PROPOSED – BA/PO CONFIRM: lọc theo kho trên màn).
    /// </summary>
    public partial class PrepOrderService
    {
        private const int QtyDecimals = 4;

        // ------------------------------------------------------------------ đọc
        public async Task<IResult<PrepBoardModel>> GetBoard(DateTime? date, Guid? warehouseId)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime day = (date ?? _clock.Now).Date, next = day.AddDays(1);
                var orders = await db.PrepOrder.AsNoTracking()
                    .Where(p => !p.IsDeleted && (warehouseId == null || p.WarehouseId == warehouseId)
                        && ((p.Status == PrepOrderStatus.Draft && p.PrepDate < next) || (p.Status == PrepOrderStatus.Posted && p.PrepDate >= day && p.PrepDate < next)))
                    .OrderBy(p => p.PrepDate).ThenBy(p => p.PrepOrderNumber).ToListAsync();
                var models = await BuildAsync(orders, day);
                var model = new PrepBoardModel
                {
                    Date = day, Mode = _rules.Prep.Mode, ModeName = PrepOrderStatus.ModeLabel(_rules.Prep.Mode), Enabled = _rules.Prep.Enabled, ScanAfterPrep = _rules.Prep.IsFull && _rules.Prep.ScanAfterPrep, AlertDeviationPoints = _rules.Waste.AlertDeltaPct,
                    ListWaiting = [.. models.Where(m => m.Status == PrepOrderStatus.Draft && m.PrepDate >= day)],
                    ListMissing = [.. models.Where(m => m.Status == PrepOrderStatus.Draft && m.PrepDate < day)],
                    ListPosted = [.. models.Where(m => m.Status == PrepOrderStatus.Posted).OrderByDescending(m => m.PostedAt)],
                };
                model.CountWaiting = model.ListWaiting.Count;
                model.CountMissing = model.ListMissing.Count;
                model.CountPosted = model.ListPosted.Count;
                model.ListControl = await ControlPlanAsync(day, [.. models.Where(m => m.PrepDate >= day && m.PrepDate < next)]);
                return Result<PrepBoardModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetBoard: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<PrepOrderModel>> GetDetail(Guid id)
        {
            try
            {
                var order = await _unitOfWork.DbContext.PrepOrder.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);
                if (order == null)
                {
                    return Result<PrepOrderModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var model = (await BuildAsync([order], order.PrepDate.Date)).Single();
                return Result<PrepOrderModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDetail: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResults<PrepOrderModel>> GetList(PrepOrderListRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var q = db.PrepOrder.AsNoTracking().Where(p => !p.IsDeleted);
                if (request.WarehouseId != null) q = q.Where(p => p.WarehouseId == request.WarehouseId);
                if (request.IngredientId != null) q = q.Where(p => p.IngredientId == request.IngredientId || p.PreppedIngredientId == request.IngredientId);
                if (!string.IsNullOrWhiteSpace(request.Status)) q = q.Where(p => p.Status == request.Status);
                if (request.FromDate != null) q = q.Where(p => p.PrepDate >= request.FromDate.Value.Date);
                if (request.ToDate != null)
                {
                    var to = request.ToDate.Value.Date.AddDays(1);
                    q = q.Where(p => p.PrepDate < to);
                }
                if (!string.IsNullOrWhiteSpace(request.SearchText))
                {
                    string s = request.SearchText.Trim();
                    var ingIds = db.Ingredient.Where(i => i.Name!.Contains(s) || i.Code!.Contains(s)).Select(i => i.Id);
                    q = q.Where(p => p.PrepOrderNumber!.Contains(s) || ingIds.Contains(p.IngredientId));
                }
                int total = await q.CountAsync();
                int size = Math.Clamp(request.PageSize, 1, 200), page = Math.Max(request.Page, 1);
                var rows = await q.OrderByDescending(p => p.PrepDate).ThenByDescending(p => p.PrepOrderNumber).Skip((page - 1) * size).Take(size).ToListAsync();
                var list = await BuildAsync(rows, (_clock.Now).Date);
                return new Results<PrepOrderModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = total };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetList: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// KHO-3.5: người cân sau của phiếu = người của lần ghi số cân (OutputQuantity) gần nhất trong nhật ký AuditChange, bỏ qua lần ghi cùng lượt
        /// "Nhập kho" (số cân kiểm của Kho – cùng CorrelationId với dòng đổi trạng thái Nháp → Đã nhập kho). Trước đây lấy ModifiedBy → sau khi Kho
        /// cân kiểm + nhập kho rồi Hoàn tác, chính người Kho bị coi là người cân và không nhập kho lại được. Không có nhật ký → ModifiedBy như cũ.
        /// </summary>
        private static async Task<Guid?> WeigherAsync(AppDelicare.Data.Connection.DatabaseContext db, PrepOrder order)
            => (await WeighedAsync(db, order)).User;

        /// <summary>XNK-1.5 (D-218 i): người cân sau sơ chế + giờ ghi số cân (cùng quy tắc <see cref="WeigherAsync"/>; thiếu nhật ký → người sửa phiếu gần nhất).</summary>
        internal static async Task<(Guid? User, DateTime? At)> WeighedAsync(AppDelicare.Data.Connection.DatabaseContext db, PrepOrder order)
        {
            var rows = await db.AuditChange.AsNoTracking()
                .Where(a => a.IdChange == order.Id && a.EntityName == nameof(PrepOrder) && a.Changes != null)
                .OrderByDescending(a => a.CreatedDate).Select(a => new { Changes = a.Changes!, a.CreatedDate }).Take(200).ToListAsync();
            var logs = rows.Select(r => r.Changes).ToList();
            static string? Tag(string text, string key)
            {
                var m = System.Text.RegularExpressions.Regex.Match(text, key + @"\s*([0-9A-Za-z:-]+)");
                return m.Success ? m.Groups[1].Value : null;
            }
            string postMark = $"Status: From '{PrepOrderStatus.Draft}' to '{PrepOrderStatus.Posted}'";
            var postRuns = logs.Where(c => c.Contains(postMark)).Select(c => Tag(c, "CorrelationId:")).Where(c => c != null).ToHashSet();
            foreach (var r in rows)
            {
                string c = r.Changes;
                if (!c.Contains("- OutputQuantity:") || postRuns.Contains(Tag(c, "CorrelationId:")))
                {
                    continue;
                }
                return (Tag(c, "Actor: USER:") is { } u && Guid.TryParse(u, out var id) ? id : order.ModifiedBy, r.CreatedDate);
            }
            return (order.ModifiedBy, order.ModifiedDate);
        }

        // ------------------------------------------------------------------ ghi
        /// <summary>Ghi số cân sau (chưa nhập kho) – để máy tính bảng lưu dở / xem hao hụt + chia NCC trước khi bấm Nhập kho.</summary>
        public Task<IResult<PrepOrderModel>> SetOutput(PrepOrderOutputRequest request)
            => RunAsync(request.Id, "SetOutput", async (order, lines) =>
            {
                string err = ApplyOutput(order, lines, request);
                if (!string.IsNullOrEmpty(err))
                {
                    return (err, err);
                }
                // PREP-2.2 (KIT-E12-3): thông báo kèm số + đơn vị + hao hụt + mốc so (TB 30 ngày / định mức).
                var db = _unitOfWork.DbContext;
                var ingInfo = await db.Ingredient.AsNoTracking().Where(i => i.Id == order.IngredientId).Select(i => new { i.Name, i.BaseUnitId, i.StandardWastePercent }).FirstOrDefaultAsync();
                string unit = ingInfo?.BaseUnitId is { } bu ? await db.UnitMeasure.AsNoTracking().Where(u => u.Id == bu).Select(u => u.Name).FirstOrDefaultAsync() ?? "kg" : "kg";
                var dev = await WasteAverageAsync(order);
                string basis = dev is { } a ? $" (trung bình {Math.Max(_rules.Waste.AvgDays, 1)} ngày {Fmt(a, 1)} %)"
                    : ingInfo?.StandardWastePercent is { } s && s > 0 ? $" (định mức {Fmt(s, 1)} %)" : string.Empty;
                return (string.Empty, string.Format(ConstantHelper.Message.PrepOutputSaved, Fmt(order.OutputQuantity, 3), unit, ingInfo?.Name, Fmt(order.WastePercent, 1), basis));
            });

        /// <summary>Nhập kho: (có số gửi kèm thì ghi số trước) → bắt buộc có số sau → FULL: xuất lô thô + nhập lô Đã sơ chế; MEASURE: chỉ ghi số. Phiếu → Đã nhập kho / Đã ghi số.</summary>
        private Task<IResult<PrepOrderModel>> PostCoreAsync(PrepOrderOutputRequest request)
            => RunAsync(request.Id, "Post", async (order, lines) =>
            {
                var db = _unitOfWork.DbContext;
                // KHO-3 (D-182 g): người cân sau = người ghi số cân gần nhất ngoài lượt nhập kho (KHO-3.5: số cân kiểm của Kho lúc nhập kho / Hoàn tác không tính – xem WeigherAsync).
                Guid? weigher = order.OutputQuantity != null ? await WeigherAsync(db, order) : null;
                var me = _currentActor.RequireActor().UserId;
                if (request.OutputQuantity != null || request.ListLine.Count > 0)
                {
                    weigher = me;
                    string err = ApplyOutput(order, lines, request);
                    if (!string.IsNullOrEmpty(err))
                    {
                        return (err, err);
                    }
                }
                if (order.OutputQuantity is not > 0m || lines.Any(l => l.OutputQuantity == null))
                {
                    string m = string.Format(ConstantHelper.Message.PrepOutputMissing, order.PrepOrderNumber);
                    return (m, m);
                }
                var actor = me;
                DateTime now = _clock.Now;
                var ing = await db.Ingredient.AsNoTracking().FirstAsync(i => i.Id == order.IngredientId);
                // KHO-3 (D-182 g): ⛔ người nhập kho ≠ người cân sau (admin miễn theo ApprovalBlockSelfApproval).
                if (_rules.Prep.IsFull)
                {
                    // KHO-3 (D-182 g): FULL – nhập kho là việc của Kho (quyền Sửa màn Kho hôm nay); MEASURE giữ như cũ (khu sơ chế ghi số).
                    var perms = await _permissionService.GetAsync(actor);
                    if (!_permissionService.IsAllowed(perms, "scm-today", PermissionAction.Edit))
                    {
                        string m = string.Format(ConstantHelper.Message.PrepPostWarehouseOnly, order.PrepOrderNumber);
                        return (m, m);
                    }
                    if (_rules.ApprovalBlockSelfApproval && weigher == actor && !perms.IsAdmin)
                    {
                        string m = string.Format(ConstantHelper.Message.PrepSelfPost, order.PrepOrderNumber);
                        return (m, m);
                    }
                }
                // KHO-3 (D-182 g): hao hụt lệch > Waste:AlertDeltaPct so TB Waste:AvgDays ngày → phải cân kiểm (số kiểm thay số cân sau) + báo Trưởng kho.
                if (request.CheckOutputQuantity is { } check)
                {
                    if (check <= 0m || check > lines.Sum(l => l.InputQuantity))
                    {
                        string m = string.Format(ConstantHelper.Message.PrepCheckInvalid, Fmt(lines.Sum(l => l.InputQuantity), 3));
                        return (m, m);
                    }
                    decimal before = order.OutputQuantity ?? 0m;
                    ScaleOutput(order, lines, check);
                    await NotifyCheckAsync(order, ing.Name ?? string.Empty, before, check);
                }
                else if (_rules.Prep.IsFull && await WasteDeviationAsync(order) is { } dev)
                {
                    string m = string.Format(ConstantHelper.Message.PrepNeedCheck, order.PrepOrderNumber, Fmt(order.WastePercent, 1), Fmt(dev.Average, 1), dev.Basis);
                    return (m, m);
                }
                // D-162 b: ngày đo đối chứng, phiếu ≥ 2 NCC → cân riêng từng NCC hoặc ghi lý do bỏ qua.
                if (!order.IsControl && ControlRequiredFor(order, lines))
                {
                    if (string.IsNullOrWhiteSpace(request.SkipControlReason))
                    {
                        string m = string.Format(ConstantHelper.Message.PrepControlRequired, ing.Name);
                        return (m, m);
                    }
                    order.ControlNote = Trim(ControlSkipPrefix + request.SkipControlReason.Trim(), 500);
                }
                // Chế độ lúc nhập kho quyết định (phiếu Nháp chưa đổi tồn – chuyển MEASURE → FULL thì phiếu Nháp cũ nhập kho đầy đủ, phiếu đã ghi giữ nguyên).
                string mode = _rules.Prep.IsFull ? PrepRulesOptions.Full : PrepRulesOptions.Measure;
                string? lotNumber = null;
                if (mode == PrepRulesOptions.Full)
                {
                    if (order.PreppedIngredientId == null || order.WarehouseId == null)
                    {
                        string m = string.Format(ConstantHelper.Message.PrepNoPreppedIngredient, order.PrepOrderNumber);
                        return (m, m);
                    }
                    var prepped = await db.Ingredient.AsNoTracking().FirstAsync(i => i.Id == order.PreppedIngredientId);
                    var grUnits = await db.GoodsReceiptLine.AsNoTracking().Where(g => lines.Select(l => l.GoodsReceiptLineId).Contains(g.Id)).ToDictionaryAsync(g => g.Id, g => g.UnitId);
                    Guid rawUnit = ing.BaseUnitId ?? grUnits.Values.FirstOrDefault();
                    // KHO-FIX-1.2 (D-220): lô thô quá hạn khi đang sơ chế → chặn nhập kho, chờ QA kết luận (Dùng được = hạn mới; Không dùng = hủy).
                    var lotIdsInOrder = lines.Where(l => l.LotId != null).Select(l => l.LotId!.Value).Distinct().ToList();
                    var expiredLot = await db.MaterialLot.AsNoTracking()
                        .Where(m => lotIdsInOrder.Contains(m.Id) && m.ExpiryDate != null && m.ExpiryDate < _clock.Today)
                        .OrderBy(m => m.ExpiryDate).Select(m => new { No = m.LotNumber ?? m.LotNo, m.ExpiryDate }).FirstOrDefaultAsync();
                    if (expiredLot != null)
                    {
                        string m = string.Format(ConstantHelper.Message.PrepLotExpiredWaitQa, expiredLot.No, expiredLot.ExpiryDate!.Value.ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture), order.PrepOrderNumber);
                        return (m, m);
                    }
                    // PREP-2.1 (WH-E13-2, D-88 c): kiểm tồn từng lô TRƯỚC khi ghi sổ – thiếu thì báo rõ lô / số / phiếu khác đang giữ dòng + cách gỡ (không ném lỗi sổ kho thô).
                    foreach (var g in lines.Where(l => l.LotId != null).GroupBy(l => l.LotId!.Value))
                    {
                        decimal need = g.Sum(l => l.InputQuantity);
                        decimal have = await db.InventoryBalance.AsNoTracking()
                            .Where(b => !b.IsDeleted && b.WarehouseId == order.WarehouseId && b.IngredientId == order.IngredientId && b.MaterialLotId == g.Key && b.OnHandQuantity > 0)
                            .SumAsync(b => (decimal?)b.OnHandQuantity) ?? 0m;
                        if (have + 0.0005m >= need)
                        {
                            continue;
                        }
                        string lotNo = await db.MaterialLot.AsNoTracking().Where(m => m.Id == g.Key).Select(m => m.LotNumber ?? m.LotNo).FirstOrDefaultAsync() ?? string.Empty;
                        string unitName = await db.UnitMeasure.AsNoTracking().Where(u => u.Id == ing.BaseUnitId).Select(u => u.Name).FirstOrDefaultAsync() ?? string.Empty;
                        var grlIds = g.Where(l => l.GoodsReceiptLineId != null).Select(l => l.GoodsReceiptLineId!.Value).ToList();
                        var others = await (from pl in db.PrepOrderLine.AsNoTracking()
                                            join po in db.PrepOrder.AsNoTracking() on pl.PrepOrderId equals po.Id
                                            where !pl.IsDeleted && !po.IsDeleted && po.Status != PrepOrderStatus.Cancelled && po.Id != order.Id
                                                && (pl.LotId == g.Key || (pl.GoodsReceiptLineId != null && grlIds.Contains(pl.GoodsReceiptLineId.Value)))
                                            select po.PrepOrderNumber).Distinct().ToListAsync();
                        // KHO-FIX-1.3: không trùng dòng / không phiếu khác → tra sổ kho nêu đúng bút toán đã trừ (số, loại, giờ) thay cho câu mặc định.
                        string why = g.Count() > 1 ? string.Format(ConstantHelper.Message.PrepLotWhyDuplicate, order.PrepOrderNumber)
                            : others.Count > 0 ? string.Format(ConstantHelper.Message.PrepLotWhyOther, string.Join(", ", others))
                            : await InventoryLotRules.LastOutWhyAsync(db, order.WarehouseId.Value, g.Key, order.Id) ?? ConstantHelper.Message.PrepLotWhyIssued;
                        string m = have <= _rules.Receiving.RoundingQuantity && g.Count() == 1
                            ? string.Format(ConstantHelper.Message.PrepLotEmpty, lotNo, why, order.PrepOrderNumber)
                            : string.Format(ConstantHelper.Message.PrepLotShort, lotNo, Fmt(have, 3), Fmt(need, 3), unitName, why, order.PrepOrderNumber);
                        return (m, m);
                    }
                    // 1) Xuất lô thô theo từng dòng (lô có thể nằm ở nhiều vị trí trong kho → trừ lần lượt).
                    foreach (var l in lines.Where(l => l.LotId != null))
                    {
                        Guid unit = l.GoodsReceiptLineId is { } gl && grUnits.TryGetValue(gl, out var u) ? u : rawUnit;
                        decimal left = l.InputQuantity;
                        var balances = await db.InventoryBalance.AsNoTracking()
                            .Where(b => !b.IsDeleted && b.WarehouseId == order.WarehouseId && b.IngredientId == order.IngredientId && b.MaterialLotId == l.LotId && b.OnHandQuantity > 0)
                            .OrderBy(b => b.StorageLocationId).ToListAsync();
                        foreach (var b in balances)
                        {
                            if (left <= 0) break;
                            decimal take = Math.Min(left, b.OnHandQuantity);
                            await _ledger.PostAsync(new InventoryPostRequest
                            {
                                TransactionType = "ISSUE", TransactionNumber = order.PrepOrderNumber, WarehouseId = order.WarehouseId.Value, StorageLocationId = b.StorageLocationId,
                                IngredientId = order.IngredientId, MaterialLotId = l.LotId, UnitId = b.UnitId, QuantityOut = take, UnitCost = l.UnitCost,
                                ReferenceType = PrepOrderStatus.Reference, ReferenceId = order.Id, TransactionDate = now,
                                Note = $"Xuất sơ chế theo phiếu {order.PrepOrderNumber}", AllowInPrep = true, // KHO-FIX-1: chính phiếu sơ chế lấy phần đang sơ chế
                            });
                            left -= take;
                        }
                        if (left > 0)
                        {
                            // Ném để ledger báo thiếu tồn đúng mẫu (người gọi rollback + trả 400).
                            await _ledger.PostAsync(new InventoryPostRequest
                            {
                                TransactionType = "ISSUE", TransactionNumber = order.PrepOrderNumber, WarehouseId = order.WarehouseId.Value, IngredientId = order.IngredientId,
                                MaterialLotId = l.LotId, UnitId = unit, QuantityOut = left, UnitCost = l.UnitCost, ReferenceType = PrepOrderStatus.Reference, ReferenceId = order.Id, TransactionDate = now,
                                AllowInPrep = true,
                            });
                        }
                    }
                    // 2) Lô mã Đã sơ chế: đơn giá = tiền mua ÷ kg sau (giữ tổng tiền); hạn giữ theo mã sơ chế / cấu hình.
                    decimal amount = order.InputAmount ?? lines.Sum(l => l.InputAmount ?? 0m);
                    decimal output = order.OutputQuantity.Value;
                    decimal unitCost = Math.Round(amount / output, 2);
                    // KHO-3 (D-182 h): hạn lô sau sơ chế = sớm hơn của (hạn lô nhận sớm nhất, giờ nhập kho + hạn dùng mã sơ chế; thiếu → Prep:DefaultShelfHours).
                    var srcExpiry = await db.MaterialLot.AsNoTracking().Where(m => lines.Select(l => l.LotId).Contains(m.Id) && m.ExpiryDate != null).MinAsync(m => m.ExpiryDate);
                    // KitchenHoldHours chỉ dùng cho kho bảo quản (D-182 h) – không áp cho lô nhập Kho.
                    DateTime expiry = prepped.ShelfLifeDays is > 0 ? now.AddDays(prepped.ShelfLifeDays.Value) : now.AddHours(Math.Max(_rules.Prep.DefaultShelfHours, 1));
                    if (srcExpiry != null && srcExpiry < expiry)
                    {
                        expiry = srcExpiry.Value;
                    }
                    lotNumber = await _documentNumberService.NextAsync(DocumentKind.MaterialLot, now.Date, "SC");
                    // KHO-3 (D-182 i): NCC chính = NCC đưa vào nhiều nhất; truy xuất nguồn theo dòng phiếu sơ chế (LotId, SupplierId) – không ghi vào ghi chú lô.
                    Guid? mainSupplier = lines.Where(l => l.SupplierId != null).GroupBy(l => l.SupplierId).OrderByDescending(g => g.Sum(l => l.InputQuantity)).Select(g => g.Key).FirstOrDefault();
                    var lot = new MaterialLot
                    {
                        Id = Guid.NewGuid(), LotNumber = lotNumber, LotNo = lotNumber, IngredientId = prepped.Id, SupplierId = mainSupplier,
                        ManufactureDate = now, ReceivedDate = now, ExpiryDate = expiry, UnitCost = unitCost,
                        QcStatus = LotQcStatus.Dat, QualityStatus = LotQcStatus.Dat, Status = MaterialLotStatus.Available,
                        Note = $"Phiếu sơ chế {order.PrepOrderNumber}",
                    };
                    _unitOfWork.MaterialLotRepository.Add(lot);
                    await _ledger.PostAsync(new InventoryPostRequest
                    {
                        TransactionType = "RECEIPT", TransactionNumber = order.PrepOrderNumber, WarehouseId = order.WarehouseId.Value, IngredientId = prepped.Id, MaterialLotId = lot.Id,
                        UnitId = prepped.BaseUnitId ?? rawUnit, QuantityIn = output, UnitCost = unitCost, ReferenceType = PrepOrderStatus.Reference, ReferenceId = order.Id, TransactionDate = now,
                        Note = $"Nhập kho dạng sơ chế theo phiếu {order.PrepOrderNumber} – hao hụt {Fmt(order.WastePercent, 1)} %",
                    });
                    order.OutputLotId = lot.Id;
                }
                order.Mode = mode;
                order.Status = PrepOrderStatus.Posted;
                order.PostedAt = now;
                order.PostedBy = actor;
                string name = ing.Name ?? string.Empty;
                string msg = mode == PrepRulesOptions.Full
                    ? string.Format(ConstantHelper.Message.PrepPostedFull, Fmt(order.OutputQuantity, 3), name, lotNumber, Fmt(order.WastePercent, 1))
                    : string.Format(ConstantHelper.Message.PrepPostedMeasure, Fmt(order.OutputQuantity, 3), name, Fmt(order.WastePercent, 1));
                return (string.Empty, msg);
            });

        public Task<IResult<PrepOrderModel>> Cancel(PrepOrderCancelRequest request)
            => RunAsync(request.Id, "Cancel", async (order, lines) =>
            {
                if (string.IsNullOrWhiteSpace(request.Reason))
                {
                    return (ConstantHelper.Message.PrepCancelReason, ConstantHelper.Message.PrepCancelReason);
                }
                order.Status = PrepOrderStatus.Cancelled;
                order.Note = Trim(PurchasingRules.AppendNote(order.Note, $"Hủy: {request.Reason.Trim()}") ?? string.Empty, 1000);
                await Task.CompletedTask;
                return (string.Empty, string.Format(ConstantHelper.Message.PrepCancelled, order.PrepOrderNumber));
            });

        /// <summary>Thêm 1 lô thô (cùng nguyên liệu, còn tồn ở kho của phiếu, chưa nằm trong phiếu sơ chế khác chưa hủy). Số lượng trống = toàn bộ tồn của lô.</summary>
        public Task<IResult<PrepOrderModel>> AddLine(PrepOrderAddLineRequest request)
            => RunAsync(request.Id, "AddLine", (order, lines) => AddLotLineAsync(order, lines, request.LotId, request.InputQuantity, "Thêm tay từ lô "));

        /// <summary>Thêm 1 lô thô vào phiếu Nháp: lô cùng nguyên liệu, chưa nằm trong phiếu sơ chế khác (chưa hủy), còn tồn ở kho của phiếu; số trống = toàn bộ tồn.</summary>
        private async Task<(string Error, string Message)> AddLotLineAsync(PrepOrder order, List<PrepOrderLine> lines, Guid lotId, decimal inputQuantity, string note)
        {
            var db = _unitOfWork.DbContext;
            await DbLocks.AcquireAsync(db, PrepGiveLock);
            var lot = await db.MaterialLot.AsNoTracking().FirstOrDefaultAsync(m => m.Id == lotId && !m.IsDeleted && m.IngredientId == order.IngredientId);
            var ingName = await db.Ingredient.AsNoTracking().Where(i => i.Id == order.IngredientId).Select(i => i.Name).FirstOrDefaultAsync();
            if (lot == null)
            {
                string m = string.Format(ConstantHelper.Message.PrepLotInvalid, ingName);
                return (m, m);
            }
            string lotNo = lot.LotNumber ?? lot.LotNo ?? string.Empty;
            // KHO-3 (D-182 c): phiếu đã cân sau → không thêm hàng (hoàn tác cân trước).
            if (_rules.Prep.IsFull && order.OutputQuantity != null)
            {
                string m = string.Format(ConstantHelper.Message.PrepWeighedLocked, order.PrepOrderNumber);
                return (m, m);
            }
            var used = await (from pl in db.PrepOrderLine.AsNoTracking()
                              join po in db.PrepOrder.AsNoTracking() on pl.PrepOrderId equals po.Id
                              where !pl.IsDeleted && !po.IsDeleted && po.Status != PrepOrderStatus.Cancelled
                                  && (pl.LotId == lot.Id || (lot.GoodsReceiptLineId != null && pl.GoodsReceiptLineId == lot.GoodsReceiptLineId))
                              select po.PrepOrderNumber).FirstOrDefaultAsync();
            if (used != null)
            {
                string m = string.Format(ConstantHelper.Message.PrepLotInUse, lotNo, used);
                return (m, m);
            }
            decimal onHand = await db.InventoryBalance.AsNoTracking()
                .Where(b => !b.IsDeleted && b.WarehouseId == order.WarehouseId && b.MaterialLotId == lot.Id).SumAsync(b => (decimal?)b.OnHandQuantity) ?? 0m;
            if (onHand <= 0)
            {
                string m = string.Format(ConstantHelper.Message.PrepLotNoStock, lotNo);
                return (m, m);
            }
            decimal qty = inputQuantity > 0 ? inputQuantity : onHand;
            if (qty > onHand)
            {
                string m = string.Format(ConstantHelper.Message.PrepLotQuantityInvalid, lotNo, Fmt(onHand, 3));
                return (m, m);
            }
            decimal amount = Math.Round(qty * (lot.UnitCost ?? 0m), 2);
            var added = new PrepOrderLine
            {
                Id = Guid.NewGuid(), PrepOrderId = order.Id, GoodsReceiptLineId = lot.GoodsReceiptLineId, LotId = lot.Id, SupplierId = lot.SupplierId,
                InputQuantity = qty, UnitCost = lot.UnitCost, InputAmount = amount, Note = note + lotNo,
            };
            _unitOfWork.PrepOrderLineRepository.Add(added);
            lines.Add(added);
            order.InputQuantity = (order.InputQuantity ?? 0m) + qty;
            order.InputAmount = (order.InputAmount ?? 0m) + amount;
            ResetOutput(order, lines);
            return (string.Empty, string.Format(ConstantHelper.Message.PrepLineAdded, lotNo, Fmt(qty, 3), order.PrepOrderNumber));
        }

        public Task<IResult<PrepOrderModel>> RemoveLine(PrepOrderRemoveLineRequest request)
            => RunAsync(request.Id, "RemoveLine", async (order, lines) =>
            {
                var line = lines.FirstOrDefault(l => l.Id == request.LineId);
                if (line == null)
                {
                    return (ConstantHelper.Message.RecordNotFoundMessage, ConstantHelper.Message.RecordNotFoundMessage);
                }
                line.IsDeleted = true;
                _unitOfWork.PrepOrderLineRepository.Update(line);
                lines.Remove(line);
                order.InputQuantity = lines.Sum(l => l.InputQuantity);
                order.InputAmount = lines.Sum(l => l.InputAmount ?? 0m);
                ResetOutput(order, lines);
                await Task.CompletedTask;
                return (string.Empty, string.Format(ConstantHelper.Message.PrepLineRemoved, order.PrepOrderNumber));
            });

        // ------------------------------------------------------------------ quy tắc
        /// <summary>
        /// Áp số cân sau: không đối chứng → chia tổng theo tỷ lệ khối lượng từng dòng (R4; dòng cuối nhận phần làm tròn còn lại); đối chứng → số riêng từng dòng, tổng = cộng dòng.
        /// Hao hụt % = (trước − sau) / trước × 100, theo phiếu và theo dòng. Trả chuỗi lỗi (rỗng = hợp lệ).
        /// </summary>
        public static string ApplyOutput(PrepOrder order, List<PrepOrderLine> lines, PrepOrderOutputRequest request)
        {
            decimal input = lines.Sum(l => l.InputQuantity);
            if (lines.Count == 0 || input <= 0)
            {
                return string.Format(ConstantHelper.Message.PrepNoInput, order.PrepOrderNumber);
            }
            order.IsControl = request.IsControl;
            order.ControlNote = string.IsNullOrWhiteSpace(request.ControlNote) ? order.ControlNote : Trim(request.ControlNote.Trim(), 500);
            if (request.IsControl)
            {
                foreach (var l in lines)
                {
                    var given = request.ListLine.FirstOrDefault(x => x.Id == l.Id)?.OutputQuantity;
                    if (given == null)
                    {
                        return ConstantHelper.Message.PrepControlLineMissing;
                    }
                    if (given <= 0 || given > l.InputQuantity)
                    {
                        return string.Format(ConstantHelper.Message.PrepControlLineInvalid, l.Note ?? l.Id.ToString(), Fmt(l.InputQuantity, 3));
                    }
                }
                foreach (var l in lines)
                {
                    l.OutputQuantity = Math.Round(request.ListLine.First(x => x.Id == l.Id).OutputQuantity!.Value, QtyDecimals);
                    l.WastePercent = WastePct(l.InputQuantity, l.OutputQuantity.Value);
                }
                order.OutputQuantity = lines.Sum(l => l.OutputQuantity!.Value);
            }
            else
            {
                decimal output = Math.Round(request.OutputQuantity ?? 0m, QtyDecimals);
                if (output <= 0 || output > input)
                {
                    return string.Format(ConstantHelper.Message.PrepOutputInvalid, Fmt(input, 3));
                }
                decimal given = 0m;
                var ordered = lines.OrderBy(l => l.CreatedDate).ThenBy(l => l.Id).ToList();
                for (int i = 0; i < ordered.Count; i++)
                {
                    var l = ordered[i];
                    decimal share = i == ordered.Count - 1 ? output - given : Math.Round(output * l.InputQuantity / input, QtyDecimals);
                    given += share;
                    l.OutputQuantity = share;
                    l.WastePercent = WastePct(l.InputQuantity, share);
                }
                order.OutputQuantity = output;
            }
            order.InputQuantity = input;
            order.WastePercent = WastePct(input, order.OutputQuantity!.Value);
            return string.Empty;
        }

        public static decimal WastePct(decimal input, decimal output) => input <= 0 ? 0m : Math.Round((input - output) / input * 100m, 6);

        internal static void ResetOutput(PrepOrder order, List<PrepOrderLine> lines)
        {
            order.OutputQuantity = null;
            order.WastePercent = null;
            foreach (var l in lines)
            {
                l.OutputQuantity = null;
                l.WastePercent = null;
            }
        }

        private static string Fmt(decimal? v, int decimals) => v == null ? string.Empty : Math.Round(v.Value, decimals).ToString("#,##0." + new string('#', decimals), System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));

        private static string Trim(string s, int max) => s.Length > max ? s[..max] : s;

        /// <summary>Khung giao dịch chung: chỉ phiếu Nháp, chỉ khi bật sơ chế; thao tác trả (lỗi, thông báo) – lỗi rỗng = commit + trả chi tiết phiếu.</summary>
        private async Task<IResult<PrepOrderModel>> RunAsync(Guid id, string action, Func<PrepOrder, List<PrepOrderLine>, Task<(string Error, string Message)>> work)
        {
            if (!_rules.Prep.Enabled)
            {
                return Result<PrepOrderModel>.Fail(ConstantHelper.Message.PrepModeOff);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                await DbLocks.DocumentAsync(db, "PrepOrder", id); // PREP-2.1: thao tác trên cùng phiếu chạy lần lượt
                var order = await db.PrepOrder.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);
                if (order == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<PrepOrderModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                if (order.Status != PrepOrderStatus.Draft)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<PrepOrderModel>.Fail(string.Format(ConstantHelper.Message.PrepNotDraft, order.PrepOrderNumber, PrepOrderStatus.Label(order.Status, order.Mode)));
                }
                var lines = await db.PrepOrderLine.Where(l => l.PrepOrderId == order.Id && !l.IsDeleted).OrderBy(l => l.CreatedDate).ToListAsync();
                var (error, message) = await work(order, lines);
                if (!string.IsNullOrEmpty(error))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<PrepOrderModel>.Fail(error);
                }
                _unitOfWork.PrepOrderRepository.Update(order);
                await _unitOfWork.PrepOrderRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                var model = (await BuildAsync([order], order.PrepDate.Date)).Single();
                return Result<PrepOrderModel>.Success(model, message);
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                return Result<PrepOrderModel>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ", action, ": ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>Dựng model phiếu + dòng + tên + TB hao hụt 30 ngày (phiếu đã nhập kho trước ngày <paramref name="day"/>, bình quân theo khối lượng).</summary>
        private async Task<List<PrepOrderModel>> BuildAsync(List<PrepOrder> orders, DateTime day)
        {
            var db = _unitOfWork.DbContext;
            if (orders.Count == 0)
            {
                return [];
            }
            var ids = orders.Select(o => o.Id).ToList();
            var lines = await db.PrepOrderLine.AsNoTracking().Where(l => ids.Contains(l.PrepOrderId) && !l.IsDeleted).OrderBy(l => l.CreatedDate).ToListAsync();
            var ingIds = orders.Select(o => o.IngredientId).Concat(orders.Where(o => o.PreppedIngredientId != null).Select(o => o.PreppedIngredientId!.Value)).Distinct().ToList();
            var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
            var unitIds = ings.Values.Where(i => i.BaseUnitId != null).Select(i => i.BaseUnitId!.Value).Distinct().ToList();
            var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
            var whIds = orders.Where(o => o.WarehouseId != null).Select(o => o.WarehouseId!.Value).Distinct().ToList();
            var whs = await db.Warehouse.AsNoTracking().Where(w => whIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.Name);
            var supIds = lines.Where(l => l.SupplierId != null).Select(l => l.SupplierId!.Value).Distinct().ToList();
            var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
            var lotIds = lines.Where(l => l.LotId != null).Select(l => l.LotId!.Value).Concat(orders.Where(o => o.OutputLotId != null).Select(o => o.OutputLotId!.Value)).Distinct().ToList();
            var lots = await db.MaterialLot.AsNoTracking().Where(m => lotIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.LotNumber ?? m.LotNo);
            var grlIds = lines.Where(l => l.GoodsReceiptLineId != null).Select(l => l.GoodsReceiptLineId!.Value).Distinct().ToList();
            var grNos = await (from gl in db.GoodsReceiptLine.AsNoTracking()
                               join gr in db.GoodsReceipt.AsNoTracking() on gl.GoodsReceiptId equals gr.Id
                               where grlIds.Contains(gl.Id)
                               select new { gl.Id, No = gr.ReceiptNumber ?? gr.ReceiptNo }).ToDictionaryAsync(x => x.Id, x => x.No);
            var names = await CommonAccess.UserNamesAsync(db, orders.Select(o => o.CreatedBy).Concat(orders.Select(o => o.PostedBy)));
            // TB hao hụt N ngày theo nguyên liệu (bình quân theo khối lượng).
            var rawIds = orders.Select(o => o.IngredientId).Distinct().ToList();
            DateTime from = day.AddDays(-Math.Max(_rules.Waste.AvgDays, 1));
            var history = await db.PrepOrder.AsNoTracking()
                .Where(p => !p.IsDeleted && p.Status == PrepOrderStatus.Posted && rawIds.Contains(p.IngredientId) && p.PrepDate >= from && p.PrepDate < day
                    && p.InputQuantity > 0 && p.OutputQuantity != null)
                .GroupBy(p => p.IngredientId)
                .Select(g => new { Id = g.Key, In = g.Sum(p => p.InputQuantity!.Value), Out = g.Sum(p => p.OutputQuantity!.Value), N = g.Count() })
                .ToDictionaryAsync(x => x.Id);
            return [.. orders.Select(o =>
            {
                ings.TryGetValue(o.IngredientId, out var ing);
                var h = history.GetValueOrDefault(o.IngredientId);
                decimal input = o.InputQuantity ?? 0m, amount = o.InputAmount ?? 0m;
                decimal? avg = h == null || h.In <= 0 ? null : Math.Round((h.In - h.Out) / h.In * 100m, 2);
                var m = new PrepOrderModel
                {
                    Id = o.Id, PrepOrderNumber = o.PrepOrderNumber, PrepDate = o.PrepDate, CreatedDate = o.CreatedDate, CreatedByName = o.CreatedBy is { } cb ? names.GetValueOrDefault(cb) : null,
                    WarehouseId = o.WarehouseId, WarehouseName = o.WarehouseId is { } w ? whs.GetValueOrDefault(w) : null,
                    IngredientId = o.IngredientId, IngredientCode = ing?.Code, IngredientName = ing?.Name,
                    PreppedIngredientId = o.PreppedIngredientId, PreppedIngredientName = o.PreppedIngredientId is { } pi && ings.TryGetValue(pi, out var p) ? p.Name : null,
                    UnitName = ing?.BaseUnitId is { } u ? units.GetValueOrDefault(u) : null,
                    Mode = o.Mode, ModeName = PrepOrderStatus.ModeLabel(o.Mode), Status = o.Status, StatusName = PrepOrderStatus.Label(o.Status, o.Mode),
                    InputQuantity = input, OutputQuantity = o.OutputQuantity, WasteQuantity = o.OutputQuantity is { } oq ? input - oq : null, WastePercent = o.WastePercent,
                    InputAmount = amount, OutputUnitCost = o.OutputQuantity is > 0m ? Math.Round(amount / o.OutputQuantity.Value, 2) : null,
                    AverageWastePercent30 = avg, AverageSampleCount30 = h?.N ?? 0,
                    WasteAlert = avg != null && o.WastePercent != null && Math.Abs(o.WastePercent.Value - avg.Value) > _rules.Waste.AlertDeltaPct,
                    IsControl = o.IsControl, ControlNote = o.ControlNote, OutputLotId = o.OutputLotId, OutputLotNumber = o.OutputLotId is { } ol ? lots.GetValueOrDefault(ol) : null,
                    PostedAt = o.PostedAt, PostedByName = o.PostedBy is { } pb ? names.GetValueOrDefault(pb) : null, Note = o.Note,
                    ControlRequired = ControlRequiredFor(o, lines.Where(l => l.PrepOrderId == o.Id)),
                    CanPost = _rules.Prep.Enabled && o.Status == PrepOrderStatus.Draft, CanCancel = _rules.Prep.Enabled && o.Status == PrepOrderStatus.Draft,
                };
                m.ListLine = [.. lines.Where(l => l.PrepOrderId == o.Id).Select(l => new PrepOrderLineModel
                {
                    Id = l.Id, GoodsReceiptLineId = l.GoodsReceiptLineId, GoodsReceiptNumber = l.GoodsReceiptLineId is { } g ? grNos.GetValueOrDefault(g) : null,
                    LotId = l.LotId, LotNumber = l.LotId is { } lid ? lots.GetValueOrDefault(lid) : null, SupplierId = l.SupplierId, SupplierName = l.SupplierId is { } sid ? sups.GetValueOrDefault(sid) : null,
                    InputQuantity = l.InputQuantity, UnitCost = l.UnitCost, InputAmount = l.InputAmount, OutputQuantity = l.OutputQuantity,
                    WasteQuantity = l.OutputQuantity is { } lo ? l.InputQuantity - lo : null, WastePercent = l.WastePercent,
                    RealUnitCost = l.OutputQuantity is > 0m && l.InputAmount != null ? Math.Round(l.InputAmount.Value / l.OutputQuantity.Value, 2) : null,
                })];
                return m;
            })];
        }
    }
}
