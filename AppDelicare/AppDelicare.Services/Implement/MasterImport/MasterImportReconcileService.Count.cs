#nullable enable
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace AppDelicare.Services.Implement
{
    public partial class MasterImportReconcileService
    {
        /// <summary>Khóa so khớp: bỏ khoảng trắng thừa, không phân biệt hoa thường (như collation của DB).</summary>
        private static string K(params object?[] parts) => string.Join('\u0001', parts.Select(p => p switch
        {
            null => string.Empty,
            DateTime d => d.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
            _ => string.Join(' ', p.ToString()!.Normalize().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant(),
        }));

        /// <summary>
        /// NAP-1.7: chạy TRONG giao dịch nạp, sau khi ghi. Đọc lại từ DB các bản ghi chưa xóa, đếm số bản ghi có khóa nằm trong tệp.
        /// Thiếu bản ghi hoặc một khóa có 2 bản ghi đều ra lệch → làn 1 hoàn tác cả đợt.
        /// </summary>
        public async Task<List<MasterImportCountModel>> CountAsync(MasterImportContext context, IReadOnlyList<MasterImportTableRows> rows)
        {
            var result = new List<MasterImportCountModel>();
            foreach (var table in rows)
            {
                var (fileKeys, dbKeys) = await KeysAsync(context, table);
                var wanted = fileKeys.ToHashSet(StringComparer.Ordinal);
                result.Add(new MasterImportCountModel { Table = table.Table, Name = table.Name, FileRows = table.Rows.Count, DbRows = dbKeys.Count(wanted.Contains) });
            }
            return result;
        }

        private static async Task<(List<string> File, List<string> Db)> KeysAsync(MasterImportContext context, MasterImportTableRows t)
        {
            var db = context.Db;
            List<string> F(params string[] cols) => [.. t.Rows.Select(r => K([.. cols.Select(c => r.Values.GetValueOrDefault(c))]))];
            async Task<List<string>> Q(IQueryable<string?> q) => [.. (await q.ToListAsync()).Select(x => K(x))];
            Task<Dictionary<Guid, string?>> Suppliers() => db.Supplier.AsNoTracking().Where(x => !x.IsDeleted).ToDictionaryAsync(x => x.Id, x => x.Code);
            Task<Dictionary<Guid, string?>> Customers() => db.Customer.AsNoTracking().Where(x => !x.IsDeleted).ToDictionaryAsync(x => x.Id, x => x.Code);
            switch (t.Table)
            {
                case "01": return (F("Mã đơn vị"), await Q(db.OrganizationUnit.AsNoTracking().Where(x => !x.IsDeleted).Select(x => x.Code)));
                case "02": return (F("Mã chức vụ"), await Q(db.Position.AsNoTracking().Where(x => !x.IsDeleted).Select(x => x.Code)));
                case "03": return (F("Mã nhân viên"), await Q(db.Employee.AsNoTracking().Where(x => !x.IsDeleted).Select(x => x.Code ?? x.EmployeeCode)));
                case "04": return (F("Mã xe"), await Q(db.Vehicle.AsNoTracking().Where(x => !x.IsDeleted).Select(x => x.Code)));
                case "05": return (F("Mã ĐVT"), await Q(db.UnitMeasure.AsNoTracking().Where(x => !x.IsDeleted).Select(x => x.Code)));
                case "06": // quy cách chỉ tính là đã nạp khi có cả dòng quy đổi
                    return (F("Mã quy cách"), await Q(db.UnitMeasure.AsNoTracking()
                        .Where(x => !x.IsDeleted && db.UomConversion.Any(c => !c.IsDeleted && c.FromUnitId == x.Id && c.ConversionFactor > 0)).Select(x => x.Code)));
                case "07": return (F("Mã kho"), await Q(db.Warehouse.AsNoTracking().Where(x => !x.IsDeleted).Select(x => x.Code)));
                case "08":
                {
                    var list = await (from z in db.StorageZone.AsNoTracking() join w in db.Warehouse.AsNoTracking() on z.WarehouseId equals w.Id
                                      where !z.IsDeleted && !w.IsDeleted select new { Wh = w.Code, z.Code }).ToListAsync();
                    return (F("Mã kho", "Mã khu"), [.. list.Select(x => K(x.Wh, x.Code))]);
                }
                case "09": return (F("Mã dây chuyền"), await Q(db.ProductionLine.AsNoTracking().Where(x => !x.IsDeleted).Select(x => x.Code)));
                case "10": return (F("Tên nhóm nguyên liệu"), await Q(db.IngredientCategory.AsNoTracking().Where(x => !x.IsDeleted).Select(x => x.Name)));
                case "11": return (F("Mã NCC"), await Q(db.Supplier.AsNoTracking().Where(x => !x.IsDeleted).Select(x => x.Code)));
                case "12": return (F("Mã nguyên liệu"), await Q(db.Ingredient.AsNoTracking().Where(x => !x.IsDeleted).Select(x => x.Code)));
                case "13":
                {
                    var sup = await Suppliers();
                    var ing = await db.Ingredient.AsNoTracking().Where(x => !x.IsDeleted).ToDictionaryAsync(x => x.Id, x => x.Code);
                    var list = await db.SupplierMaterial.AsNoTracking().Where(x => !x.IsDeleted).Select(x => new { x.SupplierId, x.IngredientId, x.EffectiveFrom }).ToListAsync();
                    return (F("Mã NCC", "Mã nguyên liệu", "Áp dụng từ"), [.. list.Select(x => K(sup.GetValueOrDefault(x.SupplierId), ing.GetValueOrDefault(x.IngredientId), x.EffectiveFrom))]);
                }
                case "14": return (F("Tên nhóm món"), await Q(db.DishCategory.AsNoTracking().Where(x => !x.IsDeleted).Select(x => x.Name)));
                case "15": return (F("Mã món"), await Q(db.Dish.AsNoTracking().Where(x => !x.IsDeleted).Select(x => x.Code)));
                case "16":
                {
                    // Phiên bản mới nhất còn dùng của món. Dòng đã đổi sang mã sơ chế được quy về mã gốc trong tệp.
                    var dish = await db.Dish.AsNoTracking().Where(x => !x.IsDeleted).ToDictionaryAsync(x => x.Id, x => x.Code);
                    var ing = await db.Ingredient.AsNoTracking().Where(x => !x.IsDeleted).Select(x => new { x.Id, x.Code, x.SourceIngredientId }).ToDictionaryAsync(x => x.Id);
                    var recipes = (await db.Recipe.AsNoTracking().Where(x => !x.IsDeleted && x.Status != RecipeStatus.Obsolete).Select(x => new { x.Id, x.DishId, x.VersionNo }).ToListAsync())
                        .GroupBy(x => x.DishId).Select(g => g.OrderByDescending(x => x.VersionNo).First()).ToDictionary(x => x.Id, x => x.DishId);
                    var lines = await db.RecipeLine.AsNoTracking().Where(x => !x.IsDeleted).Select(x => new { x.RecipeId, x.IngredientId }).ToListAsync();
                    var file = F("Mã món", "Mã nguyên liệu");
                    var wanted = file.ToHashSet(StringComparer.Ordinal);
                    var keys = new List<string>();
                    foreach (var l in lines.Where(l => recipes.ContainsKey(l.RecipeId)))
                    {
                        string? d = dish.GetValueOrDefault(recipes[l.RecipeId]);
                        var i = ing.GetValueOrDefault(l.IngredientId);
                        string own = K(d, i?.Code);
                        keys.Add(!wanted.Contains(own) && i?.SourceIngredientId is { } src ? K(d, ing.GetValueOrDefault(src)?.Code) : own);
                    }
                    return (file, keys);
                }
                case "17": return (F("Mã khách"), await Q(db.Customer.AsNoTracking().Where(x => !x.IsDeleted).Select(x => x.Code)));
                case "18":
                {
                    var cus = await Customers();
                    var list = await db.CustomerContact.AsNoTracking().Where(x => !x.IsDeleted).Select(x => new { x.CustomerId, Name = x.FullName ?? x.Name, x.Phone }).ToListAsync();
                    return ([.. t.Rows.Select(r => K(r.Text("Mã khách"), r.Text("Họ tên"), CustomerRules.NormalizePhone(r.Text("Điện thoại"))))],
                        [.. list.Select(x => K(cus.GetValueOrDefault(x.CustomerId), x.Name, CustomerRules.NormalizePhone(x.Phone)))]);
                }
                case "19":
                {
                    var cus = await Customers();
                    var list = await db.CustomerDeliveryLocation.AsNoTracking().Where(x => !x.IsDeleted).Select(x => new { x.CustomerId, x.Code }).ToListAsync();
                    return (F("Mã khách", "Mã điểm giao"), [.. list.Select(x => K(cus.GetValueOrDefault(x.CustomerId), x.Code))]);
                }
                case "20":
                {
                    var cus = await Customers();
                    var list = await db.Contract.AsNoTracking().Where(x => !x.IsDeleted && x.Status != ContractStatus.Terminated).Select(x => new { x.CustomerId, x.Name }).ToListAsync();
                    return (F("Mã khách", "Số hợp đồng giấy"), [.. list.Select(x => K(cus.GetValueOrDefault(x.CustomerId), x.Name))]);
                }
                case "21":
                {
                    var list = await (from m in db.ContractMeal.AsNoTracking() join c in db.Contract.AsNoTracking() on m.ContractId equals c.Id
                                      where !m.IsDeleted && !c.IsDeleted && c.Status != ContractStatus.Terminated select new { c.Name, m.MealType }).ToListAsync();
                    return (F("Số hợp đồng giấy", "Bữa"), [.. list.Select(x => K(x.Name, x.MealType))]);
                }
                // Số đầu kỳ không có khóa riêng: mỗi dòng tệp = 1 bút toán của chính lần nạp này.
                case "22": return ([K("22")], [.. Enumerable.Repeat(K("22"), await db.InventoryTransaction.AsNoTracking()
                        .CountAsync(x => !x.IsDeleted && x.ReferenceType == InventoryOpeningRules.ReferenceType && x.ReferenceId == context.BatchId))]);
                case "23":
                {
                    string no = InventoryOpeningRules.TrayReference(context.BatchId);
                    return ([K("23")], [.. Enumerable.Repeat(K("23"), await db.PackagingLedger.AsNoTracking().CountAsync(x => !x.IsDeleted && x.ReferenceNo == no))]);
                }
                default: return ([], []);
            }
        }
    }
}
