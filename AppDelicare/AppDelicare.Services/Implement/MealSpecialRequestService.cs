using System.Globalization;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// DLM-6 (D-230 k → t): yêu cầu riêng theo tuần của khách (đổi định lượng / đổi menu). Chỉ yêu cầu <b>đã duyệt</b> được tính vào nguyên liệu, kế hoạch nấu, chia suất
    /// (<see cref="SpecialPortions"/>); chờ duyệt, không duyệt, hết hạn, đã bỏ → theo chuẩn. Số suất không bao giờ đổi vì yêu cầu định lượng.
    /// Sửa = gửi dòng mới cùng (điểm giao, ngày, bữa, món): dòng chờ duyệt cũ đóng ngay, dòng đã duyệt cũ còn hiệu lực tới khi dòng mới được duyệt.
    /// </summary>
    public partial class MealSpecialRequestService(IUnitOfWork unitOfWork, IClock clock, ICurrentActor currentActor, IRecipeService recipeService, IOptions<BusinessRulesOptions> rules
        , IServiceProvider services) : IMealSpecialRequestService
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IClock _clock = clock;
        private readonly ICurrentActor _currentActor = currentActor;
        private readonly IRecipeService _recipeService = recipeService;
        private readonly BusinessRulesOptions _rules = rules.Value;
        private readonly IServiceProvider _services = services;

        private const int MaxItems = 3000;
        private static readonly string[] OrderStatuses = [OrderStatus.Draft, OrderStatus.Submitted, OrderStatus.Confirmed, OrderStatus.Locked, OrderStatus.InProduction, OrderStatus.Delivered, OrderStatus.Reconciled];
        private static readonly string[] PurchasedStatuses = [PurchaseOrderStatus.Approved, PurchaseOrderStatus.Sent, PurchaseOrderStatus.PartiallyReceived, PurchaseOrderStatus.Received];
        private static readonly string[] ShownStatuses = [MealSpecialRequestStatus.Pending, MealSpecialRequestStatus.Approved, MealSpecialRequestStatus.Rejected, MealSpecialRequestStatus.Expired];

        private static string Meal(string? s) => (s ?? string.Empty).Trim().ToUpperInvariant();
        private static string Day(DateTime d) => d.ToString("dd/MM", CultureInfo.InvariantCulture);

        /// <summary>D-230 (p): hạn gửi và duyệt = giờ chốt đơn (20:00) hôm trước ngày giao.</summary>
        private DateTime DeadlineOf(DateTime mealDate) => mealDate.Date.AddDays(-1).AddHours(_rules.OrderCutoffHourPreviousDay);

        private IMealMenuChangeExecutor? MenuExecutor => _services.GetService<IMealMenuChangeExecutor>();

        // ------------------------------------------------------------------ dữ liệu một ngày

        /// <summary>Suất, món, giá của một ngày – nạp một lần, không truy vấn theo điểm giao.</summary>
        private sealed class DayData
        {
            public required SpecialKeyed Demands { get; init; }
            public required ILookup<(Guid Customer, Guid? Location, string Meal), OrderLine> Lines { get; init; }
            public required HashSet<Guid> ReleasedDishes { get; init; }
            public required Dictionary<Guid, decimal> Sizes { get; init; }
            public bool Purchased { get; init; }
        }

        private sealed class SpecialKeyed(IEnumerable<((Guid Customer, Guid? Location, string Meal) Key, ProductionRules.DishDemand Demand)> rows)
        {
            private readonly ILookup<(Guid, Guid?, string), ProductionRules.DishDemand> _map = rows.ToLookup(r => r.Key, r => r.Demand);
            public IEnumerable<ProductionRules.DishDemand> Of(Guid customer, Guid? location, string meal) => _map[(customer, location, meal)];
        }

        private async Task<Dictionary<DateTime, DayData>> LoadDaysAsync(DatabaseContext db, IEnumerable<DateTime> dates)
        {
            var result = new Dictionary<DateTime, DayData>();
            foreach (DateTime day in dates.Select(d => d.Date).Distinct().OrderBy(d => d))
            {
                DateTime next = day.AddDays(1), before = day.AddDays(-1);
                var (demands, orders, _, _, lines, _) = await ProductionRules.DishDemandsFullAsync(db, day, OrderStatuses, _rules);
                var owner = orders.ToDictionary(o => o.Id, o => (o.CustomerId, o.DeliveryLocationId));
                var released = await (from p in db.ProductionPlan.AsNoTracking()
                                      join o in db.ProductionOrder.AsNoTracking() on p.Id equals o.ProductionPlanId
                                      where !p.IsDeleted && !o.IsDeleted && p.ProductionDate >= day && p.ProductionDate < next && o.Status != ProductionOrderStatus.Cancelled
                                      select o.DishId).Distinct().ToListAsync();
                result[day] = new DayData
                {
                    Demands = new SpecialKeyed(demands.Select(d => ((owner[d.OrderId].CustomerId, owner[d.OrderId].DeliveryLocationId, Meal(d.MealType)), d))),
                    Lines = lines.ToLookup(l => (owner[l.OrderId].CustomerId, owner[l.OrderId].DeliveryLocationId, Meal(l.MealType))),
                    ReleasedDishes = [.. released],
                    Sizes = await DishPortionRules.SizesAsync(db, [.. demands.Select(d => d.DishId).Distinct()], day),
                    Purchased = await db.PurchaseOrder.AsNoTracking().AnyAsync(o => !o.IsDeleted && PurchasedStatuses.Contains(o.Status!)
                        && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= before && (o.ExpectedDeliveryDate ?? o.ExpectedDate) < next),
                };
            }
            return result;
        }

        /// <summary>Còn hạn, chưa phát hành kế hoạch nấu? Trả câu lỗi hoặc null.</summary>
        private string? ClosedReason(MealSpecialRequest r, DayData day)
            => _clock.Now >= DeadlineOf(r.MealDate) ? string.Format(ConstantHelper.Message.SpecialRequestLate, Day(r.MealDate), DeadlineOf(r.MealDate).ToString("HH:mm dd/MM", CultureInfo.InvariantCulture))
                : r.RequestType == MealSpecialRequestType.Menu ? day.ReleasedDishes.Count != 0 ? string.Format(ConstantHelper.Message.SpecialRequestReleased, Day(r.MealDate)) : null
                : r.DishId is { } dish && day.ReleasedDishes.Contains(dish) ? string.Format(ConstantHelper.Message.SpecialRequestReleased, Day(r.MealDate)) : null;

        // ------------------------------------------------------------------ gửi

        private async Task<(List<MealSpecialRequest> Rows, Dictionary<DateTime, DayData> Days, string? Error)> BuildAsync(MealSpecialRequestCreateRequest request, bool needReason)
        {
            (List<MealSpecialRequest>, Dictionary<DateTime, DayData>, string?) Fail(string m) => ([], [], m);
            string type = Meal(request.RequestType);
            // YCD-1 (sửa phần DLM, ghi PROGRESS): đổi định lượng theo công tắc định lượng (D-230 h); đổi menu theo công tắc Kế hoạch tuần (D-230 cuối) –
            // lên thật với định lượng còn tắt thì đổi menu vẫn phải qua Tổng giám đốc.
            if (type == MealSpecialRequestType.Menu ? !_rules.WeekPlan.Enabled : !_rules.DishPortion.Enabled)
            {
                return Fail(type == MealSpecialRequestType.Menu ? ConstantHelper.Message.SpecialRequestMenuOff : ConstantHelper.Message.DishPortionOff);
            }
            string reason = (request.Reason ?? string.Empty).Trim();
            if (type is not (MealSpecialRequestType.Portion or MealSpecialRequestType.Menu))
            {
                return Fail(ConstantHelper.Message.SpecialRequestType);
            }
            if (needReason && reason.Length == 0)
            {
                return Fail(ConstantHelper.Message.SpecialRequestReason);
            }
            if (reason.Length > 500)
            {
                return Fail(ConstantHelper.Message.SpecialRequestReasonLong);
            }
            if (request.ListItem.Count is 0 or > MaxItems)
            {
                return Fail(ConstantHelper.Message.SpecialRequestEmpty);
            }
            DateTime monday = MenuWeekLock.MondayOf(request.ListItem[0].MealDate);
            if (request.ListItem.Any(i => MenuWeekLock.MondayOf(i.MealDate) != monday))
            {
                return Fail(ConstantHelper.Message.SpecialRequestOneWeek);
            }
            var executor = type == MealSpecialRequestType.Menu ? MenuExecutor : null;
            if (type == MealSpecialRequestType.Menu && executor == null)
            {
                return Fail(ConstantHelper.Message.SpecialRequestMenuOff);
            }
            var db = _unitOfWork.DbContext;
            var locations = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => l.CustomerId == request.CustomerId && !l.IsDeleted).ToDictionaryAsync(l => l.Id, l => l.Name ?? l.Code);
            if (!await db.Customer.AsNoTracking().AnyAsync(c => c.Id == request.CustomerId && !c.IsDeleted) || request.ListItem.Any(i => i.DeliveryLocationId is { } l && !locations.ContainsKey(l)))
            {
                return Fail(ConstantHelper.Message.SpecialRequestLocation);
            }
            var dishIds = request.ListItem.Where(i => i.DishId != null).Select(i => i.DishId!.Value).Distinct().ToList();
            var dishes = await (from d in db.Dish.AsNoTracking()
                                join c in db.DishCategory.AsNoTracking() on d.DishCategoryId equals c.Id into cc
                                from c in cc.DefaultIfEmpty()
                                where dishIds.Contains(d.Id) && !d.IsDeleted
                                select new { d.Id, d.Name, d.DefaultUnitId, d.StandardServingSize, Group = c != null ? c.Name : null }).ToDictionaryAsync(d => d.Id);
            var units = await DishPortionRules.LoadUnitsAsync(db);
            var unitNames = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
            var days = await LoadDaysAsync(db, request.ListItem.Select(i => i.MealDate));
            Guid submission = Guid.NewGuid();
            var rows = new List<MealSpecialRequest>(request.ListItem.Count);
            var seen = new HashSet<(Guid?, DateTime, string, Guid?)>();
            foreach (var i in request.ListItem)
            {
                DateTime date = i.MealDate.Date;
                string meal = Meal(i.MealType);
                string where = $"{(i.DeliveryLocationId is { } lid ? locations[lid] + ", " : string.Empty)}{MenuService.MealName(meal).ToLowerInvariant()} {Day(date)}";
                var row = new MealSpecialRequest
                {
                    Id = Guid.NewGuid(), SubmissionId = submission, RequestType = type, WeekStart = monday, MealDate = date, MealType = meal, CustomerId = request.CustomerId,
                    DeliveryLocationId = i.DeliveryLocationId, Portions = i.Portions, Reason = reason, Status = MealSpecialRequestStatus.Pending,
                };
                if (!seen.Add((i.DeliveryLocationId, date, meal, type == MealSpecialRequestType.Portion ? i.DishId : null)))
                {
                    return Fail(string.Format(ConstantHelper.Message.SpecialRequestDuplicate, where));
                }
                decimal meals = days[date].Lines[(request.CustomerId, i.DeliveryLocationId, meal)].Sum(l => l.Quantity);
                if (meals <= 0)
                {
                    return Fail(string.Format(ConstantHelper.Message.SpecialRequestNoMeals, where));
                }
                if (i.Portions is { } p && (p <= 0 || p != Math.Floor(p) || p > meals))
                {
                    return Fail(string.Format(ConstantHelper.Message.SpecialRequestPortions, where, ProductionRules.NumVi(meals)));
                }
                if (row.Portions >= meals)
                {
                    row.Portions = null; // cả bữa – sau này tăng, giảm suất vẫn áp đủ
                }
                if (type == MealSpecialRequestType.Portion)
                {
                    if (i.DishId is not { } dishId || !dishes.TryGetValue(dishId, out var dish))
                    {
                        return Fail(string.Format(ConstantHelper.Message.NotExist, "Món"));
                    }
                    if (_rules.DishPortion.RequestDishGroups.Length != 0 && dish.Group != null && !_rules.DishPortion.RequestDishGroups.Contains(dish.Group.Trim(), StringComparer.OrdinalIgnoreCase))
                    {
                        return Fail(string.Format(ConstantHelper.Message.SpecialRequestDishGroup, dish.Name));
                    }
                    var demand = days[date].Demands.Of(request.CustomerId, i.DeliveryLocationId, meal).Where(d => d.DishId == dishId).ToList();
                    if (demand.Count == 0)
                    {
                        return Fail(string.Format(ConstantHelper.Message.SpecialRequestDishNotInMeal, dish.Name, where));
                    }
                    bool byPiece = units.IsCount(dish.DefaultUnitId);
                    decimal one = days[date].Sizes.TryGetValue(dishId, out decimal s) ? s : dish.StandardServingSize is > 0 ? dish.StandardServingSize.Value : byPiece ? 1m : 0m;
                    if (one <= 0)
                    {
                        return Fail(string.Format(ConstantHelper.Message.SpecialRequestNoStandard, dish.Name));
                    }
                    decimal standard = DishPortionRules.MealSize(one, byPiece, demand[0].PerMeal);
                    string unit = byPiece ? unitNames.GetValueOrDefault(dish.DefaultUnitId!.Value) ?? "cái" : "g";
                    decimal min = byPiece ? Math.Max(1m, Math.Ceiling(standard * _rules.DishPortion.MinPct / 100m)) : standard * _rules.DishPortion.MinPct / 100m;
                    decimal max = byPiece ? Math.Max(standard + 1m, Math.Floor(standard * _rules.DishPortion.MaxPct / 100m)) : standard * _rules.DishPortion.MaxPct / 100m;
                    if (i.RequestedSize is not { } size || size < min || size > max)
                    {
                        return Fail(string.Format(ConstantHelper.Message.SpecialRequestRange, dish.Name, DishPortionRules.Text(min, unit), DishPortionRules.Text(max, unit)));
                    }
                    if (byPiece && size != Math.Floor(size))
                    {
                        return Fail(string.Format(ConstantHelper.Message.DishPortionPieceInteger, unit.ToLowerInvariant()));
                    }
                    if (size == standard)
                    {
                        return Fail(string.Format(ConstantHelper.Message.SpecialRequestSame, dish.Name, where));
                    }
                    (row.DishId, row.StandardSize, row.RequestedSize, row.UnitId) = (dishId, standard, size, dish.DefaultUnitId);
                }
                else
                {
                    (row.TargetMenuId, row.TargetOptionNo) = (i.TargetMenuId, i.TargetOptionNo);
                    if (await executor!.ValidateAsync(row) is { } invalid)
                    {
                        return Fail(invalid);
                    }
                }
                if (ClosedReason(row, days[date]) is { } closed)
                {
                    return Fail(closed);
                }
                rows.Add(row);
            }
            return (rows, days, null);
        }

        public async Task<IResult<MealSpecialRequestCardModel>> Preview(MealSpecialRequestCreateRequest request)
        {
            try
            {
                var (rows, days, error) = await BuildAsync(request, needReason: false);
                return error != null ? Result<MealSpecialRequestCardModel>.Fail(error)
                    : Result<MealSpecialRequestCardModel>.Success((await CardsAsync(rows, days)).Single(), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Preview: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<MealSpecialRequestResultModel>> Submit(MealSpecialRequestCreateRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                _currentActor.RequireActor();
                await LockAsync(request.CustomerId);
                var (rows, _, error) = await BuildAsync(request, needReason: true);
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MealSpecialRequestResultModel>.Fail(error);
                }
                // Sửa = gửi lại: dòng chờ duyệt cũ cùng chỗ đóng lại, không chờ hai số cho một món.
                foreach (var old in await SameSlotAsync(rows, [MealSpecialRequestStatus.Pending]))
                {
                    old.Status = MealSpecialRequestStatus.Superseded;
                    _unitOfWork.MealSpecialRequestRepository.Update(old);
                }
                await _unitOfWork.MealSpecialRequestRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                foreach (var row in rows)
                {
                    _unitOfWork.MealSpecialRequestRepository.Add(row);
                }
                await _unitOfWork.MealSpecialRequestRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                _unitOfWork.CommitTransaction();
                await NotifySubmittedAsync(rows);
                return Result<MealSpecialRequestResultModel>.Success(new() { SubmissionId = rows[0].SubmissionId, Count = rows.Count }, ConstantHelper.Message.SpecialRequestSent);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Submit: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>Hai người gửi / quyết cùng khách chạy lần lượt (người sau đọc lại trạng thái mới).</summary>
        private Task LockAsync(Guid customerId) => DbLocks.DocumentAsync(_unitOfWork.DbContext, nameof(MealSpecialRequest), customerId);

        private async Task<List<MealSpecialRequest>> SameSlotAsync(IReadOnlyCollection<MealSpecialRequest> rows, string[] statuses)
        {
            var customers = rows.Select(r => r.CustomerId).Distinct().ToList();
            var weeks = rows.Select(r => r.WeekStart).Distinct().ToList();
            var keys = rows.Select(Slot).ToHashSet();
            var ids = rows.Select(r => r.Id).ToHashSet();
            return [.. (await _unitOfWork.MealSpecialRequestRepository.GetAll().Where(r => !r.IsDeleted && customers.Contains(r.CustomerId) && weeks.Contains(r.WeekStart) && statuses.Contains(r.Status!)).ToListAsync())
                .Where(r => !ids.Contains(r.Id) && keys.Contains(Slot(r)))];

            static (string?, Guid, Guid?, DateTime, string, Guid?) Slot(MealSpecialRequest r) => (r.RequestType, r.CustomerId, r.DeliveryLocationId, r.MealDate.Date, Meal(r.MealType), r.DishId);
        }

        // ------------------------------------------------------------------ quyết, bỏ, hoàn tác, hết hạn

        public Task<IResult<MealSpecialRequestResultModel>> Decide(MealSpecialRequestActionRequest request)
            => !request.Approve && string.IsNullOrWhiteSpace(request.Note)
                ? Task.FromResult<IResult<MealSpecialRequestResultModel>>(Result<MealSpecialRequestResultModel>.Fail(ConstantHelper.Message.SpecialRequestAnswer))
                : RunAsync(request, "Decide", async (r, day) =>
                {
                    if (r.Status != MealSpecialRequestStatus.Pending)
                    {
                        return string.Format(ConstantHelper.Message.SpecialRequestDone, MealSpecialRequestStatus.Label(r.Status));
                    }
                    if (request.Approve)
                    {
                        if (ClosedReason(r, day) is { } closed)
                        {
                            return closed;
                        }
                        if (Gone(r, day) is { } gone)
                        {
                            return gone;
                        }
                        if (r.RequestType == MealSpecialRequestType.Menu)
                        {
                            string? failed = MenuExecutor is { } executor ? await executor.ApplyAsync(r) : ConstantHelper.Message.SpecialRequestMenuOff;
                            if (failed != null)
                            {
                                return failed;
                            }
                        }
                        foreach (var old in await SameSlotAsync([r], [MealSpecialRequestStatus.Approved]))
                        {
                            old.Status = MealSpecialRequestStatus.Superseded;
                            _unitOfWork.MealSpecialRequestRepository.Update(old);
                        }
                    }
                    r.Status = request.Approve ? MealSpecialRequestStatus.Approved : MealSpecialRequestStatus.Rejected;
                    (r.DecidedBy, r.DecidedAt, r.DecisionNote) = (_currentActor.RequireActor().UserId, _clock.Now, Note(request.Note));
                    return null;
                }, request.Approve ? ConstantHelper.Message.SpecialRequestApproved : ConstantHelper.Message.SpecialRequestRejected, NotifyDecidedAsync);

        public Task<IResult<MealSpecialRequestResultModel>> Withdraw(MealSpecialRequestActionRequest request) => RunAsync(request, "Withdraw", async (r, day) =>
        {
            if (r.Status is not (MealSpecialRequestStatus.Pending or MealSpecialRequestStatus.Approved))
            {
                return string.Format(ConstantHelper.Message.SpecialRequestDone, MealSpecialRequestStatus.Label(r.Status));
            }
            // Bỏ yêu cầu đã duyệt = về chuẩn: chỉ khi chưa tới hạn và ngày chưa phát hành kế hoạch nấu.
            if (r.Status == MealSpecialRequestStatus.Approved && (ClosedReason(r, day) ?? await RevertMenuAsync(r)) is { } blocked)
            {
                return blocked;
            }
            r.Status = MealSpecialRequestStatus.Withdrawn;
            r.DecisionNote = Note(request.Note) ?? r.DecisionNote;
            return null;
        }, ConstantHelper.Message.SpecialRequestWithdrawn);

        public Task<IResult<MealSpecialRequestResultModel>> Undo(MealSpecialRequestActionRequest request) => RunAsync(request, "Undo", async (r, day) =>
        {
            if (r.Status is not (MealSpecialRequestStatus.Approved or MealSpecialRequestStatus.Rejected))
            {
                return string.Format(ConstantHelper.Message.SpecialRequestDone, MealSpecialRequestStatus.Label(r.Status));
            }
            if (ClosedReason(r, day) is { } closed)
            {
                return closed;
            }
            if ((await SameSlotAsync([r], [MealSpecialRequestStatus.Pending])).Count != 0)
            {
                return ConstantHelper.Message.SpecialRequestNewer;
            }
            if (r.Status == MealSpecialRequestStatus.Approved && await RevertMenuAsync(r) is { } failed)
            {
                return failed;
            }
            (r.Status, r.DecidedBy, r.DecidedAt, r.DecisionNote) = (MealSpecialRequestStatus.Pending, null, null, null);
            return null;
        }, ConstantHelper.Message.SpecialRequestUndone);

        private async Task<string?> RevertMenuAsync(MealSpecialRequest r)
            => r.RequestType != MealSpecialRequestType.Menu ? null : MenuExecutor is { } executor ? await executor.RevertAsync(r) : ConstantHelper.Message.SpecialRequestMenuOff;

        private static string? Note(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim().Length > 1000 ? note.Trim()[..1000] : note.Trim();

        /// <summary>Món không còn trong bữa của khách (đã đổi món) hoặc bữa không còn suất.</summary>
        private static string? Gone(MealSpecialRequest r, DayData day)
            => day.Lines[(r.CustomerId, r.DeliveryLocationId, Meal(r.MealType))].Sum(l => l.Quantity) <= 0 ? string.Format(ConstantHelper.Message.SpecialRequestNoMeals, MenuService.MealName(r.MealType).ToLowerInvariant() + " " + Day(r.MealDate))
                : r.RequestType == MealSpecialRequestType.Portion && !day.Demands.Of(r.CustomerId, r.DeliveryLocationId, Meal(r.MealType)).Any(d => d.DishId == r.DishId) ? ConstantHelper.Message.SpecialRequestDishGone
                : null;

        /// <summary>Khuôn chung: khóa theo khách, đọc lại, làm từng dòng, dòng không làm được thì bỏ qua kèm lý do; không dòng nào được → báo lỗi, không ghi.</summary>
        private async Task<IResult<MealSpecialRequestResultModel>> RunAsync(MealSpecialRequestActionRequest request, string action, Func<MealSpecialRequest, DayData, Task<string?>> work, string done,
            Func<List<MealSpecialRequest>, Task>? after = null)
        {
            if (!_rules.DishPortion.Enabled && !_rules.WeekPlan.Enabled)
            {
                return Result<MealSpecialRequestResultModel>.Fail(ConstantHelper.Message.DishPortionOff);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                _currentActor.RequireActor();
                var db = _unitOfWork.DbContext;
                var ids = request.ListId.Distinct().ToList();
                var wanted = db.MealSpecialRequest.Where(r => !r.IsDeleted && (ids.Contains(r.Id) || (request.SubmissionId != null && r.SubmissionId == request.SubmissionId)));
                foreach (Guid customer in await wanted.AsNoTracking().Select(r => r.CustomerId).Distinct().OrderBy(c => c).ToListAsync())
                {
                    await LockAsync(customer);
                }
                var rows = await wanted.OrderBy(r => r.MealDate).ToListAsync();
                if (rows.Count == 0)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MealSpecialRequestResultModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var days = await LoadDaysAsync(db, rows.Select(r => r.MealDate));
                var result = new MealSpecialRequestResultModel { SubmissionId = request.SubmissionId };
                var changed = new List<MealSpecialRequest>();
                foreach (var r in rows)
                {
                    if (!TypeOn(r.RequestType))
                    {
                        result.ListSkipped.Add(r.RequestType == MealSpecialRequestType.Menu ? ConstantHelper.Message.SpecialRequestMenuOff : ConstantHelper.Message.DishPortionOff);
                        continue;
                    }
                    if (await work(r, days[r.MealDate.Date]) is { } skipped)
                    {
                        result.ListSkipped.Add(skipped);
                        continue;
                    }
                    _unitOfWork.MealSpecialRequestRepository.Update(r);
                    result.Count++;
                    changed.Add(r);
                }
                result.ListSkipped = [.. result.ListSkipped.Distinct()];
                if (result.Count == 0)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MealSpecialRequestResultModel>.Fail(string.Join(". ", result.ListSkipped));
                }
                await _unitOfWork.MealSpecialRequestRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                if (after != null)
                {
                    await after(changed);
                }
                return Result<MealSpecialRequestResultModel>.Success(result, done);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ", action, ": ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        private bool TypeOn(string? type) => type == MealSpecialRequestType.Menu ? _rules.WeekPlan.Enabled : _rules.DishPortion.Enabled;

        public async Task<List<MealSpecialRequest>> ExpireAsync()
        {
            if (!_rules.DishPortion.Enabled && !_rules.WeekPlan.Enabled)
            {
                return [];
            }
            // Hạn của ngày D = 20:00 ngày D − 1 → quá hạn khi D ≤ ngày của (bây giờ − 20 giờ) + 1.
            DateTime last = _clock.Now.AddHours(-_rules.OrderCutoffHourPreviousDay).Date.AddDays(1);
            var rows = await _unitOfWork.MealSpecialRequestRepository.GetAll().Where(r => !r.IsDeleted && r.Status == MealSpecialRequestStatus.Pending && r.MealDate <= last).ToListAsync();
            if (rows.Count == 0)
            {
                return rows;
            }
            foreach (var r in rows)
            {
                (r.Status, r.DecidedBy, r.DecidedAt, r.DecisionNote) = (MealSpecialRequestStatus.Expired, null, _clock.Now, ConstantHelper.Message.SpecialRequestExpired);
                _unitOfWork.MealSpecialRequestRepository.Update(r);
            }
            await _unitOfWork.MealSpecialRequestRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            return rows;
        }

        // ------------------------------------------------------------------ đọc

        public async Task<IResults<MealSpecialRequestCardModel>> GetList(MealSpecialRequestSearchRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime monday = MenuWeekLock.MondayOf(request.WeekStart ?? _clock.Today);
                string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim().ToUpperInvariant();
                // YCD-3 (D-230 n): hộp Phê duyệt của Tổng giám đốc – không gửi tuần + hỏi Chờ duyệt / Đã quyết → mọi tuần từ tuần này trở đi.
                bool allWeeks = request.WeekStart == null && status != null;
                var rows = await db.MealSpecialRequest.AsNoTracking().Where(r => !r.IsDeleted && (allWeeks ? r.WeekStart >= monday : r.WeekStart == monday)
                    && (request.CustomerId == null || r.CustomerId == request.CustomerId) && (status == null ? ShownStatuses.Contains(r.Status!) : r.Status == status)).ToListAsync();
                var cards = rows.Count == 0 ? [] : await CardsAsync(rows, await LoadDaysAsync(db, rows.Select(r => r.MealDate)));
                return new Results<MealSpecialRequestCardModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = cards, TotalRecords = cards.Count };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetList: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Chi phí nguyên liệu thêm của MỘT suất theo từng yêu cầu định lượng – mỗi (món, ngày) tính công thức một lần.</summary>
        private async Task<Dictionary<MealSpecialRequest, decimal>> ExtraPerMealAsync(List<MealSpecialRequest> portionRows, Dictionary<DateTime, DayData> days)
        {
            decimal PerMeal(MealSpecialRequest r) => days[r.MealDate.Date].Demands.Of(r.CustomerId, r.DeliveryLocationId, Meal(r.MealType)).Where(d => d.DishId == r.DishId).Select(d => d.PerMeal > 0 ? d.PerMeal : 1m).FirstOrDefault(1m);
            var result = new Dictionary<MealSpecialRequest, decimal>();
            foreach (var g in portionRows.GroupBy(r => (Dish: r.DishId!.Value, Date: r.MealDate.Date)))
            {
                var sizes = g.Select(r => (PerMeal(r), r.RequestedSize, r.StandardSize)).Distinct().ToList();
                var cost = await _recipeService.PortionCostsAsync(g.Key.Dish, g.Key.Date, sizes);
                foreach (var r in g)
                {
                    int i = sizes.IndexOf((PerMeal(r), r.RequestedSize, r.StandardSize));
                    result[r] = cost is { } c ? (c.Costs[i] - c.Standard) * sizes[i].Item1 : 0m;
                }
            }
            return result;
        }

        /// <param name="pending">true = yêu cầu còn chờ duyệt (bước 3 hiện FC "nếu được duyệt"); mặc định = đã duyệt.</param>
        public async Task<List<SpecialPortionPartModel>> ApprovedPortionsAsync(DateTime monday, bool pending = false)
        {
            string status = pending ? MealSpecialRequestStatus.Pending : MealSpecialRequestStatus.Approved;
            if (!_rules.DishPortion.Enabled)
            {
                return [];
            }
            var db = _unitOfWork.DbContext;
            var rows = await db.MealSpecialRequest.AsNoTracking().Where(r => !r.IsDeleted && r.WeekStart == monday && r.Status == status
                && r.RequestType == MealSpecialRequestType.Portion && r.DishId != null && r.RequestedSize != null).ToListAsync();
            if (rows.Count == 0)
            {
                return [];
            }
            var days = await LoadDaysAsync(db, rows.Select(r => r.MealDate));
            rows = [.. rows.Where(r => Gone(r, days[r.MealDate.Date]) == null)];
            var extra = await ExtraPerMealAsync(rows, days);
            var ids = rows.Select(r => r.DishId!.Value).Distinct().ToList();
            var names = await db.Dish.AsNoTracking().Where(d => ids.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
            var units = await DishPortionRules.LoadUnitsAsync(db);
            var unitNames = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
            string Unit(Guid? id) => units.IsCount(id) && id is { } u ? unitNames.GetValueOrDefault(u) ?? "cái" : "g";
            return [.. rows.Select(r => new SpecialPortionPartModel
            {
                CustomerId = r.CustomerId, DeliveryLocationId = r.DeliveryLocationId, MealDate = r.MealDate.Date, MealType = Meal(r.MealType), DishId = r.DishId!.Value, DishName = names.GetValueOrDefault(r.DishId!.Value),
                Portions = r.Portions, ExtraPerMeal = extra.GetValueOrDefault(r), StandardText = r.StandardSize is { } s ? DishPortionRules.Text(s, Unit(r.UnitId)) : null, SizeText = DishPortionRules.Text(r.RequestedSize!.Value, Unit(r.UnitId)),
            })];
        }

        private async Task<List<MealSpecialRequestCardModel>> CardsAsync(List<MealSpecialRequest> rows, Dictionary<DateTime, DayData> days)
        {
            var db = _unitOfWork.DbContext;
            var customerIds = rows.Select(r => r.CustomerId).Distinct().ToList();
            var locationIds = rows.Where(r => r.DeliveryLocationId != null).Select(r => r.DeliveryLocationId!.Value).Distinct().ToList();
            var userIds = rows.Where(r => r.CreatedBy != null).Select(r => r.CreatedBy!.Value).Distinct().ToList();
            var customers = await db.Customer.AsNoTracking().Where(c => customerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.DisplayName ?? c.Name);
            var locations = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => locationIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.Name ?? l.Code);
            var users = await (from u in db.User.AsNoTracking()
                               join p in db.Person.AsNoTracking() on u.PersonId equals p.Id into pp
                               from p in pp.DefaultIfEmpty()
                               where userIds.Contains(u.Id)
                               select new { u.Id, Name = p != null ? p.FullName : u.UserName }).ToDictionaryAsync(u => u.Id, u => u.Name);
            var unitNames = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);

            // Chi phí 1 phần món theo từng cỡ – mỗi (món, ngày) tính một lần.
            var cells = rows.ToDictionary(r => r, r => days[r.MealDate.Date].Demands.Of(r.CustomerId, r.DeliveryLocationId, Meal(r.MealType)).ToList());
            var portionRows = rows.Where(r => r.RequestType == MealSpecialRequestType.Portion && r.DishId != null && r.RequestedSize != null).ToList();
            var extraPerMeal = await ExtraPerMealAsync(portionRows, days);
            var dishIds = rows.Where(r => r.DishId != null).Select(r => r.DishId!.Value).Concat(cells.Values.SelectMany(c => c.Select(d => d.DishId))).Distinct().ToList();
            var dishes = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).Select(d => new { d.Id, d.Name, d.StandardCost }).ToDictionaryAsync(d => d.Id);
            // KHT-FIX-3 (D-232 n): giá thành đúng ngày ăn như bước 3, bước 4; yêu cầu đổi menu có chi phí thêm theo hai menu.
            var dishCosts = await DishCosts.LoadAsync(db, dishIds, rows.Min(r => r.MealDate), rows.Max(r => r.MealDate));
            var swaps = await MenuSwapsAsync(db, [.. rows.Where(r => r.RequestType == MealSpecialRequestType.Menu)], days);

            // Số tuần xin liên tiếp (kể cả tuần này): dòng đã bỏ / đã thay không tính.
            var history = (await db.MealSpecialRequest.AsNoTracking().Where(r => !r.IsDeleted && customerIds.Contains(r.CustomerId) && ShownStatuses.Contains(r.Status!))
                .Select(r => new { r.CustomerId, r.WeekStart }).Distinct().ToListAsync()).ToLookup(r => r.CustomerId, r => r.WeekStart.Date);

            decimal MealsOf(MealSpecialRequest r)
            {
                decimal all = days[r.MealDate.Date].Lines[(r.CustomerId, r.DeliveryLocationId, Meal(r.MealType))].Sum(l => l.Quantity);
                return r.Portions is { } p ? Math.Min(p, all) : all;
            }
            decimal ExtraOf(MealSpecialRequest r) => swaps.TryGetValue(r, out var swap) ? swap.Extra
                : r.RequestType != MealSpecialRequestType.Portion || r.RequestedSize == null || Gone(r, days[r.MealDate.Date]) != null ? 0m
                : MealsOf(r) * extraPerMeal.GetValueOrDefault(r);
            string? CostMissingOf(MealSpecialRequest r) => swaps.GetValueOrDefault(r)?.Missing;

            var cards = new List<MealSpecialRequestCardModel>();
            foreach (var g in rows.GroupBy(r => (r.CustomerId, r.WeekStart, r.Status)))
            {
                var first = g.OrderBy(r => r.CreatedDate).First();
                var weeks = history[g.Key.CustomerId].ToHashSet();
                int streak = 1;
                while (weeks.Contains(g.Key.WeekStart.Date.AddDays(-7 * streak)))
                {
                    streak++;
                }
                decimal revenue = 0m, cost = 0m, meals = 0m;
                foreach (var cell in g.GroupBy(r => (r.DeliveryLocationId, Date: r.MealDate.Date, Meal: Meal(r.MealType))))
                {
                    var cellLines = days[cell.Key.Date].Lines[(g.Key.CustomerId, cell.Key.DeliveryLocationId, cell.Key.Meal)].ToList();
                    revenue += cellLines.Sum(l => l.Quantity * (l.UnitPrice ?? 0m));
                    cost += cells[cell.First()].Sum(d => d.Quantity * (dishCosts.On(d.DishId, cell.Key.Date, dishes.GetValueOrDefault(d.DishId)?.StandardCost) ?? 0m));
                    meals += cell.Max(MealsOf);
                }
                decimal extra = Math.Round(g.Sum(ExtraOf), 0);
                // Đổi menu đã duyệt đã nằm trong đơn → số "trước" phải trừ phần đó ra.
                decimal applied = g.Key.Status == MealSpecialRequestStatus.Approved ? g.Where(swaps.ContainsKey).Sum(ExtraOf) : 0m;
                bool noFc = g.Any(r => swaps.GetValueOrDefault(r)?.NoFc == true);
                decimal? Fc(decimal value) => revenue > 0 && !noFc ? Math.Round(value / revenue * 100m, 1) : null;
                var card = new MealSpecialRequestCardModel
                {
                    CustomerId = g.Key.CustomerId, CustomerName = customers.GetValueOrDefault(g.Key.CustomerId), WeekStart = g.Key.WeekStart, Status = g.Key.Status, StatusLabel = MealSpecialRequestStatus.Label(g.Key.Status),
                    SentBy = first.CreatedBy, SentByName = first.CreatedBy is { } by ? users.GetValueOrDefault(by) : null, SentAt = first.CreatedDate == default ? null : first.CreatedDate,
                    Deadline = DeadlineOf(g.Min(r => r.MealDate)), WeeksInRow = streak, Meals = meals, ExtraCost = extra,
                    CostMissing = g.Any(r => CostMissingOf(r) != null), FcBefore = Fc(cost - applied), FcAfter = Fc(cost - applied + extra),
                    ListPurchasedDate = [.. g.Select(r => r.MealDate.Date).Distinct().Where(d => days[d].Purchased).OrderBy(d => d)], ListRequestId = [.. g.Select(r => r.Id)],
                };
                card.FcOver = card.FcAfter > _rules.Menu.FcWarnPct;
                foreach (var l in g.GroupBy(r => (r.RequestType, Meal: Meal(r.MealType), r.DishId, r.StandardSize, r.RequestedSize, r.UnitId, r.TargetMenuId, r.TargetOptionNo, r.Portions, r.Reason, r.DecisionNote))
                    .OrderBy(l => l.Min(r => r.MealDate)).ThenBy(l => l.Key.Meal))
                {
                    card.ListLine.Add(new MealSpecialRequestLineModel
                    {
                        RequestType = l.Key.RequestType, RequestTypeLabel = MealSpecialRequestType.Label(l.Key.RequestType), MealType = l.Key.Meal, MealName = MenuService.MealName(l.Key.Meal),
                        DishId = l.Key.DishId, DishName = l.Key.DishId is { } d ? dishes.GetValueOrDefault(d)?.Name : null, StandardSize = l.Key.StandardSize, RequestedSize = l.Key.RequestedSize,
                        UnitName = l.Key.RequestType != MealSpecialRequestType.Portion ? null : l.Key.UnitId is { } u && !(unitNames.GetValueOrDefault(u) ?? string.Empty).StartsWith("Gam", StringComparison.OrdinalIgnoreCase) ? unitNames.GetValueOrDefault(u)?.ToLowerInvariant() : "g",
                        TargetMenuId = l.Key.TargetMenuId, TargetOptionNo = l.Key.TargetOptionNo, Portions = l.Key.Portions, Reason = l.Key.Reason, DecisionNote = l.Key.DecisionNote, DecidedAt = l.Max(r => r.DecidedAt),
                        Meals = l.Sum(MealsOf), ExtraCost = Math.Round(l.Sum(ExtraOf), 0), CostMissing = l.Any(r => CostMissingOf(r) != null), CostMissingText = l.Select(CostMissingOf).FirstOrDefault(t => t != null),
                        TargetMenuName = l.Where(swaps.ContainsKey).Select(r => swaps[r].MenuName).FirstOrDefault(),
                        ListMenuDay = [.. l.Where(swaps.ContainsKey).GroupBy(r => r.MealDate.Date).OrderBy(x => x.Key).Select(x => new MealSpecialRequestMenuDayModel
                        {
                            Date = x.Key, FromDish = string.Join(", ", x.Select(r => swaps[r].FromDish).Where(n => n != null).Distinct()), ToDish = x.Select(r => swaps[r].ToDish).FirstOrDefault(n => n != null),
                        })],
                        Warning = l.Select(r => Gone(r, days[r.MealDate.Date])).FirstOrDefault(w => w != null),
                        ListDate = [.. l.Select(r => r.MealDate.Date).Distinct().OrderBy(x => x)], ListRequestId = [.. l.Select(r => r.Id)],
                        ListLocation = [.. l.Select(r => r.DeliveryLocationId).Distinct().Select(id => new MealSpecialRequestLocationModel { Id = id, Name = id is { } x ? locations.GetValueOrDefault(x) : null }).OrderBy(x => x.Name)],
                    });
                }
                cards.Add(card);
            }
            return [.. cards.OrderBy(c => Array.IndexOf(ShownStatuses, c.Status)).ThenBy(c => c.Deadline).ThenBy(c => c.CustomerName)];
        }
    }
}
