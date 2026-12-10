using AppDelicare.Services.Implement;
using FluentAssertions;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// GAP-DMTC-4.10 (D-88 c): số lượng / nhiệt độ trong câu máy chủ tự ghi (thông báo, mô tả sự cố NCC, ghi chú nhận hàng) theo kiểu Việt Nam –
    /// dấu chấm ngăn nghìn, dấu phẩy thập phân, tối đa 4 chữ số lẻ, không thêm số 0 thừa.
    /// </summary>
    public class PurchasingRulesQtyTests
    {
        [Theory]
        [InlineData("0", "0")]
        [InlineData("5", "5")]
        [InlineData("2.5", "2,5")]
        [InlineData("-18.4", "-18,4")]
        [InlineData("1234.5", "1.234,5")]
        [InlineData("1250000", "1.250.000")]
        [InlineData("0.12345", "0,1235")]
        [InlineData("10.0000", "10")]
        public void Qty_formats_vietnamese(string input, string expected)
        {
            PurchasingRules.Qty(decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture)).Should().Be(expected);
        }
    }
}
