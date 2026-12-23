using System.Globalization;
using System.Net;
using System.Text.Json;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// XNK-1.3 (làn B – D-218 g, h, i): bếp nhận <b>một lần cho cả ca</b> – mọi phiếu xuất <b>đã ghi sổ</b> của ca chưa nhận, một nút; ghi người nhận + giờ nhận lên
    /// từng phiếu (<c>MaterialIssue.KitchenReceivedBy / KitchenReceivedDate</c> – GAP-XNK-01), số nhận lên từng dòng (<c>MaterialIssueLine.ReceivedQuantity</c>).
    /// Số điền sẵn = số kho xuất; request chỉ gửi dòng sửa. Hàng kho xuất tiếp sau đó là phiếu mới chưa nhận → nhận riêng phần mới.
    /// Ca của phiếu = ca của lệnh SX (<c>ProductionOrder.ShiftId</c>) có mẻ nấu trong ngày (cùng cách nối của Việc kho hôm nay › Xuất cho bếp).
    /// Lệch &gt; <c>Prep:KitchenReceiveTolerancePercent</c> → báo nhóm <c>Issue:KitchenDiffAlertGroups</c>, kho bắt buộc xử lý:
    /// <list type="bullet">
    /// <item><b>Kho xuất sai</b> – bút toán ADJUSTMENT (<c>ReferenceType = MaterialIssue</c>, <c>ReferenceId</c> = phiếu, <c>Reason</c>) đưa phần chênh về / ra khỏi
    /// đúng lô, đơn giá bút toán gốc; số dòng phiếu sửa bằng số bếp nhận → tồn, giá vốn mẻ (CostingRules đọc dòng phiếu × đơn giá lô) và chứng từ kế toán (đọc sổ kho của phiếu) đổi theo.</item>
    /// <item><b>Hao hụt</b> – không đổi tồn (hàng đã ra khỏi kho), lý do bắt buộc.</item>
    /// </list>
    /// Kết quả xử lý (cả hai cách) ghi 1 dòng <c>AuditChange</c> (EntityName <see cref="DiffEntity"/>, IdChange = dòng phiếu, Action <see cref="DiffResolvedAction"/>,
    /// Changes = JSON số cũ / số mới / cách xử lý / lý do) – không thêm cột (docs/claude/xnk-1/lane-b.md "Quyết định tự chọn" 1). PROPOSED – BA/PO CONFIRM.
    /// </summary>
    public partial class MaterialIssueService
    {
        public const string DiffEntity = "MaterialIssueLine";
        public const string DiffResolvedAction = "KitchenDiffResolved";
        private const int DiffLookbackDays = 7;
        private static readonly JsonSerializerOptions DiffJson = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        /// <summary>Nội dung dòng AuditChange kết quả xử lý lệch.</summary>
        public sealed class KitchenDiffRecord
        {
            public string? Resolution { get; set; }
            public string? Reason { get; set; }
            public decimal Issued { get; set; }
            public decimal Received { get; set; }
        }

        private sealed record ShiftIssue(MaterialIssue Issue, string? ShiftCode, string? ShiftName);

        private sealed record Resolved(KitchenDiffRecord Record, Guid? By, DateTime At);

        // ------------------------------------------------------------------ đọc

        public async Task<IResults<KitchenShiftReceiveModel>> GetKitchenShifts(DateTime date)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime day = (date == default ? _clock.Today : date).Date;
                var (shifts, issues) = await KitchenShiftIssuesAsync(db, day, null, false);
                var issueModels = await IssueModelsAsync(db, [.. issues.Select(x => x.Issue)]);
                decimal tol = Math.Max(0m, _rules.Prep.KitchenReceiveTolerancePercent);
                var models = new List<KitchenShiftReceiveModel>();
                foreach (var s in shifts)
                {
                    var mine = issues.Where(x => (x.ShiftCode ?? string.Empty) == (s.Code ?? string.Empty)).Select(x => issueModels[x.Issue.Id]).ToList();
                    var pending = mine.Where(m => m.KitchenReceivedBy == null).ToList();
                    models.Add(new KitchenShiftReceiveModel
                    {
                        Date = day, ShiftCode = s.Code, ShiftName = s.Name ?? s.Code ?? "Không ca", TolerancePercent = tol,
                        CanReceive = pending.Count != 0, AllReceived = mine.Count != 0 && pending.Count == 0,
                        ListPending = pending, ListReceived = [.. mine.Where(m => m.KitchenReceivedBy != null)],
                    });
                }
                return new Results<KitchenShiftReceiveModel>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK), ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = models, TotalRecords = models.Count,
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetKitchenShifts: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Ca có mẻ nấu trong ngày (theo giờ bắt đầu ca) + phiếu xuất đã ghi sổ của các lệnh đó. <paramref name="onlyShift"/> = chỉ ca <paramref name="shiftCode"/>.</summary>
        private static async Task<(List<(string? Code, string? Name)> Shifts, List<ShiftIssue> Issues)> KitchenShiftIssuesAsync(DatabaseContext db, DateTime day, string? shiftCode, bool onlyShift)
        {
            DateTime end = day.AddDays(1);
            var orders = await (from b in db.ProductionBatch.AsNoTracking()
                                join o in db.ProductionOrder.AsNoTracking() on b.ProductionOrderId equals o.Id
                                join s in db.Shift.AsNoTracking() on o.ShiftId equals s.Id into sj
                                from s in sj.DefaultIfEmpty()
                                where !b.IsDeleted && !o.IsDeleted && b.Status != ProductionBatchStatus.Cancelled && b.StartDate >= day && b.StartDate < end
                                select new { OrderId = o.Id, Code = s != null ? s.Code : null, Name = s != null ? s.Name : null, Start = s != null ? s.StartTime : null }).Distinct().ToListAsync();
            if (onlyShift)
            {
                orders = [.. orders.Where(o => (o.Code ?? string.Empty) == (shiftCode ?? string.Empty))];
            }
            var shifts = orders.GroupBy(o => o.Code ?? string.Empty).Select(g => g.First())
                .OrderBy(s => s.Start ?? TimeSpan.MaxValue).ThenBy(s => s.Code).Select(s => (s.Code, s.Name)).ToList();
            var orderIds = orders.Select(o => o.OrderId).Distinct().ToList();
            if (orderIds.Count == 0)
            {
                return (shifts, []);
            }
            // XNK-1.8: không lọc theo ngày lập phiếu – lệnh đã giới hạn theo mẻ của ngày; kế hoạch ra lệnh sớm (7 ngày tới) lập phiếu ca từ nhiều ngày trước.
            var issues = await db.MaterialIssue.AsNoTracking()
                .Where(i => !i.IsDeleted && i.Status == MaterialIssueStatus.Issued && orderIds.Contains(i.ProductionOrderId))
                .ToListAsync();
            var byOrder = orders.GroupBy(o => o.OrderId).ToDictionary(g => g.Key, g => g.First());
            return (shifts, [.. issues.Select(i => new ShiftIssue(i, byOrder[i.ProductionOrderId].Code, byOrder[i.ProductionOrderId].Name))
                .OrderBy(x => x.Issue.IssueNumber ?? x.Issue.IssueNo, StringComparer.Ordinal)]);
        }

        /// <summary>Phiếu → model (dòng, kho, người xuất = người ghi bút toán ISSUE đầu tiên, người bếp nhận).</summary>
        private async Task<Dictionary<Guid, KitchenShiftIssueModel>> IssueModelsAsync(DatabaseContext db, List<MaterialIssue> issues)
        {
            var result = new Dictionary<Guid, KitchenShiftIssueModel>();
            if (issues.Count == 0)
            {
                return result;
            }
            var ids = issues.Select(i => i.Id).ToList();
            var lines = await db.MaterialIssueLine.AsNoTracking().Where(l => ids.Contains(l.MaterialIssueId) && !l.IsDeleted && l.Quantity > 0).ToListAsync();
            var ingIds = lines.Select(l => l.IngredientId).Distinct().ToList();
            var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => new { i.Code, i.Name, i.StorageType });
            var unitIds = lines.Select(l => l.UnitId).Distinct().ToList();
            var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
            var lotIds = lines.Select(l => l.MaterialLotId ?? l.LotId).Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
            var lots = await db.MaterialLot.AsNoTracking().Where(l => lotIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.LotNumber ?? l.LotNo);
            var whIds = issues.Select(i => i.WarehouseId).Distinct().ToList();
            var whs = await db.Warehouse.AsNoTracking().Where(w => whIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.Name ?? w.Code);
            var issuedBy = await IssuedByAsync(db, issues);
            var actors = await XnkKitchenActorRules.LoadAsync(db, issuedBy.Values.Select(v => (Guid?)v.User).Concat(issues.Select(i => i.KitchenReceivedBy)));
            decimal tol = Math.Max(0m, _rules.Prep.KitchenReceiveTolerancePercent);
            foreach (var i in issues)
            {
                result[i.Id] = new KitchenShiftIssueModel
                {
                    MaterialIssueId = i.Id, IssueNumber = i.IssueNumber ?? i.IssueNo, IssueKind = i.IssueKind, IssueKindName = MaterialIssueKind.Label(i.IssueKind),
                    WarehouseName = whs.GetValueOrDefault(i.WarehouseId), BatchNumber = i.IssueKind == MaterialIssueKind.Shift ? null : BatchOf(i),
                    IssuedBy = issuedBy.TryGetValue(i.Id, out var by) ? XnkKitchenActorRules.Actor(actors, by.User, by.At) : null,
                    KitchenReceivedBy = i.KitchenReceivedDate != null ? XnkKitchenActorRules.Actor(actors, i.KitchenReceivedBy, i.KitchenReceivedDate) : null,
                    ListLine = [.. lines.Where(l => l.MaterialIssueId == i.Id).Select(l =>
                    {
                        var ing = ings.GetValueOrDefault(l.IngredientId);
                        Guid? lot = l.MaterialLotId ?? l.LotId;
                        decimal? pct = l.ReceivedQuantity is { } r ? Pct(l.Quantity, r) : null;
                        return new KitchenShiftLineModel
                        {
                            MaterialIssueLineId = l.Id, IngredientId = l.IngredientId, IngredientCode = ing?.Code, IngredientName = ing?.Name, UnitName = units.GetValueOrDefault(l.UnitId),
                            LotNumber = lot != null ? lots.GetValueOrDefault(lot.Value) : null, IssuedQuantity = l.Quantity, ReceivedQuantity = l.ReceivedQuantity,
                            DifferencePercent = pct, OverTolerance = pct is { } p && Math.Abs(p) > tol, IsFrozen = KitchenReceiveTags.IsFrozen(ing?.StorageType),
                        };
                    }).OrderBy(l => l.IngredientName, StringComparer.CurrentCulture)],
                };
            }
            return result;
        }

        /// <summary>Người xuất (D-218 i) = người ghi bút toán ISSUE đầu tiên của phiếu; phiếu không có bút toán → người sửa phiếu cuối.</summary>
        private static async Task<Dictionary<Guid, (Guid User, DateTime At)>> IssuedByAsync(DatabaseContext db, List<MaterialIssue> issues)
        {
            var ids = issues.Select(i => i.Id).ToList();
            var tx = (await db.InventoryTransaction.AsNoTracking()
                    .Where(t => !t.IsDeleted && t.ReferenceType == InventoryReferenceType.MaterialIssue && t.ReferenceId != null && ids.Contains(t.ReferenceId.Value)
                                && t.TransactionType == "ISSUE" && t.CreatedBy != null)
                    .Select(t => new { Id = t.ReferenceId!.Value, User = t.CreatedBy!.Value, t.CreatedDate }).ToListAsync())
                .GroupBy(t => t.Id).ToDictionary(g => g.Key, g => { var f = g.OrderBy(x => x.CreatedDate).First(); return (f.User, f.CreatedDate); });
            foreach (var i in issues.Where(i => !tx.ContainsKey(i.Id) && i.ModifiedBy != null))
            {
                tx[i.Id] = (i.ModifiedBy!.Value, i.ModifiedDate ?? i.IssueDate);
            }
            return tx;
        }

        private static decimal Pct(decimal issued, decimal received) => issued > 0 ? Math.Round((received - issued) / issued * 100m, 2) : received > 0 ? 100m : 0m;

        private bool OverTolerance(decimal issued, decimal received) => issued != received && Math.Abs(Pct(issued, received)) > Math.Max(0m, _rules.Prep.KitchenReceiveTolerancePercent);

        private static string Num(decimal v) => v.ToString("#,##0.###", ViCulture);

        // ------------------------------------------------------------------ bếp nhận cả ca

        public async Task<IResult<KitchenShiftReceiveResultModel>> KitchenReceiveShift(KitchenShiftReceiveRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                Guid actor = _batches.Value.RequireActorUserId();
                var db = _unitOfWork.DbContext;
                DateTime day = (request.Date == default ? _clock.Today : request.Date).Date;
                string? shift = string.IsNullOrWhiteSpace(request.ShiftCode) ? null : request.ShiftCode.Trim();
                // Hai người bấm cùng lúc cho một ca: chạy lần lượt, người sau đọc lại thấy phiếu đã nhận → báo "đã được … nhận".
                await DbLocks.AcquireAsync(db, $"KitchenShift:{day:yyyyMMdd}:{shift}");
                var (_, scoped) = await KitchenShiftIssuesAsync(db, day, shift, true);
                var wanted = (request.ListMaterialIssueId ?? []).Distinct().ToList();
                var target = scoped.Where(x => wanted.Count == 0 ? x.Issue.KitchenReceivedDate == null : wanted.Contains(x.Issue.Id)).Select(x => x.Issue).ToList();
                if (wanted.Count != 0 && target.Count != wanted.Count)
                {
                    return Fail(ConstantHelper.Message.XnkBKitchenIssueNotInShift);
                }
                var done = (wanted.Count == 0 ? scoped.Select(x => x.Issue) : target).Where(i => i.KitchenReceivedDate != null).OrderByDescending(i => i.KitchenReceivedDate).FirstOrDefault();
                if (target.Count == 0 || (wanted.Count != 0 && done != null))
                {
                    if (done == null)
                    {
                        return Fail(ConstantHelper.Message.XnkKitchenNothingToReceive);
                    }
                    var names = await XnkKitchenActorRules.LoadAsync(db, [done.KitchenReceivedBy]);
                    string who = done.KitchenReceivedBy is { } u && names.TryGetValue(u, out var n) ? n.Name : "người khác";
                    return Fail(string.Format(ConstantHelper.Message.XnkKitchenAlreadyReceived, who, done.KitchenReceivedDate!.Value.ToString("HH:mm dd/MM", ViCulture)));
                }
                var ids = target.Select(i => i.Id).ToList();
                var lines = await db.MaterialIssueLine.Where(l => ids.Contains(l.MaterialIssueId) && !l.IsDeleted && l.Quantity > 0).ToListAsync();
                var input = (request.ListLine ?? []).GroupBy(l => l.MaterialIssueLineId).ToDictionary(g => g.Key, g => g.Last().ReceivedQuantity);
                if (input.Keys.Any(k => !lines.Any(l => l.Id == k)))
                {
                    return Fail(ConstantHelper.Message.XnkBKitchenLineInvalid);
                }
                if (input.Values.Any(v => v < 0))
                {
                    return Fail(ConstantHelper.Message.XnkBKitchenQtyInvalid);
                }
                DateTime now = _clock.Now;
                foreach (var line in lines)
                {
                    // Số rã đông (ThawedQuantity) giữ nguyên – phần rã đông làm ở bước Nấu.
                    KitchenReceiveTags.Write(line, input.TryGetValue(line.Id, out var q) ? ProductionRules.Round4(q) : line.Quantity, line.ThawedQuantity);
                }
                var tracked = await db.MaterialIssue.Where(i => ids.Contains(i.Id)).ToListAsync();
                foreach (var issue in tracked)
                {
                    issue.KitchenReceivedBy = actor;
                    issue.KitchenReceivedDate = now;
                }
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();

                var result = new KitchenShiftReceiveResultModel { IssueCount = tracked.Count, LineCount = lines.Count };
                var diffLines = lines.Where(l => l.ReceivedQuantity is { } r && r != l.Quantity).ToList();
                var over = diffLines.Where(l => OverTolerance(l.Quantity, l.ReceivedQuantity!.Value)).Select(l => l.Id).ToHashSet();
                result.SmallDiffCount = diffLines.Count - over.Count;
                if (over.Count != 0)
                {
                    result.ListDiff = await DiffModelsAsync(db, over);
                    await NotifyKitchenDiffAsync(db, result.ListDiff, day, shift);
                }
                decimal tol = Math.Max(0m, _rules.Prep.KitchenReceiveTolerancePercent);
                string suffix = over.Count == 0 ? string.Empty : string.Format(ConstantHelper.Message.XnkBKitchenDiffSuffix, over.Count, tol.ToString("0.##", ViCulture));
                return Result<KitchenShiftReceiveResultModel>.Success(result, string.Format(ConstantHelper.Message.XnkKitchenReceived, tracked.Count, suffix));
            }
            catch (Exception ex)
            {
                _unitOfWork.RollbackTransaction();
                Log.Error(string.Concat("[", GetType().Name, "]", " KitchenReceiveShift: ", ex.ToString()));
                throw;
            }

            IResult<KitchenShiftReceiveResultModel> Fail(string message)
            {
                _unitOfWork.RollbackTransaction();
                return Result<KitchenShiftReceiveResultModel>.Fail(message);
            }
        }

        private async Task NotifyKitchenDiffAsync(DatabaseContext db, List<KitchenIssueDiffModel> diffs, DateTime day, string? shift)
        {
            try
            {
                var users = await RecipientResolver.UsersInGroupsAsync(db, _rules.Issue.KitchenDiffAlertGroups ?? []);
                if (users.Count == 0)
                {
                    return;
                }
                string head = $"⚖️ Bếp nhận lệch số kho xuất – {diffs[0].ShiftName ?? shift ?? "ca"} ngày {day:dd/MM}:";
                var rows = diffs.Select(d => $"{d.IngredientName}: kho xuất {Num(d.IssuedQuantity)}, bếp nhận {Num(d.ReceivedQuantity)} {d.UnitName} ({(d.DifferencePercent > 0 ? "+" : "")}{d.DifferencePercent.ToString("0.#", ViCulture)}%) – phiếu {d.IssueNumber}");
                await BusinessNotifier.SafeEnqueueAsync(_notifications, new NotificationRequest
                {
                    Template = NotificationCatalog.ManualText, UserIds = users, BotCode = MessagingCode.BotVanHanh,
                    Data = new { text = head + "\n- " + string.Join("\n- ", rows) + "\nXử lý ở Việc kho hôm nay › Xuất cho bếp: Kho xuất sai hoặc Hao hụt." },
                    IdempotencyKey = $"KDIFF:{day:yyyyMMdd}:{shift}:{_clock.Now:yyyyMMddHHmm}", CorrelationId = $"kdiff:{day:yyyyMMdd}:{shift}",
                });
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[MaterialIssueService] NotifyKitchenDiff");
            }
        }

        // ------------------------------------------------------------------ kho xử lý lệch

        public async Task<IResults<KitchenIssueDiffModel>> GetKitchenDiffs(DateTime? fromDate, bool onlyOpen)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                Guid actor = _batches.Value.RequireActorUserId();
                var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, actor);
                DateTime sinceDay = (fromDate ?? _clock.Today.AddDays(-DiffLookbackDays)).Date;
                var lineIds = await WarehouseScope.Apply(
                        from i in db.MaterialIssue.AsNoTracking()
                        join l in db.MaterialIssueLine.AsNoTracking() on i.Id equals l.MaterialIssueId
                        where !i.IsDeleted && !l.IsDeleted && i.Status == MaterialIssueStatus.Issued && i.KitchenReceivedDate != null && i.KitchenReceivedDate >= sinceDay && l.ReceivedQuantity != null
                        select new { l.Id, i.WarehouseId }, allowed, x => x.WarehouseId)
                    .Select(x => x.Id).ToListAsync();
                var list = (await DiffModelsAsync(db, [.. lineIds]))
                    .Where(d => !onlyOpen || (d.MustResolve && d.Resolution == null))
                    .OrderBy(d => d.Resolution != null).ThenByDescending(d => d.KitchenReceivedBy?.Date).ThenBy(d => d.IngredientName).ToList();
                return new Results<KitchenIssueDiffModel>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK), ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = list.Count,
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetKitchenDiffs: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Dòng lệch (số nhận ≠ số xuất, hoặc đã xử lý – lấy số cũ trong bản ghi xử lý) của các dòng phiếu <paramref name="lineIds"/>.</summary>
        private async Task<List<KitchenIssueDiffModel>> DiffModelsAsync(DatabaseContext db, HashSet<Guid> lineIds)
        {
            if (lineIds.Count == 0)
            {
                return [];
            }
            var ids = lineIds.ToList();
            var lines = await db.MaterialIssueLine.AsNoTracking().Where(l => ids.Contains(l.Id)).ToListAsync();
            var issueIds = lines.Select(l => l.MaterialIssueId).Distinct().ToList();
            var issues = await db.MaterialIssue.AsNoTracking().Where(i => issueIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
            var records = await ResolutionsAsync(db, ids);
            var orderIds = issues.Values.Select(i => i.ProductionOrderId).Distinct().ToList();
            var orderShift = await (from o in db.ProductionOrder.AsNoTracking()
                                    join s in db.Shift.AsNoTracking() on o.ShiftId equals s.Id into sj
                                    from s in sj.DefaultIfEmpty()
                                    where orderIds.Contains(o.Id)
                                    select new { o.Id, Code = s != null ? s.Code : null, Name = s != null ? s.Name : null }).ToDictionaryAsync(x => x.Id);
            var batchDay = (await db.ProductionBatch.AsNoTracking().Where(b => orderIds.Contains(b.ProductionOrderId) && !b.IsDeleted)
                    .Select(b => new { b.ProductionOrderId, b.StartDate }).ToListAsync())
                .GroupBy(b => b.ProductionOrderId).ToDictionary(g => g.Key, g => g.Min(b => b.StartDate));
            var ingIds = lines.Select(l => l.IngredientId).Distinct().ToList();
            var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name);
            var unitIds = lines.Select(l => l.UnitId).Distinct().ToList();
            var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
            var whIds = issues.Values.Select(i => i.WarehouseId).Distinct().ToList();
            var whs = await db.Warehouse.AsNoTracking().Where(w => whIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.Name ?? w.Code);
            var issuedBy = await IssuedByAsync(db, [.. issues.Values]);
            var actors = await XnkKitchenActorRules.LoadAsync(db, issuedBy.Values.Select(v => (Guid?)v.User).Concat(issues.Values.Select(i => i.KitchenReceivedBy)).Concat(records.Values.Select(r => r.By)));
            decimal tol = Math.Max(0m, _rules.Prep.KitchenReceiveTolerancePercent);
            var result = new List<KitchenIssueDiffModel>();
            foreach (var l in lines)
            {
                if (!issues.TryGetValue(l.MaterialIssueId, out var i) || l.ReceivedQuantity is not { } received)
                {
                    continue;
                }
                var rec = records.GetValueOrDefault(l.Id);
                decimal issued = rec?.Record.Issued ?? l.Quantity;
                received = rec?.Record.Received ?? received;
                if (rec == null && issued == received)
                {
                    continue;
                }
                decimal pct = Pct(issued, received);
                var sh = orderShift.GetValueOrDefault(i.ProductionOrderId);
                result.Add(new KitchenIssueDiffModel
                {
                    MaterialIssueLineId = l.Id, MaterialIssueId = i.Id, IssueNumber = i.IssueNumber ?? i.IssueNo,
                    Date = batchDay.TryGetValue(i.ProductionOrderId, out var d) ? d.Date : i.IssueDate.Date, ShiftCode = sh?.Code, ShiftName = sh?.Name ?? sh?.Code,
                    WarehouseName = whs.GetValueOrDefault(i.WarehouseId), IngredientName = ings.GetValueOrDefault(l.IngredientId), UnitName = units.GetValueOrDefault(l.UnitId),
                    IssuedQuantity = issued, ReceivedQuantity = received, DifferenceQuantity = received - issued, DifferencePercent = pct, MustResolve = Math.Abs(pct) > tol,
                    Resolution = rec?.Record.Resolution, ResolutionName = rec == null ? null : KitchenDiffResolution.Label(rec.Record.Resolution), Reason = rec?.Record.Reason,
                    IssuedBy = issuedBy.TryGetValue(i.Id, out var by) ? XnkKitchenActorRules.Actor(actors, by.User, by.At) : null,
                    KitchenReceivedBy = XnkKitchenActorRules.Actor(actors, i.KitchenReceivedBy, i.KitchenReceivedDate),
                    ResolvedBy = rec == null ? null : XnkKitchenActorRules.Actor(actors, rec.By, rec.At),
                });
            }
            return result;
        }

        private static async Task<Dictionary<Guid, Resolved>> ResolutionsAsync(DatabaseContext db, List<Guid> lineIds)
        {
            var rows = await db.AuditChange.AsNoTracking()
                .Where(a => !a.IsDeleted && a.EntityName == DiffEntity && a.Action == DiffResolvedAction && a.IdChange != null && lineIds.Contains(a.IdChange.Value))
                .Select(a => new { Id = a.IdChange!.Value, a.Changes, a.CreatedBy, a.CreatedDate }).ToListAsync();
            var result = new Dictionary<Guid, Resolved>();
            foreach (var r in rows.GroupBy(r => r.Id).Select(g => g.OrderBy(x => x.CreatedDate).First()))
            {
                KitchenDiffRecord? rec;
                try
                {
                    rec = JsonSerializer.Deserialize<KitchenDiffRecord>(r.Changes ?? "{}", DiffJson);
                }
                catch (JsonException)
                {
                    rec = null;
                }
                result[r.Id] = new Resolved(rec ?? new KitchenDiffRecord(), r.CreatedBy, r.CreatedDate);
            }
            return result;
        }

        public async Task<IResult<string>> ResolveKitchenDiff(KitchenIssueDiffResolveRequest request)
        {
            string? resolution = request.Resolution?.Trim().ToUpperInvariant();
            string? reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
            if (resolution != KitchenDiffResolution.WrongIssue && resolution != KitchenDiffResolution.Loss)
            {
                return Result<string>.Fail(ConstantHelper.Message.XnkDiffResolutionInvalid);
            }
            if (resolution == KitchenDiffResolution.Loss && (reason == null || reason.Length < 3))
            {
                return Result<string>.Fail(ConstantHelper.Message.XnkDiffReasonRequired);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                Guid actor = _batches.Value.RequireActorUserId();
                var db = _unitOfWork.DbContext;
                var lineId = await db.MaterialIssueLine.AsNoTracking().Where(l => l.Id == request.MaterialIssueLineId && !l.IsDeleted).Select(l => (Guid?)l.MaterialIssueId).FirstOrDefaultAsync();
                if (lineId is { } issueId)
                {
                    await DbLocks.DocumentAsync(db, "MaterialIssue", issueId); // 2 người xử lý cùng dòng / hủy phiếu cùng lúc chạy lần lượt.
                }
                var line = await db.MaterialIssueLine.FirstOrDefaultAsync(l => l.Id == request.MaterialIssueLineId && !l.IsDeleted);
                var issue = line == null ? null : await db.MaterialIssue.AsNoTracking().FirstOrDefaultAsync(i => i.Id == line.MaterialIssueId && !i.IsDeleted);
                if (line == null || issue == null || issue.Status != MaterialIssueStatus.Issued || issue.KitchenReceivedDate == null || line.ReceivedQuantity is not { } received)
                {
                    return Fail(ConstantHelper.Message.XnkBDiffNotFound);
                }
                var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, actor);
                if (allowed != null && !allowed.Contains(issue.WarehouseId))
                {
                    return Fail(ConstantHelper.Message.XnkBDiffNotFound);
                }
                if ((await ResolutionsAsync(db, [line.Id])).Count != 0)
                {
                    return Fail(ConstantHelper.Message.XnkDiffAlreadyResolved);
                }
                decimal issued = line.Quantity;
                if (!OverTolerance(issued, received))
                {
                    return Fail(issued == received ? ConstantHelper.Message.XnkBDiffNotFound : ConstantHelper.Message.XnkBDiffWithinTolerance);
                }
                if (await AccountingPeriodRules.LockedMessageAsync(db, issue.IssueDate, "sửa số xuất") is { } periodLocked)
                {
                    return Fail(periodLocked);
                }
                string name = await db.Ingredient.AsNoTracking().Where(i => i.Id == line.IngredientId).Select(i => i.Name).FirstOrDefaultAsync() ?? string.Empty;
                string unit = await db.UnitMeasure.AsNoTracking().Where(u => u.Id == line.UnitId).Select(u => u.Name ?? u.Code).FirstOrDefaultAsync() ?? string.Empty;
                string number = issue.IssueNumber ?? issue.IssueNo ?? issue.Id.ToString("N")[..8];
                string message;
                if (resolution == KitchenDiffResolution.Loss)
                {
                    if (received > issued)
                    {
                        return Fail(ConstantHelper.Message.XnkBDiffLossNeedsShortage);
                    }
                    message = string.Format(ConstantHelper.Message.XnkBDiffLossDone, name, Num(issued - received), unit);
                }
                else
                {
                    reason ??= ConstantHelper.Message.XnkBDiffWrongIssueReason;
                    string? error = await AdjustIssuedAsync(db, issue, line, received, number, reason, name);
                    if (error != null)
                    {
                        return Fail(error);
                    }
                    line.Quantity = received;
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                    await ReservationRules.ReallocateAsync(db, [line.IngredientId], _clock.Today);
                    message = string.Format(ConstantHelper.Message.XnkBDiffWrongIssueDone, name, Num(issued), Num(received), unit);
                }
                db.AuditChange.Add(new AuditChange
                {
                    Id = Guid.NewGuid(), IdChange = line.Id, EntityName = DiffEntity, Action = DiffResolvedAction,
                    Changes = JsonSerializer.Serialize(new KitchenDiffRecord { Resolution = resolution, Reason = reason, Issued = issued, Received = received }, DiffJson),
                    CreatedDate = _clock.Now, CreatedBy = actor, IsDeleted = false,
                });
                await db.SaveChangesAsync();
                _unitOfWork.CommitTransaction();
                return Result<string>.Success(line.Id.ToString(), message);
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                return Result<string>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                _unitOfWork.RollbackTransaction();
                Log.Error(string.Concat("[", GetType().Name, "]", " ResolveKitchenDiff: ", ex.ToString()));
                throw;
            }

            IResult<string> Fail(string message)
            {
                _unitOfWork.RollbackTransaction();
                return Result<string>.Fail(message);
            }
        }

        /// <summary>
        /// Kho xuất sai: bút toán ADJUSTMENT cho phần chênh (số xuất − số bếp nhận) trên đúng lô của dòng, đơn giá bút toán ISSUE gốc.
        /// Xuất thừa trên giấy (bếp nhận ít hơn) → nhập lại vào vị trí đã xuất nhiều nhất; bếp nhận nhiều hơn → trừ thêm theo khả dụng các vị trí của lô.
        /// </summary>
        private async Task<string?> AdjustIssuedAsync(DatabaseContext db, MaterialIssue issue, MaterialIssueLine line, decimal received, string number, string reason, string name)
        {
            decimal delta = line.Quantity - received;
            var original = await db.InventoryTransaction.AsNoTracking()
                .Where(t => !t.IsDeleted && t.ReferenceType == InventoryReferenceType.MaterialIssue && t.ReferenceId == issue.Id && t.TransactionType == "ISSUE"
                            && t.IngredientId == line.IngredientId && t.MaterialLotId == line.MaterialLotId)
                .OrderByDescending(t => t.QuantityOut).ToListAsync();
            decimal? unitCost = original.FirstOrDefault()?.UnitCost
                ?? (line.MaterialLotId is { } lotId ? await db.MaterialLot.AsNoTracking().Where(l => l.Id == lotId).Select(l => l.UnitCost).FirstOrDefaultAsync() : null);
            string note = $"Kho xuất sai {number}: sửa số xuất {Num(line.Quantity)} → {Num(received)} theo số bếp nhận";
            var chunks = new List<(Guid? Location, decimal In, decimal Out)>();
            if (delta > 0)
            {
                chunks.Add((original.FirstOrDefault()?.StorageLocationId, delta, 0m));
            }
            else
            {
                var balances = await db.InventoryBalance.AsNoTracking()
                    .Where(b => !b.IsDeleted && b.WarehouseId == issue.WarehouseId && b.IngredientId == line.IngredientId && b.MaterialLotId == line.MaterialLotId).ToListAsync();
                var plan = InventoryLotRules.AllocateOverLocations(balances, -delta);
                if (plan.Count == 0)
                {
                    return string.Format(ConstantHelper.Message.XnkBDiffWrongIssueShort, name, Num(balances.Sum(b => Math.Max(b.AvailableQuantity, 0))), Num(-delta));
                }
                chunks.AddRange(plan.Select(p => (p.StorageLocationId, 0m, p.Quantity)));
            }
            foreach (var (location, qtyIn, qtyOut) in chunks)
            {
                await _inventoryLedgerService.PostAsync(new InventoryPostRequest
                {
                    TransactionType = InventoryLedgerService.AdjustmentType, TransactionNumber = number + "-DC", TransactionDate = _clock.Now,
                    WarehouseId = issue.WarehouseId, StorageLocationId = location, IngredientId = line.IngredientId, MaterialLotId = line.MaterialLotId, UnitId = line.UnitId,
                    QuantityIn = qtyIn, QuantityOut = qtyOut, UnitCost = unitCost,
                    ReferenceType = InventoryReferenceType.MaterialIssue, ReferenceId = issue.Id, Reason = reason, Note = note,
                });
            }
            return null;
        }
    }

    /// <summary>
    /// XNK-1 (D-218 i): người làm một bước – tên ("Họ tên (tài khoản)") + vai trò (tên nhóm người dùng) + giờ, tự lấy theo tài khoản. Dùng chung cho chứng từ (làn D).
    /// </summary>
    public static class XnkKitchenActorRules
    {
        public static async Task<Dictionary<Guid, (string Name, string? Roles)>> LoadAsync(DatabaseContext db, IEnumerable<Guid?> ids)
        {
            var list = ids.Where(x => x != null && x != Guid.Empty).Select(x => x!.Value).Distinct().ToList();
            var result = new Dictionary<Guid, (string, string?)>();
            if (list.Count == 0)
            {
                return result;
            }
            var names = await CommonAccess.UserNamesAsync(db, list.Select(x => (Guid?)x));
            var roles = (await (from c in db.UserClaim.AsNoTracking()
                                join g in db.UserGroup.AsNoTracking() on c.UserGroupId equals g.Id
                                where !c.IsDeleted && !g.IsDeleted && c.UserId != null && list.Contains(c.UserId.Value)
                                select new { User = c.UserId!.Value, g.Name }).ToListAsync())
                .GroupBy(x => x.User).ToDictionary(g => g.Key, g => string.Join(", ", g.Select(x => x.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().OrderBy(n => n)));
            foreach (Guid id in list)
            {
                result[id] = (names.GetValueOrDefault(id) ?? "–", roles.GetValueOrDefault(id) is { Length: > 0 } r ? r : null);
            }
            return result;
        }

        public static XnkActorModel Actor(Dictionary<Guid, (string Name, string? Roles)> actors, Guid? userId, DateTime? at)
            => userId is { } id && actors.TryGetValue(id, out var a)
                ? new XnkActorModel { UserId = id, FullName = a.Name, RoleName = a.Roles, Date = at }
                : new XnkActorModel { UserId = userId, Date = at };
    }
}
