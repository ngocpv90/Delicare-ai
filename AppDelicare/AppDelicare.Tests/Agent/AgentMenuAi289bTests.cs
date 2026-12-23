using System.Net;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// AI-28.9b (D-215 a, b, h): Trợ lý là mục riêng; "Vận hành trợ lý" (ai-agents + tab Lịch chạy / Nhật ký) chỉ FIN-IT quản lý; CEO giữ Chi phí &amp; hạn mức (qua link)
    /// + Báo cáo ngày; COO thôi các tab quản lý; Luồng liên phòng (ai-flow) giữ cho CEO / COO (điều kiện giao việc toàn công ty); quyền dùng Trợ lý không đổi.
    /// </summary>
    public class AgentMenuAi289bTests
    {
        /// <summary>Vai "trưởng" cộng thêm quyền nhóm gốc (D-202 d – HeadBase).</summary>
        private static bool Access(string role, string link) =>
            (PermissionStandard.Matrix.TryGetValue(role, out var m) && m.TryGetValue(link, out string? b) && b.Length > 0 && b[0] == '1')
            || (PermissionStandard.HeadBase.TryGetValue(role, out string? baseRole) && Access(baseRole, link));

        private static string[] Holders(string link) => [.. PermissionStandard.Role20.Where(r => Access(r, link)).OrderBy(r => r)];

        [Fact]
        public void Standard_matrix_follows_D215_h_for_all_20_roles()
        {
            Holders("#/ai-agents").Should().Equal(["FIN-IT"], "D-215 h: FIN-IT quản lý Vận hành trợ lý");
            Holders("#/ai-schedule").Should().Equal(["FIN-IT"]);
            Holders("#/ai-agent-log").Should().Equal(["FIN-IT"]);
            Holders("#/ai-cost").Should().BeEquivalentTo(["CEO", "FIN-IT"], "CEO xem tổng chi phí qua link, COO thôi");
            Holders("#/ai-bao-cao-ngay").Should().Equal(["CEO"], "Báo cáo ngày mặc định chỉ CEO");
            Holders("#/ai-flow").Should().BeEquivalentTo(["CEO", "COO", "FIN-IT"], "Luồng liên phòng = điều kiện giao việc toàn công ty (D-200 g)");
            foreach (string role in new[] { "CEO", "CEO-PMO", "COO", "FIN-IT", "SAL-HEAD", "OPS-SCM-HEAD", "OPS-KIT", "OPS-KIT-HEAD", "OPS-LOG", "QA", "FIN-ACC", "FIN-HR" })
            {
                Access(role, "#/ai-bot-tro-ly").Should().BeTrue($"{role}: quyền dùng Trợ lý không đổi (D-215 h)");
            }
            foreach (string role in new[] { "OPS-DRV", "SEC" })
            {
                Access(role, "#/ai-bot-tro-ly").Should().BeFalse($"{role}: chưa có quyền dùng Trợ lý");
            }
        }

        private static async Task<Guid> UserWithRoleAsync(InMemoryApiFactory f, string role)
        {
            Guid u = Guid.NewGuid(), g = Guid.NewGuid();
            var links = PermissionStandard.Matrix[role].Where(kv => kv.Key.StartsWith("#/ai-") && kv.Value[0] == '1').ToList();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = u, UserName = "ai289b-" + role.ToLowerInvariant(), PassWord = "!NO-LOGIN!", IsActive = true, AccountType = "INTERNAL" });
                db.UserGroup.Add(new UserGroup { Id = g, Name = "G289b-" + role, Code = "G289b-" + role });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = u, UserGroupId = g });
                foreach (var (link, bits) in links)
                {
                    var m = await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(x => x.MetaLink == link);
                    if (m == null)
                    {
                        m = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, LevelShow = 2, IsActive = true };
                        db.ObjectMenu.Add(m);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = g, ObjectMenuId = m.Id, AllowAccess = true, AllowAdd = bits[1] == '1', AllowEdit = bits[2] == '1' });
                }
            });
            return u;
        }

        [Theory]
        [InlineData("COO", false, false, false, true)]
        [InlineData("CEO", false, true, true, true)]
        [InlineData("FIN-IT", true, true, false, true)]
        public async Task Role_reaches_only_its_tabs(string role, bool manage, bool cost, bool report, bool flow)
        {
            using var f = await AgentToolsAi3Tests.FactoryAsync();
            f.CreateAuthorizedClient().Dispose();
            using var c = f.CreateAuthorizedClient(await UserWithRoleAsync(f, role));
            HttpStatusCode Ok(bool b) => b ? HttpStatusCode.OK : HttpStatusCode.Forbidden;
            (await c.GetAsync("/api/Agent/GetMonitor?period=today")).StatusCode.Should().Be(Ok(manage), $"{role}: Tổng quan Vận hành trợ lý");
            (await c.GetAsync("/api/Agent/GetActivity")).StatusCode.Should().Be(Ok(manage), $"{role}: Nhật ký");
            (await c.GetAsync("/api/Agent/GetCost")).StatusCode.Should().Be(Ok(cost), $"{role}: Chi phí & hạn mức");
            (await c.GetAsync("/api/Agent/GetUsageReport")).StatusCode.Should().Be(Ok(report), $"{role}: Báo cáo ngày");
            (await c.GetAsync("/api/Agent/GetFlowDay")).StatusCode.Should().Be(Ok(flow), $"{role}: Luồng liên phòng");
        }
    }
}
