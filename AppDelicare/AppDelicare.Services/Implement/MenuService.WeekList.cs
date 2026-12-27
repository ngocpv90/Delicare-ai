using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// MENU-SET-6 (D-209 a, d ①): Thực đơn tuần = danh sách các tuần → bấm mới mở chi tiết (lưới 28 ô D-207 c giữ nguyên).
    /// Mỗi tuần (Thứ Hai) lấy đúng thực đơn chung mà chi tiết tuần đọc (<see cref="WeekMenuAsync"/> – tuần đã qua đọc cả Hết hiệu lực).
    /// Số của dòng (ô đã chọn, lặp, FC TB, menu thêm theo khách) tính bằng cùng hàm với chi tiết tuần → hai màn luôn khớp. Không bảng / cột mới.
    /// </summary>
    public partial class MenuService
    {
        public const string StatePast = "PAST", TabMaking = "making", TabActive = "active", TabPast = "past";
        private static readonly string[] MakingStates = [StateDraft, StateSubmitted, StateReturned];

        private sealed record WeekPick(DateTime Monday, Menu Menu, string State, bool Past);

        /// <summary>Trạng thái hiển thị trên danh sách: tuần đã qua và đã duyệt / công bố / hết hiệu lực → Đã qua.</summary>
        private static string ListStateOf(Menu menu, bool past)
        {
            string s = WeekStateOf(menu);
            return past && s is StatePublished or StateExpired or StateApproved ? StatePast : s;
        }

        private static string ListStateLabel(string state) => state == StatePast ? "Đã qua" : state == StateSubmitted ? "Chờ duyệt" : WeekStateLabel(state);

        /// <summary>Mọi tuần có thực đơn chung (mọi trạng thái), mỗi tuần chọn thực đơn theo đúng thứ tự của <see cref="WeekMenuAsync"/>.</summary>
        private async Task<List<WeekPick>> WeekPicksAsync()
        {
            var menus = await _unitOfWork.DbContext.Menu.AsNoTracking()
                .Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common && m.EffectiveFrom != null).ToListAsync();
            var picks = new List<WeekPick>();
            foreach (var monday in menus.Select(m => OrderService.MondayOf(m.EffectiveFrom!.Value)).Distinct())
            {
                bool past = IsPastWeek(monday);
                var pick = menus.Where(m => (past || m.Status != MenuStatus.Expired)
                        && (m.EffectiveFrom == null || m.EffectiveFrom <= monday.AddDays(6)) && (m.EffectiveTo == null || m.EffectiveTo >= monday))
                    .OrderByDescending(m => m.EffectiveFrom == monday).ThenByDescending(m => m.EffectiveFrom == null || m.EffectiveFrom <= monday)
                    .ThenBy(m => m.Status == MenuStatus.Published ? 0 : m.Status == MenuStatus.Expired ? 1 : 2).ThenByDescending(m => m.EffectiveFrom).ThenByDescending(m => m.CreatedDate)
                    .FirstOrDefault();
                if (pick != null)
                {
                    picks.Add(new WeekPick(monday, pick, ListStateOf(pick, past), past));
                }
            }
            return picks;
        }

        /// <summary>Lần sửa gần nhất của mỗi thực đơn: Menu.ModifiedDate và mọi dòng MenuLine (tạo / sửa / xóa).</summary>
        private async Task<Dictionary<Guid, DateTime>> UpdatedAtAsync(List<Menu> menus)
        {
            var ids = menus.Select(m => m.Id).ToList();
            var lines = await _unitOfWork.DbContext.MenuLine.AsNoTracking().Where(l => ids.Contains(l.MenuId))
                .GroupBy(l => l.MenuId)
                .Select(g => new { g.Key, C = g.Max(l => l.CreatedDate), M = g.Max(l => l.ModifiedDate), D = g.Max(l => l.DeletedDate) })
                .ToListAsync();
            var byMenu = lines.ToDictionary(x => x.Key);
            return menus.ToDictionary(m => m.Id, m =>
            {
                var t = new[] { (DateTime?)m.CreatedDate, m.ModifiedDate };
                if (byMenu.TryGetValue(m.Id, out var l)) t = [.. t, l.C, l.M, l.D];
                return t.Where(x => x.HasValue).Max()!.Value;
            });
        }

        private static bool InYear(DateTime monday, int year) => monday.Year == year || monday.AddDays(6).Year == year;

        private static bool InTab(WeekPick w, string tab) => tab switch
        {
            TabMaking => !w.Past && MakingStates.Contains(w.State),
            TabActive => !w.Past && w.State is StatePublished or StateApproved,
            TabPast => w.Past,
            _ => true,
        };

        public async Task<IResult<MenuWeekListModel>> GetWeeks(MenuWeekListRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime today = _clock.Today, thisMonday = OrderService.MondayOf(today), nextMonday = thisMonday.AddDays(7);
                string tab = (request.Tab ?? "all").Trim().ToLowerInvariant();
                var picks = await WeekPicksAsync();
                var model = new MenuWeekListModel { ListYear = picks.SelectMany(w => new[] { w.Monday.Year, w.Monday.AddDays(6).Year }).Append(today.Year).Distinct().OrderByDescending(y => y).ToList() };

                // Đếm tab (D-209 a): Tất cả / Đã qua theo năm đang chọn; Đang lập / Đang áp dụng không lọc năm.
                bool YearOk(WeekPick w) => request.Year is not { } y || InYear(w.Monday, y);
                model.LcNewWeeks = WeekPlanRules.On(_rules);
                model.CountAll = picks.Count(YearOk);
                model.CountPast = picks.Count(w => YearOk(w) && InTab(w, TabPast));
                model.CountMaking = picks.Count(w => InTab(w, TabMaking));
                model.CountActive = picks.Count(w => InTab(w, TabActive));

                // Tuần kế tiếp chưa có thực đơn (nút "+ Lập tuần dd/MM").
                var taken = picks.Where(w => w.Menu.Status != MenuStatus.Expired).Select(w => w.Monday).ToHashSet();
                DateTime nextNew = nextMonday;
                for (int i = 0; i < 52 && taken.Contains(nextNew); i++)
                {
                    nextNew = nextNew.AddDays(7);
                }
                model.NextNewWeek = nextNew;

                var rows = picks.Where(w => InTab(w, tab) && (tab is TabMaking or TabActive || YearOk(w))
                        && (string.IsNullOrWhiteSpace(request.State) || string.Equals(w.State, request.State.Trim(), StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                // Mặc định (anh 21/12): ngày tạo sớm nhất lên trước, cùng ngày tạo → ngày cập nhật sớm nhất; cùng nữa → tuần.
                var updated = await UpdatedAtAsync(picks.Select(w => w.Menu).ToList());
                rows = rows.OrderBy(w => w.Menu.CreatedDate).ThenBy(w => updated.GetValueOrDefault(w.Menu.Id, w.Menu.CreatedDate)).ThenBy(w => w.Monday).ToList();

                // Tìm (D-209 a): mã / tên menu (SourceMenuId), tên món (MenuLine), ngày dd/MM, "tuần nn" – không dấu.
                var match = new Dictionary<Guid, string>();
                string q = NormName(request.SearchText);
                if (q.Length > 0)
                {
                    var ids = rows.Select(w => w.Menu.Id).ToList();
                    var lines = await db.MenuLine.AsNoTracking().Where(l => ids.Contains(l.MenuId) && !l.IsDeleted && l.DayOfWeek >= 1 && l.DayOfWeek <= 7)
                        .Select(l => new { l.MenuId, l.MealType, l.DayOfWeek, l.SequenceNo, l.SortOrder, l.DishId, l.SourceMenuId }).ToListAsync();
                    var dishIds = lines.Select(l => l.DishId).Distinct().ToList();
                    var dishNames = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
                    var setIds = lines.Where(l => l.SourceMenuId != null).Select(l => l.SourceMenuId!.Value).Distinct().ToList();
                    var sets = await db.Menu.AsNoTracking().Where(m => setIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => new { m.Code, m.Name });
                    var keep = new List<WeekPick>();
                    foreach (var w in rows)
                    {
                        string label = $"tuan {ISOWeek.GetWeekOfYear(w.Monday)} {w.Monday:dd/MM} {w.Monday.AddDays(6):dd/MM/yyyy} {w.Menu.Code}";
                        string? hit = null;
                        foreach (var l in lines.Where(l => l.MenuId == w.Menu.Id).OrderBy(l => l.DayOfWeek).ThenBy(l => MealRank(l.MealType)).ThenBy(l => l.SequenceNo ?? 1).ThenBy(l => l.SortOrder))
                        {
                            string? dish = dishNames.GetValueOrDefault(l.DishId);
                            var set = l.SourceMenuId is { } s ? sets.GetValueOrDefault(s) : null;
                            string? what = NormName(dish).Contains(q) ? dish : set != null && (NormName(set.Name).Contains(q) || NormName(set.Code).Contains(q)) ? set.Name ?? set.Code : null;
                            if (what != null)
                            {
                                hit = $"{DowShort(l.DayOfWeek ?? 1)} {MealName(l.MealType)}: {what}";
                                break;
                            }
                        }
                        if (hit != null)
                        {
                            match[w.Menu.Id] = hit;
                            keep.Add(w);
                        }
                        else if (NormName(label).Contains(q))
                        {
                            keep.Add(w);
                        }
                    }
                    rows = keep;
                }

                model.TotalRecords = rows.Count;
                int size = request.PageSize is > 0 and <= 500 ? request.PageSize : 20, page = Math.Max(1, request.Page);
                var view = rows.Skip((page - 1) * size).Take(size).ToList();
                // Chip cạnh tên màn: tuần chưa qua còn đang lập + tuần sau.
                var chips = picks.Where(w => !w.Past && (MakingStates.Contains(w.State) || w.Monday == nextMonday)).OrderBy(w => w.Monday).Take(3).ToList();
                var need = view.Concat(chips).GroupBy(w => w.Menu.Id).Select(g => g.First()).ToList();
                var items = await WeekItemsAsync(need, thisMonday, nextMonday);
                foreach (var (id, it) in items)
                {
                    it.UpdatedDate = updated.GetValueOrDefault(id, it.CreatedDate);
                }
                model.ListData = view.Select(w => items[w.Menu.Id]).ToList();
                foreach (var it in model.ListData)
                {
                    it.Match = match.GetValueOrDefault(it.MenuId);
                }
                model.ListChip = chips.Select(w => items[w.Menu.Id]).ToList();
                return Result<MenuWeekListModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeeks: ", ex.ToString()));
                throw;
            }
        }

        private static string DowShort(int day) => day == 7 ? "CN" : $"T{day + 1}";

        /// <summary>Số của từng tuần – dùng cùng hàm dựng chi tiết tuần (ô, lặp, FC, menu thêm theo khách) + đổi món, suất đã đặt, người duyệt.</summary>
        private async Task<Dictionary<Guid, MenuWeekListItemModel>> WeekItemsAsync(List<WeekPick> weeks, DateTime thisMonday, DateTime nextMonday)
        {
            var db = _unitOfWork.DbContext;
            var result = new Dictionary<Guid, MenuWeekListItemModel>();
            if (weeks.Count == 0)
            {
                return result;
            }
            DateTime dFrom = weeks.Min(w => w.Monday), dTo = weeks.Max(w => w.Monday).AddDays(7);
            var ids = weeks.Select(w => w.Menu.Id).ToList();
            var changes = await db.MenuChangeRequest.AsNoTracking().Where(r => !r.IsDeleted && r.MenuId != null && ids.Contains(r.MenuId.Value)
                    && (r.RequestStatus == MenuChangeStatus.Approved || r.RequestStatus == MenuChangeStatus.Pending))
                .Select(r => new { MenuId = r.MenuId!.Value, r.MealDate }).ToListAsync();
            var orders = await (from o in db.Order.AsNoTracking()
                                join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                                where !o.IsDeleted && !l.IsDeleted && o.Status != OrderStatus.Cancelled && o.MealDate >= dFrom && o.MealDate < dTo && l.Quantity > 0
                                select new { o.MealDate, l.Quantity }).ToListAsync();
            var userIds = weeks.Select(w => w.Menu.CreatedBy).ToList();
            var names = await CommonAccess.UserNamesAsync(db, userIds);
            // PERF-1 đợt 3: đọc trước một lần cho mọi tuần của trang; BuildWeekAsync (cùng hàm chi tiết tuần) lấy từ đây thay vì ~20 câu SQL / tuần.
            _weekPre = await PrefetchWeeksAsync(weeks.Select(w => w.Monday).ToList());
            try
            {
                foreach (var w in weeks)
                {
                    var week = await BuildWeekAsync(w.Monday);
                    var marks = ParseMarks(w.Menu.Note);
                    var approve = marks.LastOrDefault(x => x.Mark == ApprovePublishMark || x.Mark == ApproveMark);
                    DateTime end = w.Monday.AddDays(7);
                    result[w.Menu.Id] = new MenuWeekListItemModel
                    {
                        WeekStart = w.Monday, WeekNo = ISOWeek.GetWeekOfYear(w.Monday), MenuId = w.Menu.Id, MenuCode = w.Menu.Code,
                        WeekState = w.State, WeekStateName = ListStateLabel(w.State), IsPast = w.Past, IsCurrent = w.Monday == thisMonday, IsNext = w.Monday == nextMonday,
                        // Chi tiết đọc đúng thực đơn này (cùng thứ tự chọn) → ô / lặp / FC / menu thêm khớp màn chi tiết.
                        TotalCells = week.MenuId == w.Menu.Id ? week.ListSetCell.Count : MenuSetRules.Meals.Length * 7,
                        FilledCells = week.MenuId == w.Menu.Id ? week.ListSetCell.Count(c => c.ListDish.Count > 0) : 0,
                        RepeatCells = week.MenuId == w.Menu.Id ? week.RepeatCells : 0,
                        // TDM-3 (D-224 b): cột Kiểu lập + số cảnh báo (không tính bữa Không phục vụ).
                        BuildMode = ModeOf(w.Menu), BuildModeName = ModeName(ModeOf(w.Menu)), WarnCount = week.MenuId == w.Menu.Id ? week.ListWarn.Count(x => x.Kind != WarnNoServe) : 0,
                        AvgFcPct = week.MenuId == w.Menu.Id ? week.AvgFcPct : null,
                        ExtraLocationCount = week.MenuId == w.Menu.Id ? week.ListExtra.Select(x => (x.CustomerName, x.LocationName)).Distinct().Count() : 0,
                        ChangeCount = changes.Count(c => c.MenuId == w.Menu.Id && c.MealDate >= w.Monday && c.MealDate < end),
                        OrderedMeals = orders.Where(o => o.MealDate >= w.Monday && o.MealDate < end).Sum(o => o.Quantity),
                        CreatedByName = w.Menu.CreatedBy is { } cb ? names.GetValueOrDefault(cb) : null,
                        CreatedDate = w.Menu.CreatedDate,
                        ApprovedBy = approve?.By, ApprovedAt = approve?.At,
                        ListCell = week.MenuId != w.Menu.Id ? [] : week.ListSetCell.Where(x => x.ListDish.Count > 0).OrderBy(x => x.Day).ThenBy(x => MealRank(x.MealType))
                            .Select(x => new MenuWeekListCellModel
                            {
                                Day = x.Day, MealType = x.MealType, Label = $"{DowShort(x.Day)} {MealName(x.MealType)}", SetName = x.SetName,
                                ListDish = x.ListDish.Select(d => d.ChangedDishName ?? d.DishName).Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!).ToList(),
                            }).ToList(),
                    };
                }
            }
            finally
            {
                _weekPre = null;
            }
            return result;
        }
    }
}
