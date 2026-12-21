using AppDelicare.Messaging.Callback;
using AppDelicare.Messaging.Channels;
using AppDelicare.Messaging.Channels.Telegram;
using AppDelicare.Messaging.Conversations;
using AppDelicare.Messaging.Core;
using AppDelicare.Messaging.Core.Contracts;
using AppDelicare.Messaging.Presentation;
using Microsoft.Extensions.Configuration;

namespace AppDelicare.Messaging.Audiences.Internal.Chung
{
    /// <summary>
    /// BOT-2.2 (BOT_TELEGRAM §5.2): nút trên tin sự việc – <c>inc:claim</c> 🙋 Nhận xử lý (người bấm trước được ghi; người sau được báo tên người đã nhận),
    /// <c>inc:note</c> 💬 Ghi chú (gõ tay → nối vào thẻ của mọi người), <c>inc:done</c> ✅ Đã xử lý. api tìm sự việc qua CHÍNH tin được bấm (bot + chat + mã tin),
    /// trả các tin cần sửa → sửa đồng loạt (không gửi tin mới cho người khác). Người chỉ có EmployeeId cũng bấm được (api ghi dưới tài khoản hệ thống, tên = nhân viên).
    /// </summary>
    public sealed class IncidentActions(IBotChannelApi api, IDelicareApiClient web, UserTokenCache tokens, IChannelSender sender, ReplyContextStore replies)
        : WebActions(web, tokens, sender, replies)
    {
        public const string Kind = "inc";
        public const string ReplyNote = "inc-note";

        public async Task HandleAsync(BotActionContext ctx, CallbackData data, CancellationToken ct)
        {
            if (ctx.Event.MessageId is not { } mid)
            {
                return;
            }
            if (data.Action == "note")
            {
                await AskAsync(ctx, "💬 Ghi chú cho sự việc (mọi người liên quan sẽ thấy):", ReplyNote, mid.ToString(), ct);
                return;
            }
            if (data.Action is "claim" or "done")
            {
                await ActAsync(ctx, mid.ToString(), data.Action, null, ct);
                return;
            }
            await SayAsync(ctx, "Nút đã hết hạn.", ct);
        }

        public async Task ReplyAsync(BotActionContext ctx, PendingReply pending, CancellationToken ct)
        {
            string text = (ctx.Event.Text ?? string.Empty).Trim();
            if (text.Length < 2)
            {
                await AskAsync(ctx, "Ghi chú quá ngắn – gõ lại:", ReplyNote, pending.Key, ct);
                return;
            }
            // Khóa = "<mã tin>" (tin trong chat riêng) hoặc "<chat nhóm>|<mã tin>" (tin trong nhóm – BOT-1.7d).
            string[] key = pending.Key.Split('|', 2);
            await ActAsync(ctx, key.Length == 2 ? key[0] : ctx.Event.ChatId, key[^1], "note", text, ct);
        }

        /// <summary>
        /// BOT-1.7d: nút sự việc trên tin gửi vào NHÓM chat – 🙋 / ✅ ghi ngay (tin của nhóm + mọi người được sửa), kết quả hiện dạng thông báo nhỏ cho người bấm;
        /// 💬 Ghi chú hỏi trong chat riêng của người bấm (không nhắn vào nhóm).
        /// </summary>
        public async Task GroupAsync(BotActionContext ctx, CallbackData data, CancellationToken ct)
        {
            string group = ctx.Event.ChatId;
            if (ctx.Event.MessageId is not { } mid || ctx.Event.CallbackId is not { } callback)
            {
                return;
            }
            var self = ctx with { Event = ctx.Event with { ChatId = ctx.Event.FromId, ChatType = "private", MessageId = null, CallbackId = null } };
            if (data.Action == "note")
            {
                await Sender.AnswerCallbackAsync(ctx.Bot, callback, "Gõ ghi chú trong chat riêng với bot.", ct);
                await AskAsync(self, "💬 Ghi chú cho sự việc (mọi người liên quan sẽ thấy):", ReplyNote, group + "|" + mid, ct);
                return;
            }
            if (data.Action is not ("claim" or "done"))
            {
                await Sender.AnswerCallbackAsync(ctx.Bot, callback, "Nút đã hết hạn.", ct);
                return;
            }
            var r = await api.IncidentActionAsync(new IncidentActionRequest
            {
                BotCode = ctx.Bot, ExternalUserId = ctx.Event.FromId, ChatId = group, ProviderMessageId = mid.ToString(), Action = data.Action,
            }, ct);
            if (r.IsOk && r.Data != null)
            {
                await EditAllAsync(r.Data, ct);
            }
            await Sender.AnswerCallbackAsync(ctx.Bot, callback, r.IsOk ? r.Data?.Note : r.ResponseMessage ?? "Không thực hiện được.", ct);
        }

        private async Task EditAllAsync(IncidentResultModel result, CancellationToken ct)
        {
            foreach (var m in result.ListEdit.Where(m => m.BotCode != null && m.ChatId != null && m.ProviderMessageId != null))
            {
                var (html, kb) = TelegramFormatter.Render(MessageTemplates.Render(m.PayloadJson));
                await Sender.EditAsync(m.BotCode!, m.ChatId!, m.ProviderMessageId!, html, kb, ct);
            }
        }

        private Task ActAsync(BotActionContext ctx, string providerMessageId, string action, string? text, CancellationToken ct)
            => ActAsync(ctx, ctx.Event.ChatId, providerMessageId, action, text, ct);

        private async Task ActAsync(BotActionContext ctx, string chatId, string providerMessageId, string action, string? text, CancellationToken ct)
        {
            var r = await api.IncidentActionAsync(new IncidentActionRequest
            {
                BotCode = ctx.Bot, ExternalUserId = ctx.Event.FromId, ChatId = chatId, ProviderMessageId = providerMessageId, Action = action, Text = text,
            }, ct);
            if (!r.IsOk || r.Data == null)
            {
                await SayAsync(ctx, r.ResponseMessage ?? "Không thực hiện được.", ct);
                return;
            }
            await EditAllAsync(r.Data, ct);
            if (r.Data.Note != null)
            {
                await SayAsync(ctx, (r.Data.Changed ? "✅ " : "ℹ️ ") + r.Data.Note, ct);
            }
        }
    }

    // BOT-OFF-1 (D-208 c): WatchPump (RunWatch 300 giây) và EscalationPump (RunEscalation 60 giây) đã chuyển sang job OpsWatch / IncidentEscalation
    // của container job (AppDelicare.Services/Jobs/OpsJobs.cs) – container messaging không còn vòng nghiệp vụ nào.
}
