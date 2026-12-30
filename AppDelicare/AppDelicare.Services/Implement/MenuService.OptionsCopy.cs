using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;
using System.Globalization;

namespace AppDelicare.Services.Implement
{
    /// <summary>KHT-FIX-3: nút “Chép tuần trước” ở bước 1 (mockup thuc-don-nhieu-lua-chon): chép đủ mọi lựa chọn và đồ uống của tuần liền trước vào tuần Nháp đang mở.</summary>
    public partial class MenuService
    {
        /// <summary>
        /// Thay món của các ngày chưa khóa bằng món tuần liền trước (lựa chọn 1 – 5; tuần trước kiểu cũ → xếp như <see cref="LcConvertAsync"/>).
        /// Giữ nguyên: ngày đã khóa, bữa Không phục vụ của tuần này, menu riêng của khách (6 – 9), lựa chọn đang có khách đăng ký. Một giao dịch.
        /// </summary>
        public async Task<IResult<MenuWeekModel>> CopyPreviousWeek(MenuActionRequest request)
        {
            try
            {
                var (menu, error) = await EditableMenuAsync(request.Id);
                if (error != null)
                {
                    return Result<MenuWeekModel>.Fail(error);
                }
                if (!IsLc(menu))
                {
                    return Result<MenuWeekModel>.Fail(ConstantHelper.Message.MenuWeekModeInvalid);
                }
                var db = _unitOfWork.DbContext;
                DateTime monday = OrderService.MondayOf(menu!.EffectiveFrom ?? _clock.Today), end = monday.AddDays(7);
                var source = await WeekMenuAsync(monday.AddDays(-7), true);
                var lines = source == null ? [] : await db.MenuLine.AsNoTracking().Where(l => l.MenuId == source.Id && !l.IsDeleted && l.DayOfWeek >= 1 && l.DayOfWeek <= 7).ToListAsync();
                bool lc = IsLc(source);
                lines = [.. lines.Where(l => lc ? l.SequenceNo is >= 1 and <= WeekOptionMax && !IsCopy(l) : MenuOptionRules.OptionOf(l.SequenceNo) == 1)];
                if (lines.Count == 0)
                {
                    return Result<MenuWeekModel>.Fail(string.Format(ConstantHelper.Message.MenuLcCopyNoSource, monday.AddDays(-7).ToString("dd/MM", CultureInfo.InvariantCulture)));
                }
                int locked = LockedDaysOf(monday), copied = 0;
                var noServe = NoServeOf(menu);
                var cats = lc ? [] : await CategoryNamesAsync(lines.Select(l => l.DishId));
                bool Drink(MenuLine l) => string.Equals(cats.GetValueOrDefault(l.DishId)?.Trim(), DrinkGroup, StringComparison.OrdinalIgnoreCase);
                var used = await (from o in db.Order
                                  join l in db.OrderLine on o.Id equals l.OrderId
                                  where !o.IsDeleted && !l.IsDeleted && o.MealDate >= monday && o.MealDate < end && (l.MenuId == null || l.MenuId == menu.Id) && l.MenuOptionNo > 1 && l.MenuOptionNo <= WeekOptionMax
                                  select new { l.MealType, l.MenuOptionNo }).Distinct().ToListAsync();
                using (var tran = await _unitOfWork.OpenTransaction())
                {
                    try
                    {
                        await LcClearAsync(menu.Id, locked);
                        var kept = await db.MenuLine.AsNoTracking().Where(l => l.MenuId == menu.Id && !l.IsDeleted && l.SequenceNo <= WeekOptionMax).ToListAsync();
                        var map = OptionsOf(lc ? source : null, kept);
                        foreach (var u in used.Where(u => map.ContainsKey(u.MealType ?? string.Empty)))
                        {
                            map[u.MealType!].Add(u.MenuOptionNo!.Value);
                        }
                        foreach (var g in lines.GroupBy(l => (Meal: (l.MealType ?? string.Empty).ToUpperInvariant(), Day: l.DayOfWeek!.Value)).Where(g => map.ContainsKey(g.Key.Meal)))
                        {
                            if (g.Key.Day <= locked || noServe.Contains(NoServeKey(g.Key.Day, g.Key.Meal)))
                            {
                                continue;
                            }
                            var placed = lc ? g.Select(l => (Line: l, Option: l.SequenceNo!.Value, Sort: l.SortOrder))
                                : LcPlace(g.Key.Meal, g, Drink, cats).Select(p => (p.Line, p.Option, Sort: MealSort(g.Key.Meal) + p.Slot));
                            foreach (var (l, option, sort) in placed)
                            {
                                map[g.Key.Meal].Add(option);
                                copied++;
                                _unitOfWork.MenuLineRepository.Add(new MenuLine
                                {
                                    Id = Guid.NewGuid(), MenuId = menu.Id, DishId = l.DishId, MealType = g.Key.Meal, SequenceNo = option, DayOfWeek = g.Key.Day, SortOrder = sort,
                                    PortionQty = l.PortionQty, StandardQuantity = l.StandardQuantity, IsRequired = l.IsRequired, Note = l.Note,
                                    SourceMenuId = lc || !IsChoiceMeal(g.Key.Meal) ? l.SourceMenuId : null,
                                });
                            }
                        }
                        var entity = _unitOfWork.MenuRepository.GetSingle(m => m.Id == menu.Id && !m.IsDeleted)!;
                        entity.Note = WithOptions(entity.Note, map);
                        _unitOfWork.MenuRepository.Update(entity);
                        await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                        await LcSyncAllAsync(menu.Id, locked + 1);
                        _unitOfWork.CommitTransaction();
                    }
                    catch
                    {
                        _unitOfWork.RollbackTransaction();
                        throw;
                    }
                }
                return Result<MenuWeekModel>.Success(await BuildWeekAsync(monday), string.Format(ConstantHelper.Message.MenuLcCopied, copied, monday.AddDays(-7).ToString("dd/MM", CultureInfo.InvariantCulture)));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CopyPreviousWeek: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Xếp món của một bữa một ngày (kiểu cũ) vào lựa chọn và dòng của bảng nhiều lựa chọn – dùng chung cho chuyển kiểu lập và chép tuần.</summary>
        private static List<(MenuLine Line, int Option, int Slot)> LcPlace(string meal, IEnumerable<MenuLine> day, Func<MenuLine, bool> drink, IReadOnlyDictionary<Guid, string?> cats)
        {
            var result = new List<(MenuLine, int, int)>();
            var taken = new HashSet<(int Option, int Slot)>();
            int dishNo = 0;
            foreach (var l in day.OrderBy(l => l.SortOrder).ThenBy(l => l.CreatedDate).ThenBy(l => l.Id).ToList())
            {
                int option = 1, slot;
                if (IsChoiceMeal(meal) && drink(l))
                {
                    slot = DrinkSlot;
                    while (taken.Contains((1, slot)))
                    {
                        slot++;
                    }
                }
                else if (IsChoiceMeal(meal))
                {
                    option = dishNo % WeekOptionMax + 1;
                    int round = dishNo / WeekOptionMax;
                    slot = round < 2 ? round + 1 : ExtraSlot;
                    while (taken.Contains((option, slot)))
                    {
                        slot++;
                    }
                    dishNo++;
                }
                else
                {
                    slot = SlotForCategory(meal, cats.GetValueOrDefault(l.DishId), taken.Select(t => t.Slot).ToHashSet());
                }
                taken.Add((option, slot));
                result.Add((l, option, slot));
            }
            return result;
        }
    }
}
