// PORTAL-CONTENT-1 (2026-12-08): 1 phần nội dung trang khách lẻ (#/sal-portal-content). Kiểm nghiệp vụ + chuẩn hóa ContentJson ở PortalContentService.
#nullable enable
using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Request
{
	public class PortalContentRequest : BaseRequest
	{
		/// <summary>COMPANY / HERO / HIGHLIGHTS / STEPS / ABOUT / MENU_NOTE / TEXTS / POLICY (PortalSections).</summary>
		[Required(ErrorMessage = "Vui lòng chọn phần nội dung.")]
		[MaxLength(30, ErrorMessage = "Phần nội dung tối đa 30 ký tự.")]
		public string? SectionKey { get; set; }
		/// <summary>Chỉ chính sách: đường dẫn /chinh-sach/&lt;slug&gt; – trống thì máy chủ tạo từ tên chính sách.</summary>
		[MaxLength(100, ErrorMessage = "Đường dẫn tối đa 100 ký tự.")]
		public string? Slug { get; set; }
		[MaxLength(255, ErrorMessage = "Tên tối đa 255 ký tự.")]
		public string? Title { get; set; }
		[Required(ErrorMessage = "Vui lòng nhập nội dung.")]
		public string? ContentJson { get; set; }
		public int? SortOrder { get; set; }
		/// <summary>Active (Đang hiển thị) / Inactive (Đang ẩn) – trống = Active.</summary>
		[MaxLength(30, ErrorMessage = "Trạng thái tối đa 30 ký tự.")]
		public string? Status { get; set; }
	}
}
