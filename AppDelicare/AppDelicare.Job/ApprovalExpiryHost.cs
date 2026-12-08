using AppDelicare.Data.Share;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Job
{
    /// <summary>
    /// FIX-E2E-1.2 (D-163 b – N1): mỗi <c>BusinessRules:ApprovalMilestone:CheckMinutes</c> phút (mặc định 60) – yêu cầu duyệt quá mốc nghiệp vụ → Hết hạn
    /// (<see cref="IApprovalRequestService.ExpireByMilestoneAsync"/>) + đơn khách lẻ Mới quá ngày nhận → Hết hạn (<see cref="IRetailOrderService.ExpireUnconfirmedAsync"/>).
    /// Chạy ngay khi khởi động (bù lúc máy tắt), dưới tài khoản <c>SystemUsers:JobUserId</c>; lỗi 1 vòng chỉ ghi log. Chạy lại = 0 thay đổi.
    /// </summary>
    public sealed class ApprovalExpiryHost(IServiceProvider services, IConfiguration configuration, IOptionsMonitor<BusinessRulesOptions> rules) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!Guid.TryParse(configuration[$"{SystemUsersOptions.Section}:{nameof(SystemUsersOptions.JobUserId)}"], out Guid jobUser) || jobUser == Guid.Empty)
            {
                Log.Warning("[ApprovalExpiry] thiếu SystemUsers:JobUserId – không quét hết hạn duyệt");
                return;
            }
            Log.Information("[ApprovalExpiry] bắt đầu – mỗi {Minutes} phút", Minutes());
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await using var scope = services.CreateAsyncScope();
                    using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(jobUser), "approval-expiry"))
                    {
                        var r = await scope.ServiceProvider.GetRequiredService<IApprovalRequestService>().ExpireByMilestoneAsync();
                        var retail = await scope.ServiceProvider.GetRequiredService<IRetailOrderService>().ExpireUnconfirmedAsync();
                        if (r.Expired + r.Rescheduled + retail.Count > 0)
                        {
                            Log.Information("[ApprovalExpiry] hết hạn {Expired} yêu cầu duyệt, cập nhật hạn {Rescheduled}, hết hạn {Retail} đơn khách lẻ: {List}",
                                r.Expired, r.Rescheduled, retail.Count, string.Join(", ", r.ListNumber.Concat(retail)));
                        }
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "[ApprovalExpiry] vòng lỗi");
                }
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(Minutes()), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        private int Minutes() => Math.Clamp(rules.CurrentValue.ApprovalMilestone.CheckMinutes, 5, 24 * 60);
    }
}
