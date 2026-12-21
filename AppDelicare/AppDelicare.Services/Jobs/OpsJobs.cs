using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Jobs
{
    /// <summary>
    /// BOT-OFF-1 (D-208 c): <b>Kiểm tra định kỳ</b> – 17 việc nhắc / tự xử lý của <see cref="IOpsWatchService"/> (trước BOT-OFF chạy trong container
    /// messaging: WatchPump → <c>BotChannel/RunWatch</c>). Chu kỳ <c>Jobs:OpsWatch:EverySeconds</c> (mặc định 300 giây). Gồm 2 việc ĐỔI DỮ LIỆU:
    /// SwapConsentExpire (đơn đổi / nhường ca quá hạn → tự hủy) và ApprovalAbsent (người duyệt đều nghỉ → ghi mục leo thang). Chạy lại không gửi trùng
    /// (IdempotencyKey từng việc).
    /// </summary>
    public sealed class OpsWatchJob(IOpsWatchService watch) : IScheduledJob
    {
        public const string JobCode = "OpsWatch";

        public string Code => JobCode;
        public string Name => "Kiểm tra định kỳ";
        public string Description => "17 việc nhắc theo giờ: mẻ trễ, xe chưa xuất bến, điểm giao trễ, chưa vào ca, phản ánh sắp quá hạn, đơn mua trễ, kiểm tra ATTP, đo nhiệt độ,"
            + " hậu kiểm / tạm giữ, sự cố nhà cung cấp, chuyến đủ hàng, khay quá hạn, lịch ca tuần sau, hết hạn đổi ca (tự hủy), duyệt quá hạn, người duyệt vắng (leo thang), tổng hợp duyệt.";
        public string DefaultAt => "00:00";
        public int DefaultEverySeconds => 300;

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            var r = await watch.Run();
            if (r.ResponseCode != 200 || r.Data is not { } d)
            {
                return new JobOutcome(JobRunStatus.Skipped, 0, now.Date, r.ResponseMessage);
            }
            int errors = d.ListCheck.Count(c => c.Error);
            return new JobOutcome(errors > 0 && errors == d.ListCheck.Count(c => c.Ran) ? JobRunStatus.Failed : JobRunStatus.Succeeded, d.Sent, now.Date, Describe(d));
        }

        /// <summary>
        /// Thông báo lưu ở nhật ký (AnalyticsRefreshLog.ErrorMessage) – màn Job tự động đọc lại để hiện từng việc con (<see cref="ParseChecks"/>).
        /// Dạng: "Đã gửi 3 tin · Mẻ nấu trễ giờ: 2 · Duyệt quá hạn: 1 · Lỗi: Đơn mua trễ hẹn giao".
        /// </summary>
        public static string Describe(Model.Model.OpsWatchResultModel d)
        {
            var parts = new List<string> { d.Sent > 0 ? $"Đã gửi {d.Sent} tin" : "Không có việc cần nhắc" };
            parts.AddRange(d.ListCheck.Where(c => c.Sent > 0).Select(c => $"{c.Name}: {c.Sent}"));
            var failed = d.ListCheck.Where(c => c.Error).Select(c => c.Name).ToList();
            if (failed.Count > 0)
            {
                parts.Add("Lỗi: " + string.Join(", ", failed));
            }
            return string.Join(" · ", parts);
        }

        /// <summary>Đọc lại số tin / lỗi của từng việc từ thông báo nhật ký (ngược của <see cref="Describe"/>).</summary>
        public static (int Sent, bool Error) ParseCheck(string? message, string name)
        {
            if (string.IsNullOrEmpty(message))
            {
                return (0, false);
            }
            int sent = 0;
            bool error = false;
            foreach (string part in message.Split(" · "))
            {
                if (part.StartsWith(name + ": ", StringComparison.Ordinal) && int.TryParse(part[(name.Length + 2)..], out int n))
                {
                    sent = n;
                }
                else if (part.StartsWith("Lỗi: ", StringComparison.Ordinal) && part[5..].Split(", ").Contains(name))
                {
                    error = true;
                }
            }
            return (sent, error);
        }
    }

    /// <summary>
    /// BOT-OFF-1 (D-208 c): <b>Leo thang sự việc</b> – sự việc trong 24 giờ chưa ai nhận qua mốc bậc → báo nhóm bậc trên (<see cref="IIncidentService.RunEscalation"/>;
    /// trước BOT-OFF: EscalationPump → <c>BotChannel/RunEscalation</c> mỗi 60 giây). <b>Mặc định TẮT</b> (<c>Jobs:IncidentEscalation:Enabled = false</c>) cho tới khi web
    /// có nút Nhận xử lý sự việc – bật khi chưa ai nhận được thì mọi sự việc đều leo tới COO / CEO.
    /// </summary>
    public sealed class IncidentEscalationJob(IIncidentService incidents) : IScheduledJob
    {
        public const string JobCode = "IncidentEscalation";

        public string Code => JobCode;
        public string Name => "Leo thang sự việc";
        public string Description => "Sự việc liên phòng chưa ai nhận quá mốc (15 phút → COO, 45 phút → CEO theo cấu hình) → báo bậc trên. Đang tắt cho tới khi có nút Nhận xử lý trên web.";
        public string DefaultAt => "00:00";
        public int DefaultEverySeconds => 60;

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            var r = await incidents.RunEscalation();
            return r.ResponseCode == 200
                ? new JobOutcome(JobRunStatus.Succeeded, r.Data, now.Date, r.Data > 0 ? $"Đã báo leo thang {r.Data} tin" : "Không có sự việc cần leo thang")
                : new JobOutcome(JobRunStatus.Skipped, 0, now.Date, r.ResponseMessage);
        }
    }
}
