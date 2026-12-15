using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>QA-1.1 (D-190 j): chuyển phiếu nhận đang "Chờ QA" sang luồng hậu kiểm – chạy một lần, chạy lại được (lần 2 = 0).</summary>
    public partial class GoodsReceiptService
    {
        /// <summary>
        /// Phiếu <c>QcPending</c> (chỉ khi <c>Qc:Mode = POST_REVIEW</c>): dòng chưa có kết quả → Đạt theo tự đánh giá (nhận đủ số đã nhận), dòng phiếu QC ghi "chờ QA hậu kiểm"
        /// (phiếu QC giữ trống kết luận = chờ hậu kiểm); dòng hệ thống đã tự Không đạt giữ nguyên → phiếu Đạt / Đạt một phần / Không đạt → <see cref="Post"/> đúng luồng
        /// (lô, bút toán nhận, nhiệt độ, sự cố NCC, giao sơ chế khi FULL). Chạy thử: chỉ đếm, không ghi.
        /// </summary>
        public async Task<IResult<QcReleasePendingModel>> ReleaseQcPending(bool dryRun)
        {
            var model = new QcReleasePendingModel { DryRun = dryRun };
            if (!_rules.Qc.IsPostReview)
            {
                return Result<QcReleasePendingModel>.Fail(ConstantHelper.Message.QcReleaseNeedsPostReview);
            }
            var db = _unitOfWork.DbContext;
            var pending = await db.GoodsReceipt.AsNoTracking().Where(r => !r.IsDeleted && r.Status == GoodsReceiptStatus.QcPending)
                .OrderBy(r => r.ReceiptDate).ThenBy(r => r.CreatedDate).Select(r => new { r.Id, r.ReceiptNumber, r.ReceiptNo }).ToListAsync();
            model.Total = pending.Count;
            foreach (var p in pending)
            {
                string number = p.ReceiptNumber ?? p.ReceiptNo ?? p.Id.ToString("N")[..8];
                if (dryRun)
                {
                    int lines = await db.GoodsReceiptLine.AsNoTracking().CountAsync(l => l.GoodsReceiptId == p.Id && !l.IsDeleted);
                    model.ListItem.Add($"{number}: {lines} dòng → tự đánh giá + ghi sổ");
                    model.Released++;
                    continue;
                }
                string? error = await MarkSelfAssessedAsync(p.Id);
                if (error != null)
                {
                    model.ListError.Add($"{number}: {error}");
                    continue;
                }
                var posted = await Post(new GoodsReceiptPostRequest { Id = p.Id, Note = "Chuyển đổi D-190 – QA hậu kiểm, ghi sổ theo tự đánh giá của vận hành" });
                if (posted.ResponseCode != 200)
                {
                    model.ListError.Add($"{number}: đã tự đánh giá, ghi sổ lỗi – {posted.ResponseMessage}");
                    continue;
                }
                model.Released++;
                model.ListItem.Add($"{number}: đã ghi sổ");
            }
            return Result<QcReleasePendingModel>.Success(model, string.Format(ConstantHelper.Message.QcReleaseDone, dryRun ? "Chạy thử" : "Đã chạy", model.Total, model.Released, model.ListError.Count));
        }

        /// <summary>Dòng chưa kết quả → Đạt (nhận đủ); phiếu → Đạt / Đạt một phần / Không đạt theo dòng; phiếu QC giữ trống kết luận. Trả lỗi (null = OK).</summary>
        private async Task<string?> MarkSelfAssessedAsync(Guid receiptId)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                await DbLocks.DocumentAsync(db, "GoodsReceipt", receiptId);
                var receipt = await db.GoodsReceipt.FirstOrDefaultAsync(r => r.Id == receiptId && !r.IsDeleted);
                if (receipt == null || receipt.Status != GoodsReceiptStatus.QcPending)
                {
                    _unitOfWork.RollbackTransaction();
                    return ConstantHelper.Message.RecordNotFoundMessage;
                }
                var lines = await db.GoodsReceiptLine.Where(l => l.GoodsReceiptId == receiptId && !l.IsDeleted).ToListAsync();
                var lineIds = lines.Select(l => l.Id).ToList();
                var qcLines = await db.QcInspectionLine.Where(q => q.GoodsReceiptLineId != null && lineIds.Contains(q.GoodsReceiptLineId.Value) && !q.IsDeleted).ToListAsync();
                foreach (var line in lines.Where(l => IncomingQcResult.Normalize(l.QualityStatus) == null))
                {
                    line.QualityStatus = IncomingQcResult.Dat;
                    line.AcceptedQuantity = line.ReceivedQuantity;
                    line.RejectedQuantity = 0m;
                    var qc = qcLines.FirstOrDefault(q => q.GoodsReceiptLineId == line.Id);
                    if (qc != null && qc.Result == null)
                    {
                        qc.Result = IncomingQcResult.Dat;
                        qc.Remark = PurchasingRules.AppendNote(qc.Remark, "Chuyển đổi D-190 – vận hành tự đánh giá, chờ QA hậu kiểm");
                    }
                }
                var results = lines.Select(l => IncomingQcResult.Normalize(l.QualityStatus)).ToList();
                receipt.Status = results.All(r => r == IncomingQcResult.KhongDat) ? GoodsReceiptStatus.Rejected
                    : results.Any(r => r != IncomingQcResult.Dat) ? GoodsReceiptStatus.PartiallyAccepted
                    : GoodsReceiptStatus.Accepted;
                await db.SaveChangesAsync();
                _unitOfWork.CommitTransaction();
                return null;
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " MarkSelfAssessed: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }
        }
    }
}
