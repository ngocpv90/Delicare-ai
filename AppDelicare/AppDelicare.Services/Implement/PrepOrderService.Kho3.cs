using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Messaging;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>KHO-3 (D-182 c, g, h): nhập kho nhiều phiếu, cân kiểm khi hao hụt lệch, tách hàng lỗi khỏi phiếu sơ chế.</summary>
    public partial class PrepOrderService
    {
        /// <summary>
        /// Nhập kho nhiều phiếu một lần (mỗi phiếu 1 giao dịch riêng). Phiếu chưa cân / tự cân / cần cân kiểm / lỗi khác → bỏ qua, trả lý do trong ListWarning.
        /// </summary>
        public async Task<IResult<PrepPostManyResultModel>> PostMany(PrepOrderPostManyRequest request)
        {
            var result = new PrepPostManyResultModel();
            foreach (var id in (request.ListId ?? []).Distinct())
            {
                var r = await Post(new PrepOrderOutputRequest { Id = id });
                if (r.ResponseCode == 200)
                {
                    result.ListPostedId.Add(id);
                }
                else
                {
                    result.ListWarning.Add(r.ResponseMessage ?? string.Empty);
                }
            }
            result.Posted = result.ListPostedId.Count;
            string msg = string.Format(ConstantHelper.Message.PrepPostManyDone, result.Posted, result.ListWarning.Count);
            return result.Posted == 0 && result.ListWarning.Count != 0
                ? new Result<PrepPostManyResultModel> { ResponseCode = 400, ResponseMessage = string.Join("; ", result.ListWarning), Data = result }
                : Result<PrepPostManyResultModel>.Success(result, msg);
        }

        /// <summary>
        /// D-182 h: tách hàng lỗi (dập, hỏng…) khỏi 1 dòng phiếu sơ chế Nháp – giảm số giao của dòng (hàng lỗi nằm lại lô thô để trả NCC / hủy), không tính vào hao hụt;
        /// ghi sự cố NCC chất lượng (dùng chung SupplierIssueRules, không lập trùng theo phiếu nhập). Phiếu đã cân → xóa số cân (cân lại).
        /// </summary>
        public Task<IResult<PrepOrderModel>> SplitDefect(PrepOrderSplitDefectRequest request)
            => RunAsync(request.Id, "SplitDefect", async (order, lines) =>
            {
                var db = _unitOfWork.DbContext;
                var line = lines.FirstOrDefault(l => l.Id == request.PrepOrderLineId);
                if (line == null)
                {
                    return (ConstantHelper.Message.RecordNotFoundMessage, ConstantHelper.Message.RecordNotFoundMessage);
                }
                decimal qty = Math.Round(request.DefectQuantity, QtyDecimals);
                if (qty <= 0m || qty >= line.InputQuantity)
                {
                    string m = string.Format(ConstantHelper.Message.PrepDefectInvalid, Fmt(line.InputQuantity, 3));
                    return (m, m);
                }
                if (string.IsNullOrWhiteSpace(request.Reason))
                {
                    return (ConstantHelper.Message.ModelStateMessage, ConstantHelper.Message.ModelStateMessage);
                }
                decimal unitPrice = line.InputQuantity > 0 && line.InputAmount is { } amt ? amt / line.InputQuantity : line.UnitCost ?? 0m;
                line.InputQuantity -= qty;
                line.InputAmount = line.InputAmount == null ? null : Math.Round(unitPrice * line.InputQuantity, 2);
                line.Note = Trim(PurchasingRules.AppendNote(line.Note, $"Tách lỗi {Fmt(qty, 3)}: {request.Reason.Trim()}") ?? string.Empty, 500);
                _unitOfWork.PrepOrderLineRepository.Update(line);
                order.InputQuantity = lines.Sum(l => l.InputQuantity);
                order.InputAmount = lines.Sum(l => l.InputAmount ?? 0m);
                ResetOutput(order, lines);

                var ingName = await db.Ingredient.AsNoTracking().Where(i => i.Id == order.IngredientId).Select(i => i.Name).FirstOrDefaultAsync();
                GoodsReceipt? receipt = null;
                if (line.GoodsReceiptLineId is { } grl)
                {
                    receipt = await (from gl in db.GoodsReceiptLine.AsNoTracking()
                                     join gr in db.GoodsReceipt.AsNoTracking() on gl.GoodsReceiptId equals gr.Id
                                     where gl.Id == grl
                                     select gr).FirstOrDefaultAsync();
                }
                Guid? supplierId = line.SupplierId ?? receipt?.SupplierId;
                if (supplierId is { } sid)
                {
                    string desc = $"Phiếu sơ chế {order.PrepOrderNumber}: {ingName} lỗi {Fmt(qty, 3)} – {request.Reason.Trim()}"
                        + (receipt != null ? $" (phiếu nhập {receipt.ReceiptNumber ?? receipt.ReceiptNo})" : string.Empty);
                    await SupplierIssueRules.EnsureAsync(_unitOfWork, sid, receipt?.PurchaseOrderId, receipt?.Id, ReceivingCode.IssueTypeQuality, ReceivingCode.SeverityMedium,
                        desc, _clock.Now, _rules.SupplierIssueDueDays);
                }
                return (string.Empty, string.Format(ConstantHelper.Message.PrepDefectDone, Fmt(qty, 3), order.PrepOrderNumber));
            });

        /// <summary>Số cân kiểm thay số cân sau: chia lại theo tỷ lệ số cân từng dòng (dòng cuối nhận phần làm tròn), tính lại hao hụt.</summary>
        private static void ScaleOutput(PrepOrder order, List<PrepOrderLine> lines, decimal total)
        {
            total = Math.Round(total, QtyDecimals);
            decimal before = lines.Sum(l => l.OutputQuantity ?? 0m), given = 0m;
            var ordered = lines.OrderBy(l => l.CreatedDate).ThenBy(l => l.Id).ToList();
            decimal input = lines.Sum(l => l.InputQuantity);
            for (int i = 0; i < ordered.Count; i++)
            {
                var l = ordered[i];
                decimal basis = before > 0 ? (l.OutputQuantity ?? 0m) / before : (input > 0 ? l.InputQuantity / input : 0m);
                decimal share = i == ordered.Count - 1 ? total - given : Math.Round(total * basis, QtyDecimals);
                given += share;
                l.OutputQuantity = share;
                l.WastePercent = WastePct(l.InputQuantity, share);
            }
            order.OutputQuantity = total;
            order.InputQuantity = input;
            order.WastePercent = WastePct(input, total);
        }

        /// <summary>TB hao hụt Waste:AvgDays ngày của nguyên liệu (phiếu đã nhập kho, theo khối lượng); trả TB khi phiếu lệch &gt; Waste:AlertDeltaPct điểm, null = không lệch / chưa có mẫu.</summary>
        private async Task<(decimal Average, int Samples)?> WasteDeviationAsync(PrepOrder order)
        {
            if (order.WastePercent is not { } waste)
            {
                return null;
            }
            var db = _unitOfWork.DbContext;
            DateTime day = _clock.Now.Date, from = day.AddDays(-Math.Max(_rules.Waste.AvgDays, 1));
            var h = await db.PrepOrder.AsNoTracking()
                .Where(p => !p.IsDeleted && p.Id != order.Id && p.Status == PrepOrderStatus.Posted && p.IngredientId == order.IngredientId && p.PrepDate >= from
                    && p.InputQuantity > 0 && p.OutputQuantity != null)
                .GroupBy(p => 1)
                .Select(g => new { In = g.Sum(p => p.InputQuantity!.Value), Out = g.Sum(p => p.OutputQuantity!.Value), N = g.Count() })
                .FirstOrDefaultAsync();
            if (h == null || h.In <= 0)
            {
                return null;
            }
            decimal avg = Math.Round((h.In - h.Out) / h.In * 100m, 2);
            return Math.Abs(waste - avg) > _rules.Waste.AlertDeltaPct ? (avg, h.N) : null;
        }

        /// <summary>Báo Trưởng kho (Prep:CheckAlertGroups) khi Nhân viên kho cân kiểm thay số cân sau.</summary>
        private async Task NotifyCheckAsync(PrepOrder order, string ingredientName, decimal before, decimal check)
        {
            try
            {
                var users = await RecipientResolver.UsersInGroupsAsync(_unitOfWork.DbContext, _rules.Prep.CheckAlertGroups ?? []);
                if (users.Count == 0)
                {
                    return;
                }
                await BusinessNotifier.SafeEnqueueAsync(_notifications, new NotificationRequest
                {
                    Template = NotificationCatalog.ManualText, UserIds = users, BotCode = MessagingCode.BotVanHanh,
                    Data = new { text = $"⚖️ Cân kiểm sơ chế {order.PrepOrderNumber} – {ingredientName}: bếp cân {Fmt(before, 3)}, kho cân kiểm {Fmt(check, 3)} (hao hụt {Fmt(order.WastePercent, 1)} %)." },
                    IdempotencyKey = $"PCHK:{order.Id:N}:{_clock.Now:yyyyMMddHHmm}", CorrelationId = $"pchk:{order.Id:N}",
                });
            }
            catch (Exception ex)
            {
                Log.Warning(string.Concat("[", GetType().Name, "]", " NotifyCheck: ", ex.Message));
            }
        }
    }
}
