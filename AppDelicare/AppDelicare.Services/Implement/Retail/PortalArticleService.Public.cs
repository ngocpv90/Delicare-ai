#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Services.Implement.Retail.PortalArticleRules;

namespace AppDelicare.Services.Implement.Retail
{
    /// <summary>
    /// PORTAL-BV-1 (BV1-3.2): phần KHÔNG đăng nhập. Mọi đường đọc đi qua <see cref="Live"/> = bài chưa xóa, không ẩn, phiên bản đang hiện – nháp, chờ duyệt, bản cũ, bài ẩn
    /// → không có (404) dù biết mã tệp. Không trả tên tệp gốc, trạng thái, người soạn. Không phụ thuộc BusinessRules:Retail:Enabled (D-234 m).
    /// </summary>
    public partial class PortalArticleService
    {
        private sealed class LiveArticle
        {
            public required PortalArticle Article { get; init; }
            public required PortalArticleVersion Version { get; init; }
        }

        private IQueryable<LiveArticle> Live()
        {
            var db = _unitOfWork.DbContext;
            return from a in db.PortalArticle.AsNoTracking()
                   join v in db.PortalArticleVersion.AsNoTracking() on a.PublishedVersionId equals (Guid?)v.Id
                   where !a.IsDeleted && !a.IsHidden && !v.IsDeleted && v.ArticleId == a.Id && v.Status == PortalArticleCodes.Published
                   select new LiveArticle { Article = a, Version = v };
        }

        public async Task<IResult<PublicArticleListModel>> GetPublicList(string? categorySlug, int page, int pageSize)
        {
            var db = _unitOfWork.DbContext;
            var rows = await (from a in db.PortalArticle.AsNoTracking()
                              join v in db.PortalArticleVersion.AsNoTracking() on a.PublishedVersionId equals (Guid?)v.Id
                              where !a.IsDeleted && !a.IsHidden && !v.IsDeleted && v.ArticleId == a.Id && v.Status == PortalArticleCodes.Published
                              select new { a.Slug, v.Title, v.Summary, v.CategoryId, v.PublishDate, v.ApprovedAt, v.CoverFileId, v.FilesJson }).ToListAsync();
            var categories = await db.PortalArticleCategory.AsNoTracking().Where(c => !c.IsDeleted).OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync();
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 50);
            var result = new PublicArticleListModel
            {
                Page = page,
                PageSize = pageSize,
                // Chuyên mục đang ẩn hoặc chưa có bài → không hiện ở bộ lọc.
                ListCategory = [.. categories.Where(c => c.Status == PortalArticleCodes.CategoryActive && rows.Any(r => r.CategoryId == c.Id))
                    .Select(c => new PublicArticleCategoryModel { Name = c.Name, Slug = c.Slug })],
            };
            var filtered = rows.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(categorySlug))
            {
                var category = categories.FirstOrDefault(c => c.Slug == categorySlug.Trim().ToLowerInvariant());
                filtered = category == null ? [] : rows.Where(r => r.CategoryId == category.Id);
            }
            var list = filtered.OrderByDescending(r => r.PublishDate).ThenByDescending(r => r.ApprovedAt).ThenBy(r => r.Slug, StringComparer.Ordinal).ToList();
            result.TotalRecords = list.Count;
            result.ListArticle = [.. list.Skip((page - 1) * pageSize).Take(pageSize).Select(r =>
            {
                var c = categories.FirstOrDefault(x => x.Id == r.CategoryId);
                return new PublicArticleRowModel
                {
                    Slug = r.Slug, Title = r.Title, Summary = r.Summary, CategoryName = c?.Name, CategorySlug = c?.Slug, PublishDate = r.PublishDate, CoverUrl = CoverUrl(r.CoverFileId),
                    FileCount = ParseFiles(r.FilesJson)?.Count ?? 0,
                };
            })];
            return Result<PublicArticleListModel>.Success(result, ConstantHelper.Message.GetAllSuccessfully);
        }

        private static string? CoverUrl(Guid? id) => id is { } g ? PortalArticleCodes.ImagePath + g : null;

        public async Task<IResult<PublicArticleModel>> GetPublicArticle(string? slug)
        {
            string key = (slug ?? string.Empty).Trim().ToLowerInvariant();
            var row = key.Length == 0 ? null : await Live().FirstOrDefaultAsync(x => x.Article.Slug == key);
            if (row == null)
            {
                return new Result<PublicArticleModel> { ResponseCode = 404, ResponseMessage = "Không tìm thấy bài" };
            }
            var v = row.Version;
            var category = await _unitOfWork.DbContext.PortalArticleCategory.AsNoTracking().FirstOrDefaultAsync(c => c.Id == v.CategoryId && !c.IsDeleted);
            var items = ParseFiles(v.FilesJson) ?? [];
            var stored = await FilesOfAsync(row.Article.Id, items.Select(i => i.FileId));
            var m = new PublicArticleModel
            {
                Slug = row.Article.Slug, Title = v.Title, Summary = v.Summary, BodyHtml = v.BodyHtml, CategoryName = category?.Name, CategorySlug = category?.Slug, PublishDate = v.PublishDate,
                CoverUrl = CoverUrl(v.CoverFileId),
            };
            foreach (var item in items)
            {
                var f = await FileModelAsync(item, stored.GetValueOrDefault(item.FileId));
                if (f.Error != null)
                {
                    continue; // tệp hỏng / mất trên máy chủ: không hiện nút bấm vào lỗi
                }
                m.ListFile.Add(new PublicArticleFileModel { Id = f.FileId, Name = f.DisplayName, Kind = f.Kind, FileSize = f.FileSize, PageCount = f.PageCount, CanDownload = item.CanDownload });
            }
            m.FileCount = m.ListFile.Count;
            return Result<PublicArticleModel>.Success(m, ConstantHelper.Message.GetAllSuccessfully);
        }

        /// <summary>Phiên bản đang hiện của bài chủ tệp; null = tệp không thuộc bài đang hiện.</summary>
        private async Task<(DocumentFile File, PortalArticleVersion Version)?> LiveFileAsync(Guid fileId)
        {
            string prefix = nameof(PortalArticle) + "/";
            var file = await _unitOfWork.DbContext.DocumentFile.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fileId && !f.IsDeleted && f.FileNameHas != null && f.FileNameHas.StartsWith(prefix));
            if (file == null || DocumentStorageRules.Parse(file.FileNameHas)?.RecordId is not { } articleId)
            {
                return null;
            }
            var live = await Live().FirstOrDefaultAsync(x => x.Article.Id == articleId);
            return live == null ? null : (file, live.Version);
        }

        public async Task<FileContentModel?> GetPublicImage(Guid fileId)
        {
            if (await LiveFileAsync(fileId) is not { } x || (x.Version.CoverFileId != fileId && !PortalArticleHtml.ImageIds(x.Version.BodyHtml).Contains(fileId)))
            {
                return null;
            }
            return await _files.ImageAsync(x.File);
        }

        public async Task<FileContentModel?> GetPublicFilePage(Guid fileId, int page)
        {
            if (await LiveFileAsync(fileId) is not { } x || (ParseFiles(x.Version.FilesJson) ?? []).FirstOrDefault(f => f.FileId == fileId) is not { } item)
            {
                return null;
            }
            return await _files.PageAsync(x.File, item.CanDownload ? PortalArticleCodes.ModeDownload : PortalArticleCodes.ModeView, page);
        }

        public async Task<(int Status, FileContentModel? File)> GetPublicFile(Guid fileId)
        {
            if (await LiveFileAsync(fileId) is not { } x || (ParseFiles(x.Version.FilesJson) ?? []).FirstOrDefault(f => f.FileId == fileId) is not { } item)
            {
                return (404, null);
            }
            if (!item.CanDownload)
            {
                return (403, null);
            }
            var content = await _files.OriginalAsync(x.File, item.DisplayName);
            return content == null ? (404, null) : (200, content);
        }
    }
}
