#nullable enable
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AppDelicare.Services.Implement
{
    /// <summary>Số dòng một bảng trong nhật ký lần nạp.</summary>
    public sealed record MasterImportLogTable(string Code, int Rows, int Error = 0, int Warn = 0, int? Db = null);

    /// <summary>Trạng thái một lần nạp, dựng lại từ nhật ký.</summary>
    public sealed class MasterImportState
    {
        public Guid BatchId { get; init; }
        public int Wave { get; set; }
        /// <summary>Nạp trong giai đoạn nạp lần đầu (InitialLoadEnabled) – chỉ lần này mới tính là đã nạp đợt.</summary>
        public bool Initial { get; set; }
        public string? FileName { get; set; }
        public string? Sha256 { get; set; }
        public DateTime? GoLive { get; set; }
        public DateTime UploadedAt { get; set; }
        public Guid? UploadedBy { get; set; }
        public string Status { get; set; } = MasterImportStatus.Checked;
        public int Total { get; set; }
        public int Error { get; set; }
        public int Warn { get; set; }
        public int Added { get; set; }
        public int Edited { get; set; }
        public int Same { get; set; }
        public List<MasterImportLogTable> Tables { get; set; } = [];
        /// <summary>Khóa cảnh báo → lý do + người ghi.</summary>
        public Dictionary<string, (string Reason, Guid? By)> Confirmed { get; } = [];
        public DateTime? SubmittedAt { get; set; }
        public Guid? SubmittedBy { get; set; }
        public Guid? ApprovalRequestId { get; set; }
        public DateTime? DecidedAt { get; set; }
        public Guid? DecidedBy { get; set; }
        public string? Reason { get; set; }
        public DateTime? LoadedAt { get; set; }
        public Guid? LoadedBy { get; set; }
        public int Inserted { get; set; }
        public int Updated { get; set; }
        public int LastSeq { get; set; }
        public bool Open => Status is MasterImportStatus.Checked or MasterImportStatus.Returned or MasterImportStatus.Recheck;
    }

    /// <summary>
    /// NAP-1 (GAP-NAP-1): lần nạp không có bảng riêng – ghi nhật ký chỉ thêm ở AuditChange (EntityName = MasterImport, IdChange = BatchId), trạng thái dựng lại từ nhật ký.
    /// Changes = JSON có <c>seq</c> tăng dần trong một lần nạp. Không ghi giá, SĐT, CCCD vào nhật ký.
    /// </summary>
    public static class MasterImportLog
    {
        public const string Entity = "MasterImport";
        public const string Checked = "Checked", Confirmed = "Confirmed", Submitted = "Submitted", Returned = "Returned", Recheck = "Recheck", Loaded = "Loaded", BookValue = "BookValue";

        public static void Add(DatabaseContext db, Guid batchId, string action, int seq, object changes, DateTime now, Guid? actor)
        {
            var json = JObject.FromObject(changes, JsonSerializer.Create(new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }));
            json.AddFirst(new JProperty("seq", seq));
            db.AuditChange.Add(new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = batchId, EntityName = Entity, Action = action, Changes = json.ToString(Formatting.None), CreatedDate = now, CreatedBy = actor, IsDeleted = false,
            });
        }

        public static async Task<List<MasterImportState>> ReadAsync(DatabaseContext db, Guid? batchId = null)
        {
            var rows = await db.AuditChange.AsNoTracking().Where(a => !a.IsDeleted && a.EntityName == Entity && a.IdChange != null && (batchId == null || a.IdChange == batchId))
                .Select(a => new { Id = a.IdChange!.Value, a.Action, a.Changes, a.CreatedDate, a.CreatedBy }).ToListAsync();
            var states = new List<MasterImportState>();
            foreach (var g in rows.Select(r => (r.Id, r.Action, r.CreatedDate, r.CreatedBy, Json: Parse(r.Changes))).GroupBy(r => r.Id))
            {
                var s = new MasterImportState { BatchId = g.Key };
                bool first = true;
                foreach (var e in g.OrderBy(x => (int?)x.Json["seq"] ?? 0).ThenBy(x => x.CreatedDate))
                {
                    s.LastSeq = Math.Max(s.LastSeq, (int?)e.Json["seq"] ?? 0);
                    if (s.Status == MasterImportStatus.Loaded) continue; // đã nạp là trạng thái cuối (vẫn đếm tiếp số thứ tự)
                    DateTime at = e.CreatedDate;
                    switch (e.Action)
                    {
                        case Checked:
                            if (first) { s.UploadedAt = at; s.UploadedBy = e.CreatedBy; first = false; }
                            s.Wave = (int?)e.Json["wave"] ?? 0; s.Initial = (bool?)e.Json["initial"] ?? false; s.FileName = (string?)e.Json["fileName"]; s.Sha256 = (string?)e.Json["sha256"]; s.GoLive = (DateTime?)e.Json["goLive"];
                            s.Total = (int?)e.Json["total"] ?? 0; s.Error = (int?)e.Json["error"] ?? 0; s.Warn = (int?)e.Json["warn"] ?? 0; s.Added = (int?)e.Json["add"] ?? 0; s.Edited = (int?)e.Json["edit"] ?? 0; s.Same = (int?)e.Json["same"] ?? 0;
                            s.Tables = e.Json["tables"]?.ToObject<List<MasterImportLogTable>>() ?? [];
                            break;
                        case Confirmed:
                            if ((string?)e.Json["key"] is not { } key) break;
                            if ((string?)e.Json["reason"] is { Length: > 0 } reason) s.Confirmed[key] = (reason, Guid.TryParse((string?)e.Json["by"], out var by) ? by : e.CreatedBy);
                            else s.Confirmed.Remove(key);
                            break;
                        case Submitted:
                            s.Status = MasterImportStatus.Pending; s.SubmittedAt = at; s.SubmittedBy = e.CreatedBy; s.ApprovalRequestId = Guid.TryParse((string?)e.Json["approvalRequestId"], out var ar) ? ar : null; s.Reason = null;
                            break;
                        case Returned:
                            s.Status = MasterImportStatus.Returned; s.DecidedAt = at; s.DecidedBy = e.CreatedBy; s.Reason = (string?)e.Json["reason"];
                            break;
                        case Recheck:
                            s.Status = MasterImportStatus.Recheck; s.DecidedAt = at; s.DecidedBy = e.CreatedBy; s.Reason = (string?)e.Json["reason"];
                            break;
                        case Loaded:
                            s.Status = MasterImportStatus.Loaded; s.LoadedAt = at; s.Inserted = (int?)e.Json["inserted"] ?? 0; s.Updated = (int?)e.Json["updated"] ?? 0; s.Reason = null;
                            if (Guid.TryParse((string?)e.Json["approvedBy"], out var ap)) { s.DecidedBy = ap; s.DecidedAt = at; }
                            s.LoadedBy = s.UploadedBy;
                            s.Tables = e.Json["tables"]?.ToObject<List<MasterImportLogTable>>() ?? s.Tables;
                            break;
                    }
                }
                states.Add(s);
            }
            // Tệp mới hơn của cùng đợt thay tệp đang mở.
            foreach (var w in states.GroupBy(s => s.Wave))
            {
                DateTime newest = w.Max(s => s.UploadedAt);
                foreach (var s in w.Where(s => s.Open && s.UploadedAt < newest)) s.Status = MasterImportStatus.Replaced;
            }
            return states;
        }

        private static JObject Parse(string? json)
        {
            try { return string.IsNullOrWhiteSpace(json) ? [] : JObject.Parse(json); }
            catch (JsonException) { return []; }
        }
    }

    /// <summary>Đợt nào đã nạp xong trong giai đoạn nạp lần đầu, tính theo bảng (mỗi bộ phận có thể nạp phần của mình).</summary>
    public static class MasterImportProgress
    {
        /// <summary>Bảng có thể không có dòng nào (công ty chưa có xe, chưa chia khu…) – không chặn đợt sau.</summary>
        public static readonly string[] Optional = ["04", "06", "08", "18", "23"];

        public static Dictionary<string, (int Rows, DateTime At)> LoadedTables(IEnumerable<MasterImportState> states)
            => states.Where(s => s.Status == MasterImportStatus.Loaded && s.Initial).SelectMany(s => s.Tables.Select(t => (t, At: s.LoadedAt ?? s.UploadedAt)))
                .GroupBy(x => x.t.Code).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.At).Select(x => (x.t.Db ?? x.t.Rows, x.At)).First());

        public static bool WaveLoaded(int wave, IReadOnlyDictionary<string, (int Rows, DateTime At)> loaded)
            => MasterImportSchema.Tables.Where(t => t.Wave == wave && !Optional.Contains(t.Code)).All(t => loaded.ContainsKey(t.Code));

        public static int? Current(IReadOnlyDictionary<string, (int Rows, DateTime At)> loaded)
            => MasterImportSchema.Waves.Select(w => (int?)w.Wave).FirstOrDefault(w => !WaveLoaded(w!.Value, loaded));
    }
}
