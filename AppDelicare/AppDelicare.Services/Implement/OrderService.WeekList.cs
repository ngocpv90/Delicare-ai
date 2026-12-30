using System.Globalization;
using System.Text.RegularExpressions;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// DKT-3.1 (D-211): danh sách tuần đăng ký suất (chỉ đọc) + trạng thái tuần / Lập / Cập nhật / Chốt cho GetWeekOverview; tuần đã qua chỉ xem.
    /// Không thêm bảng / cột: trạng thái tuần suy từ đơn (Order), nhật ký job chốt tuần (IntegrationLog ORDER_WEEK_CLOSED) và ngày hôm nay.
    /// </summary>
    public partial class OrderService
    {
        public const string WeekStateNew = "NEW", WeekStateMaking = "MAKING", WeekStateClosed = "CLOSED", WeekStatePast = "PAST";

        private static readonly Dictionary<string, string> WeekStateNames = new()
        {
            [WeekStateNew] = "Chưa bắt đầu",
            [WeekStateMaking] = "Đang lập",
            [WeekStateClosed] = "Đã chốt",
            [WeekStatePast] = "Đã qua",
        };

        /// <summary>Tuần đã qua = Chủ nhật của tuần trước hôm nay – mọi lệnh ghi đăng ký suất bị chặn.</summary>
        private bool IsPastOrderWeek(DateTime anyDay) => MondayOf(anyDay).AddDays(6) < _clock.Today;

        private static readonly Regex AutoConfirmedRx = new(@"tự xác nhận (\d+) điểm", RegexOptions.Compiled);

        /// <summary>Nhật ký job chốt tuần theo Thứ Hai: thời điểm chốt + số điểm hệ thống tự xác nhận (đọc từ tóm tắt job).</summary>
        private async Task<Dictionary<DateTime, (DateTime At, int? Auto)>> WeekClosedLogsAsync(DatabaseContext db, IEnumerable<DateTime> mondays)
        {
            var keys = mondays.Distinct().ToDictionary(m => $"{WeekClosedOperation}:{m:yyyyMMdd}", m => m);
            var list = keys.Keys.ToList();
            var logs = await db.IntegrationLog.AsNoTracking()
                .Where(l => l.OperationCode == WeekClosedOperation && l.IdempotencyKey != null && list.Contains(l.IdempotencyKey))
                .Select(l => new { l.IdempotencyKey, l.RequestAt, l.ErrorMessage }).ToListAsync();
            var result = new Dictionary<DateTime, (DateTime, int?)>();
            foreach (var l in logs)
            {
                var m = AutoConfirmedRx.Match(l.ErrorMessage ?? string.Empty);
                result[keys[l.IdempotencyKey!]] = (l.RequestAt, m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : null);
            }
            return result;
        }

        private string WeekStateOf(DateTime monday, bool hasOrder, bool closedLog)
        {
            if (IsPastOrderWeek(monday))
            {
                return WeekStatePast;
            }
            if (closedLog || WeekLockOf(monday) is { } lockAt && _clock.Now >= lockAt)
            {
                return WeekStateClosed;
            }
            return hasOrder ? WeekStateMaking : WeekStateNew;
        }

        /// <summary>
        /// Trạng thái tuần + Lập (đơn tạo sớm nhất) / Cập nhật (sửa gần nhất, số người sửa) / Chốt (nhật ký job) / Đã giao (biên bản giao nhận – tuần đã qua);
        /// <paramref name="customers"/> = chỉ tính các khách này (bộ lọc người phụ trách của danh sách tuần).
        /// </summary>
        private async Task AttachWeekMetaAsync(OrderWeekOverviewModel model, HashSet<Guid>? customers = null, Dictionary<DateTime, (DateTime At, int? Auto)>? closedLogs = null)
        {
            var db = _unitOfWork.DbContext;
            DateTime monday = model.WeekStart, end = monday.AddDays(7);
            var ids = customers?.ToList();
            var orders = await db.Order.AsNoTracking()
                .Where(o => !o.IsDeleted && o.MealDate >= monday && o.MealDate < end && o.Status != OrderStatus.Cancelled && (ids == null || ids.Contains(o.CustomerId)))
                .Select(o => new { o.Id, o.DeliveryLocationId, o.CreatedDate, o.CreatedBy, o.ModifiedDate, o.ModifiedBy }).ToListAsync();
            closedLogs ??= await WeekClosedLogsAsync(db, [monday]);
            bool hasLog = closedLogs.TryGetValue(monday, out var log);
            model.IsPast = IsPastOrderWeek(monday);
            model.Editable = !model.IsPast;
            model.WeekState = WeekStateOf(monday, orders.Count > 0, hasLog);
            model.WeekStateName = WeekStateNames[model.WeekState];
            model.ClosedAt = hasLog ? log.At : model.WeekState is WeekStateClosed or WeekStatePast && orders.Count > 0 ? model.WeekLockAt : null;
            model.AutoConfirmed = hasLog ? log.Auto : null;
            if (orders.Count == 0)
            {
                // DKT-4: lọc theo người phụ trách mà không có đơn nào → bỏ người / ngày của khách khác (model đã điền cho mọi khách ở GetWeekOverview).
                model.CreatedAt = model.UpdatedAt = null;
                model.CreatedByName = model.UpdatedByName = null;
                model.CreatedBySystem = false;
                model.EditorCount = 0;
                model.DeliveredTotal = null;
                return;
            }
            var first = orders.OrderBy(o => o.CreatedDate).First();
            var edits = orders.Select(o => (At: o.ModifiedDate ?? o.CreatedDate, By: o.ModifiedDate != null ? o.ModifiedBy ?? o.CreatedBy : o.CreatedBy)).ToList();
            var last = edits.OrderByDescending(e => e.At).First();
            Guid? system = Guid.TryParse((_services.GetService(typeof(IConfiguration)) as IConfiguration)?[$"{SystemUsersOptions.Section}:{nameof(SystemUsersOptions.JobUserId)}"], out var sys) ? sys : null;
            var names = await CommonAccess.UserNamesAsync(db, [first.CreatedBy, last.By]);
            model.CreatedAt = first.CreatedDate;
            model.CreatedBySystem = first.CreatedBy == null || first.CreatedBy == system;
            model.CreatedByName = model.CreatedBySystem ? null : names.GetValueOrDefault(first.CreatedBy!.Value);
            model.UpdatedAt = last.At;
            model.UpdatedByName = last.By == null || last.By == system ? null : names.GetValueOrDefault(last.By.Value);
            model.EditorCount = edits.Where(e => e.By != null && e.By != system).Select(e => e.By).Distinct().Count();
            if (model.IsPast)
            {
                var orderIds = orders.Select(o => o.Id).ToList();
                var pods = await (from p in db.ProofOfDelivery.AsNoTracking()
                                  join d in db.DeliveryOrder.AsNoTracking() on p.DeliveryOrderId equals d.Id
                                  where !p.IsDeleted && !d.IsDeleted && orderIds.Contains(d.OrderId)
                                  select new { d.OrderId, Qty = p.DeliveredQuantity ?? p.DeliveredQty ?? 0m }).ToListAsync();
                model.DeliveredTotal = pods.Count > 0 ? pods.Sum(x => x.Qty) : null;
                var locOf = orders.ToDictionary(o => o.Id, o => o.DeliveryLocationId);
                var byLoc = pods.GroupBy(x => locOf.GetValueOrDefault(x.OrderId)).Where(g => g.Key != null).ToDictionary(g => g.Key!.Value, g => g.Sum(x => x.Qty));
                foreach (var pt in model.ListCustomer.SelectMany(c => c.ListPoint))
                {
                    pt.Delivered = byLoc.TryGetValue(pt.DeliveryLocationId, out var dq) ? dq : null;
                }
            }
        }

        /// <summary>Giữ lại các khách trong <paramref name="customers"/> và đếm lại tổng / tiến độ 4 bước từ trạng thái từng điểm (cùng nghĩa với AttachConfirmStateAsync).</summary>
        private static void RestrictOverview(OrderWeekOverviewModel model, HashSet<Guid> customers)
        {
            model.ListCustomer = model.ListCustomer.Where(c => customers.Contains(c.CustomerId)).ToList();
            var pts = model.ListCustomer.SelectMany(c => c.ListPoint).ToList();
            model.PointCount = pts.Count;
            model.TotalWeek = model.ListCustomer.Sum(c => c.ListTotal.Sum());
            model.WeekAmount = pts.Sum(p => p.Amount);
            model.ListPart = model.ListPart.Where(p => customers.Contains(p.CustomerId)).ToList();
            model.ShownTotal = model.ListPart.Sum(p => p.Quantity);
            model.ExtraTotal = pts.Sum(p => p.ExtraTotal);
            model.ConfirmedPoints = pts.Count(p => p.ConfirmState == "CONFIRMED");
            model.EditPoints = pts.Count(p => p.ConfirmState == "EDIT");
            model.WaitPoints = pts.Count(p => p.ConfirmState == "WAIT");
            model.NewPoints = pts.Count(p => p.ConfirmState == "NEW");
            model.UnsentPoints = pts.Count(p => p.ConfirmState == "UNSENT");
            model.SentPoints = pts.Count(p => p.SentAt != null || p.ConfirmState == "CONFIRMED");
        }

        public async Task<IResult<OrderWeekListModel>> GetWeeks(OrderWeekListRequest request, Func<DateTime, bool>? boardFor = null)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime today = _clock.Today, current = MondayOf(today), next = current.AddDays(7);
                var result = new OrderWeekListModel { NextWeek = next };
                Guid? me = (_services.GetService(typeof(ICurrentActor)) as ICurrentActor)?.Actor?.UserId;
                result.MeId = me;

                // Người phụ trách: khách đang có hợp đồng Hiệu lực (hoặc đã có đơn) – cho bộ lọc.
                var customerRows = await db.Customer.AsNoTracking()
                    .Where(c => !c.IsDeleted && (request.BranchId == null || c.BranchId == request.BranchId)
                        && (db.Contract.Any(ct => !ct.IsDeleted && ct.CustomerId == c.Id && ct.Status == ContractStatus.Active) || db.Order.Any(o => !o.IsDeleted && o.CustomerId == c.Id)))
                    .Select(c => new { c.Id, c.Code, Name = c.DisplayName ?? c.Name, c.UserAssignId }).ToListAsync();
                var ownerIds = customerRows.Where(c => c.UserAssignId != null).GroupBy(c => c.UserAssignId!.Value).ToDictionary(g => g.Key, g => g.Count());
                var ownerNames = await CommonAccess.UserNamesAsync(db, ownerIds.Keys.Select(k => (Guid?)k));
                result.ListOwner = ownerIds.Select(o => new OrderWeekOwnerModel { Id = o.Key, Name = ownerNames.GetValueOrDefault(o.Key), CustomerCount = o.Value })
                    .OrderBy(o => o.Name, StringComparer.CurrentCulture).ToList();
                result.MeIsOwner = me != null && ownerIds.ContainsKey(me.Value);
                if (request.Mine == true && request.OwnerId == null && result.MeIsOwner)
                {
                    request.OwnerId = me; // PERF-1: mặc định "Khách tôi phụ trách" ngay lần gọi đầu (không tải mọi khách rồi gọi lại)
                }
                HashSet<Guid>? scope = request.OwnerId is { } owner ? customerRows.Where(c => c.UserAssignId == owner).Select(c => c.Id).ToHashSet() : null;

                // Các tuần: tuần sau + mọi tuần có đơn chưa hủy (trong phạm vi khách).
                var scopeIds = scope?.ToList();
                var mealDays = await db.Order.AsNoTracking()
                    .Where(o => !o.IsDeleted && o.Status != OrderStatus.Cancelled && (scopeIds == null || scopeIds.Contains(o.CustomerId))
                        && (request.BranchId == null || db.Customer.Any(c => c.Id == o.CustomerId && c.BranchId == request.BranchId)))
                    .GroupBy(o => o.MealDate.Date)
                    .Select(g => new { Day = g.Key, CreatedAt = g.Min(o => o.CreatedDate), UpdatedAt = g.Max(o => o.ModifiedDate ?? o.CreatedDate) }).ToListAsync();
                // DKT-4 (D-211 p): tuần cập nhật gần nhất lên trước, cùng giờ thì tuần lập gần nhất – cùng cách tính với cột "Cập nhật gần nhất · Lập" (AttachWeekMetaAsync).
                // Tuần sau chưa lưu số (chưa có ngày nào) đứng đầu – việc phải làm, không bị đẩy xuống cuối.
                var stamps = mealDays.GroupBy(x => MondayOf(x.Day)).ToDictionary(g => g.Key, g => (CreatedAt: g.Min(x => x.CreatedAt), UpdatedAt: g.Max(x => x.UpdatedAt)));
                var withOrder = stamps.Keys.ToHashSet();
                var mondays = withOrder.Append(next).Distinct()
                    .OrderBy(m => stamps.ContainsKey(m))
                    .ThenByDescending(m => stamps.TryGetValue(m, out var t) ? t.UpdatedAt : default)
                    .ThenByDescending(m => stamps.TryGetValue(m, out var t) ? t.CreatedAt : default)
                    .ThenByDescending(m => m).ToList();
                var logs = await WeekClosedLogsAsync(db, mondays);
                result.ListYear = mondays.SelectMany(m => new[] { m.Year, m.AddDays(6).Year }).Distinct().OrderByDescending(y => y).ToList();
                bool InYear(DateTime m) => (request.Year == null || m.Year == request.Year || m.AddDays(6).Year == request.Year)
                    && (request.FromWeek == null || m >= request.FromWeek.Value.Date) && (request.ToWeek == null || m <= request.ToWeek.Value.Date);
                string StateOf(DateTime m) => WeekStateOf(m, withOrder.Contains(m), logs.ContainsKey(m));

                // Tìm: tên / mã khách, điểm giao → các khách khớp; "tuần nn" / "dd/MM" → tuần khớp.
                string q = MenuService.NormName(request.SearchText);
                HashSet<Guid>? hitCustomers = null;
                Dictionary<Guid, string>? hitLocations = null;
                if (q.Length > 0)
                {
                    var pool = scope == null ? customerRows : customerRows.Where(c => scope.Contains(c.Id)).ToList();
                    hitCustomers = pool.Where(c => MenuService.NormName(c.Name).Contains(q) || MenuService.NormName(c.Code).Contains(q)).Select(c => c.Id).ToHashSet();
                    var poolIds = pool.Select(c => c.Id).ToList();
                    var locs = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => !l.IsDeleted && poolIds.Contains(l.CustomerId))
                        .Select(l => new { l.Id, l.CustomerId, l.Code, l.Name }).ToListAsync();
                    hitLocations = locs.Where(l => MenuService.NormName(l.Name).Contains(q) || MenuService.NormName(l.Code).Contains(q)).ToDictionary(l => l.Id, l => l.Name ?? l.Code ?? string.Empty);
                }
                bool DateHit(DateTime m)
                {
                    if (q.Length == 0)
                    {
                        return false;
                    }
                    int no = ISOWeek.GetWeekOfYear(m);
                    if (q == $"tuan {no}" || q == $"tuan {no:00}" || q == $"t{no}" || q == no.ToString(CultureInfo.InvariantCulture))
                    {
                        return true;
                    }
                    return Enumerable.Range(0, 7).Any(i => q == MenuService.NormName(m.AddDays(i).ToString("dd/MM", CultureInfo.InvariantCulture)) || q == MenuService.NormName(m.AddDays(i).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)));
                }
                var hitOrderWeeks = new HashSet<DateTime>();
                if (hitCustomers is { Count: > 0 } || hitLocations is { Count: > 0 })
                {
                    var hc = hitCustomers?.ToList() ?? [];
                    var hl = hitLocations?.Keys.ToList() ?? [];
                    var days = await db.Order.AsNoTracking()
                        .Where(o => !o.IsDeleted && o.Status != OrderStatus.Cancelled && (hc.Contains(o.CustomerId) || (o.DeliveryLocationId != null && hl.Contains(o.DeliveryLocationId.Value))))
                        .Select(o => o.MealDate.Date).Distinct().ToListAsync();
                    hitOrderWeeks = days.Select(MondayOf).ToHashSet();
                }

                var inYear = mondays.Where(InYear).ToList();
                var searched = q.Length == 0 ? inYear : inYear.Where(m => DateHit(m) || hitOrderWeeks.Contains(m) || m == next && (hitCustomers is { Count: > 0 } || hitLocations is { Count: > 0 })).ToList();
                result.CountAll = searched.Count;
                result.CountMaking = searched.Count(m => StateOf(m) is WeekStateNew or WeekStateMaking);
                result.CountClosed = searched.Count(m => StateOf(m) == WeekStateClosed);
                result.CountPast = searched.Count(m => StateOf(m) == WeekStatePast);
                var tabbed = (request.Tab ?? "all").ToLowerInvariant() switch
                {
                    "making" => searched.Where(m => StateOf(m) is WeekStateNew or WeekStateMaking).ToList(),
                    "closed" => searched.Where(m => StateOf(m) == WeekStateClosed).ToList(),
                    "past" => searched.Where(m => StateOf(m) == WeekStatePast).ToList(),
                    _ => searched,
                };
                result.TotalRecords = tabbed.Count;
                int size = Math.Clamp(request.PageSize, 1, 500), page = Math.Max(1, request.Page);
                var pick = tabbed.Skip((page - 1) * size).Take(size).ToList();

                // Đếm bằng chính GetWeekOverview (cache theo tuần trong lượt gọi – tuần trước dùng cho % chênh).
                var cache = new Dictionary<DateTime, OrderWeekOverviewModel>();
                async Task<OrderWeekOverviewModel?> OverviewOf(DateTime m)
                {
                    if (cache.TryGetValue(m, out var hit))
                    {
                        return hit;
                    }
                    var ov = (await WeekOverviewCoreAsync(new OrderWeekOverviewRequest { WeekStart = m, BranchId = request.BranchId }, logs, true, scope != null)).Data;
                    if (ov != null && scope != null)
                    {
                        RestrictOverview(ov, scope);
                        await AttachWeekMetaAsync(ov, scope, logs);
                    }
                    if (ov != null)
                    {
                        cache[m] = ov;
                    }
                    return ov;
                }
                foreach (var m in pick)
                {
                    var ov = await OverviewOf(m);
                    if (ov == null)
                    {
                        continue;
                    }
                    var prev = withOrder.Contains(m.AddDays(-7)) ? await OverviewOf(m.AddDays(-7)) : null;
                    var item = new OrderWeekListItemModel
                    {
                        WeekStart = m, WeekNo = ISOWeek.GetWeekOfYear(m), IsPast = ov.IsPast, IsCurrent = m == current, IsNext = m == next,
                        WeekState = ov.WeekState, WeekStateName = ov.WeekStateName,
                        PointCount = ov.PointCount, ConfirmedPoints = ov.ConfirmedPoints, EditPoints = ov.EditPoints, WaitPoints = ov.WaitPoints,
                        UnsentPoints = ov.UnsentPoints, NewPoints = ov.NewPoints, SentPoints = ov.SentPoints, TotalWeek = ov.TotalWeek,
                        PrevTotal = prev is { TotalWeek: > 0 } ? prev.TotalWeek : null,
                        DeliveredTotal = ov.DeliveredTotal, WeekAmount = ov.WeekAmount, ExtraTotal = ov.ExtraTotal,
                        PendingChangeCount = ov.ListCustomer.SelectMany(c => c.ListPoint).SelectMany(p => p.ListCell).Count(c => c.PendingQuantity != null),
                        CreatedAt = ov.CreatedAt, CreatedByName = ov.CreatedByName, CreatedBySystem = ov.CreatedBySystem,
                        UpdatedAt = ov.UpdatedAt, UpdatedByName = ov.UpdatedByName, EditorCount = ov.EditorCount,
                        WeekLockAt = ov.WeekLockAt, ClosedAt = ov.ClosedAt, AutoConfirmed = ov.AutoConfirmed, ShownTotal = ov.ShownTotal,
                    };
                    if (boardFor != null)
                    {
                        item.Overview = ov;
                        item.Board = boardFor(m) ? await GetWeekBoardAsync(m, ov, false) : null;
                    }
                    item.ListPoint = ov.ListCustomer.SelectMany(cu => cu.ListPoint.Select(p => new OrderWeekListPointModel { CustomerId = cu.CustomerId, CustomerName = cu.CustomerName, CustomerCode = cu.CustomerCode, LocationName = p.LocationName, Total = p.TotalWeek })).ToList();
                    item.ChangePct = item.PrevTotal is > 0 ? Math.Round((item.TotalWeek - item.PrevTotal.Value) / item.PrevTotal.Value * 100m, 1) : null;
                    if (q.Length > 0 && !DateHit(m))
                    {
                        var parts = ov.ListCustomer.Select(c => (Customer: c, Points: c.ListPoint.Where(p => hitCustomers!.Contains(c.CustomerId) || hitLocations!.ContainsKey(p.DeliveryLocationId)).ToList()))
                            .Where(x => x.Points.Count > 0).ToList();
                        if (parts.Count > 0)
                        {
                            decimal qty = parts.Sum(x => x.Points.Sum(p => p.TotalWeek));
                            string label = parts.Count == 1 ? parts[0].Customer.CustomerName ?? parts[0].Customer.CustomerCode ?? string.Empty : $"{parts.Count} khách";
                            item.MatchText = $"{label} · {parts.Sum(x => x.Points.Count)} điểm · {qty.ToString("#,##0", CultureInfo.GetCultureInfo("vi-VN"))} suất";
                        }
                    }
                    result.ListData.Add(item);
                }
                return Result<OrderWeekListModel>.Success(result, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeeks: ", ex.ToString()));
                throw;
            }
        }
    }
}
