#nullable enable
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;
using System.Globalization;
using System.Text.Json;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// NAP-1.7 (D-222, làn 2): đếm lại sau khi nạp (<c>.Count.cs</c>), 8 dòng đối chiếu (<c>.Checks.cs</c>), số kế toán nhập tay, lịch sử nạp.
    /// Không thêm bảng (GAP-NAP-1): mọi mốc đọc từ nhật ký <c>AuditChange</c> (EntityName = MasterImport), chỉ ghi thêm.
    /// </summary>
    public partial class MasterImportReconcileService(IUnitOfWork unitOfWork, ICurrentActor currentActor, IPermissionService permissions, IClock clock,
        IUomConversionService uom, IOptions<DocumentStorageOptions> storage) : IMasterImportReconcileService
    {
        public const string Entity = "MasterImport", Screen = "sys-import", BookValueAction = "BookValue";
        private const int MaxDetail = 200, MaxHistory = 200;
        private const string NoRight = "Bạn chưa có quyền xem đối chiếu và lịch sử nhập dữ liệu gốc.";
        private const string AmountRequired = "Nhập số tiền tồn kho theo sổ kế toán, từ 0 đồng trở lên.";
        private const string BookSaved = "Đã lưu số kế toán.";
        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
        private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        private DatabaseContext Db => unitOfWork.DbContext;

        // ================================================================ Nhật ký
        private sealed record LogTable(string Code, int Rows, int Db);
        private sealed record LogRow(Guid Id, string Action, DateTime At, Guid? By, JsonElement Data)
        {
            public int Int(string name) => Data.ValueKind == JsonValueKind.Object && Data.TryGetProperty(name, out var v) && v.TryGetInt32(out int n) ? n : 0;
            public Guid? Guid(string name) => Text(name) is { } s && System.Guid.TryParse(s, out var g) ? g : null;
            public string? Text(string name) => Data.ValueKind == JsonValueKind.Object && Data.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            public decimal? Number(string name) => Data.ValueKind == JsonValueKind.Object && Data.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : null;
            public List<LogTable> Tables()
            {
                if (Data.ValueKind != JsonValueKind.Object || !Data.TryGetProperty("tables", out var list) || list.ValueKind != JsonValueKind.Array) return [];
                return [.. list.EnumerateArray().Select(t => new LogTable(
                    t.TryGetProperty("code", out var c) ? c.GetString() ?? string.Empty : string.Empty,
                    t.TryGetProperty("rows", out var r) && r.TryGetInt32(out int rows) ? rows : 0,
                    t.TryGetProperty("db", out var d) && d.TryGetInt32(out int db) ? db : 0))];
            }
        }

        private static LogRow Read(AuditChange a)
        {
            JsonElement data = default;
            try
            {
                if (!string.IsNullOrWhiteSpace(a.Changes)) data = JsonDocument.Parse(a.Changes).RootElement.Clone();
            }
            catch (JsonException ex)
            {
                Log.Warning("MasterImport: dòng nhật ký {Id} không đọc được ({Message})", a.Id, ex.Message);
            }
            return new LogRow(a.IdChange ?? System.Guid.Empty, a.Action ?? string.Empty, a.CreatedDate, a.CreatedBy, data);
        }

        private async Task<List<LogRow>> LogAsync(params string[] actions)
            => [.. (await Db.AuditChange.AsNoTracking().Where(a => !a.IsDeleted && a.EntityName == Entity && a.Action != null && actions.Contains(a.Action))
                .OrderBy(a => a.CreatedDate).ToListAsync()).Select(Read)];

        // ================================================================ Quyền
        private async Task<(Guid UserId, bool Full, bool Any)> RightsAsync()
        {
            Guid user = currentActor.RequireActor().UserId;
            var p = await permissions.GetAsync(user);
            bool full = permissions.IsAllowed(p, Screen, PermissionAction.Import) || permissions.IsAllowed(p, Screen, PermissionAction.Approve);
            return (user, full, full || p.Menus.Values.Any(m => m.Import));
        }

        // ================================================================ Số kế toán
        public async Task<IResult<bool>> SaveBookValue(MasterImportBookValueRequest request)
        {
            var (user, full, _) = await RightsAsync();
            if (!full)
            {
                return new Result<bool> { ResponseCode = 403, ResponseMessage = NoRight };
            }
            if (request.Amount is not >= 0m)
            {
                return Result<bool>.Fail(AmountRequired, false);
            }
            string? note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            Db.AuditChange.Add(new AuditChange
            {
                Id = System.Guid.NewGuid(), IdChange = null, EntityName = Entity, Action = BookValueAction, IsDeleted = false, CreatedDate = clock.Now, CreatedBy = user,
                Changes = JsonSerializer.Serialize(new { amount = Math.Round(request.Amount.Value, 0), note = note is { Length: > 500 } ? note[..500] : note }, Json),
            });
            await Db.SaveChangesAsync();
            return Result<bool>.Success(true, BookSaved);
        }

        // ================================================================ Lịch sử
        public async Task<IResults<MasterImportHistoryModel>> GetHistory()
        {
            var (user, full, any) = await RightsAsync();
            if (!any)
            {
                return new Results<MasterImportHistoryModel> { ResponseCode = 403, ResponseMessage = NoRight, ListData = [] };
            }
            var batches = (await LogAsync("Checked", "Submitted", "Returned", "Recheck", "Loaded")).GroupBy(r => r.Id)
                .Where(g => g.Key != System.Guid.Empty && g.Any(r => r.Action == "Checked"))
                .Select(g =>
                {
                    var rows = g.ToList();
                    return new { Id = g.Key, First = rows.First(r => r.Action == "Checked"), Check = rows.Last(r => r.Action == "Checked"), Last = rows[^1], Load = rows.LastOrDefault(r => r.Action == "Loaded") };
                }).ToList();
            var newest = batches.GroupBy(b => b.First.Int("wave")).ToDictionary(g => g.Key, g => g.Max(b => b.First.At));
            // Người của bộ phận chỉ thấy lần do mình tải; trạng thái "có tệp mới hơn" vẫn tính trên mọi lần nạp.
            var shown = batches.Where(b => full || b.First.By == user).OrderByDescending(b => b.Last.At).Take(MaxHistory).ToList();
            var names = await CommonAccess.UserNamesAsync(Db, shown.SelectMany(b => new[] { b.First.By, b.Load?.Guid("approvedBy") }));
            var ids = shown.Select(b => b.Id).ToList();
            var files = (await Db.DocumentFile.AsNoTracking().Where(f => !f.IsDeleted && ids.Contains(f.Id)).Select(f => f.Id).ToListAsync()).ToHashSet();
            List<MasterImportHistoryModel> list = [.. shown.Select(b =>
            {
                int wave = b.First.Int("wave");
                string status = b.Load != null ? MasterImportStatus.Loaded : b.First.At < newest[wave] ? MasterImportStatus.Replaced : b.Last.Action switch
                {
                    "Submitted" => MasterImportStatus.Pending, "Returned" => MasterImportStatus.Returned, "Recheck" => MasterImportStatus.Recheck, _ => MasterImportStatus.Checked,
                };
                return new MasterImportHistoryModel
                {
                    BatchId = b.Id, At = b.Last.At, Wave = wave, TotalRows = b.Check.Int("total"), ErrorCount = b.Check.Int("error"), Status = status,
                    UploadedByName = b.First.By is { } u ? names.GetValueOrDefault(u) : null,
                    ApprovedByName = b.Load?.Guid("approvedBy") is { } ap ? names.GetValueOrDefault(ap) : null,
                    NeedsApproval = wave >= 3, CanDownload = files.Contains(b.Id),
                };
            })];
            return new Results<MasterImportHistoryModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = list.Count };
        }
    }
}
