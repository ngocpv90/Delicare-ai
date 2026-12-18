using System.Globalization;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using AppDelicare.Services.Jobs;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement.Approval
{
    /// <summary>
    /// FIX-E2E-1.2 (D-163 b – N1): mốc nghiệp vụ của 1 yêu cầu duyệt (cấu hình <c>BusinessRules:ApprovalMilestone</c>). Mốc = hạn duyệt; quá mốc thì
    /// yêu cầu không duyệt được nữa và job chuyển Hết hạn. Loại không khai trong <see cref="ApprovalMilestoneOptions.Types"/> → null (hạn theo giờ như cũ).
    /// Chỉ ĐỌC dữ liệu có sẵn (ngày ăn, ngày cần, ngày hiệu lực) – không thêm cột.
    /// </summary>
    public static class ApprovalMilestones
    {
        public const string CookStart = "COOK_START";
        public const string SupplierSend = "SUPPLIER_SEND";
        public const string EffectiveDate = "EFFECTIVE_DATE";
        public const string MenuLock = "MENU_LOCK";
        /// <summary>KD-1.1 (D-165 e): hết ngày D-1 (= 00:00 ngày ăn D) – sửa đơn sau giờ chốt hết hạn lúc 23:59:59 D-1.</summary>
        public const string MealDayStart = "MEAL_DAY_START";

        /// <summary>Loại mốc của BusinessType (null = không có mốc / tắt).</summary>
        public static string? KindOf(BusinessRulesOptions rules, string? businessType)
            => rules.ApprovalMilestone is { Enabled: true } m && businessType != null && m.Types.TryGetValue(businessType, out var kind) && !string.IsNullOrWhiteSpace(kind)
                ? kind.Trim().ToUpperInvariant() : null;

        /// <summary>Giờ bắt đầu nấu của 1 ngày ăn / ngày sản xuất.</summary>
        public static DateTime CookStartOf(BusinessRulesOptions rules, DateTime day)
            => day.Date + JobSchedule.ParseAt(rules.ApprovalMilestone.CookStartTime, "05:00");

        /// <summary>
        /// Mốc của chứng từ tính tại thời điểm gửi <paramref name="from"/>; null khi loại không có mốc / thiếu ngày nghiệp vụ. Chỉ COOK_START có thể trả mốc đã qua
        /// (bữa đã bắt đầu nấu → engine chặn gửi); loại khác đã qua mốc lúc gửi thì lùi mốc hoặc trả null.
        /// </summary>
        public static async Task<DateTime?> ResolveAsync(DatabaseContext db, BusinessRulesOptions rules, string? businessType, Guid businessId, DateTime from)
        {
            string? kind = KindOf(rules, businessType);
            if (kind == null)
            {
                return null;
            }
            var m = rules.ApprovalMilestone;
            switch (kind)
            {
                case CookStart:
                    DateTime? meal = businessType == MenuChangeStatus.BusinessType
                        ? await db.MenuChangeRequest.AsNoTracking().Where(x => x.Id == businessId).Select(x => (DateTime?)x.MealDate).FirstOrDefaultAsync()
                        : await db.Order.AsNoTracking().Where(x => x.Id == businessId).Select(x => (DateTime?)x.MealDate).FirstOrDefaultAsync();
                    return meal is { } d ? CookStartOf(rules, d) : null;
                case MealDayStart:
                    DateTime? mealDay = await db.Order.AsNoTracking().Where(x => x.Id == businessId).Select(x => (DateTime?)x.MealDate).FirstOrDefaultAsync();
                    // DKT-LATE-2: đơn phát sinh gửi trong chính ngày ăn (đã qua 00:00 D) → hạn = hết ngày ăn.
                    return mealDay is not { } md ? null
                        : AppDelicare.Model.Helper.OrderChangeWindow.ClosedAt(md) > from ? AppDelicare.Model.Helper.OrderChangeWindow.ClosedAt(md)
                        : md.Date.AddDays(1) > from ? md.Date.AddDays(1) : null;
                case SupplierSend:
                    // KD-1.7 s3 (D-165 bổ sung 2): đề nghị mua / đơn mua – hạn = giờ chốt đặt NCC (SupplierSendTime, mặc định 20:00) ngày trước ngày cần / ngày giao.
                    // Gửi sau mốc (đề nghị gấp lập tay) → mốc lùi về 00:00 ngày cần; ngày cần đã tới → không mốc (hạn theo giờ).
                    DateTime? need = businessType == PurchaseOrderStatus.BusinessType
                        ? await db.PurchaseOrder.AsNoTracking().Where(x => x.Id == businessId).Select(x => x.ExpectedDeliveryDate ?? x.ExpectedDate).FirstOrDefaultAsync()
                        : await db.PurchaseRequest.AsNoTracking().Where(x => x.Id == businessId).Select(x => x.RequiredDate).FirstOrDefaultAsync();
                    if (need is not { } n)
                    {
                        return null;
                    }
                    DateTime send = n.Date.AddDays(-Math.Max(0, m.SupplierLeadDays)) + JobSchedule.ParseAt(m.SupplierSendTime, "20:00");
                    return send > from ? send : n.Date > from ? n.Date : null;
                case EffectiveDate:
                    // Hợp đồng gửi duyệt khi đã tới / qua ngày hiệu lực (ghi lùi ngày) → không mốc (hạn theo giờ).
                    DateTime? eff = await db.Contract.AsNoTracking().Where(x => x.Id == businessId).Select(x => (DateTime?)x.EffectiveFrom).FirstOrDefaultAsync();
                    return eff is { } e && e.Date > from ? e.Date : null;
                case MenuLock:
                    return rules.Menu is { WeeklyLockEnabled: true } lk ? NextWeekly(lk.WeeklyLockTime, from) : null;
                default:
                    return null;
            }
        }

        /// <summary>"Friday 17:00" → lần kế tiếp sau <paramref name="from"/>; sai định dạng → null.</summary>
        public static DateTime? NextWeekly(string? spec, DateTime from)
        {
            var parts = (spec ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2 || !Enum.TryParse(parts[0], true, out DayOfWeek dow) || !JobSchedule.TryParse(parts[1], out TimeSpan at))
            {
                return null;
            }
            DateTime slot = from.Date.AddDays(((int)dow - (int)from.DayOfWeek + 7) % 7) + at;
            return slot > from ? slot : slot.AddDays(7);
        }

        /// <summary>Mô tả mốc cho thông báo ("giờ bắt đầu nấu 05:00 10/12/2026").</summary>
        public static string Describe(string? kind, DateTime at) => kind == MealDayStart
            ? "hạn sửa sau giờ chốt 23:59 " + at.AddDays(-1).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
            : (kind switch
        {
            CookStart => "giờ bắt đầu nấu ",
            SupplierSend => "giờ chốt đặt nhà cung cấp ",
            EffectiveDate => "ngày hiệu lực ",
            MenuLock => "giờ khóa thực đơn ",
            _ => string.Empty,
        }) + at.ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture);
    }
}
