using System.Text.Json.Nodes;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Agent;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Fix
{
    /// <summary>
    /// FIX-E2E-1.5 (D-163 e, j – #13): lệnh agent về đúng phòng ban – hộp duyệt "Lệnh của agent" chỉ hiện cho người có quyền thao tác trên màn đích
    /// của lệnh (giữ lô → người có quyền Duyệt màn lô); mở hộp duyệt thì đề xuất quá hạn tự đóng.
    /// </summary>
    public class FixE2E15Tests
    {
        private static async Task<Guid> UserAsync(InMemoryApiFactory f, params string[] screens)
        {
            Guid userId = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = userId, UserName = "f15-" + userId.ToString("N")[..6], PassWord = "!NO-LOGIN!", IsActive = true, AccountType = "INTERNAL" });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "F15-" + group.ToString("N")[..6] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = userId, UserGroupId = group });
                foreach (var screen in screens)
                {
                    string link = "#/" + screen;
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

        private static async Task<List<Guid>> PendingAsync(InMemoryApiFactory f, Guid user)
        {
            using var scope = f.Services.CreateScope();
            using var actor = scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(user));
            var r = await scope.ServiceProvider.GetRequiredService<IApprovalRequestService>().GetMyPending("ai-agent-cmd");
            r.ResponseCode.Should().Be(200, r.ResponseMessage);
            return r.ListData!.Select(x => x.Id).ToList();
        }

        [Fact]
        public void Lookup_lists_needed_by_role_screens_are_readable_without_opening_cost_tables()
        {
            AppDelicare.WebApi.Security.PermissionConvention.LookupScreensOf("Employee").Should().Contain(["scm-purchase", "scm-stockcount"], "#61 / #76 tên người đề nghị (PM-1: màn Mua hàng), người phụ trách kiểm kê");
            AppDelicare.WebApi.Security.PermissionConvention.LookupScreensOf("ProductionPlan").Should().Contain("prod-batch", "#71 OPS-MNT xem mẻ đọc kế hoạch");
            AppDelicare.WebApi.Security.PermissionConvention.LookupScreensOf("SupplierMaterial").Should().NotContain("menu-dish", "giá NCC không mở cho người chỉ xem món");
            // UF2-Y (G2-QY-2): OPS-WH / OPS-LOG xem Sổ ATTP đọc tên bộ kiểm tra, mục kiểm tra.
            AppDelicare.WebApi.Security.PermissionConvention.LookupScreensOf("FoodSafetyChecklist").Should().Contain(["qc-book", "qc-record", "qc-checklist-result"]);
            AppDelicare.WebApi.Security.PermissionConvention.LookupScreensOf("FoodSafetyChecklistItem").Should().Contain(["qc-book", "qc-record"]);
        }

        [Fact]
        public async Task Agent_command_goes_only_to_users_with_rights_on_target_screen_and_expires_when_inbox_opens()
        {
            using var f = await AgentToolsAi3Tests.FactoryAsync();
            await f.SeedAsync(db =>
            {
                Guid uom = Guid.NewGuid(), sup = Guid.NewGuid(), ing = Guid.NewGuid();
                db.UnitMeasure.Add(new UnitMeasure { Id = uom, Code = "KG-F15", Name = "kg" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "NCC-F15", Name = "NCC F15", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "NL-F15", Name = "Thịt F15", BaseUomId = uom, PurchaseUomId = uom });
                db.MaterialLot.Add(new MaterialLot { Id = Guid.NewGuid(), LotNumber = "LO-F15-01", LotNo = "LO-F15-01", IngredientId = ing, SupplierId = sup, Status = "Available", ReceivedDate = DateTime.Today });
                return Task.CompletedTask;
            });
            f.CreateAuthorizedClient().Dispose();
            Guid qa = await UserAsync(f, "wf-inbox?type=ai-agent-cmd", "scm-lot", "wf-inbox?type=scm-lot");
            Guid plan = await UserAsync(f, "wf-inbox?type=ai-agent-cmd", "prod-plan");

            var r = await AgentToolsAi3Tests.Call(f, "QA", "propose_hold_lot", new { so_lo = "LO-F15-01", ly_do = "Nhiệt độ nhận 9°C" });
            r.Status.Should().Be(200, r.Message);
            Guid id = Guid.Parse(((JsonNode)r.Data!)["approvalRequestId"]!.GetValue<string>());

            (await PendingAsync(f, qa)).Should().Contain(id, "lệnh giữ lô về người có quyền duyệt màn lô (QA)");
            (await PendingAsync(f, plan)).Should().NotContain(id, "kế hoạch không có quyền màn lô → không thấy lệnh QA");

            f.Clock.FixedNow = DateTime.Now.AddDays(1);
            (await PendingAsync(f, qa)).Should().NotContain(id, "quá hạn → tự đóng khi mở hộp duyệt");
            (await f.QueryAsync(db => db.ApprovalRequest.SingleAsync(a => a.Id == id))).RequestStatus.Should().Be("Cancelled");
        }
    }
}
