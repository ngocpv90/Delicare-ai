#nullable enable
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    // NAP-1.3 – đợt 1.

    public sealed class MasterImportOrgWriter(IOrganizationUnitService service) : MasterImportWriterBase
    {
        public override string Table => "01";
        public override int Order => 10;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            // Cha trước con: dòng chưa thấy cha trong tệp thì xếp trước.
            var byCode = rows.Rows.Where(r => r.Text("Mã đơn vị") != null).ToDictionary(r => r.Text("Mã đơn vị")!, StringComparer.OrdinalIgnoreCase);
            int Depth(MasterImportRow r) { int d = 0; for (var p = r; p.Text("Thuộc đơn vị (mã)") is { } c && byCode.TryGetValue(c, out var up) && d < 50; p = up) d++; return d; }
            return await EachAsync(context, rows.Rows.OrderBy(Depth).ThenBy(r => r.Row), Table, async r =>
            {
                string code = r.Text("Mã đơn vị")!;
                var exist = await context.Db.OrganizationUnit.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code && !x.IsDeleted);
                var q = From<OrganizationUnitRequest>(exist);
                q.Code = code; q.Name = r.Text("Tên đơn vị"); q.UnitType = r.Text("Loại đơn vị");
                if (r.Text("Thuộc đơn vị (mã)") is { } parent) q.ParentId = await context.Db.OrganizationUnit.AsNoTracking().Where(x => x.Code == parent && !x.IsDeleted).Select(x => (Guid?)x.Id).FirstOrDefaultAsync();
                return Error(await service.Save(q, Type(exist)));
            });
        }
    }

    public sealed class MasterImportPositionWriter(IPositionService service) : MasterImportWriterBase
    {
        public override string Table => "02";
        public override int Order => 20;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var company = await CompanyAsync(context);
            return await EachAsync(context, rows.Rows, Table, async r =>
            {
                string code = r.Text("Mã chức vụ")!;
                var exist = await context.Db.Position.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code && !x.IsDeleted);
                var q = From<PositionRequest>(exist);
                q.Code = code; q.Name = r.Text("Tên chức vụ"); q.CompanyId ??= company; q.Status ??= "Active";
                return Error(await service.Save(q, Type(exist)));
            });
        }
    }

    public sealed class MasterImportUnitWriter(IUnitMeasureService service) : MasterImportWriterBase
    {
        public override string Table => "05";
        public override int Order => 30;

        public override Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows) => EachAsync(context, rows.Rows, Table, async r =>
        {
            string code = r.Text("Mã ĐVT")!;
            var exist = await context.Db.UnitMeasure.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code && !x.IsDeleted);
            var saved = await service.SaveWithConversion(new UnitPackRequest { Id = exist?.Id, Kind = UnitMeasureService.KindBase, Code = code, Name = r.Text("Tên ĐVT"), Symbol = r.Text("Ký hiệu"), Status = exist?.Status });
            if (Error(saved) is { } error) return error;
            // Form nhập tay không có ô Số chữ số lẻ nên ghi thêm ở đây.
            var unit = await context.Db.UnitMeasure.FirstAsync(x => x.Id == saved.Data!.Id);
            unit.DecimalPrecision = (int?)r.Number("Số chữ số lẻ");
            await context.Db.SaveChangesAsync(Model.Helper.ConstantHelper.TypeSave.Update);
            return null;
        });
    }

    public sealed class MasterImportIngredientGroupWriter(IIngredientCategoryService service) : MasterImportWriterBase
    {
        public override string Table => "10";
        public override int Order => 40;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
            => await EachAsync(context, rows.Rows, Table, async r => Error(await service.Save(new IngredientCategoryRequest { Name = r.Text("Tên nhóm nguyên liệu"), Status = "Active" }, Type(null))));
    }

    public sealed class MasterImportSupplierWriter(ISupplierService service) : MasterImportWriterBase
    {
        public override string Table => "11";
        public override int Order => 50;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var company = await CompanyAsync(context);
            return await EachAsync(context, rows.Rows, Table, async r =>
            {
                string code = r.Text("Mã NCC")!;
                var exist = await context.Db.Supplier.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code && !x.IsDeleted);
                var q = From<SupplierRequest>(exist);
                q.CompanyId ??= company; q.Status ??= "Active";
                q.Name = r.Text("Tên NCC"); q.SupplierType = r.Text("Loại NCC"); q.Phone = r.Text("Điện thoại");
                q.TaxCode = r.Text("Mã số thuế") ?? q.TaxCode; q.Email = r.Text("Email") ?? q.Email; q.Address = r.Text("Địa chỉ") ?? q.Address;
                q.ContactName = r.Text("Người liên hệ") ?? q.ContactName; q.ContactPhone = r.Text("SĐT liên hệ") ?? q.ContactPhone;
                return await SaveAsync(DocumentKind.Supplier, code, exist, () => service.Save(q, Type(exist)));
            });
        }
    }

    // NAP-1.3 – đợt 2.

    public sealed class MasterImportPackWriter(IUnitMeasureService service) : MasterImportWriterBase
    {
        public override string Table => "06";
        public override int Order => 110;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var units = await IdsAsync(context.Db.UnitMeasure.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Code, x.Id));
            return await EachAsync(context, rows.Rows, Table, async r =>
            {
                string code = r.Text("Mã quy cách")!;
                var exist = await context.Db.UnitMeasure.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code && !x.IsDeleted);
                var saved = await service.SaveWithConversion(new UnitPackRequest
                {
                    Id = exist?.Id, Kind = UnitMeasureService.KindPack, PackType = r.Text("Loại bao gói"), Quantity = r.Number("Số lượng bên trong"), BaseUnitId = Find(units, r.Text("ĐVT bên trong")), Status = exist?.Status,
                });
                if (Error(saved) is { } error) return error;
                if (saved.Data!.Reused) return $"Quy cách này đã có với mã {saved.Data.Code}.";
                // Mã quy cách theo tệp thay mã máy tự đặt từ tên.
                var unit = await context.Db.UnitMeasure.FirstAsync(x => x.Id == saved.Data.Id);
                unit.Code = code;
                await context.Db.SaveChangesAsync(Model.Helper.ConstantHelper.TypeSave.Update);
                return null;
            });
        }
    }

    public sealed class MasterImportEmployeeWriter(IEmployeeService service, IOrganizationUnitService orgService) : MasterImportWriterBase
    {
        public override string Table => "03";
        public override int Order => 120;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var db = context.Db;
            var orgs = await IdsAsync(db.OrganizationUnit.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Code, x.Id));
            var positions = await IdsAsync(db.Position.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Code, x.Id));
            string? error = await EachAsync(context, rows.Rows, Table, async r =>
            {
                string code = r.Text("Mã nhân viên")!;
                var exist = await db.Employee.AsNoTracking().FirstOrDefaultAsync(x => (x.Code == code || x.Code == null && x.EmployeeCode == code) && !x.IsDeleted);
                var q = From<EmployeeRequest>(exist);
                q.FullName = r.Text("Họ tên"); q.OrganizationUnitId = Find(orgs, r.Text("Mã đơn vị")); q.PositionId = Find(positions, r.Text("Mã chức vụ")); q.Phone = r.Text("Điện thoại");
                q.Email = r.Text("Email") ?? q.Email; q.Gender = r.Text("Giới tính") ?? q.Gender; q.DateOfBirth = r.Date("Ngày sinh") ?? q.DateOfBirth; q.HireDate = r.Date("Ngày vào làm") ?? q.HireDate; q.Address = r.Text("Địa chỉ") ?? q.Address;
                // Vai trên hệ thống: không có cột ở Employee (GAP-NAP-2) → lập yêu cầu cấp tài khoản D-82 / D-150 cho IT, không tạo mật khẩu ở đây.
                q.AccountGroups = r.Text("Vai trên hệ thống");
                q.RequestWebAccount = q.AccountGroups != null;
                return await SaveAsync(DocumentKind.Employee, code, exist, () => service.Save(q, Type(exist)));
            });
            if (error != null) return error;

            var employees = await IdsAsync(db.Employee.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Code ?? x.EmployeeCode, x.Id));
            error = await EachAsync(context, rows.Rows.Where(r => r.Values.GetValueOrDefault("Là trưởng đơn vị") != null), Table, async r =>
            {
                Guid id = employees[r.Text("Mã nhân viên")!], org = orgs[r.Text("Mã đơn vị")!];
                var unit = await db.OrganizationUnit.AsNoTracking().FirstAsync(x => x.Id == org);
                bool head = r.Yes("Là trưởng đơn vị");
                if (head == (unit.ManagerId == id)) return null;
                var q = From<OrganizationUnitRequest>(unit);
                q.ManagerId = head ? id : null;
                return Error(await orgService.Save(q, Type(unit)));
            });
            if (error != null) return error;

            var wanted = rows.Rows.Where(r => r.Change != "SAME" && r.Text("Vai trên hệ thống") != null).Select(r => (Row: r, Id: employees[r.Text("Mã nhân viên")!])).ToList();
            if (wanted.Count > 0)
            {
                var ids = wanted.Select(w => w.Id).ToList();
                var asked = (await db.ApprovalRequest.AsNoTracking().Where(a => !a.IsDeleted && a.BusinessId != null && ids.Contains(a.BusinessId.Value) && a.BusinessType == Model.Helper.AccountLifecycleCodes.CreateBusinessType).Select(a => a.BusinessId!.Value).ToListAsync()).ToHashSet();
                var has = (await (from u in db.User.AsNoTracking() join e in db.Employee.AsNoTracking() on u.PersonId equals e.PersonId where !u.IsDeleted && e.PersonId != null && ids.Contains(e.Id) select e.Id).ToListAsync()).ToHashSet();
                int made = wanted.Count(w => asked.Contains(w.Id));
                if (made > 0) context.Notes.Add($"Đã lập {made:N0} yêu cầu cấp tài khoản, chờ Quản trị hệ thống duyệt ở mục Phê duyệt.");
                var missing = wanted.Where(w => !asked.Contains(w.Id) && !has.Contains(w.Id)).Select(w => w.Row.Text("Mã nhân viên")).ToList();
                if (missing.Count > 0) context.Notes.Add($"{missing.Count:N0} nhân viên chưa lập được yêu cầu cấp tài khoản, tạo tay ở màn Nhân viên: {string.Join(", ", missing.Take(30))}{(missing.Count > 30 ? "…" : ".")}");
            }
            return null;
        }
    }

    public sealed class MasterImportVehicleWriter(IVehicleService service) : MasterImportWriterBase
    {
        public override string Table => "04";
        public override int Order => 130;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var employees = await IdsAsync(context.Db.Employee.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Code ?? x.EmployeeCode, x.Id));
            return await EachAsync(context, rows.Rows, Table, async r =>
            {
                string code = r.Text("Mã xe")!;
                var exist = await context.Db.Vehicle.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code && !x.IsDeleted);
                var q = From<VehicleRequest>(exist);
                q.LicensePlate = r.Text("Biển số"); q.Capacity = r.Number("Tải trọng (kg)"); q.VehicleType = r.Text("Loại xe") ?? q.VehicleType; q.DefaultDriverEmployeeId = Find(employees, r.Text("Tài xế mặc định (mã NV)")) ?? q.DefaultDriverEmployeeId; q.Status ??= "Active";
                return await SaveAsync(DocumentKind.Vehicle, code, exist, () => service.Save(q, Type(exist)));
            });
        }
    }

    public sealed class MasterImportWarehouseWriter(IWarehouseService service) : MasterImportWriterBase
    {
        public override string Table => "07";
        public override int Order => 140;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var orgs = await context.Db.OrganizationUnit.AsNoTracking().Where(x => !x.IsDeleted).ToListAsync();
            return await EachAsync(context, rows.Rows, Table, async r =>
            {
                string code = r.Text("Mã kho")!;
                var exist = await context.Db.Warehouse.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code && !x.IsDeleted);
                var org = orgs.First(o => string.Equals(o.Code, r.Text("Mã đơn vị quản lý"), StringComparison.OrdinalIgnoreCase));
                var q = From<WarehouseRequest>(exist);
                q.Name = r.Text("Tên kho"); q.WarehouseType = r.Text("Loại kho"); q.OrganizationUnitId = org.Id; q.CompanyId = org.CompanyId; q.Address = r.Text("Địa chỉ") ?? q.Address; q.Status ??= "Active";
                return await SaveAsync(DocumentKind.Warehouse, code, exist, () => service.Save(q, Type(exist)));
            });
        }
    }

    public sealed class MasterImportZoneWriter(IStorageZoneService service) : MasterImportWriterBase
    {
        public override string Table => "08";
        public override int Order => 150;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var warehouses = await IdsAsync(context.Db.Warehouse.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Code, x.Id));
            return await EachAsync(context, rows.Rows, Table, async r =>
            {
                string code = r.Text("Mã khu")!;
                var exist = await context.Db.StorageZone.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code && !x.IsDeleted);
                var q = From<StorageZoneRequest>(exist);
                q.Code = code; q.Name = r.Text("Tên khu"); q.WarehouseId = warehouses[r.Text("Mã kho")!]; q.TemperatureMin = r.Number("Nhiệt độ thấp nhất (°C)") ?? q.TemperatureMin; q.TemperatureMax = r.Number("Nhiệt độ cao nhất (°C)") ?? q.TemperatureMax; q.Status ??= "Active";
                return Error(await service.Save(q, Type(exist)));
            });
        }
    }

    public sealed class MasterImportLineWriter(IProductionLineService service) : MasterImportWriterBase
    {
        public override string Table => "09";
        public override int Order => 160;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var orgs = await context.Db.OrganizationUnit.AsNoTracking().Where(x => !x.IsDeleted).ToListAsync();
            return await EachAsync(context, rows.Rows, Table, async r =>
            {
                string code = r.Text("Mã dây chuyền")!;
                var exist = await context.Db.ProductionLine.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code && !x.IsDeleted);
                var org = orgs.First(o => string.Equals(o.Code, r.Text("Mã đơn vị"), StringComparison.OrdinalIgnoreCase));
                var q = From<ProductionLineRequest>(exist);
                q.Code = code; q.Name = r.Text("Tên dây chuyền"); q.CapacityMealPerBatch = r.Number("Số suất / mẻ"); q.MinutesPerBatch = r.Number("Số phút / mẻ"); q.OrganizationUnitId = org.Id; q.CompanyId = org.CompanyId; q.Status ??= "Active";
                return Error(await service.Save(q, Type(exist)));
            });
        }
    }

    public sealed class MasterImportIngredientWriter(IIngredientService service) : MasterImportWriterBase
    {
        public override string Table => "12";
        public override int Order => 170;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var db = context.Db;
            var groups = await IdsAsync(db.IngredientCategory.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Name, x.Id));
            var units = await IdsAsync(db.UnitMeasure.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Code, x.Id));
            int prepped = 0;
            string? error = await EachAsync(context, rows.Rows, Table, async r =>
            {
                string code = r.Text("Mã nguyên liệu")!;
                var exist = await db.Ingredient.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code && !x.IsDeleted);
                var q = From<IngredientRequest>(exist);
                Guid? unit = Find(units, r.Text("ĐVT kho"));
                // Đổi ĐVT kho → đơn vị mua / xuất cũ về theo ĐVT kho mới (bảng giá giữ đơn vị mua riêng của từng NCC).
                if (q.BaseUnitId != unit) { q.PurchaseUomId = null; q.IssueUomId = null; }
                q.Name = r.Text("Tên nguyên liệu"); q.IngredientCategoryId = Find(groups, r.Text("Nhóm")); q.BaseUnitId = unit; q.StorageType = r.Text("Kiểu bảo quản"); q.RequiresPrep = r.Yes("Cần sơ chế");
                q.StandardWastePercent = r.Number("Hao hụt sơ chế (%)") ?? q.StandardWastePercent; q.IsExpiryManaged = r.Yes("Quản lý hạn dùng"); q.ExpiryControl = q.IsExpiryManaged;
                q.ShelfLifeDays = (int?)r.Number("Số ngày hạn dùng") ?? q.ShelfLifeDays; q.MinimumStock = r.Number("Tồn tối thiểu") ?? q.MinimumStock; q.SafetyStock = r.Number("Tồn an toàn") ?? q.SafetyStock;
                q.KitchenHoldHours = (int?)r.Number("Giờ giữ ở kho bảo quản") ?? q.KitchenHoldHours; q.Status ??= "Active";
                if (await SaveAsync(DocumentKind.Ingredient, code, exist, () => service.Save(q, Type(exist))) is { } failed) return failed;
                if (!r.Yes("Cần sơ chế")) return null;
                // Mã Đã sơ chế tạo ngay trong giao dịch này ở mọi Prep:Mode (không chờ job 05:00, bật FULL sau vẫn đủ mã).
                Guid id = exist?.Id ?? await db.Ingredient.AsNoTracking().Where(x => x.Code == code && !x.IsDeleted).Select(x => x.Id).FirstAsync();
                var (_, formError) = await service.EnsureFormAsync(id, IngredientService.ProcessStates.Prepped);
                if (formError == null) prepped++;
                return formError;
            });
            if (error == null && prepped > 0) context.Notes.Add($"{prepped:N0} nguyên liệu cần sơ chế đã có mã Đã sơ chế.");
            return error;
        }
    }

    public sealed class MasterImportDishGroupWriter(IDishCategoryService service) : MasterImportWriterBase
    {
        public override string Table => "14";
        public override int Order => 180;

        public override async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            var lines = await IdsAsync(context.Db.ProductionLine.AsNoTracking().Where(x => !x.IsDeleted), x => new(x.Code, x.Id));
            return await EachAsync(context, rows.Rows, Table, async r =>
            {
                string name = r.Text("Tên nhóm món")!;
                var exist = await context.Db.DishCategory.AsNoTracking().FirstOrDefaultAsync(x => x.Name == name && !x.IsDeleted);
                var q = From<DishCategoryRequest>(exist);
                q.Name = name; q.ProductionLineId = Find(lines, r.Text("Mã dây chuyền")); q.Status ??= "Active";
                return Error(await service.Save(q, Type(exist)));
            });
        }
    }
}
