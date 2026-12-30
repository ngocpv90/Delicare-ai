#nullable enable
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AppDelicare.Model.Helper;
using Ganss.Xss;

namespace AppDelicare.Services.Implement.Retail
{
    /// <summary>
    /// PORTAL-BV-1 (BV1-2.2): lọc nội dung bài viết theo DANH SÁCH CHO PHÉP mỗi lần lưu – thư viện HtmlSanitizer (MIT). Thẻ lạ: bỏ thẻ, giữ chữ;
    /// thẻ chạy được / nhúng: bỏ cả nội dung. Ảnh chỉ nhận tệp đã tải lên cho chính bài này; liên kết chỉ http, https, mailto, tel.
    /// </summary>
    public static partial class PortalArticleHtml
    {
        public const int MaxLength = 400_000;

        private static readonly string[] Tags =
        [
            "p", "h2", "h3", "strong", "em", "u", "ul", "ol", "li", "blockquote", "a", "img", "table", "thead", "tbody", "tr", "th", "td", "br", "figure", "figcaption",
        ];

        /// <summary>Bỏ cả thẻ lẫn nội dung bên trong (không để chữ của script lọt thành đoạn văn).</summary>
        private static readonly HashSet<string> Drop = new(StringComparer.OrdinalIgnoreCase)
        {
            "script", "style", "iframe", "object", "embed", "svg", "math", "template", "noscript", "noembed", "noframes", "form", "input", "button", "select", "textarea",
            "link", "meta", "base", "title", "head", "xmp", "plaintext", "audio", "video", "source", "canvas", "applet",
        };

        [GeneratedRegex(@"^(?:https?://[^/]+)?/api/RetailPortal/ArticleImage\?id=(?<id>[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12})$", RegexOptions.IgnoreCase)]
        private static partial Regex ImageUrl();

        [GeneratedRegex(@"^(?:https?://|mailto:|tel:)", RegexOptions.IgnoreCase)]
        private static partial Regex SafeLink();

        [GeneratedRegex(@"ArticleImage\?id=([0-9a-fA-F\-]{36})", RegexOptions.IgnoreCase)]
        private static partial Regex ImageId();

        /// <summary>Lọc nội dung; <paramref name="ownImages"/> = tệp ảnh thuộc bài. Trả HTML đã chuẩn hóa (chạy lại cho kết quả y hệt).</summary>
        public static string Clean(string? html, ISet<Guid> ownImages, string? title = null)
        {
            if (string.IsNullOrWhiteSpace(html))
            {
                return string.Empty;
            }
            var s = Build(ownImages, title);
            // Lọc 2 lượt: lượt 2 bắt thẻ sinh ra sau khi bỏ lớp ngoài (chống biến dạng khi trình duyệt đọc lại).
            return s.Sanitize(s.Sanitize(html)).Trim();
        }

        private static HtmlSanitizer Build(ISet<Guid> ownImages, string? title)
        {
            var s = new HtmlSanitizer(new HtmlSanitizerOptions
            {
                AllowedTags = new HashSet<string>(Tags, StringComparer.OrdinalIgnoreCase),
                AllowedAttributes = new HashSet<string>(["href", "src", "alt", "class", "colspan", "rowspan", "rel"], StringComparer.OrdinalIgnoreCase),
                AllowedCssClasses = new HashSet<string>(["al-left", "al-center", "al-right"], StringComparer.Ordinal),
                AllowedSchemes = new HashSet<string>(["http", "https", "mailto", "tel"], StringComparer.OrdinalIgnoreCase),
                UriAttributes = new HashSet<string>(["href", "src"], StringComparer.OrdinalIgnoreCase),
            })
            {
                AllowDataAttributes = false,
                KeepChildNodes = true,
            };
            s.AllowedCssProperties.Clear();
            s.AllowedAtRules.Clear();
            s.RemovingTag += (_, e) =>
            {
                if (Drop.Contains(e.Tag.LocalName))
                {
                    e.Tag.TextContent = string.Empty;
                }
            };
            s.PostProcessNode += (_, e) =>
            {
                if (e.Node is IElement el)
                {
                    Tidy(el, ownImages, title);
                }
            };
            return s;
        }

        private static void Tidy(IElement el, ISet<Guid> ownImages, string? title)
        {
            foreach (string span in new[] { "colspan", "rowspan" })
            {
                if (el.GetAttribute(span) is { } v && (!int.TryParse(v, out int n) || n < 2 || n > 50))
                {
                    el.RemoveAttribute(span);
                }
            }
            switch (el.LocalName)
            {
                case "img":
                    var m = ImageUrl().Match(el.GetAttribute("src") ?? string.Empty);
                    if (!m.Success || !Guid.TryParse(m.Groups["id"].Value, out Guid id) || !ownImages.Contains(id))
                    {
                        el.Remove();
                        return;
                    }
                    el.SetAttribute("src", PortalArticleCodes.ImagePath + id);
                    if (string.IsNullOrWhiteSpace(el.GetAttribute("alt")))
                    {
                        string? caption = el.Closest("figure")?.QuerySelector("figcaption")?.TextContent.Trim();
                        el.SetAttribute("alt", string.IsNullOrEmpty(caption) ? (title ?? string.Empty).Trim() : caption);
                    }
                    break;
                case "a":
                    string href = (el.GetAttribute("href") ?? string.Empty).Trim();
                    if (!SafeLink().IsMatch(href))
                    {
                        el.RemoveAttribute("href");
                        el.RemoveAttribute("rel");
                        break;
                    }
                    el.SetAttribute("rel", "noopener");
                    break;
                default:
                    el.RemoveAttribute("rel");
                    break;
            }
        }

        /// <summary>Ảnh đang dùng trong nội dung đã lọc.</summary>
        public static HashSet<Guid> ImageIds(string? html)
            => [.. ImageId().Matches(html ?? string.Empty).Select(m => Guid.TryParse(m.Groups[1].Value, out Guid g) ? g : Guid.Empty).Where(g => g != Guid.Empty)];

        /// <summary>Bài không có chữ và không có ảnh = chưa có nội dung.</summary>
        public static bool IsEmpty(string? html)
            => ImageIds(html).Count == 0 && string.IsNullOrWhiteSpace(System.Net.WebUtility.HtmlDecode(AnyTag().Replace(html ?? string.Empty, " ")).Replace('\u00A0', ' ').Replace("\u200B", string.Empty));

        [GeneratedRegex("<[^>]*>")]
        private static partial Regex AnyTag();
    }
}
