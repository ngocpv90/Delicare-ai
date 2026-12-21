using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Implement.Approval;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Approval
{
    /// <summary>
    /// APR-UI-1 (D-81): khuôn tóm tắt chung (có / không cảnh báo), duyệt nhiều chỉ dòng Bình thường thuộc loại rủi ro thấp (máy chủ kiểm lại),
    /// Tôi đã gửi + Nhắc (chặn &lt; 4 giờ), kế hoạch SX giữ Nháp chờ COO nằm trong hộp và duyệt được, người duyệt nghỉ → leo thang ngay.
    /// </summary>
    public class ApprovalHubTests : IClassFixture<InMemoryApiFactory>
    {
        private static readonly DateTime Today = new(2026, 12, 10);
        private static readonly DateTime Monday = new(2026, 12, 14);
        private readonly InMemoryApiFactory _factory;

        public ApprovalHubTests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = Today.AddHours(8);
        }

        private Task<Guid> UserAsync(string userName, string[]? approve = null, string? group = null) => UserAsync(_factory, userName, approve, group);

        private static async Task<Guid> UserAsync(InMemoryApiFactory factory, string userName, string[]? approve = null, string? group = null)
        {
            Guid userId = Guid.NewGuid(), groupId = Guid.NewGuid();
            await factory.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = userId, UserName = userName, IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = groupId, Name = group ?? "AH-" + groupId.ToString("N")[..6] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = userId, UserGroupId = groupId });
                foreach (string link in (approve ?? []).Select(s => "#/wf-inbox?type=" + s))
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(m => m.MetaLink == link);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true, LevelShow = 2 };
                        db.ObjectMenu.Add(menu);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = groupId, ObjectMenuId = menu.Id, AllowAccess = true, AllowEdit = true });
                }
            });
            return userId;
        }

        /// <summary>Ca + đơn vị + nhân viên (mã = tên đăng nhập – HrRules.ResolveEmployeeAsync).</summary>
        private Task<(Guid Shift, Guid[] Employees)> WorldAsync(string key, params string[] codes) => WorldAsync(_factory, key, codes);

        private static async Task<(Guid Shift, Guid[] Employees)> WorldAsync(InMemoryApiFactory factory, string key, params string[] codes)
        {
            Guid shift = Guid.NewGuid(), ou = Guid.NewGuid();
            var ids = codes.Select(_ => Guid.NewGuid()).ToArray();
            await factory.SeedAsync(db =>
            {
                db.Shift.Add(new Shift { Id = shift, Code = key + "-TRUA", Name = "Trưa " + key, StartTime = new TimeSpan(10, 30, 0), EndTime = new TimeSpan(13, 30, 0), Status = "Active" });
                db.OrganizationUnit.Add(new OrganizationUnit { Id = ou, CompanyId = Guid.NewGuid(), Code = key + "-BEP", Name = "Bếp " + key, UnitType = "BRANCH" });
                for (int i = 0; i < codes.Length; i++)
                {
                    db.Employee.Add(new Employee { Id = ids[i], Code = codes[i], EmployeeCode = codes[i], FullName = $"NV {codes[i]}", OrganizationUnitId = ou, Status = "Active" });
                }
                return Task.CompletedTask;
            });
            return (shift, ids);
        }

        [Fact]
        public async Task Leave_summary_flags_assigned_shifts_and_bulk_requires_warning_acknowledgement()
        {
            var w = await WorldAsync("AH1", "AH1-E1", "AH1-E2");
            using var admin = _factory.CreateAuthorizedClient();
            using var e1 = _factory.CreateAuthorizedClient(await UserAsync("AH1-E1"));
            using var e2 = _factory.CreateAuthorizedClient(await UserAsync("AH1-E2"));
            using var hr = _factory.CreateAuthorizedClient(await UserAsync("ah1-hr", ["hr-leave"]));
            (await admin.PostFormAsync("/api/ShiftAssignment/BulkAssign", ("EmployeeIds", w.Employees[1]), ("ShiftId", w.Shift), ("FromDate", Monday), ("ToDate", Monday.AddDays(4)))).Ok();

            Guid normal = (await e1.PostFormAsync("/api/LeaveRequest/Create", ("FromDate", Monday.AddDays(1)), ("ToDate", Monday.AddDays(2)), ("LeaveTypeCode", "ANNUAL"), ("Reason", "Về quê")))
                .Ok().GetProperty("request").GetProperty("id").GetGuid();
            Guid flagged = (await e2.PostFormAsync("/api/LeaveRequest/Create", ("FromDate", Monday.AddDays(1)), ("ToDate", Monday.AddDays(1)), ("LeaveTypeCode", "ANNUAL"), ("Reason", "Việc nhà")))
                .Ok().GetProperty("request").GetProperty("id").GetGuid();
            Guid rNormal = await _factory.QueryAsync(db => db.ApprovalRequest.Where(a => a.BusinessId == normal).Select(a => a.Id).SingleAsync());
            Guid rFlagged = await _factory.QueryAsync(db => db.ApprovalRequest.Where(a => a.BusinessId == flagged).Select(a => a.Id).SingleAsync());

            var list = (await hr.GetResultAsync("/api/ApprovalRequest/GetMyPending")).ListData.EnumerateArray().ToList();
            var a = list.Single(x => x.GetProperty("id").GetGuid() == rNormal);
            var s = a.GetProperty("summary");
            s.GetProperty("typeName").GetString().Should().Be("Đơn xin nghỉ");
            s.GetProperty("moduleName").GetString().Should().Be("Nhân sự");
            s.GetProperty("title").GetString().Should().Contain("NV AH1-E1").And.Contain("2 ngày");
            s.GetProperty("reason").GetString().Should().Be("Về quê");
            s.GetProperty("flags").GetArrayLength().Should().Be(0, "không có ca đã phân → Bình thường");
            a.GetProperty("canBulk").GetBoolean().Should().BeTrue("APR-UI-2.3 (D-145): mọi loại chọn được để duyệt hàng loạt");
            var b = list.Single(x => x.GetProperty("id").GetGuid() == rFlagged);
            b.GetProperty("summary").GetProperty("flags")[0].GetProperty("text").GetString().Should().Contain("ca đã phân");
            b.GetProperty("summary").GetProperty("lines").GetArrayLength().Should().Be(1);
            b.GetProperty("canBulk").GetBoolean().Should().BeTrue("có cảnh báo vẫn chọn được – duyệt phải xác nhận đã xem");

            var bulk = await hr.PostAsync("/api/ApprovalRequest/DecideBulk", System.Net.Http.Json.JsonContent.Create(new { listId = new[] { rNormal, rFlagged, Guid.NewGuid() } }));
            var results = (await LegacyResult.ReadAsync(bulk)).ListData.EnumerateArray().ToList();
            results.Single(x => x.GetProperty("id").GetGuid() == rNormal).GetProperty("ok").GetBoolean().Should().BeTrue();
            results.Single(x => x.GetProperty("id").GetGuid() == rFlagged).GetProperty("message").GetString().Should().Be(ConstantHelper.Message.ApprovalBulkWarnNotSeen);
            results.Count(x => !x.GetProperty("ok").GetBoolean()).Should().Be(2, "yêu cầu có cảnh báo chưa xác nhận đã xem và id lạ bị máy chủ từ chối");
            (await _factory.QueryAsync(db => db.LeaveRequest.AsNoTracking().SingleAsync(l => l.Id == normal))).RequestStatus.Should().Be(LeaveRequestStatus.Approved);
            (await _factory.QueryAsync(db => db.LeaveRequest.AsNoTracking().SingleAsync(l => l.Id == flagged))).RequestStatus.Should().Be(LeaveRequestStatus.Pending);

            // Tôi đã duyệt.
            (await hr.GetResultAsync("/api/ApprovalRequest/GetMyDecided?page=1&pageSize=10")).ListData.EnumerateArray()
                .Should().Contain(x => x.GetProperty("id").GetGuid() == rNormal && x.GetProperty("decisionCode").GetString() == "APPROVE");

            // Tôi đã gửi + Nhắc: lần 1 được, lần 2 trong 4 giờ bị chặn, qua 4 giờ được lại.
            var sent = (await e2.GetResultAsync("/api/ApprovalRequest/GetMySent")).ListData.EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == rFlagged);
            sent.GetProperty("holderNames").GetString().Should().Contain("ah1-hr");
            sent.GetProperty("canRemind").GetBoolean().Should().BeTrue();
            (await e2.PostFormAsync("/api/ApprovalRequest/Remind", ("Id", rFlagged))).Ok();
            (await e2.PostFormAsync("/api/ApprovalRequest/Remind", ("Id", rFlagged))).Fail("Đã nhắc lúc");
            (await hr.PostFormAsync("/api/ApprovalRequest/Remind", ("Id", rFlagged))).Fail("Chỉ người gửi");
            _factory.Clock.FixedNow = Today.AddHours(12).AddMinutes(1);
            (await e2.PostFormAsync("/api/ApprovalRequest/Remind", ("Id", rFlagged))).Ok();
            _factory.Clock.FixedNow = Today.AddHours(8);
        }

        [Fact]
        public async Task Purchase_order_and_stock_count_summaries_flag_price_jump_manual_po_and_large_count_lines()
        {
            Guid sup = Guid.NewGuid(), other = Guid.NewGuid(), kg = Guid.NewGuid(), tomato = Guid.NewGuid(), oldPo = Guid.NewGuid(), newPo = Guid.NewGuid(), okPo = Guid.NewGuid(), pr = Guid.NewGuid();
            Guid wh = Guid.NewGuid(), sc = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-AH2", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = tomato, Code = "CC-AH2", Name = "Cà chua AH2", BaseUnitId = kg });
                db.Supplier.AddRange(new Supplier { Id = sup, Code = "S-AH2", Name = "Rau sạch AH2", Status = "Active" }, new Supplier { Id = other, Code = "S-AH2B", Name = "NCC ưu tiên AH2", Status = "Active" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = other, IngredientId = tomato, IsPreferred = true, UnitPrice = 21000, PurchaseUomId = kg, Status = "Active" });
                db.PurchaseOrder.AddRange(
                    new PurchaseOrder { Id = oldPo, PurchaseOrderNumber = "PO-AH2-OLD", SupplierId = sup, OrderDate = Today.AddDays(-7), Status = PurchaseOrderStatus.Received, TotalAmount = 2_200_000 },
                    new PurchaseOrder { Id = newPo, PurchaseOrderNumber = "PO-AH2-NEW", SupplierId = sup, OrderDate = Today, Status = PurchaseOrderStatus.PendingApproval, TotalAmount = 10_920_000 },
                    new PurchaseOrder { Id = okPo, PurchaseOrderNumber = "PO-AH2-OK", SupplierId = other, PurchaseRequestId = pr, OrderDate = Today, Status = PurchaseOrderStatus.PendingApproval, TotalAmount = 2_100_000 });
                db.PurchaseOrderLine.AddRange(
                    new PurchaseOrderLine { Id = Guid.NewGuid(), PurchaseOrderId = oldPo, IngredientId = tomato, Quantity = 100, UnitPrice = 22000, UnitId = kg },
                    new PurchaseOrderLine { Id = Guid.NewGuid(), PurchaseOrderId = newPo, IngredientId = tomato, Quantity = 420, UnitPrice = 26000, UnitId = kg },
                    new PurchaseOrderLine { Id = Guid.NewGuid(), PurchaseOrderId = okPo, IngredientId = tomato, Quantity = 100, UnitPrice = 21000, UnitId = kg });
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "KHO-AH2", Name = "Kho lạnh AH2" });
                db.StockCount.Add(new StockCount { Id = sc, CountNumber = "KK-AH2", WarehouseId = wh, CountDate = Today, Status = "PendingApproval" });
                db.StockCountLine.AddRange(
                    new StockCountLine { Id = Guid.NewGuid(), StockCountId = sc, IngredientId = tomato, UnitId = kg, SystemQuantity = 75, PhysicalQuantity = 70.8m, VarianceQuantity = -4.2m, VarianceValue = -1_000_000 },
                    new StockCountLine { Id = Guid.NewGuid(), StockCountId = sc, IngredientId = tomato, UnitId = kg, SystemQuantity = 120, PhysicalQuantity = 118.5m, VarianceQuantity = -1.5m });
                return Task.CompletedTask;
            });
            ApprovalSummaryContext Ctx(Data.Connection.DatabaseContext db) => new() { Db = db, Rules = new BusinessRulesOptions(), Now = Today.AddHours(8) };

            var po = (await _factory.QueryAsync(db => ApprovalSummaries.PurchaseOrderAsync(newPo, Ctx(db))))!;
            po.Title.Should().Contain("Rau sạch AH2").And.Contain("10.920.000 đ").And.Contain("1 dòng");
            po.Flags.Select(f => f.Text).Should().Contain(t => t.Contains("lập tay"))
                .And.Contain(t => t.StartsWith("Giá Cà chua AH2 cao hơn lần mua trước 18,2 %"))
                .And.Contain(t => t == "Không phải NCC gợi ý cho Cà chua AH2");
            po.Lines.Single().Highlight.Should().BeTrue();
            po.Lines.Single().Cells[2].Should().Contain("+18,2 %");
            var ok = (await _factory.QueryAsync(db => ApprovalSummaries.PurchaseOrderAsync(okPo, Ctx(db))))!;
            ok.Flags.Should().BeEmpty("NCC ưu tiên, từ đề nghị mua, chưa có lần mua trước để so → Bình thường");

            var count = (await _factory.QueryAsync(db => ApprovalSummaries.StockCountAsync(sc, Ctx(db))))!;
            count.Flags.Should().ContainSingle().Which.Text.Should().Contain("Cà chua AH2 lệch").And.Contain("5,6 %");
            count.Lines.First().Highlight.Should().BeTrue();
            count.Lines.Last().Highlight.Should().BeFalse("lệch 1,3 % ≤ 5 %");
            count.MainValue.Should().Be("−1.000.000 đ");
        }

        [Fact]
        public async Task Held_production_plan_shows_in_coo_inbox_and_is_approved_through_decide()
        {
            Guid plan = Guid.NewGuid(), dish = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.Dish.Add(new Dish { Id = dish, Code = "MON-AH3", Name = "Món AH3" });
                db.ProductionPlan.Add(new ProductionPlan
                {
                    Id = plan, PlanNumber = "KH-AH3", ProductionDate = Today.AddDays(1), PlanDate = Today.AddDays(1), Status = ProductionPlanStatus.Draft,
                    Note = "{\"Source\":\"GENERATE\"}",
                });
                db.AuditChange.Add(new AuditChange { Id = Guid.NewGuid(), IdChange = plan, EntityName = "ProductionPlan", Action = "AutoRun", Changes = "20:02 10/12/2026 Hệ thống KHÔNG tự phát hành – chờ COO duyệt: Thiếu 35 kg ức gà cho ca trưa", CreatedDate = new DateTime(2026, 12, 10, 20, 2, 0), IsDeleted = false }); // GAP-COL-1 P2: nhật ký tự chạy
                db.ProductionPlanLine.Add(new ProductionPlanLine { Id = Guid.NewGuid(), ProductionPlanId = plan, DishId = dish, PlannedQuantity = 120, PlannedQty = 120 });
                return Task.CompletedTask;
            });
            using var coo = _factory.CreateAuthorizedClient(await UserAsync("ah3-coo", ["prod-plan"]));
            using var hr = _factory.CreateAuthorizedClient(await UserAsync("ah3-hr", ["hr-leave"]));
            var item = (await coo.GetResultAsync("/api/ApprovalRequest/GetMyPending")).ListData.EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == plan);
            item.GetProperty("source").GetString().Should().Be("PLAN");
            item.GetProperty("summary").GetProperty("typeName").GetString().Should().Be("Kế hoạch sản xuất");
            item.GetProperty("summary").GetProperty("flags")[0].GetProperty("text").GetString().Should().Be("Thiếu 35 kg ức gà cho ca trưa");
            (await hr.GetResultAsync("/api/ApprovalRequest/GetMyPending")).ListData.EnumerateArray().Should().NotContain(x => x.GetProperty("id").GetGuid() == plan, "không có quyền duyệt kế hoạch");
            (await coo.GetResultAsync($"/api/ApprovalRequest/GetDetail?id={plan}")).Ok().GetProperty("canDecide").GetBoolean().Should().BeTrue();
            (await coo.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", plan), ("Approve", false), ("Note", "x"))).Fail("không có thao tác từ chối");
            (await hr.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", plan), ("Approve", true))).Fail("không có quyền");
            (await coo.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", plan), ("Approve", true))).Ok();
            (await _factory.QueryAsync(db => db.ProductionPlan.AsNoTracking().SingleAsync(p => p.Id == plan))).Status.Should().Be(ProductionPlanStatus.Approved);
            (await coo.GetResultAsync("/api/ApprovalRequest/GetMyPending")).ListData.EnumerateArray().Should().NotContain(x => x.GetProperty("id").GetGuid() == plan);
        }

        [Fact]
        public async Task Absent_approver_escalates_immediately_to_next_level()
        {
            // Factory riêng: các test khác trong lớp có người duyệt đơn nghỉ không nghỉ → sẽ không phải leo thang.
            using var factory = new InMemoryApiFactory();
            factory.Clock.FixedNow = Today.AddHours(8);
            var w = await WorldAsync(factory, "AH4", "AH4-E1", "AH4-HR");
            using var e1 = factory.CreateAuthorizedClient(await UserAsync(factory, "AH4-E1"));
            await UserAsync(factory, "AH4-HR", ["hr-leave"]);
            Guid cooUser = await UserAsync(factory, "ah4-coo", group: "COO");
            // Người duyệt duy nhất (AH4-HR) có đơn nghỉ Đã duyệt phủ hôm nay.
            await factory.SeedAsync(db =>
            {
                db.LeaveRequest.Add(new LeaveRequest { Id = Guid.NewGuid(), RequestNo = "DN-AH4", EmployeeId = w.Employees[1], FromDate = Today.AddDays(-1), ToDate = Today.AddDays(1), LeaveTypeCode = "ANNUAL", RequestStatus = LeaveRequestStatus.Approved });
                return Task.CompletedTask;
            });
            Guid leave = (await e1.PostFormAsync("/api/LeaveRequest/Create", ("FromDate", Monday), ("ToDate", Monday), ("LeaveTypeCode", "ANNUAL"), ("Reason", "Khám bệnh")))
                .Ok().GetProperty("request").GetProperty("id").GetGuid();
            var request = await factory.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessId == leave));
            var mark = await factory.QueryAsync(db => db.ApprovalItem.AsNoTracking().SingleAsync(i => i.ApprovalRequestId == request.Id && i.ActionCode == ApprovalRequestService.AbsentActionCode));
            mark.PayloadJson.Should().Contain("2026-12-10").And.Contain("\"level\":2");
            using var admin = factory.CreateAuthorizedClient();
            (await admin.GetResultAsync($"/api/ApprovalRequest/GetDetail?id={request.Id}")).Ok().GetProperty("summary").GetProperty("flags")[0].GetProperty("text").GetString()
                .Should().Contain("đang nghỉ");
            cooUser.Should().NotBeEmpty();
        }

        /// <summary>
        /// BOT-OFF-1 (D-208 c): người duyệt nghỉ SAU khi yêu cầu đã gửi → job "Kiểm tra định kỳ" (OpsWatch, container job – trước đây vòng WatchPump của messaging)
        /// ghi mục leo thang ABSENT; chạy lại không ghi thêm. Kết quả lượt chạy có đủ 17 việc.
        /// </summary>
        [Fact]
        public async Task Ops_watch_job_escalates_when_approver_goes_on_leave_after_submit()
        {
            using var factory = new InMemoryApiFactory();
            Guid system = Guid.NewGuid();
            factory.Settings["SystemUsers:JobUserId"] = system.ToString();
            factory.Clock.FixedNow = Today.AddHours(8);
            var w = await WorldAsync(factory, "AH5", "AH5-E1", "AH5-HR");
            using var e1 = factory.CreateAuthorizedClient(await UserAsync(factory, "AH5-E1"));
            await UserAsync(factory, "AH5-HR", ["hr-leave"]);
            await UserAsync(factory, "ah5-coo", group: "COO");
            await factory.SeedAsync(db => { db.User.Add(new User { Id = system, UserName = "system-ah5", IsActive = true }); return Task.CompletedTask; });
            Guid leave = (await e1.PostFormAsync("/api/LeaveRequest/Create", ("FromDate", Monday), ("ToDate", Monday), ("LeaveTypeCode", "ANNUAL"), ("Reason", "Khám bệnh")))
                .Ok().GetProperty("request").GetProperty("id").GetGuid();
            var request = await factory.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessId == leave));
            (await factory.QueryAsync(db => db.ApprovalItem.AsNoTracking().CountAsync(i => i.ApprovalRequestId == request.Id && i.ActionCode == ApprovalRequestService.AbsentActionCode)))
                .Should().Be(0, "người duyệt chưa nghỉ lúc gửi");
            await factory.SeedAsync(db =>
            {
                db.LeaveRequest.Add(new LeaveRequest { Id = Guid.NewGuid(), RequestNo = "DN-AH5", EmployeeId = w.Employees[1], FromDate = Today, ToDate = Today.AddDays(1), LeaveTypeCode = "ANNUAL", RequestStatus = LeaveRequestStatus.Approved });
                return Task.CompletedTask;
            });
            for (int i = 0; i < 2; i++)
            {
                using var scope = factory.Services.CreateScope();
                var job = scope.ServiceProvider.GetServices<AppDelicare.Services.Jobs.IScheduledJob>().Single(j => j.Code == AppDelicare.Services.Jobs.OpsWatchJob.JobCode);
                job.DefaultEverySeconds.Should().Be(300);
                using (scope.ServiceProvider.GetRequiredService<AppDelicare.Data.Share.ICurrentActor>().BeginScope(AppDelicare.Data.Share.ActorInfo.ForSystem(system), "job-ah5"))
                {
                    var outcome = await job.RunAsync(factory.Clock.Now, CancellationToken.None);
                    outcome.Status.Should().Be(AppDelicare.Services.Jobs.JobRunStatus.Succeeded, outcome.Message);
                }
            }
            (await factory.QueryAsync(db => db.ApprovalItem.AsNoTracking().CountAsync(i => i.ApprovalRequestId == request.Id && i.ActionCode == ApprovalRequestService.AbsentActionCode)))
                .Should().Be(1, "job ghi leo thang 1 lần / yêu cầu / cấp / ngày");
            using var check = factory.Services.CreateScope();
            var watch = await check.ServiceProvider.GetRequiredService<IOpsWatchService>().Run();
            watch.Data!.ListCheck.Select(c => c.Code).Should().BeEquivalentTo(AppDelicare.Services.Implement.Messaging.OpsWatchService.Checks.Select(c => c.Code), "đủ 17 việc");
            watch.Data.ListCheck.Should().OnlyContain(c => !c.Error);
        }

        /// <summary>
        /// APR-UI-2.3 (D-145 d): từ chối hàng loạt bắt lý do chung; duyệt hàng loạt có yêu cầu cảnh báo khi đã xác nhận đã xem → duyệt hết;
        /// một id không còn chờ không chặn các id khác (kết quả từng dòng).
        /// </summary>
        [Fact]
        public async Task Bulk_reject_requires_reason_and_acknowledged_bulk_approves_flagged_rows()
        {
            var w = await WorldAsync("AH9", "AH9-E1", "AH9-E2");
            using var admin = _factory.CreateAuthorizedClient();
            using var e1 = _factory.CreateAuthorizedClient(await UserAsync("AH9-E1"));
            using var e2 = _factory.CreateAuthorizedClient(await UserAsync("AH9-E2"));
            using var hr = _factory.CreateAuthorizedClient(await UserAsync("ah9-hr", ["hr-leave"]));
            (await admin.PostFormAsync("/api/ShiftAssignment/BulkAssign", ("EmployeeIds", w.Employees[1]), ("ShiftId", w.Shift), ("FromDate", Monday), ("ToDate", Monday.AddDays(4)))).Ok();
            async Task<Guid> LeaveAsync(HttpClient c, DateTime from, DateTime to)
            {
                Guid leave = (await c.PostFormAsync("/api/LeaveRequest/Create", ("FromDate", from), ("ToDate", to), ("LeaveTypeCode", "ANNUAL"), ("Reason", "Việc riêng")))
                    .Ok().GetProperty("request").GetProperty("id").GetGuid();
                return await _factory.QueryAsync(db => db.ApprovalRequest.Where(a => a.BusinessId == leave).Select(a => a.Id).SingleAsync());
            }
            Guid n1 = await LeaveAsync(e1, Monday.AddDays(7), Monday.AddDays(7));
            Guid n2 = await LeaveAsync(e1, Monday.AddDays(9), Monday.AddDays(9));
            Guid f = await LeaveAsync(e2, Monday.AddDays(2), Monday.AddDays(2));
            async Task<(LegacyResult Res, List<System.Text.Json.JsonElement> Rows)> BulkAsync(object body)
            {
                var res = await LegacyResult.ReadAsync(await hr.PostAsync("/api/ApprovalRequest/DecideBulk", System.Net.Http.Json.JsonContent.Create(body)));
                return (res, res.ListData.ValueKind == System.Text.Json.JsonValueKind.Array ? res.ListData.EnumerateArray().ToList() : []);
            }
            async Task<string?> StatusAsync(Guid id) => await _factory.QueryAsync(db => db.ApprovalRequest.Where(a => a.Id == id).Select(a => a.RequestStatus).SingleAsync());

            // Từ chối không lý do → máy chủ chặn cả lần (không yêu cầu nào đổi).
            var noReason = await BulkAsync(new { listId = new[] { n1 }, approve = false, note = "  " });
            noReason.Res.Code.Should().Be(400);
            noReason.Res.Message.Should().Be(ConstantHelper.Message.ApprovalBulkRejectNote);
            (await StatusAsync(n1)).Should().Be("Pending");

            // Từ chối có lý do chung + 1 id lạ → n1 bị từ chối, id lạ báo riêng.
            var rej = await BulkAsync(new { listId = new[] { n1, Guid.NewGuid() }, approve = false, note = "Trùng lịch kiểm kê" });
            rej.Res.Message.Should().Be(string.Format(ConstantHelper.Message.ApprovalBulkRejected, 1, 2));
            rej.Rows.Single(x => x.GetProperty("id").GetGuid() == n1).GetProperty("ok").GetBoolean().Should().BeTrue();
            (await StatusAsync(n1)).Should().Be("Rejected");

            // Duyệt hàng loạt gồm 1 yêu cầu cảnh báo – đã xác nhận đã xem → duyệt cả hai.
            var ok = await BulkAsync(new { listId = new[] { n2, f }, acknowledgeWarnings = true });
            ok.Res.Message.Should().Be(string.Format(ConstantHelper.Message.ApprovalBulkDone, 2, 2));
            ok.Rows.Should().OnlyContain(x => x.GetProperty("ok").GetBoolean());
            (await StatusAsync(n2)).Should().Be("Approved");
            (await StatusAsync(f)).Should().Be("Approved");
        }

        /// <summary>
        /// APR-UI-2.3 (D-145 d): một lần duyệt hàng loạt gồm NHIỀU LOẠI (đơn nghỉ bình thường + đơn nghỉ cảnh báo + đơn mua hàng) và loại bị cấm hàng loạt
        /// (kế hoạch SX giữ Nháp) + id lạ → máy chủ duyệt từng cái, báo kết quả từng dòng; loại bị cấm và id lạ báo riêng, không chặn các cái khác.
        /// </summary>
        [Fact]
        public async Task Bulk_approves_mixed_types_and_reports_blocked_type_per_row()
        {
            var w = await WorldAsync("AH10", "AH10-E1", "AH10-E2");
            using var admin = _factory.CreateAuthorizedClient();
            using var e1 = _factory.CreateAuthorizedClient(await UserAsync("AH10-E1"));
            using var e2 = _factory.CreateAuthorizedClient(await UserAsync("AH10-E2"));
            using var boss = _factory.CreateAuthorizedClient(await UserAsync("ah10-boss", ["hr-leave", "scm-po", "prod-plan"]));
            (await admin.PostFormAsync("/api/ShiftAssignment/BulkAssign", ("EmployeeIds", w.Employees[1]), ("ShiftId", w.Shift), ("FromDate", Monday), ("ToDate", Monday.AddDays(4)))).Ok();
            async Task<Guid> LeaveAsync(HttpClient c, DateTime d)
            {
                Guid leave = (await c.PostFormAsync("/api/LeaveRequest/Create", ("FromDate", d), ("ToDate", d), ("LeaveTypeCode", "ANNUAL"), ("Reason", "AH10")))
                    .Ok().GetProperty("request").GetProperty("id").GetGuid();
                return await _factory.QueryAsync(db => db.ApprovalRequest.Where(a => a.BusinessId == leave).Select(a => a.Id).SingleAsync());
            }
            Guid normal = await LeaveAsync(e1, Monday.AddDays(8));
            Guid flagged = await LeaveAsync(e2, Monday.AddDays(1));

            Guid sup = Guid.NewGuid(), kg = Guid.NewGuid(), meat = Guid.NewGuid(), po = Guid.NewGuid(), plan = Guid.NewGuid(), dish = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-AH10", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = meat, Code = "THIT-AH10", Name = "Thịt AH10", BaseUnitId = kg });
                db.Supplier.Add(new Supplier { Id = sup, Code = "S-AH10", Name = "NCC AH10", Status = "Active" });
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = "PO-AH10", SupplierId = sup, OrderDate = Today, Status = "Draft", TotalAmount = 1_000_000 });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = Guid.NewGuid(), PurchaseOrderId = po, IngredientId = meat, Quantity = 10, UnitId = kg, UomId = kg, UnitPrice = 100000, LineAmount = 1_000_000, Amount = 1_000_000 });
                db.Dish.Add(new Dish { Id = dish, Code = "MON-AH10", Name = "Món AH10" });
                db.ProductionPlan.Add(new ProductionPlan
                {
                    Id = plan, PlanNumber = "KH-AH10", ProductionDate = Today.AddDays(2), PlanDate = Today.AddDays(2), Status = ProductionPlanStatus.Draft,
                    Note = "{\"Source\":\"GENERATE\"}",
                });
                db.AuditChange.Add(new AuditChange { Id = Guid.NewGuid(), IdChange = plan, EntityName = "ProductionPlan", Action = "AutoRun", Changes = "20:02 Hệ thống KHÔNG tự phát hành – chờ COO duyệt: thiếu nguyên liệu", CreatedDate = new DateTime(2026, 12, 10, 20, 2, 0), IsDeleted = false }); // GAP-COL-1 P2: nhật ký tự chạy
                db.ProductionPlanLine.Add(new ProductionPlanLine { Id = Guid.NewGuid(), ProductionPlanId = plan, DishId = dish, PlannedQuantity = 50, PlannedQty = 50 });
                return Task.CompletedTask;
            });
            await _factory.LegacySubmitAsync("PURCHASE_ORDER", po); // PM-1: đơn cũ đang chờ duyệt (gửi trước D-180)
            Guid poReq = await _factory.QueryAsync(db => db.ApprovalRequest.Where(a => a.BusinessId == po).Select(a => a.Id).SingleAsync());

            var pending = (await boss.GetResultAsync("/api/ApprovalRequest/GetMyPending")).ListData.EnumerateArray().ToList();
            pending.Select(x => x.GetProperty("businessType").GetString()).Should().Contain(["LEAVE_REQUEST", "PURCHASE_ORDER"]);
            var planRow = pending.Single(x => x.GetProperty("id").GetGuid() == plan);
            planRow.GetProperty("canBulk").GetBoolean().Should().BeFalse();
            planRow.GetProperty("bulkBlockReason").GetString().Should().Be(ConstantHelper.Message.ApprovalBulkPlanBlocked);
            pending.Single(x => x.GetProperty("id").GetGuid() == poReq).GetProperty("canBulk").GetBoolean().Should().BeTrue("đơn mua hàng cũng duyệt hàng loạt được (thay giới hạn D-81 d)");

            Guid stranger = Guid.NewGuid();
            var res = await LegacyResult.ReadAsync(await boss.PostAsync("/api/ApprovalRequest/DecideBulk",
                System.Net.Http.Json.JsonContent.Create(new { listId = new[] { normal, flagged, poReq, plan, stranger }, acknowledgeWarnings = true })));
            res.Message.Should().Be(string.Format(ConstantHelper.Message.ApprovalBulkDone, 3, 5));
            var rows = res.ListData.EnumerateArray().ToDictionary(x => x.GetProperty("id").GetGuid());
            rows[normal].GetProperty("ok").GetBoolean().Should().BeTrue();
            rows[flagged].GetProperty("ok").GetBoolean().Should().BeTrue();
            rows[poReq].GetProperty("ok").GetBoolean().Should().BeTrue();
            rows[plan].GetProperty("message").GetString().Should().Be(ConstantHelper.Message.ApprovalBulkPlanBlocked);
            rows[stranger].GetProperty("message").GetString().Should().Be(ConstantHelper.Message.ApprovalBulkNotPending);
            (await _factory.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.Id == po))).Status.Should().Be("Approved");
            (await _factory.QueryAsync(db => db.ProductionPlan.AsNoTracking().SingleAsync(p => p.Id == plan))).Status.Should().Be(ProductionPlanStatus.Draft, "loại bị cấm hàng loạt không bị đụng");
        }
    }
}
