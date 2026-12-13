using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>QA-1.2: Đạt (1 / nhiều) · Hoàn tác (Ui:UndoSeconds, chỉ người vừa Đạt) · Không đạt (lý do + sự cố NCC / trả NCC · giao việc khắc phục · tạm giữ khẩn cấp).</summary>
    public partial class QcReviewService
    {
        /// <summary>Dòng hiện hành của các id gửi lên (đọc lại bảng – kiểm id có thật, đúng loại, lấy người ghi).</summary>
        private async Task<(List<QcReviewRowModel> Rows, List<Mark> Marks)> CurrentAsync()
        {
            DateTime to = clock.Today, from = to.AddDays(-(Math.Clamp(Rules.Qc.ReviewDays, 1, 31) - 1));
            var rows = await RowsAsync(from, to);
            var marks = await MarksAsync(from.AddDays(-1));
            await ApplyAsync(rows, marks, currentActor.RequireActor().UserId);
            return (rows, marks);
        }

        private static QcReviewRowModel? Find(List<QcReviewRowModel> rows, QcReviewItemRequest item)
            => item.ListId.Count == 0 ? null
                : rows.FirstOrDefault(r => string.Equals(r.Kind, item.Kind?.Trim(), StringComparison.OrdinalIgnoreCase) && item.ListId.All(id => r.ListId.Contains(id)));

        public async Task<IResult<QcReviewActResultModel>> Pass(QcReviewPassRequest request)
        {
            if (request?.ListItem is not { Count: > 0 })
            {
                return Result<QcReviewActResultModel>.Fail(ConstantHelper.Message.ModelStateMessage);
            }
            using var tran = await unitOfWork.OpenTransaction();
            try
            {
                var me = currentActor.RequireActor().UserId;
                var (rows, _) = await CurrentAsync();
                var res = new QcReviewActResultModel { UndoSeconds = Rules.Ui.UndoSeconds };
                var receipts = new HashSet<Guid>();
                foreach (var item in request.ListItem)
                {
                    var row = Find(rows, item);
                    string? skip = row == null ? "không tìm thấy bản ghi" : row.IsMine ? "do chính anh/chị ghi – người khác hậu kiểm" : row.Result != null ? "đã hậu kiểm" : null;
                    if (skip != null)
                    {
                        res.ListSkip.Add((row?.Item ?? item.Kind) + ": " + skip);
                        continue;
                    }
                    foreach (var id in row!.ListId)
                    {
                        Db.AuditChange.Add(NewMark(Entities[row.Kind], id, ActionReview, Pass_, null, me));
                    }
                    if (row.GoodsReceiptId is { } gr)
                    {
                        receipts.Add(gr);
                    }
                    res.Done++;
                }
                await Db.SaveChangesAsync();
                await ConcludeReceiptsAsync(receipts, me);
                unitOfWork.CommitTransaction();
                return Result<QcReviewActResultModel>.Success(res, res.Done == 0 ? ConstantHelper.Message.QcReviewNothing + " – " + string.Join("; ", res.ListSkip.Take(3))
                    : string.Format(ConstantHelper.Message.QcReviewPassDone, res.Done) + (res.ListSkip.Count != 0 ? $" ({res.ListSkip.Count} dòng bỏ qua)" : string.Empty));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Pass: ", ex.ToString()));
                unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>GR: mọi dòng (đã nhận) của phiếu đều có dấu hậu kiểm → kết luận phiếu QC (Đạt / Đạt một phần / Không đạt) + người kiểm = người hậu kiểm.</summary>
        private async Task ConcludeReceiptsAsync(IReadOnlyCollection<Guid> receiptIds, Guid me)
        {
            if (receiptIds.Count == 0)
            {
                return;
            }
            var marks = await MarksAsync(clock.Today.AddDays(-(Math.Clamp(Rules.Qc.ReviewDays, 1, 31) + 1)));
            var latest = marks.Where(m => m.Action == ActionReview && m.Entity == nameof(GoodsReceiptLine)).GroupBy(m => m.IdChange).ToDictionary(g => g.Key, g => g.Last().Code);
            Guid? employee = (await Identity.PersonLink.EmployeeOfUserAsync(Db, me))?.Id;
            foreach (var rid in receiptIds)
            {
                var lineIds = await Db.GoodsReceiptLine.AsNoTracking().Where(l => !l.IsDeleted && l.GoodsReceiptId == rid && l.AcceptedQuantity > 0).Select(l => l.Id).ToListAsync();
                var codes = lineIds.Select(id => latest.GetValueOrDefault(id)).ToList();
                if (codes.Count == 0 || codes.Any(c => c is null or Undo_))
                {
                    continue;
                }
                var qc = await Db.QcInspection.FirstOrDefaultAsync(q => !q.IsDeleted && q.GoodsReceiptId == rid);
                if (qc == null || qc.Result != null)
                {
                    continue;
                }
                qc.Result = codes.All(c => c == Pass_) ? IncomingQcResult.Dat : codes.All(c => c == Fail_) ? IncomingQcResult.KhongDat : IncomingQcResult.DatMotPhan;
                qc.InspectionDate = clock.Now;
                if (employee != null)
                {
                    qc.InspectorEmployeeId = qc.InspectorId = employee;
                }
            }
            await Db.SaveChangesAsync();
        }

        public async Task<IResult<QcReviewActResultModel>> Undo(QcReviewPassRequest request)
        {
            if (request?.ListItem is not { Count: > 0 })
            {
                return Result<QcReviewActResultModel>.Fail(ConstantHelper.Message.ModelStateMessage);
            }
            using var tran = await unitOfWork.OpenTransaction();
            try
            {
                var me = currentActor.RequireActor().UserId;
                var (rows, _) = await CurrentAsync();
                var res = new QcReviewActResultModel { UndoSeconds = Rules.Ui.UndoSeconds };
                foreach (var item in request.ListItem)
                {
                    var row = Find(rows, item);
                    if (row == null || !row.CanUndo)
                    {
                        res.ListSkip.Add((row?.Item ?? item.Kind) + ": " + ConstantHelper.Message.QcReviewUndoExpired);
                        continue;
                    }
                    foreach (var id in row.ListId)
                    {
                        Db.AuditChange.Add(NewMark(Entities[row.Kind], id, ActionReview, Undo_, null, me));
                    }
                    if (row.GoodsReceiptId is { } gr && await Db.QcInspection.FirstOrDefaultAsync(q => !q.IsDeleted && q.GoodsReceiptId == gr) is { Result: not null } qc
                        && qc.InspectionDate is { } at && (clock.Now - at).TotalSeconds <= Rules.Ui.UndoSeconds + UiRulesOptions.UndoGraceSeconds)
                    {
                        // Vừa kết luận phiếu bằng lượt Đạt này → phiếu về chờ hậu kiểm.
                        qc.Result = null;
                    }
                    res.Done++;
                }
                await Db.SaveChangesAsync();
                unitOfWork.CommitTransaction();
                return res.Done == 0 ? Result<QcReviewActResultModel>.Fail(ConstantHelper.Message.QcReviewUndoExpired)
                    : Result<QcReviewActResultModel>.Success(res, string.Format(ConstantHelper.Message.UndoDone, $"hậu kiểm Đạt {res.Done} dòng"));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Undo: ", ex.ToString()));
                unitOfWork.RollbackTransaction();
                throw;
            }
        }

        public async Task<IResult<QcReviewActResultModel>> Fail(QcReviewFailRequest request)
        {
            string reason = request?.Reason?.Trim() ?? string.Empty;
            if (request?.Item == null || reason.Length < 3)
            {
                return Result<QcReviewActResultModel>.Fail(ConstantHelper.Message.QcReviewFailReasonRequired);
            }
            // Không đạt phải kèm ít nhất 1 hành động (mockup qa-hau-kiem): sự cố NCC / trả NCC · giao việc khắc phục · tạm giữ khẩn cấp.
            if (!request.SupplierIssue && !request.SupplierReturn && request.AssigneeGroupId == null && !request.EmergencyHold)
            {
                return Result<QcReviewActResultModel>.Fail(ConstantHelper.Message.QcReviewActionRequired);
            }
            var res = new QcReviewActResultModel { UndoSeconds = Rules.Ui.UndoSeconds };
            QcReviewRowModel? row;
            Guid me = currentActor.RequireActor().UserId;
            Guid? holdBatch = null;
            var notes = new List<string>();
            using (var tran = await unitOfWork.OpenTransaction())
            {
                try
                {
                    var (rows, _) = await CurrentAsync();
                    row = Find(rows, request.Item);
                    string? error = row == null ? ConstantHelper.Message.RecordNotFoundMessage
                        : row.IsMine ? ConstantHelper.Message.QcSelfConcludeBlocked
                        : row.Result != null ? ConstantHelper.Message.QcReviewAlready
                        : null;
                    QcReviewAssigneeModel? assignee = null;
                    if (error == null && request.AssigneeGroupId is { } gid && gid != Guid.Empty)
                    {
                        assignee = (await AssigneesAsync()).FirstOrDefault(a => a.UserGroupId == gid && a.Area == row!.Area);
                        error = assignee == null ? ConstantHelper.Message.QcReviewAssigneeInvalid : null;
                    }
                    bool lotKind = row?.Kind is KindGr or KindPrep;
                    if (error == null && (request.SupplierIssue || request.SupplierReturn) && !lotKind)
                    {
                        error = ConstantHelper.Message.QcReviewSupplierOnlyLot;
                    }
                    if (error == null && request.EmergencyHold && row!.LotId == null && row.BatchId == null)
                    {
                        error = ConstantHelper.Message.QcReviewHoldNoTarget;
                    }
                    if (error != null)
                    {
                        unitOfWork.RollbackTransaction();
                        return Result<QcReviewActResultModel>.Fail(error);
                    }
                    // (a) Sự cố NCC + lô phần còn lại Tạm giữ (hàng đã dùng không đảo – truy xuất gửi COO).
                    MaterialLot? lot = row!.LotId is { } lotId ? await Db.MaterialLot.FirstOrDefaultAsync(l => l.Id == lotId && !l.IsDeleted) : null;
                    if (lotKind && (request.SupplierIssue || request.SupplierReturn || request.EmergencyHold) && lot != null && lot.Status != MaterialLotStatus.OnHold)
                    {
                        lot.Status = MaterialLotStatus.OnHold;
                        lot.QcStatus = lot.QualityStatus = IncomingQcResult.KhongDat;
                        lot.Note = PurchasingRules.AppendNote(lot.Note, $"Tạm giữ – QA hậu kiểm Không đạt: {reason}");
                        notes.Add($"lô {lot.LotNumber ?? lot.LotNo} tạm giữ");
                    }
                    if (lotKind && (request.SupplierIssue || request.SupplierReturn))
                    {
                        var (supplierId, poId, receiptId) = await SupplierOfAsync(row);
                        if (supplierId is { } sid)
                        {
                            string description = $"QA hậu kiểm Không đạt – {row.Item}: {reason}" + (lot != null ? $" (lô {lot.LotNumber ?? lot.LotNo} tạm giữ phần còn lại)" : string.Empty);
                            (Guid issueId, bool created) = await SupplierIssueRules.EnsureAsync(unitOfWork, sid, poId, receiptId, ReceivingCode.IssueTypeQuality, ReceivingCode.SeverityHigh,
                                Cut(description, 2000), clock.Now, Rules.SupplierIssueDueDays);
                            if (!created && await Db.SupplierIssue.FirstOrDefaultAsync(s => s.Id == issueId) is { } open)
                            {
                                open.Description = Cut(PurchasingRules.AppendNote(open.Description, description) ?? description, 2000);
                                open.Severity = ReceivingCode.SeverityHigh;
                            }
                            res.SupplierIssueId = issueId;
                            notes.Add(created ? "đã lập sự cố NCC" : "nối vào sự cố NCC đang mở");
                        }
                    }
                    // (b) Giao việc khắc phục cho nhóm phụ trách khu (hiện ở Việc của tôi).
                    DateTime fixDue = request.DueHours <= 0 ? EndOfShift(clock.Now) : clock.Now.AddHours(Math.Clamp(request.DueHours, 1, 72));
                    if (assignee != null)
                    {
                        Db.AuditChange.Add(NewMark(Entities[row.Kind], row.ListId[0], ActionFixTask, assignee.UserGroupId.ToString(),
                            $"{fixDue:yyyy-MM-ddTHH:mm}|{row.Kind}|{Cut(row.Item, 300)}|{reason}", me));
                        notes.Add($"giao khắc phục: {assignee.Name}, hạn {fixDue:HH:mm dd/MM}");
                    }
                    // (c) Tạm giữ khẩn cấp: lô (đã giữ ở trên) hoặc mẻ (service mẻ – sau commit) → COO quyết.
                    if (request.EmergencyHold)
                    {
                        DateTime holdDue = clock.Now.AddHours(Math.Max(1, Rules.Qc.HoldDecideHours));
                        if (lotKind && lot != null)
                        {
                            Db.AuditChange.Add(NewMark(nameof(MaterialLot), lot.Id, ActionHold, "LOT", $"{holdDue:yyyy-MM-ddTHH:mm}|{Cut(row.Item, 300)}|{reason}", me));
                            var trace = await TraceRules.ForwardFromLotAsync(Db, lot.Id, Rules);
                            res.ListTrace = TraceLines(trace);
                        }
                        else if (row.BatchId is { } bid)
                        {
                            holdBatch = bid;
                            Db.AuditChange.Add(NewMark(nameof(ProductionBatch), bid, ActionHold, "BATCH", $"{holdDue:yyyy-MM-ddTHH:mm}|{Cut(row.Item, 300)}|{reason}", me));
                            var trace = await TraceRules.FromBatchAsync(Db, bid, Rules);
                            res.ListTrace = TraceLines(trace);
                        }
                        notes.Add($"tạm giữ khẩn cấp – COO quyết trước {holdDue:HH:mm dd/MM}");
                    }
                    string summary = reason + (notes.Count != 0 ? " · " + string.Join(" · ", notes) : string.Empty);
                    foreach (var id in row.ListId)
                    {
                        Db.AuditChange.Add(NewMark(Entities[row.Kind], id, ActionReview, Fail_, summary, me));
                    }
                    await Db.SaveChangesAsync();
                    if (row.GoodsReceiptId is { } gr)
                    {
                        await ConcludeReceiptsAsync([gr], me);
                    }
                    unitOfWork.CommitTransaction();
                    res.Done = 1;
                    await NotifyFailAsync(row, reason, notes, res.ListTrace, assignee, fixDue, request.EmergencyHold);
                }
                catch (Exception ex)
                {
                    Log.Error(string.Concat("[", GetType().Name, "]", " Fail: ", ex.ToString()));
                    unitOfWork.RollbackTransaction();
                    throw;
                }
            }
            var warnings = new List<string>();
            if (holdBatch is { } batchId)
            {
                var r = await batches.Value.Hold(new ProductionActionRequest { Id = batchId, Note = "Tạm giữ khẩn cấp – QA hậu kiểm: " + reason });
                if (r.ResponseCode != 200)
                {
                    // Mẻ đã chia suất / đóng gói → không đổi trạng thái mẻ; dấu tạm giữ + truy xuất vẫn gửi COO.
                    warnings.Add("mẻ đã qua bước chia suất – không tạm giữ được trạng thái mẻ, COO xử lý suất theo danh sách truy xuất");
                }
            }
            if (request.SupplierReturn && row.LotId is { } returnLot)
            {
                foreach (var (warehouseId, qty) in await LotBalanceAsync(returnLot))
                {
                    var r = await supplierReturns.Value.Create(new SupplierReturnCreateRequest
                    {
                        MaterialLotId = returnLot, WarehouseId = warehouseId, Quantity = qty, Reason = "DAMAGED", Note = "QA hậu kiểm Không đạt: " + reason, LinkedIssueId = res.SupplierIssueId, // Hàng hỏng / biến chất (ReferenceLists:SupplierReturnReason)
                    });
                    if (r.ResponseCode == 200 && r.Data != null)
                    {
                        res.SupplierReturnId ??= r.Data.Id;
                    }
                    else
                    {
                        warnings.Add("chưa lập được phiếu trả NCC: " + r.ResponseMessage);
                    }
                }
            }
            return Result<QcReviewActResultModel>.Success(res, ConstantHelper.Message.QcReviewFailDone + (notes.Count != 0 ? " – " + string.Join("; ", notes) : string.Empty)
                + (res.SupplierReturnId != null ? "; đã lập phiếu trả NCC Nháp" : string.Empty) + (warnings.Count != 0 ? ". Lưu ý: " + string.Join("; ", warnings) : string.Empty));
        }

        private static List<string> TraceLines(TraceModel? t)
        {
            if (t == null)
            {
                return [];
            }
            var lines = new List<string>();
            void Add(string label, List<TraceNodeModel> nodes)
            {
                if (nodes.Count != 0)
                {
                    lines.Add($"{label}: " + string.Join(", ", nodes.Take(6).Select(n => n.Number ?? n.Name)) + (nodes.Count > 6 ? $" … (+{nodes.Count - 6})" : string.Empty));
                }
            }
            Add("Mẻ", t.ListBatch);
            Add("Đơn hàng", t.ListOrder);
            Add("Chuyến / đơn giao", t.ListDeliveryOrder);
            Add("Khách hàng", t.ListCustomer);
            return lines;
        }

        private async Task<(Guid? Supplier, Guid? Po, Guid? Receipt)> SupplierOfAsync(QcReviewRowModel row)
        {
            if (row.GoodsReceiptId is { } gr)
            {
                var r = await Db.GoodsReceipt.AsNoTracking().FirstOrDefaultAsync(x => x.Id == gr);
                return (r?.SupplierId, r?.PurchaseOrderId, gr);
            }
            var line = await (from pl in Db.PrepOrderLine.AsNoTracking()
                              where !pl.IsDeleted && pl.PrepOrderId == row.ListId[0]
                              select new { pl.SupplierId, pl.GoodsReceiptLineId }).FirstOrDefaultAsync();
            Guid? receipt = line?.GoodsReceiptLineId is { } gl ? await Db.GoodsReceiptLine.AsNoTracking().Where(l => l.Id == gl).Select(l => (Guid?)l.GoodsReceiptId).FirstOrDefaultAsync() : null;
            var head = receipt is { } rid ? await Db.GoodsReceipt.AsNoTracking().FirstOrDefaultAsync(x => x.Id == rid) : null;
            return (line?.SupplierId ?? head?.SupplierId, head?.PurchaseOrderId, receipt);
        }

        private async Task<List<(Guid WarehouseId, decimal Qty)>> LotBalanceAsync(Guid lotId)
            => [.. (await Db.InventoryBalance.AsNoTracking().Where(b => !b.IsDeleted && b.MaterialLotId == lotId)
                    .GroupBy(b => b.WarehouseId).Select(g => new { g.Key, Qty = g.Sum(b => b.OnHandQuantity) }).ToListAsync())
                .Where(x => x.Qty > 0).Select(x => (x.Key, x.Qty))];

        private DateTime EndOfShift(DateTime at)
        {
            var t = at.TimeOfDay;
            var s = Db.Shift.AsNoTracking().Where(x => !x.IsDeleted && x.StartTime != null && x.EndTime != null).AsEnumerable()
                .FirstOrDefault(x => x.EndTime > x.StartTime ? t >= x.StartTime && t < x.EndTime : t >= x.StartTime || t < x.EndTime);
            if (s == null)
            {
                return at.AddHours(2);
            }
            DateTime end = at.Date + s.EndTime!.Value;
            return end <= at ? end.AddDays(1) : end;
        }

        private async Task NotifyFailAsync(QcReviewRowModel row, string reason, List<string> notes, List<string> trace, QcReviewAssigneeModel? assignee, DateTime fixDue, bool hold)
        {
            var me = currentActor.Actor?.UserId;
            string area = Areas[row.Area].Screen;
            if (row.Kind != KindGr || !hold)
            {
                await BusinessNotifier.ToMenusAsync(notifications, Db, NotificationCatalog.QcReviewFail, ["#/" + area, "#/" + Screen],
                    new { title = $"{row.KindName}: {row.Item}", detail = "QA hậu kiểm Không đạt – " + reason, lines = notes },
                    $"{NotificationCatalog.QcReviewFail}:{row.Key}", except: me);
            }
            if (assignee != null)
            {
                var users = await Db.UserClaim.AsNoTracking().Where(c => !c.IsDeleted && c.UserGroupId == assignee.UserGroupId && c.UserId != null).Select(c => c.UserId!.Value).Distinct().ToListAsync();
                await BusinessNotifier.SafeEnqueueAsync(notifications, new NotificationRequest
                {
                    Template = NotificationCatalog.QcFixTask, UserIds = users,
                    Data = new { title = $"{row.KindName}: {row.Item}", detail = $"Ghi khắc phục trước {fixDue:HH:mm dd/MM} – mở Việc của tôi", lines = new[] { "Lý do: " + reason } },
                    IdempotencyKey = $"{NotificationCatalog.QcFixTask}:{row.Key}:{fixDue:yyyyMMddHHmm}",
                });
            }
            if (hold)
            {
                await BusinessNotifier.ToMenusAsync(notifications, Db, NotificationCatalog.QcHoldDecide, [IPermissionService.ApproveMenuPrefix + HoldScreen, "#/" + area],
                    new { title = $"Tạm giữ khẩn cấp – {row.Item}", detail = $"QA: {reason}. COO quyết Thả / Đề xuất hủy trong {Rules.Qc.HoldDecideHours} giờ (Hậu kiểm QA › Sự cố & phản ánh)", lines = trace },
                    $"{NotificationCatalog.QcHoldDecide}:{row.Key}", except: me);
            }
        }
    }
}
