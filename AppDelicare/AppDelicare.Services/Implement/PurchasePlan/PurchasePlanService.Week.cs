using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement.PurchasePlan
{
    /// <summary>
    /// PM-1.1 (D-180 b, j): tab "Kế hoạch mua" của màn Mua hàng – lưới nguyên liệu × ngày giao (mặc định từ mai, 9 ngày), mỗi ô một số:
    /// <b>thiếu</b> (đỏ – cần lập phiếu), <b>dư</b> (tím – đã đặt nhiều hơn cần), <b>chờ duyệt</b> (vàng – nằm trên phiếu chưa quyết), <b>đủ</b>.
    /// MỘT nguồn số với job nhắc + Việc của tôi: thiếu = <c>PlanHorizonAsync</c> (tồn + hàng về + dòng phiếu chờ duyệt) <b>không trừ yêu cầu mua Nháp</b>
    /// (yêu cầu chỉ là gợi ý – ô = max(thiếu tính, số yêu cầu)); dư = công thức <c>DecreaseSuggestionsAsync</c> mở rộng cho đơn Đã duyệt + Đã gửi chưa nhận.
    /// Chỉ đọc – không lập chứng từ (lập phiếu ở PurchaseRequest/CreateSlip).
    /// </summary>
    public sealed partial class PurchasePlanService
    {
        private const int WeekPlanDefaultDays = 9;

        private sealed class WeekRun
        {
            public PurchaseWeekPlanModel Model { get; } = new();
            /// <summary>NCC đơn đã đặt lớn nhất theo nguyên liệu × ngày (dòng giảm gợi ý đúng NCC).</summary>
            public Dictionary<(Guid, DateTime), Guid> OrderedSupplier { get; } = [];
            /// <summary>MH-1.2: kết quả tính nhu cầu nhiều ngày (ô tương lai) – tab Nguyên liệu đọc tồn / đang về / cách ra số.</summary>
            public MaterialHorizonModel Horizon { get; set; } = new();
        }

        public async Task<IResult<PurchaseWeekPlanModel>> GetWeekPlan(PurchaseWeekPlanRequest request)
        {
            try
            {
                var (run, error) = await WeekAsync(request ?? new PurchaseWeekPlanRequest());
                return error != null ? Result<PurchaseWeekPlanModel>.Fail(error) : Result<PurchaseWeekPlanModel>.Success(run!.Model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeekPlan: ", ex.ToString()));
                throw;
            }
        }

        private async Task<(WeekRun? Run, string? Error)> WeekAsync(PurchaseWeekPlanRequest request)
        {
            var db = unitOfWork.DbContext;
            DateTime today = clock.Today, now = clock.Now;
            // SCM-WEEK-NAV (anh chốt 18/12 – kỳ từng tuần ◀ ▶): xem được tuần này / tuần trước. Ngày đã qua + hôm nay chỉ để xem (nhu cầu · đã đặt · đã nhận), không tính thiếu / dư.
            DateTime start = (request.FromDate ?? today.AddDays(1)).Date;
            int days = Math.Clamp(request.Days ?? WeekPlanDefaultDays, 1, 31);
            DateTime to = start.AddDays(days - 1);
            DateTime futureStart = start > today ? start : today.AddDays(1), pastEnd = to < today ? to : today;
            TimeSpan cutoff = PurchasePlanRules.ParseTime(_plan.SupplierCutoffTime, new TimeSpan(20, 0, 0));

            // Yêu cầu mua = đề nghị Nháp (mọi nguồn) – loại khỏi phép tính thiếu, hiện ở ô làm nguồn gợi ý. Dòng đã lên phiếu ([LEN_PHIEU:], yêu cầu có thể đã "Đã lập")
            // vẫn là nhu cầu của ô: phiếu / đơn đã phủ → không thiếu, không tính dư; phiếu bị từ chối → hiện lại thiếu (D-180 j – một nguồn số).
            var requestRows = await (from l in db.PurchaseRequestLine.AsNoTracking()
                                     join p in db.PurchaseRequest.AsNoTracking() on l.PurchaseRequestId equals p.Id
                                     where !l.IsDeleted && !p.IsDeleted && l.Quantity > 0 && l.LineKind != PurchaseLineKind.Decrease
                                         && (p.Status == PurchaseRequestStatus.Draft || (p.Status == PurchaseRequestStatus.Converted && l.SlipRequestId != null))
                                         && p.RequestKind != PurchaseRequestKind.Slip
                                         && (l.DecisionStatus == null || l.DecisionStatus != PurchaseSlipRules.Rejected) // MH-1.8: kinh doanh đã từ chối
                                     select new { PrId = p.Id, LineId = l.Id, Number = p.RequestNumber ?? p.RequestNo, PrKind = p.RequestKind, PrNote = p.Note, l.IngredientId, l.Quantity,
                                         Unit = l.UnitId != Guid.Empty ? l.UnitId : l.UomId, Day = (l.RequiredDate ?? p.RequiredDate ?? p.RequestDate).Date }).ToListAsync();
            var draftIds = await db.PurchaseRequest.AsNoTracking().Where(p => !p.IsDeleted && p.Status == PurchaseRequestStatus.Draft
                && p.RequestKind != PurchaseRequestKind.Slip).Select(p => p.Id).ToListAsync();

            var horizon = new MaterialHorizonModel();
            if (futureStart <= to)
            {
                var (h, error) = await materialRequirementService.PlanHorizonAsync(
                    new MaterialHorizonRequest { FromDate = futureStart, Days = (to - futureStart).Days + 1, OrganizationUnitId = request.OrganizationUnitId, ConfirmedOnly = request.ConfirmedOnly },
                    draftIds, null, request.IncludeDishUse);
                if (h == null)
                {
                    return (null, error);
                }
                horizon = h;
            }
            // Ngày đã qua / hôm nay: nhu cầu theo suất (cùng hàm MRP), không dùng tồn dự kiến.
            var pastNeed = new Dictionary<(Guid, DateTime), decimal>();
            var pastItems = new List<MaterialHorizonItemModel>();
            if (start <= pastEnd)
            {
                var (ph, perror) = await materialRequirementService.PlanHorizonAsync(
                    new MaterialHorizonRequest { FromDate = start, Days = (pastEnd - start).Days + 1, OrganizationUnitId = request.OrganizationUnitId }, draftIds);
                if (ph == null)
                {
                    return (null, perror);
                }
                foreach (var it in ph.ListItem)
                {
                    pastItems.Add(it);
                    foreach (var c in it.ListDay)
                    {
                        pastNeed[(it.IngredientId, c.Date.Date)] = c.Required;
                    }
                }
            }

            var run = new WeekRun { Horizon = horizon };
            var m = run.Model;
            m.Today = today;
            m.FromDate = start;
            m.ToDate = to;
            m.CutoffTime = _plan.SupplierCutoffTime;
            m.ListWarning = [.. horizon.ListWarning.Concat(horizon.ListDay.SelectMany(d => d.ListWarning)).Distinct()];
            for (DateTime d = start; d <= to; d = d.AddDays(1))
            {
                DateTime deadline = PurchaseSlipRules.DeadlineOf(d, cutoff);
                m.ListDay.Add(new PurchaseWeekDayModel { Date = d, DeadlineAt = deadline, IsTomorrow = d == today.AddDays(1), IsLate = deadline <= now, IsPast = d <= today });
            }

            // Đã đặt: đơn Đã duyệt / Đã gửi / Nhận một phần, ngày giao trong kỳ.
            var orderRows = await (from l in db.PurchaseOrderLine.AsNoTracking()
                                   join o in db.PurchaseOrder.AsNoTracking() on l.PurchaseOrderId equals o.Id
                                   where !l.IsDeleted && !o.IsDeleted && l.Quantity > 0
                                       && (o.Status == PurchaseOrderStatus.Approved || o.Status == PurchaseOrderStatus.Sent || o.Status == PurchaseOrderStatus.PartiallyReceived
                                           || ((o.Status == PurchaseOrderStatus.Received || o.Status == PurchaseOrderStatus.Closed) && (o.ExpectedDeliveryDate ?? o.ExpectedDate) <= today))
                                       && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= start && (o.ExpectedDeliveryDate ?? o.ExpectedDate) <= to
                                   select new { l.IngredientId, l.Quantity, Unit = l.UnitId != Guid.Empty ? l.UnitId : l.UomId, o.SupplierId, Day = (o.ExpectedDeliveryDate ?? o.ExpectedDate)!.Value }).ToListAsync();
            // Dòng phiếu mua chờ duyệt (chưa quyết): dương = chờ duyệt, âm = chờ duyệt giảm.
            var pendingRows = (await (from l in db.PurchaseRequestLine.AsNoTracking()
                                      join p in db.PurchaseRequest.AsNoTracking() on l.PurchaseRequestId equals p.Id
                                      where !l.IsDeleted && !p.IsDeleted && p.Status == PurchaseRequestStatus.PendingApproval && p.RequestKind == PurchaseRequestKind.Slip
                                          && l.RequiredDate >= start && l.RequiredDate <= to
                                      select new { l.IngredientId, Quantity = l.LineKind == PurchaseLineKind.Decrease ? -l.Quantity : l.Quantity, Unit = l.UnitId != Guid.Empty ? l.UnitId : l.UomId, l.DecisionStatus, Day = l.RequiredDate!.Value }).ToListAsync())
                .Where(l => (l.DecisionStatus ?? PurchaseSlipRules.Pending) == PurchaseSlipRules.Pending).ToList();

            // SCM-WEEK-NAV: đã nhận (phiếu nhập đã nghiệm thu / ghi sổ) theo ngày nhận – chỉ cho ngày đã qua / hôm nay.
            DateTime pastTo = pastEnd.AddDays(1);
            var receivedRows = start > pastEnd ? [] : await (from l in db.GoodsReceiptLine.AsNoTracking()
                                     join g in db.GoodsReceipt.AsNoTracking() on l.GoodsReceiptId equals g.Id
                                     where !l.IsDeleted && !g.IsDeleted && g.ReceiptDate >= start && g.ReceiptDate < pastTo
                                         && (g.Status == GoodsReceiptStatus.Accepted || g.Status == GoodsReceiptStatus.PartiallyAccepted || g.Status == GoodsReceiptStatus.Posted)
                                     select new { l.IngredientId, Quantity = l.AcceptedQuantity, Unit = l.UnitId != Guid.Empty ? l.UnitId : l.UomId, Day = g.ReceiptDate }).ToListAsync();
            var items = horizon.ListItem.ToDictionary(i => i.IngredientId);
            foreach (var it in pastItems.Where(i => !items.ContainsKey(i.IngredientId)))
            {
                items[it.IngredientId] = it;
            }
            var extraIds = orderRows.Select(x => x.IngredientId).Concat(pendingRows.Select(x => x.IngredientId)).Concat(requestRows.Where(r => r.Day >= start && r.Day <= to).Select(x => x.IngredientId)).Concat(receivedRows.Select(x => x.IngredientId))
                .Where(id => !items.ContainsKey(id)).Distinct().ToList();
            var extraIngs = await db.Ingredient.AsNoTracking().Where(i => extraIds.Contains(i.Id)).ToListAsync();
            var unitIds = extraIngs.Select(i => i.BaseUnitId ?? i.BaseUomId ?? Guid.Empty).Distinct().ToList();
            var unitNames = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Symbol ?? u.Name ?? u.Code);

            async Task<decimal> ToRowUnit(decimal qty, Guid unit, Guid rowUnit, DateTime day)
                => unit == rowUnit || unit == Guid.Empty || rowUnit == Guid.Empty ? qty : await uomConversionService.ConvertAsync(qty, unit, rowUnit, day) ?? qty;

            decimal threshold = Math.Max(0m, _plan.DecreaseNotifyPct);
            var rows = items.Values.Select(i => (i.IngredientId, i.IngredientCode, i.IngredientName, i.UnitId, i.UnitName, Item: (MaterialHorizonItemModel?)i))
                .Concat(extraIngs.Select(i => (IngredientId: i.Id, IngredientCode: i.Code, IngredientName: i.Name, UnitId: i.BaseUnitId ?? i.BaseUomId ?? Guid.Empty,
                    UnitName: unitNames.GetValueOrDefault(i.BaseUnitId ?? i.BaseUomId ?? Guid.Empty), Item: (MaterialHorizonItemModel?)null))).ToList();
            foreach (var r in rows)
            {
                var row = new PurchaseWeekRowModel { IngredientId = r.IngredientId, IngredientCode = r.IngredientCode, IngredientName = r.IngredientName, UnitId = r.UnitId, UnitName = r.UnitName };
                var cells = r.Item?.ListDay.ToDictionary(c => c.Date.Date) ?? [];
                foreach (var day in m.ListDay)
                {
                    DateTime d = day.Date;
                    if (day.IsPast)
                    {
                        var past = new PurchaseWeekCellModel { Date = d, Need = Round4(pastNeed.GetValueOrDefault((r.IngredientId, d))) };
                        foreach (var o in orderRows.Where(x => x.IngredientId == r.IngredientId && x.Day.Date == d))
                        {
                            past.Approved += await ToRowUnit(o.Quantity, o.Unit, r.UnitId, d);
                        }
                        foreach (var g in receivedRows.Where(x => x.IngredientId == r.IngredientId && x.Day.Date == d))
                        {
                            past.Received += await ToRowUnit(g.Quantity, g.Unit, r.UnitId, d);
                        }
                        past.Approved = Round4(past.Approved);
                        past.Received = Round4(past.Received);
                        past.Status = past.Need > 0 || past.Approved > 0 || past.Received > 0 ? "PAST" : "NONE";
                        row.ListCell.Add(past);
                        continue;
                    }
                    var hc = cells.GetValueOrDefault(d);
                    var cell = new PurchaseWeekCellModel { Date = d, Need = hc?.Required ?? 0m, PortionWarning = hc?.PortionWarning };
                    var supQty = new Dictionary<Guid, decimal>();
                    foreach (var o in orderRows.Where(x => x.IngredientId == r.IngredientId && x.Day.Date == d))
                    {
                        decimal q = await ToRowUnit(o.Quantity, o.Unit, r.UnitId, d);
                        cell.Approved += q;
                        supQty[o.SupplierId] = supQty.GetValueOrDefault(o.SupplierId) + q;
                    }
                    if (supQty.Count > 0)
                    {
                        run.OrderedSupplier[(r.IngredientId, d)] = supQty.OrderByDescending(x => x.Value).First().Key;
                    }
                    foreach (var p in pendingRows.Where(x => x.IngredientId == r.IngredientId && x.Day.Date == d))
                    {
                        decimal q = await ToRowUnit(p.Quantity, p.Unit, r.UnitId, d);
                        if (q >= 0)
                        {
                            cell.Pending += q;
                        }
                        else
                        {
                            cell.PendingDecrease += -q;
                        }
                    }
                    decimal requested = 0m;
                    foreach (var q in requestRows.Where(x => x.IngredientId == r.IngredientId && x.Day == d))
                    {
                        decimal qq = await ToRowUnit(q.Quantity, q.Unit, r.UnitId, d);
                        requested += qq;
                        cell.ListRequest.Add(new PurchaseRequestSourceModel { Id = q.PrId, LineId = q.LineId, Number = q.Number, SourceName = PurchaseSlipRules.SourceName(q.PrKind, q.PrNote), Quantity = Round4(qq) });
                    }
                    // Ô thiếu = max(thiếu tính, phần yêu cầu chưa được đơn / phiếu chờ duyệt phủ).
                    decimal reqGap = Math.Max(0m, requested - cell.Approved - cell.Pending);
                    cell.Short = Round4(Math.Max(hc?.Shortage ?? 0m, reqGap));
                    if (cell.Approved > 0)
                    {
                        // Dư = cùng công thức đề xuất giảm (D-180 j): min phần dư lũy kế từ ngày này về sau, tối đa = số đã đặt ngày này.
                        var later = r.Item?.ListDay.Where(c => c.Date.Date >= d).ToList() ?? [];
                        decimal spare = later.Count == 0 ? cell.Approved
                            : later.Min(c => Math.Max(0m, c.Available + c.Incoming + c.Requested - c.CumRequired - c.SafetyStock));
                        // Yêu cầu mua (kho / kế hoạch – không nằm trong nhu cầu từ suất) từ ngày này về sau dùng phần đã đặt → không tính là dư (giảm an toàn: không gợi ý giảm sai).
                        decimal requestedLater = 0m;
                        foreach (var q in requestRows.Where(x => x.IngredientId == r.IngredientId && x.Day >= d))
                        {
                            requestedLater += await ToRowUnit(q.Quantity, q.Unit, r.UnitId, d);
                        }
                        decimal surplus = Math.Min(spare - requestedLater, cell.Approved) - cell.PendingDecrease;
                        cell.Surplus = surplus > 0 && surplus / cell.Approved * 100m >= threshold ? Round4(surplus) : 0m;
                    }
                    cell.Need = Round4(cell.Need);
                    cell.Approved = Round4(cell.Approved);
                    cell.Pending = Round4(cell.Pending);
                    cell.PendingDecrease = Round4(cell.PendingDecrease);
                    cell.Status = cell.Short > 0 ? "SHORT" : cell.Surplus > 0 ? "SURPLUS" : cell.Pending > 0 || cell.PendingDecrease > 0 ? "PENDING"
                        : cell.Need > 0 || cell.Approved > 0 ? "OK" : "NONE";
                    row.ListCell.Add(cell);
                }
                if (row.ListCell.Any(c => c.Status != "NONE"))
                {
                    m.ListRow.Add(row);
                }
            }

            // NCC gợi ý mỗi dòng (cùng nguồn SupplierPick với trang Lập phiếu) – ngày thiếu đầu tiên, không có thì ngày đầu kỳ.
            var needs = m.ListRow.Select(r => new SupplierPick.Need(r.IngredientId, r.IngredientId, Math.Max(1m, r.ListCell.FirstOrDefault(c => c.Short > 0)?.Short ?? 1m), r.UnitId,
                r.ListCell.FirstOrDefault(c => c.Short > 0)?.Date ?? start)).Where(n => n.UnitId != Guid.Empty).ToList();
            var picks = await SupplierPick.SuggestAsync(db, uomConversionService, _rules, today, needs, _plan.SplitMaxCorrectionPct);
            foreach (var r in m.ListRow)
            {
                if (picks.GetValueOrDefault(r.IngredientId) is { SupplierId: { } sid } p)
                {
                    r.SupplierId = sid;
                    r.SupplierName = p.SupplierName;
                    r.UnitPrice = p.UnitPrice;
                }
                else if (items.GetValueOrDefault(r.IngredientId)?.SupplierName is { } sn)
                {
                    r.SupplierName = sn;
                }
            }
            m.ListRow = [.. m.ListRow.OrderByDescending(r => r.ListCell.Any(c => c.Status == "SHORT")).ThenByDescending(r => r.ListCell.Any(c => c.Status == "SURPLUS"))
                .ThenBy(r => r.ListCell.FirstOrDefault(c => c.Status == "SHORT")?.Date ?? DateTime.MaxValue).ThenBy(r => r.IngredientName)];
            var lateDays = m.ListDay.Where(d => d.IsLate).Select(d => d.Date).ToHashSet();
            m.GapCount = m.ListRow.Sum(r => r.ListCell.Count(c => c.Status == "SHORT" && !lateDays.Contains(c.Date)));
            m.TomorrowGapCount = m.ListRow.Sum(r => r.ListCell.Count(c => c.Status == "SHORT" && c.Date == today.AddDays(1)));
            m.PendingSlipCount = await db.PurchaseRequest.AsNoTracking().CountAsync(p => !p.IsDeleted && p.Status == PurchaseRequestStatus.PendingApproval && p.RequestKind == PurchaseRequestKind.Slip);
            m.ToSendCount = await PurchaseOrderService.ToSendCountAsync(db, today);
            m.RequestCount = requestRows.Where(r => r.Day >= today).Select(r => r.PrId).Distinct().Count();
            return (run, null);
        }

        /// <summary>
        /// PM-1.1: gợi ý dòng cho trang Lập phiếu – số = phần thiếu của ô (dòng giảm = âm phần dư, NCC = NCC đã đặt), NCC gợi ý + mọi NCC có giá (SupplierPick),
        /// nguồn yêu cầu mua của ô. Ngày đã quá giờ chốt bị bỏ (máy chủ cũng chặn khi lập). Người dùng chỉ sửa ngoại lệ (§4.5-6).
        /// </summary>
        public async Task<IResult<PurchaseSlipDraftModel>> GetSlipDraft(PurchaseSlipDraftRequest request)
        {
            try
            {
                request ??= new PurchaseSlipDraftRequest();
                // OW-PM-1: khoảng ngày của trang Lập phiếu phủ mọi ô được chọn (trước đây luôn 9 ngày từ mai → ô thiếu của tuần sau bị bỏ, trang rỗng).
                // Có FromDate / Days (tuần, ngày đang xem) → lấy đúng khoảng đó, mở rộng nếu ô nằm ngoài; không có → từ mai tới ô xa nhất (tối thiểu 9 ngày, tối đa 31).
                var cellDays = (request.ListCellKey ?? []).Select(k => k.Split('|')).Where(p => p.Length == 2 && DateTime.TryParse(p[1], out _)).Select(p => DateTime.Parse(p[1]).Date).ToList();
                if (cellDays.Count > 0)
                {
                    DateTime first = clock.Today.AddDays(1);
                    DateTime start = (request.FromDate ?? first).Date, end = start.AddDays(Math.Clamp(request.Days ?? WeekPlanDefaultDays, 1, 31) - 1);
                    start = new[] { start, cellDays.Min() }.Min();
                    end = new[] { end, cellDays.Max() }.Max();
                    request.FromDate = start;
                    request.Days = Math.Clamp((end - start).Days + 1, 1, 31);
                }
                var (run, error) = await WeekAsync(request);
                if (run == null)
                {
                    return Result<PurchaseSlipDraftModel>.Fail(error ?? ConstantHelper.Message.InternalServer);
                }
                var m = run.Model;
                DateTime tomorrow = clock.Today.AddDays(1);
                var open = m.ListDay.Where(d => !d.IsLate).Select(d => d.Date).ToHashSet();
                var keys = (request.ListCellKey ?? []).Select(k => k.Split('|')).Where(p => p.Length == 2 && Guid.TryParse(p[0], out _) && DateTime.TryParse(p[1], out _))
                    .Select(p => (Ing: Guid.Parse(p[0]), Day: DateTime.Parse(p[1]).Date)).ToHashSet();
                string scope = (request.Scope ?? (keys.Count > 0 ? "CELLS" : "TOMORROW")).Trim().ToUpperInvariant();
                var picked = new List<(PurchaseWeekRowModel Row, PurchaseWeekCellModel Cell, decimal Qty)>();
                // SCM4-E08-1 (như CreateSlip – UF2-Y): đơn vị đếm được (Cái, Gói, Suất… – DecimalPrecision = 0) điền sẵn số nguyên làm tròn lên, không "9.073,47 Cái".
                var countUnits = await ProductionRules.CountUnitIdsAsync(unitOfWork.DbContext);
                decimal Up(decimal v, Guid unit) => countUnits.Contains(unit) ? Math.Sign(v) * Math.Ceiling(Math.Abs(v)) : Math.Sign(v) * Math.Ceiling(Math.Abs(v) * 100m) / 100m;
                foreach (var row in m.ListRow)
                {
                    foreach (var c in row.ListCell.Where(c => open.Contains(c.Date)))
                    {
                        bool chosen = scope switch
                        {
                            "NONE" => false,
                            "ALL" => c.Short > 0,
                            "CELLS" => keys.Contains((row.IngredientId, c.Date)),
                            _ => c.Short > 0 && c.Date == tomorrow,
                        };
                        if (!chosen)
                        {
                            continue;
                        }
                        decimal qty = c.Short > 0 ? c.Short : c.Surplus > 0 ? -c.Surplus : 0m;
                        picked.Add((row, c, Up(qty, row.UnitId)));
                    }
                }
                var draft = new PurchaseSlipDraftModel
                {
                    Today = m.Today, ListDay = m.ListDay,
                    CheckRule = new() { PriceDeviationPct = _rules.PurchaseLinePriceDeviationPct, AmountMultiple = _rules.PurchaseLineAmountMultiple, AmountWarnMax = _rules.PurchaseLineAmountWarnMax },
                    PickSeed = request.PickSeed is > 0 ? request.PickSeed.Value : Random.Shared.Next(1, int.MaxValue),
                    ListCountUnitId = [.. countUnits],
                };
                var history = await PurchaseLineCheck.HistoryAsync(unitOfWork.DbContext, _rules, picked.Select(p => p.Row.IngredientId), clock.Today);
                var keyed = picked.Select(p => (Key: Guid.NewGuid(), P: p)).ToList();
                var picks = await SupplierPick.SuggestAsync(unitOfWork.DbContext, uomConversionService, _rules, clock.Today,
                    keyed.Where(k => k.P.Row.UnitId != Guid.Empty).Select(k => new SupplierPick.Need(k.Key, k.P.Row.IngredientId, Math.Max(0.01m, Math.Abs(k.P.Qty)), k.P.Row.UnitId, k.P.Cell.Date)).ToList(),
                    _plan.SplitMaxCorrectionPct, draft.PickSeed);
                foreach (var (key, (row, cell, qty)) in keyed)
                {
                    var pick = picks.GetValueOrDefault(key);
                    // SCM4-E08-1: chỉ NCC có giá QUY ĐƯỢC về đơn vị dòng (PricePerLineUnit) – không lấy giá thô theo đơn vị khác (giá kg × số cái).
                    var cards = (pick?.ListAllCard ?? []).Concat(pick?.ListCard ?? []).Where(c => c.PriceId != null && c.PricePerLineUnit > 0)
                        .GroupBy(c => c.SupplierId).Select(g => g.First()).ToList();
                    var line = new PurchaseSlipDraftLineModel
                    {
                        Date = cell.Date, IngredientId = row.IngredientId, IngredientName = row.IngredientName, UnitId = row.UnitId, UnitName = row.UnitName, Need = cell.Need,
                        PortionWarning = qty > 0 ? cell.PortionWarning : null,
                        Covered = Round4(cell.Approved + cell.Pending - cell.PendingDecrease), Quantity = qty, ListRequest = cell.ListRequest,
                        ListSupplier = [.. cards.Select(c => new PurchaseSlipSupplierOptionModel
                        {
                            SupplierId = c.SupplierId, SupplierName = c.SupplierName, UnitPrice = Math.Round(c.PricePerLineUnit ?? 0m, 4), Suggested = c.Suggested, Eligible = c.Eligible,
                        }).OrderByDescending(o => o.Suggested).ThenBy(o => o.UnitPrice)],
                    };
                    Guid? sup = qty < 0 ? run.OrderedSupplier.GetValueOrDefault((row.IngredientId, cell.Date)) : pick?.SupplierId ?? row.SupplierId;
                    var opt = line.ListSupplier.FirstOrDefault(o => o.SupplierId == sup) ?? (qty < 0 ? null : line.ListSupplier.FirstOrDefault());
                    // SCM4-E08-1: dòng mua thêm chỉ điền sẵn NCC có giá quy được (NCC + giá luôn khớp nhau); không có → trống NCC (giao diện để số 0 + lý do).
                    line.SupplierId = qty > 0 ? opt?.SupplierId : sup is { } s && s != Guid.Empty ? s : opt?.SupplierId;
                    if (qty > 0 && line.ListSupplier.Count == 0 && (pick?.ListAllCard ?? []).FirstOrDefault(c => c.UnitPrice > 0 && c.PricePerLineUnit == null && c.PriceUnitName != null) is { } nc)
                    {
                        line.NoPriceReason = $"Giá NCC tính theo {nc.PriceUnitName}, không quy đổi được sang {row.UnitName} – nhập giá theo {row.UnitName} ở Nguyên liệu › Giá nhà cung cấp";
                    }
                    line.SupplierName = opt?.SupplierName ?? (line.SupplierId == row.SupplierId ? row.SupplierName : null);
                    line.UnitPrice = opt?.UnitPrice;
                    if (qty > 0 && pick != null && line.SupplierId == pick.SupplierId)
                    {
                        line.PickBasis = pick.PickBasis; line.PickBasisText = pick.PickBasisText; line.PriceOverCheapestPct = pick.PriceOverCheapestPct; line.PriceWarning = pick.PriceWarning;
                    }
                    if (qty > 0 && pick?.SupplierId == line.SupplierId && pick?.OrderQuantity is { } moq && moq > qty)
                    {
                        // UI-6.18: gợi ý làm tròn lên mức đặt tối thiểu của NCC (Mua hàng sửa được).
                        line.Quantity = Up(moq, row.UnitId);
                    }
                    // D-180 c + D-137 g / D-166: nguyên liệu có phần chia NCC (tỷ lệ / sửa tay) → mỗi NCC một dòng theo phần chia (đổi NCC / sửa số trên từng dòng).
                    var parts = qty > 0 ? (pick?.ListSplit ?? []).Where(s => s.Quantity > 0 && line.ListSupplier.Any(o => o.SupplierId == s.SupplierId)).ToList() : [];
                    if (parts.Count > 1)
                    {
                        decimal left = qty;
                        for (int i = 0; i < parts.Count; i++)
                        {
                            decimal partQty = i == parts.Count - 1 ? left : Math.Min(left, Up(parts[i].Quantity, row.UnitId));
                            left -= partQty;
                            var o = line.ListSupplier.First(x => x.SupplierId == parts[i].SupplierId);
                            draft.ListLine.Add(new PurchaseSlipDraftLineModel
                            {
                                Date = line.Date, IngredientId = line.IngredientId, IngredientName = line.IngredientName, UnitId = line.UnitId, UnitName = line.UnitName, Need = line.Need,
                                Covered = line.Covered, Quantity = partQty, ListRequest = i == 0 ? line.ListRequest : [], ListSupplier = line.ListSupplier,
                                SupplierId = o.SupplierId, SupplierName = o.SupplierName, UnitPrice = o.UnitPrice, NoPriceReason = line.NoPriceReason, PortionWarning = line.PortionWarning,
                                PickBasis = pick!.PickBasis, PickBasisText = pick.PickBasisText,
                            });
                        }
                        continue;
                    }
                    draft.ListLine.Add(line);
                }
                // SCM4-E08-1: mốc giá / tiền dòng + cảnh báo của số điền sẵn (giao diện tính lại khi sửa).
                foreach (var l in draft.ListLine)
                {
                    var r = history.GetValueOrDefault((l.IngredientId, l.UnitId));
                    l.RefUnitPrice = r?.AvgPrice;
                    l.RefAmount = r?.AvgAmount;
                    l.RefCount = r?.Count ?? 0;
                    l.Warning = PurchaseLineCheck.Warning(l.IngredientName, l.Date, l.Quantity, l.UnitPrice, l.UnitName, r, _rules, l.PortionWarning);
                }
                draft.ListLine = [.. draft.ListLine.OrderBy(l => l.Date).ThenBy(l => l.SupplierName).ThenBy(l => l.IngredientName)];
                // MH-1.5 (D-217 g): đơn đã gửi NCC còn gộp được trong kỳ – trang Lập phiếu hỏi Gộp / Tách cho NCC × ngày có phần tăng.
                if (m.ListDay.Count > 0)
                {
                    var dbc = unitOfWork.DbContext;
                    var sentPos = await PurchaseOrderMerge.SentMergeableAsync(dbc, null, m.ListDay.Min(x => x.Date), m.ListDay.Max(x => x.Date));
                    var sentIds = sentPos.Select(o => o.Id).ToList();
                    var sentLines = await dbc.PurchaseOrderLine.AsNoTracking().Where(l => sentIds.Contains(l.PurchaseOrderId) && !l.IsDeleted).ToListAsync();
                    var supIds = sentPos.Select(o => o.SupplierId).Distinct().ToList();
                    var supNames = await dbc.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code);
                    draft.ListSentOrder = [.. sentPos.GroupBy(o => (o.SupplierId, Day: PurchaseOrderMerge.DeliveryDay(o)!.Value)).Select(g => g.First()).Select(o => new PurchaseSlipSentOrderModel
                    {
                        PurchaseOrderId = o.Id, Number = o.PurchaseOrderNumber ?? o.PONo, SupplierId = o.SupplierId, SupplierName = supNames.GetValueOrDefault(o.SupplierId), Date = PurchaseOrderMerge.DeliveryDay(o)!.Value,
                        ListLine = [.. sentLines.Where(l => l.PurchaseOrderId == o.Id).Select(l => new PurchaseSlipSentLineModel { IngredientId = l.IngredientId, Quantity = l.Quantity, UnitId = l.UnitId })],
                    })];
                }
                return Result<PurchaseSlipDraftModel>.Success(draft, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSlipDraft: ", ex.ToString()));
                throw;
            }
        }

        private static decimal Round4(decimal v) => Math.Round(v, 4, MidpointRounding.AwayFromZero);

        public async Task<List<(string? Ingredient, decimal Short, string? Unit)>> TomorrowGapAsync()
        {
            // PERF-1 đợt 3: quá hạn chốt của ngày mai thì kết quả luôn rỗng (IsLate dưới đây cùng công thức) → khỏi chạy cả phép tính kế hoạch mua.
            if (PurchaseSlipRules.DeadlineOf(clock.Today.AddDays(1), PurchasePlanRules.ParseTime(_plan.SupplierCutoffTime, new TimeSpan(20, 0, 0))) <= clock.Now)
            {
                return [];
            }
            var (run, _) = await WeekAsync(new PurchaseWeekPlanRequest { FromDate = clock.Today.AddDays(1), Days = 1 });
            if (run == null || run.Model.ListDay.FirstOrDefault()?.IsLate != false)
            {
                return [];
            }
            return [.. run.Model.ListRow.SelectMany(r => r.ListCell.Where(c => c.Status == "SHORT").Select(c => (r.IngredientName, c.Short, r.UnitName))).OrderByDescending(x => x.Short)];
        }

        /// <summary>
        /// PM-1.4 (D-180 h): nhắc sau mỗi lần job tính (không lập chứng từ) – cùng số tab Kế hoạch mua:
        /// Mua hàng: ô thiếu còn trong hạn chưa lên phiếu (ô giao ngày mai = hạn hôm nay); người duyệt: phiếu chờ duyệt có nhóm giao ngày mai (hạn giờ chốt hôm nay).
        /// Khóa chống trùng theo lần chạy trong ngày.
        /// </summary>
        private async Task RemindSlipsAsync(string runNo)
        {
            var db = unitOfWork.DbContext;
            DateTime today = clock.Today, tomorrow = today.AddDays(1);
            var (run, _) = await WeekAsync(new PurchaseWeekPlanRequest());
            if (run != null)
            {
                var m = run.Model;
                var lateDays = m.ListDay.Where(d => d.IsLate).Select(d => d.Date).ToHashSet();
                var open = m.ListRow.SelectMany(r => r.ListCell.Where(c => c.Status == "SHORT" && !lateDays.Contains(c.Date)).Select(c => (r, c)))
                    .OrderBy(x => x.c.Date).ThenBy(x => x.r.IngredientName).ToList();
                if (open.Count > 0)
                {
                    int soon = open.Count(x => x.c.Date == tomorrow);
                    await BusinessNotifier.ToMenusAsync(notifications, db, NotificationCatalog.PurchaseDueNoOrder, BuyerMenus, new
                    {
                        title = soon > 0 ? $"{soon} nguyên liệu giao ngày mai còn thiếu – lập phiếu mua trước {_plan.SupplierCutoffTime} hôm nay"
                            : $"{open.Count} ô kế hoạch mua còn thiếu chưa lên phiếu",
                        lines = open.Take(12).Select(x => $"{(x.c.Date == tomorrow ? "🔴" : "🟠")} {x.r.IngredientName}: thiếu {Qty(x.c.Short)} {x.r.UnitName} giao {Day(x.c.Date)}").ToList(),
                        link = soon > 0 ? PurchaseSlipRules.NeedDayLink(tomorrow) : PurchaseSlipRules.NeedWeekLink(), // MH-1.6: tab Kế hoạch mua bỏ
                    }, $"{NotificationCatalog.PurchaseDueNoOrder}:{today:yyyyMMdd}:{runNo}", requireAdd: true);
                }
            }
            var pending = await (from l in db.PurchaseRequestLine.AsNoTracking()
                                 join p in db.PurchaseRequest.AsNoTracking() on l.PurchaseRequestId equals p.Id
                                 where !l.IsDeleted && !p.IsDeleted && p.Status == PurchaseRequestStatus.PendingApproval && p.RequestKind == PurchaseRequestKind.Slip
                                     && l.RequiredDate == tomorrow
                                 select new { p.Id, No = p.RequestNumber ?? p.RequestNo, l.DecisionStatus }).ToListAsync();
            var slips = pending.Where(x => (x.DecisionStatus ?? PurchaseSlipRules.Pending) == PurchaseSlipRules.Pending).Select(x => (x.Id, x.No)).Distinct().ToList();
            if (slips.Count > 0)
            {
                await BusinessNotifier.ToMenusAsync(notifications, db, NotificationCatalog.ApprovalPending, SlipApproverMenus, new
                {
                    title = $"{slips.Count} phiếu mua có hàng giao ngày mai đang chờ duyệt – duyệt trước {_plan.SupplierCutoffTime} hôm nay",
                    lines = slips.Take(10).Select(s => "🧾 " + s.No).ToList(),
                    link = "#/wf-inbox?type=" + PurchaseSlipRules.ApprovalScreenId,
                }, $"{NotificationCatalog.ApprovalPending}:{PurchaseSlipRules.ApprovalScreenId}:{today:yyyyMMdd}:{runNo}", requireAdd: false);
            }
        }
    }
}
