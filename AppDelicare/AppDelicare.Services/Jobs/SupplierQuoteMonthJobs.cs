using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.Extensions.Options;

namespace AppDelicare.Services.Jobs
{
    /// <summary>
    /// SCB-3.3 (D-161 g): 09:00 ngày <c>Purchase:MonthlyQuoteReminderDay</c> (mặc định 25) – nhắc Thu mua xin NCC báo giá tháng sau (nhập Excel theo NCC có sẵn);
    /// ngày cuối tháng mà bảng giá tháng sau chưa chốt → nhắc chốt. Chỉ chạy khi bật đơn mua tuần (<c>Purchase:WeeklyOrder</c>).
    /// </summary>
    public sealed class SupplierQuoteMonthReminderJob(IUnitOfWork unitOfWork, INotificationService notifications, IOptions<BusinessRulesOptions> rules) : IScheduledJob
    {
        private static readonly string[] Menus = ["#/scm-supplier-material"];

        public string Code => "SupplierQuoteMonthReminder";
        public string Name => "Nhắc báo giá tháng nhà cung cấp";
        public string Description => "Ngày nhắc báo giá (mặc định 25): nhắc Thu mua xin NCC báo giá tháng sau, nhập Excel theo NCC, so tháng trước; ngày cuối tháng bảng giá tháng sau chưa chốt → nhắc chốt. Tắt đơn mua tuần → bỏ qua.";
        public string DefaultAt => "09:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            var p = rules.Value.Purchase;
            DateTime today = now.Date, next = SupplierPriceMonth.MonthOf(today).AddMonths(1);
            if (p?.WeeklyOrder != true)
            {
                return new JobOutcome(JobRunStatus.Skipped, 0, next, "Đơn mua tuần đang tắt");
            }
            bool remindDay = p.MonthlyQuoteReminderDay > 0 && today.Day == Math.Min(p.MonthlyQuoteReminderDay, DateTime.DaysInMonth(today.Year, today.Month));
            bool lastDay = today.AddDays(1).Month != today.Month;
            if (!remindDay && !lastDay)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, next, "Không phải ngày nhắc báo giá tháng");
            }
            var db = unitOfWork.DbContext;
            if (await SupplierPriceMonth.IsLockedAsync(db, next))
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, next, $"Bảng giá {SupplierPriceMonth.Label(next)} đã chốt");
            }
            string label = SupplierPriceMonth.Label(next);
            int sent = await BusinessNotifier.ToMenusAsync(notifications, db, NotificationCatalog.PurchaseSendFailed, Menus, new
            {
                title = remindDay ? $"📋 Xin NCC báo giá {label}" : $"⏰ Hôm nay hết tháng – bảng giá {label} chưa chốt",
                detail = remindDay ? "Gửi mẫu báo giá Excel cho từng NCC (trang Nhà cung cấp › tab Bảng giá › Mẫu báo giá), nhập lại khi NCC gửi (Nhập báo giá Excel), so tháng trước rồi Chốt bảng giá tháng – đơn mua tuần dùng giá đã chốt."
                    : "Mở Nhà cung cấp › Báo giá tháng: so tháng trước, xử lý mặt hàng thiếu giá rồi Chốt bảng giá tháng.",
                lines = new List<string>(),
                link = "#/scm-supplier?tab=month", // PM-2 (D-183 g): mở hộp Báo giá tháng trên danh sách Nhà cung cấp; người nhận vẫn theo quyền #/scm-supplier-material (tab ẩn, giữ quyền)
            }, $"SUPPLIER_QUOTE_MONTH:{SupplierPriceMonth.Key(next)}:{today:yyyyMMdd}", requireAdd: true);
            return new JobOutcome(JobRunStatus.Succeeded, sent, next, $"Nhắc báo giá {label} – {sent} tin");
        }
    }
}
