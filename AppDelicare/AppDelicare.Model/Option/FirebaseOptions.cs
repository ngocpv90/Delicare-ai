#nullable enable
namespace AppDelicare.Model.Option
{
    /// <summary>
    /// PUSH-1 (D-208 f – NOTIFY_WEB_CHANNEL.md): đẩy thông báo kênh WEB ra điện thoại qua Firebase Cloud Messaging – section <c>Firebase</c>.
    /// Các trường cấu hình web (ApiKey … AppId, VapidKey) là thông tin CÔNG KHAI của ứng dụng web (trình duyệt nào cũng đọc được).
    /// <see cref="ServiceAccountJson"/> là BÍ MẬT – chỉ đặt bằng biến môi trường <c>Firebase__ServiceAccountJson</c> / user-secrets, không ghi vào repo, không ghi log.
    /// </summary>
    public sealed class FirebaseOptions
    {
        public const string Section = "Firebase";

        public string? ApiKey { get; set; }
        public string? AuthDomain { get; set; }
        public string? ProjectId { get; set; }
        public string? StorageBucket { get; set; }
        public string? MessagingSenderId { get; set; }
        public string? AppId { get; set; }
        /// <summary>Khóa công khai Web Push (Cloud Messaging › Web Push certificates › Key pair).</summary>
        public string? VapidKey { get; set; }

        /// <summary>BÍ MẬT: nội dung tệp khóa tài khoản dịch vụ (JSON) – để nguyên hoặc mã hóa base64 một dòng. Trống = không đẩy (hộp Thông báo vẫn chạy).</summary>
        public string? ServiceAccountJson { get; set; }

        /// <summary>Vòng đẩy của container job chạy mỗi N giây.</summary>
        public int PushIntervalSeconds { get; set; } = 20;
        /// <summary>PUSH-6: chỉ đẩy tin có THỜI ĐIỂM HIỆU LỰC (hết giờ yên lặng, hoặc lúc xếp hàng) trong N phút gần nhất – mặc định 3 ngày,
        /// đủ cho tin xếp tối thứ Sáu hẹn sáng thứ Hai và cho lúc container job ngừng lâu. Tin cũ hơn chỉ nằm trong hộp.</summary>
        public int PushWindowMinutes { get; set; } = 4320;
        /// <summary>Tối đa N tin ĐẾN HẠN mỗi vòng (tin đang chờ giờ yên lặng không tính vào số này).</summary>
        public int PushBatch { get; set; } = 200;
        /// <summary>PUSH-6: đẩy lỗi tạm thời thì thử lại giãn dần 1 · 5 · 15 · 30 · 60 phút; quá N lần → tin chuyển Lỗi (vẫn hiện trong hộp).</summary>
        public int PushMaxRetry { get; set; } = 6;
        /// <summary>PUSH-6: mặc định MỌI mẫu tin kênh WEB đều được đẩy ra điện thoại. Mẫu ghi ở đây chỉ vào hộp Thông báo (không đẩy).</summary>
        public string[] PushSkipTemplates { get; set; } = [];
        /// <summary>Mỗi tài khoản giữ tối đa N máy nhận thông báo (máy cũ nhất bị thu hồi).</summary>
        public int MaxDevicesPerUser { get; set; } = 5;

        /// <summary>Ứng dụng web đã đủ cấu hình để xin mã máy.</summary>
        public bool WebReady => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(ProjectId)
            && !string.IsNullOrWhiteSpace(MessagingSenderId) && !string.IsNullOrWhiteSpace(AppId) && !string.IsNullOrWhiteSpace(VapidKey);
        /// <summary>Máy chủ đã có khóa để gửi.</summary>
        public bool SendReady => !string.IsNullOrWhiteSpace(ProjectId) && !string.IsNullOrWhiteSpace(ServiceAccountJson);
    }
}
