using AppDelicare.Services.Implement.Agent;
using Microsoft.Extensions.Configuration;

namespace AppDelicare.Services.Jobs
{
    /// <summary>
    /// AI-28.7 (D-214 f1): 4 việc nền AI (<c>mode: ai</c> trong schedules.json) chạy ở <c>AppDelicare.Job</c> thay cron Hermes.
    /// Giờ chạy = giờ trong cron của mục (ghi đè bằng <c>Jobs:&lt;mã&gt;:At</c>); job chạy mỗi ngày nhưng chỉ làm việc vào ngày cron khớp (thứ / ngày trong tháng).
    /// Lỗi / hết ngân sách / chưa cấu hình toolgateway → Skipped kèm lý do – không chặn job khác.
    /// </summary>
    public abstract class AgentAiJob(IAgentAiJobService runner, IConfiguration configuration) : IScheduledJob
    {
        /// <summary>Mã mục trong schedules.json.</summary>
        protected abstract string Task { get; }
        protected abstract string Fallback { get; }

        public abstract string Code { get; }
        public abstract string Name { get; }
        public string Description => (AgentAiJobs.Find(configuration, AgentAiJobs.Root, Task) is { } s ? s.Title + " · " : string.Empty)
            + "Trợ lý AI chạy theo lịch, danh sách công cụ cố định (schedules.json)";
        public string DefaultAt => AgentAiJobs.AtOf(AgentAiJobs.Find(configuration, AgentAiJobs.Root, Task)?.Cron, Fallback);

        public Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken) => runner.RunAsync(Task, now, cancellationToken);
    }

    public sealed class AgentAiKnowReviewJob(IAgentAiJobService r, IConfiguration c) : AgentAiJob(r, c)
    {
        protected override string Task => "know-review";
        protected override string Fallback => "22:00";
        public override string Code => "AgentAiKnowReview";
        public override string Name => "Trợ lý: rà ghi chú quá hạn (thứ Hai)";
    }

    public sealed class AgentAiKnowDocSummaryJob(IAgentAiJobService r, IConfiguration c) : AgentAiJob(r, c)
    {
        protected override string Task => "know-doc-summary";
        protected override string Fallback => "21:00";
        public override string Code => "AgentAiKnowDocSummary";
        public override string Name => "Trợ lý: tóm tắt tài liệu mới";
    }

    public sealed class AgentAiKnowSopReviewJob(IAgentAiJobService r, IConfiguration c) : AgentAiJob(r, c)
    {
        protected override string Task => "know-sop-review";
        protected override string Fallback => "22:00";
        public override string Code => "AgentAiKnowSopReview";
        public override string Name => "Trợ lý: rà SOP mâu thuẫn (thứ Tư)";
    }

    public sealed class AgentAiAccMonthJob(IAgentAiJobService r, IConfiguration c) : AgentAiJob(r, c)
    {
        protected override string Task => "acc-month";
        protected override string Fallback => "08:30";
        public override string Code => "AgentAiAccMonth";
        public override string Name => "Trợ lý: tóm tắt đối chiếu AMIS tháng (ngày 2)";
    }

    /// <summary>
    /// AI-28.8 (D-215 h): 07:00 – báo cáo sử dụng trợ lý ngày trước: số liệu 0 token; câu nhạy cảm / ngoài việc do model mặc định phân loại (vé việc <c>usage-classify</c>,
    /// không gửi tên người hỏi); báo người có quyền mục "Báo cáo sử dụng trợ lý". Chưa cấu hình model → vẫn báo số liệu + câu ngoài quyền.
    /// </summary>
    public sealed class AgentUsageDailyJob(IAgentUsageReportService report) : IScheduledJob
    {
        public string Code => "AgentUsageDaily";
        public string Name => "Trợ lý: báo cáo sử dụng ngày trước";
        public string Description => "07:00 – số lượt, chi phí, người dùng ngày trước + câu cần xem (máy phân loại, có thể nhầm) → người có quyền Báo cáo sử dụng trợ lý";
        public string DefaultAt => "07:00";

        public Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken) => report.RunDailyAsync(now, cancellationToken);
    }
}
