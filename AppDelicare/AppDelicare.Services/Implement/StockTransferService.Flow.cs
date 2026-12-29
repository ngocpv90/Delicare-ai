#nullable enable
using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHO-2.5 (D-164 f, l – GAP-SCB-08): phiếu chuyển kho 2 bước, phạm vi nhà máy (<see cref="WarehouseScope"/>).
    /// <list type="bullet">
    /// <item>Nháp: kho đi soạn – quét tem (<see cref="SaveLine"/>) hoặc chọn nguyên liệu; lô trống = chọn FEFO lúc xuất.</item>
    /// <item><see cref="Ship"/> (Xuất chuyển): TRANSFER_OUT khỏi kho đi theo lô (giữ lô / hạn / giá vốn); hàng "Đang chuyển" không thuộc kho nào → không xuất được.</item>
    /// <item><see cref="Receive"/> (Nhận chuyển): kho đến cân – TRANSFER_IN số nhận (cùng lô, tem cũ dùng tiếp); thiếu → TRANSFER_IN đủ số xuất + WASTE phần chênh
    /// "Hao hụt vận chuyển" (có tiền theo giá lô, vào báo cáo hao hụt). Nhận nhiều hơn số xuất → chặn (PROPOSED – BA/PO CONFIRM: cân lệch dương ghi điều chỉnh riêng).</item>
    /// <item><see cref="Cancel"/>: Nháp → Hủy; Đang chuyển → Hủy, hàng về lại kho đi (TRANSFER_IN đúng vị trí đã xuất).</item>
    /// </list>
    /// Cùng nhà máy vẫn 2 bước vì 2 người chịu trách nhiệm (kho bảo quản trả nguyên bao → Kho "Nhận lại").
    /// </summary>
    public partial class StockTransferService
    {
        public const string ScreenId = "scm-transfer";
        public const string KindReturn = "RETURN", KindTransfer = "TRANSFER";
        private const string KitchenType = WarehouseTodayService.KitchenStoreType;
        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

        // ================================================================== đọc
        public async Task<IResults<StockTransferListModel>> GetList(StockTransferListRequest request)
        {
            try
            {
                Guid userId = _currentActor.RequireActor().UserId;
                var db = _unitOfWork.DbContext;
                var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
                var q = db.StockTransfer.AsNoTracking().Where(t => !t.IsDeleted);
                if (allowed != null)
                {
                    var ids = allowed.ToList();
                    q = q.Where(t => ids.Contains(t.FromWarehouseId) || ids.Contains(t.ToWarehouseId));
                }
                if (!string.IsNullOrWhiteSpace(request.Status))
                {
                    q = q.Where(t => t.Status == request.Status);
                }
                if (request.WarehouseId is { } wid)
                {
                    q = q.Where(t => t.FromWarehouseId == wid || t.ToWarehouseId == wid);
                }
                if (request.FromDate is { } fd)
                {
                    q = q.Where(t => t.CreatedDate >= fd.Date);
                }
                if (request.ToDate is { } td)
                {
                    DateTime end = td.Date.AddDays(1);
                    q = q.Where(t => t.CreatedDate < end);
                }
                if (!string.IsNullOrWhiteSpace(request.SearchText))
                {
                    string s = request.SearchText.Trim();
                    q = q.Where(t => (t.TransferNumber != null && t.TransferNumber.Contains(s)) || (t.Note != null && t.Note.Contains(s))
                        || db.StockTransferLine.Any(l => l.StockTransferId == t.Id && !l.IsDeleted && db.Ingredient.Any(i => i.Id == l.IngredientId && i.Name != null && i.Name.Contains(s))));
                }
                int total = await q.CountAsync();
                int page = Math.Max(1, request.Page), size = Math.Clamp(request.PageSize, 1, 500);
                // Đang chuyển lên đầu (việc cần làm), rồi Nháp, rồi mới nhất.
                var rows = await q.OrderBy(t => t.Status == StockTransferStatus.InTransit ? 0 : t.Status == StockTransferStatus.Draft ? 1 : 2)
                    .ThenByDescending(t => t.CreatedDate).Skip((page - 1) * size).Take(size).ToListAsync();
                var list = await ToModelsAsync(rows, userId, allowed);
                int i = 0;
                list.ForEach(x => { x.STT = (page - 1) * size + ++i; x.TotalRow = total; });
                return new Results<StockTransferListModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = total };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetList: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<StockTransferDetailModel>> GetDetail(Guid id)
        {
            try
            {
                Guid userId = _currentActor.RequireActor().UserId;
                var db = _unitOfWork.DbContext;
                var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
                var t = await db.StockTransfer.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
                if (t == null || (allowed != null && !allowed.Contains(t.FromWarehouseId) && !allowed.Contains(t.ToWarehouseId)))
                {
                    return Result<StockTransferDetailModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var head = (await ToModelsAsync([t], userId, allowed))[0];
                var detail = new StockTransferDetailModel();
                foreach (var p in typeof(StockTransferListModel).GetProperties().Where(p => p.CanWrite))
                {
                    p.SetValue(detail, p.GetValue(head));
                }
                detail.ListLine = await LinesAsync(t);
                return Result<StockTransferDetailModel>.Success(detail, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDetail: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResults<StockTransferWarehouseModel>> GetWarehouses()
        {
            try
            {
                Guid userId = _currentActor.RequireActor().UserId;
                var db = _unitOfWork.DbContext;
                var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
                var list = (await db.Warehouse.AsNoTracking().Where(w => !w.IsDeleted && (w.Status == null || w.Status == "Active")).OrderBy(w => w.Name)
                        .Select(w => new { w.Id, w.Code, w.Name, w.WarehouseType }).ToListAsync())
                    .Select(w => new StockTransferWarehouseModel { Id = w.Id, Code = w.Code, Name = w.Name, WarehouseType = w.WarehouseType, InScope = allowed == null || allowed.Contains(w.Id) })
                    .ToList();
                return new Results<StockTransferWarehouseModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = list.Count };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWarehouses: ", ex.ToString()));
                throw;
            }
        }

        // ================================================================== ghi
        public async Task<IResult<Guid>> Create(StockTransferCreateRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                Guid userId = _currentActor.RequireActor().UserId;
                var (id, number, error) = await CreateCoreAsync(request.FromWarehouseId, request.ToWarehouseId, request.Note, request.ListLine ?? [], userId, checkScope: true);
                string message = string.Format(ConstantHelper.Message.TransferCreated, number);
                if (error == null && request.Ship)
                {
                    (error, message) = await ShipCoreAsync(id, userId);
                }
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<Guid>.Fail(error);
                }
                _unitOfWork.CommitTransaction();
                return Result<Guid>.Success(id, message);
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                return Result<Guid>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Create: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        public async Task<IResult<Guid>> SaveLine(StockTransferLineSaveRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                Guid userId = _currentActor.RequireActor().UserId;
                var db = _unitOfWork.DbContext;
                await DbLocks.DocumentAsync(db, "StockTransfer", request.Id);
                var (t, error) = await LoadForEditAsync(request.Id, userId);
                Guid lineId = Guid.Empty;
                if (error == null)
                {
                    (lineId, error) = await SaveLineCoreAsync(t!, request);
                }
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<Guid>.Fail(error);
                }
                _unitOfWork.CommitTransaction();
                return Result<Guid>.Success(lineId, ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveLine: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        public async Task<IResult<bool>> DeleteLine(Guid lineId)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                Guid userId = _currentActor.RequireActor().UserId;
                var db = _unitOfWork.DbContext;
                var line = await db.StockTransferLine.FirstOrDefaultAsync(l => l.Id == lineId && !l.IsDeleted);
                string? error = line == null ? ConstantHelper.Message.RecordNotFoundMessage : null;
                if (error == null)
                {
                    await DbLocks.DocumentAsync(db, "StockTransfer", line!.StockTransferId);
                    (_, error) = await LoadForEditAsync(line.StockTransferId, userId);
                }
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(error);
                }
                _unitOfWork.StockTransferLineRepository.Update(line!);
                await _unitOfWork.StockTransferLineRepository.CommitAsync(ConstantHelper.TypeSave.Delete);
                _unitOfWork.CommitTransaction();
                return Result<bool>.Success(true, ConstantHelper.Message.DeleteSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DeleteLine: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        public async Task<IResult<bool>> Ship(Guid id)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                Guid userId = _currentActor.RequireActor().UserId;
                var (_, error) = await LoadForEditAsync(id, userId);
                string message = string.Empty;
                if (error == null)
                {
                    (error, message) = await ShipCoreAsync(id, userId);
                }
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(error);
                }
                _unitOfWork.CommitTransaction();
                return Result<bool>.Success(true, message);
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                return Result<bool>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Ship: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        public async Task<IResult<bool>> Receive(StockTransferReceiveRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                Guid userId = _currentActor.RequireActor().UserId;
                var db = _unitOfWork.DbContext;
                await DbLocks.DocumentAsync(db, "StockTransfer", request.Id);
                var t = await db.StockTransfer.FirstOrDefaultAsync(x => x.Id == request.Id && !x.IsDeleted);
                string? error = t == null ? ConstantHelper.Message.RecordNotFoundMessage
                    : t.Status != StockTransferStatus.InTransit ? string.Format(ConstantHelper.Message.TransferNotInTransit, t.TransferNumber)
                    : await ScopeErrorAsync(t.ToWarehouseId, userId);
                var lines = error == null ? await db.StockTransferLine.Where(l => l.StockTransferId == t!.Id && !l.IsDeleted).ToListAsync() : [];
                var input = (request.ListLine ?? []).GroupBy(l => l.LineId).ToDictionary(g => g.Key, g => g.Last().ReceivedQuantity);
                var ingredients = await db.Ingredient.AsNoTracking().Where(i => lines.Select(l => l.IngredientId).Contains(i.Id)).ToDictionaryAsync(i => i.Id);
                foreach (var l in lines)
                {
                    decimal got = input.TryGetValue(l.Id, out var q) ? q : l.ShippedQuantity;
                    if (error == null && got < 0)
                    {
                        error = ConstantHelper.Message.KitchenStoreQtyInvalid;
                    }
                    if (error == null && got > l.ShippedQuantity)
                    {
                        error = string.Format(ConstantHelper.Message.TransferReceiveTooMuch, ingredients.GetValueOrDefault(l.IngredientId)?.Name, Num(got), Num(l.ShippedQuantity));
                    }
                    l.ReceivedQuantity = got;
                }
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(error);
                }
                DateTime now = _clock.Now;
                string number = t!.TransferNumber ?? string.Empty;
                int lossLines = 0;
                var lots = await db.MaterialLot.AsNoTracking().Where(m => lines.Select(l => l.LotId).Contains(m.Id)).ToDictionaryAsync(m => m.Id);
                foreach (var l in lines.Where(l => l.ShippedQuantity > 0))
                {
                    var ing = ingredients[l.IngredientId];
                    var (unitId, unitError) = await InventoryLotRules.ResolveUnitAsync(db, t.ToWarehouseId, null, ing, l.LotId, l.UnitOfMeasureId);
                    if (unitError != null)
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<bool>.Fail($"{ing.Name}: {unitError}");
                    }
                    decimal? cost = l.LotId is { } lid && lots.TryGetValue(lid, out var lot) ? lot.UnitCost : null;
                    // Cộng đủ số đã xuất rồi ghi hao hụt phần chênh → sổ kho có dòng "Hao hụt vận chuyển" riêng (có tiền), tồn cuối = số nhận.
                    await _ledger.PostAsync(new InventoryPostRequest
                    {
                        TransactionType = "TRANSFER_IN", TransactionNumber = number, TransactionDate = now, WarehouseId = t.ToWarehouseId, IngredientId = l.IngredientId,
                        MaterialLotId = l.LotId, UnitId = unitId, QuantityIn = l.ShippedQuantity, UnitCost = cost,
                        ReferenceType = InventoryReferenceType.StockTransfer, ReferenceId = t.Id, Note = $"Nhận chuyển {number}",
                    });
                    decimal loss = l.ShippedQuantity - (l.ReceivedQuantity ?? l.ShippedQuantity);
                    if (loss > 0)
                    {
                        lossLines++;
                        await _ledger.PostAsync(new InventoryPostRequest
                        {
                            TransactionType = "WASTE", TransactionNumber = number, TransactionDate = now, WarehouseId = t.ToWarehouseId, IngredientId = l.IngredientId,
                            MaterialLotId = l.LotId, UnitId = unitId, QuantityOut = loss, UnitCost = cost,
                            ReferenceType = InventoryReferenceType.StockTransfer, ReferenceId = t.Id, Reason = $"Hao hụt vận chuyển {number}", Note = $"Hao hụt vận chuyển {number}",
                        });
                    }
                    _unitOfWork.StockTransferLineRepository.Update(l);
                }
                t.Status = StockTransferStatus.Received;
                t.ReceivedAt = now;
                t.ReceivedBy = userId;
                if (!string.IsNullOrWhiteSpace(request.Note))
                {
                    t.Note = Trim(string.Join(" · ", new[] { t.Note, "Nhận: " + request.Note.Trim() }.Where(s => !string.IsNullOrWhiteSpace(s))), 1000);
                }
                _unitOfWork.StockTransferRepository.Update(t);
                await _unitOfWork.StockTransferRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<bool>.Success(true, lossLines > 0 ? string.Format(ConstantHelper.Message.TransferReceivedLoss, number, lossLines) : string.Format(ConstantHelper.Message.TransferReceived, number));
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                return Result<bool>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Receive: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        public async Task<IResult<bool>> Cancel(StockTransferCancelRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                Guid userId = _currentActor.RequireActor().UserId;
                var db = _unitOfWork.DbContext;
                await DbLocks.DocumentAsync(db, "StockTransfer", request.Id);
                var t = await db.StockTransfer.FirstOrDefaultAsync(x => x.Id == request.Id && !x.IsDeleted);
                string reason = request.Reason?.Trim() ?? string.Empty;
                string? error = t == null ? ConstantHelper.Message.RecordNotFoundMessage
                    : t.Status is not (StockTransferStatus.Draft or StockTransferStatus.InTransit) ? string.Format(ConstantHelper.Message.TransferNotDraft, t.TransferNumber)
                    : t.Status == StockTransferStatus.InTransit && reason.Length < 3 ? ConstantHelper.Message.ReasonRequired
                    : await ScopeErrorAsync(t.FromWarehouseId, userId);
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(error);
                }
                if (t!.Status == StockTransferStatus.InTransit)
                {
                    // Hàng đang chuyển về lại đúng vị trí đã xuất.
                    var outs = await db.InventoryTransaction.AsNoTracking()
                        .Where(x => !x.IsDeleted && x.ReferenceType == InventoryReferenceType.StockTransfer && x.ReferenceId == t.Id && x.TransactionType == "TRANSFER_OUT")
                        .ToListAsync();
                    foreach (var o in outs)
                    {
                        await _ledger.PostAsync(new InventoryPostRequest
                        {
                            TransactionType = "TRANSFER_IN", TransactionNumber = t.TransferNumber, TransactionDate = _clock.Now, WarehouseId = o.WarehouseId,
                            StorageLocationId = o.StorageLocationId, IngredientId = o.IngredientId, MaterialLotId = o.MaterialLotId ?? o.LotId, UnitId = o.UnitId,
                            QuantityIn = o.QuantityOut, UnitCost = o.UnitCost, ReferenceType = InventoryReferenceType.StockTransfer, ReferenceId = t.Id,
                            Reason = "Hủy phiếu chuyển: " + reason, Note = $"Hủy {t.TransferNumber} – hàng về lại kho đi",
                        });
                    }
                }
                t.Status = StockTransferStatus.Cancelled;
                if (reason.Length > 0)
                {
                    t.Note = Trim(string.Join(" · ", new[] { t.Note, "Hủy: " + reason }.Where(s => !string.IsNullOrWhiteSpace(s))), 1000);
                }
                _unitOfWork.StockTransferRepository.Update(t);
                await _unitOfWork.StockTransferRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<bool>.Success(true, string.Format(ConstantHelper.Message.TransferCancelled, t.TransferNumber));
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                return Result<bool>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Cancel: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>
        /// Tạo + xuất chuyển trong transaction của nghiệp vụ gọi (không mở / commit transaction) – vd kho bảo quản nhận dư hàng nguyên bao chọn "Trả về Kho".
        /// Người gọi đã kiểm quyền / phạm vi của nghiệp vụ mình. Lỗi → <see cref="BusinessRuleException"/>.
        /// </summary>
        public async Task<(Guid Id, string Number)> CreateShippedAsync(Guid fromWarehouseId, Guid toWarehouseId, IReadOnlyList<StockTransferShipLine> lines, string? note)
        {
            Guid userId = _currentActor.RequireActor().UserId;
            var input = lines.Select(l => new StockTransferLineInput { IngredientId = l.IngredientId, LotId = l.LotId, Quantity = l.Quantity, UnitId = l.UnitId, Note = l.Note }).ToList();
            var (id, number, error) = await CreateCoreAsync(fromWarehouseId, toWarehouseId, note, input, userId, checkScope: false);
            if (error == null)
            {
                (error, _) = await ShipCoreAsync(id, userId);
            }
            if (error != null)
            {
                throw new BusinessRuleException(400, "VALIDATION_FAILED", error);
            }
            return (id, number);
        }

        /// <summary>
        /// Thẻ việc "Nhận chuyển" / "Nhận lại" cho kho đến (Kho hôm nay: <paramref name="kitchen"/> = false; Kho bảo quản hôm nay: true).
        /// Chỉ khi có quyền Sửa màn Chuyển kho; kho đến trong phạm vi nhà máy. <paramref name="warehouseId"/> = chỉ kho đang chọn.
        /// </summary>
        public async Task<List<MyTaskModel>> IncomingTasksAsync(Guid userId, UserPermissions perms, bool kitchen, Guid? warehouseId = null)
        {
            if (!_permissionService.IsAllowed(perms, ScreenId, PermissionAction.Edit))
            {
                return [];
            }
            var db = _unitOfWork.DbContext;
            var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
            var rows = await (from t in db.StockTransfer.AsNoTracking()
                              join w in db.Warehouse.AsNoTracking() on t.ToWarehouseId equals w.Id
                              join f in db.Warehouse.AsNoTracking() on t.FromWarehouseId equals f.Id
                              where !t.IsDeleted && t.Status == StockTransferStatus.InTransit
                              select new { t.Id, t.TransferNumber, t.ToWarehouseId, t.ShippedAt, ToType = w.WarehouseType, FromName = f.Name, FromType = f.WarehouseType }).ToListAsync();
            rows = [.. rows.Where(r => (allowed == null || allowed.Contains(r.ToWarehouseId)) && (warehouseId == null || r.ToWarehouseId == warehouseId)
                && string.Equals(r.ToType, KitchenType, StringComparison.OrdinalIgnoreCase) == kitchen)];
            if (rows.Count == 0)
            {
                return [];
            }
            var ids = rows.Select(r => r.Id).ToList();
            var items = await (from l in db.StockTransferLine.AsNoTracking()
                               join i in db.Ingredient.AsNoTracking() on l.IngredientId equals i.Id
                               where ids.Contains(l.StockTransferId) && !l.IsDeleted
                               select new { l.StockTransferId, i.Name }).ToListAsync();
            DateTime now = _clock.Now;
            return [.. rows.OrderBy(r => r.ShippedAt).Select(r =>
            {
                bool back = string.Equals(r.FromType, KitchenType, StringComparison.OrdinalIgnoreCase) && !kitchen;
                var names = items.Where(x => x.StockTransferId == r.Id).Select(x => x.Name).Distinct().ToList();
                return new MyTaskModel
                {
                    Source = MyTaskService.SourceWarehouse, SourceName = "Kho", Kind = back ? "WH_TRANSFER_BACK" : "WH_TRANSFER_IN",
                    Title = (back ? "Nhận lại " : "Nhận chuyển ") + $"{names.Count} mặt hàng từ {r.FromName}",
                    Description = $"{r.TransferNumber} · " + string.Join(", ", names.Take(3)) + (names.Count > 3 ? "…" : string.Empty),
                    Urgency = r.ShippedAt is { } s && now - s > TimeSpan.FromHours(4) ? MyTaskUrgency.High : MyTaskUrgency.Normal, DueAt = r.ShippedAt,
                    ObjectType = "TRANSFER", ObjectId = r.Id, ObjectNo = r.TransferNumber, ActionCode = "OPEN", ActionLabel = back ? "Nhận lại" : "Nhận chuyển",
                    ActionParams = new() { ["id"] = r.Id.ToString() }, Link = "#/" + ScreenId + "?id=" + r.Id, CanAct = true,
                };
            })];
        }

        // ================================================================== lõi
        private async Task<(Guid Id, string Number, string? Error)> CreateCoreAsync(Guid fromId, Guid toId, string? note, List<StockTransferLineInput> lines, Guid userId, bool checkScope)
        {
            var db = _unitOfWork.DbContext;
            if (fromId == toId)
            {
                return (Guid.Empty, string.Empty, ConstantHelper.Message.TransferSameWarehouse);
            }
            var whs = await db.Warehouse.AsNoTracking().Where(w => (w.Id == fromId || w.Id == toId) && !w.IsDeleted).Select(w => w.Id).ToListAsync();
            if (whs.Count != 2)
            {
                return (Guid.Empty, string.Empty, ConstantHelper.Message.RecordNotFoundMessage);
            }
            if (checkScope && await ScopeErrorAsync(fromId, userId) is { } scopeError)
            {
                return (Guid.Empty, string.Empty, scopeError);
            }
            string number = await _documentNumberService.NextAsync(DocumentKind.StockTransfer, _clock.Today);
            var t = new StockTransfer
            {
                Id = Guid.NewGuid(), TransferNumber = number, FromWarehouseId = fromId, ToWarehouseId = toId, Status = StockTransferStatus.Draft,
                Note = string.IsNullOrWhiteSpace(note) ? null : Trim(note.Trim(), 1000),
            };
            _unitOfWork.StockTransferRepository.Add(t);
            await _unitOfWork.StockTransferRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
            foreach (var l in lines.Where(l => l.Quantity != 0))
            {
                var (_, error) = await SaveLineCoreAsync(t, new StockTransferLineSaveRequest { Id = t.Id, IngredientId = l.IngredientId, LotId = l.LotId, Quantity = l.Quantity, Note = l.Note }, l.UnitId);
                if (error != null)
                {
                    return (Guid.Empty, number, error);
                }
            }
            return (t.Id, number, null);
        }

        private async Task<(Guid LineId, string? Error)> SaveLineCoreAsync(StockTransfer t, StockTransferLineSaveRequest r, Guid? unitId = null)
        {
            var db = _unitOfWork.DbContext;
            StockTransferLine? line = null;
            if (r.LineId is { } lineId)
            {
                line = await db.StockTransferLine.FirstOrDefaultAsync(l => l.Id == lineId && l.StockTransferId == t.Id && !l.IsDeleted);
                if (line == null)
                {
                    return (Guid.Empty, ConstantHelper.Message.RecordNotFoundMessage);
                }
            }
            Guid? lotId = line?.LotId ?? r.LotId;
            Guid ingredientId = line?.IngredientId ?? r.IngredientId ?? Guid.Empty;
            MaterialLot? lot = null;
            if (line == null && !string.IsNullOrWhiteSpace(r.Code))
            {
                lot = await LotCodeRules.FindAsync(db, r.Code);
                if (lot == null)
                {
                    return (Guid.Empty, $"Không tìm thấy lô \"{LotCodeRules.Parse(r.Code) ?? r.Code.Trim()}\"");
                }
                lotId = lot.Id;
                ingredientId = lot.IngredientId;
            }
            else if (lotId is { } lid)
            {
                lot = await db.MaterialLot.AsNoTracking().FirstOrDefaultAsync(m => m.Id == lid && !m.IsDeleted);
                if (lot == null)
                {
                    return (Guid.Empty, ConstantHelper.Message.RecordNotFoundMessage);
                }
                if (ingredientId != Guid.Empty && lot.IngredientId != ingredientId)
                {
                    return (Guid.Empty, ConstantHelper.Message.TransferLotWrongIngredient);
                }
                ingredientId = lot.IngredientId;
            }
            var ing = await db.Ingredient.AsNoTracking().FirstOrDefaultAsync(i => i.Id == ingredientId && !i.IsDeleted);
            if (ing == null)
            {
                return (Guid.Empty, ConstantHelper.Message.RecordNotFoundMessage);
            }
            var balances = await db.InventoryBalance.AsNoTracking()
                .Where(b => !b.IsDeleted && b.WarehouseId == t.FromWarehouseId && b.IngredientId == ing.Id && (lotId == null || b.MaterialLotId == lotId))
                .Select(b => new { b.AvailableQuantity, b.UnitId }).ToListAsync();
            // KHO-3 (D-182 a): FULL – hàng thô cần sơ chế là "Đang nhập – sơ chế", chưa chuyển được (chỉ hàng đã nhập kho sau sơ chế).
            if (_rules.Prep.IsFull && (await InventoryLotRules.IntakeIngredientIdsAsync(db, [ing.Id])).Contains(ing.Id))
            {
                return (Guid.Empty, string.Format(ConstantHelper.Message.IntakeNotAvailable, ing.Name));
            }
            decimal available = balances.Sum(b => b.AvailableQuantity);
            if (lot != null && InventoryLotRules.BlockReason(lot, _clock.Today) is { } block)
            {
                return (Guid.Empty, block);
            }
            decimal qty = r.Quantity ?? (lotId != null ? available : 0);
            if (lotId != null && available <= 0)
            {
                return (Guid.Empty, string.Format(ConstantHelper.Message.TransferLotNotInWarehouse, lot != null ? LotCodeRules.LotNumberOf(lot) : string.Empty));
            }
            if (qty <= 0)
            {
                return (Guid.Empty, ConstantHelper.Message.QuantityPositive);
            }
            if (qty > available)
            {
                return (Guid.Empty, string.Format(ConstantHelper.Message.InsufficientAvailable, ing.Name, Num(available), Num(qty)));
            }
            // Quét lại cùng lô → cập nhật số lượng của dòng đó (không cộng dồn).
            line ??= lotId != null ? await db.StockTransferLine.FirstOrDefaultAsync(l => l.StockTransferId == t.Id && !l.IsDeleted && l.LotId == lotId) : null;
            if (line == null)
            {
                line = new StockTransferLine
                {
                    Id = Guid.NewGuid(), StockTransferId = t.Id, IngredientId = ing.Id, LotId = lotId, ShippedQuantity = qty,
                    UnitOfMeasureId = unitId ?? balances.FirstOrDefault()?.UnitId ?? ing.BaseUnitId ?? ing.BaseUomId, Note = r.Note,
                };
                _unitOfWork.StockTransferLineRepository.Add(line);
                await _unitOfWork.StockTransferLineRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
            }
            else
            {
                line.ShippedQuantity = qty;
                if (r.Note != null)
                {
                    line.Note = r.Note;
                }
                _unitOfWork.StockTransferLineRepository.Update(line);
                await _unitOfWork.StockTransferLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            }
            return (line.Id, null);
        }

        /// <summary>Xuất chuyển: dòng không lô → tách theo lô FEFO; mỗi lô trừ trên các vị trí (nhiều khả dụng trước). Không mở transaction.</summary>
        private async Task<(string? Error, string Message)> ShipCoreAsync(Guid id, Guid userId)
        {
            var db = _unitOfWork.DbContext;
            await DbLocks.DocumentAsync(db, "StockTransfer", id);
            var t = await db.StockTransfer.FirstAsync(x => x.Id == id);
            if (t.Status != StockTransferStatus.Draft)
            {
                return (string.Format(ConstantHelper.Message.TransferNotDraft, t.TransferNumber), string.Empty);
            }
            var lines = await db.StockTransferLine.Where(l => l.StockTransferId == t.Id && !l.IsDeleted && l.ShippedQuantity > 0).ToListAsync();
            if (lines.Count == 0)
            {
                return (ConstantHelper.Message.TransferNoLines, string.Empty);
            }
            DateTime now = _clock.Now, today = _clock.Today;
            string number = t.TransferNumber ?? string.Empty;
            var ingredients = await db.Ingredient.AsNoTracking().Where(i => lines.Select(l => l.IngredientId).Contains(i.Id)).ToDictionaryAsync(i => i.Id);
            int shippedLines = 0;
            foreach (var l in lines)
            {
                var ing = ingredients[l.IngredientId];
                // Phân bổ (lô, lượng): có lô → lô đó; không lô → FEFO trên lô xuất được của kho đi.
                var picks = new List<(Guid? LotId, decimal Qty)>();
                if (l.LotId != null)
                {
                    picks.Add((l.LotId, l.ShippedQuantity));
                }
                else
                {
                    bool fefo = await InventoryLotRules.UseFefoAsync(db, t.FromWarehouseId, ing.Id);
                    var rows = await (from b in db.InventoryBalance.AsNoTracking()
                                      join m in db.MaterialLot.AsNoTracking() on b.MaterialLotId equals m.Id into mj
                                      from m in mj.DefaultIfEmpty()
                                      where !b.IsDeleted && b.WarehouseId == t.FromWarehouseId && b.IngredientId == ing.Id && b.AvailableQuantity > 0
                                      select new { b.MaterialLotId, b.AvailableQuantity, Lot = m }).ToListAsync();
                    // KHO-FIX-1 (D-220): phần lô đang sơ chế (phiếu Nháp FULL) không chuyển kho được – trừ khỏi số chọn (hàm chung InventoryLotRules).
                    var inPrep = await InventoryLotRules.InPrepByLotAsync(db, t.FromWarehouseId, [.. rows.Where(r => r.MaterialLotId != null).Select(r => r.MaterialLotId!.Value).Distinct()]);
                    var byLot = rows.Where(r => InventoryLotRules.BlockReason(r.Lot, today) == null)
                        .GroupBy(r => r.MaterialLotId)
                        .Select(g => new InventoryLotBalanceModel
                        {
                            MaterialLotId = g.Key, ExpiryDate = g.First().Lot?.ExpiryDate, ReceivedDate = g.First().Lot?.ReceivedDate, LotNumber = g.First().Lot?.LotNumber,
                            AvailableQuantity = g.Sum(x => x.AvailableQuantity) - (g.Key is { } k ? inPrep.GetValueOrDefault((t.FromWarehouseId, k)) : 0m),
                        })
                        .Where(b => b.AvailableQuantity > 0);
                    decimal remain = l.ShippedQuantity;
                    foreach (var b in InventoryLotRules.OrderForPick(byLot, fefo))
                    {
                        if (remain <= 0)
                        {
                            break;
                        }
                        decimal take = Math.Min(remain, b.AvailableQuantity);
                        picks.Add((b.MaterialLotId, take));
                        remain -= take;
                    }
                    if (remain > 0)
                    {
                        return (string.Format(ConstantHelper.Message.InsufficientAvailable, ing.Name, Num(l.ShippedQuantity - remain), Num(l.ShippedQuantity)), string.Empty);
                    }
                }
                for (int p = 0; p < picks.Count; p++)
                {
                    var (lotId, qty) = picks[p];
                    var lot = lotId is { } lid ? await db.MaterialLot.AsNoTracking().FirstOrDefaultAsync(m => m.Id == lid) : null;
                    if (InventoryLotRules.BlockReason(lot, today) is { } block)
                    {
                        return (block, string.Empty);
                    }
                    var balances = await db.InventoryBalance.AsNoTracking()
                        .Where(b => !b.IsDeleted && b.WarehouseId == t.FromWarehouseId && b.IngredientId == ing.Id && b.MaterialLotId == lotId).ToListAsync();
                    var legs = InventoryLotRules.AllocateOverLocations(balances, qty);
                    if (legs.Count == 0)
                    {
                        return (string.Format(ConstantHelper.Message.InsufficientAvailable, ing.Name, Num(balances.Sum(b => b.AvailableQuantity)), Num(qty)), string.Empty);
                    }
                    foreach (var (loc, unit, take) in legs)
                    {
                        await _ledger.PostAsync(new InventoryPostRequest
                        {
                            TransactionType = "TRANSFER_OUT", TransactionNumber = number, TransactionDate = now, WarehouseId = t.FromWarehouseId, StorageLocationId = loc,
                            IngredientId = ing.Id, MaterialLotId = lotId, UnitId = unit, QuantityOut = take, UnitCost = lot?.UnitCost,
                            ReferenceType = InventoryReferenceType.StockTransfer, ReferenceId = t.Id, Note = $"Xuất chuyển {number}",
                        });
                    }
                    // Dòng không lô: dòng đầu nhận lô đầu, lô sau thành dòng mới (phiếu ghi đúng lô đã đi).
                    if (p == 0)
                    {
                        l.LotId = lotId;
                        l.ShippedQuantity = qty;
                        l.UnitOfMeasureId ??= legs[0].UnitId;
                        _unitOfWork.StockTransferLineRepository.Update(l);
                    }
                    else
                    {
                        _unitOfWork.StockTransferLineRepository.Add(new StockTransferLine
                        {
                            Id = Guid.NewGuid(), StockTransferId = t.Id, IngredientId = ing.Id, LotId = lotId, ShippedQuantity = qty, UnitOfMeasureId = legs[0].UnitId, Note = l.Note,
                        });
                    }
                    shippedLines++;
                }
            }
            t.Status = StockTransferStatus.InTransit;
            t.ShippedAt = now;
            t.ShippedBy = userId;
            _unitOfWork.StockTransferRepository.Update(t);
            await _unitOfWork.StockTransferRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            string toName = await db.Warehouse.AsNoTracking().Where(w => w.Id == t.ToWarehouseId).Select(w => w.Name).FirstOrDefaultAsync() ?? string.Empty;
            return (null, string.Format(ConstantHelper.Message.TransferShipped, number, shippedLines, toName));
        }

        private async Task<(StockTransfer? Transfer, string? Error)> LoadForEditAsync(Guid id, Guid userId)
        {
            var t = await _unitOfWork.DbContext.StockTransfer.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (t == null)
            {
                return (null, ConstantHelper.Message.RecordNotFoundMessage);
            }
            if (t.Status != StockTransferStatus.Draft)
            {
                return (t, string.Format(ConstantHelper.Message.TransferNotDraft, t.TransferNumber));
            }
            return (t, await ScopeErrorAsync(t.FromWarehouseId, userId));
        }

        private async Task<string?> ScopeErrorAsync(Guid warehouseId, Guid userId)
        {
            var db = _unitOfWork.DbContext;
            var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
            if (allowed == null || allowed.Contains(warehouseId))
            {
                return null;
            }
            string? name = await db.Warehouse.AsNoTracking().Where(w => w.Id == warehouseId).Select(w => w.Name).FirstOrDefaultAsync();
            return string.Format(ConstantHelper.Message.TransferWarehouseOutOfScope, name);
        }

        private async Task<List<StockTransferListModel>> ToModelsAsync(List<StockTransfer> rows, Guid userId, HashSet<Guid>? allowed)
        {
            var db = _unitOfWork.DbContext;
            var ids = rows.Select(r => r.Id).ToList();
            var whIds = rows.SelectMany(r => new[] { r.FromWarehouseId, r.ToWarehouseId }).Distinct().ToList();
            var whs = await db.Warehouse.AsNoTracking().Where(w => whIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => new { w.Name, w.WarehouseType });
            var userIds = rows.SelectMany(r => new[] { r.CreatedBy, r.ShippedBy, r.ReceivedBy }).Where(u => u != null).Select(u => u!.Value).Distinct().ToList();
            var names = await (from u in db.User.AsNoTracking()
                               join p in db.Person.AsNoTracking() on u.PersonId equals p.Id into pj
                               from p in pj.DefaultIfEmpty()
                               where userIds.Contains(u.Id)
                               select new { u.Id, Name = p != null ? p.FullName : u.UserName }).ToDictionaryAsync(x => x.Id, x => x.Name);
            var lines = await (from l in db.StockTransferLine.AsNoTracking()
                               join i in db.Ingredient.AsNoTracking() on l.IngredientId equals i.Id
                               join m in db.MaterialLot.AsNoTracking() on l.LotId equals m.Id into mj
                               from m in mj.DefaultIfEmpty()
                               where ids.Contains(l.StockTransferId) && !l.IsDeleted
                               select new { l.StockTransferId, i.Name, l.ShippedQuantity, l.ReceivedQuantity, Cost = m != null ? m.UnitCost : null }).ToListAsync();
            var perms = await _permissionService.GetAsync(userId);
            bool canEdit = _permissionService.IsAllowed(perms, ScreenId, PermissionAction.Edit);
            bool In(Guid w) => allowed == null || allowed.Contains(w);
            string? Name(Guid? u) => u is { } g && names.TryGetValue(g, out var n) ? n : null;
            return [.. rows.Select(t =>
            {
                var ls = lines.Where(l => l.StockTransferId == t.Id).ToList();
                var from = whs.GetValueOrDefault(t.FromWarehouseId);
                var to = whs.GetValueOrDefault(t.ToWarehouseId);
                bool received = t.Status == StockTransferStatus.Received;
                decimal loss = received ? ls.Sum(l => Math.Max(0, l.ShippedQuantity - (l.ReceivedQuantity ?? l.ShippedQuantity)) * (l.Cost ?? 0)) : 0;
                var itemNames = ls.Select(l => l.Name).Distinct().ToList();
                return new StockTransferListModel
                {
                    Id = t.Id, TransferNumber = t.TransferNumber, FromWarehouseId = t.FromWarehouseId, FromWarehouseName = from?.Name, FromWarehouseType = from?.WarehouseType,
                    ToWarehouseId = t.ToWarehouseId, ToWarehouseName = to?.Name, ToWarehouseType = to?.WarehouseType, Status = t.Status,
                    Kind = string.Equals(from?.WarehouseType, KitchenType, StringComparison.OrdinalIgnoreCase) && !string.Equals(to?.WarehouseType, KitchenType, StringComparison.OrdinalIgnoreCase) ? KindReturn : KindTransfer,
                    LineCount = ls.Count, ItemSummary = string.Join(", ", itemNames.Take(3)) + (itemNames.Count > 3 ? $" +{itemNames.Count - 3}" : string.Empty),
                    TotalShipped = ls.Sum(l => l.ShippedQuantity), TotalReceived = received ? ls.Sum(l => l.ReceivedQuantity ?? l.ShippedQuantity) : null,
                    LossValue = received ? Math.Round(loss, 0) : null,
                    CreatedDate = t.CreatedDate, CreatedByName = Name(t.CreatedBy), ShippedAt = t.ShippedAt, ShippedByName = Name(t.ShippedBy),
                    ReceivedAt = t.ReceivedAt, ReceivedByName = Name(t.ReceivedBy), Note = t.Note,
                    CanEdit = canEdit && In(t.FromWarehouseId) && (t.Status is StockTransferStatus.Draft or StockTransferStatus.InTransit),
                    CanReceive = canEdit && In(t.ToWarehouseId) && t.Status == StockTransferStatus.InTransit,
                };
            })];
        }

        private async Task<List<StockTransferLineModel>> LinesAsync(StockTransfer t)
        {
            var db = _unitOfWork.DbContext;
            var rows = await (from l in db.StockTransferLine.AsNoTracking()
                              join i in db.Ingredient.AsNoTracking() on l.IngredientId equals i.Id
                              join m in db.MaterialLot.AsNoTracking() on l.LotId equals m.Id into mj
                              from m in mj.DefaultIfEmpty()
                              join u in db.UnitMeasure.AsNoTracking() on l.UnitOfMeasureId equals u.Id into uj
                              from u in uj.DefaultIfEmpty()
                              where l.StockTransferId == t.Id && !l.IsDeleted
                              orderby i.Name
                              select new StockTransferLineModel
                              {
                                  Id = l.Id, IngredientId = l.IngredientId, IngredientCode = i.Code, IngredientName = i.Name, LotId = l.LotId,
                                  LotNumber = m != null ? (m.LotNumber ?? m.LotNo) : null, ExpiryDate = m != null ? m.ExpiryDate : null,
                                  ShippedQuantity = l.ShippedQuantity, ReceivedQuantity = l.ReceivedQuantity, UnitCost = m != null ? m.UnitCost : null,
                                  UnitOfMeasureId = l.UnitOfMeasureId, UnitName = u != null ? u.Name : null, Note = l.Note,
                              }).ToListAsync();
            if (t.Status == StockTransferStatus.Draft)
            {
                var ingIds = rows.Select(r => r.IngredientId).Distinct().ToList();
                var bal = await db.InventoryBalance.AsNoTracking().Where(b => !b.IsDeleted && b.WarehouseId == t.FromWarehouseId && ingIds.Contains(b.IngredientId))
                    .Select(b => new { b.IngredientId, b.MaterialLotId, b.AvailableQuantity }).ToListAsync();
                rows.ForEach(r => r.AvailableQuantity = bal.Where(b => b.IngredientId == r.IngredientId && (r.LotId == null || b.MaterialLotId == r.LotId)).Sum(b => b.AvailableQuantity));
            }
            if (t.Status == StockTransferStatus.Received)
            {
                rows.ForEach(r => r.LossQuantity = r.ShippedQuantity - (r.ReceivedQuantity ?? r.ShippedQuantity));
            }
            return rows;
        }

        private static string Num(decimal v) => v.ToString(v == Math.Round(v) ? "#,##0" : "#,##0.###", Vi);

        private static string Trim(string s, int max) => s.Length <= max ? s : s[..max];
    }
}
