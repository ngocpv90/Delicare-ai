using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement;
using FluentAssertions;

namespace AppDelicare.Tests.Sales
{
    /// <summary>CUST-1.A (D-205 f): bộ kiểm dùng chung form khách hàng + nhập Excel (Phần B) – không cần DB.</summary>
    public class CustomerRulesTests
    {
        private static readonly DateTime Today = new(2026, 12, 18);

        [Theory]
        [InlineData("0912 345 678", "0912345678", true)]
        [InlineData("+84 912.345.678", "0912345678", true)]
        [InlineData("(028) 3765-1122", "02837651122", true)]
        [InlineData("091234567", "091234567", false)]
        [InlineData("1912345678", "1912345678", false)]
        public void Phone_is_normalized_then_checked(string raw, string normalized, bool valid)
        {
            string? p = CustomerRules.NormalizePhone(raw);
            p.Should().Be(normalized);
            CustomerRules.IsPhone(p).Should().Be(valid);
        }

        [Fact]
        public void Main_fields_check_tax_by_type_and_four_required_fields()
        {
            CustomerRules.CheckMain(CustomerTypes.Business, "0312345678", "Cty A", "0912345678", "Q1", null, null, Today).Should().BeEmpty();
            CustomerRules.CheckMain(CustomerTypes.Business, "0312345678-001", "Cty A", "0912345678", "Q1", "a@b.vn", Today, Today).Should().BeEmpty();
            CustomerRules.CheckMain(CustomerTypes.Business, "031234567", "Cty A", "0912345678", "Q1", null, null, Today)
                .Should().ContainSingle(e => e.Field == "TaxCode" && e.Message == "MST gồm 10 số, hoặc dạng 0123456789-001");
            CustomerRules.CheckMain(CustomerTypes.Individual, "079123456789", "Nguyễn An", "0912345678", "Q1", null, null, Today).Should().BeEmpty();
            CustomerRules.CheckMain(CustomerTypes.Individual, "8012345678", "Nguyễn An", "0912345678", "Q1", null, null, Today).Should().BeEmpty();
            CustomerRules.CheckMain(CustomerTypes.Individual, "0312345678-001", "Nguyễn An", "0912345678", "Q1", null, null, Today)
                .Should().ContainSingle(e => e.Message == "CCCD 12 số hoặc MST cá nhân 10 số");
            var all = CustomerRules.CheckMain(CustomerTypes.Business, null, " ", null, null, "sai-email", Today.AddDays(1), Today);
            all.Select(e => e.Field).Should().Equal("TaxCode", "Name", "PhoneNumber", "Address", "Email", "RegistrationDate");
            all.Select(e => e.Message).Should().Contain(["Nhập mã số thuế", "Nhập tên doanh nghiệp", "Nhập số điện thoại", "Nhập địa chỉ", "Email không đúng định dạng"]);
        }

        [Fact]
        public void Roles_are_parsed_to_canonical_order_and_unknown_codes_are_reported()
        {
            CustomerRules.ParseRoles("contact, legal_rep", out var bad).Should().Equal("LEGAL_REP", "CONTACT");
            bad.Should().BeNull();
            CustomerRules.ParseRoles("OWNER;BOSS", out bad).Should().Equal("OWNER");
            bad.Should().Be("BOSS");
        }

        [Fact]
        public void Contacts_skip_blank_rows_pick_first_contact_as_primary_and_validate_each_row()
        {
            var errors = new List<CustomerRuleError>();
            var rows = CustomerRules.CheckContacts(CustomerTypes.Business,
            [
                new CustomerContactItemRequest { FullName = " Nguyễn Bình ", Roles = "LEGAL_REP,OWNER" },
                new CustomerContactItemRequest(),
                new CustomerContactItemRequest { FullName = "Trần Mai", Roles = "CONTACT", Phone = "+84 987 222 333" },
            ], errors);
            errors.Should().BeEmpty();
            rows.Should().HaveCount(2);
            rows[0].FullName.Should().Be("Nguyễn Bình");
            rows[0].IsPrimary.Should().BeFalse();
            rows[1].IsPrimary.Should().BeTrue("chưa chọn → người có vai trò Người liên hệ đầu tiên");
            rows[1].Phone.Should().Be("0987222333");

            errors.Clear();
            CustomerRules.CheckContacts(CustomerTypes.Business, [new CustomerContactItemRequest { FullName = "A", Roles = "OWNER" }], errors)[0].IsPrimary.Should().BeTrue("không có CONTACT → người đầu");
            errors.Should().BeEmpty();

            errors.Clear();
            CustomerRules.CheckContacts(CustomerTypes.Business,
            [
                new CustomerContactItemRequest { Phone = "0901234567", Roles = "CONTACT" },
                new CustomerContactItemRequest { FullName = "B", Roles = "CONTACT" },
                new CustomerContactItemRequest { FullName = "C", Position = "Kế toán" },
                new CustomerContactItemRequest { FullName = "D", Roles = "CONTACT", Phone = "123", Email = "x" },
            ], errors);
            errors.Select(e => e.Field).Should().Equal("ListContact[0].FullName", "ListContact[1].Phone", "ListContact[2].Roles", "ListContact[3].Phone", "ListContact[3].Email");
            errors[1].Message.Should().Be("Người liên hệ dòng 2: Cần SĐT hoặc email");

            errors.Clear();
            CustomerRules.CheckContacts(CustomerTypes.Individual, [new CustomerContactItemRequest { FullName = "Vợ", Roles = "CONTACT", Phone = "0901234567" }], errors);
            errors.Should().ContainSingle(e => e.Message == "Khách cá nhân không có người liên hệ – liên hệ trực tiếp qua điện thoại / email của khách");
        }

        [Fact]
        public void Locations_need_name_and_address_valid_window_and_at_most_one_default()
        {
            var errors = new List<CustomerRuleError>();
            var rows = CustomerRules.CheckLocations(
            [
                new CustomerLocationItemRequest { Name = "Trụ sở", Address = "Q1" },
                new CustomerLocationItemRequest { Name = "Cũ", Address = "Q2", Status = "inactive", IsDefault = true },
                new CustomerLocationItemRequest { Name = "Xưởng", Address = "Q3" },
            ], errors);
            errors.Should().BeEmpty();
            rows.Select(x => x.IsDefault).Should().Equal(true, false, false);
            rows[1].Status.Should().Be("Inactive");

            errors.Clear();
            CustomerRules.CheckLocations(
            [
                new CustomerLocationItemRequest { Name = "A", Address = "Q1", IsDefault = true },
                new CustomerLocationItemRequest { Name = "B", Address = "Q2", IsDefault = true },
                new CustomerLocationItemRequest { ContactName = "Mai" },
                new CustomerLocationItemRequest { Name = "C", Address = "Q3", DeliveryWindowFrom = new TimeSpan(12, 0, 0), DeliveryWindowTo = new TimeSpan(11, 0, 0) },
            ], errors);
            errors.Select(e => e.Field).Should().Equal("ListLocation[2].Name", "ListLocation[2].Address", "ListLocation[3].DeliveryWindowFrom", "ListLocation");
        }
    }
}
