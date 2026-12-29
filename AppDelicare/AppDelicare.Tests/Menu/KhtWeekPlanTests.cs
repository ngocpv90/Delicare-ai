using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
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

        private static async Task<Seed> SeedAsync(bool on, string? delegateGroup = null)
        {
            var f = new InMemoryApiFactory();
            f.Settings["BusinessRules:WeekPlan:Enabled"] = on ? "true" : "false";
            if (delegateGroup != null)
            {
                f.Settings["BusinessRules:WeekPlan:CeoDelegateGroups:0"] = delegateGroup;
            }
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

        /// <summary>KHT-FINAL: khung tuần trống (chưa có món nào) không gửi duyệt được, kể cả đã tick "đã xem"; có món rồi thì gửi được.</summary>
        [Fact]
        public async Task Empty_week_menu_cannot_be_submitted()
        {
            var s = await SeedAsync(on: true);
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                Guid menuId = (await c.PostFormAsync("/api/Menu/CreateWeek", ("WeekStart", Week.ToString("yyyy-MM-dd")), ("Mode", "DISH"))).Ok().GetProperty("menuId").GetGuid();
                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Fail("chưa có món nào");
                (await c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId))).Ok();
                (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Ok();
            }
        }

        private static async Task<Guid> SubmittedMenuAsync(HttpClient c)
        {
            Guid menuId = (await c.PostFormAsync("/api/Menu/CreateWeek", ("WeekStart", Week.ToString("yyyy-MM-dd")), ("Mode", "DISH"))).Ok().GetProperty("menuId").GetGuid();
            (await c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId))).Ok();
            (await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Ok();
            return menuId;
        }

        private static Task<JsonElement> WeekAsync(HttpClient c) => c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}").ContinueWith(t => t.Result.Ok());

        /// <summary>
        /// KHT-FIX-1.4 (c), D-228 (o): nhóm duyệt thay Tổng giám đốc (cấu hình) – trước 15:00 thứ Sáu không thấy trong hộp Phê duyệt; từ 15:00 thấy,
        /// dòng + chi tiết gắn nhãn "Duyệt thay", duyệt được (công bố), Lịch sử ghi "Duyệt thay Tổng giám đốc". Không khai nhóm → như cũ (không thấy).
        /// </summary>
        [Fact]
        public async Task Ceo_delegate_group_sees_request_in_inbox_with_delegate_label_from_friday_15h()
        {
            string grp = "KHT-PMO-" + Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            var s = await SeedAsync(on: true, delegateGroup: grp);
            using (s.F)
            {
                Guid kd = await UserAsync(s.F, "SAL-SALES");
                Guid coo = await UserAsync(s.F, "COO", Approve("week-plan-menu-l1"));
                Guid pmo = await UserAsync(s.F, grp);
                using var ck = s.F.CreateAuthorizedClient(kd);
                using var co = s.F.CreateAuthorizedClient(coo);
                using var cp = s.F.CreateAuthorizedClient(pmo);
                Guid menuId = await SubmittedMenuAsync(ck);
                var req = await s.F.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessId == menuId && a.BusinessType == WeekPlanRules.MenuBusinessType));
                (await co.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Ok();

                static IEnumerable<JsonElement> Rows(LegacyResult r) => r.ListData.EnumerateArray();
                // Thứ Sáu tuần trước 14:59 – chưa tới giờ duyệt thay.
                s.F.Clock.FixedNow = Week.AddDays(-3).AddHours(14).AddMinutes(59);
                Rows(await cp.GetResultAsync("/api/ApprovalRequest/GetMyPending")).Should().NotContain(x => x.GetProperty("id").GetGuid() == req.Id);
                (await cp.GetResultAsync($"/api/ApprovalRequest/GetDetail?id={req.Id}")).Fail();

                // 15:00 – thấy, có nhãn Duyệt thay, duyệt được.
                s.F.Clock.FixedNow = Week.AddDays(-3).AddHours(15);
                var row = Rows(await cp.GetResultAsync("/api/ApprovalRequest/GetMyPending")).Single(x => x.GetProperty("id").GetGuid() == req.Id);
                row.GetProperty("isDelegate").GetBoolean().Should().BeTrue();
                row.GetProperty("stepNo").GetInt32().Should().Be(2);
                var det = (await cp.GetResultAsync($"/api/ApprovalRequest/GetDetail?id={req.Id}")).Ok();
                det.GetProperty("canDecide").GetBoolean().Should().BeTrue();
                det.GetProperty("isDelegate").GetBoolean().Should().BeTrue();
                // COO (không thuộc nhóm duyệt thay, không có quyền cấp 2) vẫn không thấy cấp 2.
                Rows(await co.GetResultAsync("/api/ApprovalRequest/GetMyPending")).Should().NotContain(x => x.GetProperty("id").GetGuid() == req.Id);

                // Có cảnh báo → hộp Phê duyệt bắt ghi chú đã xem (≥ 3 ký tự).
                (await cp.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", req.Id), ("Approve", true))).Fail("cảnh báo");
                (await cp.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", req.Id), ("Approve", true), ("Note", "Đã xem cảnh báo"))).Ok();
                (await s.F.QueryAsync(db => db.Menu.Where(m => m.Id == menuId).Select(m => m.Status).SingleAsync())).Should().Be("Published");
                (await s.F.QueryAsync(db => db.ApprovalDecision.AsNoTracking().Where(d => d.ApprovalRequestId == req.Id && d.DecidedBy == pmo).Select(d => d.Comment).SingleAsync()))
                    .Should().Contain(ConstantHelper.Message.WeekPlanDelegateNote);
            }
        }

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
                // KHT-ALL U4: lời báo nói rõ đang chờ cấp 1 (không báo "không có quyền").
                (await cc.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Fail("chờ cấp 1 duyệt xong");
                (await cc.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", req.Id), ("Approve", true))).Fail("chờ cấp 1 duyệt xong");
                (await WeekAsync(cc)).GetProperty("approveBlockReason").GetString().Should().Contain("cấp 1/2 đang chờ");

                // COO duyệt cấp 1 → CHƯA công bố, chờ Tổng giám đốc.
                (await co.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Ok();
                (await s.F.QueryAsync(db => db.Menu.Where(m => m.Id == menuId).Select(m => m.Status).SingleAsync())).Should().Be("Draft");
                var w = await WeekAsync(cc);
                w.GetProperty("approvalStepNo").GetInt32().Should().Be(2);
                w.GetProperty("weekStateName").GetString().Should().Be("Chờ Tổng giám đốc duyệt");
                // KHT-ALL U4: Lịch sử có dòng COO duyệt cấp 1/2 kèm tên người duyệt.
                w.GetProperty("listHistory").EnumerateArray().Should().Contain(h => h.GetProperty("action").GetString() == "Duyệt cấp 1/2" && !string.IsNullOrEmpty(h.GetProperty("by").GetString()));

                // KHT-ALL U5: người chỉ có quyền Xem Thực đơn tuần – chưa công bố thì không tải được thực đơn gửi khách (lỗi nghiệp vụ, không phải 403).
                Guid viewer = await UserAsync(s.F, "SAL", "#/menu-menu");
                using var cv = s.F.CreateAuthorizedClient(viewer);
                (await cv.GetResultAsync($"/api/Menu/ExportForCustomer?id={menuId}")).Fail("chưa được Tổng giám đốc duyệt công bố");
                // … và bảng Đăng ký suất nhận lý do không gửi khách được (giao diện ẩn nút Gửi khách).
                using var adm = s.F.CreateAuthorizedClient();
                (await adm.GetResultAsync($"/api/Order/GetWeekOverview?WeekStart={Week:yyyy-MM-dd}")).Ok().GetProperty("sendBlock").GetString().Should().Contain("chưa được Tổng giám đốc duyệt công bố");

                // COO (có cả quyền cấp 2) không duyệt tiếp cấp 2 – kể cả gọi thẳng API.
                (await co.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Fail("cấp sau phải do người khác duyệt");
                (await co.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", req.Id), ("Approve", true))).Fail("cấp sau phải do người khác duyệt");

                // Tổng giám đốc duyệt → công bố.
                (await cc.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Ok();
                (await s.F.QueryAsync(db => db.Menu.Where(m => m.Id == menuId).Select(m => m.Status).SingleAsync())).Should().Be("Published");
                // … sau công bố in được (trước đây 403 vì action Export* cần cờ Xuất mà không vai nào có).
                var xl = await cv.GetAsync($"/api/Menu/ExportForCustomer?id={menuId}");
                xl.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
                xl.Content.Headers.ContentType!.MediaType.Should().Contain("spreadsheet");
                (await adm.GetResultAsync($"/api/Order/GetWeekOverview?WeekStart={Week:yyyy-MM-dd}")).Ok().GetProperty("sendBlock").ValueKind.Should().Be(JsonValueKind.Null);
                // Lịch sử (mới nhất trước): COO duyệt cấp 1/2 đứng SAU dòng Tổng giám đốc công bố dù cùng phút; tên không còn ngoặc vuông.
                var acts = (await WeekAsync(cc)).GetProperty("listHistory").EnumerateArray().Select(h => (A: h.GetProperty("action").GetString(), B: h.GetProperty("by").GetString())).ToList();
                acts.FindIndex(h => h.A == "Duyệt cấp 1/2").Should().BeGreaterThan(acts.FindIndex(h => h.A == "Duyệt & công bố"));
                acts.Single(h => h.A == "Duyệt cấp 1/2").B.Should().NotContain("[");
            }
        }

        [Fact]
        public async Task Return_needs_reason_and_recall_by_editor_reopens_menu()
        {
            var s = await SeedAsync(on: true);
            using (s.F)
            {
                Guid kd = await UserAsync(s.F, "SAL-SALES");
                Guid coo = await UserAsync(s.F, "COO", Approve("week-plan-menu-l1"), "#/home");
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

        /// <summary>KHT-FIX-1.3 (D-228 u, AC7): một hạn bước 1 = hết ngày Thứ Tư tuần trước – trong ngày Thứ Tư chưa quá hạn, 00:01 Thứ Năm quá hạn; mọi tình trạng bước 1.</summary>
        [Fact]
        public void Menu_step_deadline_is_end_of_wednesday_before_the_week()
        {
            WeekPlanRules.MenuDueAt(new DateTime(2027, 3, 8)).Should().Be(new DateTime(2027, 3, 3, 23, 59, 59)); // ví dụ của AC7: tuần 08/03 → T4 03/03
            DateTime wed = Week.AddDays(-5);
            wed.DayOfWeek.Should().Be(DayOfWeek.Wednesday);
            foreach (var ms in new[] { "DRAFT", "RETURNED", "SUBMITTED" })
            {
                foreach (var (now, late) in new[] { (wed.AddHours(9), false), (wed.AddHours(23), false), (wed.AddHours(23).AddMinutes(59), false), (wed.AddDays(1).AddMinutes(1), true), (wed.AddDays(-1).AddHours(9), false) })
                {
                    var it = WeekPlanService.BuildItem(Facts(now, false, menuState: ms));
                    it.Step.Should().Be(1);
                    it.NextDue.Should().Be(wed.AddDays(1).AddSeconds(-1), $"{ms} {now:ddd HH:mm}");
                    it.NextDueAllDay.Should().BeTrue();
                    it.Overdue.Should().Be(late, $"{ms} lúc {now:ddd dd/MM HH:mm}");
                }
            }
            // Hạn chốt tuần (bước 2 / 4) vẫn có giờ (T6 20:00) – không phải hạn cả ngày.
            var p = WeekPlanService.BuildItem(Facts(wed.AddHours(9), true, confirmed: 1));
            p.NextDue.Should().Be(Week.AddDays(-3).AddHours(20));
            p.NextDueAllDay.Should().BeFalse();
        }

        /// <summary>KHT-FIX-1.3 (AC7, AC8): bật công tắc – yêu cầu duyệt thực đơn (Việc của tôi / Phê duyệt) cùng hạn với danh sách và chi tiết Kế hoạch tuần, cả khi lên cấp 2;
        /// tắt công tắc – không có yêu cầu duyệt, thẻ duyệt cũ giữ hạn cũ (PublishDeadline).</summary>
        [Fact]
        public async Task Menu_deadline_is_the_same_in_list_detail_and_approval_and_switch_off_keeps_old()
        {
            DateTime due = WeekPlanRules.MenuDueAt(Week);
            var s = await SeedAsync(on: true);
            using (s.F)
            {
                Guid kd = await UserAsync(s.F, "SAL-SALES");
                Guid coo = await UserAsync(s.F, "COO", Approve("week-plan-menu-l1"), "#/home");
                using var ck = s.F.CreateAuthorizedClient(kd);
                using var co = s.F.CreateAuthorizedClient(coo);
                Guid menuId = await SubmittedMenuAsync(ck);
                var req = await s.F.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessId == menuId && a.BusinessType == WeekPlanRules.MenuBusinessType));
                req.DueAt.Should().Be(due);
                var detail = (await ck.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={Week:yyyy-MM-dd}")).Ok().GetProperty("item");
                detail.GetProperty("nextDue").GetDateTime().Should().Be(due);
                detail.GetProperty("nextDueAllDay").GetBoolean().Should().BeTrue();
                var list = (await ck.GetResultAsync("/api/WeekPlan/GetList")).Ok().GetProperty("listData").EnumerateArray().Single(x => x.GetProperty("weekStart").GetDateTime() == Week);
                list.GetProperty("nextDue").GetDateTime().Should().Be(due);
                var mine = (await co.GetResultAsync("/api/MyTask/GetMine")).Ok().GetProperty("listTask").EnumerateArray()
                    .Single(t => t.GetProperty("kind").GetString() == "APPROVE_" + WeekPlanRules.MenuBusinessType);
                mine.GetProperty("dueAt").GetDateTime().Should().Be(due);
                // COO duyệt cấp 1 → cấp 2 giữ cùng hạn bước 1.
                (await co.PostFormAsync("/api/Menu/ApprovePublish", ("Id", menuId), ("Seen", true))).Ok();
                (await s.F.QueryAsync(db => db.ApprovalStep.AsNoTracking().Where(x => x.ApprovalRequestId == req.Id && x.StepNo == 2).Select(x => x.DueAt).SingleAsync())).Should().Be(due);
            }
            var off = await SeedAsync(on: false);
            using (off.F)
            {
                Guid kd = await UserAsync(off.F, "SAL-SALES");
                Guid coo = await UserAsync(off.F, "COO", Approve("menu-menu"), "#/home");
                using var ck = off.F.CreateAuthorizedClient(kd);
                using var co = off.F.CreateAuthorizedClient(coo);
                Guid menuId = await SubmittedMenuAsync(ck);
                (await off.F.QueryAsync(db => db.ApprovalRequest.CountAsync(a => a.BusinessId == menuId))).Should().Be(0);
                var oldDue = (await WeekAsync(co)).GetProperty("publishDeadline").GetDateTime();
                var card = (await co.GetResultAsync("/api/MyTask/GetMine")).Ok().GetProperty("listTask").EnumerateArray().Single(t => t.GetProperty("kind").GetString() == "APPROVE_MENU_WEEK");
                card.GetProperty("dueAt").GetDateTime().Should().Be(oldDue);
                oldDue.Should().NotBe(due);
            }
        }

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
