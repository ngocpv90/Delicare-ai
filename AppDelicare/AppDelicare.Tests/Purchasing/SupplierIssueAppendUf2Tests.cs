using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using FluentAssertions;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// QA2-E14-1 (UAT-FULL-2): tách lỗi sơ chế / QA Không đạt gộp vào sự cố NCC đang mở của cùng phiếu nhập – phải nối thêm nội dung (giờ + mô tả),
    /// nâng mức độ, đổi Nhiệt độ → Chất lượng; không lặp câu đã có.
    /// </summary>
    public class SupplierIssueAppendUf2Tests
    {
        [Fact]
        public void Append_keeps_old_text_adds_new_line_raises_severity_and_type()
        {
            var row = new SupplierIssue
            {
                Id = Guid.NewGuid(), IssueType = ReceivingCode.IssueTypeTemperature, Severity = ReceivingCode.SeverityMedium,
                Description = "Cải ngồng – nhận 50, đạt 50, trả 0",
            };
            var at = new DateTime(2026, 12, 14, 8, 26, 0);
            SupplierIssueRules.Append(row, ReceivingCode.IssueTypeQuality, ReceivingCode.SeverityMedium, "Phiếu sơ chế SC-1: Cải ngồng lỗi 1 – lá úng", at);
            SupplierIssueRules.Append(row, ReceivingCode.IssueTypeQuality, ReceivingCode.SeverityHigh, "QA Không đạt: Cải ngồng úng 30 %", at.AddMinutes(40));
            SupplierIssueRules.Append(row, ReceivingCode.IssueTypeQuality, ReceivingCode.SeverityMedium, "QA Không đạt: Cải ngồng úng 30 %", at.AddMinutes(50));

            row.Description.Should().Be("Cải ngồng – nhận 50, đạt 50, trả 0\n14/12 08:26 – Phiếu sơ chế SC-1: Cải ngồng lỗi 1 – lá úng\n14/12 09:06 – QA Không đạt: Cải ngồng úng 30 %");
            row.IssueType.Should().Be(ReceivingCode.IssueTypeQuality);
            row.Severity.Should().Be(ReceivingCode.SeverityHigh);
        }

        [Fact]
        public void Append_caps_description_at_2000_chars_keeping_newest()
        {
            var row = new SupplierIssue { IssueType = ReceivingCode.IssueTypeQuality, Severity = ReceivingCode.SeverityHigh, Description = new string('x', 1990) };
            SupplierIssueRules.Append(row, ReceivingCode.IssueTypeQuality, ReceivingCode.SeverityMedium, "lỗi mới nhất", new DateTime(2026, 12, 14, 9, 0, 0));
            row.Description!.Length.Should().Be(2000);
            row.Description.Should().EndWith("lỗi mới nhất");
            row.Severity.Should().Be(ReceivingCode.SeverityHigh);
        }
    }
}
