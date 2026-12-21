using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Common
{
    /// <summary>
    /// HOME-1 (D-200): bảng việc chung WorkTask – giao trong phạm vi đơn vị mình làm trưởng (OrganizationUnit.ManagerId + con),
    /// Báo xong bắt buộc ghi kết quả (việc người giao), Nhắc chỉ người giao + giãn cách, người ngoài không xem được; Trang chủ là trang đầu.
    /// </summary>
    public class WorkTaskHome1Tests
    {
        private static readonly DateTime Today = new(2034, 12, 13);

        private sealed record Org(Guid Company, Guid Kitchen, Guid Line, Guid Warehouse);

        private static async Task<Org> OrgAsync(InMemoryApiFactory f)
        {
            var o = new Org(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            await f.SeedAsync(db =>
            {
                db.OrganizationUnit.AddRange(
                    new OrganizationUnit { Id = o.Company, Code = "H1-CTY", Name = "Công ty", UnitType = "COMPANY" },
                    new OrganizationUnit { Id = o.Kitchen, Code = "H1-BEP", Name = "Bếp trung tâm", UnitType = "DEPARTMENT", ParentId = o.Company },
                    new OrganizationUnit { Id = o.Line, Code = "H1-TO1", Name = "Tổ nấu 1", UnitType = "TEAM", ParentId = o.Kitchen },
                    new OrganizationUnit { Id = o.Warehouse, Code = "H1-KHO", Name = "Kho", UnitType = "DEPARTMENT", ParentId = o.Company });
                return Task.CompletedTask;
            });
            return o;
        }

        /// <summary>Tài khoản nội bộ + hồ sơ nhân viên ở <paramref name="unit"/>; <paramref name="manages"/> → làm trưởng đơn vị đó.</summary>
        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string name, Guid? unit, bool manages, params (string Screen, bool Add)[] rights)
        {
            Guid user = Guid.NewGuid(), group = Guid.NewGuid(), person = Guid.NewGuid(), emp = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Person.Add(new Person { Id = person, FullName = "NV " + name });
                db.User.Add(new User { Id = user, UserName = name, IsActive = true, AccountType = "INTERNAL", PrimaryGroupId = group, PersonId = person });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "Nhóm " + name, Code = name.ToUpperInvariant() });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                if (unit is { } u)
                {
                    db.Employee.Add(new Employee { Id = emp, PersonId = person, Code = "E-" + name, FullName = "NV " + name, OrganizationUnitId = u, Status = "Active" });
                    if (manages)
                    {
                        (await db.OrganizationUnit.FirstAsync(x => x.Id == u)).ManagerId = emp;
                    }
                }
                foreach (var (screen, add) in rights.Append(("home", false)))
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/" + screen);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = screen, MetaLink = "#/" + screen, LevelShow = 2, OrderShow = 1, IsActive = true };
                        db.ObjectMenu.Add(menu);
                        await db.SaveChangesAsync();
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = add });
                }
            });
            return user;
        }

        /// <summary>Mã HTTP thô (403 / 400 kiểm form không qua LegacyResult – vốn đòi HTTP 200).</summary>
        private static async Task<int> StatusAsync(HttpClient c, string url, params (string Key, object? Value)[] form)
            => (int)(form.Length == 0 ? await c.GetAsync(url) : await c.PostAsync(url, LegacyHttp.Form(form))).StatusCode;

        private static Task<LegacyResult> CreateAsync(HttpClient c, Guid assignee, string title = "Kiểm lại khay sạch", DateTime? due = null)
            => c.PostFormAsync("/api/WorkTask/Create", ("Title", title), ("AssigneeUserId", assignee), ("DueAt", (due ?? Today.AddHours(15)).ToString("s")), ("Severity", "WARN"));

        [Fact]
        public async Task Manager_assigns_within_own_unit_and_children_only()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            var o = await OrgAsync(f);
            Guid chef = await UserAsync(f, "h1.chef", o.Kitchen, true, ("wf-task", true));
            Guid cook = await UserAsync(f, "h1.cook", o.Line, false);
            Guid keeper = await UserAsync(f, "h1.keeper", o.Warehouse, false);
            Guid noUnit = await UserAsync(f, "h1.nounit", o.Kitchen, false, ("wf-task", true));

            using var c = f.CreateAuthorizedClient(chef);
            var opt = (await c.GetResultAsync("/api/WorkTask/GetAssignOptions")).Ok();
            opt.GetProperty("canAssign").GetBoolean().Should().BeTrue();
            var users = opt.GetProperty("listUser").EnumerateArray().Select(x => x.GetProperty("id").GetGuid()).ToList();
            users.Should().Contain(cook, "tổ nấu là đơn vị con của Bếp").And.NotContain(keeper, "Kho ngoài phạm vi trưởng bếp");

            (await CreateAsync(c, cook)).Ok().GetProperty("taskNo").GetString().Should().StartWith("CV-");
            (await CreateAsync(c, keeper)).Fail();
            (await StatusAsync(c, "/api/WorkTask/Create", ("Title", " "), ("AssigneeUserId", cook), ("DueAt", Today.AddHours(15).ToString("s")))).Should().Be(400, "thiếu tiêu đề");
            (await CreateAsync(c, cook, due: Today.AddDays(-1))).Fail();

            // Có quyền Thêm nhưng không làm trưởng đơn vị nào → không giao được (D-200 g).
            using var n = f.CreateAuthorizedClient(noUnit);
            (await n.GetResultAsync("/api/WorkTask/GetAssignOptions")).Ok().GetProperty("canAssign").GetBoolean().Should().BeFalse();
            (await StatusAsync(n, "/api/WorkTask/Create", ("Title", "x"), ("AssigneeUserId", cook), ("DueAt", Today.AddHours(15).ToString("s")))).Should().Be(403);
        }

        [Fact]
        public async Task Waste_anomaly_source_key_blocks_duplicate_while_open_and_rejects_foreign_prefix()
        {
            // HHN-1 (D-203 i): "Giao xử lý" bất thường hao hụt = WorkTask có SourceKey (số phiếu + khâu) – chống giao trùng khi việc cũ chưa xong.
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            var o = await OrgAsync(f);
            Guid chef = await UserAsync(f, "h1.wchef", o.Kitchen, true, ("wf-task", true));
            Guid cook = await UserAsync(f, "h1.wcook", o.Line, false);
            using var c = f.CreateAuthorizedClient(chef);
            (string, object?)[] Form(string key) => [("Title", "Xử lý hao hụt sơ chế"), ("AssigneeUserId", cook), ("DueAt", Today.AddHours(15).ToString("s")),
                ("SourceKey", key), ("SourceRoute", "#/dash-waste?tab=ov")];
            var first = (await c.PostFormAsync("/api/WorkTask/Create", Form("WASTE:PREP:SC-341213-0001:abc"))).Ok();
            string no = first.GetProperty("taskNo").GetString()!;
            first.GetProperty("sourceRoute").GetString().Should().Be("#/dash-waste?tab=ov");
            (await c.PostFormAsync("/api/WorkTask/Create", Form("WASTE:PREP:SC-341213-0001:abc"))).Fail(no);
            (await c.PostFormAsync("/api/WorkTask/Create", Form("WASTE:PREP:SC-341213-0002:abc"))).Ok();
            (await c.PostFormAsync("/api/WorkTask/Create", Form("QA:giả"))).Fail("Nguồn việc không hợp lệ");
            // ACC-UI-1 (D-204): Giao việc từ 3 màn Kế toán dùng tiền tố ACC-CAUSE / ACC-RECON / ACC-PERIOD.
            foreach (string k in new[] { "ACC-CAUSE:2034-12:NO_AMIS_CODE", "ACC-RECON:2034-12", "ACC-PERIOD:2034-12:SENT" })
            {
                (await c.PostFormAsync("/api/WorkTask/Create", Form(k))).Ok();
                (await c.PostFormAsync("/api/WorkTask/Create", Form(k))).Fail("đã được giao xử lý");
            }
            await using var scope = f.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDelicare.Data.Connection.DatabaseContext>();
            (await db.WorkTask.AsNoTracking().SingleAsync(t => t.TaskNo == no)).SourceKey.Should().Be("WASTE:PREP:SC-341213-0001:abc");
        }

        [Fact]
        public async Task Assignee_accepts_and_must_write_result_assigner_nudges_outsider_is_forbidden()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            var o = await OrgAsync(f);
            Guid chef = await UserAsync(f, "h2.chef", o.Kitchen, true, ("wf-task", true));
            Guid cook = await UserAsync(f, "h2.cook", o.Line, false);
            Guid keeper = await UserAsync(f, "h2.keeper", o.Warehouse, false);

            using var boss = f.CreateAuthorizedClient(chef);
            using var me = f.CreateAuthorizedClient(cook);
            using var other = f.CreateAuthorizedClient(keeper);
            Guid id = (await CreateAsync(boss, cook)).Ok().GetProperty("id").GetGuid();

            var board = (await me.GetResultAsync("/api/WorkTask/GetBoard")).Ok();
            board.GetProperty("listMine").EnumerateArray().Select(t => t.GetProperty("id").GetGuid()).Should().Contain(id);
            (await boss.GetResultAsync("/api/WorkTask/GetBoard")).Ok().GetProperty("listSent").EnumerateArray().Select(t => t.GetProperty("id").GetGuid()).Should().Contain(id);
            (await StatusAsync(other, $"/api/WorkTask/GetById?id={id}")).Should().Be(403);
            (await StatusAsync(other, "/api/WorkTask/Done", ("Id", id), ("Note", "xong"))).Should().Be(403);

            (await me.PostFormAsync("/api/WorkTask/Accept", ("Id", id))).Ok().GetProperty("status").GetString().Should().Be(WorkTaskCode.Doing);
            (await StatusAsync(me, "/api/WorkTask/Nudge", ("Id", id))).Should().Be(403, "chỉ người giao được nhắc");
            (await boss.PostFormAsync("/api/WorkTask/Nudge", ("Id", id))).Ok();
            (await boss.PostFormAsync("/api/WorkTask/Nudge", ("Id", id))).Fail("nhắc lại");

            (await me.PostFormAsync("/api/WorkTask/Done", ("Id", id))).Fail();
            var done = (await me.PostFormAsync("/api/WorkTask/Done", ("Id", id), ("Note", "Đã rửa lại 40 khay"))).Ok();
            done.GetProperty("status").GetString().Should().Be(WorkTaskCode.Done);
            done.GetProperty("resultNote").GetString().Should().Be("Đã rửa lại 40 khay");
            (await boss.PostFormAsync("/api/WorkTask/Nudge", ("Id", id))).Fail();
            (await boss.PostFormAsync("/api/WorkTask/Cancel", ("Id", id), ("Note", "thôi"))).Fail();

            var row = await f.QueryAsync(db => db.WorkTask.AsNoTracking().FirstAsync(t => t.Id == id));
            row.DoneByUserId.Should().Be(cook);
            row.AssignedByUserId.Should().Be(chef);
        }

        /// <summary>BOT-OFF-2 (D-208 e, "phát hiện 2"): người nhận CHƯA liên kết bot – dòng kênh WEB giữ giới hạn "nhắc ≤ 1 lần / 2 giờ" kể cả khi mất bộ nhớ đệm (khởi động lại API).</summary>
        [Fact]
        public async Task Nudge_limit_holds_for_unlinked_assignee_after_cache_loss_via_web_row()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            Guid web = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.IntegrationChannel.Add(new IntegrationChannel { Id = web, ChannelCode = "WEB", ChannelName = "Thông báo web", ProviderCode = "WEB", EnvironmentCode = "Development", ChannelStatus = "Active", ConfigJson = "{}" });
                return Task.CompletedTask;
            });
            var o = await OrgAsync(f);
            Guid chef = await UserAsync(f, "h9.chef", o.Kitchen, true, ("wf-task", true));
            Guid cook = await UserAsync(f, "h9.cook", o.Line, false);
            using var boss = f.CreateAuthorizedClient(chef);
            Guid id = (await CreateAsync(boss, cook)).Ok().GetProperty("id").GetGuid();

            (await boss.PostFormAsync("/api/WorkTask/Nudge", ("Id", id))).Ok();
            f.Services.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>().Remove($"WT-NUDGE:{id:N}");
            (await boss.PostFormAsync("/api/WorkTask/Nudge", ("Id", id))).Fail("nhắc lại");
            f.Clock.FixedNow = Today.AddHours(11).AddMinutes(1);
            (await boss.PostFormAsync("/api/WorkTask/Nudge", ("Id", id))).Ok();

            var rows = await f.QueryAsync(db => db.OutboundMessage.AsNoTracking().Where(m => m.IntegrationChannelId == web && m.MessageType == "WORK_TASK_NUDGE").ToListAsync());
            rows.Should().HaveCount(2).And.OnlyContain(r => r.RecipientExternalId == cook.ToString());
        }

        [Fact]
        public async Task Every_internal_user_lands_on_trang_chu_and_my_month_hides_without_employee()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            var o = await OrgAsync(f);
            Guid cook = await UserAsync(f, "h3.cook", o.Kitchen, false);
            Guid bare = await UserAsync(f, "h3.bare", null, false);
            foreach (var u in new[] { cook, bare })
            {
                using var c = f.CreateAuthorizedClient(u);
                (await c.GetResultAsync("/api/User/GetCurrent")).Ok().GetProperty("homeScreen").GetString().Should().Be("home");
                (await c.GetResultAsync("/api/MyTask/GetMine")).Ok();
                var flow = (await c.GetResultAsync("/api/Agent/GetHomeFlow")).Ok();
                flow.GetProperty("listStep").GetArrayLength().Should().Be(12);
                flow.GetProperty("listMine").GetArrayLength().Should().Be(0, "nhóm không có trong bảng khâu");
            }
            using var nb = f.CreateAuthorizedClient(bare);
            (await nb.GetResultAsync("/api/AttendanceEvent/GetMyMonth")).Ok().GetProperty("hasEmployee").GetBoolean().Should().BeFalse();
            using var nc = f.CreateAuthorizedClient(cook);
            (await nc.GetResultAsync("/api/AttendanceEvent/GetMyMonth")).Ok().GetProperty("hasEmployee").GetBoolean().Should().BeTrue();
        }
    }
}
