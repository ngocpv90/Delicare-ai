namespace AppDelicare.Model.Model
{
    /// <summary>UI-6.51 (D-137 h): màn "Kế hoạch mua" – ma trận nguyên liệu × ngày cần hàng.</summary>
    public class PurchasePlanBoardModel
    {
        public DateTime Today { get; set; }
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public List<PurchasePlanDayModel> ListDay { get; set; } = [];
        public List<PurchasePlanRowModel> ListRow { get; set; } = [];
        public List<string> ListWarning { get; set; } = [];
        public PurchasePlanKpiModel Kpi { get; set; } = new();
        /// <summary>Lần chạy gần nhất của job (giờ, kết quả).</summary>
        public DateTime? LastRunAt { get; set; }
        public string? LastRunSummary { get; set; }
        public List<string> RunTimes { get; set; } = [];
        public string? SendTime { get; set; }
        /// <summary>Số nguyên liệu đến hạn đặt (hôm nay + quá hạn) chưa có đề nghị / đơn mua – nút "Đặt phần hôm nay (N)".</summary>
        public int DueCount { get; set; }
        /// <summary>UI-6.54 (D-149 b): dải lịch tự động hôm nay – 14:00 tính + lập đề nghị · 15:00 gửi NCC · 20:00 khóa đơn · 20:15 tính lại · 20:30 bù thiếu (nhật ký job AnalyticsRefreshLog).</summary>
        public List<PurchasePlanRunStepModel> ListRun { get; set; } = [];
        /// <summary>KHM-1.1 (D-166 a): đầu màn – tiêu đề nói việc, 3 số dẫn tới việc, 1 dòng mốc giờ.</summary>
        public PurchasePlanHeadModel Head { get; set; } = new();
        /// <summary>KHM-1.1 (D-166 b, j): khối NCC × ngày giao (khóa gộp PUR-MERGE-1) – tab "Gửi theo nhà cung cấp".</summary>
        public List<PurchasePlanSupplierBlockModel> ListSupplierBlock { get; set; } = [];
    }

    /// <summary>KHM-1.1 (D-166 a): đầu màn Kế hoạch mua.</summary>
    public class PurchasePlanHeadModel
    {
        /// <summary>"Còn N NCC cần gửi · M báo giảm" / "Đã gửi đủ cho các NCC".</summary>
        public string? Title { get; set; }
        /// <summary>Số khối Chờ gửi NCC + tiền + số khối có báo giảm (số 1 "Cần gửi NCC").</summary>
        public int ToSend { get; set; }
        public decimal ToSendAmount { get; set; }
        public int Decrease { get; set; }
        /// <summary>Số khối Chờ duyệt (Trưởng mua hàng).</summary>
        public int Pending { get; set; }
        /// <summary>Số khối Đã gửi – NCC chưa xác nhận.</summary>
        public int Unconfirmed { get; set; }
        /// <summary>Một dòng mốc giờ: "14:00 đã tính ✓ · 15:00 nhắc gửi: còn 2 NCC · 19:30 tính lần cuối · 20:00 NCC chốt".</summary>
        public string? MilestoneText { get; set; }
        public List<PurchasePlanRunStepModel> ListMilestone { get; set; } = [];
        /// <summary>SCB-3.2 (D-161 f): công tắc BusinessRules:Purchase:WeeklyOrder bật → hiện tab "Đơn tuần".</summary>
        public bool WeeklyOrder { get; set; }
    }

    /// <summary>KHM-1.1: một khối = một NCC × một ngày giao.</summary>
    public class PurchasePlanSupplierBlockModel
    {
        /// <summary>"&lt;SupplierId N&gt;:yyyy-MM-dd" (NCC trống = "none").</summary>
        public string? Key { get; set; }
        public Guid? SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public DateTime Date { get; set; }
        /// <summary>PLANNED (Chưa tới hạn) / PENDING (Chờ duyệt) / TO_SEND (Chờ gửi NCC) / SENT (Đã gửi – chờ NCC xác nhận) / CONFIRMED (NCC đã xác nhận).</summary>
        public string Status { get; set; } = "PLANNED";
        public string? StatusName { get; set; }
        /// <summary>Thứ tự hiển thị: báo giảm → chờ gửi (ngày giao sớm trước) → chờ duyệt → đến hạn đặt → đã gửi → chưa tới hạn → đã xác nhận.</summary>
        public int Order { get; set; }
        public int ItemCount { get; set; }
        public decimal Total { get; set; }
        public List<Guid> ListPurchaseOrderId { get; set; } = [];
        public List<string> ListPurchaseOrderNumber { get; set; } = [];
        public List<Guid> ListPurchaseRequestId { get; set; } = [];
        public List<string> ListPurchaseRequestNumber { get; set; } = [];
        /// <summary>Đơn mua Đã duyệt chưa gửi (nút Sao chép &amp; gửi) / đơn Đã gửi chưa xác nhận (nút NCC đã xác nhận).</summary>
        public List<Guid> ListSendId { get; set; } = [];
        public List<Guid> ListConfirmId { get; set; } = [];
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? ContactName { get; set; }
        /// <summary>Có đề nghị đã duyệt chưa lên đơn mua – nút "Lập đơn mua" (PurchaseOrder/CreateFromPick, dòng mang ListPurchaseRequestLineId).</summary>
        public bool NeedPick { get; set; }
        /// <summary>Có đơn mua Nháp (chưa gửi duyệt) – nút "Gửi duyệt" (PurchaseOrder/Submit cho ListSubmitId).</summary>
        public bool NeedSubmit { get; set; }
        public List<Guid> ListSubmitId { get; set; } = [];
        /// <summary>Có phần đến hạn / quá hạn đặt chưa lập đề nghị (khối Chưa tới hạn nhưng phải đặt hôm nay).</summary>
        public bool IsDue { get; set; }
        /// <summary>Khối có đề nghị bổ sung (lần chạy 19:30 / phần tăng thêm).</summary>
        public bool IsSupplement { get; set; }
        /// <summary>Giờ NCC chốt nhận đơn cho ngày giao = 20:00 ngày trước (KD-1.7).</summary>
        public DateTime? CutoffAt { get; set; }
        /// <summary>Quá giờ NCC chốt mà khối chưa gửi.</summary>
        public bool IsOverdue { get; set; }
        public string? Note { get; set; }
        /// <summary>Nút chính: decrease / send / confirm / pick / submit / approve / order / null.</summary>
        public string? PrimaryAction { get; set; }
        public string? PrimaryText { get; set; }
        /// <summary>Deep link mở đúng khối: #/scm-requirement?sup=&lt;id&gt;&amp;day=yyyy-MM-dd.</summary>
        public string? Link { get; set; }
        public List<AppDelicare.Model.Request.Custom.PurchasePlanDecreaseModel> ListDecrease { get; set; } = [];
        public List<PurchasePlanBlockLineModel> ListLine { get; set; } = [];
    }

    /// <summary>KHM-1.1: dòng nguyên liệu trong khối NCC.</summary>
    public class PurchasePlanBlockLineModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public decimal Quantity { get; set; }
        public string? UnitName { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal Amount { get; set; }
        /// <summary>⇄ thay thế · chia % · bổ sung · đã giảm · đề nghị chờ duyệt…</summary>
        public string? Note { get; set; }
        public Guid? PurchaseOrderId { get; set; }
        public Guid? PurchaseOrderLineId { get; set; }
        public Guid? PurchaseRequestId { get; set; }
        /// <summary>Phần chia % của NCC này (dòng chia nhiều NCC hiện ở mỗi khối theo phần).</summary>
        public decimal? SplitPct { get; set; }
        public bool IsSubstitute { get; set; }
        public bool IsSupplement { get; set; }
        public bool IsDecreased { get; set; }
        /// <summary>Số đề xuất giảm (KD-1.7 s5) – null = không.</summary>
        public decimal? DecreaseQuantity { get; set; }
        /// <summary>Dòng đề nghị đã duyệt chưa lên đơn mua (lập đơn mua cho NCC của khối).</summary>
        public List<Guid> ListPurchaseRequestLineId { get; set; } = [];
        /// <summary>PO / PR / PLAN – nguồn của dòng.</summary>
        public string? Kind { get; set; }
    }

    /// <summary>UI-6.54: một mốc của dải lịch tự động.</summary>
    public class PurchasePlanRunStepModel
    {
        public string? JobCode { get; set; }
        /// <summary>Giờ chạy "HH:mm" (cấu hình Jobs:{mã}:At, trống = giờ mặc định của job).</summary>
        public string? Time { get; set; }
        public string? Name { get; set; }
        /// <summary>done (đã chạy hôm nay) / error (lỗi, gửi NCC lỗi, lỡ giờ chưa chạy) / next (mốc kế tiếp) / wait (chờ) / off (job tắt).</summary>
        public string Status { get; set; } = "wait";
        public string? Summary { get; set; }
        public DateTime? RanAt { get; set; }
    }

    public class PurchasePlanDayModel
    {
        public DateTime Date { get; set; }
        public bool IsToday { get; set; }
        public string? Source { get; set; }
        public string? SourceName { get; set; }
    }

    public class PurchasePlanKpiModel
    {
        public int DueToday { get; set; }
        public decimal DueTodayAmount { get; set; }
        public int Late { get; set; }
        public string? LateNote { get; set; }
        public int PendingApproval { get; set; }
        public string? PendingNote { get; set; }
        public int UnsentPurchaseOrder { get; set; }
        public decimal SavingMonth { get; set; }
        public string? SavingNote { get; set; }
    }

    public class PurchasePlanRowModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public string? CategoryName { get; set; }
        public string? UnitName { get; set; }
        /// <summary>Nguyên liệu chuẩn có thay thế (nhãn ⇄) / dòng thay thế (nền xanh nhạt, dưới dòng chuẩn).</summary>
        public bool HasSubstitute { get; set; }
        public bool IsSubstitute { get; set; }
        public Guid? SubstituteOfId { get; set; }
        public string? Note { get; set; }
        /// <summary>UI-6.54 (D-149 e): số ngày NCC cần để giao (lớn nhất trong các ô) – "NCC giao trước n ngày".</summary>
        public int? LeadTimeDays { get; set; }
        public List<PurchasePlanCellModel> ListCell { get; set; } = [];
    }

    public class PurchasePlanCellModel
    {
        public DateTime Date { get; set; }
        public decimal Quantity { get; set; }
        public decimal Required { get; set; }
        /// <summary>ORDERED (Đã đặt) / APPROVED (Tự duyệt – chờ gửi NCC) / PENDING (Chờ duyệt) / DRAFT (Nháp) / NEED_PICK (Chờ chọn NCC) /
        /// DUE_TODAY (Đặt hôm nay) / LATE (Quá hạn đặt) / PLANNED (Dự kiến) / ENOUGH (Đủ hàng) / NONE.</summary>
        public string Status { get; set; } = "NONE";
        public string? StatusName { get; set; }
        public string? Sub { get; set; }
        public DateTime? OrderByDate { get; set; }
        /// <summary>UI-6.54 (D-149 d): hạn đặt = ngày cần − số ngày NCC giao − dự phòng (cùng <see cref="OrderByDate"/>).</summary>
        public DateTime? DueDate => OrderByDate;
        /// <summary>UI-6.54: nguồn số suất của ngày cần – CONFIRMED_ORDER (đơn chốt) / ACCEPTED_ORDER (đơn xác nhận) / DRAFT_ORDER (DKT-1.5: đơn chờ khách xác nhận) / FORECAST (dự báo).</summary>
        public string? Source { get; set; }
        public string? SourceName { get; set; }
        /// <summary>UI-6.54: NCC của ô (gợi ý / chia tỷ lệ cho phần phải đặt; NCC của đơn mua đã lập) + ước tính tiền (phần phải đặt: theo giá gợi ý; đơn mua: thành tiền dòng).</summary>
        public string? SupplierText { get; set; }
        public decimal? Amount { get; set; }
        public Guid? PurchaseRequestId { get; set; }
        public List<Guid> ListPurchaseOrderId { get; set; } = [];
    }

    /// <summary>UI-6.51: trang chi tiết ô – 5 bước (công thức → so giá dùng được → trừ hàng đã có → chia NCC → kết quả đơn mua).</summary>
    public class PurchasePlanCellDetailModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public string? UnitName { get; set; }
        public DateTime NeedDate { get; set; }
        public DateTime? OrderByDate { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        public string? Title { get; set; }
        public string? Subtitle { get; set; }
        public List<PurchasePlanDishLineModel> ListDish { get; set; } = [];
        public MaterialHorizonSubstitutionModel? Substitution { get; set; }
        public List<PurchasePlanNetModel> ListNet { get; set; } = [];
        public List<PurchasePlanSplitModel> ListSplit { get; set; } = [];
        public List<PurchasePlanOrderModel> ListOrder { get; set; } = [];
        public string? Message { get; set; }
        public bool CanOrder { get; set; }
    }

    public class PurchasePlanDishLineModel
    {
        public string? DishName { get; set; }
        public decimal Portions { get; set; }
        public string? StandardText { get; set; }
        public string? SubstituteText { get; set; }
        public bool StandardOnly { get; set; }
    }

    public class PurchasePlanNetModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public string? UnitName { get; set; }
        public decimal Required { get; set; }
        public decimal SafetyStock { get; set; }
        public decimal Available { get; set; }
        public decimal Incoming { get; set; }
        public decimal Requested { get; set; }
        public decimal ToBuy { get; set; }
    }

    public class PurchasePlanSplitModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public string? UnitName { get; set; }
        public decimal Quantity { get; set; }
        public bool Manual { get; set; }
        public string? Note { get; set; }
        public List<SupplierSplitModel> ListPart { get; set; } = [];
        /// <summary>UI-6.54 (D-149 g): mọi NCC có giá còn hiệu lực trong Bảng giá NCC cho nguyên liệu (kể cả chưa chia) – hộp Đổi / chia NCC.</summary>
        public List<PurchasePlanSupplierOptionModel> ListOption { get; set; } = [];
        /// <summary>Đơn mua của kế hoạch đã gửi NCC cho ngày này → không đổi "Chỉ lần này" (hủy ở màn Đơn mua trước).</summary>
        public string? LockedMessage { get; set; }
        /// <summary>Đơn mua của kế hoạch chưa gửi NCC – "Chỉ lần này" sẽ hủy và lập lại.</summary>
        public string? UnsentOrderText { get; set; }
    }

    /// <summary>UI-6.54: một NCC có giá hiệu lực cho nguyên liệu (giá / đơn vị cơ sở, mức tối thiểu, ưu tiên, tỷ lệ cố định, tỷ lệ lần này).</summary>
    public class PurchasePlanSupplierOptionModel
    {
        public Guid SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public Guid? PriceId { get; set; }
        /// <summary>Giá quy về đơn vị cơ sở của nguyên liệu.</summary>
        public decimal? UnitPrice { get; set; }
        public decimal? MinQuantity { get; set; }
        public int? LeadTimeDays { get; set; }
        public bool IsPreferred { get; set; }
        /// <summary>Tỷ lệ cố định trong Bảng giá NCC (AllocationPct); null = chưa chia.</summary>
        public decimal? AllocationPct { get; set; }
        /// <summary>Tỷ lệ lần này (phần chia đang áp cho ngày cần).</summary>
        public decimal Pct { get; set; }
        public bool Eligible { get; set; }
        public string? Reason { get; set; }
    }

    public class PurchasePlanOrderModel
    {
        public Guid? PurchaseOrderId { get; set; }
        public string? PurchaseOrderNumber { get; set; }
        public Guid? PurchaseRequestId { get; set; }
        public string? PurchaseRequestNumber { get; set; }
        public string? SupplierName { get; set; }
        public string? Content { get; set; }
        public decimal Amount { get; set; }
        public string? ApprovalText { get; set; }
        public string? SendText { get; set; }
        public bool Planned { get; set; }
    }

    /// <summary>Kết quả một lần chạy kế hoạch mua (job / nút).</summary>
    public class PurchasePlanRunResultModel
    {
        public int Created { get; set; }
        public int Updated { get; set; }
        public int AutoApproved { get; set; }
        public int Submitted { get; set; }
        public int PurchaseOrders { get; set; }
        public int Sent { get; set; }
        public List<string> ListRequestNumber { get; set; } = [];
        public List<string> ListMessage { get; set; } = [];
        public List<AppDelicare.Model.Request.Custom.PurchasePlanLateModel> ListLate { get; set; } = [];
        public List<AppDelicare.Model.Request.Custom.PurchasePlanDecreaseModel> ListDecrease { get; set; } = [];
        public string Summary => $"Lập {Created} · cập nhật {Updated} đề nghị · tự duyệt {AutoApproved} · gửi duyệt {Submitted} · {PurchaseOrders} đơn mua · nhắc gửi NCC {Sent}";
    }
}

namespace AppDelicare.Model.Request.Custom
{
    public class PurchasePlanBoardRequest
    {
        public DateTime? From { get; set; }
        public int? Days { get; set; }
        public Guid? OrganizationUnitId { get; set; }
    }

    public class PurchasePlanCellRequest
    {
        public Guid IngredientId { get; set; }
        public DateTime NeedDate { get; set; }
        public Guid? OrganizationUnitId { get; set; }
    }

    /// <summary>Chạy kế hoạch mua: OnlyDue = phần đến hạn đặt (như job); IngredientId + NeedDate = "Đặt ngay" một ô (kể cả chưa tới hạn).</summary>
    public class PurchasePlanRunRequest
    {
        public bool OnlyDue { get; set; } = true;
        public Guid? IngredientId { get; set; }
        public DateTime? NeedDate { get; set; }
        public Guid? OrganizationUnitId { get; set; }
        public string? Note { get; set; }
        /// <summary>KD-1.7 s4 (chỉ job): ngày cần sớm nhất được lập đề nghị – ngày trước đó quá giờ chốt NCC, phần thiếu ghi vào ListLate.</summary>
        public DateTime? MinNeedDate { get; set; }
        /// <summary>KD-1.7 s5 (chỉ job 19:30): tính đề xuất giảm dòng đơn mua đã gửi.</summary>
        public bool SuggestDecrease { get; set; }
    }

    /// <summary>KD-1.7 s4: nguyên liệu thiếu của ngày đã quá giờ chốt đặt NCC (không lập đề nghị) – thẻ việc Bếp trưởng + Mua hàng.</summary>
    public class PurchasePlanLateModel
    {
        public DateTime Date { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public decimal Quantity { get; set; }
        public string? UnitName { get; set; }
    }

    /// <summary>KD-1.7 s5: dòng đơn mua đã gửi đang dư so với nhu cầu tính lại – đề xuất báo NCC giảm trước giờ chốt.</summary>
    public class PurchasePlanDecreaseModel
    {
        public Guid PurchaseOrderId { get; set; }
        public Guid PurchaseOrderLineId { get; set; }
        public string? PurchaseOrderNumber { get; set; }
        public string? SupplierName { get; set; }
        public DateTime DeliveryDate { get; set; }
        public string? IngredientName { get; set; }
        public decimal OrderedQuantity { get; set; }
        /// <summary>Số đề xuất giảm (đơn vị dòng đơn mua).</summary>
        public decimal DecreaseQuantity { get; set; }
        public decimal NewQuantity { get; set; }
        public string? UnitName { get; set; }
        public decimal Pct { get; set; }
    }

    /// <summary>Người mua giữ 100% chuẩn (SharePct = 0) / đổi tỷ lệ thay thế cho một ngày cần.</summary>
    public class PurchasePlanOverrideSubstituteRequest
    {
        public DateTime NeedDate { get; set; }
        public Guid StdIngredientId { get; set; }
        public Guid SubIngredientId { get; set; }
        public decimal SharePct { get; set; }
        public string? Reason { get; set; }
    }

    public class PurchasePlanOverrideSplitRequest
    {
        public DateTime NeedDate { get; set; }
        public Guid IngredientId { get; set; }
        /// <summary>NCC → %, tổng 100 (NCC có giá hiệu lực, kể cả chưa có tỷ lệ cố định). Trống = bỏ sửa tay (về tỷ lệ tính).</summary>
        public Dictionary<Guid, decimal>? Pct { get; set; }
        public string? Reason { get; set; }
        /// <summary>UI-6.54 (D-149 g): <c>once</c> (mặc định) = chỉ ngày cần này (Trưởng mua hàng duyệt; đơn mua chưa gửi NCC → hủy + lập lại; đã gửi → chặn) ·
        /// <c>always</c> = lưu tỷ lệ cố định vào Bảng giá NCC (<c>SupplierMaterial.AllocationPct</c>, quyền Sửa Bảng giá NCC; đơn đã lập không đổi).</summary>
        public string? Scope { get; set; }
    }

    /// <summary>Bảng giá NCC: lưu tỷ lệ chia của các NCC một nguyên liệu (tổng các NCC có tỷ lệ = 100).</summary>
    public class SupplierMaterialAllocationRequest
    {
        public Guid IngredientId { get; set; }
        /// <summary>Id dòng bảng giá (SupplierMaterial) → %; null / 0 = bỏ tỷ lệ.</summary>
        public Dictionary<Guid, decimal?> Pct { get; set; } = [];
    }
}
