using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Option;
using AppDelicare.Services.Jobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement.Agent
{
    /// <summary>
    /// AI-28.7 (D-214 f1): việc nền AI (mục <c>mode: ai</c> của <c>app-delicare-agents/schedules.json</c>) – trước chạy bằng cron Hermes, nay do
    /// <c>AppDelicare.Job</c> gọi lõi trợ lý ở toolgateway bằng vé <c>job:&lt;mã việc&gt;</c> (AgentJobTicket, cùng khóa Jwt:SigningKey).
    /// Danh sách công cụ CỐ ĐỊNH lấy từ tệp lịch theo mã việc trong vé (bên gọi không tự khai được); gateway kiểm lại ở mỗi lần gọi công cụ.
    /// </summary>
    public static class AgentAiJobs
    {
        /// <summary>Gốc tìm <c>app-delicare-agents/schedules.json</c> (lên tới 5 cấp; Docker /app) – dùng thư mục chạy nên không cần IHostEnvironment (container Job dựng tay vẫn chạy).</summary>
        public static string Root => AppContext.BaseDirectory;

        /// <summary>Mục lịch AI đang bật theo mã việc; không có / tắt / không phải mode ai → null.</summary>
        public static AgentScheduleModel? Find(IConfiguration configuration, string contentRoot, string? task)
            => string.IsNullOrWhiteSpace(task) ? null
                : AgentAdminService.ReadSchedules(configuration, contentRoot).FirstOrDefault(s => s.Id == task && s.Enabled && s.Mode == "ai");

        /// <summary>Mã việc trong vé <c>job:&lt;việc&gt;:&lt;hạn&gt;:&lt;HMAC&gt;</c> – CHỈ dùng sau khi vé đã được kiểm chữ ký (gateway).</summary>
        public static string? TaskOf(string? ticket)
            => ticket != null && ticket.StartsWith(AgentJobTicket.Prefix, StringComparison.Ordinal) && ticket[AgentJobTicket.Prefix.Length..].Split(':') is { Length: 3 } p ? p[0] : null;

        /// <summary>Giờ chạy "HH:mm" từ cron "phút giờ …" (chỉ số đơn); không đọc được → <paramref name="fallback"/>.</summary>
        public static string AtOf(string? cron, string fallback)
        {
            var f = (cron ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return f.Length == 5 && int.TryParse(f[0], out int m) && int.TryParse(f[1], out int h) && m is >= 0 and < 60 && h is >= 0 and < 24 ? $"{h:00}:{m:00}" : fallback;
        }

        /// <summary>Hôm nay có phải ngày chạy theo cron (trường ngày-tháng, tháng, thứ: <c>*</c>, số, danh sách "1,3", khoảng "1-5")? Cron chuẩn: ngày và thứ cùng giới hạn → khớp một trong hai.</summary>
        public static bool RunsOn(string? cron, DateTime day)
        {
            var f = (cron ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f.Length != 5)
            {
                return false;
            }
            static bool Match(string field, int value, int sundayAlias = -1)
            {
                if (field == "*")
                {
                    return true;
                }
                foreach (var part in field.Split(','))
                {
                    var r = part.Split('-');
                    if (r.Length == 2 && int.TryParse(r[0], out int lo) && int.TryParse(r[1], out int hi) && ((value >= lo && value <= hi) || (sundayAlias >= 0 && sundayAlias >= lo && sundayAlias <= hi)))
                    {
                        return true;
                    }
                    if (r.Length == 1 && int.TryParse(r[0], out int v) && (v == value || v == sundayAlias))
                    {
                        return true;
                    }
                }
                return false;
            }
            int dow = (int)day.DayOfWeek; // 0 = Chủ nhật; cron nhận cả 7
            bool month = Match(f[3], day.Month);
            bool dom = Match(f[2], day.Day), wd = Match(f[4], dow, dow == 0 ? 7 : -1);
            bool days = f[2] != "*" && f[4] != "*" ? dom || wd : dom && wd;
            return month && days;
        }

        /// <summary>Câu giao việc gửi lõi trợ lý (không có người hỏi – kết quả ghi qua công cụ của việc).</summary>
        public static string Prompt(AgentScheduleModel s, DateTime now)
            => $"Việc nền theo lịch «{s.Id}» lúc {now:HH:mm dd/MM/yyyy} (giờ Việt Nam): {s.Title}.\n"
               + $"Chỉ dùng các công cụ: {string.Join(", ", s.ListTool)}. Không có người hỏi trực tiếp: làm xong thì ghi kết quả bằng công cụ ghi của việc (nếu có), "
               + "rồi trả lời 1 – 3 câu tóm tắt đã làm gì, bao nhiêu mục. Không có gì cần làm thì nói rõ \"không có việc\". Không đoán số liệu.";
    }

    /// <summary>AI-28.8: kết quả 1 lần hỏi lõi trợ lý của việc nền – Ok + câu trả lời + số lời gọi công cụ, hoặc lý do bỏ qua.</summary>
    public sealed record AgentAiAskResult(bool Ok, string Reply, int Calls, string? Why);

    public interface IAgentAiJobService
    {
        /// <summary>Chạy 1 việc nền AI theo mã (schedules.json). Lỗi / hết ngân sách / chưa cấu hình → Skipped kèm lý do (không chặn job khác).</summary>
        Task<JobOutcome> RunAsync(string task, DateTime now, CancellationToken cancellationToken);
        /// <summary>AI-28.8: hỏi lõi trợ lý bằng vé của việc <paramref name="task"/> với câu tự soạn (vd phân loại câu hỏi); <paramref name="tier"/> fast = chỉ model mặc định.</summary>
        Task<AgentAiAskResult> AskAsync(string task, string prompt, DateTime now, CancellationToken cancellationToken, string? tier = null);
    }

    public sealed class AgentAiJobService(IConfiguration configuration, IOptionsMonitor<AgentOptions> options, IAgentCostService cost) : IAgentAiJobService
    {
        private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };

        public async Task<JobOutcome> RunAsync(string task, DateTime now, CancellationToken cancellationToken)
        {
            var item = AgentAiJobs.Find(configuration, AgentAiJobs.Root, task);
            if (item == null)
            {
                return Skip(now, $"Việc «{task}» không còn trong lịch AI (schedules.json: tắt / đổi sang mẫu / không có)");
            }
            if (!AgentAiJobs.RunsOn(item.Cron, now))
            {
                return Skip(now, $"Hôm nay không phải ngày chạy ({item.At ?? item.Cron})");
            }
            var r = await AskAsync(task, AgentAiJobs.Prompt(item, now), now, cancellationToken);
            if (!r.Ok)
            {
                return Skip(now, r.Why ?? "Bỏ qua");
            }
            string brief = r.Reply.Replace('\n', ' ').Trim();
            return new JobOutcome(JobRunStatus.Succeeded, r.Calls, now.Date, brief.Length > 400 ? brief[..400] + "…" : brief.Length == 0 ? "Xong (không có tóm tắt)" : brief);
        }

        public async Task<AgentAiAskResult> AskAsync(string task, string prompt, DateTime now, CancellationToken cancellationToken, string? tier = null)
        {
            var item = AgentAiJobs.Find(configuration, AgentAiJobs.Root, task);
            if (item == null)
            {
                return Fail($"Việc «{task}» không còn trong lịch AI (schedules.json: tắt / đổi sang mẫu / không có)");
            }
            var a = options.CurrentValue.Assistant;
            if (string.IsNullOrWhiteSpace(a.Url))
            {
                return Fail("Chưa cấu hình Agent:Assistant:Url (địa chỉ toolgateway) – việc AI theo lịch chưa chạy");
            }
            if ((await cost.BudgetStateAsync()).Blocked)
            {
                return Fail("Hết ngân sách AI tháng (Agent:MonthlyBudget) – bỏ qua việc AI lần này");
            }
            string correlation = $"sched:{task}:{now:yyyyMMddHHmm}";
            try
            {
                using var msg = new HttpRequestMessage(HttpMethod.Post, a.Url.TrimEnd('/') + "/v1/chat/completions")
                {
                    Content = new StringContent(JsonSerializer.Serialize(new
                    {
                        model = "delicare-" + item.Agent.ToLowerInvariant(),
                        messages = new[] { new { role = "user", content = prompt } },
                        user = "job:" + task,
                        stream = false,
                    }), Encoding.UTF8, "application/json"),
                };
                msg.Headers.Add("X-On-Behalf-Of", AgentJobTicket.Issue(configuration, task, DateTime.UtcNow, Math.Clamp(a.JobTimeoutSeconds, 30, 900) / 60 + 5));
                msg.Headers.Add("X-Agent-Code", item.Agent);
                msg.Headers.Add("X-Correlation-Id", correlation);
                if (tier != null)
                {
                    msg.Headers.Add("X-Delicare-Tier", tier);
                }
                if (Environment.GetEnvironmentVariable(a.ChatKeyEnv) is { Length: > 0 } key)
                {
                    msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                }
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(a.JobTimeoutSeconds, 30, 900) + 15));
                using var res = await Http.SendAsync(msg, cts.Token);
                string text = await res.Content.ReadAsStringAsync(cts.Token);
                if (!res.IsSuccessStatusCode)
                {
                    string why = AgentChatService.ErrorMessage(text) ?? $"toolgateway trả {(int)res.StatusCode}";
                    Log.Warning("[AgentAiJob] {Task}: {Status} {Why}", task, (int)res.StatusCode, why);
                    return Fail($"Lõi trợ lý từ chối / lỗi ({(int)res.StatusCode}): {why}");
                }
                using var doc = JsonDocument.Parse(text);
                var root = doc.RootElement;
                string reply = root.TryGetProperty("choices", out var ch) && ch.ValueKind == JsonValueKind.Array && ch.GetArrayLength() > 0
                    && ch[0].TryGetProperty("message", out var m) && m.TryGetProperty("content", out var c) ? c.GetString() ?? string.Empty : string.Empty;
                int calls = root.TryGetProperty("delicare", out var dl) && dl.TryGetProperty("tools", out var tl) && tl.ValueKind == JsonValueKind.Array ? tl.GetArrayLength() : 0;
                Log.Information("[AgentAiJob] {Task}: xong – {Calls} lời gọi công cụ", task, calls);
                return new AgentAiAskResult(true, reply, calls, null);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                Log.Warning(ex, "[AgentAiJob] {Task}: không gọi được toolgateway", task);
                return Fail(ex is TaskCanceledException or OperationCanceledException ? "Lõi trợ lý không trả lời kịp – bỏ qua lần này" : "Không kết nối được toolgateway – bỏ qua lần này");
            }
        }

        private static AgentAiAskResult Fail(string why) => new(false, string.Empty, 0, why);

        private static JobOutcome Skip(DateTime now, string why) => new(JobRunStatus.Skipped, 0, now.Date, why);
    }
}
