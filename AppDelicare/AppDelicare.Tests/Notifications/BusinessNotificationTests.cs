using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Notifications
{
    /// <summary>
    /// BOT-1.7 (BOT_TELEGRAM §5.1): thông báo nghiệp vụ qua outbox – APPROVAL_PENDING tới đúng người duyệt của cấp (không kèm admin / người gửi), chuyển cấp báo cấp sau,
    /// APPROVAL_RESULT về người gửi; SHIFT_CONFIRMED mỗi nhân viên 1 tin gom ca, gọi lại không gửi trùng, notificationSent đúng;
    /// mẫu tin: mọi mã trong danh mục có câu riêng, nút trong tin hiển thị (bỏ nút sai).
    /// BOT-OFF-5 (D-208): tin ghi kênh WEB – mọi người có quyền / vai đều nhận (không cần liên kết bot); người nhận = UserId, nhân viên chưa có tài khoản → employeeId trong PayloadJson.
    /// </summary>
    public class BusinessNotificationTests
    {
        private static readonly DateTime Now = new(2026, 12, 10, 9, 0, 0);
        private static readonly Guid Web = Guid.Parse("66666666-0000-4000-8000-0000000000a1");

        private static async Task SeedWebAsync(InMemoryApiFactory f)
            => await f.SeedAsync(db =>
            {
                db.IntegrationChannel.Add(new IntegrationChannel { Id = Web, ChannelCode = "WEB", ChannelName = "Thông báo web", ProviderCode = "WEB", EnvironmentCode = "Development", ChannelStatus = "Active", ConfigJson = "{}" });
                return Task.CompletedTask;
            });

        /// <summary>User thuộc 1 nhóm có quyền Duyệt trên "#/wf-inbox?type=&lt;screen&gt;" + toàn quyền trên các màn "#/&lt;screen&gt;".</summary>
        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string[] approve, string[]? edit = null)
        {
            Guid userId = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = userId, UserName = "nt-" + userId.ToString("N")[..6], IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "NT-" + group.ToString("N")[..6] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = userId, UserGroupId = group });
                foreach (var link in approve.Select(s => "#/wf-inbox?type=" + s).Concat((edit ?? []).Select(s => "#/" + s)))
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(m => m.MetaLink == link);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true, LevelShow = 2 };
                        db.ObjectMenu.Add(menu);
                    }
                    db.UserRole.Add(new UserRole
                    {
                        Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = true, AllowEdit = true, AllowDelete = true,
                        AllowPrint = true, AllowExport = true, AllowImport = true,
                    });
                }
            });
            return userId;
        }

        private static async Task<Guid> DraftPurchaseRequestAsync(InMemoryApiFactory f, string code)
        {
            Guid kg = Guid.NewGuid(), meat = Guid.NewGuid(), supplier = Guid.NewGuid(), pr = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-" + code, Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = meat, Code = "THIT-" + code, Name = "Thịt " + code, BaseUnitId = kg });
                db.Supplier.Add(new Supplier { Id = supplier, Code = "S-" + code, Name = "NCC " + code, Status = "Active" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = supplier, IngredientId = meat, IsPreferred = true, UnitPrice = 100000, PurchaseUomId = kg, Status = "Active" });
                db.PurchaseRequest.Add(new PurchaseRequest { Id = pr, RequestNumber = "PH-" + code, RequestNo = "PH-" + code, RequestDate = Now.Date, RequiredDate = Now.Date.AddDays(2), Status = "Draft" });
                db.PurchaseRequestLine.Add(new PurchaseRequestLine { Id = Guid.NewGuid(), PurchaseRequestId = pr, IngredientId = meat, Quantity = 10, UnitId = kg, UomId = kg });
                return Task.CompletedTask;
            });
            return pr;
        }

        private static Task<List<OutboundMessage>> OutboxAsync(InMemoryApiFactory f, string template)
            => f.QueryAsync(db => db.OutboundMessage.AsNoTracking().Where(m => m.MessageType == template).ToListAsync());

        [Fact]
        public async Task Approval_pending_goes_to_step_approvers_then_next_step_then_result_to_requester()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            await SeedWebAsync(f);
            Guid requesterId = await UserAsync(f, [], ["scm-purchase"]);
            Guid headId = await UserAsync(f, ["scm-pr-l1"]);
            Guid head2Id = await UserAsync(f, ["scm-pr-l1"]);
            Guid cooId = await UserAsync(f, ["scm-pr-l2"]);
            Guid pr = await DraftPurchaseRequestAsync(f, "NT1");
            using var requester = f.CreateAuthorizedClient(requesterId);
            using var head = f.CreateAuthorizedClient(headId);
            using var coo = f.CreateAuthorizedClient(cooId);

            await f.LegacySubmitAsync("PURCHASE_REQUEST", pr, requesterId); // PM-1: đề nghị cũ đang chờ duyệt (gửi trước D-180)
            var pending = await OutboxAsync(f, NotificationCatalog.ApprovalPending);
            pending.Select(m => m.RecipientExternalId).Should().BeEquivalentTo([headId.ToString(), head2Id.ToString()], "mọi người duyệt cấp 1 (kênh WEB, không cần liên kết); admin / người gửi không nhận");
            pending.Should().OnlyContain(m => m.IntegrationChannelId == Web);
            pending[0].MessageStatus.Should().Be("Queued");
            var card = MessageTemplates.Render(pending[0].PayloadJson);
            // APR-1.7 (D-81 e): khuôn tóm tắt chung – nhãn bình thường / cảnh báo + loại + số chứng từ; vì sao cần duyệt; cấp.
            card.Title.Should().Be("🟢 Chờ bạn duyệt · bình thường: Đề nghị mua – cấp 1 PH-NT1");
            card.Lines.Should().Contain(l => l.StartsWith("Vì sao cần duyệt: ")).And.Contain(l => l.StartsWith("Cấp: "));
            var request = await f.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessId == pr));
            card.Buttons.Should().ContainSingle().Which.Callback.Should().Be("apv:view:" + request.Id.ToString("N"));

            (await head.PostFormAsync("/api/PurchaseRequest/Approve", ("Id", pr))).Ok();
            pending = await OutboxAsync(f, NotificationCatalog.ApprovalPending);
            pending.Where(m => m.RecipientExternalId == cooId.ToString()).Should().ContainSingle("cấp 2 → COO, 1 tin / người");
            (await OutboxAsync(f, NotificationCatalog.ApprovalResult)).Should().BeEmpty("chưa có kết quả cuối");

            (await coo.PostFormAsync("/api/PurchaseRequest/Approve", ("Id", pr), ("Note", "Đồng ý"))).Ok();
            var result = (await OutboxAsync(f, NotificationCatalog.ApprovalResult)).Should().ContainSingle().Subject;
            result.RecipientExternalId.Should().Be(requesterId.ToString(), "kết quả về người gửi");
            result.IntegrationChannelId.Should().Be(Web);
            var rendered = MessageTemplates.Render(result.PayloadJson);
            rendered.Title.Should().StartWith("✅ Đã duyệt: XN-");
            rendered.Lines.Should().Contain("Ghi chú: Đồng ý");
        }

        [Fact]
        public async Task Shift_confirm_sends_one_message_per_employee_without_duplicates()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            await SeedWebAsync(f);
            Guid hr = await UserAsync(f, [], ["hr-shift-assign"]);
            Guid shift = Guid.NewGuid(), unit = Guid.NewGuid(), e1 = Guid.NewGuid(), e2 = Guid.NewGuid();
            DateTime day = Now.Date.AddDays(1);
            await f.SeedAsync(db =>
            {
                db.OrganizationUnit.Add(new OrganizationUnit { Id = unit, Code = "BEP-NT", Name = "Bếp NT" });
                db.Shift.Add(new Shift { Id = shift, Code = "SANG-NT", Name = "Ca sáng", StartTime = new TimeSpan(6, 0, 0), EndTime = new TimeSpan(14, 0, 0) });
                foreach (var e in new[] { e1, e2 })
                {
                    db.Employee.Add(new Employee { Id = e, Code = "NV-" + e.ToString("N")[..4], FullName = "NV " + e.ToString("N")[..4], OrganizationUnitId = unit, Status = "Active" });
                    for (int i = 0; i < 2; i++)
                    {
                        db.ShiftAssignment.Add(new ShiftAssignment
                        {
                            Id = Guid.NewGuid(), EmployeeId = e, ShiftId = shift, WorkDate = day.AddDays(i), PlannedStart = day.AddDays(i).AddHours(6), PlannedEnd = day.AddDays(i).AddHours(14),
                            AssignmentStatus = "Planned",
                        });
                    }
                }
                return Task.CompletedTask;
            });
            using var client = f.CreateAuthorizedClient(hr);

            var confirmed = (await client.PostFormAsync("/api/ShiftAssignment/Confirm", ("WorkDate", day.ToString("yyyy-MM-dd")), ("ToDate", day.AddDays(1).ToString("yyyy-MM-dd")),
                ("OrganizationUnitId", unit))).Ok();
            confirmed.GetProperty("confirmed").GetInt32().Should().Be(4);
            confirmed.GetProperty("notificationSent").GetBoolean().Should().BeTrue();
            var msgs = await OutboxAsync(f, NotificationCatalog.ShiftConfirmed);
            msgs.Should().HaveCount(2, "1 tin / nhân viên (kênh WEB – không cần liên kết bot)");
            msgs.Should().OnlyContain(m => m.RecipientExternalId == null, "nhân viên chưa có tài khoản web → người nhận nằm trong PayloadJson.employeeId");
            msgs.Select(m => JsonDocument.Parse(m.PayloadJson!).RootElement.GetProperty("employeeId").GetGuid()).Should().BeEquivalentTo([e1, e2]);
            var rendered = MessageTemplates.Render(msgs[0].PayloadJson);
            rendered.Title.Should().Be("📅 Lịch ca đã xác nhận (2 ca)");
            rendered.Lines.Should().Equal($"{day:dd/MM} Ca sáng 06:00–14:00", $"{day.AddDays(1):dd/MM} Ca sáng 06:00–14:00");

            var again = (await client.PostFormAsync("/api/ShiftAssignment/Confirm", ("WorkDate", day.ToString("yyyy-MM-dd")), ("ToDate", day.AddDays(1).ToString("yyyy-MM-dd")),
                ("OrganizationUnitId", unit))).Ok();
            again.GetProperty("confirmed").GetInt32().Should().Be(0);
            again.GetProperty("notificationSent").GetBoolean().Should().BeFalse();
            (await OutboxAsync(f, NotificationCatalog.ShiftConfirmed)).Should().HaveCount(2, "gọi lại không gửi trùng");
        }

        [Fact]
        public async Task New_high_complaint_goes_to_cs_with_add_right_on_dh_except_creator_and_viewers()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            await SeedWebAsync(f);
            Guid creator = await UserAsync(f, [], ["log-complaint"]);
            Guid cs = await UserAsync(f, [], ["log-complaint"]);
            Guid csDh = await UserAsync(f, [], ["log-complaint"]);
            Guid viewer = Guid.NewGuid(), group = Guid.NewGuid(), customer = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = viewer, UserName = "viewer-nt", IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "VIEW-NT" });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = viewer, UserGroupId = group });
                var menu = await db.ObjectMenu.FirstAsync(m => m.MetaLink == "#/log-complaint");
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true });
                db.Customer.Add(new Customer { Id = customer, Code = "KH-NT", Name = "Trường NT", DisplayName = "Trường NT", CIF = "KH-NT", CustomerType = "Business", Status = "Active" });
            });
            using var client = f.CreateAuthorizedClient(creator);

            var created = (await client.PostFormAsync("/api/CustomerComplaint/Create", ("CustomerId", customer), ("Severity", "High"), ("Description", "Cơm nguội"))).Ok();
            Guid id = created.GetProperty("complaint").GetProperty("id").GetGuid();
            var sent = await OutboxAsync(f, NotificationCatalog.ComplaintNew);
            sent.Select(m => m.RecipientExternalId).Should().BeEquivalentTo([cs.ToString(), csDh.ToString()], "CSKH có quyền Thêm (kênh WEB); người tạo / người chỉ xem không nhận");
            var m = MessageTemplates.Render(sent[0].PayloadJson);
            m.Title.Should().Be("📣 Phản ánh mới");
            m.Lines.Should().Contain(l => l.Contains("Trường NT")).And.Contain("Cơm nguội").And.Contain("Mức: Cao");
            m.Buttons.Should().ContainSingle().Which.Callback.Should().Be("cmp:v:" + id.ToString("N"));
        }

        [Fact]
        public void Every_catalog_template_has_its_own_wording_and_buttons_render()
        {
            foreach (var t in NotificationCatalog.All)
            {
                var m = MessageTemplates.Render(JsonSerializer.Serialize(new { template = t.Code, data = new { title = "x" }, level = t.Level }));
                (m.Title ?? string.Join(" ", m.Lines)).Should().NotBe("Có thông báo mới", t.Code + " cần câu riêng");
                m.Level.Should().Be(t.Level);
            }
            NotificationCatalog.BotFor(NotificationCatalog.Find(NotificationCatalog.ApprovalPending)!.Scope).Should().Be("DH");
            NotificationCatalog.BotFor(NotificationCatalog.Find(NotificationCatalog.ShiftConfirmed)!.Scope).Should().Be("VH");
            NotificationCatalog.BotFor(NotificationCatalog.Find(NotificationCatalog.FoodSafetyCritical)!.Scope).Should().Be("DH");

            string longCb = "apv:view:" + new string('a', 60);
            var withButtons = MessageTemplates.Render(JsonSerializer.Serialize(new
            {
                template = "COMPLAINT_NEW", data = new { title = "PA-1", lines = new[] { "Trường A", "Cơm nguội" } },
                buttons = new object[] { new { text = "📄 Xem", callback = "cmp:v:abc" }, new { text = "Dài", callback = longCb }, new { text = "", callback = "x:y" }, new { text = "Web", url = "https://x" } },
            }));
            withButtons.Title.Should().Be("📣 Phản ánh mới");
            withButtons.Lines.Should().Equal("PA-1", "Trường A", "Cơm nguội");
            withButtons.Buttons.Select(b => b.Text).Should().Equal("📄 Xem", "Web");
        }
    }
}
