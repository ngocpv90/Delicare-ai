using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// UI-6.11 (D-89): thực đơn tuần – một thực đơn chung / tuần (D-90). Lưới buổi → lựa chọn (SequenceNo) → nhóm món (DishCategory) × 7 ngày, mỗi ô một MenuLine.
    /// Đánh dấu: ô trống · món chưa có công thức khóa · suất FC% vượt <c>KpiIngredientToRevenueMaxPct</c> · món chính trùng trong 7 ngày (gồm cuối tuần trước, chỉ cảnh báo).
    /// Giá vốn món = <c>Dish.StandardCost</c> × khẩu phần; giá bán = đơn giá loại suất bình quân các hợp đồng hiệu lực. Tự lập nháp = nhân bản tuần N − <c>MenuCycleWeeks</c>.
    /// Không thêm bảng / cột.
    /// </summary>
    public partial class MenuService
    {
        public const string FlagEmpty = "EMPTY", FlagNoRecipe = "NO_RECIPE", FlagDuplicate = "DUPLICATE";
        private static readonly string[] WeekMealOrder = ["SANG", "TRUA", "TOI", "DEM"];

        /// <summary>Khung trống mẫu chuẩn (D-89): buổi → số lựa chọn + nhóm món (tên DishCategory).</summary>
        private static readonly Dictionary<string, (int Options, string[] Groups)> BlankTemplate = new(StringComparer.OrdinalIgnoreCase)
        {
            ["SANG"] = (3, ["Món chính", "Ăn kèm", "Đồ uống"]),
            ["TRUA"] = (1, ["Món chính 1", "Món chính 2", "Món phụ", "Rau", "Canh", "Cơm", "Tráng miệng"]),
            ["TOI"] = (1, ["Món chính 1", "Món chính 2", "Món phụ", "Rau", "Canh", "Cơm", "Tráng miệng"]),
            ["DEM"] = (1, ["Món chính", "Đồ uống"]),
        };

        private static bool IsMainCategory(string? name) => name != null && name.Contains("chính", StringComparison.OrdinalIgnoreCase);

        private async Task<Menu?> WeekMenuAsync(DateTime monday)
            => await _unitOfWork.DbContext.Menu.AsNoTracking()
                .Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common && m.Status != MenuStatus.Expired
                    && (m.EffectiveFrom == null || m.EffectiveFrom <= monday.AddDays(6)) && (m.EffectiveTo == null || m.EffectiveTo >= monday))
                .OrderByDescending(m => m.EffectiveFrom == monday).ThenByDescending(m => m.EffectiveFrom == null || m.EffectiveFrom <= monday)
                .ThenByDescending(m => m.Status == MenuStatus.Published).ThenByDescending(m => m.EffectiveFrom).ThenByDescending(m => m.CreatedDate).FirstOrDefaultAsync();

        private async Task<Dictionary<string, decimal>> MealPricesAsync(DateTime monday)
        {
            DateTime end = monday.AddDays(7);
            var rows = await (from cm in _unitOfWork.DbContext.ContractMeal.AsNoTracking()
                              join c in _unitOfWork.DbContext.Contract.AsNoTracking() on cm.ContractId equals c.Id
                              // REAL-1 (D-129): bỏ hợp đồng của khách đã xóa mềm (khách [DEMO] đã dọn) – không kéo giá suất bình quân.
                              join cu in _unitOfWork.DbContext.Customer.AsNoTracking() on c.CustomerId equals cu.Id
                              where !cm.IsDeleted && !c.IsDeleted && !cu.IsDeleted && c.Status == ContractStatus.Active && c.EffectiveFrom < end && (c.EffectiveTo == null || c.EffectiveTo >= monday)
                                    && cm.MealType != null && cm.UnitPrice != null && cm.UnitPrice > 0
                              select new { cm.MealType, cm.UnitPrice }).ToListAsync();
            return rows.GroupBy(r => r.MealType!.ToUpperInvariant()).ToDictionary(g => g.Key, g => Math.Round(g.Average(r => r.UnitPrice!.Value), 0));
        }

        private sealed record DishInfo(Guid Id, string? Name, Guid? CategoryId, decimal? Cost, bool HasRecipe);

        private async Task<Dictionary<Guid, DishInfo>> DishInfoAsync(IEnumerable<Guid> ids)
        {
            var list = ids.Distinct().ToList();
            var db = _unitOfWork.DbContext;
            var locked = (await db.Recipe.AsNoTracking().Where(r => list.Contains(r.DishId) && !r.IsDeleted && r.Status == RecipeStatus.Locked).Select(r => r.DishId).Distinct().ToListAsync()).ToHashSet();
            return await db.Dish.AsNoTracking().Where(d => list.Contains(d.Id))
                .Select(d => new { d.Id, d.Name, Cat = d.DishCategoryId ?? d.CategoryId, d.StandardCost })
                .ToDictionaryAsync(d => d.Id, d => new DishInfo(d.Id, d.Name, d.Cat, d.StandardCost, locked.Contains(d.Id)));
        }

        public async Task<IResult<MenuWeekModel>> GetWeek(MenuWeekRequest request)
        {
            try
            {
                DateTime monday = OrderService.MondayOf(request.WeekStart ?? _clock.Today.AddDays(7));
                var model = await BuildWeekAsync(monday);
                return Result<MenuWeekModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeek: ", ex.ToString()));
                throw;
            }
        }

        private async Task<MenuWeekModel> BuildWeekAsync(DateTime monday)
        {
            var db = _unitOfWork.DbContext;
            var model = new MenuWeekModel
            {
                WeekStart = monday, PublishDeadline = monday.AddDays(-4), LockAt = MenuWeekLock.Enabled(_rules) ? MenuWeekLock.LockAtOf(_rules, monday) : null, ListDate = Enumerable.Range(0, 7).Select(i => monday.AddDays(i)).ToList(),
                FcTargetPct = _rules.KpiIngredientToRevenueMaxPct,
            };
            DateTime end = monday.AddDays(7);
            model.CustomerCount = await db.Contract.AsNoTracking().Where(c => !c.IsDeleted && c.Status == ContractStatus.Active && c.EffectiveFrom < end && (c.EffectiveTo == null || c.EffectiveTo >= monday))
                .Select(c => c.CustomerId).Distinct().CountAsync();
            var menu = await WeekMenuAsync(monday);
            var prices = await MealPricesAsync(monday);
            var categories = await db.DishCategory.AsNoTracking().Where(c => !c.IsDeleted).Select(c => new { c.Id, c.Name }).ToListAsync();
            string? CatName(Guid? id) => id is { } g ? categories.FirstOrDefault(c => c.Id == g)?.Name : null;
            var lines = menu == null ? [] : await db.MenuLine.AsNoTracking().Where(l => l.MenuId == menu.Id && !l.IsDeleted && l.DayOfWeek >= 1 && l.DayOfWeek <= 7).ToListAsync();
            // Tuần trước (để đánh dấu món chính trùng qua cuối tuần).
            var prevMenu = await WeekMenuAsync(monday.AddDays(-7));
            var prevLines = prevMenu == null || prevMenu.Id == menu?.Id ? [] : await db.MenuLine.AsNoTracking().Where(l => l.MenuId == prevMenu.Id && !l.IsDeleted && l.DayOfWeek >= 5).ToListAsync();
            var dishes = await DishInfoAsync(lines.Select(l => l.DishId).Concat(prevLines.Select(l => l.DishId)));
            if (menu != null)
            {
                model.MenuId = menu.Id;
                model.MenuCode = menu.Code;
                model.Status = menu.Status;
                model.StatusName = menu.Status switch { MenuStatus.Draft => "Nháp", MenuStatus.Approved => "Đã duyệt", MenuStatus.Published => "Đã công bố", MenuStatus.Expired => "Hết hiệu lực", _ => menu.Status };
                model.Editable = menu.Status == MenuStatus.Draft;
                // SCB-3.3b (D-162 h): quá giờ khóa thực đơn tuần → không sửa ô nữa (vẫn gửi duyệt được); nhãn khóa cho giao diện.
                if (model.Editable && WeekLockError(menu) is { } lockText)
                {
                    model.Editable = false;
                    model.LockNote = lockText;
                }
                model.SourceNote = menu.Note;
            }
            var meals = lines.Select(l => (l.MealType ?? string.Empty).ToUpperInvariant()).Where(m => m.Length > 0).Distinct().ToList();
            foreach (var m in WeekMealOrder)
            {
                if (!meals.Contains(m) && (menu == null || prices.ContainsKey(m)))
                {
                    meals.Add(m);
                }
            }
            decimal fcSum = 0m;
            int fcN = 0;
            foreach (string mealType in meals.OrderBy(MealRank))
            {
                var meal = new MenuWeekMealModel { MealType = mealType, MealName = MealLabel(mealType), Price = prices.TryGetValue(mealType, out var p) ? p : null };
                var ml = lines.Where(l => string.Equals(l.MealType, mealType, StringComparison.OrdinalIgnoreCase)).ToList();
                var options = ml.Select(l => l.SequenceNo ?? 1).Distinct().OrderBy(x => x).ToList();
                if (options.Count == 0)
                {
                    options = Enumerable.Range(1, BlankTemplate.TryGetValue(mealType, out var t0) ? t0.Options : 1).ToList();
                }
                foreach (int opt in options)
                {
                    var ol = ml.Where(l => (l.SequenceNo ?? 1) == opt).ToList();
                    var option = new MenuWeekOptionModel { OptionNo = opt };
                    // Nhóm món: theo nhóm của món trong các ô (thứ tự SortOrder); thực đơn chưa có món → khung mẫu chuẩn.
                    var rowCats = ol.OrderBy(l => l.SortOrder).Select(l => dishes.TryGetValue(l.DishId, out var d) ? d.CategoryId : null).Distinct().ToList();
                    if (rowCats.Count == 0 && BlankTemplate.TryGetValue(mealType, out var t))
                    {
                        rowCats = t.Groups.Select(g => (Guid?)categories.FirstOrDefault(c => string.Equals(c.Name, g, StringComparison.OrdinalIgnoreCase))?.Id).ToList();
                        if (rowCats.All(c => c == null))
                        {
                            rowCats = [null];
                        }
                    }
                    var templateNames = BlankTemplate.TryGetValue(mealType, out var tn) ? tn.Groups : [];
                    int ri = 0;
                    // REAL-1 (D-129): mỗi nhóm có số dòng = số món nhiều nhất của nhóm trong 1 ngày (Slot 0, 1, …).
                    var rowSlots = rowCats.SelectMany(cat => Enumerable.Range(0, Math.Max(1, ol.Where(l => (dishes.TryGetValue(l.DishId, out var d) ? d.CategoryId : null) == cat)
                        .GroupBy(l => l.DayOfWeek).Select(g => g.Count()).DefaultIfEmpty(0).Max())).Select(slot => (cat, slot))).ToList();
                    foreach (var (cat, slot) in rowSlots)
                    {
                        var row = new MenuWeekRowModel { CategoryId = cat, Slot = slot, CategoryName = CatName(cat) ?? (ol.Count == 0 && ri < templateNames.Length ? templateNames[ri] : "Món") };
                        ri++;
                        for (int day = 1; day <= 7; day++)
                        {
                            var line = ol.Where(l => l.DayOfWeek == day && (dishes.TryGetValue(l.DishId, out var d) ? d.CategoryId : null) == cat).OrderBy(l => l.SortOrder).ThenBy(l => l.CreatedDate).ElementAtOrDefault(slot);
                            var cell = new MenuWeekCellModel { Day = day };
                            if (line == null)
                            {
                                // REAL-1: dòng thêm của nhóm (Slot ≥ 1 – số món đổi theo ngày) để trống không phải "ô trống" chặn gửi duyệt.
                                cell.Flag = slot == 0 ? FlagEmpty : null;
                            }
                            else
                            {
                                var d = dishes.GetValueOrDefault(line.DishId);
                                cell.LineId = line.Id;
                                cell.DishId = line.DishId;
                                cell.DishName = d?.Name;
                                cell.Cost = d?.Cost is { } c ? Math.Round(c * (line.PortionQty ?? 1m), 0) : null;
                                if (d is { HasRecipe: false })
                                {
                                    cell.Flag = FlagNoRecipe;
                                }
                                else if (IsMainCategory(row.CategoryName) && IsDuplicateMain(line.DishId, day, mealType, lines, prevLines))
                                {
                                    cell.Flag = FlagDuplicate;
                                }
                            }
                            row.ListCell.Add(cell);
                        }
                        option.ListRow.Add(row);
                    }
                    for (int day = 1; day <= 7; day++)
                    {
                        decimal cost = ol.Where(l => l.DayOfWeek == day).Sum(l => (dishes.GetValueOrDefault(l.DishId)?.Cost ?? 0m) * (l.PortionQty ?? 1m));
                        // UI-6.27 (D-108): món chưa có giá thành chuẩn → ngày "thiếu giá", không tính FC (không tính sai bằng cách coi giá 0).
                        int missing = ol.Count(l => l.DayOfWeek == day && dishes.GetValueOrDefault(l.DishId)?.Cost == null);
                        option.ListMissingCost.Add(missing);
                        option.ListCost.Add(Math.Round(cost, 0));
                        decimal? fc = missing == 0 && meal.Price is > 0 && cost > 0 ? Math.Round(cost / meal.Price.Value * 100m, 1) : null; // món chưa có giá vốn chuẩn → không tính FC
                        option.ListFcPct.Add(fc);
                        if (fc is { } f)
                        {
                            fcSum += f;
                            fcN++;
                            if (f > model.FcTargetPct)
                            {
                                model.FcOver++;
                                model.ListFcOver.Add(new MenuWeekFcOverModel
                                {
                                    Date = monday.AddDays(day - 1), MealType = mealType, MealName = meal.MealName, OptionNo = option.OptionNo,
                                    Cost = Math.Round(cost, 0), Price = meal.Price, FcPct = f, DiffPct = f - model.FcTargetPct,
                                });
                            }
                        }
                    }
                    meal.ListOption.Add(option);
                }
                model.ListMeal.Add(meal);
            }
            if (menu != null)
            {
                // UI-6.13 (D-91): đổi món cho mọi khách (yêu cầu không gắn đơn) – ô hiện món mới + dấu "đã đổi"; chờ duyệt → dấu chờ.
                var changes = await db.MenuChangeRequest.AsNoTracking().Where(r => !r.IsDeleted && r.MenuId == menu.Id && r.OrderId == null && r.MealDate >= monday && r.MealDate < end
                    && (r.RequestStatus == MenuChangeStatus.Approved || r.RequestStatus == MenuChangeStatus.Pending)).ToListAsync();
                var newIds = changes.Where(c => c.RequestedDishId != null).Select(c => c.RequestedDishId!.Value).Distinct().ToList();
                var newNames = await db.Dish.AsNoTracking().Where(d => newIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
                foreach (var meal in model.ListMeal)
                {
                    foreach (var cell in meal.ListOption.SelectMany(o => o.ListRow).SelectMany(r => r.ListCell).Where(c => c.DishId != null))
                    {
                        var ch = changes.Where(c => c.OriginalDishId == cell.DishId && MenuDayOf(c.MealDate) == cell.Day).OrderByDescending(c => c.CreatedDate).FirstOrDefault();
                        if (ch == null)
                        {
                            continue;
                        }
                        if (ch.RequestStatus == MenuChangeStatus.Pending)
                        {
                            cell.ChangePending = true;
                            continue;
                        }
                        cell.ChangedDishName = ch.RequestedDishId is { } n ? newNames.GetValueOrDefault(n) : null;
                        cell.ChangeNote = $"Đã đổi từ {cell.DishName} ({ch.RequestNo}) – {ch.Reason}";
                    }
                }
            }
            var cells = model.ListMeal.SelectMany(m => m.ListOption).SelectMany(o => o.ListRow).SelectMany(r => r.ListCell).ToList();
            model.EmptyCells = cells.Count(c => c.Flag == FlagEmpty);
            model.MissingRecipe = cells.Count(c => c.Flag == FlagNoRecipe);
            model.DuplicateMain = cells.Count(c => c.Flag == FlagDuplicate);
            model.AvgFcPct = fcN > 0 ? Math.Round(fcSum / fcN, 1) : null;
            model.ListFcOver = [.. model.ListFcOver.OrderByDescending(x => x.FcPct).ThenBy(x => x.Date).ThenBy(x => MealRank(x.MealType)).ThenBy(x => x.OptionNo)];
            model.FcOverMaxPct = model.ListFcOver.FirstOrDefault()?.FcPct;
            model.FcOverSummary = FcOverText(model);
            if (menu != null)
            {
                (model.SubmittedAt, model.SubmitNote) = LastSubmit(menu.Note);
                model.SourceNote = StripMarks(menu.Note);
            }
            model.CanSubmit = menu != null && model.Editable && model.EmptyCells == 0 && model.MissingRecipe == 0 && (model.FcOver == 0 || !_rules.MenuFcBlocksSubmit); // MENU-FC: FC vượt chỉ cảnh báo khi tắt cờ
            return model;
        }

        /// <summary>Món chính trùng: cùng món ở ngày khác trong 7 ngày (tuần này hoặc thứ Năm – Chủ nhật tuần trước, cách &lt; 7 ngày), cùng buổi.</summary>
        private static bool IsDuplicateMain(Guid dishId, int day, string mealType, List<MenuLine> week, List<MenuLine> prev)
            => week.Any(l => l.DishId == dishId && l.DayOfWeek != day && string.Equals(l.MealType, mealType, StringComparison.OrdinalIgnoreCase))
               || prev.Any(l => l.DishId == dishId && string.Equals(l.MealType, mealType, StringComparison.OrdinalIgnoreCase) && day + 7 - (l.DayOfWeek ?? 0) < 7);

        // ------------------------------------------------------------------ MENU-FC-1 (D-196): FC vượt chỉ cảnh báo – COO thấy ở mọi chỗ duyệt
        /// <summary>Dấu dòng gửi duyệt / duyệt ghi trong Menu.Note (không thêm cột – GAP: Menu chưa có cột ghi chú gửi duyệt).</summary>
        internal const string SubmitMark = "[Gửi duyệt ", ApproveMark = "[Duyệt ";
        private static readonly string[] DayNames = ["thứ Hai", "thứ Ba", "thứ Tư", "thứ Năm", "thứ Sáu", "thứ Bảy", "Chủ nhật"];

        /// <summary>Câu dùng chung cho màn duyệt, Việc của tôi, bot: "n suất FC vượt mục tiêu y % (cao nhất x % – Trưa thứ Tư 17/12)"; không vượt → null.</summary>
        public static string? FcOverText(MenuWeekModel w)
        {
            var top = w.ListFcOver.FirstOrDefault();
            if (w.FcOver <= 0 || top == null)
            {
                return null;
            }
            int dow = ((int)top.Date.DayOfWeek + 6) % 7;
            string meal = string.IsNullOrEmpty(top.MealName) ? string.Empty : char.ToUpper(top.MealName[0]) + top.MealName[1..].ToLower(System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));
            return $"{w.FcOver} suất FC vượt mục tiêu {ProductionRules.NumVi(w.FcTargetPct)} % (cao nhất {ProductionRules.NumVi(top.FcPct)} % – {meal} {DayNames[dow]} {top.Date:dd/MM})";
        }

        /// <summary>Tin bot / chuông gửi COO khi Kế hoạch gửi duyệt – cùng câu FC với màn duyệt.</summary>
        public static string SubmitText(MenuWeekModel w, string? code)
        {
            var sb = new System.Text.StringBuilder($"🍽 Thực đơn chung tuần {w.WeekStart:dd/MM} ({code}) đã hoàn thiện – mời duyệt trước thứ Năm {w.PublishDeadline:dd/MM}.");
            if (w.FcOverSummary != null)
            {
                sb.Append(" FC vượt: ").Append(w.FcOverSummary).Append(" – xem chi tiết trước khi Duyệt.");
            }
            if (w.DuplicateMain > 0)
            {
                sb.Append($" Lưu ý {w.DuplicateMain} ô món chính trùng.");
            }
            if (!string.IsNullOrWhiteSpace(w.SubmitNote))
            {
                sb.Append(" Ghi chú người gửi: ").Append(w.SubmitNote);
            }
            return sb.ToString();
        }

        /// <summary>Lần gửi duyệt gần nhất trong Menu.Note: dòng "[Gửi duyệt dd/MM/yyyy HH:mm] ghi chú".</summary>
        internal static (DateTime? At, string? Note) LastSubmit(string? note)
        {
            var line = (note ?? string.Empty).Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.StartsWith(SubmitMark, StringComparison.Ordinal));
            if (line == null)
            {
                return (null, null);
            }
            int close = line.IndexOf(']');
            if (close < 0)
            {
                return (null, null);
            }
            DateTime? at = DateTime.TryParseExact(line[SubmitMark.Length..close], "dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var t) ? t : null;
            string rest = line[(close + 1)..].Trim();
            return (at, rest.Length > 0 ? rest : null);
        }

        /// <summary>Ghi chú thực đơn bỏ các dòng gửi duyệt / duyệt (đã hiện riêng).</summary>
        internal static string? StripMarks(string? note)
        {
            var keep = (note ?? string.Empty).Split('\n').Where(l => !l.TrimStart().StartsWith(SubmitMark, StringComparison.Ordinal) && !l.TrimStart().StartsWith(ApproveMark, StringComparison.Ordinal));
            string s = string.Join("\n", keep).Trim();
            return s.Length > 0 ? s : null;
        }

        /// <summary>
        /// Duyệt thực đơn chung tuần còn FC vượt (chỉ cảnh báo) → câu lưu vết ghi vào Menu.Note (AuditChange tự ghi).
        /// Không chặn ô trống / thiếu công thức ở máy chủ (giữ hành vi cũ của Menu/Approve – thực đơn chung chỉ vài ngày vẫn duyệt được từ danh sách);
        /// màn Thực đơn tuần khóa nút Duyệt theo CanSubmit, Gửi duyệt chặn ở máy chủ.
        /// </summary>
        private async Task<(string? Error, string? FcNote)> ApproveWeekCheckAsync(Menu menu)
        {
            if (!MenuScope.IsCommon(menu.MenuType) || menu.EffectiveFrom == null)
            {
                return (null, null);
            }
            var w = await BuildWeekAsync(OrderService.MondayOf(menu.EffectiveFrom.Value));
            if (w.MenuId != menu.Id)
            {
                return (null, null);
            }
            return (null, w.FcOverSummary != null
                ? $"{ApproveMark}{_clock.Now.ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}] Duyệt với {w.FcOverSummary}"
                : null);
        }

        /// <param name="edit">SCB-3.3b (D-162 h): sửa ô / chép / điền dòng – chặn sau giờ khóa thực đơn tuần; gửi duyệt (false) vẫn được.</param>
        private async Task<(Menu? Menu, string? Error)> EditableMenuAsync(Guid menuId, bool edit = true)
        {
            var menu = await _unitOfWork.DbContext.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == menuId && !m.IsDeleted);
            return menu == null ? (null, ConstantHelper.Message.RecordNotFoundMessage)
                : menu.Status != MenuStatus.Draft ? (null, ConstantHelper.Message.MenuWeekNotDraft)
                : edit && WeekLockError(menu) is { } locked ? (null, locked)
                : (menu, null);
        }

        /// <summary>SCB-3.3b: thực đơn của tuần đã qua giờ khóa (Menu:WeeklyLockTime) → thông báo; null = sửa được.</summary>
        private string? WeekLockError(Menu menu)
        {
            DateTime monday = MenuWeekLock.MondayOf(menu.EffectiveFrom ?? _clock.Today);
            return MenuWeekLock.IsLocked(_rules, _clock.Now, monday)
                ? string.Format(ConstantHelper.Message.MenuWeekLockedEdit, monday.ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture),
                    MenuWeekLock.LockAtOf(_rules, monday)!.Value.ToString("HH:mm dd/MM", System.Globalization.CultureInfo.InvariantCulture))
                : null;
        }

        private static int MealSort(string? meal) => MealRank(meal) * 100;

        /// <summary>Lưu 1 ô (tạo / đổi / xóa MenuLine) – chỉ thực đơn Nháp. Món phải đang dùng.</summary>
        public async Task<IResult<MenuWeekModel>> SaveCell(MenuCellRequest request)
        {
            try
            {
                var (menu, error) = await EditableMenuAsync(request.MenuId);
                if (error != null)
                {
                    return Result<MenuWeekModel>.Fail(error);
                }
                if (request.Day < 1 || request.Day > 7 || string.IsNullOrWhiteSpace(request.MealType))
                {
                    return Result<MenuWeekModel>.Fail(ConstantHelper.Message.MenuCellInvalid);
                }
                string mealType = request.MealType.Trim().ToUpperInvariant();
                await ApplyCellAsync(menu!.Id, mealType, Math.Max(1, request.OptionNo), request.CategoryId, request.Day, request.DishId, Math.Max(0, request.Slot));
                await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                return Result<MenuWeekModel>.Success(await BuildWeekAsync(OrderService.MondayOf(menu.EffectiveFrom ?? _clock.Today)), ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveCell: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Đặt món cho ô (buổi, lựa chọn, nhóm, dòng thứ slot trong nhóm, ngày): ô đã có món → đổi / xóa; chưa có → thêm. Chưa commit.</summary>
        private async Task ApplyCellAsync(Guid menuId, string mealType, int option, Guid? categoryId, int day, Guid? dishId, int slot = 0)
        {
            var db = _unitOfWork.DbContext;
            var existing = await db.MenuLine.Where(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == mealType && (l.SequenceNo ?? 1) == option && l.DayOfWeek == day).ToListAsync();
            var info = await DishInfoAsync(existing.Select(l => l.DishId).Concat(dishId is { } x ? [x] : []));
            // REAL-1 (D-129): nhiều dòng cùng nhóm (2 món chính, bánh + trứng + sữa) – dòng thứ slot theo SortOrder.
            var line = existing.Where(l => (info.GetValueOrDefault(l.DishId)?.CategoryId) == categoryId).OrderBy(l => l.SortOrder).ThenBy(l => l.CreatedDate).ElementAtOrDefault(slot);
            if (dishId == null)
            {
                if (line != null)
                {
                    line.IsDeleted = true;
                    _unitOfWork.MenuLineRepository.Update(line);
                }
                return;
            }
            if (line != null)
            {
                line.DishId = dishId.Value;
                _unitOfWork.MenuLineRepository.Update(line);
                return;
            }
            int sort = MealSort(mealType) + existing.Count;
            _unitOfWork.MenuLineRepository.Add(new MenuLine
            {
                Id = Guid.NewGuid(), MenuId = menuId, DishId = dishId.Value, MealType = mealType, SequenceNo = option, DayOfWeek = day, SortOrder = sort, PortionQty = 1, IsRequired = true,
            });
        }

        /// <summary>Điền cả hàng: 7 ngày cùng món cho (buổi, lựa chọn, nhóm).</summary>
        public async Task<IResult<MenuWeekModel>> FillRow(MenuFillRowRequest request)
        {
            try
            {
                var (menu, error) = await EditableMenuAsync(request.MenuId);
                if (error != null)
                {
                    return Result<MenuWeekModel>.Fail(error);
                }
                string mealType = (request.MealType ?? string.Empty).Trim().ToUpperInvariant();
                for (int day = 1; day <= 7; day++)
                {
                    await ApplyCellAsync(menu!.Id, mealType, Math.Max(1, request.OptionNo), request.CategoryId, day, request.DishId, Math.Max(0, request.Slot));
                    await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                }
                return Result<MenuWeekModel>.Success(await BuildWeekAsync(OrderService.MondayOf(menu!.EffectiveFrom ?? _clock.Today)), ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " FillRow: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Chép cả cột ngày (mọi buổi) sang ngày khác – ngày đích bị thay toàn bộ.</summary>
        public async Task<IResult<MenuWeekModel>> CopyDay(MenuCopyDayRequest request)
        {
            try
            {
                var (menu, error) = await EditableMenuAsync(request.MenuId);
                if (error != null)
                {
                    return Result<MenuWeekModel>.Fail(error);
                }
                if (request.FromDay is < 1 or > 7 || request.ToDay is < 1 or > 7 || request.FromDay == request.ToDay)
                {
                    return Result<MenuWeekModel>.Fail(ConstantHelper.Message.MenuCellInvalid);
                }
                var db = _unitOfWork.DbContext;
                var all = await db.MenuLine.Where(l => l.MenuId == menu!.Id && !l.IsDeleted && (l.DayOfWeek == request.FromDay || l.DayOfWeek == request.ToDay)).ToListAsync();
                foreach (var l in all.Where(l => l.DayOfWeek == request.ToDay))
                {
                    l.IsDeleted = true;
                    _unitOfWork.MenuLineRepository.Update(l);
                }
                foreach (var l in all.Where(l => l.DayOfWeek == request.FromDay))
                {
                    _unitOfWork.MenuLineRepository.Add(new MenuLine
                    {
                        Id = Guid.NewGuid(), MenuId = l.MenuId, DishId = l.DishId, MealType = l.MealType, SequenceNo = l.SequenceNo, PortionQty = l.PortionQty, IsRequired = l.IsRequired,
                        DayOfWeek = request.ToDay, SortOrder = l.SortOrder, StandardQuantity = l.StandardQuantity, Note = l.Note,
                    });
                }
                await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                return Result<MenuWeekModel>.Success(await BuildWeekAsync(OrderService.MondayOf(menu!.EffectiveFrom ?? _clock.Today)), ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CopyDay: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// 5 gợi ý cho ô: cùng nhóm món → có công thức khóa → chưa dùng trong <c>MenuNoRepeatDays</c> (14) ngày → giữ FC% suất trong mục tiêu; kèm giá vốn + FC% mới.
        /// Có <c>Search</c> → tìm theo tên trong mọi món đang dùng (vẫn xếp như trên).
        /// </summary>
        public async Task<IResults<MenuDishSuggestionModel>> SuggestDish(MenuSuggestRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var menu = await db.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == request.MenuId && !m.IsDeleted);
                if (menu == null)
                {
                    return new Results<MenuDishSuggestionModel> { ResponseCode = 400, ResponseMessage = ConstantHelper.Message.RecordNotFoundMessage };
                }
                string mealType = (request.MealType ?? string.Empty).ToUpperInvariant();
                DateTime monday = OrderService.MondayOf(request.WeekStart ?? menu.EffectiveFrom ?? _clock.Today), date = monday.AddDays(Math.Clamp(request.Day, 1, 7) - 1);
                string? q = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
                var candidates = await db.Dish.AsNoTracking()
                    .Where(d => !d.IsDeleted && (d.Status == null || d.Status == "Active") && (d.Code == null || !d.Code.StartsWith(PackagingNormService.DishPrefix)) && (q == null ? (request.CategoryId == null || (d.DishCategoryId ?? d.CategoryId) == request.CategoryId) : d.Name!.Contains(q)))
                    .Select(d => d.Id).Take(400).ToListAsync();
                if (candidates.Count < 5 && q == null)
                {
                    candidates.AddRange(await db.Dish.AsNoTracking().Where(d => !d.IsDeleted && (d.Status == null || d.Status == "Active") && (d.Code == null || !d.Code.StartsWith(PackagingNormService.DishPrefix)) && !candidates.Contains(d.Id)).Select(d => d.Id).Take(200).ToListAsync());
                }
                var info = await DishInfoAsync(candidates);
                // Ngày dùng gần nhất của món trong 14 ngày trước ô (mọi thực đơn chung).
                int noRepeat = Math.Max(1, _rules.MenuNoRepeatDays);
                DateTime since = date.AddDays(-noRepeat);
                var recentMenus = await db.Menu.AsNoTracking().Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common && m.Status != MenuStatus.Expired
                    && (m.EffectiveFrom == null || m.EffectiveFrom < date) && (m.EffectiveTo == null || m.EffectiveTo >= since)).Select(m => new { m.Id, m.EffectiveFrom }).ToListAsync();
                var recentIds = recentMenus.Select(m => m.Id).ToList();
                var recentLines = await db.MenuLine.AsNoTracking().Where(l => recentIds.Contains(l.MenuId) && !l.IsDeleted && candidates.Contains(l.DishId)).Select(l => new { l.MenuId, l.DishId, l.DayOfWeek }).ToListAsync();
                var lastUsed = new Dictionary<Guid, int>();
                foreach (var l in recentLines)
                {
                    var mm = recentMenus.First(m => m.Id == l.MenuId);
                    DateTime mon = OrderService.MondayOf(mm.EffectiveFrom ?? since);
                    for (DateTime d0 = mon; d0 < date; d0 = d0.AddDays(7))
                    {
                        DateTime used = d0.AddDays((l.DayOfWeek ?? 1) - 1);
                        if (used >= since && used < date)
                        {
                            int days = (date - used).Days;
                            lastUsed[l.DishId] = lastUsed.TryGetValue(l.DishId, out var o) ? Math.Min(o, days) : days;
                        }
                    }
                }
                var prices = await MealPricesAsync(monday);
                decimal? price = prices.TryGetValue(mealType, out var p) ? p : null;
                var optLines = await db.MenuLine.AsNoTracking().Where(l => l.MenuId == menu.Id && !l.IsDeleted && l.MealType == mealType && (l.SequenceNo ?? 1) == request.OptionNo && l.DayOfWeek == request.Day).ToListAsync();
                var optInfo = await DishInfoAsync(optLines.Select(l => l.DishId));
                decimal others = optLines.Where(l => optInfo.GetValueOrDefault(l.DishId)?.CategoryId != request.CategoryId).Sum(l => (optInfo.GetValueOrDefault(l.DishId)?.Cost ?? 0m) * (l.PortionQty ?? 1m));
                var catNames = await db.DishCategory.AsNoTracking().Select(c => new { c.Id, c.Name }).ToDictionaryAsync(c => c.Id, c => c.Name);
                var list = info.Values.Select(d =>
                {
                    decimal? fc = price is > 0 && others + (d.Cost ?? 0m) > 0 ? Math.Round((others + (d.Cost ?? 0m)) / price.Value * 100m, 1) : null; // chưa có giá vốn → không tính FC
                    return new
                    {
                        Model = new MenuDishSuggestionModel
                        {
                            DishId = d.Id, DishName = d.Name, CategoryName = d.CategoryId is { } c ? catNames.GetValueOrDefault(c) : null, Cost = d.Cost, NewFcPct = fc, HasRecipe = d.HasRecipe,
                            DaysSinceUsed = lastUsed.TryGetValue(d.Id, out var u) ? u : null,
                        },
                        Same = request.CategoryId != null && d.CategoryId == request.CategoryId,
                        FcOk = fc == null || fc <= _rules.KpiIngredientToRevenueMaxPct,
                    };
                })
                .OrderByDescending(x => x.Same).ThenByDescending(x => x.Model.HasRecipe)
                // UI-6.27 (D-108): mở từ ngày vượt ngưỡng FC → món rẻ hơn (cùng nhóm) lên trước.
                .ThenBy(x => request.CheaperFirst ? x.Model.Cost ?? decimal.MaxValue : 0m)
                .ThenByDescending(x => x.Model.DaysSinceUsed == null).ThenByDescending(x => x.FcOk).ThenBy(x => x.Model.DishName)
                .Select(x => x.Model).Take(q == null ? 5 : 10).ToList();
                return new Results<MenuDishSuggestionModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = list.Count };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SuggestDish: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Gửi duyệt: khóa khi còn ô trống / món thiếu công thức khóa / suất FC vượt; hợp lệ → báo người duyệt (COO) qua bot. Trạng thái giữ Nháp tới khi Duyệt.</summary>
        public async Task<IResult<MenuWeekModel>> SubmitWeek(MenuActionRequest request)
        {
            try
            {
                var (menu, error) = await EditableMenuAsync(request.Id, false);
                if (error != null)
                {
                    return Result<MenuWeekModel>.Fail(error);
                }
                DateTime monday = OrderService.MondayOf(menu!.EffectiveFrom ?? _clock.Today);
                var w = await BuildWeekAsync(monday);
                if (!w.CanSubmit)
                {
                    string fcPart = _rules.MenuFcBlocksSubmit && w.FcOver > 0 ? string.Format(ConstantHelper.Message.MenuWeekBlockedFc, w.FcOver) : string.Empty;
                    return Result<MenuWeekModel>.Fail(string.Format(ConstantHelper.Message.MenuWeekBlocked, w.EmptyCells, w.MissingRecipe, fcPart), w);
                }
                // MENU-FC-1 (D-196): ghi lần gửi + ghi chú người gửi vào Menu.Note (cột sẵn có, AuditChange tự ghi) – COO thấy ở màn duyệt / Việc của tôi.
                string? note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
                using (var tran = await _unitOfWork.OpenTransaction())
                {
                    var entity = _unitOfWork.MenuRepository.GetSingle(m => m.Id == menu.Id && !m.IsDeleted);
                    string line = $"{SubmitMark}{_clock.Now.ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}] {note}".TrimEnd();
                    entity!.Note = string.IsNullOrWhiteSpace(entity.Note) ? line : $"{entity.Note}\n{line}";
                    _unitOfWork.MenuRepository.Update(entity);
                    await _unitOfWork.MenuRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                    _unitOfWork.CommitTransaction();
                }
                w = await BuildWeekAsync(monday);
                var approvers = await Messaging.RecipientResolver.UsersInGroupsAsync(_unitOfWork.DbContext, ["COO"]);
                if (approvers.Count > 0)
                {
                    await Messaging.BusinessNotifier.SafeEnqueueAsync(_notifications, new NotificationRequest
                    {
                        Template = Messaging.NotificationCatalog.ManualText, UserIds = [.. approvers], BotCode = MessagingCode.BotDieuHanh,
                        Data = new { text = SubmitText(w, menu.Code) },
                        IdempotencyKey = $"MENU_SUBMIT:{menu.Id:N}:{_clock.Now:yyyyMMddHHmm}",
                    });
                }
                return Result<MenuWeekModel>.Success(w, string.Format(ConstantHelper.Message.MenuWeekSubmitted, menu.Code));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SubmitWeek: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// Tự lập nháp tuần (job thứ Hai 06:00 / nút tay): đã có thực đơn chung cho tuần → bỏ qua; nguồn = tuần N − <c>MenuCycleWeeks</c> (4), thiếu → tuần gần nhất có món;
        /// <paramref name="sourceId"/> (nút tay "nhân bản tuần chọn") ưu tiên; <paramref name="blank"/> = khung trống mẫu chuẩn.
        /// </summary>
        public async Task<IResult<MenuAutoDraftResultModel>> AutoDraft(DateTime? weekStart, Guid? sourceId = null, bool blank = false)
        {
            try
            {
                DateTime monday = OrderService.MondayOf(weekStart ?? _clock.Today.AddDays(7));
                var result = new MenuAutoDraftResultModel { WeekStart = monday };
                var exist = await WeekMenuAsync(monday);
                if (exist != null && exist.EffectiveFrom >= monday)
                {
                    result.MenuId = exist.Id;
                    result.MenuCode = exist.Code;
                    result.Message = string.Format(ConstantHelper.Message.MenuWeekExists, exist.Code);
                    return Result<MenuAutoDraftResultModel>.Success(result, result.Message);
                }
                var db = _unitOfWork.DbContext;
                Menu? source = null;
                if (!blank)
                {
                    source = sourceId is { } sid ? await db.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == sid && !m.IsDeleted)
                        : await WeekMenuAsync(monday.AddDays(-7 * Math.Max(1, _rules.MenuCycleWeeks)));
                    if (source == null || !await db.MenuLine.AnyAsync(l => l.MenuId == source.Id && !l.IsDeleted))
                    {
                        var withLines = await db.Menu.AsNoTracking().Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common && m.EffectiveFrom < monday && db.MenuLine.Any(l => l.MenuId == m.Id && !l.IsDeleted))
                            .OrderByDescending(m => m.EffectiveFrom).FirstOrDefaultAsync();
                        source = sourceId == null ? withLines : source;
                    }
                }
                Menu created;
                if (source != null)
                {
                    var r = await Clone(new MenuCloneRequest { Id = source.Id, EffectiveFrom = monday, EffectiveTo = monday.AddDays(6), Name = $"Thực đơn chung tuần {monday:dd/MM/yyyy}" });
                    if (r.ResponseCode != 200 || r.Data == null)
                    {
                        return Result<MenuAutoDraftResultModel>.Fail(r.ResponseMessage);
                    }
                    created = r.Data;
                    result.SourceCode = source.Code;
                }
                else
                {
                    // Sinh mã chứng từ phải nằm trong transaction (DocumentNumberService.NextAsync) – thiếu thì SQL Server báo lỗi → 500.
                    using var tran = await _unitOfWork.OpenTransaction();
                    try
                    {
                        string code = await _documentNumberService.NextAsync(DocumentKind.Menu, monday);
                        created = new Menu
                        {
                            Id = Guid.NewGuid(), Code = code, Name = $"Thực đơn chung tuần {monday:dd/MM/yyyy}", VersionNo = 1, EffectiveFrom = monday, EffectiveTo = monday.AddDays(6),
                            Status = MenuStatus.Draft, MenuType = MenuScope.Common, Note = "Khung trống mẫu chuẩn",
                        };
                        _unitOfWork.MenuRepository.Add(created);
                        await _unitOfWork.MenuRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                        _unitOfWork.CommitTransaction();
                    }
                    catch
                    {
                        _unitOfWork.RollbackTransaction();
                        throw;
                    }
                }
                result.Created = true;
                result.MenuId = created.Id;
                result.MenuCode = created.Code;
                result.Message = source != null ? string.Format(ConstantHelper.Message.MenuWeekDrafted, created.Code, source.Code) : string.Format(ConstantHelper.Message.MenuWeekBlankCreated, created.Code);
                return Result<MenuAutoDraftResultModel>.Success(result, result.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " AutoDraft: ", ex.ToString()));
                throw;
            }
        }
    }
}
