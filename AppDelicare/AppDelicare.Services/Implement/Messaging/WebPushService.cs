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
    /// <item>Vòng đẩy (container job): tin <c>Queued</c> kênh WEB của người CÓ máy đang nhận, đã qua giờ yên lặng (<c>notBefore</c>), thời điểm hiệu lực
    /// trong <c>Firebase:PushWindowMinutes</c>. PUSH-6 (anh yêu cầu "đừng để miss tin"): MỌI mẫu đều đẩy (trừ <c>Firebase:PushSkipTemplates</c>) → FCM → <c>Sent</c>.
    /// Lỗi tạm thời → <c>RetryCount</c> + <c>LastError</c>, thử lại giãn dần, quá <c>PushMaxRetry</c> → <c>Failed</c>; lỗi cấu hình Firebase → dừng vòng, tin giữ nguyên.
    /// Một tin hỏng không chặn các tin sau. Người chưa bật máy nào: tin giữ <c>Queued</c>, vẫn hiện trong hộp.</item>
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

        /// <summary>PUSH-6: giãn cách thử lại (phút) theo số lần đã lỗi; mốc thử lại giữ trong bộ nhớ (job khởi động lại → thử ngay).</summary>
        private static readonly int[] RetryMinutes = [1, 5, 15, 30, 60];
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, DateTime> NextTry = new();
        private static DateTime _configErrorLoggedUtc;
        private const int ScanRows = 2000;          // số tin Queued xét mỗi vòng (tin đang chờ giờ yên lặng không chiếm lô gửi)
        private const int ScanExtraDays = 7;        // tin hẹn giờ xa: quét lùi thêm N ngày theo lúc xếp hàng
        /// <summary>Máy vừa bật thông báo không nhận dồn tin cũ: chỉ nhận tin có hiệu lực từ 2 giờ trước lúc máy đăng ký (đủ phủ lúc trình duyệt đổi mã máy).</summary>
        private static readonly TimeSpan LinkGrace = TimeSpan.FromHours(2);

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
                // pushTest = true: vòng đẩy gửi tin này kể cả khi mẫu bị cấu hình "chỉ vào hộp"; không có notBefore (bỏ qua giờ yên lặng).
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
            DateTime now = clock.Now, window = now.AddMinutes(-Math.Max(1, o.PushWindowMinutes)), scanFrom = window.AddDays(-ScanExtraDays);
            // Quét rộng theo lúc xếp hàng; lọc "đến hạn" theo thời điểm hiệu lực ở dưới – tin đang chờ giờ yên lặng không chiếm chỗ của tin đến hạn.
            var rows = await db.OutboundMessage.Where(m => !m.IsDeleted && m.IntegrationChannelId == web && m.MessageStatus == MessagingCode.Outbound.Queued
                    && m.QueuedAt >= scanFrom && m.RecipientExternalId != null && recipients.Contains(m.RecipientExternalId))
                .OrderBy(m => m.QueuedAt).Take(ScanRows).ToListAsync(ct);
            var skip = new HashSet<string>(o.PushSkipTemplates ?? [], StringComparer.OrdinalIgnoreCase);
            int batch = Math.Clamp(o.PushBatch, 1, 500), maxRetry = Math.Max(1, o.PushMaxRetry), handled = 0;
            bool changed = false;
            try
            {
                foreach (var m in rows)
                {
                    if (ct.IsCancellationRequested || handled >= batch || result.ConfigError != null)
                    {
                        break;
                    }
                    var (notBefore, level, test) = ReadPayload(m.PayloadJson);
                    if (notBefore > now || (NextTry.TryGetValue(m.Id, out DateTime retryAt) && retryAt > now))
                    {
                        result.Waiting++; // giờ yên lặng / đang chờ thử lại – vòng sau xét lại
                        continue;
                    }
                    DateTime effective = notBefore > m.QueuedAt ? notBefore.Value : m.QueuedAt;
                    if (effective < window)
                    {
                        continue; // quá cũ – chỉ còn trong hộp
                    }
                    var targets = byUser[m.RecipientExternalId!].Where(d => d.IdentityStatus == MessagingCode.Identity.Active && d.LinkedAt <= effective + LinkGrace).ToList();
                    if (targets.Count == 0)
                    {
                        continue; // máy bật thông báo sau tin này – không đẩy dồn tin cũ
                    }
                    handled++;
                    if (!test && skip.Contains(m.MessageType ?? string.Empty))
                    {
                        m.MessageStatus = MessagingCode.Outbound.Sent; // cấu hình: chỉ vào hộp, không đẩy
                        m.SentAt = now;
                        unitOfWork.OutboundMessageRepository.Update(m);
                        result.BoxOnly++;
                        changed = true;
                        continue;
                    }
                    string? messageId = null, error = null;
                    try
                    {
                        var msg = MessageTemplates.Render(m.PayloadJson);
                        var lines = msg.Lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
                        string title = !string.IsNullOrWhiteSpace(msg.Title) ? msg.Title! : lines.Count > 0 ? lines[0] : "DELI-CARE";
                        string body = string.Join("\n", (string.IsNullOrWhiteSpace(msg.Title) ? lines.Skip(1) : lines).Take(3));
                        bool urgent = string.Equals(msg.Level ?? level, "URGENT", StringComparison.OrdinalIgnoreCase);
                        foreach (var device in targets)
                        {
                            // tag = mã của chính tin này: hai tin khác nhau không đè nhau trên máy; gửi lại cùng tin (thử lại) thì thay bản cũ, không hiện đôi.
                            var sent = await transport.SendAsync(device.ExternalUserId!, MessagingRules.Truncate(title, 120)!, MessagingRules.Truncate(body, 400) ?? string.Empty,
                                "/index.html#/quan-tri/home?thongbao=1", m.Id.ToString("N"), urgent, ct);
                            if (sent.Ok)
                            {
                                messageId ??= sent.MessageId ?? "ok";
                            }
                            else if (sent.ConfigError)
                            {
                                result.ConfigError = sent.Error ?? "Lỗi cấu hình Firebase";
                                break;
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
                                error = sent.Error ?? "Lỗi gửi";
                            }
                        }
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        // Một tin hỏng (dữ liệu mẫu sai…) không được chặn các tin sau nó.
                        error = "Không dựng được tin: " + ex.GetType().Name;
                        Log.Warning(ex, "[WebPush] tin {Id} ({Type}) lỗi khi dựng / gửi", m.Id, m.MessageType);
                    }
                    if (result.ConfigError != null && messageId == null)
                    {
                        break; // khóa / quyền Firebase có vấn đề – giữ nguyên tin, không tính lần thử
                    }
                    if (error != null)
                    {
                        // Còn máy chưa nhận được: thử lại giãn dần (máy đã nhận sẽ thay bản cũ nhờ cùng tag, không báo đôi).
                        m.RetryCount++;
                        m.LastError = MessagingRules.Truncate(error, 2000);
                        if (m.RetryCount >= maxRetry)
                        {
                            m.MessageStatus = messageId != null ? MessagingCode.Outbound.Sent : MessagingCode.Outbound.Failed;
                            NextTry.TryRemove(m.Id, out _);
                        }
                        else
                        {
                            NextTry[m.Id] = now.AddMinutes(RetryMinutes[Math.Min(m.RetryCount, RetryMinutes.Length) - 1]);
                        }
                        if (messageId != null)
                        {
                            m.SentAt = now;
                            m.ProviderMessageId = MessagingRules.Truncate(messageId, 200);
                        }
                        result.Failed++;
                    }
                    else if (messageId != null)
                    {
                        m.MessageStatus = MessagingCode.Outbound.Sent;
                        m.SentAt = now;
                        m.ProviderMessageId = MessagingRules.Truncate(messageId, 200);
                        m.LastError = null;
                        NextTry.TryRemove(m.Id, out _);
                        result.Sent++;
                    }
                    else
                    {
                        continue; // mọi máy của người này vừa bị thu hồi – tin giữ Queued, chỉ còn trong hộp
                    }
                    unitOfWork.OutboundMessageRepository.Update(m);
                    changed = true;
                }
            }
            finally
            {
                // Luôn ghi lại phần đã gửi (kể cả khi vòng bị dừng giữa chừng) để không gửi lặp.
                if (changed)
                {
                    await unitOfWork.OutboundMessageRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                }
            }
            if (result.Failed > 0)
            {
                Log.Warning("[WebPush] {Failed} tin đẩy lỗi trong vòng này – sẽ thử lại", result.Failed);
            }
            if (result.ConfigError != null && DateTime.UtcNow - _configErrorLoggedUtc > TimeSpan.FromMinutes(10))
            {
                _configErrorLoggedUtc = DateTime.UtcNow;
                Log.Error("[WebPush] KHÔNG ĐẨY ĐƯỢC do cấu hình Firebase: {Error}. Tin vẫn giữ, sẽ đẩy khi sửa xong (kiểm FIREBASE_SERVICE_ACCOUNT_B64, mã dự án, quyền Cloud Messaging).", result.ConfigError);
            }
            if (NextTry.Count > 5000)
            {
                NextTry.Clear();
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
