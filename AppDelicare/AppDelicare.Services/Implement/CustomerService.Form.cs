using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// CUST-1.A (D-205 c–i): form Tạo / Sửa khách hàng mới – 4 trường bắt buộc, bảng Người liên hệ (nhiều vai trò, chỉ khách DN) + bảng Điểm giao
    /// lưu cùng 1 transaction của <see cref="Save"/>. Thôi ghi cột cũ LegalRepresentativeName / ContactPerson* (giữ cột tới CUST-1-DROP).
    /// Bên gọi cũ (full-flow, nhập dữ liệu gốc, test) gửi ContactPersonName / LegalRepresentativeName / FirstLocation khi THÊM MỚI → đổi thành dòng liên hệ / điểm giao.
    /// </summary>
    public partial class CustomerService
    {
        private const string ActiveStatus = "Active";
        private const string InactiveStatus = "Inactive";

        /// <summary>MA-1.2: Code / CIF gửi lên bị bỏ qua – máy chủ sinh KHB- / KHC- theo loại (D-63 g–h); CompanyId theo người tạo.</summary>
        private async Task<string> Insert(CustomerRequest request, string typeSave)
        {
            FoldLegacy(request);
            var invalid = await CheckRules(request, null);
            if (!string.IsNullOrEmpty(invalid))
            {
                return invalid;
            }
            var insert = _mapper.Map<Customer>(request);
            ClearLegacyColumns(insert, null);
            insert.Code = await _documentNumberService.NextCodeAsync(CodeKind(request.CustomerType));
            insert.CIF = insert.Code;
            insert.CompanyId = await CreatorCompanyAsync() ?? request.CompanyId;
            // D-205 c: NV phụ trách mặc định = người tạo (tài khoản đang thao tác).
            if (insert.UserAssignId == null && _currentActor.Actor is { } actor && actor.UserId != Guid.Empty
                && await _unitOfWork.DbContext.User.AsNoTracking().AnyAsync(x => x.Id == actor.UserId && !x.IsDeleted && x.IsActive && !x.IsAdmin))
            {
                insert.UserAssignId = actor.UserId;
            }
            _unitOfWork.CustomerRepository.Add(insert);
            await _unitOfWork.CustomerRepository.CommitAsync(typeSave);
            _createdCode = insert.Code;

            var (contactCount, contactError) = await SaveContactsAsync(insert, request);
            if (contactError != null) return contactError;
            var (locationCount, _, locationError) = await SaveLocationsAsync(insert, request);
            if (locationError != null) return locationError;
            if (contactCount > 0) _createdExtras.Add(contactCount == 1 && insert.CustomerType == CustomerTypes.Business && request.ListContact == null
                ? ConstantHelper.Message.CustomerCreatedPrimaryContact : string.Format(ConstantHelper.Message.CustomerCreatedContacts, contactCount));
            if (locationCount > 0) _createdExtras.Add(string.Format(ConstantHelper.Message.CustomerCreatedLocations, locationCount));
            return string.Empty;
        }

        /// <summary>
        /// MA-1.2: Code, CIF không đổi khi sửa. Đổi loại (D-63 i): khách chưa có hợp đồng / đơn → cấp mã mới theo loại mới; đã có → báo lỗi.
        /// CUST-1.A: bảng liên hệ / điểm giao chỉ đồng bộ khi form gửi (ListContact / SaveContacts…) – bên gọi chỉ sửa đầu khách không mất dòng.
        /// </summary>
        private async Task<string> Update(CustomerRequest request, string typeSave)
        {
            if (CustomerExternalData.Validate(request.ExternalData) is { } externalError)
            {
                return externalError;
            }
            var exist = request.Id == null ? null : _unitOfWork.CustomerRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
            if (exist == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            var invalid = await CheckRules(request, exist);
            if (!string.IsNullOrEmpty(invalid))
            {
                return invalid;
            }
            string oldType = CustomerTypes.Effective(exist.CustomerType);
            string? code = exist.Code, cif = exist.CIF;
            Guid? companyId = exist.CompanyId ?? request.CompanyId;
            if (request.CustomerType != oldType)
            {
                var db = _unitOfWork.DbContext;
                Guid id = exist.Id;
                if (await db.Contract.AnyAsync(x => x.CustomerId == id && !x.IsDeleted) || await db.Order.AnyAsync(x => x.CustomerId == id && !x.IsDeleted))
                {
                    return string.Format(ConstantHelper.Message.CustomerTypeLocked, exist.Code);
                }
                code = await _documentNumberService.NextCodeAsync(CodeKind(request.CustomerType));
                cif = code;
                Log.Information(string.Concat("[", GetType().Name, "]", " Update: ", string.Format(ConstantHelper.Message.CustomerTypeChanged, exist.Code, code)));
                // D-205 d: chuyển sang Cá nhân → bỏ người liên hệ (form đã hỏi xác nhận) dù form không gửi bảng.
                if (request.CustomerType == CustomerTypes.Individual)
                {
                    request.SaveContacts = true;
                    request.ListContact = null;
                }
            }
            string? oldExternal = exist.ExternalData;
            var legacy = (exist.LegalRepresentativeName, exist.ContactPersonName, exist.ContactPersonPhone, exist.ContactPersonEmail);
            var update = _mapper.Map(request, exist);
            ClearLegacyColumns(update, legacy);
            // BIZ-3.6: ExternalData gộp khóa (không ghi đè cả cột): trống = giữ nguyên; khóa = null → bỏ khóa.
            update.ExternalData = CustomerExternalData.Merge(oldExternal, request.ExternalData);
            update.Code = code;
            update.CIF = cif;
            update.CompanyId = companyId;
            _unitOfWork.CustomerRepository.Update(update);
            await _unitOfWork.CustomerRepository.CommitAsync(typeSave);

            var (contactCount, contactError) = await SaveContactsAsync(update, request);
            if (contactError != null) return contactError;
            var (locationCount, stopped, locationError) = await SaveLocationsAsync(update, request);
            if (locationError != null) return locationError;
            if (request.SaveContacts == true || request.ListContact != null || request.SaveLocations == true || request.ListLocation != null)
            {
                _updatedMessage = string.Format(ConstantHelper.Message.CustomerUpdatedSummary, contactCount, locationCount)
                    + (stopped > 0 ? " · " + string.Format(ConstantHelper.Message.LocationStopped, stopped) : string.Empty);
            }
            return string.Empty;
        }

        /// <summary>CUST-1.A: thông báo thành công khi Sửa có bảng liên hệ / điểm giao.</summary>
        private string? _updatedMessage;

        /// <summary>
        /// Bên gọi cũ khi THÊM MỚI (không gửi bảng): LegalRepresentativeName → LEGAL_REP, ContactPersonName / Phone / Email → CONTACT (liên hệ chính),
        /// trùng tên → 1 dòng 2 vai trò (như script chuyển dữ liệu); FirstLocation → dòng điểm giao. Khách cá nhân: bỏ qua cột cũ.
        /// </summary>
        private static void FoldLegacy(CustomerRequest request)
        {
            bool biz = CustomerTypes.Normalize(request.CustomerType) == CustomerTypes.Business;
            if (biz && request.ListContact == null && request.SaveContacts != true)
            {
                string? rep = CustomerRules.Clean(request.LegalRepresentativeName), cp = CustomerRules.Clean(request.ContactPersonName);
                var list = new List<CustomerContactItemRequest>();
                if (cp != null)
                {
                    bool same = rep != null && string.Equals(rep, cp, StringComparison.OrdinalIgnoreCase);
                    list.Add(new CustomerContactItemRequest { FullName = cp, Phone = request.ContactPersonPhone, Email = request.ContactPersonEmail, IsPrimary = true,
                        Roles = same ? $"{CustomerRules.LegalRep},{CustomerRules.Contact}" : CustomerRules.Contact });
                    if (same) rep = null;
                }
                if (rep != null)
                {
                    list.Insert(0, new CustomerContactItemRequest { FullName = rep, Roles = CustomerRules.LegalRep, IsPrimary = false });
                }
                if (list.Count > 0) request.ListContact = list;
            }
            if (request.ListLocation == null && request.SaveLocations != true && request.FirstLocation is { IsEmpty: false } first)
            {
                request.ListLocation =
                [
                    new CustomerLocationItemRequest { Name = first.Name, Address = first.Address, DeliveryWindowFrom = first.DeliveryWindowFrom, DeliveryWindowTo = first.DeliveryWindowTo,
                        ContactName = biz ? CustomerRules.Clean(request.ContactPersonName) : null, ContactPhone = biz ? request.ContactPersonPhone : null, IsDefault = true },
                ];
            }
        }

        /// <summary>D-205 e: thôi ghi cột cũ – thêm mới để trống, sửa giữ nguyên giá trị đang có (xóa cột ở CUST-1-DROP).</summary>
        private static void ClearLegacyColumns(Customer c, (string? Rep, string? Name, string? Phone, string? Email)? keep)
        {
            c.LegalRepresentativeName = keep?.Rep;
            c.ContactPersonName = keep?.Name;
            c.ContactPersonPhone = keep?.Phone;
            c.ContactPersonEmail = keep?.Email;
        }

        /// <summary>
        /// MA-1.2 + CUST-1.A (D-205 c, f; Q2 anh duyệt 18/12): chuẩn hóa + kiểm theo loại, sửa trực tiếp <paramref name="request"/>.
        /// DN: Tên = LegalName (hoặc Name), Tên giao dịch trống = tên DN (cột DisplayName NOT NULL); MST 10 số / 10-3 số.
        /// Cá nhân: 1 ô "Số CCCD / MST cá nhân" (gửi ở TaxCode hoặc IdentityNumber) – 12 số → IdentityNumber, 10 số → TaxCode;
        /// Họ tên = Name (+ LegalName), máy chủ tách Họ / Tên vào LastName / FirstName cho chỗ cũ đọc. Trả thông báo lỗi đầu tiên.
        /// </summary>
        private async Task<string> CheckRules(CustomerRequest request, Customer? exist)
        {
            string? type = CustomerTypes.Normalize(request.CustomerType);
            if (type == null)
            {
                return ConstantHelper.Message.CustomerTypeInvalid;
            }
            request.CustomerType = type;
            request.Status = string.IsNullOrWhiteSpace(request.Status) ? (exist?.Status ?? ActiveStatus) : request.Status.Trim();
            if (request.Status is not (ActiveStatus or InactiveStatus))
            {
                return ConstantHelper.Message.CustomerStatusInvalid;
            }
            request.PhoneNumber = CustomerRules.NormalizePhone(CustomerRules.Clean(request.PhoneNumber) ?? request.Phone);
            request.Phone = null;
            request.Email = CustomerRules.Clean(request.Email);
            request.TaxCode = CustomerRules.Clean(request.TaxCode);
            request.IdentityNumber = CustomerRules.Clean(request.IdentityNumber);
            request.Address = CustomerRules.Clean(request.Address);
            DateTime today = clock.Today;
            bool biz = type == CustomerTypes.Business;
            string? name;
            string? taxOrId;
            if (biz)
            {
                request.FirstName = request.LastName = request.Gender = request.IdentityNumber = request.IdentityPlace = request.Occupation = null;
                request.DateOfBirth = request.IdentityDate = null;
                name = CustomerRules.Clean(request.LegalName) ?? CustomerRules.Clean(request.Name);
                taxOrId = request.TaxCode;
            }
            else
            {
                request.BusinessRegistrationNumber = request.RegistrationPlace = request.Industry = request.CompanySize = null;
                request.RegistrationDate = null;
                string? lastFirst = CustomerRules.Clean(string.Join(" ", new[] { CustomerRules.Clean(request.LastName), CustomerRules.Clean(request.FirstName) }.Where(x => x != null)));
                name = CustomerRules.Clean(request.Name) ?? lastFirst ?? CustomerRules.Clean(request.LegalName);
                // Q2: một ô – 12 số là CCCD, 10 số là MST cá nhân; bên gọi cũ gửi riêng IdentityNumber vẫn nhận.
                if (request.TaxCode != null && CustomerRules.IsIdentity(request.TaxCode))
                {
                    request.IdentityNumber = request.TaxCode;
                    request.TaxCode = null;
                }
                taxOrId = request.TaxCode ?? request.IdentityNumber;
            }
            var errors = CustomerRules.CheckMain(type, taxOrId, name, request.PhoneNumber, request.Address, request.Email, request.RegistrationDate, today);
            if (!biz && request.IdentityNumber != null && request.TaxCode != null && !CustomerRules.IsIdentity(request.IdentityNumber))
            {
                errors.Add(new("TaxCode", ConstantHelper.Message.CustomerPersonTaxInvalid));
            }
            // Bảng liên hệ / điểm giao (kiểm trước khi ghi – lỗi → không ghi gì).
            request.ListContact = request.ListContact == null && request.SaveContacts != true ? null : CustomerRules.CheckContacts(type, request.ListContact, errors);
            request.ListLocation = request.ListLocation == null && request.SaveLocations != true ? null : CustomerRules.CheckLocations(request.ListLocation, errors);
            if (errors.Count > 0)
            {
                return errors[0].Message;
            }
            if (biz && request.ListLocation != null && await CheckRecipientsAsync(request, exist) is { } recipientError)
            {
                return recipientError;
            }

            // D-63 g: chi nhánh phục vụ – bắt buộc khi đã khai báo chi nhánh; đúng 1 chi nhánh → tự gán (FIX-E2E-1.1).
            var branchIds = await _unitOfWork.DbContext.OrganizationUnit.AsNoTracking()
                .Where(x => !x.IsDeleted && x.UnitType == OrganizationUnitService.BranchType).Select(x => x.Id).Take(2).ToListAsync();
            if (request.BranchId == null && branchIds.Count == 1)
            {
                request.BranchId = branchIds[0];
            }
            if (request.BranchId == null && branchIds.Count > 0)
            {
                return string.Format(ConstantHelper.Message.CustomerFieldRequired, CustomerTypes.Title(type).ToLowerInvariant(), "Chi nhánh phục vụ");
            }

            if (biz)
            {
                request.LegalName = name;
                request.Name = name;
                request.DisplayName = CustomerRules.Clean(request.DisplayName) ?? name;
                request.BusinessRegistrationNumber = CustomerRules.Clean(request.BusinessRegistrationNumber) ?? request.TaxCode;
                string tax = request.TaxCode!;
                var dup = await _unitOfWork.CustomerRepository.GetAll().AsNoTracking()
                    .Where(x => x.TaxCode == tax && x.Id != request.Id && !x.IsDeleted && x.CustomerType != CustomerTypes.Individual)
                    .Select(x => new { x.Code, x.Name }).FirstOrDefaultAsync();
                if (dup != null)
                {
                    return string.Format(ConstantHelper.Message.CustomerTaxExistWithName, tax, dup.Code, dup.Name);
                }
            }
            else
            {
                request.Name = name;
                request.LegalName = name;
                request.DisplayName = name;
                // Tách Họ / Tên cho chỗ cũ đọc (LastName = phần trước từ cuối, FirstName = từ cuối) – chỉ khi bên gọi không gửi riêng.
                if (CustomerRules.Clean(request.FirstName) == null || CustomerRules.Clean(request.LastName) == null || CustomerRules.Clean(request.Name) != null)
                {
                    int cut = name!.LastIndexOf(' ');
                    request.LastName = cut > 0 ? name[..cut].Trim() : null;
                    request.FirstName = cut > 0 ? name[(cut + 1)..].Trim() : name;
                }
                if (request.DateOfBirth?.Date > today)
                {
                    return string.Format(ConstantHelper.Message.CustomerDateInFuture, "Ngày sinh");
                }
                if (request.IdentityDate is { } idDate && (idDate.Date > today || (request.DateOfBirth is { } dob && idDate.Date < dob.Date)))
                {
                    return ConstantHelper.Message.CustomerIdentityDateInvalid;
                }
                if (request.IdentityNumber is { } idNo)
                {
                    var dup = await _unitOfWork.CustomerRepository.GetAll().AsNoTracking()
                        .Where(x => x.IdentityNumber == idNo && x.Id != request.Id && !x.IsDeleted && x.CustomerType == CustomerTypes.Individual)
                        .Select(x => new { x.Code, x.Name }).FirstOrDefaultAsync();
                    if (dup != null)
                    {
                        return string.Format(ConstantHelper.Message.CustomerIdentityExistWithName, idNo, dup.Code, dup.Name);
                    }
                }
                if (request.TaxCode is { } pTax)
                {
                    var dup = await _unitOfWork.CustomerRepository.GetAll().AsNoTracking()
                        .Where(x => x.TaxCode == pTax && x.Id != request.Id && !x.IsDeleted)
                        .Select(x => new { x.Code, x.Name }).FirstOrDefaultAsync();
                    if (dup != null)
                    {
                        return string.Format(ConstantHelper.Message.CustomerTaxExistWithName, pTax, dup.Code, dup.Name);
                    }
                }
            }

            // UI-5.3 (D-63 r): Ngành / Quy mô / Giới tính / Nguồn chỉ nhận mã trong danh mục (giá trị cũ ngoài danh mục giữ được khi không sửa).
            string? catalogError;
            (request.Industry, catalogError) = CustomerCatalogs.Check("Industry", request.Industry, exist?.Industry);
            if (catalogError != null) return catalogError;
            (request.CompanySize, catalogError) = CustomerCatalogs.Check("CompanySize", request.CompanySize, exist?.CompanySize);
            if (catalogError != null) return catalogError;
            (request.Gender, catalogError) = CustomerCatalogs.Check("Gender", request.Gender, exist?.Gender);
            if (catalogError != null) return catalogError;
            (request.Source, catalogError) = CustomerCatalogs.Check("Source", request.Source, exist?.Source);
            if (catalogError != null) return catalogError;

            // UI-5.1: NV phụ trách = User.Id của tài khoản đang hoạt động (giữ nguyên người cũ nếu không đổi).
            if (request.UserAssignId is { } assignee && assignee != exist?.UserAssignId
                && !await _unitOfWork.DbContext.User.AsNoTracking().AnyAsync(x => x.Id == assignee && !x.IsDeleted && x.IsActive))
            {
                return ConstantHelper.Message.CustomerAssigneeNotFound;
            }
            if (request.BranchId is { } branchId && !await _unitOfWork.DbContext.OrganizationUnit.AsNoTracking().AnyAsync(x => x.Id == branchId && !x.IsDeleted))
            {
                return ConstantHelper.Message.CustomerBranchNotFound;
            }
            return string.Empty;
        }

        /// <summary>
        /// LOC-1 + Q1 (anh duyệt 18/12): người nhận điểm giao của khách DN phải là người liên hệ – kiểm TRƯỚC khi ghi theo bảng liên hệ gửi kèm
        /// (danh sách sau khi lưu); không gửi bảng liên hệ → theo liên hệ đang hoạt động trong DB. Người nhận đang lưu không đổi → giữ (dữ liệu cũ). Để trống được.
        /// </summary>
        private async Task<string?> CheckRecipientsAsync(CustomerRequest request, Customer? exist)
        {
            var db = _unitOfWork.DbContext;
            List<(string? Name, string? Phone)> contacts = request.ListContact != null
                ? [.. request.ListContact.Select(c => (c.FullName, c.Phone))]
                : exist == null ? [] : [.. (await db.CustomerContact.AsNoTracking()
                    .Where(c => c.CustomerId == exist.Id && !c.IsDeleted && (c.Status == null || c.Status == ActiveStatus))
                    .Select(c => new { c.FullName, c.Name, c.Phone }).ToListAsync()).Select(c => (c.FullName ?? c.Name, c.Phone))];
            var stored = exist == null ? [] : await db.CustomerDeliveryLocation.AsNoTracking().Where(x => x.CustomerId == exist.Id && !x.IsDeleted)
                .Select(x => new { x.Id, x.ContactName, x.ContactPhone }).ToListAsync();
            static bool Same(string? a, string? b) => CustomerRules.Clean(a) is { } x && CustomerRules.Clean(b) is { } y && string.Equals(x, y, StringComparison.OrdinalIgnoreCase);
            for (int i = 0; i < request.ListLocation!.Count; i++)
            {
                var l = request.ListLocation[i];
                if (l.ContactName == null) continue;
                var old = l.Id == null ? null : stored.FirstOrDefault(x => x.Id == l.Id);
                if (old != null && Same(old.ContactName, l.ContactName) && (l.ContactPhone == null || Same(CustomerRules.NormalizePhone(old.ContactPhone), l.ContactPhone))) continue;
                var byName = contacts.Where(c => Same(c.Name, l.ContactName)).ToList();
                if (byName.Count > 0 && (l.ContactPhone == null || byName.Any(c => c.Phone == null || Same(CustomerRules.NormalizePhone(c.Phone), l.ContactPhone)))) continue;
                string list = contacts.Count == 0 ? "khách chưa có người liên hệ"
                    : string.Join(", ", contacts.Select(c => c.Name + (c.Phone != null ? $" ({c.Phone})" : string.Empty)));
                return string.Format(ConstantHelper.Message.CustomerLocationRow, i + 1,
                    string.Format(byName.Count == 0 ? ConstantHelper.Message.LocationRecipientNotContact : ConstantHelper.Message.LocationRecipientPhoneMismatch, l.ContactName, list));
            }
            return null;
        }

        /// <summary>
        /// D-205 h: đồng bộ bảng người liên hệ – có Id → sửa, không Id → tạo, dòng đang hoạt động không gửi lên → xóa mềm
        /// (liên hệ gắn tài khoản khách – bot Zalo, AI-19 – chuyển Ngừng hoạt động thay vì xóa để giữ liên kết). Trả số liên hệ đang hoạt động.
        /// </summary>
        private async Task<(int Count, string? Error)> SaveContactsAsync(Customer customer, CustomerRequest request)
        {
            var db = _unitOfWork.DbContext;
            if (request.ListContact == null && request.SaveContacts != true)
            {
                return (await db.CustomerContact.CountAsync(x => x.CustomerId == customer.Id && !x.IsDeleted && (x.Status == null || x.Status == ActiveStatus)), null);
            }
            var items = request.ListContact ?? [];
            var existing = await db.CustomerContact.Where(x => x.CustomerId == customer.Id && !x.IsDeleted).ToListAsync();
            var kept = new HashSet<Guid>();
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                CustomerContact? row = null;
                if (it.Id is { } id)
                {
                    row = existing.FirstOrDefault(x => x.Id == id);
                    if (row == null) return (0, string.Format(ConstantHelper.Message.CustomerContactRow, i + 1, ConstantHelper.Message.ContactNotFound));
                    kept.Add(id);
                }
                bool add = row == null;
                row ??= new CustomerContact { CustomerId = customer.Id };
                row.FullName = it.FullName;
                row.Name = it.FullName;
                row.Roles = it.Roles;
                row.Position = it.Position;
                row.Phone = it.Phone;
                row.Email = it.Email;
                row.IsPrimary = it.IsPrimary == true;
                row.Status = ActiveStatus;
                row.SortOrder = i + 1;
                if (add) _unitOfWork.CustomerContactRepository.Add(row);
                else _unitOfWork.CustomerContactRepository.Update(row);
            }
            // Liên hệ gắn tài khoản khách (UserId – bot Zalo) không còn trong bảng → Ngừng hoạt động + bỏ cờ chính (giữ liên kết tài khoản).
            foreach (var old in existing.Where(x => !kept.Contains(x.Id) && x.UserId != null && (x.Status == null || x.Status == ActiveStatus)))
            {
                old.Status = InactiveStatus;
                old.IsPrimary = false;
                _unitOfWork.CustomerContactRepository.Update(old);
            }
            await _unitOfWork.CustomerContactRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            var remove = existing.Where(x => !kept.Contains(x.Id) && x.UserId == null && (x.Status == null || x.Status == ActiveStatus)).ToList();
            if (remove.Count > 0)
            {
                remove.ForEach(x => _unitOfWork.CustomerContactRepository.Update(x));
                await _unitOfWork.CustomerContactRepository.CommitAsync(ConstantHelper.TypeSave.Delete);
            }
            return (items.Count, null);
        }

        /// <summary>
        /// D-205 g, h: đồng bộ bảng điểm giao – có Id → sửa, không Id → tạo (mã DP tự sinh), dòng đang dùng không gửi lên:
        /// đã có đơn / chuyến / đăng ký suất → Ngừng dùng (còn đơn chưa giao → lỗi), chưa dùng → xóa mềm. Điểm đã Ngừng dùng không gửi lên → giữ nguyên.
        /// Người nhận khách DN phải là người liên hệ (LOC-1 – Q1 anh duyệt 18/12: kiểm theo bảng liên hệ VỪA lưu cùng request); để trống được.
        /// </summary>
        private async Task<(int Count, int Stopped, string? Error)> SaveLocationsAsync(Customer customer, CustomerRequest request)
        {
            var db = _unitOfWork.DbContext;
            if (request.ListLocation == null && request.SaveLocations != true)
            {
                return (await db.CustomerDeliveryLocation.CountAsync(x => x.CustomerId == customer.Id && !x.IsDeleted && (x.Status == null || x.Status == ActiveStatus)), 0, null);
            }
            var items = request.ListLocation ?? [];
            var existing = await db.CustomerDeliveryLocation.Where(x => x.CustomerId == customer.Id && !x.IsDeleted).ToListAsync();
            var kept = new HashSet<Guid>();
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                CustomerDeliveryLocation? row = null;
                if (it.Id is { } id)
                {
                    row = existing.FirstOrDefault(x => x.Id == id);
                    if (row == null) return (0, 0, string.Format(ConstantHelper.Message.CustomerLocationRow, i + 1, ConstantHelper.Message.LocationNotFound));
                    kept.Add(id);
                }
                var (recipient, recipientPhone, recipientError) = await DeliveryRecipientRules.ResolveAsync(db, customer.Id, it.ContactName, it.ContactPhone,
                    required: false, row?.ContactName, row?.ContactPhone);
                if (recipientError != null)
                {
                    return (0, 0, string.Format(ConstantHelper.Message.CustomerLocationRow, i + 1, recipientError));
                }
                if (row != null && it.Status == InactiveStatus && row.Status != InactiveStatus && await LocationOpenWorkAsync(row.Id) is { } busy)
                {
                    return (0, 0, string.Format(ConstantHelper.Message.CustomerLocationRow, i + 1, busy));
                }
                bool add = row == null;
                row ??= new CustomerDeliveryLocation { CustomerId = customer.Id, Code = await _documentNumberService.NextCodeAsync(DocumentKind.DeliveryLocation) };
                row.Name = it.Name;
                row.Address = it.Address;
                row.ContactName = recipient;
                row.ContactPhone = recipientPhone;
                row.DeliveryWindowFrom = it.DeliveryWindowFrom;
                row.DeliveryWindowTo = it.DeliveryWindowTo;
                row.IsDefault = it.IsDefault == true;
                row.Status = it.Status ?? ActiveStatus;
                row.SortOrder = i + 1;
                if (add) _unitOfWork.CustomerDeliveryLocationRepository.Add(row);
                else _unitOfWork.CustomerDeliveryLocationRepository.Update(row);
            }
            var missing = existing.Where(x => !kept.Contains(x.Id) && (x.Status == null || x.Status == ActiveStatus)).ToList();
            var remove = new List<CustomerDeliveryLocation>();
            int stopped = 0;
            foreach (var old in missing)
            {
                old.IsDefault = false;
                if (await LocationUsedAsync(old.Id))
                {
                    if (await LocationOpenWorkAsync(old.Id) is { } busy)
                    {
                        return (0, 0, (old.Name ?? old.Code) + ": " + busy);
                    }
                    old.Status = InactiveStatus;
                    stopped++;
                    _unitOfWork.CustomerDeliveryLocationRepository.Update(old);
                }
                else
                {
                    remove.Add(old);
                }
            }
            // Điểm đã Ngừng dùng không gửi lên: bỏ cờ mặc định nếu có (≤ 1 mặc định trong các điểm đang dùng).
            if (items.Any(x => x.IsDefault == true))
            {
                foreach (var old in existing.Where(x => !kept.Contains(x.Id) && x.Status == InactiveStatus && x.IsDefault))
                {
                    old.IsDefault = false;
                    _unitOfWork.CustomerDeliveryLocationRepository.Update(old);
                }
            }
            await _unitOfWork.CustomerDeliveryLocationRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            if (remove.Count > 0)
            {
                remove.ForEach(x => _unitOfWork.CustomerDeliveryLocationRepository.Update(x));
                await _unitOfWork.CustomerDeliveryLocationRepository.CommitAsync(ConstantHelper.TypeSave.Delete);
            }
            return (items.Count(x => x.Status == ActiveStatus), stopped, null);
        }

        /// <summary>Điểm giao đã dùng: có đơn hàng, đơn giao, điểm dừng chuyến, đăng ký suất (dự báo), gán thực đơn hoặc sổ khay hộp trỏ tới (cả bản ghi đã xóa mềm – giữ lịch sử).</summary>
        private async Task<bool> LocationUsedAsync(Guid id)
        {
            var db = _unitOfWork.DbContext;
            Guid? n = id;
            return await db.Order.AsNoTracking().AnyAsync(x => x.DeliveryLocationId == n)
                || await db.DeliveryOrder.AsNoTracking().AnyAsync(x => x.CustomerDeliveryLocationId == n || x.DeliveryLocationId == n)
                || await db.DeliveryStop.AsNoTracking().AnyAsync(x => x.DeliveryLocationId == n)
                || await db.Forecast.AsNoTracking().AnyAsync(x => x.DeliveryLocationId == n)
                || await db.MenuAssignment.AsNoTracking().AnyAsync(x => x.DeliveryLocationId == n)
                || await db.PackagingLedger.AsNoTracking().AnyAsync(x => x.DeliveryLocationId == n);
        }

        /// <summary>Cùng luật CustomerDeliveryLocationService (UI-6.16): còn đơn giao chưa xong / đơn hàng chưa giao từ hôm nay → không Ngừng dùng được.</summary>
        private async Task<string?> LocationOpenWorkAsync(Guid id)
        {
            var db = _unitOfWork.DbContext;
            Guid? n = id;
            string[] closed = ["DELIVERED", "Delivered", "FAILED", "Failed", "Cancelled", "CANCELLED", "Completed", "COMPLETED"];
            if (await db.DeliveryOrder.AsNoTracking().AnyAsync(d => !d.IsDeleted && (d.CustomerDeliveryLocationId == n || d.DeliveryLocationId == n) && !closed.Contains(d.Status!)))
            {
                return ConstantHelper.Message.LocationInUse;
            }
            DateTime today = clock.Today;
            var open = await db.Order.AsNoTracking()
                .Where(o => !o.IsDeleted && o.DeliveryLocationId == n && o.MealDate >= today
                    && o.Status != OrderStatus.Delivered && o.Status != OrderStatus.Reconciled && o.Status != OrderStatus.Cancelled)
                .OrderBy(o => o.MealDate).Select(o => o.OrderNumber ?? o.OrderNo).ToListAsync();
            return open.Count > 0
                ? string.Format(ConstantHelper.Message.LocationHasOpenOrders, open.Count, string.Join(", ", open.Take(5)) + (open.Count > 5 ? "…" : string.Empty))
                : null;
        }

        /// <summary>D-205 h: chi tiết khách cho form Sửa – đầu khách + người liên hệ + điểm giao (theo SortOrder), kèm cờ điểm đã dùng.</summary>
        public async Task<IResult<CustomerDetailModel>> GetById(Guid id)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var data = await db.Customer.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
                if (data == null)
                {
                    return Result<CustomerDetailModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var model = _mapper.Map<CustomerDetailModel>(data);
                model.ListContact = await db.CustomerContact.AsNoTracking().Where(x => x.CustomerId == id && !x.IsDeleted)
                    .OrderBy(x => x.SortOrder ?? int.MaxValue).ThenBy(x => x.CreatedDate).ToListAsync();
                var locations = await db.CustomerDeliveryLocation.AsNoTracking().Where(x => x.CustomerId == id && !x.IsDeleted)
                    .OrderBy(x => x.SortOrder ?? int.MaxValue).ThenBy(x => x.Code).ToListAsync();
                foreach (var l in locations)
                {
                    var item = _mapper.Map<CustomerLocationDetailModel>(l);
                    item.IsUsed = await LocationUsedAsync(l.Id);
                    model.ListLocation.Add(item);
                }
                return Result<CustomerDetailModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetById: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>D-205 h: MST / CCCD đã có ở khách khác (bỏ khách đã xóa mềm) – cảnh báo khi rời ô, kèm mã + tên để mở khách đó.</summary>
        public async Task<IResult<CustomerTaxCheckModel>> CheckTaxCode(string? taxCode, string? customerType, Guid? id)
        {
            try
            {
                string? v = CustomerRules.Clean(taxCode);
                var model = new CustomerTaxCheckModel { TaxCode = v };
                if (v == null)
                {
                    return Result<CustomerTaxCheckModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
                }
                bool ind = CustomerTypes.Normalize(customerType) == CustomerTypes.Individual;
                var q = _unitOfWork.DbContext.Customer.AsNoTracking().Where(x => !x.IsDeleted && x.Id != id);
                q = ind && CustomerRules.IsIdentity(v)
                    ? q.Where(x => x.IdentityNumber == v && x.CustomerType == CustomerTypes.Individual)
                    : ind ? q.Where(x => x.TaxCode == v) : q.Where(x => x.TaxCode == v && x.CustomerType != CustomerTypes.Individual);
                var hit = await q.Select(x => new { x.Id, x.Code, x.Name, x.DisplayName }).FirstOrDefaultAsync();
                if (hit != null)
                {
                    model.Exists = true;
                    model.CustomerId = hit.Id;
                    model.Code = hit.Code;
                    model.Name = hit.DisplayName ?? hit.Name;
                }
                return Result<CustomerTaxCheckModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CheckTaxCode: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>D-205 i: tra cứu MST qua <see cref="ITaxCodeLookupService"/> (chưa chọn nhà cung cấp – bản stub, bật / tắt bằng TaxCodeLookup:Enabled).</summary>
        public async Task<IResult<TaxCodeLookupModel>> LookupTaxCode(string? taxCode)
        {
            try
            {
                string? v = CustomerRules.Clean(taxCode);
                if (v == null || !CustomerRules.IsBusinessTax(v))
                {
                    return Result<TaxCodeLookupModel>.Fail(ConstantHelper.Message.CustomerBizTaxInvalid);
                }
                if (!taxCodeLookup.Enabled)
                {
                    return Result<TaxCodeLookupModel>.Fail(ConstantHelper.Message.TaxCodeLookupDisabled);
                }
                var found = await taxCodeLookup.LookupAsync(v);
                return found == null
                    ? Result<TaxCodeLookupModel>.Fail(string.Format(ConstantHelper.Message.TaxCodeLookupNotFound, v))
                    : Result<TaxCodeLookupModel>.Success(found, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " LookupTaxCode: ", ex.ToString()));
                throw;
            }
        }
    }
}
