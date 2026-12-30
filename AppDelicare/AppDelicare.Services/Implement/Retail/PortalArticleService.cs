#nullable enable
using System.Net;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;
using static AppDelicare.Services.Implement.Retail.PortalArticleRules;

namespace AppDelicare.Services.Implement.Retail
{
    /// <summary>
    /// PORTAL-BV-1 (D-234): bài viết trang khách (/tin-tuc). Khách chỉ thấy phiên bản <c>PublishedVersionId</c> của bài không ẩn; mọi chỉnh sửa nằm ở bản đang làm
    /// (Nháp / Chờ duyệt / Trả lại – tối đa một) và chỉ lên trang khi được duyệt (PortalArticleApprovalHandler). HTML lọc ở <see cref="PortalArticleHtml"/> mỗi lần lưu.
    /// Tệp dùng chung DocumentFile (Resource PortalArticle) – gỡ khỏi bài KHÔNG xóa tệp vì phiên bản khác có thể còn dùng.
    /// </summary>
    public partial class PortalArticleService(IUnitOfWork unitOfWork, ICurrentActor currentActor, IClock clock, IPermissionService permissionService,
        IApprovalRequestService approvalRequestService, IPortalArticleFileService files) : IPortalArticleService
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly ICurrentActor _currentActor = currentActor;
        private readonly IClock _clock = clock;
        private readonly IPermissionService _permissionService = permissionService;
        private readonly IApprovalRequestService _approvalRequestService = approvalRequestService;
        private readonly IPortalArticleFileService _files = files;

        private const string ConflictMessage = "Bài vừa được người khác sửa. Nội dung anh / chị đang gõ vẫn còn trên màn hình. Hãy sao chép phần cần giữ rồi tải lại bài.";
        private const string PendingMessage = "Bài đang chờ duyệt. Bấm Rút lại để sửa.";
        private const int MaxFiles = 30;

        private static Result<PortalArticleDetailModel> Fail(string message, int code = 400) => new() { ResponseCode = code, ResponseMessage = message };

        // ───────────────────────────── đọc

        public async Task<IResults<PortalArticleRowModel>> GetAll(PortalArticleSearchRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var articles = await db.PortalArticle.AsNoTracking().Where(a => !a.IsDeleted).ToListAsync();
                // Danh sách chỉ cần bản đang làm + bản đang hiện, không đọc nội dung bài (cột lớn).
                var published = articles.Where(a => a.PublishedVersionId != null).Select(a => a.PublishedVersionId!.Value).ToList();
                var versions = await db.PortalArticleVersion.AsNoTracking()
                    .Where(v => !v.IsDeleted && (PortalArticleCodes.Working.Contains(v.Status) || published.Contains(v.Id)))
                    .Select(v => new { v.Id, v.ArticleId, v.Title, v.CategoryId, v.Status, v.PublishDate, v.FilesJson, v.ReturnNote, Modified = v.ModifiedDate ?? v.CreatedDate, By = v.ModifiedBy ?? v.CreatedBy })
                    .ToListAsync();
                var categories = await db.PortalArticleCategory.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);
                var rows = new List<(PortalArticleRowModel Row, Guid? By)>();
                foreach (var a in articles)
                {
                    var live = versions.FirstOrDefault(v => v.Id == a.PublishedVersionId);
                    var work = versions.FirstOrDefault(v => v.ArticleId == a.Id && PortalArticleCodes.Working.Contains(v.Status));
                    if ((work ?? live) is not { } main)
                    {
                        continue;
                    }
                    rows.Add((new PortalArticleRowModel
                    {
                        Id = a.Id,
                        Title = string.IsNullOrWhiteSpace(main.Title) ? "Chưa có tiêu đề" : main.Title,
                        CategoryId = main.CategoryId,
                        CategoryName = main.CategoryId is { } cid ? categories.GetValueOrDefault(cid) : null,
                        LiveStatus = live == null ? null : a.IsHidden ? PortalArticleCodes.Hidden : PortalArticleCodes.Published,
                        WorkStatus = work?.Status,
                        FileCount = ParseFiles(main.FilesJson)?.Count ?? 0,
                        PublishDate = live?.PublishDate,
                        Slug = live == null ? null : a.Slug,
                        ReturnNote = work?.Status == PortalArticleCodes.Returned ? work.ReturnNote : null,
                        ModifiedDate = main.Modified,
                    }, main.By));
                }
                IEnumerable<(PortalArticleRowModel Row, Guid? By)> q = rows;
                if (!string.IsNullOrWhiteSpace(request.SearchText))
                {
                    string text = PortalContentRules.RemoveDiacritics(request.SearchText.Trim().ToLowerInvariant());
                    q = q.Where(x => PortalContentRules.RemoveDiacritics((x.Row.Title ?? string.Empty).ToLowerInvariant()).Contains(text, StringComparison.Ordinal));
                }
                if (request.CategoryId is { } category)
                {
                    q = q.Where(x => x.Row.CategoryId == category);
                }
                if (!string.IsNullOrWhiteSpace(request.Status))
                {
                    string status = request.Status.Trim().ToUpperInvariant();
                    q = q.Where(x => x.Row.WorkStatus == status || x.Row.LiveStatus == status);
                }
                var all = q.OrderByDescending(x => x.Row.ModifiedDate).ThenBy(x => x.Row.Id).ToList();
                int page = Math.Max(1, request.Page), size = Math.Clamp(request.PageSize, 1, 100);
                var shown = all.Skip((page - 1) * size).Take(size).ToList();
                var names = await CommonAccess.UserNamesAsync(db, shown.Select(x => x.By));
                foreach (var (row, by) in shown)
                {
                    row.ModifiedByName = by is { } u ? names.GetValueOrDefault(u) : null;
                }
                return new Results<PortalArticleRowModel>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = ConstantHelper.Message.GetAllSuccessfully,
                    ListData = [.. shown.Select(x => x.Row)],
                    TotalRecords = all.Count,
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAll: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<PortalArticleDetailModel>> GetDetail(Guid id) => await DetailAsync(id, ConstantHelper.Message.GetAllSuccessfully);

        private async Task<IResult<PortalArticleDetailModel>> DetailAsync(Guid id, string message)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var article = await db.PortalArticle.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id && !a.IsDeleted);
                if (article == null)
                {
                    return Fail("Không tìm thấy bài viết.");
                }
                var work = await db.PortalArticleVersion.AsNoTracking().FirstOrDefaultAsync(v => v.ArticleId == id && !v.IsDeleted && PortalArticleCodes.Working.Contains(v.Status));
                var live = article.PublishedVersionId is { } pid ? await db.PortalArticleVersion.AsNoTracking().FirstOrDefaultAsync(v => v.Id == pid && !v.IsDeleted) : null;
                if ((work ?? live) is not { } current)
                {
                    return Fail("Không tìm thấy bài viết.");
                }
                var categories = await db.PortalArticleCategory.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);
                string? Category(Guid? cid) => cid is { } g ? categories.GetValueOrDefault(g) : null;
                var names = await CommonAccess.UserNamesAsync(db, [current.SubmittedBy, current.ApprovedBy, live?.SubmittedBy, live?.ApprovedBy]);
                var perms = await _permissionService.GetAsync(_currentActor.RequireActor().UserId);
                var d = new PortalArticleDetailModel
                {
                    Id = id,
                    Slug = article.Slug,
                    IsHidden = article.IsHidden,
                    LiveStatus = live == null ? null : article.IsHidden ? PortalArticleCodes.Hidden : PortalArticleCodes.Published,
                    Stamp = Stamp(current),
                    Current = await VersionAsync(current, Category, names),
                    CanHide = _permissionService.IsAllowed(perms, PortalArticleCodes.Screen, PermissionAction.Approve),
                    CanEdit = _permissionService.IsAllowed(perms, PortalArticleCodes.Screen, PermissionAction.Edit),
                };
                if (work != null && live != null)
                {
                    d.Live = await VersionAsync(live, Category, names);
                    d.ListChange = Changes(work, live, Category);
                }
                if (work?.Status == PortalArticleCodes.Pending)
                {
                    d.ApprovalRequestId = await _approvalRequestService.LatestRequestIdAsync(PortalArticleCodes.BusinessType, work.Id);
                    (d.CanDecide, d.DecideBlockReason) = await _approvalRequestService.CanDecideAsync(PortalArticleCodes.BusinessType, work.Id);
                }
                return Result<PortalArticleDetailModel>.Success(d, message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDetail: ", ex.ToString()));
                throw;
            }
        }

        private async Task<PortalArticleVersionModel> VersionAsync(PortalArticleVersion v, Func<Guid?, string?> category, IReadOnlyDictionary<Guid, string> names)
        {
            var m = new PortalArticleVersionModel
            {
                Id = v.Id, VersionNo = v.VersionNo, Status = v.Status, CategoryId = v.CategoryId, CategoryName = category(v.CategoryId), Title = v.Title, Summary = v.Summary, BodyHtml = v.BodyHtml,
                CoverFileId = v.CoverFileId, PublishDate = v.PublishDate, ReturnNote = v.ReturnNote, SubmittedAt = v.SubmittedAt, ApprovedAt = v.ApprovedAt,
                SubmittedByName = v.SubmittedBy is { } s ? names.GetValueOrDefault(s) : null, ApprovedByName = v.ApprovedBy is { } a ? names.GetValueOrDefault(a) : null,
            };
            var items = ParseFiles(v.FilesJson) ?? [];
            var stored = await FilesOfAsync(v.ArticleId, items.Select(i => i.FileId));
            foreach (var item in items)
            {
                m.ListFile.Add(await FileModelAsync(item, stored.GetValueOrDefault(item.FileId)));
            }
            return m;
        }

        private async Task<PortalArticleFileModel> FileModelAsync(FileItem item, DocumentFile? file)
        {
            string mode = item.CanDownload ? PortalArticleCodes.ModeDownload : PortalArticleCodes.ModeView;
            var m = new PortalArticleFileModel { FileId = item.FileId, DisplayName = item.DisplayName, Mode = mode };
            if (file == null)
            {
                m.Error = $"Không tìm thấy tệp \"{item.DisplayName}\". Hãy xóa dòng này rồi tải lên lại.";
                return m;
            }
            m.Extension = DocumentStorageRules.Parse(file.FileNameHas)?.Extension;
            m.Kind = _files.KindOf(m.Extension);
            m.FileSize = file.FileSize;
            (m.PageCount, m.Error) = await _files.PrepareAsync(file, mode, item.DisplayName);
            return m;
        }

        /// <summary>Tệp thuộc đúng bài này (khóa lưu trữ PortalArticle/&lt;bài&gt;/…) – mã tệp của bài khác coi như không có.</summary>
        private async Task<Dictionary<Guid, DocumentFile>> FilesOfAsync(Guid articleId, IEnumerable<Guid> ids, string? category = null)
        {
            var list = ids.Distinct().ToList();
            if (list.Count == 0)
            {
                return [];
            }
            string prefix = DocumentStorageRules.OwnerPrefix(nameof(PortalArticle), articleId) + (category == null ? string.Empty : category + "/");
            return await _unitOfWork.DbContext.DocumentFile.AsNoTracking().Where(f => list.Contains(f.Id) && !f.IsDeleted && f.FileNameHas != null && f.FileNameHas.StartsWith(prefix))
                .ToDictionaryAsync(f => f.Id);
        }

        public async Task<IResult<PortalArticleFileModel>> GetFileInfo(Guid id, Guid fileId, string? mode)
        {
            var file = (await FilesOfAsync(id, [fileId])).GetValueOrDefault(fileId);
            return file == null ? Result<PortalArticleFileModel>.Fail(ConstantHelper.Message.FileNotFound)
                : Result<PortalArticleFileModel>.Success(await FileModelAsync(new FileItem(fileId, file.FileName, mode), file), ConstantHelper.Message.GetAllSuccessfully);
        }

        public async Task<FileContentModel?> GetFilePage(Guid id, Guid fileId, string? mode, int page)
        {
            var file = (await FilesOfAsync(id, [fileId])).GetValueOrDefault(fileId);
            return file == null ? null : await _files.PageAsync(file, mode == PortalArticleCodes.ModeDownload ? PortalArticleCodes.ModeDownload : PortalArticleCodes.ModeView, page);
        }

        public async Task<FileContentModel?> GetImage(Guid id, Guid fileId)
        {
            var file = (await FilesOfAsync(id, [fileId], PortalArticleCodes.FileCategoryPhoto)).GetValueOrDefault(fileId);
            return file == null ? null : await _files.ImageAsync(file);
        }

        // ───────────────────────────── soạn

        public async Task<IResult<PortalArticleDetailModel>> SaveDraft(PortalArticleSaveRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                _currentActor.RequireActor();
                var (articleId, error, code) = await SaveCoreAsync(request);
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    _unitOfWork.DbContext.ChangeTracker.Clear();
                    return Fail(error, code);
                }
                await _unitOfWork.PortalArticleRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return await DetailAsync(articleId, "Đã lưu nháp");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveDraft: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }
        }

        private async Task<(Guid Id, string? Error, int Code)> SaveCoreAsync(PortalArticleSaveRequest request)
        {
            var db = _unitOfWork.DbContext;
            string? title = Clean(request.Title), summary = Clean(request.Summary);
            if (title?.Length > 200)
            {
                return (default, "Tiêu đề tối đa 200 ký tự.", 400);
            }
            if (summary?.Length > 500)
            {
                return (default, "Tóm tắt tối đa 500 ký tự.", 400);
            }
            if ((request.BodyHtml?.Length ?? 0) > PortalArticleHtml.MaxLength)
            {
                return (default, "Nội dung bài quá dài. Hãy chia thành nhiều bài hoặc đưa phần dài vào tệp đính kèm.", 400);
            }
            if (request.PublishDate is { } day && day.Date > _clock.Now.Date.AddDays(1))
            {
                return (default, $"Ngày đăng không được sau ngày {_clock.Now.Date.AddDays(1):dd/MM/yyyy}.", 400);
            }
            if (request.CategoryId is { } cid && !await db.PortalArticleCategory.AsNoTracking().AnyAsync(c => c.Id == cid && !c.IsDeleted))
            {
                return (default, "Chuyên mục không còn. Hãy chọn chuyên mục khác.", 400);
            }

            PortalArticle article;
            PortalArticleVersion version;
            bool isNew = request.Id == null || request.Id == Guid.Empty, addVersion = false;
            if (isNew)
            {
                article = new PortalArticle { Id = Guid.NewGuid() };
                version = new PortalArticleVersion { Id = Guid.NewGuid(), ArticleId = article.Id, VersionNo = 1, Status = PortalArticleCodes.Draft };
                addVersion = true;
            }
            else
            {
                Guid id = request.Id!.Value;
                await DbLocks.DocumentAsync(db, nameof(PortalArticle), id);
                article = _unitOfWork.PortalArticleRepository.GetSingle(a => a.Id == id && !a.IsDeleted);
                if (article == null)
                {
                    return (default, "Không tìm thấy bài viết.", 400);
                }
                var work = _unitOfWork.PortalArticleVersionRepository.GetSingle(v => v.ArticleId == id && !v.IsDeleted && PortalArticleCodes.Working.Contains(v.Status));
                if (work?.Status == PortalArticleCodes.Pending)
                {
                    return (default, PendingMessage, 400);
                }
                var basis = work ?? (article.PublishedVersionId is { } pid ? await db.PortalArticleVersion.AsNoTracking().FirstOrDefaultAsync(v => v.Id == pid) : null);
                if (basis == null || Stamp(basis) != request.Stamp)
                {
                    return (default, ConflictMessage, PortalArticleCodes.Conflict);
                }
                if (work == null)
                {
                    int last = await db.PortalArticleVersion.AsNoTracking().Where(v => v.ArticleId == id).MaxAsync(v => v.VersionNo);
                    work = new PortalArticleVersion { Id = Guid.NewGuid(), ArticleId = id, VersionNo = last + 1, Status = PortalArticleCodes.Draft };
                    addVersion = true;
                }
                version = work;
            }

            var (filesJson, fileError) = await NormalizeFilesAsync(article.Id, request.FilesJson);
            if (fileError != null)
            {
                return (default, fileError, 400);
            }
            string photoPrefix = DocumentStorageRules.OwnerPrefix(nameof(PortalArticle), article.Id) + PortalArticleCodes.FileCategoryPhoto + "/";
            List<Guid> photos = isNew ? [] : await db.DocumentFile.AsNoTracking().Where(f => !f.IsDeleted && f.FileNameHas != null && f.FileNameHas.StartsWith(photoPrefix)).Select(f => f.Id).ToListAsync();
            if (request.CoverFileId is { } cover && !photos.Contains(cover))
            {
                return (default, "Ảnh đại diện phải là ảnh jpg hoặc png tải lên cho chính bài này.", 400);
            }

            version.Title = title;
            version.Summary = summary;
            version.CategoryId = request.CategoryId;
            version.CoverFileId = request.CoverFileId;
            version.PublishDate = request.PublishDate?.Date;
            version.BodyHtml = PortalArticleHtml.Clean(request.BodyHtml, photos.ToHashSet(), title);
            version.FilesJson = filesJson;
            if (isNew)
            {
                _unitOfWork.PortalArticleRepository.Add(article);
            }
            if (addVersion)
            {
                _unitOfWork.PortalArticleVersionRepository.Add(version);
            }
            else
            {
                _unitOfWork.PortalArticleVersionRepository.Update(version);
            }
            return (article.Id, null, 200);
        }

        private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : System.Text.RegularExpressions.Regex.Replace(s.Trim(), @"\s+", " ");

        private async Task<(string? Json, string? Error)> NormalizeFilesAsync(Guid articleId, string? json)
        {
            var items = ParseFiles(json);
            if (items == null)
            {
                return (null, "Danh sách tệp đính kèm không đọc được.");
            }
            if (items.Count > MaxFiles)
            {
                return (null, $"Mỗi bài tối đa {MaxFiles} tệp đính kèm.");
            }
            var stored = await FilesOfAsync(articleId, items.Select(i => i.FileId), PortalArticleCodes.FileCategoryAttach);
            var result = new List<FileItem>();
            foreach (var item in items)
            {
                if (!stored.TryGetValue(item.FileId, out var file))
                {
                    return (null, $"Tệp \"{item.DisplayName}\" không thuộc bài này. Hãy tải lên lại.");
                }
                if (result.Any(r => r.FileId == item.FileId))
                {
                    continue;
                }
                string name = Clean(item.DisplayName) ?? file.FileName ?? "Tệp đính kèm";
                result.Add(new FileItem(item.FileId, name.Length > 200 ? name[..200] : name, item.CanDownload ? PortalArticleCodes.ModeDownload : PortalArticleCodes.ModeView));
            }
            return (FilesJson(result), null);
        }

        // ───────────────────────────── gửi duyệt / rút lại / ẩn hiện / xóa nháp

        public async Task<IResult<PortalArticleDetailModel>> Submit(PortalArticleActionRequest request)
        {
            // Chuyển PDF thành ảnh TRƯỚC khi mở giao dịch (tệp nhiều trang mất vài giây, không giữ khóa).
            var before = await DetailAsync(request.Id, string.Empty);
            if (before.Data is not { } d)
            {
                return before;
            }
            if (d.Current.Status is not (PortalArticleCodes.Draft or PortalArticleCodes.Returned))
            {
                return Fail(d.Current.Status == PortalArticleCodes.Pending ? ConstantHelper.Message.ApprovalAlreadyPending : "Bài chưa có thay đổi nào để gửi duyệt.");
            }
            if (request.Stamp != null && request.Stamp != d.Stamp)
            {
                return Fail(ConflictMessage, PortalArticleCodes.Conflict);
            }
            var missing = new List<string>();
            if (string.IsNullOrWhiteSpace(d.Current.Title))
            {
                missing.Add("tiêu đề");
            }
            if (d.Current.CategoryId == null)
            {
                missing.Add("chuyên mục");
            }
            if (PortalArticleHtml.IsEmpty(d.Current.BodyHtml))
            {
                missing.Add("nội dung");
            }
            if (missing.Count > 0)
            {
                return Fail($"Bài còn thiếu {string.Join(", ", missing)}.");
            }
            if (d.Current.PublishDate is { } day && day.Date > _clock.Now.Date.AddDays(1))
            {
                return Fail($"Ngày đăng không được sau ngày {_clock.Now.Date.AddDays(1):dd/MM/yyyy}.");
            }
            var bad = d.Current.ListFile.Where(f => f.Error != null).ToList();
            if (bad.Count > 0)
            {
                return Fail(string.Join(" ", bad.Select(f => f.Error!.Contains('"') ? f.Error : $"Tệp \"{f.DisplayName}\": {f.Error}")));
            }

            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var actor = _currentActor.RequireActor();
                var db = _unitOfWork.DbContext;
                await DbLocks.DocumentAsync(db, nameof(PortalArticle), request.Id);
                var version = _unitOfWork.PortalArticleVersionRepository.GetSingle(v => v.Id == d.Current.Id && !v.IsDeleted);
                if (version == null || Stamp(version) != d.Stamp)
                {
                    _unitOfWork.RollbackTransaction();
                    return Fail(ConflictMessage, PortalArticleCodes.Conflict);
                }
                if (version.PublishDate == null)
                {
                    version.PublishDate = _clock.Now.Date;
                    _unitOfWork.PortalArticleVersionRepository.Update(version);
                    await _unitOfWork.PortalArticleVersionRepository.CommitAsync(ConstantHelper.TypeSave.Update); // nội dung duyệt (payload) đọc từ DB
                }
                var (sent, error) = await _approvalRequestService.CreateAsync(PortalArticleCodes.BusinessType, version.Id);
                if (sent == null)
                {
                    _unitOfWork.RollbackTransaction();
                    db.ChangeTracker.Clear();
                    return Fail(error ?? ConstantHelper.Message.InternalServer);
                }
                version.Status = PortalArticleCodes.Pending;
                version.SubmittedAt = _clock.Now;
                version.SubmittedBy = actor.UserId;
                version.ReturnNote = null;
                _unitOfWork.PortalArticleVersionRepository.Update(version);
                await _unitOfWork.ApprovalRequestRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return await DetailAsync(request.Id, $"Đã gửi duyệt ({sent.RequestNo}). Trưởng phòng Kinh doanh hoặc COO duyệt là bài lên trang.");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Submit: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }
        }

        public async Task<IResult<PortalArticleDetailModel>> Recall(PortalArticleActionRequest request)
        {
            var db = _unitOfWork.DbContext;
            Guid? versionId = await db.PortalArticleVersion.AsNoTracking().Where(v => v.ArticleId == request.Id && !v.IsDeleted && v.Status == PortalArticleCodes.Pending).Select(v => (Guid?)v.Id).FirstOrDefaultAsync();
            if (versionId is not { } vid || await _approvalRequestService.LatestRequestIdAsync(PortalArticleCodes.BusinessType, vid) is not { } requestId)
            {
                return Fail("Bài không còn chờ duyệt. Hãy tải lại bài để xem trạng thái mới.");
            }
            string note = Clean(request.Note) ?? "Rút lại để sửa bài";
            var r = await _approvalRequestService.CancelForBusinessAsync(requestId, note);
            return r.ResponseCode == 200 ? await DetailAsync(request.Id, "Đã rút lại. Bài về trạng thái nháp.") : Fail(r.ResponseMessage ?? ConstantHelper.Message.InternalServer);
        }

        public async Task<IResult<PortalArticleDetailModel>> SetHidden(PortalArticleActionRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                await DbLocks.DocumentAsync(_unitOfWork.DbContext, nameof(PortalArticle), request.Id);
                var article = _unitOfWork.PortalArticleRepository.GetSingle(a => a.Id == request.Id && !a.IsDeleted);
                if (article?.PublishedVersionId == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Fail(article == null ? "Không tìm thấy bài viết." : "Bài chưa đăng lần nào nên không có gì để ẩn.");
                }
                article.IsHidden = request.Hidden;
                _unitOfWork.PortalArticleRepository.Update(article);
                await _unitOfWork.PortalArticleRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return await DetailAsync(request.Id, request.Hidden ? "Đã ẩn bài. Khách không còn mở được bài và tệp." : "Bài đã hiện lại trên trang khách.");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SetHidden: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        public async Task<IResult<bool>> DeleteDraft(Guid id)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                await DbLocks.DocumentAsync(_unitOfWork.DbContext, nameof(PortalArticle), id);
                var article = _unitOfWork.PortalArticleRepository.GetSingle(a => a.Id == id && !a.IsDeleted);
                var work = _unitOfWork.PortalArticleVersionRepository.GetSingle(v => v.ArticleId == id && !v.IsDeleted && PortalArticleCodes.Working.Contains(v.Status));
                if (article == null || work == null || work.Status == PortalArticleCodes.Pending)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(article == null ? "Không tìm thấy bài viết." : work == null ? "Bài đang hiện, không xóa được. Bấm Ẩn nếu không muốn khách thấy." : PendingMessage, false);
                }
                bool never = article.PublishedVersionId == null;
                _unitOfWork.PortalArticleVersionRepository.Update(work);
                if (never)
                {
                    _unitOfWork.PortalArticleRepository.Update(article);
                }
                await _unitOfWork.PortalArticleRepository.CommitAsync(ConstantHelper.TypeSave.Delete); // xóa mềm; tệp giữ nguyên
                _unitOfWork.CommitTransaction();
                return Result<bool>.Success(true, never ? "Đã xóa bài nháp" : "Đã bỏ bản sửa. Khách vẫn thấy bản đang hiện.");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DeleteDraft: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        // ───────────────────────────── chuyên mục

        public async Task<IResults<PortalArticleCategoryModel>> GetCategories()
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var used = await (from v in db.PortalArticleVersion.AsNoTracking()
                                  join a in db.PortalArticle.AsNoTracking() on v.ArticleId equals a.Id
                                  where !v.IsDeleted && !a.IsDeleted && v.CategoryId != null && (v.Id == a.PublishedVersionId || PortalArticleCodes.Working.Contains(v.Status))
                                  select new { v.CategoryId, a.Id }).Distinct().ToListAsync();
                var list = await db.PortalArticleCategory.AsNoTracking().Where(c => !c.IsDeleted).OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
                    .Select(c => new PortalArticleCategoryModel { Id = c.Id, Name = c.Name, Slug = c.Slug, SortOrder = c.SortOrder, Status = c.Status }).ToListAsync();
                list.ForEach(c => c.ArticleCount = used.Count(u => u.CategoryId == c.Id));
                return new Results<PortalArticleCategoryModel>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK), ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = list.Count,
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCategories: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<bool>> SaveCategory(PortalArticleCategorySaveRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                string? error = null;
                string? name = Clean(request.Name);
                string status = request.Status == PortalArticleCodes.CategoryInactive ? PortalArticleCodes.CategoryInactive : PortalArticleCodes.CategoryActive;
                await DbLocks.AcquireAsync(db, "PortalArticleCategory");
                var all = _unitOfWork.PortalArticleCategoryRepository.GetAll().Where(c => !c.IsDeleted).ToList();
                var exist = request.Id == null ? null : all.FirstOrDefault(c => c.Id == request.Id);
                if (name == null || name.Length > 100)
                {
                    error = "Tên chuyên mục bắt buộc, tối đa 100 ký tự.";
                }
                else if (request.Id != null && exist == null)
                {
                    error = ConstantHelper.Message.RecordNotFoundMessage;
                }
                else if (all.Any(c => c.Id != request.Id && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
                {
                    error = $"Đã có chuyên mục \"{name}\".";
                }
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(error, false);
                }
                if (exist == null)
                {
                    // Đường dẫn chuyên mục cấp một lần lúc tạo – đổi tên không làm hỏng liên kết khách đã lưu.
                    string root = PortalContentRules.Slug(null, name) ?? "chuyen-muc", slug = root;
                    for (int i = 2; all.Any(c => c.Slug == slug); i++)
                    {
                        slug = $"{root}-{i}";
                    }
                    _unitOfWork.PortalArticleCategoryRepository.Add(new PortalArticleCategory
                    {
                        Id = Guid.NewGuid(), Name = name, Slug = slug, Status = status, SortOrder = request.SortOrder > 0 ? request.SortOrder : all.Select(c => c.SortOrder).DefaultIfEmpty(0).Max() + 1,
                    });
                    await _unitOfWork.PortalArticleCategoryRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                }
                else
                {
                    exist.Name = name;
                    exist.Status = status;
                    exist.SortOrder = request.SortOrder;
                    _unitOfWork.PortalArticleCategoryRepository.Update(exist);
                    await _unitOfWork.PortalArticleCategoryRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                }
                _unitOfWork.CommitTransaction();
                return Result<bool>.Success(true, ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveCategory: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }
    }
}
