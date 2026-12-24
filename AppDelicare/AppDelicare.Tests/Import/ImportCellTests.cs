using AppDelicare.Services.Implement;
using ClosedXML.Excel;
using FluentAssertions;

namespace AppDelicare.Tests.Import
{
    /// <summary>NAP-1.1 (AC3): hàm đọc số dùng chung cho mọi chỗ nhập Excel – NAP-01 (125.000 → 125), NAP-02 (0,5 % → 50 %).</summary>
    public class ImportCellTests
    {
        private static string Text(XLCellValue value, string? format = null)
        {
            using var wb = new XLWorkbook();
            var cell = wb.AddWorksheet("S").Cell(1, 1);
            cell.Value = value;
            if (format != null) cell.Style.NumberFormat.Format = format;
            return ImportCell.Text(cell);
        }

        [Theory]
        [InlineData("125.000")]
        [InlineData("125,000")]
        [InlineData("1.234.567")]
        [InlineData("-12.500")]
        [InlineData("125 000")]
        [InlineData("125\u00a0000")]
        [InlineData("abc")]
        [InlineData("12kg")]
        public void Ambiguous_or_non_number_text_is_an_error(string raw) => ImportCell.TryDecimal(raw, out _).Should().BeFalse();

        [Theory]
        [InlineData("125000", 125000)]
        [InlineData("12,5", 12.5)]
        [InlineData("12.5", 12.5)]
        [InlineData("0,125", 0.125)]
        [InlineData("0.125", 0.125)]
        [InlineData("1.234,5", 1234.5)]
        [InlineData("1,234.5", 1234.5)]
        [InlineData("12.3456", 12.3456)]
        public void Clear_text_is_read(string raw, double expected)
        {
            ImportCell.TryDecimal(raw, out var v).Should().BeTrue();
            v.Should().Be((decimal)expected);
        }

        [Fact]
        public void Blank_is_null() { ImportCell.TryDecimal(" ", out var v).Should().BeTrue(); v.Should().BeNull(); }

        [Theory]
        [InlineData(125000, 125000)]
        [InlineData(12.345, 12.345)] // ô số thật có đúng 3 số lẻ KHÔNG phải số mơ hồ
        [InlineData(1234.567, 1234.567)]
        [InlineData(0.00001, 0.00001)]
        public void Numeric_cell_keeps_its_value(double cell, double expected)
        {
            ImportCell.TryDecimal(Text(cell), out var v).Should().BeTrue();
            v.Should().Be((decimal)expected);
        }

        [Theory]
        [InlineData(0.5, null, 0.5)]
        [InlineData(1, null, 1)]
        [InlineData(15, null, 15)]
        [InlineData(0.15, "0%", 15)]    // ô định dạng % của Excel: 15% lưu là 0,15
        [InlineData(0.005, "0.0%", 0.5)]
        public void Percent_cell(double cell, string? format, double expected)
        {
            ImportCell.TryPercent(Text(cell, format), out var v).Should().BeTrue();
            v.Should().Be((decimal)expected);
        }

        [Theory]
        [InlineData("15%", 15)]
        [InlineData("0,5", 0.5)]
        [InlineData("0,5 %", 0.5)]
        public void Percent_text(string raw, double expected)
        {
            ImportCell.TryPercent(raw, out var v).Should().BeTrue();
            v.Should().Be((decimal)expected);
        }
    }
}
