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
        public string Description => "16:00 – người có đơn nghỉ đã duyệt từ ngày mai mà còn việc chờ mình duyệt → nhắc qua thông báo web.";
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
    /// BOT-2.3 (ROADMAP IngredientsTonight): 21:00 (sau MRP 20:30) – nhân viên kho nhận tóm tắt nguyên liệu cho sản xuất ngày mai: số nguyên liệu cần, còn phải mua
    /// (MaterialRequirement.PurchaseQuantity &gt; 0) và số PO hẹn giao ngày mai – để chuẩn bị xuất kho / nhận hàng sáng sớm. Chưa có kế hoạch ngày mai → không gửi.
    /// </summary>
    public sealed class IngredientsTonightJob(IUnitOfWork unitOfWork, INotificationService notifications) : IScheduledJob
    {
        public string Code => "IngredientsTonight";
        public string Name => "Nguyên liệu cho ngày mai (nhân viên kho)";
        public string Description => "21:00 – nguyên liệu cho lệnh sản xuất ngày mai: chưa giữ đủ (cùng số màn Kế hoạch SX), vẫn thiếu sau giờ chốt NCC (cùng số Mua hàng), PO hẹn giao → nhân viên kho (thông báo web).";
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
    /// KHO-2.4 (D-164 i): quét dưới ngưỡng an toàn hằng ngày (bổ sung cho lần báo ngay sau ghi sổ xuất kho) – mỗi nguyên liệu vừa tụt dưới mức, chưa có đơn mua chờ về,
    /// báo 1 lần cho nhóm <c>Inventory:MinStockAlertGroups</c> (MinStockRules.NotifyNewAsync – chống trùng, chạy lại không gửi lại).
    /// </summary>
    public sealed class MinStockAlertJob(IUnitOfWork unitOfWork, INotificationService notifications, Microsoft.Extensions.Options.IOptions<AppDelicare.Model.Option.BusinessRulesOptions> rules) : IScheduledJob
    {
        public string Code => "MinStockAlert";
        public string Name => "Báo nguyên liệu dưới ngưỡng an toàn";
        public string Description => "Nguyên liệu (Kho + kho bảo quản chưa nấu) vừa dưới ngưỡng an toàn, chưa đặt mua → báo 1 lần cho Kho / Mua hàng / Kinh doanh (thông báo web).";
        public string DefaultAt => "05:20";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            int sent = await AppDelicare.Services.Implement.MinStockRules.NotifyNewAsync(unitOfWork.DbContext, notifications, rules.Value.Inventory.MinStockAlertGroups, cancellationToken, rules.Value, now.Date);
            return new JobOutcome(JobRunStatus.Succeeded, sent, now.Date, $"{sent} nguyên liệu mới dưới ngưỡng an toàn đã báo");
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
        public string Description => "Lô kho bảo quản quá hạn giữ (còn tồn) → báo 1 lần cho Nhân viên kho bảo quản và bếp (thông báo web) – đề xuất hủy ở màn Kho bảo quản hôm nay.";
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
        public string Description => "Phiếu sơ chế / phiếu nhập hôm qua có hao hụt ngoài dải chuẩn → 1 tin cho Mua hàng và bếp (thông báo web); chi tiết ở màn Hao hụt & nhà cung cấp.";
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
}
