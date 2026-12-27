using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Microsoft.Extensions.Options;

namespace AppDelicare.Services.Implement.Approval
{
    /// <summary>
    /// KHT-2 (D-228 c – anh chốt 2026-12-26): thực đơn chung tuần duyệt hai cấp – cấp 1 COO (<c>#/wf-inbox?type=week-plan-menu-l1</c>),
    /// cấp 2 Tổng giám đốc (<c>…week-plan-menu-l2</c>) duyệt xong mới công bố (giữ mọi kiểm của Duyệt &amp; công bố). Chỉ tạo khi bật <c>BusinessRules:WeekPlan:Enabled</c>.
    /// Một người không duyệt cả hai cấp (kể cả quản trị viên); nhóm duyệt thay Tổng giám đốc theo D-228 (o) – mặc định trống.
    /// </summary>
    public class MenuWeekApprovalHandler(IMenuService menuService, IOptions<BusinessRulesOptions> rules) : IApprovalHandler
    {
        private readonly IMenuService _menus = menuService;
        private readonly WeekPlanOptions _opt = rules.Value.WeekPlan;

        public string BusinessType => WeekPlanRules.MenuBusinessType;

        public string ScreenId => _opt.MenuLevel2Screen;

        public IReadOnlyCollection<string> ApprovalScreenIds => [_opt.MenuLevel1Screen, _opt.MenuLevel2Screen];

        public Task<IReadOnlyList<string>> StepScreenIdsAsync(Guid businessId) => Task.FromResult<IReadOnlyList<string>>([_opt.MenuLevel1Screen, _opt.MenuLevel2Screen]);

        public bool RequireDistinctApprovers => true;

        public Task<string?> BuildPayloadAsync(Guid businessId) => _menus.BuildMenuApprovalStateAsync(businessId);

        public Task<string?> DescribeAsync(Guid businessId) => _menus.DescribeMenuWeekAsync(businessId);

        public Task<string?> ApproveNoteRequiredAsync(Guid businessId) => _menus.MenuApprovalNoteRequiredAsync(businessId);

        public Task<AppDelicare.Model.Model.ApprovalSummaryModel?> GetSummaryAsync(Guid businessId, ApprovalSummaryContext ctx) => WeekPlanRules.SummaryAsync(ctx.Db, businessId, false, ctx);

        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note) => _menus.PublishFromApprovalAsync(businessId, note);

        public Task<string?> RejectAsync(Guid businessId, Guid actorUserId, string note) => _menus.ReturnFromApprovalAsync(businessId, note);

        public Task<string?> CancelAsync(Guid businessId, Guid actorUserId, string reason) => _menus.RecallFromApprovalAsync(businessId, reason);

        public Task<(string? Note, string? Error)> DelegateAsync(Guid businessId, int stepNo, Guid actorUserId) => _menus.CeoDelegateAsync(businessId, stepNo, 2, actorUserId);

        public bool MayDelegate => _opt.CeoDelegateGroups.Any(g => !string.IsNullOrWhiteSpace(g));
    }
}
