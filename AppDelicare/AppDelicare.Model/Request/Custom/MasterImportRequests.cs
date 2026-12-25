using Microsoft.AspNetCore.Http;

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>NAP-1: tải tệp lên để kiểm tra (form-data).</summary>
    public class MasterImportCheckRequest
    {
        public IFormFile? File { get; set; }
    }

    /// <summary>NAP-1: đọc một nhóm dòng của kết quả kiểm tra (có trang).</summary>
    public class MasterImportRowsRequest
    {
        public Guid BatchId { get; set; }
        /// <summary>ERROR · WARN · ADD · EDIT.</summary>
        public string? Group { get; set; }
        /// <summary>Mã bảng 01 – 23; trống = mọi bảng.</summary>
        public string? Table { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    /// <summary>NAP-1: giữ một số khác thường kèm lý do; <see cref="Reason"/> trống = bỏ xác nhận.</summary>
    public class MasterImportConfirmRequest
    {
        public Guid BatchId { get; set; }
        public string? Key { get; set; }
        public string? Reason { get; set; }
    }

    /// <summary>NAP-1: gửi duyệt (đợt 3, 4), nạp (đợt 1, 2) hoặc duyệt và nạp (đợt 3, 4).</summary>
    public class MasterImportActionRequest
    {
        public Guid BatchId { get; set; }
        /// <summary>Đã sao lưu cơ sở dữ liệu – bắt buộc khi Load / Approve.</summary>
        public bool BackedUp { get; set; }
        public string? Note { get; set; }
    }

    /// <summary>NAP-1: trả lại – lý do bắt buộc.</summary>
    public class MasterImportReturnRequest
    {
        public Guid BatchId { get; set; }
        public string? Reason { get; set; }
    }

    /// <summary>NAP-1.7: số kế toán nhập tay để so giá trị tồn đầu kỳ.</summary>
    public class MasterImportBookValueRequest
    {
        public decimal? Amount { get; set; }
        public string? Note { get; set; }
    }
}
