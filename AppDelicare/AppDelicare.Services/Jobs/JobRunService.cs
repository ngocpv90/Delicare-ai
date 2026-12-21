using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Serilog;

namespace AppDelicare.Services.Jobs
{
    public interface IJobRunService
    {
        /// <summary>Danh sách job + bật / tắt + giờ chạy + lần chạy kế tiếp + lần chạy gần nhất.</summary>
        Task<List<JobInfoModel>> GetJobs();

        /// <summary>Job đến giờ mà hôm nay chưa chạy (kể cả lỡ giờ – chạy bù trong ngày). Chỉ job Enabled.</summary>
        Task<List<string>> GetDueJobCodes();

        /// <summary>
        /// Chạy 1 job: khóa <c>sp_getapplock</c> theo mã job (không chạy trùng kể cả nhiều instance) → ghi <c>AnalyticsRefreshLog</c> Running →
        /// gọi job → cập nhật kết quả. SCHEDULE chạy dưới tài khoản <c>SystemUsers:JobUserId</c>; MANUAL chạy dưới người bấm.
        /// </summary>
        Task<IResult<JobRunResultModel>> Run(string jobCode, string trigger, CancellationToken cancellationToken = default);
    }

    /// <summary>T23 (D-48): điều phối job – dùng chung cho AppDelicare.Job (hẹn giờ) và <c>api/Job/Run</c> (bấm tay).</summary>
    public sealed class JobRunService(IEnumerable<IScheduledJob> jobs, IConfiguration configuration, IClock clock, ICurrentActor currentActor,
        IUnitOfWork unitOfWork, AppDelicare.Services.Interface.INotificationService notifications) : IJobRunService
    {
        private readonly List<IScheduledJob> _jobs = jobs.OrderBy(j => j.Code, StringComparer.Ordinal).ToList();
        private readonly IConfiguration _configuration = configuration;
        private readonly IClock _clock = clock;
        private readonly ICurrentActor _currentActor = currentActor;
        // BE3.4: khóa sp_getapplock + AnalyticsRefreshLog tách ra AnalyticsRunGate (dùng chung với nút làm mới KPI) – hành vi T23 giữ nguyên.
        private readonly AnalyticsRunGate _gate = new(configuration, clock);

        private string ConnectionString => _configuration.GetConnectionString(ConstantHelper.MainConnectionString)
            ?? throw new InvalidOperationException("Thiếu ConnectionStrings:MainConnectionString.");

        private JobScheduleOptions Schedule(IScheduledJob job)
            => _configuration.GetSection($"{JobScheduleOptions.Section}:{job.Code}").Get<JobScheduleOptions>() ?? new JobScheduleOptions();

        private TimeSpan At(IScheduledJob job) => JobSchedule.ParseAt(Schedule(job).At, job.DefaultAt);

        /// <summary>BOT-OFF-1 (D-208 c, GAP-BOTOFF-1): chu kỳ (giây) của job chạy nhiều lần trong ngày – <c>Jobs:&lt;mã&gt;:EverySeconds</c> hoặc mặc định của job; 0 = hằng ngày.</summary>
        private int Every(IScheduledJob job) => Schedule(job).EverySeconds is { } s ? (s <= 0 ? 0 : Math.Max(s, MinEverySeconds)) : job.DefaultEverySeconds;

        public const int MinEverySeconds = 30;

        /// <summary>Lượt chạy theo chu kỳ không có việc gì: ghi nhật ký tối đa 1 dòng / N phút ("vẫn chạy") – tránh 288 dòng trống / ngày (GAP-BOTOFF-1).</summary>
        public const int IdleLogMinutes = 60;

        /// <summary>Lần thử gần nhất của job chu kỳ trong tiến trình này (kể cả lượt không ghi nhật ký) – để tính lượt kế tiếp.</summary>
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTime> LastAttempt = new(StringComparer.OrdinalIgnoreCase);

        private static DateTime? Latest(string code, Dictionary<string, JobRunResultModel> logged)
        {
            DateTime? a = LastAttempt.TryGetValue(code, out DateTime t) ? t : null, b = logged.GetValueOrDefault(code)?.StartedAt;
            return a is null ? b : b is null ? a : (a > b ? a : b);
        }

        /// <summary>Lượt kế tiếp của job chu kỳ: lượt gần nhất + k × chu kỳ (lượt trống không ghi nhật ký vẫn chạy đều) – chưa chạy lần nào = ngay.</summary>
        private static DateTime NextPeriodic(DateTime? last, int every, DateTime now)
        {
            if (last is not { } l)
            {
                return now;
            }
            double k = Math.Max(1, Math.Ceiling((now - l).TotalSeconds / every));
            DateTime next = l.AddSeconds(k * every);
            return next <= now ? next.AddSeconds(every) : next;
        }

        private static string EveryText(int seconds) => seconds % 60 == 0 ? $"Mỗi {seconds / 60} phút" : $"Mỗi {seconds} giây";

        private IScheduledJob? Find(string? code)
            => _jobs.FirstOrDefault(j => string.Equals(j.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));

        public async Task<List<JobInfoModel>> GetJobs()
        {
            DateTime now = _clock.Now;
            var last = await LastRunsAsync();
            var list = _jobs.Select(job =>
            {
                TimeSpan at = At(job);
                int every = Every(job);
                var lastRun = last.GetValueOrDefault(job.Code);
                return new JobInfoModel
                {
                    JobCode = job.Code,
                    JobName = job.Name,
                    Description = job.Description,
                    Enabled = Schedule(job).Enabled,
                    At = every > 0 ? EveryText(every) : at.ToString(@"hh\:mm"),
                    EverySeconds = every,
                    NextRunAt = every > 0 ? NextPeriodic(Latest(job.Code, last), every, now) : JobSchedule.NextRun(now, at),
                    LastRun = lastRun,
                };
            }).ToList();
            // UI-6.49 (5) → BOT-OFF-1: 17 việc con của Kiểm tra định kỳ – hiện ngay dưới job cha; số tin / lỗi đọc từ nhật ký lượt gần nhất của job cha.
            if (list.FirstOrDefault(j => j.JobCode == OpsWatchJob.JobCode) is { } parent)
            {
                var children = AppDelicare.Services.Implement.Messaging.OpsWatchService.Checks.Select(c =>
                {
                    var (sent, error) = OpsWatchJob.ParseCheck(parent.LastRun?.Message, c.Name);
                    return new JobInfoModel
                    {
                        JobCode = OpsWatchJob.JobCode + ":" + c.Code, JobName = c.Name, Description = c.Description, Enabled = parent.Enabled,
                        At = "Trong Kiểm tra định kỳ", RunsInBot = true, ParentJobCode = OpsWatchJob.JobCode, EverySeconds = parent.EverySeconds, NextRunAt = parent.NextRunAt,
                        LastRun = parent.LastRun is { } p ? new JobRunResultModel
                        {
                            JobCode = OpsWatchJob.JobCode + ":" + c.Code, JobName = c.Name, RunId = p.RunId, Trigger = p.Trigger, StartedAt = p.StartedAt, CompletedAt = p.CompletedAt,
                            RunStatus = error || p.RunStatus == JobRunStatus.Failed ? JobRunStatus.Failed : JobRunStatus.Succeeded, RowsProcessed = sent,
                            Message = error ? "Lỗi – xem nhật ký máy chủ" : sent > 0 ? $"Đã gửi {sent} tin" : "Không có việc cần nhắc",
                        } : null,
                    };
                }).ToList();
                list.InsertRange(list.IndexOf(parent) + 1, children);
            }
            return list;
        }

        public async Task<List<string>> GetDueJobCodes()
        {
            DateTime now = _clock.Now;
            var last = await LastRunsAsync();
            return _jobs
                .Where(job => Schedule(job).Enabled)
                .Where(job => Every(job) is int every && every > 0
                    // BOT-OFF-1: job chu kỳ – tới hạn khi lượt gần nhất (nhật ký hoặc lượt không ghi của tiến trình này) đã quá N giây.
                    ? Latest(job.Code, last) is not { } prev || now >= prev.AddSeconds(every)
                    : JobSchedule.DueSlot(now, At(job)) is { } slot && !(last.GetValueOrDefault(job.Code) is { } run && run.StartedAt >= slot))
                .Select(job => job.Code)
                .ToList();
        }

        /// <summary>BOT-1.7: SYSTEM_JOB_FAILED → quản trị (admin – màn job chỉ admin), 1 tin / lần chạy lỗi.</summary>
        private async Task NotifyFailedAsync(IScheduledJob job, JobRunResultModel run, ActorInfo actor)
        {
            try
            {
                var admins = await unitOfWork.DbContext.User.AsNoTracking().Where(u => !u.IsDeleted && u.IsActive && u.IsAdmin).Select(u => u.Id).ToListAsync();
                using (currentActor.BeginScope(actor))
                {
                    await AppDelicare.Services.Implement.Messaging.BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
                    {
                        Template = AppDelicare.Services.Implement.Messaging.NotificationCatalog.SystemJobFailed,
                        UserIds = admins,
                        Data = new { title = $"{job.Name} ({job.Code})", detail = run.Message, lines = new[] { $"Lúc {run.StartedAt:HH:mm dd/MM} · {run.Trigger}" } },
                        IdempotencyKey = $"SYSTEM_JOB_FAILED:{job.Code}:{run.RunId:N}",
                    });
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[Job] {JobCode}: không gửi được cảnh báo job lỗi", job.Code);
            }
        }

        public async Task<IResult<JobRunResultModel>> Run(string jobCode, string trigger, CancellationToken cancellationToken = default)
        {
            IScheduledJob? job = Find(jobCode);
            if (job == null)
            {
                return Result<JobRunResultModel>.Fail(string.Format(ConstantHelper.Message.JobNotFound, jobCode, string.Join(", ", _jobs.Select(j => j.Code))));
            }
            ActorInfo actor;
            if (trigger == JobTrigger.Schedule)
            {
                string? configured = _configuration[$"{SystemUsersOptions.Section}:{nameof(SystemUsersOptions.JobUserId)}"];
                if (!Guid.TryParse(configured, out Guid jobUserId) || jobUserId == Guid.Empty)
                {
                    return Result<JobRunResultModel>.Fail(ConstantHelper.Message.JobUserMissing);
                }
                actor = ActorInfo.ForSystem(jobUserId);
            }
            else
            {
                actor = _currentActor.RequireActor();
            }

            var run = new JobRunResultModel
            {
                JobCode = job.Code,
                JobName = job.Name,
                RunId = Guid.NewGuid(),
                Trigger = trigger,
                StartedAt = _clock.Now,
            };
            // BOT-OFF-1 (GAP-BOTOFF-1): job chu kỳ chạy theo lịch – chỉ ghi nhật ký lượt có việc / lỗi + 1 dòng "vẫn chạy" mỗi IdleLogMinutes phút.
            bool periodic = Every(job) > 0 && trigger == JobTrigger.Schedule;
            if (periodic)
            {
                LastAttempt[job.Code] = run.StartedAt;
            }
            await using var runLock = await _gate.TryAcquireAsync(job.Code, cancellationToken);
            if (runLock == null)
            {
                run.RunStatus = JobRunStatus.Locked;
                run.CompletedAt = _clock.Now;
                run.Message = ConstantHelper.Message.JobAlreadyRunning;
                if (!periodic)
                {
                    await InsertLogAsync(run, actor.UserId);
                }
                Log.Warning("[Job] {JobCode} {Trigger}: đang có lần chạy khác – bỏ qua (RunId {RunId})", job.Code, trigger, run.RunId);
                return Result<JobRunResultModel>.Fail(run.Message);
            }
            run.RunStatus = JobRunStatus.Running;
            DateTime? lastLogged = periodic ? (await LastRunsAsync()).GetValueOrDefault(job.Code)?.StartedAt : null;
            if (!periodic)
            {
                await InsertLogAsync(run, actor.UserId);
            }
            Log.Write(periodic ? Serilog.Events.LogEventLevel.Debug : Serilog.Events.LogEventLevel.Information,
                "[Job] {JobCode} {Trigger} bắt đầu (RunId {RunId}, actor {Actor})", job.Code, trigger, run.RunId, actor);
            JobOutcome outcome;
            try
            {
                using (_currentActor.BeginScope(actor, $"job-{job.Code}-{run.RunId:N}"))
                {
                    outcome = await job.RunAsync(run.StartedAt, cancellationToken);
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[Job] {JobCode} lỗi (RunId {RunId})", job.Code, run.RunId);
                outcome = new JobOutcome(JobRunStatus.Failed, 0, null, ex.Message);
            }
            run.RunStatus = outcome.Status;
            run.RowsProcessed = outcome.RowsProcessed;
            run.TargetDate = outcome.TargetDate;
            run.Message = outcome.Message;
            run.CompletedAt = _clock.Now;
            if (!periodic)
            {
                await UpdateLogAsync(run, actor.UserId);
            }
            else if (run.RunStatus != JobRunStatus.Succeeded || run.RowsProcessed > 0 || lastLogged is null || run.StartedAt >= lastLogged.Value.AddMinutes(IdleLogMinutes))
            {
                await InsertLogAsync(run, actor.UserId);
            }
            if (run.RunStatus == JobRunStatus.Failed)
            {
                await NotifyFailedAsync(job, run, actor);
            }
            Log.Write(periodic && run.RunStatus == JobRunStatus.Succeeded && run.RowsProcessed == 0 ? Serilog.Events.LogEventLevel.Debug : Serilog.Events.LogEventLevel.Information,
                "[Job] {JobCode} xong: {RunStatus}, {Rows} dòng, ngày {TargetDate:dd/MM/yyyy} – {Message}", job.Code, run.RunStatus, run.RowsProcessed, run.TargetDate, run.Message);
            return run.RunStatus == JobRunStatus.Failed
                ? Result<JobRunResultModel>.Fail(string.Format(ConstantHelper.Message.JobFailed, job.Code, run.Message))
                : Result<JobRunResultModel>.Success(run, run.Message ?? ConstantHelper.Message.SaveSuccess);
        }

        // AnalyticsRefreshLog (bảng có sẵn): JobCode, RunId, StartedAt, CompletedAt, RunStatus, RowsProcessed,
        // SourceWatermark = "<trigger>|<ngày nghiệp vụ yyyy-MM-dd>", ErrorMessage = thông báo (≤ 2000 – độ dài cột).
        private Task InsertLogAsync(JobRunResultModel run, Guid actorId) => _gate.InsertLogAsync(Entry(run), actorId);

        private Task UpdateLogAsync(JobRunResultModel run, Guid actorId) => _gate.UpdateLogAsync(Entry(run), actorId);

        private static AnalyticsRunEntry Entry(JobRunResultModel run) => new()
        {
            RunId = run.RunId,
            JobCode = run.JobCode,
            StartedAt = run.StartedAt,
            CompletedAt = run.CompletedAt,
            RunStatus = run.RunStatus,
            RowsProcessed = run.RowsProcessed,
            SourceWatermark = Watermark(run),
            Message = run.Message,
        };

        private async Task<Dictionary<string, JobRunResultModel>> LastRunsAsync()
        {
            if (_jobs.Count == 0)
            {
                return [];
            }
            await using var connection = new SqlConnection(ConnectionString);
            var rows = await connection.QueryAsync<LogRow>(
                "SELECT l.JobCode, l.RunId, l.StartedAt, l.CompletedAt, l.RunStatus, l.RowsProcessed, l.SourceWatermark, l.ErrorMessage"
                + " FROM (SELECT *, ROW_NUMBER() OVER (PARTITION BY JobCode ORDER BY StartedAt DESC) AS rn"
                + "       FROM dbo.AnalyticsRefreshLog WHERE IsDeleted = 0 AND JobCode IN @Codes) AS l WHERE l.rn = 1;",
                new { Codes = _jobs.Select(j => j.Code).ToArray() });
            return rows.ToDictionary(r => r.JobCode, r => ToModel(r), StringComparer.OrdinalIgnoreCase);
        }

        private JobRunResultModel ToModel(LogRow row)
        {
            string[] mark = (row.SourceWatermark ?? string.Empty).Split('|');
            return new JobRunResultModel
            {
                JobCode = row.JobCode,
                JobName = Find(row.JobCode)?.Name ?? row.JobCode,
                RunId = row.RunId,
                Trigger = mark.ElementAtOrDefault(0) ?? string.Empty,
                TargetDate = DateTime.TryParse(mark.ElementAtOrDefault(1), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime d) ? d : null,
                RunStatus = row.RunStatus,
                StartedAt = row.StartedAt,
                CompletedAt = row.CompletedAt,
                RowsProcessed = row.RowsProcessed ?? 0,
                Message = row.ErrorMessage,
            };
        }

        private static string Watermark(JobRunResultModel run) => $"{run.Trigger}|{run.TargetDate:yyyy-MM-dd}";

        private sealed class LogRow
        {
            public string JobCode { get; set; } = string.Empty;
            public Guid RunId { get; set; }
            public DateTime StartedAt { get; set; }
            public DateTime? CompletedAt { get; set; }
            public string RunStatus { get; set; } = string.Empty;
            public long? RowsProcessed { get; set; }
            public string? SourceWatermark { get; set; }
            public string? ErrorMessage { get; set; }
        }
    }
}
