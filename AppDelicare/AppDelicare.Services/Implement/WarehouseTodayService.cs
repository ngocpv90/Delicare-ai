using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHO-2.2 (D-164 c, h; D-165 b): "Kho hôm nay" của Nhân viên kho. Chuỗi 5 chặng tính từ dữ liệu sẵn có (không bảng việc):
    /// Hàng về (<see cref="IReceivingService.GetDueBySupplier"/>) · Sơ chế (<see cref="IPrepOrderService.GetBoard"/>) · Xuất kho (phiếu xuất theo ca
    /// <see cref="IMaterialIssueService.GetShiftGroups"/>) · Trả NCC (<see cref="ISupplierReturnService.GetList"/>) · Cuối ngày (kiểm nhanh ≤ 12 mặt hàng).
    /// Thẻ việc Kho của "Việc của tôi" (<see cref="GetTasksAsync"/>) tính từ CHÍNH các chặng này → "Việc cần làm bây giờ" của màn và MyTask/GetMine là một.
    /// Mỗi việc chỉ thành thẻ khi người dùng có quyền làm (Nhận hàng: Thêm Nhận hàng; Sơ chế: Sửa Sơ chế hôm nay; Xuất: Sửa Xuất kho; Trả: Sửa Trả hàng NCC;
    /// Kiểm: Thêm Kiểm kê). Phạm vi kho theo nhà máy (<see cref="WarehouseScope"/>). Đề xuất hủy (KHO-2.4b), Nhận lại / Nhận chuyển (KHO-2.5 – <see cref="IStockTransferService.IncomingTasksAsync"/>), tem (KHO-2.3).
    /// </summary>
    public partial class WarehouseTodayService(IUnitOfWork unitOfWork, ICurrentActor currentActor, IPermissionService permissionService, IClock clock,
        IOptions<BusinessRulesOptions> rules, IReceivingService receiving, IPrepOrderService prep, IMaterialIssueService issues,
        ISupplierReturnService returns, IMaterialLotService lots, IStockDisposalService disposals, IStockTransferService transfers) : IWarehouseTodayService
    {
        public const string StageReceive = "RECEIVE", StagePrep = "PREP", StageIssue = "ISSUE", StageReturn = "RETURN", StageEnd = "END";
        public const int QuickCountSize = 12;
        /// <summary>Loại kho bảo quản (ReferenceLists:WarehouseType) – không phải Kho của Nhân viên kho.</summary>
        public const string KitchenStoreType = "KITCHEN";
        private const string QuickCountType = "DAILY";
        private readonly BusinessRulesOptions _rules = rules.Value;

        /// <summary>Prep = theo dõi phiếu sơ chế (Kho hoặc Tổ sơ chế); PrepPost = nhập kho hàng đã sơ chế – việc của Kho, quyền Sửa Việc kho hôm nay (D-182 g, khớp PrepOrder/Post).</summary>
        private sealed record Rights(bool Receive, bool Prep, bool Issue, bool Return, bool Count, bool PrepPost);

        private Rights RightsOf(UserPermissions p) => new(
            permissionService.IsAllowed(p, "scm-gr", PermissionAction.Add),
            permissionService.IsAllowed(p, "scm-prep", PermissionAction.Edit) || permissionService.IsAllowed(p, "scm-today", PermissionAction.Edit),
            permissionService.IsAllowed(p, "scm-issue", PermissionAction.Edit),
            permissionService.IsAllowed(p, "scm-supplier-return", PermissionAction.Edit),
            permissionService.IsAllowed(p, "scm-stockcount", PermissionAction.Add),
            permissionService.IsAllowed(p, "scm-today", PermissionAction.Edit));

        /// <summary>KHO-5.2 (D-188 q): thẻ Việc của tôi / chuông mở đúng tab của màn Việc kho hôm nay.</summary>
        private static string TabLink(string? stage, string? action) => "#/scm-today?tab=" + (action == "PREP_POST" ? "post" : stage switch
        {
            StageReceive => "rcv", StagePrep => "prep", StageIssue => "out", StageEnd => "end", StageReturn => "other", _ => "rcv",
        });

        public async Task<IResult<WarehouseTodayModel>> GetToday(Guid? warehouseId)
        {
            try
            {
                Guid userId = currentActor.RequireActor().UserId;
                var perms = await permissionService.GetAsync(userId);
                var db = unitOfWork.DbContext;
                var rights = RightsOf(perms);
                var (_, plantName, _) = await WarehouseScope.PlantOfAsync(db, userId);
                var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
                var model = new WarehouseTodayModel
                {
                    Date = clock.Today, Now = clock.Now, PlantName = plantName, PrepOverdueHours = _rules.Prep.OverdueHours,
                    CanReceive = rights.Receive, CanPrep = rights.Prep, CanIssue = rights.Issue, CanReturn = rights.Return, CanCount = rights.Count,
                };
                var employee = await HrRules.ResolveEmployeeAsync(db, userId);
                model.FullName = employee?.FullName ?? await (from u in db.User.AsNoTracking()
                                                              join p in db.Person.AsNoTracking() on u.PersonId equals p.Id
                                                              where u.Id == userId
                                                              select p.FullName).FirstOrDefaultAsync();
                model.PositionName = string.Join(", ", (await (from c in db.UserClaim.AsNoTracking()
                                                               join g in db.UserGroup.AsNoTracking() on c.UserGroupId equals g.Id
                                                               where c.UserId == userId && !c.IsDeleted && !g.IsDeleted
                                                               select g.Name).ToListAsync()).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().Take(2));

                // Kho chính trong phạm vi (không gồm kho bảo quản) – kho mặc định = kho có nhiều dòng tồn nhất.
                var whs = await WarehouseScope.Apply(db.Warehouse.AsNoTracking().Where(w => !w.IsDeleted), allowed, w => w.Id)
                    .Select(w => new { w.Id, w.Code, w.Name, w.WarehouseType }).ToListAsync();
                var mains = whs.Where(w => !string.Equals(w.WarehouseType, KitchenStoreType, StringComparison.OrdinalIgnoreCase)).ToList();
                var mainIds = mains.Select(w => w.Id).ToList();
                var stockCount = await db.InventoryBalance.AsNoTracking().Where(b => !b.IsDeleted && b.OnHandQuantity > 0 && mainIds.Contains(b.WarehouseId))
                    .GroupBy(b => b.WarehouseId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
                model.ListWarehouse = [.. mains.OrderByDescending(w => stockCount.GetValueOrDefault(w.Id)).ThenBy(w => w.Name)
                    .Select(w => new WarehouseTodayOptionModel { Id = w.Id, Code = w.Code, Name = w.Name, WarehouseType = w.WarehouseType })];
                model.WarehouseId = warehouseId != null && mainIds.Contains(warehouseId.Value) ? warehouseId : model.ListWarehouse.FirstOrDefault()?.Id;

                // Đầu màn (chỉ xem).
                // KHO-2.4 (D-164 i): dưới ngưỡng an toàn theo mã gốc (Kho + kho bảo quản chưa nấu) – cùng hàm với chuông / báo cáo; có PO chờ về tách riêng.
                var low = await MinStockRules.LoadAsync(db, allowed, true, _rules, clock.Today);
                var lowOpen = low.ToList(); // MH-1.1 (D-217 i): có đơn đang về không tắt cảnh báo
                model.BelowMinCount = lowOpen.Count;
                model.BelowMinOrderedCount = low.Count(x => x.Ordered); // trong số dưới mức, số mã có hàng đang về đúng hẹn
                model.BelowMinDetail = lowOpen.Count == 0 ? null : string.Join(" · ", lowOpen.Take(3).Select(x => x.IngredientName));
                DateTime today = clock.Today, tomorrow = today.AddDays(1);
                var receivable = PurchaseOrderStatus.Receivable.ToList();
                var waiting = await db.PurchaseOrder.AsNoTracking()
                    .Where(p => !p.IsDeleted && p.Status != null && receivable.Contains(p.Status) && (p.ExpectedDeliveryDate ?? p.ExpectedDate) >= tomorrow)
                    .Select(p => new { No = p.PurchaseOrderNumber ?? p.PONo, Expected = p.ExpectedDeliveryDate ?? p.ExpectedDate }).ToListAsync();
                model.OrderedWaitingCount = waiting.Count;
                model.OrderedWaitingDetail = waiting.Count == 0 ? null
                    : string.Join(" · ", waiting.OrderBy(w => w.Expected).Take(3).Select(w => $"{w.No} ({w.Expected:dd/MM})"));
                var kitchenIds = whs.Where(w => string.Equals(w.WarehouseType, KitchenStoreType, StringComparison.OrdinalIgnoreCase)).Select(w => w.Id).ToList();
                model.KitchenStoreItemCount = kitchenIds.Count == 0 ? 0 : await db.InventoryBalance.AsNoTracking()
                    .Where(b => !b.IsDeleted && b.OnHandQuantity > 0 && kitchenIds.Contains(b.WarehouseId)).Select(b => b.IngredientId).Distinct().CountAsync();

                var data = await BuildAsync(allowed, model.WarehouseId);
                model.ListStage = data.Stages;
                model.ListInPrep = data.InPrep;
                model.ListQuickCount = data.QuickCount;
                (model.QuickCountId, model.QuickCountNumber, model.QuickCountStatus) = (data.CountId, data.CountNumber, data.CountStatus);
                model.LabelPendingCount = await lots.CountLabelPendingAsync(userId);
                model.CanPrintLabel = permissionService.IsAllowed(perms, "scm-today", PermissionAction.Print) || permissionService.IsAllowed(perms, "scm-label", PermissionAction.Print);
                model.ListNow = ToTasks(data.Stages, rights);
                if (LabelTask(model.LabelPendingCount, model.CanPrintLabel) is { } lt)
                {
                    model.ListNow.Add(lt);
                }
                if (rights.Count && DisposalTask(await disposals.WaitingAsync(userId)) is { } dt)
                {
                    model.ListNow.Insert(0, dt);
                }
                // KHO-2.5 (D-164 f, l): "Nhận lại" hàng nguyên bao kho bảo quản trả về / "Nhận chuyển" từ nhà máy khác.
                model.ListNow.InsertRange(0, await transfers.IncomingTasksAsync(userId, perms, false));
                return Result<WarehouseTodayModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetToday: ", ex.ToString()));
                throw;
            }
        }

        public async Task<List<MyTaskModel>> GetTasksAsync(Guid userId, UserPermissions perms)
        {
            var rights = RightsOf(perms);
            // KHO-2.5: phiếu chuyển tới Kho (quyền Sửa màn Chuyển kho – kiểm trong hàm).
            var incoming = await transfers.IncomingTasksAsync(userId, perms, false);
            if (!rights.Receive && !rights.Prep && !rights.Issue && !rights.Return && !rights.Count)
            {
                return incoming;
            }
            var db = unitOfWork.DbContext;
            var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
            var data = await BuildAsync(allowed, null);
            var list = ToTasks(data.Stages, rights);
            bool canPrint = permissionService.IsAllowed(perms, "scm-today", PermissionAction.Print) || permissionService.IsAllowed(perms, "scm-label", PermissionAction.Print); // KHO-3.2: in tem ở Kho hôm nay
            if (canPrint && LabelTask(await lots.CountLabelPendingAsync(userId), canPrint) is { } lt)
            {
                list.Add(lt);
            }
            // KHO-3 (D-182 c): FULL – hàng cần sơ chế nhận quá Prep:UnsentAlertHours chưa giao (Kho để lại) → 1 việc gom.
            if (_rules.Prep.IsFull && permissionService.IsAllowed(perms, "scm-today", PermissionAction.Edit))
            {
                var intake = (await GetIntake(null, null)).Data;
                int unsent = intake?.ListRow.Count(r => r.Stage == WarehouseIntakeModel.WaitGive && !r.QcPending && !r.IsOpening && r.ListAttention.Count != 0) ?? 0;
                if (unsent > 0)
                {
                    list.Add(new MyTaskModel
                    {
                        Source = MyTaskService.SourceWarehouse, SourceName = "Kho", Kind = "WH_PREP_UNSENT", Title = $"{unsent} mặt hàng nhận > {_rules.Prep.UnsentAlertHours:0.#} giờ chưa giao sơ chế",
                        Description = "Giao sơ chế ở Việc kho hôm nay › Nhận hàng", Urgency = MyTaskUrgency.High, ObjectType = "PREP", ActionCode = "OPEN", ActionLabel = "Giao sơ chế",
                        Link = "#/scm-today?tab=rcv", CanAct = true,
                    });
                }
            }
            if (rights.Count && DisposalTask(await disposals.WaitingAsync(userId)) is { } dt)
            {
                list.Add(dt);
            }
            list.InsertRange(0, incoming);
            return list;
        }

        // ------------------------------------------------------------------ chặng
        private sealed record DayData(List<WarehouseTodayStageModel> Stages, List<WarehouseTodayPrepModel> InPrep, List<WarehouseTodayCountItemModel> QuickCount,
            Guid? CountId, string? CountNumber, string? CountStatus);

        private async Task<DayData> BuildAsync(HashSet<Guid>? allowed, Guid? countWarehouseId)
        {
            var db = unitOfWork.DbContext;
            DateTime now = clock.Now, today = clock.Today;
            bool InScope(Guid? w) => allowed == null || w == null || allowed.Contains(w.Value);

            // 1. Hàng về – thẻ NCC hẹn giao tới hết hôm nay (gồm quá hẹn), đã nhận đủ = xong.
            var recv = new WarehouseTodayStageModel { Code = StageReceive, Name = "Hàng về", Description = "Nhà cung cấp giao · cân · nhận" };
            var due = (await receiving.GetDueBySupplier(today)).Data;
            foreach (var c in due?.ListSupplier ?? [])
            {
                var item = new WarehouseTodayItemModel
                {
                    Key = "recv:" + c.SupplierId, Title = c.SupplierName ?? c.SupplierCode ?? "Nhà cung cấp", Done = c.ReceivedFull,
                    At = c.EarliestExpected is { } e && e.TimeOfDay != TimeSpan.Zero ? e : null,
                    Detail = c.ReceivedFull ? $"Đã nhận đủ · {c.ReceiptCount} phiếu nhận" : $"{c.OrderCount} đơn mua · {c.LineCount} mặt hàng · {string.Join(", ", c.ListOrderNumber.Take(3))}",
                    Hot = !c.ReceivedFull && c.OverdueMinutes != null,
                    Tag = c.ReceivedFull ? null : c.OverdueMinutes != null ? "Quá giờ hẹn" : null, TagTone = "danger",
                    ActionCode = c.ReceivedFull ? null : "RECEIVE", ActionLabel = c.ReceivedFull ? null : "Nhận hàng",
                    ActionParams = new() { ["supplierId"] = c.SupplierId.ToString(), ["date"] = today.ToString("yyyy-MM-dd") },
                    Link = "#/scm-today?tab=rcv", // KHO-3.6 (D-184 b): nhận hàng làm ở Kho hôm nay – "Phiếu nhận hàng" (#/scm-gr) chỉ tra cứu
                };
                recv.ListItem.Add(item);
            }

            // 2. Sơ chế – phiếu Nháp: chưa cân = Đang sơ chế (quá Prep:OverdueHours → cảnh báo); đã cân = Chờ nhận lại (Nhập Kho); đã nhập kho hôm nay = xong.
            var prepStage = new WarehouseTodayStageModel { Code = StagePrep, Name = "Sơ chế", Description = "Giao bếp · nhận lại · nhập Kho" };
            var inPrep = new List<WarehouseTodayPrepModel>();
            if (_rules.Prep.Enabled)
            {
                var board = (await prep.GetBoard(today, null)).Data;
                var open = (board?.ListMissing ?? []).Concat(board?.ListWaiting ?? []).Where(o => InScope(o.WarehouseId)).ToList();
                foreach (var o in open)
                {
                    double hours = Math.Max(0, (now - o.CreatedDate).TotalHours);
                    bool weighed = o.OutputQuantity != null;
                    bool overdue = !weighed && hours >= _rules.Prep.OverdueHours;
                    string qty = $"{Num(o.InputQuantity)} {o.UnitName}";
                    inPrep.Add(new WarehouseTodayPrepModel
                    {
                        PrepOrderId = o.Id, PrepOrderNumber = o.PrepOrderNumber, IngredientName = o.IngredientName, InputQuantity = o.InputQuantity, OutputQuantity = o.OutputQuantity,
                        UnitName = o.UnitName, SentAt = o.CreatedDate, Hours = Math.Round(hours, 1), Overdue = overdue, WaitingPost = weighed,
                    });
                    prepStage.ListItem.Add(new WarehouseTodayItemModel
                    {
                        Key = "prep:" + o.Id, At = o.CreatedDate, Title = $"{o.IngredientName} · {qty}",
                        Detail = weighed
                            ? $"Bếp đã cân: còn {Num(o.OutputQuantity!.Value)} {o.UnitName}" + (o.WastePercent is { } wp ? $" (hao {Num(wp)} %)" : string.Empty)
                            : $"Giao sơ chế {o.CreatedDate:HH:mm} · chưa tính vào hàng xuất được",
                        Tag = weighed ? "Chờ nhận lại" : overdue ? $"Quá {_rules.Prep.OverdueHours} giờ" : "Đang sơ chế",
                        TagTone = weighed ? "warn" : overdue ? "danger" : "info",
                        Hot = weighed || overdue,
                        ActionCode = weighed && !o.IsControl ? "PREP_POST" : "OPEN", ActionLabel = weighed ? "Nhập Kho" : "Xem phiếu",
                        ActionParams = new() { ["id"] = o.Id.ToString(), ["outputQuantity"] = o.OutputQuantity?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty },
                        Link = weighed ? "#/scm-today?tab=post" : "#/scm-today?tab=prep",
                    });
                }
                foreach (var o in (board?.ListPosted ?? []).Where(o => InScope(o.WarehouseId)))
                {
                    prepStage.ListItem.Add(new WarehouseTodayItemModel
                    {
                        Key = "prep:" + o.Id, At = o.CreatedDate, Title = $"{o.IngredientName} · {Num(o.InputQuantity)} {o.UnitName}", Done = true,
                        Detail = o.OutputQuantity is { } q ? $"Đã nhập Kho {Num(q)} {o.UnitName}" : "Đã nhập Kho", Link = "#/scm-today?tab=done",
                    });
                }
            }

            // 3. Xuất kho theo ca – phiếu xuất Nháp tạo sẵn khi phát hành lệnh (BIZ-2.5); còn Nháp = việc, ngày trước còn Nháp = gấp.
            var issueStage = new WarehouseTodayStageModel { Code = StageIssue, Name = "Xuất kho", Description = "Giao bếp theo ca" };
            var groups = (await issues.GetShiftGroups(today.AddDays(-1))).ListData ?? [];
            foreach (var g in groups.Where(g => g.IssueDate?.Date == today || (g.DraftCount > 0 && g.IssueDate?.Date < today)))
            {
                bool done = g.DraftCount == 0;
                bool late = !done && g.IssueDate?.Date < today;
                issueStage.ListItem.Add(new WarehouseTodayItemModel
                {
                    Key = "issue:" + g.Tag, Title = $"Xuất kho {g.ShiftName ?? g.ShiftCode ?? "ca"}" + (late ? $" ({g.IssueDate:dd/MM})" : string.Empty), Done = done,
                    Detail = done ? $"Đã ghi sổ {g.IssuedCount} phiếu" : $"{g.DraftCount} phiếu chờ soạn · kế hoạch {g.PlanNumber}",
                    Hot = late, Tag = late ? "Trễ" : null, TagTone = "danger",
                    ActionCode = done ? null : "SHIFT_POST", ActionLabel = done ? null : "Soạn hàng",
                    ActionParams = new() { ["tag"] = g.Tag }, Link = "#/scm-today?tab=out",
                });
            }

            // 4. Trả NCC – phiếu NCC đã đồng ý = việc giao trả + ghi sổ; chờ Mua hàng xác nhận = chỉ theo dõi; ghi sổ hôm nay = xong.
            var retStage = new WarehouseTodayStageModel { Code = StageReturn, Name = "Trả NCC", Description = "Hàng không đạt" };
            var retList = (await returns.GetList("all", null, null)).Data?.ListData ?? [];
            foreach (var r in retList.Where(r => r.State == SupplierReturnState.Agreed || r.State == SupplierReturnState.Pending
                || (r.State == SupplierReturnState.Posted && r.PostedAt?.Date == today)))
            {
                bool agreed = r.State == SupplierReturnState.Agreed, posted = r.State == SupplierReturnState.Posted;
                retStage.ListItem.Add(new WarehouseTodayItemModel
                {
                    Key = "ret:" + r.Id, Title = $"{r.IngredientName} · {Num(r.Quantity)} {r.UnitName} → {r.SupplierName}", Done = posted,
                    Detail = $"{r.Number} · {r.ReasonName}" + (string.IsNullOrWhiteSpace(r.Note) ? string.Empty : " · " + r.Note),
                    Tag = posted ? null : agreed ? "NCC đồng ý nhận lại" : "Chờ Mua hàng xác nhận", TagTone = agreed ? "warn" : "muted",
                    Hot = agreed, ActionCode = posted ? null : "RETURN_OPEN", ActionLabel = posted ? null : agreed ? "Trả hàng" : "Xem phiếu",
                    ActionParams = new() { ["id"] = r.Id.ToString() }, Link = "#/scm-supplier-return",
                });
            }

            // 5. Cuối ngày – kiểm nhanh ≤ 12 mặt hàng hệ thống chọn ở kho mặc định.
            var endStage = new WarehouseTodayStageModel { Code = StageEnd, Name = "Cuối ngày", Description = "Kiểm nhanh cuối ngày" };
            var quick = new List<WarehouseTodayCountItemModel>();
            Guid? countId = null; string? countNo = null, countStatus = null;
            countWarehouseId ??= await DefaultMainWarehouseAsync(allowed);
            if (countWarehouseId is { } w)
            {

                quick = await QuickCountAsync(w);
                var existing = await db.StockCount.AsNoTracking()
                    .Where(c => !c.IsDeleted && c.WarehouseId == w && c.CountType == QuickCountType && c.CountDate >= today && c.CountDate < today.AddDays(1))
                    .OrderByDescending(c => c.CreatedDate).Select(c => new { c.Id, c.CountNumber, c.Status }).FirstOrDefaultAsync();
                (countId, countNo, countStatus) = (existing?.Id, existing?.CountNumber, existing?.Status);
                bool done = existing != null && (existing.Status == StockCountStatus.PendingApproval || existing.Status == StockCountStatus.Posted);
                if (quick.Count > 0 || existing != null)
                {
                    endStage.ListItem.Add(new WarehouseTodayItemModel
                    {
                        Key = "count:" + w, Title = $"Kiểm nhanh {Math.Max(quick.Count, 1)} mặt hàng",
                        Detail = done ? $"Đã gửi phiếu {existing!.CountNumber}" : string.Join(", ", quick.Take(5).Select(q => q.IngredientName)) + (quick.Count > 5 ? "… – hệ thống chọn sẵn" : " – hệ thống chọn sẵn"),
                        At = today.AddHours(17), Done = done,
                        ActionCode = done ? null : "QUICK_COUNT", ActionLabel = done ? null : existing != null ? "Tiếp tục kiểm" : "Bắt đầu kiểm",
                        ActionParams = new() { ["warehouseId"] = w.ToString(), ["countId"] = existing?.Id.ToString() ?? string.Empty }, Link = "#/scm-today?tab=end",
                    });
                }
            }

            var stages = new List<WarehouseTodayStageModel> { recv, prepStage, issueStage, retStage, endStage };
            foreach (var s in stages)
            {
                s.ListItem = [.. s.ListItem.OrderBy(i => i.Done).ThenByDescending(i => i.Hot).ThenBy(i => i.At ?? DateTime.MaxValue).ThenBy(i => i.Title)];
                s.Total = s.ListItem.Count;
                s.Done = s.ListItem.Count(i => i.Done);
            }
            return new DayData(stages, [.. inPrep.OrderByDescending(p => p.Overdue).ThenBy(p => p.SentAt)], quick, countId, countNo, countStatus);
        }

        private async Task<Guid?> DefaultMainWarehouseAsync(HashSet<Guid>? allowed)
        {
            var db = unitOfWork.DbContext;
            var mains = await WarehouseScope.Apply(db.Warehouse.AsNoTracking().Where(w => !w.IsDeleted && (w.WarehouseType == null || w.WarehouseType != KitchenStoreType)), allowed, w => w.Id)
                .Select(w => w.Id).ToListAsync();
            if (mains.Count == 0)
            {
                return null;
            }
            return await db.InventoryBalance.AsNoTracking().Where(b => !b.IsDeleted && b.OnHandQuantity > 0 && mains.Contains(b.WarehouseId))
                .GroupBy(b => b.WarehouseId).OrderByDescending(g => g.Count()).Select(g => (Guid?)g.Key).FirstOrDefaultAsync() ?? mains[0];
        }

        /// <summary>
        /// Kiểm nhanh: ≤ 12 nguyên liệu còn tồn ở kho (đã trừ phần đang sơ chế) – ưu tiên mặt hàng có giao dịch hôm nay, rồi giá trị tồn cao
        /// (PROPOSED – BA/PO CONFIRM cách chọn).
        /// </summary>
        private async Task<List<WarehouseTodayCountItemModel>> QuickCountAsync(Guid warehouseId)
        {
            var db = unitOfWork.DbContext;
            DateTime today = clock.Today;
            var rows = await InventoryLotRules.LoadAsync(db, today, _rules.ExpiringLotDays, warehouseId, prepFull: _rules.Prep.IsFull, fullSince: _rules.Prep.FullSince, issueRules: _rules.Issue);
            var stock = rows.GroupBy(r => r.IngredientId).Select(g => new
            {
                Id = g.Key, g.First().IngredientCode, g.First().IngredientName, g.First().UnitName,
                Qty = g.Sum(r => r.OnHandQuantity - r.InPrepQuantity), Value = g.Sum(r => (r.OnHandQuantity - r.InPrepQuantity) * (r.UnitCost ?? 0m)),
            }).Where(x => x.Qty > 0).ToList();
            if (stock.Count == 0)
            {
                return [];
            }
            var ids = stock.Select(s => s.Id).ToList();
            var moved = await db.InventoryTransaction.AsNoTracking()
                .Where(t => !t.IsDeleted && t.WarehouseId == warehouseId && ids.Contains(t.IngredientId) && t.TransactionDate >= today && t.TransactionDate < today.AddDays(1))
                .GroupBy(t => t.IngredientId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
            return [.. stock.OrderByDescending(s => moved.GetValueOrDefault(s.Id)).ThenByDescending(s => s.Value).ThenBy(s => s.IngredientName).Take(QuickCountSize)
                .Select(s => new WarehouseTodayCountItemModel
                {
                    IngredientId = s.Id, IngredientCode = s.IngredientCode, IngredientName = s.IngredientName, SystemQuantity = Math.Round(s.Qty, 3), UnitName = s.UnitName,
                    Reason = moved.ContainsKey(s.Id) ? "Có nhập / xuất hôm nay" : "Giá trị tồn cao",
                })];
        }

        // ------------------------------------------------------------------ thẻ việc (nguồn Kho của Việc của tôi)
        private List<MyTaskModel> ToTasks(List<WarehouseTodayStageModel> stages, Rights rights)
        {
            var list = new List<MyTaskModel>();
            foreach (var s in stages)
            {
                bool can = s.Code switch
                {
                    StageReceive => rights.Receive, StagePrep => rights.Prep, StageIssue => rights.Issue, StageReturn => rights.Return, StageEnd => rights.Count, _ => false,
                };
                if (!can)
                {
                    continue;
                }
                foreach (var i in s.ListItem.Where(i => !i.Done && i.ActionCode != null))
                {
                    // Chỉ việc Kho làm được ngay: bỏ phiếu trả đang chờ Mua hàng, phiếu sơ chế chưa cân và chưa quá giờ (chỉ theo dõi).
                    if ((s.Code == StageReturn && !i.Hot) || (s.Code == StagePrep && !i.Hot) || (i.ActionCode == "PREP_POST" && !rights.PrepPost))
                    {
                        continue;
                    }
                    list.Add(new MyTaskModel
                    {
                        Source = MyTaskService.SourceWarehouse, SourceName = "Kho", Kind = "WH_" + (i.ActionCode == "OPEN" ? s.Code + "_OVERDUE" : i.ActionCode),
                        Title = TaskTitle(s.Code, i), Description = i.Detail, Urgency = i.Hot ? MyTaskUrgency.High : MyTaskUrgency.Normal, DueAt = i.At,
                        ObjectType = s.Code, ActionCode = i.ActionCode, ActionLabel = i.ActionLabel, ActionParams = i.ActionParams,
                        ActionApi = i.ActionCode switch
                        {
                            "PREP_POST" => "PrepOrder/Post", "SHIFT_POST" => "MaterialIssue/PostShift", "QUICK_COUNT" => "StockCount/Create", _ => null,
                        },
                        Link = TabLink(s.Code, i.ActionCode), CanAct = true,
                    });
                }
            }
            return [.. list.OrderBy(t => MyTaskUrgency.Rank(t.Urgency)).ThenBy(t => t.DueAt ?? DateTime.MaxValue).ThenBy(t => t.Title)];
        }

        /// <summary>KHO-2.4b (D-164 g): đề xuất hủy đã duyệt, chờ nhân viên của kho xác nhận đã hủy (ghi WASTE).</summary>
        private static MyTaskModel? DisposalTask(List<StockDisposalItemModel> waiting) => waiting.Count == 0 ? null : new MyTaskModel
        {
            Source = MyTaskService.SourceWarehouse, SourceName = "Kho", Kind = "WH_DISPOSE", Title = $"Đã duyệt hủy {waiting.Count} mục – xác nhận đã hủy",
            Description = string.Join(" · ", waiting.Take(3).Select(w => $"{w.IngredientName} {w.Quantity.ToString("#,##0.###", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"))} {w.UnitName}")), Urgency = MyTaskUrgency.High, ObjectType = "DISPOSAL",
            ActionCode = "DISPOSE_CONFIRM", ActionLabel = "Xác nhận hủy", Link = "#/scm-inv-balance?dispose=1", CanAct = true,
        };

        /// <summary>KHO-2.3 (D-164 k): nhắc in loạt – không bắt in ngay sau nhận hàng / sơ chế.</summary>
        private static MyTaskModel? LabelTask(int pending, bool canPrint) => pending <= 0 || !canPrint ? null : new MyTaskModel
        {
            Source = MyTaskService.SourceWarehouse, SourceName = "Kho", Kind = "WH_LABEL", Title = $"Còn {pending} lô chưa in tem", Description = "Việc kho hôm nay › Nhận hàng / Đã xong › lọc Tem: Chưa in tem › chọn → In tem",
            Urgency = MyTaskUrgency.Normal, ObjectType = "LABEL", ActionCode = "OPEN", ActionLabel = "In tem", Link = "#/scm-today?tab=rcv", CanAct = true,
        };

        private static string TaskTitle(string stage, WarehouseTodayItemModel i) => stage switch
        {
            StageReceive => "Nhận hàng " + i.Title,
            StagePrep => i.ActionCode == "PREP_POST" ? "Nhận lại " + i.Title + " đã sơ chế" : i.Title + " sơ chế quá giờ",
            StageReturn => "Trả " + i.Title,
            _ => i.Title,
        };

        private static string Num(decimal v) => v.ToString(v == Math.Round(v) ? "#,##0" : "#,##0.##", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));
    }
}
