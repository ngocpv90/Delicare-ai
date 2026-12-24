#nullable enable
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
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// NAP-1 (D-223): nhập dữ liệu gốc bằng bộ mẫu 23 bảng – đọc tệp, kiểm tra, xác nhận số khác thường, gửi duyệt, nạp nguyên khối.
    /// Tệp giữ ở kho tệp đính kèm (ngoài wwwroot), nhật ký ở AuditChange (MasterImportLog). Hợp đồng: docs/claude/NAP1_HOP_DONG.md.
    /// </summary>
    public partial class MasterImportService(IUnitOfWork unitOfWork, ICurrentActor currentActor, IPermissionService permissionService, IClock clock, IMemoryCache cache, IHostEnvironment environment
        , IOptions<MasterImportOptions> options, IOptions<BusinessRulesOptions> businessRules, IOptions<DocumentStorageOptions> storage, IServiceProvider services) : IMasterImportService
    {
        public const string ScreenId = "sys-import";
        /// <summary>Loại chủ của tệp trong khóa lưu trữ – API tệp chung không trả loại này.</summary>
        public const string FileResource = "MasterImport";

        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly MasterImportOptions _options = options.Value;
        private readonly BusinessRulesOptions _rules = businessRules.Value;

        private const string NotFound = "Không tìm thấy lần nạp này.";
        private const string OffMessage = "Đã tắt nạp lần đầu nên không nạp được hợp đồng, giá suất, công thức, giá nhà cung cấp và số đầu kỳ qua màn này. Nhập ở màn của từng loại dữ liệu.";

        // ------------------------------------------------------------ Quyền

        private sealed record Access(Guid UserId, bool ImportAll, bool Approver, HashSet<string> Tables)
        {
            public bool Any => ImportAll || Approver || Tables.Count > 0;
            public bool CanImport(IEnumerable<string> tables) => ImportAll || tables.All(Tables.Contains);
        }

        private async Task<Access> AccessAsync()
        {
            var actor = currentActor.RequireActor();
            var perms = await permissionService.GetAsync(actor.UserId);
            return new Access(actor.UserId, permissionService.IsAllowed(perms, ScreenId, PermissionAction.Import), permissionService.IsAllowed(perms, ScreenId, PermissionAction.Approve),
                [.. MasterImportSchema.Tables.Where(t => permissionService.IsAllowed(perms, t.Screen, PermissionAction.Import)).Select(t => t.Code)]);
        }

        private static Result<T> Forbid<T>(string message) => new() { ResponseCode = CommonAccess.Forbidden, ResponseMessage = message };
        private static Result<T> Forbid<T>() => Forbid<T>("Bạn không có quyền với lần nhập dữ liệu này.");
        private static bool CanView(Access a, MasterImportState s) => a.ImportAll || a.Approver || s.UploadedBy == a.UserId;

        /// <summary>Người được xử lý tiếp lần nạp này: có Nhập toàn màn, hoặc người tải tệp còn quyền Nhập mọi bảng trong tệp.</summary>
        private static bool IsImporter(Access a, MasterImportState s) => a.ImportAll || s.UploadedBy == a.UserId && a.CanImport(s.Tables.Select(t => t.Code));

        // ------------------------------------------------------------ Tổng quan

        public async Task<IResult<MasterImportOverviewModel>> GetOverview()
        {
            var access = await AccessAsync();
            if (!access.Any) return Forbid<MasterImportOverviewModel>();
            var db = _unitOfWork.DbContext;
            var states = await MasterImportLog.ReadAsync(db);
            var loaded = MasterImportProgress.LoadedTables(states);
            int? current = MasterImportProgress.Current(loaded);
            bool all = access.ImportAll || access.Approver;
            var model = new MasterImportOverviewModel
            {
                IsLive = string.IsNullOrWhiteSpace(_options.EnvironmentLabel) && environment.IsProduction(),
                EnvironmentLabel = !string.IsNullOrWhiteSpace(_options.EnvironmentLabel) ? _options.EnvironmentLabel.Trim() : environment.IsProduction() ? "Hệ thống chạy thật" : "Bản thử",
                InitialLoadEnabled = _options.InitialLoadEnabled, CanImport = access.ImportAll || access.Tables.Count > 0, CanApprove = access.Approver, MaxFileMb = _options.MaxFileMb, CurrentWave = current,
                GoLiveDate = states.Where(s => s.GoLive != null).OrderByDescending(s => s.UploadedAt).FirstOrDefault()?.GoLive,
                LoadedTableCount = loaded.Count, TotalTableCount = MasterImportSchema.Tables.Count,
            };
            var open = states.Where(s => (s.Open || s.Status == MasterImportStatus.Pending) && CanView(access, s)).OrderByDescending(s => s.UploadedAt).ToList();
            var currentState = open.FirstOrDefault(s => s.Wave == current) ?? open.FirstOrDefault();
            if (currentState != null) model.CurrentBatch = await BatchModelAsync(currentState, access, null);
            foreach (var (wave, name, need, approval) in MasterImportSchema.Waves)
            {
                var tables = MasterImportSchema.Tables.Where(t => t.Wave == wave && (all || access.Tables.Contains(t.Code))).ToList();
                if (tables.Count == 0) continue;
                var state = open.FirstOrDefault(s => s.Wave == wave);
                bool done = MasterImportProgress.WaveLoaded(wave, loaded);
                var at = MasterImportSchema.Tables.Where(t => t.Wave == wave && loaded.ContainsKey(t.Code)).Select(t => (DateTime?)loaded[t.Code].At).Max();
                model.ListWave.Add(new MasterImportWaveModel
                {
                    Wave = wave, Name = name, Need = need, NeedsApproval = approval && _options.InitialLoadEnabled, LoadedAt = done ? at : null, LoadedRows = MasterImportSchema.Tables.Where(t => t.Wave == wave).Sum(t => loaded.GetValueOrDefault(t.Code).Rows),
                    State = state?.Status == MasterImportStatus.Pending ? "PENDING" : state != null ? "CHECKING" : done ? "LOADED" : !_options.InitialLoadEnabled ? wave == 4 ? "OFF" : "READY" : wave == current ? "READY" : "LOCKED",
                    ListTable = [.. tables.Select(t => new MasterImportTableModel
                    {
                        Code = t.Code, Name = t.Name, Owner = t.Owner, ScreenId = t.Screen, LoadedRows = loaded.GetValueOrDefault(t.Code).Rows,
                        FileRows = state?.Tables.FirstOrDefault(x => x.Code == t.Code)?.Rows ?? loaded.GetValueOrDefault(t.Code).Rows,
                        ErrorCount = state?.Tables.FirstOrDefault(x => x.Code == t.Code)?.Error ?? 0, WarnCount = state?.Tables.FirstOrDefault(x => x.Code == t.Code)?.Warn ?? 0,
                    })],
                });
            }
            return Result<MasterImportOverviewModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
        }

        // ------------------------------------------------------------ Tải tệp + kiểm tra

        public async Task<IResult<MasterImportBatchModel>> Check(Stream file, string? fileName, long length)
        {
            var access = await AccessAsync();
            if (!access.ImportAll && access.Tables.Count == 0) return Forbid<MasterImportBatchModel>("Bạn không có quyền nhập dữ liệu gốc.");
            string name = DocumentStorageRules.SafeFileName(fileName);
            if (!Path.GetExtension(name).Equals(".xlsx", StringComparison.OrdinalIgnoreCase)) return Result<MasterImportBatchModel>.Fail("Chỉ nhận tệp Excel .xlsx. Mở tệp bằng Excel rồi lưu dạng .xlsx.");
            if (length > _options.MaxFileMb * 1024L * 1024L) return Result<MasterImportBatchModel>.Fail($"Tệp lớn hơn {_options.MaxFileMb} MB.");
            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            byte[] content = ms.ToArray();
            if (content.LongLength > _options.MaxFileMb * 1024L * 1024L) return Result<MasterImportBatchModel>.Fail($"Tệp lớn hơn {_options.MaxFileMb} MB.");
            if (!DocumentStorageRules.ContentMatches(".xlsx", content)) return Result<MasterImportBatchModel>.Fail("Nội dung tệp không phải Excel .xlsx.");
            var parsed = MasterImportReader.Read(content);
            if (parsed.FileError != null) return Result<MasterImportBatchModel>.Fail(parsed.FileError);
            if (!access.CanImport(parsed.Rows.Keys))
            {
                var missing = parsed.Rows.Keys.Where(k => !access.Tables.Contains(k)).Select(k => MasterImportSchema.ByCode[k].Name);
                return Forbid<MasterImportBatchModel>($"Bạn không có quyền nhập các bảng: {string.Join(", ", missing)}. Bỏ dữ liệu ở các sheet này hoặc nhờ Quản trị hệ thống tải lên.");
            }
            var db = _unitOfWork.DbContext;
            var states = await MasterImportLog.ReadAsync(db);
            var (check, error) = await ChooseAsync(parsed, states);
            if (check == null) return Result<MasterImportBatchModel>.Fail(error!);
            if (states.FirstOrDefault(s => s.Wave == check.Wave && s.Status == MasterImportStatus.Pending) is { } pending)
            {
                var names = await CommonAccess.UserNamesAsync(db, [pending.UploadedBy]);
                return Result<MasterImportBatchModel>.Fail($"Đợt {check.Wave} đang chờ duyệt (tệp của {names.GetValueOrDefault(pending.UploadedBy ?? Guid.Empty)}). Người duyệt trả lại thì mới tải tệp mới được.");
            }

            var batchId = Guid.NewGuid();
            string sha = DocumentStorageRules.Sha256Hex(content);
            var stateNew = new MasterImportState { BatchId = batchId, Wave = check.Wave, Initial = _options.InitialLoadEnabled, FileName = name, Sha256 = sha, UploadedAt = clock.Now, UploadedBy = access.UserId };
            string key = DocumentStorageRules.BuildKey(FileResource, batchId, "other", sha, ".xlsx"), path = DocumentStorageRules.FullPath(StorageRoot, key);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllBytesAsync(path, content);
            // Dòng và giá trị không đổi so với tệp trước của cùng đợt → giữ lý do đã ghi.
            var previous = states.Where(s => s.Wave == check.Wave && s.Status != MasterImportStatus.Loaded).OrderByDescending(s => s.UploadedAt).FirstOrDefault();
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                _unitOfWork.DocumentFileRepository.Add(new DocumentFile { Id = batchId, FileName = Path.GetFileNameWithoutExtension(name), FileType = ".xlsx", FileSize = content.Length, FileNameHas = key });
                LogChecked(stateNew, check);
                foreach (var warn in check.Items.Where(i => i.Group == MasterImportGroup.Warn && i.Key != null))
                {
                    if (previous?.Confirmed.TryGetValue(warn.Key!, out var old) == true)
                    {
                        stateNew.Confirmed[warn.Key!] = old;
                        MasterImportLog.Add(db, batchId, MasterImportLog.Confirmed, ++stateNew.LastSeq, new { key = warn.Key, reason = old.Reason, by = old.By }, clock.Now, access.UserId);
                    }
                }
                await _unitOfWork.DocumentFileRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                _unitOfWork.CommitTransaction();
            }
            catch
            {
                _unitOfWork.RollbackTransaction();
                File.Delete(path); // ghi DB lỗi → không để tệp mồ côi
                throw;
            }
            Remember(batchId, check);
            return Result<MasterImportBatchModel>.Success(await BatchModelAsync(stateNew, access, check), $"Đã kiểm {check.TotalRows:N0} dòng của đợt {check.Wave}.");
        }

        private void LogChecked(MasterImportState s, MasterImportCheck check)
        {
            s.Total = check.TotalRows; s.Error = check.Errors; s.Warn = check.Warns; s.Added = check.Count("ADD"); s.Edited = check.Count("EDIT"); s.Same = check.Count("SAME"); s.GoLive = check.GoLiveDate;
            s.Tables = [.. check.Tables.Select(t => new MasterImportLogTable(t.Table, t.Rows.Count, check.Items.Count(i => i.Table == t.Table && i.Group == MasterImportGroup.Error), check.Items.Count(i => i.Table == t.Table && i.Group == MasterImportGroup.Warn)))];
            MasterImportLog.Add(_unitOfWork.DbContext, s.BatchId, MasterImportLog.Checked, ++s.LastSeq, new
            {
                wave = s.Wave, initial = s.Initial, fileName = s.FileName, sha256 = s.Sha256, goLive = s.GoLive, total = s.Total, error = s.Error, warn = s.Warn, add = s.Added, edit = s.Edited, same = s.Same,
                tables = s.Tables.Select(t => new { code = t.Code, rows = t.Rows, error = t.Error, warn = t.Warn }),
            }, clock.Now, currentActor.Actor?.UserId);
        }

        /// <summary>Chọn đợt để kiểm: đợt tới lượt; tệp chỉ có dữ liệu đợt đã nạp → nạp lại (đợt đầu tiên có thay đổi).</summary>
        private async Task<(MasterImportCheck? Check, string? Error)> ChooseAsync(MasterImportFile file, List<MasterImportState> states)
        {
            var present = file.Rows.Keys.Select(k => MasterImportSchema.ByCode[k]).ToList();
            var loaded = MasterImportProgress.LoadedTables(states);
            var skipped = new List<string>();
            List<int> candidates;
            if (_options.InitialLoadEnabled)
            {
                int? current = MasterImportProgress.Current(loaded);
                // Số đầu kỳ nạp lại sẽ cộng dồn → bảng nào đã nạp thì chặn.
                var again = present.Where(t => t.Wave == 4 && loaded.ContainsKey(t.Code)).ToList();
                bool opening = present.Any(t => t.Wave == 4) && again.Count == 0 && (current == null || current == 4);
                candidates = current is { } c && present.Any(t => t.Wave == c) ? [c] : opening ? [4] : [.. present.Select(t => t.Wave).Where(w => w != 4 && (current == null || w < current)).Distinct().Order()];
                if (candidates is [4] && again.Count > 0) candidates = [];
                if (candidates.Count == 0)
                {
                    return again.Count > 0
                        ? (null, $"{string.Join(", ", again.Select(t => t.Name))} đã nạp ngày {again.Max(t => loaded[t.Code].At):dd/MM/yyyy}. Nạp lại sẽ cộng dồn nên bị chặn; sửa bằng phiếu điều chỉnh kho.")
                        : (null, $"Đợt {current} chưa nạp nên chưa nạp được đợt {present.Min(t => t.Wave)}. Tệp chưa có dữ liệu của đợt {current}.");
                }
                foreach (var g in present.GroupBy(t => t.Wave).Where(g => !candidates.Contains(g.Key)).OrderBy(g => g.Key))
                {
                    int n = g.Sum(t => file.Rows[t.Code].Count);
                    skipped.Add(current != null && g.Key > current ? $"Tệp có thêm {n:N0} dòng của đợt {g.Key} – chưa nạp, chờ đợt {g.Key - 1}." : $"Tệp có thêm {n:N0} dòng của đợt {g.Key} đã nạp – lần này không xử lý lại.");
                }
            }
            else
            {
                var off = present.Where(t => t.InitialOnly).ToList();
                present = [.. present.Where(t => !t.InitialOnly)];
                if (present.Count == 0) return (null, OffMessage);
                if (off.Count > 0) skipped.Add($"{OffMessage} Bỏ qua: {string.Join(", ", off.Select(t => t.Name))}.");
                candidates = [.. present.Select(t => t.Wave).Distinct().Order()];
            }
            MasterImportCheck? check = null;
            foreach (int wave in candidates)
            {
                check = await CheckWaveAsync(file, wave);
                if (check.Errors > 0 || check.Count("ADD") + check.Count("EDIT") > 0) break;
            }
            if (candidates.Count > 1) skipped.AddRange(candidates.Where(w => w > check!.Wave).Select(w => $"Dữ liệu đợt {w} trong tệp chưa kiểm – nạp xong đợt {check!.Wave} rồi tải lại tệp."));
            check!.Notes.AddRange(skipped);
            return (check, null);
        }

        private async Task<MasterImportCheck> CheckWaveAsync(MasterImportFile file, int wave)
        {
            var lookup = await MasterImportLookup.LoadAsync(_unitOfWork.DbContext, wave);
            var tables = MasterImportSchema.Tables.Where(t => t.Wave == wave && (_options.InitialLoadEnabled || !t.InitialOnly)).ToList();
            return new MasterImportChecker(file, lookup, _rules, _options, clock.Today).Run(wave, tables);
        }

        // ------------------------------------------------------------ Tệp đã lưu

        /// <summary>Cùng thư mục gốc với DocumentFileService (volume bền, ngoài wwwroot).</summary>
        private string StorageRoot => Path.GetFullPath(string.IsNullOrWhiteSpace(storage.Value.RootPath) ? "App_Data/DocumentFiles" : storage.Value.RootPath);

        /// <summary>Đọc lại đúng tệp đã tải lên; nội dung khác mã băm lúc tải → từ chối.</summary>
        private async Task<byte[]?> FileAsync(MasterImportState s)
        {
            if (s.Sha256 == null) return null;
            string path = DocumentStorageRules.FullPath(StorageRoot, DocumentStorageRules.BuildKey(FileResource, s.BatchId, "other", s.Sha256, ".xlsx"));
            if (!File.Exists(path)) return null;
            byte[] content = await File.ReadAllBytesAsync(path);
            return DocumentStorageRules.Sha256Hex(content) == s.Sha256 ? content : null;
        }

        private static string CacheKey(Guid batchId) => "master-import:" + batchId.ToString("N");
        private void Remember(Guid batchId, MasterImportCheck check) => cache.Set(CacheKey(batchId), check, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(Math.Max(1, _options.CheckCacheMinutes)), Size = 1 });

        /// <summary>Kết quả kiểm để xem: lấy từ bộ nhớ, hết hạn thì kiểm lại từ tệp đã lưu. Lúc gửi duyệt / nạp luôn kiểm lại (fresh).</summary>
        private async Task<MasterImportCheck?> CheckOfAsync(MasterImportState s, bool fresh = false)
        {
            if (!fresh && cache.TryGetValue(CacheKey(s.BatchId), out MasterImportCheck? known) && known != null) return known;
            if (await FileAsync(s) is not { } content) return null;
            var parsed = MasterImportReader.Read(content);
            if (parsed.FileError != null) return null;
            var check = await CheckWaveAsync(parsed, s.Wave);
            Remember(s.BatchId, check);
            return check;
        }

        private const string FileMissing = "Không đọc lại được tệp đã tải lên. Hãy tải tệp lên lại.";

        // ------------------------------------------------------------ Xem lần nạp

        private async Task<(MasterImportState? State, Access Access, string? Error, bool Forbidden)> FindAsync(Guid batchId)
        {
            var access = await AccessAsync();
            // Đọc cả danh sách để biết tệp đã bị tệp mới thay thế chưa.
            var state = (await MasterImportLog.ReadAsync(_unitOfWork.DbContext)).FirstOrDefault(s => s.BatchId == batchId);
            if (state == null) return (null, access, NotFound, !access.Any);
            return CanView(access, state) ? (state, access, null, false) : (null, access, NotFound, true);
        }

        public async Task<IResult<MasterImportBatchModel>> GetBatch(Guid batchId)
        {
            var (state, access, error, forbidden) = await FindAsync(batchId);
            if (state == null) return forbidden ? Forbid<MasterImportBatchModel>() : Result<MasterImportBatchModel>.Fail(error!);
            var check = state.Status is MasterImportStatus.Loaded or MasterImportStatus.Replaced ? null : await CheckOfAsync(state);
            return Result<MasterImportBatchModel>.Success(await BatchModelAsync(state, access, check), ConstantHelper.Message.GetAllSuccessfully);
        }

        private async Task<MasterImportBatchModel> BatchModelAsync(MasterImportState s, Access access, MasterImportCheck? check)
        {
            var names = await CommonAccess.UserNamesAsync(_unitOfWork.DbContext, [s.UploadedBy, s.DecidedBy]);
            int errors = check?.Errors ?? s.Error, warns = check?.Warns ?? s.Warn;
            int openWarns = check != null ? check.Items.Count(i => i.Group == MasterImportGroup.Warn && !s.Confirmed.ContainsKey(i.Key ?? "")) : Math.Max(0, s.Warn - s.Confirmed.Count);
            bool approval = NeedsApproval(s), ready = s.Open && errors == 0 && openWarns == 0, importer = IsImporter(access, s);
            return new MasterImportBatchModel
            {
                BatchId = s.BatchId, Wave = s.Wave, Status = s.Status, FileName = s.FileName, UploadedAt = s.UploadedAt, UploadedByName = names.GetValueOrDefault(s.UploadedBy ?? Guid.Empty), SubmittedAt = s.SubmittedAt,
                DecidedAt = s.DecidedAt, DecidedByName = names.GetValueOrDefault(s.DecidedBy ?? Guid.Empty), ReturnReason = s.Reason, ApprovalRequestId = s.ApprovalRequestId, TotalRows = check?.TotalRows ?? s.Total,
                ErrorCount = errors, WarnCount = warns, WarnOpenCount = openWarns, AddCount = check?.Count("ADD") ?? s.Added, EditCount = check?.Count("EDIT") ?? s.Edited, SameCount = check?.Count("SAME") ?? s.Same,
                CanSubmit = ready && approval && importer, CanLoad = ready && !approval && importer,
                CanDecide = s.Status == MasterImportStatus.Pending && access.Approver && s.UploadedBy != access.UserId && s.SubmittedBy != access.UserId,
                ListNote = check?.Notes.ToList() ?? [],
                ListTable = [.. s.Tables.Select(t => new MasterImportTableModel
                {
                    Code = t.Code, Name = MasterImportSchema.ByCode[t.Code].Name, Owner = MasterImportSchema.ByCode[t.Code].Owner, ScreenId = MasterImportSchema.ByCode[t.Code].Screen, FileRows = t.Rows, LoadedRows = t.Db ?? 0,
                    ErrorCount = check?.Items.Count(i => i.Table == t.Code && i.Group == MasterImportGroup.Error) ?? t.Error, WarnCount = check?.Items.Count(i => i.Table == t.Code && i.Group == MasterImportGroup.Warn) ?? t.Warn,
                })],
            };
        }

        public async Task<IResults<MasterImportRowModel>> GetRows(MasterImportRowsRequest request)
        {
            var (state, _, error, forbidden) = await FindAsync(request.BatchId);
            if (state == null) return new Results<MasterImportRowModel> { ResponseCode = forbidden ? CommonAccess.Forbidden : 400, ResponseMessage = error };
            string group = (request.Group ?? MasterImportGroup.Error).Trim().ToUpperInvariant();
            if (group is not (MasterImportGroup.Error or MasterImportGroup.Warn or MasterImportGroup.Add or MasterImportGroup.Edit)) return Results<MasterImportRowModel>.Fail("Nhóm dòng không hợp lệ.");
            if (state.Status is MasterImportStatus.Loaded or MasterImportStatus.Replaced) return Results<MasterImportRowModel>.Fail("Lần nạp này đã xong hoặc đã có tệp mới thay thế. Tải tệp về để xem lại.");
            if (await CheckOfAsync(state) is not { } check) return Results<MasterImportRowModel>.Fail(FileMissing);
            string? table = string.IsNullOrWhiteSpace(request.Table) ? null : request.Table.Trim();
            var items = check.Items.Where(i => i.Group == group && (table == null || i.Table == table)).ToList();
            int size = Math.Clamp(request.PageSize, 1, 200), page = Math.Max(1, request.Page);
            var names = group == MasterImportGroup.Warn ? await CommonAccess.UserNamesAsync(_unitOfWork.DbContext, state.Confirmed.Values.Select(c => c.By)) : [];
            var list = items.Skip((page - 1) * size).Take(size).Select(i =>
            {
                var c = state.Confirmed.GetValueOrDefault(i.Key ?? "");
                return new MasterImportRowModel
                {
                    Group = i.Group, Table = i.Table, TableName = i.TableName, Row = i.Row, Column = i.Column, Subject = i.Subject, Rule = i.Rule, Value = i.Value, OldValue = i.OldValue, Message = i.Message, Fix = i.Fix, Key = i.Key,
                    Reason = c.Reason, ReasonByName = c.By is { } by ? names.GetValueOrDefault(by) : null,
                };
            }).ToList();
            return new Results<MasterImportRowModel>(list, items.Count) { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully };
        }

        public async Task<IResult<FileContentModel>> Download(Guid batchId)
        {
            var (state, _, error, forbidden) = await FindAsync(batchId);
            if (state == null) return forbidden ? Forbid<FileContentModel>() : Result<FileContentModel>.Fail(error!);
            return await FileAsync(state) is not { } content ? Result<FileContentModel>.Fail(FileMissing)
                : Result<FileContentModel>.Success(new FileContentModel { Content = content, ContentType = DocumentStorageRules.ContentTypes[".xlsx"], FileName = state.FileName ?? "nhap-du-lieu-goc.xlsx" }, ConstantHelper.Message.GetAllSuccessfully);
        }

        private const string TemplateResource = "AppDelicare.Services.Templates.DELICARE_Mau_nhap_du_lieu_that.xlsx";

        public async Task<IResult<FileContentModel>> GetTemplate()
        {
            if (!(await AccessAsync()).Any) return Forbid<FileContentModel>();
            using var stream = typeof(MasterImportService).Assembly.GetManifestResourceStream(TemplateResource) ?? throw new InvalidOperationException("Thiếu bộ mẫu nhập dữ liệu gốc trong bản cài.");
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            return Result<FileContentModel>.Success(new FileContentModel { Content = ms.ToArray(), ContentType = DocumentStorageRules.ContentTypes[".xlsx"], FileName = "DELICARE_Mau_nhap_du_lieu_that.xlsx" }, ConstantHelper.Message.GetAllSuccessfully);
        }
    }
}
