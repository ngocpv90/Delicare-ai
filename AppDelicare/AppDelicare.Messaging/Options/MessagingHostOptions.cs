namespace AppDelicare.Messaging.Options
{
    /// <summary>BOT-1.3: section <c>Messaging</c> – nối tới container api. <c>ClientKey</c> là BÍ MẬT (env <c>Messaging__ClientKey</c>).
    /// BOT-OFF-5 (D-208): bỏ các khóa chỉ của bot Telegram (Mode, WebhookBaseUrl, WebUrl, chu kỳ quét, mức rủi ro duyệt, tiền tố mã).</summary>
    public sealed class MessagingHostOptions
    {
        public const string Section = "Messaging";

        /// <summary>vd. http://api:8080 (Docker) / http://localhost:5125 (dev).</summary>
        public string ApiBaseUrl { get; set; } = "http://localhost:5125";

        /// <summary>Khóa client gửi ở header X-Client-Key – api so với Clients:MESSAGING:KeyHash. BÍ MẬT.</summary>
        public string? ClientKey { get; set; }
    }
}
