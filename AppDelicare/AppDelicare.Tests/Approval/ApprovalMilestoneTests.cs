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
        public async Task Purchase_slip_has_no_supplier_milestone_and_draft_request_is_not_submitted_alone()
        {
            // PM-1 (D-180): phiếu mua không hết hạn theo giờ chốt NCC (job chỉ nhắc người duyệt); yêu cầu mua Nháp không gửi duyệt riêng – đưa vào phiếu mua.
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            using var admin = f.CreateAuthorizedClient();
            Guid pr = await DraftPurchaseRequestAsync(f, "MS1", Now.Date.AddDays(2));
            (await admin.PostFormAsync("/api/PurchaseRequest/Submit", ("Id", pr))).Fail("phiếu mua");
            (await f.QueryAsync(db => db.ApprovalRequest.CountAsync(a => a.BusinessId == pr))).Should().Be(0);

            var s = await f.SeedPricedAsync("MS1B", 1, 1);
            var slip = await admin.CreateSlipAsync(new PurchaseSlipTestHelpers.SlipLine(s.Ingredients[0], Now.Date.AddDays(2), 5m, s.Unit, s.Suppliers[0]));
            var request = await RequestOfAsync(f, slip.SlipId());
            request.DueAt.Should().NotBe(Now.Date.AddDays(1).AddHours(20), "không còn mốc giờ chốt NCC cho phiếu mua");
            using (var scope = f.Services.CreateScope())
            {
                var configured = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<BusinessRulesOptions>>().Value;
                var db = scope.ServiceProvider.GetRequiredService<AppDelicare.Data.Connection.DatabaseContext>();
                (await ApprovalMilestones.ResolveAsync(db, configured, "PURCHASE_REQUEST", slip.SlipId(), Now)).Should().BeNull();
            }
            f.Clock.FixedNow = Now.Date.AddDays(1).AddHours(21);
            (await AsJobAsync(f, sp => sp.GetRequiredService<IApprovalRequestService>().ExpireByMilestoneAsync())).Expired.Should().Be(0, "qua 20:00 vẫn không hết hạn");
            (await RequestOfAsync(f, slip.SlipId())).RequestStatus.Should().NotBe("Expired");
        }

        [Fact]
        public async Task Legacy_hour_due_is_rescheduled_to_the_configured_milestone()
        {
            // Bật lại mốc SUPPLIER_SEND cho PURCHASE_REQUEST chỉ trong test này để giữ kiểm tra "yêu cầu cũ hạn theo giờ → cập nhật hạn = mốc" (FIX-E2E-1.2).
            using var f = new InMemoryApiFactory();
            f.Settings["BusinessRules:ApprovalMilestone:Types:PURCHASE_REQUEST"] = "SUPPLIER_SEND";
            f.Clock.FixedNow = Now;
            using var admin = f.CreateAuthorizedClient();
            var s = await f.SeedPricedAsync("MS2", 1, 1);
            var slip = await admin.CreateSlipAsync(new PurchaseSlipTestHelpers.SlipLine(s.Ingredients[0], Now.Date.AddDays(2), 5m, s.Unit, s.Suppliers[0]));
            Guid pr = slip.SlipId();
            DateTime milestone = Now.Date.AddDays(1).AddHours(20);
            (await RequestOfAsync(f, pr)).DueAt.Should().Be(milestone, "cần 12/12 → mốc 20:00 11/12");

            var request = await RequestOfAsync(f, pr);
            await f.SeedAsync(async db =>
            {
                var r = await db.ApprovalRequest.SingleAsync(a => a.Id == request.Id);
                r.DueAt = Now.AddHours(48);
                (await db.ApprovalStep.SingleAsync(s => s.ApprovalRequestId == request.Id && s.StepNo == 1)).DueAt = r.DueAt;
            });
            var result = await AsJobAsync(f, sp => sp.GetRequiredService<IApprovalRequestService>().ExpireByMilestoneAsync());
            (result.Expired, result.Rescheduled).Should().Be((0, 1));
            (await RequestOfAsync(f, pr)).DueAt.Should().Be(milestone);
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
                ["CONTRACT"] = "EFFECTIVE_DATE", ["RECIPE_VERSION"] = "MENU_LOCK",
            });
            configured.Types.Should().NotContainKey("PURCHASE_REQUEST", "PM-1 (D-180): phiếu mua không hết hạn theo giờ chốt NCC – job chỉ nhắc");
        }

        [Fact]
        public async Task Held_plan_due_is_cook_start_and_past_days_leave_the_inbox()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now; // 10/12 09:00 – đã qua 05:00 hôm nay
            Guid today = Guid.NewGuid(), tomorrow = Guid.NewGuid();
            const string held = "Kế hoạch bị giữ – chờ COO duyệt (thiếu công thức)"; // GAP-COL-1 P2: nhật ký tự chạy (AuditChange)
            await f.SeedAsync(db =>
            {
                db.ProductionPlan.Add(new ProductionPlan { Id = today, PlanNo = "KS-MS-T0", PlanNumber = "KS-MS-T0", ProductionDate = Now.Date, PlanDate = Now.Date, Status = "Draft" });
                db.AuditChange.Add(new AuditChange { Id = Guid.NewGuid(), IdChange = today, EntityName = "ProductionPlan", Action = "AutoRun", Changes = held, CreatedDate = new DateTime(2026, 12, 10, 20, 2, 0), IsDeleted = false }); // GAP-COL-1 P2: nhật ký tự chạy
                db.ProductionPlan.Add(new ProductionPlan { Id = tomorrow, PlanNo = "KS-MS-T1", PlanNumber = "KS-MS-T1", ProductionDate = Now.Date.AddDays(1), PlanDate = Now.Date.AddDays(1), Status = "Draft", });
                db.AuditChange.Add(new AuditChange { Id = Guid.NewGuid(), IdChange = tomorrow, EntityName = "ProductionPlan", Action = "AutoRun", Changes = held, CreatedDate = new DateTime(2026, 12, 10, 20, 2, 0), IsDeleted = false }); // GAP-COL-1 P2: nhật ký tự chạy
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
