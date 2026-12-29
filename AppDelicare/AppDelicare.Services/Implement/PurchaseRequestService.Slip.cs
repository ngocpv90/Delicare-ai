using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.PurchasePlan;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// PM-1 (D-180 c, d – anh chốt 2026-12-10): <b>phiếu mua</b> Mua hàng lập tay từ kế hoạch mua tuần → Chờ duyệt + đơn mua Nháp mỗi NCC × ngày giao →
    /// một loại duyệt 1 cấp theo quyền "Phê duyệt › Phiếu mua" (<c>#/wf-inbox?type=scm-pm</c>), duyệt cả phiếu hoặc từng NCC × ngày giao.
    /// Quy ước lưu: <see cref="PurchaseSlipRules"/>. Duyệt một phần (chưa hết nhóm) ghi ngay; quyết định phủ hết nhóm còn chờ đi qua engine duyệt
    /// (<c>ApprovalRequestService.Decide</c> → <see cref="ApplyDecisionAsync"/>) để bot / hộp duyệt chung dùng cùng một đường.
    /// </summary>
    public partial class PurchaseRequestService
    {
        private TimeSpan SlipCutoff => PurchasePlanRules.ParseTime(_plan.SupplierCutoffTime, new TimeSpan(20, 0, 0));

        // ============================================================ PM-1.1 lập phiếu

        public async Task<IResult<PurchaseSlipDetailModel>> CreateSlip(PurchaseSlipCreateRequest request)
        {
            var db = _unitOfWork.DbContext;
            DateTime now = _clock.Now, today = _clock.Today;
            var input = (request.ListLine ?? []).Where(l => l.IngredientId != Guid.Empty).ToList();
            if (input.Count == 0 || input.All(l => l.Quantity == 0))
            {
                return Result<PurchaseSlipDetailModel>.Fail(ConstantHelper.Message.PurchaseSlipEmpty);
            }
            if (input.Any(l => l.SupplierId == Guid.Empty))
            {
                return Result<PurchaseSlipDetailModel>.Fail(ConstantHelper.Message.PurchaseSlipNeedSupplier);
            }
            input = [.. input.Where(l => l.Quantity != 0)];
            string source = (request.Source ?? string.Empty).Trim().ToUpperInvariant();
            if (source == "HAND" && string.IsNullOrWhiteSpace(request.Reason))
            {
                return Result<PurchaseSlipDetailModel>.Fail(ConstantHelper.Message.PurchaseSlipHandReason);
            }
            foreach (var d in input.Select(l => l.RequiredDate.Date).Distinct())
            {
                if (d <= today)
                {
                    return Result<PurchaseSlipDetailModel>.Fail(string.Format(ConstantHelper.Message.PurchaseSlipPastDay, d.ToString("dd/MM/yyyy")));
                }
                DateTime deadline = PurchaseSlipRules.DeadlineOf(d, SlipCutoff);
                if (deadline <= now)
                {
                    return Result<PurchaseSlipDetailModel>.Fail(string.Format(ConstantHelper.Message.PurchaseSlipAfterCutoff, d.ToString("dd/MM"), deadline.ToString("HH:mm dd/MM")));
                }
            }
            var ingIds = input.Select(l => l.IngredientId).Distinct().ToList();
            var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id) && !i.IsDeleted).ToDictionaryAsync(i => i.Id);
            if (ings.Count != ingIds.Count)
            {
                return Result<PurchaseSlipDetailModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
            }
            Guid UnitOf(PurchaseSlipLineInput l) => l.UnitId is { } u && u != Guid.Empty ? u
                : ings[l.IngredientId].BaseUnitId is { } b && b != Guid.Empty ? b : ings[l.IngredientId].BaseUomId ?? Guid.Empty;
            // Gộp dòng trùng (nguyên liệu × ngày × NCC × đơn vị).
            var lines = input.GroupBy(l => (l.IngredientId, Day: l.RequiredDate.Date, l.SupplierId, Unit: UnitOf(l)))
                .Select(g => (g.Key.IngredientId, g.Key.Day, g.Key.SupplierId, g.Key.Unit, Qty: Math.Round(g.Sum(x => x.Quantity), 4))).Where(x => x.Qty != 0).ToList();
            // UF2-Y (SCM2-E10-1): đơn vị đếm được (cái, suất, hộp – DecimalPrecision = 0) làm tròn lên số nguyên – không đặt NCC "3.261,4 Cái".
            var countUnits = await ProductionRules.CountUnitIdsAsync(db);
            lines = [.. lines.Select(l => countUnits.Contains(l.Unit) ? l with { Qty = Math.Sign(l.Qty) * Math.Ceiling(Math.Abs(l.Qty)) } : l)];
            // Đơn giá bảng giá của đúng NCC đã chọn tại ngày giao (quy về đơn vị dòng) – cùng nguồn gợi ý NCC (SupplierPick).
            var keyed = lines.Select(l => (Key: Guid.NewGuid(), L: l)).ToList();
            var picks = await SupplierPick.SuggestAsync(db, _uomConversionService, _rules, today,
                keyed.Select(k => new SupplierPick.Need(k.Key, k.L.IngredientId, Math.Abs(k.L.Qty), k.L.Unit, k.L.Day)).ToList(), _plan.SplitMaxCorrectionPct, request.PickSeed ?? 0);
            var supIds = lines.Select(l => l.SupplierId).Distinct().ToList();
            var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id) && !s.IsDeleted).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code ?? string.Empty);
            var priced = new List<(Guid IngredientId, DateTime Day, Guid SupplierId, Guid Unit, decimal Qty, decimal Price, Guid? PriceId, string? Basis)>();
            foreach (var (key, l) in keyed)
            {
                if (!sups.ContainsKey(l.SupplierId))
                {
                    return Result<PurchaseSlipDetailModel>.Fail(ConstantHelper.Message.PurchaseSlipNeedSupplier);
                }
                // SCM4-E08-1: chỉ giá quy được về đơn vị dòng – giá theo đơn vị khác (kg / hộp) không quy đổi được thì không dùng (trước đây lấy giá thô × số cái).
                var all = picks.GetValueOrDefault(key)?.ListAllCard.Concat(picks[key].ListCard).Where(c => c.SupplierId == l.SupplierId && c.PriceId != null).ToList() ?? [];
                var card = all.FirstOrDefault(c => c.PricePerLineUnit > 0);
                if (card == null && all.Any(c => c.UnitPrice > 0 && c.PricePerLineUnit == null))
                {
                    var unitName = await db.UnitMeasure.AsNoTracking().Where(u => u.Id == l.Unit).Select(u => u.Symbol ?? u.Name ?? u.Code).FirstOrDefaultAsync();
                    return Result<PurchaseSlipDetailModel>.Fail(string.Format(ConstantHelper.Message.PurchaseSlipNoConversion, sups[l.SupplierId], ings[l.IngredientId].Name, all.First().PriceUnitName, unitName));
                }
                if (card == null)
                {
                    return Result<PurchaseSlipDetailModel>.Fail(string.Format(ConstantHelper.Message.PurchaseSlipNoPrice, sups[l.SupplierId], ings[l.IngredientId].Name, l.Day.ToString("dd/MM")));
                }
                priced.Add((l.IngredientId, l.Day, l.SupplierId, l.Unit, l.Qty, Math.Round(card.PricePerLineUnit!.Value, 4), card.PriceId, l.Qty > 0 ? SupplierPick.BasisNote(picks.GetValueOrDefault(key), l.SupplierId) : null));
            }
            // MH-1.5 (D-217 g): NCC × ngày giao đã có đơn gửi NCC (chưa nhận, chưa đóng) → bắt buộc lựa chọn Gộp / Tách cho từng đơn, không chọn sẵn.
            var incGroups = priced.Where(p => p.Qty > 0).Select(p => (p.SupplierId, p.Day)).Distinct().ToList();
            var sentList = incGroups.Count == 0 ? [] : await PurchaseOrderMerge.SentMergeableAsync(db, [.. incGroups.Select(g => g.SupplierId).Distinct()], incGroups.Min(g => g.Day), incGroups.Max(g => g.Day));
            var choices = new Dictionary<(Guid, DateTime), (bool Merge, PurchaseOrder Sent)>();
            var missing = new List<string>();
            foreach (var g in incGroups)
            {
                var sent = sentList.FirstOrDefault(o => o.SupplierId == g.SupplierId && PurchaseOrderMerge.DeliveryDay(o) == g.Day);
                if (sent == null)
                {
                    continue;
                }
                string? c = (request.ListMerge ?? []).FirstOrDefault(x => x.SupplierId == g.SupplierId && x.Day.Date == g.Day)?.Choice?.Trim().ToUpperInvariant();
                if (c is not (PurchaseOrderMerge.MergeChoice or PurchaseOrderMerge.SplitChoice))
                {
                    missing.Add($"{sent.PurchaseOrderNumber ?? sent.PONo} ({sups[g.SupplierId]} · giao {g.Day:dd/MM})");
                    continue;
                }
                choices[g] = (c == PurchaseOrderMerge.MergeChoice, sent);
            }
            if (missing.Count > 0)
            {
                return Result<PurchaseSlipDetailModel>.Fail(string.Format(ConstantHelper.Message.PurchaseSlipMergeChoiceRequired, string.Join(", ", missing)));
            }
            // UI-6.51 (D-137 b) → PM-1 (D-180 h): job không còn lập đề nghị → lưu quyết định thay thế nguyên liệu của ngày giao khi Mua hàng LẬP PHIẾU có nguyên liệu
            // thuộc cặp thay thế (sản xuất / phiếu xuất áp đúng tỷ lệ đã mua). Tính trước transaction (chỉ đọc).
            var slipDays = priced.Where(p => p.Qty > 0).Select(p => (p.Day, p.IngredientId)).ToHashSet();
            var substitutions = new List<AppDelicare.Model.Model.MaterialHorizonSubstitutionModel>();
            var portions = new Dictionary<(Guid, DateTime), string>(); // MUA-01.1: món có định lượng / suất khác thường theo nguyên liệu × ngày
            if (slipDays.Count > 0)
            {
                DateTime from = slipDays.Min(x => x.Day), to = slipDays.Max(x => x.Day);
                var (horizon, _) = await _materialRequirementService.PlanHorizonAsync(new MaterialHorizonRequest { FromDate = from, Days = (int)(to - from).TotalDays + 1 });
                substitutions = [.. (horizon?.ListSubstitution ?? []).Where(s => slipDays.Contains((s.Date.Date, s.StdIngredientId)) || slipDays.Contains((s.Date.Date, s.SubIngredientId)))];
                foreach (var item in horizon?.ListItem ?? [])
                {
                    foreach (var cell in item.ListDay.Where(x => x.PortionWarning != null && slipDays.Contains((x.Date.Date, item.IngredientId))))
                    {
                        portions[(item.IngredientId, cell.Date.Date)] = cell.PortionWarning!;
                    }
                }
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                Guid? by = _currentActor.Actor?.UserId;
                foreach (var s in substitutions)
                {
                    await PurchasePlan.SubstitutionRules.SaveAsync(db, PurchasePlan.PurchasePlanService.DecisionOf(s), PurchasePlan.SubstitutionRules.ActionDecide, by, now);
                }
                string number = await _documentNumberService.NextAsync(DocumentKind.PurchaseSlip, today);
                DateTime first = priced.Min(p => p.Day);
                var pr = new PurchaseRequest
                {
                    Id = Guid.NewGuid(), RequestNumber = number, RequestNo = number, RequestDate = now, RequiredDate = first, Status = PurchaseRequestStatus.PendingApproval, RequestKind = PurchaseRequestKind.Slip,
                    RequesterId = by, Note = $"Phiếu mua{PurchaseSlipRules.SourceTag(source)} – {priced.Select(p => p.Day).Distinct().Count()} ngày giao, {priced.Select(p => p.SupplierId).Distinct().Count()} NCC"
                        + (source == "HAND" ? " – Lý do lập tay: " + request.Reason!.Trim() : string.Empty)
                        + (string.IsNullOrWhiteSpace(request.Note) ? string.Empty : " – " + request.Note.Trim()),
                };
                db.PurchaseRequest.Add(pr);
                var prLines = new List<PurchaseRequestLine>();
                foreach (var p in priced)
                {
                    var line = new PurchaseRequestLine
                    {
                        Id = Guid.NewGuid(), PurchaseRequestId = pr.Id, IngredientId = p.IngredientId, Quantity = Math.Abs(p.Qty), UnitId = p.Unit, UomId = p.Unit, RequiredDate = p.Day,
                        LineKind = p.Qty < 0 ? PurchaseLineKind.Decrease : PurchaseLineKind.Increase, SupplierId = p.SupplierId, UnitPrice = Math.Round(p.Price, 4),
                        DecisionStatus = PurchaseSlipRules.Pending, Note = p.Qty < 0 ? "Giảm" : PurchaseLineCheck.WithPortion(p.Basis, portions.GetValueOrDefault((p.IngredientId, p.Day))),
                    };
                    db.PurchaseRequestLine.Add(line);
                    prLines.Add(line);
                }
                // Đơn mua Nháp mỗi NCC × ngày giao cho phần tăng (không gộp với Nháp của phiếu khác – gộp lúc duyệt).
                var priceIds = priced.Where(p => p.PriceId != null).Select(p => p.PriceId!.Value).Distinct().ToList();
                var offers = await db.SupplierMaterial.AsNoTracking().Where(m => priceIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id);
                var warnings = new List<string>();
                // SCM4-E08-1: dòng giá / tiền bất thường so lịch sử mua – báo người lập ngay (người duyệt thấy lại ở chi tiết phiếu / hộp duyệt). Chỉ cảnh báo.
                var history = await PurchaseLineCheck.HistoryAsync(db, _rules, priced.Select(p => p.IngredientId), today);
                var unitNames = await db.UnitMeasure.AsNoTracking().Where(u => priced.Select(p => p.Unit).Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Symbol ?? u.Name ?? u.Code ?? string.Empty);
                var unusual = priced.Select(p => PurchaseLineCheck.Warning(ings[p.IngredientId].Name, p.Day, p.Qty, p.Price, unitNames.GetValueOrDefault(p.Unit), history.GetValueOrDefault((p.IngredientId, p.Unit)), _rules,
                        portions.GetValueOrDefault((p.IngredientId, p.Day)))).Where(w => w != null).Select(w => w!).ToList();
                bool needReason = priced.Any(p => PurchaseLineCheck.ReasonLine(null, p.Day, p.Qty, p.Price, null, history.GetValueOrDefault((p.IngredientId, p.Unit)), _rules, portions.GetValueOrDefault((p.IngredientId, p.Day))) != null);
                foreach (var g in priced.Where(p => p.Qty > 0).GroupBy(p => (p.SupplierId, p.Day)))
                {
                    string poNo = await _documentNumberService.NextAsync(DocumentKind.PurchaseOrder, today);
                    var po = new PurchaseOrder
                    {
                        Id = Guid.NewGuid(), PurchaseOrderNumber = poNo, PONo = poNo, SupplierId = g.Key.SupplierId, PurchaseRequestId = pr.Id, OrderDate = today,
                        ExpectedDeliveryDate = g.Key.Day, ExpectedDate = g.Key.Day, Status = PurchaseOrderStatus.Draft,
                        Note = $"Nháp theo phiếu mua {number} – chờ duyệt"
                            + (choices.TryGetValue(g.Key, out var ch) ? $" – {(ch.Merge ? "gộp vào" : "tách khỏi")} đơn {ch.Sent.PurchaseOrderNumber ?? ch.Sent.PONo} đã gửi NCC {PurchaseOrderMerge.ChoiceTag(ch.Merge, ch.Sent.Id)}" : string.Empty),
                    };
                    db.PurchaseOrder.Add(po);
                    decimal total = 0m;
                    foreach (var p in g)
                    {
                        var offer = p.PriceId is { } pid ? offers.GetValueOrDefault(pid) : null;
                        var (unit, qty, price, warn) = await PurchaseQtyAsync(p.Unit, p.Qty, p.Price, offer, p.Day, ings[p.IngredientId].Name);
                        if (countUnits.Contains(unit)) qty = Math.Ceiling(qty); // UF2-Y (SCM2-E10-1): quy sang đơn vị mua đếm được → số nguyên
                        if (warn != null)
                        {
                            warnings.Add(warn);
                        }
                        if (offer?.MinimumOrderQuantity is > 0 && qty < offer.MinimumOrderQuantity && unit == (offer.PurchaseUomId ?? unit))
                        {
                            warnings.Add($"{ings[p.IngredientId].Name}: {PurchasingRules.Qty(qty)} dưới mức đặt tối thiểu {PurchasingRules.Qty(offer.MinimumOrderQuantity.Value)} của NCC");
                        }
                        decimal amount = Math.Round(qty * price, 0, MidpointRounding.AwayFromZero);
                        total += amount;
                        db.PurchaseOrderLine.Add(new PurchaseOrderLine
                        {
                            Id = Guid.NewGuid(), PurchaseOrderId = po.Id, IngredientId = p.IngredientId, Quantity = qty, UnitId = unit, UomId = unit, UnitPrice = price,
                            LineAmount = amount, Amount = amount, PurchaseRequestId = pr.Id,
                        });
                    }
                    po.TotalAmount = total;
                }
                // D-180 i: yêu cầu mua (Nháp) cùng nguyên liệu × ngày giao → đã lên phiếu.
                var consumed = await ConsumeRequestsAsync(priced.Select(p => (p.IngredientId, p.Day)).Distinct().ToList(), pr.Id, number, request.ListRequestLineId);
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Insert);
                decimal slipTotal = priced.Sum(p => p.Qty * p.Price);
                string message;
                if (_rules.PurchaseSlipAutoApproveMaxAmount > 0 && slipTotal <= _rules.PurchaseSlipAutoApproveMaxAmount && priced.All(p => p.Qty > 0) && !needReason) // MUA-01.2: dòng bất thường → người duyệt xem, không tự duyệt
                {
                    // D-180 d: ngưỡng cấu hình (mặc định 0 = tắt) – phiếu dưới ngưỡng tự duyệt cả phiếu.
                    var keys = priced.Select(p => PurchaseSlipRules.Key(p.SupplierId, p.Day)).Distinct().ToList();
                    warnings.AddRange(await ApplyGroupsAsync(pr, keys, true, null));
                    pr.Status = PurchaseRequestStatus.Approved;
                    pr.Note = PurchasingRules.AppendNote(pr.Note, $"Tự duyệt: tổng {PurchasingRules.Money(slipTotal)} ≤ ngưỡng {PurchasingRules.Money(_rules.PurchaseSlipAutoApproveMaxAmount)}");
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                    message = string.Format(ConstantHelper.Message.PurchaseSlipAutoApproved, number);
                }
                else
                {
                    var (approval, approvalError) = await _approvalRequestService.CreateAsync(PurchaseRequestStatus.BusinessType, pr.Id);
                    if (approvalError != null)
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<PurchaseSlipDetailModel>.Fail(approvalError);
                    }
                    message = string.Format(ConstantHelper.Message.PurchaseSlipCreated, number, prLines.Count, approval!.RequestNo);
                }
                _unitOfWork.CommitTransaction();
                await NotifyStoreConsumedAsync(consumed, number); // MH-1.8 (D-217 j): báo người gửi đề nghị
                var detail = await SlipDetailAsync(pr.Id);
                if (unusual.Count > 0)
                {
                    warnings.Insert(0, string.Format(ConstantHelper.Message.PurchaseSlipUnusualLines, unusual.Count) + " " + string.Join("; ", unusual.Take(3)));
                }
                return Result<PurchaseSlipDetailModel>.Success(detail!, warnings.Count == 0 ? message : message + " – " + string.Join("; ", warnings.Distinct().Take(5)));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateSlip: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>Số + đơn giá theo đơn vị mua của bảng giá (như ConvertToPurchaseOrder); thiếu quy đổi → giữ đơn vị dòng + cảnh báo.</summary>
        private async Task<(Guid Unit, decimal Qty, decimal Price, string? Warning)> PurchaseQtyAsync(Guid lineUnit, decimal qty, decimal pricePerLineUnit, SupplierMaterial? offer, DateTime on, string? name)
        {
            Guid pu = offer?.PurchaseUomId is { } p && p != Guid.Empty ? p : lineUnit;
            if (pu == lineUnit || lineUnit == Guid.Empty)
            {
                return (lineUnit, Ceil4(qty), pricePerLineUnit, null);
            }
            decimal? conv = await _uomConversionService.ConvertAsync(qty, lineUnit, pu, on);
            if (conv is not > 0)
            {
                return (lineUnit, Ceil4(qty), pricePerLineUnit, $"{name}: thiếu quy đổi sang đơn vị mua của NCC – đơn giữ đơn vị của phiếu");
            }
            decimal q = Ceil4(conv.Value);
            decimal price = offer?.UnitPrice is > 0 ? offer.UnitPrice.Value : Math.Round(pricePerLineUnit * qty / q, 2, MidpointRounding.AwayFromZero);
            return (pu, q, price, null);
        }

        /// <summary>Dòng yêu cầu mua (đề nghị Nháp, không phải phiếu) cùng nguyên liệu × ngày → cột SlipRequestId = phiếu mua (GAP-COL-1); yêu cầu hết dòng → Đã lập (Converted).</summary>
        /// <remarks>MH-1.8 (D-217 j): <paramref name="requestLineIds"/> = dòng đề nghị của kho kinh doanh chọn đưa vào phiếu (cùng nguyên liệu có trên phiếu) – nhận cả khi khác ngày
        /// (đề nghị cũ chưa có ngày cần). Dòng kinh doanh đã từ chối không nhận. Trả (người gửi, số đề nghị) để báo lại.</remarks>
        private async Task<List<(Guid? Requester, string? Number)>> ConsumeRequestsAsync(List<(Guid IngredientId, DateTime Day)> cells, Guid slipId, string slipNumber, IReadOnlyCollection<Guid>? requestLineIds = null)
        {
            if (cells.Count == 0)
            {
                return [];
            }
            var db = _unitOfWork.DbContext;
            var ingIds = cells.Select(c => c.IngredientId).Distinct().ToList();
            var explicitIds = requestLineIds?.Distinct().ToHashSet() ?? [];
            var rows = await (from l in db.PurchaseRequestLine
                              join p in db.PurchaseRequest on l.PurchaseRequestId equals p.Id
                              where !l.IsDeleted && !p.IsDeleted && p.Status == PurchaseRequestStatus.Draft && ingIds.Contains(l.IngredientId) && l.Quantity > 0 && l.LineKind != PurchaseLineKind.Decrease
                                    && l.SlipRequestId == null && p.RequestKind != PurchaseRequestKind.Slip && (l.DecisionStatus == null || l.DecisionStatus != PurchaseSlipRules.Rejected)
                              select new { Line = l, Pr = p }).ToListAsync();
            var set = cells.Select(c => (c.IngredientId, c.Day.Date)).ToHashSet();
            var touched = new Dictionary<Guid, PurchaseRequest>();
            foreach (var r in rows.Where(r => explicitIds.Contains(r.Line.Id) || ((r.Line.RequiredDate ?? r.Pr.RequiredDate) is { } d && set.Contains((r.Line.IngredientId, d.Date)))))
            {
                r.Line.SlipRequestId = slipId;
                touched[r.Pr.Id] = r.Pr;
            }
            foreach (var pr in touched.Values)
            {
                // Dòng đã theo dõi (identity resolution) giữ SlipRequestId vừa gán.
                var all = await db.PurchaseRequestLine.Where(l => l.PurchaseRequestId == pr.Id && !l.IsDeleted && l.Quantity > 0 && l.LineKind != PurchaseLineKind.Decrease).ToListAsync();
                if (all.All(l => l.SlipRequestId != null || l.DecisionStatus == PurchaseSlipRules.Rejected))
                {
                    pr.Status = PurchaseRequestStatus.Converted;
                    pr.Note = PurchasingRules.AppendNote(pr.Note, $"Đã lên phiếu mua {slipNumber}");
                }
            }
            return [.. touched.Values.Where(p => p.RequestKind == PurchaseRequestKind.Request).Select(p => (p.RequesterId ?? p.CreatedBy, p.RequestNumber ?? p.RequestNo))];
        }

        // ============================================================ PM-1.2 duyệt

        /// <summary>
        /// Duyệt / từ chối cả phiếu hoặc các nhóm NCC × ngày giao đã chọn. Phủ hết nhóm còn chờ → qua engine (bước duyệt, hash nội dung, ApprovalDecision);
        /// một phần → ghi ngay sau khi kiểm quyền Duyệt + không phải người lập (D-163 K).
        /// </summary>
        public async Task<IResult<PurchaseSlipDetailModel>> DecideSlip(PurchaseSlipDecideRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var pr = await db.PurchaseRequest.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.Id && !p.IsDeleted);
                if (pr == null || !PurchaseSlipRules.IsSlip(pr))
                {
                    return Result<PurchaseSlipDetailModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                if (pr.Status != PurchaseRequestStatus.PendingApproval)
                {
                    return Result<PurchaseSlipDetailModel>.Fail(string.Format(ConstantHelper.Message.PurchaseSlipNotPending, pr.RequestNumber));
                }
                string? reason = request.Reason?.Trim();
                if (!request.Approve && (string.IsNullOrEmpty(reason) || reason.Length < 3))
                {
                    return Result<PurchaseSlipDetailModel>.Fail(ConstantHelper.Message.RejectReasonRequired);
                }
                var (can, why) = await _approvalRequestService.CanDecideAsync(PurchaseRequestStatus.BusinessType, pr.Id);
                if (!can)
                {
                    return Result<PurchaseSlipDetailModel>.Fail(why ?? ConstantHelper.Message.ApprovalNoRight);
                }
                var lines = await db.PurchaseRequestLine.AsNoTracking().Where(l => l.PurchaseRequestId == pr.Id && !l.IsDeleted).ToListAsync();
                var pendingKeys = lines.Where(l => PurchaseSlipRules.DecisionOf(l) == PurchaseSlipRules.Pending && PurchaseSlipRules.SupplierOf(l) != null)
                    .Select(l => PurchaseSlipRules.Key(PurchaseSlipRules.SupplierOf(l)!.Value, (l.RequiredDate ?? pr.RequiredDate ?? _clock.Today).Date)).Distinct().ToList();
                var keys = request.ListGroupKey is { Count: > 0 } k ? k.Distinct().ToList() : pendingKeys;
                if (keys.Count == 0 || keys.Any(x => !pendingKeys.Contains(x)))
                {
                    return Result<PurchaseSlipDetailModel>.Fail(ConstantHelper.Message.PurchaseSlipGroupInvalid);
                }
                string number = pr.RequestNumber ?? pr.RequestNo ?? string.Empty;
                if (keys.Count == pendingKeys.Count)
                {
                    // Quyết định phủ hết phần còn chờ → engine (ApplyDecisionAsync làm phần còn lại + đóng phiếu).
                    var progress = await _approvalRequestService.OpenProgressAsync(PurchaseRequestStatus.BusinessType, pr.Id);
                    if (progress == null)
                    {
                        return Result<PurchaseSlipDetailModel>.Fail(string.Format(ConstantHelper.Message.PurchaseSlipNotPending, number));
                    }
                    var r = await _approvalRequestService.Decide(new ApprovalDecideRequest { Id = progress.Id, Approve = request.Approve, Note = reason });
                    if (r.ResponseCode != 200)
                    {
                        return Result<PurchaseSlipDetailModel>.Fail(r.ResponseMessage ?? ConstantHelper.Message.InternalServer);
                    }
                }
                else
                {
                    if (request.Approve && (reason?.Length ?? 0) < 3 && await SlipReasonRequiredAsync(pr, lines, keys) is { } need)
                    {
                        return Result<PurchaseSlipDetailModel>.Fail(need); // MUA-01.2: "Duyệt phần đã chọn" không qua engine → kiểm riêng ở đây
                    }
                    using var tran = await _unitOfWork.OpenTransaction();
                    try
                    {
                        await DbLocks.DocumentAsync(db, "PurchaseRequest", pr.Id);
                        var tracked = await db.PurchaseRequest.FirstAsync(p => p.Id == pr.Id);
                        await ApplyGroupsAsync(tracked, keys, request.Approve, reason);
                        if (request.Approve && !string.IsNullOrEmpty(reason))
                        {
                            tracked.Note = PurchasingRules.AppendNote(tracked.Note, $"Duyệt {keys.Count} đơn: {reason}"); // MUA-01.2: lý do lưu ở ghi chú phiếu + AuditChange
                        }
                        await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                        _unitOfWork.CommitTransaction();
                    }
                    catch
                    {
                        _unitOfWork.RollbackTransaction();
                        throw;
                    }
                }
                var detail = await SlipDetailAsync(pr.Id);
                string msg = keys.Count == detail!.ListGroup.Count
                    ? string.Format(request.Approve ? ConstantHelper.Message.PurchaseSlipAllApproved : ConstantHelper.Message.PurchaseSlipAllRejected, number)
                    : string.Format(request.Approve ? ConstantHelper.Message.PurchaseSlipGroupsApproved : ConstantHelper.Message.PurchaseSlipGroupsRejected, keys.Count, number)
                    + (detail!.Slip.Status == PurchaseSlipRules.Pending ? string.Format(ConstantHelper.Message.PurchaseSlipStillPending, detail.ListGroup.Count(g => g.Decision == PurchaseSlipRules.Pending))
                        : " – " + detail.Slip.StatusName);
                return Result<PurchaseSlipDetailModel>.Success(detail, msg);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DecideSlip: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>MUA-01.2: các dòng còn chờ duyệt của phiếu (lọc theo nhóm nếu có) khiến duyệt phải ghi lý do.</summary>
        internal static async Task<List<(string Key, string Text)>> SlipReasonLinesAsync(AppDelicare.Data.Connection.DatabaseContext db, AppDelicare.Model.Option.BusinessRulesOptions rules, DateTime today, PurchaseRequest pr, List<PurchaseRequestLine> lines,
            Dictionary<(Guid IngredientId, Guid UnitId), PurchaseLineCheck.Ref>? historyAll = null, Dictionary<Guid, string>? namesAll = null, Dictionary<Guid, string>? unitsAll = null)
        {
            var pending = lines.Where(l => PurchaseSlipRules.DecisionOf(l) == PurchaseSlipRules.Pending && !PurchaseSlipRules.IsDecrease(l) && PurchaseSlipRules.SupplierOf(l) != null).ToList();
            if (pending.Count == 0)
            {
                return [];
            }
            var ingIds = pending.Select(l => l.IngredientId).Distinct().ToList();
            // PERF-1 đợt 3: nơi gọi đã đọc cho mọi dòng của phiếu (tập lớn hơn, mỗi nguyên liệu tính riêng nên giá trị như nhau) → dùng lại.
            var history = historyAll ?? await PurchaseLineCheck.HistoryAsync(db, rules, ingIds, today, pr.Id);
            var names = namesAll ?? await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name ?? i.Code ?? string.Empty);
            var units = unitsAll ?? await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Symbol ?? u.Name ?? u.Code ?? string.Empty);
            var result = new List<(string, string)>();
            foreach (var l in pending)
            {
                Guid unit = l.UnitId != Guid.Empty ? l.UnitId : l.UomId;
                DateTime day = (l.RequiredDate ?? pr.RequiredDate ?? today).Date;
                if (PurchaseLineCheck.ReasonLine(names.GetValueOrDefault(l.IngredientId), day, PurchaseSlipRules.Signed(l), PurchaseSlipRules.PriceOf(l), units.GetValueOrDefault(unit),
                        history.GetValueOrDefault((l.IngredientId, unit)), rules, PurchaseLineCheck.PortionOf(l.Note)) is { } text)
                {
                    result.Add((PurchaseSlipRules.Key(PurchaseSlipRules.SupplierOf(l)!.Value, day), text));
                }
            }
            return result;
        }

        private async Task<string?> SlipReasonRequiredAsync(PurchaseRequest pr, List<PurchaseRequestLine> lines, IReadOnlyCollection<string>? keys)
        {
            var bad = (await SlipReasonLinesAsync(_unitOfWork.DbContext, _rules, _clock.Today, pr, lines)).Where(x => keys == null || keys.Contains(x.Key)).Select(x => x.Text).ToList();
            return bad.Count == 0 ? null
                : string.Format(ConstantHelper.Message.PurchaseSlipReasonRequired, string.Join("; ", bad.Take(3)) + (bad.Count > 3 ? $" và {bad.Count - 3} dòng khác" : string.Empty));
        }

        /// <summary>MUA-01.2: engine duyệt (Phê duyệt, hàng loạt, Việc của tôi, bot, đường cũ) hỏi phiếu có bắt buộc lý do khi duyệt không.</summary>
        public async Task<string?> ApproveNoteRequiredAsync(Guid id)
        {
            var db = _unitOfWork.DbContext;
            var pr = await db.PurchaseRequest.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);
            return pr == null || !PurchaseSlipRules.IsSlip(pr) ? null
                : await SlipReasonRequiredAsync(pr, await db.PurchaseRequestLine.AsNoTracking().Where(l => l.PurchaseRequestId == id && !l.IsDeleted).ToListAsync(), null);
        }

        /// <summary>Engine (cấp cuối / bot / hộp duyệt chung): mọi nhóm còn chờ duyệt hoặc từ chối, rồi chốt trạng thái phiếu. Gọi trong transaction của engine.</summary>
        private async Task<string?> ApplySlipDecisionAsync(PurchaseRequest pr, bool approved, string? note)
        {
            var db = _unitOfWork.DbContext;
            var lines = await db.PurchaseRequestLine.Where(l => l.PurchaseRequestId == pr.Id && !l.IsDeleted).ToListAsync();
            var keys = lines.Where(l => PurchaseSlipRules.DecisionOf(l) == PurchaseSlipRules.Pending && PurchaseSlipRules.SupplierOf(l) != null)
                .Select(l => PurchaseSlipRules.Key(PurchaseSlipRules.SupplierOf(l)!.Value, (l.RequiredDate ?? pr.RequiredDate ?? _clock.Today).Date)).Distinct().ToList();
            if (keys.Count > 0)
            {
                await ApplyGroupsAsync(pr, keys, approved, approved ? null : note);
            }
            bool anyApproved = lines.Any(l => PurchaseSlipRules.DecisionOf(l) == PurchaseSlipRules.Approved);
            pr.Status = anyApproved ? PurchaseRequestStatus.Approved : PurchaseRequestStatus.Rejected;
            if (approved && !string.IsNullOrWhiteSpace(note))
            {
                pr.Note = PurchasingRules.AppendNote(pr.Note, "Duyệt: " + note.Trim());
            }
            _unitOfWork.PurchaseRequestRepository.Update(pr);
            await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
            return null;
        }

        /// <summary>
        /// Áp quyết định cho các nhóm NCC × ngày giao (không mở transaction). Duyệt: đơn Nháp của nhóm gộp vào đơn Đã duyệt chưa gửi cùng NCC × ngày
        /// (D-152 – gộp lúc duyệt) rồi xóa mềm, không có → Đã duyệt (đã có đơn gửi NCC → Đơn bổ sung); dòng giảm → giảm đơn chưa gửi / đơn đã gửi + thẻ Báo giảm.
        /// Từ chối: đơn Nháp → Hủy, lý do vào ghi chú phiếu. Trả cảnh báo.
        /// </summary>
        private async Task<List<string>> ApplyGroupsAsync(PurchaseRequest pr, IReadOnlyCollection<string> keys, bool approve, string? reason)
        {
            var db = _unitOfWork.DbContext;
            var warnings = new List<string>();
            DateTime now = _clock.Now;
            string number = pr.RequestNumber ?? pr.RequestNo ?? string.Empty;
            var lines = await db.PurchaseRequestLine.Where(l => l.PurchaseRequestId == pr.Id && !l.IsDeleted).ToListAsync();
            var tracked = db.ChangeTracker.Entries<PurchaseRequestLine>().Where(e => e.Entity.PurchaseRequestId == pr.Id && !e.Entity.IsDeleted).Select(e => e.Entity).ToList();
            lines = [.. lines.Union(tracked)];
            var drafts = await db.PurchaseOrder.Where(o => o.PurchaseRequestId == pr.Id && !o.IsDeleted && o.Status == PurchaseOrderStatus.Draft).ToListAsync();
            drafts = [.. drafts.Union(db.ChangeTracker.Entries<PurchaseOrder>().Where(e => e.Entity.PurchaseRequestId == pr.Id && !e.Entity.IsDeleted && e.Entity.Status == PurchaseOrderStatus.Draft).Select(e => e.Entity))];
            var ingIds = lines.Select(l => l.IngredientId).Distinct().ToList();
            var names = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name ?? i.Code ?? string.Empty);
            foreach (string key in keys)
            {
                if (PurchaseSlipRules.ParseKey(key) is not { } pk)
                {
                    continue;
                }
                var (sup, day) = pk;
                var mine = lines.Where(l => PurchaseSlipRules.SupplierOf(l) == sup && (l.RequiredDate ?? pr.RequiredDate)?.Date == day && PurchaseSlipRules.DecisionOf(l) == PurchaseSlipRules.Pending).ToList();
                var draft = drafts.FirstOrDefault(o => o.SupplierId == sup && PurchaseOrderMerge.DeliveryDay(o) == day);
                string supName = await db.Supplier.AsNoTracking().Where(s => s.Id == sup).Select(s => s.Name).FirstOrDefaultAsync() ?? string.Empty;
                if (!approve)
                {
                    foreach (var l in mine)
                    {
                        PurchaseSlipRules.Decide(l, PurchaseSlipRules.Rejected, _currentActor.Actor?.UserId, now);
                    }
                    if (draft != null)
                    {
                        draft.Status = PurchaseOrderStatus.Cancelled;
                        draft.Note = PurchasingRules.AppendNote(draft.Note, $"Hủy: phiếu mua {number} bị từ chối – {reason}");
                    }
                    pr.Note = PurchasingRules.AppendNote(pr.Note, $"Từ chối {supName} · giao {day:dd/MM}: {reason}");
                    continue;
                }
                await DbLocks.AcquireAsync(db, $"PoMerge:{sup:N}:{day:yyyyMMdd}");
                var (open, sent) = await OpenApprovedAsync(sup, day, draft?.Id);
                if (draft != null)
                {
                    var draftLines = await db.PurchaseOrderLine.Where(l => l.PurchaseOrderId == draft.Id && !l.IsDeleted).ToListAsync();
                    draftLines = [.. draftLines.Union(db.ChangeTracker.Entries<PurchaseOrderLine>().Where(e => e.Entity.PurchaseOrderId == draft.Id && !e.Entity.IsDeleted).Select(e => e.Entity))];
                    // MH-1.5 (D-217 g): lựa chọn của người lập giữ tới lúc duyệt. Gộp → đơn đã gửi còn nhận được thì cộng vào (cần báo bổ sung);
                    // kho đã nhận / đơn đã đóng lúc duyệt → tự thành đơn mới + ghi chú. Đơn Đã duyệt chưa gửi cùng NCC × ngày luôn tự cộng.
                    var choice = PurchaseOrderMerge.ChoiceOf(draft.Note);
                    PurchaseOrder? mergeSent = null, chosen = null;
                    string? fallback = null;
                    if (choice is { } c0)
                    {
                        chosen = await db.PurchaseOrder.FirstOrDefaultAsync(o => o.Id == c0.SentId);
                    }
                    if (open == null && choice is { Merge: true })
                    {
                        if (chosen != null && await PurchaseOrderMerge.CanMergeIntoAsync(db, chosen))
                        {
                            mergeSent = chosen;
                        }
                        else
                        {
                            fallback = $"Đơn {chosen?.PurchaseOrderNumber ?? chosen?.PONo} đã được kho nhận / đã đóng lúc duyệt – thành đơn mới, giao riêng";
                        }
                    }
                    var target = open ?? mergeSent;
                    if (target != null)
                    {
                        // Gộp vào đơn cùng NCC × ngày (NCC nhận 1 đơn) – dòng cùng nguyên liệu cộng vào, giữ thẻ nguồn [PR:].
                        var targetLines = await db.PurchaseOrderLine.Where(l => l.PurchaseOrderId == target.Id && !l.IsDeleted).ToListAsync();
                        decimal before = target.TotalAmount ?? 0m;
                        foreach (var dl in draftLines)
                        {
                            var same = targetLines.FirstOrDefault(t => t.IngredientId == dl.IngredientId);
                            decimal? q = same == null ? null : same.UnitId == dl.UnitId ? dl.Quantity : await _uomConversionService.ConvertAsync(dl.Quantity, dl.UnitId, same.UnitId, day);
                            decimal had = same?.Quantity ?? 0m, add;
                            Guid unitOf;
                            if (same != null && q is > 0)
                            {
                                same.Quantity += q.Value;
                                same.LineAmount = Math.Round(same.Quantity * same.UnitPrice, 0, MidpointRounding.AwayFromZero);
                                same.Amount = same.LineAmount;
                                PurchaseOrderMerge.AddSource(same, pr.Id);
                                add = q.Value; unitOf = same.UnitId;
                            }
                            else
                            {
                                var nl = new PurchaseOrderLine
                                {
                                    Id = Guid.NewGuid(), PurchaseOrderId = target.Id, IngredientId = dl.IngredientId, Quantity = dl.Quantity, UnitId = dl.UnitId, UomId = dl.UnitId,
                                    UnitPrice = dl.UnitPrice, LineAmount = dl.LineAmount, Amount = dl.LineAmount, Note = dl.Note, PurchaseRequestId = dl.PurchaseRequestId ?? pr.Id,
                                };
                                db.PurchaseOrderLine.Add(nl);
                                targetLines.Add(nl);
                                add = dl.Quantity; unitOf = dl.UnitId; had = 0m;
                            }
                            if (mergeSent != null)
                            {
                                // Dấu vết từng phiếu góp bao nhiêu + phần chờ báo NCC (tin / Excel / PDF: "thêm x, tổng y").
                                string u = await db.UnitMeasure.AsNoTracking().Where(x => x.Id == unitOf).Select(x => x.Symbol ?? x.Name).FirstOrDefaultAsync() ?? string.Empty;
                                mergeSent.Note = PurchasingRules.AppendNote(mergeSent.Note, $"Thêm {names.GetValueOrDefault(dl.IngredientId)} {PurchasingRules.Qty(had)} + {PurchasingRules.Qty(add)} = {PurchasingRules.Qty(had + add)} {u} theo phiếu mua {number} {PurchaseOrderMerge.AddedTag(dl.IngredientId, add)}");
                            }
                            dl.IsDeleted = true;
                            dl.DeletedDate = now;
                            dl.DeletedBy = _currentActor.Actor?.UserId;
                        }
                        target.TotalAmount = targetLines.Sum(t => t.LineAmount);
                        target.Note = PurchasingRules.AppendNote(target.Note, PurchaseOrderMerge.MergedNote($"phiếu mua {number}", before, target.TotalAmount ?? 0m));
                        if (mergeSent != null)
                        {
                            mergeSent.DecreasePending = true; // "Cần báo bổ sung": cờ báo NCC thay đổi có sẵn (không thêm cột) – tab gửi NCC đọc thẻ [BAO_THEM:]
                        }
                        draft.IsDeleted = true;
                        draft.DeletedDate = now;
                        draft.DeletedBy = _currentActor.Actor?.UserId;
                        draft.Note = PurchasingRules.AppendNote(draft.Note, $"Đã gộp vào {target.PurchaseOrderNumber ?? target.PONo} khi duyệt");
                    }
                    else
                    {
                        draft.Status = PurchaseOrderStatus.Approved;
                        draft.Note = PurchasingRules.AppendNote(draft.Note, $"Duyệt theo phiếu mua {number}");
                        var orig = chosen ?? sent;
                        if (orig != null)
                        {
                            string origNo = orig.PurchaseOrderNumber ?? orig.PONo ?? string.Empty;
                            draft.SupplementOfId = orig.Id;
                            draft.Note = PurchasingRules.AppendNote(choice is { Merge: false } ? $"Đơn tách khỏi {origNo} – giao chuyến khác, kho nhận riêng" : $"Đơn bổ sung cho {origNo} (đơn gốc đã gửi NCC) – gửi riêng", draft.Note);
                        }
                        if (fallback != null)
                        {
                            draft.Note = PurchasingRules.AppendNote(draft.Note, fallback);
                            warnings.Add(fallback);
                        }
                        await ClassifyWeeklyAsync(draft, day, now);
                    }
                }
                // Dòng giảm: giảm đơn đã duyệt chưa gửi; đơn đã gửi (chưa nhận) → giảm + thẻ Báo giảm.
                foreach (var dec in mine.Where(PurchaseSlipRules.IsDecrease))
                {
                    string? w = await DecreaseOrdersAsync(sup, day, dec, number, names.GetValueOrDefault(dec.IngredientId));
                    if (w != null)
                    {
                        warnings.Add(w);
                    }
                }
                foreach (var l in mine)
                {
                    PurchaseSlipRules.Decide(l, PurchaseSlipRules.Approved, _currentActor.Actor?.UserId, now);
                }
            }
            return warnings;
        }

        /// <summary>Đơn Đã duyệt chưa gửi (chưa có phiếu nhập) + đơn đã gửi gốc của NCC × ngày (bỏ đơn Nháp của các phiếu).</summary>
        private async Task<(PurchaseOrder? Open, PurchaseOrder? Sent)> OpenApprovedAsync(Guid supplierId, DateTime day, Guid? exceptId)
        {
            var db = _unitOfWork.DbContext;
            DateTime from = day.Date, to = day.Date.AddDays(1);
            var list = await db.PurchaseOrder.Where(o => !o.IsDeleted && o.SupplierId == supplierId && o.Status != PurchaseOrderStatus.Cancelled && o.Status != PurchaseOrderStatus.Draft
                && o.Id != exceptId && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= from && (o.ExpectedDeliveryDate ?? o.ExpectedDate) < to).ToListAsync();
            list = [.. list.Union(db.ChangeTracker.Entries<PurchaseOrder>().Select(e => e.Entity).Where(o => !o.IsDeleted && o.SupplierId == supplierId && o.Status == PurchaseOrderStatus.Approved
                && o.Id != exceptId && PurchaseOrderMerge.DeliveryDay(o) == from))];
            var ids = list.Select(o => o.Id).ToList();
            var withReceipt = (await db.GoodsReceipt.AsNoTracking().Where(g => g.PurchaseOrderId != null && ids.Contains(g.PurchaseOrderId.Value) && !g.IsDeleted && g.Status != GoodsReceiptStatus.Cancelled)
                .Select(g => g.PurchaseOrderId!.Value).ToListAsync()).ToHashSet();
            var open = list.Where(o => o.Status == PurchaseOrderStatus.Approved && !withReceipt.Contains(o.Id))
                .OrderBy(o => o.SupplementOfId == null ? 0 : 1).ThenBy(o => o.CreatedDate).FirstOrDefault();
            var sent = list.Where(o => o.Status is PurchaseOrderStatus.Sent or PurchaseOrderStatus.PartiallyReceived or PurchaseOrderStatus.Received or PurchaseOrderStatus.Closed
                    || (o.Status == PurchaseOrderStatus.Approved && withReceipt.Contains(o.Id)))
                .OrderBy(o => o.SupplementOfId == null ? 0 : 1).ThenBy(o => o.CreatedDate).FirstOrDefault();
            return (open, sent);
        }

        /// <summary>Giảm theo dòng giảm của phiếu (LineKind DECREASE) trên đơn của NCC × ngày: đơn Đã duyệt chưa gửi trước, rồi đơn đã gửi chưa nhận (cờ DecreasePending). Hết chỗ giảm → cảnh báo.</summary>
        private async Task<string?> DecreaseOrdersAsync(Guid supplierId, DateTime day, PurchaseRequestLine dec, string number, string? name)
        {
            var db = _unitOfWork.DbContext;
            DateTime from = day.Date, to = day.Date.AddDays(1);
            var pos = await db.PurchaseOrder.Where(o => !o.IsDeleted && o.SupplierId == supplierId && (o.Status == PurchaseOrderStatus.Approved || o.Status == PurchaseOrderStatus.Sent)
                && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= from && (o.ExpectedDeliveryDate ?? o.ExpectedDate) < to).ToListAsync();
            var ids = pos.Select(o => o.Id).ToList();
            var received = (await db.GoodsReceipt.AsNoTracking().Where(g => g.PurchaseOrderId != null && ids.Contains(g.PurchaseOrderId.Value) && !g.IsDeleted && g.Status != GoodsReceiptStatus.Cancelled)
                .Select(g => g.PurchaseOrderId!.Value).ToListAsync()).ToHashSet();
            decimal left = dec.Quantity;
            foreach (var po in pos.Where(o => !received.Contains(o.Id)).OrderBy(o => o.Status == PurchaseOrderStatus.Approved ? 0 : 1).ThenByDescending(o => o.CreatedDate))
            {
                var poLines = await db.PurchaseOrderLine.Where(l => l.PurchaseOrderId == po.Id && !l.IsDeleted).ToListAsync();
                foreach (var l in poLines.Where(l => l.IngredientId == dec.IngredientId && l.Quantity > 0))
                {
                    if (left <= 0)
                    {
                        break;
                    }
                    decimal? inLine = l.UnitId == dec.UnitId ? left : await _uomConversionService.ConvertAsync(left, dec.UnitId, l.UnitId, day);
                    if (inLine is not > 0)
                    {
                        continue;
                    }
                    decimal cut = Math.Min(l.Quantity, Ceil4(inLine.Value));
                    decimal old = l.Quantity;
                    l.Quantity -= cut;
                    l.LineAmount = Math.Round(l.Quantity * l.UnitPrice, 0, MidpointRounding.AwayFromZero);
                    l.Amount = l.LineAmount;
                    PurchaseOrderMerge.AddSource(l, dec.PurchaseRequestId);
                    if (l.Quantity <= 0)
                    {
                        l.IsDeleted = true;
                        l.DeletedDate = _clock.Now;
                        l.DeletedBy = _currentActor.Actor?.UserId;
                    }
                    decimal back = l.UnitId == dec.UnitId ? cut : await _uomConversionService.ConvertAsync(cut, l.UnitId, dec.UnitId, day) ?? cut;
                    left -= back;
                    string text = $"Giảm {name} {PurchasingRules.Qty(old)} → {PurchasingRules.Qty(l.Quantity)} theo phiếu mua {number}";
                    po.DecreasePending = po.DecreasePending || po.Status == PurchaseOrderStatus.Sent;
                    po.Note = PurchasingRules.AppendNote(po.Note, po.Status == PurchaseOrderStatus.Sent ? text + " (báo NCC)" : text);
                }
                po.TotalAmount = poLines.Where(l => !l.IsDeleted).Sum(l => l.LineAmount);
            }
            return left > 0.0001m ? string.Format(ConstantHelper.Message.PurchaseSlipDecreaseLeft, name, PurchasingRules.Qty(left)) : null;
        }

        /// <summary>D-180 g: ngày giao thuộc tuần sau, duyệt trước Thứ 2 tuần đó = đơn tuần (WEEKLY + số DT-… của tuần); sau đó = phát sinh (ADHOC).</summary>
        private async Task ClassifyWeeklyAsync(PurchaseOrder po, DateTime day, DateTime now)
        {
            var db = _unitOfWork.DbContext;
            if (_rules.Purchase?.WeeklyOrder != true)
            {
                // Công tắc đơn tuần tắt → đơn ngày (cuốn chiếu) như cũ. PROPOSED – BA/PO CONFIRM (D-180 g giữ phân loại khi bật).
                po.OrderKind = PurchaseOrderKind.Daily;
                return;
            }
            DateTime monday = WeeklyPurchaseRules.MondayOf(day);
            po.OrderKind = now < monday ? PurchaseOrderKind.Weekly : PurchaseOrderKind.Adhoc;
            DateTime end = monday.AddDays(7);
            string? no = await db.PurchaseOrder.AsNoTracking().Where(o => !o.IsDeleted && o.WeeklyOrderNo != null && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= monday && (o.ExpectedDeliveryDate ?? o.ExpectedDate) < end)
                .Select(o => o.WeeklyOrderNo).FirstOrDefaultAsync();
            no ??= db.ChangeTracker.Entries<PurchaseOrder>().Select(e => e.Entity).FirstOrDefault(o => o.WeeklyOrderNo != null && PurchaseOrderMerge.DeliveryDay(o) is { } d && d >= monday && d < end)?.WeeklyOrderNo;
            po.WeeklyOrderNo = no ?? await _documentNumberService.NextAsync(DocumentKind.WeeklyPurchaseOrder, monday);
        }

        // ============================================================ danh sách / chi tiết

        public async Task<IResults<PurchaseSlipRowModel>> GetSlips(PurchaseSlipSearchRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var prs = await db.PurchaseRequest.AsNoTracking().Where(p => !p.IsDeleted && p.RequestKind == PurchaseRequestKind.Slip).OrderByDescending(p => p.RequestDate).ToListAsync();
                var rows = await SlipRowsAsync(prs);
                string q = Agent.QuickSpecs.Fold(request.SearchText);
                var list = rows.Where(r => string.IsNullOrEmpty(request.Status) || r.Status == request.Status.Trim().ToUpperInvariant()
                        || (request.Status.Trim().ToUpperInvariant() == PurchaseSlipRules.Approved && r.Status == PurchaseSlipRules.Partial))
                    .Where(r => request.DeliveryDate == null || r.ListDate.Contains(request.DeliveryDate.Value.Date))
                    .Where(r => q.Length == 0 || Agent.QuickSpecs.Fold((r.Number ?? string.Empty) + " " + (r.CreatedByName ?? string.Empty) + " " + string.Join(" ", r.SupplierNames)).Contains(q))
                    .ToList();
                // MH-1.6 (D-217 c): tab Chờ duyệt / Cần gửi NCC / NCC trễ hẹn.
                string tab = (request.Tab ?? string.Empty).Trim().ToUpperInvariant();
                Dictionary<Guid, List<SlipOrderState>>? orders = null;
                if (tab == "PENDING")
                {
                    list = [.. list.Where(r => r.Status == PurchaseSlipRules.Pending)];
                }
                else if (tab == "SEND" || tab == "LATE")
                {
                    orders = await SlipOrdersAsync(db, [.. list.Select(r => r.Id)], _clock.Today);
                    list = [.. list.Where(r => orders.TryGetValue(r.Id, out var os) && os.Any(o => tab == "SEND" ? o.SendKind != null : o.Late))];
                }
                int size = Math.Clamp(request.PageSize, 1, 200), page = Math.Max(1, request.Page);
                var pageRows = list.Skip((page - 1) * size).Take(size).ToList();
                orders ??= await SlipOrdersAsync(db, [.. pageRows.Select(r => r.Id)], _clock.Today);
                for (int i = 0; i < pageRows.Count; i++)
                {
                    pageRows[i].STT = (page - 1) * size + i + 1;
                    var os = orders.GetValueOrDefault(pageRows[i].Id) ?? [];
                    pageRows[i].ToSendCount = os.Count(o => o.SendKind != null);
                    pageRows[i].LateCount = os.Count(o => o.Late);
                }
                return new Results<PurchaseSlipRowModel>([.. pageRows.Cast<PurchaseSlipRowModel>()], list.Count) { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSlips: ", ex.ToString()));
                throw;
            }
        }

        private sealed class SlipRow : PurchaseSlipRowModel
        {
            [System.Text.Json.Serialization.JsonIgnore]
            [Newtonsoft.Json.JsonIgnore]
            public List<string> SupplierNames { get; set; } = [];
        }

        private async Task<List<SlipRow>> SlipRowsAsync(List<PurchaseRequest> prs)
        {
            var db = _unitOfWork.DbContext;
            var ids = prs.Select(p => p.Id).ToList();
            var lines = await db.PurchaseRequestLine.AsNoTracking().Where(l => ids.Contains(l.PurchaseRequestId) && !l.IsDeleted).ToListAsync();
            var supIds = lines.Select(l => PurchaseSlipRules.SupplierOf(l)).Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
            var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code ?? string.Empty);
            var users = await CommonAccess.UserNamesAsync(db, prs.Select(p => p.CreatedBy ?? p.RequesterId));
            return [.. prs.Select(p =>
            {
                var mine = lines.Where(l => l.PurchaseRequestId == p.Id).ToList();
                string st = PurchaseSlipRules.StatusOf(p.Status, mine);
                var dates = mine.Select(l => (l.RequiredDate ?? p.RequiredDate ?? p.RequestDate).Date).Distinct().Order().ToList();
                var groupSups = mine.Select(l => PurchaseSlipRules.SupplierOf(l)).Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
                return new SlipRow
                {
                    Id = p.Id, Number = p.RequestNumber ?? p.RequestNo, CreatedDate = p.CreatedDate > DateTime.MinValue.AddYears(1) ? p.CreatedDate : p.RequestDate, CreatedBy = p.CreatedBy ?? p.RequesterId,
                    CreatedByName = (p.CreatedBy ?? p.RequesterId) is { } u ? users.GetValueOrDefault(u) : null, ListDate = dates, FirstDate = dates.FirstOrDefault(),
                    GroupCount = mine.Select(l => (PurchaseSlipRules.SupplierOf(l), (l.RequiredDate ?? p.RequiredDate)?.Date)).Distinct().Count(), LineCount = mine.Count,
                    TotalAmount = Math.Round(mine.Sum(l => PurchaseSlipRules.Signed(l) * (PurchaseSlipRules.PriceOf(l) ?? 0m)), 0), HasDecrease = mine.Any(PurchaseSlipRules.IsDecrease),
                    Status = st, StatusName = PurchaseSlipRules.StatusName(st), SupplierNames = [.. groupSups.Select(s => sups.GetValueOrDefault(s) ?? string.Empty)],
                    Source = PurchaseSlipRules.SourceOf(p.Note), SourceName = PurchaseSlipRules.SourceOf(p.Note) is { } src ? PurchaseSlipRules.SourceNames[src] : null,
                };
            })];
        }

        public async Task<IResult<PurchaseSlipDetailModel>> GetSlip(Guid id)
        {
            try
            {
                var detail = await SlipDetailAsync(id);
                return detail == null ? Result<PurchaseSlipDetailModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage) : Result<PurchaseSlipDetailModel>.Success(detail, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSlip: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// MH-1.5: đọc chi tiết phiếu (chỉ đọc, ngoài transaction). Hai người duyệt cùng lúc gộp vào cùng đơn đã gửi → lượt đọc sau commit có thể bị SQL Server
        /// chọn làm nạn nhân deadlock (1205) với transaction ghi của người kia – việc ghi đã xong, nên đọc lại (tối đa 3 lần) thay vì báo lỗi 500.
        /// </summary>
        private async Task<PurchaseSlipDetailModel?> SlipDetailAsync(Guid id)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return await SlipDetailOnceAsync(id);
                }
                catch (Exception ex) when (attempt < 3 && ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
                {
                    Log.Warning("[PurchaseRequestService] SlipDetail: deadlock khi đọc lại phiếu {Id}, thử lại lần {Attempt}", id, attempt + 1);
                    _unitOfWork.DbContext.ChangeTracker.Clear();
                    await Task.Delay(50 * attempt);
                }
            }
        }

        private async Task<PurchaseSlipDetailModel?> SlipDetailOnceAsync(Guid id)
        {
            var db = _unitOfWork.DbContext;
            var pr = await db.PurchaseRequest.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);
            if (pr == null || !PurchaseSlipRules.IsSlip(pr))
            {
                return null;
            }
            var row = (await SlipRowsAsync([pr]))[0];
            var lines = await db.PurchaseRequestLine.AsNoTracking().Where(l => l.PurchaseRequestId == id && !l.IsDeleted).ToListAsync();
            var ingIds = lines.Select(l => l.IngredientId).Distinct().ToList();
            var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name ?? i.Code ?? string.Empty);
            var units = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Symbol ?? u.Name ?? u.Code ?? string.Empty);
            var supIds = lines.Select(l => PurchaseSlipRules.SupplierOf(l)).Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
            var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code ?? string.Empty);
            // Đơn mua của phiếu: Nháp / Đã duyệt / Hủy (đầu đơn) + đơn đã gộp (thẻ [PR:] trên dòng).
            var links = await PurchaseOrderMerge.LinksAsync(db, [id], includeCancelled: true);
            var poIds = links.Select(l => l.PurchaseOrderId).Distinct().ToList();
            var pos = await db.PurchaseOrder.AsNoTracking().Where(o => poIds.Contains(o.Id) && !o.IsDeleted).ToListAsync();
            DateTime from = lines.Count == 0 ? _clock.Today : lines.Min(l => (l.RequiredDate ?? pr.RequiredDate ?? _clock.Today).Date), to = lines.Count == 0 ? from : lines.Max(l => (l.RequiredDate ?? pr.RequiredDate ?? _clock.Today).Date).AddDays(1);
            var sentKeys = (await db.PurchaseOrder.AsNoTracking().Where(o => !o.IsDeleted && supIds.Contains(o.SupplierId) && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= from && (o.ExpectedDeliveryDate ?? o.ExpectedDate) < to
                    && (o.Status == PurchaseOrderStatus.Sent || o.Status == PurchaseOrderStatus.PartiallyReceived || o.Status == PurchaseOrderStatus.Received || o.Status == PurchaseOrderStatus.Closed))
                .Select(o => new { o.SupplierId, Day = o.ExpectedDeliveryDate ?? o.ExpectedDate }).ToListAsync()).Select(x => PurchaseSlipRules.Key(x.SupplierId, x.Day!.Value.Date)).ToHashSet();
            // MH-1.6 (D-217 c): trạng thái đơn mua của từng nhóm (gửi / xác nhận / trễ hẹn / đã nhận) – thao tác ngay trên chi tiết phiếu.
            var orderStates = (await SlipOrdersAsync(db, [id], _clock.Today)).GetValueOrDefault(id) ?? [];
            var sendState = await PurchaseOrderSendLog.StateAsync(db, [.. orderStates.Select(o => o.Po.Id)]);
            var reasons = (pr.Note ?? string.Empty).Split(["\n", " | "], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(s => s.StartsWith("Từ chối ", StringComparison.Ordinal)).ToList();
            var model = new PurchaseSlipDetailModel { Slip = row, Note = PurchaseSlipRules.Clean(pr.Note) };
            // SCM4-E08-1: mốc lịch sử không tính đơn mua của chính phiếu này.
            var history = await PurchaseLineCheck.HistoryAsync(db, _rules, ingIds, _clock.Today, id);
            var reasonLines = await SlipReasonLinesAsync(db, _rules, _clock.Today, pr, lines); // MUA-01.2
            static string? SlipLineWarning(string? portion, List<string> reasons)
            {
                var all = portion == null ? reasons : [portion, .. reasons];
                return all.Count == 0 ? null : string.Join("; ", all);
            }
            var groupDays = lines.Select(l => (PurchaseSlipRules.SupplierOf(l) ?? Guid.Empty, (l.RequiredDate ?? pr.RequiredDate ?? _clock.Today).Date)).ToHashSet();
            foreach (var g in lines.GroupBy(l => (Sup: PurchaseSlipRules.SupplierOf(l) ?? Guid.Empty, Day: (l.RequiredDate ?? pr.RequiredDate ?? _clock.Today).Date)).OrderBy(g => g.Key.Day).ThenBy(g => sups.GetValueOrDefault(g.Key.Sup)))
            {
                var ds = g.Select(l => PurchaseSlipRules.DecisionOf(l)).Distinct().ToList();
                string decision = ds.Contains(PurchaseSlipRules.Pending) ? PurchaseSlipRules.Pending : ds.Contains(PurchaseSlipRules.Rejected) ? PurchaseSlipRules.Rejected : PurchaseSlipRules.Approved;
                string supName = sups.GetValueOrDefault(g.Key.Sup) ?? string.Empty;
                var po = pos.Where(o => o.SupplierId == g.Key.Sup && PurchaseOrderMerge.DeliveryDay(o) == g.Key.Day).OrderBy(o => o.Status == PurchaseOrderStatus.Cancelled ? 1 : 0).FirstOrDefault();
                // MH-1.6 (D-217 c): đơn đã "Hẹn lại" sang ngày khác – vẫn là đơn của nhóm này (cùng NCC, có mặt hàng của nhóm, ngày mới không trùng nhóm khác của phiếu).
                if (po == null)
                {
                    var gIngs = g.Select(l => l.IngredientId).ToHashSet();
                    po = pos.Where(o => o.SupplierId == g.Key.Sup && PurchaseOrderMerge.DeliveryDay(o) is { } d0 && !groupDays.Contains((g.Key.Sup, d0.Date))
                            && links.Any(k => k.PurchaseOrderId == o.Id && gIngs.Contains(k.IngredientId)))
                        .OrderBy(o => o.Status == PurchaseOrderStatus.Cancelled ? 1 : 0).FirstOrDefault();
                }
                model.ListGroup.Add(new PurchaseSlipGroupModel
                {
                    Key = PurchaseSlipRules.Key(g.Key.Sup, g.Key.Day), SupplierId = g.Key.Sup, SupplierName = supName, Date = g.Key.Day, DeadlineAt = PurchaseSlipRules.DeadlineOf(g.Key.Day, SlipCutoff),
                    Amount = Math.Round(g.Sum(l => PurchaseSlipRules.Signed(l) * (PurchaseSlipRules.PriceOf(l) ?? 0m)), 0), HasDecrease = g.Any(PurchaseSlipRules.IsDecrease),
                    SentAlready = sentKeys.Contains(PurchaseSlipRules.Key(g.Key.Sup, g.Key.Day)), Decision = decision,
                    DecisionName = decision == PurchaseSlipRules.Pending ? "Chờ duyệt" : decision == PurchaseSlipRules.Rejected ? "Từ chối" : "Đã duyệt",
                    Reason = decision == PurchaseSlipRules.Rejected ? reasons.LastOrDefault(r => r.Contains(supName, StringComparison.Ordinal) && r.Contains(g.Key.Day.ToString("dd/MM"), StringComparison.Ordinal)) is { } rs
                        ? rs[(rs.IndexOf(':') + 1)..].Trim() : null : null,
                    PurchaseOrderNumber = po?.PurchaseOrderNumber ?? po?.PONo,
                    ListLine = [.. g.OrderBy(l => ings.GetValueOrDefault(l.IngredientId)).Select(l => new PurchaseSlipLineModel
                    {
                        Id = l.Id, IngredientId = l.IngredientId, IngredientName = ings.GetValueOrDefault(l.IngredientId), Quantity = PurchaseSlipRules.Signed(l), UnitName = units.GetValueOrDefault(l.UnitId != Guid.Empty ? l.UnitId : l.UomId),
                        UnitPrice = PurchaseSlipRules.PriceOf(l), Amount = Math.Round(PurchaseSlipRules.Signed(l) * (PurchaseSlipRules.PriceOf(l) ?? 0m), 0),
                        PickBasisText = PurchaseSlipRules.IsDecrease(l) ? null : SupplierPick.BasisOfNote(PurchaseLineCheck.WithoutPortion(l.Note)),
                        Warning = SlipLineWarning(PurchaseSlipRules.IsDecrease(l) ? null : PurchaseLineCheck.PortionOf(l.Note), PurchaseLineCheck.Reasons(PurchaseSlipRules.Signed(l), PurchaseSlipRules.PriceOf(l), units.GetValueOrDefault(l.UnitId != Guid.Empty ? l.UnitId : l.UomId),
                            history.GetValueOrDefault((l.IngredientId, l.UnitId != Guid.Empty ? l.UnitId : l.UomId)), _rules)),
                    })],
                });
                var grp = model.ListGroup[^1];
                if (po != null && orderStates.FirstOrDefault(o => o.Po.Id == po.Id) is { } os)
                {
                    grp.PurchaseOrderId = po.Id;
                    grp.OrderStatus = po.Status;
                    grp.OrderDate = PurchaseOrderMerge.DeliveryDay(po);
                    var ss = sendState.GetValueOrDefault(po.Id);
                    grp.SentAt = ss.SentAt;
                    grp.ConfirmedAt = ss.ConfirmedAt;
                    grp.OrderStatusName = po.Status == PurchaseOrderStatus.Sent && ss.ConfirmedAt != null ? "NCC đã xác nhận" : PurchaseOrderStatus.Label(po.Status);
                    grp.SendKind = os.SendKind;
                    grp.SendKindName = os.SendKind == null ? null : PurchaseOrderService.KindName(os.SendKind);
                    grp.IsLate = os.Late;
                    grp.HasReceipt = os.HasReceipt;
                }
                grp.ListReasonLine = [.. reasonLines.Where(x => x.Key == grp.Key).Select(x => x.Text)];
                grp.WarningCount = grp.ListLine.Count(x => x.Warning != null);
                model.ListWarning.AddRange(grp.ListLine.Where(x => x.Warning != null)
                    .Select(x => $"{x.IngredientName} – {supName} giao {g.Key.Day:dd/MM} ({PurchasingRules.Qty(x.Quantity)} {x.UnitName}): {x.Warning}"));
            }
            model.FirstDeadlineAt = model.ListGroup.Where(g => g.Decision == PurchaseSlipRules.Pending).Select(g => (DateTime?)g.DeadlineAt).Min() ?? model.ListGroup.Select(g => (DateTime?)g.DeadlineAt).Min();
            if (pr.Status == PurchaseRequestStatus.PendingApproval)
            {
                var (can, why) = await _approvalRequestService.CanDecideAsync(PurchaseRequestStatus.BusinessType, id);
                model.CanDecide = can;
                model.DecideBlockReason = can ? null : why;
            }
            return model;
        }
    }
}
