namespace AppDelicare.Model.Model
{
    /// <summary>FIX-E2E-1.2 (D-163 b – N1): kết quả 1 lượt quét hết hạn theo mốc nghiệp vụ.</summary>
    public class ApprovalExpireModel
    {
        /// <summary>Số yêu cầu duyệt chuyển Hết hạn.</summary>
        public int Expired { get; set; }
        /// <summary>Số yêu cầu còn trong hạn được cập nhật lại hạn = mốc (yêu cầu cũ mang hạn theo giờ).</summary>
        public int Rescheduled { get; set; }
        /// <summary>Số đơn khách lẻ Mới quá ngày nhận → Hết hạn.</summary>
        public int RetailExpired { get; set; }
        /// <summary>Số chứng từ đã hết hạn (yêu cầu duyệt + đơn khách lẻ).</summary>
        public List<string> ListNumber { get; set; } = [];
    }
}
