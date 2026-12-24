#nullable enable
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;

namespace AppDelicare.Services.Interface
{
    /// <summary>NAP-1 (D-222): màn Nhập dữ liệu gốc – đọc tệp, kiểm tra, xác nhận, gửi duyệt, nạp. Làn 1.</summary>
    public interface IMasterImportService
    {
        Task<IResult<MasterImportOverviewModel>> GetOverview();
        Task<IResult<MasterImportBatchModel>> Check(Stream file, string? fileName, long length);
        Task<IResult<MasterImportBatchModel>> GetBatch(Guid batchId);
        Task<IResults<MasterImportRowModel>> GetRows(MasterImportRowsRequest request);
        Task<IResult<MasterImportBatchModel>> Confirm(MasterImportConfirmRequest request);
        /// <summary>Đợt 1, 2: nạp ngay (không cần duyệt).</summary>
        Task<IResult<MasterImportLoadResultModel>> Load(MasterImportActionRequest request);
        /// <summary>Đợt 3, 4: gửi duyệt.</summary>
        Task<IResult<MasterImportBatchModel>> Submit(MasterImportActionRequest request);
        /// <summary>Đợt 3, 4: duyệt và nạp trong một giao dịch.</summary>
        Task<IResult<MasterImportLoadResultModel>> Approve(MasterImportActionRequest request);
        Task<IResult<MasterImportBatchModel>> Return(MasterImportReturnRequest request);
        Task<IResult<FileContentModel>> Download(Guid batchId);
        /// <summary>Bộ mẫu 23 bảng cố định.</summary>
        Task<IResult<FileContentModel>> GetTemplate();
    }

    /// <summary>NAP-1.7: đếm lại, đối chiếu, lịch sử. Làn 2 cài đặt (MasterImportReconcileService).</summary>
    public interface IMasterImportReconcileService
    {
        /// <summary>Đếm từ DB số bản ghi (chưa xóa) có khóa nằm trong <paramref name="rows"/>. Chạy TRONG giao dịch nạp, sau khi ghi: chỉ đọc, không mở giao dịch.</summary>
        Task<List<MasterImportCountModel>> CountAsync(MasterImportContext context, IReadOnlyList<MasterImportTableRows> rows);
        Task<IResult<MasterImportReconcileModel>> GetReconcile();
        Task<IResult<bool>> SaveBookValue(MasterImportBookValueRequest request);
        Task<IResults<MasterImportHistoryModel>> GetHistory();
    }

    /// <summary>
    /// NAP-1: ghi một bảng của bộ mẫu. Gọi lần lượt theo <see cref="Order"/> trong MỘT giao dịch do <see cref="IMasterImportService"/> mở; dòng đã qua kiểm tra.
    /// Trả câu lỗi (tiếng Việt, kèm số dòng) → hoàn tác cả đợt; ném lỗi → hoàn tác cả đợt. Không tự commit / rollback giao dịch ngoài.
    /// </summary>
    public interface IMasterImportWriter
    {
        /// <summary>Mã bảng "01" … "23".</summary>
        string Table { get; }
        int Order { get; }
        Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows);
    }

    /// <summary>Dòng đã đọc và chuẩn hóa. Giá trị theo tiêu đề cột mẫu (bỏ dấu *): string, decimal, DateTime, TimeSpan, bool; ô trống = null.</summary>
    public sealed class MasterImportRow
    {
        public int Row { get; init; }
        public Dictionary<string, object?> Values { get; init; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>ADD · EDIT · SAME.</summary>
        public string Change { get; set; } = "ADD";
        public string? Text(string column) => Values.GetValueOrDefault(column) as string;
        public decimal? Number(string column) => Values.GetValueOrDefault(column) as decimal?;
        public DateTime? Date(string column) => Values.GetValueOrDefault(column) as DateTime?;
        public TimeSpan? Time(string column) => Values.GetValueOrDefault(column) as TimeSpan?;
        /// <summary>Ô Có / Không; trống = false.</summary>
        public bool Yes(string column) => Values.GetValueOrDefault(column) is true;
    }

    public sealed record MasterImportTableRows(string Table, string Name, IReadOnlyList<MasterImportRow> Rows);

    /// <summary>Ngữ cảnh một lần nạp – dùng chung cho mọi bảng trong đợt.</summary>
    public sealed class MasterImportContext
    {
        public required Guid BatchId { get; init; }
        public required int Wave { get; init; }
        public required DatabaseContext Db { get; init; }
        public required IUnitOfWork UnitOfWork { get; init; }
        /// <summary>Ngày phục vụ đầu tiên (HUONG_DAN!C5).</summary>
        public required DateTime GoLiveDate { get; init; }
        public required DateTime Now { get; init; }
        public required Guid UploadedBy { get; init; }
        /// <summary>null ở đợt 1, 2.</summary>
        public Guid? ApprovedBy { get; init; }
        /// <summary>Mọi bảng của đợt (vd. bảng 20 cần giá suất ở bảng 21).</summary>
        public IReadOnlyList<MasterImportTableRows> Tables { get; init; } = [];
        public int Inserted { get; set; }
        public int Updated { get; set; }
        public List<string> Notes { get; } = [];
    }
}
