using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>BOT-1.1 (D-62): kho tin kênh tin nhắn – API nội bộ cho container messaging + thao tác quản trị web (Catalog 216–219).
    /// BOT-OFF-5 (D-208): bỏ phần bot Telegram (nhận update, tin đến, gửi tay, tin cùng sự việc).</summary>
    public interface IBotChannelService
    {
        Task<IResults<BotOutboundItemModel>> ClaimOutbound(BotClaimRequest request);
        Task<IResult<bool>> MarkOutbound(BotMarkOutboundRequest request);
        Task<IResult<bool>> RetryOutbound(Guid id);
        Task<IResult<ConversationResultModel>> GetConversation(ConversationSearchRequest request);
    }
}
