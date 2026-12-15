using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>KHO-3.2 (D-182 b, e): Hoàn tác phiếu nhận vừa lưu (nhận theo NCC tạo nhiều phiếu → gửi cả danh sách).</summary>
    public partial class GoodsReceiptService
    {
        /// <summary>
        /// Hoàn tác trong <c>Ui:UndoSeconds</c> (+20 giây), chỉ người vừa lưu: phiếu đã nhập kho → đảo bút toán nhận, xóa lô, gỡ dòng giao sơ chế Nháp chưa cân;
        /// phiếu → Đã hủy; đơn mua tính lại trạng thái nhận. Hàng đã xuất / chuyển / sơ chế xong → chặn.
        /// </summary>
        public async Task<IResult<int>> Undo(UndoRequest request)
        {
            var ids = (request.ListId ?? []).Distinct().ToList();
            if (ids.Count == 0)
            {
                return Result<int>.Fail(ConstantHelper.Message.ModelStateMessage);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                Guid me = _currentActor.RequireActor().UserId;
                var receipts = await db.GoodsReceipt.Where(r => ids.Contains(r.Id) && !r.IsDeleted).ToListAsync();
                string? error = receipts.Count != ids.Count ? ConstantHelper.Message.RecordNotFoundMessage : null;
                foreach (var r in receipts)
                {
                    if (error != null) break;
                    error = r.Status == GoodsReceiptStatus.Cancelled ? ConstantHelper.Message.RecordNotFoundMessage : UndoRules.Check(r.ModifiedDate ?? r.CreatedDate, r.ModifiedBy ?? r.CreatedBy, me, _rules.Ui);
                    if (string.IsNullOrEmpty(error) && r.Status == GoodsReceiptStatus.Posted)
                    {
                        error = await UnpostAsync(r);
                    }
                    if (string.IsNullOrEmpty(error))
                    {
                        r.Status = GoodsReceiptStatus.Cancelled;
                        r.Note = PurchasingRules.AppendNote(r.Note, "Hoàn tác ngay sau khi lưu");
                        _unitOfWork.GoodsReceiptRepository.Update(r);
                        error = null;
                    }
                }
                if (!string.IsNullOrEmpty(error))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<int>.Fail(error);
                }
                // KHO-3.6 (D-184 g): sự cố NCC do chính lần lưu này tự lập (giao thiếu, chất lượng / nhiệt độ – còn Mới, chưa ai xử lý) → hủy (xóa mềm) cùng phiếu.
                var receiptIds = receipts.Select(r => r.Id).ToList();
                var receiptPoIds = receipts.Where(r => r.PurchaseOrderId != null).Select(r => r.PurchaseOrderId!.Value).Distinct().ToList();
                DateTime since = receipts.Min(r => r.CreatedDate).AddSeconds(-5);
                var autoIssues = await db.SupplierIssue.Where(s => !s.IsDeleted && s.IssueStatus == ReceivingCode.IssueOpen && s.CreatedBy == me && s.CreatedDate >= since
                        && s.IssueType != SupplierReturnService.IssueType
                        && ((s.GoodsReceiptId != null && receiptIds.Contains(s.GoodsReceiptId.Value)) || (s.GoodsReceiptId == null && s.PurchaseOrderId != null && receiptPoIds.Contains(s.PurchaseOrderId.Value))))
                    .ToListAsync();
                foreach (var s in autoIssues)
                {
                    s.IsDeleted = true;
                    s.Resolution = PurchasingRules.AppendNote(s.Resolution, "Hủy do hoàn tác phiếu nhận");
                }
                await _unitOfWork.GoodsReceiptRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                foreach (var poId in receipts.Where(r => r.PurchaseOrderId != null).Select(r => r.PurchaseOrderId!.Value).Distinct())
                {
                    // Đơn đã chuyển Đã nhận / Nhận một phần nhờ phiếu vừa hoàn tác → đưa về trạng thái nhận được (Refresh chỉ chạy trên trạng thái nhận được).
                    var po = await db.PurchaseOrder.FirstOrDefaultAsync(p => p.Id == poId);
                    if (po != null && (po.Status == PurchaseOrderStatus.Received || po.Status == PurchaseOrderStatus.PartiallyReceived))
                    {
                        var totals = await PurchasingRules.ReceiptTotalsAsync(db, poId);
                        po.Status = totals.Values.Any(t => t.Received > 0) ? PurchaseOrderStatus.PartiallyReceived : PurchaseOrderStatus.Approved; // PROPOSED: không lưu "đã gửi NCC" riêng → về Đã duyệt (vẫn nhận được)
                        await db.SaveChangesAsync();
                    }
                    await _purchaseOrderService.RefreshReceiptStatusAsync(poId);
                }
                _unitOfWork.CommitTransaction();
                string names = string.Join(", ", receipts.Select(r => r.ReceiptNumber ?? r.ReceiptNo));
                return Result<int>.Success(receipts.Count, string.Format(ConstantHelper.Message.UndoDone, "phiếu nhận " + names));
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                return Result<int>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Undo: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>
        /// Gỡ ghi sổ phiếu nhận (chạy trong transaction của người gọi – Undo / QA hoàn tác kết luận): chặn khi dòng đã sơ chế (cân / nhập kho) hoặc lô đã có bút toán khác;
        /// gỡ dòng giao sơ chế Nháp (phiếu sơ chế hết dòng → Đã hủy), đảo bút toán nhận, xóa mềm lô nhận. Trả lỗi (rỗng = xong).
        /// </summary>
        public async Task<string> UnpostAsync(GoodsReceipt receipt)
        {
            var db = _unitOfWork.DbContext;
            var lineIds = await db.GoodsReceiptLine.Where(l => l.GoodsReceiptId == receipt.Id && !l.IsDeleted).Select(l => l.Id).ToListAsync();
            var prep = await (from pl in db.PrepOrderLine
                              join po in db.PrepOrder on pl.PrepOrderId equals po.Id
                              where !pl.IsDeleted && !po.IsDeleted && po.Status != PrepOrderStatus.Cancelled && pl.GoodsReceiptLineId != null && lineIds.Contains(pl.GoodsReceiptLineId.Value)
                              select new { Line = pl, Order = po }).ToListAsync();
            if (prep.Any(p => p.Order.Status != PrepOrderStatus.Draft || p.Order.OutputQuantity != null || p.Line.OutputQuantity != null))
            {
                return string.Format(ConstantHelper.Message.UndoHasNextStep, "đã cân sau sơ chế");
            }
            var rows = await UndoRules.OpenRowsAsync(db, ReceivingCode.GoodsReceiptReference, receipt.Id);
            if (await UndoRules.HasLaterMovementAsync(db, rows))
            {
                return string.Format(ConstantHelper.Message.UndoHasNextStep, "đã xuất / chuyển / sơ chế");
            }
            foreach (var g in prep.GroupBy(p => p.Order.Id))
            {
                var order = g.First().Order;
                foreach (var p in g)
                {
                    p.Line.IsDeleted = true;
                }
                var left = await db.PrepOrderLine.Where(l => l.PrepOrderId == order.Id && !l.IsDeleted).ToListAsync();
                left = [.. left.Where(l => !g.Any(p => p.Line.Id == l.Id))];
                order.InputQuantity = left.Sum(l => l.InputQuantity);
                order.InputAmount = left.Sum(l => l.InputAmount ?? 0m);
                if (left.Count == 0)
                {
                    order.Status = PrepOrderStatus.Cancelled;
                    order.Note = PurchasingRules.AppendNote(order.Note, "Hủy: hoàn tác phiếu nhận " + (receipt.ReceiptNumber ?? receipt.ReceiptNo));
                }
            }
            await db.SaveChangesAsync();
            await UndoRules.ReverseAllAsync(_ledger, rows);
            var lots = await db.MaterialLot.Where(m => !m.IsDeleted && m.GoodsReceiptLineId != null && lineIds.Contains(m.GoodsReceiptLineId.Value)).ToListAsync();
            foreach (var lot in lots)
            {
                lot.IsDeleted = true;
            }
            await db.SaveChangesAsync();
            return string.Empty;
        }
    }
}
