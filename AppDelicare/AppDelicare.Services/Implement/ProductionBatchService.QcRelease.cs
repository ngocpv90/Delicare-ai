using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>QA-1.1 (D-190 j): mẻ đang Chờ QC (không Tạm giữ) → tự Đạt nếu đủ điều kiện – chạy một lần, chạy lại được.</summary>
    public partial class ProductionBatchService
    {
        /// <summary>
        /// Chỉ khi <c>Qc:Mode = POST_REVIEW</c>: mỗi mẻ <c>QcPending</c> không bị giữ chạy đúng điều kiện tự Đạt (<see cref="AutoPassAsync"/> – lõi, sản lượng);
        /// thiếu điều kiện → giữ Chờ QC, trả điều kiện còn thiếu (bếp ghi bổ sung / đun lại). Đạt → tự sinh lệnh đóng gói như luồng thường. Chạy thử: không ghi.
        /// </summary>
        public async Task<IResult<QcReleasePendingModel>> ReleaseQcPending(bool dryRun)
        {
            var model = new QcReleasePendingModel { DryRun = dryRun };
            if (!_rules.Qc.IsPostReview)
            {
                return Result<QcReleasePendingModel>.Fail(ConstantHelper.Message.QcReleaseNeedsPostReview);
            }
            var ids = await _unitOfWork.DbContext.ProductionBatch.AsNoTracking()
                .Where(b => !b.IsDeleted && b.Status == ProductionBatchStatus.QcPending && b.QcStatus != BatchQcStatus.Hold)
                .OrderBy(b => b.CreatedDate).Select(b => b.Id).ToListAsync();
            model.Total = ids.Count;
            foreach (Guid id in ids)
            {
                var warnings = new List<string>();
                ProductionBatch batch;
                using (var tran = await _unitOfWork.OpenTransaction())
                {
                    try
                    {
                        batch = _unitOfWork.ProductionBatchRepository.GetSingle(b => b.Id == id && !b.IsDeleted)!;
                        await AutoPassAsync(batch, warnings);
                        if (batch.Status != ProductionBatchStatus.Passed || dryRun)
                        {
                            _unitOfWork.RollbackTransaction();
                            _unitOfWork.DbContext.ChangeTracker.Clear();
                        }
                        else
                        {
                            _unitOfWork.ProductionBatchRepository.Update(batch);
                            await _unitOfWork.ProductionBatchRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                            _unitOfWork.CommitTransaction();
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Error(string.Concat("[", GetType().Name, "]", " ReleaseQcPending: ", ex.ToString()));
                        _unitOfWork.RollbackTransaction();
                        _unitOfWork.DbContext.ChangeTracker.Clear();
                        throw;
                    }
                }
                string number = Number(batch);
                if (batch.Status != ProductionBatchStatus.Passed)
                {
                    model.ListError.Add(number + ": " + string.Join("; ", warnings));
                    continue;
                }
                model.Released++;
                model.ListItem.Add(number + (dryRun ? ": sẽ tự Đạt" : ": đã tự Đạt"));
                if (!dryRun && _rules.PackingAutoGenerateOnPass)
                {
                    var packing = await _services.GetRequiredService<IPackingOrderService>().GenerateFromBatch(new PackingOrderGenerateRequest { ProductionBatchId = batch.Id, Note = "Hệ thống tự sinh khi mẻ Đạt (chuyển đổi D-190)" });
                    if (packing.ResponseCode != 200)
                    {
                        model.ListItem.Add(string.Format(ConstantHelper.Message.PackingAutoFailed, number, packing.ResponseMessage));
                    }
                }
            }
            return Result<QcReleasePendingModel>.Success(model, string.Format(ConstantHelper.Message.QcReleaseDone, dryRun ? "Chạy thử" : "Đã chạy", model.Total, model.Released, model.ListError.Count));
        }
    }
}
