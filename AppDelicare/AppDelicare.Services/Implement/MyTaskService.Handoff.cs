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
    /// <item>PACKING (GH-2.1 ②, D-198 j) – Sửa <c>log-packing-order</c>: mỗi ca hôm nay còn món đủ mẻ chưa chia → "Ca …: n món đủ mẻ – chia suất" (gấp khi &lt; 60′ trước chuyến xuất bến sớm nhất của ca).</item>
    /// <item>DRIVER (GH-2.1 ③) – Sửa <c>log-my-trip</c> + tài khoản gắn nhân viên là tài xế chuyến hôm nay: chưa xếp / đã xếp – đo nhiệt độ &amp; xuất bến / đang giao – điểm tiếp theo.</item>
    /// <item>PKG_NORM (GH-2b, KIT3-E18-1) – Sửa <c>log-packaging-norm</c>: ca hôm nay / ngày mai có giao hàng mà loại suất chưa có định mức bao bì đã duyệt (không tính bản đang chờ duyệt) → Định mức bao bì.</item>
    /// <item>RECON (GH-2.1 ⑫) – Sửa <c>crm-reconciliation</c>: điểm đã nhận hàng (có biên bản giao nhận) chưa xác nhận suất phục vụ → Đối soát suất ăn tab Chờ xác nhận.</item>
    /// </list>
    /// "Chờ người khác" = <see cref="IApprovalRequestService.GetMySent"/>; "Tin báo" = yêu cầu của mình đã duyệt / từ chối trong 24 giờ.
    /// </summary>
    public partial class MyTaskService
    {
        public const string SourcePrep = "PREP", SourceApproval = "APPROVAL", SourceComplaint = "COMPLAINT", SourceContract = "CONTRACT", SourceDispatch = "DISPATCH";
        public const string SourceQaReview = "QA_REVIEW", SourceQaHold = "QA_HOLD", SourceQaFix = "QA_FIX", SourceIssueExtra = "ISSUE_EXTRA";
        public const string SourcePacking = "PACKING", SourceDriver = "DRIVER", SourceRecon = "RECON", SourcePackagingNorm = "PKG_NORM";
        /// <summary>GH-2.1 ②: còn ≤ số phút này tới giờ xuất bến sớm nhất của ca → dòng chia suất gấp.</summary>
        public const int PackingUrgentMinutes = 60;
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
            if (permissionService.IsAllowed(perms, "log-packing-order", PermissionAction.Edit))
            {
                await Add(board, SourcePacking, () => PackingAsync(board));
            }
            if (permissionService.IsAllowed(perms, "log-my-trip", PermissionAction.Edit))
            {
                await Add(board, SourceDriver, () => DriverAsync(board, me));
            }
            if (permissionService.IsAllowed(perms, "crm-reconciliation", PermissionAction.Edit))
            {
                await Add(board, SourceRecon, () => ReconAsync(board));
            }
            if (permissionService.IsAllowed(perms, PackagingNormService.ScreenId, PermissionAction.Edit))
            {
                await Add(board, SourcePackagingNorm, () => PackagingNormAsync(board));
            }
        }

        /// <summary>
        /// GH-2b (KIT3-E18-1): loại suất có giao hôm nay / ngày mai mà chưa có định mức bao bì đã duyệt (bản khóa đang dùng) → một dòng "lập &amp; gửi duyệt".
        /// Bản đang chờ duyệt không nhắc (người duyệt thấy ở Phê duyệt). Không có định mức thì đóng gói không lập được phiếu xuất bao bì.
        /// </summary>
        private async Task PackagingNormAsync(MyTaskBoardModel board)
        {
            var db = unitOfWork.DbContext;
            DateTime today = clock.Today, end = today.AddDays(2);
            var shiftIds = await db.DeliveryOrder.AsNoTracking().Where(d => !d.IsDeleted && d.ShiftId != null && d.DeliveryDate >= today && d.DeliveryDate < end
                    && d.Status != DeliveryOrderStatus.Cancelled).Select(d => d.ShiftId!.Value).Distinct().ToListAsync();
            if (shiftIds.Count == 0)
            {
                return;
            }
            var meals = (await db.Shift.AsNoTracking().Where(s => shiftIds.Contains(s.Id)).Select(s => new { s.Code, s.Name }).ToListAsync())
                .Select(s => AccountingVoucherService.MealOfShift(s.Code, s.Name)).Where(m => m != null).Select(m => m!).Distinct().ToList();
            var codes = meals.Select(m => PackagingNormService.DishPrefix + m).ToList();
            var states = await (from r in db.Recipe.AsNoTracking()
                                join d in db.Dish.AsNoTracking() on r.DishId equals d.Id
                                where !r.IsDeleted && !d.IsDeleted && d.Code != null && codes.Contains(d.Code)
                                    && ((r.Status == RecipeStatus.Locked && r.IsActive) || r.Status == RecipeStatus.PendingApproval)
                                select d.Code).Distinct().ToListAsync();
            var missing = meals.Where(m => !states.Contains(PackagingNormService.DishPrefix + m)).ToList();
            if (missing.Count == 0)
            {
                return;
            }
            string labels = string.Join(", ", missing.Select(m => PackagingNormService.Meals.FirstOrDefault(x => x.Code == m).Label?.ToLowerInvariant() ?? m));
            var t = New(SourcePackagingNorm, "PKG_NORM", $"Chưa có định mức bao bì đã duyệt – {labels}", MyTaskUrgency.High);
            t.Description = "Đóng gói không lập được phiếu xuất hộp / khay / túi, kho không trừ tồn bao bì – lập định mức và gửi duyệt";
            t.From = "Đóng gói"; t.ObjectType = "PACKAGING_NORM";
            t.ActionCode = "OPEN"; t.ActionLabel = "Lập định mức"; t.Link = "#/" + PackagingNormService.ScreenId; t.CanAct = true;
            board.ListTask.Add(t);
        }

        /// <summary>GH-2.1 ②: giờ xuất bến sớm nhất của từng ca hôm nay (chuyến chưa xuất bến có đơn giao của ca).</summary>
        private async Task<Dictionary<Guid, DateTime>> FirstStartByShiftAsync(DateTime today)
        {
            var db = unitOfWork.DbContext;
            DateTime tomorrow = today.AddDays(1);
            var rows = await (from d in db.DeliveryOrder.AsNoTracking()
                              join r in db.DeliveryRoute.AsNoTracking() on d.DeliveryRouteId equals r.Id
                              where !d.IsDeleted && !r.IsDeleted && d.ShiftId != null && d.DeliveryDate >= today && d.DeliveryDate < tomorrow && r.PlannedStart != null
                                  && (r.Status == DeliveryRouteStatus.Planned || r.Status == DeliveryRouteStatus.Loading)
                              select new { ShiftId = d.ShiftId!.Value, Start = r.PlannedStart!.Value }).ToListAsync();
            return rows.GroupBy(x => x.ShiftId).ToDictionary(g => g.Key, g => g.Min(x => x.Start));
        }

        private async Task PackingAsync(MyTaskBoardModel board)
        {
            var db = unitOfWork.DbContext;
            DateTime today = clock.Today, now = clock.Now;
            var ready = (await PackingReadiness.CellsAsync(db, prepRules.Value, today)).Where(c => c.Status == "READY").ToList();
            if (ready.Count == 0)
            {
                return;
            }
            var shiftIds = ready.Select(c => c.ShiftId).Distinct().ToList();
            var shifts = await db.Shift.AsNoTracking().Where(s => shiftIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id);
            var firstStart = await FirstStartByShiftAsync(today);
            foreach (var g in ready.GroupBy(c => c.ShiftId).OrderBy(g => shifts.TryGetValue(g.Key, out var s) ? s.StartTime ?? TimeSpan.MaxValue : TimeSpan.MaxValue))
            {
                string shiftName = shifts.TryGetValue(g.Key, out var s) ? s.Name ?? s.Code ?? string.Empty : "Ca";
                int dishes = g.Select(c => c.DishId).Distinct().Count(), points = g.Select(c => c.OrderId).Distinct().Count();
                DateTime? start = firstStart.TryGetValue(g.Key, out var fs) ? fs : null;
                bool urgent = start is { } st && st <= now.AddMinutes(PackingUrgentMinutes);
                var t = New(SourcePacking, "PACKING_READY", $"{shiftName}: {dishes} món đủ mẻ – chia suất", urgent ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                t.Description = $"{points} điểm giao chờ chia" + (start == null ? string.Empty : $" · chuyến xuất bến sớm nhất {start:HH:mm}");
                t.DueAt = start; t.From = "Bếp"; t.ObjectType = "PACKING";
                t.ActionCode = "OPEN"; t.ActionLabel = "Chia suất"; t.Link = $"#/log-packing-order?shift={g.Key}&tab=need"; t.CanAct = true;
                board.ListTask.Add(t);
            }
        }

        private async Task DriverAsync(MyTaskBoardModel board, Guid me)
        {
            var db = unitOfWork.DbContext;
            var employee = await Identity.PersonLink.EmployeeOfUserAsync(db, me);
            if (employee == null)
            {
                return;
            }
            var track = (await routes.Value.GetTrackBoard(clock.Today, employee.Id)).Data;
            foreach (var r in track?.ListRoute ?? [])
            {
                MyTaskModel t;
                if (r.Status == DeliveryRouteStatus.InTransit)
                {
                    var next = r.ListStop.Where(s => s.Status is "PLANNED" or "ARRIVED").OrderBy(s => s.SequenceNo).FirstOrDefault();
                    if (next == null)
                    {
                        // GV-1.4: giao hết suất – thu khay còn lại hoặc bấm Kết thúc chuyến (khay chưa lấy để lượt sau).
                        t = New(SourceDriver, "DRIVER_FINISH", $"Chuyến {r.RouteNo} đã giao hết điểm – thu khay hoặc kết thúc chuyến", MyTaskUrgency.Normal);
                    }
                    else
                    {
                        t = New(SourceDriver, "DRIVER_NEXT", $"Đang giao – điểm tiếp theo: {next.CustomerName}", next.Late ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                        t.Description = string.Join(" · ", new[] { $"Chuyến {r.RouteNo}", next.LocationName, next.WindowEnd == null ? null : $"nhận đến {next.WindowEnd:HH:mm}",
                            next.TraysDue > 0 ? $"thu {ProductionRules.Num(next.TraysDue)} khay" : null }.Where(x => !string.IsNullOrWhiteSpace(x)));
                        t.DueAt = next.WindowEnd;
                    }
                }
                else if (r.Status == DeliveryRouteStatus.Loading)
                {
                    // GV-1.1 (D-213 f): đã xếp mà chưa nhận suất → việc là đếm và nhận suất; nhận rồi → đo nhiệt độ & xuất bến.
                    t = New(SourceDriver, "DRIVER_DEPART", r.Picked ? $"Chuyến {r.RouteNo} đã nhận suất – đo nhiệt độ & xuất bến" : $"Chuyến {r.RouteNo} đã xếp – đếm và nhận suất", MyTaskUrgency.High);
                    t.Description = $"{r.ListStop.Count} điểm" + (r.PlannedStart == null ? string.Empty : $" · xuất bến {r.PlannedStart:HH:mm}");
                    t.DueAt = r.PlannedStart;
                }
                else if (r.Status == DeliveryRouteStatus.Planned)
                {
                    t = New(SourceDriver, "DRIVER_WAIT", $"Chuyến {r.RouteNo} chưa xếp xe – chờ điều phối", MyTaskUrgency.Normal);
                    t.Description = $"{r.ListStop.Count} điểm" + (r.PlannedStart == null ? string.Empty : $" · dự kiến xuất bến {r.PlannedStart:HH:mm}");
                    t.DueAt = r.PlannedStart;
                }
                else
                {
                    continue;
                }
                t.From = "Điều phối"; t.ObjectType = "DELIVERY_ROUTE"; t.ObjectId = r.Id; t.ObjectNo = r.RouteNo;
                t.ActionCode = "OPEN"; t.ActionLabel = "Mở chuyến của tôi"; t.Link = "#/log-my-trip"; t.CanAct = true;
                board.ListTask.Add(t);
            }
        }

        private async Task ReconAsync(MyTaskBoardModel board)
        {
            var db = unitOfWork.DbContext;
            DateTime today = clock.Today, since = today.AddDays(-6), end = today.AddDays(1);
            // Đơn đã giao (có biên bản giao nhận), chưa có đối soát do người xác nhận (đối soát tự lập không tính) – cùng điều kiện tab Chờ xác nhận.
            var rows = await (from o in db.Order.AsNoTracking()
                              where !o.IsDeleted && o.Status == OrderStatus.Delivered && o.MealDate >= since && o.MealDate < end
                                  && db.DeliveryOrder.Any(d => !d.IsDeleted && d.OrderId == o.Id && db.ProofOfDelivery.Any(p => !p.IsDeleted && p.DeliveryOrderId == d.Id))
                                  && !db.OrderReconciliation.Any(r => !r.IsDeleted && r.OrderId == o.Id && (r.Remark == null || r.Remark != ConstantHelper.Message.ReconcileAutoCreatedRemark))
                              select o.MealDate).ToListAsync();
            if (rows.Count == 0)
            {
                return;
            }
            var t = New(SourceRecon, "RECON_CONFIRM", $"{rows.Count} điểm đã nhận hàng – xác nhận suất phục vụ", rows.Any(d => d < today) ? MyTaskUrgency.High : MyTaskUrgency.Normal);
            t.Description = rows.Any(d => d < today) ? $"{rows.Count(d => d < today)} điểm từ ngày trước chưa xác nhận" : "Ghi số suất thực phục vụ / trả lại theo từng điểm";
            t.From = "Giao hàng"; t.ObjectType = "RECONCILIATION";
            t.ActionCode = "OPEN"; t.ActionLabel = "Xác nhận suất"; t.Link = "#/crm-reconciliation?tab=PENDING"; t.CanAct = true;
            board.ListTask.Add(t);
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
                // MENU-SET-2 (D-207 d): chỉ tuần đang "Chờ COO duyệt" (rút lại / trả lại → thẻ tự mất).
                if (w?.MenuId == null || w.WeekState != MenuService.StateSubmitted)
                {
                    continue;
                }
                // KHT (D-228): bật Kế hoạch tuần, thực đơn gửi qua engine 2 cấp → thẻ duyệt đến từ engine (đúng người đang giữ cấp, mở Kế hoạch tuần) – không lặp thẻ.
                if (w.ApprovalRequestId != null)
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
                t.Link = $"#/{MenuWeekScreenId}?week={monday:yyyy-MM-dd}";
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
            // GH-2.1 ⑤ (D-198 j): xếp xe chưa đủ hàng – gấp theo giờ xuất bến → mỗi yêu cầu một dòng có tóm tắt món thiếu, Duyệt / Từ chối tại chỗ.
            foreach (var g in pending.GroupBy(p => (p.ScreenId, p.BusinessType, Key: p.BusinessType == DeliveryRules.LoadShortBusinessType ? p.Id : Guid.Empty)))
            {
                var list = g.OrderBy(p => p.DueAt ?? DateTime.MaxValue).ToList();
                var first = list[0];
                string typeName = first.Summary?.TypeName ?? ApprovalSummaries.TypeOf(first.BusinessType).TypeName ?? "yêu cầu";
                bool urgent = list.Any(p => p.IsOverdue || p.DueSoon);
                string link = "#/wf-inbox" + (string.IsNullOrWhiteSpace(first.ScreenId) ? string.Empty : "?type=" + first.ScreenId);
                // KHT-6 (D-228): thực đơn / kế hoạch tuần → mở Kế hoạch tuần đúng tuần + bước (1 = thực đơn, 4 = duyệt kế hoạch).
                if (first.BusinessType is WeekPlanRules.MenuBusinessType or WeekPlanRules.PlanBusinessType)
                {
                    int step = first.BusinessType == WeekPlanRules.MenuBusinessType ? 1 : 4;
                    var from = list.Count == 1 && first.BusinessId is { } bid
                        ? await unitOfWork.DbContext.Menu.AsNoTracking().Where(m => m.Id == bid).Select(m => m.EffectiveFrom).FirstOrDefaultAsync() : null;
                    link = from is { } f ? $"#/week-plan?week={OrderService.MondayOf(f):yyyy-MM-dd}&step={step}" : "#/week-plan?tab=cho";
                }
                MyTaskModel t;
                if (list.Count == 1)
                {
                    t = New(SourceApproval, "APPROVE_" + (first.BusinessType ?? "OTHER"), $"Duyệt {typeName}: {first.Summary?.Title ?? first.Title ?? first.RequestNo}", urgent ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                    t.Description = string.Join(" · ", new[] { first.Summary?.DocumentNo, first.StepName, first.Summary?.Reason }.Where(s => !string.IsNullOrWhiteSpace(s)));
                    if (first.BusinessType == DeliveryRules.LoadShortBusinessType && first.Summary is { } sum)
                    {
                        var lacks = sum.Lines.Take(3).Select(l => string.Join(": ", l.Cells.Where(c => !string.IsNullOrWhiteSpace(c)))).ToList();
                        t.Description = string.Join(" · ", new[] { sum.MainValue, lacks.Count == 0 ? null : string.Join("; ", lacks) + (sum.LineCount > 3 ? " …" : string.Empty), sum.Reason }
                            .Where(s => !string.IsNullOrWhiteSpace(s)));
                    }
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
                              where !c.IsDeleted && !k.IsDeleted && c.Status == ContractStatus.Active && end != null && end >= today && end < until // KH-TEST-1.1 (T7): bỏ khách đã xóa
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
            void Row(string kind, int n, string title, string detail, DateTime? due, bool urgent, string link = "#/log-route?tab=load", string label = "Mở Giao hàng hôm nay")
            {
                if (n <= 0)
                {
                    return;
                }
                var t = New(SourceDispatch, kind, title, urgent ? MyTaskUrgency.High : MyTaskUrgency.Normal);
                t.Description = detail; t.DueAt = due; t.ObjectType = "DELIVERY";
                t.ActionCode = "OPEN"; t.ActionLabel = label; t.Link = link; t.CanAct = true; // UF2-Y: id màn Giao hàng hôm nay = log-route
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
            // GH-2.1 ④ (D-198 j): tách theo ca – tiêu đề "Ca …:", link mở đúng ca của Giao hàng hôm nay.
            string Prefix(string? shiftName) => string.IsNullOrWhiteSpace(shiftName) ? string.Empty : shiftName + ": ";
            string Link(Guid? shiftId, string tab) => "#/log-route?" + (shiftId == null ? string.Empty : $"shift={shiftId}&") + "tab=" + tab;
            foreach (var g in ready.GroupBy(r => (r.ShiftId, r.ShiftName)).OrderBy(g => first(g.Select(r => r.PlannedStart)) ?? DateTime.MaxValue))
            {
                var list = g.ToList();
                Row("DISPATCH_READY", list.Count, Prefix(g.Key.ShiftName) + (list.Count == 1 ? $"Chuyến {list[0].RouteNo} đủ hàng – xếp lên xe" : $"{list.Count} chuyến đủ hàng – xếp lên xe"),
                    string.Join(", ", list.Take(4).Select(r => r.RouteNo + (r.PlannedStart == null ? string.Empty : $" ({r.PlannedStart:HH:mm})"))), first(list.Select(r => r.PlannedStart)), false, Link(g.Key.ShiftId, "load"));
            }
            foreach (var g in waiting.GroupBy(r => (r.ShiftId, r.ShiftName)).OrderBy(g => first(g.Select(r => r.PlannedStart)) ?? DateTime.MaxValue))
            {
                var list = g.ToList();
                Row("DISPATCH_WAITING", list.Count, Prefix(g.Key.ShiftName) + (list.Count == 1 ? $"Chuyến {list[0].RouteNo} tới giờ xuất bến chưa đủ hàng" : $"{list.Count} chuyến tới giờ xuất bến chưa đủ hàng"),
                    string.Join(", ", list.Take(4).Select(r => $"{r.RouteNo} ({r.PlannedStart:HH:mm}, {r.ListPoint.Count(pt => !pt.Complete)} điểm thiếu món"
                        + (r.LoadApproval == "PENDING" ? ", chờ duyệt xếp" : r.LoadApproval == "APPROVED" ? ", đã duyệt xếp" : string.Empty) + ")")) + " – báo bếp hoặc gửi duyệt xếp xe chưa đủ hàng",
                    first(list.Select(r => r.PlannedStart)), true, Link(g.Key.ShiftId, "load"));
            }
            Row("DISPATCH_MIXED_SHIFT", mixed.Count, mixed.Count == 1 ? $"Chuyến {mixed[0].RouteNo} gộp điểm của nhiều ca – tách theo ca" : $"{mixed.Count} chuyến gộp điểm của nhiều ca – tách theo ca",
                "Mỗi chuyến chỉ giao một ca – kéo điểm sang chuyến đúng ca", first(mixed.Select(r => r.PlannedStart)), true);
            Row("DISPATCH_UNROUTED", unrouted.Count, $"{unrouted.Count} đơn giao hôm nay chưa xếp chuyến", "Xếp chuyến theo ca (Lập chuyến / kéo điểm vào chuyến)",
                unrouted.Count == 0 ? null : unrouted.Min(), true);
            Row("DISPATCH_NO_DRIVER", noDriver.Count, $"{noDriver.Count} chuyến hôm nay chưa có tài xế", "Gán xe / tài xế trước giờ xuất bến", first(noDriver), true);
            Row("DISPATCH_FAILED", failed, $"{failed} điểm giao thất bại – cần giao lại", "Lập chuyến giao lại hoặc ghi lý do không giao lại", null, true, "#/log-route?tab=redo");
            // GH-2.1 ④: khách còn khay quá hạn thu (> ContainerReturnDueDays) – xếp thu ở chuyến tới (cùng điều kiện tin nhắc thu khay).
            DateTime due = today.AddDays(-prepRules.Value.ContainerReturnDueDays);
            // GV-1.3 (D-213 k): đếm theo ĐIỂM GIAO (khách nhiều điểm không gộp); phiếu còn lại sau thu một phần vẫn tính.
            var trayLate = (await (from c in db.ContainerReturn.AsNoTracking()
                                   join d in db.DeliveryOrder.AsNoTracking() on c.DeliveryOrderId equals d.Id into dj
                                   from d in dj.DefaultIfEmpty()
                                   where !c.IsDeleted && c.Status == ContainerReturnStatus.Expected && c.ReturnDate < due && c.ExpectedQuantity > 0
                                   select new { c.CustomerId, Location = d == null ? null : d.CustomerDeliveryLocationId ?? d.DeliveryLocationId }).Distinct().ToListAsync()).Count;
            Row("DISPATCH_TRAY_OVERDUE", trayLate, $"{trayLate} điểm giao quá hạn thu khay", $"Quá {prepRules.Value.ContainerReturnDueDays} ngày chưa thu – giao tài xế lấy khay", null, false,
                "#/log-route?tab=khay", "Mở Khay chờ thu");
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
            // HOME-1.1 (D-200 h): việc mình giao đã được nhận làm / báo xong trong 24 giờ.
            board.ListNews.AddRange(await workTasks.Value.NewsAsync(me));
        }

        private static string? Short(string? s, int max) => string.IsNullOrWhiteSpace(s) ? s : s.Length <= max ? s : s[..(max - 1)] + "…";
    }
}
