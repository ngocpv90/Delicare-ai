using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHT (D-228 – anh chốt 2026-12-26): luật chung của Kế hoạch tuần, dùng ở MenuService / OrderService / WeekPlanService / job.
    /// Mọi luật chỉ có hiệu lực khi <c>BusinessRules:WeekPlan:Enabled</c> = true; tắt → trả null / false (chạy y như trước).
    /// </summary>
    public static class WeekPlanRules
    {
        /// <summary>Loại duyệt thực đơn chung tuần hai cấp (COO → Tổng giám đốc) – BusinessId = Menu.Id.</summary>
        public const string MenuBusinessType = "MENU_WEEK";
        /// <summary>Loại duyệt kế hoạch tuần (bước 4) – BusinessId = Menu.Id của thực đơn chung tuần.</summary>
        public const string PlanBusinessType = "WEEK_PLAN";
        /// <summary>Màn Kế hoạch tuần.</summary>
        public const string ScreenId = "week-plan";
        /// <summary>D-228 (l): mục quyền xem doanh thu, lãi lỗ ở Kế hoạch tuần và tab Giá vốn &amp; biên (ẩn khỏi thanh bên, giữ quyền).</summary>
        public const string MoneyScreenId = "week-plan-money";

        public static bool On(BusinessRulesOptions rules) => rules.WeekPlan.Enabled;

        /// <summary>
        /// Thực đơn chung của tuần (EffectiveFrom = thứ Hai). KHT-FIX-1: chọn cùng thứ tự với danh sách Thực đơn tuần (MenuService.WeekPicksAsync) –
        /// bản Đã công bố trước, rồi Hết hiệu lực, rồi bản tạo sau cùng – để danh sách, chi tiết Kế hoạch tuần và màn Thực đơn tuần cùng một thực đơn
        /// (trước đây lấy bản tạo sau cùng: tuần có bản nháp mới cạnh bản đã công bố thì chi tiết báo "Đang lập", danh sách báo đã công bố).
        /// </summary>
        /// <param name="past">Tuần đã qua. KHT-FIX-3: tuần chưa qua thì bản Hết hiệu lực đứng sau cùng – đúng như WeekPicksAsync (trước đây lấy nhầm thực đơn ngày đã hết hạn).</param>
        public static Task<Menu?> CommonMenuAsync(DatabaseContext db, DateTime monday, bool past = false)
        {
            int expired = past ? 1 : 3;
            // Thực đơn bắt đầu trong tuần (danh sách Thực đơn tuần nhóm theo thứ Hai của EffectiveFrom) – bản bắt đầu đúng thứ Hai trước.
            DateTime from = monday.Date, to = monday.Date.AddDays(7);
            return db.Menu.AsNoTracking().Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common && m.EffectiveFrom >= from && m.EffectiveFrom < to)
                .OrderByDescending(m => m.EffectiveFrom == from)
                .ThenBy(m => m.Status == MenuStatus.Published ? 0 : m.Status == MenuStatus.Expired ? expired : 2).ThenByDescending(m => m.CreatedDate).FirstOrDefaultAsync();
        }

        /// <summary>
        /// KHT-FIX-1.3 (D-228 u): MỘT hạn bước 1 (lập, trả lại sửa, chờ duyệt thực đơn) = hết ngày Thứ Tư tuần trước (23:59:59) –
        /// dùng chung danh sách, chi tiết, Việc của tôi (hạn yêu cầu duyệt MENU_WEEK) và tin nhắc. Hiện "T4 dd/MM" không giờ; trong ngày Thứ Tư chưa quá hạn.
        /// Chỉ dùng khi bật công tắc – tắt thì màn cũ / nhắc cũ giữ hạn cũ.
        /// </summary>
        public static DateTime MenuDueAt(DateTime monday) => monday.Date.AddDays(-4).AddSeconds(-1);

        /// <summary>Thực đơn đã công bố (gồm Hết hiệu lực – tuần đã qua).</summary>
        public static bool Published(Menu? menu) => menu?.Status is MenuStatus.Published or MenuStatus.Expired;

        /// <summary>Yêu cầu duyệt đang mở (Chờ duyệt / Đang duyệt) của một loại cho một bản ghi.</summary>
        public static Task<ApprovalRequest?> OpenRequestAsync(DatabaseContext db, string businessType, Guid businessId)
            => db.ApprovalRequest.AsNoTracking()
                .Where(a => !a.IsDeleted && a.BusinessType == businessType && a.BusinessId == businessId && ApprovalRequestService.OpenStatuses.Contains(a.RequestStatus))
                .OrderByDescending(a => a.RequestedAt).FirstOrDefaultAsync();

        /// <summary>Yêu cầu đã duyệt gần nhất của một loại cho một bản ghi (bản đã duyệt để so sánh – D-228 h).</summary>
        public static Task<ApprovalRequest?> LastApprovedAsync(DatabaseContext db, string businessType, Guid businessId)
            => db.ApprovalRequest.AsNoTracking()
                .Where(a => !a.IsDeleted && a.BusinessType == businessType && a.BusinessId == businessId && a.RequestStatus == ApprovalRequestService.Approved)
                .OrderByDescending(a => a.CompletedAt).FirstOrDefaultAsync();

        /// <summary>KHT-6 (D-228): tóm tắt hộp duyệt cho thực đơn / kế hoạch tuần – mở thẳng Kế hoạch tuần đúng tuần + bước.</summary>
        public static async Task<AppDelicare.Model.Model.ApprovalSummaryModel?> SummaryAsync(DatabaseContext db, Guid menuId, bool plan, AppDelicare.Services.Interface.ApprovalSummaryContext ctx)
        {
            var from = await db.Menu.AsNoTracking().Where(m => m.Id == menuId).Select(m => new { m.EffectiveFrom, m.Code }).FirstOrDefaultAsync();
            if (from?.EffectiveFrom is not { } f)
            {
                return null;
            }
            DateTime monday = OrderService.MondayOf(f);
            string? proposalText = null;
            if (plan && !string.IsNullOrWhiteSpace(ctx.ProposalJson))
            {
                try
                {
                    var p = Newtonsoft.Json.Linq.JObject.Parse(ctx.ProposalJson);
                    proposalText = $"{(decimal?)p["Portions"] ?? 0:#,0} suất · {(int?)p["ConfirmedPoints"] ?? 0}/{(int?)p["Points"] ?? 0} điểm giao đã chốt";
                }
                catch (Newtonsoft.Json.JsonException)
                {
                    proposalText = null;
                }
            }
            return new AppDelicare.Model.Model.ApprovalSummaryModel
            {
                Title = (plan ? "Kế hoạch tuần " : "Thực đơn tuần ") + $"{monday:dd/MM} – {monday.AddDays(6):dd/MM}",
                TypeName = plan ? "kế hoạch tuần" : "thực đơn tuần", ModuleName = "Kế hoạch kinh doanh", DocumentNo = from.Code,
                MainValue = proposalText, Reason = ctx.StepCount > 1 ? $"Cấp {ctx.StepNo}/{ctx.StepCount}" : null,
                OpenLink = $"{ScreenId}?week={monday:yyyy-MM-dd}&step={(plan ? 4 : 1)}",
            };
        }

        /// <summary>D-228 (l): người đang thao tác xem được doanh thu / lãi lỗ (quyền <see cref="MoneyScreenId"/>; job hệ thống luôn được).</summary>
        public static async Task<bool> CanSeeMoneyAsync(IServiceProvider services)
        {
            var actor = (services.GetService(typeof(AppDelicare.Data.Share.ICurrentActor)) as AppDelicare.Data.Share.ICurrentActor)?.Actor;
            if (actor == null)
            {
                return false;
            }
            if (actor.Type == AppDelicare.Data.Share.ActorType.System)
            {
                return true;
            }
            if (services.GetService(typeof(AppDelicare.Services.Interface.IPermissionService)) is not AppDelicare.Services.Interface.IPermissionService perm)
            {
                return false;
            }
            var p = await perm.GetAsync(actor.UserId);
            return perm.IsAllowed(p, MoneyScreenId, AppDelicare.Services.Interface.PermissionAction.View);
        }

        /// <summary>D-228 (l): bỏ doanh thu, lãi, FC% (suy ra được lãi) khỏi kết quả Giá vốn &amp; biên – giữ số suất, tiền nguyên liệu.</summary>
        public static void StripMoney(AppDelicare.Model.Model.MenuWeekMarginModel model)
        {
            model.MoneyHidden = true;
            model.Revenue = 0;
            model.MarginPct = null;
            model.FcPct = null;
            foreach (var r in model.ListBySet.Concat(model.ListByCustomer))
            {
                r.Revenue = 0;
                r.MarginPct = null;
                r.FcPct = null;
                r.FcOver = false;
            }
        }

        /// <summary>
        /// KHT-4 (D-228 d, e): gửi khách, tải phiếu gửi khách, đổi / thêm menu của khách – chỉ khi thực đơn chung tuần đã công bố.
        /// Trả câu báo khi bị chặn; null = làm được (hoặc công tắc tắt).
        /// </summary>
        public static async Task<string?> CustomerMenuBlockAsync(DatabaseContext db, BusinessRulesOptions rules, DateTime monday, string action)
        {
            if (!On(rules))
            {
                return null;
            }
            var menu = await CommonMenuAsync(db, monday);
            return Published(menu) ? null
                : string.Format(ConstantHelper.Message.WeekPlanMenuNotPublished, action, monday.ToString("dd/MM"), monday.AddDays(6).ToString("dd/MM"));
        }

        /// <summary>
        /// KHT-5 (D-228 – trong lúc chờ duyệt kế hoạch): khóa lệnh sửa của Kinh doanh trên kế hoạch tuần. Không dùng ở đường khách trả lời / Đơn hàng theo ngày.
        /// </summary>
        public static async Task<string?> SalesEditBlockAsync(DatabaseContext db, BusinessRulesOptions rules, DateTime monday)
        {
            if (!On(rules))
            {
                return null;
            }
            var menu = await CommonMenuAsync(db, monday);
            if (menu == null || await OpenRequestAsync(db, PlanBusinessType, menu.Id) is not { } open)
            {
                return null;
            }
            return string.Format(ConstantHelper.Message.WeekPlanPendingLocked, monday.ToString("dd/MM"), open.RequestNo);
        }
    }
}
