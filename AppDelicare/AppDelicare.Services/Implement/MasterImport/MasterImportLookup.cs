#nullable enable
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// NAP-1.1: dữ liệu đang có trong hệ thống, đọc một lần cho cả lần kiểm (chỉ đọc). Dùng để tra mã và so cũ → mới.
    /// Bảng chỉ đọc khi đợt đang kiểm cần tới.
    /// </summary>
    public sealed class MasterImportLookup
    {
        public const string PaperNoTag = "Số HĐ giấy: ";

        public Dictionary<string, OrganizationUnit> Orgs { get; private set; } = [];
        public Dictionary<string, Position> Positions { get; private set; } = [];
        public Dictionary<string, Employee> Employees { get; private set; } = [];
        public Dictionary<string, Vehicle> Vehicles { get; private set; } = [];
        public Dictionary<string, UnitMeasure> Units { get; private set; } = [];
        public Dictionary<string, Warehouse> Warehouses { get; private set; } = [];
        public Dictionary<string, StorageZone> Zones { get; private set; } = [];
        public Dictionary<string, ProductionLine> Lines { get; private set; } = [];
        public Dictionary<string, IngredientCategory> IngredientGroups { get; private set; } = [];
        public Dictionary<string, Supplier> Suppliers { get; private set; } = [];
        public Dictionary<string, Ingredient> Ingredients { get; private set; } = [];
        public Dictionary<string, DishCategory> DishGroups { get; private set; } = [];
        public Dictionary<string, Dish> Dishes { get; private set; } = [];
        public Dictionary<string, Customer> Customers { get; private set; } = [];
        public Dictionary<string, CustomerDeliveryLocation> Locations { get; private set; } = [];
        public List<CustomerContact> Contacts { get; private set; } = [];
        public List<UomConversion> Conversions { get; private set; } = [];
        public List<SupplierMaterial> Prices { get; private set; } = [];
        /// <summary>Công thức đang dùng (hoặc bản mới nhất) theo món.</summary>
        public Dictionary<Guid, Recipe> Recipes { get; private set; } = [];
        /// <summary>DLM-4 (D-230 g): món đã khai định lượng 1 suất ở công thức (mọi bản) – công thức / định lượng chỉ đổi ở tab Công thức.</summary>
        public HashSet<Guid> PortionDishes { get; private set; } = [];
        public ILookup<Guid, RecipeLine> RecipeLines { get; private set; } = Array.Empty<RecipeLine>().ToLookup(x => Guid.Empty);
        /// <summary>Hợp đồng nhận ra bằng số giấy ghi ở Ghi chú.</summary>
        public Dictionary<string, Contract> Contracts { get; private set; } = [];
        public ILookup<Guid, ContractMeal> ContractMeals { get; private set; } = Array.Empty<ContractMeal>().ToLookup(x => Guid.Empty);
        /// <summary>Mã sơ chế theo mã gốc.</summary>
        public Dictionary<Guid, Ingredient> Prepped { get; private set; } = [];
        public Dictionary<Guid, string?> EmployeeCodeByUser { get; private set; } = [];

        private Dictionary<Guid, string?> _codes = [];

        /// <summary>Mã (hoặc tên với bảng khóa bằng tên) của bản ghi theo Id.</summary>
        public string? CodeOf(Guid? id) => id is { } i ? _codes.GetValueOrDefault(i) : null;

        public static async Task<MasterImportLookup> LoadAsync(DatabaseContext db, int wave)
        {
            var x = new MasterImportLookup
            {
                Orgs = ByCode(await db.OrganizationUnit.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Code),
                Positions = ByCode(await db.Position.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Code),
                Units = ByCode(await db.UnitMeasure.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Code),
                IngredientGroups = ByCode(await db.IngredientCategory.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Name),
                Suppliers = ByCode(await db.Supplier.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Code),
                Conversions = await db.UomConversion.AsNoTracking().Where(o => !o.IsDeleted && o.ConversionFactor > 0).ToListAsync(),
            };
            if (wave >= 2)
            {
                x.Employees = ByCode(await db.Employee.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Code ?? o.EmployeeCode);
                x.Vehicles = ByCode(await db.Vehicle.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Code);
                x.Warehouses = ByCode(await db.Warehouse.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Code);
                x.Zones = ByCode(await db.StorageZone.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Code);
                x.Lines = ByCode(await db.ProductionLine.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Code);
                x.Ingredients = ByCode(await db.Ingredient.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Code);
                x.DishGroups = ByCode(await db.DishCategory.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Name);
                x.Prepped = x.Ingredients.Values.Where(i => i.ProcessState == IngredientService.ProcessStates.Prepped && i.SourceIngredientId != null).GroupBy(i => i.SourceIngredientId!.Value).ToDictionary(g => g.Key, g => g.First());
            }
            if (wave >= 3)
            {
                x.Dishes = ByCode(await db.Dish.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Code);
                x.Customers = ByCode(await db.Customer.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Code);
                x.EmployeeCodeByUser = (await (from u in db.User.AsNoTracking() join e in db.Employee.AsNoTracking() on u.PersonId equals e.PersonId where !u.IsDeleted && !e.IsDeleted && e.PersonId != null select new { u.Id, e.Code }).ToListAsync())
                    .GroupBy(u => u.Id).ToDictionary(g => g.Key, g => g.First().Code);
            }
            if (wave == 3)
            {
                x.Locations = ByCode(await db.CustomerDeliveryLocation.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync(), o => o.Code);
                x.Contacts = await db.CustomerContact.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync();
                x.Prices = await db.SupplierMaterial.AsNoTracking().Where(o => !o.IsDeleted).ToListAsync();
                var recipes = await db.Recipe.AsNoTracking().Where(o => !o.IsDeleted).Select(r => new Recipe
                {
                    Id = r.Id, DishId = r.DishId, VersionNo = r.VersionNo, VersionCode = r.VersionCode, Status = r.Status, IsActive = r.IsActive, LockedAt = r.LockedAt, StandardOutputQty = r.StandardOutputQty, PortionSize = r.PortionSize,
                }).ToListAsync();
                x.PortionDishes = recipes.Where(r => r.PortionSize != null).Select(r => r.DishId).ToHashSet();
                x.Recipes = recipes.GroupBy(r => r.DishId).ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.IsActive).ThenByDescending(r => r.VersionNo).First());
                x.RecipeLines = (await db.RecipeLine.AsNoTracking().Where(l => !l.IsDeleted).ToListAsync()).ToLookup(l => l.RecipeId);
                x.Contracts = ByCode(await db.Contract.AsNoTracking().Where(c => !c.IsDeleted && c.Note != null && c.Note.Contains(PaperNoTag) && c.Status != ContractStatus.Terminated).ToListAsync(), c => PaperNo(c.Note));
                x.ContractMeals = (await db.ContractMeal.AsNoTracking().Where(m => !m.IsDeleted).ToListAsync()).ToLookup(m => m.ContractId);
            }
            void Add<T>(IEnumerable<KeyValuePair<string, T>> items, Func<T, Guid> id) { foreach (var (k, v) in items) x._codes[id(v)] = k; }
            Add(x.Orgs, o => o.Id); Add(x.Positions, o => o.Id); Add(x.Units, o => o.Id); Add(x.IngredientGroups, o => o.Id); Add(x.Suppliers, o => o.Id); Add(x.Employees, o => o.Id);
            Add(x.Warehouses, o => o.Id); Add(x.Lines, o => o.Id); Add(x.Ingredients, o => o.Id); Add(x.DishGroups, o => o.Id); Add(x.Dishes, o => o.Id); Add(x.Customers, o => o.Id);
            return x;
        }

        private static Dictionary<string, T> ByCode<T>(IEnumerable<T> items, Func<T, string?> key)
        {
            var d = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
            foreach (var i in items) if (key(i)?.Trim() is { Length: > 0 } k) d.TryAdd(k, i);
            return d;
        }

        public static string? PaperNo(string? note)
        {
            int i = note?.IndexOf(PaperNoTag, StringComparison.Ordinal) ?? -1;
            if (i < 0) return null;
            string s = note![(i + PaperNoTag.Length)..];
            int end = s.IndexOfAny(['\r', '\n', ';']);
            return (end < 0 ? s : s[..end]).Trim();
        }

        /// <summary>Ô trỏ tới bảng <paramref name="table"/> có mã này trong hệ thống không.</summary>
        public bool Exists(string table, string code) => table switch
        {
            "01" => Orgs.ContainsKey(code), "02" => Positions.ContainsKey(code), "03" => Employees.ContainsKey(code), "05" => Units.ContainsKey(code), "07" => Warehouses.ContainsKey(code), "09" => Lines.ContainsKey(code),
            "10" => IngredientGroups.ContainsKey(code), "11" => Suppliers.ContainsKey(code), "12" => Ingredients.ContainsKey(code), "14" => DishGroups.ContainsKey(code), "15" => Dishes.ContainsKey(code),
            "17" => Customers.ContainsKey(code), "20" => Contracts.ContainsKey(code), _ => false,
        };
    }
}
