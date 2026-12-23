using System.Net;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Integration.PurchaseSlipTestHelpers;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// MH-1.9 (D-217 c, k): mục Đơn mua hàng (#/scm-po) không lên thanh bên (giữ IsActive = 1 + quyền – TabItems) nên vai đang chỉ Xem đơn mua vẫn xem được đơn;
    /// chỉ người có quyền Duyệt mục Phê duyệt › Phiếu mua (mặc định CEO) duyệt được – phiếu đang chờ không gắn người duyệt nên không mất khi bỏ COO.
    /// Ma trận 20 vai (COO 0000000, CEO 1010000, OPS-WH Xem đơn mua…) kiểm ở D79MatrixSqlTests.
    /// </summary>
    public class Mh19PurchaseMenuRightsTests
    {
        private static readonly DateTime Now = new(2027, 3, 1, 9, 0, 0);
        private static readonly DateTime D2 = Now.Date.AddDays(2);

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string name, params (string Link, bool Edit)[] menus)
        {
            Guid userId = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = userId, UserName = name + "-" + userId.ToString("N")[..6], IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "M19-" + group.ToString("N")[..6] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = userId, UserGroupId = group });
                foreach (var (link, edit) in menus)
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(m => m.MetaLink == link);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true, LevelShow = 2 };
                        db.ObjectMenu.Add(menu);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = edit, AllowEdit = edit });
                }
            });
            return userId;
        }

        [Fact]
        public async Task Purchase_order_view_right_still_works_for_view_only_roles()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            Guid viewer = await UserAsync(f, "kho19", ("#/scm-po", false));
            Guid none = await UserAsync(f, "khac19", ("#/scm-gr", false));

            using var c = f.CreateAuthorizedClient(viewer);
            var r = await c.GetAsync("/api/PurchaseOrder/GetAll?Page=1&PageSize=5");
            r.StatusCode.Should().Be(HttpStatusCode.OK, "mục Đơn mua hàng không lên thanh bên nhưng giữ dòng + quyền – vai chỉ Xem đơn mua vẫn xem được (D-217 c)");
            using var n = f.CreateAuthorizedClient(none);
            (await n.GetAsync("/api/PurchaseOrder/GetAll?Page=1&PageSize=5")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Only_approver_of_purchase_slip_decides_and_pending_slip_is_not_bound_to_a_person()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            var s = await f.SeedPricedAsync("M19" + Guid.NewGuid().ToString("N")[..4], 1, 1);
            Guid buyer = await UserAsync(f, "kd19", ("#/scm-purchase", true));
            Guid seeOnly = await UserAsync(f, "coo19", ("#/wf-inbox?type=scm-pm", false)); // như COO sau MH-1.9: còn thấy (nếu admin để) nhưng không có quyền Duyệt
            Guid ceo = await UserAsync(f, "ceo19", ("#/wf-inbox?type=scm-pm", true));
            using var b = f.CreateAuthorizedClient(buyer);
            var slip = await b.CreateSlipAsync(new SlipLine(s.Ingredients[0], D2, 10m, s.Unit, s.Suppliers[0]));

            // Phiếu chờ duyệt không gắn người / vai duyệt cụ thể → đổi người duyệt trên ma trận quyền không làm mất phiếu.
            var steps = await f.QueryAsync(db => db.ApprovalStep.AsNoTracking()
                .Where(x => db.ApprovalRequest.Any(a => a.Id == x.ApprovalRequestId && a.BusinessId == slip.SlipId())).ToListAsync());
            steps.Should().OnlyContain(x => x.ApproverUserId == null && x.ApproverRoleCode == null);

            using var coo = f.CreateAuthorizedClient(seeOnly);
            (await coo.DecideSlipAsync(slip.SlipId(), true)).Code.Should().NotBe(200, "không có quyền Duyệt phiếu mua");
            using var boss = f.CreateAuthorizedClient(ceo);
            (await boss.DecideSlipAsync(slip.SlipId(), true)).Ok();
        }
    }
}
