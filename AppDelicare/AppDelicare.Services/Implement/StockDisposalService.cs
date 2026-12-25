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
    /// KHO-2.4b (D-164 g): đề xuất hủy hàng chung cho mọi kho – không bảng phiếu hủy (như STOCK_ADJUSTMENT, GAP-F-04): nội dung ở đề xuất của ApprovalRequest
    /// <c>STOCK_DISPOSAL</c> (BusinessId = khóa nối). Luồng: nhân viên của kho đó đề xuất (lý do, số lượng; ảnh đính kèm tùy chọn) → người có quyền
    /// <c>#/wf-inbox?type=scm-disposal</c> duyệt (mặc định COO; engine chặn tự duyệt) → <b>Chờ hủy</b> → nhân viên của kho xác nhận hủy → bút toán WASTE có giá vốn
    /// (<c>ReferenceType = StockDisposal</c>, <c>ReferenceId</c> = khóa nối) – hao hụt hủy có tiền. "Nhân viên của kho đó" = kho trong phạm vi (WarehouseScope).
    /// </summary>
    public class StockDisposalService(IUnitOfWork unitOfWork, ICurrentActor currentActor, IClock clock, IApprovalRequestService approvalRequestService,
        IInventoryLedgerService inventoryLedgerService, IDocumentNumberService documentNumberService) : IStockDisposalService
    {
        private static readonly Dictionary<string, string> StatusNames = new()
        {
            [StockDisposalStatus.Pending] = "Chờ duyệt", [StockDisposalStatus.Approved] = "Chờ hủy", [StockDisposalStatus.Done] = "Đã hủy",
            [StockDisposalStatus.Rejected] = "Từ chối", [StockDisposalStatus.Cancelled] = "Đã hủy đề xuất",
        };

        private Data.Connection.DatabaseContext Db => unitOfWork.DbContext;

        public async Task<IResult<StockDisposalItemModel>> Propose(StockDisposalProposeRequest request)
        {
            string reason = request.Reason?.Trim() ?? string.Empty;
            if (reason.Length is < 3 or > 1000)
            {
                return Result<StockDisposalItemModel>.Fail(ConstantHelper.Message.ReasonRequired);
            }
            if (request.Quantity <= 0)
            {
                return Result<StockDisposalItemModel>.Fail(ConstantHelper.Message.QuantityPositive);
            }
            using var tran = await unitOfWork.OpenTransaction();
            try
            {
                var actor = currentActor.RequireActor();
                if (await OutOfScopeAsync(actor.UserId, request.WarehouseId))
                {
                    unitOfWork.RollbackTransaction();
                    return Result<StockDisposalItemModel>.Fail(ConstantHelper.Message.DisposalNotYourWarehouse);
                }
                string? error = await InventoryLotRules.CheckPlaceAsync(Db, request.WarehouseId, request.StorageLocationId);
                var (ingredient, lot, lotError) = error == null ? await InventoryLotRules.CheckIngredientLotAsync(Db, request.IngredientId, request.MaterialLotId) : (null, null, null);
                error ??= lotError;
                Guid unitId = Guid.Empty;
                if (error == null)
                {
                    (unitId, error) = await InventoryLotRules.ResolveUnitAsync(Db, request.WarehouseId, request.StorageLocationId, ingredient!, request.MaterialLotId, null);
                }
                decimal onHand = error != null ? 0m : await OnHandAsync(request.WarehouseId, request.IngredientId, request.MaterialLotId, request.StorageLocationId);
                if (error == null && onHand < request.Quantity)
                {
                    error = string.Format(ConstantHelper.Message.InsufficientAvailable, ingredient!.Name, Fmt(onHand), Fmt(request.Quantity));
                }
                // KHO-FIX-1 (D-220): số hủy được = tồn − phần đang sơ chế (lập / duyệt / xác nhận đều kiểm).
                error ??= await PrepGuardAsync(request.WarehouseId, request.MaterialLotId, request.Quantity);
                if (error != null)
                {
                    unitOfWork.RollbackTransaction();
                    return Result<StockDisposalItemModel>.Fail(error);
                }
                var proposal = new StockDisposalProposal
                {
                    WarehouseId = request.WarehouseId, StorageLocationId = request.StorageLocationId, IngredientId = request.IngredientId, MaterialLotId = request.MaterialLotId,
                    UnitId = unitId, Quantity = request.Quantity, UnitCost = lot?.UnitCost ?? await AverageCostAsync(request.WarehouseId, request.IngredientId), Reason = reason, Note = request.Note?.Trim(),
                };
                Guid referenceId = Guid.NewGuid();
                var (approval, approvalError) = await approvalRequestService.CreateAsync(StockDisposalStatus.BusinessType, referenceId, Newtonsoft.Json.JsonConvert.SerializeObject(proposal));
                if (approvalError != null)
                {
                    unitOfWork.RollbackTransaction();
                    return Result<StockDisposalItemModel>.Fail(approvalError);
                }
                unitOfWork.CommitTransaction();
                var item = (await LoadAsync(actor.UserId, [approval!.Id])).FirstOrDefault();
                return Result<StockDisposalItemModel>.Success(item!, string.Format(ConstantHelper.Message.DisposalSubmitted, approval.RequestNo));
            }
            catch (BusinessRuleException ex)
            {
                unitOfWork.RollbackTransaction();
                return Result<StockDisposalItemModel>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Propose: ", ex.ToString()));
                unitOfWork.RollbackTransaction();
                throw;
            }
        }

        public async Task<IResult<StockDisposalListModel>> GetList(string? status)
        {
            try
            {
                var actor = currentActor.RequireActor();
                var list = await LoadAsync(actor.UserId, null);
                var model = new StockDisposalListModel
                {
                    PendingCount = list.Count(x => x.Status == StockDisposalStatus.Pending), ApprovedCount = list.Count(x => x.Status == StockDisposalStatus.Approved),
                    ListItem = string.IsNullOrWhiteSpace(status) ? list : [.. list.Where(x => x.Status == status)],
                };
                return Result<StockDisposalListModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetList: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Đề xuất đã duyệt (Chờ hủy) trong phạm vi kho của người xem – thẻ việc Kho hôm nay / Việc của tôi.</summary>
        public async Task<List<StockDisposalItemModel>> WaitingAsync(Guid userId)
            => [.. (await LoadAsync(userId, null)).Where(x => x.Status == StockDisposalStatus.Approved)];

        /// <summary>Nhân viên của kho xác nhận đã hủy: chỉ đề xuất Đã duyệt, chưa hủy; kiểm lại tồn → bút toán WASTE (giá vốn lúc đề xuất), số PH- lúc hủy.</summary>
        public async Task<IResult<StockDisposalItemModel>> Confirm(StockDisposalActionRequest request)
        {
            using var tran = await unitOfWork.OpenTransaction();
            try
            {
                var actor = currentActor.RequireActor();
                var approval = await Db.ApprovalRequest.FirstOrDefaultAsync(a => a.Id == request.Id && !a.IsDeleted && a.BusinessType == StockDisposalStatus.BusinessType);
                var p = approval == null ? null : ProposalOf(approval.PayloadJson);
                string? error = approval == null || p == null ? ConstantHelper.Message.RecordNotFoundMessage
                    : approval.RequestStatus != ApprovalRequestService.Approved ? ConstantHelper.Message.DisposalNotApproved
                    : await OutOfScopeAsync(actor.UserId, p.WarehouseId) ? ConstantHelper.Message.DisposalNotYourWarehouse
                    : await Db.InventoryTransaction.AnyAsync(t => t.ReferenceType == StockDisposalStatus.ReferenceType && t.ReferenceId == approval.BusinessId) ? ConstantHelper.Message.DisposalAlreadyDone
                    : null;
                if (error == null)
                {
                    decimal onHand = await OnHandAsync(p!.WarehouseId, p.IngredientId, p.MaterialLotId, p.StorageLocationId);
                    if (onHand < p.Quantity)
                    {
                        string name = await Db.Ingredient.AsNoTracking().Where(i => i.Id == p.IngredientId).Select(i => i.Name).FirstOrDefaultAsync() ?? string.Empty;
                        error = string.Format(ConstantHelper.Message.InsufficientAvailable, name, Fmt(onHand), Fmt(p.Quantity));
                    }
                    // KHO-FIX-1: hàng được giao sơ chế SAU lúc duyệt → xác nhận hủy không lấn vào phần đang sơ chế.
                    error ??= await PrepGuardAsync(p.WarehouseId, p.MaterialLotId, p.Quantity);
                }
                if (error != null)
                {
                    unitOfWork.RollbackTransaction();
                    return Result<StockDisposalItemModel>.Fail(error);
                }
                string number = await documentNumberService.NextAsync(DocumentKind.InventoryTransaction, clock.Today);
                await inventoryLedgerService.PostAsync(new InventoryPostRequest
                {
                    TransactionType = StockDisposalStatus.WasteType, TransactionNumber = number, TransactionDate = clock.Now,
                    WarehouseId = p!.WarehouseId, StorageLocationId = p.StorageLocationId, IngredientId = p.IngredientId, MaterialLotId = p.MaterialLotId, UnitId = p.UnitId,
                    QuantityOut = p.Quantity, UnitCost = p.UnitCost, ReferenceType = StockDisposalStatus.ReferenceType, ReferenceId = approval!.BusinessId,
                    Reason = "Hủy hàng (" + approval.RequestNo + "): " + p.Reason, Note = PurchasingRules.AppendNote(p.Note, string.IsNullOrWhiteSpace(request.Note) ? null : "Xác nhận hủy: " + request.Note.Trim()),
                });
                unitOfWork.CommitTransaction();
                var item = (await LoadAsync(actor.UserId, [approval.Id])).FirstOrDefault();
                return Result<StockDisposalItemModel>.Success(item!, string.Format(ConstantHelper.Message.DisposalDone, number));
            }
            catch (BusinessRuleException ex)
            {
                unitOfWork.RollbackTransaction();
                return Result<StockDisposalItemModel>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Confirm: ", ex.ToString()));
                unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>Tiêu đề hộp duyệt.</summary>
        public async Task<string?> DescribeAsync(Guid referenceId)
        {
            var approval = await Db.ApprovalRequest.AsNoTracking().Where(a => !a.IsDeleted && a.BusinessType == StockDisposalStatus.BusinessType && a.BusinessId == referenceId)
                .OrderByDescending(a => a.RequestedAt).FirstOrDefaultAsync();
            var p = approval == null ? null : ProposalOf(approval.PayloadJson);
            if (p == null)
            {
                return null;
            }
            var names = await NamesAsync([p]);
            decimal? amount = p.UnitCost is { } c ? Math.Round(c * p.Quantity, 0) : null;
            return $"Hủy {names.Ing.GetValueOrDefault(p.IngredientId)} {Fmt(p.Quantity)} {names.Unit.GetValueOrDefault(p.UnitId)} – {names.Wh.GetValueOrDefault(p.WarehouseId)}"
                + (p.MaterialLotId is { } l && names.Lot.TryGetValue(l, out var ln) ? " – lô " + ln : string.Empty)
                + (amount != null ? $" – {amount.Value.ToString("#,0", Vi)} đ" : string.Empty) + " – lý do: " + p.Reason;
        }

        /// <summary>Lúc duyệt kiểm lại tồn (không ghi sổ – nhân viên xác nhận hủy mới ghi).</summary>
        public async Task<string?> CheckBeforeApproveAsync(string? proposalJson)
        {
            var p = string.IsNullOrWhiteSpace(proposalJson) ? null : Newtonsoft.Json.JsonConvert.DeserializeObject<StockDisposalProposal>(proposalJson);
            if (p == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            decimal onHand = await OnHandAsync(p.WarehouseId, p.IngredientId, p.MaterialLotId, p.StorageLocationId);
            if (onHand >= p.Quantity)
            {
                return await PrepGuardAsync(p.WarehouseId, p.MaterialLotId, p.Quantity); // KHO-FIX-1
            }
            string name = await Db.Ingredient.AsNoTracking().Where(i => i.Id == p.IngredientId).Select(i => i.Name).FirstOrDefaultAsync() ?? string.Empty;
            return string.Format(ConstantHelper.Message.InsufficientAvailable, name, Fmt(onHand), Fmt(p.Quantity));
        }

        // ---------------------------------------------------------------- nội bộ

        /// <summary>KHO-FIX-1 (D-220): hàm chung – không hủy vào phần lô đang nằm trong phiếu sơ chế Nháp.</summary>
        private Task<string?> PrepGuardAsync(Guid warehouseId, Guid? lotId, decimal quantity)
            => lotId is { } lot ? InventoryLotRules.PrepGuardAsync(Db, warehouseId, lot, quantity) : Task.FromResult<string?>(null);

        private async Task<bool> OutOfScopeAsync(Guid userId, Guid warehouseId)
        {
            var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(Db, userId);
            return allowed != null && !allowed.Contains(warehouseId);
        }

        private async Task<decimal> OnHandAsync(Guid warehouseId, Guid ingredientId, Guid? lotId, Guid? locationId)
            => await Db.InventoryBalance.AsNoTracking()
                .Where(b => !b.IsDeleted && b.WarehouseId == warehouseId && b.IngredientId == ingredientId && b.MaterialLotId == lotId && (locationId == null || b.StorageLocationId == locationId))
                .SumAsync(b => (decimal?)b.OnHandQuantity) ?? 0m;

        /// <summary>Không theo lô: giá vốn bình quân các lô còn tồn của nguyên liệu ở kho đó (không có → không ghi tiền).</summary>
        private async Task<decimal?> AverageCostAsync(Guid warehouseId, Guid ingredientId)
        {
            var rows = await (from b in Db.InventoryBalance.AsNoTracking()
                              join l in Db.MaterialLot.AsNoTracking() on b.MaterialLotId equals l.Id
                              where !b.IsDeleted && b.WarehouseId == warehouseId && b.IngredientId == ingredientId && b.OnHandQuantity > 0 && l.UnitCost != null
                              select new { b.OnHandQuantity, l.UnitCost }).ToListAsync();
            decimal qty = rows.Sum(r => r.OnHandQuantity);
            return qty > 0 ? Math.Round(rows.Sum(r => r.OnHandQuantity * r.UnitCost!.Value) / qty, 4) : null;
        }

        private static StockDisposalProposal? ProposalOf(string? payloadJson)
        {
            string? proposal = ApprovalRequestService.UnwrapPayload(payloadJson).Proposal;
            return proposal == null ? null : Newtonsoft.Json.JsonConvert.DeserializeObject<StockDisposalProposal>(proposal);
        }

        private static readonly System.Globalization.CultureInfo Vi = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
        private static string Fmt(decimal v) => v.ToString("#,##0.####", Vi);

        private async Task<(Dictionary<Guid, string?> Ing, Dictionary<Guid, string?> Wh, Dictionary<Guid, string?> Unit, Dictionary<Guid, string?> Lot)> NamesAsync(List<StockDisposalProposal> ps)
        {
            var ingIds = ps.Select(p => p.IngredientId).Distinct().ToList();
            var whIds = ps.Select(p => p.WarehouseId).Distinct().ToList();
            var unitIds = ps.Select(p => p.UnitId).Distinct().ToList();
            var lotIds = ps.Where(p => p.MaterialLotId != null).Select(p => p.MaterialLotId!.Value).Distinct().ToList();
            return (
                await Db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name),
                await Db.Warehouse.AsNoTracking().Where(w => whIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.Name ?? w.Code),
                await Db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code),
                await Db.MaterialLot.AsNoTracking().Where(l => lotIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.LotNumber ?? l.LotNo));
        }

        /// <summary>Đề xuất hủy (90 ngày gần nhất, còn mở hoặc chờ hủy thì luôn hiện) trong phạm vi kho; trạng thái = yêu cầu duyệt + đã có bút toán hủy hay chưa.</summary>
        private async Task<List<StockDisposalItemModel>> LoadAsync(Guid userId, List<Guid>? ids)
        {
            DateTime from = clock.Today.AddDays(-90);
            var q = Db.ApprovalRequest.AsNoTracking().Where(a => !a.IsDeleted && a.BusinessType == StockDisposalStatus.BusinessType);
            q = ids != null ? q.Where(a => ids.Contains(a.Id))
                : q.Where(a => a.RequestedAt >= from || a.RequestStatus == ApprovalRequestService.Pending || a.RequestStatus == ApprovalRequestService.InProgress || a.RequestStatus == ApprovalRequestService.Approved);
            var approvals = await q.OrderByDescending(a => a.RequestedAt).ToListAsync();
            var rows = approvals.Select(a => (A: a, P: ProposalOf(a.PayloadJson))).Where(x => x.P != null).ToList();
            var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(Db, userId);
            rows = [.. rows.Where(x => allowed == null || allowed.Contains(x.P!.WarehouseId))];
            if (rows.Count == 0)
            {
                return [];
            }
            var refs = rows.Select(x => (Guid?)x.A.BusinessId).ToList();
            var done = (await Db.InventoryTransaction.AsNoTracking().Where(t => t.ReferenceType == StockDisposalStatus.ReferenceType && refs.Contains(t.ReferenceId))
                    .Select(t => new { t.ReferenceId, t.TransactionNumber, t.TransactionDate }).ToListAsync())
                .GroupBy(t => t.ReferenceId!.Value).ToDictionary(g => g.Key, g => g.First());
            var names = await NamesAsync([.. rows.Select(x => x.P!)]);
            var users = rows.Where(x => x.A.RequestedBy != null).Select(x => x.A.RequestedBy!.Value).Distinct().ToList();
            var people = await (from u in Db.User.AsNoTracking()
                                join p in Db.Person.AsNoTracking() on u.PersonId equals p.Id into pj
                                from p in pj.DefaultIfEmpty()
                                where users.Contains(u.Id)
                                select new { u.Id, Name = p != null ? p.FullName : u.UserName }).ToDictionaryAsync(x => x.Id, x => x.Name);
            return [.. rows.Select(x =>
            {
                var (a, p) = (x.A, x.P!);
                bool isDone = a.BusinessId is { } b && done.ContainsKey(b);
                string status = isDone ? StockDisposalStatus.Done
                    : ApprovalRequestService.IsOpen(a.RequestStatus) ? StockDisposalStatus.Pending
                    : a.RequestStatus == ApprovalRequestService.Approved ? StockDisposalStatus.Approved
                    : a.RequestStatus == ApprovalRequestService.Rejected ? StockDisposalStatus.Rejected : StockDisposalStatus.Cancelled;
                var t = isDone ? done[a.BusinessId!.Value] : null;
                return new StockDisposalItemModel
                {
                    Id = a.Id, ReferenceId = a.BusinessId ?? Guid.Empty, RequestNo = a.RequestNo, Status = status, StatusName = StatusNames[status],
                    WarehouseId = p.WarehouseId, WarehouseName = names.Wh.GetValueOrDefault(p.WarehouseId), IngredientId = p.IngredientId, IngredientName = names.Ing.GetValueOrDefault(p.IngredientId),
                    MaterialLotId = p.MaterialLotId, LotNumber = p.MaterialLotId is { } l ? names.Lot.GetValueOrDefault(l) : null, Quantity = p.Quantity, UnitName = names.Unit.GetValueOrDefault(p.UnitId),
                    UnitCost = p.UnitCost, Amount = p.UnitCost is { } c ? Math.Round(c * p.Quantity, 0) : null, Reason = p.Reason,
                    RequestedByName = a.RequestedBy is { } rb ? people.GetValueOrDefault(rb) : null, RequestedAt = a.RequestedAt,
                    DoneAt = t?.TransactionDate, TransactionNumber = t?.TransactionNumber,
                    CanConfirm = status == StockDisposalStatus.Approved, CanCancel = status == StockDisposalStatus.Pending && a.RequestedBy == userId,
                };
            })];
        }
    }
}
