using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using AppDelicare.Services.Jobs;
using Microsoft.Extensions.Options;

namespace AppDelicare.Services.Implement.PurchasePlan
{
    /// <summary>UI-6.51 (D-137 a): lần chạy 1 (mặc định 14:00) – lập / cập nhật đề nghị mua cho phần đến hạn đặt D+1..D+7, duyệt theo rủi ro, báo nguyên liệu tới hạn chưa có đơn mua.</summary>
    public sealed class PurchasePlanJob(IPurchasePlanService service, IOptions<PurchasePlanOptions> plan) : IScheduledJob
    {
        public string Code => "PurchasePlan";
        public string Name => "Kế hoạch mua tự động (lần 1)";
        public string Description => "Tính kế hoạch mua 7 ngày, lập / cập nhật đề nghị mua cho nguyên liệu đến hạn đặt (một đề nghị / ngày cần), đúng định mức tự duyệt + lập đơn mua, vượt định mức gửi Trưởng mua hàng; báo Mua hàng nguyên liệu tới hạn chưa có đơn.";
        public string DefaultAt => plan.Value.RunTime(0);

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            if (!plan.Value.Enabled)
            {
                return new JobOutcome(JobRunStatus.Skipped, 0, now.Date, "Đã tắt (PurchasePlan:Enabled = false)");
            }
            var r = await service.RunJobAsync(true);
            return new JobOutcome(JobRunStatus.Succeeded, r.Created + r.Updated, now.Date, r.Summary);
        }
    }

    /// <summary>UI-6.51 (D-137 a): lần chạy 2 (mặc định 20:15 – sau chốt đơn 20:00, trước MrpJob 20:30): cập nhật theo đơn đã chốt; phần tăng thêm của đề nghị đã gửi duyệt → đề nghị bổ sung.</summary>
    public sealed class PurchasePlanEveningJob(IPurchasePlanService service, IOptions<PurchasePlanOptions> plan) : IScheduledJob
    {
        public string Code => "PurchasePlanEvening";
        public string Name => "Kế hoạch mua tự động (lần 2 – sau chốt đơn)";
        public string Description => "Như lần 1 sau khi chốt đơn: cập nhật đề nghị Nháp từ ngày kia trở đi (KD-1.7: đã qua giờ chốt đặt NCC 20:00 – không lập đề nghị cho ngày mai, phần thiếu của ngày mai báo Bếp trưởng + Mua hàng).";
        public string DefaultAt => plan.Value.RunTime(1);

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            if (!plan.Value.Enabled)
            {
                return new JobOutcome(JobRunStatus.Skipped, 0, now.Date, "Đã tắt (PurchasePlan:Enabled = false)");
            }
            var r = await service.RunJobAsync(false);
            return new JobOutcome(JobRunStatus.Succeeded, r.Created + r.Updated, now.Date, r.Summary);
        }
    }

    /// <summary>KD-1.7 s2 (D-165 bổ sung 2): lần chạy bổ sung (mặc định 19:30, <c>PurchasePlan:RunTimes[2]</c>) – khách tăng sau 14:00 → đề nghị / đơn mua bổ sung; nhắc Mua gửi trước 20:00; dòng đơn mua đã gửi dư ≥ ngưỡng → thẻ báo NCC giảm.</summary>
    public sealed class PurchasePlanSupplementJob(IPurchasePlanService service, IOptions<PurchasePlanOptions> plan) : IScheduledJob
    {
        public string Code => "PurchasePlanSupplement";
        public string Name => "Kế hoạch mua – bổ sung trước giờ chốt NCC";
        public string Description => "Tính lại kế hoạch mua trước giờ chốt đặt NCC (20:00): phần khách tăng thêm lập đề nghị / đơn mua bổ sung, nhắc Mua hàng gửi bổ sung trước 20:00; dòng đơn mua đã gửi đang dư từ ngưỡng trở lên → thẻ việc báo NCC giảm.";
        public string DefaultAt => plan.Value.RunTime(2);

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            if (!plan.Value.Enabled)
            {
                return new JobOutcome(JobRunStatus.Skipped, 0, now.Date, "Đã tắt (PurchasePlan:Enabled = false)");
            }
            var r = await service.RunSupplementAsync();
            return new JobOutcome(JobRunStatus.Succeeded, r.Created + r.Updated, now.Date, r.Summary + $" · đề xuất giảm {r.ListDecrease.Count} dòng");
        }
    }

    /// <summary>UI-6.51 (D-137 d) → KD-1.6 (D-165 l): giờ gửi NCC (mặc định 15:00) – nhắc Mua hàng gửi đơn mua Đã duyệt (sao chép tin + ghi đã gửi), kênh LOG chỉ giả lập; đơn sắp giao NCC chưa xác nhận → nhắc gọi NCC.</summary>
    public sealed class PurchasePlanSendJob(IPurchasePlanService service, IOptions<PurchasePlanOptions> plan) : IScheduledJob
    {
        public string Code => "PurchasePlanSend";
        public string Name => "Nhắc gửi đơn mua cho NCC";
        public string Description => "Nhắc Mua hàng gửi đơn mua đã duyệt do kế hoạch mua lập: mở đơn → sao chép tin (kèm PDF) dán Zalo / email của NCC → ghi đã gửi; kênh tự động thử (LOG) chỉ giả lập, không ghi đã gửi; đơn đã gửi sắp tới giờ giao mà NCC chưa xác nhận → nhắc gọi NCC.";
        public string DefaultAt => plan.Value.SendTime;

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            var (reminded, simulated, unconfirmed) = await service.SendDueAsync();
            return new JobOutcome(JobRunStatus.Succeeded, reminded, now.Date, $"Nhắc gửi {reminded} đơn (giả lập {simulated}) · nhắc xác nhận {unconfirmed}");
        }
    }
}

namespace AppDelicare.Services.Implement.PurchasePlan
{
    /// <summary>
    /// SCB-3.2 (D-161 f): chốt đơn mua tuần sau – chạy hằng ngày lúc giờ của <c>Purchase:WeeklyCutoff</c> (mặc định "Saturday 17:00"), chỉ làm đúng ngày chốt;
    /// đã chốt / công tắc <c>Purchase:WeeklyOrder</c> tắt → bỏ qua.
    /// </summary>
    public sealed class PurchaseWeeklyOrderJob(IPurchasePlanService service, Microsoft.Extensions.Options.IOptions<AppDelicare.Model.Option.BusinessRulesOptions> rules) : IScheduledJob
    {
        public string Code => "PurchaseWeeklyOrder";
        public string Name => "Chốt đơn mua tuần";
        public string Description => "Đúng giờ chốt đơn tuần (mặc định 17:00 Thứ 7): tính nhu cầu tuần sau theo thực đơn + lịch tuần đã chốt Thứ 6 (điểm chưa đăng ký dùng dự báo), trừ tồn Kho + kho bảo quản, lập đơn mua theo nhà cung cấp × ngày giao gom số đơn tuần; trong tuần job ngày chỉ lập đơn phát sinh cho phần chênh. Tắt công tắc đơn tuần → bỏ qua.";
        public string DefaultAt
        {
            get
            {
                var parts = (rules.Value.Purchase?.WeeklyCutoff ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                return parts.Length == 2 ? parts[1] : "17:00";
            }
        }

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            var (done, summary) = await service.LockWeekJobAsync();
            return new JobOutcome(done ? JobRunStatus.Succeeded : JobRunStatus.Skipped, done ? 1 : 0, now.Date, summary);
        }
    }
}
