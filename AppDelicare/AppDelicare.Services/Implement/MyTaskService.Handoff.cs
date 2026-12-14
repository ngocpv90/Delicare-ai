using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Approval;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// VCT-1 (D-194 gói 5 – bảng A mockup viec-cua-toi-ban-giao): bàn giao = một dòng "Cần làm" cho người có QUYỀN làm bước tiếp theo (D-31, không theo tên nhóm);
    /// làm xong dòng tự mất. Không bảng / cột mới – đọc thẳng trạng thái chứng từ.
    /// <list type="bullet">
    /// <item>PREP – Sửa <c>scm-prep</c>, chế độ sơ chế Đầy đủ: phiếu sơ chế chờ cân sau (KIT-E12-1).</item>
    /// <item>APPROVAL – mọi yêu cầu chờ mình duyệt (trừ loại đã có dòng riêng ở Duyệt đơn hàng / Hậu kiểm công thức), gộp theo loại; việc nhỏ duyệt tại chỗ (COO-E06-1).</item>
    /// <item>COMPLAINT – Sửa <c>log-complaint</c>: phản ánh mới chưa giao → "Nhận xử lý" tại chỗ; phản ánh của mình sắp / quá hạn (CS-E21-1).</item>
    /// <item>CONTRACT – Sửa <c>crm-contract</c>: hợp đồng đang hiệu lực hết hạn trong 30 ngày.</item>
    /// <item>DISPATCH – Sửa <c>log-route</c>: hôm nay – đơn giao chưa xếp chuyến, chuyến chưa có tài xế, điểm giao thất bại chưa giao lại (LOG-E19).</item>
    /// <item>QA_REVIEW (QA-1.2) – Sửa <c>qc-review</c>: số bản ghi chờ hậu kiểm / quá hạn → mở Hậu kiểm QA.</item>
    /// <item>QA_HOLD – Duyệt mục ẩn <c>qc-hold</c> (COO / CEO): tạm giữ khẩn cấp chờ Thả / Đề xuất hủy.</item>
    /// <item>QA_FIX – người trong nhóm được QA giao khắc phục: "Ghi khắc phục" tại chỗ (QcReview/FixDone).</item>
    /// <item>ISSUE_EXTRA (XK-1, D-195 e) – Sửa <c>scm-issue</c>: bếp xin xuất thêm còn chờ kho (trong phạm vi kho) → "Lập phiếu xuất" ở Việc kho hôm nay › Xuất cho bếp.</item>
    /// </list>
    /// "Chờ người khác" = <see cref="IApprovalRequestService.GetMySent"/>; "Tin báo" = yêu cầu của mình đã duyệt / từ chối trong 24 giờ.
    /// </summary>
    public partial class MyTaskService
    {
        public const string SourcePrep = "PREP", SourceApproval = "APPROVAL", SourceComplaint = "COMPLAINT", SourceContract = "CONTRACT", SourceDispatch = "DISPATCH";
        public const string SourceQaReview = "QA_REVIEW", SourceQaHold = "QA_HOLD", SourceQaFix = "QA_FIX", SourceIssueExtra = "ISSUE_EXTRA";
        /// <summary>Hợp đồng sắp hết hạn: số ngày báo trước (PROPOSED – BA/PO CONFIRM).</summary>
        public const int ContractExpiryDays = 30;
        /// <summary>Phản ánh của mình còn ≤ số giờ này tới hạn xử lý → dòng gấp.</summary>
        public const int ComplaintDueSoonHours = 4;
        /// <summary>Phản ánh mới chưa nhận: hiện riêng tối đa số dòng này (hạn gần nhất), phần còn lại gộp một dòng mở màn Phản ánh.</summary>
        public const int ComplaintNewRows = 5;

        private async Task HandoffAsync(MyTaskBoardModel board, Guid me, UserPermissions perms)
        {
            if (prepRules.Value.Prep.IsFull && permissionService.IsAllowed(perms, "scm-prep", PermissionAction.Edit))
            {
                await Add(board, SourcePrep, () => PrepAsync(board));
            }
            await Add(board, SourceApproval, () => ApprovalAsync(board));
            // MENU-FC-1 (D-196): thực đơn chung tuần đã gửi duyệt (không qua ApprovalRequest) – người duyệt (Duyệt menu-menu) thấy cùng câu FC vượt như màn duyệt.
            if (permissionService.IsAllowed(perms, MenuWeekScreenId, PermissionAction.Approve))
            {
                await Add(board, SourceApproval, () => MenuWeekApproveAsync(board));
            }
            if (permissionService.IsAllowed(perms, "log-complaint", PermissionAction.Edit))
            {
                await Add(board, SourceComplaint, () => ComplaintAsync(board, me));
            }
            if (permissionService.IsAllowed(perms, ContractStatus.ScreenId, PermissionAction.Edit))
            {
                await Add(board, SourceContract, () => ContractAsync(board));
            }
            if (permissionService.IsAllowed(perms, "log-route", PermissionAction.Edit))
            {
                await Add(board, SourceDispatch, () => DispatchAsync(board));
            }
            if (prepRules.Value.Qc.IsPostReview && permissionService.IsAllowed(perms, QcReviewService.Screen, PermissionAction.Edit))
            {
                await Add(board, SourceQaReview, () => QaReviewAsync(board));
            }
            if (permissionService.IsAllowed(perms, QcReviewService.HoldScreen, PermissionAction.Approve))
            {
                await Add(board, SourceQaHold, () => QaHoldAsync(board));
            }
            await Add(board, SourceQaFix, () => QaFixAsync(board, me));
            if (permissionService.IsAllowed(perms, "scm-issue", PermissionAction.Edit))
            {
                await Add(board, SourceIssueExtra, () => IssueExtraAsync(board, me));
            }
        }

        /// <summary>XK-1 (D-195 e): mỗi yêu cầu bếp xin xuất thêm còn chờ = 1 dòng (≤ 5, còn lại gộp) – mở tab Xuất cho bếp, hộp Lập phiếu xuất điền sẵn.</summary>
        private async Task IssueExtraAsync(MyTaskBoardModel board, Guid me)
        {
            var db = unitOfWork.DbContext;
            var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, me);
            var rows = await IssueExtraRules.ListAsync(db, WarehouseScope.Apply(db.MaterialIssue.AsNoTracking(), allowed, i => i.WarehouseId)
                .Where(i => i.Status == MaterialIssueStatus.Draft && i.IssueKind == MaterialIssueKind.Extra && i.CreatedBy != me), 50);
            rows = [.. rows.Where(r => r.IsKitchenRequest).OrderBy(r => r.RequestedAt)];
            foreach (var r in rows.Take(5))
            {
                var t = New(SourceIssueExtra, "ISSUE_EXTRA", $"{MaterialIssueService.ExtraRequestText} – {r.Items}", (clock.Now - r.RequestedAt).TotalMinutes > 30 ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                t.Description = string.Join(" · ", new[] { r.BatchNumber is null ? null : $"Mẻ {r.BatchNumber}" + (r.DishName is null ? string.Empty : " " + r.DishName), r.Reason is null ? null : "Lý do: " + r.Reason, r.WarehouseName }.Where(x => !string.IsNullOrWhiteSpace(x)));
                t.DueAt = r.RequestedAt.AddMinutes(30); t.From = r.RequestedByName ?? "Bếp";
                t.ObjectType = "MATERIAL_ISSUE"; t.ObjectId = r.Id; t.ObjectNo = r.IssueNumber;
                t.ActionCode = "OPEN"; t.ActionLabel = "Lập phiếu xuất"; t.Link = "#/scm-today?tab=out&req=" + r.Id; t.CanAct = true;
                board.ListTask.Add(t);
            }
            if (rows.Count > 5)
            {
                var t = New(SourceIssueExtra, "ISSUE_EXTRA_MORE", $"Còn {rows.Count - 5} yêu cầu bếp xin xuất thêm", MyTaskUrgency.Normal);
                t.ActionCode = "OPEN"; t.ActionLabel = "Mở Xuất cho bếp"; t.Link = "#/scm-today?tab=out"; t.CanAct = true;
                board.ListTask.Add(t);
            }
        }

        private async Task QaReviewAsync(MyTaskBoardModel board)
        {
            var (pending, overdue, oldest) = await qcReviews.Value.CountPendingAsync();
            if (pending == 0)
            {
                return;
            }
            var t = New(SourceQaReview, "QA_REVIEW", $"Hậu kiểm – {pending} bản ghi chờ" + (overdue > 0 ? $" ({overdue} quá hạn)" : string.Empty), overdue > 0 ? MyTaskUrgency.High : MyTaskUrgency.Normal);
            t.Description = "Hàng nhập, sơ chế, mẻ nấu, lưu mẫu, kiểm tra ca, nhiệt độ, vệ sinh khay, giao hàng";
            t.DueAt = oldest; t.From = "Vận hành";
            t.ActionCode = "OPEN"; t.ActionLabel = "Hậu kiểm"; t.Link = "#/qc-review"; t.CanAct = true;
            board.ListTask.Add(t);
        }

        private async Task QaHoldAsync(MyTaskBoardModel board)
        {
            foreach (var h in await qcReviews.Value.OpenHoldsAsync())
            {
                var t = New(SourceQaHold, "QA_HOLD_DECIDE", "Quyết định tạm giữ – " + h.Item, MyTaskUrgency.High);
                t.Description = h.Who; t.DueAt = h.DueAt; t.From = "QA";
                t.ObjectType = h.TargetType == "LOT" ? "LOT" : "BATCH"; t.ObjectId = h.Id;
                t.ActionCode = "OPEN"; t.ActionLabel = "Thả / Đề xuất hủy"; t.Link = "#/qc-review?tab=issue"; t.CanAct = true;
                board.ListTask.Add(t);
            }
        }

        private async Task QaFixAsync(MyTaskBoardModel board, Guid me)
        {
            foreach (var f in await qcReviews.Value.OpenFixTasksAsync(me))
            {
                var t = New(SourceQaFix, "QA_FIX", "Ghi khắc phục – " + f.Item, f.DueAt < clock.Now.AddHours(1) ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                t.Description = "QA hậu kiểm không đạt: " + f.Reason; t.DueAt = f.DueAt; t.From = f.From;
                t.ObjectType = "QA_FIX"; t.ObjectId = f.Id;
                t.ActionCode = "FIX"; t.ActionLabel = "Ghi khắc phục"; t.ActionApi = "QcReview/FixDone"; t.ActionParams["Id"] = f.Id.ToString(); t.CanAct = true;
                board.ListTask.Add(t);
            }
        }

        /// <summary>Nguồn chỉ hiện ở bộ lọc nhóm khi có việc (người không có việc loại đó không thấy nhóm trống).</summary>
        private static async Task Add(MyTaskBoardModel board, string source, Func<Task> fill)
        {
            int before = board.ListTask.Count;
            await fill();
            if (board.ListTask.Count > before && !board.ListSource.Contains(source))
            {
                board.ListSource.Add(source);
            }
        }

        /// <summary>MENU-FC-1: màn Thực đơn tuần (thực đơn chung) – quyền Duyệt theo màn này.</summary>
        public const string MenuWeekScreenId = "menu-menu";

        /// <summary>
        /// MENU-FC-1 (D-196): thực đơn chung tuần Nháp đã gửi duyệt (dấu "[Gửi duyệt …]" ở Menu.Note), tuần chưa qua → thẻ "Duyệt thực đơn chung tuần dd/MM";
        /// mô tả = câu FC vượt dùng chung (MenuService.FcOverText) + ghi chú người gửi. Mở màn Thực đơn tuần, có FC vượt thì lọc sẵn ?flag=FC.
        /// </summary>
        private async Task MenuWeekApproveAsync(MyTaskBoardModel board)
        {
            DateTime today = clock.Today;
            var weeks = await unitOfWork.DbContext.Menu.AsNoTracking()
                .Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common && m.Status == MenuStatus.Draft && m.EffectiveFrom != null && m.EffectiveFrom > today.AddDays(-7)
                    && m.Note != null && m.Note.Contains(MenuService.SubmitMark))
                .Select(m => m.EffectiveFrom!.Value).ToListAsync();
            foreach (var monday in weeks.Select(OrderService.MondayOf).Distinct().OrderBy(d => d))
            {
                var w = (await menus.Value.GetWeek(new MenuWeekRequest { WeekStart = monday })).Data;
                if (w?.MenuId == null || w.Status != MenuStatus.Draft || w.SubmittedAt == null)
                {
                    continue;
                }
                bool late = today >= w.PublishDeadline;
                var t = New(SourceApproval, "APPROVE_MENU_WEEK", $"Duyệt thực đơn chung tuần {monday:dd/MM}", late || w.FcOver > 0 ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                t.Description = string.Join(" · ", new[]
                {
                    $"Gửi lúc {w.SubmittedAt:HH:mm dd/MM}", w.FcOverSummary is { } fc ? "FC vượt: " + fc : null, w.SubmitNote is { } n ? "Ghi chú: " + n : null,
                }.Where(s => s != null));
                t.DueAt = w.PublishDeadline; t.ObjectType = "MENU"; t.ObjectId = w.MenuId; t.ObjectNo = w.MenuCode;
                t.ActionCode = "OPEN"; t.ActionLabel = "Xem & duyệt"; t.CanAct = true;
                t.Link = $"#/{MenuWeekScreenId}?week={monday:yyyy-MM-dd}" + (w.FcOver > 0 ? "&flag=FC" : string.Empty);
                board.ListTask.Add(t);
            }
        }

        private async Task PrepAsync(MyTaskBoardModel board)
        {
            var db = unitOfWork.DbContext;
            var rows = await (from p in db.PrepOrder.AsNoTracking()
                              join i in db.Ingredient.AsNoTracking() on p.IngredientId equals i.Id
                              where !p.IsDeleted && p.Status == PrepOrderStatus.Draft && p.OutputQuantity == null
                              orderby p.CreatedDate
                              select new { p.Id, p.PrepOrderNumber, p.CreatedDate, i.Name }).ToListAsync();
            if (rows.Count == 0)
            {
                return;
            }
            var t = New(SourcePrep, "PREP_WEIGH", $"Cân sau sơ chế – {rows.Count} phiếu", (clock.Now - rows[0].CreatedDate).TotalHours > 2 ? MyTaskUrgency.High : MyTaskUrgency.Normal);
            t.Description = string.Join(", ", rows.Take(4).Select(r => r.Name)) + (rows.Count > 4 ? $" … và {rows.Count - 4} phiếu" : string.Empty);
            t.DueAt = rows[0].CreatedDate.AddHours(2);
            t.ObjectType = "PREP_ORDER"; t.ObjectId = rows.Count == 1 ? rows[0].Id : null; t.ObjectNo = rows.Count == 1 ? rows[0].PrepOrderNumber : null;
            t.From = "Kho";
            t.ActionCode = "OPEN"; t.ActionLabel = "Cân ngay"; t.Link = "#/scm-today?tab=prep"; t.CanAct = true;
            board.ListTask.Add(t);
        }

        private async Task ApprovalAsync(MyTaskBoardModel board)
        {
            var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (board.ListSource.Contains(SourceSalesHead))
            {
                covered.Add(OrderStatus.ChangeAfterCutoffBusinessType);
                covered.Add(OrderStatus.DeviationBusinessType);
            }
            if (board.ListSource.Contains(SourceRecipe))
            {
                covered.Add(RecipeService.ReviewBusinessType);
            }
            var pending = ((await approvals.GetMyPending(null)).ListData ?? []).Where(p => p.BusinessType == null || !covered.Contains(p.BusinessType)).ToList();
            foreach (var g in pending.GroupBy(p => (p.ScreenId, p.BusinessType)))
            {
                var list = g.OrderBy(p => p.DueAt ?? DateTime.MaxValue).ToList();
                var first = list[0];
                string typeName = first.Summary?.TypeName ?? ApprovalSummaries.TypeOf(first.BusinessType).TypeName ?? "yêu cầu";
                bool urgent = list.Any(p => p.IsOverdue || p.DueSoon);
                string link = "#/wf-inbox" + (string.IsNullOrWhiteSpace(first.ScreenId) ? string.Empty : "?type=" + first.ScreenId);
                MyTaskModel t;
                if (list.Count == 1)
                {
                    t = New(SourceApproval, "APPROVE_" + (first.BusinessType ?? "OTHER"), $"Duyệt {typeName}: {first.Summary?.Title ?? first.Title ?? first.RequestNo}", urgent ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                    t.Description = string.Join(" · ", new[] { first.Summary?.DocumentNo, first.StepName, first.Summary?.Reason }.Where(s => !string.IsNullOrWhiteSpace(s)));
                    t.ObjectType = "APPROVAL"; t.ObjectId = first.Id; t.ObjectNo = first.RequestNo;
                    if (first.CanBulk)
                    {
                        // Việc nhỏ (duyệt được hàng loạt) → duyệt tại chỗ; phiếu lớn (kế hoạch, công thức…) mở Phê duyệt để xem đủ.
                        t.ActionCode = "APPROVE"; t.ActionLabel = "Duyệt"; t.ActionApi = "ApprovalRequest/Decide"; t.ActionParams["Id"] = first.Id.ToString();
                    }
                    else
                    {
                        t.ActionCode = "OPEN"; t.ActionLabel = "Xem & duyệt";
                    }
                }
                else
                {
                    t = New(SourceApproval, "APPROVE_" + (first.BusinessType ?? "OTHER"), $"Duyệt {list.Count} {typeName}", urgent ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                    t.Description = string.Join(", ", list.Take(3).Select(p => p.Summary?.Title ?? p.RequestNo)) + (list.Count > 3 ? $" … và {list.Count - 3} yêu cầu" : string.Empty);
                    t.ObjectType = "APPROVAL";
                    t.ActionCode = "OPEN"; t.ActionLabel = "Mở Phê duyệt";
                }
                t.From = list.Count == 1 ? first.RequestedByName : string.Join(", ", list.Select(p => p.RequestedByName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().Take(3));
                t.DueAt = first.DueAt; t.Link = link; t.CanAct = true;
                board.ListTask.Add(t);
            }
        }

        private async Task ComplaintAsync(MyTaskBoardModel board, Guid me)
        {
            var db = unitOfWork.DbContext;
            DateTime now = clock.Now, soon = now.AddHours(ComplaintDueSoonHours);
            var rows = await (from c in db.CustomerComplaint.AsNoTracking()
                              join k in db.Customer.AsNoTracking() on c.CustomerId equals k.Id
                              where !c.IsDeleted && ((c.ComplaintStatus == ComplaintStatus.Open && c.AssignedTo == null)
                                  || (c.AssignedTo == me && (c.ComplaintStatus == ComplaintStatus.Open || c.ComplaintStatus == ComplaintStatus.InProgress) && c.SlaDueAt != null && c.SlaDueAt <= soon))
                              select new { c.Id, c.ComplaintNo, c.Description, c.SlaDueAt, c.ReceivedAt, c.AssignedTo, c.Severity, Customer = k.DisplayName ?? k.Name }).ToListAsync();
            var ordered = rows.OrderBy(r => r.SlaDueAt ?? DateTime.MaxValue).ToList();
            // UF2-Y (CS2-E21-1): phản ánh mới còn trong hạn lên trước (sắp hết hạn trước), phản ánh đã quá hạn sau – mới nhận trước;
            // trước đây xếp theo hạn tăng dần nên phản ánh cũ quá hạn từ lâu chiếm hết thẻ, phản ánh vừa nhận nằm trong dòng gộp.
            var freshAll = rows.Where(r => r.AssignedTo == null)
                .OrderBy(r => r.SlaDueAt is { } d && d < now ? 1 : 0)
                .ThenBy(r => r.SlaDueAt is { } d && d < now ? DateTime.MaxValue : r.SlaDueAt ?? DateTime.MaxValue)
                .ThenByDescending(r => r.ReceivedAt)
                .ToList();
            var rest = freshAll.Skip(ComplaintNewRows).ToList();
            foreach (var x in ordered.Where(r => r.AssignedTo != null).Concat(freshAll.Take(ComplaintNewRows)))
            {
                bool fresh = x.AssignedTo == null;
                bool late = x.SlaDueAt is { } due && due < now;
                var t = New(SourceComplaint, fresh ? "COMPLAINT_NEW" : "COMPLAINT_DUE",
                    fresh ? $"Phản ánh mới {x.ComplaintNo} – {x.Customer}" : $"Phản ánh {x.ComplaintNo} – {x.Customer} {(late ? "đã quá hạn" : "sắp hết hạn")}",
                    late || !fresh || string.Equals(x.Severity, "High", StringComparison.OrdinalIgnoreCase) ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                t.Description = Short(x.Description, 120);
                t.DueAt = x.SlaDueAt; t.ObjectType = "COMPLAINT"; t.ObjectId = x.Id; t.ObjectNo = x.ComplaintNo; t.From = "Khách hàng";
                if (fresh)
                {
                    t.ActionCode = "TAKE"; t.ActionLabel = "Nhận xử lý"; t.ActionApi = "CustomerComplaint/Assign"; t.ActionParams["Id"] = x.Id.ToString();
                }
                else
                {
                    t.ActionCode = "OPEN"; t.ActionLabel = "Xử lý";
                }
                t.Link = "#/log-complaint?id=" + x.Id; t.CanAct = true;
                board.ListTask.Add(t);
            }
            if (rest.Count > 0)
            {
                var t = New(SourceComplaint, "COMPLAINT_NEW_MORE", $"Còn {rest.Count} phản ánh mới chưa ai nhận", rest.Any(r => r.SlaDueAt is { } d && d < now) ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                t.Description = string.Join(", ", rest.Take(3).Select(r => r.ComplaintNo + " – " + r.Customer)) + (rest.Count > 3 ? " …" : string.Empty);
                t.DueAt = rest[0].SlaDueAt; t.ObjectType = "COMPLAINT"; t.From = "Khách hàng";
                t.ActionCode = "OPEN"; t.ActionLabel = "Mở Phản ánh"; t.Link = "#/log-complaint"; t.CanAct = true;
                board.ListTask.Add(t);
            }
        }

        private async Task ContractAsync(MyTaskBoardModel board)
        {
            var db = unitOfWork.DbContext;
            DateTime today = clock.Today, until = today.AddDays(ContractExpiryDays + 1);
            var rows = await (from c in db.Contract.AsNoTracking()
                              join k in db.Customer.AsNoTracking() on c.CustomerId equals k.Id
                              let end = c.EffectiveTo ?? c.EndDate
                              where !c.IsDeleted && c.Status == ContractStatus.Active && end != null && end >= today && end < until
                              select new { c.Id, No = c.ContractNumber ?? c.ContractNo, End = end!.Value, Customer = k.DisplayName ?? k.Name }).ToListAsync();
            foreach (var x in rows.OrderBy(r => r.End))
            {
                int days = (x.End.Date - today).Days;
                var t = New(SourceContract, "CONTRACT_EXPIRING", $"Hợp đồng {x.No} – {x.Customer} hết hạn {x.End:dd/MM/yyyy}", days <= 7 ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                t.Description = days == 0 ? "Hết hạn hôm nay – gia hạn hoặc thanh lý" : $"Còn {days} ngày – gia hạn hoặc thanh lý";
                t.DueAt = x.End; t.ObjectType = "CONTRACT"; t.ObjectId = x.Id; t.ObjectNo = x.No;
                t.ActionCode = "OPEN"; t.ActionLabel = "Gia hạn"; t.Link = $"#/{ContractStatus.ScreenId}?id={x.Id}"; t.CanAct = true;
                board.ListTask.Add(t);
            }
        }

        private async Task DispatchAsync(MyTaskBoardModel board)
        {
            var db = unitOfWork.DbContext;
            DateTime today = clock.Today, tomorrow = today.AddDays(1);
            var unrouted = await db.DeliveryOrder.AsNoTracking()
                .Where(o => !o.IsDeleted && o.DeliveryDate >= today && o.DeliveryDate < tomorrow && o.Status == DeliveryOrderStatus.Planned && o.DeliveryRouteId == null)
                .Select(o => o.PlannedDeliveryTime).ToListAsync();
            var noDriver = await db.DeliveryRoute.AsNoTracking()
                .Where(r => !r.IsDeleted && r.DeliveryDate >= today && r.DeliveryDate < tomorrow && r.Status == DeliveryRouteStatus.Planned && r.DriverId == null)
                .Select(r => r.PlannedStart).ToListAsync();
            var failed = await (from s in db.DeliveryStop.AsNoTracking()
                                join r in db.DeliveryRoute.AsNoTracking() on s.DeliveryRouteId equals r.Id
                                join o in db.DeliveryOrder.AsNoTracking() on s.DeliveryOrderId equals o.Id
                                where !s.IsDeleted && !r.IsDeleted && r.DeliveryDate >= today && r.DeliveryDate < tomorrow && s.StopStatus == DeliveryStopStatus.Failed
                                    && o.Status == DeliveryOrderStatus.Failed
                                select s.Id).CountAsync();
            void Row(string kind, int n, string title, string detail, DateTime? due, bool urgent)
            {
                if (n <= 0)
                {
                    return;
                }
                var t = New(SourceDispatch, kind, title, urgent ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                t.Description = detail; t.DueAt = due; t.ObjectType = "DELIVERY";
                t.ActionCode = "OPEN"; t.ActionLabel = "Mở Giao hàng hôm nay"; t.Link = "#/log-route?tab=run"; t.CanAct = true; // UF2-Y: id màn Giao hàng hôm nay = log-route
                board.ListTask.Add(t);
            }
            DateTime? first(IEnumerable<DateTime?> xs) => xs.Where(x => x != null).OrderBy(x => x).FirstOrDefault();
            // Chuyến đủ thực đơn mọi điểm, chưa xếp xe → "xếp lên xe" (cùng điều kiện tin bot RouteReady – DeliveryRouteService.GetDispatchBoard).
            var boardRoutes = (await routes.Value.GetDispatchBoard(today)).Data?.ListRoute ?? [];
            var ready = boardRoutes.Where(r => r.CanLoad && !r.Loaded).ToList();
            // UF2-Y (LOG2-3.7-1): chuyến chưa xếp xe vì còn điểm thiếu món, tới giờ xuất bến trong 2 giờ (hoặc đã quá giờ) → điều phối thúc bếp / gửi duyệt xếp thiếu;
            // chuyến gộp điểm của nhiều ca → tách theo ca (GH-1: chuyến một ca).
            DateTime now = clock.Now;
            var waiting = boardRoutes.Where(r => !r.CanLoad && !r.Loaded && r.PlannedStart is { } ps && ps <= now.AddHours(2)).OrderBy(r => r.PlannedStart).ToList();
            var mixed = boardRoutes.Where(r => !r.Loaded && r.ListPoint.Select(pt => pt.ShiftId).Where(x => x != null).Distinct().Count() > 1).ToList();
            Row("DISPATCH_READY", ready.Count, ready.Count == 1 ? $"Chuyến {ready[0].RouteNo} đủ hàng – xếp lên xe" : $"{ready.Count} chuyến đủ hàng – xếp lên xe",
                string.Join(", ", ready.Take(4).Select(r => r.RouteNo + (r.PlannedStart == null ? string.Empty : $" ({r.PlannedStart:HH:mm})"))), first(ready.Select(r => r.PlannedStart)), false);
            Row("DISPATCH_WAITING", waiting.Count, waiting.Count == 1 ? $"Chuyến {waiting[0].RouteNo} tới giờ xuất bến chưa đủ hàng" : $"{waiting.Count} chuyến tới giờ xuất bến chưa đủ hàng",
                string.Join(", ", waiting.Take(4).Select(r => $"{r.RouteNo} ({r.PlannedStart:HH:mm}, {r.ListPoint.Count(pt => !pt.Complete)} điểm thiếu món)")) + " – báo bếp hoặc gửi duyệt xếp xe chưa đủ hàng",
                first(waiting.Select(r => r.PlannedStart)), true);
            Row("DISPATCH_MIXED_SHIFT", mixed.Count, mixed.Count == 1 ? $"Chuyến {mixed[0].RouteNo} gộp điểm của nhiều ca – tách theo ca" : $"{mixed.Count} chuyến gộp điểm của nhiều ca – tách theo ca",
                "Mỗi chuyến chỉ giao một ca – kéo điểm sang chuyến đúng ca", first(mixed.Select(r => r.PlannedStart)), true);
            Row("DISPATCH_UNROUTED", unrouted.Count, $"{unrouted.Count} đơn giao hôm nay chưa xếp chuyến", "Xếp chuyến theo ca (Lập chuyến / kéo điểm vào chuyến)",
                unrouted.Count == 0 ? null : unrouted.Min(), true);
            Row("DISPATCH_NO_DRIVER", noDriver.Count, $"{noDriver.Count} chuyến hôm nay chưa có tài xế", "Gán xe / tài xế trước giờ xuất bến", first(noDriver), true);
            Row("DISPATCH_FAILED", failed, $"{failed} điểm giao thất bại – cần giao lại", "Lập chuyến giao lại hoặc ghi lý do không giao lại", null, true);
        }

        /// <summary>"Chờ người khác": yêu cầu mình gửi đang chờ duyệt (đang ở ai, quá hạn).</summary>
        private async Task WaitAsync(MyTaskBoardModel board)
        {
            var sent = (await approvals.GetMySent()).ListData ?? [];
            board.ListWait = [.. sent.Select(s => new MyTaskWaitModel
            {
                Id = s.Id,
                Title = $"{s.Summary?.TypeName ?? ApprovalSummaries.TypeOf(s.BusinessType).TypeName}: {s.Summary?.Title ?? s.RequestNo}",
                Holder = string.Join(" · ", new[] { s.StepCount > 1 ? $"Bước {s.StepNo}/{s.StepCount}" + (string.IsNullOrWhiteSpace(s.StepName) ? string.Empty : " " + s.StepName) : s.StepName, s.HolderNames }.Where(x => !string.IsNullOrWhiteSpace(x))),
                At = s.RequestedAt, DueAt = s.DueAt, IsOverdue = s.IsOverdue, Link = "#/wf-inbox?tab=sent",
            }).OrderByDescending(s => s.IsOverdue).ThenBy(s => s.At)];
        }

        /// <summary>"Tin báo": yêu cầu của mình đã có kết luận trong 24 giờ (kèm lý do từ chối).</summary>
        private async Task NewsAsync(MyTaskBoardModel board, Guid me)
        {
            var db = unitOfWork.DbContext;
            DateTime since = clock.Now.AddHours(-24);
            // XK-1 (D-195 e): bếp xin xuất thêm – kho đã xuất / không xuất (lý do); còn chờ → "Chờ người khác".
            foreach (var r in (await IssueExtraRules.ListAsync(db, db.MaterialIssue.AsNoTracking().Where(i => i.CreatedBy == me && i.IssueDate >= since && i.IssueKind == MaterialIssueKind.Extra), 30)).Where(r => r.IsKitchenRequest))
            {
                string what = $"{MaterialIssueService.ExtraRequestText}: {r.Items}" + (r.BatchNumber is null ? string.Empty : $" (mẻ {r.BatchNumber})");
                if (r.Status == MaterialIssueStatus.Draft)
                {
                    board.ListWait.Add(new MyTaskWaitModel { Id = r.Id, Title = what, Holder = "Kho – " + r.WarehouseName, At = r.RequestedAt, DueAt = r.RequestedAt.AddMinutes(30), IsOverdue = clock.Now > r.RequestedAt.AddMinutes(30), Link = "#/prod-kitchen-today" });
                    continue;
                }
                bool ok = r.Status == MaterialIssueStatus.Issued;
                board.ListNews.Add(new MyTaskNewsModel
                {
                    Title = ok ? $"Kho đã xuất {r.IssueNumber} – {what}" : $"Kho không xuất – {what}",
                    Detail = ok ? null : r.RejectReason is null ? null : "Lý do: " + Short(r.RejectReason, 160),
                    At = r.DoneAt ?? r.RequestedAt, Tone = ok ? "ok" : "bad", Link = "#/prod-kitchen-today",
                });
            }
            var rows = await db.ApprovalRequest.AsNoTracking()
                .Where(a => !a.IsDeleted && a.RequestedBy == me && a.CompletedAt != null && a.CompletedAt >= since
                    && (a.RequestStatus == ApprovalRequestService.Approved || a.RequestStatus == ApprovalRequestService.Rejected))
                .Select(a => new { a.Id, a.RequestNo, a.BusinessType, a.BusinessId, a.RequestStatus, a.CompletedAt }).ToListAsync();
            var ids = rows.Select(r => r.Id).ToList();
            var decisions = ids.Count == 0 ? [] : await db.ApprovalDecision.AsNoTracking()
                .Where(d => ids.Contains(d.ApprovalRequestId) && !d.IsDeleted && (d.DecisionCode == "APPROVE" || d.DecisionCode == "REJECT"))
                .OrderByDescending(d => d.DecidedAt).Select(d => new { d.ApprovalRequestId, d.DecidedBy, d.Comment }).ToListAsync();
            var names = await CommonAccess.UserNamesAsync(db, decisions.Select(d => (Guid?)d.DecidedBy));
            foreach (var r in rows.OrderByDescending(r => r.CompletedAt))
            {
                bool ok = r.RequestStatus == ApprovalRequestService.Approved;
                var last = decisions.FirstOrDefault(d => d.ApprovalRequestId == r.Id);
                string by = last?.DecidedBy is { } u ? names.GetValueOrDefault(u) ?? string.Empty : string.Empty;
                string typeName = ApprovalSummaries.TypeOf(r.BusinessType).TypeName;
                string doc = await approvals.DescribeAsync(r.BusinessType, r.BusinessId) is { Length: > 0 } d ? (d.StartsWith(typeName, StringComparison.OrdinalIgnoreCase) ? d : typeName + " " + d) : typeName + " " + r.RequestNo;
                board.ListNews.Add(new MyTaskNewsModel
                {
                    Title = $"{doc} {(ok ? "đã được duyệt" : "bị từ chối")}" + (by.Length > 0 ? " – " + by : string.Empty),
                    Detail = !ok && !string.IsNullOrWhiteSpace(last?.Comment) ? "Lý do: " + Short(last!.Comment, 160) : null,
                    At = r.CompletedAt!.Value, Tone = ok ? "ok" : "bad", Link = "#/wf-inbox?tab=sent",
                });
            }
        }

        private static string? Short(string? s, int max) => string.IsNullOrWhiteSpace(s) ? s : s.Length <= max ? s : s[..(max - 1)] + "…";
    }
}
