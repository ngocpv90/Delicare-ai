using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// PREP-2.1 (D-194 gói 4 – WH-E11-1, WH-E13-1): chuyển đổi một lần – đơn mua đang "Nhận một phần" mà phần còn thiếu của mọi dòng chỉ là số lẻ
    /// (≤ ngưỡng làm tròn <c>Receiving:RoundingQuantity / RoundingPercent</c>) → Đã nhận đủ. Chạy thử mặc định; chạy lại = 0 việc
    /// (cùng điều kiện với <see cref="RefreshReceiptStatusAsync"/> cho các lần nhận sau).
    /// </summary>
    public partial class PurchaseOrderService
    {
        public async Task<IResult<PurchaseOrderSettleModel>> SettleRemainders(PrepRepairRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                var model = new PurchaseOrderSettleModel { DryRun = request.DryRun };
                var pos = await db.PurchaseOrder.Where(p => !p.IsDeleted && p.Status == PurchaseOrderStatus.PartiallyReceived).ToListAsync();
                var ids = pos.Select(p => p.Id).ToList();
                var lines = await db.PurchaseOrderLine.AsNoTracking().Where(l => !l.IsDeleted && ids.Contains(l.PurchaseOrderId)).ToListAsync();
                foreach (var po in pos)
                {
                    var own = lines.Where(l => l.PurchaseOrderId == po.Id).ToList();
                    if (own.Count == 0)
                    {
                        continue;
                    }
                    var totals = await PurchasingRules.ReceiptTotalsAsync(db, po.Id);
                    decimal Received(Guid ing) => totals.TryGetValue(ing, out var t) ? t.Received : 0m;
                    if (!own.All(l => Received(l.IngredientId) >= l.Quantity - _rules.Receiving.Tolerance(l.Quantity)))
                    {
                        continue;
                    }
                    string no = po.PurchaseOrderNumber ?? po.PONo ?? po.Id.ToString();
                    var dust = own.Where(l => Received(l.IngredientId) < l.Quantity).Select(l => PurchasingRules.Qty(l.Quantity - Received(l.IngredientId)));
                    model.ListMessage.Add($"{no}: còn thiếu {string.Join(", ", dust)} (số lẻ) → Đã nhận đủ");
                    model.OrderClosed++;
                    if (!request.DryRun)
                    {
                        po.Status = PurchaseOrderStatus.Received;
                        _unitOfWork.PurchaseOrderRepository.Update(po);
                    }
                }
                if (!request.DryRun && model.OrderClosed > 0)
                {
                    await _unitOfWork.PurchaseOrderRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                }
                if (request.DryRun)
                {
                    _unitOfWork.RollbackTransaction();
                    db.ChangeTracker.Clear();
                }
                else
                {
                    _unitOfWork.CommitTransaction();
                }
                return Result<PurchaseOrderSettleModel>.Success(model, request.DryRun ? ConstantHelper.Message.GetAllSuccessfully : ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SettleRemainders: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }
        }
    }
}
