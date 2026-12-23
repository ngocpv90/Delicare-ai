#nullable enable
namespace AppDelicare.Model.Model
{
    /// <summary>PUSH-1: cấu hình công khai để trình duyệt xin mã máy nhận thông báo (không có bí mật).</summary>
    public class WebPushConfigModel
    {
        public bool Enabled { get; set; }
        public string? ApiKey { get; set; }
        public string? AuthDomain { get; set; }
        public string? ProjectId { get; set; }
        public string? StorageBucket { get; set; }
        public string? MessagingSenderId { get; set; }
        public string? AppId { get; set; }
        public string? VapidKey { get; set; }
    }

    /// <summary>PUSH-1: kết quả 1 vòng đẩy.</summary>
    public class WebPushDispatchModel
    {
        public int Sent { get; set; }
        /// <summary>Tin thuộc mẫu cấu hình "chỉ vào hộp" (Firebase:PushSkipTemplates) – chuyển Đã gửi, không đẩy.</summary>
        public int BoxOnly { get; set; }
        public int Failed { get; set; }
        public int Waiting { get; set; }
        public int RevokedDevices { get; set; }
        /// <summary>PUSH-6: lỗi cấu hình Firebase (khóa sai / hết quyền / sai dự án) làm dừng vòng – tin giữ nguyên, không tính lần thử.</summary>
        public string? ConfigError { get; set; }
    }

    /// <summary>PUSH-1: kết quả gửi 1 tin tới 1 máy.</summary>
    /// <param name="ConfigError">PUSH-6: lỗi do cấu hình phía máy chủ (khóa, quyền, dự án) – không phải lỗi của tin hay của máy nhận.</param>
    public sealed record FcmSendResult(bool Ok, string? MessageId = null, bool InvalidToken = false, string? Error = null, bool ConfigError = false);
}
