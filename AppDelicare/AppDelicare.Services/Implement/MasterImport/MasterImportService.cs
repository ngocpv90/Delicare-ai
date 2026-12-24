#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Implement
{
    /// <summary>NAP-1 (D-222): nhập dữ liệu gốc bằng bộ mẫu 23 bảng. Khung rỗng của NAP-1.0 – hợp đồng ở docs/claude/NAP1_HOP_DONG.md.</summary>
    public partial class MasterImportService : IMasterImportService
    {
        private static Task<IResult<T>> NotReady<T>() => Task.FromResult<IResult<T>>(Result<T>.Fail(ConstantHelper.Message.MasterImportNotReady));

        public Task<IResult<MasterImportOverviewModel>> GetOverview() => NotReady<MasterImportOverviewModel>();
        public Task<IResult<MasterImportBatchModel>> Check(Stream file, string? fileName, long length) => NotReady<MasterImportBatchModel>();
        public Task<IResult<MasterImportBatchModel>> GetBatch(Guid batchId) => NotReady<MasterImportBatchModel>();
        public Task<IResults<MasterImportRowModel>> GetRows(MasterImportRowsRequest request)
            => Task.FromResult<IResults<MasterImportRowModel>>(Results<MasterImportRowModel>.Fail(ConstantHelper.Message.MasterImportNotReady));
        public Task<IResult<MasterImportBatchModel>> Confirm(MasterImportConfirmRequest request) => NotReady<MasterImportBatchModel>();
        public Task<IResult<MasterImportLoadResultModel>> Load(MasterImportActionRequest request) => NotReady<MasterImportLoadResultModel>();
        public Task<IResult<MasterImportBatchModel>> Submit(MasterImportActionRequest request) => NotReady<MasterImportBatchModel>();
        public Task<IResult<MasterImportLoadResultModel>> Approve(MasterImportActionRequest request) => NotReady<MasterImportLoadResultModel>();
        public Task<IResult<MasterImportBatchModel>> Return(MasterImportReturnRequest request) => NotReady<MasterImportBatchModel>();
        public Task<IResult<FileContentModel>> Download(Guid batchId) => NotReady<FileContentModel>();
        public Task<IResult<FileContentModel>> GetTemplate() => NotReady<FileContentModel>();
    }
}
