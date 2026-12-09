using AppDelicare.Data.Interface;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;
using AppDelicare.Services.Implement.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Services.Implement.Approval
{
    /// <summary>
    /// BE2.2 – thêm / sửa đơn sau giờ chốt (BusinessType ORDER_CHANGE_AFTER_CUTOFF, BUSINESS_RULES §2 "chỉ ghi khi đã được duyệt").
    /// Quyền duyệt = mục menu <c>#/wf-inbox?type=crm-order</c> "Phê duyệt › Đơn đặt suất ăn" (dùng chung với lệch suất ORDER_DEVIATION – không thêm mục menu, PROPOSED D-51).
    /// Engine 1 cấp T12; BE2.3 có thể chuyển nhiều cấp (handler không đổi). Đề xuất (số suất mới / dòng mới) lưu trong PayloadJson.proposal.
    /// </summary>
    public class OrderChangeAfterCutoffApprovalHandler(IUnitOfWork unitOfWork, IOrderService orderService, IServiceProvider serviceProvider) : IApprovalHandler
    {
        /// <summary>KD-1.7 s6: duyệt khi thiếu nguyên liệu → Bếp trưởng (công thức / thay thế) + Mua hàng (kế hoạch mua) – không lập đề nghị NCC.</summary>
        private static readonly string[] ShortMenus = ["#/menu-recipe", "#/scm-requirement"];
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IOrderService _orderService = orderService;

        public string BusinessType => OrderStatus.ChangeAfterCutoffBusinessType;

        public string ScreenId => "crm-order";

        public Task<string?> BuildPayloadAsync(Guid businessId) => _orderService.BuildChangeAfterCutoffStateAsync(businessId);

        public async Task<string?> DescribeAsync(Guid businessId)
        {
            var row = await (from o in _unitOfWork.OrderRepository.GetAll()
                             join c in _unitOfWork.CustomerRepository.GetAll() on o.CustomerId equals c.Id
                             where o.Id == businessId
                             select new { Number = o.OrderNumber ?? o.OrderNo, o.MealDate, o.Status, c.Name }).FirstOrDefaultAsync();
            return row == null ? null
                : $"{(row.Status == OrderStatus.Draft ? "Thêm" : "Sửa")} đơn sau giờ chốt {row.Number} – {row.Name} – ngày ăn {row.MealDate:dd/MM/yyyy}";
        }

        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note) => _orderService.ApplyChangeAfterCutoffAsync(businessId, null, note);

        public async Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note, string? proposalJson)
        {
            var impact = await ImpactAsync(businessId, proposalJson);
            string? error = await _orderService.ApplyChangeAfterCutoffAsync(businessId, proposalJson, note);
            if (error == null && impact is { Sufficient: false })
            {
                var o = await _unitOfWork.DbContext.Order.AsNoTracking().Where(x => x.Id == businessId).Select(x => new { No = x.OrderNumber ?? x.OrderNo, x.MealDate }).FirstOrDefaultAsync();
                await BusinessNotifier.ToMenusAsync(serviceProvider.GetRequiredService<INotificationService>(), _unitOfWork.DbContext, NotificationCatalog.ShortageMrp, ShortMenus, new
                {
                    title = $"Đã duyệt sửa đơn {o?.No} sau giờ chốt – thiếu nguyên liệu ngày {o?.MealDate:dd/MM}",
                    detail = "Không đặt NCC sau 20:00 – Bếp trưởng xử lý thay thế / điều chỉnh, Mua hàng mua bổ sung ngoài nếu cần",
                    lines = impact.ListShort.Take(10).Select(x => "⚠️ " + x).ToList(),
                }, $"{NotificationCatalog.ShortageMrp}:CHANGE:{businessId:N}", requireAdd: true);
            }
            return error;
        }

        /// <summary>KD-1.7 s6: chỉ tính cho ngày ăn chưa qua (đơn cũ không cần).</summary>
        private async Task<AppDelicare.Model.Model.OrderChangeImpactModel?> ImpactAsync(Guid businessId, string? proposalJson)
        {
            var today = serviceProvider.GetRequiredService<AppDelicare.Data.Share.IClock>().Today;
            bool future = await _unitOfWork.DbContext.Order.AsNoTracking().AnyAsync(o => o.Id == businessId && o.MealDate >= today);
            return future ? await serviceProvider.GetRequiredService<IMaterialRequirementService>().OrderChangeImpactAsync(businessId, proposalJson) : null;
        }

        public Task<string?> RejectAsync(Guid businessId, Guid actorUserId, string note) => _orderService.RejectChangeAfterCutoffAsync(businessId, note);

        /// <summary>APR-1.2 (D-81 e): khuôn tóm tắt chung – ApprovalSummaries.</summary>
        /// <remarks>KD-1.7 s6: thêm dòng "Nguyên liệu: Đủ từ tồn / Thiếu …" (+ cờ cảnh báo khi thiếu).</remarks>
        public async Task<AppDelicare.Model.Model.ApprovalSummaryModel?> GetSummaryAsync(Guid businessId, ApprovalSummaryContext ctx)
        {
            var s = await ApprovalSummaries.OrderChangeAsync(businessId, ctx, true);
            if (s == null)
            {
                return s;
            }
            var impact = await ImpactAsync(businessId, ctx.ProposalJson);
            if (impact != null)
            {
                s.Info.Add(new AppDelicare.Model.Model.ApprovalInfoModel { Label = "Nguyên liệu", Value = impact.Text });
                if (!impact.Sufficient)
                {
                    s.Flags.Add(new AppDelicare.Model.Model.ApprovalFlagModel { Text = "Thiếu nguyên liệu – không đặt NCC sau giờ chốt; duyệt sẽ báo Bếp trưởng + Mua hàng", Severity = "warn" });
                }
            }
            return s;
        }
    }
}
