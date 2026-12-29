using AppDelicare.Model.Request.Custom;
using System.Text.Json.Nodes;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Agent;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KD-1.0 (D-165 b, ③, k): nguồn việc "Việc của tôi". Bộ cung cấp việc chọn theo QUYỀN của người đăng nhập (không theo tên nhóm – D-31):
    /// <list type="bullet">
    /// <item>SALES – có Sửa "Đơn hàng theo ngày": việc của KHÁCH MÌNH PHỤ TRÁCH (Customer.UserAssignId) lấy từ <see cref="IOrderService.GetDay"/>
    /// (cùng hàm với cột Cần chú ý – không hai cách tính), đề xuất bot khách chờ duyệt, kết quả sửa sau chốt, Thứ 6 khách chưa có số tuần sau.</item>
    /// <item>SALES_HEAD – có quyền duyệt đơn (Phê duyệt › Đơn hàng): yêu cầu sửa sau chốt / lệch số chờ mình duyệt.</item>
    /// <item>PURCHASE – có Sửa "Đơn mua": đơn đã duyệt chờ gửi NCC, đơn đã gửi sắp tới giờ giao NCC chưa xác nhận (KD-1.6: dấu xác nhận ở IntegrationLog – GAP-PUR-13).</item>
    /// <item>WAREHOUSE – có Xem "Tồn kho": cảnh báo dưới ngưỡng an toàn (chỉ xem – D-164 i) + việc Kho hôm nay theo quyền từng màn (KHO-2.2 – <see cref="IWarehouseTodayService.GetTasksAsync"/>).</item>
    /// </list>
    /// </summary>
    public partial class MyTaskService(IUnitOfWork unitOfWork, ICurrentActor currentActor, IPermissionService permissionService, IOrderService orderService,
        IApprovalRequestService approvals, ICommonService common, IClock clock, IWarehouseTodayService warehouseToday, IKitchenStoreService kitchenStore,
        Microsoft.Extensions.Options.IOptions<AppDelicare.Model.Option.PurchasePlanOptions> purchasePlan, Lazy<IPurchasePlanService> purchasePlanService, Lazy<IProductionPlanService> productionPlans,
        Microsoft.Extensions.Options.IOptions<AppDelicare.Model.Option.BusinessRulesOptions> prepRules, Lazy<IDeliveryRouteService> routes, Lazy<IQcReviewService> qcReviews, Lazy<IMenuService> menus, Lazy<IWorkTaskService> workTasks) : IMyTaskService
    {
        public const string SourceSales = "SALES", SourceSalesHead = "SALES_HEAD", SourcePurchase = "PURCHASE", SourceWarehouse = "WAREHOUSE", SourceRecipe = "RECIPE_REVIEW", SourceProduction = "PRODUCTION";
        private static readonly Dictionary<string, string> SourceNames = new()
        {
            [SourceSales] = "Kinh doanh", [SourceSalesHead] = "Duyệt đơn hàng", [SourcePurchase] = "Mua hàng", [SourceWarehouse] = "Kho", [SourceRecipe] = "Hậu kiểm công thức", [SourceProduction] = "Sản xuất",
            [SourcePrep] = "Sơ chế", [SourceApproval] = "Chờ tôi duyệt", [SourceComplaint] = "Phản ánh", [SourceContract] = "Hợp đồng", [SourceDispatch] = "Điều phối giao hàng",
            [SourceQaReview] = "Hậu kiểm QA", [SourceQaHold] = "Tạm giữ khẩn cấp", [SourceQaFix] = "Khắc phục ATTP",
            [SourcePacking] = "Chia suất", [SourceDriver] = "Chuyến của tôi", [SourceRecon] = "Đối soát suất ăn",
            [SourceMenuSet] = "Menu món ăn",
        };
        private static readonly string[] ConfirmedStatuses = [OrderStatus.Confirmed, OrderStatus.Locked, OrderStatus.InProduction, OrderStatus.Delivered, OrderStatus.Reconciled];

        public async Task<IResult<MyTaskBoardModel>> GetMine()
        {
            try
            {
                Guid userId = currentActor.RequireActor().UserId;
                var board = await DeadlockRetry.ReadAsync("MyTask.GetMine", () => BuildFor(userId), () => unitOfWork.DbContext.ChangeTracker.Clear());
                return Result<MyTaskBoardModel>.Success(board, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetMine: ", ex.ToString()));
                throw;
            }
        }

        // PERF-1: ghi log khối chậm (> 300 ms) để biết Việc của tôi chậm ở nguồn nào – không đổi kết quả.
        private static async Task Timed(string name, Func<Task> work)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            await work();
            if (sw.ElapsedMilliseconds > 300) Log.Information("[MyTaskService] BuildFor {Section}: {Ms} ms", name, sw.ElapsedMilliseconds);
        }

        public async Task<MyTaskBoardModel> BuildFor(Guid userId)
        {
            var perms = await permissionService.GetAsync(userId);
            DateTime day = clock.Today.AddDays(1);
            var board = new MyTaskBoardModel { Now = clock.Now, MealDate = day, CutoffAt = orderService.CutoffOf(day) };
            if (permissionService.IsAllowed(perms, "crm-order", PermissionAction.Edit))
            {
                board.ListSource.Add(SourceSales);
                await Timed("Sales", () => SalesAsync(board, userId, perms));
                await Timed("MenuChangeNotify", () => MenuChangeNotifyAsync(board, userId));
            }
            if (permissionService.IsAllowed(perms, "crm-order", PermissionAction.Approve))
            {
                board.ListSource.Add(SourceSalesHead);
                await Timed("SalesHead", () => SalesHeadAsync(board));
            }
            if (permissionService.IsAllowed(perms, PurchaseSlipRules.ScreenId, PermissionAction.Edit)) // PM-1.6 (D-180): việc Mua hàng theo màn Mua hàng
            {
                board.ListSource.Add(SourcePurchase);
                await Timed("Purchase", () => PurchaseAsync(board));
            }
            if (permissionService.IsAllowed(perms, "scm-inv-balance", PermissionAction.View))
            {
                board.ListSource.Add(SourceWarehouse);
                await Timed("Warehouse", () => WarehouseAsync(board, userId, perms));
            }
            // SCB-2.2 (D-164 d): việc Kho bảo quản hôm nay – cùng hàm với màn Kho bảo quản hôm nay (Sửa scm-kstore).
            if (permissionService.IsAllowed(perms, KitchenStoreService.ScreenId, PermissionAction.Edit))
            {
                if (!board.ListSource.Contains(SourceWarehouse)) board.ListSource.Add(SourceWarehouse);
                await Timed("KitchenStore", async () => board.ListTask.AddRange(await kitchenStore.GetTasksAsync(userId, perms)));
            }
            // CT-1 (D-181 d): COO (quyền duyệt công thức cấp cuối) – hậu kiểm công thức Bếp trưởng áp dụng ngay.
            if (permissionService.IsAllowed(perms, RecipeService.ScreenId, PermissionAction.Approve))
            {
                int before = board.ListTask.Count;
                await Timed("RecipeReview", () => RecipeReviewAsync(board, userId));
                if (board.ListTask.Count > before) board.ListSource.Add(SourceRecipe);
            }
            // SX-1 (D-191 e + D-194 PLAN-E07-2): Cần xử lý của Kế hoạch sản xuất – Kế hoạch (Sửa prod-plan): chưa có kế hoạch / chưa phát hành / chưa ra lệnh;
            // Bếp trưởng (Sửa công thức): món chờ công thức. Cùng hàm với tab Cần xử lý (GetDays) – không hai cách tính.
            bool planner = permissionService.IsAllowed(perms, "prod-plan", PermissionAction.Edit), chef = permissionService.IsAllowed(perms, RecipeService.ScreenId, PermissionAction.Edit);
            // COO-E07-1 (UAT 13/12): người duyệt kế hoạch sản xuất (COO) thấy "Chưa có kế hoạch" của hôm nay / ngày mai – sau giờ chốt là việc dừng sản xuất.
            bool lead = permissionService.IsAllowed(perms, "prod-plan", PermissionAction.Approve);
            if (planner || chef || lead)
            {
                int before = board.ListTask.Count;
                await Timed("Production", () => ProductionAsync(board, planner, chef, lead));
                if (board.ListTask.Count > before) board.ListSource.Add(SourceProduction);
            }
            // MENU-SET-1 (D-207 b): menu vượt trần sau khi giá đổi – việc của người lập (người có quyền Sửa Menu món ăn).
            if (permissionService.IsAllowed(perms, MenuSetScreenId, PermissionAction.Edit))
            {
                int before = board.ListTask.Count;
                await Timed("MenuSetOverCap", () => MenuSetOverCapAsync(board, userId));
                if (board.ListTask.Count > before) board.ListSource.Add(SourceMenuSet);
            }
            // MENU-SET-2 (D-207 d): thực đơn tuần bị COO trả lại – việc của người lập (người có quyền Sửa Thực đơn tuần, không phải người duyệt).
            if (permissionService.IsAllowed(perms, MenuWeekScreenId, PermissionAction.Edit) && !permissionService.IsAllowed(perms, MenuWeekScreenId, PermissionAction.Approve))
            {
                int before = board.ListTask.Count;
                await Timed("MenuWeekReturned", () => MenuWeekReturnedAsync(board));
                if (board.ListTask.Count > before) board.ListSource.Add(SourceMenuSet);
            }
            // YCD-5 (D-230 n): yêu cầu đặc biệt của khách chờ Tổng giám đốc duyệt – việc của người có quyền duyệt Kế hoạch tuần cấp 2.
            if (permissionService.IsAllowed(perms, SpecialApproveScreenId, PermissionAction.Approve))
            {
                int before = board.ListTask.Count;
                await Timed("SpecialRequest", () => SpecialRequestAsync(board));
                if (board.ListTask.Count > before) board.ListSource.Add(SourceApproval);
            }
            // VCT-1 (D-194 gói 5): bàn giao cho mọi vai + Chờ người khác + Tin báo.
            await Timed("Handoff", () => HandoffAsync(board, userId, perms));
            await Timed("Wait", () => WaitAsync(board));
            await Timed("News", () => NewsAsync(board, userId));
            board.ListTask = [.. board.ListTask.OrderBy(t => MyTaskUrgency.Rank(t.Urgency)).ThenBy(t => t.DueAt ?? DateTime.MaxValue).ThenBy(t => t.CustomerName).ThenBy(t => t.Title)];
            if (board.ListSource.Count > 0 || board.ListWait.Count > 0 || board.ListNews.Count > 0)
            {
                await Timed("Done", async () => board.ListDone = await DoneAsync(userId));
            }
            return board;
        }

        public async Task<int> CountSalesAsync(Guid userId)
        {
            var perms = await permissionService.GetAsync(userId);
            if (!permissionService.IsAllowed(perms, "crm-order", PermissionAction.Edit))
            {
                return 0;
            }
            DateTime day = clock.Today.AddDays(1);
            var board = new MyTaskBoardModel { Now = clock.Now, MealDate = day, CutoffAt = orderService.CutoffOf(day) };
            await SalesAsync(board, userId, perms);
            return board.ListTask.Count;
        }

        /// <summary>
        /// KD-1.5 (D-165 c): "Đã xong" hôm nay của người đăng nhập – đọc nhật ký sẵn có, không thêm bảng: báo suất (IntegrationLog PORTION_NOTICE_SENT),
        /// quyết định duyệt (ApprovalDecision), xác nhận đơn (AuditChange: Status → Confirmed). Gộp báo suất cùng khách cùng phút; tối đa 20 dòng.
        /// </summary>
        private async Task<List<MyTaskDoneModel>> DoneAsync(Guid me)
        {
            var db = unitOfWork.DbContext;
            DateTime today = clock.Today;
            var done = new List<MyTaskDoneModel>();
            var notices = await db.IntegrationLog.AsNoTracking()
                .Where(l => l.OperationCode == OrderNoticeLog.Operation && l.CreatedBy == me && l.RequestAt >= today && !l.IsDeleted && l.IdempotencyKey != null)
                .Select(l => new { l.IdempotencyKey, l.RequestAt }).ToListAsync();
            var noticeOrders = notices.Select(n => (n.RequestAt, Order: OrderNoticeLog.OrderIdOf(n.IdempotencyKey))).Where(n => n.Order != null).ToList();
            var confirms = await db.AuditChange.AsNoTracking()
                .Where(a => a.EntityName == "Order" && a.CreatedBy == me && a.CreatedDate >= today && a.IdChange != null && a.Changes != null && a.Changes.Contains("to '" + OrderStatus.Confirmed + "'"))
                .Select(a => new { a.IdChange, a.CreatedDate, a.Changes }).ToListAsync();
            var confirmOrders = confirms.Where(a => a.Changes!.Contains("Status: From '")).Select(a => (At: a.CreatedDate, Order: a.IdChange!.Value)).ToList();
            var decisions = await (from d in db.ApprovalDecision.AsNoTracking()
                                   join r in db.ApprovalRequest.AsNoTracking() on d.ApprovalRequestId equals r.Id
                                   where d.DecidedBy == me && d.DecidedAt >= today && !d.IsDeleted && (d.DecisionCode == "APPROVE" || d.DecisionCode == "REJECT")
                                   select new { d.DecidedAt, d.DecisionCode, r.RequestNo, r.BusinessId }).ToListAsync();
            var orderIds = noticeOrders.Select(n => n.Order!.Value).Concat(confirmOrders.Select(c => c.Order)).Concat(decisions.Where(d => d.BusinessId != null).Select(d => d.BusinessId!.Value)).Distinct().ToList();
            var orders = orderIds.Count == 0 ? [] : await (from o in db.Order.AsNoTracking()
                                                         join c in db.Customer.AsNoTracking() on o.CustomerId equals c.Id
                                                         where orderIds.Contains(o.Id)
                                                         select new { o.Id, No = o.OrderNumber ?? o.OrderNo, CustomerId = c.Id, Name = c.DisplayName ?? c.Name }).ToDictionaryAsync(o => o.Id);
            foreach (var g in noticeOrders.Where(n => orders.ContainsKey(n.Order!.Value)).GroupBy(n => (orders[n.Order!.Value].CustomerId, Minute: n.RequestAt.ToString("yyyyMMddHHmm"))))
            {
                done.Add(new MyTaskDoneModel { At = g.Max(x => x.RequestAt), Title = $"Báo suất cho {orders[g.First().Order!.Value].Name}" });
            }
            foreach (var c in confirmOrders.Where(c => orders.ContainsKey(c.Order)))
            {
                done.Add(new MyTaskDoneModel { At = c.At, Title = $"Xác nhận đơn {orders[c.Order].No} – {orders[c.Order].Name}" });
            }
            foreach (var d in decisions)
            {
                var o = d.BusinessId is { } bid ? orders.GetValueOrDefault(bid) : null;
                done.Add(new MyTaskDoneModel { At = d.DecidedAt, Title = $"{(d.DecisionCode == "APPROVE" ? "Duyệt" : "Từ chối")} yêu cầu {d.RequestNo}{(o != null ? " – " + o.Name : string.Empty)}" });
            }
            return [.. done.OrderByDescending(d => d.At).Take(20)];
        }

        /// <summary>UF2-Y (SCM2-E08-1): số trong chữ thẻ việc viết kiểu Việt Nam (3.261,4) như màn Mua hàng – không theo văn hóa máy chủ.</summary>
        private static string Vn(decimal value, int decimals = 2) => ProductionRules.NumVi(Math.Round(value, decimals));

        private static MyTaskModel New(string source, string kind, string title, string urgency) => new()
        {
            Source = source, SourceName = SourceNames.GetValueOrDefault(source, source), Kind = kind, Title = title, Urgency = urgency,
        };

        // ------------------------------------------------------------------ NV kinh doanh (khách mình phụ trách)
        private async Task SalesAsync(MyTaskBoardModel board, Guid me, UserPermissions perms)
        {
            var db = unitOfWork.DbContext;
            var dayResult = await orderService.GetDay(new OrderDayRequest { MealDate = board.MealDate });
            var mine = (dayResult.Data?.ListCustomer ?? []).Where(c => c.UserAssignId == me).ToList();
            string dayLink = $"#/crm-order?date={board.MealDate:yyyy-MM-dd}&tab=need"; // DNG-2.1 (D-178 b): mở đúng ngày + tab Cần xử lý
            foreach (var c in mine)
            {
                foreach (var row in c.ListRow)
                {
                    foreach (var a in row.ListAttention.Where(a => a.Tone == "warn"))
                    {
                        var t = AttentionTask(a, row, board);
                        if (t == null)
                        {
                            continue;
                        }
                        t.CustomerId = c.CustomerId;
                        t.CustomerName = c.CustomerName;
                        t.Link ??= row.OrderId is { } oid ? "#/crm-order-detail?id=" + oid : dayLink;
                        board.ListTask.Add(t);
                    }
                }
            }
            // KD-1.5 (D-165 c): thanh tiến độ – điểm giao có số · đã báo khách · đã xác nhận (khách mình, ngày mai).
            var noticeMine = mine.Count == 0 ? [] : ((await orderService.GetNotice(new OrderNoticeRequest { MealDate = board.MealDate })).Data?.ListCustomer ?? [])
                .Where(c => c.UserAssignId == me).ToList();
            board.Sales = new MyTaskSalesSummaryModel
            {
                CustomerCount = mine.Count, PointCount = mine.Sum(c => c.PointCount),
                PointsWithNumber = mine.Sum(c => c.ListRow.Where(r => r.OrderId != null && r.Status != OrderStatus.Cancelled && r.Total > 0).Select(r => r.DeliveryLocationId).Distinct().Count()),
                NoticedCount = noticeMine.Count(c => c.NoticeAt != null), ConfirmedCount = noticeMine.Count(c => c.Confirmed), Total = noticeMine.Sum(c => c.Total),
            };
            // KD-1.3 (D-165 d): báo suất ngày mai – khách mình có số mà chưa báo, trước giờ chốt; sao chép cả loạt / từng khách rồi ghi đã báo.
            if (board.Now < board.CutoffAt && mine.Count > 0)
            {
                var todo = noticeMine.Where(c => c.HasNumber && c.NoticeAt == null).ToList();
                if (todo.Count > 0)
                {
                    var t = New(SourceSales, "PORTION_NOTICE", $"Báo suất ngày mai cho {todo.Count} khách", MyTaskUrgency.Normal);
                    t.Description = "Sao chép tin rồi dán vào Zalo nhóm của từng khách: " + string.Join(", ", todo.Select(c => c.CustomerName).Take(5)) + (todo.Count > 5 ? "…" : string.Empty);
                    t.DueAt = board.CutoffAt; t.ObjectType = "CUSTOMER";
                    t.ActionCode = "NOTICE"; t.ActionLabel = $"Sao chép cả {todo.Count}"; t.ActionApi = "Order/MarkNoticeSent"; t.ActionParams["MealDate"] = board.MealDate.ToString("yyyy-MM-dd");
                    t.ActionParams["ListCustomerId"] = string.Join(",", todo.Select(c => c.CustomerId));
                    t.Link = $"#/crm-order?date={board.MealDate:yyyy-MM-dd}";
                    t.CanAct = true;
                    if (todo.Count == 1)
                    {
                        t.CustomerId = todo[0].CustomerId; t.CustomerName = todo[0].CustomerName;
                    }
                    board.ListTask.Add(t);
                }
            }
            // Đề xuất khách gửi qua bot (xác nhận / đổi số) chờ KD duyệt – chỉ khách mình phụ trách.
            var open = await db.ApprovalRequest.AsNoTracking()
                .Where(a => !a.IsDeleted && a.BusinessType == AgentCommandService.BusinessType && (a.RequestStatus == "Pending" || a.RequestStatus == "InProgress") && a.PayloadJson != null && (a.PayloadJson.Contains("propose_portion_confirm") || a.PayloadJson.Contains("propose_order_change")))
                .Select(a => new { a.Id, a.RequestNo, a.PayloadJson, a.DueAt, a.RequestedAt }).ToListAsync();
            var proposals = open.Select(a => (a.Id, a.RequestNo, a.DueAt, a.RequestedAt, Order: OrderIdOf(a.PayloadJson), Summary: SummaryOf(a.PayloadJson), Agent: a.PayloadJson!.Contains("propose_order_change"))).Where(x => x.Order != null).ToList();
            if (proposals.Count > 0)
            {
                var ids = proposals.Select(p => p.Order!.Value).ToList();
                var orders = await (from o in db.Order.AsNoTracking()
                                    join c in db.Customer.AsNoTracking() on o.CustomerId equals c.Id
                                    where ids.Contains(o.Id) && c.UserAssignId == me
                                    select new { o.Id, No = o.OrderNumber ?? o.OrderNo, CustomerId = c.Id, Name = c.DisplayName ?? c.Name }).ToListAsync();
                bool canEdit = permissionService.IsAllowed(perms, "crm-order", PermissionAction.Edit);
                foreach (var p in proposals)
                {
                    var o = orders.FirstOrDefault(x => x.Id == p.Order);
                    if (o == null)
                    {
                        continue;
                    }
                    // KD-1.8 (D-165 n): đề xuất đổi số của agent KD cũng thành thẻ việc (KD không cần mở Phê duyệt › Lệnh của agent).
                    var t = New(SourceSales, "BOT_PROPOSAL", p.Agent ? $"Agent KD đề xuất: {p.Summary ?? "đổi số đơn " + o.No}" : $"Khách gửi qua bot: {p.Summary ?? "xác nhận / đổi số đơn " + o.No}", MyTaskUrgency.High);
                    // KD-1.2 (D-167 b): duyệt trước giờ chốt thì ghi thẳng; sau giờ chốt thành yêu cầu sửa sau chốt phải xin lãnh đạo duyệt.
                    t.Description = p.Agent ? $"Trợ lý AI đề xuất – duyệt trước {board.CutoffAt:HH:mm} để không phải xin lãnh đạo duyệt" : $"Khách nhắn bot Zalo – duyệt trước {board.CutoffAt:HH:mm} để không phải xin lãnh đạo duyệt";
                    t.DueAt = p.DueAt;
                    t.ObjectType = "APPROVAL"; t.ObjectId = p.Id; t.ObjectNo = p.RequestNo;
                    t.CustomerId = o.CustomerId; t.CustomerName = o.Name;
                    t.ActionCode = "APPROVE"; t.ActionLabel = "Duyệt"; t.ActionApi = "ApprovalRequest/Decide"; t.ActionParams["Id"] = p.Id.ToString();
                    t.Link = "#/crm-order-detail?id=" + o.Id;
                    t.CanAct = canEdit;
                    board.ListTask.Add(t);
                }
            }
            // Kết quả yêu cầu sửa sau chốt mình gửi (hôm nay) – KD thấy kết quả ngay trên thẻ (D-165 b).
            DateTime since = clock.Today;
            var decided = await (from a in db.ApprovalRequest.AsNoTracking()
                                 join o in db.Order.AsNoTracking() on a.BusinessId equals o.Id
                                 join c in db.Customer.AsNoTracking() on o.CustomerId equals c.Id
                                 where !a.IsDeleted && a.BusinessType == OrderStatus.ChangeAfterCutoffBusinessType && a.RequestedBy == me
                                     && (a.RequestStatus == "Approved" || a.RequestStatus == "Rejected") && a.CompletedAt >= since
                                 select new { a.Id, a.RequestStatus, OrderId = o.Id, No = o.OrderNumber ?? o.OrderNo, CustomerId = c.Id, Name = c.DisplayName ?? c.Name, a.CompletedAt }).ToListAsync();
            foreach (var d in decided)
            {
                bool ok = d.RequestStatus == "Approved";
                var t = New(SourceSales, "CHANGE_RESULT", $"Sửa sau chốt đơn {d.No}: {(ok ? "đã được duyệt" : "bị từ chối – giao theo số đã chốt")}", MyTaskUrgency.Low);
                t.ObjectType = "ORDER"; t.ObjectId = d.OrderId; t.ObjectNo = d.No; t.CustomerId = d.CustomerId; t.CustomerName = d.Name;
                t.DueAt = d.CompletedAt; t.ActionCode = "OPEN"; t.ActionLabel = "Xem đơn"; t.Link = "#/crm-order-detail?id=" + d.OrderId; t.CanAct = true;
                board.ListTask.Add(t);
            }
            // DKT-1.4 (D-169 i): việc tuần sau theo trạng thái xác nhận các điểm giao của khách mình – từ đầu tuần tới mốc chốt tuần (thay thẻ "Chốt lịch tuần sau" Thứ 6).
            DateTime monday = OrderService.MondayOf(clock.Today).AddDays(7);
            DateTime? weekLock = orderService.WeekLockOf(monday);
            if (weekLock == null || clock.Now < weekLock)
            {
                var myCustomers = (await db.Customer.AsNoTracking().Where(c => !c.IsDeleted && c.UserAssignId == me).Select(c => c.Id).ToListAsync()).ToHashSet();
                var ov = myCustomers.Count == 0 ? null : (await orderService.GetWeekOverview(new OrderWeekOverviewRequest { WeekStart = monday })).Data;
                var pts = ov == null ? [] : ov.ListCustomer.Where(c => myCustomers.Contains(c.CustomerId)).SelectMany(c => c.ListPoint.Select(p => (c.CustomerId, Customer: c.CustomerName ?? c.CustomerCode ?? string.Empty, p.ConfirmState))).ToList();
                bool lockDay = weekLock?.Date == clock.Today, canEditWeek = permissionService.IsAllowed(perms, "crm-order-week", PermissionAction.Edit);
                string lockText = weekLock is { } wl ? $"{wl:HH:mm} {wl:dd/MM}" : string.Empty;
                foreach (var (state, code, title, action, urgency, desc) in new[]
                {
                    ("NEW", "WEEK_NEW", "Nhập số dự kiến cho {0} điểm khách mới", "Nhập số", lockDay ? MyTaskUrgency.High : MyTaskUrgency.Normal, "Khách mới chưa có số tuần trước – hệ thống không tự tạo đơn"),
                    ("EDIT", "WEEK_EDIT", "{0} điểm khách sửa số tuần sau – xem & xác nhận", "Xem & xác nhận", MyTaskUrgency.High, "Khách nhắn sửa số qua bot / phiếu"),
                    ("UNSENT", "WEEK_UNSENT", "{0} điểm chưa gửi khách số tuần sau", "Gửi khách", lockDay ? MyTaskUrgency.High : MyTaskUrgency.Normal, "Gửi số gợi ý cho khách xác nhận (Zalo / phiếu Excel)"),
                    ("WAIT", "WEEK_WAIT", "{0} điểm chờ khách xác nhận số tuần sau", "Xem", MyTaskUrgency.Low, lockText.Length > 0 ? $"Khách im lặng → {lockText} hệ thống tự xác nhận số gợi ý" : "Khách im lặng → hệ thống tự xác nhận lúc chốt tuần"),
                })
                {
                    var hit = pts.Where(p => p.ConfirmState == state).ToList();
                    if (hit.Count == 0)
                    {
                        continue;
                    }
                    var customers = hit.Select(p => p.Customer).Distinct().ToList();
                    var t = New(SourceSales, code, string.Format(title, hit.Count), urgency);
                    if (hit.Select(p => p.CustomerId).Distinct().Count() == 1)
                    {
                        t.CustomerId = hit[0].CustomerId; t.CustomerName = hit[0].Customer;
                    }
                    t.Description = desc + " · " + string.Join(", ", customers.Take(5)) + (customers.Count > 5 ? "…" : string.Empty);
                    t.DueAt = weekLock;
                    t.ObjectType = "CUSTOMER"; t.ActionCode = "OPEN"; t.ActionLabel = action; t.Link = $"#/crm-order-week?week={monday:yyyy-MM-dd}&tab={(state == "NEW" ? "NEED" : state)}"; t.CanAct = canEditWeek; // DKT-2.1 (D-177 b): mở đúng tab việc
                    board.ListTask.Add(t);
                }
            }
        }

        /// <summary>Cột Cần chú ý (Order/GetDay) → thẻ việc: cùng nhãn, cùng điều kiện.</summary>
        private static MyTaskModel? AttentionTask(OrderDayAttentionModel a, OrderDayRowModel row, MyTaskBoardModel board)
        {
            string where = row.LocationName ?? row.LocationCode ?? string.Empty;
            MyTaskModel t;
            switch (a.Code)
            {
                case "NO_NUMBER":
                    t = New(SourceSales, "ORDER_NO_NUMBER", $"{where}: chưa có số ngày {board.MealDate:dd/MM}", MyTaskUrgency.High);
                    t.DueAt = board.CutoffAt; t.ObjectType = "CUSTOMER"; t.ActionCode = "INPUT"; t.ActionLabel = "Nhập số"; t.CanAct = a.Action != null;
                    t.Link = $"#/crm-order?date={board.MealDate:yyyy-MM-dd}&tab=need";
                    break;
                case "UNCONFIRMED":
                    t = New(SourceSales, "ORDER_UNCONFIRMED", $"{where}: đơn {row.OrderNumber} chưa xác nhận ({Vn(row.Total)} suất)", MyTaskUrgency.High);
                    t.DueAt = board.CutoffAt; t.ActionCode = "CONFIRM"; t.ActionLabel = "Khách xác nhận"; t.ActionApi = "Order/Confirm"; t.CanAct = a.Action != null;
                    t.Description = t.CanAct ? "Khách đồng ý số suất thì bấm xác nhận" : "Đã qua giờ chốt – đơn chốt theo số hiện có; cần đổi số thì gửi duyệt sửa sau chốt";
                    if (row.OrderId is { } id)
                    {
                        t.ActionParams["Id"] = id.ToString();
                    }
                    break;
                case "PENDING_APPROVAL":
                    t = New(SourceSales, "CHANGE_PENDING", $"{where}: {a.Label} (đơn {row.OrderNumber})", MyTaskUrgency.Low);
                    t.Description = "Đang chờ Trưởng phòng KD / COO duyệt";
                    t.ActionCode = "OPEN"; t.ActionLabel = "Xem"; t.CanAct = false;
                    break;
                case OrderService.AttentionExpired:
                    t = New(SourceSales, "CHANGE_EXPIRED", $"{where}: yêu cầu sửa đơn {row.OrderNumber} hết hạn duyệt – giao theo số đã chốt", MyTaskUrgency.Normal);
                    t.Description = "Báo khách số sẽ giao";
                    t.ActionCode = "OPEN"; t.ActionLabel = "Xem đơn"; t.CanAct = true;
                    break;
                case OrderService.AttentionBotRefused:
                    t = New(SourceSales, "BOT_REFUSED", $"{where}: khách nhắn bot sau giờ chốt – bot đã từ chối (đơn {row.OrderNumber})", MyTaskUrgency.High);
                    t.Description = "Gọi khách; cần đổi số thì gửi duyệt sửa sau chốt (có lý do)";
                    t.ActionCode = "OPEN"; t.ActionLabel = "Xem đơn"; t.CanAct = true;
                    break;
                case "DEVIATION":
                    t = New(SourceSales, "ORDER_DEVIATION", $"{where}: {a.Label} (đơn {row.OrderNumber})", MyTaskUrgency.Normal);
                    t.Description = "Hỏi lại khách trước giờ chốt";
                    t.DueAt = board.CutoffAt; t.ActionCode = "OPEN"; t.ActionLabel = "Xem đơn"; t.CanAct = true;
                    break;
                default:
                    return null;
            }
            if (row.OrderId is { } oid)
            {
                t.ObjectType ??= "ORDER";
                t.ObjectId = oid;
                t.ObjectNo = row.OrderNumber;
            }
            return t;
        }

        private static Guid? OrderIdOf(string? json)
        {
            try
            {
                // KD-1.8: PayloadJson của yêu cầu = {payload, proposal} (WrapPayload) – đề xuất nằm trong phần proposal (trước đây đọc tầng ngoài → không ra thẻ).
                var node = AgentWriteApprovalHandler.ProposalOf(json);
                return node?["command"]?.GetValue<string>() is "propose_portion_confirm" or "propose_order_change" && Guid.TryParse(node["payload"]?["orderId"]?.GetValue<string>(), out Guid id) ? id : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string? SummaryOf(string? json)
        {
            try
            {
                return AgentWriteApprovalHandler.ProposalOf(json)?["preview"]?["Summary"]?.GetValue<string>();
            }
            catch (Exception)
            {
                return null;
            }
        }

        // ------------------------------------------------------------------ Trưởng KD / COO – duyệt sửa sau chốt
        private async Task SalesHeadAsync(MyTaskBoardModel board)
        {
            var pending = (await approvals.GetMyPending("crm-order", explicitOnly: true)).ListData ?? [];
            foreach (var p in pending.Where(p => p.BusinessType is OrderStatus.ChangeAfterCutoffBusinessType or OrderStatus.DeviationBusinessType))
            {
                var t = New(SourceSalesHead, "APPROVE_ORDER_CHANGE", p.Summary?.Title ?? p.Title ?? "Duyệt đơn", MyTaskUrgency.High);
                t.Description = string.Join(" · ", new[] { p.RequestedByName, p.Summary?.Reason, p.Summary?.Info.FirstOrDefault(i => i.Label == "Nguyên liệu")?.Value }.Where(s => !string.IsNullOrWhiteSpace(s))); // KD-1.7 s6: đủ từ tồn / thiếu
                t.DueAt = p.DueAt; t.ObjectType = "APPROVAL"; t.ObjectId = p.Id; t.ObjectNo = p.RequestNo;
                t.ActionCode = "APPROVE"; t.ActionLabel = "Duyệt"; t.ActionApi = "ApprovalRequest/Decide"; t.ActionParams["Id"] = p.Id.ToString();
                t.Link = "#/wf-inbox?type=crm-order"; t.CanAct = true;
                board.ListTask.Add(t);
            }
        }

        // ------------------------------------------------------------------ Sản xuất (SX-1)
        private async Task ProductionAsync(MyTaskBoardModel board, bool planner, bool chef, bool lead = false)
        {
            var days = await productionPlans.Value.GetDays(new ProductionPlanDaysRequest { From = clock.Today, To = clock.Today.AddDays(6) });
            foreach (var x in days.Data?.ListTodo ?? [])
            {
                // SX-1.1b (PLAN-E07-2): đơn đã chốt mà ngày chưa có kế hoạch (thường do chưa có thực đơn) – thẻ cho cả Kế hoạch và Bếp trưởng.
                bool mine = x.Kind switch { "RECIPE_WAIT" => chef, "NO_PLAN" => planner || chef || (lead && x.Date <= clock.Today.AddDays(1)), "DRAFT" or "DRAFT_EDITED" or "NOT_RELEASED" => planner, _ => false };
                if (!mine)
                {
                    continue;
                }
                var t = New(SourceProduction, "PLAN_" + x.Kind, $"{x.KindName} – ngày {x.Date:dd/MM}", x.Urgent ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                t.Description = x.Text + " · " + x.SystemNote;
                t.DueAt = x.Date; t.ObjectType = "PRODUCTION_PLAN"; t.ObjectId = x.PlanId; t.ObjectNo = x.PlanNumber;
                t.ActionCode = "OPEN";
                (t.ActionLabel, t.Link) = x.Kind == "RECIPE_WAIT"
                    ? ("Mở công thức", $"#/{RecipeService.ScreenId}?dishId={x.DishId}")
                    : ("Mở Cần xử lý", $"#/prod-plan?tab=todo&date={x.Date:yyyy-MM-dd}");
                t.CanAct = true;
                board.ListTask.Add(t);
            }
        }

        // ------------------------------------------------------------------ Hậu kiểm công thức (CT-1)
        private async Task RecipeReviewAsync(MyTaskBoardModel board, Guid me)
        {
            var db = unitOfWork.DbContext;
            var rows = await (from a in db.ApprovalRequest.AsNoTracking()
                              join r in db.Recipe.AsNoTracking() on a.BusinessId equals r.Id
                              join d in db.Dish.AsNoTracking() on r.DishId equals d.Id
                              where !a.IsDeleted && a.BusinessType == RecipeService.ReviewBusinessType && ApprovalRequestService.OpenStatuses.Contains(a.RequestStatus) && a.RequestedBy != me
                              select new { a.Id, a.RequestNo, a.DueAt, r.DishId, r.VersionCode, r.EffectiveFrom, Dish = d.Name }).ToListAsync();
            foreach (var x in rows)
            {
                var t = New(SourceRecipe, "RECIPE_REVIEW", $"Hậu kiểm công thức {x.Dish} {x.VersionCode} – Bếp trưởng áp dụng ngay từ {x.EffectiveFrom:dd/MM}", MyTaskUrgency.High);
                t.Description = "Đồng ý giữ bản mới hoặc Hoàn tác về bản trước (ở Phê duyệt › Công thức chế biến)";
                t.DueAt = x.DueAt ?? x.EffectiveFrom; t.ObjectType = "APPROVAL_REQUEST"; t.ObjectId = x.Id; t.ObjectNo = x.RequestNo;
                t.ActionCode = "OPEN"; t.ActionLabel = "Hậu kiểm"; t.Link = "#/wf-inbox?type=" + RecipeService.ScreenId; t.CanAct = true;
                board.ListTask.Add(t);
            }
        }

        // ------------------------------------------------------------------ Mua hàng
        private async Task PurchaseAsync(MyTaskBoardModel board)
        {
            var db = unitOfWork.DbContext;
            DateTime today = clock.Today, horizon = today.AddDays(2);
            var pos = await (from o in db.PurchaseOrder.AsNoTracking()
                             join s in db.Supplier.AsNoTracking() on o.SupplierId equals s.Id into sj
                             from s in sj.DefaultIfEmpty()
                             where !o.IsDeleted && (o.Status == PurchaseOrderStatus.Approved
                                 || (o.Status == PurchaseOrderStatus.Sent && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= today && (o.ExpectedDeliveryDate ?? o.ExpectedDate) < horizon))
                             select new { o.Id, No = o.PurchaseOrderNumber ?? o.PONo, o.Status, Due = o.ExpectedDeliveryDate ?? o.ExpectedDate, o.SupplierId, Supplier = s != null ? s.Name : null }).ToListAsync();
            var sendState = await PurchaseOrderSendLog.StateAsync(db, pos.Where(o => o.Status == PurchaseOrderStatus.Sent).Select(o => o.Id).ToList());
            // KD-1.7: đơn giao ngày mai phải gửi trước giờ chốt đặt NCC (20:00 hôm nay).
            string cutText = purchasePlan.Value.SupplierCutoffTime;
            DateTime cutoff = today + AppDelicare.Services.Implement.PurchasePlan.PurchasePlanRules.ParseTime(cutText, new TimeSpan(20, 0, 0));
            // PM-1.6 (D-180 e): một thẻ / NCC × ngày giao (gộp mọi đơn đã duyệt chưa gửi) – mở tab Gửi NCC.
            foreach (var g in pos.Where(o => !(sendState.TryGetValue(o.Id, out var st) && st.ConfirmedAt != null))
                .GroupBy(o => (o.SupplierId, Day: (o.Due ?? today).Date, Send: o.Status == PurchaseOrderStatus.Approved)).OrderBy(g => g.Key.Day))
            {
                bool toSend = g.Key.Send, beforeCut = toSend && g.Key.Day == today.AddDays(1);
                string sup = g.First().Supplier ?? string.Empty, nos = string.Join(", ", g.Select(o => o.No));
                var t = New(SourcePurchase, toSend ? "PO_TO_SEND" : "PO_SUPPLIER_CONFIRM",
                    toSend ? $"Gửi NCC {sup} – giao {g.Key.Day:dd/MM}" + (beforeCut ? $" trước {cutText}" : string.Empty) : $"Gọi {sup} xác nhận đơn giao {g.Key.Day:dd/MM}", toSend ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                t.Description = (g.Count() > 1 ? "Gộp " : "Đơn ") + nos;
                t.DueAt = beforeCut ? cutoff : g.Key.Day; t.ObjectType = "PURCHASE_ORDER"; t.ObjectId = g.First().Id; t.ObjectNo = nos;
                t.ActionCode = "OPEN"; t.ActionLabel = toSend ? "Mở Gửi NCC" : "NCC xác nhận"; t.Link = AppDelicare.Services.Implement.PurchasePlan.PurchasePlanService.BlockLink(g.Key.SupplierId, g.Key.Day); t.CanAct = true;
                board.ListTask.Add(t);
            }
            // PM-1.6 (D-180 b): ngày mai còn thiếu chưa lên phiếu (trước giờ chốt) – cùng số tab Kế hoạch mua.
            var gap = await purchasePlanService.Value.TomorrowGapAsync();
            if (gap.Count > 0)
            {
                var t = New(SourcePurchase, "PURCHASE_TOMORROW_GAP", $"Ngày mai còn thiếu {gap.Count} nguyên liệu chưa lên phiếu mua – lập trước {cutText}", MyTaskUrgency.High);
                t.Description = string.Join(", ", gap.Take(4).Select(x => $"{x.Ingredient} {Vn(x.Short)} {x.Unit}"));
                t.DueAt = cutoff; t.ActionCode = "OPEN"; t.ActionLabel = "Lập phiếu mua"; t.Link = "#/" + PurchaseSlipRules.ScreenId + "?view=new&scope=TOMORROW"; t.CanAct = true;
                board.ListTask.Add(t);
            }
            // CT-1 (D-181 f): công thức món vừa áp dụng (khóa trong 3 ngày, hiệu lực từ hôm nay) thay bản trước – kế hoạch mua tự tính lại theo bản mới;
            // Mua hàng xem tab Kế hoạch mua để lập phiếu bổ sung / báo NCC giảm. Tính từ Recipe (không lưu thẻ).
            DateTime since = today.AddDays(-2);
            var changed = await (from r in db.Recipe.AsNoTracking()
                                 join d in db.Dish.AsNoTracking() on r.DishId equals d.Id
                                 where !r.IsDeleted && r.IsActive && r.Status == RecipeStatus.Locked && r.LockedAt >= since && r.EffectiveFrom >= today
                                 select new { r.Id, r.DishId, r.VersionCode, r.VersionNo, r.EffectiveFrom, r.SnapshotJson, Dish = d.Name }).ToListAsync();
            foreach (var c in changed)
            {
                DateTime from = c.EffectiveFrom!.Value.Date, prevTo = from.AddDays(-1);
                var prev = await db.Recipe.AsNoTracking().Where(r => r.DishId == c.DishId && r.Id != c.Id && !r.IsDeleted && r.Status == RecipeStatus.Obsolete && r.EffectiveTo == prevTo)
                    .OrderByDescending(r => r.VersionNo).Select(r => new { r.VersionCode, r.SnapshotJson }).FirstOrDefaultAsync();
                if (prev == null)
                {
                    continue;
                }
                var a = ProductionRules.ParseSnapshot(c.SnapshotJson).GroupBy(l => l.IngredientId).ToDictionary(g => g.Key, g => (Q: g.Sum(l => l.Quantity), W: g.Max(l => l.WastePercent), E: g.Max(l => l.ExpectedWasteRate)));
                var b = ProductionRules.ParseSnapshot(prev.SnapshotJson).GroupBy(l => l.IngredientId).ToDictionary(g => g.Key, g => (Q: g.Sum(l => l.Quantity), W: g.Max(l => l.WastePercent), E: g.Max(l => l.ExpectedWasteRate)));
                int n = a.Keys.Union(b.Keys).Count(k => !a.TryGetValue(k, out var x) || !b.TryGetValue(k, out var y) || x != y);
                if (n == 0)
                {
                    continue;
                }
                var t = New(SourcePurchase, "RECIPE_CHANGED", $"Công thức món {c.Dish} đổi từ {from:dd/MM} – {n} nguyên liệu", MyTaskUrgency.Normal);
                t.Description = $"{c.VersionCode ?? "V" + c.VersionNo} thay {prev.VersionCode} – kế hoạch mua đã tính theo bản mới; lập phiếu mua bổ sung / báo NCC giảm nếu cần";
                t.DueAt = from; t.ObjectType = "RECIPE"; t.ObjectId = c.Id; t.ObjectNo = c.VersionCode;
                t.ActionCode = "OPEN"; t.ActionLabel = "Xem nguyên liệu cần mua"; t.Link = PurchaseSlipRules.NeedDayLink(from); t.CanAct = true; // MH-1.6: tab Kế hoạch mua bỏ
                board.ListTask.Add(t);
            }
            // KD-1.7 s4 / s5: kết quả lần chạy kế hoạch mua hôm nay – thiếu sau giờ chốt NCC, dòng đơn đã gửi đang dư (báo NCC giảm).
            var (late, decrease) = await AppDelicare.Services.Implement.PurchasePlan.PurchasePlanRunLog.TodayAsync(db, today);
            foreach (var g in late.Where(x => x.Date >= today).GroupBy(x => x.Date))
            {
                var t = New(SourcePurchase, "PURCHASE_LATE_SHORTAGE", $"Ngày {g.Key:dd/MM} thiếu {g.Count()} nguyên liệu sau giờ chốt NCC", MyTaskUrgency.High);
                t.Description = string.Join(", ", g.OrderByDescending(x => x.Quantity).Take(4).Select(x => $"{x.IngredientName} {Vn(x.Quantity)} {x.UnitName}")) + " – dùng tồn / thay thế hoặc mua ngoài";
                t.DueAt = g.Key; t.ActionCode = "OPEN"; t.ActionLabel = "Xem nguyên liệu cần mua"; t.Link = PurchaseSlipRules.NeedDayLink(g.Key); t.CanAct = true;
                board.ListTask.Add(t);
            }
            if (decrease.Count > 0)
            {
                var lineIds = decrease.Select(x => x.PurchaseOrderLineId).ToList();
                var live = await (from l in db.PurchaseOrderLine.AsNoTracking()
                                  join o in db.PurchaseOrder.AsNoTracking() on l.PurchaseOrderId equals o.Id
                                  where lineIds.Contains(l.Id) && !l.IsDeleted && o.Status == PurchaseOrderStatus.Sent
                                  select new { l.Id, l.Quantity, o.SupplierId }).ToDictionaryAsync(x => x.Id);
                foreach (var x in decrease.Where(x => live.TryGetValue(x.PurchaseOrderLineId, out var q) && q.Quantity > x.NewQuantity))
                {
                    var t = New(SourcePurchase, "PO_DECREASE", $"Báo {x.SupplierName} giảm {x.IngredientName} {Vn(x.DecreaseQuantity)} {x.UnitName} trước {cutText}", MyTaskUrgency.High);
                    t.Description = $"Đơn {x.PurchaseOrderNumber} giao {x.DeliveryDate:dd/MM}: {Vn(x.OrderedQuantity)} → {Vn(x.NewQuantity)} {x.UnitName} (dư {Vn(x.Pct, 1)} % sau khi khách giảm)";
                    t.DueAt = x.DeliveryDate.Date == today.AddDays(1) ? cutoff : x.DeliveryDate.Date.AddDays(-1) + (cutoff - today);
                    t.ObjectType = "PURCHASE_ORDER_LINE"; t.ObjectId = x.PurchaseOrderLineId; t.ObjectNo = x.PurchaseOrderNumber;
                    t.ActionCode = "DECREASE"; t.ActionLabel = "Giảm & báo NCC"; t.ActionApi = "PurchaseOrder/DecreaseLine";
                    t.ActionParams["Id"] = x.PurchaseOrderLineId.ToString(); t.ActionParams["Quantity"] = x.NewQuantity.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    t.Link = AppDelicare.Services.Implement.PurchasePlan.PurchasePlanService.BlockLink(live[x.PurchaseOrderLineId].SupplierId, x.DeliveryDate.Date); t.CanAct = true;
                    board.ListTask.Add(t);
                }
            }
        }

        // ------------------------------------------------------------------ Kho – chỉ xem cảnh báo dưới ngưỡng an toàn (D-164 i)
        private async Task WarehouseAsync(MyTaskBoardModel board, Guid userId, UserPermissions perms)
        {
            var alerts = (await common.GetAlerts(null)).ListData ?? [];
            var low = alerts.FirstOrDefault(a => a.Code == CommonService.AlertCode.StockBelowMin && a.Count > 0);
            // D-200 i: cảnh báo đã thành việc Agent (WorkTask) đang mở hôm nay → không lặp thành dòng ở khối ②.
            if (low != null && !(await workTasks.Value.OpenAlertCodesAsync()).Contains(low.Code))
            {
                var t = New(SourceWarehouse, "STOCK_BELOW_MIN", $"{low.Count} nguyên liệu dưới ngưỡng an toàn", MyTaskUrgency.Low);
                t.Description = low.Detail; t.ObjectType = "STOCK"; t.ActionCode = "OPEN"; t.ActionLabel = "Xem tồn"; t.Link = string.IsNullOrEmpty(low.Route) ? "#/scm-inv-balance" : low.Route; t.CanAct = false;
                board.ListTask.Add(t);
            }
            // KHO-2.2 (D-165 b): việc Kho hôm nay – cùng hàm với màn Kho hôm nay (mỗi việc chỉ khi có quyền làm trên màn tương ứng).
            board.ListTask.AddRange(await warehouseToday.GetTasksAsync(userId, perms));
        }

        // ------------------------------------------------------------------ Tiến độ đội (D-165 k)
        public async Task<IResult<MyTaskTeamModel>> GetTeamProgress(DateTime? mealDate)
        {
            try
            {
                var perms = await permissionService.GetAsync(currentActor.RequireActor().UserId);
                if (!permissionService.IsAllowed(perms, "crm-order", PermissionAction.Approve))
                {
                    return Result<MyTaskTeamModel>.Fail(string.Format(ConstantHelper.Message.CommonNoRight, "duyệt", "Đơn hàng theo ngày"));
                }
                DateTime day = (mealDate ?? clock.Today.AddDays(1)).Date;
                var data = (await orderService.GetDay(new OrderDayRequest { MealDate = day })).Data ?? new OrderDayModel();
                var model = new MyTaskTeamModel { MealDate = day, CutoffAt = orderService.CutoffOf(day) };
                // KD-1.5 (D-165 k): cột "Đã báo khách" – cùng nguồn Order/GetNotice (KD-1.3).
                var noticed = ((await orderService.GetNotice(new OrderNoticeRequest { MealDate = day })).Data?.ListCustomer ?? [])
                    .Where(c => c.NoticeAt != null).GroupBy(c => c.UserAssignId).ToDictionary(g => g.Key ?? Guid.Empty, g => g.Count());
                var ids = data.ListCustomer.Select(c => c.UserAssignId).Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
                var db = unitOfWork.DbContext;
                var users = await (from u in db.User.AsNoTracking()
                                   join p in db.Person.AsNoTracking() on u.PersonId equals p.Id into pj
                                   from p in pj.DefaultIfEmpty()
                                   where ids.Contains(u.Id)
                                   select new { u.Id, u.UserName, FullName = p != null ? p.FullName : null }).ToDictionaryAsync(u => u.Id);
                foreach (var g in data.ListCustomer.GroupBy(c => c.UserAssignId))
                {
                    var rows = g.SelectMany(c => c.ListRow).ToList();
                    var live = rows.Where(r => r.OrderId != null && r.Status != OrderStatus.Cancelled).ToList();
                    var u = g.Key is { } k ? users.GetValueOrDefault(k) : null;
                    model.ListMember.Add(new MyTaskTeamMemberModel
                    {
                        UserId = g.Key, UserName = u?.UserName, FullName = u?.FullName ?? (g.Key == null ? "Chưa phân công" : null),
                        CustomerCount = g.Count(), PointCount = g.Sum(c => c.PointCount),
                        PointsWithOrder = rows.Where(r => r.OrderId != null && r.Status != OrderStatus.Cancelled).Select(r => r.DeliveryLocationId).Distinct().Count(),
                        OrderCount = live.Count, ConfirmedCount = live.Count(r => ConfirmedStatuses.Contains(r.Status)),
                        AttentionCount = g.Sum(c => c.AttentionCount), NoticedCount = noticed.GetValueOrDefault(g.Key ?? Guid.Empty),
                    });
                }
                model.ListMember = [.. model.ListMember.OrderBy(m => m.UserId == null ? 1 : 0).ThenBy(m => m.FullName ?? m.UserName)];
                return Result<MyTaskTeamModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetTeamProgress: ", ex.ToString()));
                throw;
            }
        }
    }
}
