using System.Globalization;
using System.Net;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// YCD-1 (D-230 k → q, s): đổi menu phải được Tổng giám đốc duyệt – kiểm ở máy chủ cho <b>mọi</b> đường ghi dòng đơn (bước 2, bước 3, Đơn hàng theo ngày,
    /// phiếu Excel của khách, bot, API). Chỉ chạy khi bật <c>BusinessRules:WeekPlan:Enabled</c>; tắt = đổi menu như cũ (D-230 cuối).
    /// <list type="bullet">
    /// <item>Trưa, Tối: chuyển suất sang mọi menu khác menu chính (menu phụ, menu riêng, menu ngoài thực đơn) → phải duyệt.</item>
    /// <item>Sáng, Đêm: đổi giữa các lựa chọn có trong thực đơn tuần → dùng ngay; menu ngoài thực đơn (menu riêng của khách) → phải duyệt.</item>
    /// <item>Về menu chính, giảm suất menu khác → không cần duyệt. Suất thêm của bữa đã đổi toàn bộ đi theo menu đã đổi (D-227 c) → không cần duyệt lại.</item>
    /// <item>Dữ liệu đổi menu có trước khi bật giữ nguyên (chỉ chặn phần tăng).</item>
    /// </list>
    /// Kiểm ở 2 điểm ghi thấp nhất: dòng mới (<see cref="OptionOfLineAsync"/> qua <c>BuildOrderAsync</c> / <c>BuildNewLineAsync</c>) và đổi số (<see cref="ApplyLinesAsync"/>).
    /// Áp dụng khi được duyệt dùng chính hàm đổi menu D-227 (<see cref="ApplySpecialMenuAsync"/>) trong phạm vi <see cref="AllowMenuWithoutApproval"/>.
    /// </summary>
    public partial class OrderService
    {
        private static readonly AsyncLocal<int> MenuApprovalBypass = new();

        /// <summary>Phạm vi được ghi menu không qua duyệt: áp yêu cầu đã duyệt, hoàn tác, đơn bù phản ánh.</summary>
        internal static IDisposable AllowMenuWithoutApproval() => new BypassScope();

        private sealed class BypassScope : IDisposable
        {
            private bool _done;
            public BypassScope() => MenuApprovalBypass.Value++;
            public void Dispose()
            {
                if (!_done)
                {
                    MenuApprovalBypass.Value--;
                    _done = true;
                }
            }
        }

        /// <summary>Đang bật luật duyệt đổi menu (công tắc Kế hoạch tuần) và không nằm trong phạm vi được miễn.</summary>
        private bool MenuApprovalOn => _rules.WeekPlan.Enabled && MenuApprovalBypass.Value == 0;

        /// <summary>D-230 (m): lựa chọn <paramref name="optionNo"/> (không phải menu chính) của bữa có phải xin Tổng giám đốc duyệt không.</summary>
        public static bool MenuOptionNeedsApproval(string? mealType, int optionNo, MenuOptionModel? option)
        {
            string meal = (mealType ?? string.Empty).Trim().ToUpperInvariant();
            if (meal is not ("SANG" or "DEM"))
            {
                return true;
            }
            // Sáng, Đêm: lựa chọn của thực đơn tuần (1 – 5 tuần nhiều lựa chọn; lựa chọn của chính thực đơn chung ở tuần cũ) dùng ngay.
            return option == null ? optionNo >= MenuService.CustomerOptionMin : !(option.IsWeekOption || option.SetId == null);
        }

        /// <summary>Khóa menu đích (khóa hộp đổi menu) có phải xin duyệt không: khóa lựa chọn tuần → theo bữa; menu soạn sẵn → Sáng / Đêm cũng phải duyệt.</summary>
        internal static bool MenuKeyNeedsApproval(string? mealType, Guid key)
            => key != Guid.Empty && (WeekOptionOfKey(key) is int no ? MenuOptionNeedsApproval(mealType, no, new MenuOptionModel { OptionNo = no, IsWeekOption = true }) : true);

        /// <summary>
        /// Một bữa của một đơn: (lựa chọn, số trước, số sau). Trả câu chặn khi có lựa chọn phải duyệt mà số tăng. Menu chính = lựa chọn nhỏ nhất của thực đơn (thường 1).
        /// </summary>
        private async Task<string?> MenuApprovalErrorAsync(Guid? menuId, string? mealType, DateTime day, IReadOnlyCollection<(int Option, decimal Before, decimal After)> rows)
        {
            if (!MenuApprovalOn || !rows.Any(r => r.After > r.Before))
            {
                return null;
            }
            var options = await MenuOptionRules.OptionsAsync(_unitOfWork.DbContext, menuId, mealType, day);
            int main = options.Count > 0 ? options.Min(o => o.OptionNo) : 1;
            decimal mainBefore = rows.Where(r => r.Option == main).Sum(r => r.Before), mainAfter = rows.Where(r => r.Option == main).Sum(r => r.After);
            foreach (var r in rows.Where(r => r.Option != main && r.After > r.Before))
            {
                // D-227 c: bữa đã đổi toàn bộ (menu chính 0) – suất thêm đi theo menu đã đổi, không phải xin lại.
                if (r.Before > 0 && mainBefore == 0 && mainAfter == 0)
                {
                    continue;
                }
                var option = options.FirstOrDefault(o => o.OptionNo == r.Option);
                if (!MenuOptionNeedsApproval(mealType, r.Option, option))
                {
                    continue;
                }
                string name = option?.SetName ?? option?.OptionName ?? MenuService.OptionName(mealType, r.Option);
                return string.Format(ConstantHelper.Message.MenuChangeNeedsCeo, MenuService.MealName(mealType), day.ToString("dd/MM", CultureInfo.InvariantCulture), name);
            }
            return null;
        }

        /// <summary>Kiểm một dòng mới (số trước = 0).</summary>
        private Task<string?> NewLineApprovalErrorAsync(Guid? menuId, string? mealType, DateTime day, int? optionNo, decimal quantity)
            => optionNo is int no && quantity > 0 ? MenuApprovalErrorAsync(menuId, mealType, day, [(no, 0m, quantity)]) : Task.FromResult<string?>(null);

        // ------------------------------------------------------------------ gửi yêu cầu đổi menu

        private IMealSpecialRequestService SpecialRequests => _services.GetRequiredService<IMealSpecialRequestService>();

        /// <summary>Gửi các ô đổi menu cần duyệt thành yêu cầu chờ Tổng giám đốc (một lần gửi = một thẻ theo khách). Trả (số dòng, mã lần gửi, lỗi).</summary>
        private async Task<(int Count, Guid? SubmissionId, string? Error)> SubmitMenuRequestsAsync(Guid customerId, string? reason, List<MealSpecialRequestItemRequest> items)
        {
            if (items.Count == 0)
            {
                return (0, null, null);
            }
            if (string.IsNullOrWhiteSpace(reason))
            {
                return (0, null, ConstantHelper.Message.MenuSetReasonRequired);
            }
            var sent = await SpecialRequests.Submit(new MealSpecialRequestCreateRequest { CustomerId = customerId, RequestType = MealSpecialRequestType.Menu, Reason = reason, ListItem = items });
            return sent.ResponseCode == (int)HttpStatusCode.OK ? (sent.Data!.Count, sent.Data.SubmissionId, null) : (0, null, sent.ResponseMessage);
        }

        /// <summary>Khóa menu đích của hộp đổi menu → (menu soạn sẵn, số lựa chọn tuần) của yêu cầu.</summary>
        private static (Guid? TargetMenuId, int? TargetOptionNo) TargetOfKey(Guid key) => WeekOptionOfKey(key) is int no ? (null, no) : (key, null);

        // ------------------------------------------------------------------ áp dụng khi được duyệt (IMealMenuChangeExecutor)

        private static OrderMenuChangeRequest RequestOf(MealSpecialRequest r) => new()
        {
            CustomerId = r.CustomerId, WeekStart = r.WeekStart, MealType = r.MealType,
            ListDay = [new OrderMenuChangeDayRequest { MealDate = r.MealDate.Date, SetId = r.TargetOptionNo is int no ? WeekOptionKey(no) : r.TargetMenuId, ToDefault = r.TargetOptionNo == null && r.TargetMenuId == null }],
            Mode = r.Portions == null ? MenuChangeModeAll : MenuChangeModePart,
            ListPart = r.Portions is { } p && r.DeliveryLocationId is { } loc ? [new OrderMenuChangePartRequest { DeliveryLocationId = loc, MealDate = r.MealDate.Date, Quantity = p }] : [],
            ListLocationId = r.DeliveryLocationId is { } l ? [l] : [],
        };

        /// <summary>Kiểm lúc gửi và lúc duyệt: ô (điểm × ngày × bữa) còn đổi được sang menu đích (cùng bộ kiểm Xem trước của hộp đổi menu).</summary>
        public async Task<string?> ValidateSpecialMenuAsync(MealSpecialRequest r)
        {
            if (r.TargetMenuId == null && r.TargetOptionNo == null)
            {
                return ConstantHelper.Message.MenuChangeNoTarget;
            }
            if (r.DeliveryLocationId == null)
            {
                return ConstantHelper.Message.SpecialRequestLocation;
            }
            var (_, model, _, error) = await PlanAsync(RequestOf(r), false);
            if (model == null)
            {
                return error;
            }
            var cell = model.ListCell.FirstOrDefault(c => c.DeliveryLocationId == r.DeliveryLocationId && c.MealDate == r.MealDate.Date);
            return cell == null ? model.ListDay.FirstOrDefault(d => d.MealDate == r.MealDate.Date)?.Reason ?? ConstantHelper.Message.OrderMenuChangeNothing
                : cell.Ok ? null : cell.Reason;
        }

        /// <summary>Áp yêu cầu đổi menu đã duyệt – chạy trong giao dịch của người duyệt; ghi lần đổi (kèm mã yêu cầu) để hoàn tác.</summary>
        public async Task<string?> ApplySpecialMenuAsync(MealSpecialRequest r)
        {
            await MenuChangeLock.WaitAsync();
            try
            {
                using var _ = AllowMenuWithoutApproval();
                var (state, model, targets, error) = await PlanAsync(RequestOf(r), false);
                if (model == null)
                {
                    return error;
                }
                var target = targets.Where(t => t.Loc == r.DeliveryLocationId && t.Day == r.MealDate.Date).ToList();
                if (target.Count == 0)
                {
                    return model.ListCell.FirstOrDefault(c => c.DeliveryLocationId == r.DeliveryLocationId && c.MealDate == r.MealDate.Date)?.Reason ?? ConstantHelper.Message.OrderMenuChangeNothing;
                }
                var written = await WriteMenuTargetsAsync(state!, target, ConstantHelper.Message.MenuChangeApprovedNote);
                var w = written.GetValueOrDefault((target[0].Loc, target[0].Day));
                if (!w.Ok)
                {
                    return w.Error ?? ConstantHelper.Message.OrderMenuChangePointFailed;
                }
                var confirmed = target.Where(t => state!.Orders.GetValueOrDefault((t.Loc, t.Day))?.Status == OrderStatus.Confirmed).Select(t => t.Loc).Distinct().ToList();
                await RecordMenuChangeAsync(state!, MenuChangeApply, target, confirmed, null, r.Id);
                return null;
            }
            finally
            {
                MenuChangeLock.Release();
            }
        }

        /// <summary>Đưa ô về menu trước khi áp yêu cầu (hoàn tác quyết định, bỏ yêu cầu đã duyệt). Ô đã có người sửa tiếp → từ chối, nói rõ.</summary>
        public async Task<string?> RevertSpecialMenuAsync(MealSpecialRequest r)
        {
            var db = _unitOfWork.DbContext;
            string id = r.Id.ToString();
            var rows = await db.AuditChange.AsNoTracking().Where(a => a.EntityName == MenuChangeEntity && a.Action == MenuChangeApply && !a.IsDeleted && a.IdChange == r.CustomerId && a.Changes!.Contains(id))
                .OrderByDescending(a => a.CreatedDate).Select(a => a.Id).ToListAsync();
            if (rows.Count == 0)
            {
                return null; // chưa áp (vd. dữ liệu cũ) – không có gì để trả lại
            }
            using var _ = AllowMenuWithoutApproval();
            var undone = await UndoChangeMenu(rows[0]);
            return undone.ResponseCode == (int)HttpStatusCode.OK || undone.ResponseMessage == ConstantHelper.Message.OrderMenuChangeUndone ? null : undone.ResponseMessage;
        }

        /// <summary>YCD-1: ô của hộp đổi menu cần duyệt? (menu đích phải duyệt, số menu đích tăng; về menu chính không cần).</summary>
        private bool CellNeedsApproval(MkState state, MkTarget t)
            => _rules.WeekPlan.Enabled && t.After.Any(kv => kv.Key != Def && kv.Value > t.Before.GetValueOrDefault(kv.Key) && MenuKeyNeedsApproval(state.Meal, kv.Key)
                && !(t.Before.GetValueOrDefault(kv.Key) > 0 && t.Before.GetValueOrDefault(Def) == 0 && t.After.GetValueOrDefault(Def) == 0));

        /// <summary>
        /// YCD-1: tách ô của hộp đổi menu – ô cần duyệt thành yêu cầu (một lần gửi), ô dùng ngay trả lại để áp. Mỗi ô một yêu cầu (điểm × ngày), menu đích là khóa
        /// đầu tiên tăng; Một phần → số suất đổi của ô.
        /// </summary>
        private async Task<(List<MkTarget> Now, int Pending, Guid? SubmissionId, string? Error)> SplitForApprovalAsync(MkState state, OrderMenuChangeModel model, List<MkTarget> targets, string? reason)
        {
            var need = targets.Where(t => CellNeedsApproval(state, t)).ToList();
            if (need.Count == 0)
            {
                return (targets, 0, null, null);
            }
            var items = need.Select(t =>
            {
                var key = t.After.Where(kv => kv.Key != Def && kv.Value > t.Before.GetValueOrDefault(kv.Key) && MenuKeyNeedsApproval(state.Meal, kv.Key)).Select(kv => kv.Key).First();
                var (menuId, optionNo) = TargetOfKey(key);
                bool all = model.Mode != MenuChangeModePart;
                return new MealSpecialRequestItemRequest
                {
                    DeliveryLocationId = t.Loc, MealDate = t.Day, MealType = state.Meal, TargetMenuId = menuId, TargetOptionNo = optionNo,
                    Portions = all ? null : t.After.GetValueOrDefault(key),
                };
            }).ToList();
            var (count, submission, error) = await SubmitMenuRequestsAsync(state.CustomerId, reason, items);
            if (error != null)
            {
                return ([], 0, null, error);
            }
            foreach (var cell in model.ListCell.Where(c => need.Any(t => t.Loc == c.DeliveryLocationId && t.Day == c.MealDate)))
            {
                cell.Pending = true;
            }
            return ([.. targets.Except(need)], count, submission, null);
        }

        /// <summary>Đánh dấu ô cần duyệt ở Xem trước (để hộp đổi menu hiện ô Lý do và nút Gửi duyệt).</summary>
        private void MarkApproval(MkState state, OrderMenuChangeModel model, List<MkTarget> targets)
        {
            foreach (var t in targets.Where(t => CellNeedsApproval(state, t)))
            {
                var cell = model.ListCell.FirstOrDefault(c => c.DeliveryLocationId == t.Loc && c.MealDate == t.Day);
                if (cell != null)
                {
                    cell.NeedApproval = true;
                }
            }
            model.NeedApprovalCount = model.ListCell.Count(c => c.NeedApproval);
        }

        /// <summary>
        /// YCD-1 (W7 + Thêm menu, sửa số menu thêm ở trang điểm giao): ô cần Tổng giám đốc duyệt → gửi yêu cầu (đơn chưa đổi) và trả kết quả; không cần → null (lưu như cũ).
        /// </summary>
        private async Task<IResult<OrderWeekSaveModel>?> WeekSetAsRequestAsync(OrderWeekSetRequest request, OrderWeekModel week, int idx, List<OrderWeekRowModel> group, OrderWeekRowModel def, Guid menuId, string meal)
        {
            if (!MenuApprovalOn || request.Quantity <= 0 && request.MenuOptionNo == null)
            {
                return null;
            }
            DateTime date = request.MealDate.Date;
            Guid? targetMenu = null;
            int? targetNo = null;
            decimal current, wanted;
            if (week.LcWeek && request.SetId is { } wk && WeekOptionOfKey(wk) is int wno)
            {
                if (!MenuOptionNeedsApproval(meal, wno, new MenuOptionModel { OptionNo = wno, IsWeekOption = true }))
                {
                    return null;
                }
                current = group.FirstOrDefault(x => !x.IsDefault && x.MenuOptionNo == wno)?.ListCell[idx].Quantity ?? 0m;
                wanted = current + request.Quantity;
                targetNo = wno;
            }
            else if (request.SetId is { } setId)
            {
                current = group.FirstOrDefault(x => !x.IsDefault && x.ListCell[idx].SetId == setId && x.ListCell[idx].Quantity > 0)?.ListCell[idx].Quantity ?? 0m;
                wanted = current + request.Quantity;
                targetMenu = setId;
            }
            else if (request.MenuOptionNo is { } no)
            {
                var row = group.FirstOrDefault(x => !x.IsDefault && x.MenuOptionNo == no && x.ListCell[idx].Available);
                if (row == null)
                {
                    return null;
                }
                current = row.ListCell[idx].Quantity;
                wanted = request.Quantity;
                var opts = await MenuOptionRules.OptionsAsync(_unitOfWork.DbContext, menuId, meal, date);
                if (wanted <= current || !MenuOptionNeedsApproval(meal, no, opts.FirstOrDefault(o => o.OptionNo == no))
                    || def.ListCell[idx].Quantity == 0 && current > 0) // D-227 c: bữa đã đổi toàn bộ – suất thêm đi theo menu đã đổi
                {
                    return null;
                }
                (targetMenu, targetNo) = row.ListCell[idx].IsWeekOption ? ((Guid?)null, (int?)no) : (row.ListCell[idx].SetId, (int?)null);
                if (targetMenu == null && targetNo == null)
                {
                    targetNo = no;
                }
            }
            else
            {
                return null;
            }
            decimal total = group.Sum(x => x.ListCell[idx].Quantity);
            var (count, submission, error) = await SubmitMenuRequestsAsync(request.CustomerId, request.Reason,
            [
                new MealSpecialRequestItemRequest
                {
                    DeliveryLocationId = request.DeliveryLocationId, MealDate = date, MealType = meal, TargetMenuId = targetMenu, TargetOptionNo = targetNo,
                    Portions = wanted >= total ? null : wanted,
                },
            ]);
            if (error != null)
            {
                return Result<OrderWeekSaveModel>.Fail(error);
            }
            var (fresh, _) = await BuildWeekAsync(request.CustomerId, request.DeliveryLocationId, date);
            return Result<OrderWeekSaveModel>.Success(new OrderWeekSaveModel { Week = fresh, PendingCount = count, SubmissionId = submission }, string.Format(ConstantHelper.Message.MenuChangeSent, count));
        }

        /// <summary>
        /// YCD-1 (W5, W6 – D-230 s): ô của phiếu có suất ở menu phải duyệt và nhiều hơn số đang có → phần tăng dồn vào menu chính của bữa, ghi lại thành yêu cầu
        /// (một phần suất, đúng số trên phiếu). Sửa <paramref name="request"/>.ListCell tại chỗ; trả các dòng yêu cầu cần gửi và tổng số suất đã dồn về menu chính
        /// (U11 – báo đúng phần tăng, không phải tổng đích).
        /// </summary>
        private (List<MealSpecialRequestItemRequest> Items, decimal Extra) CellsToMenuRequests(OrderWeekSaveRequest request, OrderWeekModel week, DateTime monday)
        {
            var items = new List<MealSpecialRequestItemRequest>();
            decimal moved = 0m;
            if (!MenuApprovalOn)
            {
                return (items, moved);
            }
            var cells = request.ListCell ?? [];
            foreach (var c in cells.ToList())
            {
                int idx = (int)(c.MealDate.Date - monday).TotalDays;
                if (idx is < 0 or > 6)
                {
                    continue;
                }
                var row = week.ListRow.FirstOrDefault(r => r.ContractMealId == c.ContractMealId && (c.ShiftId == null || r.ShiftId == c.ShiftId) && r.MenuOptionNo == c.MenuOptionNo);
                var main = week.ListRow.FirstOrDefault(r => r.ContractMealId == c.ContractMealId && (c.ShiftId == null || r.ShiftId == c.ShiftId) && r.IsDefault);
                if (row == null || main == null || row.IsDefault || c.MenuOptionNo is not int no)
                {
                    continue;
                }
                var cell = row.ListCell[idx];
                decimal have = cell.Quantity;
                if (c.Quantity <= have || !MenuOptionNeedsApproval(row.MealType, no, new MenuOptionModel { OptionNo = no, IsWeekOption = cell.IsWeekOption, SetId = cell.SetId }))
                {
                    continue;
                }
                decimal extra = c.Quantity - have;
                moved += extra;
                var mainCell = cells.FirstOrDefault(x => x.MealDate.Date == c.MealDate.Date && x.ContractMealId == c.ContractMealId && x.MenuOptionNo == main.MenuOptionNo);
                if (mainCell == null)
                {
                    mainCell = new OrderWeekCellRequest { MealDate = c.MealDate.Date, ContractMealId = c.ContractMealId, ShiftId = main.ShiftId, MenuOptionNo = main.MenuOptionNo, Quantity = main.ListCell[idx].Quantity };
                    cells.Add(mainCell);
                }
                mainCell.Quantity += extra;
                c.Quantity = have;
                var (targetMenu, targetNo) = cell.IsWeekOption || cell.SetId == null ? ((Guid?)null, (int?)no) : (cell.SetId, (int?)null);
                items.Add(new MealSpecialRequestItemRequest
                {
                    DeliveryLocationId = request.DeliveryLocationId, MealDate = c.MealDate.Date, MealType = (row.MealType ?? string.Empty).ToUpperInvariant(), TargetMenuId = targetMenu, TargetOptionNo = targetNo,
                    Portions = have + extra,
                });
            }
            request.ListCell = cells;
            return (items, moved);
        }

        /// <summary>Yêu cầu đổi menu đang chờ / đã quyết của khách trong tuần (đọc cho bước 2, 3 và Đơn hàng theo ngày).</summary>
        public async Task<List<MealSpecialRequest>> MenuRequestsOfWeekAsync(Guid? customerId, DateTime weekStart)
        {
            DateTime monday = MondayOf(weekStart);
            return await _unitOfWork.DbContext.MealSpecialRequest.AsNoTracking()
                .Where(r => !r.IsDeleted && r.WeekStart == monday && (customerId == null || r.CustomerId == customerId)
                    && (r.Status == MealSpecialRequestStatus.Pending || r.Status == MealSpecialRequestStatus.Approved || r.Status == MealSpecialRequestStatus.Rejected || r.Status == MealSpecialRequestStatus.Expired))
                .ToListAsync();
        }

    }
}
