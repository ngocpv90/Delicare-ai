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
        /// <summary>NOTIFY-WEB-1 (D-208 f): hộp Thông báo của chính người đăng nhập (tin kênh WEB, 30 ngày gần nhất).</summary>
        Task<IResult<WebInboxModel>> GetMyWebMessages(int take = 50);
        /// <summary>NOTIFY-WEB-1: đánh dấu Đã đọc 1 tin (id) hoặc mọi tin chưa đọc của mình (id trống). Trả số tin vừa đổi.</summary>
        Task<IResult<int>> MarkMyWebRead(Guid? id);
    }
}
