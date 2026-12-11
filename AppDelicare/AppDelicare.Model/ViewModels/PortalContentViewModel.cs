// PORTAL-CONTENT-1 (2026-12-08): dòng nội dung trang khách lẻ cho màn quản trị #/sal-portal-content.
#nullable enable
namespace AppDelicare.Model.ViewModels
{
	public class PortalContentViewModel : BaseViewModel
	{
		public string? SectionKey { get; set; }
		public string? Slug { get; set; }
		public string? Title { get; set; }
		public string? ContentJson { get; set; }
		public int? SortOrder { get; set; }
		public string? Status { get; set; }
		public DateTime? CreatedDate { get; set; }
		public DateTime? ModifiedDate { get; set; }
		/// <summary>Người sửa gần nhất (tên đăng nhập) – hiện "Cập nhật lần cuối".</summary>
		public string? ModifiedByName { get; set; }
	}
}
