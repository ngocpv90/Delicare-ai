using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>
    /// APR-1.3 / APR-UI-2.3 (D-145 d): duyệt / từ chối nhiều yêu cầu mọi loại (JSON – danh sách id). Từ chối bắt buộc <see cref="Note"/> (một lý do chung).
    /// Yêu cầu có cảnh báo chỉ được duyệt khi <see cref="AcknowledgeWarnings"/> = true (người duyệt đã tích "Tôi đã xem các cảnh báo trên").
    /// </summary>
    public class ApprovalBulkRequest
    {
        [Required]
        [MinLength(1)]
        [MaxLength(100)]
        public List<Guid> ListId { get; set; } = [];
        [MaxLength(1000)]
        public string? Note { get; set; }
        /// <summary>true = duyệt (mặc định – giữ hành vi cũ), false = từ chối.</summary>
        public bool Approve { get; set; } = true;
        /// <summary>Đã xác nhận xem cảnh báo của các yêu cầu có cảnh báo trong nhóm chọn.</summary>
        public bool AcknowledgeWarnings { get; set; }
    }

    /// <summary>APR-1.3: người gửi nhắc người duyệt cấp hiện tại qua bot.</summary>
    public class ApprovalRemindRequest
    {
        [Required]
        public Guid Id { get; set; }
    }
}
