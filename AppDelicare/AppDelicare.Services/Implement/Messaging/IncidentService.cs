using System.Text.Json;
using System.Text.Json.Nodes;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Serilog;

namespace AppDelicare.Services.Implement.Messaging
{
    /// <summary>Một bậc leo thang (BOT_TELEGRAM §5.2): sau <see cref="AfterMinutes"/> phút kể từ lúc báo mà chưa ai nhận → gửi nhóm quyền <see cref="Groups"/>.</summary>
    public sealed class EscalationTier
    {
        public int AfterMinutes { get; set; }
        public List<string> Groups { get; set; } = [];
    }

    /// <summary>
    /// BOT-2.2 (BOT_TELEGRAM §5.2, ROADMAP BOT-2.2): sự việc liên phòng = các tin KHẨN cùng CorrelationId. [🙋 Nhận xử lý] (người bấm trước được ghi, người sau thấy tên),
    /// [💬 Ghi chú] (nối vào thẻ mọi người), [✅ Đã xử lý]. Trạng thái lưu trong <c>OutboundMessage.PayloadJson.incident</c> của mọi tin cùng sự việc (GAP-INT-04 – chưa có chỗ
    /// lưu riêng, không thêm bảng). Leo thang: chưa ai nhận sau N′ → INCIDENT_UNCLAIMED tới bậc kế (cấu hình <c>Messaging:Escalation:&lt;mã mẫu&gt;</c>, PROPOSED).
    /// BOT-OFF-5 (D-208): bỏ Act (bấm nút trên tin bot) – chưa có "Nhận xử lý" trên web (GAP-BOTOFF-4) nên leo thang tới đủ bậc. Job IncidentEscalation ghi dưới tài khoản hệ thống.
    /// </summary>
    public class IncidentService(IUnitOfWork unitOfWork, IClock clock, IConfiguration configuration, ICurrentActor currentActor, INotificationService notifications)
        : IIncidentService
    {
        /// <summary>Mặc định (PROPOSED – chưa có nhóm "bếp trưởng / trưởng QA" riêng): 10′ → COO, 30′ → CEO-PMO.</summary>
        public static readonly Dictionary<string, List<EscalationTier>> DefaultTiers = new(StringComparer.OrdinalIgnoreCase)
        {
            [NotificationCatalog.FoodSafetyCritical] = [new() { AfterMinutes = 10, Groups = ["COO"] }, new() { AfterMinutes = 30, Groups = ["CEO-PMO"] }],
            [NotificationCatalog.CoreTempLow] = [new() { AfterMinutes = 10, Groups = ["COO"] }, new() { AfterMinutes = 30, Groups = ["CEO-PMO"] }],
            [NotificationCatalog.IotOutOfRange] = [new() { AfterMinutes = 30, Groups = ["COO"] }],
            [NotificationCatalog.QcIncomingFail] = [new() { AfterMinutes = 10, Groups = ["COO"] }, new() { AfterMinutes = 30, Groups = ["CEO-PMO"] }],
            [NotificationCatalog.DeliveryTempLow] = [new() { AfterMinutes = 10, Groups = ["COO"] }, new() { AfterMinutes = 30, Groups = ["CEO-PMO"] }],
            [NotificationCatalog.ShortageReported] = [new() { AfterMinutes = 15, Groups = ["COO"] }, new() { AfterMinutes = 45, Groups = ["CEO"] }],
            // BOT-2.3: xe chưa rời / điểm trễ (BOT_TELEGRAM §5.2 – bậc 3 = COO; chưa có nhóm "trưởng điều phối").
            [NotificationCatalog.TripNotDeparted] = [new() { AfterMinutes = 10, Groups = ["COO"] }],
            [NotificationCatalog.StopLate] = [new() { AfterMinutes = 10, Groups = ["COO"] }],
        };

        private Dictionary<string, List<EscalationTier>> Tiers
        {
            get
            {
                var section = configuration.GetSection("Messaging:Escalation");
                var configured = section.Get<Dictionary<string, List<EscalationTier>>>();
                return configured is { Count: > 0 } ? new(configured, StringComparer.OrdinalIgnoreCase) : DefaultTiers;
            }
        }

        private bool TrySystemUser(out Guid systemUser)
            => Guid.TryParse(configuration[$"{SystemUsersOptions.Section}:{nameof(SystemUsersOptions.JobUserId)}"], out systemUser) && systemUser != Guid.Empty;

        /// <summary>Leo thang (job IncidentEscalation mỗi phút): sự việc trong 24 giờ, chưa ai nhận, đã qua mốc bậc → INCIDENT_UNCLAIMED tới nhóm của bậc (kênh WEB, chống trùng theo bậc).</summary>
        public async Task<IResult<int>> RunEscalation()
        {
            if (!TrySystemUser(out Guid systemUser))
            {
                return Result<int>.Success(0, ConstantHelper.Message.JobUserMissing);
            }
            var tiers = Tiers;
            var templates = tiers.Keys.ToList();
            DateTime now = clock.Now, since = now.AddHours(-24);
            var db = unitOfWork.DbContext;
            var rows = await db.OutboundMessage.AsNoTracking()
                .Where(m => !m.IsDeleted && m.CorrelationId != null && m.QueuedAt >= since
                            && (templates.Contains(m.MessageType!) || m.MessageType == NotificationCatalog.IncidentUnclaimed))
                .Select(m => new { m.CorrelationId, m.MessageType, m.QueuedAt, m.PayloadJson }).ToListAsync();
            int sent = 0;
            using var scope = currentActor.BeginScope(ActorInfo.ForSystem(systemUser));
            foreach (var g in rows.GroupBy(r => r.CorrelationId!))
            {
                var origin = g.Where(r => templates.Contains(r.MessageType!, StringComparer.OrdinalIgnoreCase)).OrderBy(r => r.QueuedAt).FirstOrDefault();
                if (origin == null || g.Any(r => IncidentOf(r.PayloadJson) is { } s && s["claimedBy"] != null))
                {
                    continue;
                }
                var list = tiers[origin.MessageType!];
                for (int i = 0; i < list.Count; i++)
                {
                    if (now < origin.QueuedAt.AddMinutes(list[i].AfterMinutes))
                    {
                        break;
                    }
                    var users = await (from uc in db.UserClaim.AsNoTracking()
                                       join ug in db.UserGroup.AsNoTracking() on uc.UserGroupId equals ug.Id
                                       join u in db.User.AsNoTracking() on uc.UserId equals u.Id
                                       where !uc.IsDeleted && !ug.IsDeleted && (list[i].Groups.Contains(ug.Code!) || (ug.Code == null && list[i].Groups.Contains(ug.Name!))) && !u.IsDeleted && u.IsActive
                                       select u.Id).Distinct().ToListAsync();
                    var original = JsonNode.Parse(origin.PayloadJson ?? "{}")?["data"];
                    sent += await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
                    {
                        Template = NotificationCatalog.IncidentUnclaimed, UserIds = users, BotCode = MessagingCode.BotDieuHanh,
                        Data = new
                        {
                            title = original?["title"]?.ToString(),
                            detail = $"Chưa ai nhận xử lý sau {list[i].AfterMinutes}′ (báo lúc {origin.QueuedAt:HH:mm}) – bậc {i + 2}",
                            lines = (original?["lines"] as JsonArray)?.Select(x => x?.ToString()).ToList(),
                        },
                        Buttons = BusinessNotifier.IncidentButtons,
                        IdempotencyKey = $"ESC:{g.Key}:{i + 2}", CorrelationId = g.Key, Escalation = true,
                    });
                }
            }
            return Result<int>.Success(sent, ConstantHelper.Message.GetAllSuccessfully);
        }

        private static JsonObject? IncidentOf(string? payload)
        {
            try
            {
                return JsonNode.Parse(string.IsNullOrWhiteSpace(payload) ? "{}" : payload)?["incident"] as JsonObject;
            }
            catch (JsonException)
            {
                return null;
            }
        }

    }
}
