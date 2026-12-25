using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;
using System.Globalization;
using static AppDelicare.Services.Implement.IngredientService;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-2.2 / 2.3 (D-161 d, e; D-164 d, e, f, j): "Kho bảo quản hôm nay" của Nhân viên kho bảo quản. Không bảng việc – tính từ dữ liệu sẵn có:
    /// <list type="bullet">
    /// <item>Nhận dư: mẻ nấu xong hôm nay (theo ca của lệnh) – dòng gợi ý = nguyên liệu Kho đã xuất cho lệnh (Trả dư → RETURN) + thành phẩm (mã Đã nấu → RECEIPT).
    /// Xong = có bút toán KitchenReturn / KitchenLeftover của mẻ hoặc AuditChange "KitchenNoLeftover".</item>
    /// <item>Cấp cho mẻ: mẻ Kế hoạch hôm nay / ngày mai có dòng phiếu xuất Nháp mà kho bảo quản đang giữ cùng mã (hệ số 1) hoặc thành phẩm cùng mã gốc
    /// (hệ số chín <see cref="KitchenYieldRules"/>) → ISSUE KitchenSupply; bật KitchenStore:Enabled thì trừ dòng phiếu xuất Nháp của Kho (SCB-2.3).</item>
    /// <item>Hạn giữ: <c>MaterialLot.ExpiryDate</c> của lô trong kho bảo quản (đã mở / thành phẩm: lô mới hạn = giờ nhận + KitchenHoldHours; nguyên bao: lô gốc).</item>
    /// <item>Cuối ngày: phiếu kiểm kê DAILY của kho bảo quản trong ngày.</item>
    /// </list>
    /// Quyền: Nhận / Cấp = Sửa scm-kstore; Hủy = như Đề xuất hủy (Sửa Kiểm kê / Giao dịch kho); Kiểm = Thêm Kiểm kê. PROPOSED – BA/PO CONFIRM.
    /// </summary>
    public partial class KitchenStoreService(IUnitOfWork unitOfWork, ICurrentActor currentActor, IPermissionService permissionService, IClock clock,
        IOptions<BusinessRulesOptions> rules, IInventoryLedgerService ledger, IDocumentNumberService documentNumberService, IIngredientService ingredients,
        IMaterialLotService lots, IStockDisposalService disposals, INotificationService notifications, IStockTransferService transfers) : IKitchenStoreService
    {
        public const string ScreenId = "scm-kstore";
        public const string StageReceive = "du", StageSupply = "cap", StageHold = "han", StageEnd = "bqend";
        public const string ActionNoLeftover = "KitchenNoLeftover";
        public const string KindReturn = "RETURN", KindCooked = "COOKED";
        private const string LotSuffix = "BQ";
        private const string DailyCount = "DAILY";
        private static readonly string[] FinishedStates = [ProductionBatchStatus.QcPending, ProductionBatchStatus.Passed, ProductionBatchStatus.Failed, ProductionBatchStatus.Packed];
        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
        private readonly BusinessRulesOptions _rules = rules.Value;

        private sealed record Rights(bool Receive, bool Supply, bool Dispose, bool Count);

        private Rights RightsOf(UserPermissions p) => new(
            permissionService.IsAllowed(p, ScreenId, PermissionAction.Edit),
            permissionService.IsAllowed(p, ScreenId, PermissionAction.Edit),
            permissionService.IsAllowed(p, "scm-stockcount", PermissionAction.Edit) || permissionService.IsAllowed(p, "scm-inv-txn", PermissionAction.Edit),
            permissionService.IsAllowed(p, "scm-stockcount", PermissionAction.Add));

        // ================================================================== màn hình
        public async Task<IResult<KitchenStoreTodayModel>> GetToday(Guid? warehouseId)
        {
            try
            {
                Guid userId = currentActor.RequireActor().UserId;
                var perms = await permissionService.GetAsync(userId);
                var rights = RightsOf(perms);
                var db = unitOfWork.DbContext;
                var (_, plantName, _) = await WarehouseScope.PlantOfAsync(db, userId);
                var model = new KitchenStoreTodayModel
                {
                    Date = clock.Today, Now = clock.Now, PlantName = plantName, SoonHours = _rules.KitchenStore.SoonHours,
                    KitchenStoreEnabled = _rules.KitchenStore.Enabled, LeftoverEnabled = _rules.Leftover.Enabled,
                    CanReceive = rights.Receive, CanSupply = rights.Supply, CanDispose = rights.Dispose, CanCount = rights.Count,
                };
                var employee = await HrRules.ResolveEmployeeAsync(db, userId);
                model.FullName = employee?.FullName ?? await (from u in db.User.AsNoTracking()
                                                              join p in db.Person.AsNoTracking() on u.PersonId equals p.Id
                                                              where u.Id == userId
                                                              select p.FullName).FirstOrDefaultAsync();
                var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
                var kitchens = await KitchensAsync(allowed);
                model.ListWarehouse = [.. kitchens.Select(w => new WarehouseTodayOptionModel { Id = w.Id, Code = w.Code, Name = w.Name, WarehouseType = w.WarehouseType })];
                model.WarehouseId = warehouseId != null && kitchens.Any(k => k.Id == warehouseId) ? warehouseId : kitchens.FirstOrDefault()?.Id;
                if (model.WarehouseId is { } wid)
                {
                    var data = await BuildAsync(wid, allowed);
                    model.ListHolding = data.Holding;
                    model.ListReturn = data.Returns;
                    model.ListSupply = data.Supply;
                    model.ListStage = data.Stages;
                    model.OverdueCount = data.Holding.Count(h => h.HoldState == "OVERDUE");
                    model.SoonCount = data.Holding.Count(h => h.HoldState == "SOON");
                    model.ListNow = ToTasks(data, rights);
                    // KHO-2.5: hàng chuyển tới kho bảo quản đang chờ nhận.
                    model.ListNow.InsertRange(0, await transfers.IncomingTasksAsync(userId, perms, true, wid));
                }
                model.LabelPendingCount = await lots.CountLabelPendingAsync(userId);
                if (rights.Dispose && DisposalTask(await disposals.WaitingAsync(userId)) is { } dt)
                {
                    model.ListNow.Insert(0, dt);
                }
                return Result<KitchenStoreTodayModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetToday: ", ex.ToString()));
                throw;
            }
        }

        public async Task<List<MyTaskModel>> GetTasksAsync(Guid userId, UserPermissions perms)
        {
            var rights = RightsOf(perms);
            // KHO-2.5: phiếu chuyển tới kho bảo quản (quyền Sửa màn Chuyển kho – kiểm trong hàm).
            var list = await transfers.IncomingTasksAsync(userId, perms, true);
            if (!rights.Receive && !rights.Supply)
            {
                return list;
            }
            var db = unitOfWork.DbContext;
            var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
            var kitchens = await KitchensAsync(allowed);
            // PERF-1: danh sách đề xuất hủy đang chờ là chung cho mọi kho bảo quản → đọc MỘT lần (trước đây đọc lại ở từng kho).
            var pending = kitchens.Count == 0 ? null : await PendingDisposalLotsAsync();
            var memo = new Dictionary<string, object>(); // PERF-1: khối mẻ / phiếu xuất chung cho mọi kho bảo quản trong phạm vi
            foreach (var k in kitchens)
            {
                var tasks = ToTasks(await BuildAsync(k.Id, allowed, pending, memo), rights);
                // UF2-Y (KSTORE2-E15-1): phụ trách nhiều kho bảo quản → tiêu đề thẻ ghi tên kho (trước đây các thẻ "Nhận dư Sáng" của từng kho trùng tên nhau).
                if (kitchens.Count > 1) tasks.ForEach(t => t.Title = $"{t.Title} · {k.Name}");
                list.AddRange(tasks);
            }
            return list;
        }

        public async Task<int> NotifyOverdueAsync(CancellationToken cancellationToken = default)
        {
            var db = unitOfWork.DbContext;
            DateTime now = clock.Now;
            var rows = await (from b in db.InventoryBalance.AsNoTracking()
                              join w in db.Warehouse.AsNoTracking() on b.WarehouseId equals w.Id
                              join l in db.MaterialLot.AsNoTracking() on b.MaterialLotId equals l.Id
                              join i in db.Ingredient.AsNoTracking() on b.IngredientId equals i.Id
                              join u in db.UnitMeasure.AsNoTracking() on b.UnitId equals u.Id into uj
                              from u in uj.DefaultIfEmpty()
                              where !b.IsDeleted && b.OnHandQuantity > 0 && w.WarehouseType == WarehouseTodayService.KitchenStoreType && l.ExpiryDate != null && (l.ExpiryDate < now.Date || (l.ExpiryDate < now && l.ExpiryDate != l.ExpiryDate.Value.Date)) // UF2-Y (KSTORE2-E17-3): HSD ngày = hết ngày
                              select new { l.Id, Lot = l.LotNumber ?? l.LotNo, l.ExpiryDate, Wh = w.Name, Ing = i.Name, b.OnHandQuantity, Unit = u != null ? u.Name : null })
                .ToListAsync(cancellationToken);
            if (rows.Count == 0) return 0;
            var users = await RecipientResolver.UsersInGroupsAsync(db, _rules.KitchenStore.AlertGroups ?? [], cancellationToken);
            if (users.Count == 0) return 0;
            int sent = 0;
            foreach (var r in rows.GroupBy(r => r.Id).Select(g => g.First()))
            {
                int n = await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
                {
                    Template = NotificationCatalog.ManualText, UserIds = users, BotCode = MessagingCode.BotVanHanh,
                    Data = new { text = $"⏰ Quá hạn giữ ở {r.Wh}: {r.Ing} {Num(r.OnHandQuantity)} {r.Unit} – lô {r.Lot} (hạn {r.ExpiryDate:HH:mm dd/MM}). Không cấp cho mẻ – đề xuất hủy ở Việc kho hôm nay › Nhận dư & hạn giữ." },
                    IdempotencyKey = $"KSHOLD:{r.Id:N}", CorrelationId = $"kshold:{r.Id:N}",
                });
                if (n > 0) sent++;
            }
            return sent;
        }

        // ================================================================== Nhận dư
        public async Task<IResult<string>> ReceiveLeftover(KitchenLeftoverRequest request)
        {
            using var tran = await unitOfWork.OpenTransaction();
            try
            {
                Guid userId = currentActor.RequireActor().UserId;
                var db = unitOfWork.DbContext;
                DateTime now = clock.Now;
                string? error = await CheckKitchenAsync(request.WarehouseId, userId);
                var lines = (request.ListLine ?? []).Where(l => l.Quantity != 0).ToList();
                if (error == null && lines.Count == 0) error = ConstantHelper.Message.KitchenStoreNoLines;
                if (error == null && lines.Any(l => l.Quantity < 0)) error = ConstantHelper.Message.KitchenStoreQtyInvalid;
                if (error == null && lines.Any(l => string.Equals(l.Kind, KindCooked, StringComparison.OrdinalIgnoreCase)) && !_rules.Leftover.Enabled)
                {
                    error = ConstantHelper.Message.KitchenStoreLeftoverOff;
                }
                var batchIds = lines.Select(l => l.ProductionBatchId).Distinct().ToList();
                var batches = await db.ProductionBatch.AsNoTracking().Where(b => batchIds.Contains(b.Id) && !b.IsDeleted).ToDictionaryAsync(b => b.Id);
                if (error == null && batches.Count != batchIds.Count) error = ConstantHelper.Message.KitchenStoreBatchNotFound;
                // KBEP-1 (D-194 d ③ – KSTORE-E17-2 "0,1 Cái"): đơn vị đếm được không nhận số lẻ.
                if (error == null) error = await ProductionRules.CountFractionErrorAsync(db, lines.Select(l => (l.IngredientId, l.UnitId, l.Quantity)));
                if (error != null)
                {
                    unitOfWork.RollbackTransaction();
                    return Result<string>.Fail(error);
                }

                string number = await documentNumberService.NextAsync(DocumentKind.InventoryTransaction, clock.Today);
                int done = 0;
                // KHO-2.5 (D-164 f): hàng nguyên bao chọn "Trả về Kho" → gom theo Kho đã xuất lô → phiếu chuyển 2 bước (Kho bấm "Nhận lại").
                var backToMain = new Dictionary<Guid, List<StockTransferShipLine>>();
                foreach (var l in lines)
                {
                    var batch = batches[l.ProductionBatchId];
                    string batchNo = batch.BatchNumber ?? batch.BatchNo ?? string.Empty;
                    var ing = await db.Ingredient.AsNoTracking().FirstOrDefaultAsync(i => i.Id == l.IngredientId && !i.IsDeleted);
                    if (ing == null)
                    {
                        unitOfWork.RollbackTransaction();
                        return Result<string>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                    }
                    bool cooked = string.Equals(l.Kind, KindCooked, StringComparison.OrdinalIgnoreCase);
                    if (cooked)
                    {
                        // Thành phẩm dư: mã Đã nấu cùng mã gốc (tạo nếu chưa có), lô BQ mới, giá vốn = giá xuất TB của nguyên liệu ÷ hệ số chín.
                        var (cookedId, formError) = await ingredients.EnsureFormAsync(ing.Id, ProcessStates.Cooked);
                        if (formError != null)
                        {
                            unitOfWork.RollbackTransaction();
                            return Result<string>.Fail(formError);
                        }
                        var cookedIng = await db.Ingredient.AsNoTracking().FirstAsync(i => i.Id == cookedId);
                        Guid? unit = cookedIng.BaseUnitId ?? cookedIng.BaseUomId ?? l.UnitId;
                        if (unit == null)
                        {
                            unitOfWork.RollbackTransaction();
                            return Result<string>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                        }
                        decimal ratio = (await KitchenYieldRules.RatiosAsync(db, [ing.Id], now, _rules.Waste.AvgDays, _rules.KitchenStore.DefaultYieldRatio))[ing.Id];
                        decimal? srcCost = await IssueCostAsync(batch.ProductionOrderId, ing.Id);
                        decimal? cost = srcCost is { } c && ratio > 0 ? Math.Round(c / ratio, 2) : null;
                        int hold = await HoldHoursAsync(cookedIng, true);
                        var lot = await NewLotAsync(cookedIng.Id, now, hold, cost, $"Thành phẩm dư mẻ {batchNo} – {number}");
                        await ledger.PostAsync(new InventoryPostRequest
                        {
                            TransactionType = "RECEIPT", TransactionNumber = number, WarehouseId = request.WarehouseId, IngredientId = cookedIng.Id, MaterialLotId = lot.Id,
                            UnitId = unit.Value, QuantityIn = l.Quantity, UnitCost = cost, ReferenceType = InventoryReferenceType.KitchenLeftover, ReferenceId = batch.Id,
                            TransactionDate = now, Note = $"Nhập thành phẩm dư mẻ {batchNo} · hạn giữ {lot.ExpiryDate:dd/MM HH:mm}",
                        });
                    }
                    else
                    {
                        Guid? unit = l.UnitId ?? ing.BaseUnitId ?? ing.BaseUomId;
                        MaterialLot? src = l.SourceLotId is { } sid ? await db.MaterialLot.AsNoTracking().FirstOrDefaultAsync(m => m.Id == sid && !m.IsDeleted && m.IngredientId == ing.Id) : null;
                        if (unit == null)
                        {
                            unitOfWork.RollbackTransaction();
                            return Result<string>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                        }
                        Guid lotId;
                        decimal? cost = src?.UnitCost ?? await IssueCostAsync(batch.ProductionOrderId, ing.Id);
                        string note;
                        if (l.Unopened && src != null)
                        {
                            // Nguyên bao chưa mở: giữ lô gốc (hạn gốc).
                            lotId = src.Id;
                            note = $"Trả dư nguyên bao mẻ {batchNo} – giữ lô {src.LotNumber ?? src.LotNo}";
                            if (l.ReturnToMain)
                            {
                                Guid? main = await MainWarehouseOfAsync(batch.ProductionOrderId, src.Id, request.WarehouseId);
                                if (main == null)
                                {
                                    unitOfWork.RollbackTransaction();
                                    return Result<string>.Fail(ConstantHelper.Message.TransferNoMainWarehouse);
                                }
                                if (!backToMain.TryGetValue(main.Value, out var group))
                                {
                                    backToMain[main.Value] = group = [];
                                }
                                group.Add(new StockTransferShipLine(ing.Id, src.Id, l.Quantity, unit.Value, $"Nguyên bao chưa mở – mẻ {batchNo}"));
                                note = $"Trả dư nguyên bao mẻ {batchNo} – trả về Kho";
                            }
                        }
                        else
                        {
                            int hold = await HoldHoursAsync(ing, false);
                            var lot = await NewLotAsync(ing.Id, now, hold, cost, $"Hàng dư đã mở mẻ {batchNo} – {number}" + (src != null ? $" (từ lô {src.LotNumber ?? src.LotNo})" : string.Empty));
                            if (src?.ExpiryDate is { } se && se < lot.ExpiryDate)
                            {
                                lot.ExpiryDate = se;
                            }
                            lotId = lot.Id;
                            note = $"Trả dư đã mở mẻ {batchNo} · hạn giữ {lot.ExpiryDate:dd/MM HH:mm}";
                        }
                        await ledger.PostAsync(new InventoryPostRequest
                        {
                            TransactionType = "RETURN", TransactionNumber = number, WarehouseId = request.WarehouseId, IngredientId = ing.Id, MaterialLotId = lotId,
                            UnitId = unit.Value, QuantityIn = l.Quantity, UnitCost = cost, ReferenceType = InventoryReferenceType.KitchenReturn, ReferenceId = batch.Id,
                            TransactionDate = now, Note = note,
                        });
                    }
                    done++;
                }
                var transferNumbers = new List<string>();
                foreach (var (main, group) in backToMain)
                {
                    try
                    {
                        transferNumbers.Add((await transfers.CreateShippedAsync(request.WarehouseId, main, group, $"Trả hàng nguyên bao chưa mở – nhận dư {number}")).Number);
                    }
                    catch (BusinessRuleException ex)
                    {
                        unitOfWork.RollbackTransaction();
                        return Result<string>.Fail(ex.Message);
                    }
                }
                unitOfWork.CommitTransaction();
                string message = string.Format(ConstantHelper.Message.KitchenStoreReceived, done, number);
                return Result<string>.Success(number, transferNumbers.Count == 0 ? message : $"{message} · trả về Kho: {string.Join(", ", transferNumbers)}");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ReceiveLeftover: ", ex.ToString()));
                unitOfWork.RollbackTransaction();
                throw;
            }
        }

        public async Task<IResult<int>> MarkNoLeftover(KitchenNoLeftoverRequest request)
        {
            try
            {
                Guid userId = currentActor.RequireActor().UserId;
                var db = unitOfWork.DbContext;
                var ids = (request.ListProductionBatchId ?? []).Distinct().ToList();
                var batches = await db.ProductionBatch.AsNoTracking().Where(b => ids.Contains(b.Id) && !b.IsDeleted)
                    .Select(b => new { b.Id, No = b.BatchNumber ?? b.BatchNo }).ToListAsync();
                if (ids.Count == 0 || batches.Count != ids.Count)
                {
                    return Result<int>.Fail(ConstantHelper.Message.KitchenStoreBatchNotFound);
                }
                var marked = (await DoneBatchIdsAsync(ids)).ToHashSet();
                DateTime now = clock.Now;
                int n = 0;
                foreach (var b in batches.Where(b => !marked.Contains(b.Id)))
                {
                    db.AuditChange.Add(new AuditChange
                    {
                        Id = Guid.NewGuid(), IdChange = b.Id, EntityName = "ProductionBatche", Action = ActionNoLeftover,
                        Changes = $"- Kho bảo quản ghi: mẻ {b.No} không có hàng dư", CreatedDate = now, CreatedBy = userId, IsDeleted = false,
                    });
                    n++;
                }
                await db.SaveChangesAsync();
                return Result<int>.Success(n, string.Format(ConstantHelper.Message.KitchenStoreNoLeftoverDone, n));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " MarkNoLeftover: ", ex.ToString()));
                throw;
            }
        }

        // ================================================================== Cấp cho mẻ
        public async Task<IResult<string>> Supply(KitchenSupplyRequest request)
        {
            using var tran = await unitOfWork.OpenTransaction();
            try
            {
                Guid userId = currentActor.RequireActor().UserId;
                var db = unitOfWork.DbContext;
                DateTime now = clock.Now;
                string? error = await CheckKitchenAsync(request.WarehouseId, userId);
                var batch = await db.ProductionBatch.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.ProductionBatchId && !b.IsDeleted);
                var lines = (request.ListLine ?? []).Where(l => l.Quantity != 0).ToList();
                if (error == null && batch == null) error = ConstantHelper.Message.KitchenStoreBatchNotFound;
                string batchNo = batch?.BatchNumber ?? batch?.BatchNo ?? string.Empty;
                if (error == null && batch!.Status != ProductionBatchStatus.Planned && batch.Status != ProductionBatchStatus.Cooking)
                {
                    error = string.Format(ConstantHelper.Message.KitchenStoreBatchNotPlanned, batchNo);
                }
                if (error == null && lines.Count == 0) error = ConstantHelper.Message.KitchenStoreNoLines;
                if (error == null && lines.Any(l => l.Quantity < 0)) error = ConstantHelper.Message.KitchenStoreQtyInvalid;
                if (error != null)
                {
                    unitOfWork.RollbackTransaction();
                    return Result<string>.Fail(error);
                }

                string number = await documentNumberService.NextAsync(DocumentKind.InventoryTransaction, clock.Today);
                var drafts = _rules.KitchenStore.Enabled
                    ? await (from i in db.MaterialIssue
                             join ln in db.MaterialIssueLine on i.Id equals ln.MaterialIssueId
                             where i.ProductionOrderId == batch!.ProductionOrderId && !i.IsDeleted && !ln.IsDeleted && i.Status == MaterialIssueStatus.Draft
                             select new { Issue = i, Line = ln }).ToListAsync()
                    : [];
                int cut = 0;
                foreach (var l in lines)
                {
                    var lot = await db.MaterialLot.AsNoTracking().FirstOrDefaultAsync(m => m.Id == l.MaterialLotId && !m.IsDeleted);
                    var bal = lot == null ? null : await db.InventoryBalance.AsNoTracking()
                        .Where(b => !b.IsDeleted && b.WarehouseId == request.WarehouseId && b.MaterialLotId == lot.Id && b.OnHandQuantity > 0).FirstOrDefaultAsync();
                    string lotNo = lot?.LotNumber ?? lot?.LotNo ?? l.MaterialLotId.ToString("N")[..8];
                    string? lineError = lot == null || bal == null ? string.Format(ConstantHelper.Message.KitchenStoreLotNotHere, lotNo)
                        : lot.ExpiryDate is { } exp && exp < now ? string.Format(Vi, ConstantHelper.Message.KitchenStoreLotExpired, lotNo, exp)
                        : bal.OnHandQuantity < l.Quantity ? string.Format(ConstantHelper.Message.KitchenStoreLotShort, lotNo, Num(bal.OnHandQuantity), Num(l.Quantity))
                        : null;
                    if (lineError != null)
                    {
                        unitOfWork.RollbackTransaction();
                        return Result<string>.Fail(lineError);
                    }
                    var lotIng = await db.Ingredient.AsNoTracking().FirstAsync(i => i.Id == lot!.IngredientId);
                    await ledger.PostAsync(new InventoryPostRequest
                    {
                        TransactionType = "ISSUE", TransactionNumber = number, WarehouseId = request.WarehouseId, StorageLocationId = bal!.StorageLocationId,
                        IngredientId = lot!.IngredientId, MaterialLotId = lot.Id, UnitId = bal.UnitId, QuantityOut = l.Quantity, UnitCost = lot.UnitCost,
                        ReferenceType = InventoryReferenceType.KitchenSupply, ReferenceId = batch!.Id, TransactionDate = now,
                        Note = $"Kho bảo quản cấp cho mẻ {batchNo} (dùng hàng dư trước)",
                    });

                    // SCB-2.3: trừ dòng phiếu xuất Nháp của Kho – cùng mã: trừ đúng số; thành phẩm: quy về nguyên liệu sơ chế = số cấp ÷ hệ số chín.
                    Guid target = l.ForIngredientId ?? lot.IngredientId;
                    var draft = drafts.FirstOrDefault(d => d.Line.IngredientId == target && d.Line.Quantity > 0);
                    if (draft != null)
                    {
                        decimal ratio = target == lot.IngredientId ? 1m
                            : (await KitchenYieldRules.RatiosAsync(db, [target], now, _rules.Waste.AvgDays, _rules.KitchenStore.DefaultYieldRatio))[target];
                        decimal covers = Math.Round(l.Quantity / (ratio <= 0 ? 1m : ratio), 4);
                        decimal before = draft.Line.Quantity;
                        draft.Line.Quantity = Math.Max(0m, Math.Round(before - covers, 4));
                        if (draft.Line.Quantity <= 0.0005m)
                        {
                            draft.Line.Quantity = 0m;
                            draft.Line.IsDeleted = true;
                            draft.Line.DeletedDate = now;
                            draft.Line.DeletedBy = userId;
                        }
                        draft.Line.Note = Trim($"{draft.Line.Note} [Kho bảo quản cấp thay {Num(Math.Min(before, covers))} – {number}]".Trim(), 500);
                        draft.Issue.Note = Trim($"{draft.Issue.Note} · Kho bảo quản cấp thay {lotIng.Name} {Num(l.Quantity)} ({number})".Trim(' ', '·'), 1000);
                        unitOfWork.MaterialIssueLineRepository.Update(draft.Line);
                        unitOfWork.MaterialIssueRepository.Update(draft.Issue);
                        await unitOfWork.MaterialIssueLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                        cut++;
                    }
                }
                unitOfWork.CommitTransaction();
                string msg = string.Format(ConstantHelper.Message.KitchenStoreSupplied, lines.Count, batchNo, number)
                    + (cut > 0 ? string.Format(ConstantHelper.Message.KitchenStoreSuppliedIssueCut, cut) : string.Empty);
                return Result<string>.Success(number, msg);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Supply: ", ex.ToString()));
                unitOfWork.RollbackTransaction();
                throw;
            }
        }

        // ================================================================== Tỷ lệ chín (điểm cân E)
        public async Task<IResult<int>> RecordYield(BatchYieldRequest request)
        {
            try
            {
                Guid userId = currentActor.RequireActor().UserId;
                var db = unitOfWork.DbContext;
                var batch = await db.ProductionBatch.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.ProductionBatchId && !b.IsDeleted);
                if (batch == null)
                {
                    return Result<int>.Fail(ConstantHelper.Message.KitchenStoreBatchNotFound);
                }
                var lines = (request.ListLine ?? []).Where(l => l.InputQuantity != 0 || l.OutputQuantity != 0).ToList();
                if (lines.Count == 0)
                {
                    return Result<int>.Fail(ConstantHelper.Message.KitchenStoreNoLines);
                }
                if (lines.Any(l => l.InputQuantity <= 0 || l.OutputQuantity < 0))
                {
                    return Result<int>.Fail(ConstantHelper.Message.KitchenYieldInvalid);
                }
                var ingIds = lines.Select(l => l.IngredientId).Distinct().ToList();
                if (await db.Ingredient.AsNoTracking().CountAsync(i => ingIds.Contains(i.Id) && !i.IsDeleted) != ingIds.Count)
                {
                    return Result<int>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                DateTime now = clock.Now;
                foreach (var l in lines)
                {
                    db.KitchenYieldLog.Add(new KitchenYieldLog
                    {
                        Id = Guid.NewGuid(), ProductionBatchId = batch.Id, DishId = batch.DishId, IngredientId = l.IngredientId,
                        InputQuantity = Math.Round(l.InputQuantity, 4), OutputQuantity = Math.Round(l.OutputQuantity, 4), MeasuredBy = userId, MeasuredAt = now,
                        Note = string.IsNullOrWhiteSpace(request.Note) ? null : Trim(request.Note.Trim(), 500), CreatedDate = now, CreatedBy = userId, IsDeleted = false,
                    });
                }
                await db.SaveChangesAsync();
                return Result<int>.Success(lines.Count, string.Format(ConstantHelper.Message.KitchenYieldRecorded, lines.Count, batch.BatchNumber ?? batch.BatchNo));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RecordYield: ", ex.ToString()));
                throw;
            }
        }

        // ================================================================== dữ liệu ngày
        private sealed record KitchenOption(Guid Id, string? Code, string? Name, string? WarehouseType);

        private sealed record DayData(List<KitchenStoreStageModel> Stages, List<KitchenHoldingModel> Holding, List<KitchenReturnTaskModel> Returns,
            List<KitchenSupplyTaskModel> Supply, bool CountDone, Guid WarehouseId);

        private async Task<List<KitchenOption>> KitchensAsync(HashSet<Guid>? allowed)
        {
            var db = unitOfWork.DbContext;
            return [.. (await WarehouseScope.Apply(db.Warehouse.AsNoTracking().Where(w => !w.IsDeleted && w.WarehouseType == WarehouseTodayService.KitchenStoreType), allowed, w => w.Id)
                .OrderBy(w => w.Name).Select(w => new { w.Id, w.Code, w.Name, w.WarehouseType }).ToListAsync())
                .Select(w => new KitchenOption(w.Id, w.Code, w.Name, w.WarehouseType))];
        }

        private async Task<string?> CheckKitchenAsync(Guid warehouseId, Guid userId)
        {
            var db = unitOfWork.DbContext;
            var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
            bool ok = await db.Warehouse.AsNoTracking().AnyAsync(w => w.Id == warehouseId && !w.IsDeleted && w.WarehouseType == WarehouseTodayService.KitchenStoreType)
                      && (allowed == null || allowed.Contains(warehouseId));
            return ok ? null : ConstantHelper.Message.KitchenStoreNotKitchen;
        }

        /// <summary>UF2-Y (KSTORE2-E17-3): HSD dạng ngày (00:00) của lô không phải hạn giữ kho bảo quản → hết hạn lúc hết ngày (00:00 hôm sau).</summary>
        public static DateTime? EffectiveExpiry(DateTime? expiry, bool holdLot) => expiry is { } x && !holdLot && x.TimeOfDay == TimeSpan.Zero ? x.Date.AddDays(1) : expiry;

        /// <summary>PERF-1: tính một lần trong lượt (memo != null) – cùng nơi gọi nên T (kiểu vô danh) trùng nhau, ép kiểu lại an toàn.</summary>
        private static async Task<T> MemoAsync<T>(Dictionary<string, object>? memo, string key, Func<Task<T>> work)
        {
            if (memo == null)
            {
                return await work();
            }
            if (memo.TryGetValue(key, out var hit))
            {
                return (T)hit;
            }
            var value = await work();
            memo[key] = value!;
            return value;
        }

        private async Task<HashSet<Guid?>> PendingDisposalLotsAsync()
            => ((await disposals.GetList(null)).Data?.ListItem ?? [])
                .Where(d => d.Status == StockDisposalStatus.Pending || d.Status == StockDisposalStatus.Approved).Select(d => d.MaterialLotId).Where(x => x != null).ToHashSet();

        private async Task<DayData> BuildAsync(Guid warehouseId, HashSet<Guid>? allowed, HashSet<Guid?>? pendingLots = null, Dictionary<string, object>? batchMemo = null)
        {
            var db = unitOfWork.DbContext;
            DateTime now = clock.Now, today = clock.Today, tomorrowEnd = today.AddDays(2);

            // ---- Đang giữ
            var holding = await (from b in db.InventoryBalance.AsNoTracking()
                                 join l in db.MaterialLot.AsNoTracking() on b.MaterialLotId equals l.Id
                                 join i in db.Ingredient.AsNoTracking() on b.IngredientId equals i.Id
                                 join u in db.UnitMeasure.AsNoTracking() on b.UnitId equals u.Id into uj
                                 from u in uj.DefaultIfEmpty()
                                 where !b.IsDeleted && b.WarehouseId == warehouseId && b.OnHandQuantity > 0
                                 select new KitchenHoldingModel
                                 {
                                     WarehouseId = b.WarehouseId, MaterialLotId = l.Id, LotNumber = l.LotNumber ?? l.LotNo, IngredientId = i.Id, IngredientName = i.Name,
                                     ProcessState = i.ProcessState, Quantity = b.OnHandQuantity, UnitId = b.UnitId, UnitName = u != null ? u.Name : null,
                                     ExpiryDate = l.ExpiryDate, ReceivedDate = l.ReceivedDate, UnitCost = l.UnitCost,
                                     Kind = i.ProcessState == ProcessStates.Cooked ? "COOKED" : "LEFTOVER",
                                 }).ToListAsync();
            var sources = await db.Ingredient.AsNoTracking().Where(i => holding.Select(h => h.IngredientId).Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, i => i.SourceIngredientId);
            var pending = pendingLots ?? await PendingDisposalLotsAsync();
            int soon = Math.Max(1, _rules.KitchenStore.SoonHours);
            foreach (var h in holding)
            {
                bool bq = (h.LotNumber ?? string.Empty).Contains("-" + LotSuffix + "-", StringComparison.OrdinalIgnoreCase);
                h.DisposalPending = pending.Contains(h.MaterialLotId);
                // UF2-Y (KSTORE2-E17-3): HSD lô gốc là NGÀY (00:00) = dùng được hết ngày đó – cùng quy ước FEFO / job LotExpiry (hết hạn khi HSD < hôm nay);
                // hạn giữ kho bảo quản (lô -BQ-) là thời điểm thật, giữ nguyên.
                DateTime? eff = EffectiveExpiry(h.ExpiryDate, bq);
                if (eff is { } e && e < now)
                {
                    h.HoldState = "OVERDUE";
                    h.HoldText = $"Quá hạn giữ {Ago(now - e)}";
                }
                else if (eff is { } e2 && e2 < now.AddHours(soon))
                {
                    h.HoldState = "SOON";
                    h.HoldText = $"Còn {Ago(e2 - now)}";
                }
                else if (!bq && h.Kind != "COOKED")
                {
                    h.HoldState = "LOT";
                    h.HoldText = h.ExpiryDate is { } e3 ? $"Nguyên bao · hạn lô {e3:dd/MM/yyyy}" : "Nguyên bao";
                }
                else
                {
                    h.HoldText = h.ExpiryDate is { } e4 ? $"Đến {e4:HH:mm dd/MM}" : null;
                }
            }
            holding = [.. holding.OrderBy(h => h.HoldState == "OVERDUE" ? 0 : h.HoldState == "SOON" ? 1 : 2).ThenBy(h => h.ExpiryDate ?? DateTime.MaxValue).ThenBy(h => h.IngredientName)];

            // ---- mẻ trong phạm vi nhà máy (lệnh có phiếu xuất ở kho trong phạm vi)
            // PERF-1: khối này chỉ phụ thuộc phạm vi kho (allowed), không phụ thuộc kho bảo quản đang dựng → Việc của tôi (nhiều kho) tính MỘT lần, các kho dùng chung (chỉ đọc).
            var (batchRows, issueLines, lotInfo, doneReturn, declared, supplied, ratios) = await MemoAsync(batchMemo, "batch", async () =>
            {
                var scopedOrders = WarehouseScope.Apply(db.MaterialIssue.AsNoTracking().Where(i => !i.IsDeleted), allowed, i => i.WarehouseId).Select(i => i.ProductionOrderId);
                var batchRows = await (from b in db.ProductionBatch.AsNoTracking()
                                       join o in db.ProductionOrder.AsNoTracking() on b.ProductionOrderId equals o.Id
                                       join d in db.Dish.AsNoTracking() on b.DishId equals d.Id into dj
                                       from d in dj.DefaultIfEmpty()
                                       join s in db.Shift.AsNoTracking() on o.ShiftId equals s.Id into sj
                                       from s in sj.DefaultIfEmpty()
                                       where !b.IsDeleted && !o.IsDeleted && scopedOrders.Contains(o.Id)
                                             && ((b.Status != null && FinishedStates.Contains(b.Status) && (b.EndTime ?? b.EndDate) >= today && (b.EndTime ?? b.EndDate) < today.AddDays(1))
                                                 || (b.Status == ProductionBatchStatus.Planned && b.StartDate >= today && b.StartDate < tomorrowEnd))
                                       select new
                                       {
                                           b.Id, No = b.BatchNumber ?? b.BatchNo, b.ProductionOrderId, b.DishId, DishName = d != null ? d.Name : null, b.Status,
                                           Portions = b.PlannedQuantity ?? b.PlannedQty, End = b.EndTime ?? b.EndDate, b.StartDate, b.StartTime,
                                           o.ShiftId, ShiftCode = s != null ? s.Code : null, ShiftName = s != null ? s.Name : null, ShiftStart = s != null ? s.StartTime : null,
                                       }).ToListAsync();
                var orderIds = batchRows.Select(b => b.ProductionOrderId).Distinct().ToList();
                var issueLines = await (from i in db.MaterialIssue.AsNoTracking()
                                        join ln in db.MaterialIssueLine.AsNoTracking() on i.Id equals ln.MaterialIssueId
                                        join g in db.Ingredient.AsNoTracking() on ln.IngredientId equals g.Id
                                        join u in db.UnitMeasure.AsNoTracking() on ln.UnitId equals u.Id into uj
                                        from u in uj.DefaultIfEmpty()
                                        where orderIds.Contains(i.ProductionOrderId) && !i.IsDeleted && !ln.IsDeleted
                                              && (i.Status == MaterialIssueStatus.Issued || i.Status == MaterialIssueStatus.Draft)
                                        select new
                                        {
                                            i.ProductionOrderId, IssueId = i.Id, IssueNo = i.IssueNumber ?? i.IssueNo, i.Status, ln.IngredientId, IngName = g.Name, g.ProcessState, g.RequiresPrep,
                                            g.SourceIngredientId, g.KitchenHoldHours, ln.Quantity, ln.UnitId, UnitName = u != null ? u.Name : null, LotId = ln.MaterialLotId ?? ln.LotId,
                                        }).ToListAsync();
                var lotIds = issueLines.Where(x => x.LotId != null).Select(x => x.LotId!.Value).Distinct().ToList();
                var lotInfo = await db.MaterialLot.AsNoTracking().Where(m => lotIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => new { No = m.LotNumber ?? m.LotNo, m.ExpiryDate });
                var batchIds = batchRows.Select(b => b.Id).ToList();
                var doneReturn = (await DoneBatchIdsAsync(batchIds)).ToHashSet();
                var declared = await KitchenLeftoverLog.DeclaredAsync(db, batchIds);
                var supplied = await db.InventoryTransaction.AsNoTracking()
                    .Where(t => !t.IsDeleted && t.ReferenceType == InventoryReferenceType.KitchenSupply && t.ReferenceId != null && batchIds.Contains(t.ReferenceId.Value))
                    .GroupBy(t => t.ReferenceId!.Value).Select(g => new { g.Key, N = g.Count(), No = g.Max(x => x.TransactionNumber) }).ToDictionaryAsync(x => x.Key);
                var yieldIds = issueLines.Where(x => x.Status == MaterialIssueStatus.Draft).Select(x => x.IngredientId).Distinct().ToList();
                var ratios = await KitchenYieldRules.RatiosAsync(db, yieldIds, now, _rules.Waste.AvgDays, _rules.KitchenStore.DefaultYieldRatio);
                return (batchRows, issueLines, lotInfo, doneReturn, declared, supplied, ratios);
            });

            // ---- Nhận dư theo ca
            var returns = new List<KitchenReturnTaskModel>();
            foreach (var grp in batchRows.Where(b => b.Status != null && FinishedStates.Contains(b.Status)).GroupBy(b => b.ShiftId))
            {
                var first = grp.First();
                var task = new KitchenReturnTaskModel
                {
                    Key = "ret:" + (grp.Key?.ToString() ?? "none"), ShiftCode = first.ShiftCode, ShiftName = first.ShiftName ?? "Ngoài ca",
                    At = grp.Max(b => b.End),
                };
                foreach (var b in grp.OrderBy(x => x.End))
                {
                    var rb = new KitchenReturnBatchModel
                    {
                        ProductionBatchId = b.Id, BatchNumber = b.No, DishId = b.DishId, DishName = b.DishName, Portions = b.Portions, EndTime = b.End,
                        Done = doneReturn.Contains(b.Id),
                    };
                    rb.DoneText = rb.Done ? "Đã nhận dư / không có dư" : null;
                    var issued = issueLines.Where(x => x.ProductionOrderId == b.ProductionOrderId && x.Status == MaterialIssueStatus.Issued)
                        .GroupBy(x => x.IngredientId).ToList();
                    // KSTORE3-E17-1 (UAT-FULL-3): bếp khai "thành phẩm dư" cho nguyên liệu THÔ (vd 6 kg cơm từ Gạo Nhật) → vẫn có dòng thành phẩm để kho cân / nhận,
                    // không chỉ nguyên liệu sơ chế (trước đây dòng khai bị bỏ qua, số dư biến mất).
                    var cookedDeclared = declared.TryGetValue(b.Id, out var decl)
                        ? decl.Lines.Where(d => d.Kind == KindCooked && d.Quantity > 0).Select(d => d.IngredientId).ToHashSet()
                        : [];
                    foreach (var g in issued)
                    {
                        var f = g.First();
                        var lot = g.Where(x => x.LotId != null).Select(x => x.LotId!.Value).FirstOrDefault();
                        var li = lot != Guid.Empty ? lotInfo.GetValueOrDefault(lot) : null;
                        rb.ListLine.Add(new KitchenReturnLineModel
                        {
                            IngredientId = f.IngredientId, IngredientName = f.IngName, ProcessState = f.ProcessState, Kind = KindReturn, UnitId = f.UnitId, UnitName = f.UnitName,
                            IssuedQuantity = g.Sum(x => x.Quantity), SourceLotId = lot == Guid.Empty ? null : lot, SourceLotNumber = li?.No, SourceExpiryDate = li?.ExpiryDate,
                            HoldHours = f.KitchenHoldHours ?? _rules.Prep.DefaultHoldHoursPrepped,
                        });
                        if (_rules.Leftover.Enabled && (f.ProcessState == ProcessStates.Prepped || f.RequiresPrep || cookedDeclared.Contains(f.IngredientId)))
                        {
                            rb.ListLine.Add(new KitchenReturnLineModel
                            {
                                IngredientId = f.IngredientId, IngredientName = f.IngName + " – thành phẩm đã nấu",
                                ProcessState = ProcessStates.Cooked, Kind = KindCooked, UnitId = f.UnitId, UnitName = f.UnitName, HoldHours = _rules.Prep.DefaultHoldHoursCooked,
                            });
                        }
                    }
                    if (declared.TryGetValue(b.Id, out var dec))
                    {
                        rb.DeclaredAt = dec.At;
                        foreach (var d in dec.Lines)
                        {
                            var hit = rb.ListLine.FirstOrDefault(x => x.IngredientId == d.IngredientId && x.Kind == d.Kind);
                            if (hit == null) continue;
                            hit.DeclaredQuantity = d.Quantity;
                            hit.DeclaredUnopened = d.Unopened;
                        }
                    }
                    task.ListBatch.Add(rb);
                }
                task.Done = task.ListBatch.All(x => x.Done);
                returns.Add(task);
            }
            returns = [.. returns.OrderBy(r => r.Done).ThenBy(r => r.At ?? DateTime.MaxValue)];

            // ---- Cấp cho mẻ
            var avail = holding.Where(h => h.HoldState != "OVERDUE" && !h.DisposalPending).ToDictionary(h => h.MaterialLotId, h => h.Quantity);
            var supply = new List<KitchenSupplyTaskModel>();
            foreach (var b in batchRows.Where(b => b.Status == ProductionBatchStatus.Planned).OrderBy(b => b.StartTime ?? b.StartDate))
            {
                var st = new KitchenSupplyTaskModel
                {
                    ProductionBatchId = b.Id, BatchNumber = b.No, DishName = b.DishName, ShiftName = b.ShiftName, At = b.StartTime ?? b.StartDate, Portions = b.Portions,
                    Done = supplied.ContainsKey(b.Id),
                };
                st.DoneText = st.Done ? $"Đã cấp {supplied[b.Id].N} lô ({supplied[b.Id].No})" : null;
                if (!st.Done)
                {
                    foreach (var g in issueLines.Where(x => x.ProductionOrderId == b.ProductionOrderId && x.Status == MaterialIssueStatus.Draft && x.Quantity > 0).GroupBy(x => x.IngredientId))
                    {
                        var f = g.First();
                        Guid root = f.SourceIngredientId ?? f.IngredientId;
                        decimal need = g.Sum(x => x.Quantity);
                        var line = new KitchenSupplyLineModel
                        {
                            IngredientId = f.IngredientId, IngredientName = f.IngName, NeedQuantity = need, UnitName = f.UnitName, MaterialIssueId = f.IssueId, MaterialIssueNumber = f.IssueNo,
                        };
                        decimal left = need;
                        var cands = holding.Where(h => avail.GetValueOrDefault(h.MaterialLotId) > 0
                                                       && (h.IngredientId == f.IngredientId
                                                           || (h.Kind == "COOKED" && sources.GetValueOrDefault(h.IngredientId) == root)))
                            .OrderBy(h => h.ExpiryDate ?? DateTime.MaxValue);
                        foreach (var h in cands)
                        {
                            if (left <= 0) break;
                            decimal ratio = h.IngredientId == f.IngredientId ? 1m : ratios.GetValueOrDefault(f.IngredientId, 1m);
                            decimal take = Math.Round(Math.Min(avail[h.MaterialLotId], left * ratio), 3);
                            if (take <= 0) continue;
                            decimal covers = Math.Round(take / ratio, 3);
                            avail[h.MaterialLotId] -= take;
                            left -= covers;
                            line.ListLot.Add(new KitchenSupplyLotModel
                            {
                                MaterialLotId = h.MaterialLotId, LotNumber = h.LotNumber, IngredientId = h.IngredientId, IngredientName = h.IngredientName, ProcessState = h.ProcessState,
                                Available = h.Quantity, UnitName = h.UnitName, ExpiryDate = h.ExpiryDate, Ratio = ratio, Suggest = take, Covers = covers,
                            });
                        }
                        if (line.ListLot.Count > 0) st.ListLine.Add(line);
                    }
                }
                if (st.Done || st.ListLine.Count > 0) supply.Add(st);
            }

            // ---- Cuối ngày
            bool countDone = await db.StockCount.AsNoTracking().AnyAsync(c => !c.IsDeleted && c.WarehouseId == warehouseId && c.CountType == DailyCount
                && c.CountDate >= today && c.CountDate < today.AddDays(1) && (c.Status == StockCountStatus.PendingApproval || c.Status == StockCountStatus.Posted));

            var hot = holding.Where(h => h.HoldState is "OVERDUE" or "SOON").ToList();
            var stages = new List<KitchenStoreStageModel>
            {
                new() { Code = StageReceive, Name = "Nhận dư", Description = "Bếp nộp lại cuối ca", Total = returns.Sum(r => r.ListBatch.Count), Done = returns.Sum(r => r.ListBatch.Count(x => x.Done)) },
                new() { Code = StageSupply, Name = "Cấp cho mẻ", Description = "Dùng hàng dư trước", Total = supply.Count, Done = supply.Count(s => s.Done) },
                new() { Code = StageHold, Name = "Hạn giữ", Description = "Sắp hết / quá hạn", Total = hot.Count, Done = hot.Count(h => h.DisposalPending) },
                new() { Code = StageEnd, Name = "Cuối ngày", Description = "Kiểm kê kho bảo quản", Total = holding.Count > 0 || countDone ? 1 : 0, Done = countDone ? 1 : 0 },
            };
            return new DayData(stages, holding, returns, supply, countDone, warehouseId);
        }

        private async Task<List<Guid>> DoneBatchIdsAsync(List<Guid> batchIds)
        {
            var db = unitOfWork.DbContext;
            if (batchIds.Count == 0) return [];
            var tx = await db.InventoryTransaction.AsNoTracking()
                .Where(t => !t.IsDeleted && t.ReferenceId != null && batchIds.Contains(t.ReferenceId.Value)
                            && (t.ReferenceType == InventoryReferenceType.KitchenReturn || t.ReferenceType == InventoryReferenceType.KitchenLeftover))
                .Select(t => t.ReferenceId!.Value).Distinct().ToListAsync();
            var none = await db.AuditChange.AsNoTracking().Where(a => !a.IsDeleted && a.Action == ActionNoLeftover && a.IdChange != null && batchIds.Contains(a.IdChange.Value))
                .Select(a => a.IdChange!.Value).Distinct().ToListAsync();
            return [.. tx.Union(none)];
        }

        /// <summary>Giá xuất TB (theo lô đã xuất) của nguyên liệu cho lệnh; chưa có thì giá lô gần nhất.</summary>
        /// <summary>KHO-2.5: Kho đã xuất lô này cho lệnh (phiếu xuất) → nơi trả nguyên bao về; không thấy → Kho (không phải kho bảo quản) đầu tiên cùng phạm vi.</summary>
        private async Task<Guid?> MainWarehouseOfAsync(Guid productionOrderId, Guid lotId, Guid kitchenId)
        {
            var db = unitOfWork.DbContext;
            Guid? issued = await (from i in db.MaterialIssue.AsNoTracking()
                                  join ln in db.MaterialIssueLine.AsNoTracking() on i.Id equals ln.MaterialIssueId
                                  join w in db.Warehouse.AsNoTracking() on i.WarehouseId equals w.Id
                                  // KHO-2.6: chỉ nhận kho đã xuất là Kho (không phải kho bảo quản) – dữ liệu xuất từ kho loại KITCHEN → dùng kho Kho mặc định.
                                  where i.ProductionOrderId == productionOrderId && !i.IsDeleted && !ln.IsDeleted && (ln.MaterialLotId ?? ln.LotId) == lotId && i.WarehouseId != kitchenId
                                        && !w.IsDeleted && (w.WarehouseType == null || w.WarehouseType != WarehouseTodayService.KitchenStoreType)
                                  orderby i.CreatedDate descending
                                  select (Guid?)i.WarehouseId).FirstOrDefaultAsync();
            if (issued != null)
            {
                return issued;
            }
            var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, currentActor.RequireActor().UserId);
            return await WarehouseScope.Apply(db.Warehouse.AsNoTracking().Where(w => !w.IsDeleted && w.Id != kitchenId && (w.WarehouseType == null || w.WarehouseType != WarehouseTodayService.KitchenStoreType)), allowed, w => w.Id)
                .OrderBy(w => w.Name).Select(w => (Guid?)w.Id).FirstOrDefaultAsync();
        }

        private async Task<decimal?> IssueCostAsync(Guid productionOrderId, Guid ingredientId)
        {
            var db = unitOfWork.DbContext;
            var rows = await (from i in db.MaterialIssue.AsNoTracking()
                              join ln in db.MaterialIssueLine.AsNoTracking() on i.Id equals ln.MaterialIssueId
                              join m in db.MaterialLot.AsNoTracking() on (ln.MaterialLotId ?? ln.LotId) equals m.Id
                              where i.ProductionOrderId == productionOrderId && !i.IsDeleted && !ln.IsDeleted && ln.IngredientId == ingredientId && m.UnitCost != null
                              select new { ln.Quantity, Cost = m.UnitCost!.Value }).ToListAsync();
            decimal qty = rows.Sum(r => r.Quantity);
            if (qty > 0)
            {
                return Math.Round(rows.Sum(r => r.Quantity * r.Cost) / qty, 2);
            }
            return await db.MaterialLot.AsNoTracking().Where(m => !m.IsDeleted && m.IngredientId == ingredientId && m.UnitCost != null)
                .OrderByDescending(m => m.ReceivedDate).Select(m => m.UnitCost).FirstOrDefaultAsync();
        }

        /// <summary>Giờ giữ: mã → mã gốc → mặc định Prep (DefaultHoldHoursCooked / Prepped).</summary>
        private async Task<int> HoldHoursAsync(Ingredient ing, bool cooked)
        {
            if (ing.KitchenHoldHours is { } h && h > 0) return h;
            if (ing.SourceIngredientId is { } rid)
            {
                var rootHold = await unitOfWork.DbContext.Ingredient.AsNoTracking().Where(i => i.Id == rid).Select(i => i.KitchenHoldHours).FirstOrDefaultAsync();
                if (rootHold is { } rh && rh > 0) return rh;
            }
            return cooked ? _rules.Prep.DefaultHoldHoursCooked : _rules.Prep.DefaultHoldHoursPrepped;
        }

        private async Task<MaterialLot> NewLotAsync(Guid ingredientId, DateTime now, int holdHours, decimal? unitCost, string note)
        {
            string lotNumber = await documentNumberService.NextAsync(DocumentKind.MaterialLot, now.Date, LotSuffix);
            var lot = new MaterialLot
            {
                Id = Guid.NewGuid(), LotNumber = lotNumber, LotNo = lotNumber, IngredientId = ingredientId, ManufactureDate = now, ReceivedDate = now,
                ExpiryDate = now.AddHours(holdHours), UnitCost = unitCost, QcStatus = LotQcStatus.Dat, QualityStatus = LotQcStatus.Dat, Status = MaterialLotStatus.Available,
                Note = Trim(note, 1000),
            };
            unitOfWork.MaterialLotRepository.Add(lot);
            return lot;
        }

        // ================================================================== thẻ việc
        private static List<MyTaskModel> ToTasks(DayData d, Rights rights)
        {
            var list = new List<MyTaskModel>();
            if (rights.Receive)
            {
                foreach (var r in d.Returns.Where(r => !r.Done))
                {
                    int open = r.ListBatch.Count(b => !b.Done);
                    list.Add(Task("KS_RECEIVE", $"Nhận dư {r.ShiftName}", $"{open} mẻ đã nấu xong chờ nhận dư · " + string.Join(", ", r.ListBatch.Where(b => !b.Done).Take(3).Select(b => b.DishName)),
                        MyTaskUrgency.Normal, r.At, "KS_RECEIVE", "Nhận dư", new() { ["key"] = r.Key, ["warehouseId"] = d.WarehouseId.ToString() }));
                }
            }
            if (rights.Supply)
            {
                foreach (var s in d.Supply.Where(s => !s.Done))
                {
                    list.Add(Task("KS_SUPPLY", $"Cấp {s.ListLine.Count} mặt hàng cho mẻ {s.BatchNumber}", $"{s.DishName} · dùng hàng dư trước – " + string.Join(", ", s.ListLine.Take(3).Select(l => l.IngredientName)),
                        MyTaskUrgency.Normal, s.At, "KS_SUPPLY", "Cấp cho mẻ", new() { ["batchId"] = s.ProductionBatchId.ToString(), ["warehouseId"] = d.WarehouseId.ToString() }));
                }
            }
            var overdue = d.Holding.Where(h => h.HoldState == "OVERDUE" && !h.DisposalPending).ToList();
            if (overdue.Count > 0 && rights.Dispose)
            {
                list.Add(Task("KS_OVERDUE", $"{overdue.Count} lô quá hạn giữ – đề xuất hủy", string.Join(" · ", overdue.Take(3).Select(h => $"{h.IngredientName} {Num(h.Quantity)} {h.UnitName}")),
                    MyTaskUrgency.High, null, "KS_DISPOSE", "Đề xuất hủy", new() { ["warehouseId"] = d.WarehouseId.ToString() }));
            }
            var soon = d.Holding.Where(h => h.HoldState == "SOON").ToList();
            if (soon.Count > 0 && (rights.Supply || rights.Dispose))
            {
                list.Add(Task("KS_SOON", $"{soon.Count} lô sắp hết hạn giữ – dùng trước", string.Join(" · ", soon.Take(3).Select(h => $"{h.IngredientName} ({h.HoldText})")),
                    MyTaskUrgency.Normal, soon.Min(h => h.ExpiryDate), "OPEN", "Xem", []));
            }
            return [.. list.OrderBy(t => MyTaskUrgency.Rank(t.Urgency)).ThenBy(t => t.DueAt ?? DateTime.MaxValue).ThenBy(t => t.Title)];
        }

        private static MyTaskModel Task(string kind, string title, string? description, string urgency, DateTime? due, string action, string label, Dictionary<string, string> p) => new()
        {
            Source = MyTaskService.SourceWarehouse, SourceName = "Kho bảo quản", Kind = kind, Title = title, Description = description, Urgency = urgency, DueAt = due,
            ObjectType = "KSTORE", ActionCode = action, ActionLabel = label, ActionParams = p, Link = "#/scm-today?tab=" + (kind == "KS_SUPPLY" ? "out" : "keep"), CanAct = true, // KHO-5.2 (D-188 q): tab của Việc kho hôm nay
        };

        private static MyTaskModel? DisposalTask(List<StockDisposalItemModel> waiting) => waiting.Count == 0 ? null : new MyTaskModel
        {
            Source = MyTaskService.SourceWarehouse, SourceName = "Kho bảo quản", Kind = "KS_DISPOSE_CONFIRM", Title = $"Đã duyệt hủy {waiting.Count} mục – xác nhận đã hủy",
            Description = string.Join(" · ", waiting.Take(3).Select(w => $"{w.IngredientName} {Num(w.Quantity)} {w.UnitName}")), Urgency = MyTaskUrgency.High, ObjectType = "DISPOSAL",
            ActionCode = "DISPOSE_CONFIRM", ActionLabel = "Xác nhận hủy", Link = "#/scm-inv-balance?dispose=1", CanAct = true,
        };

        private static string Ago(TimeSpan t) => t.TotalHours >= 1 ? $"{Math.Floor(t.TotalHours):0} giờ {t.Minutes} phút" : $"{Math.Max(0, t.Minutes)} phút";

        private static string Num(decimal v) => v.ToString(v == Math.Round(v) ? "#,##0" : "#,##0.###", Vi);

        private static string Trim(string s, int max) => s.Length <= max ? s : s[..max];
    }
}
