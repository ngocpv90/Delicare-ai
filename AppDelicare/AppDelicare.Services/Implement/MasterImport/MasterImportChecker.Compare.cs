#nullable enable
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Implement
{
    public sealed partial class MasterImportChecker
    {
        /// <summary>So từng dòng với hệ thống: chưa có → Thêm; khác → Sửa (cũ → mới từng ô); giống → bỏ qua. Ô trống trong tệp = giữ nguyên giá trị đang có.</summary>
        private void Compare(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            foreach (var r in rows)
            {
                if (_failed.Contains((t.Code, r.Row)) || Snapshot(t.Code, r) is not { } old) continue;
                var changed = t.Columns.Where(c => !(t.Key.Contains(c.Name)) && r.Values.GetValueOrDefault(c.Name) != null && old.ContainsKey(c.Name) && !Equal(c, r.Values[c.Name], old[c.Name])).ToList();
                r.Change = changed.Count == 0 ? Same : Edit;
                if (changed.Count > 0 && t.Code is ("20" or "21"))
                {
                    Error(t, r, changed[0].Name, MasterImportRule.Rule, "Hợp đồng này đã có trong hệ thống với giá trị khác.", "Sửa ở màn Hợp đồng, hoặc trả ô này về giá trị cũ.");
                    continue;
                }
                foreach (var c in changed)
                {
                    var item = Item(MasterImportGroup.Edit, t, r, c.Name, null, null);
                    item.OldValue = Show(t, c.Name, old[c.Name]) ?? "(trống)";
                    _check.Items.Add(item);
                }
            }
            if (t.Code == "16") RemovedLines(t, rows);
        }

        private static bool Equal(MasterImportColumn c, object? a, object? b) => (a, b) switch
        {
            (decimal x, decimal y) => Math.Abs(x - y) < 0.0000005m,
            (DateTime x, DateTime y) => x.Date == y.Date,
            (string x, string y) => c.Type is MasterImportColumnType.Text ? x.Trim() == y.Trim() : x.Trim().Equals(y.Trim(), StringComparison.OrdinalIgnoreCase),
            (bool x, null) => !x,
            _ => Equals(a, b),
        };

        /// <summary>Công thức trong tệp là trọn bộ: nguyên liệu đang có mà tệp không ghi → bỏ, phải hiện cho người nạp thấy.</summary>
        private void RemovedLines(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            foreach (var dish in rows.Where(r => r.Text("Mã món") != null).GroupBy(r => r.Text("Mã món")!, StringComparer.OrdinalIgnoreCase))
            {
                if (RecipeOf(dish.Key) is not { } recipe) continue;
                var inFile = dish.Select(r => r.Text("Mã nguyên liệu")).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var line in db.RecipeLines[recipe.Id].Where(l => l.Quantity > 0 && RootCode(l.IngredientId) is { } c && !inFile.Contains(c)))
                {
                    var first = dish.First();
                    first.Change = Edit;
                    _check.Items.Add(new MasterImportRowModel
                    {
                        Group = MasterImportGroup.Edit, Table = t.Code, TableName = t.Name, Row = first.Row, Column = "Mã nguyên liệu", Subject = $"{dish.Key} · {NameOfIngredient(RootCode(line.IngredientId))}",
                        OldValue = $"{MasterImportReader.Num(line.Quantity)} {db.CodeOf(line.UnitId)}", Value = "(bỏ khỏi công thức)",
                    });
                }
            }
        }

        /// <summary>Tệp không chọn dòng nào của khách làm mặc định thì hệ thống tự chọn một dòng – không coi đó là khác tệp.</summary>
        private bool Chosen(string table, MasterImportRow row, string column, bool current)
            => current && !_check.Table(table)!.Rows.Any(r => r.Yes(column) && string.Equals(r.Text("Mã khách"), row.Text("Mã khách"), StringComparison.OrdinalIgnoreCase)) ? row.Yes(column) : current;

        private Recipe? RecipeOf(string dish) => db.Dishes.TryGetValue(dish, out var d) ? db.Recipes.GetValueOrDefault(d.Id) : null;

        private Dictionary<Guid, Guid>? _roots;
        /// <summary>Mã gốc của nguyên liệu (dòng công thức có thể trỏ mã sơ chế).</summary>
        private string? RootCode(Guid id) => db.CodeOf((_roots ??= db.Prepped.ToDictionary(p => p.Value.Id, p => p.Key)).TryGetValue(id, out var root) ? root : id);

        /// <summary>Giá trị đang có theo tên cột mẫu; null = chưa có bản ghi. Cột không đưa vào = không so được (không báo Sửa).</summary>
        private Dictionary<string, object?>? Snapshot(string table, MasterImportRow r)
        {
            string Of(string c) => r.Text(c) ?? string.Empty;
            switch (table)
            {
                case "01": return db.Orgs.GetValueOrDefault(Of("Mã đơn vị")) is not { } org ? null : new() { ["Tên đơn vị"] = org.Name, ["Loại đơn vị"] = org.UnitType, ["Thuộc đơn vị (mã)"] = db.CodeOf(org.ParentId) };
                case "02": return db.Positions.GetValueOrDefault(Of("Mã chức vụ")) is not { } pos ? null : new() { ["Tên chức vụ"] = pos.Name };
                case "05": return db.Units.GetValueOrDefault(Of("Mã ĐVT")) is not { } u ? null : new() { ["Tên ĐVT"] = u.Name, ["Ký hiệu"] = u.Symbol, ["Số chữ số lẻ"] = (decimal?)u.DecimalPrecision };
                case "10": return db.IngredientGroups.ContainsKey(Of("Tên nhóm nguyên liệu")) ? [] : null;
                case "11":
                    return db.Suppliers.GetValueOrDefault(Of("Mã NCC")) is not { } s ? null : new()
                    {
                        ["Tên NCC"] = s.Name, ["Loại NCC"] = s.SupplierType, ["Mã số thuế"] = s.TaxCode, ["Điện thoại"] = CustomerRules.NormalizePhone(s.Phone), ["Email"] = s.Email, ["Địa chỉ"] = s.Address,
                        ["Người liên hệ"] = s.ContactName, ["SĐT liên hệ"] = CustomerRules.NormalizePhone(s.ContactPhone),
                    };
                case "03":
                    return db.Employees.GetValueOrDefault(Of("Mã nhân viên")) is not { } e ? null : new()
                    {
                        ["Họ tên"] = e.FullName, ["Mã đơn vị"] = db.CodeOf(e.OrganizationUnitId), ["Mã chức vụ"] = db.CodeOf(e.PositionId), ["Điện thoại"] = CustomerRules.NormalizePhone(e.Phone), ["Email"] = e.Email,
                        ["Giới tính"] = e.Gender, ["Ngày sinh"] = e.DateOfBirth, ["Ngày vào làm"] = e.HireDate, ["Địa chỉ"] = e.Address,
                        ["Là trưởng đơn vị"] = db.Orgs.GetValueOrDefault(Of("Mã đơn vị"))?.ManagerId == e.Id,
                    };
                case "04":
                    return db.Vehicles.GetValueOrDefault(Of("Mã xe")) is not { } v ? null : new()
                    { ["Biển số"] = v.LicensePlate, ["Loại xe"] = v.VehicleType, ["Tải trọng (kg)"] = v.Capacity, ["Tài xế mặc định (mã NV)"] = db.CodeOf(v.DefaultDriverEmployeeId) };
                case "06":
                    if (db.Units.GetValueOrDefault(Of("Mã quy cách")) is not { } pack) return null;
                    var conv = db.Conversions.FirstOrDefault(c => c.FromUnitId == pack.Id);
                    return new() { ["Loại bao gói"] = pack.UnitType, ["Số lượng bên trong"] = conv?.ConversionFactor, ["ĐVT bên trong"] = db.CodeOf(conv?.ToUnitId) };
                case "07":
                    return db.Warehouses.GetValueOrDefault(Of("Mã kho")) is not { } w ? null : new()
                    { ["Tên kho"] = w.Name, ["Loại kho"] = w.WarehouseType, ["Mã đơn vị quản lý"] = db.CodeOf(w.OrganizationUnitId), ["Địa chỉ"] = w.Address };
                case "08":
                    return db.Zones.GetValueOrDefault(Of("Mã khu")) is not { } z ? null : new()
                    { ["Mã kho"] = db.CodeOf(z.WarehouseId), ["Tên khu"] = z.Name, ["Nhiệt độ thấp nhất (°C)"] = z.TemperatureMin, ["Nhiệt độ cao nhất (°C)"] = z.TemperatureMax };
                case "09":
                    return db.Lines.GetValueOrDefault(Of("Mã dây chuyền")) is not { } l ? null : new()
                    { ["Tên dây chuyền"] = l.Name, ["Số suất / mẻ"] = l.CapacityMealPerBatch, ["Số phút / mẻ"] = l.MinutesPerBatch, ["Mã đơn vị"] = db.CodeOf(l.OrganizationUnitId) };
                case "12":
                    return db.Ingredients.GetValueOrDefault(Of("Mã nguyên liệu")) is not { } i ? null : new()
                    {
                        ["Tên nguyên liệu"] = i.Name, ["Nhóm"] = db.CodeOf(i.IngredientCategoryId ?? i.CategoryId), ["ĐVT kho"] = db.CodeOf(BaseUnit(i)), ["Kiểu bảo quản"] = i.StorageType == "AMBIENT" ? "DRY" : i.StorageType,
                        // Thiếu mã sơ chế → coi là Sửa để lần nạp này tạo mã.
                        ["Cần sơ chế"] = i.RequiresPrep && (db.Prepped.ContainsKey(i.Id) || !r.Yes("Cần sơ chế")), ["Hao hụt sơ chế (%)"] = i.StandardWastePercent, ["Quản lý hạn dùng"] = i.IsExpiryManaged,
                        ["Số ngày hạn dùng"] = (decimal?)i.ShelfLifeDays, ["Tồn tối thiểu"] = i.MinimumStock, ["Tồn an toàn"] = i.SafetyStock, ["Giờ giữ ở kho bảo quản"] = (decimal?)i.KitchenHoldHours,
                    };
                case "14": return db.DishGroups.GetValueOrDefault(Of("Tên nhóm món")) is not { } g ? null : new() { ["Mã dây chuyền"] = db.CodeOf(g.ProductionLineId) };
                case "13":
                    return Price(Of("Mã NCC"), Of("Mã nguyên liệu")).FirstOrDefault(p => p.EffectiveFrom?.Date == r.Date("Áp dụng từ")) is not { } sm ? null : new()
                    {
                        ["NCC ưu tiên"] = sm.IsPreferred, ["Đặt tối thiểu"] = sm.MinimumOrderQuantity ?? sm.MinimumOrderQty, ["Số ngày đặt trước"] = (decimal?)sm.LeadTimeDays, ["Ngày giao"] = sm.DeliveryFrequency,
                    };
                case "15":
                    return db.Dishes.GetValueOrDefault(Of("Mã món")) is not { } d ? null : new()
                    { ["Tên món"] = d.Name, ["Nhóm món"] = db.CodeOf(d.DishCategoryId ?? d.CategoryId), ["Định lượng chín (g / suất)"] = d.StandardServingSize ?? d.StandardPortion, ["Mô tả"] = d.Description };
                case "16":
                    if (RecipeOf(Of("Mã món")) is not { } recipe || db.RecipeLines[recipe.Id].FirstOrDefault(x => string.Equals(RootCode(x.IngredientId), Of("Mã nguyên liệu"), StringComparison.OrdinalIgnoreCase)) is not { } line) return null;
                    decimal servings = recipe.StandardOutputQty is > 0 ? recipe.StandardOutputQty.Value : rules.RecipeStandardServings;
                    return new()
                    {
                        ["Lượng tinh / 100 suất"] = Math.Round(line.Quantity * FileServings / servings, 6), ["ĐVT"] = db.CodeOf(line.UnitId), ["Hao hụt sơ chế (%)"] = line.WastePercent, ["Hao hụt chế biến (%)"] = line.ExpectedWasteRate,
                        ["Ghi chú sơ chế"] = line.PreparationNote,
                    };
                case "17":
                {
                    if (db.Customers.GetValueOrDefault(Of("Mã khách")) is not { } c) return null;
                    bool person = c.CustomerType == "INDIVIDUAL";
                    var snap = new Dictionary<string, object?>
                    {
                        ["MST / CCCD"] = person ? (c.IdentityNumber is { Length: > 0 } id ? id : c.TaxCode) : c.TaxCode, ["Tên khách"] = c.Name, ["Tên giao dịch"] = c.DisplayName, ["Điện thoại"] = CustomerRules.NormalizePhone(c.PhoneNumber),
                        ["Email"] = c.Email, ["Địa chỉ"] = c.Address,
                    };
                    // GAP-NAP-3: người phụ trách lưu theo tài khoản; nhân viên chưa có tài khoản thì chưa gán được nên không so.
                    if (r.Text("NV phụ trách (mã NV)") is { } emp && db.EmployeeCodeByUser.Values.Contains(emp, StringComparer.OrdinalIgnoreCase)) snap["NV phụ trách (mã NV)"] = c.UserAssignId is { } uid ? db.EmployeeCodeByUser.GetValueOrDefault(uid) : null;
                    return snap;
                }
                case "18":
                {
                    if (!db.Customers.TryGetValue(Of("Mã khách"), out var cus) || db.Contacts.FirstOrDefault(x => x.CustomerId == cus.Id && string.Equals((x.FullName ?? x.Name)?.Trim(), Of("Họ tên"), StringComparison.OrdinalIgnoreCase)) is not { } k) return null;
                    return new()
                    {
                        ["Chức vụ"] = k.Position, ["Điện thoại"] = CustomerRules.NormalizePhone(k.Phone), ["Email"] = k.Email, ["Đại diện pháp luật"] = CustomerRules.HasRole(k.Roles, CustomerRules.LegalRep),
                        ["Chủ doanh nghiệp"] = CustomerRules.HasRole(k.Roles, CustomerRules.Owner), ["Người liên hệ"] = CustomerRules.HasRole(k.Roles, CustomerRules.Contact), ["Liên hệ chính"] = Chosen(table, r, "Liên hệ chính", k.IsPrimary == true),
                    };
                }
                case "19":
                    return db.Locations.GetValueOrDefault(Of("Mã điểm giao")) is not { } loc ? null : new()
                    {
                        ["Tên điểm giao"] = loc.Name, ["Địa chỉ"] = loc.Address, ["Người nhận"] = loc.ContactName, ["SĐT người nhận"] = CustomerRules.NormalizePhone(loc.ContactPhone), ["Nhận từ giờ"] = loc.DeliveryWindowFrom,
                        ["Đến giờ"] = loc.DeliveryWindowTo, ["Vĩ độ"] = loc.Latitude, ["Kinh độ"] = loc.Longitude, ["Mặc định"] = Chosen(table, r, "Mặc định", loc.IsDefault),
                    };
                case "20":
                    return db.Contracts.GetValueOrDefault(Of("Số hợp đồng giấy")) is not { } ct ? null : new()
                    {
                        ["Mã khách"] = db.CodeOf(ct.CustomerId), ["Ngày ký"] = ct.SignedDate, ["Hiệu lực từ"] = ct.EffectiveFrom, ["Hiệu lực đến"] = ct.EffectiveTo, ["Thời hạn thanh toán"] = ct.PaymentTerm,
                        ["Tính tiền theo"] = ContractConfig.BillingBasisOf(ct.ConfigJson), ["Chỉ dùng nguyên liệu chuẩn"] = ct.StandardIngredientOnly,
                    };
                case "21":
                    if (db.Contracts.GetValueOrDefault(Of("Số hợp đồng giấy")) is not { } parent) return null;
                    return new() { ["Đơn giá chưa VAT (đ / suất)"] = db.ContractMeals[parent.Id].FirstOrDefault(m => string.Equals(m.MealType, Of("Bữa"), StringComparison.OrdinalIgnoreCase))?.UnitPrice };
                default: return null;
            }
        }
    }
}
