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
    /// PUSH-1 (D-208 f): mỗi <c>Firebase:PushIntervalSeconds</c> giây (mặc định 20) đẩy tin Queued kênh WEB ra điện thoại
    /// (<see cref="IWebPushService.DispatchAsync"/>). Chưa có khóa Firebase → vòng chạy rỗng (đọc lại cấu hình mỗi vòng).
    /// Chạy dưới tài khoản <c>SystemUsers:JobUserId</c>; lỗi 1 vòng chỉ ghi log.
    /// </summary>
    public sealed class WebPushHost(IServiceProvider services, IConfiguration configuration, IOptionsMonitor<FirebaseOptions> options) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!Guid.TryParse(configuration[$"{SystemUsersOptions.Section}:{nameof(SystemUsersOptions.JobUserId)}"], out Guid jobUser) || jobUser == Guid.Empty)
            {
                Log.Warning("[WebPush] thiếu SystemUsers:JobUserId – không đẩy thông báo");
                return;
            }
            Log.Information("[WebPush] bắt đầu – mỗi {Seconds} giây, khóa Firebase {State}", Seconds(), options.CurrentValue.SendReady ? "đã có" : "CHƯA có (không đẩy)");
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    if (options.CurrentValue.SendReady)
                    {
                        await using var scope = services.CreateAsyncScope();
                        using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(jobUser), "web-push"))
                        {
                            var r = await scope.ServiceProvider.GetRequiredService<IWebPushService>().DispatchAsync(stoppingToken);
                            if (r.Sent + r.Failed + r.RevokedDevices + r.BoxOnly > 0)
                            {
                                Log.Information("[WebPush] đẩy {Sent} tin, lỗi {Failed}, chỉ vào hộp {Box}, thu hồi {Revoked} máy, đang chờ {Waiting}", r.Sent, r.Failed, r.BoxOnly, r.RevokedDevices, r.Waiting);
                            }
                        }
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "[WebPush] vòng lỗi");
                }
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(Seconds()), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        private int Seconds() => Math.Clamp(options.CurrentValue.PushIntervalSeconds, 5, 600);
    }
}
