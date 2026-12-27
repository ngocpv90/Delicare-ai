using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Microsoft.Extensions.Options;

namespace AppDelicare.Services.Implement.Approval
{
    /// <summary>
    /// KHT-5 (D-228 f – anh chốt 2026-12-26): kế hoạch tuần (bước 4) duyệt hai cấp – cấp 1 COO (<c>#/wf-inbox?type=week-plan-l1</c>), cấp 2 Tổng giám đốc
    /// (<c>…week-plan-l2</c>). BusinessId = Menu.Id thực đơn chung tuần. Duyệt xong KHÔNG ghi gì thêm (sửa đã ghi thẳng vào thực đơn / đơn – D-228 h);
    /// bản đã duyệt giữ trong yêu cầu để so sánh. Một người không duyệt cả hai cấp; nhóm duyệt thay Tổng giám đốc theo D-228 (o).
    /// Chỉ tạo khi bật <c>BusinessRules:WeekPlan:Enabled</c> (WeekPlanService.Submit).
    /// </summary>
    public class WeekPlanApprovalHandler(IWeekPlanService weekPlanService, IMenuService menuService, IOptions<BusinessRulesOptions> rules) : IApprovalHandler
    {
        private readonly IWeekPlanService _plans = weekPlanService;
        private readonly IMenuService _menus = menuService;
        private readonly WeekPlanOptions _opt = rules.Value.WeekPlan;

        public string BusinessType => WeekPlanRules.PlanBusinessType;

        public string ScreenId => _opt.PlanLevel2Screen;

        public IReadOnlyCollection<string> ApprovalScreenIds => [_opt.PlanLevel1Screen, _opt.PlanLevel2Screen];

        public Task<IReadOnlyList<string>> StepScreenIdsAsync(Guid businessId) => Task.FromResult<IReadOnlyList<string>>([_opt.PlanLevel1Screen, _opt.PlanLevel2Screen]);

        public bool RequireDistinctApprovers => true;

        public Task<string?> BuildPayloadAsync(Guid businessId) => _plans.BuildPlanStateAsync(businessId);

        public Task<string?> DescribeAsync(Guid businessId) => _plans.DescribePlanAsync(businessId);

        public Task<AppDelicare.Model.Model.ApprovalSummaryModel?> GetSummaryAsync(Guid businessId, ApprovalSummaryContext ctx) => WeekPlanRules.SummaryAsync(ctx.Db, businessId, true, ctx);

        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note) => Task.FromResult<string?>(null);

        public Task<string?> RejectAsync(Guid businessId, Guid actorUserId, string note) => Task.FromResult<string?>(null);

        public Task<string?> CancelAsync(Guid businessId, Guid actorUserId, string reason) => Task.FromResult<string?>(null);

        public Task<(string? Note, string? Error)> DelegateAsync(Guid businessId, int stepNo, Guid actorUserId) => _menus.CeoDelegateAsync(businessId, stepNo, 2, actorUserId);

        public bool MayDelegate => _opt.CeoDelegateGroups.Any(g => !string.IsNullOrWhiteSpace(g));
    }
}
