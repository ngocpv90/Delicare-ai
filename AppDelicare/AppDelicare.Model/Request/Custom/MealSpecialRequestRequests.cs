namespace AppDelicare.Model.Request.Custom
{
    /// <summary>DLM-6 (D-230 k, l): gửi yêu cầu riêng của MỘT khách – mọi dòng của một lần gửi thành một thẻ duyệt.</summary>
    public class MealSpecialRequestCreateRequest
    {
        public Guid CustomerId { get; set; }
        /// <summary>PORTION (định lượng) / MENU (đổi menu).</summary>
        public string? RequestType { get; set; }
        public string? Reason { get; set; }
        public List<MealSpecialRequestItemRequest> ListItem { get; set; } = [];
    }

    /// <summary>Một điểm giao × ngày × bữa × món (PORTION) hoặc một điểm giao × ngày × bữa (MENU).</summary>
    public class MealSpecialRequestItemRequest
    {
        public Guid? DeliveryLocationId { get; set; }
        public DateTime MealDate { get; set; }
        public string? MealType { get; set; }
        public Guid? DishId { get; set; }
        /// <summary>Định lượng yêu cầu của 1 suất (gam, hoặc số cái với món theo cái).</summary>
        public decimal? RequestedSize { get; set; }
        /// <summary>Số suất áp; trống = toàn bộ suất của điểm giao trong bữa.</summary>
        public decimal? Portions { get; set; }
        public Guid? TargetMenuId { get; set; }
        public int? TargetOptionNo { get; set; }
    }

    public class MealSpecialRequestSearchRequest
    {
        public DateTime? WeekStart { get; set; }
        public Guid? CustomerId { get; set; }
        /// <summary>Trống = chờ duyệt, đã duyệt, không duyệt, hết hạn (không gồm đã bỏ, đã thay).</summary>
        public string? Status { get; set; }
    }

    /// <summary>Quyết, bỏ, hoàn tác: theo danh sách dòng hoặc cả đợt gửi.</summary>
    public class MealSpecialRequestActionRequest
    {
        public List<Guid> ListId { get; set; } = [];
        public Guid? SubmissionId { get; set; }
        /// <summary>Chỉ dùng khi quyết: true = duyệt, false = không duyệt.</summary>
        public bool Approve { get; set; }
        /// <summary>Câu trả lời – bắt buộc khi không duyệt.</summary>
        public string? Note { get; set; }
    }
}
