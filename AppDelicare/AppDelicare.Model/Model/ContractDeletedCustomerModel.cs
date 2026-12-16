namespace AppDelicare.Model.Model
{
    /// <summary>KH-TEST-1.1 (D-199 d – T7): khách đã xóa (xóa mềm) nhưng còn hợp đồng chưa xóa – danh sách Hợp đồng ẩn mặc định, hiện mã + tên cũ khi bật.</summary>
    public class ContractDeletedCustomerModel
    {
        public Guid CustomerId { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        public int ContractCount { get; set; }
    }
}
