using System.Collections.Concurrent;

namespace AppDelicare.Messaging.Audiences.Internal.Chung
{
    /// <summary>
    /// ATT-QR-1 (D-158 e): mã QR chấm công vừa quét (deep link <c>start=CC_&lt;chữ ký&gt;&lt;mã trạm&gt;</c>) chờ người dùng gửi vị trí – giữ trong bộ nhớ
    /// theo (bot, người) tối đa <see cref="Ttl"/>; lần gửi vị trí kế tiếp lấy ra (dùng 1 lần) → chấm hình thức QR. Khởi động lại bot → mất (quét lại).
    /// </summary>
    public sealed class AttendanceQrPending(TimeProvider time)
    {
        public static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);
        private readonly ConcurrentDictionary<string, (string Token, string Station, DateTimeOffset Expires)> _items = new();

        private static string Key(string bot, string user) => bot + "|" + user;

        public void Set(string bot, string user, string token, string station) => _items[Key(bot, user)] = (token, station, time.GetUtcNow().Add(Ttl));

        /// <summary>Lấy + xóa; hết hạn → null.</summary>
        public (string Token, string Station)? Take(string bot, string user)
            => _items.TryRemove(Key(bot, user), out var v) && v.Expires > time.GetUtcNow() ? (v.Token, v.Station) : null;

        /// <summary>"CC_" + chữ ký 16 ký tự + mã trạm → "MÃ.CHỮKÝ" (như link web /cc/…).</summary>
        public static string? TokenOf(string payload)
            => payload.Length > QrActions.CcSignatureLength ? payload[QrActions.CcSignatureLength..] + "." + payload[..QrActions.CcSignatureLength] : null;
    }
}
