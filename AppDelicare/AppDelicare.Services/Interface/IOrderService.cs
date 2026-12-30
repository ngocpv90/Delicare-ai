using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using System;
using System.Threading.Tasks;

namespace AppDelicare.Services.Interface
{
    public interface IOrderService
    {
        public Task<IResults<OrderViewModel>> GetAll(OrderSearchRequest request);
        public Task<IResult<bool>> Save(OrderRequest request, string typeSave);
        public IResults<Order> GetAllData();
        public Task<IResult<Order>> GetById(Guid id);
        // <summary>T13 (spec 6.6): khung tạo đơn, tạo, sửa số suất, máy trạng thái, giờ chốt 20h D-1, lệch suất > 30%.</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderTemplateModel>> GetNewTemplate(Guid customerId, DateTime mealDate);
        public Task<IResult<AppDelicare.Model.Model.OrderDetailModel>> GetDetail(Guid id);
        /// <summary>UI-6 (6.2 nhóm A): trang chi tiết toàn màn – chi tiết + yêu cầu duyệt mới nhất + giao hàng / đối soát / phản ánh.</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderPageModel>> GetOverview(Guid id);
        /// <summary>BE2.1 (spec 6.6 view=board): bảng đơn 8 trạng thái + statusCounts.</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderBoardModel>> GetBoard(AppDelicare.Model.Request.Custom.OrderBoardRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderDetailModel>> Create(AppDelicare.Model.Request.Custom.OrderCreateRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderDetailModel>> UpdateLines(AppDelicare.Model.Request.Custom.OrderUpdateLinesRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderDetailModel>> Submit(AppDelicare.Model.Request.Custom.OrderActionRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderDetailModel>> Confirm(AppDelicare.Model.Request.Custom.OrderActionRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderDetailModel>> Lock(AppDelicare.Model.Request.Custom.OrderActionRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderDetailModel>> Cancel(AppDelicare.Model.Request.Custom.OrderCancelRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderLockSummaryModel>> LockByMealDate(AppDelicare.Model.Request.Custom.OrderLockByMealDateRequest request);
        /// <summary>Giờ chốt đơn của ngày ăn (20h ngày D-1, BusinessRules).</summary>
        public DateTime CutoffOf(DateTime mealDate);
        /// <summary>KD-1.4 (D-165 i): mốc chốt lịch tuần bắt đầu <paramref name="monday"/> (Thứ 6 20:00 tuần trước) – chỉ nhãn, không khóa sửa.</summary>
        public DateTime? WeekLockOf(DateTime monday);
        /// <summary>KD-1.1: <see cref="AppDelicare.Model.Helper.OrderChangeWindow"/> FREE / AFTER_CUTOFF / CLOSED theo giờ hiện tại.</summary>
        public string ChangeWindowOf(DateTime mealDate);
        /// <summary>Nội bộ (duyệt ORDER_DEVIATION): ghi số suất mới, chạy trong transaction của người gọi; trả lỗi hoặc null.</summary>
        public Task<string?> ApplyLinesAsync(Guid orderId, IReadOnlyCollection<AppDelicare.Model.Request.Custom.OrderLineQuantityRequest> changes, IReadOnlyCollection<AppDelicare.Model.Entity.OrderLine>? added = null);
        /// <summary>YCD-1 (D-230 m): đổi menu theo yêu cầu đặc biệt – kiểm, áp khi Tổng giám đốc duyệt, trả lại (chạy trong giao dịch của người gọi).</summary>
        public Task<string?> ValidateSpecialMenuAsync(AppDelicare.Model.Entity.MealSpecialRequest request);
        public Task<string?> ApplySpecialMenuAsync(AppDelicare.Model.Entity.MealSpecialRequest request);
        public Task<string?> RevertSpecialMenuAsync(AppDelicare.Model.Entity.MealSpecialRequest request);
        public Task<List<AppDelicare.Model.Entity.MealSpecialRequest>> MenuRequestsOfWeekAsync(Guid? customerId, DateTime weekStart);
        /// <summary>Nội bộ: nội dung được duyệt của ORDER_DEVIATION (trạng thái + số suất từng dòng).</summary>
        public Task<string?> BuildDeviationStateAsync(Guid orderId);
        /// <summary>BE2.2 (BUSINESS_RULES §2): xin sửa đơn sau giờ chốt – tạo yêu cầu duyệt ORDER_CHANGE_AFTER_CUTOFF kèm đề xuất.</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderDetailModel>> RequestChange(AppDelicare.Model.Request.Custom.OrderChangeAfterCutoffRequest request);
        /// <summary>Nội bộ (handler ORDER_CHANGE_AFTER_CUTOFF) – chạy trong transaction của engine.</summary>
        public Task<string?> BuildChangeAfterCutoffStateAsync(Guid orderId);
        public Task<string?> ApplyChangeAfterCutoffAsync(Guid orderId, string? proposalJson, string? note);
        public Task<string?> RejectChangeAfterCutoffAsync(Guid orderId, string note);
        /// <summary>ORD-OPT-1.4 / 1.5 (D-74 g, h): đăng ký suất tuần theo lựa chọn + phiếu đăng ký Excel.</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderWeekModel>> GetWeek(AppDelicare.Model.Request.Custom.OrderWeekRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderWeekSaveModel>> SaveWeek(AppDelicare.Model.Request.Custom.OrderWeekSaveRequest request);
        /// <summary>KHT-5 (D-228): Kinh doanh nhập trên màn – khóa khi kế hoạch tuần chờ duyệt.</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderWeekSaveModel>> SaveWeekManual(AppDelicare.Model.Request.Custom.OrderWeekSaveRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderWeekModel>> CopyPreviousWeek(AppDelicare.Model.Request.Custom.OrderWeekRequest request);
        /// <summary>KHT-FIX-3: chép số tuần gần nhất cho nhiều điểm giao, chỉ ghi ngày chưa có đơn.</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderWeekCopyResultModel>> CopyLatestWeek(AppDelicare.Model.Request.Custom.OrderWeekCopyRequest request);
        public Task<IResult<AppDelicare.Model.Model.FileContentModel>> ExportWeekSlip(AppDelicare.Model.Request.Custom.OrderWeekRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderWeekSlipModel>> ImportWeekSlip(Guid customerId, Guid locationId, DateTime weekStart, System.IO.Stream file);
        /// <summary>UI-6.6 (D-85): tổng quan tuần mọi khách / điểm giao, xác nhận nhiều điểm, lấy số dự báo, tải nhiều phiếu.</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderWeekOverviewModel>> GetWeekOverview(AppDelicare.Model.Model.OrderWeekOverviewRequest request);
        /// <summary>DKT-3.1 (D-211): danh sách tuần đăng ký suất (chỉ đọc).</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderWeekListModel>> GetWeeks(AppDelicare.Model.Model.OrderWeekListRequest request, Func<DateTime, bool>? boardFor = null);
        /// <summary>KHT-FIX-3 (D-232 m, n): bảng số của tuần theo đúng suất đang hiện ở bước 2 – nguồn duy nhất cho bước 4, danh sách tuần, xuất Excel, ảnh chụp khi trình, FC tuần bước 1. Có tiền – nơi gọi phải bỏ tiền theo quyền.</summary>
        public Task<AppDelicare.Model.Model.WeekBoardModel> GetWeekBoardAsync(DateTime weekStart, AppDelicare.Model.Model.OrderWeekOverviewModel? overview = null, bool full = true);
        public Task<IResult<AppDelicare.Model.Model.OrderWeekConfirmResultModel>> ConfirmWeekPoints(AppDelicare.Model.Model.OrderWeekConfirmRequest request);
        /// <summary>DKT-1.2: gửi khách bảng tuần (Zalo / phiếu), ghi đã gửi.</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderWeekSendResultModel>> SendWeek(AppDelicare.Model.Model.OrderWeekSendRequest request);
        /// <summary>DKT-1.2: bot khách "ĐỒNG Ý" / "SỬA T3 3000" cho tuần đã gửi; null = không phải lệnh tuần.</summary>
        public Task<string?> ReplyWeek(Guid customerId, Guid customerUserId, string text);
        /// <summary>DKT-1.3: chốt tuần – tự xác nhận điểm đã gửi khách mà khách chưa trả lời.</summary>
        public Task<AppDelicare.Model.Model.OrderWeekAutoConfirmModel> AutoConfirmWeek(DateTime monday);
        /// <summary>DKT-1.4: sửa tại ô – số tổng theo ngày của 1 điểm giao (chia dòng ở máy chủ).</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderWeekSaveModel>> SaveWeekTotals(AppDelicare.Model.Model.OrderWeekTotalsRequest request);
        /// <summary>MKT-2 (D-227): đổi menu cả khách – Xem trước (không ghi), Áp dụng, Hoàn tác, lần đổi gần nhất.</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderMenuChangeModel>> PreviewChangeMenu(AppDelicare.Model.Model.OrderMenuChangeRequest request);
        /// <summary>YCD-2 (D-230 u, v): bước 3 Kế hoạch tuần "Khách hàng và món ăn" – một bữa, khách × điểm giao × 7 ngày (menu, món, định lượng, FC, nhãn chốt / yêu cầu). Chỉ đọc.</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderCustomerMenuModel>> GetCustomerMenu(DateTime weekStart, string? mealType, Guid? branchId);
        public Task<IResult<AppDelicare.Model.Model.OrderMenuChangeModel>> ApplyChangeMenu(AppDelicare.Model.Model.OrderMenuChangeRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderMenuChangeModel>> UndoChangeMenu(Guid batchId);
        public Task<IResults<AppDelicare.Model.Model.OrderMenuChangeLastModel>> GetChangeMenuLast(Guid? customerId, DateTime weekStart);
        // MENU-SET-3 (D-207 f, g): menu thêm theo điểm giao.
        public Task<IResults<AppDelicare.Model.Model.MenuWeekSetOptionModel>> GetWeekSetOptions(AppDelicare.Model.Request.Custom.OrderWeekSetRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderWeekSaveModel>> SaveWeekSet(AppDelicare.Model.Request.Custom.OrderWeekSetRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderWeekCopySetModel>> CopyPreviousSets(AppDelicare.Model.Request.Custom.OrderWeekRequest request, bool apply);
        public Task<IResult<AppDelicare.Model.Model.OrderWeekModel>> FillWeekFromForecast(AppDelicare.Model.Request.Custom.OrderWeekRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderWeekSlipBatchResultModel>> ImportWeekSlips(DateTime? weekStart, IReadOnlyList<(string Name, System.IO.Stream File)> files);
        /// <summary>UI-6.15 (D-96): đơn hàng theo ngày + thêm đơn phát sinh.</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderDayModel>> GetDay(AppDelicare.Model.Model.OrderDayRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderDetailModel>> CreateExtra(AppDelicare.Model.Model.OrderExtraRequest request);
        /// <summary>KD-1.3 (D-165 d): phiếu báo suất ngày mai theo khách + ghi đã báo.</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderNoticeModel>> GetNotice(AppDelicare.Model.Model.OrderNoticeRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderNoticeSentModel>> MarkNoticeSent(AppDelicare.Model.Model.OrderNoticeSentRequest request);
        /// <summary>DHN-1 (D-233 d): lưu số một bữa ngay trong bảng Đơn hàng theo ngày / Hoàn tác lần lưu đó.</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderDayMealSaveModel>> SaveDayMeal(AppDelicare.Model.Model.OrderDayMealSaveRequest request);
        public Task<IResult<AppDelicare.Model.Model.OrderDayMealSaveModel>> UndoDayMeal(AppDelicare.Model.Model.OrderDayMealUndoRequest request);
        /// <summary>MKT-4 (D-227 k): Đơn hàng theo ngày – chế độ Tuần (một lần gọi cả tuần).</summary>
        public Task<IResult<AppDelicare.Model.Model.OrderWeekMealsModel>> GetWeekMeals(AppDelicare.Model.Model.OrderWeekMealsRequest request);
        public Task<IResult<AppDelicare.Model.Model.FileContentModel>> ExportWeekMeals(AppDelicare.Model.Model.OrderWeekMealsRequest request);
    }
}
