namespace AppDelicare.Model.Model
{
    /// <summary>PM-1 (D-180 f): tab "Kế hoạch mua tuần" của màn Mua hàng – nguyên liệu × ngày giao (từ mai), mỗi ô: cần / đã duyệt / chờ duyệt / thiếu / dư.</summary>
    public class PurchaseWeekPlanModel
    {
        public DateTime Today { get; set; }
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        /// <summary>Giờ hạn gửi NCC hằng ngày (PurchasePlan:SupplierCutoffTime, mặc định 20:00) – hàng giao ngày D gửi trước giờ này ngày D−1.</summary>
        public string CutoffTime { get; set; } = "20:00";
        public List<PurchaseWeekDayModel> ListDay { get; set; } = [];
        public List<PurchaseWeekRowModel> ListRow { get; set; } = [];
        /// <summary>Số ô thiếu / dư chưa lên phiếu (nút "Lập phiếu mua (n)").</summary>
        public int GapCount { get; set; }
        /// <summary>Số dòng ngày mai còn thiếu / dư chưa lên phiếu (nhãn đỏ cạnh tên màn).</summary>
        public int TomorrowGapCount { get; set; }
        /// <summary>Số trên tab: phiếu chờ duyệt, nhóm NCC × ngày chờ gửi.</summary>
        public int PendingSlipCount { get; set; }
        public int ToSendCount { get; set; }
        /// <summary>Yêu cầu mua (Nháp) đang chờ Mua hàng đưa vào phiếu.</summary>
        public int RequestCount { get; set; }
        public List<string> ListWarning { get; set; } = [];
    }

    public class PurchaseWeekDayModel
    {
        public DateTime Date { get; set; }
        /// <summary>Hạn gửi NCC (ngày trước, giờ CutoffTime).</summary>
        public DateTime DeadlineAt { get; set; }
        public bool IsTomorrow { get; set; }
        /// <summary>Đã qua hạn gửi NCC.</summary>
        public bool IsLate { get; set; }
        /// <summary>SCM-WEEK-NAV: ngày đã qua / hôm nay – chỉ xem (nhu cầu · đã đặt · đã nhận), không tính thiếu / dư.</summary>
        public bool IsPast { get; set; }
    }

    public class PurchaseWeekRowModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public Guid UnitId { get; set; }
        public string? UnitName { get; set; }
        /// <summary>NCC gợi ý (D-166 / D-137 g – gồm NCC người mua đã đổi) – nhóm dòng trên lưới.</summary>
        public Guid? SupplierId { get; set; }
        public string? SupplierName { get; set; }
        /// <summary>MH-1.2: đơn giá NCC gợi ý (SupplierPick) – để ước tính tiền phần thiếu.</summary>
        public decimal? UnitPrice { get; set; }
        public List<PurchaseWeekCellModel> ListCell { get; set; } = [];
    }

    public class PurchaseWeekCellModel
    {
        public DateTime Date { get; set; }
        /// <summary>Cần (nhu cầu theo suất / dự báo, đơn vị cơ bản).</summary>
        public decimal Need { get; set; }
        /// <summary>MUA-01.1: món có định lượng / suất vượt ngưỡng dùng nguyên liệu này trong ngày (null = bình thường).</summary>
        public string? PortionWarning { get; set; }
        /// <summary>Đã có đơn mua duyệt / đã gửi giao ngày này (quy về đơn vị cơ bản).</summary>
        public decimal Approved { get; set; }
        /// <summary>Đã lên phiếu chờ duyệt (dòng dương) / phần giảm chờ duyệt (dòng âm, số dương).</summary>
        public decimal Pending { get; set; }
        public decimal PendingDecrease { get; set; }
        /// <summary>Thiếu chưa lên phiếu (gồm yêu cầu mua chờ Mua hàng).</summary>
        public decimal Short { get; set; }
        /// <summary>Dư (đã đặt nhiều hơn cần) chưa lên phiếu giảm.</summary>
        public decimal Surplus { get; set; }
        /// <summary>SCM-WEEK-NAV: đã nhận (phiếu nhập đã nghiệm thu / ghi sổ) – chỉ ngày đã qua / hôm nay.</summary>
        public decimal Received { get; set; }
        /// <summary>SHORT / SURPLUS / PENDING / OK / NONE.</summary>
        public string Status { get; set; } = "NONE";
        public List<PurchaseRequestSourceModel> ListRequest { get; set; } = [];
    }

    /// <summary>Yêu cầu mua (đề nghị Nháp – D-180 i) góp vào ô thiếu: nguồn + số.</summary>
    public class PurchaseRequestSourceModel
    {
        public Guid Id { get; set; }
        public Guid LineId { get; set; }
        public string? Number { get; set; }
        public string? SourceName { get; set; }
        public decimal Quantity { get; set; }
    }

    /// <summary>PM-1 (D-180 c): trang "Lập phiếu mua" – các dòng thiếu / dư điền sẵn theo ngày giao + NCC gợi ý, giá bảng giá.</summary>
    public class PurchaseSlipDraftModel
    {
        public DateTime Today { get; set; }
        public List<PurchaseWeekDayModel> ListDay { get; set; } = [];
        public List<PurchaseSlipDraftLineModel> ListLine { get; set; } = [];
        /// <summary>SCM4-E08-1: ngưỡng cảnh báo dòng bất thường (giao diện tính lại khi người dùng sửa số / đổi NCC).</summary>
        public PurchaseLineCheckRuleModel CheckRule { get; set; } = new();
        /// <summary>MH-1.3: hạt giống đã dùng – giao diện giữ và gửi lại khi tải lại phiếu.</summary>
        public int PickSeed { get; set; }
        /// <summary>MH-1.4: đơn vị đếm (Cái, Gói… – DecimalPrecision = 0): ô nhập làm tròn lên số nguyên.</summary>
        public List<Guid> ListCountUnitId { get; set; } = [];
        /// <summary>MH-1.5 (D-217 g): đơn đã gửi NCC còn gộp được (chưa nhận, chưa đóng) trong kỳ – phiếu có phần tăng cùng NCC × ngày phải chọn Gộp / Tách.</summary>
        public List<PurchaseSlipSentOrderModel> ListSentOrder { get; set; } = [];
    }

    public class PurchaseSlipSentOrderModel
    {
        public Guid PurchaseOrderId { get; set; }
        public string? Number { get; set; }
        public Guid SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public DateTime Date { get; set; }
        /// <summary>Số đã đặt từng nguyên liệu (để hiện "40 + 10 = 50").</summary>
        public List<PurchaseSlipSentLineModel> ListLine { get; set; } = [];
    }

    public class PurchaseSlipSentLineModel
    {
        public Guid IngredientId { get; set; }
        public decimal Quantity { get; set; }
        public Guid UnitId { get; set; }
    }

    /// <summary>MH-1.4 (D-217 e): thêm dòng trên trang Lập phiếu – danh sách nguyên liệu (khi chưa chọn) hoặc dòng NCC / giá từng ngày của nguyên liệu đã chọn.</summary>
    public class PurchaseSlipRowsModel
    {
        public List<PurchaseSlipIngredientOptionModel> ListIngredient { get; set; } = [];
        public List<PurchaseSlipDraftLineModel> ListLine { get; set; } = [];
    }

    public class PurchaseSlipIngredientOptionModel
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
        public Guid UnitId { get; set; }
        public string? UnitName { get; set; }
    }

    /// <summary>SCM4-E08-1: ngưỡng cảnh báo dòng mua bất thường (BusinessRules:PurchaseLine* – PROPOSED – BA/PO CONFIRM); 0 = tắt.</summary>
    public class PurchaseLineCheckRuleModel
    {
        public decimal PriceDeviationPct { get; set; }
        public decimal AmountMultiple { get; set; }
        public decimal AmountWarnMax { get; set; }
    }

    public class PurchaseSlipDraftLineModel
    {
        public DateTime Date { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public Guid UnitId { get; set; }
        public string? UnitName { get; set; }
        public decimal Need { get; set; }
        /// <summary>Đã có phiếu (đã duyệt + chờ duyệt).</summary>
        public decimal Covered { get; set; }
        /// <summary>Số điền sẵn: thiếu (dương) / dư (âm).</summary>
        public decimal Quantity { get; set; }
        public Guid? SupplierId { get; set; }
        public string? SupplierName { get; set; }
        /// <summary>Đơn giá quy về đơn vị của dòng (NCC đang chọn).</summary>
        public decimal? UnitPrice { get; set; }
        public List<PurchaseSlipSupplierOptionModel> ListSupplier { get; set; } = [];
        public List<PurchaseRequestSourceModel> ListRequest { get; set; } = [];
        /// <summary>SCM4-E08-1: giá bình quân các lần mua trước (cùng nguyên liệu × đơn vị dòng); null = chưa có lịch sử.</summary>
        public decimal? RefUnitPrice { get; set; }
        /// <summary>SCM4-E08-1: tiền dòng bình quân các lần mua trước.</summary>
        public decimal? RefAmount { get; set; }
        public int RefCount { get; set; }
        /// <summary>SCM4-E08-1: cảnh báo của số / giá điền sẵn (null = bình thường).</summary>
        public string? Warning { get; set; }
        /// <summary>MUA-01.1: món có định lượng / suất vượt ngưỡng ("Cá basa rim sa tế: Sa tế 1 lọ / suất, thường ≤ 0,2").</summary>
        public string? PortionWarning { get; set; }
        /// <summary>SCM4-E08-1: vì sao không có giá NCC (vd giá theo kg không quy đổi được sang Cái).</summary>
        public string? NoPriceReason { get; set; }
        /// <summary>MH-1.3 (D-217 f): căn cứ điền NCC (mã + chữ) – chỉ khi NCC của dòng là NCC hệ thống điền sẵn.</summary>
        public string? PickBasis { get; set; }
        public string? PickBasisText { get; set; }
        public decimal? PriceOverCheapestPct { get; set; }
        public string? PriceWarning { get; set; }
    }

    public class PurchaseSlipSupplierOptionModel
    {
        public Guid SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public decimal? UnitPrice { get; set; }
        public bool Suggested { get; set; }
        public bool Eligible { get; set; }
    }

    /// <summary>Dòng danh sách tab "Phiếu mua" / Phê duyệt › Phiếu mua.</summary>
    public class PurchaseSlipRowModel
    {
        public int STT { get; set; }
        public Guid Id { get; set; }
        public string? Number { get; set; }
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }
        public string? CreatedByName { get; set; }
        public List<DateTime> ListDate { get; set; } = [];
        public int GroupCount { get; set; }
        public int LineCount { get; set; }
        public decimal TotalAmount { get; set; }
        public bool HasDecrease { get; set; }
        /// <summary>PENDING / APPROVED / PARTIAL / REJECTED (PARTIAL = Đã duyệt + có nhóm từ chối; nhãn tính, không phải giá trị cột).</summary>
        public string Status { get; set; } = "PENDING";
        public string? StatusName { get; set; }
        public DateTime? FirstDate { get; set; }
        /// <summary>MH-1.6: lập từ (WEEK / DAY / HAND / REQ) + nhãn; phiếu cũ trống.</summary>
        public string? Source { get; set; }
        public string? SourceName { get; set; }
        /// <summary>MH-1.6: số đơn của phiếu cần gửi / báo NCC, số đơn NCC trễ hẹn.</summary>
        public int ToSendCount { get; set; }
        public int LateCount { get; set; }
    }

    /// <summary>Chi tiết phiếu mua: 4 ô tổng + bảng cây NCC × ngày giao → dòng hàng.</summary>
    /// <summary>MH-1.6 (D-217 c): số trên tab màn Mua hàng.</summary>
    public class PurchaseSlipTabsModel
    {
        public int All { get; set; }
        public int Pending { get; set; }
        public int ToSend { get; set; }
        public int Late { get; set; }
        /// <summary>MH-1.8 (D-217 j): dòng đề nghị của kho chờ kinh doanh tiếp nhận.</summary>
        public int Store { get; set; }
    }

    public class PurchaseSlipDetailModel
    {
        public PurchaseSlipRowModel Slip { get; set; } = new();
        public string? Note { get; set; }
        public DateTime? FirstDeadlineAt { get; set; }
        /// <summary>Người xem có quyền Duyệt phiếu mua và không phải người lập (D-163 K).</summary>
        public bool CanDecide { get; set; }
        /// <summary>Lý do không duyệt được (vd người lập), hiển thị dưới nút.</summary>
        public string? DecideBlockReason { get; set; }
        public List<PurchaseSlipGroupModel> ListGroup { get; set; } = [];
        /// <summary>SCM4-E08-1: cảnh báo dòng bất thường (giá lệch bình quân / tiền dòng lớn) – hiện đầu phiếu cho người lập và người duyệt.</summary>
        public List<string> ListWarning { get; set; } = [];
    }

    public class PurchaseSlipGroupModel
    {
        /// <summary>"&lt;SupplierId N&gt;|yyyy-MM-dd".</summary>
        public string Key { get; set; } = string.Empty;
        public Guid SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public DateTime Date { get; set; }
        public DateTime DeadlineAt { get; set; }
        public decimal Amount { get; set; }
        public bool HasDecrease { get; set; }
        /// <summary>MUA-01.2: dòng bất thường (định lượng công thức, hoặc tiền ≥ PurchaseLineAmountMultiple lần bình quân) – duyệt đơn này bắt buộc lý do.</summary>
        public List<string> ListReasonLine { get; set; } = [];
        /// <summary>Đơn của NCC × ngày này đã gửi NCC → phần duyệt sẽ là Đơn bổ sung / Báo giảm.</summary>
        public bool SentAlready { get; set; }
        /// <summary>PENDING / APPROVED / REJECTED.</summary>
        public string Decision { get; set; } = "PENDING";
        public string? DecisionName { get; set; }
        public string? Reason { get; set; }
        public string? PurchaseOrderNumber { get; set; }
        /// <summary>MH-1.6 (D-217 c): đơn mua của nhóm – thao tác gửi / xác nhận / báo thiếu / hẹn lại / đóng đơn ngay trên chi tiết phiếu.</summary>
        public Guid? PurchaseOrderId { get; set; }
        public string? OrderStatus { get; set; }
        public string? OrderStatusName { get; set; }
        /// <summary>Ngày giao hiện tại của đơn (khác <see cref="Date"/> khi đã hẹn lại).</summary>
        public DateTime? OrderDate { get; set; }
        public DateTime? SentAt { get; set; }
        public DateTime? ConfirmedAt { get; set; }
        /// <summary>Cần gửi / báo NCC: NEW / SUPPLEMENT / ADD / DECREASE; trống = không.</summary>
        public string? SendKind { get; set; }
        public string? SendKindName { get; set; }
        /// <summary>Đã gửi NCC, quá ngày giao mà chưa nhận đủ – "NCC trễ hẹn".</summary>
        public bool IsLate { get; set; }
        /// <summary>Đã có phiếu nhập (không hủy) – đóng đơn = Đóng (phần còn lại); chưa có = Hủy đơn (NCC không giao).</summary>
        public bool HasReceipt { get; set; }
        /// <summary>SCM4-E08-1: số dòng có cảnh báo trong nhóm.</summary>
        public int WarningCount { get; set; }
        public List<PurchaseSlipLineModel> ListLine { get; set; } = [];
    }

    public class PurchaseSlipLineModel
    {
        public Guid Id { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public decimal Quantity { get; set; }
        public string? UnitName { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal Amount { get; set; }
        /// <summary>SCM4-E08-1: lý do cảnh báo của dòng (null = bình thường).</summary>
        public string? Warning { get; set; }
        /// <summary>MH-1.3 (D-217 f): căn cứ chọn NCC lúc lập phiếu (vd "Hệ thống tự đề xuất · đắt hơn NCC rẻ nhất 5%") – hiện ở trang CEO duyệt.</summary>
        public string? PickBasisText { get; set; }
    }

    /// <summary>PM-1 (D-180 e): tab "Gửi NCC" – một dòng = 1 NCC × 1 ngày giao (gộp các phần đã duyệt chưa gửi).</summary>
    public class PurchaseSendBoardModel
    {
        public DateTime Today { get; set; }
        public string CutoffTime { get; set; } = "20:00";
        public int PendingSlipCount { get; set; }
        public List<PurchaseSendGroupModel> ListToSend { get; set; } = [];
        /// <summary>Đã gửi – chờ NCC xác nhận (ngày giao từ hôm nay).</summary>
        public List<PurchaseSendGroupModel> ListSent { get; set; } = [];
    }

    public class PurchaseSendGroupModel
    {
        public string Key { get; set; } = string.Empty;
        public Guid SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public string? SupplierPhone { get; set; }
        public string? SupplierEmail { get; set; }
        public DateTime Date { get; set; }
        public DateTime DeadlineAt { get; set; }
        public bool IsLate { get; set; }
        /// <summary>NEW (Đơn mới) / SUPPLEMENT (Đơn bổ sung) / DECREASE (Báo giảm).</summary>
        public string Kind { get; set; } = "NEW";
        public string? KindName { get; set; }
        public List<Guid> ListPurchaseOrderId { get; set; } = [];
        public List<string> ListPurchaseOrderNumber { get; set; } = [];
        /// <summary>Gộp từ phiếu PM-….</summary>
        public List<string> ListSlipNumber { get; set; } = [];
        public decimal TotalAmount { get; set; }
        public DateTime? SentAt { get; set; }
        public string? SentChannelName { get; set; }
        public string? SentByName { get; set; }
        public DateTime? ConfirmedAt { get; set; }
        public List<PurchaseSendLineModel> ListLine { get; set; } = [];
    }

    public class PurchaseSendLineModel
    {
        public Guid PurchaseOrderLineId { get; set; }
        public Guid PurchaseOrderId { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public decimal Quantity { get; set; }
        public string? UnitName { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Amount { get; set; }
        /// <summary>Báo giảm: số cũ → số mới.</summary>
        public string? ChangeText { get; set; }
    }
}

namespace AppDelicare.Model.Request.Custom
{
    public class PurchaseWeekPlanRequest
    {
        /// <summary>Ngày giao đầu (mặc định ngày mai).</summary>
        public DateTime? FromDate { get; set; }
        /// <summary>Số ngày (mặc định 9: từ mai tới Chủ nhật tuần sau khi hôm nay là Thứ 6).</summary>
        public int? Days { get; set; }
        public Guid? OrganizationUnitId { get; set; }
        /// <summary>MH-1.2: chỉ số đã chắc (đơn Đã chốt / Đã xác nhận) – dùng nội bộ để tách phần chưa chắc.</summary>
        public bool ConfirmedOnly { get; set; }
        /// <summary>MH-1.2: kèm cách ra số (món × suất × định lượng) mọi ngày.</summary>
        public bool IncludeDishUse { get; set; }
        /// <summary>MH-1.3 (D-217 f): hạt giống chọn NCC ngẫu nhiên – trống = máy chủ cấp mới (một lần mở phiếu); gửi lại khi tải lại để NCC không đổi.</summary>
        public int? PickSeed { get; set; }
    }

    /// <summary>MH-1.2 (D-217 b): tab Nguyên liệu ở Đăng ký suất tuần (FromDate – ToDate = tuần) / Đơn hàng theo ngày (FromDate = ToDate).</summary>
    public class MaterialGapRequest
    {
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public Guid? OrganizationUnitId { get; set; }
    }

    /// <summary>PM-1.1: gợi ý dòng trang Lập phiếu. Scope TOMORROW = ô thiếu ngày mai; ALL = mọi ô thiếu còn trong hạn; hoặc danh sách ô "IngredientId|yyyy-MM-dd" (ô dư → dòng giảm).</summary>
    public class PurchaseSlipDraftRequest : PurchaseWeekPlanRequest
    {
        public string? Scope { get; set; }
        public List<string>? ListCellKey { get; set; }
    }

    /// <summary>PM-1.1: lập phiếu mua – dòng (nguyên liệu, ngày giao, số, NCC). [FromBody] (danh sách lồng nhau).</summary>
    /// <summary>MH-1.4: ListIngredientId trống = trả danh sách nguyên liệu có giá NCC; có = dòng của các nguyên liệu đó cho từng ngày ListDay.</summary>
    public class PurchaseSlipRowsRequest
    {
        public List<Guid> ListIngredientId { get; set; } = [];
        public List<DateTime> ListDay { get; set; } = [];
        public int? PickSeed { get; set; }
    }

    public class PurchaseSlipCreateRequest
    {
        public string? Note { get; set; }
        /// <summary>MH-1.4 (D-217 c, d): nguồn lập – WEEK (theo tuần) · DAY (theo ngày) · HAND (lập tay, bắt buộc lý do) · REQ (từ đề nghị kho).</summary>
        public string? Source { get; set; }
        /// <summary>MH-1.4 (D-217 d): lý do lập tay – CEO đọc ở trang duyệt.</summary>
        public string? Reason { get; set; }
        /// <summary>MH-1.5 (D-217 g): lựa chọn Gộp / Tách cho từng NCC × ngày giao đã có đơn gửi NCC (bắt buộc, không chọn sẵn).</summary>
        public List<PurchaseSlipMergeChoiceInput> ListMerge { get; set; } = [];
        /// <summary>MH-1.3: hạt giống của lần mở phiếu (GetSlipDraft trả) – máy chủ tính lại căn cứ NCC đúng như lúc điền sẵn.</summary>
        public int? PickSeed { get; set; }
        public List<PurchaseSlipLineInput> ListLine { get; set; } = [];
        /// <summary>MH-1.8 (D-217 j): dòng đề nghị của kho đưa vào phiếu này (kể cả đề nghị cũ chưa có ngày cần, ngày chọn lúc lập phiếu) – đánh dấu đã lên phiếu.</summary>
        public List<Guid> ListRequestLineId { get; set; } = [];
    }

    public class PurchaseSlipMergeChoiceInput
    {
        public Guid SupplierId { get; set; }
        public DateTime Day { get; set; }
        /// <summary>MERGE (gộp vào đơn đã gửi) / SPLIT (tách đơn mới, giao chuyến khác).</summary>
        public string? Choice { get; set; }
    }

    public class PurchaseSlipLineInput
    {
        public Guid IngredientId { get; set; }
        public DateTime RequiredDate { get; set; }
        /// <summary>Dương = mua thêm; âm = giảm.</summary>
        public decimal Quantity { get; set; }
        public Guid? UnitId { get; set; }
        public Guid SupplierId { get; set; }
    }

    public class PurchaseSlipSearchRequest
    {
        public string? SearchText { get; set; }
        /// <summary>PENDING / APPROVED / PARTIAL / REJECTED; trống = tất cả.</summary>
        public string? Status { get; set; }
        /// <summary>MH-1.6 (D-217 c): tab màn Mua hàng – PENDING (Chờ duyệt) / SEND (Cần gửi NCC) / LATE (NCC trễ hẹn); trống = Tất cả.</summary>
        public string? Tab { get; set; }
        public DateTime? DeliveryDate { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    /// <summary>PM-1.2: duyệt / từ chối cả phiếu hoặc các nhóm NCC × ngày đã chọn. [FromBody].</summary>
    public class PurchaseSlipDecideRequest
    {
        public Guid Id { get; set; }
        public bool Approve { get; set; }
        /// <summary>Khóa nhóm "&lt;SupplierId N&gt;|yyyy-MM-dd"; trống = mọi nhóm còn chờ.</summary>
        public List<string> ListGroupKey { get; set; } = [];
        public string? Reason { get; set; }
    }

    /// <summary>PM-1.3: thao tác trên một nhóm gửi NCC (các đơn mua của NCC × ngày giao). [FromBody].</summary>
    public class PurchaseSendGroupRequest
    {
        public List<Guid> ListPurchaseOrderId { get; set; } = [];
        /// <summary>ZALO / EMAIL / PHONE / OTHER.</summary>
        public string? Channel { get; set; }
        public string? Note { get; set; }
    }

    /// <summary>PM-1.3: NCC báo thiếu một dòng đơn đã gửi → số NCC giao được; phần thiếu hiện lại trên kế hoạch.</summary>
    public class PurchaseSupplierShortRequest
    {
        public Guid PurchaseOrderLineId { get; set; }
        public decimal Quantity { get; set; }
        public string? Reason { get; set; }
    }
}
