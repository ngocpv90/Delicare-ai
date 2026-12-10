using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Serilog;

namespace AppDelicare.Services.Implement.PurchasePlan
{
    /// <summary>
    /// SCB-3.2 (D-161 f, D-165 bổ sung 2 s7, D-164 j; mockup M5): đơn mua tuần.
    /// <list type="number">
    /// <item><b>Chốt đơn tuần</b> (job <c>PurchaseWeeklyOrder</c> giờ <c>Purchase:WeeklyCutoff</c> – mặc định 17:00 Thứ 7, hoặc nút "Chốt đơn tuần ngay"): tính kế hoạch mua tới hết tuần sau
    ///   (đơn đã chốt / đăng ký tuần đã chốt Thứ 6 20:00, điểm chưa đăng ký dùng dự báo; nhu cầu thô gồm hao hụt đo; trừ tồn Kho + kho bảo quản dùng được, hàng sắp về,
    ///   đề nghị đang mở) → đề nghị mua theo ngày mang thẻ đơn tuần → duyệt theo rủi ro như D-137 → PO theo NCC × ngày giao gom bằng số <c>DT-YYMMDD-NNN</c>.</item>
    /// <item><b>Trong tuần</b>: job 14:00 / 19:30 / 20:15 chỉ lập phần chênh → PO mới = đơn phát sinh (ADHOC) cùng số tuần, ghi lý do (khách / suất tăng giảm).
    ///   Trước khi chốt, job không lập cho ngày của tuần sau khi giờ chốt đơn tuần vẫn kịp (để đơn tuần lập một lần).</item>
    /// <item>Gửi NCC: Excel đơn tuần theo NCC + "Ghi đã gửi NCC" hàng loạt (KD-1.6: không tự đổi Đã gửi).</item>
    /// </list>
    /// Công tắc <c>Purchase:WeeklyOrder</c> tắt → không có gì thay đổi (cuốn chiếu D-137).
    /// </summary>
    public sealed partial class PurchasePlanService
    {
        private static readonly string[] WeekDays = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"];

        private bool WeeklyOn => _rules.Purchase?.WeeklyOrder == true;

        /// <summary>
        /// Khi bật đơn tuần: ô của tuần chưa chốt (từ Thứ 2 tuần sau) bỏ qua ở job ngày nếu giờ chốt đơn tuần vẫn kịp trước ngày phải đặt – để đơn tuần lập.
        /// Ô phải đặt trước giờ chốt (NCC giao xa) vẫn lập như cũ.
        /// </summary>
        private async Task<Func<MaterialHorizonCellModel, bool>?> WeeklySkipAsync()
        {
            if (!WeeklyOn)
            {
                return null;
            }
            var db = unitOfWork.DbContext;
            DateTime next = WeeklyPurchaseRules.MondayOf(clock.Today).AddDays(7);
            bool locked = await WeeklyPurchaseRules.LockOfAsync(db, next) != null;
            DateTime? cutoff = WeeklyPurchaseRules.CutoffOf(_rules, next);
            DateTime now = clock.Now;
            return cell =>
            {
                DateTime d = cell.Date.Date;
                if (d < next)
                {
                    return false;
                }
                if (d >= next.AddDays(7))
                {
                    return true; // tuần sau nữa: đơn tuần của tuần đó lập
                }
                return !locked && cutoff is { } c && now < c && (cell.OrderByDate ?? d).Date >= c.Date;
            };
        }

        public async Task<IResult<PurchaseWeeklyLockResultModel>> LockWeek(PurchaseWeeklyOrderRequest request)
        {
            try
            {
                // PM-1 (D-180 g): bỏ chốt đơn tuần (tự / tay) – đơn mua chỉ sinh từ phiếu mua; phiếu duyệt trước Thứ 2 tuần giao = đơn tuần, sau đó = phát sinh.
                _ = request;
                return await Task.FromResult(Result<PurchaseWeeklyLockResultModel>.Fail(ConstantHelper.Message.PurchaseWeeklyLockRemoved));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " LockWeek: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Job: đúng giờ chốt của tuần sau → chốt (đã chốt / chưa tới giờ / công tắc tắt → bỏ qua).</summary>
        public async Task<(bool Done, string Summary)> LockWeekJobAsync()
        {
            // PM-1 (D-180 g): bỏ job tự chốt / tự lập đơn tuần Thứ 7.
            return await Task.FromResult((false, ConstantHelper.Message.PurchaseWeeklyLockRemoved));
        }

        /// <summary>SCB-3.2 cũ (giữ để tham khảo – không còn gọi từ job / API sau PM-1).</summary>
        private async Task<(bool Done, string Summary)> LockWeekJobLegacyAsync()
        {
            if (!WeeklyOn)
            {
                return (false, "Đơn mua tuần đang tắt (Purchase:WeeklyOrder = false)");
            }
            DateTime next = WeeklyPurchaseRules.MondayOf(clock.Today).AddDays(7);
            DateTime? cutoff = WeeklyPurchaseRules.CutoffOf(_rules, next);
            if (cutoff == null || clock.Now < cutoff.Value)
            {
                return (false, cutoff == null ? "Chưa cấu hình giờ chốt đơn tuần" : $"Chưa tới giờ chốt đơn tuần {cutoff.Value:HH:mm dd/MM}");
            }
            if (await WeeklyPurchaseRules.LockOfAsync(unitOfWork.DbContext, next) is { } log)
            {
                return (false, $"Tuần {next:dd/MM} đã chốt đơn tuần {log.No}");
            }
            var (r, error) = await LockWeekCoreAsync(next, null, "Job " + (_rules.Purchase?.WeeklyCutoff ?? string.Empty));
            if (error != null)
            {
                throw new InvalidOperationException(error);
            }
            return (true, $"Chốt đơn tuần {r!.WeeklyOrderNo}: {r.Suppliers} NCC · {r.PurchaseOrders} đơn mua · {PurchasingRules.Money(r.TotalAmount)}");
        }

        private async Task<(PurchaseWeeklyLockResultModel? Result, string? Error)> LockWeekCoreAsync(DateTime? weekStart, Guid? organizationUnitId, string trigger)
        {
            if (!WeeklyOn)
            {
                return (null, ConstantHelper.Message.PurchaseWeeklyOff);
            }
            var db = unitOfWork.DbContext;
            DateTime today = clock.Today;
            DateTime ws = WeeklyPurchaseRules.MondayOf(weekStart ?? today.AddDays(7)), we = ws.AddDays(6);
            if (ws <= today)
            {
                return (null, ConstantHelper.Message.PurchaseWeeklyPastWeek);
            }
            int days = (we - today).Days;
            if (days > 31)
            {
                return (null, ConstantHelper.Message.PurchaseWeeklyTooFar);
            }
            if (await WeeklyPurchaseRules.LockOfAsync(db, ws) is { } done)
            {
                return (null, string.Format(ConstantHelper.Message.PurchaseWeeklyAlreadyLocked, done.No, Day(ws)));
            }
            var warnings = new List<string>();
            if (await MenuLockStateAsync(ws) is { Locked: false } ml)
            {
                // SCB-3.3b (D-162 h): đơn tuần chỉ lập từ thực đơn đã khóa – chưa khóa thì vẫn lập (không để thiếu hàng) nhưng cảnh báo.
                warnings.Add(string.Format(ConstantHelper.Message.PurchaseWeeklyMenuNotLocked, Day(ws), ml.LockAt is { } la ? la.ToString("HH:mm dd/MM", CultureInfo.InvariantCulture) : "—"));
            }
            if (await QuoteStateAsync(ws, we) is { Locked: false } q)
            {
                warnings.Add(string.Format(ConstantHelper.Message.PurchaseWeeklyQuoteNotLocked, q.Label));
            }
            // Cấp số DT + ghi nhận chốt + gắn thẻ đề nghị Nháp trong một transaction (sinh số giữ khóa tới khi ghi xong – D-63);
            // phần lập đơn bên dưới (RunCoreAsync) tự mở transaction riêng.
            string no, tag;
            using (var tran = await unitOfWork.OpenTransaction())
            {
                no = await documentNumberService.NextAsync(DocumentKind.WeeklyPurchaseOrder, ws);
                tag = WeeklyPurchaseRules.Tag(no);
                DateTime now = clock.Now;
                Guid? by = currentActor.Actor?.UserId;
                if (await WeeklyPurchaseRules.LockOfAsync(db, ws) is { } race)
                {
                    unitOfWork.RollbackTransaction();
                    return (null, string.Format(ConstantHelper.Message.PurchaseWeeklyAlreadyLocked, race.No, Day(ws)));
                }
                // Ghi nhận chốt trước (khóa tuần – job / bấm lại không lập số thứ hai), kèm suất theo khách để so khi lập đơn phát sinh.
                var log = new WeeklyPurchaseRules.LockLog { No = no, WeekStart = ws, At = now, Portions = await WeeklyPurchaseRules.PortionsAsync(db, ws, we) };
                db.AuditChange.Add(new AuditChange
                {
                    Id = Guid.NewGuid(), IdChange = Guid.NewGuid(), EntityName = WeeklyPurchaseRules.LogEntity, Action = WeeklyPurchaseRules.LockAction(ws), CreatedDate = now, CreatedBy = by, IsDeleted = false,
                    Changes = JsonConvert.SerializeObject(log),
                });
                // Đề nghị Nháp của kế hoạch mua cho ngày trong tuần → mang thẻ đơn tuần (lần chạy dưới ghi đè số lượng).
                var drafts = await db.PurchaseRequest.Where(p => !p.IsDeleted && p.Status == PurchaseRequestStatus.Draft && p.Note != null && p.Note.StartsWith(PurchasePlanRules.Marker)
                    && p.RequiredDate >= ws && p.RequiredDate < we.AddDays(1)).ToListAsync();
                foreach (var d in drafts.Where(d => WeeklyPurchaseRules.NoOf(d.Note) == null))
                {
                    d.Note = PurchasingRules.AppendNote(d.Note, tag);
                }
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                unitOfWork.CommitTransaction();
            }

            var (run, error) = await RunCoreAsync(new PurchasePlanRunRequest { OnlyDue = false, OrganizationUnitId = organizationUnitId, Note = tag }, trigger,
                (_, cell) => cell.Date.Date >= ws && cell.Date.Date <= we,
                new MaterialHorizonRequest { FromDate = today.AddDays(1), Days = days, OrganizationUnitId = organizationUnitId });
            if (error != null)
            {
                return (null, error);
            }
            // Đơn mua chưa gửi NCC của tuần (lập trước giờ chốt – NCC giao xa, đặt tay) → gom vào đơn tuần.
            var open = new[] { PurchaseOrderStatus.Draft, PurchaseOrderStatus.PendingApproval, PurchaseOrderStatus.Approved };
            var loose = await db.PurchaseOrder.Where(o => !o.IsDeleted && o.WeeklyOrderNo == null && o.OrderKind == PurchaseOrderKind.Daily && o.Status != null && open.Contains(o.Status)
                && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= ws && (o.ExpectedDeliveryDate ?? o.ExpectedDate) < we.AddDays(1)).ToListAsync();
            foreach (var o in loose)
            {
                o.OrderKind = PurchaseOrderKind.Weekly;
                o.WeeklyOrderNo = no;
            }
            await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);

            var pos = await db.PurchaseOrder.AsNoTracking().Where(o => !o.IsDeleted && o.WeeklyOrderNo == no && o.Status != PurchaseOrderStatus.Cancelled).ToListAsync();
            var result = new PurchaseWeeklyLockResultModel
            {
                WeeklyOrderNo = no, WeekStart = ws, Run = run, PurchaseOrders = pos.Count, Suppliers = pos.Select(o => o.SupplierId).Distinct().Count(),
                TotalAmount = pos.Sum(o => o.TotalAmount ?? 0m), ListWarning = [.. warnings, .. run!.ListMessage],
            };
            await BusinessNotifier.ToMenusAsync(notifications, db, NotificationCatalog.PurchaseSendFailed, BuyerMenus, new
            {
                title = $"Đã chốt đơn mua tuần {no} ({Day(ws)} – {Day(we)}): {result.Suppliers} NCC · {result.PurchaseOrders} đơn · {PurchasingRules.Money(result.TotalAmount)}",
                detail = "Mở Kế hoạch mua › tab Đơn tuần → Xuất Excel gửi NCC → Ghi đã gửi NCC" + (run.Submitted > 0 ? $" · {run.Submitted} đề nghị vượt định mức chờ Trưởng mua hàng duyệt" : string.Empty),
                lines = warnings.Take(3).Select(w => "⚠️ " + w).ToList(),
                link = $"#/scm-purchase?tab=plan&from={ws:yyyy-MM-dd}",
            }, $"PURCHASE_WEEKLY:{no}", requireAdd: true);
            return (result, null);
        }

        /// <summary>SCB-3.3b: trạng thái khóa thực đơn của tuần (null = không bật khóa thực đơn).</summary>
        private Task<(bool Locked, DateTime? LockAt)?> MenuLockStateAsync(DateTime monday)
            => Task.FromResult<(bool, DateTime?)?>(MenuWeekLock.Enabled(_rules) ? (MenuWeekLock.IsLocked(_rules, clock.Now, monday), MenuWeekLock.LockAtOf(_rules, monday)) : null);

        // ------------------------------------------------------------------ xem tuần

        public async Task<IResult<PurchaseWeeklyOrderModel>> GetWeeklyOrder(PurchaseWeeklyOrderRequest request)
        {
            try
            {
                var db = unitOfWork.DbContext;
                DateTime today = clock.Today;
                DateTime ws = WeeklyPurchaseRules.MondayOf(request.WeekStart ?? today.AddDays(7)), we = ws.AddDays(6);
                var m = new PurchaseWeeklyOrderModel { Enabled = WeeklyOn, WeekStart = ws, WeekEnd = we, CutoffAt = WeeklyPurchaseRules.CutoffOf(_rules, ws) };
                for (int i = 0; i < 7; i++)
                {
                    m.ListDay.Add(ws.AddDays(i));
                }
                var log = await WeeklyPurchaseRules.LockOfAsync(db, ws);
                m.Locked = log != null;
                m.WeeklyOrderNo = log?.No;
                m.LockedAt = log?.At;
                if (await MenuLockStateAsync(ws) is { } ml)
                {
                    m.MenuLocked = ml.Locked;
                    m.MenuLockAt = ml.LockAt;
                    if (!ml.Locked && !m.Locked)
                    {
                        m.ListWarning.Add(string.Format(ConstantHelper.Message.PurchaseWeeklyMenuNotLocked, Day(ws), ml.LockAt is { } la ? la.ToString("HH:mm dd/MM", CultureInfo.InvariantCulture) : "—"));
                    }
                }
                (m.QuoteLocked, m.QuoteMonthLabel) = await QuoteStateAsync(ws, we);

                // Kế hoạch mua tới hết tuần (tuần giao còn ở tương lai): tồn hiện có, "Cách ra số", số xem trước khi chưa chốt.
                MaterialHorizonModel? hz = null;
                if (ws > today && (we - today).Days <= 31)
                {
                    (hz, _) = await materialRequirementService.PlanHorizonAsync(new MaterialHorizonRequest { FromDate = today.AddDays(1), Days = (we - today).Days, OrganizationUnitId = request.OrganizationUnitId });
                }
                var items = hz?.ListItem.ToDictionary(i => i.IngredientId) ?? [];
                if (hz != null)
                {
                    var wd = hz.ListDay.Where(d => d.Date >= ws && d.Date <= we).ToList();
                    m.AvgPortionsPerDay = wd.Count == 0 ? 0m : Math.Round(wd.Average(d => d.LockedMeals + d.ConfirmedMeals + d.DraftMeals + d.ForecastMeals), 0);
                }
                else
                {
                    var p = await WeeklyPurchaseRules.PortionsAsync(db, ws, we);
                    m.AvgPortionsPerDay = Math.Round(p.Sum(x => x.Portions) / 7m, 0);
                }

                await FillAdjustAsync(m);
                if (m.Locked)
                {
                    await FillLockedAsync(m, items);
                }
                else if (hz != null)
                {
                    await FillPreviewAsync(m, hz);
                }
                m.TotalAmount = m.ListSupplier.Sum(s => s.TotalAmount);
                return Result<PurchaseWeeklyOrderModel>.Success(m, string.Empty);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeeklyOrder: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>SCB-3.3b (D-162 i): khách có suất trong tuần + điều chỉnh % đang áp.</summary>
        private async Task FillAdjustAsync(PurchaseWeeklyOrderModel m)
        {
            var db = unitOfWork.DbContext;
            var portions = await WeeklyPurchaseRules.PortionsAsync(db, m.WeekStart, m.WeekEnd);
            var adj = await ForecastAdjust.LoadAsync(db, m.WeekStart);
            var byIds = adj.Values.Where(a => a.By != null).Select(a => a.By!.Value).Distinct().ToList();
            var users = await db.User.AsNoTracking().Where(u => byIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.UserName);
            var ids = portions.Select(p => p.CustomerId).Union(adj.Keys).Distinct().ToList();
            var names = await db.Customer.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
            m.ListAdjust = [.. ids.Select(id =>
            {
                var a = adj.GetValueOrDefault(id);
                var rows = portions.Where(p => p.CustomerId == id).ToList();
                return new PurchaseWeeklyAdjustModel
                {
                    CustomerId = id, CustomerName = names.GetValueOrDefault(id), Portions = rows.Sum(p => p.Portions), ForecastPortions = rows.Sum(p => p.ForecastPortions),
                    Pct = a?.Pct ?? 0m, Reason = a?.Reason, At = a?.At, ByName = a?.By is { } b ? users.GetValueOrDefault(b) : null,
                };
            }).OrderByDescending(x => x.Pct != 0).ThenByDescending(x => x.Portions)];
        }

        public async Task<IResult<bool>> SetForecastAdjust(PurchaseWeeklyAdjustRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Reason))
                {
                    return Result<bool>.Fail(ConstantHelper.Message.ForecastAdjustReasonRequired);
                }
                if (Math.Abs(request.Pct) > ForecastAdjust.MaxPct)
                {
                    return Result<bool>.Fail(ConstantHelper.Message.ForecastAdjustRange);
                }
                var db = unitOfWork.DbContext;
                DateTime ws = WeeklyPurchaseRules.MondayOf(request.WeekStart);
                if (ws.AddDays(6) < clock.Today)
                {
                    return Result<bool>.Fail(ConstantHelper.Message.ForecastAdjustPastWeek);
                }
                string? name = await db.Customer.AsNoTracking().Where(c => c.Id == request.CustomerId && !c.IsDeleted).Select(c => c.Name).FirstOrDefaultAsync();
                if (name == null)
                {
                    return Result<bool>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                DateTime now = clock.Now;
                Guid? by = currentActor.Actor?.UserId;
                decimal pct = Math.Round(request.Pct, 1);
                db.AuditChange.Add(new AuditChange
                {
                    Id = Guid.NewGuid(), IdChange = request.CustomerId, EntityName = ForecastAdjust.LogEntity, Action = ForecastAdjust.Action(ws), CreatedDate = now, CreatedBy = by, IsDeleted = false,
                    Changes = JsonConvert.SerializeObject(new ForecastAdjust.Entry { CustomerId = request.CustomerId, Pct = pct, Reason = request.Reason.Trim(), By = by, At = now }),
                });
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                string msg = pct == 0 ? string.Format(ConstantHelper.Message.ForecastAdjustCleared, name, Day(ws))
                    : string.Format(ConstantHelper.Message.ForecastAdjustSaved, name, Day(ws), ForecastAdjust.Text(pct));
                if (await WeeklyPurchaseRules.LockOfAsync(db, ws) is { } log)
                {
                    msg += string.Format(ConstantHelper.Message.ForecastAdjustAfterLock, log.No);
                }
                return Result<bool>.Success(true, msg);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SetForecastAdjust: ", ex.ToString()));
                throw;
            }
        }

        private async Task FillLockedAsync(PurchaseWeeklyOrderModel m, Dictionary<Guid, MaterialHorizonItemModel> items)
        {
            var db = unitOfWork.DbContext;
            var pos = await db.PurchaseOrder.AsNoTracking().Where(o => !o.IsDeleted && o.WeeklyOrderNo == m.WeeklyOrderNo && o.Status != PurchaseOrderStatus.Cancelled).ToListAsync();
            var ids = pos.Select(o => o.Id).ToList();
            var lines = await db.PurchaseOrderLine.AsNoTracking().Where(l => ids.Contains(l.PurchaseOrderId) && !l.IsDeleted && l.Quantity > 0).ToListAsync();
            var supIds = pos.Select(o => o.SupplierId).Distinct().ToList();
            var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
            var ingIds = lines.Select(l => l.IngredientId).Distinct().ToList();
            var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name);
            var unitIds = lines.Select(l => l.UnitId != Guid.Empty ? l.UnitId : l.UomId).Distinct().ToList();
            var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
            var weekly = pos.Where(o => o.OrderKind != PurchaseOrderKind.Adhoc).ToList();
            m.ToSendCount = weekly.Count(o => o.Status == PurchaseOrderStatus.Approved);
            m.PendingCount = weekly.Count(o => o.Status is PurchaseOrderStatus.Draft or PurchaseOrderStatus.PendingApproval);
            m.SentCount = weekly.Count(o => o.Status is PurchaseOrderStatus.Sent or PurchaseOrderStatus.PartiallyReceived or PurchaseOrderStatus.Received or PurchaseOrderStatus.Closed);
            foreach (var g in weekly.GroupBy(o => o.SupplierId).OrderBy(g => sups.GetValueOrDefault(g.Key)))
            {
                var s = new PurchaseWeeklySupplierModel { SupplierId = g.Key, SupplierName = sups.GetValueOrDefault(g.Key) };
                s.ListPurchaseOrder = [.. g.OrderBy(o => o.ExpectedDeliveryDate ?? o.ExpectedDate).Select(o => new PurchaseWeeklyPoModel
                {
                    Id = o.Id, PurchaseOrderNumber = o.PurchaseOrderNumber ?? o.PONo, DeliveryDate = (o.ExpectedDeliveryDate ?? o.ExpectedDate)?.Date, Status = o.Status,
                    StatusName = PurchaseOrderStatus.Label(o.Status), TotalAmount = o.TotalAmount ?? 0m,
                })];
                var dayOf = g.ToDictionary(o => o.Id, o => (o.ExpectedDeliveryDate ?? o.ExpectedDate)?.Date);
                foreach (var lg in lines.Where(l => dayOf.ContainsKey(l.PurchaseOrderId)).GroupBy(l => (l.IngredientId, Unit: l.UnitId != Guid.Empty ? l.UnitId : l.UomId)).OrderBy(x => ings.GetValueOrDefault(x.Key.IngredientId)))
                {
                    var row = new PurchaseWeeklyLineModel
                    {
                        IngredientId = lg.Key.IngredientId, IngredientName = ings.GetValueOrDefault(lg.Key.IngredientId), UnitName = units.GetValueOrDefault(lg.Key.Unit),
                        UnitPrice = lg.Select(l => l.UnitPrice).Max(), ListQuantity = [.. m.ListDay.Select(d => lg.Where(l => dayOf[l.PurchaseOrderId] == d).Sum(l => l.Quantity))],
                        Amount = lg.Sum(l => l.LineAmount > 0 ? l.LineAmount : l.Quantity * l.UnitPrice),
                    };
                    row.Total = row.ListQuantity.Sum();
                    await ExplainAsync(row, items.GetValueOrDefault(lg.Key.IngredientId), m.ListDay, lg.Key.Unit, true);
                    s.ListLine.Add(row);
                }
                s.TotalAmount = s.ListLine.Sum(l => l.Amount);
                m.ListSupplier.Add(s);
            }
            // Đơn phát sinh trong tuần + đề xuất giảm dòng đơn tuần đã gửi (lần chạy kế hoạch mua gần nhất hôm nay).
            foreach (var o in pos.Where(o => o.OrderKind == PurchaseOrderKind.Adhoc).OrderBy(o => o.ExpectedDeliveryDate ?? o.ExpectedDate))
            {
                var ol = lines.Where(l => l.PurchaseOrderId == o.Id).ToList();
                m.ListAdhoc.Add(new PurchaseWeeklyAdhocModel
                {
                    PurchaseOrderId = o.Id, PurchaseOrderNumber = o.PurchaseOrderNumber ?? o.PONo, SupplierName = sups.GetValueOrDefault(o.SupplierId),
                    DeliveryDate = (o.ExpectedDeliveryDate ?? o.ExpectedDate)?.Date, Status = o.Status, StatusName = PurchaseOrderStatus.Label(o.Status), TotalAmount = o.TotalAmount ?? 0m,
                    Reason = AdhocReason(o.Note),
                    LineSummary = string.Join(", ", ol.Take(4).Select(l => $"{ings.GetValueOrDefault(l.IngredientId)} +{Qty(l.Quantity)} {units.GetValueOrDefault(l.UnitId != Guid.Empty ? l.UnitId : l.UomId)}"))
                        + (ol.Count > 4 ? $" … +{ol.Count - 4} dòng" : string.Empty),
                });
            }
            var (_, decrease) = await PurchasePlanRunLog.TodayAsync(db, clock.Today);
            var weeklyIds = weekly.Select(o => o.Id).ToHashSet();
            foreach (var x in decrease.Where(x => weeklyIds.Contains(x.PurchaseOrderId)))
            {
                m.ListAdhoc.Add(new PurchaseWeeklyAdhocModel
                {
                    PurchaseOrderId = x.PurchaseOrderId, PurchaseOrderNumber = x.PurchaseOrderNumber, SupplierName = x.SupplierName, DeliveryDate = x.DeliveryDate, IsDecrease = true,
                    Reason = "Đơn tuần đang dư – báo NCC giảm trước giờ chốt", LineSummary = $"{x.IngredientName} −{Qty(x.DecreaseQuantity)} {x.UnitName}",
                });
            }
        }

        private static string? AdhocReason(string? note)
        {
            const string head = "Đơn phát sinh của đơn tuần ";
            int i = (note ?? string.Empty).IndexOf(head, StringComparison.Ordinal);
            if (i < 0)
            {
                return null;
            }
            string rest = note![(i + head.Length)..];
            int dash = rest.IndexOf(" – ", StringComparison.Ordinal);
            string reason = dash < 0 ? rest : rest[(dash + 3)..];
            int end = reason.IndexOf(" | ", StringComparison.Ordinal);
            return (end < 0 ? reason : reason[..end]).Trim();
        }

        /// <summary>Chưa chốt: số xem trước – phần phải mua của từng ngày trong tuần theo NCC gợi ý (giá bảng giá đang hiệu lực, quy về đơn vị mua).</summary>
        private async Task FillPreviewAsync(PurchaseWeeklyOrderModel m, MaterialHorizonModel hz)
        {
            var db = unitOfWork.DbContext;
            DateTime ws = m.WeekStart, we = m.WeekEnd;
            var rows = hz.ListItem.Where(i => i.ListDay.Any(c => c.Date >= ws && c.Date <= we && c.Shortage > 0)).ToList();
            var names = rows.Select(r => r.SupplierName).Where(n => n != null).Distinct().ToList();
            var sups = await db.Supplier.AsNoTracking().Where(s => !s.IsDeleted && names.Contains(s.Name)).Select(s => new { s.Id, s.Name }).ToListAsync();
            var supIds = sups.Select(s => s.Id).ToList();
            var ingIds = rows.Select(r => r.IngredientId).ToList();
            var offers = await db.SupplierMaterial.AsNoTracking().Where(x => !x.IsDeleted && supIds.Contains(x.SupplierId) && ingIds.Contains(x.IngredientId)
                && (x.EffectiveFrom == null || x.EffectiveFrom <= ws) && (x.EffectiveTo == null || x.EffectiveTo >= ws)).ToListAsync();
            var unitIds = offers.Where(o => o.PurchaseUomId != null).Select(o => o.PurchaseUomId!.Value).Distinct().ToList();
            var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
            foreach (var g in rows.GroupBy(r => r.SupplierName ?? "Chưa có NCC đạt").OrderBy(g => g.Key))
            {
                Guid? supId = sups.FirstOrDefault(s => s.Name == g.Key)?.Id;
                var s = new PurchaseWeeklySupplierModel { SupplierId = supId, SupplierName = g.Key };
                foreach (var it in g.OrderBy(i => i.IngredientName))
                {
                    var offer = supId == null ? null : offers.Where(o => o.SupplierId == supId && o.IngredientId == it.IngredientId).OrderByDescending(o => o.EffectiveFrom).FirstOrDefault();
                    Guid unit = offer?.PurchaseUomId is { } pu && pu != Guid.Empty ? pu : it.UnitId;
                    var qty = new List<decimal>();
                    foreach (DateTime d in m.ListDay)
                    {
                        decimal q = it.ListDay.Where(c => c.Date.Date == d).Sum(c => c.Shortage);
                        if (q > 0 && unit != it.UnitId)
                        {
                            q = await uomConversionService.ConvertAsync(q, it.UnitId, unit, d) ?? q;
                        }
                        qty.Add(Ceil4(q));
                    }
                    var row = new PurchaseWeeklyLineModel
                    {
                        IngredientId = it.IngredientId, IngredientName = it.IngredientName, UnitName = unit == it.UnitId ? it.UnitName : units.GetValueOrDefault(unit) ?? it.UnitName,
                        UnitPrice = offer?.UnitPrice, ListQuantity = qty, Total = qty.Sum(),
                    };
                    row.Amount = Math.Round(row.Total * (row.UnitPrice ?? 0m), 0);
                    await ExplainAsync(row, it, m.ListDay, unit, false);
                    s.ListLine.Add(row);
                }
                s.TotalAmount = s.ListLine.Sum(l => l.Amount);
                m.ListSupplier.Add(s);
            }
        }

        /// <summary>Tồn + "Cách ra số" của dòng (theo ô ngày đầu tiên có số trong tuần), đơn vị cơ sở của kế hoạch mua.</summary>
        private async Task ExplainAsync(PurchaseWeeklyLineModel row, MaterialHorizonItemModel? item, List<DateTime> days, Guid lineUnit, bool locked)
        {
            if (item == null)
            {
                return;
            }
            row.Stock = item.UnitId == lineUnit ? item.AvailableQuantity : await uomConversionService.ConvertAsync(item.AvailableQuantity, item.UnitId, lineUnit, days[0]) ?? item.AvailableQuantity;
            int i = row.ListQuantity.FindIndex(q => q > 0);
            var cell = i < 0 ? null : item.ListDay.FirstOrDefault(c => c.Date.Date == days[i]);
            if (cell == null)
            {
                return;
            }
            string u = item.UnitName ?? string.Empty;
            string get = locked ? $"đã đặt {Qty(row.ListQuantity[i])} {row.UnitName}" : $"đặt {Qty(cell.Shortage)} {u}";
            row.Explain = $"{WeekDays[i]} {Day(days[i])}: nhu cầu thô lũy kế {Qty(cell.CumRequired)} {u} (định lượng × suất, gồm hao hụt sơ chế đo)"
                + $" − tồn dùng được {Qty(cell.Available)} (Kho + kho bảo quản) − hàng sắp về {Qty(cell.Incoming)}"
                + (cell.Requested > 0 ? $" − đề nghị đang mở {Qty(cell.Requested)}" : string.Empty)
                + (cell.SafetyStock > 0 ? $" + tồn an toàn {Qty(cell.SafetyStock)}" : string.Empty) + $" → {get}";
        }

        /// <summary>SCB-3.3: báo giá tháng của (các) tháng chạm tuần đã chốt chưa – nhãn chip "Báo giá tháng 12 ✓".</summary>
        private async Task<(bool Locked, string Label)> QuoteStateAsync(DateTime ws, DateTime we)
        {
            var states = await SupplierPriceMonth.StatesAsync(unitOfWork.DbContext, ws, we);
            var months = new List<DateTime> { SupplierPriceMonth.MonthOf(ws) };
            if (SupplierPriceMonth.MonthOf(we) != months[0])
            {
                months.Add(SupplierPriceMonth.MonthOf(we));
            }
            bool locked = months.All(m => states.TryGetValue(SupplierPriceMonth.Key(m), out var s) && s.Locked);
            string label = "Báo giá " + string.Join(" + ", months.Select(m => "tháng " + m.Month.ToString(CultureInfo.InvariantCulture))) + (locked ? " đã chốt" : " chưa chốt");
            return (locked, label);
        }

        // ------------------------------------------------------------------ gửi NCC

        public async Task<IResult<int>> MarkWeekSent(PurchaseWeeklyMarkSentRequest request)
        {
            try
            {
                var db = unitOfWork.DbContext;
                DateTime ws = WeeklyPurchaseRules.MondayOf(request.WeekStart);
                // PM-1 (D-180 g): không còn chốt tuần – số đơn tuần lấy từ đơn tuần đã duyệt của tuần (cấp khi duyệt phiếu); bản chốt cũ (SCB-3) vẫn đọc được.
                DateTime we = ws.AddDays(7);
                string? no = (await WeeklyPurchaseRules.LockOfAsync(db, ws))?.No
                    ?? await db.PurchaseOrder.AsNoTracking().Where(o => !o.IsDeleted && o.WeeklyOrderNo != null && o.OrderKind == PurchaseOrderKind.Weekly
                        && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= ws && (o.ExpectedDeliveryDate ?? o.ExpectedDate) < we).Select(o => o.WeeklyOrderNo).FirstOrDefaultAsync();
                if (no == null)
                {
                    return Result<int>.Fail(ConstantHelper.Message.PurchaseWeeklyNothingToSend);
                }
                var log = new { No = no };
                var ids = await db.PurchaseOrder.AsNoTracking().Where(o => !o.IsDeleted && o.WeeklyOrderNo == log.No && o.OrderKind == PurchaseOrderKind.Weekly
                    && o.Status == PurchaseOrderStatus.Approved && (request.SupplierId == null || o.SupplierId == request.SupplierId)).Select(o => o.Id).ToListAsync();
                if (ids.Count == 0)
                {
                    return Result<int>.Fail(ConstantHelper.Message.PurchaseWeeklyNothingToSend);
                }
                int ok = 0;
                var errors = new List<string>();
                foreach (Guid id in ids)
                {
                    var r = await purchaseOrderService.MarkSent(new PurchaseOrderMarkSentRequest { Id = id, Channel = request.Channel, Note = string.IsNullOrWhiteSpace(request.Note) ? $"Đơn tuần {log.No}" : request.Note });
                    if (r.ResponseCode == 200)
                    {
                        ok++;
                    }
                    else
                    {
                        errors.Add(r.ResponseMessage ?? string.Empty);
                    }
                }
                string msg = string.Format(ConstantHelper.Message.PurchaseWeeklyMarkedSent, ok, log.No) + (errors.Count > 0 ? " – lỗi: " + string.Join("; ", errors.Distinct().Take(3)) : string.Empty);
                return ok == 0 ? Result<int>.Fail(msg) : Result<int>.Success(ok, msg);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " MarkWeekSent: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Excel đơn tuần: mỗi NCC một trang – nguyên liệu × ngày giao, tổng, đơn giá, thành tiền (chưa chốt → số xem trước, ghi rõ).</summary>
        public async Task<IResult<byte[]>> ExportWeek(PurchaseWeeklyOrderRequest request)
        {
            var r = await GetWeeklyOrder(request);
            if (r.ResponseCode != 200 || r.Data == null)
            {
                return Result<byte[]>.Fail(r.ResponseMessage ?? ConstantHelper.Message.InternalServer);
            }
            var m = r.Data;
            if (m.ListSupplier.Count == 0)
            {
                return Result<byte[]>.Fail(ConstantHelper.Message.PurchaseWeeklyEmpty);
            }
            try
            {
                using var wb = new XLWorkbook();
                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var s in m.ListSupplier)
                {
                    string name = SheetName(s.SupplierName ?? "NCC", used);
                    var ws = wb.Worksheets.Add(name);
                    ws.Cell(1, 1).Value = $"ĐƠN MUA TUẦN {m.WeeklyOrderNo ?? "(xem trước – chưa chốt)"}";
                    ws.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14);
                    ws.Cell(2, 1).Value = $"Nhà cung cấp: {s.SupplierName}";
                    ws.Cell(3, 1).Value = $"Tuần giao: {m.WeekStart:dd/MM/yyyy} – {m.WeekEnd:dd/MM/yyyy}";
                    string[] head = ["Nguyên liệu", "Đơn vị", .. m.ListDay.Select((d, i) => $"{WeekDays[i]} {Day(d)}"), "Tổng", "Đơn giá", "Thành tiền"];
                    for (int c = 0; c < head.Length; c++)
                    {
                        ws.Cell(5, c + 1).Value = head[c];
                    }
                    ws.Range(5, 1, 5, head.Length).Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(XLColor.FromHtml("#91AF42"));
                    int row = 6;
                    foreach (var l in s.ListLine)
                    {
                        ws.Cell(row, 1).Value = l.IngredientName ?? string.Empty;
                        ws.Cell(row, 2).Value = l.UnitName ?? string.Empty;
                        for (int i = 0; i < l.ListQuantity.Count; i++)
                        {
                            if (l.ListQuantity[i] > 0)
                            {
                                ws.Cell(row, 3 + i).Value = l.ListQuantity[i];
                            }
                        }
                        ws.Cell(row, 10).Value = l.Total;
                        if (l.UnitPrice is { } p)
                        {
                            ws.Cell(row, 11).Value = p;
                        }
                        ws.Cell(row, 12).Value = l.Amount;
                        row++;
                    }
                    ws.Cell(row, 1).Value = "Tổng cộng";
                    ws.Cell(row, 12).Value = s.TotalAmount;
                    ws.Range(row, 1, row, 12).Style.Font.SetBold();
                    ws.Range(6, 3, row, 12).Style.NumberFormat.Format = "#,##0.##";
                    ws.Columns().AdjustToContents();
                }
                using var ms = new MemoryStream();
                wb.SaveAs(ms);
                return Result<byte[]>.Success(ms.ToArray(), string.Empty);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportWeek: ", ex.ToString()));
                throw;
            }
        }

        private static string SheetName(string raw, HashSet<string> used)
        {
            string s = new([.. raw.Where(ch => !"[]:*?/\\".Contains(ch))]);
            s = s.Length > 28 ? s[..28] : s;
            string name = string.IsNullOrWhiteSpace(s) ? "NCC" : s;
            for (int i = 2; !used.Add(name); i++)
            {
                name = (s.Length > 25 ? s[..25] : s) + " " + i;
            }
            return name;
        }
    }
}
