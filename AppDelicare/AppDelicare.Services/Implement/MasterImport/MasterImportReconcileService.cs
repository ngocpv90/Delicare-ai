#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Implement
{
    /// <summary>NAP-1.7 (làn 2 cài đặt): đếm lại, đối chiếu, lịch sử nạp. Khung rỗng của NAP-1.0 – trả danh sách trống / chưa có.</summary>
    public class MasterImportReconcileService : IMasterImportReconcileService
    {
        public Task<List<MasterImportCountModel>> CountAsync(MasterImportContext context, IReadOnlyList<MasterImportTableRows> rows)
            => Task.FromResult(new List<MasterImportCountModel>());

        public Task<IResult<MasterImportReconcileModel>> GetReconcile()
            => Task.FromResult<IResult<MasterImportReconcileModel>>(Result<MasterImportReconcileModel>.Fail(ConstantHelper.Message.MasterImportNotReady));

        public Task<IResult<bool>> SaveBookValue(MasterImportBookValueRequest request)
            => Task.FromResult<IResult<bool>>(Result<bool>.Fail(ConstantHelper.Message.MasterImportNotReady, false));

        public Task<IResults<MasterImportHistoryModel>> GetHistory()
            => Task.FromResult<IResults<MasterImportHistoryModel>>(Results<MasterImportHistoryModel>.Fail(ConstantHelper.Message.MasterImportNotReady));
    }
}
