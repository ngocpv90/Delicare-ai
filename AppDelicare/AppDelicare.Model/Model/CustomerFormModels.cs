using AppDelicare.Model.Entity;

namespace AppDelicare.Model.Model
{
    /// <summary>CUST-1.A (D-205 h): Customer/GetById – đầu khách (giữ nguyên các trường cũ) + người liên hệ + điểm giao cho form Sửa.</summary>
    public class CustomerDetailModel : Customer
    {
        public List<CustomerContact> ListContact { get; set; } = [];
        public List<CustomerLocationDetailModel> ListLocation { get; set; } = [];
    }

    /// <summary>CUST-1.A: điểm giao + cờ đã dùng (đơn / chuyến / đăng ký suất) – đã dùng thì form chỉ cho Ngừng dùng, không xóa.</summary>
    public class CustomerLocationDetailModel : CustomerDeliveryLocation
    {
        public bool IsUsed { get; set; }
    }

    /// <summary>CUST-1.A (D-205 h): Customer/CheckTaxCode – MST / CCCD đã có ở khách khác.</summary>
    public class CustomerTaxCheckModel
    {
        public string? TaxCode { get; set; }
        public bool Exists { get; set; }
        public Guid? CustomerId { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
    }

    /// <summary>CUST-1.A (D-205 i): kết quả tra cứu MST – điền tên, địa chỉ, ngày cấp ĐKKD + dòng liên hệ Đại diện pháp luật.</summary>
    public class TaxCodeLookupModel
    {
        public string? TaxCode { get; set; }
        public string? Name { get; set; }
        public string? Address { get; set; }
        public DateTime? RegistrationDate { get; set; }
        public string? RegistrationPlace { get; set; }
        public string? LegalRepresentative { get; set; }
        /// <summary>Nguồn dữ liệu (vd "Stub") – hiện dưới ô để người dùng biết chưa phải dữ liệu thật.</summary>
        public string? Source { get; set; }
    }
}
