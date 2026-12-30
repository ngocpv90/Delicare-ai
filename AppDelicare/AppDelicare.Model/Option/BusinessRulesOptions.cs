namespace AppDelicare.Model.Option
{
    /// <summary>Section <c>BusinessRules</c> của appsettings (BUSINESS_RULES.md). Đổi ngưỡng không cần sửa code.</summary>
    public sealed class BusinessRulesOptions
    {
        public const string Section = "BusinessRules";

        public string TimeZone { get; set; } = "Asia/Ho_Chi_Minh";
        /// <summary>KHT-ALL (UAT): giờ giả cho bản thử, dạng "yyyy-MM-dd HH:mm" giờ Việt Nam; đồng hồ chạy tiếp từ mốc này. Trống = giờ thật. Bị bỏ qua khi môi trường là Production.</summary>
        public string? TestClockNow { get; set; }
        /// <summary>BE2.6 (T21): quy tắc nhân sự – section <c>BusinessRules:Hr</c> (PROPOSED – D-55).</summary>
        public HrRulesOptions Hr { get; set; } = new();
        /// <summary>BE2.7: giới hạn API dùng chung (xuất danh sách, in hàng loạt, lịch sử) – section <c>BusinessRules:Common</c> (PROPOSED – D-56).</summary>
        public CommonRulesOptions Common { get; set; } = new();
        /// <summary>BE3.1: giới hạn dữ liệu biểu đồ – section <c>BusinessRules:Charts</c> (PROPOSED – D-57).</summary>
        public ChartRulesOptions Charts { get; set; } = new();
        /// <summary>BE3.3: chuông cảnh báo, tìm kiếm toàn cục, tab Liên quan – section <c>BusinessRules:Alerts</c> (PROPOSED – D-57 h, i, p–u).</summary>
        public AlertRulesOptions Alerts { get; set; } = new();
        /// <summary>BE3.4: KPI (giao đúng giờ, khoảng xem mặc định / tối đa) – section <c>BusinessRules:Kpi</c> (PROPOSED – D-57 w–ab).</summary>
        public KpiRulesOptions Kpi { get; set; } = new();
        /// <summary>BE3.5: dashboard điều hành + hành trình đơn – section <c>BusinessRules:Dashboard</c> (PROPOSED – D-57 ad–ai).</summary>
        public DashboardRulesOptions Dashboard { get; set; } = new();
        /// <summary>RETAIL-1: quy tắc đơn khách lẻ (BusinessRules:Retail) – PROPOSED – BA/PO CONFIRM.</summary>
        public RetailRulesOptions Retail { get; set; } = new();
        /// <summary>RPT-1.4 (D-140 h): ngưỡng nhận xét tự động tab Kết quả kinh doanh – section <c>BusinessRules:Pl</c> (PROPOSED).</summary>
        public PlRulesOptions Pl { get; set; } = new();
        /// <summary>SCB (D-161 k, D-162 a, g): sơ chế – <c>BusinessRules:Prep</c>. Mode OFF (mặc định) = chạy như trước D-161.</summary>
        public PrepRulesOptions Prep { get; set; } = new();
        /// <summary>KHO-3.7 (D-186): <c>BusinessRules:Receiving</c> – form nhận hàng "nhận theo ngoại lệ" (hàng cân / đóng gói, dòng Cân thật ngẫu nhiên, cảnh báo nghi không cân).</summary>
        public ReceivingRulesOptions Receiving { get; set; } = new();
        /// <summary>KHO-3 (D-182 e): giao diện – <c>BusinessRules:Ui</c> (thời gian Hoàn tác).</summary>
        public UiRulesOptions Ui { get; set; } = new();
        /// <summary>QA-1 (D-190 k): <c>BusinessRules:Qc</c> – QA hậu kiểm (POST_REVIEW, mặc định) hay chặn luồng như trước (GATE).</summary>
        public QcRulesOptions Qc { get; set; } = new();
        /// <summary>QA-1.1 (D-190 b ⑤): tiêu chí trọng yếu Không đạt giữ mẻ / chặn đạt QC – đóng gói – xuất chuyến – chỉ ở chế độ GATE.</summary>
        public bool CriticalFailHoldsBatchNow => FoodSafetyCriticalFailHoldsBatch && !Qc.IsPostReview;
        /// <summary>QA-1.1 (D-190 b ④): mẻ đủ điều kiện tự Đạt – POST_REVIEW luôn bật (không chờ QA).</summary>
        public bool BatchAutoPassNow => BatchAutoPass || Qc.IsPostReview;
        /// <summary>KHO-2 (D-164 i): cảnh báo dưới ngưỡng an toàn – nhóm nhận.</summary>
        public InventoryRulesOptions Inventory { get; set; } = new();
        /// <summary>SCB-2 (D-161 d): kho bảo quản bếp – <c>BusinessRules:KitchenStore</c> (mặc định tắt).</summary>
        public KitchenStoreRulesOptions KitchenStore { get; set; } = new();
        /// <summary>SCB-2 (D-161 d, e): thành phẩm dư – <c>BusinessRules:Leftover</c> (mặc định tắt).</summary>
        public SwitchOptions Leftover { get; set; } = new();
        /// <summary>SCB-3 (D-161 f, g): đơn mua tuần + báo giá tháng – <c>BusinessRules:Purchase</c> (mặc định tắt = cuốn chiếu D-137 / D-149).</summary>
        public WeeklyPurchaseOptions Purchase { get; set; } = new();
        /// <summary>SCB (D-161 i, j; D-162 b, c, d): hao hụt – <c>BusinessRules:Waste</c>.</summary>
        public WasteRulesOptions Waste { get; set; } = new();
        /// <summary>SCB-3.3b (D-162 h): khóa thực đơn tuần sau – <c>BusinessRules:Menu</c>.</summary>
        public MenuLockOptions Menu { get; set; } = new();
        /// <summary>KD-1.4 (D-165 i): mốc chốt lịch tuần – <c>BusinessRules:Order</c>.</summary>
        public OrderWeekOptions Order { get; set; } = new();
        /// <summary>KHT (D-228): Kế hoạch tuần – một màn 4 bước, thực đơn + kế hoạch duyệt COO → Tổng giám đốc. Tắt (mặc định) = chạy y như trước.</summary>
        public WeekPlanOptions WeekPlan { get; set; } = new();
        /// <summary>DLM (D-230): định lượng 1 suất đổi nhanh ở công thức + yêu cầu định lượng riêng của khách. Tắt (mặc định) = số mua, giá thành, kế hoạch nấu y như trước.</summary>
        public DishPortionOptions DishPortion { get; set; } = new();
        /// <summary>GH-1 (D-194): giao hàng theo ca – BusinessRules:Delivery.</summary>
        public DeliveryRulesOptions Delivery { get; set; } = new();
        /// <summary>XK-1 (D-195 d): cấu hình phiếu xuất kho lập tay – <c>BusinessRules:Issue</c>.</summary>
        public IssueRulesOptions Issue { get; set; } = new();
        public int OrderCutoffHourPreviousDay { get; set; } = 20;
        public string OrderLockJobTime { get; set; } = "20:00";
        public string MrpJobTime { get; set; } = "20:30";
        public string PurchaseProposalJobTime { get; set; } = "21:00";
        public decimal StockCountVariancePctNeedApproval { get; set; } = 2.0m;
        public decimal PortionDeviationPctNeedApproval { get; set; } = 30.0m;
        public int TransportMinutesBeforeCutoff { get; set; } = 60;
        public decimal CoreTempMinC { get; set; } = 70.0m;
        /// <summary>UI-6.56 (D-154 d): dung sai % khi đối chiếu Cần / Đã xuất của mẻ (trong dung sai = Đủ; vượt trên = Dư). Đơn vị đếm so số nguyên.</summary>
        public decimal MaterialIssueTolerancePercent { get; set; } = 2.0m;
        public decimal DeliveryTempMinC { get; set; } = 60.0m;
        public decimal KpiOnTimeDeliveryTargetPct { get; set; } = 95.0m;
        public decimal KpiIngredientToRevenueMaxPct { get; set; } = 55.0m;
        /// <summary>
        /// MENU-FC-1 (D-196, anh chốt 14/12/2026): suất FC% vượt <see cref="KpiIngredientToRevenueMaxPct"/> có khóa Gửi duyệt / Duyệt thực đơn tuần không.
        /// false (mặc định) = chỉ cảnh báo – COO thấy số suất vượt, mức cao nhất, chi tiết khi duyệt; true = khóa như D-179 c cũ. Ô trống / thiếu công thức vẫn khóa.
        /// </summary>
        public bool MenuFcBlocksSubmit { get; set; }
        public decimal KpiContainerLossMaxPct { get; set; } = 3.0m;
        public Dictionary<string, int> ComplaintSlaHours { get; set; } = new() { ["HIGH"] = 4, ["MEDIUM"] = 24, ["LOW"] = 72 };
        public Dictionary<string, int> ChecklistOffsetsMinutes { get; set; } = new()
        {
            ["PREP"] = -150, ["PREP_AREA_CLEAN"] = -90, ["BLAST_CHILL"] = -20, ["KITCHEN_CLEAN"] = 90,
        };
        public int ExpiringLotDays { get; set; } = 7;
        public int ShortageForecastDays { get; set; } = 3;
        /// <summary>BIZ-1.3 (D-77 c): số ngày tính nhu cầu nguyên liệu dự kiến (D+1 → D+N) – kế hoạch mua theo ngày cần hàng.</summary>
        public int PurchaseHorizonDays { get; set; } = 7;
        /// <summary>BIZ-1.3: ngày phải đặt = ngày cần − lead time NCC ưu tiên − số ngày đệm này.</summary>
        public int PurchaseOrderLeadBufferDays { get; set; } = 1;
        /// <summary>Spec 5.2 bước 4: chi phí nhân công / suất khi khóa công thức (PROPOSED – BA/PO CONFIRM).</summary>
        public decimal RecipeLaborCostPerServing { get; set; }
        /// <summary>Spec 5.2 bước 4: chi phí chung / suất (PROPOSED – BA/PO CONFIRM).</summary>
        public decimal RecipeOverheadCostPerServing { get; set; }
        /// <summary>Số suất chuẩn của định lượng công thức khi Recipe.StandardOutputQty trống (spec 5.2: 100 suất).</summary>
        public decimal RecipeStandardServings { get; set; } = 100;
        /// <summary>WH2-E15-3 (UAT-FULL-2): nguyên liệu đơn vị đếm (Cái / Hũ / Cốc… – UnitMeasure.DecimalPrecision = 0) có định lượng / suất ngoài [Min; Max] → cảnh báo khi gửi duyệt công thức (vd 100 Hũ / suất do nhập nhầm g). PROPOSED – BA/PO CONFIRM.</summary>
        public decimal RecipeCountUnitPerPortionMin { get; set; } = 0.1m;
        public decimal RecipeCountUnitPerPortionMax { get; set; } = 10m;
        /// <summary>KIT3-E16-1 (UAT-FULL-3): mã đơn vị bao gói (UnitMeasure.Code). Trong công thức nhiều dòng, nguyên liệu đơn vị này &gt; <see cref="RecipePackUnitPerPortionMax"/> / suất
        /// → cảnh báo (vd "Sa tế 100 Lọ / 100 suất" = 1 lọ / suất). Công thức 1 dòng (bán nguyên hộp / hũ) không áp. PROPOSED – BA/PO CONFIRM.</summary>
        public string[] RecipePackUnitCodes { get; set; } = ["LO", "CHAI", "GOI", "HOP", "HU", "BICH", "TUI", "THUNG", "CAN", "BINH", "BAO"]; // mảng: cấu hình thay hẳn danh sách
        /// <summary>MUA-01: đơn vị bao gói trong công thức nhiều dòng &gt; ngưỡng này / suất → cảnh báo ở công thức, bảng thiếu, phiếu mua; gửi / khóa công thức và duyệt phiếu phải ghi lý do. PROPOSED – BA/PO CONFIRM.</summary>
        public decimal RecipePackUnitPerPortionMax { get; set; } = 0.2m;
        /// <summary>KIT4-E08-1 (UAT-FULL-4): đơn vị đo lường (UnitMeasure.Code, không phân biệt hoa thường) → định lượng tối đa / suất trước khi cảnh báo
        /// (vd "Bún tươi 28.000 kg / 100 suất" = 280 kg / suất do số gam bị coi là kg). Đơn vị trong danh sách này không áp luật đơn vị đếm. PROPOSED – BA/PO CONFIRM.</summary>
        public Dictionary<string, decimal> RecipeMeasureUnitPerPortionMax { get; set; } = new(StringComparer.OrdinalIgnoreCase)
        {
            ["KG"] = 1.5m, ["G"] = 1500m, ["LIT"] = 1.5m, ["L"] = 1.5m, ["ML"] = 1500m,
        };
        /// <summary>KIT4-E08-1: định lượng / suất &gt; ngưỡng trên × hệ số này → CHẶN gửi duyệt / khóa / áp dụng công thức (chắc chắn nhầm đơn vị) và cảnh báo ở kế hoạch mua.
        /// Ngưỡng trên: đơn vị đo lường = <see cref="RecipeMeasureUnitPerPortionMax"/>; đơn vị đếm / bao gói = <see cref="RecipeCountUnitPerPortionMax"/>. ≤ 0 → tắt chặn. PROPOSED – BA/PO CONFIRM.</summary>
        public decimal RecipePortionBlockFactor { get; set; } = 3m;
        /// <summary>T13: ca giao mặc định theo loại suất (MealType → Shift.Code), D-19 / BUSINESS_RULES mục 0 (PROPOSED – BA/PO CONFIRM).</summary>
        public Dictionary<string, string> MealTypeDefaultShift { get; set; } = new(StringComparer.OrdinalIgnoreCase)
        {
            ["SANG"] = "SANG_6H", ["TRUA"] = "TRUA", ["TOI"] = "TOI", ["DEM"] = "DEM_23H",
        };
        /// <summary>T14 / D-12: MRP cộng tồn an toàn (InventoryPolicie.SafetyStock, không có thì Ingredient.SafetyStock) vào nhu cầu (PROPOSED – BA/PO CONFIRM).</summary>
        public bool MrpIncludeSafetyStock { get; set; } = true;
        /// <summary>
        /// T14.1 (anh chốt 2026-11-16, GAP-MRP-03): thực đơn có ≥ 2 lựa chọn cho cùng loại suất → số suất chia đều cho các lựa chọn rồi cộng thêm
        /// % dự phòng này cho mỗi lựa chọn (0 = tắt). Thực đơn 1 lựa chọn không cộng.
        /// MENU-SET-4 (D-207 j): **không dùng nữa** – dòng không chọn tính hết vào LC1 menu mặc định. Giữ khóa để cấu hình cũ không lỗi.
        /// </summary>
        public decimal MrpOptionBufferPct { get; set; } = 15m;
        /// <summary>
        /// ORD-OPT-1.6 (D-74 e, anh chốt 2026-11-22): % dự phòng cho dòng đơn ĐÃ đăng ký theo lựa chọn (<c>OrderLine.MenuOptionNo</c>) –
        /// suất món = suất lựa chọn × (1 + % ÷ 100). Mặc định 0 (số khách đăng ký là số thật). Dòng không chọn (→ LC1) cũng theo % này (MENU-SET-4).
        /// </summary>
        public decimal MrpOptionQtyBufferPct { get; set; }
        /// <summary>T15: PO có tổng tiền ≤ ngưỡng này được tự duyệt khi gửi (0 = mọi PO phải duyệt) – PROPOSED – BA/PO CONFIRM (GAP-PUR-03).</summary>
        public decimal PurchaseOrderAutoApproveMaxAmount { get; set; }
        /// <summary>
        /// T15.1 / D-11 (anh chốt 2026-11-16): PO có tổng tiền ≥ ngưỡng này phải do Giám đốc duyệt – quyền Duyệt trên mục menu
        /// <c>#/wf-inbox?type=scm-po-director</c>; dưới ngưỡng duyệt trên <c>#/wf-inbox?type=scm-po</c>. Vẫn duyệt 1 cấp.
        /// </summary>
        public decimal PurchaseOrderDirectorApprovalAmount { get; set; } = 50_000_000m;
        /// <summary>BIZ-2.2 (D-77 – B3, C2): PO lập từ đề nghị mua Đã duyệt tự Đã duyệt khi đúng NCC gợi ý, đơn giá = bảng giá, số ≤ đề nghị, tổng &lt; ngưỡng Giám đốc.</summary>
        public bool PurchaseOrderAutoApproveFromRequest { get; set; }
        /// <summary>PM-1 (D-180 d, anh chốt 2026-12-10): phiếu mua tổng ≤ ngưỡng (&gt; 0, không có dòng giảm) tự duyệt; 0 (mặc định) = mọi phiếu qua người có quyền Duyệt phiếu mua. PROPOSED.</summary>
        public decimal PurchaseSlipAutoApproveMaxAmount { get; set; }
        /// <summary>
        /// SCM4-E08-1 (UAT-FULL-4): cảnh báo dòng phiếu mua bất thường (lập phiếu + hộp duyệt) – đơn giá lệch giá bình quân các lần mua trước (cùng nguyên liệu × đơn vị) ≥ N % (cả tăng lẫn giảm;
        /// 0 = tắt). Lệch lớn thường là giá theo đơn vị khác (kg / hộp) bị nhân với số cái. PROPOSED – BA/PO CONFIRM.
        /// </summary>
        public decimal PurchaseLinePriceDeviationPct { get; set; } = 30m;
        /// <summary>SCM4-E08-1: cảnh báo khi tiền dòng ≥ N lần tiền dòng bình quân các lần mua trước cùng nguyên liệu × đơn vị (0 = tắt). PROPOSED – BA/PO CONFIRM. MUA-01: dòng vượt → duyệt phiếu bắt buộc lý do.</summary>
        public decimal PurchaseLineAmountMultiple { get; set; } = 5m;
        /// <summary>SCM4-E08-1: cảnh báo mọi dòng có tiền dòng ≥ ngưỡng này (đ), kể cả nguyên liệu chưa có lịch sử mua (0 = tắt). PROPOSED – BA/PO CONFIRM.</summary>
        public decimal PurchaseLineAmountWarnMax { get; set; } = 100_000_000m;
        /// <summary>SCM4-E08-1: số ngày lịch sử đơn mua (đã duyệt trở đi, không hủy) dùng làm mốc so giá / tiền dòng.</summary>
        public int PurchaseLineCheckLookbackDays { get; set; } = 90;
        /// <summary>PUR-MERGE-1 (D-152 a): lập PO (tự động / từ đề nghị / màn Chọn NCC) gộp vào PO đang mở chưa gửi NCC cùng NCC + ngày giao; PO đã gửi → "Đơn bổ sung". false = mỗi lần lập 1 PO như cũ.</summary>
        public bool PurchaseOrderMergeBySupplierDay { get; set; } = true;
        /// <summary>UI-6.18 B (D-99): duyệt cấp cuối đề nghị mua → hệ thống tự lập đơn mua (NCC theo quy tắc gợi ý chung).</summary>
        public bool PurchaseAutoCreatePoOnApprove { get; set; }
        /// <summary>UI-6.18 B (D-99): đơn mua tự lập từ đề nghị đã duyệt được tự duyệt khi mọi dòng NCC ưu tiên + giá không cao hơn ước tính + tổng &lt; ngưỡng Giám đốc.</summary>
        public bool PurchaseOrderAutoApproveFromApprovedRequest { get; set; }
        /// <summary>BIZ-2.4 (D-77 – B5, C3): sau chốt đơn theo ngày → tự lập kế hoạch SX, tự duyệt + phát hành (trừ trường hợp phải chờ COO).</summary>
        public bool ProductionAutoReleaseAfterLock { get; set; } = true;
        /// <summary>BIZ-2.5 (D-77 – C4): phát hành lệnh → tự tạo phiếu xuất Nháp theo ca (số = giữ chỗ, lô FEFO).</summary>
        public bool ProductionAutoDraftIssueOnRelease { get; set; } = true;
        /// <summary>ACC-6 (D-131 j): ghi kết quả đóng gói → tự lập phiếu xuất bao bì Nháp theo ca = suất đạt × định mức (công thức món bao bì BB-&lt;buổi&gt;).</summary>
        public bool PackagingIssueAutoDraft { get; set; } = true;
        /// <summary>ACC-6 (D-131 j): job PackagingIssueAutoPost tự ghi sổ phiếu xuất bao bì Nháp sau khi hết ca (kho không sửa / ghi sổ tay).</summary>
        public bool PackagingIssueAutoPost { get; set; } = true;
        /// <summary>BIZ-2.6 (D-77 – C5): QC đầu vào kết luận Đạt / Đạt một phần → tự ghi sổ phiếu nhập (phần đạt).</summary>
        public bool GoodsReceiptAutoPostAfterQc { get; set; } = true;
        /// <summary>BIZ-2.7 (D-77 – C6): mẻ đủ điều kiện (lõi, sản lượng, lưu mẫu, không lỗi trọng yếu) tự Đạt QC.</summary>
        public bool BatchAutoPass { get; set; } = true;
        /// <summary>BIZ-2.8 (D-77 – C7): mẻ Đạt → tự sinh lệnh đóng gói (PackingOrder/GenerateFromBatch).</summary>
        public bool PackingAutoGenerateOnPass { get; set; } = true;
        /// <summary>UI-6.24 (D-105): lệnh SX chuyển Hoàn thành (mẻ cuối đóng gói / loại) → hệ thống tự Đóng (chênh lệch tiêu hao, giá thành thực tế, giải phóng giữ chỗ dư). Tắt → đóng tay.</summary>
        public bool ProductionAutoCloseOrder { get; set; } = true;
        /// <summary>UI-6.49 (3) (QĐ-26): job đóng lệnh 22:00 tự ghi Nấu dư = suất đạt − đã chia − hỏng / loại − nấu dư đã ghi (mẻ có kết quả đóng gói). false = ghi tay như cũ (đường lùi – bỏ cờ sau UAT).</summary>
        public bool ProductionAutoRecordOverProduction { get; set; } = true;
        /// <summary>UI-6.25 (D-106): mẻ quá giờ bắt đầu kế hoạch N phút mà chưa nấu → trễ (tô đỏ, khối Cần làm ngay).</summary>
        public int BatchLateStartMinutes { get; set; } = 10;
        /// <summary>UI-6.25 (D-106): mẻ Chờ QC quá N phút → cần QA xem.</summary>
        public int BatchQcWaitWarnMinutes { get; set; } = 20;
        /// <summary>UI-6.24 (D-105): giờ job cuối ngày đóng lệnh Hoàn thành còn sót + gửi 1 tin chênh lệch tiêu hao vượt ngưỡng của ngày (HH:mm, giờ VN).</summary>
        public string ProductionAutoCloseTime { get; set; } = "22:00";
        /// <summary>UI-6.31 (D-112): khu đo tay phải có ≥ 1 lần đo mỗi ca – quá N phút đầu ca chưa đo → "đến giờ chưa đo" + tin bot.</summary>
        public int TemperatureManualDueMinutes { get; set; } = 60;
        /// <summary>FIX-E2E-1.4 (#44): khu ngoài ngưỡng đã ghi khắc phục → "chờ đo lại" tới khi có lần đo trong ngưỡng; nhắc đo lại sau N phút. PROPOSED – BA/PO CONFIRM.</summary>
        public int TemperatureRecheckMinutes { get; set; } = 30;
        /// <summary>UI-6.31: cảm biến (Iot:Devices) quá N phút không gửi số đo → "mất tín hiệu" (khu cần đo tay) + tin bot.</summary>
        public int IotSilenceMinutes { get; set; } = 30;
        /// <summary>UI-6.33 (D-114): mã bộ kiểm tra hệ thống thêm (ngoài mã có giờ hạn, VS-KHAY, công đoạn, lưu mẫu) – không đổi mã / ngừng / xóa.</summary>
        public string[] SystemChecklistCodes { get; set; } = ["QA_FG"];
        /// <summary>UI-6.34 (D-115): cho lập tay lệnh đóng gói (mặc định tắt – hệ thống tự sinh theo mẻ).</summary>
        public bool PackingManualCreate { get; set; }
        /// <summary>UI-6.34: tự lập chuyến theo khu vực cho ngày giao sau khi chốt đơn.</summary>
        public bool DeliveryAutoPlanAfterLock { get; set; } = true;
        /// <summary>
        /// GV-3 (GAP-GV-03 – anh chốt 22/12): Vehicle.Capacity là tải trọng KG → số kg trung bình của 1 suất (kể cả khay / hộp) để quy ra số suất chở được.
        /// 0 = coi Capacity là số suất như trước (chưa có số thật). PROPOSED – BA/PO CONFIRM (anh cho số thật).
        /// </summary>
        public decimal DeliveryKgPerMeal { get; set; }
        /// <summary>UI-6.34: còn N phút tới giờ xuất bến mà chuyến chưa đủ thực đơn → cảnh báo điều phối.</summary>
        public int DispatchShortWarnMinutes { get; set; } = 30;
        /// <summary>UI-6.35 (D-116): còn N phút tới cuối khung nhận mà chưa giao → bot "sắp trễ".</summary>
        public int DeliveryLateWarnMinutes { get; set; } = 15;
        /// <summary>UI-6.35: phiếu Chờ thu hồi quá N ngày → "quá hạn thu" + tin gộp / ngày.</summary>
        public int ContainerReturnDueDays { get; set; } = 3;
        /// <summary>UI-6.35: cho ghi tay sổ bao bì loại Giao cho khách / Khách trả (mặc định tắt – tự ghi khi bàn giao, thu hồi).</summary>
        public bool PackagingManualOutIn { get; set; }

        /// <summary>UI-6.36 (D-117 e): true = cho đổi Trạng thái nhân viên qua Employee/Update như cũ (mặc định false – chỉ qua Resign / SetStatus).</summary>
        public bool EmployeeStatusViaUpdate { get; set; }

        /// <summary>UI-6.42 (D-123): tài khoản không đăng nhập ≥ N ngày → cảnh báo "lâu không đăng nhập" (Account:InactiveWarnDays).</summary>
        public int AccountInactiveWarnDays { get; set; } = 60;
        /// <summary>BIZ-2.9 (D-77 – C8): đơn Đã giao → tự tạo đối soát (suất phục vụ = suất khách nhận).</summary>
        public bool ReconciliationAutoCreate { get; set; } = true;
        /// <summary>BIZ-2.9: đối soát Khớp, không phản ánh mở, quá số giờ này → tự chốt (0 = tắt).</summary>
        public int ReconciliationAutoCloseHours { get; set; } = 24;
        /// <summary>UI-6.8 (D-86 c): số phút sau bàn giao bot hỏi người nhận ở điểm phát "Đã phục vụ đủ" (0 = tắt).</summary>
        public int ReconcilePromptMinutes { get; set; } = 120;
        /// <summary>BIZ-2.9 (C9): chốt đối soát → tự tính giá vốn suất (MealCost/Calculate).</summary>
        public bool MealCostAutoOnReconcileClose { get; set; } = true;
        /// <summary>BIZ-3.4 (D-77 – C12): thứ chạy job nhắc thực đơn chung tuần sau (0 = Chủ nhật … 3 = thứ Tư).</summary>
        public int MenuReminderWeekday { get; set; } = 3;
        /// <summary>BIZ-3.4: thứ chạy job nhắc khách chưa đăng ký suất tuần sau (5 = thứ Sáu).</summary>
        public int OrderWeekReminderWeekday { get; set; } = 5;
        /// <summary>BIZ-3.3 (D-77 – C10): lưu bảng giá NCC → tự tính lại giá thành chuẩn món dùng nguyên liệu + cảnh báo FC % thực đơn.</summary>
        public bool StandardCostAutoOnSupplierPrice { get; set; } = true;
        /// <summary>BIZ-3.2 (D-77 – A7): VAT bán hàng % trên bảng kê thanh toán.</summary>
        public decimal SalesVatPct { get; set; } = 8m;
        /// <summary>UI-6.9 (D-87): ⚠ khi tiền suất ăn tháng này lệch quá % này so tháng trước.</summary>
        public decimal BillingMonthDeviationPct { get; set; } = 20m;
        /// <summary>UI-6.11 (D-89 b): chu kỳ thực đơn (tuần) – tự lập nháp tuần N = nhân bản tuần N − chu kỳ.</summary>
        public int MenuCycleWeeks { get; set; } = 4;
        /// <summary>UI-6.11 (D-89 d): gợi ý món ưu tiên món chưa dùng trong số ngày này.</summary>
        public int MenuNoRepeatDays { get; set; } = 14;
        /// <summary>UI-6.9: ngày trong tháng bot báo bảng kê tháng trước (1 = ngày 1).</summary>
        public int BillingMonthNoticeDay { get; set; } = 1;
        /// <summary>ACC-UI-1 (D-204 h, D-131 f): khách chưa xác nhận bảng kê sau N ngày kể từ lúc gửi (gửi email hoặc "đã gửi tay") → job BillingConfirmReminder nhắc Kế toán nhắc khách (0 = tắt).</summary>
        public int BillingRemindAfterDays { get; set; } = 3;
        /// <summary>BIZ-3.2: phí / khay thất thoát vượt ngưỡng theo loại khay – CŨ: từ PKG-FEE phí đặt ở danh mục Loại hộp / khay (bảng PackagingType); mục này chỉ dùng cho loại không có trong danh mục.</summary>
        public Dictionary<string, decimal> ContainerLossFee { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>T15 (anh chốt 2026-11-16): được nhận vượt số đặt tối đa bao nhiêu % mỗi dòng PO (GAP-PUR-04).</summary>
        public decimal GoodsReceiptOverReceivePct { get; set; } = 10m;
        /// <summary>
        /// T15.1 (anh chốt 2026-11-16, thay <c>ReceivingTempMaxC</c> của T15): nhiệt độ nhận hàng theo Ingredient.StorageType, 3 vùng –
        /// ≤ AcceptMax: nhận; ≤ ConditionalMax: nhận có điều kiện (bắt buộc lý do, lô "ưu tiên dùng trước", sự cố NCC; FROZEN còn phải xác nhận
        /// "không có dấu hiệu rã đông"); &gt; ConditionalMax: loại (chỉ KHONG_DAT). Kiểu bảo quản không có trong bảng (DRY / AMBIENT) → không kiểm.
        /// </summary>
        /// <summary>LOT-TAG-1 (D-152 c, d): tem QR theo lô – khổ tem máy in nhiệt, cỡ QR, địa chỉ web trong link QR.</summary>
        public LotLabelOptions LotLabel { get; set; } = new();
        public Dictionary<string, ReceivingTempRule> ReceivingTemp { get; set; } = new(StringComparer.OrdinalIgnoreCase)
        {
            ["CHILLED"] = new ReceivingTempRule { AcceptMax = 5m, ConditionalMax = 8m },
            ["FROZEN"] = new ReceivingTempRule { AcceptMax = -18m, ConditionalMax = -15m, RequireNoThawConfirmation = true },
        };
        /// <summary>T15: hạn xử lý sự cố NCC (SupplierIssue.DueAt) = lúc ghi sổ + số ngày này – PROPOSED (spec 9.1: +2 ngày).</summary>
        public int SupplierIssueDueDays { get; set; } = 2;
        /// <summary>
        /// SCB-1.3 (D-163 c #6): kho nhận mặc định theo kiểu bảo quản nguyên liệu (FROZEN / CHILLED / DRY / AMBIENT → mã kho <c>Warehouse.Code</c>). Trống / mã không còn
        /// → tự đoán: FROZEN = kho lạnh tên có "đông", CHILLED = kho lạnh tên có "mát" / "lạnh", còn lại = kho nguyên liệu (RAW). Kho vẫn sửa được từng dòng trên form nhận.
        /// </summary>
        public Dictionary<string, string> ReceivingWarehouseByStorage { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>T15.1 (anh chốt 2026-11-16, phương án A – không lưu DB, GAP-PUR-09): % VAT in trên Đơn đặt hàng NCC và trả trong PurchaseOrder/GetDetail.</summary>
        public PurchaseVatOptions PurchaseVat { get; set; } = new();
        /// <summary>
        /// T17.1 (anh chốt 2026-11-16 – Pilot 4 ca / ngày, phát hành tách theo ca của đơn): chỉ còn là ca (Shift.Code) cho dòng đơn chưa gán ca
        /// và món không có trong đơn khi chia kế hoạch theo ca (GAP-PRD-01).
        /// </summary>
        public string ProductionDefaultShiftCode { get; set; } = "TRUA";
        /// <summary>T17: số phút chia suất / đóng gói trước giờ xuất bếp – mẻ cuối của mỗi món phải nấu xong trước (giờ xuất bếp − số phút này). PROPOSED (GAP-PRD-07).</summary>
        public int ProductionPackingMinutes { get; set; } = 30;
        /// <summary>T17: số phút mỗi mẻ khi dây chuyền chưa có MinutesPerBatch (hoặc không chọn dây chuyền). PROPOSED (GAP-PRD-07).</summary>
        public int ProductionDefaultMinutesPerBatch { get; set; } = 60;
        /// <summary>
        /// T17: bắt buộc lưu mẫu (SAMPLE_RETAINED) trước khi mẻ đạt QC. Anh chốt 2026-11-16: lưu mẫu bắt buộc TRƯỚC KHI GIAO, không phải trước khi đạt QC →
        /// mặc định false (đạt QC chỉ cảnh báo khi chưa lưu mẫu); chặn ở T19 <c>DeliveryRoute/Dispatch</c>.
        /// </summary>
        public bool ProductionRequireSampleBeforeRelease { get; set; }
        /// <summary>FIX-E2E-1.4 (#19): mã dây chuyền của món "Chuẩn bị" (trái cây / sữa / đồ đóng gói) – nhóm món gắn dây chuyền này: không đo lõi, không lưu mẫu. PROPOSED – BA/PO CONFIRM.</summary>
        public List<string> PrepProductionLineCodes { get; set; } = [];
        /// <summary>T19: chặn xuất chuyến khi mẻ của ngày / ca chưa đóng gói xong (còn mẻ chưa Đã đóng gói / Không đạt) – PROPOSED – BA/PO CONFIRM (GAP-DLV-03).</summary>
        public bool DeliveryRequirePackedBatches { get; set; } = true;
        /// <summary>T19: chặn xuất chuyến khi có mẻ (đã đóng gói) của ngày / ca chưa lưu mẫu SAMPLE_RETAINED – anh chốt 2026-11-16.</summary>
        public bool DeliveryRequireSampleRetained { get; set; } = true;
        /// <summary>T19: cơ sở tính tiền khi đối soát: ORDERED / DELIVERED / ACCEPTED / SERVED – PROPOSED (spec 6.7: TotalAmount × suất nhận ÷ suất đặt; GAP-DLV-05).</summary>
        /// <summary>BIZ-1.4 (D-77 d): mặc định RECEIVED = suất khách ký nhận − suất lỗi Delicare. Hợp đồng chưa có cột lưu kiểu riêng (GAP-BIZ-01) → dùng chung giá trị này.</summary>
        public string ReconciliationBillingBasis { get; set; } = "RECEIVED";
        /// <summary>T19: đóng đối soát có |chênh lệch| % lớn hơn ngưỡng này phải ghi chú (spec 6.7, GAP-F-11 tạm 1%) – PROPOSED.</summary>
        public decimal ReconciliationVarianceRemarkPct { get; set; } = 1.0m;
        /// <summary>T19: bàn giao có suất bị từ chối → tự tạo phản ánh PA- (SourceChannel POD, SHORTAGE) – spec 10.3, PROPOSED.</summary>
        public bool DeliveryAutoComplaintOnRejected { get; set; } = true;
        /// <summary>
        /// BE2.1 (spec 10.2 load / dispatch): xuất phát chỉ từ chuyến Đang xếp (Loading) và mọi đơn giao của chuyến đã có dòng xếp hàng Loaded
        /// (<c>DeliveryRoute/Load</c>). false = cho xuất phát thẳng từ Kế hoạch như T19. PROPOSED – BA/PO CONFIRM.
        /// </summary>
        public bool DeliveryRequireLoading { get; set; } = true;
        /// <summary>BE2.2 (spec 6.6 confirm): |đặt − dự báo| / dự báo × 100 vượt ngưỡng này → cảnh báo + ghi nhận vào đơn (không chặn). PROPOSED – BA/PO CONFIRM.</summary>
        public decimal ForecastVariancePctWarning { get; set; } = 10.0m;
        /// <summary>BE2.2: số ngày tối đa của ma trận / công bố dự báo trong 1 lần gọi.</summary>
        public int ForecastMaxDays { get; set; } = 62;
        /// <summary>FC-1.1 (D-76): số tuần nhìn lại khi tính dự báo gợi ý (trung bình suất thực nhận cùng thứ).</summary>
        public int ForecastLookbackWeeks { get; set; } = 4;
        /// <summary>DKT-1.1 (D-169 a, c): 22:00 hằng đêm tự lưu số gợi ý (số đơn cùng thứ tuần gần nhất) – tắt → không tạo gợi ý.</summary>
        public bool ForecastAutoSuggest { get; set; } = true;
        /// <summary>DKT-1.1: số ngày tới được tạo gợi ý mỗi đêm.</summary>
        public int ForecastSuggestAheadDays { get; set; } = 14;
        /// <summary>DKT-1.3 (D-169 f): 20:00 Thứ 6 (job chốt tuần) – dòng đã gửi khách, khách chưa trả lời → hệ thống tự xác nhận theo số đã gửi.</summary>
        public bool OrderWeekAutoConfirm { get; set; } = true;
        /// <summary>FC-1.1: số ngày tối đa của 1 lần tạo dự báo gợi ý.</summary>
        public int ForecastSuggestMaxDays { get; set; } = 14;

        // ------------------------------------------------------------ BE2.3 – duyệt nhiều cấp (PROPOSED – BA/PO CONFIRM, D-52)
        /// <summary>
        /// BE2.3 (spec 2.3 "cấu hình mẫu quy trình trong file cấu hình", GAP-F-08): BusinessType → danh sách mục quyền duyệt theo thứ tự bước
        /// (mỗi phần tử = screen-id của mục <c>#/wf-inbox?type=&lt;id&gt;</c>). Có khóa → thay quy trình mặc định của handler (vd. CONTRACT 2 cấp).
        /// Để trống = mặc định của handler (PURCHASE_REQUEST 2 cấp D-46, STOCK_COUNT 2 cấp spec 2.3, PO theo ngưỡng D-11, còn lại 1 cấp).
        /// </summary>
        public Dictionary<string, string[]> ApprovalSteps { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>BE2.3: hạn xử lý mỗi bước duyệt (giờ, tính từ lúc bước được giao). 0 = không có hạn. Quá hạn chỉ là cờ (D-45: không job).</summary>
        public int ApprovalStepDueHours { get; set; } = 48;
        /// <summary>BE2.3: hạn riêng theo BusinessType (giờ) – ghi đè <see cref="ApprovalStepDueHours"/>.</summary>
        public Dictionary<string, int> ApprovalStepDueHoursByType { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>FIX-E2E-1.2 (D-163 b – N1): hạn duyệt theo mốc nghiệp vụ của từng loại; quá mốc → Hết hạn tự động (job), báo người gửi.</summary>
        public ApprovalMilestoneOptions ApprovalMilestone { get; set; } = new();
        /// <summary>BE2.3: true = bước đã quá hạn không duyệt / từ chối được nữa (người gửi hủy rồi gửi lại). Mặc định false = chỉ gắn cờ quá hạn.</summary>
        public bool ApprovalBlockOverdueDecision { get; set; }
        /// <summary>BE2.3: duyệt nhiều cấp – một người không quyết định 2 bước của cùng yêu cầu (quản trị viên được miễn).</summary>
        public bool ApprovalRequireDistinctApprovers { get; set; } = true;
        /// <summary>
        /// MENU-5.3 (D-79 a5, thay D-52 d): true = người gửi (<c>ApprovalRequest.RequestedBy</c>) không thấy / không duyệt được BẤT KỲ cấp nào của yêu cầu mình
        /// (hộp duyệt, Decide, bot); quản trị viên được miễn. Hủy yêu cầu của mình vẫn được.
        /// </summary>
        public bool ApprovalBlockSelfApproval { get; set; } = true;
        /// <summary>
        /// ROLE-MULTI-1.2 (D-163 k): quản trị viên có được tự duyệt / tự kết luận chứng từ do chính mình lập / nhận không. Mặc định false (production chặn cả quản trị viên);
        /// appsettings.Development true (dev / thử nghiệm) – khi được phép vẫn ghi nhật ký (Serilog cảnh báo "ADMIN_SELF_APPROVE").
        /// </summary>
        public bool ApprovalAdminSelfApproveAllowed { get; set; }
        /// <summary>
        /// ACC-SELF-1 (anh chốt 19/12): loại yêu cầu quản trị viên được tự duyệt dù <see cref="ApprovalAdminSelfApproveAllowed"/> = false – mặc định 3 loại tài khoản
        /// (cấp mới / đổi nhóm / mở lại: admin tự tạo tài khoản và tự duyệt). Các loại khác vẫn tách người lập – người duyệt.
        /// </summary>
        public string[] ApprovalAdminSelfApproveTypes { get; set; } = [Helper.AccountLifecycleCodes.CreateBusinessType, Helper.AccountLifecycleCodes.GroupBusinessType, Helper.AccountLifecycleCodes.ReopenBusinessType];
        /// <summary>ROLE-MULTI-1.3 (D-163 k): cặp vai trò xung đột theo UserGroup.Code ("OPS-WH+QA").</summary>
        public RoleRulesOptions Roles { get; set; } = new();
        /// <summary>
        /// HR-ACC-1.6 (D-82 f, g): nhóm quyền gợi ý theo chức danh – mã chức danh (Position.Code) → tên nhóm quyền (UserGroup.Name, vd. "OPS-KIT"; nhiều nhóm cách nhau bằng dấu phẩy).
        /// Mặc định rỗng – IT điền (ví dụ ở appsettings.Development.json.example). Dùng cho yêu cầu "Cấp tài khoản" / "Đổi nhóm quyền"; IT vẫn đổi được trước khi duyệt.
        /// </summary>
        public Dictionary<string, string> PositionDefaultGroups { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>APR-1.2 (D-81 f): cảnh báo PO khi giá dòng cao hơn lần mua trước cùng NCC ≥ N %.</summary>
        public decimal ApprovalFlagPricePct { get; set; } = 10m;
        /// <summary>UI-6.18 C / UI-6.19 (D-99, D-100): NCC "đúng hẹn" khi tỉ lệ phiếu nhập không trễ ngày giao dự kiến của PO ≥ ngưỡng này (90 ngày gần nhất).</summary>
        public decimal SupplierOnTimeMinPct { get; set; } = 90m;
        public int SupplierOnTimeLookbackDays { get; set; } = 90;
        /// <summary>APR-1.2 (D-81 f): cảnh báo kiểm kê khi dòng lệch &gt; N %.</summary>
        public decimal ApprovalFlagStockCountLinePct { get; set; } = 5m;
        /// <summary>APR-1.2 (D-81 f): cảnh báo khi người gửi bị từ chối loại này ≥ N lần trong <see cref="ApprovalFlagRejectDays"/> ngày.</summary>
        public int ApprovalFlagRejectCount { get; set; } = 2;
        public int ApprovalFlagRejectDays { get; set; } = 30;
        /// <summary>APR-1.3 (D-81 d) – KHÔNG CÒN DÙNG từ APR-UI-2.3 (D-145 d: duyệt hàng loạt mọi loại); giữ để cấu hình cũ không lỗi.</summary>
        public string[] ApprovalBulkTypes { get; set; } = ["LEAVE_REQUEST", "SHIFT_SWAP"];
        /// <summary>APR-1.3: "Hết hạn trong N giờ" (thẻ chỉ số, nhãn sắp hết hạn).</summary>
        public int ApprovalDueSoonHours { get; set; } = 8;
        /// <summary>APR-1.3 (D-81 h): mỗi yêu cầu nhắc qua bot tối đa 1 lần / N giờ.</summary>
        public int ApprovalRemindHours { get; set; } = 4;
        /// <summary>
        /// BE2.3 (PO nhiều cấp theo ngưỡng): true = PO ≥ <see cref="PurchaseOrderDirectorApprovalAmount"/> duyệt 2 cấp (<c>scm-po</c> → <c>scm-po-director</c>).
        /// Mặc định false = 1 cấp Giám đốc như D-11 (anh chốt 2026-11-16).
        /// </summary>
        public bool PurchaseOrderDirectorTwoLevel { get; set; }
        /// <summary>BE2.3 (spec 7.6 adjust, GAP-F-04): điều chỉnh tồn tay phải duyệt STOCK_ADJUSTMENT trước khi ghi sổ. false = ghi ngay như T16.</summary>
        public bool StockAdjustmentRequireApproval { get; set; } = true;

        // ------------------------------------------------------------ BE2.4 – kho & sản xuất mở rộng (PROPOSED – BA/PO CONFIRM, D-53)
        /// <summary>BE2.4 (spec 8.1 release bước 4, Catalog 126): phát hành kế hoạch thì giữ chỗ nguyên liệu (MaterialReservation) cho lệnh SX mới. false = không giữ chỗ (như T17).</summary>
        public bool ProductionReserveOnRelease { get; set; } = true;
        /// <summary>BE2.4 (spec 7.1 bước 5): MRP trừ hàng sắp về từ PO Đã duyệt / Đã gửi / Nhận một phần có ngày giao dự kiến ≤ ngày sản xuất (trừ phần đã nhận).</summary>
        public bool MrpIncludeIncomingPurchaseOrders { get; set; } = true;
        /// <summary>
        /// BE2.4 (T17 công đoạn theo tổ): true = mọi mẻ bắt buộc đi qua công đoạn (Sơ chế → Nấu → Chia suất) – nấu xong cần công đoạn Nấu xong, đóng gói cần Chia suất xong.
        /// Mặc định false = chỉ kiểm khi mẻ đã bắt đầu ghi công đoạn (mẻ không ghi công đoạn chạy như T17).
        /// </summary>
        public bool ProductionRequireStages { get; set; }
        /// <summary>BE2.4: tổ mặc định của từng công đoạn (ItemCode mục checklist PRD_STAGE → OrganizationUnit.Code loại TEAM, ORG_STRUCTURE.md).</summary>
        public Dictionary<string, string> ProductionStageTeams { get; set; } = new(StringComparer.OrdinalIgnoreCase)
        {
            ["SO_CHE"] = "OPS-KIT-PREP", ["NAU"] = "OPS-KIT-COOK", ["COM_CANH"] = "OPS-KIT-RICE", ["CHIA_SUAT"] = "OPS-KIT-PORT",
        };
        /// <summary>
        /// BE2.4 (spec 8.5: LaborCost = giờ công × đơn giá, chưa có bảng lương): đơn giá 1 giờ công (VND). &gt; 0 và mẻ có ghi công đoạn → nhân công = Σ giờ công đoạn × số người × đơn giá;
        /// còn lại nhân công = số phần nấu được × <see cref="RecipeLaborCostPerServing"/>.
        /// </summary>
        public decimal ProductionLaborCostPerHour { get; set; }
        /// <summary>BE2.4 (spec 7.9): |chênh lệch tiêu hao| % vượt ngưỡng này → đánh dấu <c>isOverThreshold</c> (không chặn đóng lệnh).</summary>
        public decimal ConsumptionVariancePctWarning { get; set; } = 5.0m;

        // ------------------------------------------------------------ BE2.5 – ATTP, vệ sinh, hộp / khay (PROPOSED – BA/PO CONFIRM, D-54)
        /// <summary>
        /// BE2.5 (spec 9.2): tiêu chí trọng yếu (IsCritical) KHÔNG ĐẠT gắn mẻ → giữ mẻ: Đạt → Chờ QC (QcStatus HOLD), mẻ đang nấu / chờ QC → HOLD;
        /// mẻ bị chặn đạt QC / đóng gói / xuất chuyến tới khi tiêu chí đó được kiểm lại ĐẠT. false = chỉ cảnh báo.
        /// </summary>
        public bool FoodSafetyCriticalFailHoldsBatch { get; set; } = true;
        /// <summary>BE2.5 (spec 9.4): mã bộ checklist vệ sinh khay / hộp 6 bước (seed <c>DB/seed/FoodSafetyQa_seed.sql</c>).</summary>
        public string CleaningChecklistCode { get; set; } = "VS-KHAY";
        /// <summary>BE2.5: bước vệ sinh phải ghi hóa chất đã dùng khi ĐẠT (ItemCode của checklist vệ sinh).</summary>
        public string[] CleaningChemicalRequiredItems { get; set; } = ["KHU_KHUAN"];
        /// <summary>BE2.5 (spec 10.4 inspect "khay dùng được → tự tạo CleaningBatche"): kiểm tra thu hồi xong tự lập mẻ vệ sinh VS- cho số khay dùng được.</summary>
        public bool CleaningAutoCreateOnInspect { get; set; } = true;
        /// <summary>
        /// BE2.5 (spec 10.3 pod "Ghi PackagingLedger OUT nếu đóng khay"): bàn giao không gửi số khay → tự ghi OUT = suất khách nhận × <see cref="PackagingUnitsPerMeal"/>,
        /// loại = loại bao bì của kết quả đóng gói của đơn, không có thì <see cref="PackagingDefaultType"/>. false = chỉ ghi khi bàn giao gửi số khay.
        /// </summary>
        public bool PackagingOutOnDelivery { get; set; } = true;
        public string PackagingDefaultType { get; set; } = "KHAY";
        public decimal PackagingUnitsPerMeal { get; set; } = 1m;
        /// <summary>
        /// GH-2b (D-198, chốt theo ủy quyền 16/12/2026): số khay / hộp mỗi suất theo loại (mã danh mục PackagingType) – khay inox, hộp giữ nhiệt cá nhân 1 / suất;
        /// thùng giữ nhiệt chở chung nhiều suất (0,02 = 1 thùng / 50 suất). Loại không có ở đây → <see cref="PackagingUnitsPerMeal"/>. Dùng cho: điền sẵn số khay khi bàn giao,
        /// ghi sổ bao bì OUT tự động, "cần ngày mai" ở Khay tại bếp. Tài xế luôn sửa được theo số thực để lại.
        /// </summary>
        public Dictionary<string, decimal> PackagingUnitsPerMealByType { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>T15.1: ngưỡng nhiệt độ nhận hàng của 1 kiểu bảo quản (°C).</summary>
    public sealed class ReceivingTempRule
    {
        /// <summary>Nhiệt độ ≤ ngưỡng này → nhận bình thường.</summary>
        public decimal AcceptMax { get; set; }
        /// <summary>AcceptMax &lt; nhiệt độ ≤ ngưỡng này → nhận có điều kiện; lớn hơn → loại (chỉ KHONG_DAT).</summary>
        public decimal ConditionalMax { get; set; }
        /// <summary>Nhận có điều kiện phải kèm xác nhận "không có dấu hiệu rã đông" (FROZEN).</summary>
        public bool RequireNoThawConfirmation { get; set; }
    }

    /// <summary>
    /// T15.1: VAT mua hàng – % mặc định và % theo mã nhóm nguyên liệu (<c>IngredientCategorie.Code</c>; không khớp thì xét nhóm cha).
    /// Chỉ tính khi đọc / in, không lưu (GAP-PUR-09).
    /// </summary>
    public sealed class PurchaseVatOptions
    {
        public decimal DefaultPct { get; set; } = 8m;
        public Dictionary<string, decimal> ByIngredientCategoryCode { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// LOT-TAG-1 (D-152 c, d): tem lô in máy in nhiệt – mặc định 50 × 30 mm, QR ≥ 15 mm, đen trắng (màu chỉ ở viền vùng bảo quản).
    /// <see cref="BaseUrl"/> trống → dùng địa chỉ web người in đang mở (gửi kèm từ trình duyệt). Link QR = <c>&lt;BaseUrl&gt;/l/&lt;mã lô&gt;</c>.
    /// </summary>
    public sealed class LotLabelOptions
    {
        public double WidthMm { get; set; } = 50;
        public double HeightMm { get; set; } = 30;
        public double QrMm { get; set; } = 17;
        public string? BaseUrl { get; set; }
        /// <summary>Tối đa số tem một lần in (chống in nhầm hàng nghìn tem).</summary>
        public int MaxLabels { get; set; } = 500;
    }

    /// <summary>D-162 a: OFF = như cũ · MEASURE = phiếu sơ chế chỉ ghi số (không đổi tồn) · FULL = xuất thô / nhập đã sơ chế (D-161 c).</summary>
    /// <summary>GH-1 (D-194 gói 3): cấu hình giao hàng theo ca.</summary>
    public sealed class DeliveryRulesOptions
    {
        /// <summary>GH-1.1 ④: giờ giao dự kiến của điểm = giờ bắt đầu ca − số phút này (khi khung giờ nhận của điểm không nằm trong ca). PROPOSED – BA/PO CONFIRM.</summary>
        public int ArriveBeforeShiftMinutes { get; set; } = 30;
        /// <summary>DRV-TRACK-1 (PROPOSED – BA/PO CONFIRM): máy tài xế tự gửi vị trí – hai lần ghi liền nhau của một chuyến cách nhau tối thiểu bấy nhiêu giây (gửi dày hơn thì bỏ qua).</summary>
        public int TrackMinSeconds { get; set; } = 60;
        /// <summary>DRV-TRACK-1: hai vị trí cách nhau dưới số mét này coi là xe đứng yên – không cộng vào quãng đường.</summary>
        public decimal TrackMinMoveMeters { get; set; } = 30m;
        /// <summary>DRV-TRACK-1: đoạn có tốc độ suy ra vượt ngưỡng này (km/h) là định vị lệch – không cộng vào quãng đường.</summary>
        public double TrackMaxSpeedKmh { get; set; } = 120;
        /// <summary>DRV-TRACK-1: hai lần ghi liền nhau cách quá số phút này = đứt quãng (tài xế tắt màn hình / mất mạng).</summary>
        public int TrackGapMinutes { get; set; } = 10;
        /// <summary>DRV-KM-1 (GAP-FUEL-01, PROPOSED – BA/PO CONFIRM): định mức nhiên liệu mặc định, lít / 100 km. 0 = chưa đặt (báo cáo chỉ có km).</summary>
        public decimal FuelLitersPer100Km { get; set; }
        /// <summary>DRV-KM-1: định mức riêng theo loại xe (khóa = Vehicle.VehicleType, không phân biệt hoa thường) – ưu tiên hơn định mức mặc định.</summary>
        public Dictionary<string, decimal> FuelLitersPer100KmByType { get; set; } = [];
        /// <summary>DRV-KM-1: giá nhiên liệu, đồng / lít. 0 = chưa đặt (báo cáo có lít, không có tiền).</summary>
        public decimal FuelPricePerLiter { get; set; }
    }

    /// <summary>XK-1 (D-195 d): phiếu xuất kho bổ sung / khác.</summary>
    public sealed class IssueRulesOptions
    {
        /// <summary>
        /// XK-1 (D-195 d): số xuất (ca + bổ sung) của mẻ vượt định mức mẻ × (1 + % này) → vẫn xuất được nhưng bắt lý do, ghi "Vượt định mức" để Trưởng kho / COO hậu kiểm.
        /// PROPOSED – BA/PO CONFIRM (mặc định 5).
        /// </summary>
        public decimal ExtraWarnPercent { get; set; } = 5m;
        /// <summary>LOTX-1 (D-197 c): hàng khô – quét lô có hạn muộn hơn lô cũ nhất còn khả dụng QUÁ số ngày này mới hỏi lý do lệch FEFO (mặc định 30).</summary>
        public int FefoToleranceDaysDry { get; set; } = 30;
        /// <summary>LOTX-1 (D-197 c): hàng tươi / sơ chế / mát / đông – chênh hạn TỪ số ngày này trở lên thì hỏi lý do lệch FEFO (mặc định 1).</summary>
        public int FefoToleranceDaysFresh { get; set; } = 1;
        /// <summary>LOTX-1 (D-197 e): hàng tươi / sơ chế / mát / đông bắt quét lô trước Ghi sổ – dòng chưa quét tách sang phiếu Nháp, phần còn lại vẫn ghi. Hàng khô không quét → trừ FEFO tự động.</summary>
        public bool RequireScanFresh { get; set; } = true;
        /// <summary>XNK-1 (D-218 c, f): hàng vào tồn (nhận hàng khô, nhập kho sau sơ chế) / tăng suất → phần còn thiếu của ca tự giữ chỗ + tự thêm vào phiếu xuất ca Nháp (đã ghi sổ → phiếu Nháp mới). Tắt = như cũ (D-77 C4).</summary>
        public bool ShiftAutoTopUp { get; set; } = true;
        /// <summary>XNK-1.8 (D-218 c): số ngày tới (tính từ hôm nay) mà hàng vào tồn / chạy bù màn Xuất cho bếp còn tự giữ chỗ + tự thêm vào phiếu ca – mặc định 1 = hôm nay + ngày mai (như XNK-1.1).
        /// Ngưỡng nghiệp vụ đọc từ cấu hình (CLAUDE.md §3.3). PROPOSED – BA/PO CONFIRM. Môi trường đóng vai (UAT) đặt lớn để thử ngày ăn ở xa.</summary>
        public int ShiftTopUpDaysAhead { get; set; } = 1;
        /// <summary>XNK-1 (D-218 h): bếp nhận lệch quá <c>Prep:KitchenReceiveTolerancePercent</c> → báo các nhóm này xử lý (Kho xuất sai / Hao hụt). Mặc định Nhân viên kho + Quản lý kho.</summary>
        public string[] KitchenDiffAlertGroups { get; set; } = ["OPS-WH", "OPS-SCM-HEAD"];
    }

    public sealed class PrepRulesOptions
    {
        public const string Off = "OFF", Measure = "MEASURE", Full = "FULL";
        public string Mode { get; set; } = Off;
        /// <summary>
        /// KHO-6 (D-192 a, e): ngày bắt đầu chạy FULL – chỉ lô mã thô cần sơ chế nhận TỪ ngày này là "Đang nhập – sơ chế"; lô nhận trước đó (chế độ OFF / MEASURE,
        /// đã vào kho thô) giữ là tồn thô xuất được – không chuyển ngược. Trống = mọi lô (như KHO-3).
        /// </summary>
        public DateTime? FullSince { get; set; }
        /// <summary>D-162 g: bếp xác nhận kg nhận (+ kg sau rã đông hàng đông lạnh) từ phiếu xuất cho mẻ – điểm cân D.</summary>
        public bool KitchenReceiveWeigh { get; set; }
        /// <summary>
        /// KHO-FIX-2.8 (D-222 f): Cân sau sơ chế + Nhập kho có ô quét tem hàng nhận (rổ sơ chế có tem). Mặc định <c>false</c> – chọn tay là chính, không hiện ô quét,
        /// không nhắc tem. Bật khi kho dán tem lên rổ sơ chế; vẫn giữ chọn tay. Không đổi luật: hàng lệch hao hụt vẫn cân kiểm, lô quá hạn chờ QA không nhập, người nhập ≠ người cân.
        /// </summary>
        public bool ScanAfterPrep { get; set; }
        /// <summary>SCB-2.4b: bếp cân lệch so với số Kho xuất quá % này → tô cam + báo Nhân viên kho (PROPOSED – BA/PO CONFIRM, mặc định 2).</summary>
        public decimal KitchenReceiveTolerancePercent { get; set; } = 2m;
        /// <summary>SCB-2.4b: nhóm nhận tin khi bếp cân lệch (mặc định Nhân viên kho).</summary>
        public string[] KitchenReceiveAlertGroups { get; set; } = ["OPS-WH"];
        /// <summary>Hạn giữ kho bảo quản mặc định (giờ) khi tạo mã PREPPED / COOKED mà nguyên liệu gốc chưa cài.</summary>
        public int DefaultHoldHoursPrepped { get; set; } = 24;
        public int DefaultHoldHoursCooked { get; set; } = 24;
        /// <summary>KHO-2 (D-164 h): hàng "Đang sơ chế" (Kho đã giao bếp, chưa nhập lại) quá số giờ này → cảnh báo Nhân viên kho.</summary>
        public int OverdueHours { get; set; } = 4;
        /// <summary>KHO-3 (D-182 c): giao sơ chế ghép vào phiếu đang mở cùng nguyên liệu, chưa cân, giao trong vòng số giờ này.</summary>
        public decimal MergeWindowHours { get; set; } = 2m;
        /// <summary>KHO-3 (D-182 h): hạn dùng lô sau sơ chế khi mã sơ chế chưa cài ShelfLifeDays (giờ).</summary>
        public int DefaultShelfHours { get; set; } = 48;
        /// <summary>KHO-3 (D-182 c): hàng cần sơ chế để lại quá số giờ này chưa giao → cảnh báo "Nhận &gt; n giờ chưa giao sơ chế".</summary>
        public decimal UnsentAlertHours { get; set; } = 2m;
        /// <summary>KHO-3 (D-182 g): nhóm nhận tin khi phải cân kiểm sơ chế (mặc định Trưởng mua hàng &amp; kho); ngưỡng lệch / số ngày dùng Waste:AlertDeltaPct / AvgDays.</summary>
        public string[] CheckAlertGroups { get; set; } = ["OPS-SCM-HEAD"];
        /// <summary>PREP-2.1 (WH-E13-3, PROPOSED – BA/PO CONFIRM): nguyên liệu chưa có phiếu sơ chế trong Waste:AvgDays ngày và chưa cài hao hụt định mức → hao hụt &gt; % này phải cân kiểm.</summary>
        public decimal NoHistoryMaxWastePercent { get; set; } = 25m;
        public bool Enabled => Mode is Measure or Full;
        public bool IsFull => Mode == Full;
    }

    /// <summary>KHO-2 (D-164 i): dưới ngưỡng an toàn – báo 1 lần khi vừa chạm ngưỡng cho các nhóm quyền (mã UserGroup.Code) này.</summary>
    public sealed class InventoryRulesOptions
    {
        /// <summary>Mặc định (ROLE-2, D-202 l): Nhân viên kho, Quản lý kho + Nhân viên kinh doanh (mua hàng), TP kinh doanh (D-164 i).</summary>
        public string[] MinStockAlertGroups { get; set; } = ["OPS-WH", "OPS-SCM-HEAD", "SAL-SALES", "SAL-HEAD"]; // ROLE-2 (D-202 l): bỏ nhóm ngừng
    }

    /// <summary>
    /// QA-1 (D-190 k): QA là hậu kiểm. <c>POST_REVIEW</c> (mặc định) – vận hành tự kiểm theo ngưỡng, ngoài ngưỡng bắt buộc ghi khắc phục, việc đi tiếp; QA xem lại sau.
    /// <c>GATE</c> – hành vi trước D-190 (hàng nhập / mẻ / trọng yếu chờ QA kết luận), để quay lại khi cần.
    /// </summary>
    public sealed class QcRulesOptions
    {
        public const string PostReview = "POST_REVIEW";
        public const string Gate = "GATE";
        public string Mode { get; set; } = PostReview;
        public bool IsPostReview => !string.Equals(Mode?.Trim(), Gate, StringComparison.OrdinalIgnoreCase);
        /// <summary>Hạn hậu kiểm = hết ca + số giờ này.</summary>
        public int ReviewHours { get; set; } = 2;
        /// <summary>Tạm giữ khẩn cấp: COO quyết Thả / Đề xuất hủy trong số giờ này – quá hạn nhắc COO + CEO.</summary>
        public int HoldDecideHours { get; set; } = 2;
        /// <summary>Nhóm nhận nhắc quá hạn hậu kiểm.</summary>
        /// <summary>KHÔNG DÙNG (QA-1.2): nhắc hậu kiểm gửi theo quyền Sửa màn qc-review / Duyệt qc-hold, không theo tên nhóm (D-31). Giữ khóa để cấu hình cũ không lỗi.</summary>
        public string[] ReviewAlertGroups { get; set; } = ["QA", "COO"];
        /// <summary>QA-1.2: bảng Hậu kiểm QA đọc bản ghi của số ngày gần nhất này (thấy cả việc quá hạn hôm trước).</summary>
        public int ReviewDays { get; set; } = 7;
    }

    /// <summary>KHO-3 (D-182 e): thao tác ghi sổ làm ngay, thông báo có nút Hoàn tác trong số giây này (máy chủ cho thêm 20 giây trễ mạng).</summary>
    public sealed class UiRulesOptions
    {
        public int UndoSeconds { get; set; } = 10;
        /// <summary>Giây cộng thêm ở máy chủ cho trễ mạng / bấm sát giờ.</summary>
        public const int UndoGraceSeconds = 20;
    }

    public sealed class SwitchOptions
    {
        public bool Enabled { get; set; }
    }

    /// <summary>SCB-2.2 (D-161 d; D-164 d, e, j): <c>BusinessRules:KitchenStore</c> – kho bảo quản tại bếp.</summary>
    public sealed class KitchenStoreRulesOptions
    {
        /// <summary>Bật: "Cấp cho mẻ" trừ dòng phiếu xuất Nháp của Kho (số Xuất kho đã trừ phần kho bảo quản cấp). Tắt: màn kho bảo quản vẫn dùng được, Kho xuất như cũ.</summary>
        public bool Enabled { get; set; }
        /// <summary>Còn ≤ số giờ này tới hạn giữ → "sắp hết hạn giữ" (vàng, Dùng trước).</summary>
        public int SoonHours { get; set; } = 4;
        /// <summary>Hệ số chín mặc định (kg sau nấu ÷ kg sơ chế) khi nguyên liệu chưa có số cân (KitchenYieldLog) trong Waste:AvgDays ngày.</summary>
        public decimal DefaultYieldRatio { get; set; } = 1m;
        /// <summary>SCB-2.2 (D-164 d): nhóm nhận tin "lô quá hạn giữ ở kho bảo quản" (job KitchenHoldAlert) – mặc định Nhân viên kho (gồm kho bảo quản – ROLE-2) + Nhân viên bếp (Bếp trưởng nhận qua nhóm nhân viên).</summary>
        public string[] AlertGroups { get; set; } = ["OPS-WH", "OPS-KIT"]; // ROLE-2 (D-202 l): OPS-KSTORE → OPS-WH
    }

    public sealed class WeeklyPurchaseOptions
    {
        /// <summary>D-161 f: bật đơn mua tuần (job hằng ngày chỉ tạo đơn phát sinh).</summary>
        public bool WeeklyOrder { get; set; }
        /// <summary>Giờ chốt đơn tuần: "&lt;thứ&gt; HH:mm" – mặc định Thứ 7 17:00.</summary>
        public string WeeklyCutoff { get; set; } = "Saturday 17:00";
        /// <summary>D-161 g: nhắc báo giá tháng trước ngày này của tháng.</summary>
        public int MonthlyQuoteReminderDay { get; set; } = 25;
    }

    /// <summary>KHO-3.7 (D-186 a – d): nhận hàng theo ngoại lệ.</summary>
    public sealed class ReceivingRulesOptions
    {
        /// <summary>XNK-1.5 (D-218 l): hạn dùng còn dưới số ngày này khi nhận → cảnh báo, không chặn (đã quá hạn → chặn cứng). Mặt hàng có hạn dùng ngắn hơn số này không cảnh báo. Mặc định 30.</summary>
        public int NearExpiryWarnDays { get; set; } = 30;
        /// <summary>D-186 c: số dòng hàng cân hệ thống chọn ngẫu nhiên "Cân thật" mỗi lần nhận (bắt buộc gõ số cân; ≤ số này dòng cân → tất cả). 0 = tắt.</summary>
        public int SpotCheckCount { get; set; } = 2;
        /// <summary>D-186 a: mã đơn vị tính theo khối lượng (không phân biệt hoa thường) – dòng nhận theo các đơn vị này là hàng cân; nguyên liệu Cần sơ chế luôn là hàng cân; đơn vị trống → hàng cân.</summary>
        public List<string> WeighUnitCodes { get; set; } = ["kg", "g", "gam", "gram", "lang", "tan", "yen"];
        /// <summary>D-186 d (PROPOSED – BA/PO CONFIRM): cảnh báo "nghi không cân" khi 7 ngày dòng Cân thật lệch TB ≥ % này …</summary>
        public decimal SuspectSpotDiffPct { get; set; } = 2m;
        /// <summary>… và người nhận "xác nhận theo đặt" ≥ % này dòng cân …</summary>
        public decimal SuspectConfirmPct { get; set; } = 80m;
        /// <summary>… với ít nhất ngần này dòng Cân thật.</summary>
        public int SuspectMinSpot { get; set; } = 3;
        /// <summary>PREP-2.1 (WH-E11-1, PROPOSED – BA/PO CONFIRM): phần còn phải nhận của dòng đơn mua ≤ max(số này, RoundingPercent % số đặt) → coi như đã nhận đủ (số lẻ do quy đổi / làm tròn).</summary>
        public decimal RoundingQuantity { get; set; } = 0.001m;
        public decimal RoundingPercent { get; set; } = 0.1m;
        /// <summary>PREP-2.1 (QA-E14-3, PROPOSED): không lập sự cố NCC "Giao thiếu" khi phần thiếu ≤ số này (đơn vị của dòng) HOẶC ≤ ShortIncidentPercent % số còn phải nhận.</summary>
        public decimal ShortIncidentQuantity { get; set; } = 0.1m;
        public decimal ShortIncidentPercent { get; set; } = 0.5m;

        /// <summary>Ngưỡng làm tròn của một dòng đặt <paramref name="ordered"/>.</summary>
        public decimal Tolerance(decimal ordered) => Math.Max(RoundingQuantity, Math.Abs(ordered) * RoundingPercent / 100m);
        /// <summary>Thiếu đáng lập sự cố: thiếu &gt; ngưỡng làm tròn và vượt cả 2 ngưỡng sự cố.</summary>
        public bool IsShortIncident(decimal expected, decimal received)
        {
            decimal shortQty = expected - received;
            return shortQty > Tolerance(expected) && shortQty > ShortIncidentQuantity && (expected <= 0 || shortQty * 100m / expected > ShortIncidentPercent);
        }
    }

    public sealed class WasteRulesOptions
    {
        /// <summary>D-161 i: cảnh báo khi hao hụt lệch TB &gt; số điểm % này (chưa đủ mẫu / chưa có chuẩn).</summary>
        public decimal AlertDeltaPct { get; set; } = 5m;
        /// <summary>D-161 b: số ngày lấy trung bình hao hụt đo.</summary>
        public int AvgDays { get; set; } = 30;
        /// <summary>D-162 b: số ngày / tuần đo đối chứng cho nguyên liệu ≥ 2 NCC.</summary>
        public int ControlDaysPerWeek { get; set; } = 1;
        /// <summary>D-162 d: dải bình thường = trung vị ± K × độ lệch tuyệt đối trung vị.</summary>
        public decimal AlertK { get; set; } = 3m;
        /// <summary>D-162 d: số phiếu tối thiểu để dùng dải theo dao động.</summary>
        public int MinSamples { get; set; } = 8;
        /// <summary>D-162 c: dưới số phiếu / tháng này → cảnh báo "ít mẫu" khi so NCC.</summary>
        public int FewSamplesPerMonth { get; set; } = 3;
        /// <summary>SCB-4.2 (D-162 d): số ngày lấy mẫu để đề xuất chuẩn / tính dải theo dao động.</summary>
        public int StandardDays { get; set; } = 60;
        /// <summary>SCB-4.2: dải tối thiểu ± điểm % quanh chuẩn khi độ lệch trung vị quá nhỏ (PROPOSED – BA/PO CONFIRM).</summary>
        public decimal MinBandPct { get; set; } = 1m;
        /// <summary>SCB-4.2: nhóm nhận cảnh báo hao hụt ngoài dải hằng ngày (job WasteAlertDaily) – ROLE-2: Quản lý kho, TP kinh doanh (mua hàng), Nhân viên bếp.</summary>
        public string[] AlertGroups { get; set; } = ["OPS-SCM-HEAD", "SAL-HEAD", "OPS-KIT"]; // ROLE-2 (D-202 l): OPS-SCM → SAL-HEAD
        /// <summary>HHN-1 (D-203 j – PROPOSED – BA/PO CONFIRM): chuẩn % từng khâu trên Tổng quan hao hụt (RECEIVE · PREP · COOK · SERVE · STOCK).
        /// PREP dùng chuẩn đã duyệt bình quân theo khối lượng khi có; STOCK = % giá trị nhập.</summary>
        public Dictionary<string, decimal> StageTargetPct { get; set; } = new(StringComparer.OrdinalIgnoreCase)
        {
            ["RECEIVE"] = 1m, ["PREP"] = 12m, ["COOK"] = 3m, ["SERVE"] = 1m, ["STOCK"] = 1m,
        };
        /// <summary>HHN-1: khâu vượt chuẩn quá số % này của chuẩn → đỏ (vượt ít hơn → cam).</summary>
        public decimal StageBadOverPct { get; set; } = 10m;
        /// <summary>HHN-1 (D-203 d): đánh giá NCC "Cần xem lại" khi tiền mất thêm trong tháng ≥ số này (đ).</summary>
        public decimal SupplierBadAmount { get; set; } = 3_000_000m;
        /// <summary>HHN-1: "Cần xem lại" khi hao hụt sơ chế vượt chuẩn ≥ số điểm % này.</summary>
        public decimal SupplierBadOverPts { get; set; } = 3m;
        /// <summary>HHN-1: "Cần xem lại" khi giao đúng hạn dưới % này.</summary>
        public decimal SupplierBadOnTimePct { get; set; } = 85m;
        /// <summary>HHN-1: "Theo dõi" khi giao thiếu trên % này.</summary>
        public decimal SupplierWarnShortPct { get; set; } = 2m;
        /// <summary>HHN-1: "Theo dõi" khi giao đúng hạn dưới % này.</summary>
        public decimal SupplierWarnOnTimePct { get; set; } = 95m;
        /// <summary>HHN-1: số phút đệm số liệu theo tháng (khâu, NCC).</summary>
        public int CacheMinutes { get; set; } = 5;
    }

    /// <summary>
    /// FIX-E2E-1.2 (D-163 b – N1; giờ mốc PROPOSED – BA/PO CONFIRM): hạn duyệt = mốc nghiệp vụ của chứng từ thay cho "N giờ từ lúc gửi".
    /// <see cref="Types"/>: BusinessType → loại mốc (<c>COOK_START</c> giờ bắt đầu nấu ngày ăn · <c>SUPPLIER_SEND</c> giờ gửi NCC trước ngày cần ·
    /// <c>EFFECTIVE_DATE</c> 00:00 ngày hiệu lực · <c>MENU_LOCK</c> giờ khóa thực đơn tuần kế tiếp, khi bật khóa tuần). Loại không có mốc → hạn theo giờ như cũ (chỉ gắn cờ).
    /// </summary>
    public sealed class ApprovalMilestoneOptions
    {
        /// <summary>Tắt = hạn theo giờ như trước FIX-E2E-1.2, không tự Hết hạn.</summary>
        public bool Enabled { get; set; } = true;
        public Dictionary<string, string> Types { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Giờ bếp bắt đầu nấu ngày ăn (HH:mm) – mốc của đơn sửa sau chốt / lệch suất / kế hoạch SX.</summary>
        public string CookStartTime { get; set; } = "05:00";
        /// <summary>KD-1.7 s3: giờ chốt đặt NCC (HH:mm, mặc định 20:00) – mốc duyệt đề nghị mua / đơn mua = giờ này, trước ngày cần / ngày giao <see cref="SupplierLeadDays"/> ngày.</summary>
        public string SupplierSendTime { get; set; } = "20:00";
        public int SupplierLeadDays { get; set; } = 1;
        /// <summary>Chu kỳ job quét hết hạn (phút) – AppDelicare.Job.</summary>
        public int CheckMinutes { get; set; } = 60;
        /// <summary>Đơn khách lẻ Mới quá ngày nhận mà chưa xác nhận → Hết hạn (D-163 b, #41).</summary>
        public bool RetailExpire { get; set; } = true;
    }

    /// <summary>
    /// KHT (D-228 – anh chốt 2026-12-26): <c>BusinessRules:WeekPlan</c>. Tính năng chính thức, bật mặc định (KHT-FINAL). <see cref="Enabled"/> = false chỉ để quay lui khẩn cấp:
    /// luật duyệt thực đơn, gửi khách, nhắc việc chạy y như trước (D-224); màn Kế hoạch tuần vẫn mở được nhưng chỉ đọc theo luật cũ.
    /// </summary>
    public sealed class WeekPlanOptions
    {
        /// <summary>Bật mặc định. Tắt (chỉ khi quay lui khẩn cấp) = như trước D-228.</summary>
        public bool Enabled { get; set; } = true;
        /// <summary>Mục quyền duyệt cấp 1 (COO) thực đơn tuần – <c>#/wf-inbox?type=&lt;id&gt;</c>.</summary>
        public string MenuLevel1Screen { get; set; } = "week-plan-menu-l1";
        /// <summary>Mục quyền duyệt cấp 2 (Tổng giám đốc – công bố) thực đơn tuần.</summary>
        public string MenuLevel2Screen { get; set; } = "week-plan-menu-l2";
        /// <summary>Mục quyền duyệt cấp 1 (COO) kế hoạch tuần (bước 4).</summary>
        public string PlanLevel1Screen { get; set; } = "week-plan-l1";
        /// <summary>Mục quyền duyệt cấp 2 (Tổng giám đốc) kế hoạch tuần.</summary>
        public string PlanLevel2Screen { get; set; } = "week-plan-l2";
        /// <summary>D-228 (o): mã nhóm được duyệt thay cấp Tổng giám đốc. Trống (mặc định) = chỉ người có quyền cấp 2 duyệt.</summary>
        public List<string> CeoDelegateGroups { get; set; } = [];
        /// <summary>D-228 (o): "&lt;thứ&gt; HH:mm" tuần trước – từ mốc này nhóm duyệt thay được duyệt cấp Tổng giám đốc.</summary>
        public string CeoDelegateFrom { get; set; } = "Friday 15:00";
        /// <summary>D-228 (i): nhắc bước 1 (thực đơn chưa công bố) – các mốc "&lt;thứ&gt; HH:mm" tuần trước, đúng người đang giữ.</summary>
        public List<string> MenuRemindTimes { get; set; } = ["Wednesday 09:00", "Thursday 09:00", "Friday 09:00"];
    }

    /// <summary>DLM (D-230 – anh chốt 2026-12-27): <c>BusinessRules:DishPortion</c>.</summary>
    public sealed class DishPortionOptions
    {
        /// <summary>Bật mặc định (KHT-FINAL, thay D-230 h). Tắt (chỉ khi quay lui khẩn cấp) = nhập công thức, tính nguyên liệu, chia suất y như trước.</summary>
        public bool Enabled { get; set; } = true;
        /// <summary>Định lượng mới nhỏ nhất / lớn nhất so với định lượng đang dùng (%), chặn gõ nhầm (300 → 3000). PROPOSED – BA/PO CONFIRM.</summary>
        public decimal MinPct { get; set; } = 50m;
        public decimal MaxPct { get; set; } = 200m;
        /// <summary>D-230 (k): nhóm món khách được xin đổi định lượng (món chính 1, 2, món phụ; sáng / đêm là món của bữa đó). Rỗng = mọi nhóm.</summary>
        public string[] RequestDishGroups { get; set; } = [];
        /// <summary>Phút giữa hai lần quét yêu cầu quá hạn 20:00 (AppDelicare.Job).</summary>
        public int ExpireCheckMinutes { get; set; } = 5;
    }

    public sealed class OrderWeekOptions
    {
        /// <summary>KD-1.4 (D-165 i): "&lt;thứ&gt; HH:mm" – chốt lịch tuần sau (mặc định Thứ 6 20:00; mốc lập đơn mua tuần). Chỉ ghi nhận + nhãn, KHÔNG khóa sửa (sửa vẫn theo giờ chốt từng ngày). Trống = không có mốc.</summary>
        public string WeeklyLockTime { get; set; } = "Friday 20:00";
    }

    public sealed class MenuLockOptions
    {
        /// <summary>D-162 h: "&lt;thứ&gt; HH:mm" – khóa thực đơn tuần sau (mặc định Thứ 6 17:00); trống = không khóa.</summary>
        public string WeeklyLockTime { get; set; } = "Friday 17:00";
        /// <summary>Tắt (mặc định) = không khóa / không nhắc – chạy như trước D-162.</summary>
        public bool WeeklyLockEnabled { get; set; }
        /// <summary>MENU-SET (D-207 b): giá suất chuẩn bữa Sáng (đ) – trần giá NL menu = giá × KpiIngredientToRevenueMaxPct. Trống = chưa đặt (chỉ hiện FC, không chặn) – anh đặt số.</summary>
        public decimal? StandardPriceSang { get; set; }
        /// <summary>MENU-SET (D-207 b): giá suất chuẩn bữa Trưa (đ). Trống = chưa đặt.</summary>
        public decimal? StandardPriceTrua { get; set; }
        /// <summary>MENU-SET (D-207 b): giá suất chuẩn bữa Tối (đ). Trống = chưa đặt.</summary>
        public decimal? StandardPriceToi { get; set; }
        /// <summary>MENU-SET (D-207 b): giá suất chuẩn bữa Đêm (đ). Trống = chưa đặt.</summary>
        public decimal? StandardPriceDem { get; set; }
        /// <summary>MENU-SET (D-207 c): Gợi ý cả tuần tránh menu đã dùng trong số tuần trước này.</summary>
        public int NoRepeatWeeks { get; set; } = 1;
        /// <summary>GYSD-1 (GAP-NLC-01, PROPOSED – BA/PO CONFIRM): tên món kèm sáng / đêm – món có tên bắt đầu bằng các tên này không được gợi ý làm món chính.</summary>
        public string[] SideDishNames { get; set; } = ["Giò lụa", "Chả mỡ", "Xúc xích", "Trứng luộc"]; // tên khai trong cấu hình được nối thêm vào danh sách này
        /// <summary>MENU-SET (D-207 f): số menu tối đa của một bữa cho một điểm giao (mặc định + menu thêm).</summary>
        public int MaxSetsPerMeal { get; set; } = 3;
        /// <summary>TDM-2 (D-224 f): ngưỡng cảnh báo FC % dùng chung cho thực đơn tuần / menu / đổi món – chỉ cảnh báo, tính trên giá hợp đồng bình quân.</summary>
        public decimal FcWarnPct { get; set; } = 65m;
        /// <summary>TDM-2 (D-224 i): nhóm duyệt thay (mã nhóm) – chỉ được duyệt từ <see cref="BackupApproveTime"/> của thứ Sáu tuần trước. Chỉ THU HẸP (quyền duyệt vẫn theo ma trận quyền).</summary>
        public List<string> BackupApproverGroups { get; set; } = ["CEO"];
        /// <summary>TDM-2 (D-224 i): "&lt;thứ&gt; HH:mm" tuần trước – từ mốc này nhóm duyệt thay được duyệt (mặc định Thứ 6 15:00).</summary>
        public string BackupApproveTime { get; set; } = "Friday 15:00";
        /// <summary>TDM-4 (D-224 i): "&lt;thứ&gt; HH:mm" tuần trước – nhắc nhóm duyệt chính (COO) khi thực đơn tuần sau còn chờ duyệt.</summary>
        public string ApproverRemindTime { get; set; } = "Friday 09:00";
        /// <summary>TDM-4: nhóm duyệt chính (mã nhóm) – nhận nhắc duyệt.</summary>
        public List<string> ApproverGroups { get; set; } = ["COO"];
        /// <summary>TDM-2 (D-224 h): nhóm Bếp trưởng (mã nhóm) – nhận tin góp ý khi thực đơn gửi duyệt (không chặn).</summary>
        public List<string> KitchenNotifyGroups { get; set; } = ["OPS-KIT-HEAD", "OPS-KIT"];

        /// <summary>Giá suất chuẩn của bữa (SANG / TRUA / TOI / DEM); null = chưa đặt.</summary>
        public decimal? StandardPrice(string? meal) => meal?.ToUpperInvariant() switch { "SANG" => StandardPriceSang, "TRUA" => StandardPriceTrua, "TOI" => StandardPriceToi, "DEM" => StandardPriceDem, _ => null };
    }
    /// <summary>ROLE-MULTI-1.3 (D-163 k): BusinessRules:Roles – cặp vai trò không nên kiêm (gán vẫn được, bắt lý do, ghi AuditChange).</summary>
    public class RoleRulesOptions
    {
        public List<string> ConflictPairs { get; set; } = [];
    }
}
