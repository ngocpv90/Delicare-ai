namespace AppDelicare.Model.Helper
{
    /// <summary>T19 – trạng thái chuyến xe (STATUS_CATALOG: DeliveryRoute.Status, PROPOSED – BA/PO CONFIRM): Planned → (Loading) → InTransit → Completed.</summary>
    public static class DeliveryRouteStatus
    {
        public const string Planned = "Planned";
        /// <summary>Có trong STATUS_CATALOG; Pilot chưa dùng bước xếp hàng (DeliveryLoading) – Dispatch nhận cả Planned / Loading.</summary>
        public const string Loading = "Loading";
        public const string InTransit = "InTransit";
        public const string Completed = "Completed";

        public static string Label(string? status) => status switch
        {
            Planned => "Kế hoạch",
            Loading => "Đang xếp",
            InTransit => "Đang giao",
            Completed => "Hoàn thành",
            _ => status ?? string.Empty,
        };
    }

    /// <summary>T19 – trạng thái điểm dừng (STATUS_CATALOG: DeliveryStop.StopStatus): Planned → Arrived → Delivered / Failed.</summary>
    public static class DeliveryStopStatus
    {
        public const string Planned = "Planned";
        public const string Arrived = "Arrived";
        public const string Delivered = "Delivered";
        public const string Failed = "Failed";

        public static readonly string[] Closed = [Delivered, Failed];

        public static string Label(string? status) => status switch
        {
            Planned => "Kế hoạch",
            Arrived => "Đã đến",
            Delivered => "Đã giao",
            Failed => "Thất bại",
            _ => status ?? string.Empty,
        };
    }

    /// <summary>
    /// T19 – trạng thái đơn giao (DeliveryOrder.Status – chưa có trong STATUS_CATALOG, PROPOSED – BA/PO CONFIRM, GAP-DLV-02):
    /// Planned → InTransit → Delivered / Failed (đi cùng điểm dừng). Đơn giao Failed không còn hiệu lực → đơn hàng được xếp chuyến lại.
    /// </summary>
    public static class DeliveryOrderStatus
    {
        public const string Planned = "Planned";
        public const string InTransit = "InTransit";
        public const string Delivered = "Delivered";
        public const string Failed = "Failed";
        /// <summary>BE2.1 (spec 10.2 delivery-orders cancel): hủy đơn giao chưa xếp lên xe – suất trả lại đơn hàng (PROPOSED – BA/PO CONFIRM).</summary>
        public const string Cancelled = "Cancelled";

        /// <summary>Đơn giao còn hiệu lực (giữ suất của đơn hàng – phần còn lại mới được lập đơn giao / xếp chuyến).</summary>
        public static readonly string[] Active = [Planned, InTransit, Delivered];

        public static string Label(string? status) => status switch
        {
            Planned => "Kế hoạch",
            InTransit => "Đang giao",
            Delivered => "Đã giao",
            Failed => "Thất bại",
            Cancelled => "Hủy",
            _ => status ?? string.Empty,
        };
    }

    /// <summary>BE2.1 (spec 10.2 load) – trạng thái dòng xếp hàng lên xe (DeliveryLoading.Status – chưa có trong STATUS_CATALOG, PROPOSED – BA/PO CONFIRM).</summary>
    public static class DeliveryLoadingStatus
    {
        public const string Loaded = "Loaded";
        /// <summary>Dòng xếp hàng của đơn giao bị hủy / tách lại trước khi xuất phát.</summary>
        public const string Cancelled = "Cancelled";

        public static string Label(string? status) => status switch
        {
            Loaded => "Đã xếp lên xe",
            Cancelled => "Hủy",
            _ => status ?? string.Empty,
        };
    }

    /// <summary>
    /// BE2.1 (spec 10 – BRD) – trạng thái thực hiện giao (DeliveryExecution.Status): READY → LOADED → DISPATCHED → ARRIVED → DELIVERED / FAILED.
    /// Đơn giao chưa có dòng DeliveryExecution (chưa xếp hàng) hiển thị READY.
    /// </summary>
    public static class DeliveryExecutionStatus
    {
        public const string Ready = "READY";
        public const string Loaded = "LOADED";
        public const string Dispatched = "DISPATCHED";
        public const string Arrived = "ARRIVED";
        public const string Delivered = "DELIVERED";
        public const string Failed = "FAILED";
        public const string Cancelled = "CANCELLED";

        public static string Label(string? status) => status switch
        {
            Ready => "Chờ xếp hàng",
            Loaded => "Đã xếp lên xe",
            Dispatched => "Đang giao",
            Arrived => "Đã đến",
            Delivered => "Đã giao",
            Failed => "Thất bại",
            Cancelled => "Hủy",
            _ => status ?? string.Empty,
        };
    }

    /// <summary>
    /// BE2.1 (spec 10.1) – trạng thái lệnh đóng gói (PackingOrder.Status, PROPOSED – BA/PO CONFIRM):
    /// Planned → Packing (Start) → Packed (RecordResult); Planned → Cancelled (Cancel).
    /// </summary>
    public static class PackingOrderStatus
    {
        public const string Planned = "Planned";
        public const string Packing = "Packing";
        public const string Packed = "Packed";
        public const string Cancelled = "Cancelled";

        /// <summary>Lệnh còn hiệu lực (giữ số phần của mẻ).</summary>
        public static readonly string[] Active = [Planned, Packing, Packed];

        public static string Label(string? status) => status switch
        {
            Planned => "Kế hoạch",
            Packing => "Đang đóng gói",
            Packed => "Đã đóng gói",
            Cancelled => "Hủy",
            _ => status ?? string.Empty,
        };
    }

    /// <summary>T19 – trạng thái đối soát (STATUS_CATALOG: OrderReconciliation.Status): Open → Matched / Variance → Closed.</summary>
    public static class ReconciliationStatus
    {
        public const string Open = "Open";
        public const string Matched = "Matched";
        public const string Variance = "Variance";
        public const string Closed = "Closed";

        public static string Label(string? status) => status switch
        {
            Open => "Mở",
            Matched => "Khớp",
            Variance => "Chênh lệch",
            Closed => "Đóng",
            _ => status ?? string.Empty,
        };
    }

    /// <summary>T19 – trạng thái phản ánh (STATUS_CATALOG: CustomerComplaint.ComplaintStatus): Open → InProgress → Resolved → Closed; Rejected.</summary>
    public static class ComplaintStatus
    {
        public const string Open = "Open";
        public const string InProgress = "InProgress";
        public const string Resolved = "Resolved";
        public const string Closed = "Closed";
        public const string Rejected = "Rejected";

        /// <summary>Đã xong (không tính quá hạn SLA).</summary>
        public static readonly string[] Done = [Resolved, Closed, Rejected];

        public static string Label(string? status) => status switch
        {
            Open => "Mới",
            InProgress => "Đang xử lý",
            Resolved => "Đã xử lý",
            Closed => "Đóng",
            Rejected => "Từ chối",
            _ => status ?? string.Empty,
        };
    }

    /// <summary>
    /// T19 – mức độ phản ánh (BUSINESS_RULES §9: HIGH / MEDIUM / LOW, hạn 4 / 24 / 72 giờ). Lưu dạng <c>High / Medium / Low</c> cho khớp mặc định SQL (<c>N'Medium'</c>);
    /// tra hạn trong <c>BusinessRules:ComplaintSlaHours</c> không phân biệt hoa / thường.
    /// </summary>
    public static class ComplaintSeverity
    {
        public const string High = "High";
        public const string Medium = "Medium";
        public const string Low = "Low";

        /// <summary>Chuẩn hóa (HIGH / high / Cao…) → High / Medium / Low; trống → Medium; sai → null.</summary>
        public static string? Normalize(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return Medium;
            }
            return value.Trim().ToUpperInvariant() switch
            {
                "HIGH" or "CAO" => High,
                "MEDIUM" or "TRUNG BÌNH" or "TRUNG BINH" => Medium,
                "LOW" or "THẤP" or "THAP" => Low,
                _ => null,
            };
        }

        public static string Label(string? severity) => severity?.ToUpperInvariant() switch
        {
            "HIGH" => "Cao",
            "MEDIUM" => "Trung bình",
            "LOW" => "Thấp",
            _ => severity ?? string.Empty,
        };
    }

    /// <summary>T19 – mã dùng chung của giao vận (BUSINESS_RULES §7, §9).</summary>
    public static class DeliveryCode
    {
        /// <summary>TemperatureLog.MeasurementType của nhiệt độ giao (BUSINESS_RULES §7).</summary>
        public const string DeliveryMeasurement = "DELIVERY";
        /// <summary>DeliveryEvent.EventType: đo nhiệt độ (DeliveryStopId trống = lúc xuất phát; có = lúc bàn giao tại điểm).</summary>
        public const string EventTemperature = "TEMP_CHECK";
        public const string EventDispatched = "DISPATCHED";
        /// <summary>BE2.1: xếp hàng lên xe (DeliveryRoute/Load).</summary>
        public const string EventLoaded = "LOADED";
        public const string EventArrived = "ARRIVED";
        public const string EventDelivered = "DELIVERED";
        public const string EventFailed = "FAILED";
        /// <summary>BE3.1 (Catalog 193, GAP-F-05): tài xế ghi vị trí hiện tại (DeliveryEvent/RecordPosition) – không có GPS liên tục.</summary>
        public const string EventPosition = "POSITION";
        /// <summary>BOT-3.2 (D-72): đổi xe / tài xế của chuyến chưa xuất phát (DeliveryRoute/Reassign).</summary>
        public const string EventReassigned = "REASSIGNED";
        /// <summary>GV-1.1 (D-213 f): tài xế (hoặc điều phối làm thay) đếm và nhận suất lên xe trước khi xuất bến.</summary>
        public const string EventPicked = "PICKED";
        /// <summary>GV-1.2 (D-213 g, i): thu khay tại điểm giao (riêng với giao suất; ảnh biên bản bắt buộc).</summary>
        public const string EventTrayReturn = "TRAY_RETURN";
        /// <summary>GV-1.2 (D-213 l): khay còn ở điểm để lượt sau (lý do) – điểm vào danh sách Khay chờ thu.</summary>
        public const string EventTrayLeft = "TRAY_LEFT";
        /// <summary>GV-1.4 (D-213 l): kết thúc chuyến (điểm chưa giao → Cần giao lại).</summary>
        public const string EventFinished = "FINISHED";
        /// <summary>GV-1.4 (D-213 j): cập nhật lại số suất / khay đã xác nhận (lý do + ảnh mới).</summary>
        public const string EventCorrected = "CORRECTED";
        /// <summary>GV-1.6 (D-213 h): tài xế đếm lại suất trên xe khác số máy – Quantity = số chênh (đếm thật − số đã nhận), lý do ở Description.</summary>
        public const string EventRecount = "RECOUNT";
        /// <summary>GV-1.7 (D-213 e): đơn đổi số sau khi đã có chuyến – Quantity = số suất của điểm TRƯỚC khi đổi (nhãn "Đơn đổi a → b").</summary>
        public const string EventOrderChanged = "ORDER_CHANGED";
        /// <summary>GV-1.7 (D-213 e): Quản lý giao vận chọn "Giữ số kế hoạch" – Quantity = số suất giữ lại trên chuyến.</summary>
        public const string EventOrderKeep = "ORDER_KEEP";
        /// <summary>GV-1.10 (GAP-GV-04): đã xem / xử lý nhãn đơn đổi ("Cập nhật theo đơn") – nhãn tắt.</summary>
        public const string EventOrderAck = "ORDER_ACK";
        /// <summary>GAP-GV-04 (D-213 p2): mã lần thao tác do máy tài xế sinh khi lưu tạm lúc mất sóng – ExternalEventId = CLIENT:&lt;mã&gt;, gửi lại không ghi trùng.</summary>
        public const string ClientRefPrefix = "CLIENT:";

        /// <summary>GAP-GV-04: ExternalEventId cho mã thao tác của máy tài xế (chỉ chữ / số / gạch, ≤ 64 ký tự); không hợp lệ → null (bỏ qua chống trùng).</summary>
        public static string? ClientRef(string? clientEventId)
        {
            string? id = clientEventId?.Trim();
            return string.IsNullOrEmpty(id) || id.Length > 64 || !id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-') ? null : ClientRefPrefix + id;
        }

        /// <summary>BE3.1: nhãn DeliveryEvent.EventType cho timeline / bản đồ.</summary>
        public static string EventLabel(string? type) => type switch
        {
            EventLoaded => "Xếp hàng lên xe",
            EventDispatched => "Xuất phát",
            EventTemperature => "Đo nhiệt độ",
            EventArrived => "Đến điểm giao",
            EventDelivered => "Bàn giao",
            EventFailed => "Giao không thành công",
            EventPosition => "Vị trí xe",
            EventReassigned => "Đổi xe / tài xế",
            EventPicked => "Nhận suất lên xe",
            EventTrayReturn => "Thu khay",
            EventTrayLeft => "Khay để lượt sau",
            EventFinished => "Kết thúc chuyến",
            EventCorrected => "Cập nhật lại số",
            EventRecount => "Đếm lại trên xe",
            EventOrderChanged => "Đơn đổi số",
            EventOrderKeep => "Giữ số kế hoạch",
            EventOrderAck => "Cập nhật theo đơn",
            _ => type ?? string.Empty,
        };
        /// <summary>Tiền tố DeliveryEvent.ExternalEventId trỏ tới dòng TemperatureLog cùng lần đo (TemperatureLog không có cột chuyến / điểm – GAP-DLV-01).</summary>
        public const string TemperatureLogRef = "TemperatureLog:";
        public const string SourceManual = "MANUAL";
        /// <summary>DRV-TRACK-1: vị trí do máy tài xế tự gửi định kỳ khi đang chạy chuyến.</summary>
        public const string SourceAuto = "AUTO";

        /// <summary>ComplaintHistory.EventType.</summary>
        public const string ComplaintCreated = "CREATED";
        public const string ComplaintAssigned = "ASSIGNED";
        public const string ComplaintResolved = "RESOLVED";
        public const string ComplaintClosed = "CLOSED";
        public const string ComplaintRejected = "REJECTED";
        public const string ComplaintComment = "COMMENT";
        /// <summary>Phản ánh tự tạo khi bàn giao có suất bị từ chối (spec 10.3 pod).</summary>
        public const string ComplaintSourcePod = "POD";
        public const string ComplaintCategoryShortage = "SHORTAGE";

        /// <summary>Cơ sở tính tiền khi đối soát (BusinessRules:ReconciliationBillingBasis, PROPOSED – GAP-DLV-05).</summary>
        public const string BillingOrdered = "ORDERED";
        public const string BillingDelivered = "DELIVERED";
        public const string BillingAccepted = "ACCEPTED";
        public const string BillingServed = "SERVED";
        /// <summary>BIZ-1.4 (D-77 d, mặc định): suất khách ký nhận (POD) − suất trả lại / hủy do lỗi Delicare.</summary>
        public const string BillingReceived = "RECEIVED";

        /// <summary>BIZ-1.4: lý do trả lại / hủy do lỗi Delicare (giảm tiền). Khách không dùng hết KHÔNG thuộc nhóm này (không giảm tiền).</summary>
        public static readonly IReadOnlyDictionary<string, string> FaultReasons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["SHORTAGE"] = "Thiếu suất", ["DAMAGED"] = "Hỏng / đổ vỡ", ["TEMPERATURE"] = "Không đạt nhiệt độ", ["WRONG_DISH"] = "Sai món", ["QUALITY"] = "Chất lượng không đạt",
        };

        public static string BillingLabel(string? basis) => (basis ?? string.Empty).ToUpperInvariant() switch
        {
            BillingReceived => "Theo số khách nhận (trừ suất lỗi Delicare)",
            BillingServed => "Theo suất ăn thực tế",
            BillingOrdered => "Theo số đặt / chốt",
            BillingDelivered => "Theo số giao",
            BillingAccepted => "Theo số khách nhận",
            _ => basis ?? string.Empty,
        };

        /// <summary>
        /// BE2.1 (GAP-DLV-08) → GAP-COL-1 P2: số suất của đơn giao ở cột <c>DeliveryOrder.MealQuantity</c> (đã gán chuyến thì lấy <c>DeliveryStop.PlannedMealQty</c>).
        /// Thẻ cũ <c>[SUAT:n]</c> trong Note chỉ còn được bỏ khi hiển thị dữ liệu cũ.
        /// </summary>
        public const string MealTagPrefix = "[SUAT:";

        /// <summary>BE2.1: MealWasteRecord.WasteType khi đóng gói có suất hỏng / loại (ReferenceLists WasteType).</summary>
        public const string WastePacking = "PACKING_DAMAGE";
    }
}
