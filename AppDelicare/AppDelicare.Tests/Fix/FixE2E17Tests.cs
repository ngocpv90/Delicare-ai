using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Fix
{
    /// <summary>
    /// FIX-E2E-1.7 (D-163 i, j): công thức do bếp trưởng lập, COO duyệt; tùy chọn bếp trưởng duyệt cấp 1 bằng cấu hình
    /// <c>BusinessRules:ApprovalSteps:RECIPE_VERSION = [menu-recipe-l1, menu-recipe]</c> (không cấu hình = 1 cấp COO).
    /// </summary>
    public class FixE2E17Tests
    {
        private static async Task<Guid> UserAsync(InMemoryApiFactory f, params string[] links)
        {
            Guid userId = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = userId, UserName = "f17-" + userId.ToString("N")[..6], PassWord = "!NO-LOGIN!", IsActive = true, AccountType = "INTERNAL" });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "F17-" + group.ToString("N")[..6] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = userId, UserGroupId = group });
                foreach (string link in links)
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(m => m.MetaLink == link);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true, LevelShow = 2 };
                        db.ObjectMenu.Add(menu);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = true, AllowEdit = true });
                }
            });
            return userId;
        }

        [Fact]
        public async Task Recipe_can_be_configured_two_levels_kitchen_head_then_coo()
        {
            using var factory = new InMemoryApiFactory();
            factory.Settings["BusinessRules:ApprovalSteps:RECIPE_VERSION:0"] = "menu-recipe-l1";
            factory.Settings["BusinessRules:ApprovalSteps:RECIPE_VERSION:1"] = "menu-recipe";
            using var admin = factory.CreateAuthorizedClient();
            // Bếp trưởng: lập / sửa công thức (menu-recipe Thêm + Sửa) + duyệt cấp 1; COO: duyệt cấp cuối.
            using var kit = factory.CreateAuthorizedClient(await UserAsync(factory, "#/menu-recipe", "#/wf-inbox?type=menu-recipe-l1"));
            using var coo = factory.CreateAuthorizedClient(await UserAsync(factory, "#/wf-inbox?type=menu-recipe"));
            using var cook = factory.CreateAuthorizedClient(await UserAsync(factory, "#/menu-recipe")); // bếp lập + gửi (người gửi không tự duyệt)

            Guid dish = Guid.NewGuid(), ing = Guid.NewGuid(), kg = Guid.NewGuid();
            await factory.SeedAsync(db =>
            {
                db.Dish.Add(new Dish { Id = dish, Code = "F17-MON", Name = "Món F17", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Name = "kg-F17" });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "F17-NL", Name = "NL F17" });
                return Task.CompletedTask;
            });
            Guid recipe = (await cook.PostFormAsync("/api/Recipe/CreateVersion", ("DishId", dish))).Ok().GetProperty("id").GetGuid();
            (await cook.PostFormAsync("/api/RecipeLine/Insert", ("RecipeId", recipe), ("IngredientId", ing), ("Quantity", 10m), ("UnitId", kg))).Ok();
            (await cook.PostFormAsync("/api/Recipe/Submit", ("id", recipe))).Ok();

            var request = await factory.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(r => r.BusinessId == recipe));
            // COO chưa duyệt được khi cấp 1 (bếp trưởng) còn chờ.
            (await coo.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", request.Id), ("Approve", true))).Fail("không có quyền");
            (await kit.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", request.Id), ("Approve", true), ("Note", "Bếp trưởng ok"))).Ok();
            (await factory.QueryAsync(db => db.Recipe.AsNoTracking().SingleAsync(r => r.Id == recipe))).Status.Should().NotBe("Locked");
            (await coo.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", request.Id), ("Approve", true), ("Note", "COO ok"))).Ok();
            (await factory.QueryAsync(db => db.Recipe.AsNoTracking().SingleAsync(r => r.Id == recipe))).Status.Should().Be("Locked");
            admin.Dispose();
        }
    }
}
