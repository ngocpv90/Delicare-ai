using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Messaging;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>QA-1.1 (D-190 c): hậu kiểm hàng nhập – phiếu đã ghi sổ khi lưu (Qc:Mode POST_REVIEW), QA kết luận sau.</summary>
    public partial class QcInspectionService
    {
        /// <summary>
        /// Gọi trong transaction của <see cref="Conclude"/>. Đạt → chỉ ghi kết quả + người kiểm (hàng đã đi tiếp). Không đạt / Đạt một phần (nhận xét bắt buộc) →
        /// lô của dòng → Tạm giữ (phần còn lại bị chặn xuất – InventoryLotRules), QcStatus lô = kết quả, sự cố NCC (hàm chung), báo kho / mua hàng / QA.
        /// Không đảo bút toán nhận: hàng đã dùng → truy xuất + trả NCC phần còn lại làm ở Hậu kiểm QA (QA-1.2). Người lập phiếu không tự hậu kiểm (D-184 e).
        /// </summary>
        private async Task<IResult<GoodsReceiptDetailModel>> ReviewPostedAsync(QcInspection inspection, GoodsReceipt receipt, QcInspectionConcludeRequest request)
        {
            var db = _unitOfWork.DbContext;
            if (await IsSelfConcludeAsync(db, receipt.CreatedBy))
            {
                _unitOfWork.RollbackTransaction();
                return Result<GoodsReceiptDetailModel>.Fail(ConstantHelper.Message.QcSelfConcludeBlocked);
            }
            var lines = _unitOfWork.GoodsReceiptLineRepository.GetAll().Where(l => l.GoodsReceiptId == receipt.Id && !l.IsDeleted).OrderBy(l => l.CreatedDate).ToList();
            var qcLines = _unitOfWork.QcInspectionLineRepository.GetAll().Where(q => q.QCInspectionId == inspection.Id && !q.IsDeleted).ToList();
            var ingredientIds = lines.Select(l => l.IngredientId).Distinct().ToList();
            var names = await db.Ingredient.AsNoTracking().Where(i => ingredientIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name);
            var inputs = (request.ListLine ?? []).GroupBy(l => l.GoodsReceiptLineId).ToDictionary(g => g.Key, g => g.Last());
            var missing = lines.Where(l => !inputs.ContainsKey(l.Id)).Select(l => names.GetValueOrDefault(l.IngredientId) ?? l.Id.ToString()).ToList();
            if (missing.Count != 0)
            {
                _unitOfWork.RollbackTransaction();
                return Result<GoodsReceiptDetailModel>.Fail(string.Format(ConstantHelper.Message.QcLineMissing, string.Join(", ", missing)));
            }
            var decided = new List<(GoodsReceiptLine Line, string Result, string? Remark)>();
            foreach (var line in lines)
            {
                var input = inputs[line.Id];
                string name = names.GetValueOrDefault(line.IngredientId) ?? line.IngredientId.ToString();
                string? result = IncomingQcResult.Normalize(input.Result);
                string? remark = string.IsNullOrWhiteSpace(input.Remark) ? null : input.Remark.Trim();
                // Dòng hệ thống đã tự Không đạt (vùng loại) giữ Không đạt.
                if (IncomingQcResult.Normalize(line.QualityStatus) == IncomingQcResult.KhongDat)
                {
                    result = IncomingQcResult.KhongDat;
                    remark ??= qcLines.FirstOrDefault(q => q.GoodsReceiptLineId == line.Id)?.Remark;
                }
                string? error = result == null ? string.Format(ConstantHelper.Message.QcResultInvalid, name)
                    : result != IncomingQcResult.Dat && remark == null ? string.Format(ConstantHelper.Message.QcRemarkRequired, name, result)
                    : null;
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<GoodsReceiptDetailModel>.Fail(error);
                }
                decided.Add((line, result!, remark));
            }
            var held = new List<string>();
            foreach (var (line, result, remark) in decided)
            {
                var qc = qcLines.FirstOrDefault(q => q.GoodsReceiptLineId == line.Id);
                if (qc == null)
                {
                    qc = new QcInspectionLine { Id = Guid.NewGuid(), QCInspectionId = inspection.Id, IngredientId = line.IngredientId, GoodsReceiptLineId = line.Id };
                    _unitOfWork.QcInspectionLineRepository.Add(qc);
                }
                else
                {
                    _unitOfWork.QcInspectionLineRepository.Update(qc);
                }
                qc.Result = result;
                qc.Remark = PurchasingRules.AppendNote(qc.Remark, remark == null ? "QA hậu kiểm: Đạt" : $"QA hậu kiểm: {IncomingQcResult.Label(result)} – {remark}");
                if (result == IncomingQcResult.Dat || line.LotId is not { } lotId)
                {
                    continue;
                }
                var lot = _unitOfWork.MaterialLotRepository.GetSingle(l => l.Id == lotId && !l.IsDeleted);
                if (lot == null)
                {
                    continue;
                }
                lot.QcStatus = lot.QualityStatus = result;
                lot.Status = MaterialLotStatus.OnHold;
                lot.Note = PurchasingRules.AppendNote(lot.Note, $"Tạm giữ – QA hậu kiểm {IncomingQcResult.Label(result)}: {remark}");
                _unitOfWork.MaterialLotRepository.Update(lot);
                line.QualityStatus = result;
                _unitOfWork.GoodsReceiptLineRepository.Update(line);
                held.Add($"{names.GetValueOrDefault(line.IngredientId)} – lô {lot.LotNumber}: {IncomingQcResult.Label(result)} ({remark})");
            }
            var results = decided.Select(d => d.Result).ToList();
            inspection.Result = results.All(r => r == IncomingQcResult.Dat) ? IncomingQcResult.Dat
                : results.All(r => r == IncomingQcResult.KhongDat) ? IncomingQcResult.KhongDat
                : IncomingQcResult.DatMotPhan;
            inspection.InspectionDate = _clock.Now;
            Guid? inspector = request.InspectorEmployeeId is { } chosen && chosen != Guid.Empty ? chosen
                : inspection.InspectorEmployeeId ?? (_currentActor.Actor is { } who ? (await Identity.PersonLink.EmployeeOfUserAsync(db, who.UserId))?.Id : null);
            if (inspector != null)
            {
                inspection.InspectorEmployeeId = inspection.InspectorId = inspector;
            }
            inspection.Note = PurchasingRules.AppendNote(inspection.Note, request.Note);
            _unitOfWork.QcInspectionRepository.Update(inspection);
            Guid? issueId = null;
            if (held.Count != 0)
            {
                var po = receipt.PurchaseOrderId is { } poId ? await db.PurchaseOrder.AsNoTracking().FirstOrDefaultAsync(p => p.Id == poId) : null;
                string severity = decided.Any(d => d.Result == IncomingQcResult.KhongDat) ? ReceivingCode.SeverityHigh : ReceivingCode.SeverityMedium;
                string description = $"Phiếu nhập {receipt.ReceiptNumber ?? receipt.ReceiptNo} (PO {po?.PurchaseOrderNumber ?? po?.PONo}) – QA hậu kiểm sau ghi sổ, lô phần còn lại tạm giữ: " + string.Join("; ", held);
                (issueId, bool created) = await SupplierIssueRules.EnsureAsync(_unitOfWork, receipt.SupplierId, receipt.PurchaseOrderId, receipt.Id, ReceivingCode.IssueTypeQuality,
                    severity, description, _clock.Now, _rules.SupplierIssueDueDays);
                if (!created && _unitOfWork.SupplierIssueRepository.GetSingle(s => s.Id == issueId) is { } open)
                {
                    // Phiếu đã có sự cố đang mở (vd nhận có điều kiện) → nối nội dung hậu kiểm, nâng mức nếu Không đạt (không lập trùng).
                    string merged = PurchasingRules.AppendNote(open.Description, description) ?? description;
                    open.Description = merged.Length > 2000 ? merged[..2000] : merged;
                    if (severity == ReceivingCode.SeverityHigh)
                    {
                        open.Severity = severity;
                    }
                    _unitOfWork.SupplierIssueRepository.Update(open);
                }
            }
            await _unitOfWork.QcInspectionRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            if (held.Count != 0)
            {
                await BusinessNotifier.ToMenusAsync(_notifications, db, NotificationCatalog.QcIncomingFail, ["#/scm-gr", "#/scm-po", "#/qc-inspection"],
                    new { title = "Phiếu nhập " + receipt.ReceiptNumber, detail = "QA hậu kiểm không đạt – lô phần còn lại tạm giữ", lines = held },
                    $"{NotificationCatalog.QcIncomingFail}:{receipt.Id:N}:review");
            }
            _unitOfWork.CommitTransaction();
            var detail = await _goodsReceiptService.DetailAsync(receipt.Id);
            detail!.SupplierIssueId = issueId ?? detail.SupplierIssueId;
            return Result<GoodsReceiptDetailModel>.Success(detail, held.Count != 0 ? ConstantHelper.Message.QcReviewHeld : ConstantHelper.Message.QcReviewPassed);
        }
    }
}
