using AppDelicare.Messaging.Core.Contracts;

namespace AppDelicare.Messaging.Core
{
    /// <summary>
    /// BOT-1.3: bọc API nội bộ <c>api/BotChannel/*</c> (khóa client). Ném <see cref="ApiUnavailableException"/> khi api không trả lời.
    /// BOT-OFF-5 (D-208): chỉ còn hộp thư gửi đi – <see cref="AppDelicare.Messaging.Channels.Zalo.ZaloOutboundPump"/> nhận tin chờ của kênh Zalo và ghi kết quả gửi.
    /// </summary>
    public interface IBotChannelApi
    {
        Task<List<BotOutboundItemModel>> ClaimOutboundAsync(string? botCode, int max, CancellationToken ct = default);
        Task MarkOutboundAsync(BotMarkOutboundRequest request, CancellationToken ct = default);
    }

    public sealed class BotChannelApi(IDelicareApiClient api) : IBotChannelApi
    {
        public async Task<List<BotOutboundItemModel>> ClaimOutboundAsync(string? botCode, int max, CancellationToken ct = default)
            => (await api.PostInternalAsync<BotOutboundItemModel>("ClaimOutbound", new BotClaimRequest { BotCode = botCode, Max = max }, ct)).ListData ?? [];

        public Task MarkOutboundAsync(BotMarkOutboundRequest request, CancellationToken ct = default)
            => api.PostInternalAsync<bool>("MarkOutbound", request, ct);
    }
}
