using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Agent;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Job
{
    /// <summary>
    /// AI-29.6 (D-216 i): tệp người dùng tải lên Trợ lý phân tích tệp tự xóa sau <c>Agent:Files:RetentionDays</c> ngày (mặc định 7) – gồm tệp gốc, bản đánh dấu
    /// và bản tóm tắt. Quét khi khởi động rồi mỗi <c>Agent:Files:PurgeHours</c> giờ (mặc định 6). Chỉ xóa trong thư mục <c>DocumentStorage:RootPath/assistant-files</c>
    /// (volume dùng chung với api / toolgateway). Không chạm DB. Lỗi 1 vòng chỉ ghi log; chạy lại = 0 việc.
    /// </summary>
    public sealed class AssistantFilePurgeHost(AssistantFileStore store, IOptionsMonitor<AgentOptions> options) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            Log.Information("[AssistantFilePurge] bắt đầu – giữ {Days} ngày, quét mỗi {Hours} giờ", options.CurrentValue.Files.RetentionDays, Hours());
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    int n = store.Purge();
                    if (n > 0)
                    {
                        Log.Information("[AssistantFilePurge] đã xóa {Count} tệp quá hạn", n);
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "[AssistantFilePurge] vòng lỗi");
                }
                try
                {
                    await Task.Delay(TimeSpan.FromHours(Hours()), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        private int Hours() => Math.Clamp(options.CurrentValue.Files.PurgeHours, 1, 24);
    }
}
