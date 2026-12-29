using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>XNK-1.7 (D-218 i) – làn D: người làm của phiếu xuất kho (danh sách; chi tiết + bản in qua <see cref="GetDetail"/> → <see cref="XnkActorRules.FillIssueAsync"/>).</summary>
    public partial class MaterialIssueService
    {
        /// <summary>Số ngày mặc định của danh sách Chứng từ kho (khớp FE kho-docs.js – 90 ngày).</summary>
        public const int ActorListDays = 90;

        public async Task<IResults<XnkDocActorSummaryModel>> GetActorList(DateTime? fromDate)
        {
            try
            {
                var from = (fromDate ?? _clock.Today.AddDays(1 - ActorListDays)).Date;
                var issues = await _unitOfWork.DbContext.MaterialIssue.AsNoTracking()
                    .Where(i => !i.IsDeleted && (i.IssueDate >= from || i.CreatedDate >= from)).ToListAsync();
                var steps = await XnkActorRules.IssueStepsAsync(_unitOfWork.DbContext, issues, withCreated: false, withCancel: false);
                var list = issues.Select(i => new XnkDocActorSummaryModel { Id = i.Id, ListStep = steps.GetValueOrDefault(i.Id) ?? [] }).ToList();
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
