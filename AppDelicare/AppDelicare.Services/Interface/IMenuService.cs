using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using System;
using System.Threading.Tasks;

namespace AppDelicare.Services.Interface
{
    public interface IMenuService
    {
        public Task<IResults<MenuViewModel>> GetAll(MenuSearchRequest request);
        public Task<IResult<bool>> Save(MenuRequest request, string typeSave);
        public IResults<Menu> GetAllData();
        public Task<IResult<Menu>> GetById(Guid id);
        /// <summary>BE2.1 (spec 6.2 GET menus): thực đơn + lineCount, assignedCustomerCount, orderedMeals.</summary>
        public Task<IResults<AppDelicare.Model.Model.MenuListItemModel>> GetList(AppDelicare.Model.Request.Custom.MenuListRequest request);
        // MENU-SET-1 (D-207 a, b): Danh sách menu
        public Task<IResult<AppDelicare.Model.Model.MenuSetListModel>> GetSetList(AppDelicare.Model.Model.MenuSetSearchRequest request);
        public Task<IResult<AppDelicare.Model.Model.MenuSetDetailModel>> GetSetDetail(Guid id);
        public Task<IResults<AppDelicare.Model.Model.MenuSetDishOptionModel>> GetSetDishes();
        public Task<IResult<AppDelicare.Model.Model.MenuSetPreviewModel>> PreviewSet(AppDelicare.Model.Model.MenuSetSaveRequest request);
        public Task<IResult<Guid>> InsertSet(AppDelicare.Model.Model.MenuSetSaveRequest request);
        public Task<IResult<Guid>> UpdateSet(AppDelicare.Model.Model.MenuSetSaveRequest request);
        public Task<IResult<Guid>> CopySet(Guid id);
        public Task<IResult<bool>> SaveSetActive(Guid id, bool active);
        public Task<List<(Guid Id, string? Code, string? Name, Guid? CreatedBy)>> RefreshSetCapsAsync(IEnumerable<Guid>? dishIds = null);
        // <summary>T13 + T46B.1 (spec 6.2): lịch tuần, đổi trạng thái, sao chép, in thực đơn gửi khách.</summary>
        public Task<IResult<AppDelicare.Model.Model.MenuCalendarModel>> GetCalendar(Guid id, string? mealType, decimal? sellingPrice, Guid? customerId, Guid? contractId, DateTime? on);
        public Task<IResult<bool>> Approve(AppDelicare.Model.Request.Custom.MenuActionRequest request);
        public Task<IResult<bool>> Publish(AppDelicare.Model.Request.Custom.MenuActionRequest request);
        public Task<IResult<bool>> Expire(AppDelicare.Model.Request.Custom.MenuActionRequest request);
        public Task<IResult<Menu>> Clone(AppDelicare.Model.Request.Custom.MenuCloneRequest request);
        public Task<IResult<byte[]>> ExportForCustomer(Guid id, string? project, Guid? customerId = null);
        /// <summary>UI-6.11 (D-89): thực đơn tuần – lưới, sửa ô, gợi ý món, điền hàng, chép ngày, gửi duyệt, tự lập nháp.</summary>
        public Task<IResult<AppDelicare.Model.Model.MenuWeekModel>> GetWeek(AppDelicare.Model.Model.MenuWeekRequest request);
        // MENU-SET-6 (D-209 a, d ①): danh sách các tuần của Thực đơn tuần.
        public Task<IResult<AppDelicare.Model.Model.MenuWeekListModel>> GetWeeks(AppDelicare.Model.Model.MenuWeekListRequest request);
        public Task<IResult<AppDelicare.Model.Model.MenuWeekModel>> SaveCell(AppDelicare.Model.Model.MenuCellRequest request);
        // MENU-SET-2 (D-207 c, d): thực đơn tuần theo menu
        public Task<IResult<AppDelicare.Model.Model.MenuWeekModel>> SetCell(AppDelicare.Model.Model.MenuSetCellRequest request);
        public Task<IResults<AppDelicare.Model.Model.MenuWeekSetOptionModel>> GetCellSets(AppDelicare.Model.Model.MenuSetCellRequest request);
        // MENU-SET-3: menu thêm theo khách (lựa chọn LC2.. của thực đơn tuần) – gọi từ OrderService.
        public Task<List<AppDelicare.Model.Model.MenuWeekSetOptionModel>> SetOptionsForMealAsync(string mealType);
        public Task<(int? OptionNo, bool Created, string? Error)> EnsureSetOptionAsync(Guid menuId, string mealType, DateTime mealDate, Guid setId);
        /// <summary>TDM-7: menu (SET) còn dùng được không – (tên, bữa gắn, lý do không dùng được hoặc null).</summary>
        public Task<Dictionary<Guid, (string? Name, List<string> Meals, string? Reason)>> SetCopyCheckAsync(IEnumerable<Guid> setIds);
        public Task<int> CleanupSetOptionsAsync(Guid menuId, DateTime mealDate);
        public Task<IResult<AppDelicare.Model.Model.MenuWeekMarginModel>> GetWeekMargin(AppDelicare.Model.Model.MenuWeekRequest request);
        public Task<IResult<AppDelicare.Model.Model.MenuWeekModel>> SuggestWeek(AppDelicare.Model.Request.Custom.MenuActionRequest request);
        public Task<IResult<AppDelicare.Model.Model.MenuWeekModel>> CopyPreviousWeek(AppDelicare.Model.Request.Custom.MenuActionRequest request);
        public Task<IResult<AppDelicare.Model.Model.MenuWeekModel>> ClearWeek(AppDelicare.Model.Request.Custom.MenuActionRequest request);
        public Task<IResult<AppDelicare.Model.Model.MenuWeekModel>> AddOption(AppDelicare.Model.Request.Custom.MenuOptionRequest request);
        public Task<IResult<AppDelicare.Model.Model.MenuWeekModel>> RemoveOption(AppDelicare.Model.Request.Custom.MenuOptionRequest request);
        public Task<IResult<AppDelicare.Model.Model.MenuWeekModel>> RecallWeek(AppDelicare.Model.Request.Custom.MenuActionRequest request);
        public Task<IResult<AppDelicare.Model.Model.MenuWeekModel>> ReturnWeek(AppDelicare.Model.Request.Custom.MenuActionRequest request);
        public Task<IResult<bool>> ApprovePublish(AppDelicare.Model.Request.Custom.MenuActionRequest request);
        // KHT-2 (D-228 c): đường engine của thực đơn tuần duyệt 2 cấp (MenuWeekApprovalHandler) – không mở transaction.
        public Task<string?> BuildMenuApprovalStateAsync(Guid menuId);
        public Task<string?> DescribeMenuWeekAsync(Guid menuId);
        public Task<string?> PublishFromApprovalAsync(Guid menuId, string? note);
        public Task<string?> ReturnFromApprovalAsync(Guid menuId, string note);
        public Task<string?> RecallFromApprovalAsync(Guid menuId, string? note);
        public Task<string?> MenuApprovalNoteRequiredAsync(Guid menuId);
        public Task<(string? Note, string? Error)> CeoDelegateAsync(Guid menuId, int stepNo, int stepCount, Guid actor);
        public Task<IResults<AppDelicare.Model.Model.MenuDishSuggestionModel>> SuggestDish(AppDelicare.Model.Model.MenuSuggestRequest request);
        public Task<IResult<AppDelicare.Model.Model.MenuWeekModel>> SubmitWeek(AppDelicare.Model.Request.Custom.MenuActionRequest request);
        public Task<IResult<AppDelicare.Model.Model.MenuAutoDraftResultModel>> AutoDraft(DateTime? weekStart, Guid? sourceId = null, bool blank = false);
        /// <summary>TDM-2 (D-224 a, b): tạo thực đơn tuần theo 4 cách lập, chặn tuần đã qua, không tạo trùng.</summary>
        public Task<IResult<AppDelicare.Model.Model.MenuAutoDraftResultModel>> CreateWeek(AppDelicare.Model.Request.Custom.MenuWeekCreateRequest request);
        public Task<IResult<AppDelicare.Model.Model.MenuWeekModel>> ChangeWeekMode(AppDelicare.Model.Request.Custom.MenuWeekModeRequest request);
        public Task<IResult<AppDelicare.Model.Model.MenuWeekModel>> SetNoServe(AppDelicare.Model.Request.Custom.MenuNoServeRequest request);
        /// <summary>TDM-4 (D-224 g): bữa Không phục vụ của ngày ăn (mã bữa).</summary>
        public Task<HashSet<string>> NoServeMealsAsync(DateTime date);
        public Task<IResult<byte[]>> ExportWeekTemplate(AppDelicare.Model.Model.MenuWeekRequest request);
        public Task<IResult<AppDelicare.Model.Model.MenuImportModel>> ImportWeek(Guid menuId, System.IO.Stream file, bool apply, IReadOnlyDictionary<string, Guid>? picks = null);
    }
}
