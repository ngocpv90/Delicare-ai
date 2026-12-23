using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AppDelicare.Data.Share;
using AppDelicare.Model.Option;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement.Agent
{
    /// <summary>AI-29.1 (D-216): thông tin 1 tệp người dùng đính cho trợ lý – lưu cạnh tệp dưới dạng <c>&lt;id&gt;.json</c> (không bảng, D-216 l).</summary>
    public sealed class AssistantFileMeta
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>.xlsx hoặc .csv</summary>
        public string Ext { get; set; } = ".xlsx";
        public long Size { get; set; }
        public DateTime UploadedAt { get; set; }
        public Guid OwnerUserId { get; set; }
        /// <summary>SHA-256 của tệp gốc lúc tải – test / kiểm tệp gốc không đổi (D-216 h).</summary>
        public string Sha256 { get; set; } = string.Empty;
        public int Sheets { get; set; }
        public int Rows { get; set; }
        public int Formulas { get; set; }
        /// <summary>Cột che trước khi gửi model (SĐT, CCCD, email, STK) – "Sheet › Cột".</summary>
        public List<string> MaskedColumns { get; set; } = [];
        /// <summary>Cột lương / hồ sơ cá nhân – giao diện hỏi trước khi gửi (D-216 i, không chặn cứng).</summary>
        public List<string> SensitiveColumns { get; set; } = [];
        /// <summary>Người tải đã đồng ý gửi cột nhạy cảm cho trợ lý.</summary>
        public bool SensitiveOk { get; set; }
        public bool HasMarked { get; set; }
        /// <summary>Câu báo khi đọc (công thức không tính lại được, sheet bị cắt bớt…).</summary>
        public List<string> Notes { get; set; } = [];
    }

    /// <summary>AI-29.1: kiểm tệp theo NỘI DUNG (không chỉ đuôi) – .xlsx thật (zip OOXML, không macro, không bom nén), .csv chữ thường (bảng mã tiếng Việt).</summary>
    public static class AssistantFileSniff
    {
        public const string OnlyTypes = "Đợt này trợ lý chỉ nhận tệp Excel .xlsx hoặc .csv (PDF, Word, .xls để đợt sau)";

        /// <summary>Trả null = hợp lệ; ngược lại câu báo tiếng Việt dễ hiểu.</summary>
        public static string? Check(byte[] data, string ext, AgentFileOptions o)
        {
            if (data.Length == 0)
            {
                return "Tệp rỗng";
            }
            if (data.Length > (long)o.MaxFileSizeMb * 1024 * 1024)
            {
                return $"Tệp quá {o.MaxFileSizeMb} MB";
            }
            bool ole = data.Length >= 8 && data[0] == 0xD0 && data[1] == 0xCF && data[2] == 0x11 && data[3] == 0xE0;
            if (ole)
            {
                return "Tệp có mật khẩu hoặc là định dạng .xls cũ – mở bằng Excel, bỏ mật khẩu rồi lưu lại thành .xlsx";
            }
            bool zip = data.Length >= 4 && data[0] == 0x50 && data[1] == 0x4B && data[2] == 0x03 && data[3] == 0x04;
            if (ext == ".xlsx")
            {
                if (!zip)
                {
                    return "Tệp không phải Excel .xlsx (nội dung không đúng định dạng) – lưu lại bằng Excel rồi tải lên";
                }
                return CheckZip(data, o);
            }
            if (ext == ".csv")
            {
                if (zip)
                {
                    return "Tệp đuôi .csv nhưng nội dung là Excel – đổi đuôi thành .xlsx";
                }
                int n = Math.Min(data.Length, 65536);
                for (int i = 0; i < n; i++)
                {
                    if (data[i] == 0)
                    {
                        return "Tệp .csv có ký tự lạ (không phải tệp chữ) – xuất lại từ Excel dạng CSV UTF-8";
                    }
                }
                return null;
            }
            return OnlyTypes;
        }

        private static string? CheckZip(byte[] data, AgentFileOptions o)
        {
            try
            {
                using var zip = new ZipArchive(new MemoryStream(data, false), ZipArchiveMode.Read);
                if (zip.Entries.Count > 5000)
                {
                    return "Tệp có cấu trúc bất thường (quá nhiều phần) – trợ lý không đọc";
                }
                long total = 0;
                bool workbook = false, types = false;
                foreach (var e in zip.Entries)
                {
                    total += e.Length;
                    if (total > (long)o.MaxUnzippedMb * 1024 * 1024)
                    {
                        return $"Tệp nén bất thường (giải nén quá {o.MaxUnzippedMb} MB) – trợ lý không đọc";
                    }
                    if (e.CompressedLength > 0 && e.Length > 1024 * 1024 && e.Length / e.CompressedLength > o.MaxCompressionRatio)
                    {
                        return "Tệp nén bất thường (tỷ lệ nén quá cao) – trợ lý không đọc";
                    }
                    string n = e.FullName.Replace('\\', '/');
                    if (n.Equals("xl/workbook.xml", StringComparison.OrdinalIgnoreCase)) workbook = true;
                    if (n.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase)) types = true;
                    if (n.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase))
                    {
                        return "Tệp có macro – lưu lại thành .xlsx (không macro) rồi tải lên";
                    }
                    if (n.Equals("EncryptedPackage", StringComparison.OrdinalIgnoreCase))
                    {
                        return "Tệp có mật khẩu – bỏ mật khẩu rồi tải lên";
                    }
                }
                return workbook && types ? null : "Tệp không phải Excel .xlsx (thiếu phần workbook) – lưu lại bằng Excel rồi tải lên";
            }
            catch (InvalidDataException)
            {
                return "Tệp Excel bị hỏng – mở bằng Excel, lưu lại rồi tải lên";
            }
        }

        /// <summary>.csv: UTF-8 (có / không BOM) nếu hợp lệ; không thì Windows-1258 (tiếng Việt Windows) – đúng bảng mã tiếng Việt.</summary>
        public static string DecodeCsv(byte[] data)
        {
            if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
            {
                return Encoding.UTF8.GetString(data, 3, data.Length - 3);
            }
            try
            {
                return new UTF8Encoding(false, true).GetString(data);
            }
            catch (DecoderFallbackException)
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding(1258).GetString(data);
            }
        }
    }

    /// <summary>
    /// AI-29.1 (D-216 i): kho tệp trợ lý – <c>DocumentStorage:RootPath/assistant-files/&lt;người tải&gt;/&lt;id&gt;.(xlsx|csv|json)</c>. Mọi lần đọc dựng đường dẫn từ
    /// NGƯỜI ĐANG HỎI + mã tệp (32 ký tự hex) → người khác không mở được kể cả đoán mã; meta còn ghi chủ tệp và được so lại. Tệp gốc không bao giờ ghi đè.
    /// Docker: thư mục gắn volume <c>api-docs</c> cho api, job, toolgateway (D-216). Máy dev: đặt cùng một đường dẫn tuyệt đối cho api và toolgateway.
    /// </summary>
    public sealed class AssistantFileStore(IOptions<DocumentStorageOptions> storage, IOptions<AgentOptions> agent, IClock clock)
    {
        private static readonly Regex IdRx = new("^[0-9a-f]{32}$", RegexOptions.Compiled);
        public const string Folder = "assistant-files";
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = false };

        public AgentFileOptions Options => agent.Value.Files ?? new AgentFileOptions();

        private string Root => Path.GetFullPath(Path.Combine(string.IsNullOrWhiteSpace(storage.Value.RootPath) ? "App_Data/DocumentFiles" : storage.Value.RootPath, Folder));

        private string Dir(Guid owner) => Path.Combine(Root, owner.ToString("N"));

        public static bool ValidId(string? id) => id != null && IdRx.IsMatch(id);

        public static string? ExtOf(string? name)
        {
            string e = Path.GetExtension(name ?? string.Empty).ToLowerInvariant();
            return e is ".xlsx" or ".csv" ? e : null;
        }

        /// <summary>Lưu tệp đã kiểm; quá số tệp / người thì xóa tệp cũ nhất.</summary>
        public async Task<(AssistantFileMeta? Meta, string? Error)> SaveAsync(Guid owner, string fileName, byte[] data)
        {
            string name = Path.GetFileName(fileName ?? string.Empty).Trim();
            if (name.Length is 0 or > 200)
            {
                return (null, "Tên tệp không hợp lệ");
            }
            string? ext = ExtOf(name);
            if (ext == null)
            {
                return (null, AssistantFileSniff.OnlyTypes);
            }
            if (AssistantFileSniff.Check(data, ext, Options) is { } err)
            {
                return (null, err);
            }
            string id = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            string dir = Dir(owner);
            Directory.CreateDirectory(dir);
            await File.WriteAllBytesAsync(Path.Combine(dir, id + ext), data);
            var meta = new AssistantFileMeta
            {
                Id = id, Name = name, Ext = ext, Size = data.Length, UploadedAt = clock.Now, OwnerUserId = owner,
                Sha256 = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant(),
            };
            Write(meta);
            foreach (var old in List(owner).Skip(Math.Max(1, Options.MaxFilesPerUser)))
            {
                Delete(owner, old.Id);
            }
            return (meta, null);
        }

        public void Write(AssistantFileMeta meta)
        {
            string dir = Dir(meta.OwnerUserId);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, meta.Id + ".json"), JsonSerializer.Serialize(meta, Json), new UTF8Encoding(false));
        }

        /// <summary>Tệp của người hỏi, mới nhất trước.</summary>
        public List<AssistantFileMeta> List(Guid owner)
        {
            string dir = Dir(owner);
            if (!Directory.Exists(dir)) return [];
            var list = new List<AssistantFileMeta>();
            foreach (var f in Directory.EnumerateFiles(dir, "*.json"))
            {
                if (ReadMeta(f) is { } m && m.OwnerUserId == owner && ValidId(m.Id)) list.Add(m);
            }
            return [.. list.OrderByDescending(m => m.UploadedAt).ThenBy(m => m.Id, StringComparer.Ordinal)];
        }

        /// <summary>Mở meta – CHỈ khi tệp thuộc người hỏi (đường dẫn dựng từ người hỏi + meta.OwnerUserId so lại).</summary>
        public AssistantFileMeta? Get(Guid owner, string? id)
        {
            if (!ValidId(id) || owner == Guid.Empty) return null;
            var m = ReadMeta(Path.Combine(Dir(owner), id + ".json"));
            return m != null && m.OwnerUserId == owner && m.Id == id && File.Exists(PathOf(m)) ? m : null;
        }

        public string PathOf(AssistantFileMeta m) => Path.Combine(Dir(m.OwnerUserId), m.Id + m.Ext);

        public string MarkedPathOf(AssistantFileMeta m) => Path.Combine(Dir(m.OwnerUserId), m.Id + ".danh-dau.xlsx");

        public async Task<byte[]?> ReadAsync(AssistantFileMeta m)
        {
            string p = PathOf(m);
            return File.Exists(p) ? await File.ReadAllBytesAsync(p) : null;
        }

        public bool Delete(Guid owner, string? id)
        {
            if (!ValidId(id) || owner == Guid.Empty) return false;
            bool any = false;
            foreach (var p in new[] { id + ".xlsx", id + ".csv", id + ".json", id + ".danh-dau.xlsx" }.Select(x => Path.Combine(Dir(owner), x)))
            {
                if (File.Exists(p))
                {
                    File.Delete(p);
                    any = true;
                }
            }
            return any;
        }

        /// <summary>Job AssistantFilePurge: xóa tệp (cả bản đánh dấu) quá Agent:Files:RetentionDays ngày. Trả số tệp đã xóa.</summary>
        public int Purge()
        {
            if (!Directory.Exists(Root)) return 0;
            DateTime cut = clock.Now.AddDays(-Math.Max(1, Options.RetentionDays));
            int n = 0;
            foreach (var dir in Directory.EnumerateDirectories(Root))
            {
                if (!Guid.TryParseExact(Path.GetFileName(dir), "N", out var owner)) continue;
                foreach (var f in Directory.EnumerateFiles(dir, "*.json"))
                {
                    var m = ReadMeta(f);
                    if (m == null)
                    {
                        // meta hỏng: theo giờ sửa tệp
                        if (File.GetLastWriteTime(f) < cut) { File.Delete(f); }
                        continue;
                    }
                    if (m.UploadedAt < cut && Delete(owner, m.Id)) n++;
                }
                // tệp lẻ không có meta (ghi dở) quá hạn
                foreach (var f in Directory.EnumerateFiles(dir).Where(x => !x.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
                {
                    string id = Path.GetFileName(f).Split('.')[0];
                    if (!File.Exists(Path.Combine(dir, id + ".json")) && File.GetLastWriteTime(f) < cut) File.Delete(f);
                }
            }
            if (n > 0) Log.Information("[AssistantFile] Xóa {N} tệp trợ lý quá {D} ngày", n, Options.RetentionDays);
            return n;
        }

        private static AssistantFileMeta? ReadMeta(string path)
        {
            try
            {
                return File.Exists(path) ? JsonSerializer.Deserialize<AssistantFileMeta>(File.ReadAllText(path, Encoding.UTF8), Json) : null;
            }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
                return null;
            }
        }
    }
}
