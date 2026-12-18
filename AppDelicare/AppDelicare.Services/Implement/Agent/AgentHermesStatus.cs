using System.Collections.Concurrent;
using AppDelicare.Model.Option;
using Serilog;

namespace AppDelicare.Services.Implement.Agent
{
    /// <summary>KH-TEST-1.1 (D-199 c – T3): trạng thái máy chủ Hermes theo lần kiểm gần nhất của API.</summary>
    public sealed class AgentHermesStatusModel
    {
        /// <summary>on = chạy được · down = không kết nối được (lần kiểm gần nhất) · off = chưa bật trên máy chủ (Agent:Enabled tắt / chưa cấu hình địa chỉ Hermes).</summary>
        public string State { get; set; } = "off";
        public DateTime? CheckedAt { get; set; }
        /// <summary>Câu hiện cho người dùng khi không hỏi tự do được (trống khi on).</summary>
        public string? Message { get; set; }
        /// <summary>Trạng thái theo từng agent (agent ở container Hermes khác nhau – AI-15): MÃ → on / down / off.</summary>
        public Dictionary<string, string> Agents { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// KH-TEST-1.1 (D-199 c – T3): nhớ kết quả kết nối Hermes theo địa chỉ (mỗi container một địa chỉ). Nguồn: (1) mỗi lượt Agent/Chat ghi lại
    /// (có trả lời HTTP = máy chủ đang chạy; lỗi kết nối / quá hạn = không kết nối được); (2) khi màn hỏi trạng thái mà lần kiểm đã cũ hơn
    /// <see cref="FreshFor"/> → gửi 1 yêu cầu GET {url}/models (chờ ≤ 3 giây) – bất kỳ trả lời HTTP nào cũng tính là đang chạy.
    /// Không gọi mô hình, không tốn token. Bộ nhớ trong tiến trình API (khởi động lại API → kiểm lại ở lần hỏi đầu).
    /// </summary>
    public static class AgentHermesStatus
    {
        public static readonly TimeSpan FreshFor = TimeSpan.FromMinutes(5);
        public const string OffMessage = "Trợ lý AI chưa bật trên máy chủ – dùng Hỏi nhanh";
        public const string DownMessage = "Trợ lý AI tạm thời không kết nối được – dùng Hỏi nhanh, thử lại sau ít phút";

        private static readonly ConcurrentDictionary<string, (bool Up, DateTime At)> Last = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HttpClient Probe = new() { Timeout = TimeSpan.FromSeconds(3) };

        /// <summary>Hàm thử (test thay bằng hàm giả): url → true khi máy chủ trả lời HTTP.</summary>
        public static Func<string, Task<bool>> Prober { get; set; } = DefaultProbeAsync;

        public static void Record(string url, bool up, DateTime at) => Last[Key(url)] = (up, at);

        public static void Reset() => Last.Clear();

        private static string Key(string url) => url.Trim().TrimEnd('/');

        private static async Task<bool> DefaultProbeAsync(string url)
        {
            try
            {
                using var res = await Probe.GetAsync(Key(url) + "/models");
                return true; // có trả lời HTTP (kể cả 401 / 404) = tiến trình Hermes đang chạy
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
            {
                Log.Information("[AgentHermesStatus] {Url} không kết nối được: {Error}", Key(url), ex.Message);
                return false;
            }
        }

        /// <summary>Trạng thái 1 địa chỉ: dùng kết quả gần nhất nếu còn mới, không thì kiểm lại.</summary>
        private static async Task<(bool Up, DateTime At)> CheckAsync(string url, DateTime now)
        {
            if (Last.TryGetValue(Key(url), out var v) && now - v.At < FreshFor)
            {
                return v;
            }
            bool up = await Prober(url);
            var r = (up, now);
            Last[Key(url)] = r;
            return r;
        }

        /// <summary>agents = mã các agent đang bật (BotConfiguration kênh HERMES Active).</summary>
        public static async Task<AgentHermesStatusModel> GetAsync(AgentOptions o, IEnumerable<string> agents, DateTime now)
        {
            var model = new AgentHermesStatusModel();
            var codes = agents.Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a.Trim().ToUpperInvariant()).Distinct().ToList();
            if (!o.Enabled)
            {
                model.Message = OffMessage;
                codes.ForEach(c => model.Agents[c] = "off");
                return model;
            }
            var urls = codes.ToDictionary(c => c, c => AgentChatService.ChatUrl(o, c));
            var checks = new Dictionary<string, (bool Up, DateTime At)>(StringComparer.OrdinalIgnoreCase);
            foreach (string url in urls.Values.Where(u => !string.IsNullOrWhiteSpace(u)).Select(u => Key(u!)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                checks[url] = await CheckAsync(url, now);
            }
            foreach (var (code, url) in urls)
            {
                model.Agents[code] = string.IsNullOrWhiteSpace(url) ? "off" : checks[Key(url)].Up ? "on" : "down";
            }
            model.CheckedAt = checks.Count == 0 ? null : checks.Values.Min(x => x.At);
            // Trạng thái chung = trạng thái tốt nhất (còn agent hỏi được là on); màn chọn agent tự khóa agent down / off.
            model.State = checks.Count == 0 ? "off" : model.Agents.Values.Contains("on") ? "on" : "down";
            model.Message = model.State switch { "on" => null, "down" => DownMessage, _ => OffMessage };
            return model;
        }
    }
}
