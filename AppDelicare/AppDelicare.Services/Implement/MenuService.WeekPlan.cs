using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHT-2 (D-228 c – anh chốt 2026-12-26): thực đơn chung tuần duyệt HAI cấp COO → Tổng giám đốc qua engine duyệt nhiều cấp sẵn có
    /// (loại <see cref="WeekPlanRules.MenuBusinessType"/>, BusinessId = Menu.Id). Chỉ khi <c>BusinessRules:WeekPlan:Enabled</c>.
    /// <list type="bullet">
    /// <item>Gửi duyệt: giữ mọi kiểm + dấu "[Gửi duyệt …]" cũ, thêm yêu cầu duyệt 2 cấp trong cùng giao dịch.</item>
    /// <item>Duyệt &amp; công bố: cấp 1 (COO) chỉ chuyển cấp, thực đơn CHƯA công bố, dòng đơn chưa gắn món; cấp cuối (Tổng giám đốc) chạy đúng phần kiểm + công bố
    /// của <see cref="ApprovePublish"/> (đủ ô, công thức khóa, không chồng thực đơn, gắn dòng đơn, báo kinh doanh / bếp).</item>
    /// <item>Trả lại = từ chối ở cấp bất kỳ (dấu "[Trả lại …]"); Rút lại = hủy yêu cầu (dấu "[Rút lại …]").</item>
    /// <item>Thực đơn gửi theo luật cũ (không có yêu cầu duyệt) lúc bật công tắc → vẫn duyệt tiếp bằng đường cũ.</item>
    /// </list>
    /// Đường engine (handler) KHÔNG mở transaction – engine đã mở (UnitOfWork không cho mở lồng).
    /// </summary>
    public partial class MenuService
    {
        private IApprovalRequestService Approvals => _services.GetRequiredService<IApprovalRequestService>();

        /// <summary>Yêu cầu duyệt 2 cấp đang mở của thực đơn (null khi công tắc tắt / không có).</summary>
        private async Task<ApprovalRequest?> OpenMenuApprovalAsync(Guid menuId)
            => WeekPlanRules.On(_rules) ? await WeekPlanRules.OpenRequestAsync(_unitOfWork.DbContext, WeekPlanRules.MenuBusinessType, menuId) : null;

        /// <summary>Nội dung được duyệt (JSON ổn định): trạng thái + dòng món + Không phục vụ. Sửa trong lúc chờ duyệt bị khóa → hash giữ nguyên.</summary>
        public async Task<string?> BuildMenuApprovalStateAsync(Guid menuId)
        {
            var menu = await _unitOfWork.DbContext.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == menuId && !m.IsDeleted);
            if (menu == null)
            {
                return null;
            }
            var lines = await _unitOfWork.DbContext.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted)
                .OrderBy(l => l.DayOfWeek).ThenBy(l => l.MealType).ThenBy(l => l.SortOrder).ThenBy(l => l.DishId)
                .Select(l => new { l.DayOfWeek, l.MealType, l.DishId, l.SortOrder, l.SourceMenuId, l.PortionQty }).ToListAsync();
            return Newtonsoft.Json.JsonConvert.SerializeObject(new
            {
                menu.Id, menu.Code, From = menu.EffectiveFrom, NoServe = NoServeOf(menu).OrderBy(x => x, StringComparer.Ordinal).ToList(), Lines = lines,
            });
        }

        /// <summary>Tiêu đề trong hộp duyệt.</summary>
        public async Task<string?> DescribeMenuWeekAsync(Guid menuId)
        {
            var menu = await _unitOfWork.DbContext.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == menuId);
            if (menu?.EffectiveFrom is not { } from)
            {
                return menu?.Code;
            }
            DateTime monday = OrderService.MondayOf(from);
            return $"Thực đơn tuần {monday:dd/MM} – {monday.AddDays(6):dd/MM} ({menu.Code})";
        }

        /// <summary>Cấp cuối duyệt (engine): công bố – giữ mọi kiểm của Duyệt &amp; công bố, không mở transaction.</summary>
        public async Task<string?> PublishFromApprovalAsync(Guid menuId, string? note)
        {
            var menu = _unitOfWork.MenuRepository.GetSingle(m => m.Id == menuId && !m.IsDeleted);
            if (menu == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            if ((menu.Status ?? MenuStatus.Draft) != MenuStatus.Draft)
            {
                return string.Format(ConstantHelper.Message.StatusActionInvalid, "duyệt và công bố", "thực đơn", MenuStatus.Label(MenuStatus.Draft), MenuStatus.Label(menu.Status));
            }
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
            if (w.MenuId == menu.Id && w.MissingRecipe > 0)
            {
                return string.Format(ConstantHelper.Message.MenuWeekMissingRecipeBlock, w.MissingRecipe, string.Join(", ", w.ListMissingRecipe.Take(10)));
            }
            // Người lập không tự duyệt + một người không duyệt hai cấp: engine đã kiểm (IsSelfBlocked, RequireDistinctApprovers) – bỏ luật duyệt thay D-224 (i).
            string error = await ApproveCheckAsync(menu, engine: true);
            if (error.Length > 0)
            {
                return error;
            }
            error = await PublishCheckAsync(menu);
            if (error.Length > 0)
            {
                return error;
            }
            menu.Status = MenuStatus.Published;
            menu.Note = AppendNote(menu.Note, await MarkLineAsync(ApprovePublishMark, note));
            _unitOfWork.MenuRepository.Update(menu);
            await _unitOfWork.MenuRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            return null;
        }

        /// <summary>Từ chối ở cấp bất kỳ (engine) = Trả lại: dấu "[Trả lại …]" (lý do bắt buộc – engine đã kiểm), người lập sửa rồi gửi lại.</summary>
        public Task<string?> ReturnFromApprovalAsync(Guid menuId, string note) => MarkFromApprovalAsync(menuId, ReturnMark, note);

        /// <summary>Người gửi / Kinh doanh rút lại (engine hủy yêu cầu) = dấu "[Rút lại …]".</summary>
        public Task<string?> RecallFromApprovalAsync(Guid menuId, string? note) => MarkFromApprovalAsync(menuId, RecallMark, note);

        private async Task<string?> MarkFromApprovalAsync(Guid menuId, string mark, string? text)
        {
            var menu = _unitOfWork.MenuRepository.GetSingle(m => m.Id == menuId && !m.IsDeleted);
            if (menu == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            if (WeekStateOf(menu) != StateSubmitted)
            {
                return null; // đã rút / trả bằng đường cũ – không ghi dấu lần hai
            }
            menu.Note = AppendNote(menu.Note, await MarkLineAsync(mark, text));
            _unitOfWork.MenuRepository.Update(menu);
            await _unitOfWork.MenuRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            return null;
        }

        /// <summary>Cảnh báo bắt người duyệt ghi "đã xem" khi duyệt từ hộp Phê duyệt (màn Thực đơn tuần / Kế hoạch tuần tự điền câu đã xem).</summary>
        public async Task<string?> MenuApprovalNoteRequiredAsync(Guid menuId)
        {
            var menu = await _unitOfWork.DbContext.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == menuId && !m.IsDeleted);
            if (menu?.EffectiveFrom is not { } from)
            {
                return null;
            }
            var w = await BuildWeekAsync(OrderService.MondayOf(from));
            return w.MenuId == menuId && w.ListWarn.Count > 0 ? string.Format(ConstantHelper.Message.MenuWeekNeedSeen, w.ListWarn.Count) : null;
        }

        /// <summary>D-228 (o): nhóm duyệt thay Tổng giám đốc (cấu hình, mặc định trống) – chỉ cấp cuối, chỉ từ mốc thứ Sáu tuần trước.</summary>
        public async Task<(string? Note, string? Error)> CeoDelegateAsync(Guid menuId, int stepNo, int stepCount, Guid actor)
        {
            var groups = _rules.WeekPlan.CeoDelegateGroups.Where(g => !string.IsNullOrWhiteSpace(g)).ToList();
            if (groups.Count == 0 || stepNo != stepCount)
            {
                return (null, null);
            }
            var users = await Messaging.RecipientResolver.UsersInGroupsAsync(_unitOfWork.DbContext, groups);
            if (!users.Contains(actor))
            {
                return (null, null);
            }
            var menu = await _unitOfWork.DbContext.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == menuId);
            DateTime monday = OrderService.MondayOf(menu?.EffectiveFrom ?? _clock.Today);
            DateTime from = WeekMoment(monday, _rules.WeekPlan.CeoDelegateFrom) ?? monday.AddDays(-3).AddHours(15);
            return _clock.Now < from
                ? (null, string.Format(ConstantHelper.Message.WeekPlanDelegateTooEarly, from.ToString("HH:mm dd/MM", System.Globalization.CultureInfo.InvariantCulture)))
                : (ConstantHelper.Message.WeekPlanDelegateNote, null);
        }

        /// <summary>
        /// Đường mới của Duyệt &amp; công bố khi có yêu cầu duyệt 2 cấp: kiểm như cũ (thiếu công thức khóa chặn, cảnh báo phải tick đã xem) rồi chuyển engine quyết.
        /// null = không có yêu cầu → đi đường cũ.
        /// </summary>
        private async Task<IResult<bool>?> ApproveByEngineAsync(MenuActionRequest request)
        {
            if (await OpenMenuApprovalAsync(request.Id) is not { } open)
            {
                return null;
            }
            var menu = await _unitOfWork.DbContext.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == request.Id && !m.IsDeleted);
            if (menu?.EffectiveFrom is not { } from)
            {
                return Result<bool>.Fail(ConstantHelper.Message.RecordNotFoundMessage, false);
            }
            var w = await BuildWeekAsync(OrderService.MondayOf(from));
            if (w.MenuId == menu.Id && w.MissingRecipe > 0)
            {
                return Result<bool>.Fail(string.Format(ConstantHelper.Message.MenuWeekMissingRecipeBlock, w.MissingRecipe, string.Join(", ", w.ListMissingRecipe.Take(10))), false);
            }
            if (w.MenuId == menu.Id && w.ListWarn.Count > 0 && !request.Seen)
            {
                return Result<bool>.Fail(string.Format(ConstantHelper.Message.MenuWeekNeedSeen, w.ListWarn.Count), false);
            }
            string note = SeenText(w, string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim());
            return await Approvals.Decide(new ApprovalDecideRequest { Id = open.Id, Approve = true, Note = note.Length > 0 ? note : null });
        }

        /// <summary>Trả lại khi có yêu cầu 2 cấp → engine từ chối (handler ghi dấu Trả lại). null = đường cũ.</summary>
        private async Task<IResult<MenuWeekModel>?> ReturnByEngineAsync(MenuActionRequest request)
        {
            if (await OpenMenuApprovalAsync(request.Id) is not { } open)
            {
                return null;
            }
            var r = await Approvals.Decide(new ApprovalDecideRequest { Id = open.Id, Approve = false, Note = request.Note!.Trim() });
            return await WeekResultAsync(request.Id, r, ConstantHelper.Message.MenuWeekReturned);
        }

        /// <summary>Rút lại khi có yêu cầu 2 cấp → hủy yêu cầu (như cũ: ai có quyền Sửa thực đơn đều rút được). null = đường cũ.</summary>
        private async Task<IResult<MenuWeekModel>?> RecallByEngineAsync(MenuActionRequest request)
        {
            if (await OpenMenuApprovalAsync(request.Id) is not { } open)
            {
                return null;
            }
            var r = await Approvals.CancelForBusinessAsync(open.Id, string.IsNullOrWhiteSpace(request.Note) ? "Rút lại để sửa" : request.Note.Trim());
            return await WeekResultAsync(request.Id, r, ConstantHelper.Message.MenuWeekRecalled);
        }

        private async Task<IResult<MenuWeekModel>> WeekResultAsync(Guid menuId, IResult<bool> r, string okMessage)
        {
            if (r.ResponseCode != 200)
            {
                return Result<MenuWeekModel>.Fail(r.ResponseMessage ?? ConstantHelper.Message.InternalServer);
            }
            var menu = await _unitOfWork.DbContext.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == menuId);
            return Result<MenuWeekModel>.Success(await BuildWeekAsync(OrderService.MondayOf(menu?.EffectiveFrom ?? _clock.Today)), string.Format(okMessage, menu?.Code));
        }

        /// <summary>Gửi duyệt khi bật công tắc: tạo yêu cầu 2 cấp trong cùng giao dịch (engine báo COO). Lỗi → trả câu báo (giao dịch rollback).</summary>
        private async Task<string?> CreateMenuApprovalAsync(Guid menuId)
        {
            if (!WeekPlanRules.On(_rules))
            {
                return null;
            }
            var (_, error) = await Approvals.CreateAsync(WeekPlanRules.MenuBusinessType, menuId);
            if (error != null)
            {
                Log.Warning("KHT MENU_WEEK create {MenuId}: {Error}", menuId, error);
            }
            return error;
        }

        /// <summary>Cấp đang chờ của thực đơn tuần (KHT: "Chờ COO duyệt" / "Chờ Tổng giám đốc duyệt") – cho nhãn ở Thực đơn tuần và Kế hoạch tuần.</summary>
        private async Task FillApprovalLevelAsync(MenuWeekModel model, Guid menuId)
        {
            if (await OpenMenuApprovalAsync(menuId) is not { } open)
            {
                return;
            }
            model.ApprovalRequestId = open.Id;
            model.ApprovalStepNo = open.CurrentStepNo ?? 1;
            model.ApprovalStepCount = 2;
            if (model.ApprovalStepNo >= 2)
            {
                model.WeekStateName = "Chờ Tổng giám đốc duyệt";
            }
        }
    }
}
