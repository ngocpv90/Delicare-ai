using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHT-FIX-3 (D-232 k): chuyển tuần lập theo kiểu cũ (Theo menu / Từng món) sang bảng nhiều lựa chọn, không mất món, không mất suất:
    /// <list type="bullet">
    /// <item>Sáng / Đêm: dòng món thứ n → Lựa chọn n (tối đa 5; dư → món kèm, rồi món thêm); đồ uống đầu tiên → đồ uống cả ngày, đồ uống dư → món thêm của Lựa chọn 1.</item>
    /// <item>Trưa / Tối: món vào menu chính đúng dòng theo nhóm món; không khớp dòng nào → món thêm.</item>
    /// <item>Menu thêm của khách (lựa chọn ≥ 2 của kiểu cũ) → menu riêng 6 – 9, dòng đơn đang ăn đổi theo; quá 4 menu một bữa thì không chuyển, báo rõ.</item>
    /// </list>
    /// </summary>
    public partial class MenuService
    {
        /// <summary>Tuần kiểu cũ còn sửa được nội dung: Nháp, chưa gửi duyệt, chưa tới tuần chạy (tuần gửi duyệt / công bố / đang chạy / đã qua giữ nguyên).</summary>
        internal bool CanConvertToLc(Menu? menu) => CanConvertToLc(menu, _rules, _clock.Today);

        internal static bool CanConvertToLc(Menu? menu, AppDelicare.Model.Option.BusinessRulesOptions rules, DateTime today)
            => menu != null && WeekPlanRules.On(rules) && MenuScope.IsCommon(menu.MenuType) && !IsLc(menu) && menu.Status == MenuStatus.Draft
               && WeekStateOf(menu) != StateSubmitted && menu.EffectiveFrom is { } from && OrderService.MondayOf(from) > today;

        /// <summary>Đổi dòng món và dòng đơn sang kiểu nhiều lựa chọn (chưa mở giao dịch – người gọi mở). Trả lỗi hoặc null.</summary>
        private async Task<string?> LcConvertAsync(Menu entity, bool dropCustomerMenus)
        {
            var db = _unitOfWork.DbContext;
            var lines = await db.MenuLine.Where(l => l.MenuId == entity.Id && !l.IsDeleted).ToListAsync();
            if (dropCustomerMenus)
            {
                foreach (var l in lines.Where(l => MenuOptionRules.OptionOf(l.SequenceNo) > 1))
                {
                    l.IsDeleted = true;
                    _unitOfWork.MenuLineRepository.Update(l);
                }
                lines = [.. lines.Where(l => !l.IsDeleted)];
            }
            DateTime monday = OrderService.MondayOf(entity.EffectiveFrom ?? _clock.Today), end = monday.AddDays(7);
            var orderLines = dropCustomerMenus ? [] : await (from o in db.Order
                                                             join l in db.OrderLine on o.Id equals l.OrderId
                                                             where !o.IsDeleted && !l.IsDeleted && o.MealDate >= monday && o.MealDate < end && (l.MenuId == null || l.MenuId == entity.Id) && l.MenuOptionNo > 1
                                                             select l).ToListAsync();
            var cats = await CategoryNamesAsync(lines.Select(l => l.DishId));
            bool Drink(MenuLine l) => string.Equals(cats.GetValueOrDefault(l.DishId)?.Trim(), DrinkGroup, StringComparison.OrdinalIgnoreCase);
            var map = DefaultOptions();
            foreach (string meal in MenuSetRules.Meals)
            {
                var mine = lines.Where(l => string.Equals(l.MealType, meal, StringComparison.OrdinalIgnoreCase)).ToList();
                var ordered = orderLines.Where(l => string.Equals(l.MealType, meal, StringComparison.OrdinalIgnoreCase)).ToList();
                var extra = mine.Select(l => MenuOptionRules.OptionOf(l.SequenceNo)).Concat(ordered.Select(l => l.MenuOptionNo!.Value)).Where(n => n > 1).Distinct().OrderBy(n => n).ToList();
                if (extra.Count > OptionMax - CustomerOptionMin + 1)
                {
                    return string.Format(ConstantHelper.Message.MenuLcConvertTooMany, MealName(meal), extra.Count, OptionMax - CustomerOptionMin + 1);
                }
                var renumber = extra.Select((n, i) => (n, To: CustomerOptionMin + i)).ToDictionary(x => x.n, x => x.To);
                foreach (var l in ordered)
                {
                    l.MenuOptionNo = renumber[l.MenuOptionNo!.Value];
                    _unitOfWork.OrderLineRepository.Update(l);
                }
                foreach (var l in mine.Where(l => MenuOptionRules.OptionOf(l.SequenceNo) > 1))
                {
                    l.SequenceNo = renumber[MenuOptionRules.OptionOf(l.SequenceNo)];
                    _unitOfWork.MenuLineRepository.Update(l);
                }
                foreach (var day in mine.Where(l => MenuOptionRules.OptionOf(l.SequenceNo) == 1).GroupBy(l => l.DayOfWeek))
                {
                    var taken = new HashSet<(int Option, int Slot)>();
                    int dishNo = 0;
                    foreach (var l in day.OrderBy(l => l.SortOrder).ThenBy(l => l.CreatedDate).ThenBy(l => l.Id).ToList())
                    {
                        int option = 1, slot;
                        if (IsChoiceMeal(meal) && Drink(l))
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
                        l.SequenceNo = option;
                        l.SortOrder = MealSort(meal) + slot;
                        if (IsChoiceMeal(meal))
                        {
                            l.SourceMenuId = null; // một menu sáng / đêm cũ tách thành nhiều lựa chọn – không còn là menu đó
                        }
                        _unitOfWork.MenuLineRepository.Update(l);
                        map[meal].Add(option);
                    }
                }
            }
            entity.Note = WithOptions(WithStateLine(entity.Note, ModeMark, ModeLc), map);
            _unitOfWork.MenuRepository.Update(entity);
            await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            await LcSyncAllAsync(entity.Id);
            return null;
        }

        /// <summary>ChangeWeekMode(Mode = LC): không xóa món nên không cần xác nhận; chỉ tuần <see cref="CanConvertToLc"/>.</summary>
        private async Task<IResult<MenuWeekModel>> ConvertToLcAsync(Menu menu, DateTime monday)
        {
            if (!CanConvertToLc(menu))
            {
                return Result<MenuWeekModel>.Fail(ConstantHelper.Message.MenuLcConvertNotAllowed);
            }
            using (var tran = await _unitOfWork.OpenTransaction())
            {
                try
                {
                    var entity = _unitOfWork.MenuRepository.GetSingle(m => m.Id == menu.Id && !m.IsDeleted)!;
                    if (!IsLc(entity) && await LcConvertAsync(entity, false) is { } bad)
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<MenuWeekModel>.Fail(bad);
                    }
                    _unitOfWork.CommitTransaction();
                }
                catch
                {
                    _unitOfWork.RollbackTransaction();
                    throw;
                }
            }
            return Result<MenuWeekModel>.Success(await BuildWeekAsync(monday), ConstantHelper.Message.MenuLcConverted);
        }
    }
}
