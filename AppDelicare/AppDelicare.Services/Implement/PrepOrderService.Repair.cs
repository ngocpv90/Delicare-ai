using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// PREP-2.1 (D-194 gói 4 – KIT-E12-4, WH-E13-1, WH-E13-2): chuyển đổi một lần dữ liệu phiếu sơ chế (chạy thử trước, chạy lại = 0 việc).
    /// <list type="bullet">
    /// <item>Dòng nhập nằm ≥ 2 lần trong phiếu sơ chế chưa hủy: giữ dòng lập trước; dòng sau ở phiếu <b>Nháp</b> bị gỡ (xóa mềm), số cân sau của dòng gỡ
    /// không mất – chia lại theo cân trước cho các dòng còn lại của phiếu. Trùng nằm ở phiếu đã nhập kho → chỉ báo (sổ kho đã ghi, không sửa).</item>
    /// <item>Dòng số lẻ (cân trước ≤ <c>Receiving:RoundingQuantity</c>) ở phiếu Nháp → gỡ; phiếu không còn dòng → Hủy (lý do ghi Note).</item>
    /// </list>
    /// </summary>
    public partial class PrepOrderService
    {
        public async Task<IResult<PrepRepairModel>> RepairLines(PrepRepairRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                _currentActor.RequireActor();
                var db = _unitOfWork.DbContext;
                await DbLocks.AcquireAsync(db, PrepGiveLock);
                var model = new PrepRepairModel { DryRun = request.DryRun };
                var orders = await db.PrepOrder.Where(p => !p.IsDeleted && p.Status != PrepOrderStatus.Cancelled).ToDictionaryAsync(p => p.Id);
                var ids = orders.Keys.ToList();
                var lines = await db.PrepOrderLine.Where(l => !l.IsDeleted && ids.Contains(l.PrepOrderId)).OrderBy(l => l.CreatedDate).ThenBy(l => l.Id).ToListAsync();
                var removed = new HashSet<Guid>();
                var touched = new HashSet<Guid>();
                string No(Guid orderId) => orders[orderId].PrepOrderNumber ?? orderId.ToString();

                foreach (var g in lines.Where(l => l.GoodsReceiptLineId != null).GroupBy(l => l.GoodsReceiptLineId!.Value).Where(g => g.Count() > 1))
                {
                    var keep = g.OrderBy(l => orders[l.PrepOrderId].Status == PrepOrderStatus.Posted ? 0 : 1).ThenBy(l => l.CreatedDate).ThenBy(l => l.Id).First();
                    foreach (var dup in g.Where(l => l.Id != keep.Id))
                    {
                        var order = orders[dup.PrepOrderId];
                        if (order.Status != PrepOrderStatus.Draft)
                        {
                            model.ListMessage.Add($"{No(dup.PrepOrderId)}: dòng trùng nằm ở phiếu đã nhập kho – kiểm tay (không tự sửa sổ kho)");
                            model.Skipped++;
                            continue;
                        }
                        dup.IsDeleted = true;
                        dup.Note = Trim(PurchasingRules.AppendNote(dup.Note, $"PREP-2: gỡ dòng trùng (giữ dòng ở {No(keep.PrepOrderId)})") ?? string.Empty, 1000);
                        removed.Add(dup.Id);
                        touched.Add(dup.PrepOrderId);
                        model.DuplicateRemoved++;
                        model.ListMessage.Add($"{No(dup.PrepOrderId)}: gỡ dòng nhập trùng {Fmt(dup.InputQuantity, 4)}");
                    }
                }
                decimal dust = _rules.Receiving.RoundingQuantity;
                foreach (var l in lines.Where(l => !removed.Contains(l.Id) && l.InputQuantity <= dust && orders[l.PrepOrderId].Status == PrepOrderStatus.Draft))
                {
                    l.IsDeleted = true;
                    l.Note = Trim(PurchasingRules.AppendNote(l.Note, "PREP-2: gỡ dòng số lẻ còn sót") ?? string.Empty, 1000);
                    removed.Add(l.Id);
                    touched.Add(l.PrepOrderId);
                    model.DustRemoved++;
                    model.ListMessage.Add($"{No(l.PrepOrderId)}: gỡ dòng số lẻ {Fmt(l.InputQuantity, 4)}");
                }
                foreach (var orderId in touched)
                {
                    var order = orders[orderId];
                    var rest = lines.Where(l => l.PrepOrderId == orderId && !removed.Contains(l.Id)).ToList();
                    if (rest.Count == 0)
                    {
                        order.Status = PrepOrderStatus.Cancelled;
                        order.Note = Trim(PurchasingRules.AppendNote(order.Note, "Hủy: PREP-2 – phiếu chỉ còn dòng trùng / số lẻ") ?? string.Empty, 1000);
                        model.OrderCancelled++;
                    }
                    else
                    {
                        Recalc(order, rest);
                    }
                    _unitOfWork.PrepOrderRepository.Update(order);
                }
                foreach (var l in lines.Where(l => removed.Contains(l.Id) || touched.Contains(l.PrepOrderId)))
                {
                    _unitOfWork.PrepOrderLineRepository.Update(l);
                }
                if (request.DryRun)
                {
                    // Chạy thử: chỉ tính trên bộ nhớ, không ghi gì.
                    _unitOfWork.RollbackTransaction();
                    db.ChangeTracker.Clear();
                }
                else
                {
                    if (touched.Count > 0)
                    {
                        await _unitOfWork.PrepOrderRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                    }
                    _unitOfWork.CommitTransaction();
                }
                return Result<PrepRepairModel>.Success(model, request.DryRun ? ConstantHelper.Message.GetAllSuccessfully : ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RepairLines: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }
        }

        /// <summary>Tính lại cân trước / thành tiền; đã cân sau → giữ tổng cân sau, chia lại theo cân trước (dòng cuối nhận phần lẻ).</summary>
        private static void Recalc(PrepOrder order, List<PrepOrderLine> rest)
        {
            decimal input = rest.Sum(l => l.InputQuantity);
            order.InputQuantity = input;
            order.InputAmount = rest.Sum(l => l.InputAmount ?? 0m);
            if (order.OutputQuantity is not { } output || input <= 0)
            {
                return;
            }
            output = Math.Min(output, input);
            decimal given = 0m;
            for (int i = 0; i < rest.Count; i++)
            {
                var l = rest[i];
                decimal share = i == rest.Count - 1 ? output - given : Math.Round(output * l.InputQuantity / input, QtyDecimals);
                given += share;
                l.OutputQuantity = share;
                l.WastePercent = WastePct(l.InputQuantity, share);
            }
            order.OutputQuantity = output;
            order.WastePercent = WastePct(input, output);
        }
    }
}
