namespace AppDelicare.Model.Helper
{
    /// <summary>
    /// KD-1.1 (D-165 e, h; D-167 a, c): <b>một hàm kiểm mốc</b> đổi số suất đơn ngày ăn D – dùng cho Order/UpdateLines, Order/RequestChange, tạo đơn,
    /// lệnh agent KD / bot khách:
    /// <list type="bullet">
    /// <item><see cref="Free"/> – trước giờ chốt (mặc định 20:00 D-1): sửa tự do (giữ cảnh báo lệch &gt; 30 % BIZ-2.1, không duyệt).</item>
    /// <item><see cref="AfterCutoff"/> – từ giờ chốt tới 23:59:59 D-1: chỉ qua yêu cầu sửa sau chốt (ORDER_CHANGE_AFTER_CUTOFF), lý do theo danh mục, hạn duyệt 23:59:59 D-1.</item>
    /// <item><see cref="Closed"/> – từ 00:00 ngày D: chặn mọi đường ("Đã quá thời gian thay đổi").</item>
    /// </list>
    /// </summary>
    public static class OrderChangeWindow
    {
        public const string Free = "FREE";
        public const string AfterCutoff = "AFTER_CUTOFF";
        public const string Closed = "CLOSED";

        /// <summary>Giờ chốt của ngày ăn D = D-1 lúc <paramref name="cutoffHour"/> giờ.</summary>
        public static DateTime CutoffOf(DateTime mealDate, int cutoffHour) => mealDate.Date.AddDays(-1).AddHours(cutoffHour);

        /// <summary>Hết đường sửa = 00:00 ngày D (yêu cầu sửa sau chốt hết hạn lúc 23:59:59 D-1).</summary>
        public static DateTime ClosedAt(DateTime mealDate) => mealDate.Date;

        public static string Of(DateTime now, DateTime mealDate, int cutoffHour)
            => now >= ClosedAt(mealDate) ? Closed : now >= CutoffOf(mealDate, cutoffHour) ? AfterCutoff : Free;

        /// <summary>"Đã quá thời gian thay đổi – đơn ngày dd/MM/yyyy giao theo số đã chốt".</summary>
        public static string ClosedMessage(DateTime mealDate) => string.Format(ConstantHelper.Message.OrderChangeClosed, mealDate.ToString("dd/MM/yyyy"));

        // Danh mục lý do sửa sau giờ chốt (D-165 e) – mã gửi từ giao diện, máy chủ ghi chữ vào lý do của yêu cầu duyệt.
        public const string ReasonCustomerLate = "KHACH_BAO_MUON";
        public const string ReasonSalesForgot = "KD_QUEN_NHAP";
        public const string ReasonCustomerIncident = "SU_CO_KHACH";
        public const string ReasonOther = "KHAC";

        public static readonly IReadOnlyDictionary<string, string> Reasons = new Dictionary<string, string>
        {
            [ReasonCustomerLate] = "Khách báo muộn",
            [ReasonSalesForgot] = "KD quên nhập",
            [ReasonCustomerIncident] = "Sự cố phía khách",
            [ReasonOther] = "Khác",
        };

        /// <summary>
        /// Lý do ghi vào yêu cầu: "Nhãn" hoặc "Nhãn: chi tiết". Không gửi mã (lệnh agent / API cũ) → chữ tự do, bắt buộc ≥ 3 ký tự.
        /// Mã "Khác" bắt buộc ghi chi tiết. Trả (null, lỗi) khi sai.
        /// </summary>
        public static (string? Text, string? Error) ReasonText(string? code, string? detail)
        {
            string d = detail?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(code))
            {
                return d.Length < 3 ? (null, ConstantHelper.Message.OrderChangeReasonRequired) : (d, null);
            }
            string key = code.Trim().ToUpperInvariant();
            if (!Reasons.TryGetValue(key, out var label))
            {
                return (null, ConstantHelper.Message.OrderChangeReasonInvalid);
            }
            if (key == ReasonOther && d.Length < 3)
            {
                return (null, ConstantHelper.Message.OrderChangeReasonRequired);
            }
            return (d.Length == 0 || d.StartsWith(label, StringComparison.OrdinalIgnoreCase) ? (d.Length == 0 ? label : d) : $"{label}: {d}", null);
        }
    }
}
