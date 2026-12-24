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

        private const int ReasonMin = 5, ReasonMax = 500;

        /// <summary>NAP-1.2: giữ một số khác thường kèm lý do; lý do trống = bỏ xác nhận.</summary>
        public async Task<IResult<MasterImportBatchModel>> Confirm(MasterImportConfirmRequest request)
        {
            var (state, access, error, forbidden) = await FindAsync(request.BatchId);
            if (state == null) return forbidden ? Forbid<MasterImportBatchModel>() : Result<MasterImportBatchModel>.Fail(error!);
            if (!IsImporter(access, state)) return Forbid<MasterImportBatchModel>();
            if (!state.Open) return Result<MasterImportBatchModel>.Fail(ClosedMessage(state));
            if (await CheckOfAsync(state) is not { } check) return Result<MasterImportBatchModel>.Fail(FileMissing);
            string key = request.Key?.Trim() ?? string.Empty;
            string? reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
            if (!check.Items.Any(i => i.Group == MasterImportGroup.Warn && i.Key == key)) return Result<MasterImportBatchModel>.Fail("Dòng này không còn trong danh sách cần xác nhận. Mở lại bước Kiểm tra.");
            if (reason != null && (reason.Length < ReasonMin || reason.Length > ReasonMax)) return Result<MasterImportBatchModel>.Fail($"Lý do phải từ {ReasonMin} đến {ReasonMax} ký tự.");
            MasterImportLog.Add(_unitOfWork.DbContext, state.BatchId, MasterImportLog.Confirmed, ++state.LastSeq, new { key, reason }, clock.Now, access.UserId);
            await _unitOfWork.DocumentFileRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
            if (reason != null) state.Confirmed[key] = (reason, access.UserId);
            else state.Confirmed.Remove(key);
            return Result<MasterImportBatchModel>.Success(await BatchModelAsync(state, access, check), reason != null ? "Đã ghi lý do." : "Đã bỏ xác nhận.");
        }

        private static string ClosedMessage(MasterImportState s) => s.Status switch
        {
            MasterImportStatus.Pending => "Tệp đang chờ duyệt nên không sửa được. Người duyệt trả lại thì mới sửa tiếp.",
            MasterImportStatus.Loaded => "Lần này đã nạp xong.",
            _ => "Đã có tệp mới hơn thay tệp này. Mở lại màn để xem tệp mới.",
        };

        /// <summary>Đợt 3, 4 của lần nạp đầu cần người khác duyệt.</summary>
        private static bool NeedsApproval(MasterImportState s) => s.Initial && s.Wave >= 3;

        public Task<IResult<MasterImportLoadResultModel>> Load(MasterImportActionRequest request) => NotReady<MasterImportLoadResultModel>();
        public Task<IResult<MasterImportBatchModel>> Submit(MasterImportActionRequest request) => NotReady<MasterImportBatchModel>();
        public Task<IResult<MasterImportLoadResultModel>> Approve(MasterImportActionRequest request) => NotReady<MasterImportLoadResultModel>();
        public Task<IResult<MasterImportBatchModel>> Return(MasterImportReturnRequest request) => NotReady<MasterImportBatchModel>();
    }
}
