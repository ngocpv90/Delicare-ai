using AppDelicare.Data.Share;
using AppDelicare.Messaging.Presentation;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Approval;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Approval
{
    /// <summary>
    /// FIX-E2E-1.2 (D-163 b – N1): hạn duyệt theo mốc nghiệp vụ. Đề nghị mua: 20:00 trước ngày cần – KD-1.7 (gửi sau 20:00 → 00:00 ngày cần); quá mốc → không duyệt được,
    /// job Hết hạn (bước Hết hạn, cấp sau Bỏ qua, quyết định EXPIRE, đề nghị về Nháp, báo người gửi APPROVAL_EXPIRED), chạy lại = 0; hợp đồng: 00:00 ngày hiệu lực
    /// (ghi lùi → hạn theo giờ); khóa thực đơn tuần; yêu cầu cũ hạn 48 giờ → cập nhật hạn = mốc; kế hoạch bị giữ: hạn = giờ bắt đầu nấu, ngày đã qua rời hộp duyệt;
    /// đơn khách lẻ Mới quá ngày nhận → Hết hạn (không chọn tay); lệnh SX ngày trước còn giữ chỗ → giải phóng lúc đóng lệnh 22:00.
    /// </summary>
    public class ApprovalMilestoneTests
    {
        private static readonly DateTime Now = new(2026, 12, 10, 9, 0, 0);
        private static readonly Guid Vh = Guid.Parse("66666666-0000-4000-8000-0000000000e1");

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string[] approve, string[]? edit = null)
        {
            Guid userId = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = userId, UserName = "ms-" + userId.ToString("N")[..6], IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "MS-" + group.ToString("N")[..6] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = userId, UserGroupId = group });
                foreach (var link in approve.Select(s => "#/wf-inbox?type=" + s).Concat((edit ?? []).Select(s => "#/" + s)))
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

        private static async Task<Guid> DraftPurchaseRequestAsync(InMemoryApiFactory f, string code, DateTime required)
        {
            Guid kg = Guid.NewGuid(), meat = Guid.NewGuid(), supplier = Guid.NewGuid(), pr = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-" + code, Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = meat, Code = "THIT-" + code, Name = "Thịt " + code, BaseUnitId = kg });
                db.Supplier.Add(new Supplier { Id = supplier, Code = "S-" + code, Name = "NCC " + code, Status = "Active" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = supplier, IngredientId = meat, IsPreferred = true, UnitPrice = 100000, PurchaseUomId = kg, Status = "Active" });
                db.PurchaseRequest.Add(new PurchaseRequest { Id = pr, RequestNumber = "PH-" + code, RequestNo = "PH-" + code, RequestDate = Now.Date, RequiredDate = required, Status = "Draft" });
                db.PurchaseRequestLine.Add(new PurchaseRequestLine { Id = Guid.NewGuid(), PurchaseRequestId = pr, IngredientId = meat, Quantity = 10, UnitId = kg, UomId = kg });
                return Task.CompletedTask;
            });
            return pr;
        }

        private static async Task<T> AsJobAsync<T>(InMemoryApiFactory f, Func<IServiceProvider, Task<T>> run)
        {
            using var scope = f.Services.CreateScope();
            using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
            {
                return await run(scope.ServiceProvider);
            }
        }

        private static Task<ApprovalRequest> RequestOfAsync(InMemoryApiFactory f, Guid businessId)
            => f.QueryAsync(db => db.ApprovalRequest.AsNoTracking().OrderByDescending(a => a.RequestedAt).FirstAsync(a => a.BusinessId == businessId));

        [Fact]
        public async Task Purchase_request_due_is_supplier_send_time_then_expires_back_to_draft_and_notifies_requester()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            await f.SeedAsync(db =>
            {
                db.IntegrationChannel.Add(new IntegrationChannel { Id = Vh, ChannelCode = "TELEGRAM_VH", ChannelName = "VH", ProviderCode = "TELEGRAM", EnvironmentCode = "Development", ChannelStatus = "Active", ConfigJson = "{}" });
                db.BotConfiguration.Add(new BotConfiguration { Id = Guid.NewGuid(), IntegrationChannelId = Vh, BotCode = "VH", BotName = "Vận hành", BotStatus = "Active" });
                return Task.CompletedTask;
            });
            Guid requesterId = await UserAsync(f, [], ["scm-pr"]);
            Guid headId = await UserAsync(f, ["scm-pr-l1"]);
            await f.SeedAsync(db =>
            {
                db.UserExternalIdentity.Add(new UserExternalIdentity { Id = Guid.NewGuid(), UserId = requesterId, IntegrationChannelId = Vh, ExternalUserId = "9101", LinkedAt = Now, IdentityStatus = "Active" });
                return Task.CompletedTask;
            });
            using var requester = f.CreateAuthorizedClient(requesterId);
            using var head = f.CreateAuthorizedClient(headId);

            // Cần 12/12 → mốc 20:00 11/12 (KD-1.7 s3: giờ chốt đặt NCC ngày trước ngày cần).
            Guid pr = await DraftPurchaseRequestAsync(f, "MS1", Now.Date.AddDays(2));
            (await requester.PostFormAsync("/api/PurchaseRequest/Submit", ("Id", pr))).Ok();
            var request = await RequestOfAsync(f, pr);
            DateTime milestone = Now.Date.AddDays(1).AddHours(20);
            request.DueAt.Should().Be(milestone);
            (await f.QueryAsync(db => db.ApprovalStep.AsNoTracking().SingleAsync(s => s.ApprovalRequestId == request.Id && s.StepNo == 1))).DueAt.Should().Be(milestone);
            (await AsJobAsync(f, sp => sp.GetRequiredService<IApprovalRequestService>().ExpireByMilestoneAsync())).Expired.Should().Be(0, "chưa tới mốc");

            // Quá mốc: không duyệt được nữa (kể cả trước khi job chạy).
            f.Clock.FixedNow = milestone.AddMinutes(30);
            (await head.PostFormAsync("/api/PurchaseRequest/Approve", ("Id", pr))).Fail("quá hạn duyệt");

            var result = await AsJobAsync(f, sp => sp.GetRequiredService<IApprovalRequestService>().ExpireByMilestoneAsync());
            result.Expired.Should().Be(1);
            result.ListNumber.Should().Equal(request.RequestNo);
            request = await RequestOfAsync(f, pr);
            request.RequestStatus.Should().Be("Expired");
            request.CompletedAt.Should().Be(milestone.AddMinutes(30));
            var steps = await f.QueryAsync(db => db.ApprovalStep.AsNoTracking().Where(s => s.ApprovalRequestId == request.Id).OrderBy(s => s.StepNo).ToListAsync());
            steps.Select(s => s.DecisionStatus).Should().Equal("Expired", "Skipped");
            steps[0].DecisionNote.Should().Be("Hết hạn duyệt: đã qua giờ chốt đặt nhà cung cấp 20:00 11/12/2026");
            var decision = await f.QueryAsync(db => db.ApprovalDecision.AsNoTracking().SingleAsync(d => d.ApprovalRequestId == request.Id));
            (decision.DecisionCode, decision.DecidedBy).Should().Be(("EXPIRE", InMemoryApiFactory.UserId));
            (await f.QueryAsync(db => db.PurchaseRequest.AsNoTracking().SingleAsync(p => p.Id == pr))).Status.Should().Be("Draft", "hết hạn = trả về như người gửi hủy");
            (await head.GetResultAsync("/api/ApprovalRequest/GetMyPending?type=scm-pr-l1")).ListData.EnumerateArray()
                .Should().NotContain(x => x.GetProperty("id").GetGuid() == request.Id, "hết hạn thì không còn nút Duyệt");
            var detail = (await requester.GetResultAsync($"/api/ApprovalRequest/GetDetail?id={request.Id}")).Ok();
            detail.GetProperty("statusName").GetString().Should().Be("Hết hạn");

            var sent = await f.QueryAsync(db => db.OutboundMessage.AsNoTracking().Where(m => m.MessageType == NotificationCatalog.ApprovalExpired).ToListAsync());
            sent.Should().ContainSingle().Which.RecipientExternalId.Should().Be("9101");
            var card = MessageTemplates.Render(sent[0].PayloadJson);
            card.Title.Should().Be("⌛ Hết hạn duyệt: " + request.RequestNo);
            card.Lines.Should().Contain("Hết hạn duyệt: đã qua giờ chốt đặt nhà cung cấp 20:00 11/12/2026");

            // Chạy lại = 0; người gửi lập lại được (đề nghị đã về Nháp).
            (await AsJobAsync(f, sp => sp.GetRequiredService<IApprovalRequestService>().ExpireByMilestoneAsync())).Expired.Should().Be(0);
            (await f.QueryAsync(db => db.ApprovalDecision.CountAsync(d => d.ApprovalRequestId == request.Id))).Should().Be(1);
        }

        [Fact]
        public async Task Late_submit_moves_supplier_milestone_to_start_of_needed_day_and_legacy_hour_due_is_rescheduled()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now.Date.AddDays(1).AddHours(21); // 11/12 21:00 – đã qua giờ chốt NCC 20:00
            using var admin = f.CreateAuthorizedClient();
            Guid pr = await DraftPurchaseRequestAsync(f, "MS2", Now.Date.AddDays(2));
            (await admin.PostFormAsync("/api/PurchaseRequest/Submit", ("Id", pr))).Ok();
            (await RequestOfAsync(f, pr)).DueAt.Should().Be(Now.Date.AddDays(2), "gửi sau giờ chốt NCC → mốc 00:00 ngày cần");

            // Yêu cầu cũ (trước FIX-E2E-1.2) mang hạn theo giờ → job cập nhật hạn = mốc, không hết hạn.
            var request = await RequestOfAsync(f, pr);
            await f.SeedAsync(async db =>
            {
                var r = await db.ApprovalRequest.SingleAsync(a => a.Id == request.Id);
                r.DueAt = f.Clock.FixedNow!.Value.AddHours(48);
                (await db.ApprovalStep.SingleAsync(s => s.ApprovalRequestId == request.Id && s.StepNo == 1)).DueAt = r.DueAt;
            });
            var result = await AsJobAsync(f, sp => sp.GetRequiredService<IApprovalRequestService>().ExpireByMilestoneAsync());
            (result.Expired, result.Rescheduled).Should().Be((0, 1));
            (await RequestOfAsync(f, pr)).DueAt.Should().Be(Now.Date.AddDays(2));
            (await AsJobAsync(f, sp => sp.GetRequiredService<IApprovalRequestService>().ExpireByMilestoneAsync())).Rescheduled.Should().Be(0, "chạy lại = 0");
        }

        [Fact]
        public async Task Contract_and_menu_lock_milestones_and_types_without_milestone()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            Guid future = Guid.NewGuid(), backdated = Guid.NewGuid(), customer = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Contract.Add(new Contract { Id = future, CustomerId = customer, ContractNumber = "HD-MS1", ContractNo = "HD-MS1", EffectiveFrom = Now.Date.AddDays(5), Status = "Draft" });
                db.Contract.Add(new Contract { Id = backdated, CustomerId = customer, ContractNumber = "HD-MS2", ContractNo = "HD-MS2", EffectiveFrom = Now.Date.AddDays(-3), Status = "Draft" });
                return Task.CompletedTask;
            });
            using var scope = f.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDelicare.Data.Connection.DatabaseContext>();
            var rules = new BusinessRulesOptions();
            rules.ApprovalMilestone.Types["CONTRACT"] = "EFFECTIVE_DATE";
            rules.ApprovalMilestone.Types["RECIPE_VERSION"] = "MENU_LOCK";
            (await ApprovalMilestones.ResolveAsync(db, rules, "CONTRACT", future, Now)).Should().Be(Now.Date.AddDays(5), "00:00 ngày hiệu lực");
            (await ApprovalMilestones.ResolveAsync(db, rules, "CONTRACT", backdated, Now)).Should().BeNull("ghi lùi ngày hiệu lực → hạn theo giờ");
            (await ApprovalMilestones.ResolveAsync(db, rules, "RECIPE_VERSION", Guid.NewGuid(), Now)).Should().BeNull("khóa thực đơn tuần đang tắt");
            rules.Menu.WeeklyLockEnabled = true;
            (await ApprovalMilestones.ResolveAsync(db, rules, "RECIPE_VERSION", Guid.NewGuid(), Now)).Should().Be(new DateTime(2026, 12, 11, 17, 0, 0), "Thứ 6 17:00 kế tiếp");
            ApprovalMilestones.NextWeekly("Friday 17:00", new DateTime(2026, 12, 11, 17, 0, 0)).Should().Be(new DateTime(2026, 12, 18, 17, 0, 0));
            ApprovalMilestones.NextWeekly("sai", Now).Should().BeNull();
            (await ApprovalMilestones.ResolveAsync(db, rules, "LEAVE_REQUEST", Guid.NewGuid(), Now)).Should().BeNull("nghỉ phép giữ hạn theo giờ");
            rules.ApprovalMilestone.Enabled = false;
            (await ApprovalMilestones.ResolveAsync(db, rules, "CONTRACT", future, Now)).Should().BeNull("tắt = như trước");

            // Cấu hình thật (appsettings): đủ các loại D-163 b.
            var configured = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<BusinessRulesOptions>>().Value.ApprovalMilestone;
            configured.Types.Should().Contain(new Dictionary<string, string>
            {
                ["ORDER_CHANGE_AFTER_CUTOFF"] = "MEAL_DAY_START", ["ORDER_DEVIATION"] = "COOK_START", ["MENU_CHANGE"] = "COOK_START",
                ["PURCHASE_REQUEST"] = "SUPPLIER_SEND", ["CONTRACT"] = "EFFECTIVE_DATE", ["RECIPE_VERSION"] = "MENU_LOCK",
            });
        }

        [Fact]
        public async Task Held_plan_due_is_cook_start_and_past_days_leave_the_inbox()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now; // 10/12 09:00 – đã qua 05:00 hôm nay
            Guid today = Guid.NewGuid(), tomorrow = Guid.NewGuid();
            const string held = "{\"AutoRun\":\"Kế hoạch bị giữ – chờ COO duyệt (thiếu công thức)\"}";
            await f.SeedAsync(db =>
            {
                db.ProductionPlan.Add(new ProductionPlan { Id = today, PlanNo = "KS-MS-T0", PlanNumber = "KS-MS-T0", ProductionDate = Now.Date, PlanDate = Now.Date, Status = "Draft", Note = held });
                db.ProductionPlan.Add(new ProductionPlan { Id = tomorrow, PlanNo = "KS-MS-T1", PlanNumber = "KS-MS-T1", ProductionDate = Now.Date.AddDays(1), PlanDate = Now.Date.AddDays(1), Status = "Draft", Note = held });
                return Task.CompletedTask;
            });
            using var admin = f.CreateAuthorizedClient();
            var list = (await admin.GetResultAsync("/api/ApprovalRequest/GetMyPending?type=prod-plan")).ListData.EnumerateArray().ToList();
            list.Should().NotContain(x => x.GetProperty("id").GetGuid() == today, "ngày SX đã qua giờ bắt đầu nấu – hết ý nghĩa duyệt");
            var item = list.Single(x => x.GetProperty("id").GetGuid() == tomorrow);
            item.GetProperty("dueAt").GetDateTime().Should().Be(Now.Date.AddDays(1).AddHours(5), "hạn = giờ bắt đầu nấu ngày SX (trước đây 00:00)");
            item.GetProperty("isOverdue").GetBoolean().Should().BeFalse();
        }

        [Fact]
        public async Task Retail_new_order_past_delivery_date_expires_once_and_cannot_be_chosen_by_hand()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            Guid past = Guid.NewGuid(), todayOrder = Guid.NewGuid(), confirmed = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.RetailOrder.Add(new RetailOrder { Id = past, OrderNumber = "BL-MS-1", DeliveryDate = Now.Date.AddDays(-1), CustomerName = "[DEMO] Khách MS", PhoneNumber = "0899000099", Address = "[DEMO] Số 1", Channel = "PHONE", MealType = "TRUA", PaymentStatus = "UNPAID", OrderStatus = RetailOrderStatus.New, SubTotal = 50000, TotalAmount = 50000 });
                db.RetailOrder.Add(new RetailOrder { Id = todayOrder, OrderNumber = "BL-MS-2", DeliveryDate = Now.Date, CustomerName = "[DEMO] Khách MS", PhoneNumber = "0899000099", Address = "[DEMO] Số 1", Channel = "PHONE", MealType = "TRUA", PaymentStatus = "UNPAID", OrderStatus = RetailOrderStatus.New, SubTotal = 50000, TotalAmount = 50000 });
                db.RetailOrder.Add(new RetailOrder { Id = confirmed, OrderNumber = "BL-MS-3", DeliveryDate = Now.Date.AddDays(-1), CustomerName = "[DEMO] Khách MS", PhoneNumber = "0899000099", Address = "[DEMO] Số 1", Channel = "PHONE", MealType = "TRUA", PaymentStatus = "UNPAID", OrderStatus = RetailOrderStatus.Confirmed, SubTotal = 50000, TotalAmount = 50000 });
                return Task.CompletedTask;
            });
            (await AsJobAsync(f, sp => sp.GetRequiredService<IRetailOrderService>().ExpireUnconfirmedAsync())).Should().Equal("BL-MS-1");
            var o = await f.QueryAsync(db => db.RetailOrder.AsNoTracking().SingleAsync(x => x.Id == past));
            (o.OrderStatus, o.CancelledAt, o.CancelReason).Should().Be(("Expired", Now, "Hết hạn: quá ngày nhận 09/12/2026 mà chưa xác nhận"));
            (await f.QueryAsync(db => db.RetailOrder.AsNoTracking().Where(x => x.Id != past).Select(x => x.OrderStatus).ToListAsync())).Should().BeEquivalentTo(["New", "Confirmed"]);
            (await AsJobAsync(f, sp => sp.GetRequiredService<IRetailOrderService>().ExpireUnconfirmedAsync())).Should().BeEmpty("chạy lại = 0");
            RetailOrderStatus.Label("Expired").Should().Be("Hết hạn");
            RetailOrderStatus.IsVoid("Expired").Should().BeTrue();

            using var admin = f.CreateAuthorizedClient();
            (await admin.PostFormAsync("/api/RetailOrder/Transition", ("Id", todayOrder), ("To", "Expired"))).Code.Should().Be(400, "Hết hạn chỉ do hệ thống chuyển");
        }

        [Fact]
        public async Task Stale_reservations_of_past_production_days_are_released_once()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            Guid oldPlan = Guid.NewGuid(), todayPlan = Guid.NewGuid(), oldOrder = Guid.NewGuid(), todayOrder = Guid.NewGuid(), ingredient = Guid.NewGuid(), kg = Guid.NewGuid();
            Guid oldRes = Guid.NewGuid(), todayRes = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-MSR", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = ingredient, Code = "NL-MSR", Name = "Thịt MSR", BaseUnitId = kg });
                db.ProductionPlan.Add(new ProductionPlan { Id = oldPlan, PlanNo = "KS-MSR-0", PlanNumber = "KS-MSR-0", ProductionDate = Now.Date.AddDays(-2), PlanDate = Now.Date.AddDays(-2), Status = "Released" });
                db.ProductionPlan.Add(new ProductionPlan { Id = todayPlan, PlanNo = "KS-MSR-1", PlanNumber = "KS-MSR-1", ProductionDate = Now.Date, PlanDate = Now.Date, Status = "Released" });
                db.ProductionOrder.Add(new ProductionOrder { Id = oldOrder, ProductionPlanId = oldPlan, ProductionOrderNo = "LS-MSR-0", ProductionOrderNumber = "LS-MSR-0", DishId = Guid.NewGuid(), RecipeId = Guid.NewGuid(), PlannedQty = 10, PlannedStartDate = Now.Date.AddDays(-2), Status = ProductionOrderStatus.Released });
                db.ProductionOrder.Add(new ProductionOrder { Id = todayOrder, ProductionPlanId = todayPlan, ProductionOrderNo = "LS-MSR-1", ProductionOrderNumber = "LS-MSR-1", DishId = Guid.NewGuid(), RecipeId = Guid.NewGuid(), PlannedQty = 10, PlannedStartDate = Now.Date, Status = ProductionOrderStatus.Released });
                db.MaterialReservation.Add(new MaterialReservation { Id = oldRes, ProductionOrderId = oldOrder, IngredientId = ingredient, UnitId = kg, RequiredQty = 5, ReservedQty = 5, ReservedQuantity = 5, Status = MaterialReservationStatus.Reserved });
                db.MaterialReservation.Add(new MaterialReservation { Id = todayRes, ProductionOrderId = todayOrder, IngredientId = ingredient, UnitId = kg, RequiredQty = 3, ReservedQty = 3, ReservedQuantity = 3, Status = MaterialReservationStatus.Reserved });
                return Task.CompletedTask;
            });
            (await AsJobAsync(f, sp => sp.GetRequiredService<IProductionOrderService>().ReleaseStaleReservationsAsync(Now.Date))).Should().Equal("LS-MSR-0");
            var old = await f.QueryAsync(db => db.MaterialReservation.AsNoTracking().SingleAsync(r => r.Id == oldRes));
            (old.Status, old.ReservedQuantity).Should().Be((MaterialReservationStatus.Released, 0m));
            (await f.QueryAsync(db => db.MaterialReservation.AsNoTracking().SingleAsync(r => r.Id == todayRes))).Status.Should().Be(MaterialReservationStatus.Reserved, "lệnh hôm nay giữ nguyên");
            (await f.QueryAsync(db => db.ProductionOrder.AsNoTracking().SingleAsync(o => o.Id == oldOrder))).Note.Should().Contain("giải phóng giữ chỗ còn lại");
            (await AsJobAsync(f, sp => sp.GetRequiredService<IProductionOrderService>().ReleaseStaleReservationsAsync(Now.Date))).Should().BeEmpty("chạy lại = 0");
        }
    }
}
