using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>T45R: đổi cha / thứ tự của một menu (spec 3.4). Gửi danh sách trong body JSON.</summary>
    public class ObjectMenuOrderRequest
    {
        public Guid Id { get; set; }
        /// <summary>Menu cha; null = menu cấp 1.</summary>
        public Guid? ParentId { get; set; }
        public int OrderShow { get; set; }
    }

    /// <summary>
    /// UI-6.53.3 (D-144): một mục trong lần "Lưu thay đổi" của màn Cấu hình menu – trạng thái MỚI đầy đủ của mục (không phải phần chênh lệch).
    /// Không đổi MetaLink từ màn này.
    /// </summary>
    public class ObjectMenuBatchItem
    {
        [Required]
        public Guid Id { get; set; }
        /// <summary>Nhóm cha; null = nhóm / mục cấp 1.</summary>
        public Guid? ParentId { get; set; }
        public int OrderShow { get; set; }
        [MaxLength(200)]
        public string? Name { get; set; }
        [MaxLength(100)]
        public string? ShortName { get; set; }
        [MaxLength(50)]
        public string? IconName { get; set; }
        public bool IsActive { get; set; }
    }
}
