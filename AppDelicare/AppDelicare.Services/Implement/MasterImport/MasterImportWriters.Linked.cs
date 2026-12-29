#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AppDelicare.Services.Implement
{
    // NAP-1.4 – đợt 3: giá NCC, món, công thức, khách, hợp đồng.

    /// <summary>Giá mới luôn là dòng mới, giá đang mở tự kết thúc hôm trước (luật B của màn Bảng giá NCC). Cùng ngày bắt đầu → chỉ sửa điều kiện đặt hàng.</summary>
    public sealed class MasterImportPriceWriter(ISupplierMaterialService service) : MasterImportWriterBase
    {
        public override string Table => "13";
        public override int Order => 210;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var db = context.Db;
            var suppliers = await IdsAsync(db.Supplier.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Code, x.Id));
            var ingredients = await IdsAsync(db.Ingredient.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Code, x.Id));
            var units = await IdsAsync(db.UnitMeasure.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Code, x.Id));
            return await EachAsync(context, rows.Rows, Table, async r =>
            {
                Guid supplier = suppliers[r.Text("Mã NCC")!], ingredient = ingredients[r.Text("Mã nguyên liệu")!];
                DateTime from = r.Date("Áp dụng từ")!.Value.Date;
                var exist = await db.SupplierMaterial.AsNoTracking().FirstOrDefaultAsync(x => x.SupplierId == supplier && x.IngredientId == ingredient && x.EffectiveFrom == from && !x.IsDeleted);
                var q = From<SupplierMaterialRequest>(exist);
                q.SupplierId = supplier; q.IngredientId = ingredient; q.UnitPrice = r.Number("Đơn giá chưa VAT (đ)"); q.PurchaseUomId = Find(units, r.Text("ĐVT mua")); q.EffectiveFrom = from; q.EffectiveTo = r.Date("Đến ngày") ?? q.EffectiveTo;
                if (r.Values.GetValueOrDefault("NCC ưu tiên") != null) q.IsPreferred = r.Yes("NCC ưu tiên");
                q.MinimumOrderQuantity = r.Number("Đặt tối thiểu") ?? q.MinimumOrderQuantity; q.LeadTimeDays = (int?)r.Number("Số ngày đặt trước") ?? q.LeadTimeDays; q.DeliveryFrequency = r.Text("Ngày giao") ?? q.DeliveryFrequency; q.Status ??= "Active";
                return Error(exist == null ? await service.SaveNewPrice(q) : await service.Save(q, Type(exist)));
            });
        }
    }

    public sealed class MasterImportDishWriter(IDishService service) : MasterImportWriterBase
    {
        public override string Table => "15";
        public override int Order => 220;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var groups = await IdsAsync(context.Db.DishCategory.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Name, x.Id));
            return await EachAsync(context, rows.Rows, Table, async r =>
            {
                string code = r.Text("Mã món")!;
                var exist = await context.Db.Dish.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code && !x.IsDeleted);
                var q = From<DishRequest>(exist);
                q.Name = r.Text("Tên món"); q.DishCategoryId = Find(groups, r.Text("Nhóm món")); q.StandardServingSize = r.Number("Định lượng chín (g / suất)") ?? q.StandardServingSize; q.Description = r.Text("Mô tả") ?? q.Description; q.Status ??= "Active";
                return await SaveAsync(DocumentKind.Dish, code, exist, () => service.Save(q, Type(exist)));
            });
        }
    }

    /// <summary>
    /// Mỗi món có dòng thay đổi → một phiên bản mới (trọn bộ dòng trong tệp) rồi khóa như duyệt cấp cuối: snapshot + giá thành chuẩn.
    /// Định lượng trong tệp là lượng tinh, hao hụt sơ chế giữ trên dòng ở cả hai chế độ; khi bật sơ chế dòng trỏ mã Đã sơ chế – nhu cầu mua vẫn chỉ cộng hao hụt một lần (AC 5).
    /// </summary>
    public sealed class MasterImportRecipeWriter(IRecipeService recipes, IRecipeLineService lines, IOptions<BusinessRulesOptions> rules) : MasterImportWriterBase
    {
        private const decimal FileServings = 100m;
        public override string Table => "16";
        public override int Order => 230;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var db = context.Db;
            var dishes = await IdsAsync(db.Dish.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Code, x.Id));
            var units = await IdsAsync(db.UnitMeasure.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Code, x.Id));
            var all = await db.Ingredient.AsNoTracking().Where(x => !x.IsDeleted).Select(x => new { x.Id, x.Code, x.RequiresPrep, x.StandardWastePercent, x.ProcessState, x.SourceIngredientId }).ToListAsync();
            var byCode = all.Where(x => x.Code != null).ToDictionary(x => x.Code!.Trim(), StringComparer.OrdinalIgnoreCase);
            var prepped = all.Where(x => x.ProcessState == IngredientService.ProcessStates.Prepped && x.SourceIngredientId != null).GroupBy(x => x.SourceIngredientId!.Value).ToDictionary(g => g.Key, g => g.First().Id);
            DateTime from = context.GoLiveDate.Date > context.Now.Date ? context.GoLiveDate.Date : context.Now.Date;
            foreach (var dish in rows.Rows.GroupBy(r => r.Text("Mã món")!, StringComparer.OrdinalIgnoreCase).Where(g => g.Any(r => r.Change != "SAME")))
            {
                Guid dishId = dishes[dish.Key];
                var first = dish.First();
                // DLM-4 (D-230 g): món đã khai định lượng 1 suất → công thức chỉ đổi ở tab Công thức (bếp sửa, COO duyệt), không ghi bằng Excel.
                if (rules.Value.DishPortion.Enabled && await db.Recipe.AsNoTracking().AnyAsync(x => x.DishId == dishId && !x.IsDeleted && x.PortionSize != null))
                {
                    return At(Table, first, string.Format(ConstantHelper.Message.DishPortionExcel, dish.Key));
                }
                var old = await db.Recipe.AsNoTracking().Where(x => x.DishId == dishId && !x.IsDeleted && x.IsActive).OrderByDescending(x => x.VersionNo).Select(x => (Guid?)x.Id).FirstOrDefaultAsync();
                var oldLines = old == null ? [] : await db.RecipeLine.AsNoTracking().Where(l => l.RecipeId == old && !l.IsDeleted).ToListAsync();
                if (Error(await recipes.Save(new RecipeRequest { DishId = dishId, StandardOutputQty = FileServings, YieldQuantity = FileServings, Note = $"Nhập dữ liệu gốc {context.Now:dd/MM/yyyy}" }, ConstantHelper.TypeSave.Insert)) is { } failed) return At(Table, first, failed);
                Guid recipeId = await db.Recipe.AsNoTracking().Where(x => x.DishId == dishId && !x.IsDeleted && x.Status == RecipeStatus.Draft).Select(x => x.Id).FirstAsync();
                int order = 0;
                var groups = new HashSet<string>();
                foreach (var r in dish)
                {
                    var ing = byCode[r.Text("Mã nguyên liệu")!];
                    Guid ingredientId = ing.Id;
                    if (rules.Value.Prep.Enabled && ing.RequiresPrep && !prepped.TryGetValue(ing.Id, out ingredientId)) return At(Table, r, "Nguyên liệu này chưa có mã Đã sơ chế. Nạp lại bảng 12 để hệ thống tạo mã.");
                    var before = oldLines.FirstOrDefault(l => l.Quantity > 0 && (l.IngredientId == ing.Id || prepped.TryGetValue(ing.Id, out var p) && l.IngredientId == p));
                    if (before?.SubstituteGroup is { } g) groups.Add(g);
                    var line = new RecipeLineRequest
                    {
                        RecipeId = recipeId, IngredientId = ingredientId, Quantity = r.Number("Lượng tinh / 100 suất")!.Value, UnitId = units[r.Text("ĐVT")!], SortOrder = ++order,
                        WastePercent = r.Number("Hao hụt sơ chế (%)") ?? before?.WastePercent ?? (ing.RequiresPrep ? ing.StandardWastePercent : null), ExpectedWasteRate = r.Number("Hao hụt chế biến (%)") ?? before?.ExpectedWasteRate,
                        PreparationNote = r.Text("Ghi chú sơ chế") ?? before?.PreparationNote, SubstituteGroup = before?.SubstituteGroup,
                        YieldPercent = before?.YieldPercent,
                    };
                    if (Error(await lines.Save(line, ConstantHelper.TypeSave.Insert)) is { } bad) return At(Table, r, bad);
                }
                // Tệp không có chỗ ghi nguyên liệu thay thế → giữ các dòng thay thế của bản cũ khi dòng chuẩn còn dùng.
                foreach (var s in oldLines.Where(l => l.Quantity == 0 && l.SubstituteGroup != null && groups.Contains(l.SubstituteGroup)))
                {
                    var line = From<RecipeLineRequest>(s);
                    line.Id = null; line.RecipeId = recipeId; line.SortOrder = ++order;
                    if (Error(await lines.Save(line, ConstantHelper.TypeSave.Insert)) is { } bad) return At(Table, first, bad);
                }
                if (await recipes.LockCoreAsync(recipeId, from, context.ApprovedBy ?? context.UploadedBy) is { } locked) return At(Table, first, locked);
                db.ChangeTracker.Clear();
            }
            return null;
        }
    }

    public sealed class MasterImportCustomerWriter(ICustomerService service) : MasterImportWriterBase
    {
        public override string Table => "17";
        public override int Order => 240;

        /// <summary>Yêu cầu sửa đầu khách giữ nguyên mọi ô; bảng liên hệ / điểm giao chỉ đổi khi gửi kèm.</summary>
        internal static CustomerRequest Keep(Customer c)
        {
            var q = From<CustomerRequest>(c);
            q.ExternalData = null; // null = giữ nguyên (CustomerExternalData.Merge)
            return q;
        }

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var db = context.Db;
            // GAP-NAP-3: người phụ trách lưu theo tài khoản, không theo nhân viên.
            var users = (await (from u in db.User.AsNoTracking() join e in db.Employee.AsNoTracking() on u.PersonId equals e.PersonId where !u.IsDeleted && u.IsActive && !e.IsDeleted && e.PersonId != null && e.Code != null select new { e.Code, u.Id }).ToListAsync())
                .GroupBy(x => x.Code!, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
            var company = await CompanyAsync(context);
            var noAccount = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            string? error = await EachAsync(context, rows.Rows, Table, async r =>
            {
                string code = r.Text("Mã khách")!, type = r.Text("Loại khách")!;
                var exist = await db.Customer.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code && !x.IsDeleted);
                var q = exist == null ? new CustomerRequest() : Keep(exist);
                q.CompanyId ??= company; q.CustomerType = type; q.Status ??= "Active"; q.TaxCode = r.Text("MST / CCCD");
                if (type == CustomerTypes.Individual) q.IdentityNumber = null; // máy chủ tự tách CCCD / MST từ một ô
                q.Name = r.Text("Tên khách"); q.LegalName = null; q.DisplayName = r.Text("Tên giao dịch") ?? q.DisplayName; q.PhoneNumber = r.Text("Điện thoại"); q.Email = r.Text("Email") ?? q.Email; q.Address = r.Text("Địa chỉ");
                Guid? assignee = null;
                if (r.Text("NV phụ trách (mã NV)") is { } employee)
                {
                    if (users.TryGetValue(employee, out var user)) q.UserAssignId = assignee = user;
                    else noAccount.Add(employee);
                }
                var kind = type == CustomerTypes.Individual ? DocumentKind.CustomerIndividual : DocumentKind.CustomerBusiness;
                if (await SaveAsync(kind, code, exist, () => service.Save(q, Type(exist))) is { } failed) return failed;
                if (exist != null || assignee != null) return null;
                // Form tự gán người đang thao tác làm người phụ trách; ở đây đó là người duyệt nên bỏ.
                var saved = await db.Customer.FirstAsync(x => x.Code == code && !x.IsDeleted);
                if (saved.UserAssignId != null) { saved.UserAssignId = null; await db.SaveChangesAsync(ConstantHelper.TypeSave.Update); }
                return null;
            });
            if (error == null && noAccount.Count > 0) context.Notes.Add($"Chưa gán được nhân viên phụ trách vì chưa có tài khoản: {string.Join(", ", noAccount)}. Cấp tài khoản rồi chọn lại ở màn Khách hàng.");
            return error;
        }
    }

    public sealed class MasterImportContactWriter(ICustomerService service) : MasterImportWriterBase
    {
        public override string Table => "18";
        public override int Order => 250;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var db = context.Db;
            foreach (var group in rows.Rows.Where(r => r.Change != "SAME").GroupBy(r => r.Text("Mã khách")!, StringComparer.OrdinalIgnoreCase))
            {
                var customer = await db.Customer.AsNoTracking().FirstAsync(x => x.Code == group.Key && !x.IsDeleted);
                var list = (await db.CustomerContact.AsNoTracking().Where(x => x.CustomerId == customer.Id && !x.IsDeleted && x.Status != "Inactive").OrderBy(x => x.SortOrder).ToListAsync())
                    .Select(x => new CustomerContactItemRequest { Id = x.Id, FullName = x.FullName ?? x.Name, Roles = x.Roles, Position = x.Position, Phone = x.Phone, Email = x.Email, IsPrimary = x.IsPrimary }).ToList();
                foreach (var r in group)
                {
                    var c = list.FirstOrDefault(x => string.Equals(x.FullName?.Trim(), r.Text("Họ tên"), StringComparison.OrdinalIgnoreCase));
                    if (c == null) list.Add(c = new CustomerContactItemRequest { FullName = r.Text("Họ tên") });
                    c.Position = r.Text("Chức vụ") ?? c.Position; c.Phone = r.Text("Điện thoại"); c.Email = r.Text("Email") ?? c.Email;
                    bool Has(string column, string role) => r.Values.GetValueOrDefault(column) != null ? r.Yes(column) : CustomerRules.HasRole(c.Roles, role);
                    c.Roles = string.Join(",", new[] { (CustomerRules.LegalRep, "Đại diện pháp luật"), (CustomerRules.Owner, "Chủ doanh nghiệp"), (CustomerRules.Contact, "Người liên hệ") }.Where(x => Has(x.Item2, x.Item1)).Select(x => x.Item1));
                    if (r.Yes("Liên hệ chính")) { list.ForEach(x => x.IsPrimary = false); c.IsPrimary = true; }
                    else if (r.Values.GetValueOrDefault("Liên hệ chính") != null) c.IsPrimary = false;
                }
                var q = MasterImportCustomerWriter.Keep(customer);
                q.SaveContacts = true; q.ListContact = list;
                if (Error(await service.Save(q, ConstantHelper.TypeSave.Update)) is { } failed) return At(Table, group.First(), failed);
                db.ChangeTracker.Clear();
            }
            return null;
        }
    }

    public sealed class MasterImportLocationWriter(ICustomerService service) : MasterImportWriterBase
    {
        public override string Table => "19";
        public override int Order => 260;

        /// <summary>Mỗi lần lưu một điểm để giữ đúng mã trong tệp. Điểm mặc định ghi trước, tránh máy chủ tự chọn điểm khác.</summary>
        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var db = context.Db;
            return await EachAsync(context, rows.Rows.OrderByDescending(r => r.Yes("Mặc định")).ThenBy(r => r.Row), Table, async r =>
            {
                string code = r.Text("Mã điểm giao")!, owner = r.Text("Mã khách")!;
                var customer = await db.Customer.AsNoTracking().FirstAsync(x => x.Code == owner && !x.IsDeleted);
                var current = await db.CustomerDeliveryLocation.AsNoTracking().Where(x => x.CustomerId == customer.Id && !x.IsDeleted).OrderBy(x => x.SortOrder).ToListAsync();
                var exist = current.FirstOrDefault(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));
                var list = current.Select(x => new CustomerLocationItemRequest
                {
                    Id = x.Id, Name = x.Name, Address = x.Address, ContactName = x.ContactName, ContactPhone = x.ContactPhone, DeliveryWindowFrom = x.DeliveryWindowFrom, DeliveryWindowTo = x.DeliveryWindowTo, IsDefault = x.IsDefault, Status = x.Status,
                }).ToList();
                var l = list.FirstOrDefault(x => x.Id == exist?.Id && exist != null);
                if (l == null) list.Add(l = new CustomerLocationItemRequest());
                l.Name = r.Text("Tên điểm giao"); l.Address = r.Text("Địa chỉ"); l.DeliveryWindowFrom = r.Time("Nhận từ giờ") ?? l.DeliveryWindowFrom; l.DeliveryWindowTo = r.Time("Đến giờ") ?? l.DeliveryWindowTo;
                if (r.Text("Người nhận") is { } person) { l.ContactName = person; l.ContactPhone = r.Text("SĐT người nhận"); }
                else l.ContactPhone = r.Text("SĐT người nhận") ?? l.ContactPhone;
                if (r.Yes("Mặc định")) { list.ForEach(x => x.IsDefault = false); l.IsDefault = true; }
                else if (r.Values.GetValueOrDefault("Mặc định") != null) l.IsDefault = false;
                var q = MasterImportCustomerWriter.Keep(customer);
                q.SaveLocations = true; q.ListLocation = list;
                if (await SaveAsync(DocumentKind.DeliveryLocation, code, exist, () => service.Save(q, ConstantHelper.TypeSave.Update)) is { } failed) return failed;
                if (r.Number("Vĩ độ") is not { } lat || r.Number("Kinh độ") is not { } lng) return null;
                // Form khách không có ô tọa độ (đặt ở màn Điểm giao) nên ghi thêm ở đây.
                var saved = await db.CustomerDeliveryLocation.FirstAsync(x => x.Code == code && x.CustomerId == customer.Id && !x.IsDeleted);
                saved.Latitude = lat; saved.Longitude = lng;
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                return null;
            });
        }
    }

    /// <summary>Hợp đồng + giá suất tạo một lần (Nháp → Chờ duyệt → Hiệu lực): người duyệt đợt nạp chính là người duyệt hợp đồng.</summary>
    public sealed class MasterImportContractWriter(IContractService service) : MasterImportWriterBase
    {
        public override string Table => "20";
        public override int Order => 270;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var db = context.Db;
            var customers = await IdsAsync(db.Customer.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Code, x.Id));
            var meals = (context.Tables.FirstOrDefault(t => t.Table == "21")?.Rows ?? []).ToLookup(r => r.Text("Số hợp đồng giấy")!, StringComparer.OrdinalIgnoreCase);
            return await EachAsync(context, rows.Rows, Table, async r =>
            {
                string no = r.Text("Số hợp đồng giấy")!;
                var created = await service.Create(new ContractCreateRequest
                {
                    CustomerId = customers[r.Text("Mã khách")!], Name = no, SignedDate = r.Date("Ngày ký"), EffectiveFrom = r.Date("Hiệu lực từ")!.Value, EffectiveTo = r.Date("Hiệu lực đến"), PaymentTerm = r.Text("Thời hạn thanh toán"),
                    BillingBasis = r.Text("Tính tiền theo"), StandardIngredientOnly = r.Yes("Chỉ dùng nguyên liệu chuẩn"), Note = MasterImportLookup.PaperNoTag + no,
                    ListMeal = [.. meals[no].Select(m => new ContractMealCreateRequest { MealType = m.Text("Bữa"), UnitPrice = m.Number("Đơn giá chưa VAT (đ / suất)") })],
                });
                if (Error(created) is { } failed) return failed;
                string note = MasterImportLookup.PaperNoTag + no;
                var contract = await db.Contract.FirstAsync(x => !x.IsDeleted && x.Note == note && x.Status == ContractStatus.Draft);
                contract.Status = ContractStatus.PendingApproval;
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                if (await service.ApproveFromEngineAsync(contract.Id, null) is { } denied) return denied;
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                return null;
            });
        }
    }

    /// <summary>Giá suất đã ghi cùng hợp đồng (bảng 20). Bộ kiểm tra không cho thêm / đổi giá của hợp đồng đã có, nên ở đây không còn việc.</summary>
    public sealed class MasterImportMealPriceWriter : MasterImportWriterBase
    {
        public override string Table => "21";
        public override int Order => 280;

        public override Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows) => Task.FromResult<string?>(null);
    }
}
