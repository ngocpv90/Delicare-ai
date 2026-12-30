#nullable enable
using System.Collections.Concurrent;
using System.Globalization;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using Microsoft.Extensions.Options;
using PDFtoImage;
using PDFtoImage.Exceptions;
using Serilog;
using SkiaSharp;

namespace AppDelicare.Services.Implement.Retail
{
    /// <summary>
    /// PORTAL-BV-1 (BV1-3): tệp của bài viết trang khách. PDF → từng trang thành ảnh (PDFtoImage / PDFium), ảnh → thu gọn; quyền "Chỉ cho xem" có chữ mờ vẽ THẲNG vào ảnh.
    /// Ảnh trang giữ trong <c>&lt;DocumentStorage:RootPath&gt;/_cache/portal/&lt;sha256&gt;/&lt;xem|day-du&gt;/</c> (cùng volume tài liệu, theo nội dung tệp – mất thì tạo lại từ tệp gốc).
    /// Lớp này KHÔNG kiểm quyền: nơi gọi phải kiểm bài đang hiện (công khai) hoặc quyền màn (quản trị).
    /// </summary>
    public interface IPortalArticleFileService
    {
        /// <summary>PDF / Ảnh / Word / Excel theo đuôi tệp.</summary>
        string KindOf(string? extension);

        /// <summary>Tạo ảnh trang (nếu chưa có) và trả số trang; Error = câu báo tiếng Việt có tên tệp. Word / Excel → 0 trang, "Chỉ cho xem" thì báo lỗi.</summary>
        Task<(int Pages, string? Error)> PrepareAsync(DocumentFile file, string mode, string? displayName);

        /// <summary>Ảnh một trang (từ 1). Null = không có trang đó / không đọc được.</summary>
        Task<FileContentModel?> PageAsync(DocumentFile file, string mode, int page);

        /// <summary>Ảnh chèn trong bài / ảnh đại diện – đã thu gọn, bỏ thông tin máy chụp. Null = không phải ảnh / thiếu tệp.</summary>
        Task<FileContentModel?> ImageAsync(DocumentFile file);

        /// <summary>Tệp gốc (chỉ dùng cho quyền "Cho xem và tải về").</summary>
        Task<FileContentModel?> OriginalAsync(DocumentFile file, string? displayName);
    }

    public sealed class PortalArticleFileService(IOptions<DocumentStorageOptions> storage) : IPortalArticleFileService
    {
        public const string Watermark = "DELICARE · CHỈ XEM";
        public const string OfficeViewError = "Tệp Word, Excel chưa xem được trên trang. Hãy tải lên bản PDF.";
        private const int PageWidth = 1400;
        private const int MaxPageHeight = 5000;
        private const int ImageWidth = 1600;
        private const long MaxPixels = 60_000_000;
        private const int JpegQuality = 84;

        /// <summary>PDFium không chạy song song được – và mỗi tệp chỉ chuyển một lần.</summary>
        private static readonly SemaphoreSlim Render = new(1, 1);
        private static readonly ConcurrentDictionary<string, SKTypeface> Faces = new();

        private string Root => Path.GetFullPath(string.IsNullOrWhiteSpace(storage.Value.RootPath) ? "App_Data/DocumentFiles" : storage.Value.RootPath);

        private static bool IsPdf(string ext) => ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase);
        private static bool IsImage(string ext) => ext.ToLowerInvariant() is ".jpg" or ".jpeg" or ".png";

        public string KindOf(string? extension) => (extension ?? string.Empty).ToLowerInvariant() switch
        {
            ".pdf" => "PDF",
            ".jpg" or ".jpeg" or ".png" => "Ảnh",
            ".docx" => "Word",
            ".xlsx" => "Excel",
            _ => "Tệp",
        };

        public async Task<(int Pages, string? Error)> PrepareAsync(DocumentFile file, string mode, string? displayName)
        {
            string name = string.IsNullOrWhiteSpace(displayName) ? file.FileName ?? "tệp" : displayName.Trim();
            var key = DocumentStorageRules.Parse(file.FileNameHas);
            if (key == null)
            {
                return (0, $"Tệp \"{name}\" không đọc được. Hãy tải lên lại.");
            }
            if (!IsPdf(key.Extension) && !IsImage(key.Extension))
            {
                return mode == PortalArticleCodes.ModeDownload ? (0, null) : (0, OfficeViewError);
            }
            string dir = CacheDir(key.Sha256, mode);
            if (ReadCount(dir) is { } ready)
            {
                return (ready, null);
            }
            string path = DocumentStorageRules.FullPath(Root, file.FileNameHas!);
            if (!File.Exists(path))
            {
                return (0, $"Không tìm thấy tệp \"{name}\" trên máy chủ. Hãy tải lên lại.");
            }
            byte[] content = await File.ReadAllBytesAsync(path);
            await Render.WaitAsync();
            try
            {
                if (ReadCount(dir) is { } done)
                {
                    return (done, null);
                }
                return await Task.Run(() => IsPdf(key.Extension) ? RenderPdf(content, dir, mode, name) : RenderImage(content, dir, mode, name));
            }
            finally
            {
                Render.Release();
            }
        }

        private (int, string?) RenderPdf(byte[] pdf, string dir, string mode, string name)
        {
            int max = Math.Max(1, storage.Value.MaxPdfPages);
            string temp = dir + ".tam-" + Guid.NewGuid().ToString("N")[..8];
            try
            {
#pragma warning disable CA1416 // PDFtoImage chạy trên Windows + Linux (container)
                var sizes = Conversion.GetPageSizes(pdf);
                if (sizes.Count == 0)
                {
                    return (0, $"Tệp \"{name}\" không có trang nào.");
                }
                if (sizes.Count > max)
                {
                    return (0, $"Tệp \"{name}\" có {sizes.Count} trang, tối đa {max} trang. Hãy tách tệp hoặc giảm số trang.");
                }
                Directory.CreateDirectory(temp);
                for (int i = 0; i < sizes.Count; i++)
                {
                    double ratio = sizes[i].Width <= 0 ? 1 : sizes[i].Height / sizes[i].Width;
                    var options = ratio * PageWidth > MaxPageHeight
                        ? new RenderOptions(Height: MaxPageHeight, WithAspectRatio: true, WithAnnotations: true, WithFormFill: true, BackgroundColor: SKColors.White)
                        : new RenderOptions(Width: PageWidth, WithAspectRatio: true, WithAnnotations: true, WithFormFill: true, BackgroundColor: SKColors.White);
                    using var bitmap = Conversion.ToImage(pdf, new Index(i), options: options);
                    SavePage(bitmap, temp, i + 1, mode);
                }
#pragma warning restore CA1416
                Publish(temp, dir, sizes.Count);
                return (sizes.Count, null);
            }
            catch (PdfPasswordProtectedException)
            {
                return (0, $"Tệp \"{name}\" có mật khẩu. Hãy bỏ mật khẩu rồi tải lên lại.");
            }
            catch (PdfException ex)
            {
                Log.Warning("[PortalArticleFileService] PDF hỏng: {Message}", ex.Message);
                return (0, $"Tệp \"{name}\" bị hỏng hoặc không phải PDF hợp lệ. Hãy xuất lại PDF rồi tải lên.");
            }
            finally
            {
                Drop(temp);
            }
        }

        private static (int, string?) RenderImage(byte[] content, string dir, string mode, string name)
        {
            string temp = dir + ".tam-" + Guid.NewGuid().ToString("N")[..8];
            try
            {
                using var bitmap = Decode(content, 2000);
                if (bitmap == null)
                {
                    return (0, $"Ảnh \"{name}\" bị hỏng hoặc quá lớn. Hãy lưu lại ảnh rồi tải lên.");
                }
                Directory.CreateDirectory(temp);
                SavePage(bitmap, temp, 1, mode);
                Publish(temp, dir, 1);
                return (1, null);
            }
            finally
            {
                Drop(temp);
            }
        }

        public async Task<FileContentModel?> PageAsync(DocumentFile file, string mode, int page)
        {
            var key = DocumentStorageRules.Parse(file.FileNameHas);
            if (key == null || page < 1)
            {
                return null;
            }
            var (pages, error) = await PrepareAsync(file, mode, null);
            if (error != null || page > pages)
            {
                return null;
            }
            string path = Path.Combine(CacheDir(key.Sha256, mode), PageName(page));
            return File.Exists(path) ? new FileContentModel { Content = await File.ReadAllBytesAsync(path), ContentType = "image/jpeg", FileName = $"trang-{page}.jpg" } : null;
        }

        public async Task<FileContentModel?> ImageAsync(DocumentFile file)
        {
            var key = DocumentStorageRules.Parse(file.FileNameHas);
            if (key == null || !IsImage(key.Extension))
            {
                return null;
            }
            bool png = key.Extension.Equals(".png", StringComparison.OrdinalIgnoreCase);
            string dir = Path.Combine(Root, "_cache", "portal", key.Sha256, "anh");
            string path = Path.Combine(dir, png ? "anh.png" : "anh.jpg");
            if (!File.Exists(path))
            {
                string source = DocumentStorageRules.FullPath(Root, file.FileNameHas!);
                if (!File.Exists(source))
                {
                    return null;
                }
                byte[] raw = await File.ReadAllBytesAsync(source);
                await Render.WaitAsync();
                try
                {
                    if (!File.Exists(path))
                    {
                        using var bitmap = Decode(raw, ImageWidth);
                        if (bitmap == null)
                        {
                            return null;
                        }
                        Directory.CreateDirectory(dir);
                        string temp = path + ".tam-" + Guid.NewGuid().ToString("N")[..8];
                        Encode(bitmap, temp, png ? SKEncodedImageFormat.Png : SKEncodedImageFormat.Jpeg);
                        File.Move(temp, path, true);
                    }
                }
                finally
                {
                    Render.Release();
                }
            }
            return new FileContentModel { Content = await File.ReadAllBytesAsync(path), ContentType = png ? "image/png" : "image/jpeg", FileName = Path.GetFileName(path) };
        }

        public async Task<FileContentModel?> OriginalAsync(DocumentFile file, string? displayName)
        {
            var key = DocumentStorageRules.Parse(file.FileNameHas);
            if (key == null)
            {
                return null;
            }
            string path = DocumentStorageRules.FullPath(Root, file.FileNameHas!);
            if (!File.Exists(path))
            {
                return null;
            }
            return new FileContentModel
            {
                Content = await File.ReadAllBytesAsync(path),
                ContentType = DocumentStorageRules.ContentTypes.GetValueOrDefault(key.Extension, "application/octet-stream"),
                FileName = DocumentStorageRules.SafeFileName((string.IsNullOrWhiteSpace(displayName) ? "tep" : displayName.Trim().Replace('/', '-')) + key.Extension),
            };
        }

        // ───────────────────────────── bộ đệm + vẽ

        private string CacheDir(string sha, string mode) => Path.Combine(Root, "_cache", "portal", sha, mode == PortalArticleCodes.ModeDownload ? "day-du" : "xem");

        private static string PageName(int page) => page.ToString("000", CultureInfo.InvariantCulture) + ".jpg";

        /// <summary>Tệp <c>so-trang.txt</c> ghi cuối cùng – có nó = đủ mọi trang.</summary>
        private static int? ReadCount(string dir)
        {
            string meta = Path.Combine(dir, "so-trang.txt");
            return File.Exists(meta) && int.TryParse(File.ReadAllText(meta), out int n) && n > 0 && File.Exists(Path.Combine(dir, PageName(n))) ? n : null;
        }

        private static void Publish(string temp, string dir, int pages)
        {
            File.WriteAllText(Path.Combine(temp, "so-trang.txt"), pages.ToString(CultureInfo.InvariantCulture));
            Drop(dir); // bản dở dang của lần trước (không có đủ trang)
            Directory.CreateDirectory(Path.GetDirectoryName(dir)!);
            Directory.Move(temp, dir);
        }

        private static void Drop(string dir)
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }

        private static void SavePage(SKBitmap page, string dir, int no, string mode)
        {
            if (mode != PortalArticleCodes.ModeDownload)
            {
                DrawWatermark(page);
            }
            Encode(page, Path.Combine(dir, PageName(no)), SKEncodedImageFormat.Jpeg);
        }

        private static void Encode(SKBitmap bitmap, string path, SKEncodedImageFormat format)
        {
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(format, JpegQuality);
            using var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            data.SaveTo(fs);
        }

        /// <summary>Đọc ảnh: chặn ảnh quá nhiều điểm ảnh, xoay đúng chiều chụp, nền trắng, thu về bề rộng tối đa.</summary>
        private static SKBitmap? Decode(byte[] content, int maxWidth)
        {
            using var codec = SKCodec.Create(new SKMemoryStream(content));
            if (codec == null || codec.Info.Width <= 0 || codec.Info.Height <= 0 || (long)codec.Info.Width * codec.Info.Height > MaxPixels)
            {
                return null;
            }
            using var raw = SKBitmap.Decode(codec);
            if (raw == null)
            {
                return null;
            }
            bool swap = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
            int w = swap ? raw.Height : raw.Width, h = swap ? raw.Width : raw.Height;
            float scale = Math.Min(1f, maxWidth / (float)Math.Max(w, h));
            var result = new SKBitmap(Math.Max(1, (int)Math.Round(w * scale)), Math.Max(1, (int)Math.Round(h * scale)), SKColorType.Rgba8888, SKAlphaType.Premul);
            using var canvas = new SKCanvas(result);
            canvas.Clear(SKColors.White);
            canvas.Scale(scale);
            switch (codec.EncodedOrigin)
            {
                case SKEncodedOrigin.TopRight: canvas.Translate(w, 0); canvas.Scale(-1, 1); break;
                case SKEncodedOrigin.BottomRight: canvas.Translate(w, h); canvas.RotateDegrees(180); break;
                case SKEncodedOrigin.BottomLeft: canvas.Translate(0, h); canvas.Scale(1, -1); break;
                case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90); canvas.Scale(1, -1); break;
                case SKEncodedOrigin.RightTop: canvas.Translate(w, 0); canvas.RotateDegrees(90); break;
                case SKEncodedOrigin.RightBottom: canvas.Translate(w, h); canvas.RotateDegrees(90); canvas.Scale(-1, 1); break;
                case SKEncodedOrigin.LeftBottom: canvas.Translate(0, h); canvas.RotateDegrees(-90); break;
                default: break;
            }
            using var image = SKImage.FromBitmap(raw);
            canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            canvas.Flush();
            return result;
        }

        /// <summary>Chữ mờ nghiêng −28° lặp khắp trang – chữ nhúng sẵn (Noto Sans) nên đủ dấu tiếng Việt trên mọi máy chủ.</summary>
        private static void DrawWatermark(SKBitmap page)
        {
            using var canvas = new SKCanvas(page);
            float size = Math.Clamp(page.Width / 32f, 12f, 60f);
            using var font = new SKFont(Face(), size);
            using var paint = new SKPaint { Color = new SKColor(0x6b, 0x7a, 0x5e, 82), IsAntialias = true };
            float textWidth = font.MeasureText(Watermark);
            float stepX = textWidth * 1.35f, stepY = size * 8.5f;
            float reach = (float)Math.Sqrt(((double)page.Width * page.Width) + ((double)page.Height * page.Height));
            canvas.Save();
            canvas.Translate(page.Width / 2f, page.Height / 2f);
            canvas.RotateDegrees(-28);
            int row = 0;
            for (float y = -reach / 2; y < reach / 2; y += stepY, row++)
            {
                for (float x = (-reach / 2) - (row % 2 * stepX / 2); x < reach / 2; x += stepX)
                {
                    canvas.DrawText(Watermark, x, y, SKTextAlign.Left, font, paint);
                }
            }
            canvas.Restore();
            canvas.Flush();
        }

        private static SKTypeface Face() => Faces.GetOrAdd("bold", _ =>
        {
            const string resource = "AppDelicare.Fonts.NotoSans-Bold.ttf";
            using var s = typeof(PortalArticleFileService).Assembly.GetManifestResourceStream(resource) ?? throw new InvalidOperationException("Thiếu font nhúng " + resource);
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return SKTypeface.FromData(SKData.CreateCopy(ms.ToArray()));
        });
    }
}
