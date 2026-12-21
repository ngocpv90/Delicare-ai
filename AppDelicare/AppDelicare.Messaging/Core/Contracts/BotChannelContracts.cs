namespace AppDelicare.Messaging.Core.Contracts
{
    // DTO tối thiểu của container messaging – KHÔNG tham chiếu AppDelicare.Model (D-62 §3). Tên trường phải trùng Request / Model phía api:
    // test AppDelicare.Tests/Messaging/MessagingZaloHostTests so tên thuộc tính với AppDelicare.Model.Model.*.
    // BOT-OFF-5 (D-208): chỉ còn phần hộp thư gửi đi dùng cho Zalo (BotChannel/ClaimOutbound, MarkOutbound).

    /// <summary>Kết quả kiểu cũ của api: <c>{ data, listData, totalRecords, responseCode, responseMessage }</c>.</summary>
    public sealed class ApiResult<T>
    {
        public T? Data { get; set; }
        public List<T>? ListData { get; set; }
        public int TotalRecords { get; set; }
        public int ResponseCode { get; set; }
        public string? ResponseMessage { get; set; }

        public bool IsOk => ResponseCode == 200;
    }

    public sealed class BotClaimRequest
    {
        public string? BotCode { get; set; }
        public int? Max { get; set; }
    }

    public sealed class BotOutboundItemModel
    {
        public Guid Id { get; set; }
        public string? BotCode { get; set; }
        public string? RecipientExternalId { get; set; }
        public string? ExternalConversationId { get; set; }
        public string? MessageType { get; set; }
        public string? PayloadJson { get; set; }
        public string? CorrelationId { get; set; }
        public string? ProviderMessageId { get; set; }
        public int RetryCount { get; set; }
    }

    public sealed class BotMarkOutboundRequest
    {
        public Guid? Id { get; set; }
        public string? Status { get; set; }
        public string? ProviderMessageId { get; set; }
        public string? Error { get; set; }
        public int? HttpStatus { get; set; }
    }
}
