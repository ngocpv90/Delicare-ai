#nullable enable
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using static AppDelicare.Services.Implement.MasterImportRule;

namespace AppDelicare.Services.Implement
{
    public sealed partial class MasterImportChecker
    {
        private void Rules(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            switch (t.Code)
            {
                case "01": OrgRules(t, rows); break;
                case "03": EmployeeRowRules(t, rows); break;
                case "04": Unique(t, rows, "Biển số", x => db.Vehicles.Values.Where(v => v.LicensePlate != null).Select(v => (v.LicensePlate!, v.Code)), "Mã xe"); break;
                case "05": foreach (var r in rows) if (r.Text("Mã ĐVT") is { } c && db.Units.GetValueOrDefault(c)?.UomType == UnitMeasureService.KindPack) Error(t, r, "Mã ĐVT", Rule, "Mã này đang là quy cách đóng gói trong hệ thống.", "Đặt mã khác."); break;
                case "06": PackRules(t, rows); break;
                case "08":
                    foreach (var r in rows)
                    {
                        if (r.Number("Nhiệt độ thấp nhất (°C)") >= r.Number("Nhiệt độ cao nhất (°C)")) Error(t, r, "Nhiệt độ thấp nhất (°C)", Rule, "Nhiệt độ thấp nhất phải nhỏ hơn cao nhất.", "Sửa lại hai ô nhiệt độ.");
                    }
                    break;
                case "11":
                    foreach (var r in rows)
                    {
                        Email(t, r);
                        if (r.Text("Mã số thuế") is { } tax && !CustomerRules.IsBusinessTax(tax) && !CustomerRules.IsIdentity(tax)) Error(t, r, "Mã số thuế", Rule, "Mã số thuế phải 10 số, 10 số-3 số, hoặc 12 số.", "Kiểm tra số 0 ở đầu.");
                        foreach (string c in new[] { "Điện thoại", "SĐT liên hệ" }) Phone(t, r, c, hotline: true);
                    }
                    break;
                case "12": IngredientRules(t, rows); break;
                case "13": PriceRules(t, rows); break;
                case "16": RecipeRules(t, rows); break;
                case "17": CustomerRowRules(t, rows); break;
                case "18": ContactRules(t, rows); break;
                case "19": LocationRules(t, rows); break;
                case "20": ContractRules(t, rows); break;
                case "22": OpeningRules(t, rows); break;
            }
        }

        private void Email(MasterImportTable t, MasterImportRow r)
        {
            if (r.Text("Email") is { } e && !CustomerRules.IsEmail(e)) Error(t, r, "Email", Rule, ConstantHelper.Message.CustomerEmailFormat, "Sửa lại email hoặc để trống.");
        }

        private void Phone(MasterImportTable t, MasterImportRow r, string column, bool hotline = false)
        {
            if (r.Text(column) is not { } p || CustomerRules.IsPhone(p) || hotline && p.Length is >= 8 and <= 10 && (p.StartsWith("1800", StringComparison.Ordinal) || p.StartsWith("1900", StringComparison.Ordinal))) return;
            Error(t, r, column, Rule, "Số điện thoại chưa đúng: phải bắt đầu bằng 0 và đủ 10 – 11 số.", "Kiểm tra số 0 ở đầu, để ô ở dạng chữ.");
        }

        /// <summary>Giá trị không được trùng trong tệp và với bản ghi khác mã trong hệ thống.</summary>
        private void Unique(MasterImportTable t, IReadOnlyList<MasterImportRow> rows, string column, Func<int, IEnumerable<(string Value, string? Code)>> existing, string codeColumn)
        {
            static string N(string s) => new([.. s.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant)]);
            var inDb = existing(0).GroupBy(x => N(x.Value)).ToDictionary(g => g.Key, g => g.Select(x => x.Code).ToList());
            var inFile = rows.Select(r => r.Text(codeColumn)).Where(c => c != null).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var seen = new Dictionary<string, int>();
            foreach (var r in rows)
            {
                if (r.Text(column) is not { } v) continue;
                if (!seen.TryAdd(N(v), r.Row)) Error(t, r, column, Duplicate, $"Trùng {column} với dòng {seen[N(v)]}.", "Sửa một trong hai dòng.");
                // Bản ghi cùng mã nằm trong tệp thì tệp quyết định giá trị mới, chỉ báo trùng với bản ghi không có trong tệp.
                else if (inDb.GetValueOrDefault(N(v))?.FirstOrDefault(c => c == null || !inFile.Contains(c)) is { } other) Error(t, r, column, Duplicate, $"{column} đã dùng cho mã {other} trong hệ thống.", $"Dùng đúng mã {other} hoặc sửa {column}.");
            }
        }

        private void OrgRules(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            var parent = db.Orgs.ToDictionary(o => o.Key, o => db.CodeOf(o.Value.ParentId), StringComparer.OrdinalIgnoreCase);
            foreach (var r in rows) if (r.Text("Mã đơn vị") is { } c) parent[c] = r.Text("Thuộc đơn vị (mã)") ?? parent.GetValueOrDefault(c);
            foreach (var r in rows)
            {
                if (r.Text("Mã đơn vị") is not { } code) continue;
                if (r.Text("Thuộc đơn vị (mã)") == null && r.Text("Loại đơn vị") is { } type && type != "COMPANY" && parent.GetValueOrDefault(code) == null) Error(t, r, "Thuộc đơn vị (mã)", Required, "Thiếu đơn vị cấp trên.", "Chỉ Công ty được để trống ô này.");
                string? p = parent.GetValueOrDefault(code);
                for (int i = 0; p != null && i < 50; i++)
                {
                    if (p.Equals(code, StringComparison.OrdinalIgnoreCase)) { Error(t, r, "Thuộc đơn vị (mã)", Rule, ConstantHelper.Message.ParentCycle, "Sửa lại đơn vị cấp trên."); break; }
                    p = parent.GetValueOrDefault(p);
                }
            }
        }

        private void EmployeeRowRules(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            Unique(t, rows, "Điện thoại", _ => db.Employees.Values.Where(e => e.Phone != null && e.Status != EmployeeStatus.Resigned).Select(e => (EmployeeRules.NormalizePhone(e.Phone) ?? e.Phone!, e.Code ?? e.EmployeeCode)), "Mã nhân viên");
            var heads = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in rows)
            {
                Email(t, r);
                if (r.Text("Điện thoại") is { } p && !EmployeeRules.IsValidPhone(EmployeeRules.NormalizePhone(p))) Error(t, r, "Điện thoại", Rule, string.Format(ConstantHelper.Message.EmployeePhoneInvalid, p), "Số di động 10 số, bắt đầu bằng 0. Để ô ở dạng chữ.");
                if (r.Date("Ngày sinh") is { } b && b > today.AddYears(-15)) Error(t, r, "Ngày sinh", Rule, "Ngày sinh chưa hợp lý (dưới 15 tuổi).", "Kiểm tra năm sinh.");
                if (r.Yes("Là trưởng đơn vị") && r.Text("Mã đơn vị") is { } ou && !heads.TryAdd(ou, r.Row)) Error(t, r, "Là trưởng đơn vị", Duplicate, $"Đơn vị {ou} đã có trưởng ở dòng {heads[ou]}.", "Mỗi đơn vị chỉ một trưởng.");
            }
        }

        private void PackRules(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            var seen = new Dictionary<string, int>();
            foreach (var r in rows)
            {
                string? code = r.Text("Mã quy cách"), type = r.Text("Loại bao gói"), unit = r.Text("ĐVT bên trong");
                if (code != null && db.Units.GetValueOrDefault(code) is { } exist && exist.UomType != UnitMeasureService.KindPack) Error(t, r, "Mã quy cách", Rule, "Mã trùng với đơn vị gốc ở bảng 05.", "Đặt mã khác.");
                if (unit != null && db.Units.GetValueOrDefault(unit)?.UomType == UnitMeasureService.KindPack) Error(t, r, "ĐVT bên trong", Rule, "ĐVT bên trong phải là đơn vị gốc ở bảng 05.", "Chọn đơn vị gốc, vd CHAI, KG.");
                if (type == null || unit == null || r.Number("Số lượng bên trong") is not { } q) continue;
                string size = $"{type}|{Plain(q)}|{Plain(unit)}";
                if (!seen.TryAdd(size, r.Row)) { Error(t, r, "Mã quy cách", Duplicate, $"Quy cách này đã khai ở dòng {seen[size]}.", "Dùng chung một mã."); continue; }
                var same = db.Units.Values.FirstOrDefault(u => u.UomType == UnitMeasureService.KindPack && string.Equals(u.UnitType, type, StringComparison.OrdinalIgnoreCase) && !string.Equals(u.Code, code, StringComparison.OrdinalIgnoreCase)
                    && db.Conversions.Any(c => c.FromUnitId == u.Id && c.ConversionFactor == q && string.Equals(db.CodeOf(c.ToUnitId), unit, StringComparison.OrdinalIgnoreCase)));
                if (same != null) Error(t, r, "Mã quy cách", Duplicate, $"Quy cách này đã có trong hệ thống với mã {same.Code}.", $"Dùng mã {same.Code}.");
            }
        }

        private void IngredientRules(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            foreach (var r in rows)
            {
                if (r.Text("Mã nguyên liệu") is { } code && db.Ingredients.GetValueOrDefault(code) is { SourceIngredientId: not null }) Error(t, r, "Mã nguyên liệu", Rule, "Mã này là dạng đã sơ chế do hệ thống tự tạo.", "Dùng mã nguyên liệu gốc.");
                if (r.Text("ĐVT kho") is { } unit && db.Units.GetValueOrDefault(unit)?.UomType == UnitMeasureService.KindPack) Error(t, r, "ĐVT kho", Rule, "ĐVT kho phải là đơn vị gốc ở bảng 05, không phải quy cách.", "Chọn đơn vị gốc, vd KG, CHAI.");
                if (r.Yes("Cần sơ chế") && r.Number("Hao hụt sơ chế (%)") == null && !Bad(t, r, "Hao hụt sơ chế (%)")) Error(t, r, "Hao hụt sơ chế (%)", Required, "Cần sơ chế thì phải có % hao hụt.", "Ghi 15 cho 15 %, ghi 0 nếu không hao.");
                if (r.Yes("Quản lý hạn dùng") && r.Number("Số ngày hạn dùng") == null && !Bad(t, r, "Số ngày hạn dùng")) Error(t, r, "Số ngày hạn dùng", Required, "Quản lý hạn thì phải có số ngày.", "Ghi số ngày dùng được kể từ khi nhập.");
            }
        }

        private void PriceRules(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            var preferred = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in rows)
            {
                string? sup = r.Text("Mã NCC"), ing = r.Text("Mã nguyên liệu");
                UnitError(t, r, "ĐVT mua", ing);
                DateTime? from = r.Date("Áp dụng từ"), to = r.Date("Đến ngày");
                if (to < from) Error(t, r, "Đến ngày", Rule, "Đến ngày trước ngày áp dụng.", "Sửa lại ngày hoặc để trống.");
                if (r.Yes("NCC ưu tiên") && ing != null && !preferred.TryAdd(ing, r.Row)) Error(t, r, "NCC ưu tiên", Duplicate, $"Nguyên liệu này đã có NCC ưu tiên ở dòng {preferred[ing]}.", "Mỗi nguyên liệu chỉ một NCC ưu tiên.");
                if (r.Text("Ngày giao") is { } days)
                {
                    string? n = SupplierMaterialService.NormalizeDeliveryDays(days);
                    if (n == null || n.Length > 100) Error(t, r, "Ngày giao", Rule, "Không đọc được ngày giao.", "Gõ như T2,T4,T6 hoặc Hàng ngày.");
                    else r.Values["Ngày giao"] = n;
                }
                if (sup == null || ing == null || from == null || Price(sup, ing).Count == 0) continue;
                var others = Price(sup, ing);
                if (others.FirstOrDefault(o => (o.EffectiveFrom?.Date ?? DateTime.MinValue) == from) is { } same)
                {
                    if (same.UnitPrice != r.Number("Đơn giá chưa VAT (đ)") || !string.Equals(db.CodeOf(same.PurchaseUomId), r.Text("ĐVT mua"), StringComparison.OrdinalIgnoreCase) || to != null && same.EffectiveTo?.Date != to)
                        Error(t, r, "Đơn giá chưa VAT (đ)", Rule, string.Format(ConstantHelper.Message.SupplierPriceSameStart, Day(from.Value)), "Đổi ngày áp dụng, hoặc sửa giá ở màn Bảng giá nhà cung cấp.");
                }
                else if (others.FirstOrDefault(o => (o.EffectiveFrom?.Date ?? DateTime.MinValue) > from && (to == null || o.EffectiveFrom!.Value.Date <= to)) is { } later)
                {
                    Error(t, r, "Áp dụng từ", Rule, string.Format(ConstantHelper.Message.SupplierPriceOverlap, Day(later.EffectiveFrom!.Value), later.EffectiveTo is { } e ? Day(e) : "không hạn"), "Ghi Đến ngày trước ngày bắt đầu của giá đó.");
                }
            }
        }

        private List<SupplierMaterial> Price(string supplier, string ingredient) => db.Suppliers.TryGetValue(supplier, out var s) && db.Ingredients.TryGetValue(ingredient, out var i)
            ? [.. PricesOf(i.Id).Where(p => p.SupplierId == s.Id)] : [];

        private ILookup<Guid, SupplierMaterial>? _prices;
        private IEnumerable<SupplierMaterial> PricesOf(Guid ingredientId) => (_prices ??= db.Prices.ToLookup(p => p.IngredientId))[ingredientId];

        /// <summary>ĐVT phải có thật và quy đổi được về ĐVT kho của nguyên liệu – không tự tạo đơn vị (NAP-07).</summary>
        private bool UnitError(MasterImportTable t, MasterImportRow r, string column, string? ingredient)
        {
            if (r.Text(column) is not { } unit) return true;
            if (!db.Units.TryGetValue(unit, out var u)) { Error(t, r, column, RefMissing, $"Chưa có đơn vị \"{unit}\" ở bảng 05 hoặc 06.", "Sửa lại đơn vị, hoặc thêm vào bảng 05 / 06 rồi nạp đợt trước."); return true; }
            if (ingredient == null || !db.Ingredients.TryGetValue(ingredient, out var i) || BaseUnit(i) is not { } b) return true;
            if (Factor(u.Id, b) != null) return false;
            Error(t, r, column, UnitConvert, $"{unit} không quy đổi được về ĐVT kho của {i.Name} ({db.CodeOf(b)}).", $"Dùng {db.CodeOf(b)}, hoặc thêm quy cách vào bảng 06.");
            return true;
        }

        private void RecipeRules(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            foreach (var r in rows)
            {
                string? ing = r.Text("Mã nguyên liệu");
                if (UnitError(t, r, "ĐVT", ing)) continue;
                var u = db.Units[r.Text("ĐVT")!];
                if (db.Ingredients[ing!].SourceIngredientId != null) Error(t, r, "Mã nguyên liệu", Rule, "Mã này là dạng đã sơ chế do hệ thống tự tạo.", "Dùng mã nguyên liệu gốc.");
                if (r.Number("Lượng tinh / 100 suất") is { } q && ProductionRules.FractionalCountError(q, u.DecimalPrecision == 0, db.Ingredients[ing!].Name, u.Name) is { } fraction) Error(t, r, "Lượng tinh / 100 suất", Rule, fraction, "Ghi số nguyên cho 100 suất.");
            }
            foreach (var (row, finding) in Portions(rows).Where(f => f.Finding.Blocked))
            {
                Error(t, row, "Lượng tinh / 100 suất", PortionBlock, finding.Message + " – quá xa mức thường, chắc chắn sai đơn vị hoặc sai số.", "Sửa số lượng hoặc ĐVT.");
            }
        }

        private const decimal FileServings = 100m;

        /// <summary>
        /// DLM-4 (D-230 g) – KHT-ALL U18: bật công tắc định lượng 1 suất → báo lỗi ngay ở bước Kiểm tra (cùng điều kiện chốt chặn lúc nạp:
        /// DishService.Save và MasterImportRecipeWriter): sheet 15 ghi định lượng khác số đang có, sheet 16 đổi công thức của món đã khai định lượng.
        /// </summary>
        private void PortionLocks(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            if (!rules.DishPortion.Enabled || t.Code is not ("15" or "16")) return;
            const string Size = "Định lượng chín (g / suất)";
            // Dòng bị chặn không hiện thêm ở nhóm Sửa (người dùng chỉ thấy lỗi cần sửa).
            void Block(MasterImportRow r, string column, string message, string fix) { Error(t, r, column, PortionBlock, message, fix); _check.Items.RemoveAll(i => i.Group == MasterImportGroup.Edit && i.Table == t.Code && i.Row == r.Row); }
            if (t.Code == "15")
            {
                foreach (var r in rows.Where(r => !_failed.Contains((t.Code, r.Row))))
                {
                    var d = r.Text("Mã món") is { } code ? db.Dishes.GetValueOrDefault(code) : null;
                    if (r.Number(Size) is { } v && v != (d?.StandardServingSize ?? d?.StandardPortion))
                        Block(r, Size, ConstantHelper.Message.DishPortionInRecipe, "Để trống hoặc ghi đúng số đang có; đổi định lượng ở tab Công thức của món.");
                }
                return;
            }
            foreach (var dish in rows.Where(r => r.Text("Mã món") != null).GroupBy(r => r.Text("Mã món")!, StringComparer.OrdinalIgnoreCase))
            {
                if (db.Dishes.GetValueOrDefault(dish.Key) is not { } d || !db.PortionDishes.Contains(d.Id)) continue;
                if (dish.FirstOrDefault(r => r.Change != Same && !_failed.Contains((t.Code, r.Row))) is { } first)
                    Block(first, "Lượng tinh / 100 suất", string.Format(ConstantHelper.Message.DishPortionExcel, dish.Key), "Bỏ món này khỏi sheet 16; sửa ở tab Công thức của món.");
            }
        }

        /// <summary>Định lượng / suất theo luật của công thức (RecipePortionRules) – số dòng tính theo từng món.</summary>
        private List<(MasterImportRow Row, RecipePortionRules.Finding Finding)> Portions(IReadOnlyList<MasterImportRow> rows)
        {
            var result = new List<(MasterImportRow, RecipePortionRules.Finding)>();
            foreach (var dish in rows.Where(r => r.Text("Mã món") != null).GroupBy(r => r.Text("Mã món")!, StringComparer.OrdinalIgnoreCase))
            {
                var ids = new Dictionary<Guid, MasterImportRow>();
                var lines = new List<RecipePortionRules.Line>();
                foreach (var r in dish)
                {
                    if (r.Text("ĐVT") is not { } unit || !db.Units.TryGetValue(unit, out var u) || r.Number("Lượng tinh / 100 suất") is not { } q) continue;
                    var id = Guid.NewGuid();
                    ids[id] = r;
                    lines.Add(new(id, r.Text("Mã nguyên liệu") is { } c ? db.Ingredients.GetValueOrDefault(c)?.Name ?? c : null, u.Code, u.Name, u.DecimalPrecision, q));
                }
                result.AddRange(RecipePortionRules.Evaluate(lines, FileServings, rules).Select(f => (ids[f.LineId], f)));
            }
            return result;
        }

        private void CustomerRowRules(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            Unique(t, rows, "MST / CCCD", _ => db.Customers.Values.SelectMany(c => new[] { c.TaxCode, c.IdentityNumber }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => (x!, c.Code))), "Mã khách");
            foreach (var r in rows)
            {
                if (r.Text("Loại khách") is not { } type) continue;
                foreach (var e in CustomerRules.CheckMain(type, r.Text("MST / CCCD"), r.Text("Tên khách"), r.Text("Điện thoại"), r.Text("Địa chỉ"), r.Text("Email"), null, today))
                {
                    string column = e.Field switch { "TaxCode" => "MST / CCCD", "Name" => "Tên khách", "PhoneNumber" => "Điện thoại", "Address" => "Địa chỉ", _ => "Email" };
                    if (r.Values.GetValueOrDefault(column) != null) Error(t, r, column, Rule, e.Message, "Sửa lại ô này.");
                }
                if (db.Customers.GetValueOrDefault(r.Text("Mã khách") ?? "") is { } exist && !string.IsNullOrEmpty(exist.CustomerType) && exist.CustomerType != type) Error(t, r, "Loại khách", Rule, "Khách đã có trong hệ thống với loại khác.", "Đổi loại khách ở màn Khách hàng, hoặc dùng mã mới.");
            }
        }

        private string? CustomerType(string? code) => code == null ? null
            : _fileKeys.TryGetValue("17", out var f) && f.TryGetValue(Plain(code), out var r) ? r.Text("Loại khách") : db.Customers.GetValueOrDefault(code)?.CustomerType;

        private void ContactRules(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            var primary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in rows)
            {
                Email(t, r);
                Phone(t, r, "Điện thoại");
                string? cus = r.Text("Mã khách");
                if (CustomerType(cus) == "INDIVIDUAL") Error(t, r, "Mã khách", Rule, ConstantHelper.Message.CustomerContactNotForIndividual, "Xóa dòng này.");
                if (!r.Yes("Đại diện pháp luật") && !r.Yes("Chủ doanh nghiệp") && !r.Yes("Người liên hệ")) Error(t, r, "Người liên hệ", Required, ConstantHelper.Message.ContactRoleRequired, "Chọn Có ở ít nhất một vai trò.");
                if (r.Yes("Liên hệ chính") && cus != null && !primary.TryAdd(cus, r.Row)) Error(t, r, "Liên hệ chính", Duplicate, $"Khách đã có liên hệ chính ở dòng {primary[cus]}.", "Mỗi khách chỉ một liên hệ chính.");
            }
        }

        private void LocationRules(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            var defaults = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in rows)
            {
                Phone(t, r, "SĐT người nhận");
                string? cus = r.Text("Mã khách");
                if (r.Time("Nhận từ giờ") >= r.Time("Đến giờ")) Error(t, r, "Nhận từ giờ", Rule, ConstantHelper.Message.LocationWindowInvalid, "Sửa lại giờ nhận.");
                if (r.Number("Vĩ độ") == null != (r.Number("Kinh độ") == null)) Error(t, r, "Vĩ độ", Rule, "Phải có đủ vĩ độ và kinh độ.", "Điền cả hai ô hoặc để trống cả hai.");
                if (cus == null) continue;
                if (r.Yes("Mặc định") && !defaults.TryAdd(cus, r.Row)) Error(t, r, "Mặc định", Duplicate, $"Khách đã có điểm giao mặc định ở dòng {defaults[cus]}.", "Mỗi khách chỉ một điểm mặc định.");
                if (r.Text("Tên điểm giao") is { } name && !names.TryAdd(cus + "|" + name, r.Row)) Error(t, r, "Tên điểm giao", Duplicate, $"Trùng tên điểm giao với dòng {names[cus + "|" + name]} của cùng khách.", "Đặt tên khác.");
                if (r.Text("Mã điểm giao") is { } code && db.Locations.GetValueOrDefault(code) is { } exist && !string.Equals(db.CodeOf(exist.CustomerId), cus, StringComparison.OrdinalIgnoreCase)) Error(t, r, "Mã điểm giao", Rule, "Mã này đang thuộc khách khác trong hệ thống.", "Đặt mã khác.");
                if (r.Text("Người nhận") is { } person && CustomerType(cus) == "BUSINESS" && !InFile("18", cus + "|" + person)
                    && !db.Contacts.Any(c => string.Equals(db.CodeOf(c.CustomerId), cus, StringComparison.OrdinalIgnoreCase) && string.Equals((c.FullName ?? c.Name)?.Trim(), person, StringComparison.OrdinalIgnoreCase)))
                    Error(t, r, "Người nhận", RefMissing, "Người nhận chưa có ở bảng 18 – Người liên hệ.", "Thêm vào sheet 18_LienHe hoặc để trống.");
            }
        }

        private void ContractRules(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            var priced = (_check.Table("21")?.Rows ?? []).Select(r => r.Text("Số hợp đồng giấy")).Where(x => x != null).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var r in rows)
            {
                if (r.Text("Số hợp đồng giấy") is not { } no) continue;
                if (no.IndexOfAny([';', '|', '\n']) >= 0) Error(t, r, "Số hợp đồng giấy", CodeFormat, "Số hợp đồng không được có dấu ; hoặc |.", "Sửa lại số hợp đồng.");
                if (r.Date("Hiệu lực đến") < r.Date("Hiệu lực từ")) Error(t, r, "Hiệu lực đến", Rule, ConstantHelper.Message.ContractDateRangeInvalid, "Sửa lại ngày.");
                if (!priced.Contains(no) && !db.Contracts.ContainsKey(no)) Error(t, r, "Số hợp đồng giấy", Required, "Hợp đồng chưa có giá suất ở bảng 21.", "Thêm ít nhất một bữa vào sheet 21_GiaSuat.");
            }
        }

        private void OpeningRules(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            foreach (var r in rows)
            {
                if (r.Date("Ngày nhập") > GoLive) Error(t, r, "Ngày nhập", Rule, $"Ngày nhập sau ngày chạy thật {Day(GoLive)}.", "Sửa lại ngày nhập.");
                if (r.Date("Hạn dùng") is { } exp && exp < GoLive) Error(t, r, "Hạn dùng", Expired, $"Hàng đã hết hạn vào ngày chạy thật {Day(GoLive)}.", "Bỏ dòng này và hủy hàng, hoặc sửa hạn dùng.");
                if (r.Text("Mã nguyên liệu") is not { } code || !db.Ingredients.TryGetValue(code, out var ing)) continue;
                if (ing.SourceIngredientId != null) Error(t, r, "Mã nguyên liệu", Rule, "Mã này là dạng đã sơ chế do hệ thống tự tạo.", "Dùng mã nguyên liệu gốc, chọn Dạng hàng = Đã sơ chế.");
                if (ing.IsExpiryManaged && r.Date("Hạn dùng") == null && !Bad(t, r, "Hạn dùng")) Error(t, r, "Hạn dùng", Required, "Hàng quản lý hạn phải có hạn dùng.", "Ghi hạn dùng trên bao bì.");
                if (r.Text("Dạng hàng") != "PREPPED") continue;
                if (!ing.RequiresPrep) Error(t, r, "Dạng hàng", Rule, "Nguyên liệu này không khai Cần sơ chế.", "Chọn Thô / nguyên bao, hoặc sửa ở bảng 12.");
                else if (!db.Prepped.ContainsKey(ing.Id)) Error(t, r, "Dạng hàng", Rule, "Nguyên liệu này chưa có mã sơ chế trong hệ thống.", "Nạp lại bảng 12 để hệ thống tạo mã sơ chế.");
            }
        }
    }
}
