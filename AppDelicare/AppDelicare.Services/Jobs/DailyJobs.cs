using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Jobs
{
    // T23 (D-48, AGENTS.md §2, spec 6.1 / 6.6 / 7.1 / 7.5 / 11.2): mỗi job = 1 lớp mỏng gọi Service cũ – cùng code với nút bấm tay.
    // Giờ mặc định ghi ở DefaultAt; đổi giờ / tắt bằng cấu hình Jobs:<Code> (PROPOSED D-59).

    /// <summary>20:00 – khóa đơn ngày mai (Confirmed → Locked). Đơn chưa xác nhận / chờ duyệt được liệt kê, không khóa.</summary>
    public sealed class LockOrdersJob(IOrderService orderService, IUnitOfWork unitOfWork, INotificationService notifications, IOrderReconciliationService reconciliationService) : IScheduledJob
    {
        public string Code => "LockOrders";
        public string Name => "Khóa đơn ngày mai";
        public string Description => "Khóa mọi đơn Đã xác nhận của ngày ăn D+1 (như nút Chốt đơn theo ngày ăn ở màn Đơn đặt suất). Đơn chưa xác nhận / chờ duyệt: chỉ liệt kê.";
        public string DefaultAt => "20:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            DateTime mealDate = now.Date.AddDays(1);
            // BIZ-2.9: tự chốt đối soát Khớp quá hạn (cùng hàm khi mở màn đối soát).
            await reconciliationService.AutoCloseDueAsync();
            var result = await orderService.LockByMealDate(new OrderLockByMealDateRequest { MealDate = mealDate });
            if (result.ResponseCode == 200 && result.Data is { } locked)
            {
                // BOT-1.7: PLAN_READY → kế hoạch vận hành, điều phối (quyền Thêm) – đơn đã khóa, việc tiếp theo là kế hoạch / lịch xe.
                await BusinessNotifier.ToMenusAsync(notifications, unitOfWork.DbContext, NotificationCatalog.PlanReady, ["#/prod-plan", "#/log-route"],
                    new
                    {
                        title = $"Đơn ngày {mealDate:dd/MM} đã khóa: {locked.LockedCount} đơn",
                        lines = new[]
                        {
                            locked.ListNotConfirmedNumber.Count > 0 ? "Chưa xác nhận: " + string.Join(", ", locked.ListNotConfirmedNumber.Take(10)) : null,
                            locked.ListPendingApprovalNumber.Count > 0 ? "Chờ duyệt: " + string.Join(", ", locked.ListPendingApprovalNumber.Take(10)) : null,
                        }.Where(x => x != null).ToList(),
                    },
                    $"{NotificationCatalog.PlanReady}:{mealDate:yyyyMMdd}", requireAdd: true);
            }
            return JobOutcome.From(result, mealDate, r => r.LockedCount,
                r => $"Khóa {r.LockedCount} đơn ngày {mealDate:dd/MM/yyyy}"
                     + (r.ListNotConfirmedNumber.Count > 0 ? $"; chưa xác nhận: {string.Join(", ", r.ListNotConfirmedNumber)}" : string.Empty)
                     + (r.ListPendingApprovalNumber.Count > 0 ? $"; chờ duyệt: {string.Join(", ", r.ListPendingApprovalNumber)}" : string.Empty));
        }
    }

    /// <summary>
    /// 20:30 – tính nhu cầu vật tư ngày mai từ đơn đã khóa, thiếu hụt → đề nghị mua Nháp + gợi ý NCC.
    /// Gộp luôn PurchaseProposalJob 21:00 của AGENTS.md vì <c>MaterialRequirement/Calculate</c> đã tạo đề nghị mua (T14).
    /// </summary>
    public sealed class MrpJob(IMaterialRequirementService materialRequirementService, IUnitOfWork unitOfWork, INotificationService notifications) : IScheduledJob
    {
        public string Code => "Mrp";
        public string Name => "Tính nhu cầu vật tư + đề nghị mua";
        public string Description => "Tính MRP cho ngày sản xuất D+1 (như nút Tính nhu cầu nguyên liệu, toàn công ty): kế hoạch KH-, thiếu hụt; KD-1.7: đã qua giờ chốt đặt NCC nên không lập đề nghị mua – phần thiếu báo Bếp trưởng + Mua hàng.";
        public string DefaultAt => "20:30";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            DateTime productionDate = now.Date.AddDays(1);
            var result = await materialRequirementService.Calculate(new MaterialRequirementCalculateRequest
            {
                ProductionDate = productionDate,
                Note = "Job tự động",
                NoPurchaseRequest = true, // KD-1.7 s4: sau 20:00 ngày trước ngày giao không đặt NCC cho ngày D
            });
            if (result.ResponseCode == 200 && result.Data is { ShortageCount: > 0 } mrp)
            {
                // BOT-1.7: SHORTAGE_MRP → mua hàng, nhân viên kho (quyền Thêm trên nhu cầu vật tư / đề nghị mua).
                await BusinessNotifier.ToMenusAsync(notifications, unitOfWork.DbContext, NotificationCatalog.ShortageMrp, ["#/scm-purchase", "#/menu-recipe"],
                    new
                    {
                        title = $"Kế hoạch {mrp.PlanNumber} ngày {productionDate:dd/MM}: thiếu {mrp.ShortageCount} nguyên liệu",
                        detail = mrp.PurchaseRequest is { } pr ? $"Đề nghị mua {pr.RequestNumber} (Nháp, lập trước giờ chốt)" : "Đã qua giờ chốt đặt NCC – Bếp trưởng dùng tồn / thay thế, Mua hàng mua ngoài nếu cần",
                        lines = mrp.ListItem.Where(i => i.ShortageQuantity > 0).OrderByDescending(i => i.ShortageQuantity).Take(10)
                            .Select(i => $"⚠️ {i.IngredientName}: thiếu {i.ShortageQuantity:0.##} {i.UnitName}").ToList(),
                    },
                    $"{NotificationCatalog.ShortageMrp}:{mrp.ProductionPlanId:N}:{productionDate:yyyyMMdd}", requireAdd: true);
            }
            if (result.ResponseCode == 200 && result.Data is { OrderCount: > 0, DishCount: 0 } empty)
            {
                // PLAN-E07-4 / COO-E07-1 (UAT 13/12): đơn đã chốt mà kế hoạch 0 món (thực đơn chưa có / chưa công bố) → báo người làm thực đơn, Kế hoạch, người duyệt kế hoạch (COO).
                var db = unitOfWork.DbContext;
                var gap = await ProductionRules.MenuGapAsync(db, productionDate);
                var users = new HashSet<Guid>(await RecipientResolver.UsersWithMenuOnlyAsync(db, "#/menu-menu", true, cancellationToken));
                users.UnionWith(await RecipientResolver.UsersWithMenuOnlyAsync(db, "#/prod-plan", true, cancellationToken));
                users.UnionWith(await RecipientResolver.UsersWithApproveAsync(db, "prod-plan", cancellationToken));
                await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
                {
                    Template = NotificationCatalog.MenuMissing, UserIds = [.. users],
                    Data = new
                    {
                        title = $"⛔ Ngày {productionDate:dd/MM}: {ProductionRules.NumVi(empty.TotalMeals)} suất đã chốt nhưng kế hoạch sản xuất không có món",
                        detail = (gap?.Reason ?? "Kế hoạch không có món") + " – " + (gap?.Action ?? "mở Kế hoạch sản xuất › Cần xử lý"),
                        lines = new List<string> { $"📋 {empty.PlanNumber}: {empty.OrderCount} đơn" },
                    },
                    IdempotencyKey = $"MRP_NO_DISH:{productionDate:yyyyMMdd}",
                });
            }
            return JobOutcome.From(result, productionDate, r => r.OrderCount,
                r => $"Kế hoạch {r.PlanNumber}: {r.OrderCount} đơn, {r.TotalMeals:0.##} suất, {r.DishCount} món, thiếu {r.ShortageCount} nguyên liệu");
        }
    }

    /// <summary>00:15 – lô quá hạn → Hết hạn + ghi hao hụt toàn bộ tồn (spec 7.5 LotExpiryJob).</summary>
    /// <summary>
    /// HR-ACC-1.7 (D-82 h): lưới an toàn hằng ngày – nhân viên Nghỉ việc / Ngừng mà tài khoản web còn mở hoặc liên kết bot chưa thu hồi
    /// (đổi trạng thái ngoài màn Nhân viên: nhập Excel, SQL) → khóa + thu hồi + leo thang yêu cầu đang giữ, báo FIN-IT. Đổi trạng thái qua API đã khóa ngay.
    /// </summary>
    public sealed class AccountLockResignedJob(IAccountLifecycleService accounts, IUnitOfWork unitOfWork, IEmployeeService employees) : IScheduledJob
    {
        public string Code => "AccountLockResigned";
        public string Name => "Khóa tài khoản nhân viên đã nghỉ";
        public string Description => "Hẹn nghỉ việc tới ngày → Đã nghỉ việc; nhân viên Nghỉ việc / Ngừng còn tài khoản mở hoặc liên kết bot → khóa, thu hồi, leo thang yêu cầu đang giữ, báo FIN-IT (chỉ tiêu “đã nghỉ còn mở” = 0).";
        public string DefaultAt => "00:30";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            using var tran = await unitOfWork.OpenTransaction();
            try
            {
                // UI-6.36 (D-117 e): hẹn nghỉ việc tới ngày → Đã nghỉ việc + khóa (chạy lại không nhân đôi).
                int applied = await employees.ApplyScheduledResignationsAsync();
                var r = await accounts.LockAllResignedAsync();
                unitOfWork.CommitTransaction();
                return new JobOutcome(JobRunStatus.Succeeded, applied + r.LockedUsers + r.RevokedIdentities, now.Date,
                    $"Áp dụng {applied} hẹn nghỉ việc · khóa {r.LockedUsers} tài khoản, thu hồi {r.RevokedIdentities} liên kết bot, leo thang {r.EscalatedRequests}, báo {r.NotifiedRequests}");
            }
            catch
            {
                unitOfWork.RollbackTransaction();
                throw;
            }
        }
    }

    public sealed class LotExpiryJob(IMaterialLotService materialLotService) : IScheduledJob
    {
        public string Code => "LotExpiry";
        public string Name => "Xử lý lô hết hạn";
        public string Description => "Lô Khả dụng có hạn < hôm nay → Hết hạn + ghi hao hụt tồn (như nút Xử lý lô hết hạn). Lô tạm giữ bỏ qua.";
        public string DefaultAt => "00:15";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            var result = await materialLotService.ProcessExpired(new MaterialLotExpireRequest { Preview = false, Note = "Job tự động" });
            return JobOutcome.From(result, now.Date, r => r.ExpiredLotCount,
                r => $"{r.ExpiredLotCount} lô hết hạn" + (r.TransactionNumber is { Length: > 0 } t ? $" (phiếu {t})" : string.Empty)
                     + (r.ListExpiring.Count > 0 ? $"; {r.ListExpiring.Count} lô sắp hết hạn" : string.Empty));
        }
    }

    /// <summary>
    /// GAP-PREP-1 (anh chốt 11/12/2026 "tự sinh mã khi bật cờ"): 05:00 – mọi nguyên liệu gốc có cờ Cần sơ chế mà chưa có mã Đã sơ chế
    /// (vd. cờ bật hàng loạt bằng script / nhập Excel, không qua form Lưu) → tạo mã (như nút "Tạo mã sơ chế còn thiếu"). Sơ chế tắt (R11) → bỏ qua. Chạy lại = 0 việc.
    /// </summary>
    public sealed class PreppedFormsJob(IIngredientService ingredientService,
        Microsoft.Extensions.Options.IOptions<AppDelicare.Model.Option.BusinessRulesOptions> rules) : IScheduledJob
    {
        public string Code => "PreppedForms";
        public string Name => "Tạo mã sơ chế còn thiếu";
        public string Description => "Nguyên liệu có cờ Cần sơ chế mà chưa có mã Đã sơ chế → tự tạo mã (như nút Tạo mã sơ chế còn thiếu ở màn Nguyên liệu). Sơ chế đang tắt thì bỏ qua.";
        public string DefaultAt => "05:00";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            if (!rules.Value.Prep.Enabled) return new JobOutcome(JobRunStatus.Skipped, 0, now.Date, "Bản cài không dùng sơ chế");
            var result = await ingredientService.CreatePreppedForms();
            return JobOutcome.From(result, now.Date, n => n, n => $"{n} mã sơ chế đã tạo");
        }
    }

    /// <summary>00:30 – hợp đồng Hiệu lực quá ngày hết hiệu lực → Hết hạn (spec 6.1 ContractExpiryJob, Catalog 81).</summary>
    public sealed class ContractExpiryJob(IContractService contractService) : IScheduledJob
    {
        public string Code => "ContractExpiry";
        public string Name => "Hợp đồng hết hạn";
        public string Description => "Hợp đồng Hiệu lực có ngày hết hiệu lực < hôm nay → Hết hạn (như nút Cập nhật hợp đồng hết hạn).";
        public string DefaultAt => "00:30";

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            var result = await contractService.ExpireOverdue(new ContractExpireRequest { Preview = false });
            return JobOutcome.From(result, now.Date, r => r.ExpiredCount,
                r => r.ExpiredCount == 0 ? "Không có hợp đồng hết hạn" : $"{r.ExpiredCount} hợp đồng hết hạn: {string.Join(", ", r.ListContractNumber)}");
        }
    }

    /// <summary>
    /// 08:00 – chốt Vắng cho ca của <b>hôm qua</b> đã hết giờ mà không vào ca (spec 11.2 "job cuối ngày đánh Absent", D-55 j).
    /// Chạy sáng hôm sau để ca đêm (DEM_23H kết thúc sáng nay) cũng đã hết giờ.
    /// </summary>
    public sealed class MarkAbsentJob(IShiftAssignmentService shiftAssignmentService, Microsoft.Extensions.Options.IOptions<AppDelicare.Model.Option.BusinessRulesOptions> rules) : IScheduledJob
    {
        public string Code => "MarkAbsent";
        public string Name => "Tự chuyển Vắng";
        public string Description => "Ca Kế hoạch / Xác nhận của hôm nay và hôm qua (ca đêm) đã hết giờ mà không vào ca → Vắng (toàn công ty; chạy lại không đổi thêm).";
        public string DefaultAt => rules.Value.Hr.AutoMarkAbsentTime;

        public async Task<JobOutcome> RunAsync(DateTime now, CancellationToken cancellationToken)
        {
            if (!rules.Value.Hr.AutoMarkAbsent)
            {
                return new JobOutcome(JobRunStatus.Succeeded, 0, now.Date, "Tự chuyển Vắng đang tắt trong cấu hình");
            }
            int marked = 0;
            foreach (var workDate in new[] { now.Date.AddDays(-1), now.Date })
            {
                var result = await shiftAssignmentService.MarkAbsent(new ShiftMarkAbsentRequest { WorkDate = workDate });
                if (result.ResponseCode != 200)
                {
                    return JobOutcome.From(result, workDate, r => r.Marked, r => string.Empty);
                }
                marked += result.Data?.Marked ?? 0;
            }
            return new JobOutcome(JobRunStatus.Succeeded, marked, now.Date, $"Đánh vắng {marked} ca (hôm qua + hôm nay)");
        }
    }
}
