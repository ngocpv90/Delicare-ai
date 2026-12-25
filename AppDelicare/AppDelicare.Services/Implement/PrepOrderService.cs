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
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-1 (D-161 c, D-162 a): phiếu sơ chế. Chỉ chạy khi <c>BusinessRules:Prep:Mode</c> ≠ OFF. SCB-1.3: <see cref="CreateFromReceipt"/> (nút Giao sơ chế trên phiếu nhập);
    /// SCB-1.4 bổ sung cân sau / nhập kho / hủy / danh sách / chi tiết.
    /// </summary>
    public partial class PrepOrderService(IUnitOfWork unitOfWork, IDocumentNumberService documentNumberService, IClock clock, IOptions<BusinessRulesOptions> rules,
        IInventoryLedgerService ledger, ICurrentActor currentActor, IPermissionService permissionService, INotificationService notifications, IServiceProvider? services = null) : IPrepOrderService
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IDocumentNumberService _documentNumberService = documentNumberService;
        private readonly IClock _clock = clock;
        private readonly BusinessRulesOptions _rules = rules.Value;
        private readonly IInventoryLedgerService _ledger = ledger;
        private readonly ICurrentActor _currentActor = currentActor;
        private readonly IPermissionService _permissionService = permissionService;
        private readonly INotificationService _notifications = notifications;
        /// <summary>PREP-2.1: khóa chung mọi đường đưa dòng nhập / lô vào phiếu sơ chế (giao từ phiếu nhập, giao sau, thêm lô tay).</summary>
        internal const string PrepGiveLock = "Prep:GiveLine";

        /// <summary>
        /// Giao sơ chế từ phiếu nhập đã nhập kho: dòng nguyên liệu Thô có đánh dấu Cần sơ chế, có lô, số đạt &gt; 0, chưa giao (phiếu sơ chế chưa hủy). Mỗi nguyên liệu
        /// gom vào phiếu sơ chế <b>Nháp</b> cùng ngày + kho (đã có thì thêm dòng), không có thì lập phiếu SC-YYMMDD-NNNN mới. Dòng phiếu sơ chế giữ lô / NCC / đơn giá để
        /// SCB-1.4 tính hao hụt và chia NCC. Gọi lại với dòng đã giao → báo lỗi (không nhân đôi).
        /// </summary>
        public async Task<IResult<PrepSendResultModel>> CreateFromReceipt(GoodsReceiptSendToPrepRequest request)
        {
            if (!_rules.Prep.Enabled)
            {
                return Result<PrepSendResultModel>.Fail(ConstantHelper.Message.PrepModeOff);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                // PREP-2.1 (KIT-E12-4): hai lần giao cùng lúc (bấm 2 lần / tự giao + giao tay) từng lọt kiểm "đã giao" → cùng dòng nhập nằm 2 lần trong SC-261213-0009.
                // Khóa ứng dụng giữ tới hết transaction: lần sau chờ lần trước ghi xong rồi mới đọc "đã giao".
                await DbLocks.AcquireAsync(db, PrepGiveLock);
                var receipt = await db.GoodsReceipt.AsNoTracking().FirstOrDefaultAsync(r => r.Id == request.Id && !r.IsDeleted);
                if (receipt == null)
                {
                    return Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                if (receipt.Status != GoodsReceiptStatus.Posted)
                {
                    return Fail(string.Format(ConstantHelper.Message.PrepReceiptNotPosted, receipt.ReceiptNumber ?? receipt.ReceiptNo, GoodsReceiptStatus.Label(receipt.Status)));
                }
                var asked = (request.ListGoodsReceiptLineId ?? []).Distinct().ToList();
                var lines = await db.GoodsReceiptLine.AsNoTracking().Where(l => l.GoodsReceiptId == receipt.Id && !l.IsDeleted && (asked.Count == 0 || asked.Contains(l.Id)))
                    .OrderBy(l => l.CreatedDate).ToListAsync();
                var ingIds = lines.Select(l => l.IngredientId).Distinct().ToList();
                var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
                var lineIds = lines.Select(l => l.Id).ToList();
                var sent = await (from pl in db.PrepOrderLine.AsNoTracking()
                                  join po in db.PrepOrder.AsNoTracking() on pl.PrepOrderId equals po.Id
                                  where !pl.IsDeleted && !po.IsDeleted && po.Status != PrepOrderStatus.Cancelled && pl.GoodsReceiptLineId != null && lineIds.Contains(pl.GoodsReceiptLineId.Value)
                                  select new { LineId = pl.GoodsReceiptLineId!.Value, po.PrepOrderNumber }).ToListAsync();
                var picked = new List<GoodsReceiptLine>();
                // KHO-FIX-1.3: lô đã hết tồn (bị hủy / xuất / điều chỉnh sau khi nhận) không giao sơ chế được – dòng không quay lại "Chờ giao sơ chế".
                var onHand = await InventoryLotRules.LotOnHandAsync(db, receipt.WarehouseId, [.. lines.Where(l => l.LotId != null).Select(l => l.LotId!.Value).Distinct()]);
                foreach (var l in lines)
                {
                    var ing = ings.GetValueOrDefault(l.IngredientId);
                    string name = ing?.Name ?? l.IngredientId.ToString();
                    bool eligible = ing != null && ing.RequiresPrep && ing.ProcessState == IngredientService.ProcessStates.Raw && l.LotId != null && l.AcceptedQuantity > _rules.Receiving.RoundingQuantity; // PREP-2.1: dòng số lẻ không giao sơ chế
                    var already = sent.FirstOrDefault(s => s.LineId == l.Id);
                    if (asked.Count > 0 && !eligible)
                    {
                        return Fail(string.Format(ConstantHelper.Message.PrepLineNotEligible, name));
                    }
                    if (asked.Count > 0 && already != null)
                    {
                        return Fail(string.Format(ConstantHelper.Message.PrepLineAlreadySent, name, already.PrepOrderNumber));
                    }
                    if (eligible && already == null && l.LotId is { } stockLot && onHand.GetValueOrDefault(stockLot) <= _rules.Receiving.RoundingQuantity)
                    {
                        if (asked.Count > 0)
                        {
                            string lotNo = await db.MaterialLot.AsNoTracking().Where(m => m.Id == stockLot).Select(m => m.LotNumber ?? m.LotNo).FirstOrDefaultAsync() ?? string.Empty;
                            string why = await InventoryLotRules.LastOutWhyAsync(db, receipt.WarehouseId, stockLot) ?? ConstantHelper.Message.PrepLotNoStockWhyUnknown;
                            return Fail(string.Format(ConstantHelper.Message.PrepLotNoStockGive, lotNo, name, why));
                        }
                        continue;
                    }
                    if (eligible && already == null)
                    {
                        picked.Add(l);
                    }
                }
                if (picked.Count == 0)
                {
                    return Fail(ConstantHelper.Message.PrepNoLine);
                }
                var srcIds = picked.Select(l => l.IngredientId).Distinct().ToList();
                var prepped = (await db.Ingredient.AsNoTracking()
                        .Where(i => !i.IsDeleted && i.SourceIngredientId != null && srcIds.Contains(i.SourceIngredientId.Value) && i.ProcessState == IngredientService.ProcessStates.Prepped)
                        .Select(i => new { i.Id, Src = i.SourceIngredientId!.Value }).ToListAsync())
                    .GroupBy(x => x.Src).ToDictionary(g => g.Key, g => g.First().Id);
                var missing = srcIds.FirstOrDefault(id => !prepped.ContainsKey(id));
                if (missing != Guid.Empty && (asked.Count > 0 || srcIds.All(id => !prepped.ContainsKey(id))))
                {
                    return Fail(string.Format(ConstantHelper.Message.PrepNoPreppedForm, ings[missing].Name));
                }
                // Giao "tất cả" (không chọn dòng): bỏ qua nguyên liệu chưa có mã sơ chế – chỉ báo lỗi khi chọn đích danh hoặc không còn dòng nào giao được.
                picked = [.. picked.Where(l => prepped.ContainsKey(l.IngredientId))];
                var model = new PrepSendResultModel();
                // XNK-1.5 (D-218 l): số giao sơ chế + đơn giá theo đơn vị kho (cùng hệ số ghi sổ phiếu nhận) – giá vốn lô sau sơ chế giữ đúng tổng tiền.
                var uom = _services?.GetService<IUomConversionService>();
                var factors = uom == null ? [] : await ReceivingUnits.LineFactorsAsync(db, uom, picked, ings, receipt.ReceiptDate);
                decimal FactorOf(GoodsReceiptLine l) => factors.TryGetValue(l.Id, out var f) ? f.Factor : 1m;
                foreach (var g in picked.GroupBy(l => l.IngredientId))
                {
                    var order = await DraftOrderAsync(g.Key, prepped[g.Key], receipt.WarehouseId);
                    foreach (var l in g)
                    {
                        decimal amount = Math.Round(l.AcceptedQuantity * (l.UnitCost ?? 0m), 2);
                        decimal factor = FactorOf(l);
                        decimal qty = factor == 1m ? l.AcceptedQuantity : Math.Round(l.AcceptedQuantity * factor, 6);
                        _unitOfWork.PrepOrderLineRepository.Add(new PrepOrderLine
                        {
                            Id = Guid.NewGuid(), PrepOrderId = order.Id, GoodsReceiptLineId = l.Id, LotId = l.LotId, SupplierId = receipt.SupplierId,
                            InputQuantity = qty, UnitCost = factor == 1m || l.UnitCost == null ? l.UnitCost : Math.Round(l.UnitCost.Value / factor, 6), InputAmount = amount,
                            Note = "Từ phiếu nhập " + (receipt.ReceiptNumber ?? receipt.ReceiptNo),
                        });
                        order.InputQuantity = (order.InputQuantity ?? 0m) + qty;
                        order.InputAmount = (order.InputAmount ?? 0m) + amount;
                        model.LineCount++;
                    }
                    if (!model.ListPrepOrderId.Contains(order.Id))
                    {
                        model.ListPrepOrderId.Add(order.Id);
                        model.ListPrepOrderNumber.Add(order.PrepOrderNumber!);
                    }
                }
                await _unitOfWork.PrepOrderRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<PrepSendResultModel>.Success(model, string.Format(ConstantHelper.Message.PrepSent, model.LineCount, string.Join(", ", model.ListPrepOrderNumber)));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateFromReceipt: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }

            Result<PrepSendResultModel> Fail(string m)
            {
                _unitOfWork.RollbackTransaction();
                return Result<PrepSendResultModel>.Fail(m);
            }
        }

        /// <summary>
        /// Phiếu sơ chế Nháp để thêm hàng: ghép phiếu cùng ngày + kho + nguyên liệu, không có thì lập phiếu SC- mới. KHO-3 (D-182 c): FULL – chỉ ghép vào phiếu chưa cân,
        /// lần giao đầu trong vòng Prep:MergeWindowHours (so cùng đồng hồ đóng dấu CreatedDate).
        /// </summary>
        private async Task<PrepOrder> DraftOrderAsync(Guid ingredientId, Guid preppedId, Guid warehouseId)
        {
            var db = _unitOfWork.DbContext;
            DateTime day = _clock.Now.Date, nextDay = day.AddDays(1);
            bool full = _rules.Prep.IsFull;
            DateTime mergeFrom = DateTime.Now.AddHours(-(double)Math.Max(_rules.Prep.MergeWindowHours, 0m));
            var order = await db.PrepOrder.Where(p => !p.IsDeleted && p.Status == PrepOrderStatus.Draft && p.IngredientId == ingredientId
                    && p.WarehouseId == warehouseId && p.PrepDate >= day && p.PrepDate < nextDay
                    && (!full || (p.OutputQuantity == null && p.CreatedDate >= mergeFrom
                        && !db.PrepOrderLine.Any(x => x.PrepOrderId == p.Id && !x.IsDeleted && x.OutputQuantity != null))))
                .OrderByDescending(p => p.CreatedDate).FirstOrDefaultAsync();
            if (order == null)
            {
                var wh = await db.Warehouse.AsNoTracking().Where(w => w.Id == warehouseId).Select(w => w.OrganizationUnitId).FirstOrDefaultAsync();
                order = new PrepOrder
                {
                    Id = Guid.NewGuid(), PrepOrderNumber = await _documentNumberService.NextAsync(DocumentKind.PrepOrder, day), PrepDate = day, WarehouseId = warehouseId,
                    OrganizationUnitId = wh, IngredientId = ingredientId, PreppedIngredientId = preppedId, Mode = _rules.Prep.Mode, Status = PrepOrderStatus.Draft,
                    InputQuantity = 0m, InputAmount = 0m,
                };
                _unitOfWork.PrepOrderRepository.Add(order);
            }
            return order;
        }
    }
}
