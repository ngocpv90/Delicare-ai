using AppDelicare.Services.Interface;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// MENU-SET-1 (D-207 a, b, i, k): Danh sách menu – menu lập sẵn cho một bữa, gắn một hoặc nhiều bữa (Menu.MenuType = 'SET', Menu.MealTypes),
    /// món = MenuLine của menu (chỉ món có công thức khóa). Giá NL / suất = Σ Dish.StandardCost × khẩu phần (cùng cách tính với lưới thực đơn tuần);
    /// trần của bữa = giá suất chuẩn (BusinessRules:Menu:StandardPrice…) × KpiIngredientToRevenueMaxPct. Chưa đặt giá chuẩn → chỉ hiện FC, không chặn.
    /// Không duyệt. Vượt trần không lưu được ở trạng thái Đang dùng.
    /// </summary>
    public partial class MenuService
    {
        private sealed record SetDish(Guid Id, string? Code, string? Name, Guid? CategoryId, string? CategoryName, decimal? Cost, bool Locked, bool Active);

        private async Task<Dictionary<Guid, SetDish>> SetDishesAsync(IEnumerable<Guid>? ids)
        {
            var db = _unitOfWork.DbContext;
            var q = db.Dish.AsNoTracking().Where(d => !d.IsDeleted);
            if (ids != null)
            {
                var list = ids.Distinct().ToList();
                q = q.Where(d => list.Contains(d.Id));
            }
            var dishes = await q.Select(d => new { d.Id, d.Code, d.Name, Cat = d.DishCategoryId ?? d.CategoryId, d.StandardCost, d.Status }).ToListAsync();
            var dishIds = dishes.Select(d => d.Id).ToList();
            var locked = (await db.Recipe.AsNoTracking().Where(r => dishIds.Contains(r.DishId) && !r.IsDeleted && r.IsActive && r.Status == RecipeStatus.Locked)
                .Select(r => r.DishId).Distinct().ToListAsync()).ToHashSet();
            var catIds = dishes.Where(d => d.Cat != null).Select(d => d.Cat!.Value).Distinct().ToList();
            var cats = await db.DishCategory.AsNoTracking().Where(c => catIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
            return dishes.ToDictionary(d => d.Id, d => new SetDish(d.Id, d.Code, d.Name, d.Cat, d.Cat is { } c ? cats.GetValueOrDefault(c) : null,
                d.StandardCost, locked.Contains(d.Id), !string.Equals(d.Status, "Inactive", StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>Trần / FC theo từng bữa gắn cho một giá NL.</summary>
        private List<MenuSetMealFcModel> SetFc(decimal cost, IEnumerable<string> meals) => meals.Select(m =>
        {
            decimal? price = _rules.Menu.StandardPrice(m);
            decimal? cap = price is > 0 ? Math.Round(price.Value * _rules.KpiIngredientToRevenueMaxPct / 100m, 0) : null;
            return new MenuSetMealFcModel
            {
                MealType = m, MealName = MealName(m), StandardPrice = price is > 0 ? price : null, Cap = cap,
                FcPct = price is > 0 ? Math.Round(cost / price.Value * 100m, 1) : null,
                Over = cap != null && cost > cap.Value,
            };
        }).ToList();

        /// <summary>"SANG" → "Sáng" (nhãn thường dùng trên màn Danh sách menu).</summary>
        public static string MealName(string? meal) => (meal ?? string.Empty).ToUpperInvariant() switch
        {
            "SANG" => "Sáng", "TRUA" => "Trưa", "TOI" => "Tối", "DEM" => "Đêm", _ => meal ?? string.Empty,
        };

        private static (decimal Cost, bool Incomplete, List<MenuSetDishModel> Dishes) SetCost(IEnumerable<(Guid DishId, decimal? Portion)> lines, Dictionary<Guid, SetDish> dishes)
        {
            var list = lines.Select(l =>
            {
                dishes.TryGetValue(l.DishId, out var d);
                decimal portion = l.Portion is > 0 ? l.Portion.Value : 1m;
                return new MenuSetDishModel
                {
                    DishId = l.DishId, DishCode = d?.Code, DishName = d?.Name, CategoryId = d?.CategoryId, CategoryName = d?.CategoryName, PortionQty = portion,
                    Cost = d?.Cost is { } c ? Math.Round(c * portion, 0) : null, HasLockedRecipe = d?.Locked ?? false,
                };
            }).ToList();
            return (list.Sum(x => x.Cost ?? 0m), list.Any(x => x.Cost == null), list);
        }

        /// <summary>Lần dùng của các menu trong thực đơn tuần (MenuLine.SourceMenuId → ngày = thứ 2 của tuần + DayOfWeek − 1).</summary>
        private async Task<List<(Guid SetId, MenuSetUsageModel Usage)>> SetUsagesAsync(IEnumerable<Guid> setIds)
        {
            var ids = setIds.Distinct().ToList();
            var db = _unitOfWork.DbContext;
            var rows = await (from l in db.MenuLine.AsNoTracking()
                              join m in db.Menu.AsNoTracking() on l.MenuId equals m.Id
                              where l.SourceMenuId != null && ids.Contains(l.SourceMenuId.Value) && !l.IsDeleted && !m.IsDeleted && m.EffectiveFrom != null && l.DayOfWeek >= 1 && l.DayOfWeek <= 7
                              select new { SetId = l.SourceMenuId!.Value, m.Id, m.Code, From = m.EffectiveFrom!.Value, Day = l.DayOfWeek!.Value, l.MealType, Option = l.SequenceNo })
                             .Distinct().ToListAsync();
            return rows.Select(r => (r.SetId, new MenuSetUsageModel
            {
                MenuId = r.Id, MenuCode = r.Code, Date = r.From.Date.AddDays(r.Day - 1), MealType = r.MealType, MealName = MealName(r.MealType), OptionNo = r.Option is > 0 ? r.Option.Value : 1,
            })).ToList();
        }

        private async Task<List<MenuSetRowModel>> SetRowsAsync(List<Menu> sets)
        {
            var setIds = sets.Select(s => s.Id).ToList();
            var lines = await _unitOfWork.MenuLineRepository.GetAll().AsNoTracking().Where(l => setIds.Contains(l.MenuId) && !l.IsDeleted).ToListAsync();
            var dishes = await SetDishesAsync(lines.Select(l => l.DishId));
            var usages = await SetUsagesAsync(setIds);
            DateTime today = _clock.Today;
            return sets.Select(s =>
            {
                var meals = MenuSetRules.ParseMeals(s.MealTypes);
                var (cost, incomplete, list) = SetCost(lines.Where(l => l.MenuId == s.Id).OrderBy(l => l.SortOrder).Select(l => (l.DishId, l.PortionQty)), dishes);
                var fc = SetFc(cost, meals);
                bool over = fc.Any(f => f.Over);
                string status = s.Status == MenuSetRules.Inactive ? MenuSetRules.Inactive : over ? MenuSetRules.OverCap : MenuSetRules.Active;
                DateTime? last = usages.Where(u => u.SetId == s.Id && u.Usage.Date <= today).Select(u => (DateTime?)u.Usage.Date).Max();
                return new MenuSetRowModel
                {
                    Id = s.Id, Code = s.Code, Name = s.Name, MealTypes = meals, Cost = cost, CostIncomplete = incomplete, ListFc = fc, Over = over,
                    Status = status, StatusName = MenuSetRules.StatusLabel(status), LastUsed = last, DaysSinceUsed = last is { } d ? (int)(today - d.Date).TotalDays : null,
                    DishMissingRecipe = list.Count(x => !x.HasLockedRecipe), Note = s.Note, ListDish = list,
                };
            }).ToList();
        }

        /// <summary>Danh sách menu + dải "đủ menu cho 1 tuần không lặp" (D-207 a).</summary>
        public async Task<IResult<MenuSetListModel>> GetSetList(MenuSetSearchRequest request)
        {
            try
            {
                var sets = await _unitOfWork.MenuRepository.GetAll().AsNoTracking().Where(m => !m.IsDeleted && m.MenuType == MenuSetRules.Type).ToListAsync();
                var rows = await SetRowsAsync(sets);
                var live = rows.Where(r => r.Status != MenuSetRules.Inactive).ToList();
                var model = new MenuSetListModel
                {
                    ActiveCount = live.Count,
                    PairLunchDinner = live.Count(r => !r.Over && r.MealTypes.Any(m => m is "TRUA" or "TOI")),
                    PairBreakfastNight = live.Count(r => !r.Over && r.MealTypes.Any(m => m is "SANG" or "DEM")),
                    OverCount = live.Count(r => r.Over),
                    FcTargetPct = _rules.KpiIngredientToRevenueMaxPct,
                    ListCap = SetFc(0m, MenuSetRules.Meals),
                };
                string? meal = string.IsNullOrWhiteSpace(request.MealType) ? null : request.MealType.Trim().ToUpperInvariant();
                string status = (request.Status ?? string.Empty).Trim();
                var toks = NormName(request.SearchText).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                model.ListData = rows
                    .Where(r => status.Equals("ALL", StringComparison.OrdinalIgnoreCase) ? true : status == string.Empty ? r.Status != MenuSetRules.Inactive : r.Status == status)
                    .Where(r => meal == null || r.MealTypes.Contains(meal))
                    .Where(r => !request.OverOnly || r.Over)
                    .Where(r => toks.Length == 0 || toks.All(t => NormName(string.Join(" ", new[] { r.Name, r.Code }.Concat(r.ListDish.Select(d => d.DishName)))).Contains(t)))
                    .OrderBy(r => r.MealTypes.Count == 0 ? 9 : MealRank(r.MealTypes[0])).ThenBy(r => r.Name)
                    .ToList();
                int i = 0;
                model.ListData.ForEach(r => r.STT = ++i);
                return Result<MenuSetListModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSetList: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Chi tiết menu: món + công thức + lịch dùng (20 lần gần nhất).</summary>
        public async Task<IResult<MenuSetDetailModel>> GetSetDetail(Guid id)
        {
            try
            {
                var set = await _unitOfWork.MenuRepository.GetAll().AsNoTracking().FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted && m.MenuType == MenuSetRules.Type);
                if (set == null)
                {
                    return Result<MenuSetDetailModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var row = (await SetRowsAsync([set])).Single();
                var usage = (await SetUsagesAsync([id])).Select(u => u.Usage).OrderByDescending(u => u.Date).ThenBy(u => MealRank(u.MealType)).Take(20).ToList();
                return Result<MenuSetDetailModel>.Success(new MenuSetDetailModel { Set = row, ListUsage = usage }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSetDetail: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Món chọn được cho menu: món đang dùng; món chưa có công thức khóa trả kèm cờ để giao diện khóa ô.</summary>
        public async Task<IResults<MenuSetDishOptionModel>> GetSetDishes()
        {
            try
            {
                var dishes = await SetDishesAsync(null);
                var list = dishes.Values.Where(d => d.Active)
                    .OrderBy(d => d.CategoryName).ThenBy(d => d.Name)
                    .Select(d => new MenuSetDishOptionModel { DishId = d.Id, Code = d.Code, Name = d.Name, CategoryId = d.CategoryId, CategoryName = d.CategoryName, Cost = d.Cost, HasLockedRecipe = d.Locked })
                    .ToList();
                return Results<MenuSetDishOptionModel>.Success(list, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSetDishes: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Kiểm + tính giá cho form (không ghi). Lỗi chặn lưu nằm ở ListError.</summary>
        public async Task<IResult<MenuSetPreviewModel>> PreviewSet(MenuSetSaveRequest request)
        {
            try
            {
                var (model, _) = await CheckSetAsync(request);
                return Result<MenuSetPreviewModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " PreviewSet: ", ex.ToString()));
                throw;
            }
        }

        private async Task<(MenuSetPreviewModel Model, List<string> Meals)> CheckSetAsync(MenuSetSaveRequest request)
        {
            var meals = MenuSetRules.ParseMeals(request.MealTypes);
            var lines = (request.Lines ?? []).Where(l => l.DishId != Guid.Empty).ToList();
            var dishes = await SetDishesAsync(lines.Select(l => l.DishId));
            var (cost, incomplete, list) = SetCost(lines.Select(l => (l.DishId, l.PortionQty)), dishes);
            var model = new MenuSetPreviewModel { Cost = cost, CostIncomplete = incomplete, ListDish = list, ListFc = SetFc(cost, meals) };
            if (string.IsNullOrWhiteSpace(request.Name)) model.ListError.Add(ConstantHelper.Message.MenuSetNoName);
            if (meals.Count == 0) model.ListError.Add(ConstantHelper.Message.MenuSetNoMeal);
            if (lines.Count == 0) model.ListError.Add(ConstantHelper.Message.MenuSetNoDish);
            var dup = lines.GroupBy(l => l.DishId).Where(g => g.Count() > 1).Select(g => dishes.GetValueOrDefault(g.Key)?.Name ?? "?").ToList();
            if (dup.Count > 0) model.ListError.Add(string.Format(ConstantHelper.Message.MenuSetDupDish, string.Join(", ", dup)));
            var missing = lines.Where(l => !dishes.ContainsKey(l.DishId)).ToList();
            if (missing.Count > 0) model.ListError.Add(ConstantHelper.Message.MenuSetDishNotFound);
            var off = lines.Where(l => dishes.TryGetValue(l.DishId, out var d) && !d.Active).Select(l => dishes[l.DishId].Name).ToList();
            if (off.Count > 0) model.ListError.Add(string.Format(ConstantHelper.Message.MenuSetDishInactive, string.Join(", ", off)));
            var noRecipe = lines.Where(l => dishes.TryGetValue(l.DishId, out var d) && !d.Locked).Select(l => dishes[l.DishId].Name).ToList();
            if (noRecipe.Count > 0) model.ListError.Add(string.Format(ConstantHelper.Message.MenuSetDishNoRecipe, string.Join(", ", noRecipe)));
            var over = model.ListFc.Where(f => f.Over).ToList();
            if (request.Active && over.Count > 0)
            {
                model.ListError.Add(string.Format(ConstantHelper.Message.MenuSetOverCap,
                    string.Join(", ", over.Select(f => $"{f.MealName} {cost - f.Cap!.Value:#,##0} đ"))));
            }
            return (model, meals);
        }

        /// <summary>Tạo menu (mã MS-NNNNN do máy chủ cấp).</summary>
        public Task<IResult<Guid>> InsertSet(MenuSetSaveRequest request) => SaveSet(request, true);

        /// <summary>Sửa menu: tên, bữa, món, trạng thái. Không đổi thực đơn tuần đã chép món (đổi lâu dài chỉ áp cho lần chọn sau).</summary>
        public Task<IResult<Guid>> UpdateSet(MenuSetSaveRequest request) => SaveSet(request, false);

        private async Task<IResult<Guid>> SaveSet(MenuSetSaveRequest request, bool isNew)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var (check, meals) = await CheckSetAsync(request);
                Menu? set = null;
                if (!isNew)
                {
                    set = _unitOfWork.MenuRepository.GetSingle(m => m.Id == request.Id && !m.IsDeleted && m.MenuType == MenuSetRules.Type);
                    if (set == null) check.ListError.Insert(0, ConstantHelper.Message.RecordNotFoundMessage);
                }
                if (check.ListError.Count > 0)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<Guid>.Fail(string.Join(" · ", check.ListError));
                }
                if (isNew)
                {
                    set = new Menu
                    {
                        Id = Guid.NewGuid(), MenuType = MenuSetRules.Type, VersionNo = 1,
                        Code = await _documentNumberService.NextCodeAsync(DocumentKind.MenuSet),
                    };
                }
                set!.Name = request.Name!.Trim();
                set.MealTypes = MenuSetRules.JoinMeals(meals);
                set.Status = request.Active ? MenuSetRules.Active : MenuSetRules.Inactive;
                set.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
                if (isNew)
                {
                    _unitOfWork.MenuRepository.Add(set);
                    await _unitOfWork.MenuRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                }
                else
                {
                    _unitOfWork.MenuRepository.Update(set);
                    await _unitOfWork.MenuRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                }
                await ReplaceSetLinesAsync(set.Id, request.Lines.Where(l => l.DishId != Guid.Empty).ToList());
                _unitOfWork.CommitTransaction();
                string msg = isNew ? string.Format(ConstantHelper.Message.MenuSetCreated, set.Code) : ConstantHelper.Message.SaveSuccess;
                return Result<Guid>.Success(set.Id, msg);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveSet: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>Đồng bộ món của menu: giữ dòng cùng món (cập nhật khẩu phần / thứ tự), xóa mềm món bỏ, thêm món mới.</summary>
        private async Task ReplaceSetLinesAsync(Guid setId, List<MenuSetLineRequest> lines)
        {
            var old = _unitOfWork.MenuLineRepository.GetAll().Where(l => l.MenuId == setId && !l.IsDeleted).ToList();
            int order = 0;
            foreach (var l in lines)
            {
                order++;
                decimal portion = l.PortionQty is > 0 ? l.PortionQty.Value : 1m;
                var hit = old.FirstOrDefault(o => o.DishId == l.DishId);
                if (hit != null)
                {
                    old.Remove(hit);
                    if (hit.SortOrder == order && hit.PortionQty == portion) continue;
                    hit.SortOrder = order;
                    hit.PortionQty = portion;
                    _unitOfWork.MenuLineRepository.Update(hit);
                    await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                }
                else
                {
                    _unitOfWork.MenuLineRepository.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = setId, DishId = l.DishId, PortionQty = portion, SortOrder = order, IsRequired = true });
                    await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                }
            }
            foreach (var o in old)
            {
                _unitOfWork.MenuLineRepository.Update(o);
                await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Delete);
            }
        }

        /// <summary>Sao chép thành menu mới (Ngừng – người lập sửa tên / món rồi bật Đang dùng).</summary>
        public async Task<IResult<Guid>> CopySet(Guid id)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var src = await _unitOfWork.MenuRepository.GetAll().AsNoTracking().FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted && m.MenuType == MenuSetRules.Type);
                if (src == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<Guid>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var copy = new Menu
                {
                    Id = Guid.NewGuid(), MenuType = MenuSetRules.Type, VersionNo = 1, Code = await _documentNumberService.NextCodeAsync(DocumentKind.MenuSet),
                    Name = $"{src.Name} (bản sao)", MealTypes = src.MealTypes, Status = MenuSetRules.Inactive, Note = src.Note,
                };
                _unitOfWork.MenuRepository.Add(copy);
                await _unitOfWork.MenuRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                var lines = await _unitOfWork.MenuLineRepository.GetAll().AsNoTracking().Where(l => l.MenuId == id && !l.IsDeleted).OrderBy(l => l.SortOrder).ToListAsync();
                foreach (var l in lines)
                {
                    _unitOfWork.MenuLineRepository.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = copy.Id, DishId = l.DishId, PortionQty = l.PortionQty, SortOrder = l.SortOrder, IsRequired = l.IsRequired });
                }
                if (lines.Count > 0) await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                _unitOfWork.CommitTransaction();
                return Result<Guid>.Success(copy.Id, string.Format(ConstantHelper.Message.MenuSetCopied, copy.Code));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CopySet: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>Ngừng / dùng lại menu. Dùng lại khi đang vượt trần → chặn. Ngừng không đổi thực đơn tuần đã chọn.</summary>
        public async Task<IResult<bool>> SaveSetActive(Guid id, bool active)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var set = _unitOfWork.MenuRepository.GetSingle(m => m.Id == id && !m.IsDeleted && m.MenuType == MenuSetRules.Type);
                if (set == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(ConstantHelper.Message.RecordNotFoundMessage, false);
                }
                if (active)
                {
                    var row = (await SetRowsAsync([set])).Single();
                    var over = row.ListFc.Where(f => f.Over).ToList();
                    string error = over.Count > 0 ? string.Format(ConstantHelper.Message.MenuSetOverCap, string.Join(", ", over.Select(f => $"{f.MealName} {row.Cost - f.Cap!.Value:#,##0} đ")))
                        : row.DishMissingRecipe > 0 ? string.Format(ConstantHelper.Message.MenuSetDishNoRecipe, string.Join(", ", row.ListDish.Where(d => !d.HasLockedRecipe).Select(d => d.DishName)))
                        : string.Empty;
                    if (error.Length > 0)
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<bool>.Fail(error, false);
                    }
                }
                set.Status = active ? MenuSetRules.Active : MenuSetRules.Inactive;
                _unitOfWork.MenuRepository.Update(set);
                await _unitOfWork.MenuRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<bool>.Success(true, ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveSetActive: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>
        /// D-207 b: tính lại trạng thái các menu sau khi giá NCC đổi / khóa công thức mới. Đang dùng mà vượt trần → Vượt trần (thôi gợi ý);
        /// Vượt trần mà về trong trần → Đang dùng. Không đổi thực đơn tuần / đơn đã chốt. Trả các menu vừa chuyển sang Vượt trần (để báo người lập).
        /// </summary>
        public Task<List<(Guid Id, string? Code, string? Name, Guid? CreatedBy)>> RefreshSetCapsAsync(IEnumerable<Guid>? dishIds = null)
            => RefreshSetCapsCoreAsync(_unitOfWork, _rules, dishIds);

        /// <summary>Lõi tính lại trần (tĩnh – RecipeService gọi sau khi cập nhật Dish.StandardCost, không phụ thuộc vòng MenuService ↔ RecipeService).</summary>
        public static async Task<List<(Guid Id, string? Code, string? Name, Guid? CreatedBy)>> RefreshSetCapsCoreAsync(IUnitOfWork unitOfWork, AppDelicare.Model.Option.BusinessRulesOptions rules, IEnumerable<Guid>? dishIds)
        {
            var db = unitOfWork.DbContext;
            var q = db.Menu.Where(m => !m.IsDeleted && m.MenuType == MenuSetRules.Type && m.Status != MenuSetRules.Inactive);
            if (dishIds != null)
            {
                var ids = dishIds.Distinct().ToList();
                var setIds = await db.MenuLine.AsNoTracking().Where(l => !l.IsDeleted && ids.Contains(l.DishId)).Select(l => l.MenuId).Distinct().ToListAsync();
                q = q.Where(m => setIds.Contains(m.Id));
            }
            var sets = await q.ToListAsync();
            var flagged = new List<(Guid, string?, string?, Guid?)>();
            if (sets.Count == 0) return flagged;
            var allIds = sets.Select(s => s.Id).ToList();
            var lines = await db.MenuLine.AsNoTracking().Where(l => allIds.Contains(l.MenuId) && !l.IsDeleted).Select(l => new { l.MenuId, l.DishId, l.PortionQty }).ToListAsync();
            var lineDish = lines.Select(l => l.DishId).Distinct().ToList();
            var cost = await db.Dish.AsNoTracking().Where(d => lineDish.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.StandardCost);
            bool changed = false;
            foreach (var s in sets)
            {
                decimal total = lines.Where(l => l.MenuId == s.Id).Sum(l => Math.Round((cost.GetValueOrDefault(l.DishId) ?? 0m) * (l.PortionQty is > 0 ? l.PortionQty.Value : 1m), 0));
                bool over = MenuSetRules.ParseMeals(s.MealTypes).Any(m => rules.Menu.StandardPrice(m) is > 0 and var p && total > Math.Round(p * rules.KpiIngredientToRevenueMaxPct / 100m, 0));
                string want = over ? MenuSetRules.OverCap : MenuSetRules.Active;
                if (s.Status == want) continue;
                if (want == MenuSetRules.OverCap) flagged.Add((s.Id, s.Code, s.Name, s.CreatedBy));
                s.Status = want;
                unitOfWork.MenuRepository.Update(s);
                changed = true;
            }
            if (changed)
            {
                await unitOfWork.MenuRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            }
            return flagged;
        }
    }
}
