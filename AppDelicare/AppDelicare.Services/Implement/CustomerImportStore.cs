using System.Collections.Concurrent;
using System.Threading.Channels;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request;

namespace AppDelicare.Services.Implement
{
    /// <summary>CUST-1.B: 1 khách đọc từ file (đã kiểm). Request dựng sẵn để bước xác nhận không đọc lại file.</summary>
    public sealed class CustomerImportItem
    {
        public string Ref { get; set; } = string.Empty;
        public int Row { get; set; }
        public CustomerRequest Request { get; set; } = new();
        public bool Valid { get; set; }
        public Guid? ExistingId { get; set; }
        public string? ExistingCode { get; set; }
    }

    /// <summary>CUST-1.B: 1 lần nhập – kết quả kiểm tra + tiến độ xác nhận (chỉ trong bộ nhớ, mất khi API khởi động lại – Q3 anh duyệt 18/12).</summary>
    public sealed class CustomerImportJob
    {
        public Guid ImportId { get; init; } = Guid.NewGuid();
        public Guid UserId { get; init; }
        public string? UserName { get; init; }
        public string? FileName { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime ExpiresAt { get; set; }
        public byte[] File { get; init; } = [];
        public List<CustomerImportItem> Items { get; } = [];
        public CustomerImportCheckModel Check { get; set; } = new();
        /// <summary>(sheet, dòng, cột 1-based) → lỗi – tô đỏ ở file lỗi.</summary>
        public List<(string Sheet, int Row, int Col, string Message)> Cells { get; } = [];
        public string Status { get; set; } = "Checked";
        public string? Mode { get; set; }
        public int ToProcess { get; set; }
        public int Processed;
        public int Created;
        public int Updated;
        public int Skipped;
        public int Failed;
        public DateTime? FinishedAt { get; set; }
        public ConcurrentBag<CustomerImportErrorModel> ListFailed { get; } = [];
        private int _committing;
        /// <summary>Chặn xác nhận 2 lần cùng importId (đồng thời hoặc lần sau).</summary>
        public bool TryBeginCommit() => Interlocked.CompareExchange(ref _committing, 1, 0) == 0;

        public CustomerImportStatusModel ToStatus() => new()
        {
            ImportId = ImportId, FileName = FileName, UserName = UserName, Status = Status, Mode = Mode, CreatedAt = CreatedAt, FinishedAt = FinishedAt,
            Total = Check.Total, ToProcess = ToProcess, Processed = Processed, Created = Created, Updated = Updated, Skipped = Skipped, Failed = Failed,
            CheckError = Check.Error, ListFailed = [.. ListFailed.OrderBy(x => x.Row)],
        };
    }

    /// <summary>
    /// CUST-1.B (D-205 k, Q3 anh duyệt 18/12 – MẪU MỚI): kho tạm các lần nhập + hàng đợi nền (Channel) cho lần nhập lớn.
    /// Singleton; <c>CustomerImportWorker</c> (BackgroundService trong WebApi) đọc hàng đợi. Tiến độ chỉ trong bộ nhớ.
    /// </summary>
    public sealed class CustomerImportStore
    {
        private readonly ConcurrentDictionary<Guid, CustomerImportJob> _jobs = new();
        public Channel<Guid> Queue { get; } = Channel.CreateUnbounded<Guid>();

        public void Add(CustomerImportJob job, DateTime now)
        {
            Purge(now);
            _jobs[job.ImportId] = job;
        }

        public CustomerImportJob? Get(Guid importId) => _jobs.TryGetValue(importId, out var j) ? j : null;

        /// <summary>Lần nhập đang chạy / vừa xong (chưa hết hạn) – cho Lịch sử nhập.</summary>
        public IEnumerable<CustomerImportJob> Active() => _jobs.Values.Where(x => x.Status is "Queued" or "Running");

        /// <summary>Bỏ lần kiểm quá hạn chưa xác nhận; lần đã xong giữ thêm 1 ngày (xem lại kết quả / file lỗi).</summary>
        public void Purge(DateTime now)
        {
            foreach (var j in _jobs.Values)
            {
                bool old = j.Status == "Checked" ? j.ExpiresAt < now : j.Status is "Done" or "Failed" && j.FinishedAt < now.AddDays(-1);
                if (old) _jobs.TryRemove(j.ImportId, out _);
            }
        }
    }
}
