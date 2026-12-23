using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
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
    /// MH-1.8 (D-217 j): <b>Đề nghị mua hàng của kho</b> = PurchaseRequest Nháp <c>RequestKind = REQUEST</c> (nhân viên kho chủ động lập: mặt hàng, số, ngày cần bắt buộc, ghi chú;
    /// không NCC / giá). Kinh doanh <b>tiếp nhận</b> – đưa vào phiếu mua (CreateSlip nhận dòng → <c>SlipRequestId</c>) hoặc từ chối + lý do (không phải một cấp duyệt).
    /// Trạng thái từng dòng đi theo chuỗi: Chờ kinh doanh → Chờ CEO duyệt → CEO đã duyệt → Đang về → Đã nhận / Từ chối. Từ chối = cột <c>DecisionStatus = REJECTED</c>
    /// trên dòng đề nghị (GAP-COL-1, không thêm cột) + lý do nối vào ghi chú dòng.
    /// </summary>
    public partial class PurchaseRequestService
    {
        public const string StoreWaitSales = "WAIT_SALES", StoreWaitCeo = "WAIT_CEO", StoreCeoApproved = "CEO_APPROVED", StoreIncoming = "INCOMING",
            StoreReceived = "RECEIVED", StoreRejected = "REJECTED", StoreCeoRejected = "CEO_REJECTED";

        public static string StoreStatusName(string code) => code switch
        {
            StoreWaitSales => "Chờ kinh doanh",
            StoreWaitCeo => "Chờ CEO duyệt",
            StoreCeoApproved => "CEO đã duyệt",
            StoreIncoming => "Đang về",
            StoreReceived => "Đã nhận",
            StoreRejected => "Kinh doanh từ chối",
            StoreCeoRejected => "CEO từ chối",
            _ => code,
        };

        private const string RejectNotePrefix = "Từ chối: ";
        private const int StoreRecentDays = 30;

        public async Task<IResult<StoreRequestListModel>> GetStoreRequests(StoreRequestSearchRequest request)
        {
            try
            {
                request ??= new StoreRequestSearchRequest();
                var db = _unitOfWork.DbContext;
                DateTime since = _clock.Today.AddDays(-StoreRecentDays);
                Guid? me = _currentActor.Actor?.UserId;
                var lineFilter = request.ListLineId is { Count: > 0 } ids ? ids.Distinct().ToList() : null;
                var rows = await (from l in db.PurchaseRequestLine.AsNoTracking()
                                  join p in db.PurchaseRequest.AsNoTracking() on l.PurchaseRequestId equals p.Id
                                  where !l.IsDeleted && !p.IsDeleted && p.RequestKind == PurchaseRequestKind.Request && l.Quantity > 0 && l.LineKind != PurchaseLineKind.Decrease
                                        && (p.Status == PurchaseRequestStatus.Draft || p.Status == PurchaseRequestStatus.Converted || p.Status == PurchaseRequestStatus.Rejected)
                                        && (lineFilter == null ? (p.Status == PurchaseRequestStatus.Draft || p.RequestDate >= since) : lineFilter.Contains(l.Id))
                                        && (!request.Mine || p.RequesterId == me || p.CreatedBy == me)
                                  select new { L = l, P = p }).ToListAsync();
                var slipIds = rows.Where(r => r.L.SlipRequestId != null).Select(r => r.L.SlipRequestId!.Value).Distinct().ToList();
                var slips = await db.PurchaseRequest.AsNoTracking().Where(p => slipIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
                var slipLines = (await db.PurchaseRequestLine.AsNoTracking().Where(l => slipIds.Contains(l.PurchaseRequestId) && !l.IsDeleted && l.LineKind != PurchaseLineKind.Decrease)
                    .Select(l => new { l.PurchaseRequestId, l.IngredientId, l.DecisionStatus, l.Note }).ToListAsync())
                    .GroupBy(l => (l.PurchaseRequestId, l.IngredientId)).ToDictionary(g => g.Key, g => g.ToList());
                var links = (await PurchaseOrderMerge.LinksAsync(db, slipIds)).GroupBy(x => (x.PurchaseRequestId, x.IngredientId)).ToDictionary(g => g.Key, g => g.Select(x => x.Status).ToList());
                var ingIds = rows.Select(r => r.L.IngredientId).Distinct().ToList();
                var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).Select(i => new { i.Id, i.Code, i.Name }).ToDictionaryAsync(i => i.Id);
                var unitIds = rows.Select(r => r.L.UnitId != Guid.Empty ? r.L.UnitId : r.L.UomId).Distinct().ToList();
                var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
                var users = await CommonAccess.UserNamesAsync(db, rows.Select(r => r.P.RequesterId ?? r.P.CreatedBy));

                var model = new StoreRequestListModel();
                foreach (var r in rows)
                {
                    string status;
                    string? reason = null;
                    if (r.L.DecisionStatus == PurchaseSlipRules.Rejected || (r.P.Status == PurchaseRequestStatus.Rejected && r.L.SlipRequestId == null))
                    {
                        status = StoreRejected;
                        reason = RejectReason(r.L.Note);
                    }
                    else if (r.L.SlipRequestId is not { } sid)
                    {
                        status = StoreWaitSales;
                    }
                    else
                    {
                        var slip = slips.GetValueOrDefault(sid);
                        var sl = slipLines.GetValueOrDefault((sid, r.L.IngredientId)) ?? [];
                        var po = links.GetValueOrDefault((sid, r.L.IngredientId)) ?? [];
                        if (slip == null || slip.IsDeleted || slip.Status == PurchaseRequestStatus.Cancelled || (sl.Count > 0 && sl.All(x => x.DecisionStatus == PurchaseSlipRules.Rejected)))
                        {
                            status = StoreCeoRejected;
                        }
                        else if (slip.Status == PurchaseRequestStatus.PendingApproval || slip.Status == PurchaseRequestStatus.Draft)
                        {
                            status = StoreWaitCeo;
                        }
                        else if (po.Count > 0 && po.All(s => s == PurchaseOrderStatus.Received || s == PurchaseOrderStatus.Closed))
                        {
                            status = StoreReceived;
                        }
                        else if (po.Any(s => s == PurchaseOrderStatus.Sent || s == PurchaseOrderStatus.PartiallyReceived || s == PurchaseOrderStatus.Received || s == PurchaseOrderStatus.Closed))
                        {
                            status = StoreIncoming;
                        }
                        else
                        {
                            status = StoreCeoApproved;
                        }
                    }
                    var ing = ings.GetValueOrDefault(r.L.IngredientId);
                    Guid unit = r.L.UnitId != Guid.Empty ? r.L.UnitId : r.L.UomId;
                    model.ListRow.Add(new StoreRequestRowModel
                    {
                        RequestId = r.P.Id, RequestNumber = r.P.RequestNumber ?? r.P.RequestNo, LineId = r.L.Id, CreatedDate = r.P.CreatedDate == default ? r.P.RequestDate : r.P.CreatedDate,
                        RequesterId = r.P.RequesterId ?? r.P.CreatedBy, RequesterName = users.GetValueOrDefault(r.P.RequesterId ?? r.P.CreatedBy ?? Guid.Empty),
                        SourceName = PurchaseSlipRules.SourceName(r.P.RequestKind, r.P.Note),
                        IngredientId = r.L.IngredientId, IngredientCode = ing?.Code, IngredientName = ing?.Name, Quantity = r.L.Quantity, UnitId = unit, UnitName = units.GetValueOrDefault(unit),
                        RequiredDate = (r.L.RequiredDate ?? r.P.RequiredDate)?.Date, Note = LineNote(r.L.Note) ?? PurchaseSlipRules.Clean(r.P.Note),
                        Status = status, StatusName = StoreStatusName(status), Reason = reason,
                        SlipId = r.L.SlipRequestId, SlipNumber = r.L.SlipRequestId is { } s2 ? slips.GetValueOrDefault(s2)?.RequestNumber : null,
                        CanReject = status == StoreWaitSales && r.P.Status == PurchaseRequestStatus.Draft,
                    });
                }
                string filter = (request.Status ?? "ALL").Trim().ToUpperInvariant();
                if (filter == "WAIT")
                {
                    model.ListRow = [.. model.ListRow.Where(x => x.Status == StoreWaitSales)];
                }
                else if (filter == "OPEN")
                {
                    model.ListRow = [.. model.ListRow.Where(x => x.Status != StoreReceived && x.Status != StoreRejected && x.Status != StoreCeoRejected)];
                }
                // Chờ kinh doanh lên đầu, ngày cần sớm trước; còn lại mới nhất trước.
                model.ListRow = [.. model.ListRow.OrderBy(x => x.Status == StoreWaitSales ? 0 : 1).ThenBy(x => x.Status == StoreWaitSales ? x.RequiredDate ?? DateTime.MinValue : DateTime.MaxValue)
                    .ThenByDescending(x => x.CreatedDate).ThenBy(x => x.RequestNumber).ThenBy(x => x.IngredientName)];
                model.WaitCount = model.ListRow.Count(x => x.Status == StoreWaitSales);
                if (request.IncludeBelow)
                {
                    model.ListBelow = await MinStockRules.LoadAsync(db, null, true, _rules, _clock.Today);
                }
                return Result<StoreRequestListModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetStoreRequests: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<StoreRequestListModel>> RejectStoreRequest(StoreRequestRejectRequest request)
        {
            string reason = (request?.Reason ?? string.Empty).Trim();
            if (request == null || request.Id == Guid.Empty)
            {
                return Result<StoreRequestListModel>.Fail(ConstantHelper.Message.ModelStateMessage);
            }
            if (reason.Length < 3)
            {
                return Result<StoreRequestListModel>.Fail(ConstantHelper.Message.StoreRequestRejectReason);
            }
            List<(string Name, decimal Qty, string? Unit)> rejected = [];
            Guid? requester;
            string? number;
            using (var tran = await _unitOfWork.OpenTransaction())
            {
                try
                {
                    var db = _unitOfWork.DbContext;
                    var pr = await db.PurchaseRequest.FirstOrDefaultAsync(p => p.Id == request.Id && !p.IsDeleted);
                    if (pr == null || pr.RequestKind != PurchaseRequestKind.Request)
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<StoreRequestListModel>.Fail(ConstantHelper.NotFound);
                    }
                    if (pr.Status != PurchaseRequestStatus.Draft)
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<StoreRequestListModel>.Fail(ConstantHelper.Message.StoreRequestNotWaiting);
                    }
                    var lines = await db.PurchaseRequestLine.Where(l => l.PurchaseRequestId == pr.Id && !l.IsDeleted && l.Quantity > 0 && l.LineKind != PurchaseLineKind.Decrease).ToListAsync();
                    var open = lines.Where(l => l.SlipRequestId == null && l.DecisionStatus != PurchaseSlipRules.Rejected).ToList();
                    var pick = request.ListLineId.Count == 0 ? open : open.Where(l => request.ListLineId.Contains(l.Id)).ToList();
                    if (pick.Count == 0 || (request.ListLineId.Count > 0 && pick.Count != request.ListLineId.Distinct().Count()))
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<StoreRequestListModel>.Fail(ConstantHelper.Message.StoreRequestNotWaiting);
                    }
                    DateTime now = _clock.Now;
                    Guid? by = _currentActor.Actor?.UserId;
                    var ingIds = pick.Select(l => l.IngredientId).Distinct().ToList();
                    var names = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name);
                    var unitIds = pick.Select(l => l.UnitId != Guid.Empty ? l.UnitId : l.UomId).Distinct().ToList();
                    var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
                    foreach (var l in pick)
                    {
                        PurchaseSlipRules.Decide(l, PurchaseSlipRules.Rejected, by, now);
                        l.Note = PurchasingRules.AppendNote(l.Note, RejectNotePrefix + reason);
                        rejected.Add((names.GetValueOrDefault(l.IngredientId) ?? string.Empty, l.Quantity, units.GetValueOrDefault(l.UnitId != Guid.Empty ? l.UnitId : l.UomId)));
                    }
                    // Hết dòng chờ: có dòng đã lên phiếu → Đã lập, không → Từ chối.
                    if (lines.All(l => l.SlipRequestId != null || l.DecisionStatus == PurchaseSlipRules.Rejected))
                    {
                        pr.Status = lines.Any(l => l.SlipRequestId != null) ? PurchaseRequestStatus.Converted : PurchaseRequestStatus.Rejected;
                    }
                    requester = pr.RequesterId ?? pr.CreatedBy;
                    number = pr.RequestNumber ?? pr.RequestNo;
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                    _unitOfWork.CommitTransaction();
                }
                catch (Exception ex)
                {
                    Log.Error(string.Concat("[", GetType().Name, "]", " RejectStoreRequest: ", ex.ToString()));
                    _unitOfWork.RollbackTransaction();
                    throw;
                }
            }
            if (requester is { } uid && uid != _currentActor.Actor?.UserId)
            {
                string items = string.Join("; ", rejected.Select(x => $"{x.Name} {PurchasingRules.Qty(x.Qty)}{(string.IsNullOrEmpty(x.Unit) ? string.Empty : " " + x.Unit)}"));
                await BusinessNotifier.SafeEnqueueAsync(_notifications, new NotificationRequest
                {
                    Template = NotificationCatalog.StoreRequestReply, UserIds = [uid],
                    Data = new { title = $"Đề nghị mua {number} bị từ chối", detail = $"{items}\nLý do: {reason}", link = StoreRequestLink },
                    IdempotencyKey = $"{NotificationCatalog.StoreRequestReply}:REJ:{request.Id:N}:{_clock.Now:yyyyMMddHHmmss}",
                });
            }
            return await GetStoreRequests(new StoreRequestSearchRequest { ListLineId = [] });
        }

        /// <summary>Kho xem trạng thái đề nghị của mình ở Việc kho hôm nay.</summary>
        public const string StoreRequestLink = "#/scm-today?tab=req";

        /// <summary>MH-1.8: báo người gửi khi đề nghị được đưa vào phiếu mua (gọi sau khi lập phiếu).</summary>
        private async Task NotifyStoreConsumedAsync(IEnumerable<(Guid? Requester, string? Number)> requests, string slipNumber)
        {
            foreach (var g in requests.Where(r => r.Requester != null && r.Requester != _currentActor.Actor?.UserId).GroupBy(r => r.Requester!.Value))
            {
                string nums = string.Join(", ", g.Select(x => x.Number).Where(x => x != null).Distinct());
                await BusinessNotifier.SafeEnqueueAsync(_notifications, new NotificationRequest
                {
                    Template = NotificationCatalog.StoreRequestReply, UserIds = [g.Key],
                    Data = new { title = $"Đề nghị mua {nums} đã đưa vào phiếu mua {slipNumber}", detail = "Chờ CEO duyệt – theo dõi ở Việc kho hôm nay › Đề nghị mua.", link = StoreRequestLink },
                    IdempotencyKey = $"{NotificationCatalog.StoreRequestReply}:SLIP:{slipNumber}:{g.Key:N}",
                });
            }
        }

        private static string? RejectReason(string? note)
        {
            if (string.IsNullOrEmpty(note))
            {
                return null;
            }
            int i = note.LastIndexOf(RejectNotePrefix, StringComparison.Ordinal);
            return i < 0 ? null : note[(i + RejectNotePrefix.Length)..].Trim();
        }

        private static readonly System.Text.RegularExpressions.Regex RawNumber = new(@"(?<![\w.,/-])\d+\.(\d{1,2}|\d{4,})(?![\d.,])", System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Globalization.CultureInfo Vi = new("vi-VN");

        public static string? LineNote(string? note)
        {
            string? s = PurchaseSlipRules.Clean(note);
            if (s == null)
            {
                return null;
            }
            int i = s.IndexOf(RejectNotePrefix, StringComparison.Ordinal);
            s = (i < 0 ? s : s[..i]).Trim().TrimEnd('·', ';', '-', '–').Trim();
            // Ghi chú cũ (tính nhu cầu tự sinh trước đây) có số thô kiểu máy "giá 74074.74" → hiện theo cách viết Việt Nam, không sửa dữ liệu.
            s = RawNumber.Replace(s, m => decimal.TryParse(m.Value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var v)
                ? v.ToString("#,##0.##", Vi) : m.Value);
            return s.Length == 0 ? null : s;
        }
    }
}
