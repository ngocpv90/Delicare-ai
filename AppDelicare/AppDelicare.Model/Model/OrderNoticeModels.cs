using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Model
{
    /// <summary>KD-1.3 (D-165 d): phiếu báo suất ngày mai – <c>Order/GetNotice</c>.</summary>
    public class OrderNoticeRequest
    {
        /// <summary>Ngày ăn (mặc định ngày mai).</summary>
        public DateTime? MealDate { get; set; }
        public Guid? BranchId { get; set; }
        /// <summary>Một khách (bảng nhanh "Tin báo suất"); trống = mọi khách.</summary>
        public Guid? CustomerId { get; set; }
        /// <summary>true = chỉ khách mình phụ trách (Customer.UserAssignId = người đang đăng nhập).</summary>
        public bool Mine { get; set; }
    }

    public class OrderNoticeModel
    {
        public DateTime MealDate { get; set; }
        public DateTime CutoffAt { get; set; }
        public int CustomerCount { get; set; }
        /// <summary>Khách có số (vào loạt sao chép được).</summary>
        public int WithNumberCount { get; set; }
        public int SentCount { get; set; }
        public int ConfirmedCount { get; set; }
        public List<OrderNoticeCustomerModel> ListCustomer { get; set; } = [];
    }

    public class OrderNoticeCustomerModel
    {
        public Guid CustomerId { get; set; }
        public string? CustomerCode { get; set; }
        public string? CustomerName { get; set; }
        public Guid? UserAssignId { get; set; }
        public decimal Total { get; set; }
        /// <summary>Có ít nhất một đơn còn hiệu lực có số suất &gt; 0 – không có số thì không vào loạt.</summary>
        public bool HasNumber { get; set; }
        /// <summary>Mọi đơn còn hiệu lực đã xác nhận trở đi.</summary>
        public bool Confirmed { get; set; }
        /// <summary>Tin soạn sẵn (null khi chưa có số).</summary>
        public string? Text { get; set; }
        public List<Guid> ListOrderId { get; set; } = [];
        /// <summary>TDM-4 (D-224 m): bữa có suất mà chưa có món ("Tối") – gửi tin phải xác nhận.</summary>
        public List<string> ListNoDish { get; set; } = [];
        /// <summary>Lần "Đã báo" gần nhất.</summary>
        public DateTime? NoticeAt { get; set; }
        public string? NoticeByName { get; set; }
        public string? NoticeChannel { get; set; }
        public string? NoticeChannelName { get; set; }
    }

    /// <summary>KD-1.3: KD đã sao chép tin và gửi khách – <c>Order/MarkNoticeSent</c> (nhiều khách một lần).</summary>
    public class OrderNoticeSentRequest
    {
        public DateTime? MealDate { get; set; }
        [Required]
        public List<Guid> ListCustomerId { get; set; } = [];
        /// <summary>ZALO (mặc định) · PHONE · EMAIL · DIRECT.</summary>
        [MaxLength(20)]
        public string? Channel { get; set; }
    }

    public class OrderNoticeSentModel
    {
        public int CustomerCount { get; set; }
        public int OrderCount { get; set; }
        public DateTime NoticeAt { get; set; }
        /// <summary>Khách bỏ qua (không có số / không thuộc quyền) kèm lý do.</summary>
        public List<string> ListSkipped { get; set; } = [];
    }
}
