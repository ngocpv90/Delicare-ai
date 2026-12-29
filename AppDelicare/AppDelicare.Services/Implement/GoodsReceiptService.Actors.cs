using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>XNK-1.7 (D-218 i) – làn D: người làm của phiếu nhận hàng (danh sách; chi tiết / trang chi tiết / bản in qua GetDetail, GetOverview → <see cref="XnkActorRules.FillReceiptAsync"/>).</summary>
    public partial class GoodsReceiptService
    {
        /// <summary>Số ngày mặc định của danh sách Chứng từ kho (khớp FE kho-docs.js – 90 ngày).</summary>
        public const int ActorListDays = 90;

        public async Task<IResults<XnkDocActorSummaryModel>> GetActorList(DateTime? fromDate)
        {
            try
            {
                var from = (fromDate ?? _clock.Today.AddDays(1 - ActorListDays)).Date;
                var receipts = await _unitOfWork.DbContext.GoodsReceipt.AsNoTracking()
                    .Where(r => !r.IsDeleted && (r.ReceiptDate >= from || r.CreatedDate >= from)).ToListAsync();
                var steps = await XnkActorRules.ReceiptListStepsAsync(_unitOfWork.DbContext, receipts);
                var list = receipts.Select(r => new XnkDocActorSummaryModel { Id = r.Id, ListStep = steps.GetValueOrDefault(r.Id) ?? [] }).ToList();
                return new Results<XnkDocActorSummaryModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = list.Count };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetActorList: ", ex.ToString()));
                throw;
            }
        }
    }
}
