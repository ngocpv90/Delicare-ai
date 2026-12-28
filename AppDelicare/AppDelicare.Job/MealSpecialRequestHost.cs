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
    /// DLM-6 (D-230 p): mỗi <c>BusinessRules:DishPortion:ExpireCheckMinutes</c> phút – yêu cầu riêng của khách chờ duyệt quá 20:00 hôm trước ngày giao → Hết hạn;
    /// sang ngày mới → ghi định lượng đang hiệu lực vào hồ sơ món (bản công thức áp dụng từ ngày sau). Công tắc tắt → không làm gì. Chạy lại = 0 thay đổi.
    /// </summary>
    public sealed class MealSpecialRequestHost(IServiceProvider services, IConfiguration configuration, IOptionsMonitor<BusinessRulesOptions> rules) : BackgroundService
    {
        private DateTime _synced;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!Guid.TryParse(configuration[$"{SystemUsersOptions.Section}:{nameof(SystemUsersOptions.JobUserId)}"], out Guid jobUser) || jobUser == Guid.Empty)
            {
                Log.Warning("[MealSpecialRequest] thiếu SystemUsers:JobUserId – không quét yêu cầu quá hạn");
                return;
            }
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    if (rules.CurrentValue.DishPortion.Enabled)
                    {
                        await using var scope = services.CreateAsyncScope();
                        using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(jobUser), "meal-special-request"))
                        {
                            var sr = scope.ServiceProvider.GetRequiredService<IMealSpecialRequestService>();
                            var expired = await sr.ExpireAsync();
                            await sr.NotifyExpiredAsync(expired); // YCD-3: báo Kinh doanh yêu cầu đã hết hạn
                            DateTime today = scope.ServiceProvider.GetRequiredService<IClock>().Today;
                            int sizes = _synced == today ? 0 : await scope.ServiceProvider.GetRequiredService<IRecipeService>().SyncServingSizesAsync();
                            _synced = today;
                            if (expired.Count + sizes > 0)
                            {
                                Log.Information("[MealSpecialRequest] hết hạn {Expired} yêu cầu, đổi định lượng hồ sơ {Sizes} món", expired.Count, sizes);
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
                    Log.Error(ex, "[MealSpecialRequest] vòng lỗi");
                }
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(Math.Clamp(rules.CurrentValue.DishPortion.ExpireCheckMinutes, 1, 60)), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}
