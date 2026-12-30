#nullable enable
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement.Retail
{
    /// <summary>PORTAL-BV-1 (D-234): quy tắc dùng chung giữa PortalArticleService và PortalArticleApprovalHandler.</summary>
    public static class PortalArticleRules
    {
        private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        public sealed record FileItem(Guid FileId, string? DisplayName, string? Mode)
        {
            public bool CanDownload => Mode == PortalArticleCodes.ModeDownload;
        }

        public static List<FileItem>? ParseFiles(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return [];
            }
            try
            {
                return JsonSerializer.Deserialize<List<FileItem>>(json, Json) ?? [];
            }
            catch (JsonException)
            {
                return null;
            }
        }

        public static string? FilesJson(IReadOnlyCollection<FileItem> files) => files.Count == 0 ? null : JsonSerializer.Serialize(files, Json);

        /// <summary>Dấu nội dung của một phiên bản: đổi bất kỳ chữ, tệp, quyền tệp hay trạng thái nào cũng đổi dấu (chống ghi đè khi hai người cùng sửa).</summary>
        public static string Stamp(PortalArticleVersion v)
        {
            string raw = string.Join('\u001F', v.Id.ToString("N"), v.VersionNo, v.Status, Content(v));
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)))[..24].ToLowerInvariant();
        }

        /// <summary>Nội dung được duyệt (không gồm trạng thái) – engine so lúc gửi và lúc duyệt.</summary>
        public static string ContentHash(PortalArticleVersion v)
            => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Content(v)))).ToLowerInvariant();

        private static string Content(PortalArticleVersion v)
            => string.Join('\u001F', v.Title, v.Summary, v.CategoryId?.ToString("N"), v.CoverFileId?.ToString("N"), v.PublishDate?.ToString("yyyyMMdd"), v.FilesJson, v.BodyHtml);

        /// <summary>Phần nào của bản sửa khác bản khách đang thấy (chữ cho người duyệt đọc).</summary>
        public static List<string> Changes(PortalArticleVersion next, PortalArticleVersion live, Func<Guid?, string?> categoryName)
        {
            var r = new List<string>();
            if (!Same(next.Title, live.Title))
            {
                r.Add($"Tiêu đề: trước là \"{live.Title}\"");
            }
            if (!Same(next.BodyHtml, live.BodyHtml))
            {
                r.Add("Nội dung bài");
            }
            if (!Same(next.Summary, live.Summary))
            {
                r.Add("Tóm tắt");
            }
            if (next.CategoryId != live.CategoryId)
            {
                r.Add($"Chuyên mục: {categoryName(live.CategoryId) ?? "–"} → {categoryName(next.CategoryId) ?? "–"}");
            }
            if (next.CoverFileId != live.CoverFileId)
            {
                r.Add("Ảnh đại diện");
            }
            if (next.PublishDate?.Date != live.PublishDate?.Date)
            {
                r.Add($"Ngày đăng: {live.PublishDate:dd/MM/yyyy} → {next.PublishDate:dd/MM/yyyy}");
            }
            var a = ParseFiles(next.FilesJson) ?? [];
            var b = ParseFiles(live.FilesJson) ?? [];
            foreach (var f in a.Where(f => b.All(o => o.FileId != f.FileId)))
            {
                r.Add($"Thêm tệp \"{f.DisplayName}\" ({PortalArticleCodes.ModeName(f.Mode)})");
            }
            foreach (var f in b.Where(f => a.All(o => o.FileId != f.FileId)))
            {
                r.Add($"Bỏ tệp \"{f.DisplayName}\"");
            }
            foreach (var f in a)
            {
                var old = b.FirstOrDefault(o => o.FileId == f.FileId);
                if (old == null)
                {
                    continue;
                }
                if (old.Mode != f.Mode)
                {
                    r.Add($"Quyền tệp \"{f.DisplayName}\": {PortalArticleCodes.ModeName(old.Mode)} → {PortalArticleCodes.ModeName(f.Mode)}");
                }
                if (!Same(old.DisplayName, f.DisplayName))
                {
                    r.Add($"Tên tệp: \"{old.DisplayName}\" → \"{f.DisplayName}\"");
                }
            }
            var kept = a.Where(f => b.Any(o => o.FileId == f.FileId)).Select(f => f.FileId).ToList();
            if (!kept.SequenceEqual(b.Where(o => kept.Contains(o.FileId)).Select(o => o.FileId)))
            {
                r.Add("Thứ tự tệp");
            }
            return r;
        }

        private static bool Same(string? a, string? b) => string.Equals((a ?? string.Empty).Trim(), (b ?? string.Empty).Trim(), StringComparison.Ordinal);

        /// <summary>Đường dẫn bài: tạo từ tiêu đề lúc đăng lần đầu, trùng thì thêm -2, -3… Gọi trong transaction đã khóa "PortalArticleSlug".</summary>
        public static async Task<string> NewSlugAsync(DatabaseContext db, Guid articleId, string? title)
        {
            string root = PortalContentRules.Slug(null, title) ?? "bai-viet";
            var used = (await db.PortalArticle.AsNoTracking().Where(a => a.Id != articleId && a.Slug != null && a.Slug.StartsWith(root)).Select(a => a.Slug!).ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            string slug = root;
            for (int i = 2; used.Contains(slug); i++)
            {
                slug = $"{root}-{i}";
            }
            return slug;
        }
    }
}
