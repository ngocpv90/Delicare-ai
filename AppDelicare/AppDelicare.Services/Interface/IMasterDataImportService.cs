using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>
    /// T49: nạp dữ liệu danh mục ban đầu từ Excel – file mẫu từng danh mục và file vận hành thật (Rule Menu, Tổng hợp báo giá).
    /// Idempotent theo mã, kiểm tra từng dòng (dòng lỗi bỏ qua, báo rõ; dòng hợp lệ vẫn nạp).
    /// </summary>
    public interface IMasterDataImportService
    {
        public IResults<ImportTemplateModel> GetTemplateList();
        /// <summary>Màn hình cần quyền Import của loại file; null nếu không có loại này.</summary>
        public string? ScreenOf(string? tableName);
        /// <summary>File mẫu .xlsx (dòng tiêu đề + 1 dòng ví dụ [DEMO]); null nếu loại này không có mẫu.</summary>
        public byte[]? BuildTemplate(string? tableName);
        public Task<IResult<ImportResultModel>> Import(string? tableName, Stream file);
        /// <summary>KH-TEST-1.3 (D-199 h – T8): nhập từ trang khách (chỉ dòng của khách đó) + xem trước (dryRun – kiểm rồi hoàn tác).</summary>
        public Task<IResult<ImportResultModel>> Import(string? tableName, Stream file, Guid? lockCustomerId, bool dryRun);
        /// <summary>KH-TEST-1.3 (T8): mẫu điền sẵn mã khách.</summary>
        public byte[]? BuildTemplate(string? tableName, string? customerCode);
        public Task<byte[]?> BuildTemplateForCustomer(string? tableName, Guid customerId);
    }
}
