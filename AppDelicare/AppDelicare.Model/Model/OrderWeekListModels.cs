namespace AppDelicare.Model.Model
{
    /// <summary>DKT-3.1 (D-211): danh sách tuần đăng ký suất – mỗi dòng là một tuần (Thứ Hai), đếm bằng chính hàm GetWeekOverview.</summary>
    public class OrderWeekListRequest
    {
        /// <summary>Năm (theo Thứ Hai hoặc Chủ nhật của tuần); trống = mọi năm.</summary>
        public int? Year { get; set; }
        /// <summary>all (mặc định) · making (Chưa bắt đầu + Đang lập) · closed (Đã chốt) · past (Đã qua).</summary>
        public string? Tab { get; set; }
        /// <summary>Tìm theo tên / mã khách, điểm giao, ngày (dd/MM) hoặc "tuần nn" – không dấu, không phân biệt hoa thường.</summary>
        public string? SearchText { get; set; }
        /// <summary>Lọc khách theo người phụ trách (Customer.UserAssignId); trống = mọi khách.</summary>
        public Guid? OwnerId { get; set; }
        /// <summary>PERF-1: true + OwnerId trống = nếu người gọi có phụ trách khách thì lọc luôn theo chính họ (mặc định "Khách tôi phụ trách" trong 1 lần gọi; MeIsOwner cho biết đã áp).</summary>
        public bool? Mine { get; set; }
        public Guid? BranchId { get; set; }
        /// <summary>KHT (D-228): chỉ các tuần có Thứ Hai trong [FromWeek, ToWeek] (trống = không giới hạn) – Kế hoạch tuần đọc 1 tuần / các tuần gần, không tính lại mọi tuần.</summary>
        public DateTime? FromWeek { get; set; }
        public DateTime? ToWeek { get; set; }
        public int Page { get; set; } = 1;
        /// <summary>Số tuần mỗi trang (≤ 500 – giao diện tải hết rồi phân trang tại chỗ).</summary>
        public int PageSize { get; set; } = 500;
    }

    public class OrderWeekListModel
    {
        public List<OrderWeekListItemModel> ListData { get; set; } = [];
        public int TotalRecords { get; set; }
        public int CountAll { get; set; }
        public int CountMaking { get; set; }
        public int CountClosed { get; set; }
        public int CountPast { get; set; }
        public List<int> ListYear { get; set; } = [];
        /// <summary>Thứ Hai tuần sau – nút "Làm tuần sau".</summary>
        public DateTime NextWeek { get; set; }
        /// <summary>Người phụ trách khách đang có hợp đồng (cho bộ lọc).</summary>
        public List<OrderWeekOwnerModel> ListOwner { get; set; } = [];
        /// <summary>Người đang xem có phụ trách khách nào không (giao diện mặc định lọc "Khách tôi phụ trách").</summary>
        public Guid? MeId { get; set; }
        public bool MeIsOwner { get; set; }
    }

    public class OrderWeekOwnerModel
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
        public int CustomerCount { get; set; }
    }

    public class OrderWeekListItemModel
    {
        public DateTime WeekStart { get; set; }
        public int WeekNo { get; set; }
        /// <summary>NEW · MAKING · CLOSED · PAST (như OrderWeekOverviewModel.WeekState).</summary>
        public string WeekState { get; set; } = "NEW";
        public string? WeekStateName { get; set; }
        public bool IsPast { get; set; }
        public bool IsCurrent { get; set; }
        public bool IsNext { get; set; }
        public int PointCount { get; set; }
        public int ConfirmedPoints { get; set; }
        public int EditPoints { get; set; }
        public int WaitPoints { get; set; }
        public int UnsentPoints { get; set; }
        public int NewPoints { get; set; }
        public int SentPoints { get; set; }
        public decimal TotalWeek { get; set; }
        /// <summary>Tổng suất tuần trước (cùng bộ lọc khách) và % chênh; null = tuần trước không có số.</summary>
        public decimal? PrevTotal { get; set; }
        public decimal? ChangePct { get; set; }
        public decimal? DeliveredTotal { get; set; }
        public decimal WeekAmount { get; set; }
        /// <summary>KHT-FIX-3 (D-232 n): tổng suất đang hiện ở bước 2 (số đơn + số gợi ý của ô chưa có đơn).</summary>
        public decimal ShownTotal { get; set; }
        /// <summary>Số liệu bước 4 rút gọn cho danh sách Kế hoạch tuần – chỉ dùng trong máy chủ, không trả ra API này (D-228 l).</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public WeekBoardModel? Board { get; set; }
        /// <summary>Bảng bước 2 đã đọc (dùng lại trong cùng yêu cầu, không trả ra).</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public OrderWeekOverviewModel? Overview { get; set; }
        public decimal ExtraTotal { get; set; }
        /// <summary>Số ô có yêu cầu sửa sau chốt đang chờ duyệt.</summary>
        public int PendingChangeCount { get; set; }
        public DateTime? CreatedAt { get; set; }
        public string? CreatedByName { get; set; }
        public bool CreatedBySystem { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedByName { get; set; }
        public int EditorCount { get; set; }
        public DateTime? WeekLockAt { get; set; }
        public DateTime? ClosedAt { get; set; }
        public int? AutoConfirmed { get; set; }
        /// <summary>Khi có ô tìm: khớp ở đâu ("Công ty A · 3 điểm · 1.250 suất").</summary>
        public string? MatchText { get; set; }
        /// <summary>Điểm giao của tuần (khách · điểm · suất) – giao diện tìm / ghi "Khớp tìm" tại chỗ.</summary>
        public List<OrderWeekListPointModel> ListPoint { get; set; } = [];
    }

    public class OrderWeekListPointModel
    {
        public Guid CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerCode { get; set; }
        public string? LocationName { get; set; }
        public decimal Total { get; set; }
    }
}
