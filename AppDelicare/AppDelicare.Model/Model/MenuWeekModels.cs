namespace AppDelicare.Model.Model
{
    /// <summary>UI-6.11 (D-89): thực đơn tuần – một thực đơn chung / tuần; buổi → lựa chọn → nhóm món × 7 ngày, mỗi ô một món.</summary>
    public class MenuWeekRequest
    {
        public DateTime? WeekStart { get; set; }
    }

    /// <summary>MENU-SET-4 (D-207 j): giá vốn chuẩn / biên của tuần theo menu và theo khách (suất đặt × giá NL chuẩn; doanh thu = suất × đơn giá dòng đơn).</summary>
    public class MenuWeekMarginModel
    {
        public DateTime WeekStart { get; set; }
        public decimal Portions { get; set; }
        public decimal Revenue { get; set; }
        public decimal Cost { get; set; }
        public decimal? MarginPct { get; set; }
        public decimal? FcPct { get; set; }
        /// <summary>KHT-6 (D-228 l): true = người xem không có quyền doanh thu / lãi lỗ – máy chủ đã bỏ doanh thu, lãi, FC%.</summary>
        public bool MoneyHidden { get; set; }
        public List<MenuWeekMarginRowModel> ListBySet { get; set; } = [];
        public List<MenuWeekMarginRowModel> ListByCustomer { get; set; } = [];
    }

    public class MenuWeekMarginRowModel
    {
        public Guid? Id { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        /// <summary>Theo menu: bữa (Sáng · Trưa…); theo khách: số menu thêm.</summary>
        public string? Note { get; set; }
        public decimal Portions { get; set; }
        public decimal Revenue { get; set; }
        public decimal Cost { get; set; }
        public decimal? MarginPct { get; set; }
        public decimal? FcPct { get; set; }
        public bool FcOver { get; set; }
    }

    public class MenuWeekModel
    {
        /// <summary>NLC-3 (D-229 o): công tắc Kế hoạch tuần bật – tuần lập mới dùng bảng nhiều lựa chọn.</summary>
        public bool LcNewWeeks { get; set; }
        /// <summary>KHT-2 (D-228 c): yêu cầu duyệt 2 cấp đang mở (null = không có / công tắc tắt) + cấp đang chờ (1 = COO, 2 = Tổng giám đốc).</summary>
        public Guid? ApprovalRequestId { get; set; }
        public int? ApprovalStepNo { get; set; }
        public int? ApprovalStepCount { get; set; }
        public DateTime WeekStart { get; set; }
        public Guid? MenuId { get; set; }
        public string? MenuCode { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        public bool Editable { get; set; }
        /// <summary>MENU-SET-6 (D-209 b): tuần đã qua (Chủ nhật < hôm nay) – chỉ xem để tra soát (đọc cả thực đơn Hết hiệu lực).</summary>
        public bool IsPast { get; set; }
        /// <summary>SCB-3.3b (D-162 h): thực đơn tuần đã qua giờ khóa – lý do không sửa được (null = chưa khóa / không bật khóa).</summary>
        public string? LockNote { get; set; }
        /// <summary>SCB-3.3b: giờ khóa thực đơn của tuần (null = không bật khóa).</summary>
        public DateTime? LockAt { get; set; }
        /// <summary>Hạn công bố: thứ Năm trước tuần.</summary>
        public DateTime PublishDeadline { get; set; }
        public List<DateTime> ListDate { get; set; } = [];
        public List<MenuWeekMealModel> ListMeal { get; set; } = [];
        public int EmptyCells { get; set; }
        public int MissingRecipe { get; set; }
        public int FcOver { get; set; }
        public int DuplicateMain { get; set; }
        public decimal? AvgFcPct { get; set; }
        /// <summary>KHT-FIX-3 (D-232 l): AvgFcPct tính theo số suất của tuần (false = trung bình các lựa chọn, tuần chưa có suất); số món chưa có giá đang làm FC thấp hơn thật.</summary>
        public bool FcByPortions { get; set; }
        /// <summary>D-232 (k): tuần Nháp kiểu cũ – người có quyền sửa mở ra thì giao diện gọi ChangeWeekMode (LC).</summary>
        public bool NeedConvert { get; set; }
        public int FcMissingCost { get; set; }
        public decimal FcTargetPct { get; set; }
        public int CustomerCount { get; set; }
        /// <summary>Gửi duyệt được khi không còn ô trống / món thiếu công thức (FC vượt + trùng món chỉ cảnh báo – D-196; cờ MenuFcBlocksSubmit = true thì FC vượt cũng khóa).</summary>
        public bool CanSubmit { get; set; }
        public string? SourceNote { get; set; }
        /// <summary>MENU-FC-1 (D-196): FC% cao nhất trong các suất vượt mục tiêu (null = không có suất vượt).</summary>
        public decimal? FcOverMaxPct { get; set; }
        /// <summary>MENU-FC-1: câu tóm tắt dùng chung (màn, Việc của tôi, bot): "n suất FC vượt mục tiêu (cao nhất x % – buổi thứ ngày)".</summary>
        public string? FcOverSummary { get; set; }
        /// <summary>MENU-FC-1: chi tiết từng suất (ngày × buổi × lựa chọn) FC vượt mục tiêu, cao nhất trước.</summary>
        public List<MenuWeekFcOverModel> ListFcOver { get; set; } = [];
        /// <summary>MENU-FC-1: lần gửi duyệt gần nhất (ghi ở Menu.Note – không thêm cột): thời điểm + ghi chú người gửi cho COO.</summary>
        public DateTime? SubmittedAt { get; set; }
        public string? SubmitNote { get; set; }

        // ---------------- MENU-SET-2 (D-207 c, d): thực đơn tuần = 7 ngày × 4 bữa chọn menu
        /// <summary>Bước của tuần: NONE (chưa có) · DRAFT (Nháp) · SUBMITTED (Chờ COO duyệt – khóa sửa) · RETURNED (Bị trả lại) · APPROVED · PUBLISHED · EXPIRED.</summary>
        public string WeekState { get; set; } = "NONE";
        public string? WeekStateName { get; set; }
        /// <summary>Lần trả lại gần nhất (còn hiệu lực khi WeekState = RETURNED).</summary>
        public DateTime? ReturnedAt { get; set; }
        public string? ReturnedBy { get; set; }
        public string? ReturnReason { get; set; }
        public string? SubmittedBy { get; set; }
        public DateTime? PublishedAt { get; set; }
        public string? CreatedByName { get; set; }
        /// <summary>COO bấm được Duyệt &amp; công bố (đã gửi, đủ 28 ô, mọi món có công thức khóa).</summary>
        public bool CanApprove { get; set; }
        /// <summary>Số ô (ngày × bữa) dùng menu đã có ở ô khác trong tuần (mỗi lần lặp thêm tính 1).</summary>
        public int RepeatCells { get; set; }
        /// <summary>Số ô có món chính trùng món chính ở ô khác trong tuần.</summary>
        public int DupMainCells { get; set; }
        /// <summary>Số menu thêm theo khách (lựa chọn LC2.. của các ngày).</summary>
        public int ExtraCount { get; set; }
        /// <summary>MENU-SET-4: ô (ngày × bữa) có số menu (mặc định + thêm theo khách) vượt <c>MaxSetsPerMeal</c> – báo bếp / kế hoạch, không chặn.</summary>
        public List<string> ListOverSets { get; set; } = [];
        public int MaxSetsPerMeal { get; set; }
        public List<MenuWeekMealCapModel> ListCap { get; set; } = [];
        /// <summary>28 ô: thứ tự bữa (Sáng, Trưa, Tối, Đêm) × ngày (T2 → CN).</summary>
        public List<MenuWeekSetCellModel> ListSetCell { get; set; } = [];
        /// <summary>Tab Menu thêm theo khách: lựa chọn LC2.. + suất đặt.</summary>
        public List<MenuWeekExtraModel> ListExtra { get; set; } = [];
        /// <summary>Tab Lịch sử: gợi ý / gửi / rút lại / trả lại / duyệt &amp; công bố (dấu trong Menu.Note).</summary>
        public List<MenuWeekHistoryModel> ListHistory { get; set; } = [];
        /// <summary>TDM-2 (D-224 b): kiểu lập của tuần – MENU (chọn menu cho ô) / MON (chọn từng món). Tuần cũ không có dấu = MENU.</summary>
        public string BuildMode { get; set; } = "MENU";
        public string? BuildModeName { get; set; }
        /// <summary>TDM-2 (D-224 g): bữa Không phục vụ – khóa "thứ|bữa" (vd "3|TRUA"); khóa nhập suất ở Đăng ký suất tuần / Đơn theo ngày.</summary>
        public List<string> ListNoServe { get; set; } = [];
        /// <summary>TDM-2 (D-224 a): tuần đang chạy – số ngày đầu tuần đã khóa (hôm nay + ngày đã qua); 0 = tuần sau.</summary>
        public int LockedDays { get; set; }
        /// <summary>TDM-2 (D-224 f, h): cảnh báo (lọc được): NO_DISH · EMPTY · NO_SERVE · DUPLICATE · FC_OVER · NO_RECIPE. Chỉ NO_RECIPE chặn gửi / duyệt.</summary>
        public List<MenuWeekWarnModel> ListWarn { get; set; } = [];
        /// <summary>TDM-2: "Cần xem ngay" – suất đã đặt vào bữa Không phục vụ / bữa chưa có món.</summary>
        public List<string> ListAttention { get; set; } = [];
        /// <summary>TDM-2 (D-224 h): tên món thiếu công thức khóa (lý do chặn gửi / duyệt).</summary>
        public List<string> ListMissingRecipe { get; set; } = [];
        /// <summary>TDM-2 (D-224 i): người đang xem duyệt được không (COO; CEO sau giờ thay; không tự duyệt thực đơn mình lập) + lý do khi không.</summary>
        public bool ActorCanApprove { get; set; } = true;
        public string? ApproveBlockReason { get; set; }
    }

    /// <summary>MENU-SET-2: giá suất chuẩn + trần của một bữa (trống = chưa đặt giá chuẩn → chỉ hiện FC theo giá bình quân hợp đồng).</summary>
    /// <summary>TDM-2: một cảnh báo của tuần (thanh cảnh báo có lọc, hộp gửi / duyệt "đã xem").</summary>
    public class MenuWeekWarnModel
    {
        public string Kind { get; set; } = string.Empty;
        public int Day { get; set; }
        public string? MealType { get; set; }
        public string Text { get; set; } = string.Empty;
    }

    public class MenuWeekMealCapModel
    {
        public string MealType { get; set; } = string.Empty;
        public string MealName { get; set; } = string.Empty;
        public decimal? StandardPrice { get; set; }
        public decimal? Cap { get; set; }
        /// <summary>Giá dùng để tính FC: giá suất chuẩn, chưa đặt thì giá bình quân hợp đồng hiệu lực.</summary>
        public decimal? FcPrice { get; set; }
    }

    /// <summary>MENU-SET-2: một ô ngày × bữa = menu mặc định (lựa chọn 1).</summary>
    public class MenuWeekSetCellModel
    {
        public int Day { get; set; }
        public DateTime Date { get; set; }
        public string MealType { get; set; } = string.Empty;
        public string MealName { get; set; } = string.Empty;
        public Guid? SetId { get; set; }
        public string? SetCode { get; set; }
        public string? SetName { get; set; }
        /// <summary>Ô có món nhưng không lấy từ menu (thực đơn cũ lập theo món).</summary>
        public bool Legacy { get; set; }
        public List<MenuWeekSetDishModel> ListDish { get; set; } = [];
        public decimal? Cost { get; set; }
        public decimal? FcPct { get; set; }
        public bool Over { get; set; }
        public bool Repeat { get; set; }
        public bool DupMain { get; set; }
        /// <summary>Menu này đã dùng trong NoRepeatWeeks tuần trước.</summary>
        public bool UsedRecently { get; set; }
        public bool MissingRecipe { get; set; }
        public int ExtraCount { get; set; }
        /// <summary>TDM-8: có yêu cầu đổi cả menu đang chờ duyệt / ghi chú đã đổi menu (số phiếu, menu cũ → mới).</summary>
        public bool SwapPending { get; set; }
        public string? SwapNote { get; set; }
    }

    public class MenuWeekSetDishModel
    {
        public Guid LineId { get; set; }
        public Guid DishId { get; set; }
        public string? DishName { get; set; }
        public Guid? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        public bool HasRecipe { get; set; }
        /// <summary>Đổi món (D-91) đã duyệt cho ngày này – tên món mới.</summary>
        public string? ChangedDishName { get; set; }
        public bool ChangePending { get; set; }
    }

    public class MenuWeekExtraModel
    {
        public DateTime Date { get; set; }
        public int Day { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public int OptionNo { get; set; }
        public Guid? SetId { get; set; }
        public string? SetCode { get; set; }
        public string? SetName { get; set; }
        public string? CustomerName { get; set; }
        public string? LocationName { get; set; }
        public decimal Quantity { get; set; }
    }

    public class MenuWeekHistoryModel
    {
        public DateTime? At { get; set; }
        public string? By { get; set; }
        public string? Action { get; set; }
        public string? Note { get; set; }
    }

    /// <summary>MENU-SET-2: chọn menu cho ô (SetId trống = bỏ menu của ô).</summary>
    public class MenuSetCellRequest
    {
        public Guid MenuId { get; set; }
        public int Day { get; set; }
        public string? MealType { get; set; }
        public Guid? SetId { get; set; }
        /// <summary>NLC-1 (D-229 f): lựa chọn của ô (tuần nhiều lựa chọn; tuần cũ bỏ qua – luôn lựa chọn 1).</summary>
        public int OptionNo { get; set; } = 1;
    }

    /// <summary>MENU-SET-2: danh sách menu chọn được cho một ô (xếp theo lâu chưa dùng).</summary>
    public class MenuWeekSetOptionModel
    {
        public Guid SetId { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        public List<string> ListDish { get; set; } = [];
        public decimal? Cost { get; set; }
        public decimal? FcPct { get; set; }
        public bool Over { get; set; }
        public int? DaysSinceUsed { get; set; }
        /// <summary>Đã dùng ở bữa khác cùng ngày → khóa.</summary>
        public bool UsedSameDay { get; set; }
        /// <summary>Đã dùng ngày khác trong tuần: "T3 Trưa".</summary>
        public string? UsedElsewhere { get; set; }
        public bool UsedRecently { get; set; }
        public bool Current { get; set; }
        /// <summary>NLC-4 (D-229 h): lựa chọn của tuần nhiều lựa chọn (khóa <c>SetId</c> theo số lựa chọn, không phải menu soạn sẵn) – đứng đầu danh sách.</summary>
        public bool IsWeekOption { get; set; }
        public int? OptionNo { get; set; }
    }

    /// <summary>MENU-FC-1 (D-196): một suất (ngày × buổi × lựa chọn) có FC% vượt mục tiêu.</summary>
    public class MenuWeekFcOverModel
    {
        public DateTime Date { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public int OptionNo { get; set; }
        public decimal Cost { get; set; }
        public decimal? Price { get; set; }
        public decimal FcPct { get; set; }
        /// <summary>Chênh so với mục tiêu (điểm %).</summary>
        public decimal DiffPct { get; set; }
    }

    public class MenuWeekMealModel
    {
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        /// <summary>Giá bán bình quân / suất (đơn giá loại suất của các hợp đồng hiệu lực) – mẫu số FC%.</summary>
        public decimal? Price { get; set; }
        public List<MenuWeekOptionModel> ListOption { get; set; } = [];
        /// <summary>NLC-1 (D-229 a): bữa Sáng / Đêm – dòng "Đồ uống cả ngày" (một món mỗi ngày, áp cho mọi lựa chọn). Null = bữa không có / tuần cũ.</summary>
        public MenuWeekRowModel? DrinkRow { get; set; }
        /// <summary>NLC-1: số lựa chọn tối đa của tuần cho bữa (5 sáng / đêm; 3 = menu chính + 2 menu phụ trưa / tối) + còn thêm được.</summary>
        public int MaxOptions { get; set; }
        public bool CanAddOption { get; set; }
    }

    public class MenuWeekOptionModel
    {
        public int OptionNo { get; set; }
        /// <summary>NLC-1 (D-229): tên lựa chọn – "Lựa chọn n" (sáng / đêm), "Menu chính" / "Menu phụ n" (trưa / tối); null ở tuần cũ.</summary>
        public string? Name { get; set; }
        /// <summary>NLC-1: lựa chọn 1 = menu chính / mặc định đăng ký suất (D-229 g).</summary>
        public bool IsMain { get; set; }
        public List<decimal> ListCost { get; set; } = [];
        public List<decimal?> ListFcPct { get; set; } = [];
        /// <summary>UI-6.27 (D-108): số món của ngày chưa có giá thành chuẩn – > 0 thì chi phí ngày chưa đủ, không tính FC% (hiện "thiếu giá").</summary>
        public List<int> ListMissingCost { get; set; } = [];
        public List<MenuWeekRowModel> ListRow { get; set; } = [];
    }

    /// <summary>Một nhóm món (DishCategory) × 7 ngày.</summary>
    public class MenuWeekRowModel
    {
        public Guid? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        /// <summary>REAL-1 (D-129): thứ tự dòng trong cùng nhóm (0 = dòng đầu) – vd. bữa trưa 2 món chính, bữa sáng bánh + trứng + sữa.</summary>
        public int Slot { get; set; }
        public List<MenuWeekCellModel> ListCell { get; set; } = [];
        /// <summary>TDM-2 (D-224 c): dòng thêm (Slot ≥ số dòng mặc định) – ô trống không báo thiếu, nút − đỏ; Max = số dòng tối đa của nhóm, CanAdd = còn thêm được.</summary>
        public bool Extra { get; set; }
        public int Max { get; set; } = 1;
        public bool CanAdd { get; set; }
        /// <summary>NLC-1: dòng món của bảng nhiều lựa chọn (1 món chính · 2 món kèm · 9 đồ uống | 1 chính 1 · 2 chính 2 · 3 phụ · 4 rau · 5 canh · 6 cơm · 7 tráng miệng · ≥ 10 món thêm); 0 = tuần cũ.</summary>
        public int RowNo { get; set; }
        /// <summary>NLC-1 (D-229 c): dòng của menu phụ – ô trống lấy theo menu chính.</summary>
        public bool Inherit { get; set; }
        /// <summary>NLC-1 (D-229 a): dòng được để trống không báo thiếu (món kèm).</summary>
        public bool Optional { get; set; }
    }

    public class MenuWeekCellModel
    {
        public int Day { get; set; }
        public Guid? LineId { get; set; }
        public Guid? DishId { get; set; }
        public string? DishName { get; set; }
        public decimal? Cost { get; set; }
        /// <summary>EMPTY / NO_RECIPE / DUPLICATE (món chính trùng trong 7 ngày gồm cuối tuần trước) – null = ổn.</summary>
        public string? Flag { get; set; }
        /// <summary>UI-6.13: món đã đổi cho mọi khách (yêu cầu đổi món đã duyệt) – hiện món mới + dấu "đã đổi".</summary>
        public string? ChangedDishName { get; set; }
        public string? ChangeNote { get; set; }
        /// <summary>UI-6.13: có yêu cầu đổi món chờ duyệt cho ô.</summary>
        public bool ChangePending { get; set; }
        /// <summary>NLC-1 (D-229 c): món lấy theo menu chính (menu phụ chưa khai riêng dòng này).</summary>
        public bool Inherited { get; set; }
    }

    /// <summary>UI-6.13 (D-91): đổi món cho mọi khách trên ô thực đơn tuần.</summary>
    public class MenuChangeCellRequest
    {
        public Guid MenuId { get; set; }
        /// <summary>Tuần đang xem (thực đơn có thể hiệu lực nhiều tuần) – ngày ăn = thứ Hai tuần + Day − 1.</summary>
        public DateTime? WeekStart { get; set; }
        public string? MealType { get; set; }
        public int OptionNo { get; set; } = 1;
        public int Day { get; set; }
        public Guid OriginalDishId { get; set; }
        public Guid? RequestedDishId { get; set; }
        /// <summary>SHORTAGE / PRICE / SUPPLIER / QUALITY / OTHER.</summary>
        public string? ReasonCode { get; set; }
        public string? Note { get; set; }
        /// <summary>TDM-4 (D-224 k): bổ sung món vào bữa đã công bố (không có món cũ – <see cref="OriginalDishId"/> bỏ qua) – KD gửi, COO duyệt.</summary>
        public bool AddDish { get; set; }
        /// <summary>TDM-8 (D-224 o): đổi CẢ menu của bữa (tuần kiểu Theo menu, sau công bố) sang menu lập sẵn này – một yêu cầu cho cả bữa.</summary>
        public Guid? RequestedSetId { get; set; }
    }

    public class MenuChangeCellPreviewModel
    {
        public DateTime MealDate { get; set; }
        public int Customers { get; set; }
        public int Orders { get; set; }
        public decimal Quantity { get; set; }
        public DateTime CutoffAt { get; set; }
        public bool BeforeCutoff { get; set; }
        public bool SameCategory { get; set; }
        public bool HasRecipe { get; set; }
        public decimal? FcPct { get; set; }
        public bool FcOk { get; set; }
        public bool AutoApprove { get; set; }
        public List<string> ListBlock { get; set; } = [];
        /// <summary>TDM-1 (AC 3): số phiếu mua (chưa hủy / từ chối) đã gom nguyên liệu của món cũ cho ngày ăn – đổi món phải báo mua điều chỉnh.</summary>
        public List<string> ListSlip { get; set; } = [];
        /// <summary>TDM-4 (D-224 k, AC 9): bổ sung món sau giờ chốt (20:00 hôm trước) – không kịp mua; vẫn gửi được, hộp thoại cảnh báo.</summary>
        public bool TooLateToBuy { get; set; }
        /// <summary>TDM-8: đổi cả menu – menu đang là / menu mới + món.</summary>
        public string? FromSetName { get; set; }
        public string? ToSetName { get; set; }
        public List<string> ListFromDish { get; set; } = [];
        public List<string> ListToDish { get; set; } = [];
    }

    public class MenuChangeWeekItemModel
    {
        public Guid Id { get; set; }
        public string? RequestNo { get; set; }
        public DateTime MealDate { get; set; }
        public string? OriginalDish { get; set; }
        public string? RequestedDish { get; set; }
        public string? Scope { get; set; }
        public decimal? Quantity { get; set; }
        public string? Reason { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        public string? RequestedBy { get; set; }
        public string? ApprovedBy { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public bool AutoApproved { get; set; }
        public Guid? MenuId { get; set; }
        public Guid? OriginalDishId { get; set; }
        public Guid? RequestedDishId { get; set; }
        /// <summary>TDM-1: bữa của yêu cầu ("Trưa"…; yêu cầu cũ món ở nhiều bữa → "Chưa rõ bữa").</summary>
        public string? MealName { get; set; }
        public int? OptionNo { get; set; }
    }

    public class MenuCellRequest
    {
        public Guid MenuId { get; set; }
        public string? MealType { get; set; }
        public int OptionNo { get; set; } = 1;
        public Guid? CategoryId { get; set; }
        public int Day { get; set; }
        /// <summary>REAL-1: dòng thứ mấy trong cùng nhóm (MenuWeekRowModel.Slot, mặc định 0).</summary>
        public int Slot { get; set; }
        /// <summary>null = xóa món của ô.</summary>
        public Guid? DishId { get; set; }
    }

    public class MenuSuggestRequest
    {
        public Guid MenuId { get; set; }
        public DateTime? WeekStart { get; set; }
        public string? MealType { get; set; }
        public int OptionNo { get; set; } = 1;
        public Guid? CategoryId { get; set; }
        public int Day { get; set; }
        public string? Search { get; set; }
        /// <summary>UI-6.27 (D-108): mở từ ngày vượt ngưỡng FC → món rẻ hơn cùng nhóm lên trước.</summary>
        public bool CheaperFirst { get; set; }
        /// <summary>TDM-3: hộp chọn món của kiểu “chọn từng món” – lấy tối đa Limit món (0 = như cũ 5 / 10), món chưa dùng trong tuần lên trước.</summary>
        public int Limit { get; set; }
        /// <summary>TDM-3: món đang ở ô (không tính là "đã dùng" cho chính ô này).</summary>
        public Guid? CurrentDishId { get; set; }
        /// <summary>NLC-3 (D-229): tuần nhiều lựa chọn – vị trí dòng (RowNo: 1 – 7 món, 9 đồ uống cả ngày, ≥ 10 món thêm); lọc món theo nhóm của vị trí, không theo CategoryId.</summary>
        public int Slot { get; set; }
    }

    public class MenuDishSuggestionModel
    {
        public Guid DishId { get; set; }
        public string? DishName { get; set; }
        public string? CategoryName { get; set; }
        public decimal? Cost { get; set; }
        public decimal? NewFcPct { get; set; }
        public bool HasRecipe { get; set; }
        public int? DaysSinceUsed { get; set; }
        /// <summary>TDM-3: các bữa khác của tuần đang có món này, vd "T3 Trưa" (cơm / đồ uống không tính trùng – để trống).</summary>
        public List<string> ListUsedIn { get; set; } = [];
    }

    public class MenuAutoDraftResultModel
    {
        public DateTime WeekStart { get; set; }
        public Guid? MenuId { get; set; }
        public string? MenuCode { get; set; }
        public string? SourceCode { get; set; }
        public bool Created { get; set; }
        public string? Message { get; set; }
    }
}

namespace AppDelicare.Model.Model
{
    /// <summary>UI-6.13 (D-91 b): khách xin đổi món riêng trên trang đơn.</summary>
    public class OrderDishChangeRequest
    {
        public Guid OrderId { get; set; }
        public Guid? OriginalDishId { get; set; }
        public string? MealType { get; set; }
        public Guid? RequestedDishId { get; set; }
        /// <summary>Số suất của đơn này (trống = cả lựa chọn).</summary>
        public decimal? Quantity { get; set; }
        /// <summary>EMAIL / PHONE / ZALO / DIRECT.</summary>
        public string? Source { get; set; }
        public string? Note { get; set; }
        public DateTime? ApplyFrom { get; set; }
        public DateTime? ApplyTo { get; set; }
        /// <summary>Món thay riêng cho từng đơn trong khoảng ngày (sửa gợi ý).</summary>
        public List<OrderDishOverride> ListOverride { get; set; } = [];
    }

    public class OrderDishOverride
    {
        public Guid OrderId { get; set; }
        public Guid? RequestedDishId { get; set; }
    }

    public class OrderDishModel
    {
        public Guid OrderId { get; set; }
        public string? OrderNumber { get; set; }
        public DateTime MealDate { get; set; }
        public Guid MenuId { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public int OptionNo { get; set; }
        public Guid DishId { get; set; }
        public string? DishName { get; set; }
        public Guid? CategoryId { get; set; }
        public decimal Quantity { get; set; }
    }

    public class OrderDishChangeModel
    {
        public Guid OrderId { get; set; }
        public List<OrderDishModel> ListDish { get; set; } = [];
        public OrderDishModel? Source { get; set; }
        public List<MenuDishSuggestionModel> ListSuggestion { get; set; } = [];
        public List<OrderDishChangeItemModel> ListItem { get; set; } = [];
    }

    public class OrderDishChangeItemModel
    {
        public Guid OrderId { get; set; }
        public string? OrderNumber { get; set; }
        public DateTime MealDate { get; set; }
        public string? MealName { get; set; }
        public int OptionNo { get; set; }
        public Guid MenuId { get; set; }
        public decimal Quantity { get; set; }
        /// <summary>TDM-1: mã bữa + đổi mọi suất hiện có (không nhập số suất / nhập ≥ suất dòng).</summary>
        public string? MealType { get; set; }
        public bool AllPortions { get; set; }
        public Guid? RequestedDishId { get; set; }
        public bool AutoApprove { get; set; }
        public List<string> ListBlock { get; set; } = [];
    }

    public class OrderDishChangeResultModel
    {
        public int AutoApproved { get; set; }
        public int SentToApprove { get; set; }
        public List<string> ListRequestNo { get; set; } = [];
        public List<string> ListError { get; set; } = [];
    }
}

namespace AppDelicare.Model.Model
{
    /// <summary>UI-6.11: tải Excel thực đơn tuần (mẫu sheet "1. Menu") – xem trước khớp món / ghi.</summary>
    public class MenuImportModel
    {
        public Guid MenuId { get; set; }
        public int Matched { get; set; }
        public int Unmatched { get; set; }
        public int Written { get; set; }
        public List<MenuImportCellModel> ListCell { get; set; } = [];
    }

    public class MenuImportCellModel
    {
        public string Key { get; set; } = string.Empty;
        public int Row { get; set; }
        public string? MealType { get; set; }
        public int OptionNo { get; set; }
        public int Day { get; set; }
        public string? Category { get; set; }
        public string? Text { get; set; }
        public Guid? DishId { get; set; }
        public string? DishName { get; set; }
        public List<MenuDishSuggestionModel> ListSuggestion { get; set; } = [];
        /// <summary>MENU-SET-2: Excel theo mã menu – menu khớp + lỗi (sai bữa, ngừng, vượt trần…).</summary>
        public Guid? SetId { get; set; }
        public string? SetCode { get; set; }
        public string? SetName { get; set; }
        public string? Error { get; set; }
    }
    /// <summary>MENU-SET-6 (D-209 a, d ①): lọc danh sách tuần của Thực đơn tuần (GET Menu/GetWeeks).</summary>
    public class MenuWeekListRequest
    {
        /// <summary>Năm (theo Thứ Hai hoặc Chủ nhật của tuần) – áp cho tab Tất cả / Đã qua; tab Đang lập / Đang áp dụng không lọc năm.</summary>
        public int? Year { get; set; }
        /// <summary>all (mặc định) · making (Nháp / Chờ duyệt / Bị trả lại) · active (Đã công bố / Đã duyệt, chưa qua) · past (tuần đã qua).</summary>
        public string? Tab { get; set; }
        /// <summary>Trạng thái hiển thị: DRAFT · SUBMITTED · RETURNED · APPROVED · PUBLISHED · PAST.</summary>
        public string? State { get; set; }
        /// <summary>Tìm theo mã / tên menu, tên món, ngày (dd/MM) hoặc "tuần nn" – không dấu, không phân biệt hoa thường.</summary>
        public string? SearchText { get; set; }
        public int Page { get; set; } = 1;
        /// <summary>Số tuần mỗi trang (≤ 500 – giao diện tải hết rồi lọc tại chỗ).</summary>
        public int PageSize { get; set; } = 20;
    }

    public class MenuWeekListModel
    {
        /// <summary>NLC-3 (D-229 o): công tắc Kế hoạch tuần bật – tuần lập mới dùng bảng nhiều lựa chọn (hộp Lập thực đơn đổi chữ, bỏ cách “từng món”).</summary>
        public bool LcNewWeeks { get; set; }
        public List<MenuWeekListItemModel> ListData { get; set; } = [];
        public int TotalRecords { get; set; }
        public int CountAll { get; set; }
        public int CountMaking { get; set; }
        public int CountActive { get; set; }
        public int CountPast { get; set; }
        public List<int> ListYear { get; set; } = [];
        /// <summary>Tuần kế tiếp (từ tuần sau) chưa có thực đơn – nút "+ Lập tuần dd/MM".</summary>
        public DateTime NextNewWeek { get; set; }
        /// <summary>Chip cạnh tên màn: tuần chưa qua đang lập / tuần sau.</summary>
        public List<MenuWeekListItemModel> ListChip { get; set; } = [];
    }

    /// <summary>Một dòng (một tuần, Thứ Hai) của danh sách thực đơn tuần.</summary>
    public class MenuWeekListItemModel
    {
        public DateTime WeekStart { get; set; }
        public int WeekNo { get; set; }
        public Guid MenuId { get; set; }
        public string? MenuCode { get; set; }
        /// <summary>Bước của thực đơn (WeekStateOf); tuần đã qua và đã công bố / hết hiệu lực / đã duyệt → PAST.</summary>
        public string WeekState { get; set; } = "NONE";
        public string? WeekStateName { get; set; }
        public bool IsPast { get; set; }
        public bool IsCurrent { get; set; }
        public bool IsNext { get; set; }
        public int FilledCells { get; set; }
        public int TotalCells { get; set; }
        public int RepeatCells { get; set; }
        /// <summary>TDM-3: kiểu lập MENU / MON + tên hiển thị; số cảnh báo của tuần (không tính Không phục vụ).</summary>
        public string BuildMode { get; set; } = "MENU";
        public string? BuildModeName { get; set; }
        public int WarnCount { get; set; }
        public decimal? AvgFcPct { get; set; }
        /// <summary>Số điểm giao có menu thêm theo khách trong tuần.</summary>
        public int ExtraLocationCount { get; set; }
        /// <summary>Số đổi món (đã duyệt + chờ duyệt) của tuần.</summary>
        public int ChangeCount { get; set; }
        /// <summary>Suất đã đặt trong tuần (đơn chưa hủy).</summary>
        public decimal OrderedMeals { get; set; }
        public string? CreatedByName { get; set; }
        /// <summary>Ngày tạo thực đơn tuần.</summary>
        public DateTime CreatedDate { get; set; }
        /// <summary>Lần sửa gần nhất: thực đơn hoặc ô / món (MenuLine thêm / sửa / xóa).</summary>
        public DateTime UpdatedDate { get; set; }
        public string? ApprovedBy { get; set; }
        public DateTime? ApprovedAt { get; set; }
        /// <summary>Khi tìm: ô khớp đầu tiên, vd "T3 Trưa: Cá kho tộ".</summary>
        public string? Match { get; set; }
        /// <summary>Ô của tuần (menu + món thực tế, gồm món đã đổi) – giao diện tìm món / tô ô khớp không phải gọi lại máy chủ.</summary>
        public List<MenuWeekListCellModel> ListCell { get; set; } = [];
    }

    public class MenuWeekListCellModel
    {
        public int Day { get; set; }
        public string? MealType { get; set; }
        /// <summary>"T3 Trưa".</summary>
        public string? Label { get; set; }
        public string? SetName { get; set; }
        public List<string> ListDish { get; set; } = [];
    }
}
