#nullable enable
using System.Globalization;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// XNK-1.5 / XNK-1.6 (làn C – D-218 b, i, l, m): sau khi hàng vào tồn → cập nhật phiếu xuất ca (hợp đồng §2.1 XNK-1.0); hàng tươi khai sai danh mục → giữ lô +
    /// việc cho người quản danh mục; sửa số nhận bằng bút toán điều chỉnh; người làm từng bước (tên, vai trò, giờ) cho chi tiết / in phiếu (làn D).
    /// </summary>
    public partial class GoodsReceiptService
    {
        /// <summary>Số phiếu xuất ca được tự cập nhật trong lượt gọi này (CreateMany gom lại trả FE).</summary>
        private readonly List<string> _xnkShiftIssues = [];
        /// <summary>Mặt hàng khai sai danh mục trong lượt gọi này (CreateMany gom lại trả FE).</summary>
        private readonly List<string> _xnkCatalogNotes = [];

        public const string AdjustAction = "ReceiveAdjust";

        // ------------------------------------------------------------------ hàng vào tồn → phiếu xuất ca (D-218 c)

        /// <summary>
        /// Gọi <see cref="IShiftIssueSyncService.OnStockArrivedAsync"/> <b>sau khi</b> giao dịch đã commit; lỗi không làm hỏng việc nhận – chỉ thêm cảnh báo.
        /// Dùng chung cho nhận hàng khô, sửa số nhận tăng, gỡ giữ lô khai sai (PrepOrderService gọi bản tĩnh <see cref="ShiftStockArrival"/>).
        /// </summary>
        private async Task NotifyStockArrivedAsync(IReadOnlyCollection<Guid> ingredientIds, string source, Guid? sourceId, string? sourceNumber, List<string> warnings)
        {
            var sync = _services.GetService<IShiftIssueSyncService>();
            var r = await ShiftStockArrival.NotifyAsync(sync, ingredientIds, source, sourceId, sourceNumber, warnings);
            _xnkShiftIssues.AddRange(r);
        }

        /// <summary>
        /// Sau <see cref="Post"/> (đã commit): (1) lô khai sai đã giữ → việc cho người quản danh mục + cảnh báo; (2) dòng hàng khô đã nhập (số đạt &gt; 0, không phải hàng
        /// cần sơ chế ở chế độ FULL, không bị giữ) → cập nhật phiếu xuất ca.
        /// </summary>
        private async Task XnkAfterPostAsync(GoodsReceipt receipt, string number, IReadOnlyCollection<GoodsReceiptLine> lines, IReadOnlyDictionary<Guid, Ingredient> ingredients,
            IReadOnlyDictionary<Guid, ReceivingCatalogRules.Problem> held, List<string> warnings)
        {
            var db = _unitOfWork.DbContext;
            if (held.Count > 0)
            {
                foreach (var p in held.Values)
                {
                    string w = string.Format(ConstantHelper.Message.XnkCatalogHeldWarning, ingredients.GetValueOrDefault(p.IngredientId)?.Name, p.Text);
                    warnings.Add(w);
                    _xnkCatalogNotes.Add(w);
                }
                await SyncCatalogTasksAsync([.. held.Keys]);
            }
            var ids = lines.Where(l => l.AcceptedQuantity > 0 && IncomingQcResult.Normalize(l.QualityStatus) != IncomingQcResult.KhongDat && !held.ContainsKey(l.IngredientId))
                .Select(l => l.IngredientId).Distinct().ToList();
            if (_rules.Prep.IsFull && ids.Count > 0)
            {
                var intake = await InventoryLotRules.IntakeIngredientIdsAsync(db, ids);
                ids = [.. ids.Where(id => !intake.Contains(id))];
            }
            if (ids.Count > 0)
            {
                await NotifyStockArrivedAsync(ids, StockArrivalSource.GoodsReceipt, receipt.Id, number, warnings);
            }
        }

        // ------------------------------------------------------------------ hàng tươi khai sai danh mục (D-218 b)

        /// <summary>Nhóm người quản danh mục nguyên liệu = nhóm có quyền Sửa màn Danh mục nguyên liệu (ưu tiên nhóm có cả Thêm + Xóa) – đọc ma trận quyền, không gõ tên nhóm.</summary>
        private static async Task<string?> CatalogOwnerGroupAsync(DatabaseContext db)
        {
            string link = "#/" + ReceivingCatalogRules.IngredientScreen;
            var rows = await (from r in db.UserRole.AsNoTracking()
                              join m in db.ObjectMenu.AsNoTracking() on r.ObjectMenuId equals m.Id
                              join g in db.UserGroup.AsNoTracking() on r.UserGroupId equals g.Id
                              where !r.IsDeleted && !m.IsDeleted && !g.IsDeleted && m.MetaLink == link && r.AllowEdit == true && g.Code != null
                              select new { g.Code, Own = (r.AllowAdd == true ? 1 : 0) + (r.AllowDelete == true ? 1 : 0) }).ToListAsync();
            return rows.OrderByDescending(r => r.Own).ThenBy(r => r.Code, StringComparer.Ordinal).Select(r => r.Code).FirstOrDefault();
        }

        /// <summary>
        /// Việc (WorkTask) cho người quản danh mục – một việc mỗi mặt hàng khai sai (khóa <see cref="ReceivingCatalogRules.TaskKeyPrefix"/>); việc đang mở của mặt hàng đã khai
        /// đúng → tự đóng. Lỗi không làm hỏng việc nhận.
        /// </summary>
        private async Task SyncCatalogTasksAsync(IReadOnlyCollection<Guid> newIds)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                string prefix = ReceivingCatalogRules.TaskKeyPrefix;
                var openKeys = await db.WorkTask.AsNoTracking().Where(t => !t.IsDeleted && t.SourceType == WorkTaskCode.Agent && t.SourceKey != null && t.SourceKey.StartsWith(prefix)
                    && (t.Status == WorkTaskCode.New || t.Status == WorkTaskCode.Doing)).Select(t => t.SourceKey!).ToListAsync();
                var ids = newIds.Concat(openKeys.Select(k => Guid.TryParseExact(k[prefix.Length..], "N", out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty)).Distinct().ToList();
                var problems = await ReceivingCatalogRules.CheckAsync(db, ids);
                var ings = await db.Ingredient.AsNoTracking().Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => new { i.Name, i.Code });
                string? owner = await CatalogOwnerGroupAsync(db);
                var seeds = problems.Values.Select(p => new WorkTaskAgentSeed(prefix + p.IngredientId.ToString("N"),
                    string.Format(ConstantHelper.Message.XnkCatalogTaskTitle, ings.GetValueOrDefault(p.IngredientId)?.Name, ings.GetValueOrDefault(p.IngredientId)?.Code),
                    p.Text, ConstantHelper.Message.XnkCatalogTaskTodo, WorkTaskCode.Warn, "#/" + ReceivingCatalogRules.IngredientScreen, ConstantHelper.Message.XnkCatalogTaskClose,
                    owner, null, "XNK-1")).ToList();
                await _services.GetRequiredService<IWorkTaskService>().SyncAgentAsync(seeds, key => key.StartsWith(prefix, StringComparison.Ordinal));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SyncCatalogTasks: ", ex.ToString()));
            }
        }

        /// <summary>Danh sách mặt hàng khai sai danh mục sơ chế (cả danh mục) + số lô đang giữ – màn Danh mục nguyên liệu / người quản danh mục.</summary>
        public async Task<IResults<CatalogPrepProblemModel>> GetCatalogProblems()
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var problems = await ReceivingCatalogRules.CheckAsync(db, null);
                var ids = problems.Keys.ToList();
                var ings = await db.Ingredient.AsNoTracking().Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
                var held = (await db.MaterialLot.AsNoTracking().Where(l => !l.IsDeleted && ids.Contains(l.IngredientId) && l.Status == MaterialLotStatus.OnHold && l.Note != null && l.Note.Contains(ReceivingCatalogRules.HoldTag))
                    .Select(l => l.IngredientId).ToListAsync()).GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
                var list = problems.Values.Select(p => new CatalogPrepProblemModel
                {
                    IngredientId = p.IngredientId, IngredientCode = ings.GetValueOrDefault(p.IngredientId)?.Code, IngredientName = ings.GetValueOrDefault(p.IngredientId)?.Name,
                    CategoryName = p.CategoryName, StorageType = ings.GetValueOrDefault(p.IngredientId)?.StorageType, Problem = p.Code, ProblemText = p.Text,
                    HeldLotCount = held.GetValueOrDefault(p.IngredientId),
                }).OrderByDescending(x => x.HeldLotCount).ThenBy(x => x.IngredientName).ToList();
                return new Results<CatalogPrepProblemModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = list.Count };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCatalogProblems: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// Kho gỡ giữ lô khai sai sau khi danh mục đã khai lại (D-218 b): mặt hàng nay Cần sơ chế (có mã đã sơ chế, FULL) → lô hết tạm giữ + giao sơ chế;
        /// nay Không cần sơ chế → lô vào tồn dùng được + cập nhật phiếu xuất ca. Danh mục vẫn sai → báo, không gỡ.
        /// </summary>
        public async Task<IResult<int>> ReleaseCatalogHold(GoodsReceiptCatalogReleaseRequest request)
        {
            var db = _unitOfWork.DbContext;
            var asked = (request.ListMaterialLotId ?? []).Distinct().ToList();
            var errors = new List<string>();
            var toPrep = new List<Guid>();
            var toStock = new List<(Guid Ingredient, Guid? ReceiptId, string? Number)>();
            using (var tran = await _unitOfWork.OpenTransaction())
            {
                try
                {
                    var lots = await db.MaterialLot.Where(l => !l.IsDeleted && l.Status == MaterialLotStatus.OnHold && l.Note != null && l.Note.Contains(ReceivingCatalogRules.HoldTag)
                        && (asked.Count == 0 || asked.Contains(l.Id))).ToListAsync();
                    if (lots.Count == 0)
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<int>.Fail(ConstantHelper.Message.XnkCatalogReleaseNothing);
                    }
                    var ingIds = lots.Select(l => l.IngredientId).Distinct().ToList();
                    var problems = await ReceivingCatalogRules.CheckAsync(db, ingIds);
                    var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
                    var intake = await InventoryLotRules.IntakeIngredientIdsAsync(db, ingIds);
                    var glIds = lots.Where(l => l.GoodsReceiptLineId != null).Select(l => l.GoodsReceiptLineId!.Value).ToList();
                    var gls = await db.GoodsReceiptLine.AsNoTracking().Where(g => glIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id, g => g.GoodsReceiptId);
                    var grIds = gls.Values.Distinct().ToList();
                    var grNo = await db.GoodsReceipt.AsNoTracking().Where(r => grIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.ReceiptNumber ?? r.ReceiptNo);
                    DateTime now = _clock.Now;
                    foreach (var lot in lots)
                    {
                        if (problems.TryGetValue(lot.IngredientId, out var p))
                        {
                            errors.Add(string.Format(ConstantHelper.Message.XnkCatalogStillWrong, ings.GetValueOrDefault(lot.IngredientId)?.Name, p.Text));
                            continue;
                        }
                        lot.Status = MaterialLotStatus.Available;
                        lot.Note = PurchasingRules.AppendNote(lot.Note?.Replace(ReceivingCatalogRules.HoldTag, string.Empty).Trim(), $"Đã gỡ giữ chờ danh mục {now:dd/MM HH:mm}");
                        Guid? grId = lot.GoodsReceiptLineId is { } gl && gls.TryGetValue(gl, out var r) ? r : null;
                        if (_rules.Prep.IsFull && intake.Contains(lot.IngredientId) && lot.GoodsReceiptLineId != null)
                        {
                            toPrep.Add(lot.GoodsReceiptLineId.Value);
                        }
                        else
                        {
                            toStock.Add((lot.IngredientId, grId, grId is { } g ? grNo.GetValueOrDefault(g) : null));
                        }
                    }
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                    _unitOfWork.CommitTransaction();
                }
                catch (Exception ex)
                {
                    Log.Error(string.Concat("[", GetType().Name, "]", " ReleaseCatalogHold: ", ex.ToString()));
                    _unitOfWork.RollbackTransaction();
                    throw;
                }
            }
            var warnings = new List<string>(errors);
            if (toPrep.Count > 0)
            {
                var give = await _services.GetRequiredService<IPrepOrderService>().GiveLines(new PrepGiveLinesRequest { ListGoodsReceiptLineId = toPrep });
                if (give.ResponseCode != 200)
                {
                    warnings.Add(give.ResponseMessage ?? string.Empty);
                }
            }
            foreach (var g in toStock.GroupBy(x => (x.ReceiptId, x.Number)))
            {
                await NotifyStockArrivedAsync([.. g.Select(x => x.Ingredient).Distinct()], StockArrivalSource.GoodsReceipt, g.Key.ReceiptId, g.Key.Number, warnings);
            }
            if (toPrep.Count + toStock.Count == 0)
            {
                return Result<int>.Fail(string.Join("; ", errors));
            }
            await SyncCatalogTasksAsync([]);
            string msg = string.Format(ConstantHelper.Message.XnkCatalogReleased, toPrep.Count, toStock.Count) + (warnings.Count > 0 ? " · " + string.Join("; ", warnings) : string.Empty);
            return Result<int>.Success(toPrep.Count + toStock.Count, msg);
        }

        // ------------------------------------------------------------------ XNK-1.6 sửa số nhận (D-218 m)

        /// <summary>
        /// Sửa số nhận một dòng phiếu nhận đã ghi sổ – NV kho / quản lý kho (quyền Sửa scm-gr), bắt buộc lý do, giữ lịch sử số cũ → mới (AuditChange "ReceiveAdjust" +
        /// nhật ký tự động của dòng). Sổ kho: <b>bút toán điều chỉnh</b> (ADJUSTMENT, tham chiếu phiếu nhận, không xóa bút toán cũ) trên đúng lô, theo đơn vị kho.
        /// <list type="bullet">
        /// <item>Hàng sơ chế: sửa được tới khi bếp ghi số cân sau sơ chế (phiếu sơ chế Nháp chưa cân) – dòng phiếu sơ chế tính lại số giao + tiền (giá vốn lô sau sơ chế đúng).</item>
        /// <item>Hàng khô: sửa được tới khi lô đã xuất / chuyển (có bút toán khác trên lô) – sau đó dùng kiểm kê.</item>
        /// <item>Kỳ kế toán đã khóa / chứng từ nhập mua đã chuyển kế toán (MISA) → chặn, nói rõ lý do.</item>
        /// <item>Đơn mua tính lại trạng thái nhận; số tăng → cập nhật phiếu xuất ca (hàng khô).</item>
        /// </list>
        /// </summary>
        public async Task<IResult<GoodsReceiptAdjustResultModel>> AdjustReceived(GoodsReceiptAdjustRequest request)
        {
            string? reason = request.Reason?.Trim();
            if (string.IsNullOrEmpty(reason) || reason.Length < 3)
            {
                return Result<GoodsReceiptAdjustResultModel>.Fail(ConstantHelper.Message.XnkAdjustReasonRequired);
            }
            if (request.NewQuantity < 0)
            {
                return Result<GoodsReceiptAdjustResultModel>.Fail(ConstantHelper.Message.XnkAdjustNegative);
            }
            var db = _unitOfWork.DbContext;
            var model = new GoodsReceiptAdjustResultModel { GoodsReceiptLineId = request.GoodsReceiptLineId };
            Guid receiptId;
            Guid ingredientId;
            bool dryIncrease = false;
            string number;
            using (var tran = await _unitOfWork.OpenTransaction())
            {
                try
                {
                    var line = await db.GoodsReceiptLine.FirstOrDefaultAsync(l => l.Id == request.GoodsReceiptLineId && !l.IsDeleted);
                    if (line == null)
                    {
                        return Fail(ConstantHelper.Message.RecordNotFoundMessage);
                    }
                    await DbLocks.DocumentAsync(db, "GoodsReceipt", line.GoodsReceiptId); // cùng khóa với ghi sổ / hủy / hoàn tác
                    var receipt = await db.GoodsReceipt.FirstAsync(r => r.Id == line.GoodsReceiptId);
                    receiptId = receipt.Id;
                    ingredientId = line.IngredientId;
                    number = receipt.ReceiptNumber ?? receipt.ReceiptNo ?? receipt.Id.ToString("N")[..8];
                    model.ReceiptNumber = number;
                    var ing = await db.Ingredient.AsNoTracking().FirstOrDefaultAsync(i => i.Id == line.IngredientId);
                    model.IngredientName = ing?.Name;
                    model.UnitName = await db.UnitMeasure.AsNoTracking().Where(u => u.Id == ReceivingUnits.UnitOf(line)).Select(u => u.Name ?? u.Code).FirstOrDefaultAsync();
                    if (receipt.Status != GoodsReceiptStatus.Posted)
                    {
                        return Fail(ConstantHelper.Message.XnkAdjustNotPosted);
                    }
                    if (IncomingQcResult.Normalize(line.QualityStatus) == IncomingQcResult.KhongDat || line.LotId == null)
                    {
                        return Fail(ConstantHelper.Message.XnkAdjustRejectedLine);
                    }
                    if (await AccountingPeriodRules.LockedMessageAsync(db, receipt.ReceiptDate, "sửa số nhận") is { } periodLocked)
                    {
                        return Fail(periodLocked);
                    }
                    if (await ReceiptAccountingLock.LockedAtAsync(db, receipt.Id) is { } lockedAt)
                    {
                        return Fail(string.Format(ConstantHelper.Message.XnkAdjustSupplierLocked, lockedAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)));
                    }
                    decimal oldQty = line.ReceivedQuantity, delta = request.NewQuantity - oldQty;
                    model.OldQuantity = oldQty;
                    model.NewQuantity = request.NewQuantity;
                    model.Delta = delta;
                    if (Math.Abs(delta) < 0.0005m)
                    {
                        return Fail(ConstantHelper.Message.XnkAdjustSame);
                    }
                    if (line.AcceptedQuantity + delta < 0)
                    {
                        return Fail(ConstantHelper.Message.XnkAdjustNegative);
                    }
                    var lot = await db.MaterialLot.FirstAsync(m => m.Id == line.LotId);
                    model.LotNumber = lot.LotNumber ?? lot.LotNo;
                    var ings = ing == null ? new Dictionary<Guid, Ingredient>() : new Dictionary<Guid, Ingredient> { [ing.Id] = ing };
                    var factors = await ReceivingUnits.LineFactorsAsync(db, _services.GetRequiredService<IUomConversionService>(), [line], ings, receipt.ReceiptDate);
                    var (factor, stockUnit, _) = factors[line.Id];
                    decimal stockDelta = Math.Round(delta * factor, 6);
                    decimal? stockCost = line.UnitCost is { } uc ? Math.Round(uc / factor, 6) : null;

                    // Hàng sơ chế: chỉ tới khi bếp ghi số cân sau sơ chế.
                    var prep = await (from pl in db.PrepOrderLine
                                      join po in db.PrepOrder on pl.PrepOrderId equals po.Id
                                      where !pl.IsDeleted && !po.IsDeleted && po.Status != PrepOrderStatus.Cancelled && pl.GoodsReceiptLineId == line.Id
                                      select new { Line = pl, Order = po }).ToListAsync();
                    var weighed = prep.FirstOrDefault(p => p.Order.Status != PrepOrderStatus.Draft || p.Order.OutputQuantity != null || p.Line.OutputQuantity != null);
                    if (weighed != null)
                    {
                        return Fail(string.Format(ConstantHelper.Message.XnkAdjustPrepWeighed, weighed.Order.PrepOrderNumber));
                    }
                    // Hàng khô (và hàng sơ chế chưa giao): lô chưa có bút toán khác (xuất / chuyển / hủy) – sau đó dùng kiểm kê.
                    var own = await UndoRules.OpenRowsAsync(db, ReceivingCode.GoodsReceiptReference, receipt.Id);
                    var lotRows = own.Where(t => (t.MaterialLotId ?? t.LotId) == lot.Id).ToList();
                    if (prep.Count == 0 && await UndoRules.HasLaterMovementAsync(db, lotRows))
                    {
                        return Fail(string.Format(ConstantHelper.Message.XnkAdjustLotMoved, model.LotNumber));
                    }
                    var balances = await db.InventoryBalance.AsNoTracking().Where(b => !b.IsDeleted && b.MaterialLotId == lot.Id && b.WarehouseId == receipt.WarehouseId)
                        .OrderByDescending(b => b.OnHandQuantity).ToListAsync();
                    if (stockDelta < 0 && balances.Sum(b => b.OnHandQuantity) + 0.0005m < -stockDelta)
                    {
                        string unitName = await db.UnitMeasure.AsNoTracking().Where(u => u.Id == stockUnit).Select(u => u.Name ?? u.Code).FirstOrDefaultAsync() ?? string.Empty;
                        return Fail(string.Format(ConstantHelper.Message.XnkAdjustBelowStock, PurchasingRules.Qty(balances.Sum(b => b.OnHandQuantity)), unitName));
                    }
                    DateTime now = _clock.Now;
                    string note = string.Format(ConstantHelper.Message.XnkAdjustLedgerNote, number, PurchasingRules.Qty(oldQty), PurchasingRules.Qty(request.NewQuantity), reason);
                    if (stockDelta > 0)
                    {
                        Guid? place = balances.FirstOrDefault()?.StorageLocationId ?? lotRows.OrderBy(t => t.CreatedDate).FirstOrDefault()?.StorageLocationId;
                        await _ledger.PostAsync(new InventoryPostRequest
                        {
                            TransactionType = InventoryLedgerService.AdjustmentType, TransactionNumber = number + "-DC", WarehouseId = receipt.WarehouseId, StorageLocationId = place,
                            IngredientId = line.IngredientId, MaterialLotId = lot.Id, UnitId = stockUnit, QuantityIn = stockDelta, UnitCost = stockCost,
                            ReferenceType = ReceivingCode.GoodsReceiptReference, ReferenceId = receipt.Id, TransactionDate = now, Reason = reason, Note = note,
                        });
                    }
                    else
                    {
                        decimal left = -stockDelta;
                        foreach (var b in balances.Where(b => b.OnHandQuantity > 0))
                        {
                            if (left <= 0) break;
                            decimal take = Math.Min(left, b.OnHandQuantity);
                            await _ledger.PostAsync(new InventoryPostRequest
                            {
                                TransactionType = InventoryLedgerService.AdjustmentType, TransactionNumber = number + "-DC", WarehouseId = receipt.WarehouseId, StorageLocationId = b.StorageLocationId,
                                IngredientId = line.IngredientId, MaterialLotId = lot.Id, UnitId = b.UnitId, QuantityOut = take, UnitCost = stockCost,
                                ReferenceType = ReceivingCode.GoodsReceiptReference, ReferenceId = receipt.Id, TransactionDate = now, Reason = reason, Note = note,
                                // KHO-FIX-1: hàng sơ chế chưa cân – số giao sơ chế giảm cùng lượng ngay dưới (cùng giao dịch).
                                AllowInPrep = prep.Count > 0,
                            });
                            left -= take;
                        }
                    }
                    // Dòng phiếu nhận (bảng tiến trình – cập nhật tại chỗ, AuditChange tự động giữ số cũ): số nhận + số đạt cùng đổi một lượng.
                    line.ReceivedQuantity = request.NewQuantity;
                    line.Quantity = request.NewQuantity;
                    line.AcceptedQuantity += delta;
                    if (stockUnit != ReceivingUnits.UnitOf(line))
                    {
                        // Giữ hệ số đơn vị kho của dòng (số kho đã nhập lúc nhận ÷ số nhận) cho lần đọc sau.
                        ReceivingUnits.Log(db, line.Id, Math.Round(request.NewQuantity * factor, 6), stockUnit, _currentActor.Actor?.UserId, now);
                    }
                    // Hàng sơ chế chưa cân: số giao sơ chế + tiền theo số mới (giá vốn lô sau sơ chế = tiền ÷ kg sau).
                    foreach (var g in prep.GroupBy(p => p.Order.Id))
                    {
                        var order = g.First().Order;
                        foreach (var p in g)
                        {
                            p.Line.InputQuantity = Math.Max(0m, p.Line.InputQuantity + stockDelta);
                            p.Line.InputAmount = Math.Round(p.Line.InputQuantity * (p.Line.UnitCost ?? 0m), 2);
                            if (p.Line.InputQuantity <= 0m)
                            {
                                p.Line.IsDeleted = true;
                            }
                        }
                        var left = await db.PrepOrderLine.Where(l => l.PrepOrderId == order.Id && !l.IsDeleted).ToListAsync();
                        left = [.. left.Where(l => !l.IsDeleted)];
                        order.InputQuantity = left.Sum(l => l.InputQuantity);
                        order.InputAmount = left.Sum(l => l.InputAmount ?? 0m);
                        if (left.Count == 0)
                        {
                            order.Status = PrepOrderStatus.Cancelled;
                            order.Note = PurchasingRules.AppendNote(order.Note, "Hủy: sửa số nhận về 0 – " + reason);
                        }
                    }
                    var actor = _currentActor.RequireActor().UserId;
                    db.AuditChange.Add(new AuditChange
                    {
                        Id = Guid.NewGuid(), IdChange = line.Id, EntityName = ReceivingEntry.Entity, Action = AdjustAction, CreatedDate = now, CreatedBy = actor, IsDeleted = false,
                        Changes = $"- Sửa số nhận: {PurchasingRules.Qty(oldQty)} → {PurchasingRules.Qty(request.NewQuantity)}\n- Lý do: {reason}\n- Old: {oldQty.ToString(CultureInfo.InvariantCulture)}\n- New: {request.NewQuantity.ToString(CultureInfo.InvariantCulture)}",
                    });
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                    // Đơn mua tính lại trạng thái nhận (Đã nhận đủ ↔ Nhận một phần; đơn tự đóng vì đóng phần thiếu được tính lại).
                    if (receipt.PurchaseOrderId is { } poId)
                    {
                        var po = await db.PurchaseOrder.FirstOrDefaultAsync(p => p.Id == poId);
                        if (po != null && (po.Status == PurchaseOrderStatus.Received || (po.Status == PurchaseOrderStatus.Closed && po.ShortClosed)))
                        {
                            po.Status = PurchaseOrderStatus.PartiallyReceived;
                            await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                        }
                        await _purchaseOrderService.RefreshReceiptStatusAsync(poId);
                        var status = await db.PurchaseOrder.AsNoTracking().Where(p => p.Id == poId).Select(p => p.Status).FirstOrDefaultAsync();
                        (model.PurchaseOrderStatus, model.PurchaseOrderStatusName) = (status, PurchaseOrderStatus.Label(status));
                    }
                    _unitOfWork.CommitTransaction();
                    dryIncrease = stockDelta > 0 && prep.Count == 0 && !ReceivingCatalogRules.IsHeld(lot)
                        && !(_rules.Prep.IsFull && (await InventoryLotRules.IntakeIngredientIdsAsync(db, [line.IngredientId])).Contains(line.IngredientId));
                    model.AdjustedBy = (await XnkActors.ResolveAsync(db, [(actor, now)])).Values.FirstOrDefault();
                }
                catch (BusinessRuleException ex)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<GoodsReceiptAdjustResultModel>.Fail(ex.Message);
                }
                catch (Exception ex)
                {
                    Log.Error(string.Concat("[", GetType().Name, "]", " AdjustReceived: ", ex.ToString()));
                    _unitOfWork.RollbackTransaction();
                    throw;
                }
            }
            if (dryIncrease)
            {
                await NotifyStockArrivedAsync([ingredientId], StockArrivalSource.Other, receiptId, number, model.ListWarning);
            }
            return Result<GoodsReceiptAdjustResultModel>.Success(model, string.Format(ConstantHelper.Message.XnkAdjusted, model.IngredientName,
                PurchasingRules.Qty(model.OldQuantity), PurchasingRules.Qty(model.NewQuantity), model.UnitName));

            Result<GoodsReceiptAdjustResultModel> Fail(string m)
            {
                _unitOfWork.RollbackTransaction();
                return Result<GoodsReceiptAdjustResultModel>.Fail(m);
            }
        }

        // ------------------------------------------------------------------ người làm từng bước (D-218 i)

        /// <summary>Người nhận từ NCC · người sửa số nhận · người cân sau sơ chế · người nhập kho cho từng dòng phiếu nhận (làn D dùng ở chi tiết / bản in; thiếu = null).</summary>
        public async Task<IResults<GoodsReceiptLineActorsModel>> GetLineActors(Guid id)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var receipt = await db.GoodsReceipt.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id && !r.IsDeleted);
                if (receipt == null)
                {
                    return new Results<GoodsReceiptLineActorsModel> { ResponseCode = 404, ResponseMessage = ConstantHelper.Message.RecordNotFoundMessage };
                }
                var list = await XnkActors.LineActorsAsync(db, [receipt.Id]);
                return new Results<GoodsReceiptLineActorsModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = list.Count };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetLineActors: ", ex.ToString()));
                throw;
            }
        }
    }

    /// <summary>XNK-1.5 (D-218 c): gọi hợp đồng "hàng vừa vào tồn" an toàn (sau commit, lỗi → cảnh báo) – dùng chung nhận hàng / nhập kho sau sơ chế / sửa số nhận.</summary>
    public static class ShiftStockArrival
    {
        /// <returns>Số phiếu xuất ca được cập nhật.</returns>
        public static async Task<List<string>> NotifyAsync(IShiftIssueSyncService? sync, IReadOnlyCollection<Guid> ingredientIds, string source, Guid? sourceId, string? sourceNumber, List<string> warnings)
        {
            if (sync == null || ingredientIds.Count == 0)
            {
                return [];
            }
            try
            {
                var r = await sync.OnStockArrivedAsync(ingredientIds, source, sourceId, sourceNumber);
                warnings.AddRange(r.ListWarning.Where(w => !string.IsNullOrWhiteSpace(w)));
                if (r.ListIssueNumber.Count > 0)
                {
                    warnings.Add(string.Format(ConstantHelper.Message.XnkShiftSynced, string.Join(", ", r.ListIssueNumber.Distinct())));
                }
                return [.. r.ListIssueNumber];
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[ShiftStockArrival] ", source, " ", sourceNumber, ": ", ex.ToString()));
                warnings.Add(string.Format(ConstantHelper.Message.XnkShiftSyncFailed, ex.Message));
                return [];
            }
        }
    }

    /// <summary>XNK-1.5 (D-218 i): người làm – tên, vai trò (nhóm người dùng), giờ; tự lấy theo tài khoản đã ghi, không gõ tay.</summary>
    public static class XnkActors
    {
        public static async Task<Dictionary<(Guid, DateTime), XnkActorModel>> ResolveAsync(DatabaseContext db, IEnumerable<(Guid? User, DateTime? At)> items)
        {
            var list = items.Where(x => x.User != null && x.At != null).Select(x => (x.User!.Value, x.At!.Value)).Distinct().ToList();
            var ids = list.Select(x => x.Item1).Distinct().ToList();
            var names = await CommonAccess.UserNamesAsync(db, ids.Select(i => (Guid?)i));
            var roles = (await (from c in db.UserClaim.AsNoTracking()
                                join g in db.UserGroup.AsNoTracking() on c.UserGroupId equals g.Id
                                where !c.IsDeleted && !g.IsDeleted && c.UserId != null && ids.Contains(c.UserId.Value)
                                select new { User = c.UserId!.Value, g.Name }).ToListAsync())
                .GroupBy(x => x.User).ToDictionary(g => g.Key, g => string.Join(", ", g.Select(x => x.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().OrderBy(n => n)));
            return list.ToDictionary(x => x, x => new XnkActorModel
            {
                UserId = x.Item1, FullName = names.GetValueOrDefault(x.Item1), RoleName = roles.GetValueOrDefault(x.Item1) is { Length: > 0 } r ? r : null, Date = x.Item2,
            });
        }

        public static XnkActorModel? Of(Dictionary<(Guid, DateTime), XnkActorModel> map, Guid? user, DateTime? at)
            => user is { } u && at is { } a && map.TryGetValue((u, a), out var m) ? m : null;

        /// <summary>Người làm từng bước của các dòng phiếu nhận.</summary>
        public static async Task<List<GoodsReceiptLineActorsModel>> LineActorsAsync(DatabaseContext db, IReadOnlyCollection<Guid> receiptIds)
        {
            var receipts = await db.GoodsReceipt.AsNoTracking().Where(r => receiptIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id);
            var lines = await db.GoodsReceiptLine.AsNoTracking().Where(l => receiptIds.Contains(l.GoodsReceiptId) && !l.IsDeleted).OrderBy(l => l.CreatedDate).ToListAsync();
            var lineIds = lines.Select(l => l.Id).ToList();
            var adjusts = await db.AuditChange.AsNoTracking().Where(a => !a.IsDeleted && a.EntityName == ReceivingEntry.Entity && a.Action == GoodsReceiptService.AdjustAction
                    && a.IdChange != null && lineIds.Contains(a.IdChange.Value)).OrderBy(a => a.CreatedDate).ToListAsync();
            var prep = await (from pl in db.PrepOrderLine.AsNoTracking()
                              join po in db.PrepOrder.AsNoTracking() on pl.PrepOrderId equals po.Id
                              where !pl.IsDeleted && !po.IsDeleted && po.Status != PrepOrderStatus.Cancelled && pl.GoodsReceiptLineId != null && lineIds.Contains(pl.GoodsReceiptLineId.Value)
                              select new { Line = pl.GoodsReceiptLineId!.Value, Order = po }).ToListAsync();
            // Người cân sau sơ chế = người ghi số cân gần nhất ngoài lượt nhập kho (cùng quy tắc PrepOrderService.WeigherAsync – KHO-3 D-182 g).
            var weighLogs = new Dictionary<Guid, (Guid? CreatedBy, DateTime CreatedDate)>();
            foreach (var o in prep.Select(p => p.Order).Where(o => o.OutputQuantity != null).DistinctBy(o => o.Id))
            {
                var (u, at) = await PrepOrderService.WeighedAsync(db, o);
                if (u != null && at != null)
                {
                    weighLogs[o.Id] = (u, at.Value);
                }
            }
            var keys = new List<(Guid?, DateTime?)>();
            foreach (var l in lines)
            {
                var r = receipts[l.GoodsReceiptId];
                keys.Add((l.CreatedBy ?? r.CreatedBy, l.CreatedDate));
            }
            keys.AddRange(adjusts.Select(a => (a.CreatedBy, (DateTime?)a.CreatedDate)));
            foreach (var p in prep)
            {
                if (weighLogs.TryGetValue(p.Order.Id, out var w))
                {
                    keys.Add((w.CreatedBy, w.CreatedDate));
                }
                keys.Add((p.Order.PostedBy, p.Order.PostedAt));
            }
            var map = await ResolveAsync(db, keys);
            var result = new List<GoodsReceiptLineActorsModel>();
            foreach (var l in lines)
            {
                var r = receipts[l.GoodsReceiptId];
                var mine = adjusts.Where(a => a.IdChange == l.Id).ToList();
                var p = prep.FirstOrDefault(x => x.Line == l.Id);
                (Guid? CreatedBy, DateTime CreatedDate)? w = p != null && weighLogs.TryGetValue(p.Order.Id, out var wl) ? wl : null;
                var m = new GoodsReceiptLineActorsModel
                {
                    GoodsReceiptLineId = l.Id,
                    ReceivedBy = Of(map, l.CreatedBy ?? r.CreatedBy, l.CreatedDate),
                    AdjustedBy = mine.LastOrDefault() is { } last ? Of(map, last.CreatedBy, last.CreatedDate) : null,
                    WeighedBy = w is { } ww ? Of(map, ww.CreatedBy, ww.CreatedDate) : null,
                    PostedBy = p != null ? Of(map, p.Order.PostedBy, p.Order.PostedAt) : r.Status == GoodsReceiptStatus.Posted ? Of(map, l.CreatedBy ?? r.CreatedBy, l.CreatedDate) : null,
                    ListAdjust = [.. mine.Select(a => new GoodsReceiptAdjustLogModel
                    {
                        GoodsReceiptLineId = l.Id, OldQuantity = Tag(a.Changes, "Old"), NewQuantity = Tag(a.Changes, "New"), Reason = TagText(a.Changes, "Lý do"),
                        By = Of(map, a.CreatedBy, a.CreatedDate),
                    })],
                };
                result.Add(m);
            }
            return result;
        }

        private static string? TagText(string? text, string key)
            => text?.Split('\n').Select(s => s.Trim()).FirstOrDefault(s => s.StartsWith("- " + key + ":", StringComparison.Ordinal))?[(key.Length + 3)..].Trim();

        private static decimal Tag(string? text, string key)
            => decimal.TryParse(TagText(text, key), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : 0m;
    }
}
