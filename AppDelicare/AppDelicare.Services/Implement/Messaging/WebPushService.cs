#nullable enable
using System.Text.Json;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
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
    /// PUSH-1 (D-208 f – NOTIFY_WEB_CHANNEL.md §5, §6): đẩy thông báo kênh WEB ra điện thoại qua Firebase.
    /// <list type="bullet">
    /// <item>Mã máy lưu ở <c>UserExternalIdentity</c> kênh <c>FCM_WEB</c>, mỗi máy 1 dòng (<c>ExternalUserId</c> = mã máy); mã hỏng → <c>Revoked</c>. Không bảng / cột mới.</item>
    /// <item>Vòng đẩy (container job): tin <c>Queued</c> kênh WEB của người CÓ máy đang nhận, trong <c>Firebase:PushWindowMinutes</c>, đã qua giờ yên lặng (<c>notBefore</c>).
    /// Mẫu thuộc nhóm đẩy → gửi FCM → <c>Sent</c> (+ <c>SentAt</c>, <c>ProviderMessageId</c>). Mẫu chỉ vào hộp → <c>Sent</c> không đẩy (cách chọn ở §5).
    /// Lỗi → <c>RetryCount</c> + <c>LastError</c>, quá <c>PushMaxRetry</c> → <c>Failed</c>. Người chưa bật máy nào: tin giữ <c>Queued</c>, vẫn hiện trong hộp.</item>
    /// <item>Tin đã đọc trong hộp (<c>Read</c>) trước khi tới lượt thì không đẩy nữa.</item>
    /// </list>
    /// </summary>
    public class WebPushService(IUnitOfWork unitOfWork, IClock clock, ICurrentActor currentActor, IOptionsMonitor<FirebaseOptions> options,
        IFcmTransportService transport) : IWebPushService
    {
        public const string ChannelFcmWeb = "FCM_WEB";
        public const string ProviderFcm = "FCM";
        private const string TestTemplate = "MANUAL_TEXT";
        private const int MaxTokenLength = 255; // UserExternalIdentity.ExternalUserId nvarchar(255) – dài hơn thì từ chối (GAP nếu gặp thật)

        /// <summary>Mẫu được đẩy ra điện thoại (cột "Xử lý" = Push ở NOTIFY_WEB_CHANNEL §4). Mẫu khác chỉ vào hộp.</summary>
        private static readonly HashSet<string> PushTemplates = new(StringComparer.OrdinalIgnoreCase)
        {
            "WORK_TASK_ASSIGNED", "WORK_TASK_NUDGE",
            "CORE_TEMP_LOW", "DELIVERY_TEMP_LOW", "FOODSAFETY_CRITICAL", "IOT_OUT_OF_RANGE", "QC_INCOMING_FAIL", "SHORTAGE_REPORTED", "STOP_LATE", "TRIP_NOT_DEPARTED",
            "SHIFT_CHANGED",
            "BATCH_LATE", "FOOD_COST_OVER", "INCIDENT_UNCLAIMED", "MENU_MISSING", "QC_HOLD_DECIDE", "QC_REVIEW_FAIL", "SYSTEM_JOB_FAILED",
        };

        private FirebaseOptions Options => options.CurrentValue;

        private Task<Guid?> FcmChannelAsync(CancellationToken ct = default) => unitOfWork.DbContext.IntegrationChannel.AsNoTracking()
            .Where(c => !c.IsDeleted && c.ChannelCode == ChannelFcmWeb && c.ChannelStatus == MessagingCode.StatusActive)
            .Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct);

        public async Task<IResult<WebPushConfigModel>> GetConfig()
        {
            var o = Options;
            bool enabled = o.WebReady && await FcmChannelAsync() != null;
            return Result<WebPushConfigModel>.Success(enabled
                ? new WebPushConfigModel
                {
                    Enabled = true, ApiKey = o.ApiKey, AuthDomain = o.AuthDomain, ProjectId = o.ProjectId, StorageBucket = o.StorageBucket,
                    MessagingSenderId = o.MessagingSenderId, AppId = o.AppId, VapidKey = o.VapidKey,
                }
                : new WebPushConfigModel(), string.Empty);
        }

        public async Task<IResult<bool>> Register(string? token, string? deviceName)
        {
            token = token?.Trim();
            if (string.IsNullOrEmpty(token) || token.Length > MaxTokenLength)
            {
                return Result<bool>.Fail(ConstantHelper.Message.PushTokenInvalid);
            }
            Guid? channelId = await FcmChannelAsync();
            if (channelId == null || !Options.WebReady)
            {
                return Result<bool>.Fail(ConstantHelper.Message.PushNotConfigured);
            }
            var db = unitOfWork.DbContext;
            Guid me = currentActor.RequireActor().UserId;
            DateTime now = clock.Now;
            string? device = string.IsNullOrWhiteSpace(deviceName) ? null : MessagingRules.Truncate(deviceName.Trim(), 200);
            // Một máy = một dòng: máy đổi người đăng nhập thì dòng chuyển sang người mới (người cũ không còn nhận trên máy này).
            var row = await db.UserExternalIdentity.FirstOrDefaultAsync(i => !i.IsDeleted && i.IntegrationChannelId == channelId && i.ExternalUserId == token);
            if (row == null)
            {
                unitOfWork.UserExternalIdentityRepository.Add(new UserExternalIdentity
                {
                    Id = Guid.NewGuid(), UserId = me, IntegrationChannelId = channelId.Value, ExternalUserId = token, DisplayName = device,
                    LinkedAt = now, LastSeenAt = now, IdentityStatus = MessagingCode.Identity.Active,
                });
            }
            else
            {
                if (row.UserId != me)
                {
                    row.UserId = me;
                    row.EmployeeId = null;
                    row.LinkedAt = now;
                }
                row.DisplayName = device ?? row.DisplayName;
                row.LastSeenAt = now;
                row.IdentityStatus = MessagingCode.Identity.Active;
                unitOfWork.UserExternalIdentityRepository.Update(row);
            }
            // Giữ tối đa N máy / tài khoản: thu hồi máy lâu không dùng nhất.
            var others = await db.UserExternalIdentity.Where(i => !i.IsDeleted && i.IntegrationChannelId == channelId && i.UserId == me
                && i.IdentityStatus == MessagingCode.Identity.Active && i.ExternalUserId != token).OrderByDescending(i => i.LastSeenAt).ToListAsync();
            foreach (var old in others.Skip(Math.Max(0, Options.MaxDevicesPerUser - 1)))
            {
                old.IdentityStatus = MessagingCode.Identity.Revoked;
                unitOfWork.UserExternalIdentityRepository.Update(old);
            }
            await unitOfWork.UserExternalIdentityRepository.CommitAsync(row == null ? ConstantHelper.TypeSave.Insert : ConstantHelper.TypeSave.Update);
            return Result<bool>.Success(true, ConstantHelper.Message.PushEnabled);
        }

        public async Task<IResult<bool>> Unregister(string? token)
        {
            token = token?.Trim();
            Guid me = currentActor.RequireActor().UserId;
            var rows = string.IsNullOrEmpty(token) ? [] : await unitOfWork.DbContext.UserExternalIdentity
                .Where(i => !i.IsDeleted && i.UserId == me && i.ExternalUserId == token && i.IdentityStatus == MessagingCode.Identity.Active
                    && unitOfWork.DbContext.IntegrationChannel.Any(c => c.Id == i.IntegrationChannelId && c.ChannelCode == ChannelFcmWeb)).ToListAsync();
            if (rows.Count == 0)
            {
                return Result<bool>.Success(false, string.Empty);
            }
            foreach (var r in rows)
            {
                r.IdentityStatus = MessagingCode.Identity.Revoked;
                unitOfWork.UserExternalIdentityRepository.Update(r);
            }
            await unitOfWork.UserExternalIdentityRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            return Result<bool>.Success(true, ConstantHelper.Message.SaveSuccess);
        }

        public async Task<IResult<int>> SendTest()
        {
            var db = unitOfWork.DbContext;
            Guid? fcm = await FcmChannelAsync();
            Guid? web = await RecipientResolver.WebChannelAsync(db);
            if (fcm == null || web == null || !Options.WebReady)
            {
                return Result<int>.Fail(ConstantHelper.Message.PushNotConfigured);
            }
            Guid me = currentActor.RequireActor().UserId;
            int devices = await db.UserExternalIdentity.CountAsync(i => !i.IsDeleted && i.IntegrationChannelId == fcm && i.UserId == me
                && i.IdentityStatus == MessagingCode.Identity.Active);
            if (devices == 0)
            {
                return Result<int>.Fail(ConstantHelper.Message.PushTestNoDevice);
            }
            DateTime now = clock.Now;
            string key = "PUSH_TEST:" + now.Ticks;
            unitOfWork.OutboundMessageRepository.Add(new OutboundMessage
            {
                Id = Guid.NewGuid(), IntegrationChannelId = web.Value, RecipientExternalId = me.ToString(), MessageType = TestTemplate,
                // pushTest = true: vòng đẩy gửi tin này dù mẫu MANUAL_TEXT bình thường chỉ vào hộp; không có notBefore (bỏ qua giờ yên lặng).
                PayloadJson = JsonSerializer.Serialize(new { template = TestTemplate, data = new { text = ConstantHelper.Message.PushTestText }, level = "NORMAL", scope = "PERSONAL", pushTest = true, userId = me }),
                QueuedAt = now, MessageStatus = MessagingCode.Outbound.Queued, RetryCount = 0,
                IdempotencyKey = key + ":W" + me.ToString("N"), CorrelationId = key,
            });
            await unitOfWork.OutboundMessageRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
            return Result<int>.Success(devices, string.Format(ConstantHelper.Message.PushTestQueued, devices));
        }

        public async Task<WebPushDispatchModel> DispatchAsync(CancellationToken ct = default)
        {
            var result = new WebPushDispatchModel();
            var o = Options;
            if (!o.SendReady)
            {
                return result;
            }
            var db = unitOfWork.DbContext;
            Guid? fcm = await FcmChannelAsync(ct);
            Guid? web = await RecipientResolver.WebChannelAsync(db, ct);
            if (fcm == null || web == null)
            {
                return result;
            }
            var devices = await db.UserExternalIdentity.Where(i => !i.IsDeleted && i.IntegrationChannelId == fcm && i.UserId != null
                && i.IdentityStatus == MessagingCode.Identity.Active && i.ExternalUserId != null).ToListAsync(ct);
            if (devices.Count == 0)
            {
                return result;
            }
            var byUser = devices.GroupBy(d => d.UserId!.Value.ToString()).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
            var recipients = byUser.Keys.ToList();
            DateTime now = clock.Now, from = now.AddMinutes(-Math.Max(1, o.PushWindowMinutes));
            var rows = await db.OutboundMessage.Where(m => !m.IsDeleted && m.IntegrationChannelId == web && m.MessageStatus == MessagingCode.Outbound.Queued
                    && m.QueuedAt >= from && m.RecipientExternalId != null && recipients.Contains(m.RecipientExternalId))
                .OrderBy(m => m.QueuedAt).Take(Math.Clamp(o.PushBatch, 1, 500)).ToListAsync(ct);
            bool changed = false;
            foreach (var m in rows)
            {
                ct.ThrowIfCancellationRequested();
                var (notBefore, level, test) = ReadPayload(m.PayloadJson);
                if (notBefore > now)
                {
                    result.Waiting++; // giờ yên lặng – vòng sau xét lại
                    continue;
                }
                if (!test && !PushTemplates.Contains(m.MessageType ?? string.Empty))
                {
                    m.MessageStatus = MessagingCode.Outbound.Sent; // chỉ vào hộp, không đẩy
                    m.SentAt = now;
                    unitOfWork.OutboundMessageRepository.Update(m);
                    result.BoxOnly++;
                    changed = true;
                    continue;
                }
                var msg = MessageTemplates.Render(m.PayloadJson);
                var lines = msg.Lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
                string title = !string.IsNullOrWhiteSpace(msg.Title) ? msg.Title! : lines.Count > 0 ? lines[0] : "DELI-CARE";
                string body = string.Join("\n", (string.IsNullOrWhiteSpace(msg.Title) ? lines.Skip(1) : lines).Take(3));
                bool urgent = string.Equals(msg.Level ?? level, "URGENT", StringComparison.OrdinalIgnoreCase);
                string? messageId = null, error = null;
                foreach (var device in byUser[m.RecipientExternalId!].Where(d => d.IdentityStatus == MessagingCode.Identity.Active))
                {
                    var sent = await transport.SendAsync(device.ExternalUserId!, MessagingRules.Truncate(title, 120)!, MessagingRules.Truncate(body, 400) ?? string.Empty,
                        "/index.html#/quan-tri/home?thongbao=1", m.CorrelationId ?? m.Id.ToString("N"), urgent, ct);
                    if (sent.Ok)
                    {
                        messageId ??= sent.MessageId ?? "ok";
                    }
                    else if (sent.InvalidToken)
                    {
                        device.IdentityStatus = MessagingCode.Identity.Revoked;
                        unitOfWork.UserExternalIdentityRepository.Update(device);
                        result.RevokedDevices++;
                        changed = true;
                    }
                    else
                    {
                        error = sent.Error;
                    }
                }
                if (messageId != null)
                {
                    m.MessageStatus = MessagingCode.Outbound.Sent;
                    m.SentAt = now;
                    m.ProviderMessageId = MessagingRules.Truncate(messageId, 200);
                    m.LastError = null;
                    result.Sent++;
                }
                else if (error != null)
                {
                    m.RetryCount++;
                    m.LastError = MessagingRules.Truncate(error, 2000);
                    if (m.RetryCount >= Math.Max(1, o.PushMaxRetry))
                    {
                        m.MessageStatus = MessagingCode.Outbound.Failed;
                    }
                    result.Failed++;
                }
                else
                {
                    continue; // mọi máy của người này vừa bị thu hồi – tin giữ Queued, chỉ còn trong hộp
                }
                unitOfWork.OutboundMessageRepository.Update(m);
                changed = true;
            }
            if (changed)
            {
                await unitOfWork.OutboundMessageRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            }
            if (result.Failed > 0)
            {
                Log.Warning("[WebPush] {Failed} tin đẩy lỗi trong vòng này", result.Failed);
            }
            return result;
        }

        private static (DateTime? NotBefore, string? Level, bool Test) ReadPayload(string? payloadJson)
        {
            if (string.IsNullOrWhiteSpace(payloadJson))
            {
                return (null, null, false);
            }
            try
            {
                using var doc = JsonDocument.Parse(payloadJson);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    return (null, null, false);
                }
                DateTime? nb = root.TryGetProperty("notBefore", out var n) && n.ValueKind == JsonValueKind.String && DateTime.TryParse(n.GetString(), out var d) ? d : null;
                string? level = root.TryGetProperty("level", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() : null;
                bool test = root.TryGetProperty("pushTest", out var t) && t.ValueKind == JsonValueKind.True;
                return (nb, level, test);
            }
            catch (JsonException)
            {
                return (null, null, false);
            }
        }
    }
}
