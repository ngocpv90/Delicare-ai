using System.Text.Json;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement.Messaging
{
    /// <summary>
    /// BOT-1.1 (D-62): outbox. Service nghiệp vụ gọi <see cref="EnqueueAsync"/> TRONG transaction đang mở của mình → tin chỉ tồn tại khi nghiệp vụ commit
    /// (rollback → không có OutboundMessage). Lưu mã mẫu + dữ liệu (không câu chữ): <c>PayloadJson = { template, data, buttons, scope, level, notBefore? }</c>.
    /// Mỗi người nhận đã liên kết 1 dòng (bot theo phạm vi mẫu – <see cref="NotificationCatalog.BotFor"/>), chống trùng theo <c>IdempotencyKey:IdentityId</c>.
    /// Người chưa liên kết bot → bỏ qua (ghi log), không làm hỏng nghiệp vụ.
    /// BOT-2.3: giờ yên lặng theo ca (<see cref="QuietHours"/>) – mỗi người nhận có notBefore riêng; 🔴 không tới người ngoài ca (trừ leo thang).
    /// BOT-OFF-2 (D-208 e): thêm kênh WEB – MỌI người nhận (không cần liên kết bot) có 1 dòng Queued trên kênh WEB, RecipientExternalId = UserId
    /// (nhân viên chưa có tài khoản → null, EmployeeId trong PayloadJson), khóa chống trùng <c>IdempotencyKey:W&lt;người&gt;</c> → "nhắc ≤ 1 lần / 2 giờ",
    /// "báo 1 lần" đúng với cả người chưa liên kết bot. Tin có mật khẩu (<see cref="NotificationRequest.Secret"/>) / tin thử kênh KHÔNG ghi WEB.
    /// Dòng Telegram vẫn ghi khi kênh Telegram còn Active (BOT-OFF-3 tắt kênh → tự ngừng; BOT-OFF-5 gỡ nhánh này).
    /// </summary>
    public class NotificationService(IUnitOfWork unitOfWork, IClock clock, IOptionsMonitor<MessagingOptions> options, AppDelicare.Services.Implement.Agent.IAgentIncidentService agentIncidents) : INotificationService
    {
        public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        /// <summary>AI-4: sự cố gấp → nhật ký sự kiện agent + webhook Hermes (1 lần / sự việc, lỗi không ảnh hưởng nghiệp vụ).</summary>
        public Task RecordIncidentAsync(NotificationRequest request, CancellationToken ct = default) => agentIncidents.RecordAsync(request, ct);

        public async Task<List<Guid>> EnqueueAsync(NotificationRequest request, CancellationToken ct = default)
        {
            await agentIncidents.RecordAsync(request, ct);
            var template = NotificationCatalog.Find(request.Template)
                ?? throw new ArgumentException(string.Format(ConstantHelper.Message.BotTemplateUnknown, request.Template));
            var db = unitOfWork.DbContext;
            string botCode = string.IsNullOrWhiteSpace(request.BotCode) ? NotificationCatalog.BotFor(template.Scope) : request.BotCode.Trim().ToUpperInvariant();
            var userIds = request.UserIds.Distinct().ToList();
            var employeeIds = request.EmployeeIds.Distinct().ToList();
            var recipients = await RecipientResolver.ResolveAsync(db, botCode, userIds, employeeIds, ct);
            Guid? webChannel = request.Secret || template.Code == NotificationCatalog.SystemTest ? null : await RecipientResolver.WebChannelAsync(db, ct);
            var webRecipients = webChannel == null ? [] : await RecipientResolver.WebRecipientsAsync(db, userIds, employeeIds, ct);
            // BOT-1.7d: nhóm chat theo ConfigJson.groups của bot (mẫu không cá nhân / không duyệt) – mode replace: người trên cùng bot không nhận tin riêng.
            var bots = await RecipientResolver.ActiveBotsAsync(db, ct);
            var channels = recipients.Select(r => r.ChannelId).ToHashSet();
            if (bots.TryGetValue(botCode, out Guid target))
            {
                channels.Add(target);
            }
            var groups = await ChatGroups.ForTemplateAsync(db, channels, template, ct);
            var replaced = groups.Where(g => g.Value.Any(x => !x.Copy)).Select(g => g.Key).ToHashSet();
            recipients = [.. recipients.Where(r => !replaced.Contains(r.ChannelId))];
            if (recipients.Count == 0 && groups.Count == 0 && webRecipients.Count == 0)
            {
                Log.Information("[Notification] {Template}: không có người nhận (users {Users}, employees {Employees})",
                    template.Code, request.UserIds.Count, request.EmployeeIds.Count);
                return [];
            }
            DateTime now = clock.Now;
            var quiet = await QuietHours.PlanAsync(db, recipients, template.Level, now, options.CurrentValue.QuietHours, request.Escalation, ct);
            var webQuiet = await QuietHours.PlanAsync(db, [.. webRecipients.Select(w => new QuietPerson(w.Key, w.UserId, w.EmployeeId))], template.Level, now,
                options.CurrentValue.QuietHours, request.Escalation, ct);
            DateTime? At(DateTime? q) => q is { } v && (request.NotBefore == null || v > request.NotBefore) ? v : request.NotBefore;
            var payloads = new Dictionary<DateTime, string>();
            string PayloadFor(ResolvedRecipient? r)
            {
                DateTime? at = At(r == null ? null : quiet.For(r.IdentityId));
                DateTime key = at ?? DateTime.MinValue;
                if (!payloads.TryGetValue(key, out var json))
                {
                    json = JsonSerializer.Serialize(new
                    {
                        template = template.Code,
                        data = request.Data,
                        buttons = request.Buttons,
                        scope = template.Scope,
                        level = template.Level,
                        // GAP-INT-03: chưa có cột ScheduledAt → hẹn giờ trong PayloadJson (ClaimOutbound lọc bằng JSON_VALUE).
                        notBefore = at?.ToString("yyyy-MM-ddTHH:mm:ss"),
                    }, Json);
                    payloads[key] = json;
                }
                return json;
            }
            // Kênh WEB: payload riêng từng người (kèm userId / employeeId để hộp Thông báo / FCM biết người nhận).
            string WebPayloadFor(WebRecipient w)
                => JsonSerializer.Serialize(new
                {
                    template = template.Code,
                    data = request.Data,
                    buttons = request.Buttons,
                    scope = template.Scope,
                    level = template.Level,
                    notBefore = At(webQuiet.For(w.Key))?.ToString("yyyy-MM-ddTHH:mm:ss"),
                    userId = w.UserId,
                    employeeId = w.EmployeeId,
                }, Json);
            var groupMessages = groups.SelectMany(g => g.Value.Select(x => (Channel: g.Key, Group: x))).ToList();
            var keys = recipients.Select(r => KeyFor(request.IdempotencyKey, r.IdentityId))
                .Concat(groupMessages.Select(g => GroupKeyFor(request.IdempotencyKey, g.Group)))
                .Concat(webRecipients.Select(w => WebKeyFor(request.IdempotencyKey, w))).Where(k => k != null).Cast<string>().ToList();
            var existing = keys.Count == 0 ? [] : await db.OutboundMessage.AsNoTracking()
                .Where(m => !m.IsDeleted && m.IdempotencyKey != null && keys.Contains(m.IdempotencyKey))
                .Select(m => m.IdempotencyKey!).ToListAsync(ct);
            var ids = new List<Guid>();
            foreach (var r in recipients.Where(r => !quiet.Skip.Contains(r.IdentityId)))
            {
                string? key = KeyFor(request.IdempotencyKey, r.IdentityId);
                if (key != null && existing.Contains(key))
                {
                    continue;
                }
                var message = new OutboundMessage
                {
                    Id = Guid.NewGuid(),
                    IntegrationChannelId = r.ChannelId,
                    ExternalConversationId = r.ExternalUserId,
                    RecipientExternalId = r.ExternalUserId,
                    MessageType = template.Code,
                    PayloadJson = PayloadFor(r),
                    QueuedAt = now,
                    MessageStatus = MessagingCode.Outbound.Queued,
                    RetryCount = 0,
                    IdempotencyKey = key,
                    CorrelationId = MessagingRules.Truncate(request.CorrelationId, 100),
                };
                unitOfWork.OutboundMessageRepository.Add(message);
                ids.Add(message.Id);
            }
            foreach (var (channel, group) in groupMessages)
            {
                string? key = GroupKeyFor(request.IdempotencyKey, group);
                if (key != null && existing.Contains(key))
                {
                    continue;
                }
                // Nhóm: không xét giờ yên lặng theo ca (tin chung của bộ phận); chỉ hẹn giờ người gọi truyền.
                var message = new OutboundMessage
                {
                    Id = Guid.NewGuid(), IntegrationChannelId = channel, ExternalConversationId = group.ChatId, RecipientExternalId = group.ChatId,
                    MessageType = template.Code, PayloadJson = PayloadFor(null), QueuedAt = now, MessageStatus = MessagingCode.Outbound.Queued, RetryCount = 0,
                    IdempotencyKey = key, CorrelationId = MessagingRules.Truncate(request.CorrelationId, 100),
                };
                unitOfWork.OutboundMessageRepository.Add(message);
                ids.Add(message.Id);
            }
            foreach (var w in webRecipients.Where(w => !webQuiet.Skip.Contains(w.Key)))
            {
                string? key = WebKeyFor(request.IdempotencyKey, w);
                if (key != null && existing.Contains(key))
                {
                    continue;
                }
                var message = new OutboundMessage
                {
                    Id = Guid.NewGuid(), IntegrationChannelId = webChannel!.Value, RecipientExternalId = w.UserId?.ToString(),
                    MessageType = template.Code, PayloadJson = WebPayloadFor(w), QueuedAt = now, MessageStatus = MessagingCode.Outbound.Queued, RetryCount = 0,
                    IdempotencyKey = key, CorrelationId = MessagingRules.Truncate(request.CorrelationId, 100),
                };
                unitOfWork.OutboundMessageRepository.Add(message);
                ids.Add(message.Id);
            }
            if (ids.Count > 0)
            {
                // Cùng transaction của người gọi (UnitOfWork dùng chung kết nối DbContext).
                await unitOfWork.OutboundMessageRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
            }
            return ids;
        }

        private static string? GroupKeyFor(string? key, ChatGroup group)
            => string.IsNullOrWhiteSpace(key) ? null : MessagingRules.Truncate(key.Trim(), 160) + ":G:" + MessagingRules.Truncate(group.Code, 32);

        /// <summary>BOT-OFF-2: khóa chống trùng kênh WEB = khóa sự kiện + ":W" + người (UserId, chưa có tài khoản → EmployeeId) – ≤ 194 ký tự (cột 200).</summary>
        public static string? WebKeyFor(string? key, WebRecipient recipient)
            => string.IsNullOrWhiteSpace(key) ? null : MessagingRules.Truncate(key.Trim(), 160) + ":W" + recipient.Key.ToString("N");

        private static string? KeyFor(string? key, Guid identityId)
            => string.IsNullOrWhiteSpace(key) ? null : MessagingRules.Truncate(key.Trim(), 160) + ":" + identityId.ToString("N");
    }
}
