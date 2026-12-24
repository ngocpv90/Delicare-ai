using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>NAP-1.5 (D-222): giao sơ chế lô thô của tồn đầu kỳ (không có dòng phiếu nhận) – cùng khóa, cùng quy tắc ghép phiếu Nháp với hàng mới nhận.</summary>
    public partial class PrepOrderService
    {
        private async Task<Result<PrepSendResultModel>> CreateFromOpeningLots(IReadOnlyCollection<Guid> lotIds)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                await DbLocks.AcquireAsync(db, PrepGiveLock);
                var items = await OpeningPrepRules.PendingAsync(db, await OpeningPrepRules.LotsAsync(db, _rules.Prep, lotIds), _rules.Receiving.RoundingQuantity);
                if (items.Count == 0)
                {
                    return Fail(ConstantHelper.Message.PrepGiveNothing);
                }
                if (items.Select(i => InventoryLotRules.BlockReason(i.Lot, _clock.Today)).FirstOrDefault(b => b != null) is { } blocked)
                {
                    return Fail(blocked + " – không giao sơ chế được.");
                }
                var ingIds = items.Select(i => i.Lot.IngredientId).Distinct().ToList();
                var prepped = (await db.Ingredient.AsNoTracking()
                        .Where(i => !i.IsDeleted && i.SourceIngredientId != null && ingIds.Contains(i.SourceIngredientId.Value) && i.ProcessState == IngredientService.ProcessStates.Prepped)
                        .Select(i => new { i.Id, Src = i.SourceIngredientId!.Value }).ToListAsync())
                    .GroupBy(x => x.Src).ToDictionary(g => g.Key, g => g.First().Id);
                var model = new PrepSendResultModel();
                foreach (var g in items.GroupBy(i => (i.WarehouseId, i.Lot.IngredientId)))
                {
                    var order = await DraftOrderAsync(g.Key.IngredientId, prepped[g.Key.IngredientId], g.Key.WarehouseId);
                    foreach (var i in g)
                    {
                        decimal amount = Math.Round(i.Quantity * (i.Lot.UnitCost ?? 0m), 2);
                        _unitOfWork.PrepOrderLineRepository.Add(new PrepOrderLine
                        {
                            Id = Guid.NewGuid(), PrepOrderId = order.Id, LotId = i.Lot.Id, SupplierId = i.Lot.SupplierId, InputQuantity = i.Quantity, UnitCost = i.Lot.UnitCost, InputAmount = amount,
                            Note = "Từ tồn đầu kỳ, lô " + (i.Lot.LotNumber ?? i.Lot.LotNo),
                        });
                        order.InputQuantity = (order.InputQuantity ?? 0m) + i.Quantity;
                        order.InputAmount = (order.InputAmount ?? 0m) + amount;
                        model.LineCount++;
                    }
                    model.ListPrepOrderId.Add(order.Id);
                    model.ListPrepOrderNumber.Add(order.PrepOrderNumber!);
                }
                await _unitOfWork.PrepOrderRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<PrepSendResultModel>.Success(model, string.Empty);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateFromOpeningLots: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }

            Result<PrepSendResultModel> Fail(string m)
            {
                _unitOfWork.RollbackTransaction();
                return Result<PrepSendResultModel>.Fail(m);
            }
        }
    }
}
