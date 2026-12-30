using System.Globalization;
using System.Text.RegularExpressions;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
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
    /// TDM-2 (D-224 a–i, anh chốt 2026-12-25) – lập thực đơn tuần:
    /// <list type="bullet">
    /// <item>Kiểu lập (TDM-QĐ1) + Không phục vụ (TDM-QĐ2) lưu bằng dòng dấu trong <c>Menu.Note</c> (<see cref="ModeMark"/>, <see cref="NoServeMark"/>) – không thêm cột.</item>
    /// <item>Tuần đã qua chặn; tuần đang chạy khóa hôm nay + ngày đã qua (<see cref="DayLockError"/>). Mọi tuần ISO (cả tuần 53).</item>
    /// <item>Kiểu "chọn từng món": dòng mặc định / tối đa theo nhóm món (<see cref="DishRows"/>), mọi dòng cùng lựa chọn 1 (<c>SequenceNo</c> = 1); dòng thêm trống không báo thiếu.</item>
    /// <item>Cảnh báo (<see cref="MenuWeekWarnModel"/>): chỉ thiếu công thức khóa chặn gửi / duyệt; còn lại người gửi / duyệt tick "đã xem" (ghi lịch sử).</item>
    /// <item>Duyệt: người lập không tự duyệt; nhóm duyệt thay (CEO) chỉ từ 15:00 thứ Sáu tuần trước (<c>Menu:BackupApproveTime</c>).</item>
    /// </list>
    /// </summary>
    public partial class MenuService
    {
        internal const string ModeMark = "[Kiểu lập] ", NoServeMark = "[Không phục vụ] ";
        public const string ModeMenu = "MENU", ModeDish = "MON";
        public const string WarnNoDish = "NO_DISH", WarnEmpty = "EMPTY", WarnNoServe = "NO_SERVE", WarnDuplicate = "DUPLICATE", WarnFc = "FC_OVER", WarnNoRecipe = "NO_RECIPE";
        private static readonly string[] StateMarks = [ModeMark, NoServeMark, OptionsMark];

        /// <summary>Một nhóm món của bữa (kiểu chọn từng món): tên DishCategory, số dòng mặc định, số dòng tối đa (+ thêm tối đa 2 dòng; canh / cơm / tráng miệng không thêm).</summary>
        internal sealed record DishRow(string Category, int Base, int Max, string[]? Also = null);

        /// <summary>TDM-5 (D-224 e, TDM-QĐ17): nhóm đồ uống (1 cấp – D-102). Món của nhóm này nằm chung dòng "Món ăn sáng" / "Món ăn đêm" (<see cref="DishRow.Also"/>), không tính trùng.</summary>
        internal const string DrinkGroup = "Đồ uống";

        /// <summary>D-224 c: Sáng 3 (tối đa 5); Trưa / Tối mỗi nhóm 1 dòng – chính / phụ / rau tối đa 3; Đêm 2 (tối đa 4). Tên nhóm = DishCategory.Name trên DB.</summary>
        internal static readonly IReadOnlyDictionary<string, DishRow[]> DishRows = new Dictionary<string, DishRow[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["SANG"] = [new("Món ăn sáng", 3, 5, [DrinkGroup])],
            ["TRUA"] = [new("Món chính", 1, 3), new("Món phụ", 1, 3), new("Món rau", 1, 3), new("Món canh", 1, 1), new("Món cơm", 1, 1), new("Món tráng miệng", 1, 1)],
            ["TOI"] = [new("Món chính", 1, 3), new("Món phụ", 1, 3), new("Món rau", 1, 3), new("Món canh", 1, 1), new("Món cơm", 1, 1), new("Món tráng miệng", 1, 1)],
            ["DEM"] = [new("Món ăn đêm", 2, 4, [DrinkGroup])],
        };

        /// <summary>TDM-5: nhóm món → nhóm DÒNG của lưới theo bữa (nhóm trong <see cref="DishRow.Also"/> → nhóm dòng; nhóm khác giữ nguyên).</summary>
        internal sealed class RowAlias
        {
            private readonly Dictionary<string, Dictionary<Guid, Guid>> _map = new(StringComparer.OrdinalIgnoreCase);

            public RowAlias(IEnumerable<(Guid Id, string? Name)> cats)
            {
                var list = cats.ToList();
                foreach (var (meal, rows) in DishRows)
                {
                    var m = new Dictionary<Guid, Guid>();
                    foreach (var r in rows)
                    {
                        var rowCat = list.FirstOrDefault(c => string.Equals(c.Name?.Trim(), r.Category, StringComparison.OrdinalIgnoreCase));
                        if (rowCat.Id == Guid.Empty)
                        {
                            continue;
                        }
                        foreach (var c in list.Where(c => (r.Also ?? []).Any(a => string.Equals(c.Name?.Trim(), a, StringComparison.OrdinalIgnoreCase))))
                        {
                            m[c.Id] = rowCat.Id;
                        }
                    }
                    _map[meal] = m;
                }
            }

            public Guid? Row(string? meal, Guid? cat) => cat is { } c && _map.TryGetValue(meal ?? string.Empty, out var m) && m.TryGetValue(c, out var r) ? r : cat;

            /// <summary>Nhóm phụ lấy chung dòng <paramref name="rowCat"/> ở bữa <paramref name="meal"/>.</summary>
            public List<Guid> Kids(string? meal, Guid? rowCat) => rowCat is { } rc && _map.TryGetValue(meal ?? string.Empty, out var m) ? [.. m.Where(kv => kv.Value == rc).Select(kv => kv.Key)] : [];
        }

        private async Task<RowAlias> RowAliasAsync()
            => new((await _unitOfWork.DbContext.DishCategory.AsNoTracking().Where(c => !c.IsDeleted).Select(c => new { c.Id, c.Name }).ToListAsync()).Select(c => (c.Id, c.Name)));

        private static readonly SemaphoreSlim CreateWeekGate = new(1, 1);

        // ------------------------------------------------------------------ dấu trạng thái trong Menu.Note

        private static string? StateLine(string? note, string mark)
            => (note ?? string.Empty).Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.StartsWith(mark, StringComparison.Ordinal))?[mark.Length..].Trim();

        /// <summary>Ghi lại một dòng dấu trạng thái (thay dòng cũ cùng dấu; giá trị rỗng = bỏ dòng).</summary>
        internal static string? WithStateLine(string? note, string mark, string? value)
        {
            var keep = (note ?? string.Empty).Split('\n').Where(l => !l.TrimStart().StartsWith(mark, StringComparison.Ordinal) && l.Trim().Length > 0).ToList();
            if (!string.IsNullOrWhiteSpace(value))
            {
                keep.Add(mark + value.Trim());
            }
            return keep.Count == 0 ? null : string.Join("\n", keep);
        }

        /// <summary>Kiểu lập: dấu <see cref="ModeMark"/>; tuần cũ không dấu = kiểu menu (giữ hành vi cũ – AC 11).</summary>
        public static string ModeOf(Menu? menu) => StateLine(menu?.Note, ModeMark)?.ToUpperInvariant() switch { ModeDish => ModeDish, ModeLc => ModeLc, _ => ModeMenu };

        public static string ModeName(string mode) => mode switch { ModeDish => "Chọn từng món", ModeLc => "Nhiều lựa chọn", _ => "Theo menu" };

        /// <summary>Khóa "thứ|bữa" Không phục vụ của tuần.</summary>
        public static HashSet<string> NoServeOf(Menu? menu)
            => (StateLine(menu?.Note, NoServeMark) ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => Regex.Match(x, @"^([1-7])([A-Za-z]+)$")).Where(m => m.Success).Select(m => NoServeKey(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), m.Groups[2].Value))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

        public static string NoServeKey(int day, string? meal) => $"{day}|{(meal ?? string.Empty).Trim().ToUpperInvariant()}";

        /// <summary>TDM-4 (D-224 g): bữa Không phục vụ của một ngày ăn (thực đơn chung của tuần) – dùng cho khóa nhập suất.</summary>
        public async Task<HashSet<string>> NoServeMealsAsync(DateTime date)
        {
            var menu = await WeekMenuAsync(OrderService.MondayOf(date));
            int day = MenuDayOf(date);
            return NoServeOf(menu).Where(k => k.StartsWith(day + "|", StringComparison.Ordinal)).Select(k => k[(k.IndexOf('|') + 1)..]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        // ------------------------------------------------------------------ khóa ngày / tuần

        /// <summary>Số ngày đầu tuần đã khóa: tuần đang chạy = hôm nay + ngày đã qua; tuần sau = 0; tuần đã qua = 7.</summary>
        private int LockedDaysOf(DateTime monday) => Math.Clamp((_clock.Today - monday.Date).Days + 1, 0, 7);

        /// <summary>D-224 a: ngày của tuần đang chạy đã qua / hôm nay → không sửa (thông báo); null = sửa được.</summary>
        private string? DayLockError(DateTime monday, int day)
            => day <= LockedDaysOf(monday)
                ? string.Format(ConstantHelper.Message.MenuWeekDayLocked, monday.AddDays(day - 1).ToString("dd/MM", CultureInfo.InvariantCulture))
                : null;

        private static DishRow? DishRowOf(string meal, string? categoryName)
            => DishRows.TryGetValue(meal, out var rows) ? rows.FirstOrDefault(r => string.Equals(r.Category, (categoryName ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase)) : null;

        /// <summary>
        /// D-224 e: món miễn "trùng" – cơm và đồ uống. TDM-5 (TDM-QĐ17): nhận theo NHÓM món của chính món (nhóm có chữ "cơm" / "uống" –
        /// sữa, nước chuyển sang nhóm "Đồ uống" bằng DB/scripts/TDM5_drink_groups.sql); không nhận theo tên món. <paramref name="dishName"/> giữ cho chữ ký cũ.
        /// </summary>
        internal static bool RepeatExempt(string? categoryName, string? dishName)
        {
            _ = dishName;
            string cat = (categoryName ?? string.Empty).Trim();
            return cat.Contains("cơm", StringComparison.OrdinalIgnoreCase) || cat.Contains("uống", StringComparison.OrdinalIgnoreCase);
        }

        // ------------------------------------------------------------------ tạo tuần · đổi kiểu · Không phục vụ

        /// <summary>
        /// D-224 a, b: tạo thực đơn tuần cho mọi tuần từ tuần đang chạy trở đi (tuần đã qua → chặn). Mode: SUGGEST · BLANK · COPY (SourceId) · DISH.
        /// Tuần đã có thực đơn → trả thực đơn đó (không tạo thêm – hai người / bấm đúp cùng lúc qua khóa <see cref="CreateWeekGate"/> rồi kiểm lại).
        /// </summary>
        public async Task<IResult<MenuAutoDraftResultModel>> CreateWeek(MenuWeekCreateRequest request)
        {
            try
            {
                DateTime monday = OrderService.MondayOf(request.WeekStart ?? _clock.Today.AddDays(7));
                if (IsPastWeek(monday))
                {
                    return Result<MenuAutoDraftResultModel>.Fail(string.Format(ConstantHelper.Message.MenuWeekCreatePast, monday.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)));
                }
                string mode = (request.Mode ?? (request.SourceId != null ? "COPY" : request.Blank ? "BLANK" : "SUGGEST")).Trim().ToUpperInvariant();
                if (mode is not ("SUGGEST" or "BLANK" or "COPY" or "DISH" or ModeLc))
                {
                    return Result<MenuAutoDraftResultModel>.Fail(ConstantHelper.Message.MenuWeekModeInvalid);
                }
                // NLC-1 (D-229 d, o): bật Kế hoạch tuần → tuần lập mới dùng bảng nhiều lựa chọn (thay Theo menu / Từng món); chép tuần kiểu cũ → chuyển sang bảng nhiều lựa chọn (D-232 k).
                bool lc = mode == ModeLc || (WeekPlanRules.On(_rules) && mode is "SUGGEST" or "BLANK" or "DISH");
                bool lcSuggest = lc && mode == "SUGGEST";
                if (lc)
                {
                    mode = "BLANK";
                }
                if (mode == "COPY" && request.SourceId == null)
                {
                    return Result<MenuAutoDraftResultModel>.Fail(ConstantHelper.Message.MenuWeekCopyNeedSource);
                }
                await CreateWeekGate.WaitAsync();
                try
                {
                    var r = await AutoDraft(monday, mode == "COPY" ? request.SourceId : null, mode is "BLANK" or "DISH");
                    if (r.ResponseCode == 200 && r.Data is { Created: true, MenuId: { } id })
                    {
                        // Kiểu lập của tuần: chép tuần → kiểu của tuần nguồn; còn lại theo cách lập.
                        string build = lc ? ModeLc : mode == "DISH" ? ModeDish : ModeMenu;
                        Menu? source = null;
                        if (mode == "COPY")
                        {
                            source = await _unitOfWork.DbContext.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == request.SourceId);
                            build = WeekPlanRules.On(_rules) ? ModeLc : ModeOf(source); // D-232 k: một kiểu lập cho mọi tuần mới
                        }
                        var entity = _unitOfWork.MenuRepository.GetSingle(m => m.Id == id && !m.IsDeleted)!;
                        entity.Note = WithStateLine((mode == "DISH" || lc) && entity.Note == "Khung trống" ? null : entity.Note, ModeMark, build);
                        if (build == ModeLc)
                        {
                            // D-229 f: lựa chọn của tuần (chép tuần → lựa chọn của tuần nguồn); không chép menu riêng của khách (6 – 9) sang tuần mới.
                            entity.Note = WithOptions(entity.Note, source != null ? OptionsOf(source) : DefaultOptions());
                            if (source != null && !IsLc(source))
                            {
                                // D-232 k: tuần nguồn kiểu cũ → tuần mới vẫn là bảng nhiều lựa chọn (không chép menu riêng của khách).
                                using var tran = await _unitOfWork.OpenTransaction();
                                await LcConvertAsync(entity, true);
                                _unitOfWork.CommitTransaction();
                            }
                            else if (source != null)
                            {
                                foreach (var l in await _unitOfWork.DbContext.MenuLine.Where(l => l.MenuId == id && !l.IsDeleted && l.SequenceNo >= CustomerOptionMin).ToListAsync())
                                {
                                    l.IsDeleted = true;
                                    _unitOfWork.MenuLineRepository.Update(l);
                                }
                            }
                        }
                        _unitOfWork.MenuRepository.Update(entity);
                        await _unitOfWork.MenuRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                        if (mode == "COPY")
                        {
                            await ClearLockedDaysAsync(entity, monday);
                        }
                        if (mode == "DISH")
                        {
                            r.Data.Message = string.Format(ConstantHelper.Message.MenuWeekDishCreated, entity.Code);
                        }
                        if (build == ModeLc)
                        {
                            r.Data.Message = string.Format(ConstantHelper.Message.MenuWeekLcCreated, entity.Code);
                            if (lcSuggest)
                            {
                                var (filled, forced) = await LcSuggestAsync(entity, null, false);
                                r.Data.Message += " · " + string.Format(ConstantHelper.Message.MenuLcSuggested, filled, forced);
                            }
                        }
                    }
                    return r;
                }
                finally
                {
                    CreateWeekGate.Release();
                }
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateWeek: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Chép tuần vào tuần đang chạy: bỏ món của ngày đã khóa (hôm nay + ngày qua) – không sửa được nữa.</summary>
        private async Task ClearLockedDaysAsync(Menu menu, DateTime monday)
        {
            int locked = LockedDaysOf(monday);
            if (locked <= 0)
            {
                return;
            }
            var lines = await _unitOfWork.DbContext.MenuLine.Where(l => l.MenuId == menu.Id && !l.IsDeleted && l.DayOfWeek <= locked).ToListAsync();
            foreach (var l in lines)
            {
                l.IsDeleted = true;
                _unitOfWork.MenuLineRepository.Update(l);
            }
            if (lines.Count > 0)
            {
                await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            }
        }

        /// <summary>D-224 b: đổi kiểu lập – chỉ Nháp / bị trả lại; còn món đã chọn → phải xác nhận (Confirm) rồi xóa món (trừ ngày đã khóa).</summary>
        public async Task<IResult<MenuWeekModel>> ChangeWeekMode(MenuWeekModeRequest request)
        {
            try
            {
                string mode = (request.Mode ?? string.Empty).Trim().ToUpperInvariant();
                // D-232 k: bật Kế hoạch tuần → chỉ còn bảng nhiều lựa chọn; hai kiểu cũ chỉ dùng khi tắt công tắc.
                if (WeekPlanRules.On(_rules) ? mode != ModeLc : mode is not (ModeMenu or ModeDish))
                {
                    return Result<MenuWeekModel>.Fail(ConstantHelper.Message.MenuWeekModeInvalid);
                }
                var (menu, error) = await EditableMenuAsync(request.Id);
                if (error != null)
                {
                    return Result<MenuWeekModel>.Fail(error);
                }
                DateTime monday = OrderService.MondayOf(menu!.EffectiveFrom ?? _clock.Today);
                if (ModeOf(menu) == mode)
                {
                    return Result<MenuWeekModel>.Success(await BuildWeekAsync(monday), ConstantHelper.Message.SaveSuccess);
                }
                if (mode == ModeLc)
                {
                    return await ConvertToLcAsync(menu, monday);
                }
                int locked = LockedDaysOf(monday);
                var lines = await _unitOfWork.DbContext.MenuLine.Where(l => l.MenuId == menu.Id && !l.IsDeleted && l.DayOfWeek > locked).ToListAsync();
                if (lines.Count > 0 && !request.Confirm)
                {
                    return Result<MenuWeekModel>.Fail(string.Format(ConstantHelper.Message.MenuWeekModeConfirm, lines.Count));
                }
                using (var tran = await _unitOfWork.OpenTransaction())
                {
                    foreach (var l in lines)
                    {
                        l.IsDeleted = true;
                        _unitOfWork.MenuLineRepository.Update(l);
                    }
                    var entity = _unitOfWork.MenuRepository.GetSingle(m => m.Id == menu.Id && !m.IsDeleted)!;
                    entity.Note = WithStateLine(entity.Note, ModeMark, mode);
                    _unitOfWork.MenuRepository.Update(entity);
                    await _unitOfWork.MenuRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                    _unitOfWork.CommitTransaction();
                }
                return Result<MenuWeekModel>.Success(await BuildWeekAsync(monday), string.Format(ConstantHelper.Message.MenuWeekModeChanged, ModeName(mode), lines.Count));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ChangeWeekMode: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>D-224 g: đặt / bỏ Không phục vụ cho bữa của ngày (Nháp, ngày chưa khóa) – đặt thì bỏ món của bữa đó; khóa nhập suất ở đăng ký / đơn (TDM-4).</summary>
        public async Task<IResult<MenuWeekModel>> SetNoServe(MenuNoServeRequest request)
        {
            try
            {
                string? meal = CellMeal(request.MealType);
                if (meal == null || request.Day is < 1 or > 7)
                {
                    return Result<MenuWeekModel>.Fail(ConstantHelper.Message.MenuCellInvalid);
                }
                var (menu, error) = await EditableMenuAsync(request.Id);
                if (error != null)
                {
                    return Result<MenuWeekModel>.Fail(error);
                }
                DateTime monday = OrderService.MondayOf(menu!.EffectiveFrom ?? _clock.Today);
                if (DayLockError(monday, request.Day) is { } locked)
                {
                    return Result<MenuWeekModel>.Fail(locked);
                }
                var keys = NoServeOf(menu);
                string key = NoServeKey(request.Day, meal);
                if (request.NoServe) keys.Add(key); else keys.Remove(key);
                using (var tran = await _unitOfWork.OpenTransaction())
                {
                    if (request.NoServe)
                    {
                        var lines = await _unitOfWork.DbContext.MenuLine.Where(l => l.MenuId == menu.Id && !l.IsDeleted && l.DayOfWeek == request.Day && l.MealType == meal).ToListAsync();
                        foreach (var l in lines)
                        {
                            l.IsDeleted = true;
                            _unitOfWork.MenuLineRepository.Update(l);
                        }
                    }
                    var entity = _unitOfWork.MenuRepository.GetSingle(m => m.Id == menu.Id && !m.IsDeleted)!;
                    entity.Note = WithStateLine(entity.Note, NoServeMark, string.Join(" ", keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => k.Replace("|", string.Empty))));
                    _unitOfWork.MenuRepository.Update(entity);
                    await _unitOfWork.MenuRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                    _unitOfWork.CommitTransaction();
                }
                return Result<MenuWeekModel>.Success(await BuildWeekAsync(monday),
                    string.Format(request.NoServe ? ConstantHelper.Message.MenuNoServeSet : ConstantHelper.Message.MenuNoServeCleared, MealName(meal), DayLabel(request.Day)));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SetNoServe: ", ex.ToString()));
                throw;
            }
        }

        // ------------------------------------------------------------------ kiểm ô

        /// <summary>
        /// Kiểm một ô trước khi ghi (cả 2 kiểu): đúng kiểu lập, ngày chưa khóa, bữa không phải Không phục vụ; kiểu chọn từng món: nhóm thuộc bữa,
        /// dòng thứ <paramref name="slot"/> trong giới hạn nhóm. Lỗi → thông báo; null = ghi được.
        /// </summary>
        private async Task<string?> CellGuardAsync(Menu menu, string meal, int day, bool dishMode, Guid? categoryId, int slot)
        {
            // Tuần kiểu món: không chọn menu cho ô. Tuần kiểu menu cũ vẫn sửa ô món như trước (SaveCell – AC 11).
            bool weekDish = ModeOf(menu) == ModeDish;
            if (!dishMode && weekDish)
            {
                return ConstantHelper.Message.MenuWeekIsDishMode;
            }
            DateTime monday = OrderService.MondayOf(menu.EffectiveFrom ?? _clock.Today);
            if (DayLockError(monday, day) is { } locked)
            {
                return locked;
            }
            if (NoServeOf(menu).Contains(NoServeKey(day, meal)))
            {
                return string.Format(ConstantHelper.Message.MenuNoServeLocked, MealName(meal), DayLabel(day));
            }
            if (!dishMode || !weekDish)
            {
                return null;
            }
            string? catName = categoryId is { } c ? await _unitOfWork.DbContext.DishCategory.AsNoTracking().Where(x => x.Id == c).Select(x => x.Name).FirstOrDefaultAsync() : null;
            var row = DishRowOf(meal, catName);
            if (row == null)
            {
                return string.Format(ConstantHelper.Message.MenuDishRowWrongGroup, catName ?? "(chưa chọn nhóm)", MealName(meal));
            }
            return slot >= row.Max ? string.Format(ConstantHelper.Message.MenuDishRowMax, row.Category, row.Max) : null;
        }

        // ------------------------------------------------------------------ gợi ý món (kiểu chọn từng món)

        private sealed record PoolDish(Guid Id, string? Name, Guid? CategoryId, string? CategoryName, decimal? Cost);

        /// <summary>
        /// D-224 e: gợi ý món cho ô trống (hoặc làm lại cả tuần, trừ ngày đã khóa / Không phục vụ): đúng nhóm, có công thức khóa, đang dùng;
        /// không trùng trong ngày / trong tuần (món chính so cả cuối tuần trước); cơm / đồ uống được trùng. Thiếu món → xoay đều (món dùng ít nhất) + đếm "buộc trùng".
        /// </summary>
        private async Task<(int Filled, int Forced)> SuggestDishWeekAsync(Menu menu, bool onlyEmpty)
        {
            var db = _unitOfWork.DbContext;
            DateTime monday = OrderService.MondayOf(menu.EffectiveFrom ?? _clock.Today);
            int locked = LockedDaysOf(monday);
            var noServe = NoServeOf(menu);
            var cats = await db.DishCategory.AsNoTracking().Where(c => !c.IsDeleted).Select(c => new { c.Id, c.Name }).ToListAsync();
            var lockedDish = (await db.Recipe.AsNoTracking().Where(r => !r.IsDeleted && r.Status == RecipeStatus.Locked).Select(r => r.DishId).Distinct().ToListAsync()).ToHashSet();
            var pool = (await db.Dish.AsNoTracking().Where(d => !d.IsDeleted && (d.Status == null || d.Status == "Active") && (d.Code == null || !d.Code.StartsWith(PackagingNormService.DishPrefix)))
                    .Select(d => new { d.Id, d.Name, Cat = d.DishCategoryId ?? d.CategoryId, d.StandardCost }).ToListAsync())
                .Where(d => lockedDish.Contains(d.Id))
                .Select(d => new PoolDish(d.Id, d.Name, d.Cat, d.Cat is { } c ? cats.FirstOrDefault(x => x.Id == c)?.Name : null, d.StandardCost)).ToList();
            var lines = await db.MenuLine.Where(l => l.MenuId == menu.Id && !l.IsDeleted && l.DayOfWeek >= 1 && l.DayOfWeek <= 7).ToListAsync();
            var info = pool.ToDictionary(p => p.Id);
            foreach (var extra in await DishInfoAsync(lines.Select(l => l.DishId).Where(id => !info.ContainsKey(id))))
            {
                info[extra.Key] = new PoolDish(extra.Key, extra.Value.Name, extra.Value.CategoryId, extra.Value.CategoryId is { } c ? cats.FirstOrDefault(x => x.Id == c)?.Name : null, extra.Value.Cost);
            }
            var prevMenu = await WeekMenuAsync(monday.AddDays(-7), IsPastWeek(monday.AddDays(-7)));
            var prevMains = prevMenu == null ? [] : (await db.MenuLine.AsNoTracking().Where(l => l.MenuId == prevMenu.Id && !l.IsDeleted && l.DayOfWeek >= 5).Select(l => l.DishId).ToListAsync())
                .Where(id => IsMainCategory(info.GetValueOrDefault(id)?.CategoryName ?? string.Empty)).ToHashSet();
            if (!onlyEmpty)
            {
                foreach (var l in lines.Where(l => l.DayOfWeek > locked && !noServe.Contains(NoServeKey(l.DayOfWeek ?? 0, l.MealType))))
                {
                    l.IsDeleted = true;
                    _unitOfWork.MenuLineRepository.Update(l);
                }
                lines = lines.Where(l => !l.IsDeleted).ToList();
            }
            var useCount = new Dictionary<Guid, int>();
            foreach (var l in lines)
            {
                useCount[l.DishId] = useCount.GetValueOrDefault(l.DishId) + 1;
            }
            int filled = 0, forced = 0;
            var alias = await RowAliasAsync();
            foreach (string meal in WeekMealOrder)
            {
                foreach (var row in DishRows[meal])
                {
                    var cat = cats.FirstOrDefault(c => string.Equals(c.Name, row.Category, StringComparison.OrdinalIgnoreCase));
                    if (cat == null)
                    {
                        continue;
                    }
                    var candidates = pool.Where(p => alias.Row(meal, p.CategoryId) == cat.Id).ToList();
                    for (int day = locked + 1; day <= 7; day++)
                    {
                        if (noServe.Contains(NoServeKey(day, meal)))
                        {
                            continue;
                        }
                        var cell = lines.Where(l => l.DayOfWeek == day && string.Equals(l.MealType, meal, StringComparison.OrdinalIgnoreCase) && alias.Row(meal, info.GetValueOrDefault(l.DishId)?.CategoryId) == cat.Id).ToList();
                        for (int slot = cell.Count; slot < row.Base; slot++)
                        {
                            var dayUsed = lines.Where(l => l.DayOfWeek == day).Select(l => l.DishId).ToHashSet();
                            bool exempt = RepeatExempt(row.Category, null);
                            // D-224 e: cơm / đồ uống được lặp cả trong ngày và trong tuần.
                            var fresh = candidates.Where(p => (exempt || RepeatExempt(p.CategoryName, p.Name) || (!dayUsed.Contains(p.Id) && useCount.GetValueOrDefault(p.Id) == 0))
                                && !(IsMainCategory(row.Category) && day <= 3 && prevMains.Contains(p.Id))).ToList();
                            PoolDish? pick = fresh.OrderBy(p => useCount.GetValueOrDefault(p.Id)).ThenBy(p => p.Name, StringComparer.Ordinal).FirstOrDefault();
                            if (pick == null)
                            {
                                // Thiếu món: xoay đều – món dùng ít nhất trong tuần, không trùng trong ngày.
                                pick = candidates.Where(p => !dayUsed.Contains(p.Id) || RepeatExempt(p.CategoryName, p.Name)).OrderBy(p => useCount.GetValueOrDefault(p.Id)).ThenBy(p => p.Name, StringComparer.Ordinal).FirstOrDefault();
                                if (pick == null)
                                {
                                    break;
                                }
                                forced++;
                            }
                            var line = new MenuLine
                            {
                                Id = Guid.NewGuid(), MenuId = menu.Id, DishId = pick.Id, MealType = meal, SequenceNo = 1, DayOfWeek = day,
                                SortOrder = MealSort(meal) + lines.Count(l => l.DayOfWeek == day && string.Equals(l.MealType, meal, StringComparison.OrdinalIgnoreCase)), PortionQty = 1, IsRequired = true,
                            };
                            _unitOfWork.MenuLineRepository.Add(line);
                            lines.Add(line);
                            useCount[pick.Id] = useCount.GetValueOrDefault(pick.Id) + 1;
                            filled++;
                        }
                    }
                }
            }
            return (filled, forced);
        }

        // ------------------------------------------------------------------ cảnh báo · quyền duyệt

        /// <summary>
        /// Cảnh báo của tuần (cả 2 kiểu) + "Cần xem ngay" + tên món thiếu công thức. Gọi cuối <see cref="BuildWeekAsync"/>.
        /// </summary>
        private async Task FillWarningsAsync(MenuWeekModel model, Menu? menu, List<MenuLine> lines, DateTime monday)
        {
            var noServe = NoServeOf(menu);
            model.BuildMode = ModeOf(menu);
            model.BuildModeName = ModeName(model.BuildMode);
            model.LcNewWeeks = WeekPlanRules.On(_rules);
            model.NeedConvert = CanConvertToLc(menu);
            model.ListNoServe = [.. noServe.OrderBy(k => k, StringComparer.Ordinal)];
            model.LockedDays = model.IsPast ? 7 : LockedDaysOf(monday);
            if (menu == null)
            {
                return;
            }
            var warn = model.ListWarn;
            // Kiểu menu (tuần cũ): chỉ báo "chưa có món" cho bữa có trên lưới (bữa có giá / có dòng) – giữ hành vi cũ (AC 11).
            var gridMeals = model.ListMeal.Select(m => m.MealType).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var mealsWithLines = lines.Where(l => (l.SequenceNo ?? 1) == 1).Select(l => NoServeKey(l.DayOfWeek ?? 0, l.MealType)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (string meal in WeekMealOrder)
            {
                for (int day = 1; day <= 7; day++)
                {
                    string key = NoServeKey(day, meal);
                    if (noServe.Contains(key))
                    {
                        warn.Add(new MenuWeekWarnModel { Kind = WarnNoServe, Day = day, MealType = meal, Text = $"{MealName(meal)} {DowShort(day)}: Không phục vụ" });
                    }
                    else if (!mealsWithLines.Contains(key) && day > model.LockedDays && gridMeals.Contains(meal))
                    {
                        warn.Add(new MenuWeekWarnModel { Kind = WarnNoDish, Day = day, MealType = meal, Text = $"{MealName(meal)} {DowShort(day)}: chưa có món" });
                    }
                }
            }
            bool lc = model.BuildMode == ModeLc;
            if (lc)
            {
                // NLC-2 (D-229 e): cảnh báo ghi rõ lựa chọn nào; món kèm trống không báo; sáng / đêm lặp giữa các ngày không báo (LcBuildMeals đã đặt cờ).
                foreach (var meal in model.ListMeal)
                {
                    foreach (var cell in meal.DrinkRow?.ListCell ?? [])
                    {
                        if (cell.Flag == FlagEmpty && mealsWithLines.Contains(NoServeKey(cell.Day, meal.MealType)))
                        {
                            warn.Add(new MenuWeekWarnModel { Kind = WarnEmpty, Day = cell.Day, MealType = meal.MealType, Text = $"{MealName(meal.MealType)} {DowShort(cell.Day)}: chưa chọn đồ uống cả ngày" });
                        }
                        else if (cell.Flag == FlagDuplicate)
                        {
                            warn.Add(new MenuWeekWarnModel { Kind = WarnDuplicate, Day = cell.Day, MealType = meal.MealType, Text = $"{MealName(meal.MealType)} {DowShort(cell.Day)}: đồ uống {cell.DishName} lặp ngày liền trước" });
                        }
                    }
                    foreach (var option in meal.ListOption)
                    {
                        foreach (var row in option.ListRow)
                        {
                            foreach (var cell in row.ListCell)
                            {
                                string where = $"{MealName(meal.MealType)} {DowShort(cell.Day)} · {option.Name}";
                                if (cell.Flag == FlagEmpty)
                                {
                                    warn.Add(new MenuWeekWarnModel { Kind = WarnEmpty, Day = cell.Day, MealType = meal.MealType, Text = $"{where}: còn trống {row.CategoryName}" });
                                }
                                else if (cell.Flag == FlagDuplicate)
                                {
                                    warn.Add(new MenuWeekWarnModel { Kind = WarnDuplicate, Day = cell.Day, MealType = meal.MealType, Text = $"{where}: món chính {cell.DishName} trùng" });
                                }
                            }
                        }
                    }
                }
            }
            else if (model.BuildMode == ModeDish)
            {
                // Món trùng: một dòng mỗi món, kèm các bữa đang dùng (vd "Chuối: T2 Trưa, CN Tối").
                var dups = model.ListMeal.SelectMany(meal => meal.ListOption.SelectMany(o => o.ListRow).SelectMany(r => r.ListCell.Where(c => c.Flag == FlagDuplicate).Select(c => (meal.MealType, c.Day, c.DishName))))
                    .GroupBy(x => x.DishName ?? string.Empty).OrderBy(g => g.Min(x => x.Day)).ToList();
                foreach (var g in dups)
                {
                    var first = g.OrderBy(x => x.Day).ThenBy(x => MealRank(x.MealType)).First();
                    warn.Add(new MenuWeekWarnModel { Kind = WarnDuplicate, Day = first.Day, MealType = first.MealType, Text = $"{g.Key}: {string.Join(", ", g.OrderBy(x => x.Day).ThenBy(x => MealRank(x.MealType)).Select(x => $"{DowShort(x.Day)} {MealName(x.MealType)}").Distinct())}" });
                }
                foreach (var meal in model.ListMeal)
                {
                    foreach (var row in meal.ListOption.SelectMany(o => o.ListRow))
                    {
                        foreach (var cell in row.ListCell.Where(c => c.Flag == FlagEmpty && mealsWithLines.Contains(NoServeKey(c.Day, meal.MealType))))
                        {
                            warn.Add(new MenuWeekWarnModel { Kind = WarnEmpty, Day = cell.Day, MealType = meal.MealType, Text = $"{MealName(meal.MealType)} {DowShort(cell.Day)}: còn trống {row.CategoryName}" });
                        }
                    }
                }
            }
            else
            {
                foreach (var c in model.ListSetCell.Where(c => c.Repeat || c.DupMain))
                {
                    warn.Add(new MenuWeekWarnModel { Kind = WarnDuplicate, Day = c.Day, MealType = c.MealType, Text = $"{MealName(c.MealType)} {DowShort(c.Day)}: {(c.Repeat ? "menu " + c.SetName + " lặp trong tuần" : "món chính trùng")}" });
                }
            }
            foreach (var f in model.ListFcOver)
            {
                int day = MenuDayOf(f.Date);
                string opt = lc ? " · " + OptionName(f.MealType, f.OptionNo) : string.Empty;
                warn.Add(new MenuWeekWarnModel { Kind = WarnFc, Day = day, MealType = f.MealType, Text = $"{MealName(f.MealType)} {DowShort(day)}{opt}: FC {ProductionRules.NumVi(f.FcPct)} % vượt {ProductionRules.NumVi(model.FcTargetPct)} %" });
            }
            var info = await DishInfoAsync(lines.Select(l => l.DishId));
            model.ListMissingRecipe = [.. lines.Select(l => info.GetValueOrDefault(l.DishId)).Where(d => d is { HasRecipe: false }).Select(d => d!.Name ?? string.Empty).Distinct().OrderBy(n => n)];
            model.MissingRecipe = model.ListMissingRecipe.Count;
            foreach (string name in model.ListMissingRecipe)
            {
                // NLC-2: tuần nhiều lựa chọn – ghi chỗ dùng (bữa, thứ, lựa chọn).
                string at = !lc ? string.Empty : " (" + string.Join(", ", model.ListMeal.SelectMany(m => m.ListOption.SelectMany(o => o.ListRow.SelectMany(r => r.ListCell)
                        .Where(c => c.Flag == FlagNoRecipe && c.DishName == name && !c.Inherited).Select(c => $"{MealName(m.MealType)} {DowShort(c.Day)} · {o.Name}")))
                    .Concat(model.ListMeal.SelectMany(m => (m.DrinkRow?.ListCell ?? []).Where(c => c.Flag == FlagNoRecipe && c.DishName == name).Select(c => $"{MealName(m.MealType)} {DowShort(c.Day)} · đồ uống")))
                    .Distinct().Take(6)) + ")";
                warn.Add(new MenuWeekWarnModel { Kind = WarnNoRecipe, Text = $"{name}{(at == " ()" ? string.Empty : at)}: thiếu công thức khóa – phải khóa công thức trước khi gửi" });
            }
            // Cần xem ngay: suất đã đặt vào bữa Không phục vụ / bữa chưa có món.
            var bad = warn.Where(w => w.Kind is WarnNoServe or WarnNoDish).Select(w => NoServeKey(w.Day, w.MealType)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (bad.Count > 0)
            {
                DateTime end = monday.AddDays(7);
                var ordered = await (from l in _unitOfWork.DbContext.OrderLine.AsNoTracking()
                                     join o in _unitOfWork.DbContext.Order.AsNoTracking() on l.OrderId equals o.Id
                                     where !l.IsDeleted && !o.IsDeleted && o.Status != OrderStatus.Cancelled && o.MealDate >= monday && o.MealDate < end && l.Quantity > 0
                                     select new { o.MealDate, l.MealType, l.Quantity }).ToListAsync();
                foreach (var g in ordered.GroupBy(x => NoServeKey(MenuDayOf(x.MealDate), x.MealType)).Where(g => bad.Contains(g.Key)).OrderBy(g => g.Key, StringComparer.Ordinal))
                {
                    var first = g.First();
                    bool ns = noServe.Contains(g.Key);
                    model.ListAttention.Add($"{MealName(first.MealType)} {DowShort(MenuDayOf(first.MealDate))} {first.MealDate:dd/MM}: đã đặt {ProductionRules.NumVi(g.Sum(x => x.Quantity))} suất nhưng {(ns ? "Không phục vụ" : "chưa có món")}");
                }
            }
            await FillApproverAsync(model, menu, monday);
        }

        /// <summary>D-224 i: người lập không tự duyệt; nhóm duyệt thay chỉ từ mốc thứ Sáu tuần trước. Quản trị (IsAdmin) bỏ qua (công cụ dev / kiểm thử).</summary>
        private async Task FillApproverAsync(MenuWeekModel model, Menu menu, DateTime monday)
        {
            model.ApproveBlockReason = await ApproveBlockAsync(menu, monday);
            // KHT-2 (D-228 c): có yêu cầu duyệt 2 cấp → nhãn cấp đang chờ + người xem duyệt được không theo engine (quyền cấp, tự duyệt, đã duyệt cấp trước).
            await FillApprovalLevelAsync(model, menu.Id);
            if (model.ApprovalRequestId != null && _currentActor.Actor is { Type: not AppDelicare.Data.Share.ActorType.System })
            {
                var (can, reason) = await Approvals.CanDecideAsync(WeekPlanRules.MenuBusinessType, menu.Id);
                model.ApproveBlockReason = can ? null : reason ?? ConstantHelper.Message.ApprovalNoRight;
            }
            model.ActorCanApprove = model.ApproveBlockReason == null;
        }

        private async Task<string?> ApproveBlockAsync(Menu menu, DateTime monday)
        {
            var actor = _currentActor.Actor;
            if (actor == null || actor.Type == ActorType.System)
            {
                return null;
            }
            var db = _unitOfWork.DbContext;
            if (await db.User.AsNoTracking().Where(u => u.Id == actor.UserId).Select(u => u.IsAdmin).FirstOrDefaultAsync() == true)
            {
                return null;
            }
            if (menu.CreatedBy == actor.UserId)
            {
                return ConstantHelper.Message.MenuWeekSelfApprove;
            }
            var backup = _rules.Menu.BackupApproverGroups.Where(g => !string.IsNullOrWhiteSpace(g)).ToList();
            if (backup.Count == 0)
            {
                return null;
            }
            var primary = await Messaging.RecipientResolver.UsersInGroupsAsync(db, _rules.Menu.ApproverGroups);
            var backupUsers = await Messaging.RecipientResolver.UsersInGroupsAsync(db, backup);
            if (primary.Contains(actor.UserId) || !backupUsers.Contains(actor.UserId))
            {
                return null;
            }
            DateTime from = WeekMoment(monday, _rules.Menu.BackupApproveTime) ?? monday.AddDays(-3).AddHours(15);
            return _clock.Now < from ? string.Format(ConstantHelper.Message.MenuWeekBackupTooEarly, from.ToString("HH:mm dd/MM", CultureInfo.InvariantCulture)) : null;
        }

        /// <summary>"&lt;thứ&gt; HH:mm" của tuần trước tuần <paramref name="monday"/> (vd "Friday 15:00" → thứ Sáu tuần trước 15:00).</summary>
        internal static DateTime? WeekMoment(DateTime monday, string? text)
        {
            var m = Regex.Match(text ?? string.Empty, @"^\s*([A-Za-z]+)\s+(\d{1,2}):(\d{2})\s*$");
            if (!m.Success || !Enum.TryParse<DayOfWeek>(m.Groups[1].Value, true, out var dow))
            {
                return null;
            }
            int offset = ((int)dow + 6) % 7; // thứ Hai = 0
            return monday.Date.AddDays(offset - 7).AddHours(int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)).AddMinutes(int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture));
        }

        /// <summary>Câu "đã xem" ghi vào lịch sử khi gửi / duyệt còn cảnh báo.</summary>
        private static string SeenText(MenuWeekModel w, string? note)
        {
            var kinds = w.ListWarn.GroupBy(x => x.Kind).Select(g => $"{g.Count()} {WarnLabel(g.Key)}").ToList();
            string seen = kinds.Count == 0 ? string.Empty : "Đã xem cảnh báo: " + string.Join(", ", kinds);
            return string.Join(" · ", new[] { note ?? string.Empty, seen }.Where(s => s.Length > 0));
        }

        public static string WarnLabel(string kind) => kind switch
        {
            WarnNoDish => "bữa chưa có món", WarnEmpty => "món còn trống", WarnNoServe => "bữa không phục vụ", WarnDuplicate => "món trùng trong tuần",
            WarnFc => "bữa vượt FC", WarnNoRecipe => "món thiếu công thức", _ => kind,
        };
    }
}
