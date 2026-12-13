using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AppDelicare.Model.Helper;

namespace AppDelicare.Services.Implement.Retail
{
    /// <summary>
    /// PORTAL-CONTENT-1 (2026-12-08): kiểm + chuẩn hóa nội dung từng phần của trang khách lẻ trước khi lưu vào PortalContent.ContentJson.
    /// Chỉ giữ đúng các trường trang khách dùng (khuôn PortalData của app-delicare-client/src/app/portal/portal.model.ts), cắt độ dài,
    /// bỏ khoảng trắng thừa. Nội dung là chữ thuần (trang khách hiển thị bằng Angular interpolation – không chạy HTML).
    /// </summary>
    public static partial class PortalContentRules
    {
        public const int ShortText = 200;
        public const int LongText = 1000;
        public const int Paragraph = 3000;

        private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        /// <summary>Tên phần hiển thị trên giao diện / thông báo.</summary>
        public static string SectionName(string? key) => key switch
        {
            PortalSections.Company => "Thông tin công ty",
            PortalSections.Hero => "Đầu trang chủ",
            PortalSections.Highlights => "Điểm nổi bật",
            PortalSections.Steps => "Các bước đặt hàng",
            PortalSections.About => "Giới thiệu",
            PortalSections.MenuNote => "Ghi chú thực đơn tuần",
            PortalSections.Policy => "Chính sách",
            PortalSections.Texts => "Chữ trên các trang",
            _ => key ?? string.Empty,
        };

        public static string? ResolveSection(string? key)
            => PortalSections.All.FirstOrDefault(s => string.Equals(s, key?.Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>Kiểm + chuẩn hóa ContentJson của 1 phần. Trả (lỗi, null) hoặc (null, JSON đã chuẩn hóa).</summary>
        public static (string? Error, string? Json) Normalize(string section, string? contentJson)
        {
            JsonNode? node;
            try
            {
                node = string.IsNullOrWhiteSpace(contentJson) ? null : JsonNode.Parse(contentJson);
            }
            catch (JsonException)
            {
                return (PortalContentMessage.ContentInvalid, null);
            }
            if (node == null)
            {
                return (PortalContentMessage.ContentInvalid, null);
            }
            try
            {
                var (error, result) = section switch
                {
                    PortalSections.Company => Company(node.AsObject()),
                    PortalSections.Hero => Hero(node.AsObject()),
                    PortalSections.Highlights => IconTexts(node.AsArray(), SectionName(section), 1, 8),
                    PortalSections.Steps => IconTexts(node.AsArray(), SectionName(section), 1, 8),
                    PortalSections.About => About(node.AsObject()),
                    PortalSections.MenuNote => MenuNote(node.AsObject()),
                    PortalSections.Policy => Policy(node.AsObject()),
                    PortalSections.Texts => Texts(node.AsObject()),
                    _ => (PortalContentMessage.SectionInvalid, null),
                };
                return error != null ? (error, null) : (null, result!.ToJsonString(Json));
            }
            catch (InvalidOperationException)
            {
                // AsObject / AsArray / GetValue sai kiểu (vd. gửi mảng cho phần cần đối tượng).
                return (PortalContentMessage.ContentInvalid, null);
            }
        }

        private static (string?, JsonNode?) Company(JsonObject o)
        {
            var r = new JsonObject();
            foreach (var (key, label, max, required) in new (string, string, int, bool)[]
            {
                ("brand", "Tên thương hiệu", ShortText, true), ("legalName", "Tên công ty", 300, true), ("slogan", "Khẩu hiệu", 300, false),
                ("address", "Địa chỉ", 500, false), ("phone", "Điện thoại", 30, true), ("zalo", "Zalo", 300, false), ("email", "Email", 200, false),
                ("website", "Website", 200, false), ("workingHours", "Giờ nhận đơn", 500, false),
            })
            {
                string? v = Text(o, key, max);
                if (required && v == null)
                {
                    return (string.Format(PortalContentMessage.FieldRequired, label), null);
                }
                r[key] = v ?? string.Empty;
            }
            string digits = Regex.Replace(r["phone"]!.GetValue<string>(), @"[^\d+]", string.Empty);
            if (digits.Length < 8)
            {
                return (PortalContentMessage.PhoneInvalid, null);
            }
            r["phoneHref"] = digits;   // tel: – máy chủ tự tính từ số điện thoại
            string? zalo = ZaloLink(r["zalo"]!.GetValue<string>());
            if (zalo == null)
            {
                return (PortalContentMessage.ZaloInvalid, null);
            }
            r["zalo"] = zalo;
            string email = r["email"]!.GetValue<string>();
            if (email.Length > 0 && !EmailPattern().IsMatch(email))
            {
                return (PortalContentMessage.EmailInvalid, null);
            }
            return (null, r);
        }

        private static (string?, JsonNode?) Hero(JsonObject o)
        {
            string? title = Text(o, "title", 300);
            if (title == null)
            {
                return (string.Format(PortalContentMessage.FieldRequired, "Tiêu đề lớn"), null);
            }
            return (null, new JsonObject
            {
                ["eyebrow"] = Text(o, "eyebrow", 300) ?? string.Empty,
                ["title"] = title,
                ["subtitle"] = Text(o, "subtitle", LongText) ?? string.Empty,
            });
        }

        private static (string?, JsonNode?) IconTexts(JsonArray a, string label, int min, int max)
        {
            var r = new JsonArray();
            int i = 0;
            foreach (var item in a)
            {
                i++;
                if (item is not JsonObject x)
                {
                    return (PortalContentMessage.ContentInvalid, null);
                }
                string? title = Text(x, "title", ShortText);
                string? text = Text(x, "text", LongText);
                if (title == null && text == null)
                {
                    continue;   // dòng trống – bỏ
                }
                if (title == null)
                {
                    return (string.Format(PortalContentMessage.ItemRequired, label, i), null);
                }
                var o = new JsonObject();
                string? icon = Icon(x);
                if (icon != null)
                {
                    o["icon"] = icon;
                }
                o["title"] = title;
                o["text"] = text ?? string.Empty;
                r.Add(o);
            }
            if (r.Count < min)
            {
                return (string.Format(PortalContentMessage.ListRequired, label, min), null);
            }
            return r.Count > max ? (string.Format(PortalContentMessage.ListTooLong, label, max), null) : (null, r);
        }

        private static (string?, JsonNode?) About(JsonObject o)
        {
            string? title = Text(o, "title", 300);
            if (title == null)
            {
                return (string.Format(PortalContentMessage.FieldRequired, "Tiêu đề"), null);
            }
            var paragraphs = Texts(o["paragraphs"], Paragraph);
            if (paragraphs.Count == 0)
            {
                return (string.Format(PortalContentMessage.ListRequired, "Đoạn giới thiệu", 1), null);
            }
            if (paragraphs.Count > 10)
            {
                return (string.Format(PortalContentMessage.ListTooLong, "Đoạn giới thiệu", 10), null);
            }
            var (error, values) = o["values"] is JsonArray va ? IconTexts(va, "Giá trị cốt lõi", 0, 8) : (null, new JsonArray());
            if (error != null)
            {
                return (error, null);
            }
            return (null, new JsonObject { ["title"] = title, ["paragraphs"] = ToArray(paragraphs), ["values"] = values });
        }

        /// <summary>
        /// Zalo: người dùng gõ số điện thoại (vd. "0934 660 640") → https://zalo.me/0934660640; "zalo.me/…" → thêm https://;
        /// đường dẫn https:// giữ nguyên. Trống → "". Sai → null.
        /// </summary>
        public static string? ZaloLink(string? value)
        {
            string v = (value ?? string.Empty).Trim();
            if (v.Length == 0)
            {
                return string.Empty;
            }
            string digits = Regex.Replace(v, @"[\s.\-()]", string.Empty);
            if (Regex.IsMatch(digits, @"^\+?\d{8,15}$"))
            {
                return "https://zalo.me/" + digits.TrimStart('+');
            }
            if (v.StartsWith("zalo.me/", StringComparison.OrdinalIgnoreCase))
            {
                v = "https://" + v;
            }
            return v.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !v.Any(char.IsWhiteSpace) ? v : null;
        }

        /// <summary>Chữ trên các trang (PORTAL-CONTENT-2): chỉ giữ khóa đã biết; ô trống bị bỏ → trang khách dùng chữ mặc định.</summary>
        public static readonly (string Key, int Max)[] TextKeys =
        [
            ("homeProductsTitle", 300), ("homeProductsText", LongText), ("homeStepsTitle", 300), ("homeStepsText", LongText),
            ("homePoliciesTitle", 300), ("homePoliciesText", LongText), ("ctaTitle", 300), ("ctaText", LongText),
            ("productsTitle", 300), ("productsText", LongText),
            ("contactTitle", 300), ("contactZaloText", LongText), ("contactAddressTitle", 300), ("b2bTitle", 300), ("b2bText", LongText),
        ];

        private static (string?, JsonNode?) Texts(JsonObject o)
        {
            var r = new JsonObject();
            foreach (var (key, max) in TextKeys)
            {
                if (Text(o, key, max) is { } v)
                {
                    r[key] = v;
                }
            }
            return (null, r);
        }

        private static (string?, JsonNode?) MenuNote(JsonObject o)
            => (null, new JsonObject { ["note"] = Text(o, "note", LongText) ?? string.Empty });

        private static (string?, JsonNode?) Policy(JsonObject o)
        {
            if (o["sections"] is not JsonArray sections)
            {
                return (string.Format(PortalContentMessage.ListRequired, "Mục của chính sách", 1), null);
            }
            var r = new JsonArray();
            int i = 0;
            foreach (var s in sections)
            {
                i++;
                if (s is not JsonObject x)
                {
                    return (PortalContentMessage.ContentInvalid, null);
                }
                string? heading = Text(x, "heading", 300);
                var items = Texts(x["items"], LongText);
                if (heading == null && items.Count == 0)
                {
                    continue;
                }
                if (heading == null)
                {
                    return (string.Format(PortalContentMessage.ItemRequired, "Mục của chính sách", i), null);
                }
                if (items.Count > 30)
                {
                    return (string.Format(PortalContentMessage.ListTooLong, heading, 30), null);
                }
                r.Add(new JsonObject { ["heading"] = heading, ["items"] = ToArray(items) });
            }
            if (r.Count == 0)
            {
                return (string.Format(PortalContentMessage.ListRequired, "Mục của chính sách", 1), null);
            }
            if (r.Count > 20)
            {
                return (string.Format(PortalContentMessage.ListTooLong, "Mục của chính sách", 20), null);
            }
            var result = new JsonObject();
            string? icon = Icon(o);
            if (icon != null)
            {
                result["icon"] = icon;
            }
            result["sections"] = r;
            return (null, result);
        }

        /// <summary>Đường dẫn chính sách: chữ thường không dấu, số, '-' (tạo từ tên khi trống). Trả null nếu không hợp lệ.</summary>
        public static string? Slug(string? slug, string? title)
        {
            string source = string.IsNullOrWhiteSpace(slug) ? title ?? string.Empty : slug;
            string s = RemoveDiacritics(source.Trim().ToLowerInvariant());
            s = Regex.Replace(s, @"[^a-z0-9]+", "-").Trim('-');
            if (s.Length > 100)
            {
                s = s[..100].TrimEnd('-');
            }
            return SlugPattern().IsMatch(s) ? s : null;
        }

        public static string RemoveDiacritics(string s)
        {
            string d = s.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
            var b = new StringBuilder(d.Length);
            foreach (char c in d)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    b.Append(c);
                }
            }
            return b.ToString().Normalize(NormalizationForm.FormC);
        }

        /// <summary>Chuỗi đã bỏ khoảng trắng đầu / cuối, gộp khoảng trắng trong dòng (giữ xuống dòng), cắt độ dài; rỗng → null.</summary>
        public static string? Clean(string? s, int max)
        {
            if (string.IsNullOrWhiteSpace(s))
            {
                return null;
            }
            string t = string.Join("\n", s.Replace("\r\n", "\n").Split('\n').Select(l => Regex.Replace(l, @"[ \t]+", " ").Trim()))
                .Trim('\n');
            t = Regex.Replace(t, @"\n{3,}", "\n\n");
            return t.Length > max ? t[..max] : t;
        }

        private static string? Text(JsonObject o, string key, int max)
            => o[key] is JsonValue v && v.TryGetValue(out string? s) ? Clean(s, max) : null;

        private static List<string> Texts(JsonNode? node, int max)
            => node is JsonArray a
                ? a.Select(x => x is JsonValue v && v.TryGetValue(out string? s) ? Clean(s, max) : null).Where(x => x != null).Cast<string>().ToList()
                : [];

        private static JsonArray ToArray(IEnumerable<string> items) => new([.. items.Select(x => (JsonNode)JsonValue.Create(x)!)]);

        /// <summary>Tên biểu tượng Material (vd. verified, local_shipping); sai → bỏ.</summary>
        private static string? Icon(JsonObject o)
        {
            string? icon = Text(o, "icon", 40);
            return icon != null && IconPattern().IsMatch(icon) ? icon : null;
        }

        [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*$")]
        private static partial Regex SlugPattern();

        [GeneratedRegex(@"^[a-z0-9_]{1,40}$")]
        private static partial Regex IconPattern();

        [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
        private static partial Regex EmailPattern();
    }
}
