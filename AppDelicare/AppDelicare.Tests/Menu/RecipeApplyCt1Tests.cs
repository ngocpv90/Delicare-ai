using AppDelicare.Data.Connection;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// CT-1 (D-181) trên SQL Server dev thật, trong 1 transaction ngoài rồi ROLLBACK:
    /// Áp dụng ngay (admin – không hậu kiểm; Bếp trưởng – nhóm có quyền duyệt cấp 1 (ROLE-2: OPS-KIT-HEAD) – bắt buộc lý do, tạo hậu kiểm RECIPE_REVIEW),
    /// COO từ chối hậu kiểm = hoàn tác về bản trước (hiệu lực + giá vốn chuẩn), người không có quyền bị chặn,
    /// ngày đã qua / đã có kế hoạch SX phát hành bị chặn.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public class RecipeApplyCt1Tests(ApiFactory factory)
    {
        [SkippableFact]
        public async Task Apply_now_review_and_undo_on_sql_server()
        {
            Skip.If(factory.SkipReason != null, factory.SkipReason);
            using var scope = factory.Services.CreateScope();
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<DatabaseContext>();
            var actor = sp.GetRequiredService<ICurrentActor>();
            var clock = sp.GetRequiredService<IClock>();
            var recipes = sp.GetRequiredService<IRecipeService>();
            var lines = sp.GetRequiredService<IRecipeLineService>();
            var approvals = sp.GetRequiredService<IApprovalRequestService>();
            Guid admin = await db.User.Where(u => u.UserName == "admin").Select(u => u.Id).SingleAsync();
            // ROLE-2 (D-202 h): "Bếp trưởng" = nhóm có quyền DUYỆT cấp 1 công thức (Truy cập + Sửa #/wf-inbox?type=menu-recipe-l1) – tra theo quyền, không theo mã / tên nhóm.
            Guid kitchenGroup = await (from r in db.UserRole join m in db.ObjectMenu on r.ObjectMenuId equals m.Id join g in db.UserGroup on r.UserGroupId equals g.Id
                                       where !r.IsDeleted && !m.IsDeleted && !g.IsDeleted && m.MetaLink == "#/wf-inbox?type=menu-recipe-l1" && r.AllowAccess && r.AllowEdit
                                       select g.Id).FirstAsync();
            int recipesBefore = await db.Recipe.CountAsync();

            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                Guid dish = Guid.NewGuid(), meat = Guid.NewGuid(), veg = Guid.NewGuid(), kg = Guid.NewGuid(), chef = Guid.NewGuid(), nobody = Guid.NewGuid();
                db.Dish.Add(new Dish { Id = dish, Code = "[DEMO]-CT1", Name = "[DEMO] Món CT-1", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Name = "[DEMO] kg" });
                db.Ingredient.Add(new Ingredient { Id = meat, Code = "[DEMO]-NL-CT1A", Name = "[DEMO] Thịt CT-1" });
                db.Ingredient.Add(new Ingredient { Id = veg, Code = "[DEMO]-NL-CT1B", Name = "[DEMO] Rau CT-1" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = Guid.NewGuid(), IngredientId = meat, UnitPrice = 100000, PurchaseUomId = kg, IsPreferred = true });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = Guid.NewGuid(), IngredientId = veg, UnitPrice = 20000, PurchaseUomId = kg, IsPreferred = true });
                db.User.Add(new User { Id = chef, UserName = "[DEMO]-ct1-chef", IsActive = true });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = chef, UserGroupId = kitchenGroup });
                db.User.Add(new User { Id = nobody, UserName = "[DEMO]-ct1-nobody", IsActive = true });
                using (actor.BeginScope(ActorInfo.ForUser(admin))) { await db.SaveChangesAsync("Insert"); }

                DateTime earliest = await recipes.EarliestApplyDateAsync();
                earliest.Should().BeOnOrAfter(clock.Today);
                Guid v1, v2;

                using (actor.BeginScope(ActorInfo.ForUser(admin)))
                {
                    v1 = (await recipes.CreateVersion(new RecipeVersionRequest { DishId = dish })).Data!.Id;
                    (await lines.Save(new RecipeLineRequest { RecipeId = v1, IngredientId = meat, Quantity = 10, UnitId = kg }, "Insert")).ResponseCode.Should().Be(200);

                    var past = await recipes.CheckApply(v1, clock.Today.AddDays(-1));
                    past.Data!.Blocked.Should().BeTrue("ngày đã qua không áp dụng được");

                    var first = await recipes.CheckApply(v1, earliest);
                    first.Data!.Blocked.Should().BeFalse();
                    first.Data.NeedsReview.Should().BeFalse("admin có quyền duyệt cấp cuối");
                    first.Data.ListImpact.Should().BeEmpty("chưa có bản đang áp dụng / chưa có đơn mua");

                    var applied = await recipes.ApplyNow(new RecipeApplyRequest { Id = v1, EffectiveFrom = earliest });
                    applied.ResponseCode.Should().Be(200, applied.ResponseMessage);
                    (await db.ApprovalRequest.CountAsync(a => a.BusinessId == v1 && a.BusinessType == RecipeService.ReviewBusinessType)).Should().Be(0, "COO / admin áp dụng ngay không cần hậu kiểm");

                    var copy = await recipes.CreateVersion(new RecipeVersionRequest { DishId = dish, CopyFromRecipeId = v1 });
                    copy.ResponseCode.Should().Be(200, copy.ResponseMessage);
                    v2 = copy.Data!.Id;
                    (await lines.Save(new RecipeLineRequest { RecipeId = v2, IngredientId = veg, Quantity = 5, UnitId = kg }, "Insert")).ResponseCode.Should().Be(200);
                }

                using (actor.BeginScope(ActorInfo.ForUser(nobody)))
                {
                    var denied = await recipes.ApplyNow(new RecipeApplyRequest { Id = v2, EffectiveFrom = earliest.AddDays(1), Reason = "thử" });
                    denied.ResponseCode.Should().Be(400);
                    denied.ResponseMessage.Should().Be(ConstantHelper.Message.RecipeApplyNoRight);
                }

                using (actor.BeginScope(ActorInfo.ForUser(chef)))
                {
                    var check = await recipes.CheckApply(v2, earliest.AddDays(1));
                    check.Data!.NeedsReview.Should().BeTrue("Bếp trưởng áp dụng ngay → COO hậu kiểm");
                    check.Data.ReasonRequired.Should().BeTrue();

                    var noReason = await recipes.ApplyNow(new RecipeApplyRequest { Id = v2, EffectiveFrom = earliest.AddDays(1) });
                    noReason.ResponseMessage.Should().Be(ConstantHelper.Message.RecipeApplyReasonRequired);

                    var ok = await recipes.ApplyNow(new RecipeApplyRequest { Id = v2, EffectiveFrom = earliest.AddDays(1), Reason = "Đổi rau theo mùa" });
                    ok.ResponseCode.Should().Be(200, ok.ResponseMessage);
                }

                db.ChangeTracker.Clear();
                var r1 = await db.Recipe.AsNoTracking().SingleAsync(r => r.Id == v1);
                var r2 = await db.Recipe.AsNoTracking().SingleAsync(r => r.Id == v2);
                r2.Status.Should().Be("Locked");
                r2.IsActive.Should().BeTrue();
                r1.Status.Should().Be("Obsolete");
                r1.EffectiveTo.Should().Be(earliest, "bản cũ hết hiệu lực trước ngày áp dụng bản mới");
                var review = await db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessId == v2 && a.BusinessType == RecipeService.ReviewBusinessType);

                using (actor.BeginScope(ActorInfo.ForUser(admin)))
                {
                    var undo = await approvals.Decide(new ApprovalDecideRequest { Id = review.Id, Approve = false, Note = "Giữ công thức cũ" });
                    undo.ResponseCode.Should().Be(200, undo.ResponseMessage);
                }

                db.ChangeTracker.Clear();
                r1 = await db.Recipe.AsNoTracking().SingleAsync(r => r.Id == v1);
                r2 = await db.Recipe.AsNoTracking().SingleAsync(r => r.Id == v2);
                r2.Status.Should().Be("Obsolete");
                r2.IsActive.Should().BeFalse();
                r2.Note.Should().Contain("Hoàn tác bởi COO");
                r1.Status.Should().Be("Locked");
                r1.IsActive.Should().BeTrue();
                r1.EffectiveFrom!.Value.Date.Should().Be(earliest);
                r1.EffectiveTo.Should().BeNull("bản trước hoạt động lại với hiệu lực cũ");
                (await db.StandardCost.AsNoTracking().Where(s => s.DishId == dish).OrderByDescending(s => s.CreatedDate).Select(s => s.RecipeId).FirstAsync())
                    .Should().Be(v1, "giá vốn chuẩn tính lại theo bản trước");

                // Kế hoạch SX đã phát hành chặn áp dụng các ngày tới hết ngày kế hoạch.
                DateTime planned = earliest.AddDays(10);
                Guid ct1Plan = Guid.NewGuid();
                db.ProductionPlan.Add(new ProductionPlan { Id = ct1Plan, PlanNo = "[DEMO]-CT1", PlanDate = planned, ProductionDate = planned, Status = "Released", Note = "[DEMO] CT-1" });
                // SX-1 (D-191 b ①): chặn theo món – ngày đã có lệnh SX của chính món này.
                db.ProductionOrder.Add(new ProductionOrder { Id = Guid.NewGuid(), ProductionPlanId = ct1Plan, DishId = dish, RecipeId = v1, ProductionOrderNo = "[DEMO]-CT1", ProductionOrderNumber = "[DEMO]-CT1", PlannedQty = 1, PlannedStartDate = planned, Status = "Released", Note = "[DEMO] CT-1" });
                using (actor.BeginScope(ActorInfo.ForUser(admin))) { await db.SaveChangesAsync("Insert"); }
                using (actor.BeginScope(ActorInfo.ForUser(admin)))
                {
                    (await recipes.EarliestApplyDateAsync()).Should().Be(planned.AddDays(1));
                    (await recipes.EarliestApplyDateAsync(dish)).Should().Be(planned.AddDays(1), "món đã có lệnh ngày đó");
                    (await recipes.EarliestApplyDateAsync(Guid.NewGuid())).Should().Be(clock.Today, "món chưa có lệnh – món chờ công thức khóa được cho ngày đã phát hành");
                    var blocked = await recipes.CheckApply(v2, planned);
                    blocked.Data!.Blocked.Should().BeTrue();
                    blocked.Data.BlockMessage.Should().Contain(planned.AddDays(1).ToString("dd/MM/yyyy"));
                }

                await tx.RollbackAsync();
            }

            db.ChangeTracker.Clear();
            (await db.Recipe.CountAsync()).Should().Be(recipesBefore, "rollback không để lại dữ liệu");
        }
    }
}
