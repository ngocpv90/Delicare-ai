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
    /// <item>PURCHASE – có Sửa "Đơn mua": đơn đã duyệt chờ gửi NCC, đơn đã gửi sắp tới giờ giao (gọi NCC xác nhận – chưa có cột xác nhận, GAP-PUR-13).</item>
    /// <item>WAREHOUSE – có Xem "Tồn kho": cảnh báo dưới tồn tối thiểu (chỉ xem – D-164 i) + việc Kho hôm nay theo quyền từng màn (KHO-2.2 – <see cref="IWarehouseTodayService.GetTasksAsync"/>).</item>
    /// </list>
    /// </summary>
    public class MyTaskService(IUnitOfWork unitOfWork, ICurrentActor currentActor, IPermissionService permissionService, IOrderService orderService,
        IApprovalRequestService approvals, ICommonService common, IClock clock, IWarehouseTodayService warehouseToday) : IMyTaskService
    {
        public const string SourceSales = "SALES", SourceSalesHead = "SALES_HEAD", SourcePurchase = "PURCHASE", SourceWarehouse = "WAREHOUSE";
        private static readonly Dictionary<string, string> SourceNames = new()
        {
            [SourceSales] = "Kinh doanh", [SourceSalesHead] = "Duyệt đơn hàng", [SourcePurchase] = "Mua hàng", [SourceWarehouse] = "Kho",
        };
        private static readonly string[] ConfirmedStatuses = [OrderStatus.Confirmed, OrderStatus.Locked, OrderStatus.InProduction, OrderStatus.Delivered, OrderStatus.Reconciled];

        public async Task<IResult<MyTaskBoardModel>> GetMine()
        {
            try
            {
                return Result<MyTaskBoardModel>.Success(await BuildFor(currentActor.RequireActor().UserId), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetMine: ", ex.ToString()));
                throw;
            }
        }

        public async Task<MyTaskBoardModel> BuildFor(Guid userId)
        {
            var perms = await permissionService.GetAsync(userId);
            DateTime day = clock.Today.AddDays(1);
            var board = new MyTaskBoardModel { Now = clock.Now, MealDate = day, CutoffAt = orderService.CutoffOf(day) };
            if (permissionService.IsAllowed(perms, "crm-order", PermissionAction.Edit))
            {
                board.ListSource.Add(SourceSales);
                await SalesAsync(board, userId, perms);
            }
            if (permissionService.IsAllowed(perms, "crm-order", PermissionAction.Approve))
            {
                board.ListSource.Add(SourceSalesHead);
                await SalesHeadAsync(board);
            }
            if (permissionService.IsAllowed(perms, "scm-po", PermissionAction.Edit))
            {
                board.ListSource.Add(SourcePurchase);
                await PurchaseAsync(board);
            }
            if (permissionService.IsAllowed(perms, "scm-inv-balance", PermissionAction.View))
            {
                board.ListSource.Add(SourceWarehouse);
                await WarehouseAsync(board, userId, perms);
            }
            board.ListTask = [.. board.ListTask.OrderBy(t => MyTaskUrgency.Rank(t.Urgency)).ThenBy(t => t.DueAt ?? DateTime.MaxValue).ThenBy(t => t.CustomerName).ThenBy(t => t.Title)];
            return board;
        }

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
            string dayLink = $"#/crm-order?date={board.MealDate:yyyy-MM-dd}";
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
            // KD-1.3 (D-165 d): báo suất ngày mai – khách mình có số mà chưa báo, trước giờ chốt; sao chép cả loạt / từng khách rồi ghi đã báo.
            if (board.Now < board.CutoffAt && mine.Count > 0)
            {
                var notice = (await orderService.GetNotice(new OrderNoticeRequest { MealDate = board.MealDate })).Data;
                var todo = (notice?.ListCustomer ?? []).Where(c => c.UserAssignId == me && c.HasNumber && c.NoticeAt == null).ToList();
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
                .Where(a => !a.IsDeleted && a.BusinessType == AgentCommandService.BusinessType && (a.RequestStatus == "Pending" || a.RequestStatus == "InProgress") && a.PayloadJson != null && a.PayloadJson.Contains("propose_portion_confirm"))
                .Select(a => new { a.Id, a.RequestNo, a.PayloadJson, a.DueAt, a.RequestedAt }).ToListAsync();
            var proposals = open.Select(a => (a.Id, a.RequestNo, a.DueAt, a.RequestedAt, Order: OrderIdOf(a.PayloadJson), Summary: SummaryOf(a.PayloadJson))).Where(x => x.Order != null).ToList();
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
                    var t = New(SourceSales, "BOT_PROPOSAL", $"Khách gửi qua bot: {p.Summary ?? "xác nhận / đổi số đơn " + o.No}", MyTaskUrgency.High);
                    // KD-1.2 (D-167 b): duyệt trước giờ chốt thì ghi thẳng; sau giờ chốt thành yêu cầu sửa sau chốt phải xin lãnh đạo duyệt.
                    t.Description = $"Khách nhắn bot Zalo – duyệt trước {board.CutoffAt:HH:mm} để không phải xin lãnh đạo duyệt";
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
            // Thứ 6: khách mình còn điểm giao chưa có số tuần sau (mốc chốt tuần – D-165 i, KD-1.4).
            DateTime monday = OrderService.MondayOf(clock.Today).AddDays(7);
            if (orderService.WeekLockOf(monday) is { } weekLock && weekLock.Date == clock.Today && clock.Now < weekLock)
            {
                var missing = (await OrderService.PointsWithoutOrderAsync(unitOfWork, monday)).Where(p => p.UserAssignId == me).ToList();
                int customers = missing.Select(p => p.CustomerId).Distinct().Count();
                if (customers > 0)
                {
                    var t = New(SourceSales, "WEEK_NOT_CLOSED", $"Chốt lịch tuần sau: còn {customers} khách chưa có số", MyTaskUrgency.Normal);
                    t.Description = string.Join(", ", missing.Select(p => p.CustomerName).Distinct().Take(5)) + (customers > 5 ? "…" : string.Empty);
                    t.DueAt = weekLock;
                    t.ObjectType = "CUSTOMER"; t.ActionCode = "OPEN"; t.ActionLabel = "Mở đăng ký tuần"; t.Link = $"#/crm-order-week?week={monday:yyyy-MM-dd}"; t.CanAct = true;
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
                    t.Link = $"#/crm-order?date={board.MealDate:yyyy-MM-dd}";
                    break;
                case "UNCONFIRMED":
                    t = New(SourceSales, "ORDER_UNCONFIRMED", $"{where}: đơn {row.OrderNumber} chưa xác nhận ({row.Total:0.##} suất)", MyTaskUrgency.High);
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
                var node = json == null ? null : JsonNode.Parse(json);
                return node?["command"]?.GetValue<string>() == "propose_portion_confirm" && Guid.TryParse(node["payload"]?["orderId"]?.GetValue<string>(), out Guid id) ? id : null;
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
                return json == null ? null : JsonNode.Parse(json)?["preview"]?["Summary"]?.GetValue<string>();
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
                t.Description = string.Join(" · ", new[] { p.RequestedByName, p.Summary?.Reason }.Where(s => !string.IsNullOrWhiteSpace(s)));
                t.DueAt = p.DueAt; t.ObjectType = "APPROVAL"; t.ObjectId = p.Id; t.ObjectNo = p.RequestNo;
                t.ActionCode = "APPROVE"; t.ActionLabel = "Duyệt"; t.ActionApi = "ApprovalRequest/Decide"; t.ActionParams["Id"] = p.Id.ToString();
                t.Link = "#/wf-inbox?type=crm-order"; t.CanAct = true;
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
                             select new { o.Id, No = o.PurchaseOrderNumber ?? o.PONo, o.Status, Due = o.ExpectedDeliveryDate ?? o.ExpectedDate, Supplier = s != null ? s.Name : null }).ToListAsync();
            foreach (var o in pos.OrderBy(o => o.Due))
            {
                bool toSend = o.Status == PurchaseOrderStatus.Approved;
                var t = New(SourcePurchase, toSend ? "PO_TO_SEND" : "PO_SUPPLIER_CONFIRM",
                    toSend ? $"Gửi đơn {o.No} cho {o.Supplier}" : $"Gọi {o.Supplier} xác nhận đơn {o.No} (giao {o.Due:dd/MM})", toSend ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                t.DueAt = o.Due; t.ObjectType = "PURCHASE_ORDER"; t.ObjectId = o.Id; t.ObjectNo = o.No;
                t.ActionCode = toSend ? "SEND" : "OPEN"; t.ActionLabel = toSend ? "Gửi NCC" : "Xem đơn"; t.Link = "#/scm-po-detail?id=" + o.Id; t.CanAct = true;
                board.ListTask.Add(t);
            }
        }

        // ------------------------------------------------------------------ Kho – chỉ xem cảnh báo dưới tồn tối thiểu (D-164 i)
        private async Task WarehouseAsync(MyTaskBoardModel board, Guid userId, UserPermissions perms)
        {
            var alerts = (await common.GetAlerts(null)).ListData ?? [];
            var low = alerts.FirstOrDefault(a => a.Code == CommonService.AlertCode.StockBelowMin && a.Count > 0);
            if (low != null)
            {
                var t = New(SourceWarehouse, "STOCK_BELOW_MIN", $"{low.Count} nguyên liệu dưới tồn tối thiểu", MyTaskUrgency.Low);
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
                        AttentionCount = g.Sum(c => c.AttentionCount),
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
