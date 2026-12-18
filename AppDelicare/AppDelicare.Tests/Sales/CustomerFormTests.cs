using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Sales
{
    /// <summary>
    /// UI-5 (D-63 r) + CUST-1.A (D-205): form khách hàng – 4 trường bắt buộc (MST / CCCD, Tên, Điện thoại, Địa chỉ), danh mục (máy chủ chặn mã lạ), NV phụ trách,
    /// bảng Người liên hệ (nhiều vai trò, chỉ khách DN) + bảng Điểm giao lưu cùng 1 lần (tạo / sửa / xóa / Ngừng dùng điểm đã dùng), GetById, CheckTaxCode.
    /// </summary>
    public class CustomerFormTests : IClassFixture<InMemoryApiFactory>
    {
        private readonly InMemoryApiFactory _factory;

        public CustomerFormTests(InMemoryApiFactory factory) => _factory = factory;

        private async Task<(Guid Branch, Guid Active, Guid Inactive)> SeedAsync()
        {
            Guid branch = Guid.NewGuid(), kitchen = Guid.NewGuid(), active = Guid.NewGuid(), inactive = Guid.NewGuid(), person = Guid.NewGuid();
            string tag = branch.ToString("N")[..6].ToUpperInvariant();
            await _factory.SeedAsync(async db =>
            {
                // FIX-E2E-1.6 #9: người phụ trách = tài khoản đang hoạt động thuộc nhóm có quyền Xem + Sửa màn Khách hàng.
                Guid group = Guid.NewGuid();
                db.UserGroup.Add(new UserGroup { Id = group, Name = "G-KD-" + tag });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = active, UserGroupId = group });
                var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/crm-customer");
                if (menu == null)
                {
                    menu = new ObjectMenu { Id = Guid.NewGuid(), Name = "#/crm-customer", MetaLink = "#/crm-customer", IsActive = true, LevelShow = 2 };
                    db.ObjectMenu.Add(menu);
                }
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowEdit = true });
                db.OrganizationUnit.Add(new OrganizationUnit { Id = branch, CompanyId = Guid.NewGuid(), Code = "CN-" + tag, Name = "[DEMO] Chi nhánh " + tag, UnitType = "BRANCH" });
                db.OrganizationUnit.Add(new OrganizationUnit { Id = kitchen, CompanyId = Guid.NewGuid(), Code = "BEP-" + tag, Name = "[DEMO] Bếp " + tag, UnitType = "KITCHEN" });
                db.Person.Add(new Person { Id = person, FullName = "[DEMO] Trần Kinh Doanh " + tag });
                db.User.Add(new User { Id = active, UserName = "kd-" + tag, PersonId = person, IsActive = true });
                db.User.Add(new User { Id = inactive, UserName = "nghi-" + tag, IsActive = false });
            });
            return (branch, active, inactive);
        }

        /// <summary>CUST-1.A (D-205 c): chỉ 4 trường bắt buộc + chi nhánh (khi hệ thống có chi nhánh).</summary>
        private static (string, object?)[] Business(Guid branch, string name, string tax, params (string, object?)[] extra) =>
        [
            ("CustomerType", "BUSINESS"), ("LegalName", name), ("TaxCode", tax), ("Address", "[DEMO] Q1"), ("PhoneNumber", "028 3765 1122"), ("BranchId", branch), .. extra,
        ];

        private static (string, object?)[] Contact(int i, string name, string roles, string? phone = null, string? email = null, bool primary = false, Guid? id = null) =>
        [
            ($"ListContact[{i}].Id", id), ($"ListContact[{i}].FullName", name), ($"ListContact[{i}].Roles", roles), ($"ListContact[{i}].Phone", phone),
            ($"ListContact[{i}].Email", email), ($"ListContact[{i}].IsPrimary", primary ? true : null),
        ];

        private static (string, object?)[] Location(int i, string name, string address, string? recipient = null, bool def = false, Guid? id = null, string? from = null, string? to = null) =>
        [
            ($"ListLocation[{i}].Id", id), ($"ListLocation[{i}].Name", name), ($"ListLocation[{i}].Address", address), ($"ListLocation[{i}].ContactName", recipient),
            ($"ListLocation[{i}].IsDefault", def ? true : null), ($"ListLocation[{i}].DeliveryWindowFrom", from), ($"ListLocation[{i}].DeliveryWindowTo", to),
        ];


        [Fact]
        public async Task GetFormOptions_lists_only_branch_units_active_users_with_person_names_and_catalogs()
        {
            var (branch, active, inactive) = await SeedAsync();
            using var c = _factory.CreateAuthorizedClient();
            var d = (await c.GetResultAsync("/api/Customer/GetFormOptions")).Ok();
            d.GetProperty("branchRequired").GetBoolean().Should().BeTrue();
            var branches = d.GetProperty("listBranch").EnumerateArray().Select(x => x.GetProperty("code").GetString()).ToList();
            branches.Should().Contain(branch.ToString()).And.OnlyContain(id => id != null);
            d.GetProperty("listBranch").EnumerateArray().Should().NotContain(x => x.GetProperty("name").GetString()!.StartsWith("[DEMO] Bếp"), "chỉ đơn vị loại chi nhánh");
            var users = d.GetProperty("listAssignee").EnumerateArray().ToList();
            users.Should().Contain(x => x.GetProperty("code").GetString() == active.ToString() && x.GetProperty("name").GetString()!.StartsWith("[DEMO] Trần Kinh Doanh"));
            users.Should().NotContain(x => x.GetProperty("code").GetString() == inactive.ToString());
            var catalogs = d.GetProperty("catalogs");
            catalogs.GetProperty("Industry").EnumerateArray().Select(x => x.GetProperty("code").GetString())
                .Should().Equal("HOSPITAL", "FACTORY", "CONSTRUCTION", "SCHOOL", "OFFICE", "OTHER");
            catalogs.GetProperty("Status").EnumerateArray().Select(x => x.GetProperty("name").GetString()).Should().Equal("Đang hoạt động", "Ngừng hoạt động");
        }


        [Fact]
        public async Task Catalog_fields_accept_only_codes_and_keep_old_values_that_are_not_edited()
        {
            var (branch, _, _) = await SeedAsync();
            using var c = _factory.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/Customer/Insert", Business(branch, "[DEMO] UI5 Ngành", "0355555501", ("Industry", "hospital"), ("CompanySize", "200_500"), ("Source", "TENDER")))).Ok();
            var b = await _factory.QueryAsync(db => db.Customer.AsNoTracking().SingleAsync(x => x.LegalName == "[DEMO] UI5 Ngành"));
            b.Industry.Should().Be("HOSPITAL");
            b.CompanySize.Should().Be("200_500");
            b.Source.Should().Be("TENDER");
            b.DisplayName.Should().Be(b.LegalName, "Tên giao dịch trống = tên doanh nghiệp (cột NOT NULL)");
            b.PhoneNumber.Should().Be("02837651122", "SĐT bàn 11 số, bỏ khoảng trắng");

            (await c.PostFormAsync("/api/Customer/Insert", Business(branch, "[DEMO] UI5 Ngành lạ", "0355555502", ("Industry", "Bệnh viện tư")))).Fail("Ngành \"Bệnh viện tư\" không có trong danh mục");
            (await c.PostFormAsync("/api/Customer/Insert", Business(branch, "[DEMO] UI5 Quy mô lạ", "0355555503", ("CompanySize", "300")))).Fail("Quy mô");
            (await c.PostFormAsync("/api/Customer/Insert", ("CustomerType", "INDIVIDUAL"), ("Name", "[DEMO] Lê Ba"), ("TaxCode", "079100000501"), ("Address", "[DEMO]"),
                ("PhoneNumber", "0907654321"), ("BranchId", branch), ("Gender", "Nam"))).Fail("Giới tính");
            (await c.PostFormAsync("/api/Customer/Insert", ("CustomerType", "INDIVIDUAL"), ("Name", "[DEMO] Lê Bốn"), ("TaxCode", "079100000502"), ("Address", "[DEMO]"),
                ("PhoneNumber", "0907654322"), ("BranchId", branch), ("Gender", "FEMALE"), ("Source", "REFERRAL"))).Ok();

            // Dữ liệu cũ ngoài danh mục: sửa trường khác → giữ; đổi sang giá trị lạ khác → lỗi.
            Guid old = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.Customer.Add(new Customer { Id = old, Code = "KHB-UI5OLD", CIF = "KHB-UI5OLD", Name = "[DEMO] UI5 Cũ", LegalName = "[DEMO] UI5 Cũ", DisplayName = "[DEMO] UI5 Cũ",
                    CustomerType = "BUSINESS", Status = "Active", Industry = "Nhà máy may", Source = "Hội chợ", BranchId = branch });
                return Task.CompletedTask;
            });
            (await c.PutFormAsync("/api/Customer/Update", Business(branch, "[DEMO] UI5 Cũ", "0355555504", ("Id", old), ("Industry", "Nhà máy may"), ("Source", "Hội chợ")))).Ok();
            var kept = await _factory.QueryAsync(db => db.Customer.AsNoTracking().SingleAsync(x => x.Id == old));
            kept.Industry.Should().Be("Nhà máy may");
            kept.Source.Should().Be("Hội chợ");
            (await c.PutFormAsync("/api/Customer/Update", Business(branch, "[DEMO] UI5 Cũ", "0355555504", ("Id", old), ("Industry", "Xưởng")))).Fail("Ngành");
        }

        [Fact]
        public async Task Four_required_fields_are_enough_and_each_missing_one_is_reported_in_vietnamese()
        {
            var (branch, _, _) = await SeedAsync();
            using var c = _factory.CreateAuthorizedClient();
            var ok = await c.PostFormAsync("/api/Customer/Insert", Business(branch, "[DEMO] CUST1 Bốn trường", "0355555530"));
            ok.Ok();
            ok.Message.Should().MatchRegex(@"^Đã tạo khách hàng – mã KHB-\d{5}$");
            var b = await _factory.QueryAsync(db => db.Customer.AsNoTracking().SingleAsync(x => x.LegalName == "[DEMO] CUST1 Bốn trường"));
            b.LegalRepresentativeName.Should().BeNull("thôi ghi cột cũ");
            b.ContactPersonName.Should().BeNull();

            (await c.PostFormAsync("/api/Customer/Insert", ("CustomerType", "BUSINESS"), ("LegalName", "[DEMO] Thiếu MST"), ("Address", "[DEMO]"), ("PhoneNumber", "0901234567"), ("BranchId", branch))).Fail("Nhập mã số thuế");
            (await c.PostFormAsync("/api/Customer/Insert", ("CustomerType", "BUSINESS"), ("TaxCode", "0355555531"), ("Address", "[DEMO]"), ("PhoneNumber", "0901234567"), ("BranchId", branch))).Fail("Nhập tên doanh nghiệp");
            (await c.PostFormAsync("/api/Customer/Insert", ("CustomerType", "BUSINESS"), ("LegalName", "[DEMO] Thiếu ĐT"), ("TaxCode", "0355555532"), ("Address", "[DEMO]"), ("BranchId", branch))).Fail("Nhập số điện thoại");
            (await c.PostFormAsync("/api/Customer/Insert", ("CustomerType", "BUSINESS"), ("LegalName", "[DEMO] Thiếu ĐC"), ("TaxCode", "0355555533"), ("PhoneNumber", "0901234567"), ("BranchId", branch))).Fail("Nhập địa chỉ");
            (await c.PostFormAsync("/api/Customer/Insert", ("CustomerType", "BUSINESS"), ("LegalName", "[DEMO] Sai ĐT"), ("TaxCode", "0355555534"), ("Address", "[DEMO]"), ("PhoneNumber", "12345"), ("BranchId", branch))).Fail("Số điện thoại không đúng định dạng");
            (await c.PostFormAsync("/api/Customer/Insert", Business(branch, "[DEMO] Trùng MST", "0355555530"))).Fail("đã có ở khách hàng KHB-");
            var check = (await c.GetResultAsync("/api/Customer/CheckTaxCode?taxCode=0355555530&customerType=BUSINESS")).Ok();
            check.GetProperty("exists").GetBoolean().Should().BeTrue();
            check.GetProperty("code").GetString().Should().Be(b.Code);
            (await c.GetResultAsync($"/api/Customer/CheckTaxCode?taxCode=0355555530&customerType=BUSINESS&id={b.Id}")).Ok().GetProperty("exists").GetBoolean().Should().BeFalse("bỏ qua chính khách đang sửa");

            // Q2: khách cá nhân 1 ô – 12 số → CCCD, 10 số → MST cá nhân; họ tên tách Họ / Tên.
            (await c.PostFormAsync("/api/Customer/Insert", ("CustomerType", "INDIVIDUAL"), ("Name", "[DEMO] Nguyễn Văn Sáu"), ("TaxCode", "079100000530"), ("Address", "[DEMO]"),
                ("PhoneNumber", "+84 907 654 330"), ("BranchId", branch))).Message.Should().MatchRegex(@"KHC-\d{5}$");
            var p = await _factory.QueryAsync(db => db.Customer.AsNoTracking().SingleAsync(x => x.IdentityNumber == "079100000530"));
            p.TaxCode.Should().BeNull();
            p.LegalName.Should().Be("[DEMO] Nguyễn Văn Sáu");
            p.LastName.Should().Be("[DEMO] Nguyễn Văn");
            p.FirstName.Should().Be("Sáu");
            p.PhoneNumber.Should().Be("0907654330");
            (await c.PostFormAsync("/api/Customer/Insert", ("CustomerType", "INDIVIDUAL"), ("Name", "[DEMO] MST cá nhân"), ("TaxCode", "8012345531"), ("Address", "[DEMO]"),
                ("PhoneNumber", "0907654331"), ("BranchId", branch))).Ok();
            (await _factory.QueryAsync(db => db.Customer.AsNoTracking().SingleAsync(x => x.LegalName == "[DEMO] MST cá nhân"))).TaxCode.Should().Be("8012345531");
            (await c.PostFormAsync("/api/Customer/Insert", ("CustomerType", "INDIVIDUAL"), ("Name", "[DEMO] Sai CCCD"), ("TaxCode", "12345"), ("Address", "[DEMO]"),
                ("PhoneNumber", "0907654332"), ("BranchId", branch))).Fail("CCCD 12 số hoặc MST cá nhân 10 số");
        }

        [Fact]
        public async Task Insert_and_update_save_contacts_with_roles_and_delivery_locations_in_one_go()
        {
            var (branch, active, _) = await SeedAsync();
            using var c = _factory.CreateAuthorizedClient();
            var ok = await c.PostFormAsync("/api/Customer/Insert", [.. Business(branch, "[DEMO] CUST1 Nhiều liên hệ", "0355555540", ("UserAssignId", active), ("SaveContacts", true), ("SaveLocations", true)),
                .. Contact(0, "[DEMO] Nguyễn Văn Bình", "LEGAL_REP,OWNER"),
                .. Contact(1, "[DEMO] Trần Thị Mai", "CONTACT", "0987 222 333", "mai@demo.vn"),
                .. Location(0, "[DEMO] Trụ sở", "[DEMO] Lô C5", "[DEMO] Trần Thị Mai", from: "10:30", to: "11:00"),
                .. Location(1, "[DEMO] Xưởng 2", "[DEMO] Lô B3")]);
            ok.Ok();
            ok.Message.Should().MatchRegex(@"^Đã tạo khách hàng – mã KHB-\d{5} · 2 người liên hệ · 2 điểm giao$");
            var b = await _factory.QueryAsync(db => db.Customer.AsNoTracking().SingleAsync(x => x.LegalName == "[DEMO] CUST1 Nhiều liên hệ"));

            // GetById trả kèm 2 danh sách theo thứ tự; liên hệ chính tự đặt = người CONTACT đầu; điểm mặc định = điểm đầu.
            var d = (await c.GetResultAsync($"/api/Customer/GetById?id={b.Id}")).Ok();
            d.GetProperty("code").GetString().Should().Be(b.Code);
            var cts = d.GetProperty("listContact").EnumerateArray().ToList();
            cts.Select(x => x.GetProperty("fullName").GetString()).Should().Equal("[DEMO] Nguyễn Văn Bình", "[DEMO] Trần Thị Mai");
            cts[0].GetProperty("roles").GetString().Should().Be("LEGAL_REP,OWNER");
            cts[1].GetProperty("isPrimary").GetBoolean().Should().BeTrue();
            cts[1].GetProperty("phone").GetString().Should().Be("0987222333");
            var locs = d.GetProperty("listLocation").EnumerateArray().ToList();
            locs.Select(x => x.GetProperty("name").GetString()).Should().Equal("[DEMO] Trụ sở", "[DEMO] Xưởng 2");
            locs[0].GetProperty("isDefault").GetBoolean().Should().BeTrue();
            locs[1].GetProperty("isDefault").GetBoolean().Should().BeFalse();
            locs[0].GetProperty("contactPhone").GetString().Should().Be("0987222333", "LOC-1: SĐT người nhận lấy theo người liên hệ");
            Guid bình = cts[0].GetProperty("id").GetGuid(), mai = cts[1].GetProperty("id").GetGuid();
            Guid hq = locs[0].GetProperty("id").GetGuid(), xuong = locs[1].GetProperty("id").GetGuid();

            // Xưởng 2 đã có đơn hàng → bỏ khỏi bảng = Ngừng dùng (không xóa). Sửa Mai, xóa Bình, thêm Hải; thêm điểm mới làm mặc định.
            await _factory.SeedAsync(db =>
            {
                db.Order.Add(new Order { Id = Guid.NewGuid(), CustomerId = b.Id, DeliveryLocationId = xuong, OrderNumber = "DH-CUST1-01", MealDate = DateTime.Today.AddDays(-3),
                    DeliveryDate = DateTime.Today.AddDays(-3), Status = "Delivered" });
                return Task.CompletedTask;
            });
            var upd = await c.PutFormAsync("/api/Customer/Update", [.. Business(branch, "[DEMO] CUST1 Nhiều liên hệ", "0355555540", ("Id", b.Id), ("SaveContacts", true), ("SaveLocations", true)),
                .. Contact(0, "[DEMO] Trần Thị Mai", "CONTACT,LEGAL_REP", "0987222333", primary: true, id: mai),
                .. Contact(1, "[DEMO] Lê Văn Hải", "CONTACT", "0904111222"),
                .. Location(0, "[DEMO] Trụ sở", "[DEMO] Lô C5", "[DEMO] Trần Thị Mai", id: hq),
                .. Location(1, "[DEMO] Canteen đêm", "[DEMO] Cổng 2", "[DEMO] Lê Văn Hải", def: true)]);
            upd.Ok();
            upd.Message.Should().Be("Đã lưu khách hàng · 2 người liên hệ · 2 điểm giao · 1 điểm giao đã dùng chuyển Ngừng dùng");
            var contacts = await _factory.QueryAsync(db => db.CustomerContact.AsNoTracking().Where(x => x.CustomerId == b.Id).ToListAsync());
            contacts.Single(x => x.Id == bình).IsDeleted.Should().BeTrue("dòng không còn trong bảng → xóa mềm");
            contacts.Single(x => x.Id == mai).Roles.Should().Be("LEGAL_REP,CONTACT", "vai trò lưu theo thứ tự chuẩn");
            contacts.Count(x => !x.IsDeleted).Should().Be(2);
            var locations = await _factory.QueryAsync(db => db.CustomerDeliveryLocation.AsNoTracking().Where(x => x.CustomerId == b.Id).ToListAsync());
            locations.Single(x => x.Id == xuong).Status.Should().Be("Inactive");
            locations.Single(x => x.Id == xuong).IsDeleted.Should().BeFalse("điểm đã dùng không xóa");
            locations.Where(x => !x.IsDeleted && x.IsDefault).Select(x => x.Name).Should().Equal("[DEMO] Canteen đêm");
            locations.Single(x => x.Name == "[DEMO] Canteen đêm").Code.Should().MatchRegex(@"^DP-");

            // Sửa đầu khách không gửi bảng (vd Ngừng hoạt động từ hồ sơ 360) → giữ nguyên liên hệ / điểm giao.
            (await c.PutFormAsync("/api/Customer/Update", Business(branch, "[DEMO] CUST1 Nhiều liên hệ", "0355555540", ("Id", b.Id), ("Status", "Inactive")))).Ok();
            (await _factory.QueryAsync(db => db.CustomerContact.AsNoTracking().CountAsync(x => x.CustomerId == b.Id && !x.IsDeleted))).Should().Be(2);

            // Điểm chưa dùng bỏ khỏi bảng → xóa mềm; điểm đã Ngừng dùng không gửi lên → giữ nguyên.
            (await c.PutFormAsync("/api/Customer/Update", [.. Business(branch, "[DEMO] CUST1 Nhiều liên hệ", "0355555540", ("Id", b.Id), ("SaveLocations", true)),
                .. Location(0, "[DEMO] Trụ sở", "[DEMO] Lô C5", "[DEMO] Trần Thị Mai", id: hq)])).Ok();
            locations = await _factory.QueryAsync(db => db.CustomerDeliveryLocation.AsNoTracking().Where(x => x.CustomerId == b.Id).ToListAsync());
            locations.Single(x => x.Name == "[DEMO] Canteen đêm").IsDeleted.Should().BeTrue();
            locations.Single(x => x.Id == xuong).IsDeleted.Should().BeFalse();
            locations.Single(x => x.Id == hq).IsDefault.Should().BeTrue("còn 1 điểm đang dùng → tự làm mặc định");
        }

        [Fact]
        public async Task Contact_rows_are_validated_and_individual_customers_cannot_have_contacts()
        {
            var (branch, _, _) = await SeedAsync();
            using var c = _factory.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/Customer/Insert", [.. Business(branch, "[DEMO] CUST1 Thiếu vai trò", "0355555550"), .. Contact(0, "[DEMO] A", "", "0901234567")])).Fail("Người liên hệ dòng 1: Chọn ít nhất 1 vai trò");
            (await c.PostFormAsync("/api/Customer/Insert", [.. Business(branch, "[DEMO] CUST1 Liên hệ không SĐT", "0355555551"), .. Contact(0, "[DEMO] A", "CONTACT")])).Fail("Cần SĐT hoặc email");
            (await c.PostFormAsync("/api/Customer/Insert", [.. Business(branch, "[DEMO] CUST1 Hai chính", "0355555552"),
                .. Contact(0, "[DEMO] A", "CONTACT", "0901234567", primary: true), .. Contact(1, "[DEMO] B", "CONTACT", "0901234568", primary: true)])).Fail("Chỉ được 1 liên hệ chính");
            (await c.PostFormAsync("/api/Customer/Insert", [.. Business(branch, "[DEMO] CUST1 Vai trò lạ", "0355555553"), .. Contact(0, "[DEMO] A", "BOSS", "0901234567")])).Fail("Vai trò \"BOSS\"");
            // LOC-1 (Q1): người nhận phải là người liên hệ trong bảng gửi kèm.
            (await c.PostFormAsync("/api/Customer/Insert", [.. Business(branch, "[DEMO] CUST1 Người nhận lạ", "0355555554"),
                .. Contact(0, "[DEMO] A", "CONTACT", "0901234567"), .. Location(0, "[DEMO] Trụ sở", "[DEMO] Q1", "[DEMO] Người lạ")])).Fail("không có trong danh sách người liên hệ");
            (await c.PostFormAsync("/api/Customer/Insert", [.. Business(branch, "[DEMO] CUST1 Giờ sai", "0355555555"),
                .. Location(0, "[DEMO] Trụ sở", "[DEMO] Q1", from: "12:00", to: "11:00")])).Fail("Giờ nhận từ phải nhỏ hơn giờ nhận đến");
            (await c.PostFormAsync("/api/Customer/Insert", [.. Business(branch, "[DEMO] CUST1 Điểm thiếu ĐC", "0355555556"), .. Location(0, "[DEMO] Kho", "")])).Fail("Điểm giao dòng 1: Nhập địa chỉ");

            // D-205 d: khách cá nhân – API từ chối người liên hệ; điểm giao vẫn có.
            (await c.PostFormAsync("/api/Customer/Insert", [("CustomerType", "INDIVIDUAL"), ("Name", "[DEMO] Cá nhân có liên hệ"), ("TaxCode", "079100000560"), ("Address", "[DEMO]"),
                ("PhoneNumber", "0907654360"), ("BranchId", branch), .. Contact(0, "[DEMO] Vợ", "CONTACT", "0901234567")])).Fail("Khách cá nhân không có người liên hệ");
            (await c.PostFormAsync("/api/Customer/Insert", [("CustomerType", "INDIVIDUAL"), ("Name", "[DEMO] Cá nhân có điểm giao"), ("TaxCode", "079100000561"), ("Address", "[DEMO]"),
                ("PhoneNumber", "0907654361"), ("BranchId", branch), .. Location(0, "[DEMO] Nhà riêng", "[DEMO] 1 Lê Lợi", "[DEMO] Bất kỳ")])).Ok();

            (await _factory.QueryAsync(db => db.Customer.AsNoTracking().AnyAsync(x => x.LegalName!.StartsWith("[DEMO] CUST1 Thiếu") || x.LegalName!.StartsWith("[DEMO] CUST1 Hai")
                || x.LegalName!.StartsWith("[DEMO] CUST1 Người nhận") || x.LegalName!.StartsWith("[DEMO] CUST1 Giờ") || x.LegalName == "[DEMO] Cá nhân có liên hệ"))).Should().BeFalse("lỗi ở bất kỳ phần nào → không tạo khách");
        }

        [Fact]
        public async Task Legacy_callers_still_create_contacts_and_first_location_without_writing_old_columns()
        {
            var (branch, _, _) = await SeedAsync();
            using var c = _factory.CreateAuthorizedClient();
            var ok = await c.PostFormAsync("/api/Customer/Insert", Business(branch, "[DEMO] CUST1 Gọi kiểu cũ", "0355555570", ("LegalRepresentativeName", "[DEMO] Chị B"),
                ("ContactPersonName", "[DEMO] chị b"), ("ContactPersonPhone", "0901 234 567"), ("ContactPersonEmail", "b@demo.vn"),
                ("FirstLocation.Name", "[DEMO] Cổng chính"), ("FirstLocation.Address", "[DEMO] 1 Lê Lợi"), ("FirstLocation.DeliveryWindowFrom", "10:30"), ("FirstLocation.DeliveryWindowTo", "11:15")));
            ok.Ok();
            ok.Message.Should().MatchRegex(@"^Đã tạo khách hàng – mã KHB-\d{5} · 1 người liên hệ · 1 điểm giao$");
            var b = await _factory.QueryAsync(db => db.Customer.AsNoTracking().SingleAsync(x => x.LegalName == "[DEMO] CUST1 Gọi kiểu cũ"));
            b.LegalRepresentativeName.Should().BeNull();
            b.ContactPersonPhone.Should().BeNull();
            var contact = await _factory.QueryAsync(db => db.CustomerContact.AsNoTracking().SingleAsync(x => x.CustomerId == b.Id));
            contact.Roles.Should().Be("LEGAL_REP,CONTACT", "trùng tên (không phân biệt hoa thường) → 1 dòng 2 vai trò");
            contact.IsPrimary.Should().BeTrue();
            contact.Phone.Should().Be("0901234567");
            var loc = await _factory.QueryAsync(db => db.CustomerDeliveryLocation.AsNoTracking().SingleAsync(x => x.CustomerId == b.Id));
            loc.IsDefault.Should().BeTrue();
            loc.DeliveryWindowTo.Should().Be(new TimeSpan(11, 15, 0));
        }
    }
}
