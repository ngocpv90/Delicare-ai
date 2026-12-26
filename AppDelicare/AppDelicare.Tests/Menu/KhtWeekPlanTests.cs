using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// KHT (D-228 – anh chốt 2026-12-26): Kế hoạch tuần. Công tắc <c>BusinessRules:WeekPlan:Enabled</c> bật trong test này (mặc định tắt – test cũ giữ nguyên).
    /// AC4: thực đơn duyệt hai cấp COO → Tổng giám đốc, COO duyệt chưa công bố, một người không duyệt cả hai cấp, gọi thẳng API cũng chặn.
    /// AC5: thực đơn chưa công bố → chặn gửi khách / trình kế hoạch ở máy chủ. AC7: bảng khác biệt đúng số thay đổi. AC11: tiền không có trong dữ liệu trả về.
    /// </summary>
    public class KhtWeekPlanTests
    {
        private static readonly DateTime Week = new(2034, 11, 6);   // thứ Hai

        private sealed record Seed(InMemoryApiFactory F, Dictionary<string, Guid> Cat, Dictionary<string, List<Guid>> Dishes);

        private static async Task<Seed> SeedAsync(bool on)
        {
            var f = new InMemoryApiFactory();
            f.Settings["BusinessRules:WeekPlan:Enabled"] = on ? "true" : "false";
            f.Clock.FixedNow = Week.AddDays(-7).AddHours(9);
            string k = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            var cat = TdmWeekRulesTests.CatNames.ToDictionary(n => n, _ => Guid.NewGuid());
            var dishes = TdmWeekRulesTests.CatNames.ToDictionary(n => n, _ => Enumerable.Range(0, 10).Select(_ => Guid.NewGuid()).ToList());
            await f.SeedAsync(db =>
            {
                int n = 0;
                foreach (var name in TdmWeekRulesTests.CatNames)
                {
                    db.DishCategory.Add(new DishCategory { Id = cat[name], Code = $"KC{n}{k}", Name = name });
                    for (int i = 0; i < dishes[name].Count; i++)
                    {
                        db.Dish.Add(new Dish { Id = dishes[name][i], Code = $"K{n}{i}{k}", Name = $"{name} {i} {k}", DishCategoryId = cat[name], StandardCost = 3000m, Status = "Active" });
                        db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dishes[name][i], VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                    }
                    n++;
                }
                return Task.CompletedTask;
            });
            return new Seed(f, cat, dishes);
        }

        /// <summary>Người dùng thường: quyền Thực đơn tuần + Đăng ký suất tuần (Sửa) + các mục duyệt / tiền được chỉ định.</summary>
        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string groupCode, params string[] links)
        {
            Guid user = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = user, UserName = "kht-" + groupCode.ToLowerInvariant() + "-" + user.ToString("N")[..6], IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Code = groupCode, Name = "Nhóm " + groupCode + " " + group.ToString("N")[..4] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                async Task<ObjectMenu> MenuOf(string link)
                {
                    var m = await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(x => x.MetaLink == link);
                    if (m == null)
                    {
                        m = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true, LevelShow = 2 };
                        db.ObjectMenu.Add(m);
                    }
                    return m;
                }
                foreach (var link in new[] { "#/menu-menu", "#/crm-order-week", "#/crm-order", "#/week-plan" }.Concat(links))
                {
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = (await MenuOf(link)).Id, AllowAccess = true, AllowAdd = true, AllowEdit = true });
                }
            });
            return user;
        }

        private static string Approve(string screen) => IPermissionService.ApproveMenuPrefix + screen;

        private static async Task<Guid> SubmittedMenuAsync(HttpClient c)
        {
            Guid menuId = (await c.PostFormAsync("/api/Menu/CreateWeek", ("WeekStart", Week.ToString("yyyy-MM-dd")), ("Mode", "DISH"))).Ok().GetProperty("menuId").GetGuid();
            (await c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId))).Ok();
            (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Ok();
            return menuId;
        }

        private static Task<JsonElement> WeekAsync(HttpClient c) => c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}").ContinueWith(t => t.Result.Ok());

        [Fact]
        public async Task Menu_needs_coo_then_ceo_coo_does_not_publish_and_one_person_cannot_do_both()
        {
            var s = await SeedAsync(on: true);
            using (s.F)
            {
                Guid kd = await UserAsync(s.F, "SAL-SALES");
                Guid coo = await UserAsync(s.F, "COO", Approve("week-plan-menu-l1"), Approve("week-plan-menu-l2"));
                Guid ceo = await UserAsync(s.F, "CEO", Approve("week-plan-menu-l2"));
                using var ck = s.F.CreateAuthorizedClient(kd);
                using var co = s.F.CreateAuthorizedClient(coo);
                using var cc = s.F.CreateAuthorizedClient(ceo);
                Guid menuId = await SubmittedMenuAsync(ck);
                var req = await s.F.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessId == menuId && a.BusinessType == WeekPlanRules.MenuBusinessType));
                req.CurrentStepNo.Should().Be(1);

                // Người lập không tự duyệt; CEO không duyệt trước COO (cả qua API Phê duyệt chung).
                (await ck.PostAsync("/api/Menu/ApprovePublish", new FormUrlEncodedContent([new("Id", menuId.ToString()), new("Seen", "true")]))).StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
                (await cc.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Fail();
                (await cc.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", req.Id), ("Approve", true))).Fail();

                // COO duyệt cấp 1 → CHƯA công bố, chờ Tổng giám đốc.
                (await co.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Ok();
                (await s.F.QueryAsync(db => db.Menu.Where(m => m.Id == menuId).Select(m => m.Status).SingleAsync())).Should().Be("Draft");
                var w = await WeekAsync(cc);
                w.GetProperty("approvalStepNo").GetInt32().Should().Be(2);
                w.GetProperty("weekStateName").GetString().Should().Be("Chờ Tổng giám đốc duyệt");

                // COO (có cả quyền cấp 2) không duyệt tiếp cấp 2 – kể cả gọi thẳng API.
                (await co.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Fail("cấp sau phải do người khác duyệt");
                (await co.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", req.Id), ("Approve", true))).Fail("cấp sau phải do người khác duyệt");

                // Tổng giám đốc duyệt → công bố.
                (await cc.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Ok();
                (await s.F.QueryAsync(db => db.Menu.Where(m => m.Id == menuId).Select(m => m.Status).SingleAsync())).Should().Be("Published");
            }
        }

        [Fact]
        public async Task Return_needs_reason_and_recall_by_editor_reopens_menu()
        {
            var s = await SeedAsync(on: true);
            using (s.F)
            {
                Guid kd = await UserAsync(s.F, "SAL-SALES");
                Guid coo = await UserAsync(s.F, "COO", Approve("week-plan-menu-l1"));
                using var ck = s.F.CreateAuthorizedClient(kd);
                using var co = s.F.CreateAuthorizedClient(coo);
                Guid menuId = await SubmittedMenuAsync(ck);
                (await co.PostFormAsync("/api/Menu/ReturnWeek", ("Id", menuId))).Fail();
                (await co.PostFormAsync("/api/Menu/ReturnWeek", ("Id", menuId), ("Note", "Đổi món canh thứ Ba"))).Ok();
                (await WeekAsync(ck)).GetProperty("weekState").GetString().Should().Be("RETURNED");
                (await ck.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Ok();
                (await ck.PostFormAsync("/api/Menu/RecallWeek", ("Id", menuId))).Ok();
                (await WeekAsync(ck)).GetProperty("weekState").GetString().Should().Be("DRAFT");
                (await s.F.QueryAsync(db => db.ApprovalRequest.CountAsync(a => a.BusinessId == menuId && ApprovalRequestService.OpenStatuses.Contains(a.RequestStatus)))).Should().Be(0);
            }
        }

        [Fact]
        public async Task Unpublished_menu_blocks_send_customer_and_plan_submit_on_server()
        {
            var s = await SeedAsync(on: true);
            using (s.F)
            {
                Guid kd = await UserAsync(s.F, "SAL-SALES");
                using var ck = s.F.CreateAuthorizedClient(kd);
                await SubmittedMenuAsync(ck);
                (await LegacyResult.ReadAsync(await ck.PostAsync("/api/Order/SendWeek", System.Net.Http.Json.JsonContent.Create(new { weekStart = Week, customerId = Guid.NewGuid(), listDeliveryLocationId = new[] { Guid.NewGuid() } })))).Fail("chưa được Tổng giám đốc duyệt công bố");
                (await ck.PostFormAsync("/api/WeekPlan/Submit", ("WeekStart", Week.ToString("yyyy-MM-dd")))).Fail("chưa được Tổng giám đốc duyệt công bố");
                var d = (await ck.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={Week:yyyy-MM-dd}")).Ok();
                d.GetProperty("locks").TryGetProperty("sendCustomer", out _).Should().BeTrue();
                d.GetProperty("item").GetProperty("state").GetString().Should().Be("MENU_WAIT");
            }
        }

        [Fact]
        public async Task Switch_off_keeps_old_single_level_and_no_week_plan_block()
        {
            var s = await SeedAsync(on: false);
            using (s.F)
            {
                Guid kd = await UserAsync(s.F, "SAL-SALES");
                Guid coo = await UserAsync(s.F, "COO", Approve("menu-menu"));
                using var ck = s.F.CreateAuthorizedClient(kd);
                using var co = s.F.CreateAuthorizedClient(coo);
                Guid menuId = await SubmittedMenuAsync(ck);
                (await s.F.QueryAsync(db => db.ApprovalRequest.CountAsync(a => a.BusinessId == menuId))).Should().Be(0);
                (await co.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Ok();
                (await s.F.QueryAsync(db => db.Menu.Where(m => m.Id == menuId).Select(m => m.Status).SingleAsync())).Should().Be("Published");
                (await ck.PostFormAsync("/api/WeekPlan/Submit", ("WeekStart", Week.ToString("yyyy-MM-dd")))).Fail("chưa được bật");
            }
        }

        [Fact]
        public async Task Money_is_not_returned_without_money_right()
        {
            var s = await SeedAsync(on: true);
            using (s.F)
            {
                Guid kd = await UserAsync(s.F, "SAL-SALES");
                Guid head = await UserAsync(s.F, "SAL-HEAD", "#/" + WeekPlanRules.MoneyScreenId);
                using var ck = s.F.CreateAuthorizedClient(kd);
                using var ch = s.F.CreateAuthorizedClient(head);
                var list = (await ck.GetResultAsync("/api/WeekPlan/GetList")).Ok();
                list.GetProperty("canSeeMoney").GetBoolean().Should().BeFalse();
                list.GetProperty("listData").EnumerateArray().All(x => x.GetProperty("revenue").ValueKind == JsonValueKind.Null && x.GetProperty("profit").ValueKind == JsonValueKind.Null).Should().BeTrue();
                (await ch.GetResultAsync("/api/WeekPlan/GetList")).Ok().GetProperty("canSeeMoney").GetBoolean().Should().BeTrue();
                var margin = (await ck.GetResultAsync($"/api/Menu/GetWeekMargin?WeekStart={Week:yyyy-MM-dd}")).Ok();
                margin.GetProperty("moneyHidden").GetBoolean().Should().BeTrue();
                (await ch.GetResultAsync($"/api/Menu/GetWeekMargin?WeekStart={Week:yyyy-MM-dd}")).Ok().GetProperty("moneyHidden").GetBoolean().Should().BeFalse();
            }
        }

        [Fact]
        public void Diff_lists_exactly_one_portion_and_one_dish_change()
        {
            Guid loc = Guid.NewGuid();
            var before = new WeekPlanService.PlanSnap
            {
                Menu = [new() { D = 1, M = "TRUA", Dishes = "Gà rang · Canh bí" }, new() { D = 2, M = "TRUA", Dishes = "Cá kho" }],
                Cells = [new() { L = loc, N = "Khách A › Bếp 1", D = "2034-11-06", M = "TRUA", MN = "Trưa", Q = 100 }, new() { L = loc, N = "Khách A › Bếp 1", D = "2034-11-07", M = "TRUA", MN = "Trưa", Q = 80 }],
            };
            var after = new WeekPlanService.PlanSnap
            {
                Menu = [new() { D = 1, M = "TRUA", Dishes = "Gà rang · Canh chua" }, new() { D = 2, M = "TRUA", Dishes = "Cá kho" }],
                Cells = [new() { L = loc, N = "Khách A › Bếp 1", D = "2034-11-06", M = "TRUA", MN = "Trưa", Q = 101 }, new() { L = loc, N = "Khách A › Bếp 1", D = "2034-11-07", M = "TRUA", MN = "Trưa", Q = 80 }],
            };
            var diff = WeekPlanService.Diff(before, after);
            diff.Should().HaveCount(2);
            diff.Select(x => x.Kind).Should().BeEquivalentTo(["Thực đơn", "Số suất"]);
            diff.Single(x => x.Kind == "Số suất").After.Should().Be("101");
            WeekPlanService.Diff(before, before).Should().BeEmpty();
        }

        private static WeekPlanService.WeekFacts Facts(DateTime now, bool published, ApprovalRequest? open = null, ApprovalRequest? approved = null, int changed = 0,
            string menuState = "PUBLISHED", int points = 2, int confirmed = 2)
            => new()
            {
                Monday = Week, Today = now.Date, Now = now, LockAt = Week.AddDays(-3).AddHours(20),
                Menu = new MenuWeekListItemModel { WeekStart = Week, MenuId = Guid.NewGuid(), WeekState = menuState, TotalCells = 10, FilledCells = 10 },
                MenuPublished = published,
                Order = new OrderWeekListItemModel { WeekStart = Week, PointCount = points, ConfirmedPoints = confirmed, TotalWeek = 500 },
                PlanOpen = open, PlanApproved = approved, PlanLastClosed = approved, ChangedSinceApproved = changed, CanSalesEdit = true,
            };

        [Fact]
        public void Week_state_follows_steps_and_cutoff()
        {
            DateTime before = Week.AddDays(-4).AddHours(10), after = Week.AddDays(-3).AddHours(21);
            WeekPlanService.BuildItem(Facts(before, false, menuState: "DRAFT")).State.Should().Be("MENU_DRAFT");
            WeekPlanService.BuildItem(Facts(before, false, menuState: "SUBMITTED")).State.Should().Be("MENU_WAIT");
            WeekPlanService.BuildItem(Facts(before, true, confirmed: 1)).Should().Match<WeekPlanItemModel>(x => x.State == "PORTION" && x.Step == 2 && x.Action == "DO");
            WeekPlanService.BuildItem(Facts(before, true)).State.Should().Be("PLAN_DRAFT");
            var open = new ApprovalRequest { Id = Guid.NewGuid(), RequestStatus = "Pending", CurrentStepNo = 2 };
            WeekPlanService.BuildItem(Facts(before, true, open: open)).StateName.Should().Be("Chờ Tổng giám đốc duyệt kế hoạch");
            var ok = new ApprovalRequest { Id = Guid.NewGuid(), RequestStatus = "Approved", CompletedAt = before };
            WeekPlanService.BuildItem(Facts(before, true, approved: ok)).State.Should().Be("PLAN_OK");
            // Đã duyệt, đổi số trước 20:00 thứ Sáu → Đang điều chỉnh; sau mốc chốt → không phải trình lại.
            WeekPlanService.BuildItem(Facts(before, true, approved: ok, changed: 2)).Should().Match<WeekPlanItemModel>(x => x.State == "PLAN_ADJ" && x.StateName == "Đang điều chỉnh");
            WeekPlanService.BuildItem(Facts(after, true, approved: ok, changed: 2)).State.Should().Be("PLAN_OK");
            WeekPlanService.BuildItem(Facts(Week.AddDays(2), true, approved: ok)).State.Should().Be("RUN");
        }
    }
}
