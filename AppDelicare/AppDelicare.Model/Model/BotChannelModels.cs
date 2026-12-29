namespace AppDelicare.Model.Model
{
    public class BotClaimRequest
    {
        /// <summary>Lọc theo bot; trống = mọi bot Telegram.</summary>
        public string? BotCode { get; set; }
        public int? Max { get; set; }
    }

    public class BotOutboundItemModel
    {
        public Guid Id { get; set; }
        public string? BotCode { get; set; }
        public string? RecipientExternalId { get; set; }
        public string? ExternalConversationId { get; set; }
        public string? MessageType { get; set; }
        /// <summary>{ template, data, buttons, scope, level, notBefore?, replyContext?, pin? } – câu chữ do messaging dựng (Presentation).</summary>
        public string? PayloadJson { get; set; }
        public string? CorrelationId { get; set; }
        public string? ProviderMessageId { get; set; }
        public int RetryCount { get; set; }
    }

    public class BotMarkOutboundRequest
    {
        public Guid? Id { get; set; }
        /// <summary>Sent / Failed / Blocked.</summary>
        public string? Status { get; set; }
        public string? ProviderMessageId { get; set; }
        public string? Error { get; set; }
        public int? HttpStatus { get; set; }
    }

    /// <summary>BOT-1.1 (Catalog 219): hội thoại của 1 người trên 1 bot (tin vào + tin ra, mới nhất trước).</summary>
    public class ConversationSearchRequest
    {
        public Guid? IdentityId { get; set; }
        public Guid? UserId { get; set; }
        public Guid? EmployeeId { get; set; }
        public string? BotCode { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    public class ConversationItemModel
    {
        public Guid Id { get; set; }
        /// <summary>IN / OUT.</summary>
        public string Direction { get; set; } = string.Empty;
        public DateTime At { get; set; }
        public string? BotCode { get; set; }
        public string? ExternalUserId { get; set; }
        public string? MessageType { get; set; }
        public string? Status { get; set; }
        public string? PayloadJson { get; set; }
        public string? CorrelationId { get; set; }
        public string? Error { get; set; }
    }

    public class ConversationResultModel
    {
        public int Total { get; set; }
        public List<ConversationItemModel> Items { get; set; } = [];
    }

    /// <summary>
    /// BOT-1.1: yêu cầu xếp tin vào outbox (NotificationService.Enqueue). Người nhận theo UserId / EmployeeId – BOT-OFF-5 (D-208): 1 dòng kênh WEB / người;
    /// <c>BotCode</c> không còn tác dụng (bot Telegram đã gỡ) – giữ để không sửa hàng loạt chỗ gọi.
    /// </summary>
    public class NotificationRequest
    {
        public string Template { get; set; } = string.Empty;
        public List<Guid> UserIds { get; set; } = [];
        public List<Guid> EmployeeIds { get; set; } = [];
        public object? Data { get; set; }
        public object? Buttons { get; set; }
        public string? BotCode { get; set; }
        /// <summary>Mã sự việc – gom các tin cùng sự việc để sửa đồng loạt.</summary>
        public string? CorrelationId { get; set; }
        /// <summary>Khóa chống trùng của sự kiện (mỗi người nhận thêm hậu tố định danh).</summary>
        public string? IdempotencyKey { get; set; }
        /// <summary>Không gửi trước thời điểm này (giờ yên lặng – GAP-INT-03, lưu PayloadJson.notBefore).</summary>
        public DateTime? NotBefore { get; set; }
        /// <summary>BOT-2.3: tin leo thang – bỏ qua giờ yên lặng theo ca (BOT_TELEGRAM §5.3: người ngoài ca vẫn nhận 🔴 khi là bậc leo thang).</summary>
        public bool Escalation { get; set; }
        /// <summary>BOT-OFF-2 (D-208 e, h): tin có mật khẩu – KHÔNG BAO GIỜ ghi kênh WEB (hộp Thông báo / FCM).</summary>
        public bool Secret { get; set; }
    }

    /// <summary>NOTIFY-WEB-1 (D-208 f): một tin trong hộp Thông báo của người đăng nhập (kênh WEB).</summary>
    public class WebInboxItemModel
    {
        public Guid Id { get; set; }
        /// <summary>Mã mẫu tin (NOTIFY_WEB_CHANNEL §4) – giao diện dùng để chọn màn mở khi bấm.</summary>
        public string? MessageType { get; set; }
        public string? Title { get; set; }
        public List<string> Lines { get; set; } = [];
        /// <summary>URGENT / NORMAL / DIGEST.</summary>
        public string? Level { get; set; }
        public string? Scope { get; set; }
        public string? CorrelationId { get; set; }
        /// <summary>Khóa sự kiện (không kèm người nhận) – tiền tố cho biết loại việc của tin MANUAL_TEXT.</summary>
        public string? EventKey { get; set; }
        public DateTime QueuedAt { get; set; }
        public bool IsRead { get; set; }
        public string? Url { get; set; }
        /// <summary>U21 (KHT-ALL): đường dẫn nội bộ của tin (<c>data.link</c>, dạng <c>#/màn?tham số</c>) – bấm tin mở đúng màn / tuần / bước.</summary>
        public string? Link { get; set; }
    }

    public class WebInboxModel
    {
        public int Unread { get; set; }
        public List<WebInboxItemModel> ListItem { get; set; } = [];
    }
}
