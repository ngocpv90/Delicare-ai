using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AppDelicare.Services.Implement
{
    public partial class GoodsReceiptService
    {
        private readonly IServiceProvider _services = services;

        private sealed record Part(Guid PoId, string? PoNo, int PoOrder, PurchaseOrderLine Line, decimal Remaining)
        {
            public decimal Qty { get; set; }
            public string? Result { get; set; }
            public decimal? Accepted { get; set; }
            /// <summary>SCB-1.3: đơn đã đến hẹn (ngày hẹn ≤ ngày nhận hoặc chưa hẹn) – chỉ đơn đến hẹn mới tính giao thiếu.</summary>
            public bool Due { get; set; }
            /// <summary>MH-1.7 (D-217 h): phần đã gộp vào đơn nhưng chưa báo NCC – không tính giao thiếu (NCC chưa biết để giao).</summary>
            public decimal Waiting { get; set; }
            public decimal Expected => Math.Max(0m, Remaining - Waiting);
            public decimal? Declared { get; set; }
            public Guid WarehouseId { get; set; }
        }

        public const string ShortTopUp = "TOP_UP", ShortClose = "CLOSE";

        /// <summary>
        /// UI-6.50 (D-132): nhận gộp nhiều đơn mua của 1 NCC. Mỗi dòng gộp (nguyên liệu) chia số nhận về từng dòng đơn mua – <b>đơn cũ trước</b>, không vượt "còn phải nhận";
        /// phần dư dồn vào đơn mới nhất (kiểm "nhận vượt" như GoodsReceipt/Create). Mỗi đơn mua <b>một</b> phiếu nhập (luật Create giữ nguyên) trong <b>một giao dịch</b> – lỗi bất kỳ
        /// → không lập phiếu nào. Nhiệt độ dòng trống + hàng mát / đông → nhiệt độ thùng xe. Lô / hạn dùng chỉ nhận khi nguyên liệu quản lý lô / hạn (khác → lô nội bộ, hạn tự tính).
        /// Số hóa đơn NCC → cột GoodsReceipt.SupplierInvoiceNo (GAP-COL-1). Sau khi lưu: phiếu tự đạt → tự ghi sổ (UI-6.29); <c>Conclude</c> + quyền Duyệt Kiểm tra hàng nhập → kết luận ngay
        /// (Đạt một phần / Không đạt: số không đạt trừ vào <b>đơn mới nhất trước</b>); còn lại chờ QA.
        /// </summary>
        public async Task<IResult<ReceivingManyResultModel>> CreateMany(GoodsReceiptCreateManyRequest request)
        {
            var created = new List<(Guid ReceiptId, bool AllAuto, List<Part> Parts)>();
            var warnings = new List<string>();
            var receiptByPo = new Dictionary<Guid, Guid>();
            var shortIssueIds = new List<Guid>();
            using (var tran = await _unitOfWork.OpenTransaction())
            {
                try
                {
                    var db = _unitOfWork.DbContext;
                    // KHO-3.6 (D-184 c): FULL – dòng cần sơ chế chỉ có số trên phiếu giao NCC, chưa cân → từ chối có tên mặt hàng (kiểm trước "chưa có dòng").
                    if (_rules.Prep.IsFull)
                    {
                        var declaredOnly = (request.ListLine ?? []).Where(l => l.ReceivedQuantity <= 0 && l.SupplierDeclaredQuantity > 0).Select(l => l.IngredientId).Distinct().ToList();
                        var declaredIngs = declaredOnly.Count == 0 ? [] : await db.Ingredient.AsNoTracking().Where(i => declaredOnly.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
                        if (await UnweighedPrepNameAsync(db, (request.ListLine ?? []).Select(l => (l.IngredientId, l.ReceivedQuantity, l.SupplierDeclaredQuantity)), declaredIngs) is { } unweighed)
                        {
                            return Fail(string.Format(ConstantHelper.Message.ReceivingPrepNotWeighed, unweighed));
                        }
                    }
                    var inputs = (request.ListLine ?? []).Where(l => l.ReceivedQuantity != 0).ToList();
                    if (inputs.Count == 0 || inputs.Any(l => l.ReceivedQuantity < 0 || l.ListPurchaseOrderLineId.Count == 0))
                    {
                        return Fail(ConstantHelper.Message.GoodsReceiptNeedsLine);
                    }
                    var lineIds = inputs.SelectMany(l => l.ListPurchaseOrderLineId).Distinct().ToList();
                    if (lineIds.Count != inputs.Sum(l => l.ListPurchaseOrderLineId.Distinct().Count()))
                    {
                        return Fail(Msg.LineTwice);
                    }
                    var poLines = await db.PurchaseOrderLine.AsNoTracking().Where(l => lineIds.Contains(l.Id) && !l.IsDeleted).ToDictionaryAsync(l => l.Id);
                    if (poLines.Count != lineIds.Count)
                    {
                        return Fail(Msg.LineNotFound);
                    }
                    var poIds = poLines.Values.Select(l => l.PurchaseOrderId).Distinct().ToList();
                    var pos = await db.PurchaseOrder.AsNoTracking().Where(p => poIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
                    if (pos.Values.Select(p => p.SupplierId).Distinct().Count() > 1)
                    {
                        return Fail(Msg.OneSupplier);
                    }
                    var orderIdx = pos.Values.OrderBy(p => p.OrderDate).ThenBy(p => p.CreatedDate).ThenBy(p => p.PurchaseOrderNumber).Select((p, i) => (p.Id, i)).ToDictionary(x => x.Id, x => x.i);
                    var openList = await ReceivingService.OpenLinesAsync(db, poIds, _rules.Receiving);
                    var remaining = openList.ToDictionary(l => l.LineId, l => l.Remaining);
                    var ingIds = inputs.Select(i => i.IngredientId).Distinct().ToList();
                    var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
                    DateTime receiptDate = request.ReceiptDate ?? _clock.Now;
                    // KHO-3.7 (D-186 c): dòng "Cân thật" (máy chủ chọn ngẫu nhiên lúc mở form, tính lại ở đây) phải gõ số cân – gửi "xác nhận theo đặt" → từ chối (cả bot).
                    Guid UnitOf(Guid poLineId) => poLines[poLineId].UnitId != Guid.Empty ? poLines[poLineId].UnitId : poLines[poLineId].UomId;
                    string KeyOf(ReceivingLineInput i) => ReceivingEntry.LineKey(i.IngredientId, UnitOf(i.ListPurchaseOrderLineId[0]));
                    var spotKeys = await ReceivingEntry.SpotKeysAsync(db, pos.Values.First().SupplierId, receiptDate.Date, _rules.Receiving,
                        ReceivingEntry.Key(_services.GetService<Microsoft.Extensions.Configuration.IConfiguration>()));
                    var weighKeys = await ReceivingEntry.WeighKeysAsync(db, inputs.Select(i => (i.IngredientId, UnitOf(i.ListPurchaseOrderLineId[0]))), _rules.Receiving);
                    var spotConfirmed = inputs.Where(i => spotKeys.Contains(KeyOf(i)) && ReceivingEntry.Normalize(i.EntryMethod) == ReceivingEntry.Confirmed)
                        .Select(i => ings.GetValueOrDefault(i.IngredientId)?.Name ?? i.IngredientId.ToString()).ToList();
                    if (spotConfirmed.Count > 0)
                    {
                        return Fail(string.Format(ConstantHelper.Message.ReceivingSpotNotTyped, string.Join(", ", spotConfirmed)));
                    }
                    var expectedOf = new Dictionary<ReceivingLineInput, decimal>();
                    var stockQtyOf = new Dictionary<ReceivingLineInput, (decimal Qty, Guid Unit)>();
                    // SCB-1.3 (#6): kho nhận theo dòng (trống = kho chung) – kiểm kho còn hoạt động.
                    var whIds = inputs.Select(i => i.WarehouseId ?? request.WarehouseId).Append(request.WarehouseId).Distinct().ToList();
                    var activeWh = await db.Warehouse.AsNoTracking().Where(w => whIds.Contains(w.Id) && !w.IsDeleted && (w.Status == null || w.Status == "Active")).Select(w => w.Id).ToListAsync();
                    var badWh = inputs.FirstOrDefault(i => i.WarehouseId is { } w && !activeWh.Contains(w));
                    if (badWh != null)
                    {
                        return Fail(string.Format(ConstantHelper.Message.ReceivingWarehouseInvalid, ings.GetValueOrDefault(badWh.IngredientId)?.Name));
                    }
                    DateTime dueEnd = receiptDate.Date.AddDays(1);
                    var perPo = new Dictionary<(Guid Po, Guid Wh), List<(Part Part, ReceivingLineInput Input)>>();
                    var shortParts = new List<(Part Part, ReceivingLineInput Input)>();
                    foreach (var input in inputs)
                    {
                        var ing = ings.GetValueOrDefault(input.IngredientId);
                        string name = ing?.Name ?? input.IngredientId.ToString();
                        if (input.ListPurchaseOrderLineId.Any(id => poLines[id].IngredientId != input.IngredientId))
                        {
                            return Fail(string.Format(Msg.WrongIngredient, name));
                        }
                        // XNK-1.5 (D-218 l): đơn vị mua khác đơn vị kho, chưa khai quy đổi → bắt buộc số theo đơn vị kho (ghi nhật ký dòng sau khi lập phiếu).
                        Guid buyUnit = UnitOf(input.ListPurchaseOrderLineId[0]);
                        Guid stockUnit = ReceivingUnits.StockUnitOf(ing, buyUnit);
                        if (stockUnit != buyUnit && await ReceivingUnits.FactorAsync(_services.GetRequiredService<IUomConversionService>(), buyUnit, stockUnit, receiptDate) is not > 0)
                        {
                            if (input.StockQuantity is not > 0)
                            {
                                var unitNames = await db.UnitMeasure.AsNoTracking().Where(u => u.Id == buyUnit || u.Id == stockUnit).ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
                                return Fail(string.Format(ConstantHelper.Message.XnkReceiveNeedStockQty, name, unitNames.GetValueOrDefault(buyUnit), unitNames.GetValueOrDefault(stockUnit)));
                            }
                            stockQtyOf[input] = (input.StockQuantity.Value, stockUnit);
                        }
                        Guid wh = input.WarehouseId ?? request.WarehouseId;
                        var parts = input.ListPurchaseOrderLineId.Select(id => poLines[id])
                            .Select(l => new Part(l.PurchaseOrderId, pos[l.PurchaseOrderId].PurchaseOrderNumber ?? pos[l.PurchaseOrderId].PONo, orderIdx[l.PurchaseOrderId], l, remaining.GetValueOrDefault(l.Id))
                            {
                                Due = (pos[l.PurchaseOrderId].ExpectedDeliveryDate ?? pos[l.PurchaseOrderId].ExpectedDate) is not { } exp || exp < dueEnd, WarehouseId = wh,
                                Waiting = Math.Min(remaining.GetValueOrDefault(l.Id), PurchaseOrderMerge.AddedQuantity(pos[l.PurchaseOrderId].Note, l.IngredientId)),
                            })
                            .OrderBy(p => p.PoOrder).ToList();
                        expectedOf[input] = parts.Sum(p => p.Remaining);
                        // Chia số nhận: đơn cũ trước, không vượt còn phải nhận; dư → đơn mới nhất (Create kiểm nhận vượt).
                        decimal left = input.ReceivedQuantity;
                        foreach (var p in parts)
                        {
                            p.Qty = Math.Min(left, p.Remaining);
                            left -= p.Qty;
                        }
                        if (left > 0)
                        {
                            parts[^1].Qty += left;
                        }
                        // SCB-1.3 (điểm A): số trên phiếu giao NCC chia theo tỷ lệ số nhận từng đơn (phần lẻ dồn đơn cuối có hàng).
                        if (input.SupplierDeclaredQuantity is { } declared)
                        {
                            var withQty = parts.Where(p => p.Qty > 0).ToList();
                            decimal given = 0m;
                            for (int k = 0; k < withQty.Count; k++)
                            {
                                withQty[k].Declared = k == withQty.Count - 1 ? declared - given : Math.Round(declared * withQty[k].Qty / input.ReceivedQuantity, 3);
                                given += withQty[k].Declared!.Value;
                            }
                        }
                        // SCB-1.3 (#24): đơn đã đến hẹn còn thiếu sau khi chia → giao thiếu.
                        // PREP-2.1 (QA-E14-3): thiếu dưới ngưỡng (số lẻ cân / quy đổi) không lập sự cố.
                        shortParts.AddRange(parts.Where(p => p.Due && _rules.Receiving.IsShortIncident(p.Expected, p.Qty)).Select(p => (p, input)));
                        // Kết luận: Không đạt cả dòng / Đạt một phần – số không đạt trừ đơn mới nhất trước.
                        string result = IncomingQcResult.Normalize(input.Result) ?? IncomingQcResult.Dat;
                        if (request.Conclude && result == IncomingQcResult.DatMotPhan)
                        {
                            if (input.AcceptedQuantity is not { } acc || acc <= 0 || acc >= input.ReceivedQuantity)
                            {
                                return Fail(string.Format(Msg.PartialQty, name, PurchasingRules.Qty(input.ReceivedQuantity)));
                            }
                            decimal reject = input.ReceivedQuantity - acc;
                            foreach (var p in parts.Where(p => p.Qty > 0).OrderByDescending(p => p.PoOrder))
                            {
                                decimal r = Math.Min(reject, p.Qty);
                                reject -= r;
                                (p.Result, p.Accepted) = r == 0 ? (IncomingQcResult.Dat, (decimal?)null) : r == p.Qty ? (IncomingQcResult.KhongDat, (decimal?)null) : (IncomingQcResult.DatMotPhan, (decimal?)(p.Qty - r));
                            }
                        }
                        else
                        {
                            parts.ForEach(p => p.Result = result);
                        }
                        foreach (var p in parts.Where(p => p.Qty > 0))
                        {
                            (perPo.TryGetValue((p.PoId, p.WarehouseId), out var l) ? l : perPo[(p.PoId, p.WarehouseId)] = []).Add((p, input));
                        }
                        if ((ing?.ExpiryControl == true || ing?.IsExpiryManaged == true) && input.ExpiryDate == null)
                        {
                            warnings.Add(string.Format(Msg.ExpiryAuto, name));
                        }
                    }
                    string? invoice = string.IsNullOrWhiteSpace(request.SupplierInvoiceNo) ? null : request.SupplierInvoiceNo.Trim();
                    int poCount = perPo.Keys.Select(k => k.Po).Distinct().Count();
                    string merged = poCount > 1 ? "Nhận gộp " + poCount + " đơn: " + string.Join(", ", perPo.Keys.Select(k => k.Po).Distinct().OrderBy(k => orderIdx[k]).Select(k => pos[k].PurchaseOrderNumber ?? pos[k].PONo)) : string.Empty;
                    var requests = new List<(Guid PoId, GoodsReceiptCreateRequest Req, List<(Part Part, ReceivingLineInput Input)> Rows)>();
                    foreach (var (key, rows) in perPo.OrderBy(k => orderIdx[k.Key.Po]).ThenBy(k => k.Key.Wh == request.WarehouseId ? 0 : 1))
                    {
                        var req = new GoodsReceiptCreateRequest
                        {
                            PurchaseOrderId = key.Po, WarehouseId = key.Wh, ReceiptDate = receiptDate, SupplierInvoiceNo = invoice,
                            Note = string.Join(" · ", new[] { merged, request.Note?.Trim() }.Where(x => !string.IsNullOrEmpty(x))),
                            ListLine = [.. rows.Select(x =>
                            {
                                var ing = ings.GetValueOrDefault(x.Input.IngredientId);
                                bool lot = ing?.LotControl == true, exp = ing?.ExpiryControl == true || ing?.IsExpiryManaged == true;
                                bool cold = PurchasingRules.ReceivingTempRuleOf(_rules, ing?.StorageType) != null;
                                return new GoodsReceiptLineInput
                                {
                                    PurchaseOrderLineId = x.Part.Line.Id, ReceivedQuantity = x.Part.Qty,
                                    SupplierLotNumber = lot ? x.Input.SupplierLotNumber : null, ManufactureDate = lot || exp ? x.Input.ManufactureDate : null, ExpiryDate = exp ? x.Input.ExpiryDate : null,
                                    TemperatureC = x.Input.TemperatureC ?? (cold ? request.VehicleTemperatureC : null),
                                    SupplierDeclaredQuantity = x.Part.Declared, Remark = x.Input.Remark,
                                };
                            })],
                        };
                        if (req.Note == string.Empty)
                        {
                            req.Note = null;
                        }
                        requests.Add((key.Po, req, rows));
                    }
                    // Kiểm MỌI đơn trước khi ghi đơn nào (lỗi bất kỳ → không lập phiếu nào), rồi mới lập.
                    foreach (var (poId, req, _) in requests)
                    {
                        var (_, _, check) = await CreateCoreAsync(req, [], validateOnly: true, counter: true);
                        if (check != null)
                        {
                            return Fail((poCount > 1 ? $"Đơn mua {pos[poId].PurchaseOrderNumber ?? pos[poId].PONo}: " : string.Empty) + check);
                        }
                    }
                    foreach (var (poId, req, rows) in requests)
                    {
                        var (id, allAuto, error) = await CreateCoreAsync(req, warnings, counter: true);
                        if (error != null)
                        {
                            return Fail((poCount > 1 ? $"Đơn mua {pos[poId].PurchaseOrderNumber ?? pos[poId].PONo}: " : string.Empty) + error);
                        }
                        created.Add((id, allAuto, [.. rows.Select(r => r.Part)]));
                        receiptByPo.TryAdd(poId, id);
                    }
                    // SCB-1.3 (D-163 c #24): giao thiếu so với đơn đã đến hẹn → sự cố NCC "Giao thiếu" mỗi đơn (không trùng); CLOSE → đánh dấu đóng phần thiếu
                    // vào cột PurchaseOrder.ShortClosed (GAP-COL-1; không có cột đóng theo dòng) – PurchaseOrderService.RefreshReceiptStatusAsync đóng đơn khi các phiếu đã ghi sổ.
                    // XNK-1.5 (D-218 l): chọn TỪNG MÓN (dòng gửi ShortDecision; trống = lựa chọn chung của phiếu) – không đóng cả đơn: món "Đóng phần thiếu" → thẻ
                    // [DONG_THIEU:x] trên ghi chú dòng đơn mua (không còn "phải nhận"; GAP-XNK-C1 PROPOSED); đơn chỉ đóng (ShortClosed) khi mọi dòng hết phải nhận.
                    bool IsClose(ReceivingLineInput i) => string.Equals((string.IsNullOrWhiteSpace(i.ShortDecision) ? request.ShortDecision : i.ShortDecision)?.Trim(), ShortClose, StringComparison.OrdinalIgnoreCase);
                    var closedNow = new Dictionary<Guid, decimal>();
                    foreach (var g in shortParts.GroupBy(x => x.Part.PoId).OrderBy(g => orderIdx[g.Key]))
                    {
                        var po = pos[g.Key];
                        bool allClose = g.All(x => IsClose(x.Input)), noneClose = !g.Any(x => IsClose(x.Input));
                        string items = string.Join("; ", g.Select(x =>
                        {
                            var ing = ings.GetValueOrDefault(x.Input.IngredientId);
                            return $"{ing?.Name}: còn phải nhận {PurchasingRules.Qty(x.Part.Expected)}, nhận {PurchasingRules.Qty(x.Part.Qty)}, thiếu {PurchasingRules.Qty(x.Part.Expected - x.Part.Qty)}"
                                + (allClose || noneClose ? string.Empty : " – " + (IsClose(x.Input) ? ConstantHelper.Message.XnkShortCloseItem : ConstantHelper.Message.XnkShortTopUpItem));
                        }));
                        string description = string.Format(ConstantHelper.Message.ReceivingShortIssue, po.PurchaseOrderNumber ?? po.PONo, items, string.Empty,
                            allClose ? ConstantHelper.Message.ReceivingShortClose : noneClose ? ConstantHelper.Message.ReceivingShortTopUp : ConstantHelper.Message.XnkShortMixed);
                        Guid? rid = receiptByPo.TryGetValue(g.Key, out var r0) ? r0 : null;
                        var (issueId, _) = await SupplierIssueRules.EnsureAsync(_unitOfWork, po.SupplierId, po.Id, rid, SupplierIssueRules.IssueTypeShortage,
                            ReceivingCode.SeverityMedium, description, _clock.Now, _rules.SupplierIssueDueDays);
                        shortIssueIds.Add(issueId);
                        foreach (var (part, _) in g.Where(x => IsClose(x.Input)))
                        {
                            decimal shortQty = Math.Max(0m, part.Expected - part.Qty);
                            if (shortQty <= 0)
                            {
                                continue;
                            }
                            var trackedLine = await db.PurchaseOrderLine.FirstAsync(l => l.Id == part.Line.Id);
                            trackedLine.Note = PurchaseLineShortClose.Append(trackedLine.Note, shortQty, $"Đóng phần thiếu {receiptDate:dd/MM} – NCC không giao bù");
                            closedNow[part.Line.Id] = closedNow.GetValueOrDefault(part.Line.Id) + shortQty;
                        }
                    }
                    // Đơn hết phải nhận (mọi dòng: còn phải nhận − nhận lần này − vừa đóng ≤ ngưỡng) và có món đã đóng phần thiếu (lần này / lần trước) → đánh dấu đóng phần thiếu
                    // cả đơn (RefreshReceiptStatusAsync đóng đơn). Món còn chờ giao bù → đơn vẫn mở.
                    foreach (var poId in perPo.Keys.Select(k => k.Po).Distinct())
                    {
                        var receivedNow = perPo.Where(k => k.Key.Po == poId).SelectMany(k => k.Value).GroupBy(x => x.Part.Line.Id).ToDictionary(x => x.Key, x => x.Sum(y => y.Part.Qty));
                        var poOpen = openList.Where(l => l.PurchaseOrderId == poId).ToList();
                        bool nothingLeft = poOpen.All(l => l.Remaining - receivedNow.GetValueOrDefault(l.LineId) - closedNow.GetValueOrDefault(l.LineId) <= _rules.Receiving.Tolerance(l.Ordered));
                        bool anyClosed = poOpen.Any(l => closedNow.ContainsKey(l.LineId))
                            || await db.PurchaseOrderLine.AsNoTracking().AnyAsync(l => l.PurchaseOrderId == poId && !l.IsDeleted && l.Note != null && l.Note.Contains("[DONG_THIEU:"));
                        if (nothingLeft && anyClosed)
                        {
                            var tracked = await db.PurchaseOrder.FirstAsync(p => p.Id == poId);
                            tracked.ShortClosed = true;
                        }
                    }
                    await _unitOfWork.SupplierIssueRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                    // KHO-3.7 (D-186 d) – sau khi lưu sự cố (CommitAsync gán người lập): cách nhập từng dòng → nhật ký (gắn dòng phiếu nhập đầu tiên của dòng gộp) – Tình trạng kho đọc "nghi không cân".
                    {
                        var createdIds = created.Select(c => c.ReceiptId).ToList();
                        var grLines = await db.GoodsReceiptLine.AsNoTracking().Where(l => createdIds.Contains(l.GoodsReceiptId) && !l.IsDeleted)
                            .Select(l => new { l.Id, l.GoodsReceiptId, l.IngredientId, l.CreatedDate }).ToListAsync();
                        var receiptOrder = createdIds.Select((id, k) => (id, k)).ToDictionary(x => x.id, x => x.k);
                        foreach (var input in inputs)
                        {
                            var first = grLines.Where(l => l.IngredientId == input.IngredientId).OrderBy(l => receiptOrder[l.GoodsReceiptId]).ThenBy(l => l.CreatedDate).FirstOrDefault();
                            if (first == null)
                            {
                                continue;
                            }
                            string key = KeyOf(input);
                            string method = spotKeys.Contains(key) ? ReceivingEntry.Spot : ReceivingEntry.Normalize(input.EntryMethod);
                            ReceivingEntry.Log(db, first.Id, method, weighKeys.Contains(key), expectedOf.GetValueOrDefault(input), input.ReceivedQuantity, _currentActor.Actor?.UserId, _clock.Now);
                            // XNK-1.5: số theo đơn vị kho chia theo tỷ lệ số nhận từng dòng phiếu (dòng gộp nhiều đơn).
                            if (stockQtyOf.TryGetValue(input, out var sq) && input.ReceivedQuantity > 0)
                            {
                                foreach (var gl in grLines.Where(l => l.IngredientId == input.IngredientId))
                                {
                                    decimal part = await db.GoodsReceiptLine.AsNoTracking().Where(l => l.Id == gl.Id).Select(l => l.ReceivedQuantity).FirstAsync();
                                    ReceivingUnits.Log(db, gl.Id, Math.Round(sq.Qty * part / input.ReceivedQuantity, 6), sq.Unit, _currentActor.Actor?.UserId, _clock.Now);
                                }
                            }
                        }
                        await db.SaveChangesAsync();
                    }
                    _unitOfWork.CommitTransaction();
                }
                catch (Exception ex)
                {
                    Log.Error(string.Concat("[", GetType().Name, "]", " CreateMany: ", ex.ToString()));
                    _unitOfWork.RollbackTransaction();
                    throw;
                }
            }

            // Sau khi lưu (đã commit): tự đạt → ghi sổ; QA tại cửa kho → kết luận ngay; còn lại chờ QA.
            var model = new ReceivingManyResultModel();
            // QA-1.1 (D-190 b ①): POST_REVIEW – phiếu đã tự đánh giá + ghi sổ khi lưu, QA hậu kiểm sau (không kết luận tại cửa kho).
            bool canConclude = request.Conclude && !_rules.Qc.IsPostReview && await CommonAccess.DenyAsync(_services.GetRequiredService<IPermissionService>(), _currentActor, "qc-inspection", PermissionAction.Approve) == null;
            if (request.Conclude && !canConclude)
            {
                warnings.Add(Msg.NoConcludeRight);
            }
            // KHO-3.6 (D-184 e, D-163 K): người lập phiếu nhận không tự kết luận QA (ApprovalBlockSelfApproval; quản trị viên chỉ khi ApprovalAdminSelfApproveAllowed) – áp cả bot.
            else if (canConclude && _rules.ApprovalBlockSelfApproval && _currentActor.Actor is { } who
                && !(_rules.ApprovalAdminSelfApproveAllowed && await _unitOfWork.DbContext.User.AsNoTracking().AnyAsync(u => u.Id == who.UserId && u.IsAdmin == true)))
            {
                canConclude = false;
                warnings.Add(ConstantHelper.Message.ReceivingNoSelfConclude);
            }
            var inputsByIng = (request.ListLine ?? []).GroupBy(l => l.IngredientId).ToDictionary(g => g.Key, g => g.First());
            // KHO-3 (D-182 c): dòng Kho bỏ tích "Giao sơ chế" → ghi nhật ký để lại trước khi ghi sổ / QA (tự giao bỏ qua dòng này).
            var heldIngs = inputsByIng.Where(x => x.Value.SendToPrep == false).Select(x => x.Key).ToList();
            if (_rules.Prep.Enabled && heldIngs.Count > 0)
            {
                var db = _unitOfWork.DbContext;
                var receiptIds = created.Select(c => c.ReceiptId).ToList();
                var heldLines = await db.GoodsReceiptLine.AsNoTracking().Where(l => receiptIds.Contains(l.GoodsReceiptId) && !l.IsDeleted && heldIngs.Contains(l.IngredientId)).Select(l => l.Id).ToListAsync();
                await PrepHoldLog.AddAsync(db, heldLines, _currentActor.Actor?.UserId, _clock.Now);
                await db.SaveChangesAsync();
            }
            foreach (var (id, allAuto, parts) in created)
            {
                IResult<GoodsReceiptDetailModel> r;
                if (allAuto || !canConclude)
                {
                    r = await AfterCreateAsync(id, allAuto, []);
                }
                else
                {
                    var db = _unitOfWork.DbContext;
                    var inspectionId = await db.QcInspection.AsNoTracking().Where(q => q.GoodsReceiptId == id && !q.IsDeleted).Select(q => q.Id).FirstAsync();
                    var grLines = await db.GoodsReceiptLine.AsNoTracking().Where(l => l.GoodsReceiptId == id && !l.IsDeleted).OrderBy(l => l.CreatedDate).ToListAsync();
                    var qcTemps = await db.QcInspectionLine.AsNoTracking().Where(q => q.QCInspectionId == inspectionId && !q.IsDeleted).ToDictionaryAsync(q => q.GoodsReceiptLineId ?? Guid.Empty, q => q.Temperature);
                    var used = new HashSet<Part>();
                    var concludeLines = new List<QcInspectionLineInput>();
                    foreach (var gl in grLines)
                    {
                        var p = parts.First(x => !used.Contains(x) && x.Line.IngredientId == gl.IngredientId);
                        used.Add(p);
                        var input = inputsByIng[gl.IngredientId];
                        // SCB-1.3 (#6): dòng hệ thống đã tự Không đạt (nhiệt độ vùng loại) giữ Không đạt – QA không ghi đè thành Đạt.
                        bool autoRejected = gl.QualityStatus == IncomingQcResult.KhongDat;
                        concludeLines.Add(new QcInspectionLineInput
                        {
                            GoodsReceiptLineId = gl.Id, Result = autoRejected ? IncomingQcResult.KhongDat : p.Result ?? IncomingQcResult.Dat, AcceptedQuantity = autoRejected ? null : p.Accepted, Temperature = qcTemps.GetValueOrDefault(gl.Id),
                            Appearance = input.Appearance, Packaging = input.Packaging, Remark = input.Remark, NoThawConfirmed = input.NoThawConfirmed,
                        });
                    }
                    r = await _services.GetRequiredService<IQcInspectionService>().Conclude(new QcInspectionConcludeRequest { Id = inspectionId, ListLine = concludeLines });
                    if (r.ResponseCode != 200 || r.Data == null)
                    {
                        warnings.Add(string.Format(Msg.ConcludeFailed, r.ResponseMessage));
                        r = await AfterCreateAsync(id, false, []);
                    }
                }
                if (r.Data != null)
                {
                    model.ListReceipt.Add(r.Data);
                    warnings.AddRange(r.Data.ListWarning);
                }
            }
            // XNK-1.5: hàng khai sai danh mục (đã giữ lô + giao việc) và phiếu xuất ca được tự cập nhật trong lượt này.
            model.ListCatalogProblem = [.. _xnkCatalogNotes.Distinct()];
            model.ListShiftIssueNumber = [.. _xnkShiftIssues.Distinct()];
            model.PostedCount = model.ListReceipt.Count(x => x.GoodsReceipt.Status == GoodsReceiptStatus.Posted);
            model.QcPendingCount = model.ListReceipt.Count(x => x.GoodsReceipt.Status == GoodsReceiptStatus.QcPending);
            // SCB-1.3 (D-163 d): FE chỉ báo "đã lập sự cố" theo danh sách sự cố máy chủ trả (chất lượng / nhiệt độ của các phiếu + giao thiếu).
            {
                var db = _unitOfWork.DbContext;
                var receiptIds = created.Select(c => c.ReceiptId).ToList();
                var rows = await db.SupplierIssue.AsNoTracking()
                    .Where(s => !s.IsDeleted && ((s.GoodsReceiptId != null && receiptIds.Contains(s.GoodsReceiptId.Value)) || shortIssueIds.Contains(s.Id)))
                    .Select(s => new { s.Id, s.IssueType, s.GoodsReceiptId, s.PurchaseOrderId }).ToListAsync();
                var issuePoIds = rows.Where(r => r.PurchaseOrderId != null).Select(r => r.PurchaseOrderId!.Value).Distinct().ToList();
                var poNos = await db.PurchaseOrder.AsNoTracking().Where(p => issuePoIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.PurchaseOrderNumber ?? p.PONo);
                model.ListIssue = [.. rows.Select(r => new ReceivingIssueModel
                {
                    Id = r.Id, IssueType = r.IssueType, IssueTypeName = SupplierIssueRules.TypeName(r.IssueType), GoodsReceiptId = r.GoodsReceiptId,
                    PurchaseOrderNumber = r.PurchaseOrderId is { } po ? poNos.GetValueOrDefault(po) : null,
                })];
                model.IssueCount = model.ListIssue.Count;
                if (_rules.Prep.Enabled)
                {
                    var postedIds = model.ListReceipt.Where(x => x.GoodsReceipt.Status == GoodsReceiptStatus.Posted).Select(x => x.GoodsReceipt.Id).ToList();
                    model.PrepSuggested = postedIds.Count > 0 && await (from l in db.GoodsReceiptLine.AsNoTracking()
                                                                        join i in db.Ingredient.AsNoTracking() on l.IngredientId equals i.Id
                                                                        where postedIds.Contains(l.GoodsReceiptId) && !l.IsDeleted && l.AcceptedQuantity > 0 && i.RequiresPrep && i.ProcessState == "RAW"
                                                                        select l.Id).AnyAsync();
                }
            }
            model.ListWarning = [.. warnings.Distinct()];
            // KHO-6 (D-192 c): thông báo theo luồng thật – số dòng đã giao Tổ sơ chế (FULL); "chờ QA" chỉ khi còn (Qc:Mode GATE).
            int prepGiven = 0;
            if (_rules.Prep.IsFull && created.Count != 0)
            {
                var ids = created.Select(c => c.ReceiptId).ToList();
                var db = _unitOfWork.DbContext;
                prepGiven = await (from pl in db.PrepOrderLine.AsNoTracking()
                               join gl in db.GoodsReceiptLine.AsNoTracking() on pl.GoodsReceiptLineId equals gl.Id
                               where !pl.IsDeleted && ids.Contains(gl.GoodsReceiptId)
                               select pl.Id).CountAsync();
            }
            string msg = string.Format(Msg.Saved, model.ListReceipt.Count, model.PostedCount)
                + (prepGiven > 0 ? string.Format(Msg.SavedPrep, prepGiven) : string.Empty)
                + (model.QcPendingCount > 0 ? string.Format(Msg.SavedQc, model.QcPendingCount) : string.Empty);
            return Result<ReceivingManyResultModel>.Success(model, msg);

            Result<ReceivingManyResultModel> Fail(string m)
            {
                _unitOfWork.RollbackTransaction();
                return Result<ReceivingManyResultModel>.Fail(m);
            }
        }

        private static class Msg
        {
            public const string LineTwice = "Một dòng đơn mua chỉ được nằm trong một dòng nhận";
            public const string LineNotFound = "Có dòng đơn mua không còn – tải lại form nhận hàng";
            public const string OneSupplier = "Chỉ gộp các đơn mua của cùng một nhà cung cấp";
            public const string WrongIngredient = "{0}: dòng đơn mua không đúng nguyên liệu";
            public const string PartialQty = "{0}: số đạt phải lớn hơn 0 và nhỏ hơn số nhận ({1})";
            public const string ExpiryAuto = "{0}: chưa nhập hạn dùng – hệ thống tự tính = ngày nhận + hạn bảo quản";
            public const string NoConcludeRight = "Bạn không có quyền kết luận kiểm tra – phiếu đã gửi QA";
            public const string ConcludeFailed = "Đã lập phiếu nhưng chưa kết luận được ({0}) – phiếu chờ ở Phê duyệt › Kiểm tra hàng nhập";
            public const string Saved = "Đã lập {0} phiếu nhập: {1} đã ghi sổ";
            public const string SavedPrep = ", {0} dòng đã giao Tổ sơ chế";
            public const string SavedQc = ", {0} chờ QA";
        }
    }
}
