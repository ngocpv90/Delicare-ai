using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// MENU-SET-2 (D-207 c, d): thực đơn tuần = 7 ngày × 4 bữa, mỗi ô = một menu của Danh sách menu (chép món vào MenuLine lựa chọn 1 + SourceMenuId).
    /// Bước tuần ghi bằng dấu dòng trong <c>Menu.Note</c> (không thêm cột): "[Gửi duyệt …]" · "[Rút lại …]" · "[Trả lại …] lý do" · "[Gợi ý …]" · "[Duyệt &amp; công bố …]".
    /// Gửi duyệt → khóa sửa tới khi Rút lại / COO Trả lại; COO Duyệt &amp; công bố một lần bấm (một transaction, giữ kiểm công bố).
    /// </summary>
    public partial class MenuService
    {
        internal const string RecallMark = "[Rút lại ", ReturnMark = "[Trả lại ", SuggestMark = "[Gợi ý ", ApprovePublishMark = "[Duyệt & công bố ";
        /// <summary>Dấu dài trước (ApprovePublishMark bắt đầu bằng ApproveMark).</summary>
        private static readonly string[] AllMarks = [ApprovePublishMark, SubmitMark, RecallMark, ReturnMark, SuggestMark, ApproveMark];

        public const string StateNone = "NONE", StateDraft = "DRAFT", StateSubmitted = "SUBMITTED", StateReturned = "RETURNED",
            StateApproved = "APPROVED", StatePublished = "PUBLISHED", StateExpired = "EXPIRED";

        internal sealed record WeekMark(string Mark, DateTime? At, string? By, string? Text);

        /// <summary>Dòng dấu: "{dấu}dd/MM/yyyy HH:mm[ · người]] nội dung".</summary>
        internal static List<WeekMark> ParseMarks(string? note)
        {
            var list = new List<WeekMark>();
            foreach (string raw in (note ?? string.Empty).Split('\n'))
            {
                string line = raw.Trim();
                string? mark = AllMarks.FirstOrDefault(m => line.StartsWith(m, StringComparison.Ordinal));
                if (mark == null)
                {
                    continue;
                }
                int close = line.IndexOf(']', mark.Length);
                if (close < 0)
                {
                    continue;
                }
                string inner = line[mark.Length..close];
                DateTime? at = inner.Length >= 16 && DateTime.TryParseExact(inner[..16], "dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;
                string by = inner.Length > 16 ? inner[16..].Trim().TrimStart('·').Trim() : string.Empty;
                string rest = line[(close + 1)..].Trim();
                list.Add(new WeekMark(mark, at, by.Length > 0 ? by : null, rest.Length > 0 ? rest : null));
            }
            return list;
        }

        /// <summary>Bước của thực đơn tuần (theo Status + dấu gửi / rút / trả lại gần nhất).</summary>
        internal static string WeekStateOf(Menu? menu)
        {
            if (menu == null)
            {
                return StateNone;
            }
            switch (menu.Status)
            {
                case MenuStatus.Published:
                    return StatePublished;
                case MenuStatus.Approved:
                    return StateApproved;
                case MenuStatus.Expired:
                    return StateExpired;
            }
            var last = ParseMarks(menu.Note).LastOrDefault(m => m.Mark is SubmitMark or RecallMark or ReturnMark);
            return last?.Mark switch { SubmitMark => StateSubmitted, ReturnMark => StateReturned, _ => StateDraft };
        }

        public static string WeekStateLabel(string state) => state switch
        {
            StateDraft => "Nháp", StateSubmitted => "Chờ COO duyệt", StateReturned => "Bị trả lại", StateApproved => "Đã duyệt",
            StatePublished => "Đã công bố", StateExpired => "Hết hiệu lực", _ => "Chưa có thực đơn",
        };

        private static string MarkAction(string mark) => mark switch
        {
            SubmitMark => "Gửi duyệt", RecallMark => "Rút lại để sửa", ReturnMark => "Trả lại", SuggestMark => "Gợi ý cả tuần",
            ApprovePublishMark => "Duyệt & công bố", ApproveMark => "Duyệt", _ => mark.Trim('[', ' '),
        };

        /// <summary>Tên người thao tác cho dòng dấu ("Hệ thống" khi job chạy).</summary>
        private async Task<string?> ActorDisplayAsync()
        {
            var actor = _currentActor.Actor;
            if (actor == null)
            {
                return null;
            }
            if (actor.Type == ActorType.System)
            {
                return "Hệ thống";
            }
            return (await CommonAccess.UserNamesAsync(_unitOfWork.DbContext, [actor.UserId])).GetValueOrDefault(actor.UserId);
        }

        private async Task<string> MarkLineAsync(string mark, string? text)
        {
            string? by = await ActorDisplayAsync();
            return $"{mark}{_clock.Now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}{(by != null ? " · " + by.Replace("[", "(").Replace("]", ")") : string.Empty)}] {text?.Replace('\n', ' ').Trim()}".TrimEnd();
        }

        private static string AppendNote(string? note, string line) => string.IsNullOrWhiteSpace(note) ? line : $"{note}\n{line}";

        // ------------------------------------------------------------------ Đọc: 28 ô + tab Menu thêm / Lịch sử

        private async Task FillWeekSetsAsync(MenuWeekModel model, Menu? menu, List<MenuLine> lines, DateTime monday, Dictionary<string, decimal> prices)
        {
            var db = _unitOfWork.DbContext;
            model.WeekState = WeekStateOf(menu);
            model.WeekStateName = WeekStateLabel(model.WeekState);
            foreach (string m in MenuSetRules.Meals)
            {
                decimal? std = _rules.Menu.StandardPrice(m) is > 0 and var p ? p : null;
                model.ListCap.Add(new MenuWeekMealCapModel
                {
                    MealType = m, MealName = MealName(m), StandardPrice = std, Cap = std is { } s ? Math.Round(s * _rules.Menu.FcWarnPct / 100m, 0) : null,
                    FcPrice = std ?? (prices.TryGetValue(m, out var avg) && avg > 0 ? avg : null),
                });
            }
            if (menu == null)
            {
                model.EmptyCells = MenuSetRules.Meals.Length * 7;
                return;
            }
            var marks = ParseMarks(menu.Note);
            var lastSubmit = marks.LastOrDefault(x => x.Mark == SubmitMark);
            model.SubmittedBy = lastSubmit?.By;
            if (model.WeekState == StateReturned && marks.LastOrDefault(x => x.Mark == ReturnMark) is { } ret)
            {
                model.ReturnedAt = ret.At;
                model.ReturnedBy = ret.By;
                model.ReturnReason = ret.Text;
            }
            model.PublishedAt = marks.LastOrDefault(x => x.Mark == ApprovePublishMark)?.At;
            model.ListHistory = marks.Select(x => new MenuWeekHistoryModel { At = x.At, By = x.By, Action = MarkAction(x.Mark), Note = x.Text }).Reverse().ToList();
            // KHT-ALL U4: duyệt hai cấp – cấp trước cấp cuối (COO) chỉ ghi ở ApprovalDecision (không có dấu trong Menu.Note) → đưa vào Lịch sử.
            var midSteps = await (from dc in db.ApprovalDecision.AsNoTracking()
                                  join s in db.ApprovalStep.AsNoTracking() on dc.ApprovalStepId equals s.Id
                                  join a in db.ApprovalRequest.AsNoTracking() on dc.ApprovalRequestId equals a.Id
                                  where !dc.IsDeleted && dc.DecisionCode == "APPROVE" && a.BusinessType == WeekPlanRules.MenuBusinessType && a.BusinessId == menu.Id
                                        && db.ApprovalStep.Any(s2 => s2.ApprovalRequestId == a.Id && !s2.IsDeleted && s2.StepNo > s.StepNo)
                                  select new { dc.DecidedAt, dc.DecidedBy, dc.Comment, s.StepNo, Count = db.ApprovalStep.Count(s2 => s2.ApprovalRequestId == a.Id && !s2.IsDeleted) }).ToListAsync();
            if (midSteps.Count > 0)
            {
                var names = await CommonAccess.UserNamesAsync(db, [.. midSteps.Select(x => (Guid?)x.DecidedBy).Distinct()]);
                // Dấu trong Menu.Note chỉ tới phút → so theo phút; cùng phút thì cấp giữa đứng trước (cũ hơn) cấp cuối. Tên đổi [ ] → ( ) như dấu ghi chú.
                static DateTime? Minute(DateTime? t) => t is { } v ? new DateTime(v.Year, v.Month, v.Day, v.Hour, v.Minute, 0) : null;
                var mids = midSteps.Select(x => (Mid: true, H: new MenuWeekHistoryModel
                {
                    At = x.DecidedAt, By = names.GetValueOrDefault(x.DecidedBy)?.Replace('[', '(').Replace(']', ')'), Action = $"Duyệt cấp {x.StepNo}/{x.Count}", Note = string.IsNullOrWhiteSpace(x.Comment) ? null : x.Comment,
                }));
                model.ListHistory = [.. model.ListHistory.Select(h => (Mid: false, H: h)).Concat(mids).OrderByDescending(x => Minute(x.H.At)).ThenBy(x => x.Mid).Select(x => x.H)];
            }
            if (menu.CreatedBy is { } cb)
            {
                model.CreatedByName = (_weekPre?.UserNames ?? await CommonAccess.UserNamesAsync(db, [cb])).GetValueOrDefault(cb);
            }

            var setIds = lines.Where(l => l.SourceMenuId != null).Select(l => l.SourceMenuId!.Value).Distinct().ToList();
            // PERF-1 đợt 3: danh sách tuần (_weekPre) – lấy từ dữ liệu đọc trước cho cả trang, cùng điều kiện.
            var sets = _weekPre?.Sets ?? (await db.Menu.AsNoTracking().Where(m => setIds.Contains(m.Id)).Select(m => new { m.Id, m.Code, m.Name }).ToListAsync()).ToDictionary(m => m.Id, m => (m.Code, m.Name));
            var dishes = _weekPre?.SetDishes ?? await SetDishesAsync(lines.Select(l => l.DishId));
            var recent = _weekPre != null ? RecentSetsOf(_weekPre, monday, menu.Id) : await RecentSetsAsync(monday, menu.Id);
            DateTime end = monday.AddDays(7);
            var changes = _weekPre != null ? _weekPre.ChangesOf(menu.Id, monday) : await db.MenuChangeRequest.AsNoTracking().Where(r => !r.IsDeleted && r.MenuId == menu.Id && r.OrderId == null && r.MealDate >= monday && r.MealDate < end
                && (r.RequestStatus == MenuChangeStatus.Approved || r.RequestStatus == MenuChangeStatus.Pending)).ToListAsync();
            var newIds = changes.Where(c => c.RequestedDishId != null).Select(c => c.RequestedDishId!.Value).Distinct().ToList();
            var newNames = _weekPre?.DishNames ?? await db.Dish.AsNoTracking().Where(d => newIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
            bool Meal(MenuLine l, string m) => string.Equals(l.MealType, m, StringComparison.OrdinalIgnoreCase);
            bool lcWeek = IsLc(menu);

            foreach (string m in MenuSetRules.Meals)
            {
                var cap = model.ListCap.First(c => c.MealType == m);
                for (int day = 1; day <= 7; day++)
                {
                    var l1 = lines.Where(l => Meal(l, m) && l.DayOfWeek == day && (l.SequenceNo ?? 1) == 1).OrderBy(l => l.SortOrder).ThenBy(l => l.CreatedDate).ToList();
                    var cell = new MenuWeekSetCellModel { Day = day, Date = monday.AddDays(day - 1), MealType = m, MealName = MealName(m) };
                    // NLC-4 (D-229 f): tuần nhiều lựa chọn – lựa chọn 2 – 5 là của tuần, chỉ menu riêng 6 – 9 là "menu thêm theo khách".
                    cell.ExtraCount = lines.Where(l => Meal(l, m) && l.DayOfWeek == day && (l.SequenceNo ?? 1) >= 2 && IsCustomerOption(lcWeek, l.SequenceNo ?? 1)).Select(l => l.SequenceNo).Distinct().Count();
                    if (l1.Count > 0)
                    {
                        Guid? sid = l1.Select(l => l.SourceMenuId).FirstOrDefault(x => x != null);
                        cell.SetId = sid;
                        cell.Legacy = sid == null;
                        if (sid is { } s && sets.TryGetValue(s, out var set))
                        {
                            cell.SetCode = set.Code;
                            cell.SetName = set.Name;
                        }
                        decimal cost = 0m;
                        bool missingCost = false;
                        foreach (var l in l1)
                        {
                            dishes.TryGetValue(l.DishId, out var d);
                            var dm = new MenuWeekSetDishModel { LineId = l.Id, DishId = l.DishId, DishName = d?.Name, CategoryId = d?.CategoryId, CategoryName = d?.CategoryName, HasRecipe = d?.Locked ?? false };
                            // TDM-1: chỉ yêu cầu đúng bữa (ô kiểu menu = lựa chọn 1); yêu cầu cũ không nhãn – như trước.
                            var ch = changes.Where(c => c.OriginalDishId == l.DishId && MenuDayOf(c.MealDate) == day && MenuChangeScope.Matches(c.Reason, m, 1))
                                .OrderByDescending(c => c.CreatedDate).FirstOrDefault();
                            if (ch != null)
                            {
                                dm.ChangePending = ch.RequestStatus == MenuChangeStatus.Pending;
                                dm.ChangedDishName = ch.RequestStatus == MenuChangeStatus.Approved && ch.RequestedDishId is { } n ? newNames.GetValueOrDefault(n) : null;
                            }
                            cell.ListDish.Add(dm);
                            if (d?.Cost is { } c)
                            {
                                cost += c * (l.PortionQty is > 0 ? l.PortionQty.Value : 1m);
                            }
                            else
                            {
                                missingCost = true;
                            }
                        }
                        cell.MissingRecipe = cell.ListDish.Any(x => !x.HasRecipe);
                        cell.Cost = missingCost ? null : Math.Round(cost, 0);
                        cell.FcPct = cell.Cost is { } cc && cap.FcPrice is > 0 ? Math.Round(cc / cap.FcPrice.Value * 100m, 1) : null;
                        cell.Over = cap.Cap != null && cell.Cost > cap.Cap;
                        cell.UsedRecently = sid is { } r && recent.Contains(r);
                        // TDM-8: yêu cầu đổi cả menu của ô (lựa chọn 1).
                        var swap = changes.Where(c => MenuChangeScope.ParseSwap(c.Reason) != null && MenuDayOf(c.MealDate) == day && MenuChangeScope.Matches(c.Reason, m, 1))
                            .OrderByDescending(c => c.CreatedDate).FirstOrDefault();
                        if (swap != null)
                        {
                            cell.SwapPending = swap.RequestStatus == MenuChangeStatus.Pending;
                            cell.SwapNote = $"{(cell.SwapPending ? "Chờ duyệt đổi menu" : "Đã đổi menu")} {swap.RequestNo}: {MenuChangeRequestService.SwapNames(swap.Reason)}";
                        }
                    }
                    model.ListSetCell.Add(cell);
                }
            }
            // Lặp menu trong tuần + món chính trùng (D-207 c – giữ cảnh báo món chính trùng).
            foreach (var g in model.ListSetCell.Where(c => c.SetId != null).GroupBy(c => c.SetId).Where(g => g.Count() > 1))
            {
                foreach (var c in g)
                {
                    c.Repeat = true;
                }
                model.RepeatCells += g.Count() - 1;
            }
            var mains = model.ListSetCell.SelectMany(c => c.ListDish.Where(d => IsMainCategory(d.CategoryName)).Select(d => (Cell: c, d.DishId))).ToList();
            foreach (var c in model.ListSetCell)
            {
                c.DupMain = c.ListDish.Any(d => IsMainCategory(d.CategoryName) && mains.Any(x => x.DishId == d.DishId && !ReferenceEquals(x.Cell, c)));
            }
            model.DupMainCells = model.ListSetCell.Count(c => c.DupMain);
            model.ExtraCount = model.ListSetCell.Sum(c => c.ExtraCount);
            model.MaxSetsPerMeal = Math.Max(1, _rules.Menu.MaxSetsPerMeal);
            model.ListOverSets = model.ListSetCell.Where(c => c.ExtraCount + 1 > model.MaxSetsPerMeal)
                .Select(c => $"{DayLabel(c.Day)} {MealName(c.MealType)}: {c.ExtraCount + 1} menu").ToList();
            // Số của tuần theo ô menu (thay cách đếm theo nhóm món – tin bot đọc lại đúng các trường cũ).
            model.EmptyCells = model.ListSetCell.Count(c => c.ListDish.Count == 0);
            model.DuplicateMain = model.DupMainCells;
            var fcs = model.ListSetCell.Where(c => c.FcPct != null).Select(c => c.FcPct!.Value).ToList();
            model.AvgFcPct = fcs.Count > 0 ? Math.Round(fcs.Average(), 1) : null;
            model.ListExtra = await WeekExtrasAsync(menu.Id, monday, lines, sets, lcWeek);
        }

        /// <summary>PERF-1 đợt 3: cùng phép lọc với <see cref="RecentSetsAsync"/> trên dòng đã đọc trước (điều kiện chữ đã lọc trong SQL).</summary>
        private HashSet<Guid> RecentSetsOf(WeekPre pre, DateTime monday, Guid? exceptMenuId)
        {
            DateTime since = monday.AddDays(-7 * Math.Max(0, _rules.Menu.NoRepeatWeeks));
            if (since >= monday)
            {
                return [];
            }
            return pre.Recent.Where(r => r.MenuId != exceptMenuId && r.From < monday && r.From >= since.AddDays(-6))
                .Where(r => r.From.Date.AddDays(r.Day - 1) >= since && r.From.Date.AddDays(r.Day - 1) < monday).Select(r => r.SetId).ToHashSet();
        }

        /// <summary>Menu đã dùng trong <c>NoRepeatWeeks</c> tuần trước tuần đang lập (không tính chính thực đơn này).</summary>
        private async Task<HashSet<Guid>> RecentSetsAsync(DateTime monday, Guid? exceptMenuId)
        {
            DateTime since = monday.AddDays(-7 * Math.Max(0, _rules.Menu.NoRepeatWeeks));
            if (since >= monday)
            {
                return [];
            }
            var db = _unitOfWork.DbContext;
            var rows = await (from l in db.MenuLine.AsNoTracking()
                              join m in db.Menu.AsNoTracking() on l.MenuId equals m.Id
                              where l.SourceMenuId != null && !l.IsDeleted && !m.IsDeleted && m.Id != exceptMenuId && m.MenuType == MenuScope.Common
                                    && m.Status != MenuStatus.Expired && m.EffectiveFrom != null && m.EffectiveFrom < monday && m.EffectiveFrom >= since.AddDays(-6)
                              select new { Id = l.SourceMenuId!.Value, From = m.EffectiveFrom!.Value, Day = l.DayOfWeek ?? 1 }).ToListAsync();
            return rows.Where(r => r.From.Date.AddDays(r.Day - 1) >= since && r.From.Date.AddDays(r.Day - 1) < monday).Select(r => r.Id).ToHashSet();
        }

        /// <summary>Tab Menu thêm theo khách: dòng đơn của tuần theo lựa chọn LC2.. (MENU-SET-3 ghi; đây chỉ đọc).</summary>
        private async Task<List<MenuWeekExtraModel>> WeekExtrasAsync(Guid menuId, DateTime monday, List<MenuLine> lines, Dictionary<Guid, (string? Code, string? Name)> sets, bool lc = false)
        {
            var db = _unitOfWork.DbContext;
            DateTime end = monday.AddDays(7);
            int minOption = lc ? CustomerOptionMin : 2; // NLC-4: tuần nhiều lựa chọn – suất ăn lựa chọn 2 – 5 không phải menu thêm theo khách
            var rows = _weekPre != null
                ? _weekPre.Extras.Where(r => r.MenuId == menuId && r.MealDate >= monday && r.MealDate < end).Select(r => (r.MealDate, r.MealType, r.Option, r.Customer, r.Location, r.Quantity)).ToList()
                : (await (from l in db.OrderLine.AsNoTracking()
                              join o in db.Order.AsNoTracking() on l.OrderId equals o.Id
                              join c in db.Customer.AsNoTracking() on o.CustomerId equals c.Id
                              join dl in db.CustomerDeliveryLocation.AsNoTracking() on o.DeliveryLocationId equals dl.Id into dlj
                              from dl in dlj.DefaultIfEmpty()
                              where !l.IsDeleted && !o.IsDeleted && l.MenuId == menuId && l.MenuOptionNo >= minOption && o.Status != OrderStatus.Cancelled
                                    && o.MealDate >= monday && o.MealDate < end && l.Quantity > 0
                              select new { o.MealDate, l.MealType, Option = l.MenuOptionNo!.Value, Customer = c.DisplayName ?? c.Name, Location = dl != null ? dl.Name : null, l.Quantity })
                             .ToListAsync()).Select(r => (r.MealDate, r.MealType, r.Option, r.Customer, r.Location, r.Quantity)).ToList();
            return rows.Where(r => r.Option >= minOption).GroupBy(r => (r.MealDate.Date, Meal: (r.MealType ?? string.Empty).ToUpperInvariant(), r.Option, r.Customer, r.Location))
                .Select(g =>
                {
                    int day = MenuDayOf(g.Key.Date);
                    Guid? sid = lines.Where(l => string.Equals(l.MealType, g.Key.Meal, StringComparison.OrdinalIgnoreCase) && l.DayOfWeek == day && (l.SequenceNo ?? 1) == g.Key.Option)
                        .Select(l => l.SourceMenuId).FirstOrDefault(x => x != null);
                    var set = sid is { } s && sets.TryGetValue(s, out var v) ? v : default;
                    return new MenuWeekExtraModel
                    {
                        Date = g.Key.Date, Day = day, MealType = g.Key.Meal, MealName = MealName(g.Key.Meal), OptionNo = g.Key.Option, SetId = sid, SetCode = set.Code,
                        SetName = set.Name ?? (lc ? OptionName(g.Key.Meal, g.Key.Option) : $"Lựa chọn {g.Key.Option}"), CustomerName = g.Key.Customer, LocationName = g.Key.Location, Quantity = g.Sum(x => x.Quantity),
                    };
                })
                .OrderBy(x => x.Date).ThenBy(x => MealRank(x.MealType)).ThenBy(x => x.OptionNo).ThenBy(x => x.CustomerName).ToList();
        }

        // ------------------------------------------------------------------ Chọn menu cho ô

        private sealed record SetCandidate(Guid Id, string? Code, string? Name, List<string> Meals, List<(Guid DishId, decimal? Portion, decimal? StandardQuantity)> Lines,
            List<string> DishNames, decimal? Cost, bool Usable, Dictionary<string, MenuSetMealFcModel> Fc);

        /// <summary>Menu Đang dùng (đủ công thức khóa, món còn dùng) + giá / FC theo bữa.</summary>
        private async Task<List<SetCandidate>> SetCandidatesAsync(IEnumerable<Guid>? onlyIds = null)
        {
            var db = _unitOfWork.DbContext;
            var q = db.Menu.AsNoTracking().Where(m => !m.IsDeleted && m.MenuType == MenuSetRules.Type);
            if (onlyIds != null)
            {
                var ids = onlyIds.ToList();
                q = q.Where(m => ids.Contains(m.Id));
            }
            else
            {
                q = q.Where(m => m.Status == MenuSetRules.Active);
            }
            var sets = await q.Select(m => new { m.Id, m.Code, m.Name, m.MealTypes, m.Status }).ToListAsync();
            var setIds = sets.Select(s => s.Id).ToList();
            var setLines = await db.MenuLine.AsNoTracking().Where(l => setIds.Contains(l.MenuId) && !l.IsDeleted).OrderBy(l => l.SortOrder).ThenBy(l => l.CreatedDate)
                .Select(l => new { l.MenuId, l.DishId, l.PortionQty, l.StandardQuantity }).ToListAsync();
            var dishes = await SetDishesAsync(setLines.Select(l => l.DishId));
            return sets.Select(s =>
            {
                var ls = setLines.Where(l => l.MenuId == s.Id).Select(l => (l.DishId, l.PortionQty, l.StandardQuantity)).ToList();
                var (cost, incomplete, list) = SetCost(ls.Select(l => (l.DishId, l.PortionQty)), dishes);
                var meals = MenuSetRules.ParseMeals(s.MealTypes);
                bool usable = (s.Status == MenuSetRules.Active || s.Status == MenuSetRules.OverCap) && ls.Count > 0 && ls.All(l => dishes.TryGetValue(l.DishId, out var d) && d.Locked && d.Active);
                return new SetCandidate(s.Id, s.Code, s.Name, meals, ls, list.Select(x => x.DishName ?? string.Empty).ToList(), incomplete ? null : cost, usable,
                    SetFc(cost, MenuSetRules.Meals).ToDictionary(x => x.MealType));
            }).ToList();
        }

        /// <summary>Lần dùng gần nhất của menu trước ngày <paramref name="before"/> (không tính thực đơn đang lập).</summary>
        private async Task<Dictionary<Guid, DateTime>> SetLastUsedAsync(IEnumerable<Guid> setIds, DateTime before, Guid exceptMenuId)
            => (await SetUsagesAsync(setIds)).Where(u => u.Usage.MenuId != exceptMenuId && u.Usage.Date < before)
                .GroupBy(u => u.SetId).ToDictionary(g => g.Key, g => g.Max(u => u.Usage.Date));

        /// <summary>Đặt menu cho ô (lựa chọn 1): bỏ món cũ của lựa chọn 1 (và lựa chọn cũ không theo menu), chép món của menu + SourceMenuId. Chưa commit.</summary>
        private async Task ApplySetCellAsync(Guid menuId, string mealType, int day, SetCandidate? set)
        {
            var existing = await _unitOfWork.DbContext.MenuLine.Where(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == mealType && l.DayOfWeek == day).ToListAsync();
            foreach (var l in existing.Where(l => (l.SequenceNo ?? 1) == 1 || l.SourceMenuId == null))
            {
                l.IsDeleted = true;
                _unitOfWork.MenuLineRepository.Update(l);
            }
            if (set == null)
            {
                return;
            }
            int i = 0;
            foreach (var (dishId, portion, std) in set.Lines)
            {
                _unitOfWork.MenuLineRepository.Add(new MenuLine
                {
                    Id = Guid.NewGuid(), MenuId = menuId, DishId = dishId, MealType = mealType, SequenceNo = 1, DayOfWeek = day, SortOrder = MealSort(mealType) + i++,
                    PortionQty = portion is > 0 ? portion : 1m, StandardQuantity = std, IsRequired = true, SourceMenuId = set.Id,
                });
            }
        }

        private static string? CellMeal(string? meal)
        {
            string m = (meal ?? string.Empty).Trim().ToUpperInvariant();
            return MenuSetRules.Meals.Contains(m) ? m : null;
        }

        /// <summary>Kiểm menu chọn cho ô: đang dùng, gắn đúng bữa, đủ công thức khóa, trong trần, chưa dùng ở bữa khác cùng ngày.</summary>
        private async Task<(SetCandidate? Set, string? Error)> CheckCellSetAsync(Guid menuId, string meal, int day, Guid setId)
        {
            var set = (await SetCandidatesAsync([setId])).FirstOrDefault();
            if (set == null)
            {
                return (null, ConstantHelper.Message.RecordNotFoundMessage);
            }
            var status = await _unitOfWork.DbContext.Menu.AsNoTracking().Where(m => m.Id == setId).Select(m => m.Status).FirstOrDefaultAsync();
            // TDM-2 (D-224 f): vượt trần / FC chỉ cảnh báo (thanh cảnh báo tuần) – không chặn chọn menu.
            if ((status != MenuSetRules.Active && status != MenuSetRules.OverCap) || !set.Usable)
            {
                return (null, string.Format(ConstantHelper.Message.MenuWeekSetUnusable, set.Name));
            }
            if (!set.Meals.Contains(meal))
            {
                return (null, string.Format(ConstantHelper.Message.MenuWeekSetWrongMeal, set.Name, MealName(meal)));
            }
            bool sameDay = await _unitOfWork.DbContext.MenuLine.AsNoTracking()
                .AnyAsync(l => l.MenuId == menuId && !l.IsDeleted && l.DayOfWeek == day && l.SourceMenuId == setId && l.MealType != meal && (l.SequenceNo ?? 1) == 1);
            return sameDay ? (null, string.Format(ConstantHelper.Message.MenuWeekSetSameDay, set.Name)) : (set, null);
        }

        public async Task<IResult<MenuWeekModel>> SetCell(MenuSetCellRequest request)
        {
            try
            {
                var (menu, error) = await EditableMenuAsync(request.MenuId);
                if (error != null)
                {
                    return Result<MenuWeekModel>.Fail(error);
                }
                string? meal = CellMeal(request.MealType);
                if (meal == null || request.Day is < 1 or > 7)
                {
                    return Result<MenuWeekModel>.Fail(ConstantHelper.Message.MenuCellInvalid);
                }
                // TDM-2 (D-224 a, b, g): tuần kiểu món không chọn menu; ngày khóa; bữa Không phục vụ.
                if (await CellGuardAsync(menu!, meal, request.Day, false, null, 0) is { } guard)
                {
                    return Result<MenuWeekModel>.Fail(guard);
                }
                bool lc = IsLc(menu);
                // NLC-1 (D-229 d, f): tuần nhiều lựa chọn – menu soạn sẵn điền đúng một lựa chọn, không chạm lựa chọn khác.
                if (lc && LcCellError(meal, request.OptionNo, 1) is { } badOption)
                {
                    return Result<MenuWeekModel>.Fail(badOption);
                }
                SetCandidate? set = null;
                if (request.SetId is { } sid)
                {
                    (set, error) = await CheckCellSetAsync(menu!.Id, meal, request.Day, sid);
                    if (error != null)
                    {
                        return Result<MenuWeekModel>.Fail(error);
                    }
                }
                using (var tran = await _unitOfWork.OpenTransaction())
                {
                    try
                    {
                        if (lc)
                        {
                            await LcApplySetAsync(menu!.Id, meal, request.OptionNo, request.Day, set);
                        }
                        else
                        {
                            await ApplySetCellAsync(menu!.Id, meal, request.Day, set);
                            await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                        }
                        _unitOfWork.CommitTransaction();
                    }
                    catch
                    {
                        _unitOfWork.RollbackTransaction();
                        throw;
                    }
                }
                return Result<MenuWeekModel>.Success(await BuildWeekAsync(OrderService.MondayOf(menu.EffectiveFrom ?? _clock.Today)), ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SetCell: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Menu chọn được cho một ô: gắn bữa, Đang dùng; xếp trong trần trước, lâu chưa dùng trước; đánh dấu đã dùng cùng ngày (khóa) / ngày khác / tuần trước.</summary>
        public async Task<IResults<MenuWeekSetOptionModel>> GetCellSets(MenuSetCellRequest request)
        {
            try
            {
                var menu = await _unitOfWork.DbContext.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == request.MenuId && !m.IsDeleted);
                string? meal = CellMeal(request.MealType);
                if (menu == null || meal == null || request.Day is < 1 or > 7)
                {
                    return new Results<MenuWeekSetOptionModel> { ResponseCode = 400, ResponseMessage = ConstantHelper.Message.MenuCellInvalid };
                }
                DateTime monday = OrderService.MondayOf(menu.EffectiveFrom ?? _clock.Today), date = monday.AddDays(request.Day - 1);
                var weekLines = await _unitOfWork.DbContext.MenuLine.AsNoTracking()
                    .Where(l => l.MenuId == menu.Id && !l.IsDeleted && l.SourceMenuId != null && (l.SequenceNo ?? 1) == 1)
                    .Select(l => new { l.SourceMenuId, l.DayOfWeek, l.MealType }).Distinct().ToListAsync();
                var cands = (await SetCandidatesAsync()).Where(s => s.Usable && s.Meals.Contains(meal)).ToList();
                var last = await SetLastUsedAsync(cands.Select(c => c.Id), monday, menu.Id);
                var recent = await RecentSetsAsync(monday, menu.Id);
                decimal? avgPrice = (await MealPricesAsync(monday)).TryGetValue(meal, out var ap) && ap > 0 ? ap : null;
                string[] dow = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"];
                var list = cands.Select(s =>
                {
                    var fc = s.Fc.GetValueOrDefault(meal);
                    var uses = weekLines.Where(l => l.SourceMenuId == s.Id).ToList();
                    var other = uses.FirstOrDefault(u => u.DayOfWeek != request.Day);
                    return new MenuWeekSetOptionModel
                    {
                        SetId = s.Id, Code = s.Code, Name = s.Name, ListDish = s.DishNames, Cost = s.Cost, Over = fc?.Over ?? false,
                        FcPct = fc?.FcPct ?? (s.Cost is { } c && avgPrice is > 0 ? Math.Round(c / avgPrice.Value * 100m, 1) : null),
                        DaysSinceUsed = last.TryGetValue(s.Id, out var lu) ? (date - lu).Days : null,
                        UsedSameDay = uses.Any(u => u.DayOfWeek == request.Day && !string.Equals(u.MealType, meal, StringComparison.OrdinalIgnoreCase)),
                        UsedElsewhere = other != null ? $"{dow[(other.DayOfWeek ?? 1) - 1]} {MealName(other.MealType)}" : null,
                        UsedRecently = recent.Contains(s.Id),
                        Current = uses.Any(u => u.DayOfWeek == request.Day && string.Equals(u.MealType, meal, StringComparison.OrdinalIgnoreCase)),
                    };
                })
                .OrderBy(x => x.Over).ThenBy(x => x.UsedSameDay).ThenBy(x => x.UsedElsewhere != null).ThenBy(x => x.UsedRecently)
                .ThenByDescending(x => x.DaysSinceUsed ?? int.MaxValue).ThenBy(x => x.Name).ToList();
                return new Results<MenuWeekSetOptionModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = list.Count };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCellSets: ", ex.ToString()));
                throw;
            }
        }

        // ------------------------------------------------------------------ Gợi ý cả tuần / Xóa trắng

        /// <summary>
        /// Gợi ý 28 ô (D-207 c): đúng bữa · không trùng giữa các bữa trong ngày · không trùng giữa các ngày trong tuần · tránh menu đã dùng trong <c>NoRepeatWeeks</c> tuần trước
        /// · ưu tiên menu lâu chưa dùng · trong trần. Thiếu menu → lặp (không trùng trong ngày) và đếm "buộc lặp".
        /// </summary>
        private async Task<(Dictionary<(string Meal, int Day), SetCandidate?> Grid, int Forced)> SuggestGridAsync(DateTime monday, Guid menuId)
        {
            var cands = (await SetCandidatesAsync()).Where(s => s.Usable).ToList();
            var last = await SetLastUsedAsync(cands.Select(c => c.Id), monday, menuId);
            var recent = await RecentSetsAsync(monday, menuId);
            var grid = new Dictionary<(string, int), SetCandidate?>();
            var used = new HashSet<Guid>();
            int forced = 0;
            foreach (string[] pair in new[] { new[] { "TRUA", "TOI" }, new[] { "SANG", "DEM" } })
            {
                for (int day = 1; day <= 7; day++)
                {
                    foreach (string meal in pair)
                    {
                        // TDM-2 (D-224 e, f): vượt FC chỉ cảnh báo (xếp sau); thiếu menu → xoay đều (menu dùng ít nhất trong tuần).
                        var list = cands.Where(s => s.Meals.Contains(meal))
                            .OrderBy(s => s.Fc.GetValueOrDefault(meal)?.Over ?? false).ThenBy(s => recent.Contains(s.Id)).ThenBy(s => last.TryGetValue(s.Id, out var lu) ? lu : DateTime.MinValue).ThenBy(s => s.Code).ToList();
                        var dayUsed = grid.Where(g => g.Key.Item2 == day && g.Value != null).Select(g => g.Value!.Id).ToHashSet();
                        var pick = list.FirstOrDefault(s => !used.Contains(s.Id) && !dayUsed.Contains(s.Id));
                        if (pick == null)
                        {
                            pick = list.Where(s => !dayUsed.Contains(s.Id)).OrderBy(s => grid.Values.Count(v => v?.Id == s.Id)).FirstOrDefault();
                            if (pick != null)
                            {
                                forced++;
                            }
                        }
                        grid[(meal, day)] = pick;
                        if (pick != null)
                        {
                            used.Add(pick.Id);
                        }
                    }
                }
            }
            return (grid, forced);
        }

        private async Task<(int Filled, int Forced)> ApplySuggestionAsync(Menu menu, bool onlyEmpty = false)
        {
            DateTime monday = OrderService.MondayOf(menu.EffectiveFrom ?? _clock.Today);
            var (grid, forced) = await SuggestGridAsync(monday, menu.Id);
            // TDM-2 (D-224 a, e, g): bỏ ngày đã khóa, bữa Không phục vụ; "Chỉ điền ô trống" giữ ô đã có menu.
            int locked = LockedDaysOf(monday);
            var noServe = NoServeOf(menu);
            var filledCells = onlyEmpty ? (await _unitOfWork.DbContext.MenuLine.AsNoTracking().Where(l => l.MenuId == menu.Id && !l.IsDeleted && (l.SequenceNo ?? 1) == 1)
                .Select(l => new { l.MealType, l.DayOfWeek }).Distinct().ToListAsync()).Select(x => NoServeKey(x.DayOfWeek ?? 0, x.MealType)).ToHashSet(StringComparer.OrdinalIgnoreCase) : [];
            grid = grid.Where(g => g.Key.Day > locked && !noServe.Contains(NoServeKey(g.Key.Day, g.Key.Meal)) && !filledCells.Contains(NoServeKey(g.Key.Day, g.Key.Meal)))
                .ToDictionary(g => g.Key, g => g.Value);
            int filled = grid.Count(g => g.Value != null);
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                foreach (var ((meal, day), set) in grid)
                {
                    await ApplySetCellAsync(menu.Id, meal, day, set);
                }
                var entity = _unitOfWork.MenuRepository.GetSingle(m => m.Id == menu.Id && !m.IsDeleted);
                entity!.Note = AppendNote(entity.Note, await MarkLineAsync(SuggestMark, string.Format(ConstantHelper.Message.MenuWeekSuggestNote, filled, forced)));
                _unitOfWork.MenuRepository.Update(entity);
                await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
            }
            catch
            {
                _unitOfWork.RollbackTransaction();
                throw;
            }
            return (filled, forced);
        }

        public async Task<IResult<MenuWeekModel>> SuggestWeek(MenuActionRequest request)
        {
            try
            {
                var (menu, error) = await EditableMenuAsync(request.Id);
                if (error != null)
                {
                    return Result<MenuWeekModel>.Fail(error);
                }
                if (IsLc(menu))
                {
                    // NLC-2 (D-229 e): Gợi ý cả tuần (4 bữa) / Gợi ý bữa đang mở; chỉ điền ô trống hoặc gợi ý lại.
                    var (lf, lforced) = await LcSuggestAsync(menu!, CellMeal(request.MealType), request.OnlyEmpty);
                    var lw = await BuildWeekAsync(OrderService.MondayOf(menu!.EffectiveFrom ?? _clock.Today));
                    return Result<MenuWeekModel>.Success(lw, string.Format(ConstantHelper.Message.MenuLcSuggested, lf, lforced));
                }
                if (ModeOf(menu) == ModeDish)
                {
                    // TDM-2 (D-224 e): kiểu chọn từng món – gợi ý món theo nhóm.
                    var (df, dforced) = await SuggestDishWeekAsync(menu!, request.OnlyEmpty);
                    var entity = _unitOfWork.MenuRepository.GetSingle(m => m.Id == menu!.Id && !m.IsDeleted)!;
                    entity.Note = AppendNote(entity.Note, await MarkLineAsync(SuggestMark, string.Format(ConstantHelper.Message.MenuWeekDishSuggested, df, dforced > 0 ? $" – {dforced} món buộc trùng (thiếu món, đã xoay đều)" : string.Empty)));
                    _unitOfWork.MenuRepository.Update(entity);
                    await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                    var dw = await BuildWeekAsync(OrderService.MondayOf(menu!.EffectiveFrom ?? _clock.Today));
                    return Result<MenuWeekModel>.Success(dw, string.Format(ConstantHelper.Message.MenuWeekDishSuggested, df, dforced > 0 ? $" – {dforced} món buộc trùng vì thiếu món (đã xoay đều)" : string.Empty));
                }
                var (filled, forced) = await ApplySuggestionAsync(menu!, request.OnlyEmpty);
                var w = await BuildWeekAsync(OrderService.MondayOf(menu!.EffectiveFrom ?? _clock.Today));
                return Result<MenuWeekModel>.Success(w, string.Format(ConstantHelper.Message.MenuWeekSuggested, filled, forced, 28 - filled));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SuggestWeek: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<MenuWeekModel>> ClearWeek(MenuActionRequest request)
        {
            try
            {
                var (menu, error) = await EditableMenuAsync(request.Id);
                if (error != null)
                {
                    return Result<MenuWeekModel>.Fail(error);
                }
                int lockedDays = LockedDaysOf(OrderService.MondayOf(menu!.EffectiveFrom ?? _clock.Today));
                if (IsLc(menu))
                {
                    using var ltran = await _unitOfWork.OpenTransaction();
                    await LcClearAsync(menu!.Id, lockedDays);
                    _unitOfWork.CommitTransaction();
                    return Result<MenuWeekModel>.Success(await BuildWeekAsync(OrderService.MondayOf(menu!.EffectiveFrom ?? _clock.Today)), ConstantHelper.Message.MenuWeekLcCleared);
                }
                using (var tran = await _unitOfWork.OpenTransaction())
                {
                    foreach (string meal in MenuSetRules.Meals)
                    {
                        // TDM-2 (D-224 a): giữ ngày đã khóa của tuần đang chạy.
                        for (int day = lockedDays + 1; day <= 7; day++)
                        {
                            await ApplySetCellAsync(menu!.Id, meal, day, null);
                        }
                    }
                    await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                    _unitOfWork.CommitTransaction();
                }
                return Result<MenuWeekModel>.Success(await BuildWeekAsync(OrderService.MondayOf(menu!.EffectiveFrom ?? _clock.Today)), ConstantHelper.Message.MenuWeekCleared);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ClearWeek: ", ex.ToString()));
                throw;
            }
        }

        // ------------------------------------------------------------------ Rút lại · Trả lại · Duyệt & công bố

        private async Task<IResult<MenuWeekModel>> AddWeekMarkAsync(MenuActionRequest request, string needState, string mark, string? text, string okMessage)
        {
            using (var tran = await _unitOfWork.OpenTransaction())
            {
                var menu = _unitOfWork.MenuRepository.GetSingle(m => m.Id == request.Id && !m.IsDeleted);
                if (menu == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MenuWeekModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                if (!MenuScope.IsCommon(menu.MenuType) || WeekStateOf(menu) != needState)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MenuWeekModel>.Fail(string.Format(ConstantHelper.Message.MenuWeekStateInvalid, WeekStateLabel(WeekStateOf(menu))));
                }
                menu.Note = AppendNote(menu.Note, await MarkLineAsync(mark, text));
                _unitOfWork.MenuRepository.Update(menu);
                await _unitOfWork.MenuRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<MenuWeekModel>.Success(await BuildWeekAsync(OrderService.MondayOf(menu.EffectiveFrom ?? _clock.Today)), string.Format(okMessage, menu.Code));
            }
        }

        /// <summary>NV kinh doanh rút thực đơn đã gửi về Nháp để sửa (COO thấy ở Lịch sử; thẻ duyệt ở Việc của tôi tự mất).</summary>
        public async Task<IResult<MenuWeekModel>> RecallWeek(MenuActionRequest request)
        {
            try
            {
                // KHT-2 (D-228 c): có yêu cầu duyệt 2 cấp → hủy yêu cầu (handler ghi dấu Rút lại).
                if (await RecallByEngineAsync(request) is { } byEngine)
                {
                    return byEngine;
                }
                return await AddWeekMarkAsync(request, StateSubmitted, RecallMark, request.Note, ConstantHelper.Message.MenuWeekRecalled);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RecallWeek: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>COO trả lại thực đơn đã gửi – lý do bắt buộc; người lập thấy ở Việc của tôi + màn Thực đơn tuần.</summary>
        public async Task<IResult<MenuWeekModel>> ReturnWeek(MenuActionRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Note))
                {
                    return Result<MenuWeekModel>.Fail(ConstantHelper.Message.MenuWeekReturnNeedReason);
                }
                // KHT-2 (D-228 c): có yêu cầu duyệt 2 cấp → từ chối qua engine (ở cấp đang chờ).
                if (await ReturnByEngineAsync(request) is { } byEngine)
                {
                    return byEngine;
                }
                return await AddWeekMarkAsync(request, StateSubmitted, ReturnMark, request.Note.Trim(), ConstantHelper.Message.MenuWeekReturned);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ReturnWeek: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>
        /// COO duyệt &amp; công bố một lần bấm: Nháp đã gửi → Đã công bố trong một transaction; kiểm đủ 28 ô, mọi món có công thức khóa + toàn bộ kiểm của Duyệt và Công bố
        /// (không chồng thực đơn chung đã công bố, gắn thực đơn cho dòng đơn còn trống, báo kinh doanh / bếp).
        /// </summary>
        public async Task<IResult<bool>> ApprovePublish(MenuActionRequest request)
        {
            try
            {
                // KHT-2 (D-228 c): có yêu cầu duyệt 2 cấp → cấp 1 COO chỉ chuyển cấp, cấp cuối Tổng giám đốc mới công bố (PublishFromApprovalAsync).
                if (await ApproveByEngineAsync(request) is { } byEngine)
                {
                    return byEngine;
                }
                var note = request.Note;
                bool seen = request.Seen;
                request.Note = null;
                return await ChangeStatus(request, [MenuStatus.Draft], MenuStatus.Published, "duyệt và công bố", async menu =>
                {
                    if (!MenuScope.IsCommon(menu.MenuType) || menu.EffectiveFrom == null)
                    {
                        return ConstantHelper.Message.MenuCellInvalid;
                    }
                    string state = WeekStateOf(menu);
                    if (state != StateSubmitted)
                    {
                        return string.Format(ConstantHelper.Message.MenuWeekStateInvalid, WeekStateLabel(state));
                    }
                    var w = await BuildWeekAsync(OrderService.MondayOf(menu.EffectiveFrom.Value));
                    // TDM-2 (D-224 g, h): chỉ thiếu công thức khóa chặn; cảnh báo khác → người duyệt tick "đã xem".
                    if (w.MenuId == menu.Id && w.MissingRecipe > 0)
                    {
                        return string.Format(ConstantHelper.Message.MenuWeekMissingRecipeBlock, w.MissingRecipe, string.Join(", ", w.ListMissingRecipe.Take(10)));
                    }
                    if (w.MenuId == menu.Id && w.ListWarn.Count > 0 && !seen)
                    {
                        return string.Format(ConstantHelper.Message.MenuWeekNeedSeen, w.ListWarn.Count);
                    }
                    note = SeenText(w, note);
                    string error = await ApproveCheckAsync(menu);
                    if (error.Length > 0)
                    {
                        return error;
                    }
                    error = await PublishCheckAsync(menu);
                    if (error.Length > 0)
                    {
                        return error;
                    }
                    menu.Note = AppendNote(menu.Note, await MarkLineAsync(ApprovePublishMark, note));
                    return string.Empty;
                });
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ApprovePublish: ", ex.ToString()));
                throw;
            }
        }
    }
}
