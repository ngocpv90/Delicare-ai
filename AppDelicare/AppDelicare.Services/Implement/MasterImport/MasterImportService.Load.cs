#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Approval;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Services.Implement
{
    public partial class MasterImportService
    {
        internal const int ReasonMin = 5, ReasonMax = 500;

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
        private const string BackupRequired = "Hãy sao lưu cơ sở dữ liệu rồi đánh dấu ô Đã sao lưu.";

        /// <summary>NAP-1.3: nạp thẳng (đợt 1, 2; hoặc danh mục khi đã tắt nạp lần đầu).</summary>
        public async Task<IResult<MasterImportLoadResultModel>> Load(MasterImportActionRequest request)
        {
            var (state, access, error, forbidden) = await FindAsync(request.BatchId);
            if (state == null) return forbidden ? Forbid<MasterImportLoadResultModel>() : Result<MasterImportLoadResultModel>.Fail(error!);
            if (!IsImporter(access, state)) return Forbid<MasterImportLoadResultModel>();
            if (NeedsApproval(state)) return Result<MasterImportLoadResultModel>.Fail($"Đợt {state.Wave} phải gửi duyệt, không nạp thẳng được.");
            if (!state.Open) return Result<MasterImportLoadResultModel>.Fail(ClosedMessage(state));
            if (!request.BackedUp) return Result<MasterImportLoadResultModel>.Fail(BackupRequired);
            return await RunAsync(state.BatchId, access.UserId, null);
        }

        /// <summary>Đợt 3, 4 của lần nạp đầu cần người khác duyệt.</summary>
        private static bool NeedsApproval(MasterImportState s) => s.Initial && s.Wave >= 3;

        /// <summary>
        /// Nạp nguyên khối: khóa → đọc lại trạng thái → đọc lại đúng tệp (mã băm) → kiểm lại với dữ liệu hiện tại → ghi → đếm lại → ghi nhật ký, tất cả trong MỘT giao dịch.
        /// Lỗi ở bất kỳ bước nào → hoàn tác hết, lần nạp về "kiểm lại".
        /// </summary>
        /// <param name="approverId">Người duyệt (đợt 3, 4); null = nạp thẳng.</param>
        private async Task<IResult<MasterImportLoadResultModel>> RunAsync(Guid batchId, Guid actorId, Guid? approverId, Func<Task<string?>>? decide = null)
        {
            var db = _unitOfWork.DbContext;
            string? problem;
            int errors = 0;
            MasterImportLoadResultModel? done = null;
            using (var tran = await _unitOfWork.OpenTransaction())
            {
                try
                {
                    // Bấm hai lần / hai người cùng duyệt → người sau thấy trạng thái mới. Không lấy được khóa: chỉ báo lại, không đụng trạng thái.
                    if (!await LockAsync())
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<MasterImportLoadResultModel>.Fail(Busy);
                    }
                    var states = await MasterImportLog.ReadAsync(db);
                    var state = states.First(s => s.BatchId == batchId);
                    if (approverId != null ? state.Status != MasterImportStatus.Pending : !state.Open)
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<MasterImportLoadResultModel>.Fail(approverId != null && state.Open ? NotPending : ClosedMessage(state));
                    }
                    (done, problem, errors) = await WriteAllAsync(state, states, actorId, approverId);
                    if (problem == null && decide != null) problem = await decide();
                    if (problem == null) _unitOfWork.CommitTransaction();
                    else _unitOfWork.RollbackTransaction();
                }
                catch (Exception ex)
                {
                    _unitOfWork.RollbackTransaction();
                    // Không ghi ex.ToString(): câu lỗi SQL có thể chứa giá trị trong tệp (SĐT, giá).
                    Serilog.Log.Error("[MasterImport] nạp lỗi {Batch}: {Type} {Stack}", batchId, ex.GetType().Name, ex.StackTrace);
                    problem = "Hệ thống gặp lỗi khi ghi. Không dòng nào được ghi. Thử lại, nếu vẫn lỗi thì báo Quản trị hệ thống.";
                }
            }
            db.ChangeTracker.Clear();
            cache.Remove(CacheKey(batchId));
            if (problem == null) return Result<MasterImportLoadResultModel>.Success(done!, $"Đã nạp {done!.TotalRows:N0} dòng của đợt {done.Wave}.");
            await RecheckAsync(batchId, actorId, problem, errors, approverId != null);
            return new Result<MasterImportLoadResultModel> { ResponseCode = 200, ResponseMessage = problem, Data = new MasterImportLoadResultModel { BatchId = batchId, Wave = done?.Wave ?? 0, Loaded = false } };
        }

        private async Task<(MasterImportLoadResultModel? Result, string? Problem, int Errors)> WriteAllAsync(MasterImportState state, List<MasterImportState> states, Guid actorId, Guid? approverId, bool trial = false)
        {
            var db = _unitOfWork.DbContext;
            if (await CheckOfAsync(state, fresh: true) is not { } check) return (null, FileMissing, 0);
            if (check.Errors > 0) return (null, $"Dữ liệu trong hệ thống đã đổi: tệp có {check.Errors:N0} lỗi. Không dòng nào được ghi, mở bước Kiểm tra để xem.", check.Errors);
            int open = check.Items.Count(i => i.Group == MasterImportGroup.Warn && !state.Confirmed.ContainsKey(i.Key ?? ""));
            if (open > 0) return (null, $"Còn {open:N0} số khác thường chưa ghi lý do. Không dòng nào được ghi.", 0);
            var loaded = MasterImportProgress.LoadedTables(states);
            if (state.Initial && state.Wave > 1 && !MasterImportProgress.WaveLoaded(state.Wave - 1, loaded)) return (null, $"Đợt {state.Wave - 1} chưa nạp xong.", 0);
            if (state.Initial && !_options.InitialLoadEnabled && check.Tables.Any(t => MasterImportSchema.ByCode[t.Table].InitialOnly)) return (null, OffMessage, 0);
            if (state.Wave == 4 && check.Tables.FirstOrDefault(t => loaded.ContainsKey(t.Table)) is { } again) return (null, $"{again.Name} đã nạp rồi. Nạp lại sẽ cộng dồn nên bị chặn.", 0);

            var writers = services.GetServices<IMasterImportWriter>().ToDictionary(w => w.Table);
            if (trial && !db.Database.IsRelational()) return (null, null, 0);
            var missing = check.Tables.Where(t => !writers.ContainsKey(t.Table)).Select(t => t.Name).ToList();
            if (missing.Count > 0) return (null, $"Chưa nạp được bảng: {string.Join(", ", missing)}.", 0);
            var context = new MasterImportContext
            {
                BatchId = state.BatchId, Wave = state.Wave, Db = db, UnitOfWork = _unitOfWork, GoLiveDate = check.GoLiveDate ?? clock.Today, Now = clock.Now, UploadedBy = state.UploadedBy ?? actorId, ApprovedBy = approverId,
                Inserted = check.Count("ADD"), Updated = check.Count("EDIT"), Tables = check.Tables,
            };
            foreach (var table in check.Tables.OrderBy(t => writers[t.Table].Order))
            {
                if (await writers[table.Table].WriteAsync(context, table) is { } error) return (null, $"{error} Không dòng nào được ghi.", 0);
            }
            var counts = await services.GetRequiredService<IMasterImportReconcileService>().CountAsync(context, check.Tables);
            if (counts.FirstOrDefault(c => !c.Match) is { } wrong) return (null, $"Đếm lại bảng {wrong.Name}: tệp {wrong.FileRows:N0} dòng, hệ thống {wrong.DbRows:N0} dòng. Không dòng nào được ghi.", 0);
            if (trial) return (null, null, 0);
            var byTable = counts.ToDictionary(c => c.Table);
            MasterImportLog.Add(db, state.BatchId, MasterImportLog.Loaded, state.LastSeq + 1, new
            {
                wave = state.Wave, uploadedBy = state.UploadedBy, approvedBy = approverId, backedUp = true, inserted = context.Inserted, updated = context.Updated,
                tables = check.Tables.Select(t => new { code = t.Table, rows = t.Rows.Count, db = byTable.TryGetValue(t.Table, out var c) ? c.DbRows : t.Rows.Count }),
            }, clock.Now, actorId);
            await _unitOfWork.DocumentFileRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
            var names = await CommonAccess.UserNamesAsync(db, [state.UploadedBy, approverId]);
            return (new MasterImportLoadResultModel
            {
                BatchId = state.BatchId, Wave = state.Wave, Loaded = true, LoadedAt = clock.Now, LoadedByName = names.GetValueOrDefault(state.UploadedBy ?? Guid.Empty), ApprovedByName = names.GetValueOrDefault(approverId ?? Guid.Empty),
                TotalRows = check.TotalRows, Inserted = context.Inserted, Updated = context.Updated, ListNote = context.Notes,
                ListTable = counts.Count > 0 ? counts : [.. check.Tables.Select(t => new MasterImportCountModel { Table = t.Table, Name = t.Name, FileRows = t.Rows.Count, DbRows = t.Rows.Count })],
            }, null, 0);
        }

        /// <summary>
        /// Ghi "kiểm lại" ở giao dịch riêng sau khi đã hoàn tác. Đường duyệt: đóng luôn yêu cầu duyệt để người nhập sửa rồi gửi lại;
        /// chỉ làm khi còn chờ duyệt (người khác vừa trả lại thì giữ nguyên quyết định đó).
        /// </summary>
        private async Task RecheckAsync(Guid batchId, Guid actorId, string reason, int errors, bool approving)
        {
            var db = _unitOfWork.DbContext;
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var state = (await MasterImportLog.ReadAsync(db, batchId)).First();
                if (state.Status == MasterImportStatus.Loaded || approving && state.Status != MasterImportStatus.Pending) { _unitOfWork.RollbackTransaction(); return; }
                if (approving && state.ApprovalRequestId is { } requestId)
                {
                    var closed = await MasterImportDecision.RunAsync(MasterImportDecision.Mode.Recheck, () => Approvals.Decide(new ApprovalDecideRequest { Id = requestId, Approve = false, Note = "Không nạp được: " + reason }));
                    if (closed.ResponseCode != 200)
                    {
                        // Không đóng được yêu cầu → giữ Chờ duyệt cho khớp hộp duyệt; người duyệt thử lại hoặc trả lại.
                        _unitOfWork.RollbackTransaction();
                        db.ChangeTracker.Clear();
                        Serilog.Log.Warning("[MasterImport] không đóng được yêu cầu duyệt {Request} của {Batch}: {Message}", requestId, batchId, closed.ResponseMessage);
                        return;
                    }
                }
                MasterImportLog.Add(db, batchId, MasterImportLog.Recheck, state.LastSeq + 1, new { reason, error = errors }, clock.Now, actorId);
                await _unitOfWork.DocumentFileRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                _unitOfWork.CommitTransaction();
            }
            catch
            {
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        // ------------------------------------------------------------ NAP-1.6: gửi duyệt, duyệt, trả lại (đợt 3, 4)

        /// <summary>Lấy lúc dùng: ApprovalRequestService → handler → … không quay lại đây, nhưng giữ giống các service khác để tránh vòng phụ thuộc.</summary>
        private IApprovalRequestService Approvals => services.GetRequiredService<IApprovalRequestService>();

        public async Task<IResult<MasterImportBatchModel>> Submit(MasterImportActionRequest request)
        {
            var (state, access, error, forbidden) = await FindAsync(request.BatchId);
            if (state == null) return forbidden ? Forbid<MasterImportBatchModel>() : Result<MasterImportBatchModel>.Fail(error!);
            if (!IsImporter(access, state)) return Forbid<MasterImportBatchModel>();
            if (!NeedsApproval(state)) return Result<MasterImportBatchModel>.Fail($"Đợt {state.Wave} nạp thẳng, không cần duyệt.");
            if (!state.Open) return Result<MasterImportBatchModel>.Fail(ClosedMessage(state));
            var db = _unitOfWork.DbContext;

            // Ghi thử rồi hoàn tác: quy tắc của từng màn chỉ chạy lúc ghi, báo lỗi cho người nhập trước khi làm phiền người duyệt.
            if (await TrialAsync(state.BatchId, access.UserId) is { } problem) return Result<MasterImportBatchModel>.Fail(problem);

            using (var tran = await _unitOfWork.OpenTransaction())
            {
                try
                {
                    if (!await LockAsync()) { _unitOfWork.RollbackTransaction(); return Result<MasterImportBatchModel>.Fail(Busy); }
                    state = (await MasterImportLog.ReadAsync(db)).First(s => s.BatchId == request.BatchId);
                    if (!state.Open) { _unitOfWork.RollbackTransaction(); return Result<MasterImportBatchModel>.Fail(ClosedMessage(state)); }
                    var (created, createError) = await Approvals.CreateAsync(MasterImportApprovalHandler.Type, state.BatchId);
                    if (created == null) { _unitOfWork.RollbackTransaction(); return Result<MasterImportBatchModel>.Fail(createError!); }
                    MasterImportLog.Add(db, state.BatchId, MasterImportLog.Submitted, state.LastSeq + 1, new { wave = state.Wave, approvalRequestId = created.Id }, clock.Now, access.UserId);
                    await _unitOfWork.DocumentFileRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                    _unitOfWork.CommitTransaction();
                }
                catch
                {
                    _unitOfWork.RollbackTransaction();
                    throw;
                }
            }
            state = (await MasterImportLog.ReadAsync(db)).First(s => s.BatchId == request.BatchId);
            return Result<MasterImportBatchModel>.Success(await BatchModelAsync(state, access, await CheckOfAsync(state)), $"Đã gửi duyệt đợt {state.Wave}.");
        }

        private const string Busy = "Đang có một lần nạp chạy dở. Chờ xong rồi tải lại màn này.";

        /// <summary>Một lần nạp tại một thời điểm trên toàn hệ thống. false = lần khác vẫn đang ghi.</summary>
        private async Task<bool> LockAsync()
        {
            try { await DbLocks.AcquireAsync(_unitOfWork.DbContext, "MasterImport"); return true; }
            catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 50012) { return false; }
        }

        /// <summary>Kiểm lại + ghi thử, luôn hoàn tác. CSDL không có giao dịch (bộ nhớ, chỉ trong test) → chỉ kiểm lại.</summary>
        private async Task<string?> TrialAsync(Guid batchId, Guid actorId)
        {
            var db = _unitOfWork.DbContext;
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                if (!await LockAsync()) return Busy;
                var states = await MasterImportLog.ReadAsync(db);
                var state = states.First(s => s.BatchId == batchId);
                return (await WriteAllAsync(state, states, actorId, null, trial: true)).Problem;
            }
            catch (Exception ex)
            {
                Serilog.Log.Error("[MasterImport] ghi thử lỗi {Batch}: {Type} {Stack}", batchId, ex.GetType().Name, ex.StackTrace);
                return "Hệ thống gặp lỗi khi ghi thử nên chưa gửi duyệt. Thử lại, nếu vẫn lỗi thì báo Quản trị hệ thống.";
            }
            finally
            {
                _unitOfWork.RollbackTransaction();
                db.ChangeTracker.Clear();
            }
        }

        /// <summary>Người duyệt phải có quyền duyệt và khác người tải tệp, người gửi – kể cả quản trị viên.</summary>
        private async Task<(MasterImportState? State, Guid UserId, Result<T>? Stop)> DecidingAsync<T>(Guid batchId)
        {
            var (state, access, error, forbidden) = await FindAsync(batchId);
            if (state == null) return (null, access.UserId, forbidden ? Forbid<T>() : Result<T>.Fail(error!));
            if (!access.Approver) return (null, access.UserId, Forbid<T>("Bạn không có quyền duyệt nạp dữ liệu gốc."));
            if (state.Status != MasterImportStatus.Pending) return (null, access.UserId, Result<T>.Fail(state.Open ? NotPending : ClosedMessage(state)));
            if (state.UploadedBy == access.UserId || state.SubmittedBy == access.UserId) return (null, access.UserId, Forbid<T>("Người tải tệp hoặc gửi duyệt không được tự duyệt. Nhờ người khác duyệt."));
            return (state, access.UserId, null);
        }
        private const string NotPending = "Tệp chưa gửi duyệt hoặc đã trả lại.";

        public async Task<IResult<MasterImportLoadResultModel>> Approve(MasterImportActionRequest request)
        {
            var (state, userId, stop) = await DecidingAsync<MasterImportLoadResultModel>(request.BatchId);
            if (state == null) return stop!;
            if (!request.BackedUp) return Result<MasterImportLoadResultModel>.Fail(BackupRequired);
            if (state.ApprovalRequestId is not { } requestId) return Result<MasterImportLoadResultModel>.Fail(NotPending);
            return await RunAsync(state.BatchId, userId, userId, async () =>
            {
                var decided = await MasterImportDecision.RunAsync(MasterImportDecision.Mode.Load, () => Approvals.Decide(new ApprovalDecideRequest { Id = requestId, Approve = true, Note = request.Note }));
                return decided.ResponseCode == 200 ? null : decided.ResponseMessage;
            });
        }

        public async Task<IResult<MasterImportBatchModel>> Return(MasterImportReturnRequest request)
        {
            var (state, _, stop) = await DecidingAsync<MasterImportBatchModel>(request.BatchId);
            if (state == null) return stop!;
            string reason = request.Reason?.Trim() ?? string.Empty;
            if (reason.Length < ReasonMin || reason.Length > ReasonMax) return Result<MasterImportBatchModel>.Fail($"Lý do phải từ {ReasonMin} đến {ReasonMax} ký tự.");
            if (state.ApprovalRequestId is not { } requestId) return Result<MasterImportBatchModel>.Fail(NotPending);
            var decided = await Approvals.Decide(new ApprovalDecideRequest { Id = requestId, Approve = false, Note = reason });
            if (decided.ResponseCode != 200) return Result<MasterImportBatchModel>.Fail(decided.ResponseMessage!);
            var (now, access, _, _) = await FindAsync(request.BatchId);
            return Result<MasterImportBatchModel>.Success(await BatchModelAsync(now!, access, await CheckOfAsync(now!)), "Đã trả lại cho người nhập.");
        }
    }
}
