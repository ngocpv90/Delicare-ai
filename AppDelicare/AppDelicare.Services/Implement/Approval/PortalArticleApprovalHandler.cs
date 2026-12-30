#nullable enable
using System.Text.Json;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Retail;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement.Approval
{
    /// <summary>
    /// PORTAL-BV-1 (D-234 c, e, f): duyệt bài viết trang khách – PORTAL_ARTICLE, BusinessId = PortalArticleVersion.Id, một cấp, quyền = mục
    /// <c>#/wf-inbox?type=sal-portal-article</c> (Trưởng phòng Kinh doanh hoặc COO – ai duyệt trước là xong). Chạy TRONG transaction của ApprovalRequestService:
    /// bản mới Đang hiện, bản cũ Bản cũ, PublishedVersionId trỏ bản mới. Trả lại: giữ bản đang hiện, ghi lý do. Rút lại: về Nháp.
    /// </summary>
    public class PortalArticleApprovalHandler(IUnitOfWork unitOfWork, IClock clock) : IApprovalHandler
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IClock _clock = clock;

        public string BusinessType => PortalArticleCodes.BusinessType;

        public string ScreenId => PortalArticleCodes.Screen;

        private Task<PortalArticleVersion?> ReadAsync(Guid id)
            => _unitOfWork.DbContext.PortalArticleVersion.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id && !v.IsDeleted);

        public async Task<string?> BuildPayloadAsync(Guid businessId)
        {
            var v = await ReadAsync(businessId);
            return v == null ? null : JsonSerializer.Serialize(new { articleId = v.ArticleId, versionNo = v.VersionNo, content = PortalArticleRules.ContentHash(v) });
        }

        public async Task<string?> DescribeAsync(Guid businessId)
        {
            var v = await ReadAsync(businessId);
            return v == null ? null : "Bài viết: " + v.Title;
        }

        public async Task<ApprovalSummaryModel?> GetSummaryAsync(Guid businessId, ApprovalSummaryContext ctx)
        {
            var v = await ReadAsync(businessId);
            if (v == null)
            {
                return null;
            }
            var db = ctx.Db;
            var article = await db.PortalArticle.AsNoTracking().FirstOrDefaultAsync(a => a.Id == v.ArticleId);
            var names = await db.PortalArticleCategory.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);
            string? Category(Guid? id) => id is { } g ? names.GetValueOrDefault(g) : null;
            var files = PortalArticleRules.ParseFiles(v.FilesJson) ?? [];
            var live = article?.PublishedVersionId is { } pid && pid != v.Id ? await ReadAsync(pid) : null;
            var s = new ApprovalSummaryModel
            {
                Title = v.Title,
                MainValue = Category(v.CategoryId),
                Reason = live == null ? "Bài mới, duyệt xong hiện ngay trên trang khách" : "Sửa bài đang hiện, khách vẫn thấy bản cũ tới khi duyệt",
                OpenLink = $"#/{PortalArticleCodes.HostScreen}?duyet={v.ArticleId}",
            };
            s.Info.Add(new ApprovalInfoModel { Label = "Ngày đăng", Value = ApprovalSummaries.Date(v.PublishDate) });
            if (!string.IsNullOrWhiteSpace(v.Summary))
            {
                s.Info.Add(new ApprovalInfoModel { Label = "Tóm tắt", Value = v.Summary });
            }
            if (live != null)
            {
                var changes = PortalArticleRules.Changes(v, live, Category);
                s.Info.Add(new ApprovalInfoModel { Label = "Phần thay đổi", Value = changes.Count == 0 ? "Không có thay đổi" : string.Join("; ", changes) });
            }
            if (article?.IsHidden == true)
            {
                s.Info.Add(new ApprovalInfoModel { Label = "Lưu ý", Value = "Bài đang ẩn. Duyệt xong vẫn ẩn tới khi bấm Hiện." });
            }
            if (files.Count > 0)
            {
                s.LineHeaders = ["Tệp đính kèm", "Quyền của khách"];
                s.Lines = [.. files.Take(20).Select(f => new ApprovalLineModel { Cells = [f.DisplayName, PortalArticleCodes.ModeName(f.Mode)] })];
                s.LineCount = files.Count;
            }
            return s;
        }

        public async Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note)
        {
            var db = _unitOfWork.DbContext;
            var (article, v, error) = await LockAsync(businessId);
            if (error != null)
            {
                return error;
            }
            DateTime now = _clock.Now;
            if (article!.PublishedVersionId is { } oldId && _unitOfWork.PortalArticleVersionRepository.GetSingle(x => x.Id == oldId) is { } old)
            {
                old.Status = PortalArticleCodes.Superseded;
                _unitOfWork.PortalArticleVersionRepository.Update(old);
            }
            if (string.IsNullOrEmpty(article.Slug))
            {
                await DbLocks.AcquireAsync(db, "PortalArticleSlug");
                article.Slug = await PortalArticleRules.NewSlugAsync(db, article.Id, v!.Title);
            }
            v!.Status = PortalArticleCodes.Published;
            v.ApprovedAt = now;
            v.ApprovedBy = actorUserId;
            v.ReturnNote = null;
            article.PublishedVersionId = v.Id;
            _unitOfWork.PortalArticleVersionRepository.Update(v);
            _unitOfWork.PortalArticleRepository.Update(article);
            return null;
        }

        public async Task<string?> RejectAsync(Guid businessId, Guid actorUserId, string note)
        {
            var (_, v, error) = await LockAsync(businessId);
            if (error != null)
            {
                return error;
            }
            string reason = note.Trim();
            v!.Status = PortalArticleCodes.Returned;
            v.ReturnNote = reason.Length > 1000 ? reason[..1000] : reason;
            _unitOfWork.PortalArticleVersionRepository.Update(v);
            return null;
        }

        public async Task<string?> CancelAsync(Guid businessId, Guid actorUserId, string reason)
        {
            var (_, v, error) = await LockAsync(businessId);
            if (error != null)
            {
                return error;
            }
            v!.Status = PortalArticleCodes.Draft;
            _unitOfWork.PortalArticleVersionRepository.Update(v);
            return null;
        }

        private async Task<(PortalArticle? Article, PortalArticleVersion? Version, string? Error)> LockAsync(Guid versionId)
        {
            var db = _unitOfWork.DbContext;
            Guid? articleId = await db.PortalArticleVersion.AsNoTracking().Where(x => x.Id == versionId && !x.IsDeleted).Select(x => (Guid?)x.ArticleId).FirstOrDefaultAsync();
            if (articleId is not { } id)
            {
                return (null, null, ConstantHelper.Message.RecordNotFoundMessage);
            }
            await DbLocks.DocumentAsync(db, nameof(PortalArticle), id);
            var article = _unitOfWork.PortalArticleRepository.GetSingle(a => a.Id == id && !a.IsDeleted);
            var version = _unitOfWork.PortalArticleVersionRepository.GetSingle(x => x.Id == versionId && !x.IsDeleted);
            if (article == null || version == null)
            {
                return (null, null, ConstantHelper.Message.RecordNotFoundMessage);
            }
            return version.Status == PortalArticleCodes.Pending ? (article, version, null)
                : (null, null, $"Bài đang ở trạng thái \"{PortalArticleCodes.StatusName(version.Status)}\", không còn chờ duyệt.");
        }
    }
}
