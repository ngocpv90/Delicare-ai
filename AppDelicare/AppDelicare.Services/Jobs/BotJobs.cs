using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Jobs
{
    /// <summary>
    /// BOT-2.2 (BOT_TELEGRAM §5.2): 16:00 – người có đơn nghỉ ĐÃ DUYỆT bắt đầu ngày mai mà còn việc chờ CHÍNH MÌNH duyệt → nhắc "Anh/chị nghỉ từ … còn N việc chờ duyệt".
    /// Người ↔ tài khoản qua định danh bot (UserId + EmployeeId). Ủy quyền duyệt thật = quy định nghiệp vụ, chưa làm (chờ BA).
    /// </summary>
    public sealed class LeaveHandoverJob(IUnitOfWork unitOfWork, ICurrentActor currentActor, IApprovalRequestService approvals, INotificationService notifications) : IScheduledJob
    {
        public string Code => "LeaveHandover";
        public string Name => "Nhắc người duyệt trước ngày nghỉ";
        public string Description => "16:00 – người có đơn nghỉ đã duyệt từ ngày mai mà còn việc chờ mình duyệt → nhắc qua bot.";
        public string DefaultAt => "16:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            var db = unitOfWork.DbContext;
            DateTime tomorrow = now.Date.AddDays(1);
            var leaves = await db.LeaveRequest.AsNoTracking()
                .Where(l => !l.IsDeleted && l.RequestStatus == LeaveRequestStatus.Approved && l.FromDate >= tomorrow && l.FromDate < tomorrow.AddDays(1))
                .Select(l => new { l.Id, l.EmployeeId, l.FromDate, l.ToDate }).ToListAsync(cancellationToken);
            int sent = 0;
            foreach (var leave in leaves)
            {
                var users = await db.UserExternalIdentity.AsNoTracking().Where(i => !i.IsDeleted && i.EmployeeId == leave.EmployeeId && i.UserId != null)
                    .Select(i => i.UserId!.Value).Distinct().ToListAsync(cancellationToken);
                foreach (Guid user in users)
                {
                    int pending;
                    using (currentActor.BeginScope(ActorInfo.ForUser(user)))
                    {
                        pending = ((await approvals.GetMyPending(null, explicitOnly: true)).ListData ?? []).Count;
                    }
                    if (pending == 0)
                    {
                        continue;
                    }
                    sent += await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
                    {
                        Template = NotificationCatalog.LeaveHandover, UserIds = [user],
                        Data = new { title = $"Bạn nghỉ từ {leave.FromDate:dd/MM} đến {leave.ToDate:dd/MM}", detail = $"Còn {pending} việc chờ bạn duyệt – xử lý trước khi nghỉ hoặc báo cấp trên." },
                        Buttons = new[] { new NotificationButton("⏳ Chờ tôi duyệt", "sc:run:approvals") },
                        IdempotencyKey = $"{NotificationCatalog.LeaveHandover}:{leave.Id:N}",
                    });
                }
            }
            return new JobOutcome(JobRunStatus.Succeeded, sent, tomorrow, $"Nhắc {sent} người duyệt sắp nghỉ");
        }
    }

    /// <summary>
    /// BOT-2.1 (BOT_TELEGRAM §1.1 – Thẻ ngày): 07:00 thẻ ghim việc của CHÍNH MÌNH. KD-1.8 (D-165 m): mở cho <b>mọi người có việc</b> (không chỉ người có Bảng điều hành):
    /// nội dung từ nguồn việc "Việc của tôi" (<see cref="IMyTaskService.BuildFor"/>) + việc chờ mình duyệt (GetMyPending explicitOnly). Người có mục #/dash-exec
    /// (đã liên kết bot DH) nhận thêm cảnh báo đang mở (chuông) + số liệu chính hôm nay + nút bot DH như cũ. Người khác: bot DH nếu đã liên kết, không thì bot nhà (VH);
    /// không có việc nào → không gửi. Chống trùng theo ngày + người.
    /// </summary>
    public sealed class DayCardJob(IUnitOfWork unitOfWork, ICurrentActor currentActor, IApprovalRequestService approvals, ICommonService common,
        IDashboardService dashboard, INotificationService notifications, IMyTaskService myTasks) : IScheduledJob
    {
        public string Code => "DayCard";
        public string Name => "Thẻ ngày (việc của tôi)";
        public string Description => "07:00 – gửi Thẻ ngày (ghim) cho mọi người có việc: việc của tôi, việc chờ tôi duyệt; quản lý có Bảng điều hành nhận thêm cảnh báo đang mở + số liệu chính hôm nay.";
        public string DefaultAt => "07:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            var db = unitOfWork.DbContext;
            var bots = await RecipientResolver.ActiveBotsAsync(db, cancellationToken);
            bool hasDh = bots.TryGetValue(MessagingCode.BotDieuHanh, out Guid dh);
            bool hasVh = bots.TryGetValue(MessagingCode.BotVanHanh, out Guid vh);
            if (!hasDh && !hasVh)
            {
                return new JobOutcome(JobRunStatus.Skipped, 0, now.Date, "Bot Điều hành / Vận hành chưa bật");
            }
            var managers = (await RecipientResolver.UsersWithMenuAsync(db, "#/dash-exec", cancellationToken)).ToHashSet();
            var linked = await db.UserExternalIdentity.AsNoTracking()
                .Where(i => !i.IsDeleted && (i.IntegrationChannelId == dh || i.IntegrationChannelId == vh) && i.UserId != null && i.IdentityStatus == MessagingCode.Identity.Active)
                .Select(i => new { UserId = i.UserId!.Value, i.IntegrationChannelId }).ToListAsync(cancellationToken);
            var onDh = linked.Where(i => hasDh && i.IntegrationChannelId == dh).Select(i => i.UserId).ToHashSet();
            var users = linked.Select(i => i.UserId).Distinct().ToList();
            var kpi = managers.Overlaps(onDh) ? (await dashboard.GetExecutive(now.Date, null, null)).Data?.Kpi : null;
            int sent = 0, candidates = 0;
            foreach (Guid user in users)
            {
                bool manager = managers.Contains(user) && onDh.Contains(user);
                var lines = new List<string>();
                int work;
                using (currentActor.BeginScope(ActorInfo.ForUser(user)))
                {
                    var pending = await approvals.GetMyPending(null, explicitOnly: true);
                    var list = pending.ListData ?? [];
                    var board = await myTasks.BuildFor(user);
                    // Việc duyệt đã có ở dòng ⏳ – không lặp lại thẻ duyệt của nguồn việc.
                    var tasks = board.ListTask.Where(t => t.ActionCode != "APPROVE").ToList();
                    work = list.Count + tasks.Count;
                    if (work == 0 && !manager)
                    {
                        continue;
                    }
                    lines.Add(list.Count == 0 ? "⏳ Không có việc chờ bạn duyệt" : $"⏳ Chờ bạn duyệt: {list.Count}" + (list.Count(p => p.IsOverdue) is > 0 and var od ? $" ({od} quá hạn)" : string.Empty));
                    if (tasks.Count > 0)
                    {
                        lines.Add($"📋 Việc của tôi: {tasks.Count}");
                        lines.AddRange(tasks.Take(6).Select(t => "• " + (string.IsNullOrEmpty(t.CustomerName) || t.Title.Contains(t.CustomerName) ? t.Title : $"{t.CustomerName}: {t.Title}")));
                        if (tasks.Count > 6)
                        {
                            lines.Add($"… và {tasks.Count - 6} việc khác – mở Việc của tôi trên web");
                        }
                    }
                    if (manager)
                    {
                        foreach (var a in ((await common.GetAlerts(null)).ListData ?? []).Take(6))
                        {
                            lines.Add($"{(a.Severity is "High" or "Critical" ? "🔴" : "🟡")} {a.Title}: {a.Count}");
                        }
                    }
                }
                candidates++;
                if (manager && kpi != null)
                {
                    lines.Add($"🍱 Hôm nay: {kpi.PlannedMeals:#,0} suất · {kpi.Orders.Total} đơn · {kpi.Delivery.Total} điểm giao · {kpi.Staffing.Assigned} người có ca");
                }
                sent += await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
                {
                    Template = NotificationCatalog.DayCard, UserIds = [user], BotCode = onDh.Contains(user) ? MessagingCode.BotDieuHanh : MessagingCode.BotVanHanh,
                    Data = new { title = $"☀️ Thẻ ngày {now:dd/MM}", lines },
                    Buttons = manager ? new[] { new NotificationButton("📊 Tổng quan", "sc:run:dh_overview"), new NotificationButton("⏳ Chờ tôi duyệt", "sc:run:approvals"), new NotificationButton("🚨 Việc đang mở", "sc:run:dh_open") } : null,
                    IdempotencyKey = $"{NotificationCatalog.DayCard}:{now:yyyyMMdd}:{user:N}", CorrelationId = $"DAYCARD:{now:yyyyMMdd}",
                });
            }
            return new JobOutcome(JobRunStatus.Succeeded, sent, now.Date, $"Thẻ ngày: {sent} / {candidates} người có việc");
        }
    }

    /// <summary>
    /// BOT-2.3 (BOT_TELEGRAM §3.3, §5.1 MORNING_BRIEF): 07:00 – bản tin sáng ⚪ cho người có mục Bảng điều hành (#/dash-exec), bot DH:
    /// kết quả hôm qua (giao, sản xuất, QC, phản ánh) + kế hoạch hôm nay (suất, đơn, điểm giao, người có ca). Số liệu = Dashboard/GetExecutive (như web).
    /// Khác Thẻ ngày (ghim, việc của riêng người đó): bản tin là số liệu chung công ty. Chống trùng theo ngày.
    /// </summary>
    public sealed class MorningBriefJob(IUnitOfWork unitOfWork, IDashboardService dashboard, INotificationService notifications, AppDelicare.Services.Implement.Agent.IAgentBriefingService briefing) : IScheduledJob
    {
        public string Code => "MorningBrief";
        public string Name => "Bản tin sáng (bot Điều hành)";
        public string Description => "07:00 – kết quả hôm qua + kế hoạch hôm nay cho người có mục Bảng điều hành (bot DH).";
        public string DefaultAt => "07:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            // AI-25.4 (D-143): ban-tin.yaml có bản tin "sang-bgd" → job BriefingMorningBod gửi thay (dựng bằng mẫu, theo quyền từng người); job này giữ làm dự phòng khi tệp thiếu.
            if (briefing.Active("sang-bgd"))
            {
                return new JobOutcome(JobRunStatus.Skipped, 0, now.Date, "Thay bằng bản tin mẫu BriefingMorningBod (AI-25.4)");
            }
            DateTime today = now.Date, yesterday = today.AddDays(-1);
            var y = (await dashboard.GetExecutive(yesterday, null, null)).Data?.Kpi;
            var t = (await dashboard.GetExecutive(today, null, null)).Data?.Kpi;
            var lines = new List<string>();
            if (y != null)
            {
                lines.Add($"📅 Hôm qua {yesterday:dd/MM}:");
                lines.AddRange(BotReports.Result(y));
            }
            if (t != null)
            {
                lines.Add($"☀️ Hôm nay {today:dd/MM}:");
                lines.Add(BotReports.Plan(t));
            }
            int sent = await BusinessNotifier.ToMenusAsync(notifications, unitOfWork.DbContext, NotificationCatalog.MorningBrief, [BotReports.ExecutiveMenu],
                new { title = $"Bản tin sáng {today:dd/MM}", lines }, $"{NotificationCatalog.MorningBrief}:{today:yyyyMMdd}",
                buttons: [new NotificationButton("📊 Tổng quan", "sc:run:dh_overview"), new NotificationButton("🚨 Việc đang mở", "sc:run:dh_open")],
                botCode: MessagingCode.BotDieuHanh);
            return new JobOutcome(JobRunStatus.Succeeded, sent, today, $"Bản tin sáng: {sent} tin");
        }
    }

    /// <summary>BOT-2.3 (§5.1 DAILY_REPORT): 17:00 – báo cáo cuối ngày ⚪ (kết quả hôm nay tới giờ chạy + đơn ngày mai), cùng người nhận với bản tin sáng.</summary>
    public sealed class DailyReportJob(IUnitOfWork unitOfWork, IDashboardService dashboard, INotificationService notifications, AppDelicare.Services.Implement.Agent.IAgentBriefingService briefing) : IScheduledJob
    {
        public string Code => "DailyReport";
        public string Name => "Báo cáo cuối ngày (bot Điều hành)";
        public string Description => "17:00 – kết quả hôm nay (giao, sản xuất, QC, nhân sự, phản ánh) + đơn ngày mai cho người có mục Bảng điều hành (bot DH).";
        public string DefaultAt => "17:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            // AI-25.4 (D-143): ban-tin.yaml có bản tin "chieu-bgd" → job BriefingEveningBod gửi thay (dựng bằng mẫu, theo quyền từng người); job này giữ làm dự phòng khi tệp thiếu.
            if (briefing.Active("chieu-bgd"))
            {
                return new JobOutcome(JobRunStatus.Skipped, 0, now.Date, "Thay bằng bản tin mẫu BriefingEveningBod (AI-25.4)");
            }
            DateTime today = now.Date, tomorrow = today.AddDays(1);
            var t = (await dashboard.GetExecutive(today, null, null)).Data?.Kpi;
            var n = (await dashboard.GetExecutive(tomorrow, null, null)).Data?.Kpi;
            var lines = new List<string>();
            if (t != null)
            {
                lines.AddRange(BotReports.Result(t));
                lines.Add($"👥 Nhân sự: {t.Staffing.CheckedIn}/{t.Staffing.Assigned} người đã vào ca");
            }
            if (n != null)
            {
                lines.Add($"🗓 Ngày mai {tomorrow:dd/MM}: {n.Orders.Total} đơn · {n.PlannedMeals:#,0} suất");
            }
            int sent = await BusinessNotifier.ToMenusAsync(notifications, unitOfWork.DbContext, NotificationCatalog.DailyReport, [BotReports.ExecutiveMenu],
                new { title = $"Báo cáo cuối ngày {today:dd/MM}", lines }, $"{NotificationCatalog.DailyReport}:{today:yyyyMMdd}",
                buttons: [new NotificationButton("📊 Tổng quan", "sc:run:dh_overview"), new NotificationButton("🎯 KPI", "sc:run:dh_kpi")],
                botCode: MessagingCode.BotDieuHanh);
            return new JobOutcome(JobRunStatus.Succeeded, sent, today, $"Báo cáo cuối ngày: {sent} tin");
        }
    }

    /// <summary>
    /// BOT-3.3 (D-72, BOT_TELEGRAM §3.3 "báo cáo tuần / tháng"): 07:30 – thứ Hai gửi báo cáo TUẦN trước (KPI trung bình 7 ngày so mục tiêu, KpiSnapshot/GetDaily),
    /// ngày 1 gửi báo cáo THÁNG trước (KpiSnapshot/GetMonthly) ⚪ cho người có mục Bảng điều hành, bot DH. Ngày khác: không gửi. Chống trùng theo kỳ.
    /// </summary>
    public sealed class PeriodReportJob(IUnitOfWork unitOfWork, IKpiSnapshotService kpi, INotificationService notifications) : IScheduledJob
    {
        public string Code => "PeriodReport";
        public string Name => "Báo cáo tuần / tháng (bot Điều hành)";
        public string Description => "07:30 – thứ Hai: KPI tuần trước; ngày 1: KPI tháng trước – cho người có mục Bảng điều hành (bot DH).";
        public string DefaultAt => "07:30";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            DateTime today = now.Date;
            int sent = 0;
            var notes = new List<string>();
            if (today.DayOfWeek == DayOfWeek.Monday)
            {
                DateTime from = today.AddDays(-7), to = today.AddDays(-1);
                var d = (await kpi.GetDaily(new AppDelicare.Model.Request.Custom.KpiDailyRequest { From = from, To = to })).Data;
                var lines = Lines(d, weekly: true);
                sent += await SendAsync($"Báo cáo tuần {from:dd/MM}–{to:dd/MM}", lines, $"{NotificationCatalog.PeriodReport}:W:{from:yyyyMMdd}");
                notes.Add("tuần");
            }
            if (today.Day == 1)
            {
                DateTime month = today.AddMonths(-1);
                string key = month.ToString("yyyy-MM");
                var d = (await kpi.GetMonthly(new AppDelicare.Model.Request.Custom.KpiMonthlyRequest { FromMonth = key, ToMonth = key })).Data;
                sent += await SendAsync($"Báo cáo tháng {month:MM/yyyy}", Lines(d, weekly: false), $"{NotificationCatalog.PeriodReport}:M:{month:yyyyMM}");
                notes.Add("tháng");
            }
            return new JobOutcome(JobRunStatus.Succeeded, sent, today, notes.Count == 0 ? "Hôm nay không phải kỳ báo cáo (thứ Hai / ngày 1)" : $"Báo cáo {string.Join(" + ", notes)}: {sent} tin");
        }

        /// <summary>Mỗi chỉ tiêu 1 dòng: tuần = trung bình các ngày có số liệu; tháng = giá trị tháng. ✅ đạt / ⚠️ chưa đạt theo hướng mục tiêu.</summary>
        public static List<string> Lines(KpiDashboardModel? d, bool weekly)
        {
            var lines = new List<string>();
            foreach (var m in d?.Metrics ?? [])
            {
                var values = m.Series.Where(p => p.Value != null).Select(p => p.Value!.Value).ToList();
                decimal? value = weekly ? (values.Count > 0 ? Math.Round(values.Average(), 2) : null) : m.Latest?.Value ?? (values.Count > 0 ? values.Last() : null);
                decimal? target = m.Latest?.Target ?? m.Definition.TargetValue;
                bool? met = value == null || target == null ? null
                    : string.Equals(m.Definition.TargetDirection, "LOWER", StringComparison.OrdinalIgnoreCase) ? value <= target : value >= target;
                string icon = met switch { true => "✅", false => "⚠️", _ => "•" };
                lines.Add($"{icon} {m.Definition.MetricName ?? m.Definition.MetricCode}: {(value == null ? "chưa có" : value.Value.ToString("#,0.##"))}"
                    + (target == null ? string.Empty : $" / mục tiêu {target.Value:#,0.##}") + (m.Definition.UnitCode is { } u ? " " + u : string.Empty));
            }
            if (lines.Count == 0)
            {
                lines.Add("Chưa có số liệu KPI cho kỳ này (job KPI chưa chạy hoặc chưa khai báo chỉ tiêu).");
            }
            return lines;
        }

        private Task<int> SendAsync(string title, List<string> lines, string key)
            => BusinessNotifier.ToMenusAsync(notifications, unitOfWork.DbContext, NotificationCatalog.PeriodReport, [BotReports.ExecutiveMenu],
                new { title, lines }, key, buttons: [new NotificationButton("🎯 KPI", "sc:run:dh_kpi"), new NotificationButton("📅 Chỉ số tháng", "sc:run:dh_kpi_month")],
                botCode: MessagingCode.BotDieuHanh);
    }

    /// <summary>
    /// BOT-2.3 (ROADMAP IngredientsTonight): 21:00 (sau MRP 20:30) – nhân viên kho nhận tóm tắt nguyên liệu cho sản xuất ngày mai: số nguyên liệu cần, còn phải mua
    /// (MaterialRequirement.PurchaseQuantity &gt; 0) và số PO hẹn giao ngày mai – để chuẩn bị xuất kho / nhận hàng sáng sớm. Chưa có kế hoạch ngày mai → không gửi.
    /// </summary>
    public sealed class IngredientsTonightJob(IUnitOfWork unitOfWork, INotificationService notifications) : IScheduledJob
    {
        public string Code => "IngredientsTonight";
        public string Name => "Nguyên liệu cho ngày mai (nhân viên kho)";
        public string Description => "21:00 – nguyên liệu cho lệnh sản xuất ngày mai: chưa giữ đủ (cùng số màn Kế hoạch SX), vẫn thiếu sau giờ chốt NCC (cùng số Mua hàng), PO hẹn giao → nhân viên kho qua bot.";
        public string DefaultAt => "21:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            var db = unitOfWork.DbContext;
            DateTime tomorrow = now.Date.AddDays(1);
            var plans = await db.ProductionPlan.AsNoTracking().Where(p => !p.IsDeleted && p.ProductionDate >= tomorrow && p.ProductionDate < tomorrow.AddDays(1))
                .Select(p => p.Id).ToListAsync(cancellationToken);
            if (plans.Count == 0)
            {
                return new JobOutcome(JobRunStatus.Skipped, 0, tomorrow, "Chưa có kế hoạch sản xuất ngày mai");
            }
            var pos = await db.PurchaseOrder.AsNoTracking()
                .Where(p => !p.IsDeleted && (p.Status == PurchaseOrderStatus.Approved || p.Status == PurchaseOrderStatus.Sent || p.Status == PurchaseOrderStatus.PartiallyReceived)
                            && (p.ExpectedDeliveryDate ?? p.ExpectedDate) >= tomorrow && (p.ExpectedDeliveryDate ?? p.ExpectedDate) < tomorrow.AddDays(1))
                .CountAsync(cancellationToken);
            var precision = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.DecimalPrecision, cancellationToken);
            var lines = new List<string>();
            int need, shortCount;
            // PLAN3-E06-1 (UAT-FULL-3): kế hoạch tự phát hành lúc chốt → MRP "Skipped", MaterialRequirement rỗng → trước đây báo "Cần 0 · ✅ Đủ" sai.
            // Đã có lệnh SX → cùng nguồn màn Kế hoạch SX (giữ chỗ của lệnh đã ra: ReservationRules.ModelsAsync); chưa có lệnh (kế hoạch Nháp) → MRP như cũ.
            var orderIds = await db.ProductionOrder.AsNoTracking()
                .Where(o => !o.IsDeleted && plans.Contains(o.ProductionPlanId) && o.Status != ProductionOrderStatus.Cancelled
                            && o.Status != ProductionOrderStatus.Closed && o.Status != ProductionOrderStatus.Completed)
                .Select(o => o.Id).ToListAsync(cancellationToken);
            if (orderIds.Count != 0)
            {
                var res = await AppDelicare.Services.Implement.ReservationRules.ModelsAsync(db, orderIds);
                var byIng = res.GroupBy(r => (r.IngredientId, r.UnitId)).Select(g => new
                {
                    Name = g.First().IngredientName, Unit = g.First().UnitName, Short = Qty(g.Sum(r => r.ShortQuantity), precision.GetValueOrDefault(g.Key.UnitId)),
                }).ToList();
                var shortage = byIng.Where(x => x.Short > 0).OrderByDescending(x => x.Short).ToList();
                need = byIng.Select(x => x.Name).Distinct().Count();
                shortCount = shortage.Count;
                lines.Add($"🥬 Cần {need} nguyên liệu cho {orderIds.Count} lệnh sản xuất đã ra");
                lines.Add(shortage.Count == 0 ? "✅ Đã giữ đủ nguyên liệu từ tồn kho" : $"⚠️ Chưa giữ đủ {shortage.Count} nguyên liệu (cùng số màn Kế hoạch sản xuất):");
                lines.AddRange(shortage.Take(10).Select(x => $"• {x.Name}: còn thiếu {Vn(x.Short)} {x.Unit}"));
            }
            else
            {
                var items = await (from m in db.MaterialRequirement.AsNoTracking()
                                   join i in db.Ingredient.AsNoTracking() on m.IngredientId equals i.Id
                                   join u in db.UnitMeasure.AsNoTracking() on m.UnitId equals u.Id into uu
                                   from u in uu.DefaultIfEmpty()
                                   where !m.IsDeleted && plans.Contains(m.ProductionPlanId)
                                   select new { i.Name, Unit = u != null ? (u.Symbol ?? u.Name) : null, m.UnitId, m.RequiredQuantity, m.PurchaseQuantity })
                                  .ToListAsync(cancellationToken);
                var shortage = items.Where(i => i.PurchaseQuantity > 0).OrderByDescending(i => i.PurchaseQuantity).ToList();
                need = items.Select(i => i.Name).Distinct().Count();
                shortCount = shortage.Count;
                lines.Add(need == 0 ? "🥬 Kế hoạch chưa ra lệnh, chưa tính nhu cầu nguyên liệu – xem màn Kế hoạch sản xuất" : $"🥬 Cần {need} nguyên liệu (kế hoạch chưa ra lệnh – theo MRP)");
                if (need != 0)
                {
                    lines.Add(shortage.Count == 0 ? "✅ Đủ nguyên liệu (theo MRP)" : $"⚠️ Còn thiếu {shortage.Count} nguyên liệu:");
                    lines.AddRange(shortage.Take(10).Select(i => $"• {i.Name}: thiếu {Vn(Qty(i.PurchaseQuantity, i.UnitId is { } uid ? precision.GetValueOrDefault(uid) : null))} {i.Unit}"));
                }
            }
            // Cùng số thẻ "thiếu … sau giờ chốt NCC" ở Việc của tôi (Mua hàng): đã tính cả hàng NCC sẽ giao.
            var late = (await AppDelicare.Services.Implement.PurchasePlan.PurchasePlanRunLog.TodayAsync(db, now.Date)).Late.Where(x => x.Date.Date == tomorrow).ToList();
            if (late.Count != 0)
            {
                lines.Add($"🛒 Vẫn thiếu {late.Count} nguyên liệu sau giờ chốt NCC (đã tính hàng NCC sẽ giao): "
                    + string.Join(", ", late.OrderByDescending(x => x.Quantity).Take(5).Select(x => $"{x.IngredientName} {Vn(x.Quantity)} {x.UnitName}")));
            }
            lines.Add($"🧾 {pos} đơn mua hẹn giao ngày mai");
            int sent = await BusinessNotifier.ToMenusAsync(notifications, db, NotificationCatalog.IngredientsTonight, ["#/scm-issue", "#/scm-purchase"],
                new { title = $"Sản xuất ngày {tomorrow:dd/MM}", lines }, $"{NotificationCatalog.IngredientsTonight}:{tomorrow:yyyyMMdd}", requireAdd: true);
            return new JobOutcome(JobRunStatus.Succeeded, sent, tomorrow, $"{need} nguyên liệu, chưa giữ đủ / thiếu {shortCount}, sau giờ chốt NCC thiếu {late.Count}, {sent} tin");
        }

        /// <summary>PLAN3-E06-1: đơn vị đếm (DecimalPrecision = 0) làm tròn lên – "Nem rán 199,46 Cái" → 200.</summary>
        private static decimal Qty(decimal q, int? decimals) => decimals == 0 ? Math.Ceiling(q) : Math.Round(q, Math.Clamp(decimals ?? 2, 0, 3));

        private static string Vn(decimal q) => q.ToString("#,##0.###", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));
    }

    /// <summary>
    /// KHO-2.4 (D-164 i): quét dưới tồn tối thiểu hằng ngày (bổ sung cho lần báo ngay sau ghi sổ xuất kho) – mỗi nguyên liệu vừa tụt dưới mức, chưa có đơn mua chờ về,
    /// báo 1 lần cho nhóm <c>Inventory:MinStockAlertGroups</c> (MinStockRules.NotifyNewAsync – chống trùng, chạy lại không gửi lại).
    /// </summary>
    public sealed class MinStockAlertJob(IUnitOfWork unitOfWork, INotificationService notifications, Microsoft.Extensions.Options.IOptions<AppDelicare.Model.Option.BusinessRulesOptions> rules) : IScheduledJob
    {
        public string Code => "MinStockAlert";
        public string Name => "Báo nguyên liệu dưới tồn tối thiểu";
        public string Description => "Nguyên liệu (Kho + kho bảo quản chưa nấu) vừa dưới tồn tối thiểu, chưa đặt mua → báo 1 lần cho Kho / Mua hàng / Kinh doanh qua bot.";
        public string DefaultAt => "05:20";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            int sent = await AppDelicare.Services.Implement.MinStockRules.NotifyNewAsync(unitOfWork.DbContext, notifications, rules.Value.Inventory.MinStockAlertGroups, cancellationToken, rules.Value, now.Date);
            return new JobOutcome(JobRunStatus.Succeeded, sent, now.Date, $"{sent} nguyên liệu mới dưới tối thiểu đã báo");
        }
    }

    /// <summary>
    /// SCB-2.2 (D-164 d, g): lô ở kho bảo quản quá hạn giữ → báo 1 lần / lô cho nhóm <c>KitchenStore:AlertGroups</c> (Nhân viên kho bảo quản + bếp) qua bot Vận hành.
    /// Không tự hủy (hủy đi qua Đề xuất hủy có duyệt); màn Kho bảo quản hôm nay + Việc của tôi hiện quá hạn ngay, job chỉ nhắc. Chạy lại không gửi trùng.
    /// </summary>
    public sealed class KitchenHoldAlertJob(IKitchenStoreService kitchenStore) : IScheduledJob
    {
        public string Code => "KitchenHoldAlert";
        public string Name => "Báo hàng quá hạn giữ ở kho bảo quản";
        public string Description => "Lô kho bảo quản quá hạn giữ (còn tồn) → báo 1 lần cho Nhân viên kho bảo quản và bếp qua bot – đề xuất hủy ở màn Kho bảo quản hôm nay.";
        public string DefaultAt => "13:30";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            int sent = await kitchenStore.NotifyOverdueAsync(cancellationToken);
            return new JobOutcome(JobRunStatus.Succeeded, sent, now.Date, $"{sent} lô quá hạn giữ đã báo");
        }
    }

    /// <summary>
    /// SCB-4.2 (D-162 d): hằng sáng báo hao hụt ngoài dải của hôm qua (sơ chế + giao thiếu – WasteReportService, dải theo chuẩn đã duyệt / trung vị ± K × MAD)
    /// cho nhóm <c>Waste:AlertGroups</c> qua bot Vận hành – 1 tin / ngày (khóa WASTEALERT:yyyyMMdd), chạy lại không gửi trùng. Không có cảnh báo → không gửi.
    /// </summary>
    public sealed class WasteAlertDailyJob(IUnitOfWork unitOfWork, IWasteReportService waste, INotificationService notifications,
        Microsoft.Extensions.Options.IOptions<AppDelicare.Model.Option.BusinessRulesOptions> rules,
        Microsoft.Extensions.Options.IOptionsMonitor<AppDelicare.Model.Option.AgentOptions> agent) : IScheduledJob
    {
        private const int MaxLines = 10;
        /// <summary>HHN-1 (D-203 m): tin dẫn tới Tổng quan › Bất thường cần xử lý.</summary>
        public const string Link = "#/dash-waste?tab=ov";

        public string Code => "WasteAlertDaily";
        public string Name => "Báo hao hụt ngoài dải hôm qua";
        public string Description => "Phiếu sơ chế / phiếu nhập hôm qua có hao hụt ngoài dải chuẩn → 1 tin cho Mua hàng và bếp qua bot; chi tiết ở màn Hao hụt & nhà cung cấp.";
        public string DefaultAt => "07:30";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            DateTime day = now.Date.AddDays(-1);
            var alerts = await waste.AlertsOnAsync(day);
            if (alerts.Count == 0)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, day, "Không có hao hụt ngoài dải");
            }
            var users = await RecipientResolver.UsersInGroupsAsync(unitOfWork.DbContext, rules.Value.Waste.AlertGroups ?? [], cancellationToken);
            if (users.Count == 0)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, day, "Không có người nhận");
            }
            var vi = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
            var lines = alerts.Take(MaxLines).Select(a => $"• {a.StageName} – {a.IngredientName}{(string.IsNullOrEmpty(a.SupplierName) ? string.Empty : " (" + a.SupplierName + ")")}: "
                + $"{(a.Value ?? 0m).ToString("0.#", vi)}% – {a.Basis} – {a.DocumentNumber}");
            string text = $"⚠️ Hao hụt ngoài dải ngày {day:dd/MM}: {alerts.Count} phiếu" + Environment.NewLine + string.Join(Environment.NewLine, lines)
                + (alerts.Count > MaxLines ? $"{Environment.NewLine}… và {alerts.Count - MaxLines} phiếu khác" : string.Empty) + Environment.NewLine + "Xem và giao xử lý ở Điều hành › Hao hụt & nhà cung cấp › Tổng quan › Bất thường cần xử lý.";
            string? web = agent.CurrentValue.WebBaseUrl;
            int n = await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
            {
                Template = NotificationCatalog.ManualText, UserIds = users, BotCode = MessagingCode.BotVanHanh, Data = new { text },
                Buttons = string.IsNullOrWhiteSpace(web) ? null : new[] { new NotificationButton("Mở bất thường", Url: web.TrimEnd('/') + "/" + Link) },
                IdempotencyKey = $"WASTEALERT:{day:yyyyMMdd}", CorrelationId = $"wastealert:{day:yyyyMMdd}",
            });
            return new JobOutcome(JobRunStatus.Succeeded, alerts.Count, day, $"{alerts.Count} phiếu ngoài dải – {(n > 0 ? "đã gửi" : "đã gửi trước đó")}");
        }
    }

    /// <summary>BOT-2.3: câu chữ dùng chung cho bản tin / báo cáo (số liệu từ Dashboard/GetExecutive).</summary>
    public static class BotReports
    {
        /// <summary>Người nhận bản tin / báo cáo = người có mục Bảng điều hành (PROPOSED – CEO / COO / PMO / trưởng phòng theo cấp).</summary>
        public const string ExecutiveMenu = "#/dash-exec";

        public static IEnumerable<string> Result(DashboardKpiModel k)
        {
            yield return $"🚚 Giao: {k.Delivery.Delivered}/{k.Delivery.Total} điểm";
            yield return $"🍳 Sản xuất: {(k.ProductionProgress.Percent is { } p ? $"{p:0.#}%" : "–")} ({k.ProductionProgress.DonePortions:#,0}/{k.ProductionProgress.PlannedPortions:#,0} suất, {k.ProductionProgress.BatchCount} mẻ)";
            yield return $"🧪 QC: {k.QcDetail.BatchHold} mẻ giữ · {k.QcDetail.BatchReject} mẻ loại · {k.QcDetail.LotOnHold} lô giữ";
            yield return $"📣 Phản ánh đang mở: {k.OpenComplaints} · 📦 Cảnh báo tồn: {k.StockAlerts}";
        }

        public static string Plan(DashboardKpiModel k)
            => $"🍱 {k.PlannedMeals:#,0} suất · {k.Orders.Total} đơn · {k.Delivery.Total} điểm giao · {k.Staffing.Assigned} người có ca";
    }
}
