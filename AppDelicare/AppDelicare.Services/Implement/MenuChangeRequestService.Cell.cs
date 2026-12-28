using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// UI-6.13 (D-91 a, c): đổi món cho MỌI khách ngay trên ô Thực đơn tuần đã công bố – hệ thống tự xác định ngày / buổi / lựa chọn và mọi đơn dùng món đó
    /// (xem trước số khách / suất), lý do chọn danh mục. Tự duyệt khi đủ 4: cùng nhóm món + có công thức khóa + FC% suất không vượt mục tiêu + trước giờ chốt
    /// ("Hệ thống tự duyệt"); còn lại → engine duyệt MENU_CHANGE (COO). Áp món sau duyệt dùng lại <see cref="ApproveFromEngineAsync"/>. Không thêm bảng / cột.
    /// </summary>
    public partial class MenuChangeRequestService
    {
        private readonly AppDelicare.Model.Option.BusinessRulesOptions _rules = rules.Value;
        public const string AutoApprovedNote = "Hệ thống tự duyệt";
        /// <summary>TDM-4 (D-224 k): dấu yêu cầu bổ sung món (OriginalDishId trống) trong Reason, sau nhãn bữa.</summary>
        public const string AddDishMark = "[Bổ sung món]";
        public const string AddDishReason = "Bổ sung món";
        public static readonly IReadOnlyDictionary<string, string> CellReasons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["SHORTAGE"] = "Thiếu nguyên liệu", ["PRICE"] = "Giá tăng", ["SUPPLIER"] = "NCC giao lỗi", ["QUALITY"] = "Chất lượng nguyên liệu", ["OTHER"] = "Khác",
        };

        private sealed record CellScope(DateTime MealDate, List<(Guid OrderId, Guid CustomerId, decimal Qty)> Lines);

        /// <param name="unattached">TDM-4: tính cả dòng đơn chưa gắn thực đơn (đặt khi bữa chưa có món) – bổ sung món gắn thực đơn cho các dòng đó.</param>
        /// <param name="alsoOptions">NLC-3 (D-229 c): lựa chọn khác cùng ăn món này (dòng chép theo menu chính / đồ uống cả ngày) – tính cả suất của các lựa chọn đó.</param>
        private async Task<CellScope> ScopeAsync(Guid menuId, string mealType, int option, DateTime mealDate, bool unattached = false, IReadOnlyCollection<int>? alsoOptions = null)
        {
            var db = _unitOfWork.DbContext;
            DateTime next = mealDate.AddDays(1);
            var opts = (alsoOptions ?? []).Append(option).Distinct().ToList();
            var rows = await (from o in db.Order.AsNoTracking()
                              join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                              where !o.IsDeleted && !l.IsDeleted && o.MealDate >= mealDate && o.MealDate < next && !ClosedOrderStatuses.Contains(o.Status!)
                                    && (l.MenuId == menuId || (unattached && l.MenuId == null)) && l.MealType == mealType && opts.Contains(l.MenuOptionNo ?? 1) && l.Quantity > 0
                              select new { o.Id, o.CustomerId, l.Quantity }).ToListAsync();
            return new CellScope(mealDate, rows.Select(r => (r.Id, r.CustomerId, r.Quantity)).ToList());
        }

        public async Task<IResult<MenuChangeCellPreviewModel>> PreviewCell(MenuChangeCellRequest request)
        {
            try
            {
                var (model, error) = await PreviewAsync(request);
                return error != null ? Result<MenuChangeCellPreviewModel>.Fail(error) : Result<MenuChangeCellPreviewModel>.Success(model!, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " PreviewCell: ", ex.ToString()));
                throw;
            }
        }

        private async Task<(MenuChangeCellPreviewModel? Model, string? Error)> PreviewAsync(MenuChangeCellRequest request)
        {
            var db = _unitOfWork.DbContext;
            var menu = await db.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == request.MenuId && !m.IsDeleted);
            if (menu == null || request.Day is < 1 or > 7 || string.IsNullOrWhiteSpace(request.MealType))
            {
                return (null, ConstantHelper.Message.MenuCellInvalid);
            }
            string mealType = request.MealType.Trim().ToUpperInvariant();
            DateTime monday = OrderService.MondayOf(request.WeekStart ?? menu.EffectiveFrom ?? _clock.Today), mealDate = monday.AddDays(request.Day - 1);
            // NLC-3: đổi món của menu chính → suất của menu phụ đang chép món đó (và đồ uống cả ngày) cũng đổi.
            List<int>? copyOpts = null;
            if (MenuService.IsLc(menu) && request.OptionNo == 1 && !request.AddDish && request.RequestedSetId == null)
            {
                copyOpts = await db.MenuLine.AsNoTracking().Where(l => l.MenuId == menu.Id && !l.IsDeleted && l.MealType == mealType && l.DayOfWeek == request.Day && l.DishId == request.OriginalDishId
                    && (l.Note == MenuService.InheritNote || l.Note == MenuService.DrinkNote)).Select(l => l.SequenceNo ?? 1).Distinct().ToListAsync();
            }
            var scope = await ScopeAsync(menu.Id, mealType, request.OptionNo, mealDate, request.AddDish && menu.MenuType == MenuScope.Common, copyOpts);
            if (request.RequestedSetId is { } swapSetId)
            {
                return await PreviewSwapAsync(request, menu, mealType, monday, mealDate, scope, swapSetId);
            }
            var model = new MenuChangeCellPreviewModel
            {
                MealDate = mealDate, Customers = scope.Lines.Select(l => l.CustomerId).Distinct().Count(), Orders = scope.Lines.Select(l => l.OrderId).Distinct().Count(),
                Quantity = scope.Lines.Sum(l => l.Qty), CutoffAt = mealDate.AddDays(-1).AddHours(_rules.OrderCutoffHourPreviousDay),
            };
            model.BeforeCutoff = _clock.Now < model.CutoffAt;
            if (request.AddDish)
            {
                // TDM-4 (D-224 k): bổ sung món – không có món cũ; món đã có trong bữa → báo; sau giờ chốt → "không kịp mua" (vẫn gửi được).
                request.OriginalDishId = Guid.Empty;
                model.TooLateToBuy = !model.BeforeCutoff;
                if (mealDate <= _clock.Today)
                {
                    return (null, string.Format(ConstantHelper.Message.MenuWeekDayLocked, mealDate.ToString("dd/MM", CultureInfo.InvariantCulture)));
                }
                if (request.RequestedDishId is { } addId && await db.MenuLine.AsNoTracking().AnyAsync(l => l.MenuId == menu.Id && !l.IsDeleted && l.MealType == mealType
                        && (l.SequenceNo ?? 1) == request.OptionNo && l.DayOfWeek == request.Day && l.DishId == addId))
                {
                    return (null, ConstantHelper.Message.MenuAddDishExists);
                }
            }
            model.ListSlip = request.AddDish ? [] : await SlipsWithDishAsync(request.OriginalDishId, mealDate);
            if (request.RequestedDishId is { } newId)
            {
                var ids = new[] { request.OriginalDishId, newId };
                var dishes = await db.Dish.AsNoTracking().Where(d => ids.Contains(d.Id)).Select(d => new { d.Id, Cat = d.DishCategoryId ?? d.CategoryId, d.StandardCost }).ToListAsync();
                var oldD = dishes.FirstOrDefault(d => d.Id == request.OriginalDishId);
                var newD = dishes.FirstOrDefault(d => d.Id == newId);
                model.SameCategory = request.AddDish || (oldD != null && newD != null && oldD.Cat == newD.Cat);
                model.HasRecipe = await db.Recipe.AsNoTracking().AnyAsync(r => r.DishId == newId && !r.IsDeleted && r.Status == RecipeStatus.Locked);
                // FC% suất sau đổi = (giá vốn các món khác cùng buổi / lựa chọn / ngày + giá vốn món mới) ÷ giá bán bình quân loại suất.
                var lines = await db.MenuLine.AsNoTracking().Where(l => l.MenuId == menu.Id && !l.IsDeleted && l.MealType == mealType && (l.SequenceNo ?? 1) == request.OptionNo && l.DayOfWeek == request.Day).ToListAsync();
                var lineDishIds = lines.Select(l => l.DishId).ToList();
                var costs = await db.Dish.AsNoTracking().Where(d => lineDishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.StandardCost ?? 0m);
                decimal cost = lines.Where(l => l.DishId != request.OriginalDishId).Sum(l => costs.GetValueOrDefault(l.DishId) * (l.PortionQty ?? 1m)) + (newD?.StandardCost ?? 0m);
                DateTime end = monday.AddDays(7);
                var prices = await (from cm in db.ContractMeal.AsNoTracking()
                                    join c in db.Contract.AsNoTracking() on cm.ContractId equals c.Id
                                    where !cm.IsDeleted && !c.IsDeleted && c.Status == ContractStatus.Active && c.EffectiveFrom < end && (c.EffectiveTo == null || c.EffectiveTo >= monday)
                                          && cm.MealType == mealType && cm.UnitPrice != null && cm.UnitPrice > 0
                                    select cm.UnitPrice!.Value).ToListAsync();
                model.FcPct = prices.Count > 0 && cost > 0 ? Math.Round(cost / prices.Average() * 100m, 1) : null;
                model.FcOk = model.FcPct == null || model.FcPct <= _rules.Menu.FcWarnPct;
                if (!model.SameCategory) model.ListBlock.Add("Món thay khác nhóm món");
                if (!model.HasRecipe) model.ListBlock.Add(request.AddDish ? "Món chưa có công thức khóa" : "Món thay chưa có công thức khóa");
                if (!model.FcOk) model.ListBlock.Add($"FC% suất {model.FcPct:0.#}% vượt mục tiêu {_rules.Menu.FcWarnPct:0.#}%");
                // MENU-SET-4 (D-207 h): tự duyệt thêm điều kiện trong trần của bữa (giá suất chuẩn × FC mục tiêu); chưa đặt giá chuẩn → bỏ qua.
                if (_rules.Menu.StandardPrice(mealType) is > 0 and var std && cost > Math.Round(std * _rules.Menu.FcWarnPct / 100m, 0))
                {
                    model.ListBlock.Add($"Giá NL suất {cost:#,0} vượt trần bữa {Math.Round(std * _rules.Menu.FcWarnPct / 100m, 0):#,0}");
                }
                if (!model.BeforeCutoff) model.ListBlock.Add(request.AddDish ? string.Format(ConstantHelper.Message.MenuAddDishTooLate, model.CutoffAt.ToString("HH:mm dd/MM", CultureInfo.InvariantCulture)) : $"Đã qua giờ chốt {model.CutoffAt:HH:mm dd/MM}");
                // TDM-4 (D-224 k): bổ sung món luôn qua COO duyệt (không tự duyệt).
                if (request.AddDish) model.ListBlock.Insert(0, "Bổ sung món sau công bố – COO duyệt");
                model.AutoApprove = model.ListBlock.Count == 0;
            }
            return (model, null);
        }

        /// <summary>
        /// TDM-8 (D-224 o, TDM-QĐ19): xem trước đổi CẢ menu của bữa – tuần kiểu Theo menu đã công bố, ngày chưa qua; menu mới phải Đang dùng, gắn bữa, đủ công thức khóa
        /// (thiếu → chặn, nêu tên món). Luật duyệt như đổi một món: tự duyệt khi FC suất ≤ mục tiêu, trong trần bữa, trước giờ chốt; còn lại COO duyệt.
        /// Phiếu mua đã gom nguyên liệu của món cũ (không có trong menu mới) → nêu số phiếu.
        /// </summary>
        private async Task<(MenuChangeCellPreviewModel? Model, string? Error)> PreviewSwapAsync(MenuChangeCellRequest request, Menu menu, string mealType, DateTime monday, DateTime mealDate, CellScope scope, Guid setId)
        {
            var db = _unitOfWork.DbContext;
            if (menu.MenuType != MenuScope.Common || MenuService.ModeOf(menu) is not (MenuService.ModeMenu or MenuService.ModeLc)) // NLC-3: tuần nhiều lựa chọn đổi cả menu của một lựa chọn
            {
                return (null, ConstantHelper.Message.MenuSwapNotMenuMode);
            }
            if (MenuService.WeekStateOf(menu) is not (MenuService.StatePublished or MenuService.StateApproved))
            {
                return (null, ConstantHelper.Message.MenuSwapNotPublished);
            }
            if (mealDate < _clock.Today)
            {
                return (null, string.Format(ConstantHelper.Message.MenuWeekDayLocked, mealDate.ToString("dd/MM", CultureInfo.InvariantCulture)));
            }
            var cell = await db.MenuLine.AsNoTracking().Where(l => l.MenuId == menu.Id && !l.IsDeleted && l.MealType == mealType && (l.SequenceNo ?? 1) == request.OptionNo && l.DayOfWeek == request.Day)
                .OrderBy(l => l.SortOrder).ToListAsync();
            if (cell.Count == 0)
            {
                return (null, ConstantHelper.Message.MenuSwapEmpty);
            }
            Guid? fromSetId = cell.Where(l => l.SourceMenuId != null).GroupBy(l => l.SourceMenuId).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
            if (fromSetId == setId)
            {
                return (null, ConstantHelper.Message.MenuSwapSame);
            }
            var sets = await db.Menu.AsNoTracking().Where(m => (m.Id == setId || m.Id == fromSetId) && m.MenuType == MenuSetRules.Type).Select(m => new { m.Id, m.Code, m.Name, m.MealTypes, m.Status, m.IsDeleted }).ToListAsync();
            var to = sets.FirstOrDefault(s => s.Id == setId);
            if (to == null || to.IsDeleted || !(to.Status == MenuSetRules.Active || to.Status == MenuSetRules.OverCap))
            {
                return (null, ConstantHelper.Message.MenuSetStopped);
            }
            var meals = MenuSetRules.ParseMeals(to.MealTypes);
            if (meals.Count > 0 && !meals.Contains(mealType))
            {
                return (null, string.Format(ConstantHelper.Message.MenuSwapWrongMeal, to.Name, MenuService.MealName(mealType)));
            }
            var toLines = await db.MenuLine.AsNoTracking().Where(l => l.MenuId == setId && !l.IsDeleted).OrderBy(l => l.SortOrder).ThenBy(l => l.CreatedDate).ToListAsync();
            if (toLines.Count == 0)
            {
                return (null, ConstantHelper.Message.MenuSetStopped);
            }
            var dishIds = toLines.Select(l => l.DishId).Concat(cell.Select(l => l.DishId)).Distinct().ToList();
            var dishes = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id);
            var locked = (await db.Recipe.AsNoTracking().Where(r => dishIds.Contains(r.DishId) && !r.IsDeleted && r.Status == RecipeStatus.Locked).Select(r => r.DishId).Distinct().ToListAsync()).ToHashSet();
            foreach (var l in toLines)
            {
                if (!dishes.TryGetValue(l.DishId, out var d) || d.IsDeleted || !(d.Status == null || d.Status == "Active"))
                {
                    return (null, string.Format(ConstantHelper.Message.MenuSetDishStopped, d?.Name ?? "đã xóa"));
                }
                if (!locked.Contains(l.DishId))
                {
                    // D-224 h: thiếu công thức khóa thì chặn và nêu tên món.
                    return (null, string.Format(ConstantHelper.Message.MenuSetNoRecipe, d.Name));
                }
            }
            var model = new MenuChangeCellPreviewModel
            {
                MealDate = mealDate, Customers = scope.Lines.Select(l => l.CustomerId).Distinct().Count(), Orders = scope.Lines.Select(l => l.OrderId).Distinct().Count(),
                Quantity = scope.Lines.Sum(l => l.Qty), CutoffAt = mealDate.AddDays(-1).AddHours(_rules.OrderCutoffHourPreviousDay), SameCategory = true, HasRecipe = true,
                FromSetName = sets.FirstOrDefault(s => s.Id == fromSetId)?.Name, ToSetName = to.Name,
                ListFromDish = [.. cell.Select(l => dishes.GetValueOrDefault(l.DishId)?.Name ?? string.Empty)], ListToDish = [.. toLines.Select(l => dishes.GetValueOrDefault(l.DishId)?.Name ?? string.Empty)],
            };
            model.BeforeCutoff = _clock.Now < model.CutoffAt;
            var newDishes = toLines.Select(l => l.DishId).ToHashSet();
            var slips = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var old in cell.Select(l => l.DishId).Distinct().Where(id => !newDishes.Contains(id)))
            {
                slips.UnionWith(await SlipsWithDishAsync(old, mealDate));
            }
            model.ListSlip = [.. slips];
            decimal cost = toLines.Sum(l => (dishes.GetValueOrDefault(l.DishId)?.StandardCost ?? 0m) * (l.PortionQty is > 0 ? l.PortionQty.Value : 1m));
            DateTime end = monday.AddDays(7);
            var prices = await (from cm in db.ContractMeal.AsNoTracking()
                                join c in db.Contract.AsNoTracking() on cm.ContractId equals c.Id
                                where !cm.IsDeleted && !c.IsDeleted && c.Status == ContractStatus.Active && c.EffectiveFrom < end && (c.EffectiveTo == null || c.EffectiveTo >= monday)
                                      && cm.MealType == mealType && cm.UnitPrice != null && cm.UnitPrice > 0
                                select cm.UnitPrice!.Value).ToListAsync();
            model.FcPct = prices.Count > 0 && cost > 0 ? Math.Round(cost / prices.Average() * 100m, 1) : null;
            model.FcOk = model.FcPct == null || model.FcPct <= _rules.Menu.FcWarnPct;
            if (!model.FcOk) model.ListBlock.Add($"FC% suất {model.FcPct:0.#}% vượt mục tiêu {_rules.Menu.FcWarnPct:0.#}%");
            if (_rules.Menu.StandardPrice(mealType) is > 0 and var std && cost > Math.Round(std * _rules.Menu.FcWarnPct / 100m, 0))
            {
                model.ListBlock.Add($"Giá NL suất {cost:#,0} vượt trần bữa {Math.Round(std * _rules.Menu.FcWarnPct / 100m, 0):#,0}");
            }
            if (!model.BeforeCutoff) model.ListBlock.Add($"Đã qua giờ chốt {model.CutoffAt:HH:mm dd/MM}");
            model.AutoApprove = model.ListBlock.Count == 0;
            return (model, null);
        }

        /// <summary>
        /// TDM-1 (AC 3): phiếu mua (<c>RequestKind = SLIP</c>, chưa hủy / từ chối) có dòng nguyên liệu của công thức khóa món cũ, ngày cần = ngày ăn
        /// (cách kế hoạch mua ghi <c>RequiredDate</c>) – hộp đổi món hiện số phiếu để mua hàng điều chỉnh.
        /// </summary>
        private async Task<List<string>> SlipsWithDishAsync(Guid dishId, DateTime mealDate)
        {
            var db = _unitOfWork.DbContext;
            var ingIds = await (from r in db.Recipe.AsNoTracking()
                                join l in db.RecipeLine.AsNoTracking() on r.Id equals l.RecipeId
                                where r.DishId == dishId && !r.IsDeleted && !l.IsDeleted && r.Status == RecipeStatus.Locked
                                select l.IngredientId).Distinct().ToListAsync();
            if (ingIds.Count == 0)
            {
                return [];
            }
            DateTime next = mealDate.AddDays(1);
            string[] closed = [PurchaseRequestStatus.Cancelled, PurchaseRequestStatus.Rejected];
            return await (from p in db.PurchaseRequest.AsNoTracking()
                          join l in db.PurchaseRequestLine.AsNoTracking() on p.Id equals l.PurchaseRequestId
                          where !p.IsDeleted && !l.IsDeleted && p.RequestKind == PurchaseRequestKind.Slip && !closed.Contains(p.Status!)
                                && ingIds.Contains(l.IngredientId) && (l.RequiredDate ?? p.RequiredDate) >= mealDate && (l.RequiredDate ?? p.RequiredDate) < next
                          select p.RequestNumber ?? p.RequestNo).Where(n => n != null).Select(n => n!).Distinct().OrderBy(n => n).ToListAsync();
        }

        /// <summary>Gửi đổi món cho mọi khách của ô (đơn không gắn – phạm vi ngày + thực đơn). Tự duyệt khi đủ 4 điều kiện.</summary>
        public async Task<IResult<MenuChangeDetailModel>> CreateForCell(MenuChangeCellRequest request)
        {
            try
            {
                bool swap = request.RequestedSetId != null;
                if (swap)
                {
                    request.AddDish = false;
                    request.RequestedDishId = null;
                }
                else if (request.RequestedDishId == null || (!request.AddDish && request.RequestedDishId == request.OriginalDishId))
                {
                    return Result<MenuChangeDetailModel>.Fail(ConstantHelper.Message.MenuChangeDishRequired);
                }
                string? reasonName = request.ReasonCode != null && CellReasons.TryGetValue(request.ReasonCode, out var rn) ? rn : request.AddDish ? AddDishReason : null;
                if (reasonName == null)
                {
                    return Result<MenuChangeDetailModel>.Fail(ConstantHelper.Message.MenuChangeReasonRequired);
                }
                var (p, error) = await PreviewAsync(request);
                if (error != null)
                {
                    return Result<MenuChangeDetailModel>.Fail(error);
                }
                if (request.AddDish && !p!.HasRecipe)
                {
                    // D-224 h: chỉ thiếu công thức khóa mới chặn – không tính được nguyên liệu cần mua.
                    return Result<MenuChangeDetailModel>.Fail(ConstantHelper.Message.MenuAddDishNoRecipe);
                }
                if (!request.AddDish && !swap)
                {
                    // KHT-ALL U26: cùng ô (thực đơn · ngày · bữa / lựa chọn · món gốc) đã có yêu cầu đổi món đang chờ duyệt → không cho gửi trùng (duyệt yêu cầu sau sẽ không đổi gì).
                    string cellTag = MenuChangeScope.Tag(request.MealType!, request.OptionNo, true);
                    string? pendingNo = await _unitOfWork.DbContext.MenuChangeRequest.AsNoTracking()
                        .Where(r => !r.IsDeleted && r.MenuId == request.MenuId && r.MealDate == p!.MealDate && r.OriginalDishId == request.OriginalDishId
                            && r.RequestStatus == MenuChangeStatus.Pending && r.Reason != null && r.Reason.StartsWith(cellTag))
                        .Select(r => r.RequestNo).FirstOrDefaultAsync();
                    if (pendingNo != null)
                    {
                        return Result<MenuChangeDetailModel>.Fail(string.Format(ConstantHelper.Message.MenuChangeCellPending, pendingNo));
                    }
                }
                var actor = _currentActor.RequireActor();
                // TDM-1 (D-224 l): nhãn bữa / lựa chọn / mọi suất – áp đúng ô, kể cả suất tăng sau khi đổi.
                string swapTag = string.Empty;
                if (swap)
                {
                    var codes = await _unitOfWork.DbContext.Menu.AsNoTracking().Where(m => m.MenuType == MenuSetRules.Type && (m.Name == p!.FromSetName || m.Id == request.RequestedSetId))
                        .Select(m => new { m.Id, m.Code, m.Name }).ToListAsync();
                    int dow = request.Day, opt = request.OptionNo;
                    string meal = request.MealType!.Trim().ToUpperInvariant();
                    Guid? fromId = await _unitOfWork.DbContext.MenuLine.AsNoTracking().Where(l => l.MenuId == request.MenuId && !l.IsDeleted && l.MealType == meal && (l.SequenceNo ?? 1) == opt && l.DayOfWeek == dow && l.SourceMenuId != null)
                        .GroupBy(l => l.SourceMenuId).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefaultAsync();
                    string? fromCode = fromId == null ? null : await _unitOfWork.DbContext.Menu.AsNoTracking().Where(m => m.Id == fromId).Select(m => m.Code).FirstOrDefaultAsync();
                    swapTag = MenuChangeScope.SwapTag(fromCode, codes.First(c => c.Id == request.RequestedSetId).Code ?? request.RequestedSetId!.Value.ToString("N"))
                        + $"{p!.FromSetName ?? string.Join(", ", p.ListFromDish)} → {p.ToSetName} · ";
                }
                string reason = MenuChangeScope.Tag(request.MealType!, request.OptionNo, true) + swapTag + (request.AddDish ? AddDishMark + " " : string.Empty)
                    + $"{reasonName}{(string.IsNullOrWhiteSpace(request.Note) ? string.Empty : " – " + request.Note.Trim())} · Mọi khách ({p!.Customers} khách · {p.Quantity:0.##} suất)";
                var entity = new MenuChangeRequest
                {
                    Id = Guid.NewGuid(), MenuId = request.MenuId,
                    OriginalDishId = request.AddDish || swap ? null : request.OriginalDishId, RequestedDishId = swap ? null : request.RequestedDishId, MealDate = p.MealDate, Quantity = p.Quantity > 0 ? p.Quantity : null,
                    Reason = reason, RequestedBy = actor.UserId, RequestStatus = MenuChangeStatus.Pending,
                };
                using (var tran = await _unitOfWork.OpenTransaction())
                {
                    entity.RequestNo = await _documentNumberService.NextAsync(DocumentKind.MenuChange, _clock.Today); // sinh mã trong transaction (khóa số)
                    _unitOfWork.MenuChangeRequestRepository.Add(entity);
                    await _unitOfWork.MenuChangeRequestRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                    if (p.AutoApprove)
                    {
                        var applyError = await ApproveFromEngineAsync(entity.Id, actor.UserId);
                        if (applyError != null)
                        {
                            _unitOfWork.RollbackTransaction();
                            return Result<MenuChangeDetailModel>.Fail(applyError);
                        }
                        var saved = _unitOfWork.MenuChangeRequestRepository.GetSingle(x => x.Id == entity.Id);
                        saved!.Reason = reason + " · " + AutoApprovedNote;
                        _unitOfWork.MenuChangeRequestRepository.Update(saved);
                        await _unitOfWork.MenuChangeRequestRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                    }
                    else
                    {
                        var (_, approvalError) = await _approvalRequestService.CreateAsync(MenuChangeStatus.BusinessType, entity.Id);
                        if (approvalError != null)
                        {
                            _unitOfWork.RollbackTransaction();
                            return Result<MenuChangeDetailModel>.Fail(approvalError);
                        }
                    }
                    _unitOfWork.CommitTransaction();
                }
                return Result<MenuChangeDetailModel>.Success((await DetailAsync(entity.Id))!,
                    p.AutoApprove ? string.Format(swap ? ConstantHelper.Message.MenuSwapAutoApproved : ConstantHelper.Message.MenuChangeAutoApproved, entity.RequestNo)
                        : string.Format(swap ? ConstantHelper.Message.MenuSwapSentToApprove : ConstantHelper.Message.MenuChangeSentToApprove, entity.RequestNo, string.Join("; ", p.ListBlock)));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateForCell: ", ex.ToString()));
                throw;
            }
        }

        private static string MealNameOf(MenuChangeRequest r, List<MenuLine> lines)
        {
            string? meal = MenuChangeScope.Parse(r.Reason).MealType;
            if (meal == null && r.OriginalDishId is { } old)
            {
                int dow = MenuService.MenuDayOf(r.MealDate);
                meal = MenuChangeScope.ResolveLegacy(lines.Where(l => l.DayOfWeek == dow && (r.MenuId == null || l.MenuId == r.MenuId)), r.MenuId, old)?.MealType;
            }
            return meal == null ? "Chưa rõ bữa" : MenuService.MealLabel(meal);
        }

        /// <summary>Tab "Đổi món" của Thực đơn tuần: yêu cầu đổi món có ngày ăn trong tuần (mọi khách / theo đơn), kể cả yêu cầu cũ.</summary>
        public async Task<IResults<MenuChangeWeekItemModel>> GetWeekChanges(MenuWeekRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime monday = OrderService.MondayOf(request.WeekStart ?? _clock.Today.AddDays(7)), end = monday.AddDays(7);
                var rows = await db.MenuChangeRequest.AsNoTracking().Where(r => !r.IsDeleted && r.MealDate >= monday && r.MealDate < end).OrderBy(r => r.MealDate).ThenBy(r => r.RequestNo).ToListAsync();
                var dishIds = rows.SelectMany(r => new[] { r.OriginalDishId, r.RequestedDishId }).Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
                var dishes = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
                var swapCodes = rows.Select(r => MenuChangeScope.ParseSwap(r.Reason)).Where(x => x != null).SelectMany(x => new[] { x!.Value.From, x.Value.To }).Distinct().ToList();
                var setNames = swapCodes.Count == 0 ? [] : await db.Menu.AsNoTracking().Where(m => m.MenuType == MenuSetRules.Type && m.Code != null && swapCodes.Contains(m.Code))
                    .GroupBy(m => m.Code!).Select(g => new { Code = g.Key, Name = g.First().Name }).ToDictionaryAsync(x => x.Code, x => x.Name);
                var userIds = rows.SelectMany(r => new[] { r.RequestedBy, r.ApprovedBy }).Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
                var users = await db.User.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.UserName);
                var orderIds = rows.Where(r => r.OrderId != null).Select(r => r.OrderId!.Value).ToList();
                // TDM-1: bữa của yêu cầu (nhãn; yêu cầu cũ – bữa duy nhất của món cũ trong thực đơn ngày đó).
                var oldIds = rows.Where(r => r.OriginalDishId != null).Select(r => r.OriginalDishId!.Value).Distinct().ToList();
                var weekLines = await db.MenuLine.AsNoTracking().Where(l => !l.IsDeleted && oldIds.Contains(l.DishId)).ToListAsync();
                var orderCus = await (from o in db.Order.AsNoTracking() join c in db.Customer.AsNoTracking() on o.CustomerId equals c.Id where orderIds.Contains(o.Id) select new { o.Id, Name = c.DisplayName ?? c.Name }).ToDictionaryAsync(x => x.Id, x => x.Name);
                var list = rows.Select(r => new MenuChangeWeekItemModel
                {
                    Id = r.Id, RequestNo = r.RequestNo, MealDate = r.MealDate,
                    OriginalDish = r.OriginalDishId is { } o ? dishes.GetValueOrDefault(o) : MenuChangeScope.ParseSwap(r.Reason) is { } sw ? "Menu " + (setNames.GetValueOrDefault(sw.From) ?? sw.From) : "(bổ sung món)",
                    RequestedDish = r.RequestedDishId is { } n ? dishes.GetValueOrDefault(n) : MenuChangeScope.ParseSwap(r.Reason) is { } sw2 ? "Menu " + (setNames.GetValueOrDefault(sw2.To) ?? sw2.To) : null, Scope = r.OrderId is { } oid ? "Khách " + orderCus.GetValueOrDefault(oid) : "Mọi khách",
                    Quantity = r.Quantity, Reason = MenuChangeScope.Strip(r.Reason), Status = r.RequestStatus, StatusName = r.RequestStatus switch { MenuChangeStatus.Pending => "Chờ duyệt", MenuChangeStatus.Approved => "Đã duyệt", MenuChangeStatus.Rejected => "Từ chối", MenuChangeStatus.Cancelled => "Đã hủy", _ => r.RequestStatus },
                    RequestedBy = r.RequestedBy is { } rb ? users.GetValueOrDefault(rb) : null, ApprovedBy = (r.Reason ?? string.Empty).Contains(AutoApprovedNote) ? AutoApprovedNote : r.ApprovedBy is { } ab ? users.GetValueOrDefault(ab) : null,
                    ApprovedAt = r.ApprovedAt, AutoApproved = (r.Reason ?? string.Empty).Contains(AutoApprovedNote), MenuId = r.MenuId, OriginalDishId = r.OriginalDishId, RequestedDishId = r.RequestedDishId,
                    MealName = MealNameOf(r, weekLines), OptionNo = MenuChangeScope.Parse(r.Reason).OptionNo,
                }).ToList();
                return new Results<MenuChangeWeekItemModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = list.Count };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeekChanges: ", ex.ToString()));
                throw;
            }
        }
    }
}
