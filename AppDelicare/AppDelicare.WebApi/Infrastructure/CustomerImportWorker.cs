using AppDelicare.Data.Share;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using Serilog;

namespace AppDelicare.WebApi.Infrastructure
{
    /// <summary>
    /// CUST-1.B (D-205 k) – Q3 anh duyệt 18/12, MẪU MỚI: hàng đợi nền nhỏ trong WebApi (BackgroundService + Channel) cho lần nhập khách &gt; BackgroundThreshold.
    /// Tiến độ giữ trong bộ nhớ (CustomerImportStore) – mất khi API khởi động lại (lịch sử đã xong vẫn còn ở AuditChange). Người thao tác = người tải file.
    /// </summary>
    public sealed class CustomerImportWorker(CustomerImportStore store, IServiceScopeFactory scopes) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await foreach (var id in store.Queue.Reader.ReadAllAsync(stoppingToken))
                {
                    var job = store.Get(id);
                    if (job == null) continue;
                    try
                    {
                        using var scope = scopes.CreateScope();
                        var actor = scope.ServiceProvider.GetRequiredService<ICurrentActor>();
                        using (actor.BeginScope(ActorInfo.ForUser(job.UserId)))
                        {
                            await scope.ServiceProvider.GetRequiredService<IMasterDataImportService>().RunCustomerImport(job);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Error(string.Concat("[", GetType().Name, "]", " ", id, ": ", ex.ToString()));
                        job.Status = "Failed";
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
        }
    }
}
