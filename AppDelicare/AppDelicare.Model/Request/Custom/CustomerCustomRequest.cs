using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>
    /// CUST-1.A (D-205 h): 1 dòng bảng Người liên hệ của form khách hàng – khóa form <c>ListContact[i].FullName</c>…
    /// Có Id → sửa dòng đó; không Id → tạo mới. <see cref="Roles"/> = mã ngăn cách dấu phẩy LEGAL_REP / OWNER / CONTACT.
    /// </summary>
    public class CustomerContactItemRequest
    {
        public Guid? Id { get; set; }
        [MaxLength(500, ErrorMessage = "Họ tên người liên hệ tối đa 500 ký tự.")]
        public string? FullName { get; set; }
        [MaxLength(100, ErrorMessage = "Vai trò tối đa 100 ký tự.")]
        public string? Roles { get; set; }
        [MaxLength(255, ErrorMessage = "Chức vụ tối đa 255 ký tự.")]
        public string? Position { get; set; }
        [MaxLength(100, ErrorMessage = "SĐT người liên hệ tối đa 100 ký tự.")]
        public string? Phone { get; set; }
        [MaxLength(255, ErrorMessage = "Email người liên hệ tối đa 255 ký tự.")]
        public string? Email { get; set; }
        public bool? IsPrimary { get; set; }

        public bool IsEmpty => string.IsNullOrWhiteSpace(FullName) && string.IsNullOrWhiteSpace(Position) && string.IsNullOrWhiteSpace(Phone) && string.IsNullOrWhiteSpace(Email);
    }

    /// <summary>
    /// CUST-1.A (D-205 g, h): 1 dòng bảng Điểm giao hàng của form khách hàng – khóa form <c>ListLocation[i].Name</c>…
    /// Người nhận (khách DN) phải là người liên hệ (LOC-1 – anh duyệt Q1 18/12). Status Inactive = Ngừng dùng.
    /// </summary>
    public class CustomerLocationItemRequest
    {
        public Guid? Id { get; set; }
        [MaxLength(500, ErrorMessage = "Tên điểm giao tối đa 500 ký tự.")]
        public string? Name { get; set; }
        public string? Address { get; set; }
        [MaxLength(500, ErrorMessage = "Người nhận tối đa 500 ký tự.")]
        public string? ContactName { get; set; }
        [MaxLength(100, ErrorMessage = "SĐT nhận hàng tối đa 100 ký tự.")]
        public string? ContactPhone { get; set; }
        public TimeSpan? DeliveryWindowFrom { get; set; }
        public TimeSpan? DeliveryWindowTo { get; set; }
        public bool? IsDefault { get; set; }
        public string? Status { get; set; }

        public bool IsEmpty => string.IsNullOrWhiteSpace(Name) && string.IsNullOrWhiteSpace(Address) && string.IsNullOrWhiteSpace(ContactName)
            && string.IsNullOrWhiteSpace(ContactPhone) && DeliveryWindowFrom == null && DeliveryWindowTo == null;
    }
}
