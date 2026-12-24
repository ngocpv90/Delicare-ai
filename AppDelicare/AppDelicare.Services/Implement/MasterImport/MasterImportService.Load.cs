#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Services.Implement
{
    public partial class MasterImportService
    {
        private static Task<IResult<T>> NotReady<T>() => Task.FromResult<IResult<T>>(Result<T>.Fail(ConstantHelper.Message.MasterImportNotReady));

        /// <summary>Đợt 3, 4 của lần nạp đầu cần người khác duyệt.</summary>
        private static bool NeedsApproval(MasterImportState s) => s.Initial && s.Wave >= 3;

        public Task<IResult<MasterImportBatchModel>> Confirm(MasterImportConfirmRequest request) => NotReady<MasterImportBatchModel>();
        public Task<IResult<MasterImportLoadResultModel>> Load(MasterImportActionRequest request) => NotReady<MasterImportLoadResultModel>();
        public Task<IResult<MasterImportBatchModel>> Submit(MasterImportActionRequest request) => NotReady<MasterImportBatchModel>();
        public Task<IResult<MasterImportLoadResultModel>> Approve(MasterImportActionRequest request) => NotReady<MasterImportLoadResultModel>();
        public Task<IResult<MasterImportBatchModel>> Return(MasterImportReturnRequest request) => NotReady<MasterImportBatchModel>();
    }
}
