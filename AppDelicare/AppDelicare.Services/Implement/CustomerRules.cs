using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using System.Text.RegularExpressions;

namespace AppDelicare.Services.Implement
{
    /// <summary>1 lỗi kiểm tra – <see cref="Field"/> = tên trường (TaxCode, Name, PhoneNumber, Address, Email, RegistrationDate, ListContact[i].Phone…).</summary>
    public sealed record CustomerRuleError(string Field, string Message);

    /// <summary>
    /// CUST-1.A (D-205 f): bộ kiểm hợp lệ DÙNG CHUNG cho form khách hàng (Customer/Insert · Update) và nhập Excel (Phần B).
    /// Chỉ quy tắc không cần DB: MST / CCCD theo loại, SĐT Việt Nam (chuẩn hóa), email, ngày cấp ĐKKD, bảng liên hệ (vai trò, ≤ 1 chính,
    /// CONTACT cần SĐT hoặc email, khách cá nhân không có liên hệ), bảng điểm giao (tên + địa chỉ, giờ nhận, ≤ 1 mặc định).
    /// Trùng MST / CCCD (cần DB) kiểm ở <c>CustomerService.CheckRules</c>. Giao diện (core/customer-form.js) dùng cùng regex.
    /// </summary>
    public static partial class CustomerRules
    {
        public const string LegalRep = "LEGAL_REP";
        public const string Owner = "OWNER";
        public const string Contact = "CONTACT";
        /// <summary>Thứ tự chuẩn khi lưu chuỗi vai trò.</summary>
        public static readonly string[] Roles = [LegalRep, Owner, Contact];

        public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        /// <summary>SĐT: bỏ khoảng trắng . - ( ), "+84" đầu → "0".</summary>
        public static string? NormalizePhone(string? phone)
        {
            if (Clean(phone) is not { } p) return null;
            p = PhoneSeparators().Replace(p, string.Empty);
            return p.StartsWith("+84", StringComparison.Ordinal) ? "0" + p[3..] : p;
        }

        /// <summary>SĐT Việt Nam sau chuẩn hóa: di động 10 số / số bàn có mã vùng 11 số, bắt đầu bằng 0.</summary>
        public static bool IsPhone(string? normalized) => normalized != null && PhoneRx().IsMatch(normalized);
        public static bool IsEmail(string? email) => email != null && EmailRx().IsMatch(email);
        public static bool IsBusinessTax(string? tax) => tax != null && BusinessTaxRx().IsMatch(tax);
        public static bool IsPersonalTax(string? tax) => tax != null && PersonalTaxRx().IsMatch(tax);
        public static bool IsIdentity(string? id) => id != null && IdentityRx().IsMatch(id);

        /// <summary>Chuỗi vai trò → danh sách mã chuẩn (thứ tự LEGAL_REP, OWNER, CONTACT); mã lạ → <paramref name="invalid"/>.</summary>
        public static List<string> ParseRoles(string? roles, out string? invalid)
        {
            invalid = null;
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (string raw in (roles ?? string.Empty).Split([',', ';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string code = raw.ToUpperInvariant();
                if (!Roles.Contains(code))
                {
                    invalid ??= raw;
                    continue;
                }
                set.Add(code);
            }
            return [.. Roles.Where(set.Contains)];
        }

        public static bool HasRole(string? roles, string role) => ParseRoles(roles, out _).Contains(role);

        /// <summary>
        /// Thông tin chính (4 trường bắt buộc: MST / CCCD, Tên, Điện thoại, Địa chỉ – D-205 c) + định dạng. <paramref name="taxOrId"/> = ô MST (DN) / ô "Số CCCD / MST cá nhân" (cá nhân).
        /// </summary>
        public static List<CustomerRuleError> CheckMain(string type, string? taxOrId, string? name, string? phoneNormalized, string? address, string? email,
            DateTime? registrationDate, DateTime today)
        {
            var e = new List<CustomerRuleError>();
            bool biz = type == CustomerTypes.Business;
            string? tax = Clean(taxOrId);
            if (tax == null) e.Add(new("TaxCode", biz ? ConstantHelper.Message.CustomerTaxRequired : ConstantHelper.Message.CustomerIdOrTaxRequired));
            else if (biz && !IsBusinessTax(tax)) e.Add(new("TaxCode", ConstantHelper.Message.CustomerBizTaxInvalid));
            else if (!biz && !IsPersonalTax(tax) && !IsIdentity(tax)) e.Add(new("TaxCode", ConstantHelper.Message.CustomerPersonTaxInvalid));
            if (Clean(name) == null) e.Add(new("Name", biz ? ConstantHelper.Message.CustomerNameRequired : ConstantHelper.Message.CustomerPersonNameRequired));
            if (phoneNormalized == null) e.Add(new("PhoneNumber", ConstantHelper.Message.CustomerPhoneRequired));
            else if (!IsPhone(phoneNormalized)) e.Add(new("PhoneNumber", ConstantHelper.Message.CustomerPhoneFormat));
            if (Clean(address) == null) e.Add(new("Address", ConstantHelper.Message.CustomerAddressRequired));
            if (Clean(email) is { } em && !IsEmail(em)) e.Add(new("Email", ConstantHelper.Message.CustomerEmailFormat));
            if (registrationDate?.Date > today.Date) e.Add(new("RegistrationDate", string.Format(ConstantHelper.Message.CustomerDateInFuture, "Ngày cấp ĐKKD")));
            return e;
        }

        /// <summary>
        /// Bảng người liên hệ: bỏ dòng trống, chuẩn hóa (trim, SĐT, vai trò), kiểm từng dòng; ≤ 1 liên hệ chính – chưa chọn → người CONTACT đầu tiên, không có thì người đầu.
        /// Khách cá nhân: có dòng → lỗi. Trả danh sách đã chuẩn hóa (sửa trực tiếp phần tử) theo thứ tự gửi lên.
        /// </summary>
        public static List<CustomerContactItemRequest> CheckContacts(string type, IEnumerable<CustomerContactItemRequest>? items, List<CustomerRuleError> errors)
        {
            var rows = (items ?? []).Where(x => x != null && !x.IsEmpty).ToList();
            if (rows.Count == 0) return rows;
            if (type != CustomerTypes.Business)
            {
                errors.Add(new("ListContact", ConstantHelper.Message.CustomerContactNotForIndividual));
                return rows;
            }
            for (int i = 0; i < rows.Count; i++)
            {
                var c = rows[i];
                string f = $"ListContact[{i}].";
                c.FullName = Clean(c.FullName);
                c.Position = Clean(c.Position);
                c.Email = Clean(c.Email);
                c.Phone = NormalizePhone(c.Phone);
                var roles = ParseRoles(c.Roles, out string? bad);
                c.Roles = roles.Count == 0 ? null : string.Join(",", roles);
                void Add(string field, string msg) => errors.Add(new(f + field, string.Format(ConstantHelper.Message.CustomerContactRow, i + 1, msg)));
                if (c.FullName == null) Add("FullName", ConstantHelper.Message.ContactNameRequired);
                if (bad != null) Add("Roles", string.Format(ConstantHelper.Message.ContactRoleInvalid, bad));
                else if (roles.Count == 0) Add("Roles", ConstantHelper.Message.ContactRoleRequired);
                if (c.Phone != null && !IsPhone(c.Phone)) Add("Phone", ConstantHelper.Message.ContactPhoneFormat);
                else if (roles.Contains(Contact) && c.Phone == null && c.Email == null) Add("Phone", ConstantHelper.Message.ContactNeedsPhoneOrEmail);
                if (c.Email != null && !IsEmail(c.Email)) Add("Email", ConstantHelper.Message.CustomerEmailFormat);
            }
            int primaries = rows.Count(x => x.IsPrimary == true);
            if (primaries > 1) errors.Add(new("ListContact", ConstantHelper.Message.ContactPrimaryTooMany));
            else if (primaries == 0)
            {
                (rows.FirstOrDefault(x => HasRole(x.Roles, Contact)) ?? rows[0]).IsPrimary = true;
            }
            rows.ForEach(x => x.IsPrimary ??= false);
            return rows;
        }

        /// <summary>
        /// Bảng điểm giao: bỏ dòng trống, chuẩn hóa, tên + địa chỉ bắt buộc, giờ nhận từ &lt; đến, SĐT; ≤ 1 mặc định (trong các điểm đang dùng) –
        /// chưa chọn → điểm đầu tiên. Khách cá nhân vẫn có điểm giao (D-205 d).
        /// </summary>
        public static List<CustomerLocationItemRequest> CheckLocations(IEnumerable<CustomerLocationItemRequest>? items, List<CustomerRuleError> errors)
        {
            var rows = (items ?? []).Where(x => x != null && !x.IsEmpty).ToList();
            for (int i = 0; i < rows.Count; i++)
            {
                var l = rows[i];
                string f = $"ListLocation[{i}].";
                l.Name = Clean(l.Name);
                l.Address = Clean(l.Address);
                l.ContactName = Clean(l.ContactName);
                l.ContactPhone = NormalizePhone(l.ContactPhone);
                l.Status = string.Equals(Clean(l.Status), "Inactive", StringComparison.OrdinalIgnoreCase) ? "Inactive" : "Active";
                void Add(string field, string msg) => errors.Add(new(f + field, string.Format(ConstantHelper.Message.CustomerLocationRow, i + 1, msg)));
                if (l.Name == null) Add("Name", ConstantHelper.Message.LocationNameRequired);
                if (l.Address == null) Add("Address", ConstantHelper.Message.LocationAddressRequired);
                if (l.ContactPhone != null && !IsPhone(l.ContactPhone)) Add("ContactPhone", ConstantHelper.Message.ContactPhoneFormat);
                if (l.DeliveryWindowFrom is { } from && l.DeliveryWindowTo is { } to && from >= to) Add("DeliveryWindowFrom", ConstantHelper.Message.LocationWindowInvalid);
            }
            var active = rows.Where(x => x.Status == "Active").ToList();
            rows.Where(x => x.Status != "Active").ToList().ForEach(x => x.IsDefault = false);
            int defaults = active.Count(x => x.IsDefault == true);
            if (defaults > 1) errors.Add(new("ListLocation", ConstantHelper.Message.LocationDefaultTooMany));
            else if (defaults == 0 && active.Count > 0) active[0].IsDefault = true;
            rows.ForEach(x => x.IsDefault ??= false);
            return rows;
        }

        [GeneratedRegex(@"^\d{10}(-\d{3})?$")]
        private static partial Regex BusinessTaxRx();
        [GeneratedRegex(@"^\d{10}$")]
        private static partial Regex PersonalTaxRx();
        [GeneratedRegex(@"^\d{12}$")]
        private static partial Regex IdentityRx();
        [GeneratedRegex(@"^0\d{9,10}$")]
        private static partial Regex PhoneRx();
        [GeneratedRegex(@"[\s.\-()]")]
        private static partial Regex PhoneSeparators();
        [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
        private static partial Regex EmailRx();
    }
}
