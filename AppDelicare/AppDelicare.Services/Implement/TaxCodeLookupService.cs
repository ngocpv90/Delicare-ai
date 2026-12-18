using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Microsoft.Extensions.Options;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// CUST-1.A (D-205 i): bản STUB của tra cứu MST – KHÔNG gọi API ngoài (anh chưa chọn nhà cung cấp – PROPOSED). Bật bằng TaxCodeLookup:Enabled = true
    /// thì trả dữ liệu mẫu gắn [DEMO] (để thử giao diện); tắt (mặc định) thì giao diện ẩn nút Tra cứu MST. Thay bằng lớp gọi nhà cung cấp thật khi anh chốt.
    /// </summary>
    public class TaxCodeLookupService(IOptionsMonitor<TaxCodeLookupOptions> options) : ITaxCodeLookupService
    {
        public bool Enabled => options.CurrentValue.Enabled;

        public Task<TaxCodeLookupModel?> LookupAsync(string taxCode)
        {
            if (!Enabled)
            {
                return Task.FromResult<TaxCodeLookupModel?>(null);
            }
            return Task.FromResult<TaxCodeLookupModel?>(new TaxCodeLookupModel
            {
                TaxCode = taxCode,
                Name = "[DEMO] Công ty theo MST " + taxCode,
                Address = "[DEMO] Địa chỉ đăng ký của MST " + taxCode,
                RegistrationDate = new DateTime(2015, 1, 15),
                RegistrationPlace = "[DEMO] Sở Kế hoạch và Đầu tư",
                LegalRepresentative = "[DEMO] Người đại diện " + taxCode[^3..],
                Source = options.CurrentValue.Provider,
            });
        }
    }
}
