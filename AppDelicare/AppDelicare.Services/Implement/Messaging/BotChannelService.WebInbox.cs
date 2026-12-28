#nullable enable
using System.Text.Json;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement.Messaging
{
    /// <summary>
    /// NOTIFY-WEB-1 (D-208 e, f – NOTIFY_WEB_CHANNEL.md §5, §6): hộp Thông báo của chính người đăng nhập – đọc các dòng
    /// <c>OutboundMessage</c> kênh WEB có <c>RecipientExternalId</c> = UserId của mình, và đánh dấu Đã đọc.
    /// Không tạo dòng, không xóa dòng (bảng là lịch sử gửi); chỉ chuyển trạng thái → Read (PROPOSED – BA/PO CONFIRM).
    /// </summary>
    public partial class BotChannelService
    {
        /// <summary>Số ngày gần nhất hộp Thông báo hiển thị.</summary>
        private const int WebInboxDays = 30;
        private const int WebInboxMax = 100;

        public async Task<IResult<WebInboxModel>> GetMyWebMessages(int take = 50)
        {
            var db = unitOfWork.DbContext;
            var model = new WebInboxModel();
            Guid? channelId = await RecipientResolver.WebChannelAsync(db);
            if (channelId == null)
            {
                return Result<WebInboxModel>.Success(model, string.Empty);
            }
            string me = currentActor.RequireActor().UserId.ToString();
            DateTime from = clock.Now.AddDays(-WebInboxDays);
            var mine = db.OutboundMessage.AsNoTracking().Where(m => !m.IsDeleted && m.IntegrationChannelId == channelId
                && m.RecipientExternalId == me && m.QueuedAt >= from && m.MessageStatus != MessagingCode.Outbound.Cancelled);
            model.Unread = await mine.CountAsync(m => m.MessageStatus != MessagingCode.Outbound.Read);
            var rows = await mine.OrderByDescending(m => m.QueuedAt).Take(Math.Clamp(take, 1, WebInboxMax))
                .Select(m => new { m.Id, m.MessageType, m.PayloadJson, m.QueuedAt, m.MessageStatus, m.CorrelationId, m.IdempotencyKey }).ToListAsync();
            foreach (var r in rows)
            {
                var msg = MessageTemplates.Render(r.PayloadJson);
                var lines = msg.Lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
                string? title = msg.Title;
                if (string.IsNullOrWhiteSpace(title) && lines.Count > 0)
                {
                    title = lines[0];
                    lines.RemoveAt(0);
                }
                model.ListItem.Add(new WebInboxItemModel
                {
                    Id = r.Id,
                    MessageType = r.MessageType,
                    Title = title,
                    Lines = lines,
                    Level = msg.Level ?? PayloadText(r.PayloadJson, "level"),
                    Scope = PayloadText(r.PayloadJson, "scope"),
                    CorrelationId = r.CorrelationId,
                    EventKey = EventKeyOf(r.IdempotencyKey),
                    QueuedAt = r.QueuedAt,
                    IsRead = r.MessageStatus == MessagingCode.Outbound.Read,
                    // Nút của bot (callback) web không dùng – chỉ lấy link mở được (NOTIFY_WEB_CHANNEL §3).
                    Url = msg.Buttons.Select(b => b.Url).FirstOrDefault(u => !string.IsNullOrWhiteSpace(u)),
                    Link = DataLinkOf(r.PayloadJson),
                });
            }
            return Result<WebInboxModel>.Success(model, string.Empty);
        }

        public async Task<IResult<int>> MarkMyWebRead(Guid? id)
        {
            var db = unitOfWork.DbContext;
            Guid? channelId = await RecipientResolver.WebChannelAsync(db);
            if (channelId == null)
            {
                return Result<int>.Success(0, string.Empty);
            }
            string me = currentActor.RequireActor().UserId.ToString();
            var query = db.OutboundMessage.Where(m => !m.IsDeleted && m.IntegrationChannelId == channelId && m.RecipientExternalId == me
                && m.MessageStatus != MessagingCode.Outbound.Read && m.MessageStatus != MessagingCode.Outbound.Cancelled);
            if (id != null)
            {
                query = query.Where(m => m.Id == id);
            }
            else
            {
                DateTime from = clock.Now.AddDays(-WebInboxDays);
                query = query.Where(m => m.QueuedAt >= from);
            }
            var rows = await query.ToListAsync();
            if (id != null && rows.Count == 0 && !await db.OutboundMessage.AsNoTracking().AnyAsync(m => m.Id == id && !m.IsDeleted
                    && m.IntegrationChannelId == channelId && m.RecipientExternalId == me))
            {
                return Result<int>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
            }
            if (rows.Count == 0)
            {
                return Result<int>.Success(0, string.Empty);
            }
            foreach (var m in rows)
            {
                m.MessageStatus = MessagingCode.Outbound.Read;
                unitOfWork.OutboundMessageRepository.Update(m);
            }
            await unitOfWork.OutboundMessageRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            return Result<int>.Success(rows.Count, ConstantHelper.Message.SaveSuccess);
        }

        /// <summary>Khóa sự kiện = IdempotencyKey bỏ hậu tố người nhận ":W&lt;người&gt;" (NOTIFY_WEB_CHANNEL §2).</summary>
        private static string? EventKeyOf(string? key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return key;
            }
            int i = key.LastIndexOf(":W", StringComparison.Ordinal);
            return i > 0 ? key[..i] : key;
        }

        /// <summary>U21 (KHT-ALL): <c>data.link</c> nội bộ (bắt đầu bằng <c>#/</c>) – không nhận link ngoài.</summary>
        public static string? DataLinkOf(string? payloadJson)
        {
            if (string.IsNullOrWhiteSpace(payloadJson))
            {
                return null;
            }
            try
            {
                using var doc = JsonDocument.Parse(payloadJson);
                return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.Object
                    && d.TryGetProperty("link", out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { } s && s.StartsWith("#/", StringComparison.Ordinal) && s.Length <= 300
                    ? s : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static string? PayloadText(string? payloadJson, string key)
        {
            if (string.IsNullOrWhiteSpace(payloadJson))
            {
                return null;
            }
            try
            {
                using var doc = JsonDocument.Parse(payloadJson);
                return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty(key, out var v)
                    && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
