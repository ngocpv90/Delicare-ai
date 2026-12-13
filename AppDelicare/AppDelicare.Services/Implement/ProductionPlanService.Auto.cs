using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Messaging;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// BIZ-2.4 (D-77 – B5, C3) + SX-1 (D-191 – "luôn ra lệnh, chỉ giữ phần không làm được"): sau chốt đơn (job 20:00 + nút Lập lại) → <c>Generate</c> → tự Duyệt
    /// + tự Phát hành **từng ca**. Không còn giữ cả ngày chờ COO:
    /// <list type="bullet">
    /// <item>① món thiếu công thức → chỉ món đó chờ (Bếp trưởng + COO được báo); khóa công thức → <see cref="ReleaseWaitingForRecipeAsync"/> tự ra lệnh món đó;</item>
    /// <item>② ③ ④ thiếu NL sau giữ chỗ / thiếu quy đổi / giờ bắt đầu đã qua → vẫn ra lệnh, chỉ cảnh báo (thẻ việc Mua hàng / Kho sẵn có);</item>
    /// <item>⑤ kế hoạch sửa tay → giữ bản sửa; tới giờ chốt đơn ngày trước ngày SX thì tự phát hành bản sửa (trước đó: Cần xử lý + nút Phát hành của Kế hoạch);</item>
    /// <item>⑥ lỗi duyệt / phát hành ca nào → chỉ ca đó vào Cần xử lý, ca khác vẫn ra lệnh.</item>
    /// </list>
    /// </summary>
    public partial class ProductionPlanService
    {
        public const string AutoReleased = "RELEASED";
        /// <summary>SX-1: một phần (ca × món) đã ra lệnh, phần còn lại ở Cần xử lý.</summary>
        public const string AutoPartial = "PARTIAL";
        /// <summary>Không (ca × món) nào ra lệnh được – mọi món chờ công thức / lỗi; kế hoạch vẫn ở Cần xử lý (không còn "giữ cả ngày chờ COO").</summary>
        public const string AutoHeld = "HELD";
        /// <summary>SX-1 ⑤: kế hoạch sửa tay, chưa tới giờ tự phát hành – chờ Kế hoạch bấm Phát hành.</summary>
        public const string AutoPending = "PENDING";
        public const string AutoSkipped = "SKIPPED";
        public const string AutoNone = "NONE";

        public async Task<ProductionAutoPlanModel> AutoPlanAfterLockAsync(DateTime productionDate)
        {
            var db = _unitOfWork.DbContext;
            DateTime date = productionDate.Date, next = date.AddDays(1);
            var result = new ProductionAutoPlanModel { ProductionDate = date };
            try
            {
                var existing = await db.ProductionPlan.AsNoTracking()
                    .Where(p => !p.IsDeleted && p.ProductionDate >= date && p.ProductionDate < next && p.OrganizationUnitId == null && p.ShiftId == null)
                    .OrderBy(p => p.CreatedDate).FirstOrDefaultAsync();
                bool keepEdited = false;
                if (existing != null)
                {
                    (result.PlanId, result.PlanNumber) = (existing.Id, existing.PlanNumber ?? existing.PlanNo);
                    if (existing.Status == ProductionPlanStatus.Approved)
                    {
                        // Đã duyệt, còn (ca × món) chờ (món chờ công thức / ca lỗi) → phát hành tiếp phần còn chờ.
                        return await PublishCoreAsync(existing.Id, result, "AUTO");
                    }
                    if (existing.Status != ProductionPlanStatus.Draft)
                    {
                        result.Status = AutoSkipped;
                        result.ListReason.Add(string.Format(ConstantHelper.Message.AutoPlanAlreadyApproved, result.PlanNumber, ProductionPlanStatus.Label(existing.Status)));
                        return result;
                    }
                    if (await ManuallyEditedAsync(existing))
                    {
                        if (date > _clock.Today.AddDays(1))
                        {
                            result.Status = AutoPending;
                            result.ListReason.Add(string.Format(ConstantHelper.Message.AutoPlanEditedWait, result.PlanNumber, ProductionRules.Day(date.AddDays(-1)), LockAt()));
                            await MarkAutoAsync(existing.Id, "Hệ thống chưa tự phát hành – " + result.ListReason[0]);
                            return result;
                        }
                        keepEdited = true;
                        result.ListWarning.Add(string.Format(ConstantHelper.Message.AutoPlanEditedReleased, result.PlanNumber));
                    }
                }

                Guid planId;
                if (keepEdited)
                {
                    planId = existing!.Id;
                }
                else
                {
                    var generated = await Generate(new ProductionPlanGenerateRequest { ProductionDate = date, Note = "Hệ thống tự lập sau chốt đơn" });
                    if (generated.ResponseCode != 200 || generated.Data?.ProductionPlan is not { } plan)
                    {
                        result.Status = AutoNone;
                        result.ListReason.Add(generated.ResponseMessage ?? string.Empty);
                        return result;
                    }
                    (result.PlanId, result.PlanNumber) = (plan.Id, plan.PlanNumber ?? plan.PlanNo);
                    result.ListWarning.AddRange(generated.Data.ListWarning);
                    planId = plan.Id;
                }
                return await PublishCoreAsync(planId, result, "AUTO");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[ProductionPlanService] AutoPlanAfterLockAsync {Date}", date);
                result.Status = AutoHeld;
                result.ListReason.Add(ConstantHelper.Message.AutoPlanError);
                return result;
            }
        }

        /// <summary>
        /// SX-1 (D-191 b ⑤ ⑥): nút **Phát hành** ở Cần xử lý (OPS-PLAN) – kế hoạch Nháp (sửa tay / chưa tự chạy) → Duyệt; rồi ra lệnh mọi (ca × món) còn chờ, từng ca.
        /// Không (ca × món) nào ra lệnh được → lỗi kèm lý do; một phần → thành công kèm phần còn chờ.
        /// </summary>
        public async Task<IResult<ProductionAutoPlanModel>> Publish(ProductionActionRequest request)
        {
            try
            {
                _currentActor.RequireActor();
                var plan = await _unitOfWork.DbContext.ProductionPlan.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.Id && !p.IsDeleted);
                if (plan == null)
                {
                    return Result<ProductionAutoPlanModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                if (plan.Status != ProductionPlanStatus.Draft && plan.Status != ProductionPlanStatus.Approved)
                {
                    return Result<ProductionAutoPlanModel>.Fail(InvalidStatus(plan, "phát hành kế hoạch", ProductionPlanStatus.Draft));
                }
                var result = await PublishCoreAsync(plan.Id, new ProductionAutoPlanModel { ProductionDate = plan.ProductionDate.Date, PlanId = plan.Id, PlanNumber = plan.PlanNumber ?? plan.PlanNo }, "PUBLISH");
                string message = PublishMessage(result);
                return result.Status == AutoHeld ? Result<ProductionAutoPlanModel>.Fail(message) : Result<ProductionAutoPlanModel>.Success(result, message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Publish: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// SX-1 (D-191 b ①): công thức của món vừa được khóa (Khóa / Áp dụng ngay / duyệt cấp cuối) → kế hoạch từ hôm nay đã duyệt còn (ca × món) của món đó chờ
        /// → tự ra lệnh. Lỗi chỉ ghi log (không làm hỏng việc khóa công thức). Trả số lệnh SX mới.
        /// </summary>
        public async Task<int> ReleaseWaitingForRecipeAsync(Guid recipeId)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var dishId = await db.Recipe.AsNoTracking().Where(r => r.Id == recipeId).Select(r => (Guid?)r.DishId).FirstOrDefaultAsync();
                if (dishId == null)
                {
                    return 0;
                }
                DateTime today = _clock.Today.Date;
                var planIds = await (from p in db.ProductionPlan.AsNoTracking()
                                     join l in db.ProductionPlanLine.AsNoTracking() on p.Id equals l.ProductionPlanId
                                     where !p.IsDeleted && !l.IsDeleted && p.ProductionDate >= today && (p.Status == ProductionPlanStatus.Approved || p.Status == ProductionPlanStatus.Draft)
                                           && l.DishId == dishId && l.PlannedQuantity > 0 && l.Status != ProductionPlanStatus.Released
                                     select p.Id).Distinct().ToListAsync();
                int added = 0;
                foreach (Guid planId in planIds)
                {
                    var plan = await db.ProductionPlan.AsNoTracking().FirstAsync(p => p.Id == planId);
                    if (plan.Status == ProductionPlanStatus.Draft)
                    {
                        // Nháp: chỉ khi đơn ngày đó đã chốt (sau giờ chốt) và không sửa tay (bản sửa tay chờ Kế hoạch bấm Phát hành).
                        DateTime d = plan.ProductionDate.Date, dn = d.AddDays(1);
                        bool locked = await db.Order.AsNoTracking().AnyAsync(o => !o.IsDeleted && o.MealDate >= d && o.MealDate < dn && (o.Status == OrderStatus.Locked || o.Status == OrderStatus.InProduction));
                        if (!locked || await ManuallyEditedAsync(plan))
                        {
                            continue;
                        }
                    }
                    int before = await db.ProductionOrder.CountAsync(o => o.ProductionPlanId == planId && !o.IsDeleted && o.Status != ProductionOrderStatus.Cancelled);
                    await PublishCoreAsync(planId, new ProductionAutoPlanModel { ProductionDate = plan.ProductionDate.Date, PlanId = planId, PlanNumber = plan.PlanNumber ?? plan.PlanNo }, $"RECIPE:{dishId:N}");
                    added += await db.ProductionOrder.CountAsync(o => o.ProductionPlanId == planId && !o.IsDeleted && o.Status != ProductionOrderStatus.Cancelled) - before;
                }
                return added;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[ProductionPlanService] ReleaseWaitingForRecipeAsync {Recipe}", recipeId);
                return 0;
            }
        }

        public static string PublishMessage(ProductionAutoPlanModel r) => r.Status switch
        {
            AutoReleased => string.Format(ConstantHelper.Message.PlanPublished, r.PlanNumber, r.DishReleased, r.DishTotal, r.ProductionOrderCount),
            AutoPartial => string.Format(ConstantHelper.Message.PlanPublishedPartial, r.PlanNumber, r.DishReleased, r.DishTotal, r.ProductionOrderCount, string.Join("; ", r.ListReason)),
            _ => string.Format(ConstantHelper.Message.PlanPublishNothing, r.PlanNumber, string.Join("; ", r.ListReason)),
        };

        /// <summary>
        /// Lõi phát hành từng phần: Nháp → Duyệt; mỗi ca còn (ca × món) chờ → <see cref="Release"/> riêng (lỗi ca nào chỉ ca đó); cảnh báo không rollback.
        /// Ghi nhật ký tự chạy (AuditChange) + báo: Kế hoạch (#/prod-plan) "x / y món đã ra lệnh"; món chờ công thức → Bếp trưởng (OPS-KIT) + COO; lỗi → Kế hoạch + COO.
        /// <paramref name="trigger"/>: AUTO (sau chốt đơn) · PUBLISH (nút Phát hành) · RECIPE:&lt;món&gt; (khóa công thức) – khóa idempotent của tin.
        /// </summary>
        private async Task<ProductionAutoPlanModel> PublishCoreAsync(Guid planId, ProductionAutoPlanModel result, string trigger)
        {
            var db = _unitOfWork.DbContext;
            DateTime date = result.ProductionDate.Date;
            var errors = new List<string>();
            var warnings = new List<string>();
            var plan = await db.ProductionPlan.AsNoTracking().FirstAsync(p => p.Id == planId);
            bool wasDraft = plan.Status == ProductionPlanStatus.Draft;
            if (wasDraft)
            {
                var approved = await Approve(new ProductionActionRequest { Id = planId, Note = trigger == "PUBLISH" ? "Phát hành kế hoạch" : "Hệ thống tự duyệt sau chốt đơn" });
                if (approved.ResponseCode != 200)
                {
                    errors.Add(approved.ResponseMessage ?? ConstantHelper.Message.AutoPlanError);
                }
            }
            db.ChangeTracker.Clear();
            var planLines = await db.ProductionPlanLine.AsNoTracking().Where(l => l.ProductionPlanId == planId && !l.IsDeleted && l.PlannedQuantity > 0).ToListAsync();
            var waiting = new SortedSet<string>(StringComparer.CurrentCulture);
            if (errors.Count == 0)
            {
                var (parts, _, _, splitError) = await ProductionRules.SplitByShiftAsync(db, date, planLines, _rules);
                if (splitError != null)
                {
                    errors.Add(splitError);
                }
                foreach (var part in parts)
                {
                    var done = await ReleasedPairsAsync(planId);
                    if (part.Lines.All(l => done.Contains((part.Shift.Id, l.Line.DishId))))
                    {
                        continue;
                    }
                    db.ChangeTracker.Clear();
                    var released = await Release(new ProductionPlanReleaseRequest
                    {
                        Id = planId, ShiftId = part.Shift.Id,
                        Note = trigger == "PUBLISH" ? "Phát hành kế hoạch" : trigger == "AUTO" ? "Hệ thống tự phát hành sau chốt đơn" : "Hệ thống tự ra lệnh sau khi khóa công thức",
                    });
                    db.ChangeTracker.Clear();
                    if (released.ResponseCode == 200)
                    {
                        warnings.AddRange(released.Data?.ListWarning ?? []);
                    }
                    else if (!string.IsNullOrWhiteSpace(released.ResponseMessage) && released.ResponseMessage.StartsWith(Prefix(ConstantHelper.Message.ReleaseNoRecipe), StringComparison.Ordinal))
                    {
                        foreach (var name in released.ResponseMessage[Prefix(ConstantHelper.Message.ReleaseNoRecipe).Length..].Split(", ", StringSplitOptions.RemoveEmptyEntries))
                        {
                            waiting.Add(name.Trim());
                        }
                    }
                    else
                    {
                        errors.Add($"Ca {part.Shift.Code}: {released.ResponseMessage}");
                    }
                }
                string waitPrefix = Prefix(ConstantHelper.Message.ReleaseDishWaitRecipe);
                foreach (var w in warnings.Where(w => w.StartsWith(waitPrefix, StringComparison.Ordinal)).ToList())
                {
                    foreach (var name in w[waitPrefix.Length..].Split(", ", StringSplitOptions.RemoveEmptyEntries))
                    {
                        waiting.Add(name.Trim());
                    }
                }
                warnings.RemoveAll(w => w.StartsWith(waitPrefix, StringComparison.Ordinal));
            }

            // Tổng kết theo (ca × món).
            var (allParts, _, _, _) = await ProductionRules.SplitByShiftAsync(db, date, planLines, _rules);
            var pairs = await ReleasedPairsAsync(planId);
            if (wasDraft && pairs.Count == 0)
            {
                // Không (ca × món) nào ra lệnh được → trả về Nháp để kế hoạch còn sinh lại được khi đơn / thực đơn đổi (Cần xử lý vẫn hiện món chờ).
                db.ChangeTracker.Clear();
                await RevertToDraftAsync(planId);
            }
            var dishShifts = allParts.SelectMany(p => p.Lines.Select(l => (p.Shift.Id, l.Line.DishId))).ToList();
            result.DishTotal = planLines.Select(l => l.DishId).Distinct().Count();
            result.DishReleased = planLines.Select(l => l.DishId).Distinct().Count(d => dishShifts.Where(x => x.DishId == d).ToList() is { Count: > 0 } mine && mine.All(pairs.Contains));
            result.ProductionOrderCount = await db.ProductionOrder.CountAsync(o => o.ProductionPlanId == planId && !o.IsDeleted && o.Status != ProductionOrderStatus.Cancelled);
            result.Status = result.DishTotal > 0 && result.DishReleased == result.DishTotal ? AutoReleased : pairs.Count != 0 ? AutoPartial : AutoHeld;
            if (waiting.Count != 0)
            {
                result.ListReason.Add(string.Format(ConstantHelper.Message.AutoPlanDishWaitRecipe, string.Join(", ", waiting)));
            }
            result.ListReason.AddRange(errors.Where(e => !string.IsNullOrWhiteSpace(e)));
            result.ListWarning.AddRange(warnings.Distinct());

            string text = trigger switch
            {
                "PUBLISH" => "Phát hành kế hoạch",
                "AUTO" => "Hệ thống tự duyệt + phát hành sau chốt đơn",
                _ => "Hệ thống tự ra lệnh sau khi khóa công thức",
            } + $": {result.DishReleased} / {result.DishTotal} món đã ra lệnh, {result.ProductionOrderCount} lệnh SX" + (result.ListReason.Count != 0 ? " – còn chờ: " + string.Join("; ", result.ListReason) : string.Empty);
            await MarkAutoAsync(planId, text);

            string key = $"{date:yyyyMMdd}:{trigger}";
            string icon = result.Status == AutoReleased ? "🟢" : result.Status == AutoPartial ? "🟡" : "🔴";
            var planners = new HashSet<Guid>(await RecipientResolver.UsersWithMenuOnlyAsync(db, "#/prod-plan", true));
            if (trigger != "PUBLISH" || result.Status != AutoReleased)
            {
                var to = new HashSet<Guid>(planners);
                if (result.Status != AutoReleased)
                {
                    to.UnionWith(await RecipientResolver.UsersInGroupsAsync(db, ["COO"]));
                }
                await BusinessNotifier.SafeEnqueueAsync(_notifications, new NotificationRequest
                {
                    Template = NotificationCatalog.PlanReady, UserIds = [.. to],
                    Data = new { title = $"{icon} Kế hoạch {result.PlanNumber} ngày {date:dd/MM}: {result.DishReleased} / {result.DishTotal} món đã ra lệnh ({result.ProductionOrderCount} lệnh SX)", lines = result.ListReason.Concat(result.ListWarning).Take(5).ToList() },
                    IdempotencyKey = $"{NotificationCatalog.PlanReady}:{key}",
                });
            }
            if (waiting.Count != 0 && !trigger.StartsWith("RECIPE:", StringComparison.Ordinal))
            {
                await NotifyWaitingRecipeAsync(date, waiting, "PLAN");
            }
            return result;
        }

        /// <summary>SX-1 (D-191 b ①): món chờ công thức → Bếp trưởng (OPS-KIT) + COO (khóa idempotent theo ngày + nguồn).</summary>
        private async Task NotifyWaitingRecipeAsync(DateTime date, IEnumerable<string> dishes, string source)
        {
            var db = _unitOfWork.DbContext;
            var chefs = new HashSet<Guid>(await RecipientResolver.UsersInGroupsAsync(db, ["OPS-KIT", "COO"]));
            await BusinessNotifier.SafeEnqueueAsync(_notifications, new NotificationRequest
            {
                Template = NotificationCatalog.PlanReady, UserIds = [.. chefs],
                Data = new { title = $"🍳 Ngày {date:dd/MM} có món chờ công thức: {string.Join(", ", dishes)} – khóa công thức để hệ thống tự ra lệnh món đó", lines = new List<string>() },
                IdempotencyKey = $"{NotificationCatalog.PlanReady}:WAITRECIPE:{date:yyyyMMdd}:{source}",
            });
        }

        private static string Prefix(string template) => template[..Math.Max(0, template.IndexOf('{'))];

        /// <summary>Đã duyệt nhưng chưa (ca × món) nào ra lệnh → trả kế hoạch về Nháp.</summary>
        private async Task RevertToDraftAsync(Guid planId)
        {
            var plan = _unitOfWork.ProductionPlanRepository.GetSingle(p => p.Id == planId && !p.IsDeleted);
            if (plan != null && plan.Status == ProductionPlanStatus.Approved)
            {
                plan.Status = ProductionPlanStatus.Draft;
                _unitOfWork.ProductionPlanRepository.Update(plan);
                await _unitOfWork.ProductionPlanRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            }
        }

        /// <summary>Kế hoạch Nháp có dòng sửa sau lần sinh (Note JSON GeneratedAt) hoặc không do Generate sinh → coi là sửa tay.</summary>
        private async Task<bool> ManuallyEditedAsync(Model.Entity.ProductionPlan plan)
        {
            DateTime? generatedAt = null;
            try
            {
                if (!string.IsNullOrWhiteSpace(plan.Note) && plan.Note.TrimStart().StartsWith('{'))
                {
                    var json = JObject.Parse(plan.Note);
                    // PLAN-MRP: kế hoạch do job Tính nhu cầu NL tạo / cập nhật (Source = MRP, mốc CalculatedAt) cũng là máy lập – trước đây bị coi là "sửa tay"
                    // nên Lập lại không dựng lại món (vd. MRP chạy khi thực đơn tuần chưa công bố → kế hoạch 0 món, kẹt mãi).
                    var source = (string?)json["Source"];
                    if (source != "GENERATE" && source != "MRP")
                    {
                        return true;
                    }
                    generatedAt = (DateTime?)(source == "MRP" ? json["CalculatedAt"] : json["GeneratedAt"]);
                }
                else
                {
                    return true;
                }
            }
            catch (Newtonsoft.Json.JsonException)
            {
                return true;
            }
            var limit = (generatedAt ?? DateTime.MinValue).AddSeconds(5);
            return await _unitOfWork.DbContext.ProductionPlanLine.AsNoTracking()
                .AnyAsync(l => l.ProductionPlanId == plan.Id && l.ModifiedDate != null && l.ModifiedDate > limit);
        }

        /// <summary>Ghi lịch sử "Hệ thống tự …" vào nhật ký AuditChange của kế hoạch (<see cref="AutoRunAction"/> – GAP-COL-1 P2, trước là khóa AutoRun trong Note JSON).</summary>
        private async Task MarkAutoAsync(Guid planId, string text)
        {
            var db = _unitOfWork.DbContext;
            if (!await db.ProductionPlan.AnyAsync(p => p.Id == planId && !p.IsDeleted))
            {
                return;
            }
            db.AuditChange.Add(new Model.Entity.AuditChange
            {
                Id = Guid.NewGuid(), IdChange = planId, EntityName = nameof(Model.Entity.ProductionPlan), Action = AutoRunAction, IsDeleted = false,
                Changes = $"{_clock.Now:HH:mm dd/MM/yyyy} {text}", CreatedDate = _clock.Now, CreatedBy = _currentActor.Actor?.UserId,
            });
            await db.SaveChangesAsync();
        }
    }
}
