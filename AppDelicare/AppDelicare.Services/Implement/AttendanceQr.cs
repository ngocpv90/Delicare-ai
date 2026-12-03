#nullable enable
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// ATT-QR-1 (D-158 b, g): mã QR chấm công in giấy tại trạm. Nội dung = <c>&lt;web&gt;/cc/&lt;mã trạm&gt;.&lt;chữ ký&gt;</c>;
    /// chữ ký = HMAC-SHA256(khóa máy chủ, "MÃ|lần in") → 16 ký tự base64url. Không tự tạo mã bằng cách gõ mã trạm; "In lại mã mới" tăng lần in → tờ cũ hết hiệu lực ngay.
    /// Khóa: <c>BusinessRules:Hr:AttendanceQrKey</c> (biến môi trường / user-secrets – KHÔNG commit); trống → suy ra từ <c>Jwt:SigningKey</c> (cũng là bí mật máy chủ).
    /// Lần in theo trạm: dòng <c>IntegrationLog</c> (OperationCode <see cref="RotateOperation"/>, append-only – như ngân sách AI), không thêm bảng / cột (D-158 h).
    /// </summary>
    public static class AttendanceQr
    {
        public const string RotateOperation = "attendance_qr_rotate";
        public const string Direction = "QR";
        public const int SignatureLength = 16;
        public const string InvalidMessage = "Mã QR không hợp lệ hoặc đã được thay – báo quản lý";

        public static string Sign(byte[] key, string code, int version)
        {
            using var h = new HMACSHA256(key);
            byte[] mac = h.ComputeHash(Encoding.UTF8.GetBytes(code.Trim().ToUpperInvariant() + "|" + version.ToString(CultureInfo.InvariantCulture)));
            return Convert.ToBase64String(mac).TrimEnd('=').Replace('+', '-').Replace('/', '_')[..SignatureLength];
        }

        /// <summary>"MÃ.CHỮKÝ" → (mã, chữ ký). Chỉ chữ / số / - _ (mã trạm an toàn trong URL và /start Telegram).</summary>
        public static bool TryParse(string? token, out string code, out string signature)
        {
            code = signature = string.Empty;
            string t = (token ?? string.Empty).Trim();
            int dot = t.LastIndexOf('.');
            if (dot <= 0 || dot == t.Length - 1 || t.Length > 120)
            {
                return false;
            }
            code = t[..dot];
            signature = t[(dot + 1)..];
            static bool Safe(string s) => s.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
            return code.Length <= 50 && signature.Length == SignatureLength && Safe(code) && Safe(signature);
        }

        public static bool FixedEquals(string a, string b)
            => a.Length == b.Length && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a), Encoding.ASCII.GetBytes(b));

        public static byte[] Key(HrRulesOptions hr, IConfiguration? config)
        {
            string? k = hr.AttendanceQrKey;
            if (string.IsNullOrWhiteSpace(k))
            {
                string? jwt = config?["Jwt:SigningKey"];
                if (string.IsNullOrWhiteSpace(jwt))
                {
                    throw new InvalidOperationException("Thiếu khóa ký mã QR chấm công (BusinessRules:Hr:AttendanceQrKey hoặc Jwt:SigningKey)");
                }
                return SHA256.HashData(Encoding.UTF8.GetBytes("DELICARE-ATTENDANCE-QR|" + jwt));
            }
            return Encoding.UTF8.GetBytes(k);
        }

        public static string Link(string baseUrl, string code, string signature) => baseUrl.TrimEnd('/') + "/cc/" + code + "." + signature;

        /// <summary>Tiền tố tham số /start bot Vận hành (D-158 e).</summary>
        public const string BotPrefix = "CC_";

        /// <summary>Tham số /start Telegram chỉ nhận [A-Za-z0-9_-] (không có dấu chấm) → "CC_" + chữ ký (16 ký tự cố định) + mã trạm; ≤ 64 ký tự.</summary>
        public static string BotPayload(string code, string signature) => BotPrefix + signature + code.Trim();
    }

    public static class AttendanceQrMessages
    {
        public const string SignatureRequired = "Chấm công bằng QR cần quét tờ QR tại trạm (mã có chữ ký) – mã trạm gõ tay không được chấp nhận";
        public const string MissingLocationNote = "Thiếu vị trí";
        public const string MissingLocationWarning = "Chưa lấy được vị trí – đã ghi, chờ quản lý xác nhận";
    }

    public sealed record AttendanceQrVersion(int Version, DateTime? At);

    public interface IAttendanceQrService
    {
        /// <summary>Lần in hiện tại của trạm (1 khi chưa "In lại mã mới").</summary>
        Task<Dictionary<Guid, AttendanceQrVersion>> VersionsAsync(IReadOnlyCollection<Guid> stationIds);
        /// <summary>Mã đầy đủ "MÃ.CHỮKÝ" của trạm theo lần in hiện tại.</summary>
        Task<string> TokenAsync(KitchenWorkstation station);
        /// <summary>Kiểm mã quét được → trạm (Hoạt động) hoặc lỗi.</summary>
        Task<(KitchenWorkstation? Station, string? Error)> VerifyAsync(string? token);
        Task<IResult<AttendanceQrStationModel>> Rotate(Guid id);
        Task<IResult<List<AttendanceQrStationModel>>> GetList();
        Task<IResult<FileContentModel>> Print(AttendanceQrPrintRequest request);
        /// <summary>Link đầy đủ trong tờ QR hiện tại (quyền như In tờ) – "Sao chép link" để gửi nhà in / thử trên điện thoại.</summary>
        Task<IResult<string>> GetLink(Guid id, string? baseUrl);
        /// <summary>Trang /cc công khai (chưa đăng nhập): mã đúng → tên trạm + link bot Vận hành (start=CC_…); sai / cũ → lỗi.</summary>
        Task<IResult<AttendanceQrPublicModel>> Public(string? code);
    }

    /// <summary>ATT-QR-1: dịch vụ mã QR chấm công theo trạm (Autofac tự đăng ký – tên kết thúc "Service").</summary>
    public class AttendanceQrService(IUnitOfWork unitOfWork, IOptions<BusinessRulesOptions> rules, IClock clock, ICurrentActor currentActor, IConfiguration config) : IAttendanceQrService
    {
        private readonly HrRulesOptions _hr = rules.Value.Hr;
        private byte[] KeyBytes => AttendanceQr.Key(_hr, config);
        private static string Corr(Guid id) => "attqr:" + id.ToString("N");

        public async Task<Dictionary<Guid, AttendanceQrVersion>> VersionsAsync(IReadOnlyCollection<Guid> stationIds)
        {
            var keys = stationIds.Select(Corr).ToList();
            var rows = await unitOfWork.DbContext.IntegrationLog.AsNoTracking()
                .Where(l => !l.IsDeleted && l.OperationCode == AttendanceQr.RotateOperation && l.DirectionCode == AttendanceQr.Direction && keys.Contains(l.CorrelationId!))
                .Select(l => new { l.CorrelationId, l.RequestAt }).ToListAsync();
            return stationIds.ToDictionary(id => id, id =>
            {
                var mine = rows.Where(r => r.CorrelationId == Corr(id)).ToList();
                return new AttendanceQrVersion(1 + mine.Count, mine.Count > 0 ? mine.Max(r => r.RequestAt) : null);
            });
        }

        public async Task<string> TokenAsync(KitchenWorkstation station)
        {
            int v = (await VersionsAsync([station.Id]))[station.Id].Version;
            return station.Code!.Trim() + "." + AttendanceQr.Sign(KeyBytes, station.Code!, v);
        }

        public async Task<(KitchenWorkstation? Station, string? Error)> VerifyAsync(string? token)
        {
            if (!AttendanceQr.TryParse(token, out string code, out string sig))
            {
                return (null, AttendanceQr.InvalidMessage);
            }
            var station = await unitOfWork.DbContext.KitchenWorkstation.AsNoTracking()
                .FirstOrDefaultAsync(w => !w.IsDeleted && w.Status == "Active" && w.Code != null && w.Code.ToUpper() == code.ToUpper());
            if (station == null)
            {
                return (null, AttendanceQr.InvalidMessage);
            }
            int v = (await VersionsAsync([station.Id]))[station.Id].Version;
            return AttendanceQr.FixedEquals(AttendanceQr.Sign(KeyBytes, station.Code!, v), sig) ? (station, null) : (null, AttendanceQr.InvalidMessage);
        }

        public async Task<IResult<AttendanceQrPublicModel>> Public(string? code)
        {
            var (station, error) = await VerifyAsync(code);
            if (station == null)
            {
                return Result<AttendanceQrPublicModel>.Fail(error ?? AttendanceQr.InvalidMessage);
            }
            AttendanceQr.TryParse(code, out _, out string sig);
            string? bot = await QrCodeRenderer.VanHanhBotAsync(unitOfWork.DbContext);
            return Result<AttendanceQrPublicModel>.Success(new AttendanceQrPublicModel
            {
                StationCode = station.Code, StationName = station.Name, AreaName = station.AreaName,
                BotLink = bot == null ? null : QrCodeRenderer.StartLink(bot, AttendanceQr.BotPayload(station.Code!, sig)),
            }, ConstantHelper.Message.GetAllSuccessfully);
        }

        private static string? MissingGps(KitchenWorkstation w)
            => w.Latitude == null || w.Longitude == null ? "Trạm chưa có tọa độ – nhập vĩ độ / kinh độ + bán kính trước khi in mã QR chấm công" : null;

        private async Task<List<AttendanceQrStationModel>> ModelsAsync(List<KitchenWorkstation> list)
        {
            var versions = await VersionsAsync(list.Select(w => w.Id).ToList());
            return list.Select(w => new AttendanceQrStationModel
            {
                Id = w.Id, Code = w.Code, Name = w.Name, AreaName = w.AreaName, HasGps = MissingGps(w) == null,
                RadiusMeters = w.RadiusMeters is > 0 ? w.RadiusMeters : _hr.DefaultRadiusMeters,
                Version = versions[w.Id].Version, RotatedAt = versions[w.Id].At,
            }).ToList();
        }

        public async Task<IResult<List<AttendanceQrStationModel>>> GetList()
        {
            var list = await unitOfWork.DbContext.KitchenWorkstation.AsNoTracking().Where(w => !w.IsDeleted).OrderBy(w => w.Code).ToListAsync();
            return Result<List<AttendanceQrStationModel>>.Success(await ModelsAsync(list), ConstantHelper.Message.GetAllSuccessfully);
        }

        public async Task<IResult<AttendanceQrStationModel>> Rotate(Guid id)
        {
            var db = unitOfWork.DbContext;
            var w = await db.KitchenWorkstation.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (w == null)
            {
                return Result<AttendanceQrStationModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
            }
            var actor = currentActor.RequireActor();
            DateTime now = clock.Now;
            int next = (await VersionsAsync([w.Id]))[w.Id].Version + 1;
            var logId = Guid.NewGuid();
            db.IntegrationLog.Add(new IntegrationLog
            {
                Id = logId, DirectionCode = AttendanceQr.Direction, OperationCode = AttendanceQr.RotateOperation, CorrelationId = Corr(w.Id),
                IdempotencyKey = $"ATTQR:{w.Id:N}:{next}", RequestAt = now, ResponseAt = now, HttpStatus = 200, LogStatus = "Succeeded", ErrorCode = "ROTATE",
                ErrorMessage = JsonSerializer.Serialize(new { station = w.Code, version = next }), CreatedDate = now, CreatedBy = actor.UserId, IsDeleted = false,
            });
            db.AuditChange.Add(new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = w.Id, EntityName = nameof(KitchenWorkstation), Action = "AttendanceQrRotate",
                Changes = $"- In lại mã QR chấm công trạm {w.Code}: lần in {next - 1} → {next} (tờ cũ hết hiệu lực)", CreatedDate = now, CreatedBy = actor.UserId, IsDeleted = false,
            });
            await db.SaveChangesAsync();
            Log.Information("[ATT-QR] In lại mã trạm {Code} lần {Version} bởi {Actor}", w.Code, next, actor.UserId);
            return Result<AttendanceQrStationModel>.Success((await ModelsAsync([w]))[0], $"Đã tạo mã mới cho trạm {w.Code} (lần in {next}) – tờ cũ hết hiệu lực, in và dán tờ mới");
        }

        public async Task<IResult<string>> GetLink(Guid id, string? baseUrl)
        {
            var u = BaseUri(baseUrl);
            if (u == null)
            {
                return Result<string>.Fail("Thiếu địa chỉ web để tạo link QR (BusinessRules:Hr:AttendanceQrBaseUrl)");
            }
            var w = await unitOfWork.DbContext.KitchenWorkstation.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (w == null)
            {
                return Result<string>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
            }
            if (MissingGps(w) != null || w.Status != "Active" || string.IsNullOrWhiteSpace(w.Code))
            {
                return Result<string>.Fail(w.Status != "Active" ? $"Trạm {w.Code} đang ngừng – không có mã chấm công" : $"Trạm {w.Code}: {MissingGps(w) ?? "thiếu mã trạm"}");
            }
            string token = await TokenAsync(w);
            int dot = token.LastIndexOf('.');
            return Result<string>.Success(AttendanceQr.Link(u.GetLeftPart(UriPartial.Authority), token[..dot], token[(dot + 1)..]), ConstantHelper.Message.GetAllSuccessfully);
        }

        private Uri? BaseUri(string? requestBase)
        {
            string? b = string.IsNullOrWhiteSpace(_hr.AttendanceQrBaseUrl) ? requestBase : _hr.AttendanceQrBaseUrl;
            return !string.IsNullOrWhiteSpace(b) && Uri.TryCreate(b.Trim(), UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http") ? u : null;
        }

        public async Task<IResult<FileContentModel>> Print(AttendanceQrPrintRequest request)
        {
            var ids = (request.Ids ?? []).Distinct().ToList();
            if (ids.Count == 0 || ids.Count > 50)
            {
                return Result<FileContentModel>.Fail("Chọn 1–50 trạm để in mã QR chấm công");
            }
            var u = BaseUri(request.BaseUrl);
            if (u == null)
            {
                return Result<FileContentModel>.Fail("Thiếu địa chỉ web để tạo link QR (BusinessRules:Hr:AttendanceQrBaseUrl)");
            }
            var list = await unitOfWork.DbContext.KitchenWorkstation.AsNoTracking().Where(w => ids.Contains(w.Id) && !w.IsDeleted).OrderBy(w => w.Code).ToListAsync();
            if (list.Count != ids.Count)
            {
                return Result<FileContentModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
            }
            if (list.FirstOrDefault(w => MissingGps(w) != null || w.Status != "Active" || string.IsNullOrWhiteSpace(w.Code)) is { } bad)
            {
                return Result<FileContentModel>.Fail(bad.Status != "Active" ? $"Trạm {bad.Code} đang ngừng – không in mã chấm công" : $"Trạm {bad.Code}: {MissingGps(bad) ?? "thiếu mã trạm"}");
            }
            var models = await ModelsAsync(list);
            DateTime now = clock.Now;
            var sheets = new List<AttendanceQrSheet>();
            foreach (var w in list)
            {
                var m = models.First(x => x.Id == w.Id);
                string sig = AttendanceQr.Sign(KeyBytes, w.Code!, m.Version);
                sheets.Add(new AttendanceQrSheet(w.Code!, w.Name ?? w.Code!, w.AreaName, AttendanceQr.Link(u.GetLeftPart(UriPartial.Authority), w.Code!.Trim(), sig), m.Version, now));
            }
            byte[] pdf = AttendanceQrRenderer.ToPdf(sheets);
            string file = list.Count == 1 ? $"QR_cham_cong_{list[0].Code}.pdf" : $"QR_cham_cong_{list.Count}_tram.pdf";
            return Result<FileContentModel>.Success(new FileContentModel { Content = pdf, ContentType = "application/pdf", FileName = file }, "Đã tạo tờ QR chấm công");
        }
    }
}
