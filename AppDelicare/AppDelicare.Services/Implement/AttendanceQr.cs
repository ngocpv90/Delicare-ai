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
        public const string NoAttendancePoint = "Chưa có Điểm chấm công nào có vị trí – tạm so với trạm gần nhất (đặt vị trí ở Công ty & đơn vị › Địa điểm chấm công)";
        public const string NotAttendancePoint = "chỉ in mã QR cho Điểm chấm công (Công ty & đơn vị › Địa điểm chấm công)";
        // ORG-LOC-1 (D-159 e): giới hạn khi đặt vị trí điểm chấm công.
        public const decimal MinRadius = 20m, MaxRadius = 1000m, MaxAccuracy = 50m;
        public const string RadiusOutOfRange = "Bán kính cho phép phải từ 20 đến 1.000 m";
        public const string LatLonPair = "Nhập đủ vĩ độ và kinh độ";
        public const string OutsideVietnam = "Tọa độ nằm ngoài lãnh thổ Việt Nam – kiểm tra lại (vĩ độ trước, kinh độ sau, vd 21.0285, 105.8542)";
        public const string WeakAccuracy = "Vị trí lấy từ thiết bị sai số ± {0} m (> 50 m) – máy tính lấy vị trí theo mạng, không chính xác. Mở màn này trên điện thoại đứng tại cổng rồi lấy lại, hoặc dán tọa độ từ Google Maps";
        public const string CodeLocked = "Mã điểm {0} đã in trên tờ QR – không đổi được (tạo điểm mới nếu cần mã khác)";
        public const string NameRequired = "Nhập tên điểm chấm công";

        /// <summary>Khung lãnh thổ VN gồm Hoàng Sa, Trường Sa (vĩ độ 8 – 23,5; kinh độ 102 – 117,5).</summary>
        public static bool InVietnam(decimal lat, decimal lon) => lat >= 8m && lat <= 23.5m && lon >= 102m && lon <= 117.5m;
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
        /// <summary>ORG-LOC-1 (D-159 d, e): thêm / sửa Điểm chấm công + đặt vị trí (ghi AuditChange: nguồn vị trí, sai số).</summary>
        Task<IResult<AttendanceQrStationModel>> SavePoint(AttendancePointSaveRequest request);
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
            => w.Latitude == null || w.Longitude == null ? "Điểm chưa có vị trí – mở Công ty & đơn vị › Địa điểm chấm công → Đặt vị trí trước khi in mã QR" : null;

        private async Task<List<AttendanceQrStationModel>> ModelsAsync(List<KitchenWorkstation> list)
        {
            var versions = await VersionsAsync(list.Select(w => w.Id).ToList());
            var unitIds = list.Where(w => w.OrganizationUnitId != null).Select(w => w.OrganizationUnitId!.Value).Distinct().ToList();
            var units = unitIds.Count == 0 ? new Dictionary<Guid, string?>() : await unitOfWork.DbContext.OrganizationUnit.AsNoTracking()
                .Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
            return list.Select(w => new AttendanceQrStationModel
            {
                OrganizationUnitId = w.OrganizationUnitId, OrganizationUnitName = w.OrganizationUnitId is { } uid && units.TryGetValue(uid, out var un) ? un : null,
                CompanyId = w.CompanyId, Latitude = w.Latitude, Longitude = w.Longitude, RadiusSet = w.RadiusMeters, Status = w.Status, Note = w.Note,
                Id = w.Id, Code = w.Code, Name = w.Name, AreaName = w.AreaName, HasGps = MissingGps(w) == null,
                RadiusMeters = w.RadiusMeters is > 0 ? w.RadiusMeters : _hr.DefaultRadiusMeters,
                Version = versions[w.Id].Version, RotatedAt = versions[w.Id].At,
            }).ToList();
        }

        public async Task<IResult<List<AttendanceQrStationModel>>> GetList()
        {
            // ORG-LOC-1 (D-159 d, f): chỉ Điểm chấm công (ATTENDANCE) – Bàn nấu không in mã chấm công.
            var list = await unitOfWork.DbContext.KitchenWorkstation.AsNoTracking().Where(w => !w.IsDeleted && w.WorkstationKind == WorkstationKinds.Attendance).OrderBy(w => w.Code).ToListAsync();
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
            if (w.WorkstationKind != WorkstationKinds.Attendance)
            {
                return Result<string>.Fail($"Trạm {w.Code}: {AttendanceQrMessages.NotAttendancePoint}");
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
            if (list.FirstOrDefault(w => w.WorkstationKind != WorkstationKinds.Attendance) is { } cook)
            {
                return Result<FileContentModel>.Fail($"Trạm {cook.Code}: {AttendanceQrMessages.NotAttendancePoint}");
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

        /// <summary>
        /// ORG-LOC-1 (D-159 d, e): thêm / sửa Điểm chấm công (KitchenWorkstation loại ATTENDANCE) + đặt vị trí.
        /// Thêm: tên bắt buộc, mã trống → tự sinh CC-001…; sửa: không đổi mã (mã in trên tờ QR), tọa độ trống = giữ vị trí cũ.
        /// Vị trí: đủ cặp vĩ độ / kinh độ, trong lãnh thổ VN; nguồn DEVICE phải có sai số ≤ 50 m; bán kính 20 – 1.000 m. Ghi AuditChange (nguồn, sai số).
        /// </summary>
        public async Task<IResult<AttendanceQrStationModel>> SavePoint(AttendancePointSaveRequest request)
        {
            static IResult<AttendanceQrStationModel> Fail(string m) => Result<AttendanceQrStationModel>.Fail(m);
            request ??= new();
            var db = unitOfWork.DbContext;
            string? name = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name.Trim();
            KitchenWorkstation? w = null;
            if (request.Id is { } id)
            {
                w = await db.KitchenWorkstation.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
                if (w == null || w.WorkstationKind != WorkstationKinds.Attendance)
                {
                    return Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
            }
            else if (name == null)
            {
                return Fail(AttendanceQrMessages.NameRequired);
            }
            if (name != null && name.Length > 255)
            {
                return Fail("Tên điểm tối đa 255 ký tự");
            }
            string? code = null;
            if (!string.IsNullOrWhiteSpace(request.Code))
            {
                var (c, err) = CodeRules.NormalizeUserCode(request.Code);
                if (err != null)
                {
                    return Fail(err);
                }
                code = c;
            }
            if (w != null && code != null && !string.Equals(code, w.Code, StringComparison.Ordinal))
            {
                return Fail(string.Format(AttendanceQrMessages.CodeLocked, w.Code));
            }
            if (w == null)
            {
                code ??= await NextPointCodeAsync();
                if (await db.KitchenWorkstation.AnyAsync(x => !x.IsDeleted && x.Code == code))
                {
                    return Fail(string.Format(ConstantHelper.Message.CodeExist, code));
                }
            }
            // Vị trí
            if ((request.Latitude == null) != (request.Longitude == null))
            {
                return Fail(AttendanceQrMessages.LatLonPair);
            }
            decimal? lat = request.Latitude is { } la ? Math.Round(la, 7) : null;
            decimal? lon = request.Longitude is { } lo ? Math.Round(lo, 7) : null;
            if (lat != null && !AttendanceQrMessages.InVietnam(lat.Value, lon!.Value))
            {
                return Fail(AttendanceQrMessages.OutsideVietnam);
            }
            bool device = string.Equals(request.LocationSource?.Trim(), "DEVICE", StringComparison.OrdinalIgnoreCase);
            decimal? acc = request.AccuracyMeters is { } a0 && a0 >= 0 ? Math.Round(a0, 0) : null;
            if (lat != null && device && (acc == null || acc > AttendanceQrMessages.MaxAccuracy))
            {
                return Fail(string.Format(AttendanceQrMessages.WeakAccuracy, acc?.ToString("0", CultureInfo.InvariantCulture) ?? "?"));
            }
            if (request.RadiusMeters is { } rr && (rr < AttendanceQrMessages.MinRadius || rr > AttendanceQrMessages.MaxRadius))
            {
                return Fail(AttendanceQrMessages.RadiusOutOfRange);
            }
            string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim();
            if (status != null && status != "Active" && status != "Inactive")
            {
                return Fail("Trạng thái không hợp lệ (Active / Inactive)");
            }
            Guid? companyId = w?.CompanyId;
            Guid? unitId = w?.OrganizationUnitId;
            string? unitName = null;
            if (request.OrganizationUnitId is { } uid)
            {
                var unit = await db.OrganizationUnit.AsNoTracking().FirstOrDefaultAsync(x => x.Id == uid && !x.IsDeleted);
                if (unit == null)
                {
                    return Fail("Không tìm thấy đơn vị");
                }
                unitId = unit.Id;
                unitName = unit.Name;
                companyId = unit.CompanyId;
            }
            companyId ??= await db.Company.AsNoTracking().Where(c => !c.IsDeleted).OrderBy(c => c.CreatedDate).Select(c => (Guid?)c.Id).FirstOrDefaultAsync();

            var actor = currentActor.RequireActor();
            DateTime now = clock.Now;
            var changes = new List<string>();
            static string F(decimal? v) => v?.ToString("0.#######", CultureInfo.InvariantCulture) ?? "–";
            if (w == null)
            {
                w = new KitchenWorkstation
                {
                    Id = Guid.NewGuid(), Code = code, Name = name, WorkstationKind = WorkstationKinds.Attendance, Status = status ?? "Active",
                    CompanyId = companyId, OrganizationUnitId = unitId, Note = request.Note?.Trim(), RadiusMeters = request.RadiusMeters,
                    CreatedDate = now, CreatedBy = actor.UserId, IsDeleted = false,
                };
                db.KitchenWorkstation.Add(w);
                changes.Add($"- Thêm điểm chấm công {code} – {name}" + (unitName != null ? $" (đơn vị {unitName})" : string.Empty));
            }
            else
            {
                if (name != null && name != w.Name) { changes.Add($"- Tên: {w.Name} → {name}"); w.Name = name; }
                if (unitId != w.OrganizationUnitId) { changes.Add($"- Đơn vị: → {unitName ?? "–"}"); w.OrganizationUnitId = unitId; w.CompanyId = companyId; }
                if (status != null && status != w.Status) { changes.Add($"- Trạng thái: {w.Status} → {status}"); w.Status = status; }
                if (request.Note != null && request.Note.Trim() != (w.Note ?? string.Empty)) { changes.Add("- Ghi chú"); w.Note = request.Note.Trim(); }
                if (request.RadiusMeters != null && request.RadiusMeters != w.RadiusMeters) { changes.Add($"- Bán kính: {F(w.RadiusMeters)} → {F(request.RadiusMeters)} m"); w.RadiusMeters = request.RadiusMeters; }
                w.ModifiedDate = now;
                w.ModifiedBy = actor.UserId;
            }
            if (lat != null && (lat != w.Latitude || lon != w.Longitude))
            {
                changes.Add($"- Vị trí: {F(w.Latitude)}, {F(w.Longitude)} → {F(lat)}, {F(lon)} · nguồn: " + (device ? $"thiết bị ± {F(acc)} m" : "dán tọa độ / link Google Maps"));
                w.Latitude = lat;
                w.Longitude = lon;
            }
            if (changes.Count == 0)
            {
                return Result<AttendanceQrStationModel>.Success((await ModelsAsync([w]))[0], "Không có thay đổi");
            }
            db.AuditChange.Add(new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = w.Id, EntityName = nameof(KitchenWorkstation), Action = "AttendancePointSave",
                Changes = string.Join("\n", changes), CreatedDate = now, CreatedBy = actor.UserId, IsDeleted = false,
            });
            await db.SaveChangesAsync();
            Log.Information("[ORG-LOC] Lưu điểm chấm công {Code} bởi {Actor}: {Changes}", w.Code, actor.UserId, string.Join(" | ", changes));
            return Result<AttendanceQrStationModel>.Success((await ModelsAsync([w]))[0], w.Latitude == null ? $"Đã lưu điểm {w.Code} – đặt vị trí để in mã QR" : $"Đã lưu điểm chấm công {w.Code}");
        }

        /// <summary>Mã điểm tự sinh CC-001, CC-002… (lớn nhất hiện có + 1, kể cả bản ghi đã xóa mềm để không dùng lại mã cũ).</summary>
        private async Task<string> NextPointCodeAsync()
        {
            var codes = await unitOfWork.DbContext.KitchenWorkstation.AsNoTracking().Where(x => x.Code!.StartsWith("CC-")).Select(x => x.Code!).ToListAsync();
            int max = codes.Select(c => int.TryParse(c[3..], NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0).DefaultIfEmpty(0).Max();
            return "CC-" + (max + 1).ToString("000", CultureInfo.InvariantCulture);
        }
    }
}
