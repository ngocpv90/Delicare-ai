using Microsoft.Extensions.DependencyInjection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Serilog;
using System.Net;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// CT-1 (D-181): "Áp dụng ngay" phiên bản công thức (COO hoặc Bếp trưởng – theo quyền duyệt công thức, không theo tên nhóm), kiểm ngày áp dụng
    /// (chặn ngày đã có kế hoạch sản xuất phát hành, cảnh báo ngày đã có đơn mua đã duyệt / đã gửi NCC) và hậu kiểm của COO (Đồng ý / Hoàn tác về bản trước).
    /// Không thêm bảng / cột: hậu kiểm = ApprovalRequest loại <see cref="ReviewBusinessType"/>, nội dung ở ProposalJson.
    /// </summary>
    public partial class RecipeService
    {
        /// <summary>ApprovalRequest.BusinessType của hậu kiểm công thức áp dụng ngay (handler <c>RecipeReviewApprovalHandler</c>).</summary>
        public const string ReviewBusinessType = "RECIPE_REVIEW";
        /// <summary>Mục quyền công thức – quyền duyệt cấp cuối (COO) = <c>wf-inbox?type=menu-recipe</c>; cấp 1 (Bếp trưởng) = <c>menu-recipe-l1</c>.</summary>
        public const string ScreenId = "menu-recipe";
        public const string ScreenIdLevel1 = "menu-recipe-l1";

        private static readonly string[] ReleasedPlanStatus = [ProductionPlanStatus.Released, ProductionPlanStatus.Completed];
        // PROPOSED – BA/PO CONFIRM (D-181 e): đơn mua coi là "đã mua" = Đã duyệt / Đã gửi / Nhận một phần / Đã nhận; suất theo đơn Gửi / Xác nhận / Đã chốt / Đang SX.
        private static readonly string[] ImpactPoStatus = [PurchaseOrderStatus.Approved, PurchaseOrderStatus.Sent, PurchaseOrderStatus.PartiallyReceived, PurchaseOrderStatus.Received];
        private static readonly string[] ImpactOrderStatus = [OrderStatus.Submitted, OrderStatus.Confirmed, OrderStatus.Locked, OrderStatus.InProduction];
        private const int ImpactMaxDays = 21;

        /// <summary>Ngày sớm nhất được áp dụng công thức: sau ngày cuối cùng (từ hôm nay) đã có kế hoạch sản xuất Đã phát hành / Hoàn thành.</summary>
        public async Task<DateTime> EarliestApplyDateAsync(Guid? dishId = null)
        {
            DateTime today = _clock.Today;
            var db = _unitOfWork.DbContext;
            var plans = db.ProductionPlan.AsNoTracking().Where(p => !p.IsDeleted && p.PlanDate >= today && ReleasedPlanStatus.Contains(p.Status!));
            var released = await plans.Select(p => p.PlanDate).ToListAsync();
            if (dishId is { } dish)
            {
                // SX-1 (D-191 b ①): ngày chỉ "đã chốt công thức" với món khi đã có lệnh SX (chưa hủy) của CHÍNH món đó – món chờ công thức ở kế hoạch đã phát hành
                // (một phần) khóa được cho đúng ngày đó để hệ thống tự ra lệnh. Ngày đã phát hành đủ mà món không có trong kế hoạch → không chặn.
                released = await (from p in db.ProductionPlan.AsNoTracking()
                                  join o in db.ProductionOrder.AsNoTracking() on p.Id equals o.ProductionPlanId
                                  where !p.IsDeleted && !o.IsDeleted && p.PlanDate >= today && o.DishId == dish && o.Status != ProductionOrderStatus.Cancelled
                                  select p.PlanDate).ToListAsync();
            }
            return released.Count == 0 ? today : released.Max().Date.AddDays(1);
        }

        public async Task<IResult<RecipeApplyCheckModel>> CheckApply(Guid id, DateTime? effectiveFrom)
        {
            try
            {
                var recipe = await _unitOfWork.RecipeRepository.GetAll().AsNoTracking().FirstOrDefaultAsync(r => r.Id == id && !r.IsDeleted);
                if (recipe == null)
                {
                    return Result<RecipeApplyCheckModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                return Result<RecipeApplyCheckModel>.Success(await CheckApplyAsync(recipe, effectiveFrom), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CheckApply: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// CT-1 (D-181 e): kiểm ngày áp dụng – dùng chung cho Áp dụng ngay, Duyệt &amp; áp dụng (handler), Khóa. Chỉ đọc.
        /// ⛔ ngày đã qua / đã có kế hoạch SX phát hành → <see cref="RecipeApplyCheckModel.Blocked"/>; ⚠ nguyên liệu lệch so với bản đang áp dụng
        /// trên các ngày ăn đã có đơn mua đã duyệt / đã gửi chứa nguyên liệu đó (lượng mua theo suất món từng ngày, thành tiền giá NCC ưu tiên).
        /// </summary>
        public async Task<RecipeApplyCheckModel> CheckApplyAsync(Recipe recipe, DateTime? effectiveFrom)
        {
            DateTime today = _clock.Today, earliest = await EarliestApplyDateAsync(recipe.DishId);
            DateTime from = (effectiveFrom ?? earliest).Date;
            var active = await _unitOfWork.RecipeRepository.GetAll().AsNoTracking()
                .Where(r => r.DishId == recipe.DishId && r.Id != recipe.Id && r.IsActive && !r.IsDeleted).OrderByDescending(r => r.VersionNo).FirstOrDefaultAsync();
            var m = new RecipeApplyCheckModel
            {
                RecipeId = recipe.Id, DishId = recipe.DishId, VersionCode = recipe.VersionCode, ActiveVersionCode = active?.VersionCode,
                DishName = await _unitOfWork.DishRepository.GetAll().AsNoTracking().Where(d => d.Id == recipe.DishId).Select(d => d.Name).FirstOrDefaultAsync(),
                EffectiveFrom = from, EarliestDate = earliest, SupplierCutoffTime = _purchasePlan.SupplierCutoffTime,
            };
            if (from < today)
            {
                m.Blocked = true;
                m.BlockMessage = string.Format(ConstantHelper.Message.RecipeApplyPast, earliest.ToString("dd/MM/yyyy"));
            }
            else if (from < earliest)
            {
                m.Blocked = true;
                m.BlockMessage = string.Format(ConstantHelper.Message.RecipeApplyBlocked, from.ToString("dd/MM/yyyy"), earliest.ToString("dd/MM/yyyy"));
            }
            if (_currentActor.Actor is { } actor)
            {
                var perms = await _permissionService.GetAsync(actor.UserId);
                m.NeedsReview = !_permissionService.IsAllowed(perms, ScreenId, PermissionAction.Approve);
            }
            if (!m.Blocked && active != null)
            {
                await FillImpactAsync(m, recipe, active, from);
            }
            m.ReasonRequired = m.NeedsReview || m.ListImpact.Count > 0;
            m.ListPortionWarning = await CountUnitPortionWarningsAsync(recipe); // MUA-01.2
            return m;
        }

        private sealed record PerMeal(decimal Qty, decimal Amount, Guid UnitId, string? Name);

        private static Dictionary<Guid, PerMeal> PerMealOf(RecipeCostModel? cost)
        {
            if (cost == null || cost.StandardServings <= 0)
            {
                return [];
            }
            decimal s = cost.StandardServings;
            return cost.ListLine.GroupBy(l => l.PriceIngredientId ?? l.IngredientId)
                .ToDictionary(g => g.Key, g => new PerMeal(g.Sum(l => l.GrossQuantity) / s, g.Sum(l => l.Amount ?? 0m) / s, g.First().UnitId,
                    g.First().PriceIngredientName ?? g.First().IngredientName));
        }

        private async Task FillImpactAsync(RecipeApplyCheckModel m, Recipe recipe, Recipe active, DateTime from)
        {
            var db = _unitOfWork.DbContext;
            var now = PerMealOf(await CalculateCostAsync(recipe.Id, 1, from));
            var old = PerMealOf(await CalculateCostAsync(active.Id, 1, from));
            var delta = new Dictionary<Guid, PerMeal>();
            foreach (Guid key in now.Keys.Union(old.Keys))
            {
                var n = now.GetValueOrDefault(key);
                var o = old.GetValueOrDefault(key);
                decimal dq = (n?.Qty ?? 0m) - (o?.Qty ?? 0m);
                if (Math.Abs(dq) < 0.00001m)
                {
                    continue;
                }
                delta[key] = new PerMeal(dq, (n?.Amount ?? 0m) - (o?.Amount ?? 0m), (n ?? o)!.UnitId, (n ?? o)!.Name);
            }
            if (delta.Count == 0)
            {
                return;
            }
            // Hàng giao hôm trước dùng cho ngày ăn → lấy đơn mua giao từ (ngày áp dụng − 1).
            var keys = delta.Keys.ToList();
            DateTime poFrom = from.AddDays(-1);
            var bought = await (from l in db.PurchaseOrderLine.AsNoTracking()
                                join o in db.PurchaseOrder.AsNoTracking() on l.PurchaseOrderId equals o.Id
                                where !l.IsDeleted && !o.IsDeleted && keys.Contains(l.IngredientId) && ImpactPoStatus.Contains(o.Status!)
                                    && (o.ExpectedDeliveryDate ?? o.ExpectedDate) != null && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= poFrom
                                select new { l.IngredientId, Day = (o.ExpectedDeliveryDate ?? o.ExpectedDate)!.Value }).ToListAsync();
            if (bought.Count == 0)
            {
                return;
            }
            DateTime to = bought.Max(b => b.Day).Date;
            if (to < from)
            {
                to = from;
            }
            if ((to - from).TotalDays >= ImpactMaxDays)
            {
                to = from.AddDays(ImpactMaxDays - 1);
            }
            DateTime today = _clock.Today;
            DateTime cutoff = today + PurchasePlan.PurchasePlanRules.ParseTime(_purchasePlan.SupplierCutoffTime, new TimeSpan(20, 0, 0));
            bool afterCutoff = _clock.Now >= cutoff;
            decimal meals = 0m, lateMeals = 0m;
            DateTime? first = null, last = null;
            for (DateTime d = from; d <= to; d = d.AddDays(1))
            {
                var (demands, _, _, _) = await ProductionRules.DishDemandsAsync(db, d, ImpactOrderStatus, _rules);
                decimal q = demands.Where(x => x.DishId == recipe.DishId).Sum(x => x.Quantity);
                if (q <= 0)
                {
                    continue;
                }
                meals += q;
                first ??= d;
                last = d;
                // Hàng của ngày ăn d giao ngày d − 1: đã giao (d − 1 ≤ hôm nay) hoặc giao ngày mai mà đã qua giờ chốt NCC → không đặt kịp.
                DateTime delivery = d.AddDays(-1);
                if (delivery <= today || (delivery == today.AddDays(1) && afterCutoff))
                {
                    lateMeals += q;
                }
            }
            if (meals <= 0)
            {
                return;
            }
            var boughtIds = bought.Select(b => b.IngredientId).ToHashSet();
            var unitIds = delta.Values.Select(v => v.UnitId).Distinct().ToList();
            var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
            foreach (var (ing, d) in delta.Where(x => boughtIds.Contains(x.Key)).OrderByDescending(x => Math.Abs(x.Value.Amount)))
            {
                m.ListImpact.Add(new RecipeApplyImpactModel
                {
                    IngredientId = ing, IngredientName = d.Name, UnitId = d.UnitId, UnitName = units.GetValueOrDefault(d.UnitId),
                    Quantity = Math.Round(d.Qty * meals, 3), Amount = Math.Round(d.Amount * meals, 0), LateQuantity = Math.Round(d.Qty * lateMeals, 3),
                    Kind = d.Qty > 0 ? "UP" : "DOWN",
                });
            }
            if (m.ListImpact.Count > 0)
            {
                m.ImpactFrom = first;
                m.ImpactTo = last;
                m.ImpactMeals = meals;
                m.ImpactAmount = m.ListImpact.Sum(x => x.Amount);
                m.HasLate = m.ListImpact.Any(x => x.LateQuantity != 0);
            }
        }

        /// <summary>
        /// CT-1 (D-181 d): áp dụng ngay bản Nháp (≥ 1 dòng) hoặc Đã duyệt từ ngày chọn – một transaction: kiểm quyền (duyệt công thức cấp cuối hoặc cấp 1),
        /// kiểm ngày, lý do; khóa bằng <see cref="LockCoreAsync"/> (bản đang áp dụng hết hiệu lực trước ngày đó, giá vốn chuẩn tính lại);
        /// người không có quyền duyệt cấp cuối → tạo hậu kiểm (ApprovalRequest <see cref="ReviewBusinessType"/>) báo COO.
        /// </summary>
        public async Task<IResult<bool>> ApplyNow(RecipeApplyRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                Guid actor = _currentActor.RequireActor().UserId;
                var perms = await _permissionService.GetAsync(actor);
                bool canFinal = _permissionService.IsAllowed(perms, ScreenId, PermissionAction.Approve);
                bool canLevel1 = _permissionService.IsAllowed(perms, ScreenIdLevel1, PermissionAction.Approve);
                var recipe = _unitOfWork.RecipeRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
                string error = recipe == null ? ConstantHelper.Message.RecordNotFoundMessage
                    : !canFinal && !canLevel1 ? ConstantHelper.Message.RecipeApplyNoRight
                    : recipe.Status is not (RecipeStatus.Draft or RecipeStatus.Approved) ? ConstantHelper.Message.RecipeApplyWrongStatus
                    : recipe.Status == RecipeStatus.Draft && !await _unitOfWork.RecipeLineRepository.GetAll().AnyAsync(l => l.RecipeId == recipe.Id && !l.IsDeleted) ? ConstantHelper.Message.RecipeNeedsLine
                    : await _unitOfWork.RecipeRepository.GetAll().AnyAsync(r => r.DishId == recipe.DishId && r.Id != recipe.Id && r.Status == RecipeStatus.PendingApproval && !r.IsDeleted)
                        ? ConstantHelper.Message.RecipeApplyPendingExists
                    : string.Empty;
                RecipeApplyCheckModel? check = null;
                if (string.IsNullOrEmpty(error))
                {
                    check = await CheckApplyAsync(recipe!, request.EffectiveFrom);
                    error = check.Blocked ? check.BlockMessage ?? string.Empty
                        : check.ReasonRequired && string.IsNullOrWhiteSpace(request.Reason) ? ConstantHelper.Message.RecipeApplyReasonRequired
                        : await PortionBlockErrorAsync(recipe!) ?? await RequirePortionReasonAsync(recipe!, request.Reason) ?? string.Empty; // MUA-01.2
                }
                if (!string.IsNullOrEmpty(error))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(error, false);
                }
                DateTime from = check!.EffectiveFrom;
                var previous = await _unitOfWork.RecipeRepository.GetAll().AsNoTracking()
                    .Where(r => r.DishId == recipe!.DishId && r.Id != recipe.Id && r.IsActive && !r.IsDeleted).OrderByDescending(r => r.VersionNo).FirstOrDefaultAsync();
                string reason = (request.Reason ?? string.Empty).Trim();
                string note = $"Áp dụng ngay từ {from:dd/MM/yyyy}" + (reason.Length > 0 ? ": " + reason : string.Empty);
                recipe!.Note = string.IsNullOrWhiteSpace(recipe.Note) ? note : recipe.Note + "\n" + note;
                if (recipe.Status == RecipeStatus.Draft)
                {
                    recipe.Status = RecipeStatus.Approved;
                    recipe.ApprovedAt = _clock.Now;
                    recipe.ApprovedBy = actor;
                }
                _unitOfWork.RecipeRepository.Update(recipe);
                error = await LockCoreAsync(recipe.Id, from, actor) ?? string.Empty;
                bool review = !canFinal;
                if (string.IsNullOrEmpty(error) && review)
                {
                    var proposal = new RecipeReviewProposal
                    {
                        RecipeId = recipe.Id, PreviousRecipeId = previous?.Id, PreviousEffectiveFrom = previous?.EffectiveFrom, PreviousEffectiveTo = previous?.EffectiveTo,
                        EffectiveFrom = from, Reason = reason, ImpactAmount = check.ImpactAmount, ImpactCount = check.ListImpact.Count,
                    };
                    var (_, approvalError) = await _approvalRequestService.CreateAsync(ReviewBusinessType, recipe.Id, JsonConvert.SerializeObject(proposal));
                    error = approvalError ?? string.Empty;
                }
                if (!string.IsNullOrEmpty(error))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(error, false);
                }
                _unitOfWork.CommitTransaction();
                // SX-1 (D-191 b ①): món đang chờ công thức ở kế hoạch đã duyệt → tự ra lệnh (lỗi chỉ ghi log).
                await _services.GetRequiredService<IProductionPlanService>().ReleaseWaitingForRecipeAsync(recipe.Id);
                string code = recipe.VersionCode ?? "V" + recipe.VersionNo;
                return Result<bool>.Success(true, string.Format(review ? ConstantHelper.Message.RecipeAppliedReview : ConstantHelper.Message.RecipeApplied, code, from.ToString("dd/MM/yyyy")));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ApplyNow: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>
        /// CT-1 (D-181 d) – "Hoàn tác về bản trước" (COO từ chối hậu kiểm), không mở transaction (chạy trong transaction của engine duyệt).
        /// Bản trước hoạt động lại: hiệu lực cũ nếu ngày áp dụng của bản này chưa phát hành kế hoạch SX; ngược lại từ ngày sớm nhất hợp lệ
        /// (bản này giữ hiệu lực các ngày đã phát hành). Bản này Hết hiệu lực "hoàn tác bởi COO"; giá vốn chuẩn tính lại.
        /// </summary>
        public async Task<string?> UndoApplyCoreAsync(Guid recipeId, Guid actorUserId, string note)
        {
            var recipe = _unitOfWork.RecipeRepository.GetSingle(r => r.Id == recipeId && !r.IsDeleted);
            string code = recipe?.VersionCode ?? "V" + recipe?.VersionNo;
            if (recipe == null || !recipe.IsActive || recipe.Status != RecipeStatus.Locked)
            {
                return string.Format(ConstantHelper.Message.RecipeUndoNotActive, code);
            }
            var request = await _unitOfWork.ApprovalRequestRepository.GetAll().AsNoTracking()
                .Where(a => !a.IsDeleted && a.BusinessType == ReviewBusinessType && a.BusinessId == recipeId).OrderByDescending(a => a.RequestedAt).FirstOrDefaultAsync();
            string? json = ApprovalRequestService.UnwrapPayload(request?.PayloadJson).Proposal;
            var proposal = string.IsNullOrEmpty(json) ? null : JsonConvert.DeserializeObject<RecipeReviewProposal>(json);
            DateTime applied = (recipe.EffectiveFrom ?? _clock.Today).Date;
            var previous = proposal?.PreviousRecipeId is { } pid
                ? _unitOfWork.RecipeRepository.GetSingle(r => r.Id == pid && !r.IsDeleted)
                : _unitOfWork.RecipeRepository.GetAll().Where(r => r.DishId == recipe.DishId && r.Id != recipe.Id && !r.IsDeleted && r.Status == RecipeStatus.Obsolete
                    && r.EffectiveTo == applied.AddDays(-1)).OrderByDescending(r => r.VersionNo).FirstOrDefault();
            if (previous == null)
            {
                return ConstantHelper.Message.RecipeUndoNoPrevious;
            }
            DateTime earliest = await EarliestApplyDateAsync(recipe.DishId);
            DateTime back = applied >= earliest ? applied : earliest;
            recipe.IsActive = false;
            recipe.Status = RecipeStatus.Obsolete;
            recipe.EffectiveTo = back.AddDays(-1);
            string line = $"Hoàn tác bởi COO ({_clock.Now:dd/MM/yyyy HH:mm}) – {previous.VersionCode ?? "V" + previous.VersionNo} áp dụng lại từ {back:dd/MM/yyyy}: {note}";
            recipe.Note = string.IsNullOrWhiteSpace(recipe.Note) ? line : recipe.Note + "\n" + line;
            _unitOfWork.RecipeRepository.Update(recipe);
            previous.IsActive = true;
            previous.Status = RecipeStatus.Locked;
            if (back == applied)
            {
                previous.EffectiveFrom = proposal?.PreviousEffectiveFrom ?? previous.EffectiveFrom;
                previous.EffectiveTo = proposal?.PreviousEffectiveTo;
            }
            else
            {
                // Các ngày đã phát hành giữ bản này; bản trước áp dụng lại từ ngày sớm nhất hợp lệ (không chồng hiệu lực – ProductionRules.SelectRecipeAsync).
                previous.EffectiveFrom = back;
                previous.EffectiveTo = null;
            }
            _unitOfWork.RecipeRepository.Update(previous);
            await _unitOfWork.RecipeRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            await UpsertStandardCostAsync(previous.DishId, previous.Id, back);
            Log.Information("[RecipeService] Hoàn tác {Recipe} về {Previous} từ {From} bởi {Actor}", recipe.Id, previous.Id, back, actorUserId);
            return null;
        }
    }
}
