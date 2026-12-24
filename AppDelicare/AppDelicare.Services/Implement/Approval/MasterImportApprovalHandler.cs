#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Implement.Approval
{
    /// <summary>Lệnh duyệt đang chạy từ màn Nhập dữ liệu gốc – hộp duyệt chung không có cờ này.</summary>
    internal static class MasterImportDecision
    {
        internal enum Mode { None, Load, Recheck }
        private static readonly AsyncLocal<Mode> Value = new();
        public static Mode Current => Value.Value;

        public static async Task<T> RunAsync<T>(Mode mode, Func<Task<T>> run)
        {
            var old = Value.Value;
            Value.Value = mode;
            try { return await run(); }
            finally { Value.Value = old; }
        }
    }

    /// <summary>
    /// NAP-1.6 (D-222): duyệt nạp dữ liệu gốc đợt 3, 4 – <c>MASTER_IMPORT</c>, mục <c>#/wf-inbox?type=sys-import</c>. BusinessId = mã lần nạp.
    /// Duyệt là ghi dữ liệu thật nên chỉ duyệt được ở màn Nhập dữ liệu gốc (đối chiếu + đánh dấu đã sao lưu); trả lại thì hộp duyệt chung cũng làm được.
    /// </summary>
    public class MasterImportApprovalHandler(IUnitOfWork unitOfWork, IClock clock) : IApprovalHandler
    {
        public const string Type = "MASTER_IMPORT";
        private const string OnlyOnScreen = "Mở màn Nhập dữ liệu gốc để duyệt: cần xem lại dữ liệu và đánh dấu Đã sao lưu trước khi nạp.";

        public string BusinessType => Type;

        public string ScreenId => MasterImportService.ScreenId;

        public string? BulkBlockReason => OnlyOnScreen;

        private async Task<MasterImportState?> StateAsync(Guid id) => (await MasterImportLog.ReadAsync(unitOfWork.DbContext, id)).FirstOrDefault();

        /// <summary>Gắn với mã băm của tệp: tệp khác thì không duyệt được.</summary>
        public async Task<string?> BuildPayloadAsync(Guid businessId) => $"{{\"type\":\"{Type}\",\"batchId\":\"{businessId}\",\"sha256\":\"{(await StateAsync(businessId))?.Sha256}\"}}";

        public async Task<string?> DescribeAsync(Guid businessId) => await StateAsync(businessId) is { } s ? $"Nạp dữ liệu gốc đợt {s.Wave} · {ApprovalSummaries.Num(s.Total)} dòng" : null;

        public async Task<ApprovalSummaryModel?> GetSummaryAsync(Guid businessId, ApprovalSummaryContext ctx)
        {
            if (await StateAsync(businessId) is not { } s) return null;
            var model = new ApprovalSummaryModel
            {
                Title = await DescribeAsync(businessId), DocumentNo = s.FileName, MainValue = ApprovalSummaries.Num(s.Total) + " dòng", Reason = "Ghi vào hệ thống một lần, không sửa ngược được bằng màn này",
                Info =
                [
                    new() { Label = "Tệp", Value = s.FileName }, new() { Label = "Ngày bắt đầu chạy thật", Value = ApprovalSummaries.Date(s.GoLive) },
                    new() { Label = "Thêm mới / sửa", Value = $"{ApprovalSummaries.Num(s.Added)} / {ApprovalSummaries.Num(s.Edited)}" },
                ],
                LineHeaders = ["Bảng", "Số dòng", "Số khác thường"],
                Lines = [.. s.Tables.Select(t => new ApprovalLineModel { Cells = [MasterImportSchema.ByCode[t.Code].Name, ApprovalSummaries.Num(t.Rows), ApprovalSummaries.Num(t.Warn)], Highlight = t.Warn > 0 })],
                LineCount = s.Tables.Count, OpenLink = $"{MasterImportService.ScreenId}?batch={businessId}",
            };
            if (s.Confirmed.Count > 0) model.Flags.Add(new ApprovalFlagModel { Text = $"{s.Confirmed.Count:N0} số khác thường đã được giữ kèm lý do" });
            return model;
        }

        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note)
            => Task.FromResult(MasterImportDecision.Current == MasterImportDecision.Mode.Load ? null : OnlyOnScreen);

        public async Task<string?> RejectAsync(Guid businessId, Guid actorUserId, string note)
        {
            if (MasterImportDecision.Current == MasterImportDecision.Mode.Recheck) return null; // màn tự ghi "kiểm lại"
            if (await StateAsync(businessId) is not { Status: MasterImportStatus.Pending } s) return "Lần nạp này không còn chờ duyệt.";
            if (note.Trim().Length < MasterImportService.ReasonMin) return $"Lý do phải từ {MasterImportService.ReasonMin} ký tự.";
            MasterImportLog.Add(unitOfWork.DbContext, businessId, MasterImportLog.Returned, s.LastSeq + 1, new { reason = note.Trim() }, clock.Now, actorUserId);
            await unitOfWork.DocumentFileRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
            return null;
        }
    }
}
