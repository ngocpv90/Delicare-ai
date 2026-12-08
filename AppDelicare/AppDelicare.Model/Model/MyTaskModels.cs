namespace AppDelicare.Model.Model
{
    /// <summary>
    /// KD-1.0 (D-165 b): một việc trong "Việc của tôi" – tính từ dữ liệu sẵn có theo vai trò + phạm vi người đăng nhập (không có bảng việc).
    /// </summary>
    public class MyTaskModel
    {
        /// <summary>Mã loại việc cố định (ORDER_NO_NUMBER, ORDER_UNCONFIRMED, BOT_PROPOSAL, APPROVE_ORDER_CHANGE, PO_TO_SEND…).</summary>
        public string Kind { get; set; } = string.Empty;
        /// <summary>Bộ cung cấp: SALES (NV kinh doanh) · SALES_HEAD (Trưởng KD / COO duyệt) · PURCHASE (Mua hàng) · WAREHOUSE (Kho).</summary>
        public string Source { get; set; } = string.Empty;
        /// <summary>Tên nhóm việc hiển thị (tiếng Việt).</summary>
        public string SourceName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        /// <summary>HIGH / NORMAL / LOW.</summary>
        public string Urgency { get; set; } = MyTaskUrgency.Normal;
        public DateTime? DueAt { get; set; }
        /// <summary>Loại đối tượng: CUSTOMER / ORDER / APPROVAL / PURCHASE_ORDER / STOCK.</summary>
        public string? ObjectType { get; set; }
        public Guid? ObjectId { get; set; }
        public string? ObjectNo { get; set; }
        public Guid? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        /// <summary>Hành động: INPUT (nhập số) / CONFIRM / APPROVE / SEND / OPEN.</summary>
        public string? ActionCode { get; set; }
        public string? ActionLabel { get; set; }
        /// <summary>API (khung cũ, không có tiền tố api/) – vd <c>Order/Confirm</c>, <c>ApprovalRequest/Decide</c>.</summary>
        public string? ActionApi { get; set; }
        public Dictionary<string, string> ActionParams { get; set; } = [];
        /// <summary>Đường dẫn màn nghiệp vụ để làm chi tiết (<c>#/crm-order?date=…</c>).</summary>
        public string? Link { get; set; }
        /// <summary>Người đăng nhập có quyền làm hành động này (false = chỉ xem / chờ người khác).</summary>
        public bool CanAct { get; set; }
    }

    public static class MyTaskUrgency
    {
        public const string High = "HIGH", Normal = "NORMAL", Low = "LOW";
        public static int Rank(string? u) => u == High ? 0 : u == Normal ? 1 : 2;
    }

    public class MyTaskBoardModel
    {
        public DateTime Now { get; set; }
        /// <summary>Ngày ăn đang chuẩn bị (ngày mai) và giờ chốt số của ngày đó.</summary>
        public DateTime MealDate { get; set; }
        public DateTime CutoffAt { get; set; }
        /// <summary>Bộ cung cấp việc người đăng nhập có (theo quyền).</summary>
        public List<string> ListSource { get; set; } = [];
        public List<MyTaskModel> ListTask { get; set; } = [];
        /// <summary>KD-1.5 (D-165 c): thanh tiến độ của NV kinh doanh (khách mình phụ trách, ngày ăn MealDate); null = không có nguồn Kinh doanh.</summary>
        public MyTaskSalesSummaryModel? Sales { get; set; }
        /// <summary>KD-1.5: việc đã làm hôm nay (mục "Đã xong") – từ nhật ký sẵn có (báo suất, duyệt, xác nhận đơn), mới nhất trước.</summary>
        public List<MyTaskDoneModel> ListDone { get; set; } = [];
    }

    public class MyTaskSalesSummaryModel
    {
        public int CustomerCount { get; set; }
        public int PointCount { get; set; }
        /// <summary>Điểm giao đã có số (có đơn chưa hủy).</summary>
        public int PointsWithNumber { get; set; }
        /// <summary>Khách đã báo suất (ghi "đã báo" – KD-1.3).</summary>
        public int NoticedCount { get; set; }
        /// <summary>Khách có số và mọi đơn đã xác nhận trở lên.</summary>
        public int ConfirmedCount { get; set; }
        public decimal Total { get; set; }
    }

    public class MyTaskDoneModel
    {
        public DateTime At { get; set; }
        public string Title { get; set; } = string.Empty;
    }

    /// <summary>KD-1.0 (D-165 k): tiến độ đội kinh doanh theo NV phụ trách – cùng nguồn Order/GetDay.</summary>
    public class MyTaskTeamModel
    {
        public DateTime MealDate { get; set; }
        public DateTime CutoffAt { get; set; }
        public List<MyTaskTeamMemberModel> ListMember { get; set; } = [];
    }

    public class MyTaskTeamMemberModel
    {
        public Guid? UserId { get; set; }
        public string? UserName { get; set; }
        public string? FullName { get; set; }
        public int CustomerCount { get; set; }
        public int PointCount { get; set; }
        /// <summary>Điểm giao đã có số (có đơn chưa hủy).</summary>
        public int PointsWithOrder { get; set; }
        /// <summary>Đơn đã xác nhận trở lên (Đã xác nhận / Đã chốt / Đang sản xuất / Đã giao).</summary>
        public int ConfirmedCount { get; set; }
        public int OrderCount { get; set; }
        public int AttentionCount { get; set; }
        /// <summary>KD-1.5 (D-165 k): khách đã được báo suất (KD-1.3).</summary>
        public int NoticedCount { get; set; }
    }
}
