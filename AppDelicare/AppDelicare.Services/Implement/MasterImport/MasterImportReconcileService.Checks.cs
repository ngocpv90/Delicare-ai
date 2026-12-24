#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Serilog;
using System.Collections.Concurrent;
using System.Globalization;

namespace AppDelicare.Services.Implement
{
    public partial class MasterImportReconcileService
    {
        private const string Pass = "PASS", Fail = "FAIL", Wait = "WAIT";
        /// <summary>Vai trên hệ thống theo mã nhân viên, đọc từ tệp đã nạp (tệp không đổi nên giữ trong bộ nhớ theo lần nạp).</summary>
        private static readonly ConcurrentDictionary<Guid, IReadOnlyDictionary<string, bool>> RoleCache = new();

        private static string N(decimal v) => v.ToString("#,##0.##", Vi);

        private static MasterImportReconcileRowModel Row(string code, string name, string requirement, bool ready, Func<(string Current, bool Ok, IEnumerable<string> Detail)> check)
        {
            var row = new MasterImportReconcileRowModel { Code = code, Name = name, Requirement = requirement, Current = "–", Result = Wait };
            if (ready)
            {
                var (current, ok, detail) = check();
                (row.Current, row.Result, row.ListDetail) = (current, ok ? Pass : Fail, ok ? [] : [.. detail.Take(MaxDetail)]);
            }
            return row;
        }

        /// <summary>NAP-1.7: 8 dòng đối chiếu đúng thứ tự mockup, tính lại từ dữ liệu trong DB mỗi lần mở.</summary>
        public async Task<IResult<MasterImportReconcileModel>> GetReconcile()
        {
            var (_, full, _) = await RightsAsync();
            if (!full)
            {
                return new Result<MasterImportReconcileModel> { ResponseCode = 403, ResponseMessage = NoRight };
            }
            var log = await LogAsync("Checked", "Loaded", BookValueAction);
            var loaded = log.Where(r => r.Action == "Loaded").ToList();
            bool Has(int wave) => loaded.Any(r => r.Int("wave") == wave);
            var goLive = log.Where(r => r.Action == "Checked" && loaded.Any(l => l.Id == r.Id)).Select(r => r.Text("goLive"))
                .Select(s => DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.Date : (DateTime?)null).Max();
            // Giá, hợp đồng xét ở ngày bắt đầu chạy thật (giá áp dụng từ hôm đó chưa hiệu lực hôm nay vẫn tính là đủ).
            DateTime day = goLive is { } g && g > clock.Today ? g : clock.Today;

            var ings = await Db.Ingredient.AsNoTracking().Where(i => !i.IsDeleted)
                .Select(i => new { i.Id, i.Code, i.Name, i.Status, i.ProcessState, i.SourceIngredientId, i.RequiresPrep, i.BaseUnitId, i.PurchaseUomId }).ToDictionaryAsync(i => i.Id);
            string IngName(Guid id) => ings.TryGetValue(id, out var i) ? $"{i.Code} · {i.Name}" : "Nguyên liệu đã xóa";
            static bool Active(string? status) => status is null or "" or "Active";

            // 1 – số dòng đã nạp
            var tables = loaded.SelectMany(l => l.Tables().Select(t => (Wave: l.Int("wave"), T: t))).ToList();
            decimal diff = tables.Sum(t => Math.Abs(t.T.Rows - t.T.Db));
            var rows = new List<MasterImportReconcileRowModel>
            {
                Row("ROW_COUNT", "Số dòng đã nạp bằng số dòng trong tệp", "Lệch 0", loaded.Count > 0, () => (N(diff), diff == 0,
                    tables.Where(t => t.T.Rows != t.T.Db).Select(t => $"Đợt {t.Wave} · bảng {t.T.Code}: tệp {N(t.T.Rows)} dòng, hệ thống {N(t.T.Db)}"))),
            };

            // 2 – món có công thức đã khóa
            var dishes = (await Db.Dish.AsNoTracking().Where(d => !d.IsDeleted).Select(d => new { d.Id, d.Code, d.Name, d.Status }).ToListAsync()).Where(d => Active(d.Status)).ToList();
            var locked = (await Db.Recipe.AsNoTracking().Where(r => !r.IsDeleted && r.Status == RecipeStatus.Locked).Select(r => new { r.Id, r.DishId, r.VersionNo }).ToListAsync())
                .GroupBy(r => r.DishId).ToDictionary(x => x.Key, x => x.OrderByDescending(r => r.VersionNo).First().Id);
            var noRecipe = dishes.Where(d => !locked.ContainsKey(d.Id)).OrderBy(d => d.Code, StringComparer.Ordinal).ToList();
            rows.Add(Row("RECIPE_LOCKED", "Món có công thức đã khóa", "Đủ mọi món", Has(3), () => ($"{N(dishes.Count - noRecipe.Count)} / {N(dishes.Count)}",
                noRecipe.Count == 0 && dishes.Count > 0, noRecipe.Select(d => $"{d.Code} · {d.Name}"))));

            // 3 – nguyên liệu trong công thức có giá NCC (mã sơ chế lấy giá của mã gốc)
            var prices = await Db.SupplierMaterial.AsNoTracking().Where(p => !p.IsDeleted && (p.EffectiveTo == null || p.EffectiveTo >= day))
                .Select(p => new { p.IngredientId, p.PurchaseUomId, p.UnitPrice, p.Status, p.EffectiveFrom, SupplierOk = Db.Supplier.Any(s => s.Id == p.SupplierId && !s.IsDeleted && (s.Status == null || s.Status == "Active")) }).ToListAsync();
            var priced = prices.Where(p => p.SupplierOk && p.UnitPrice > 0 && Active(p.Status) && (p.EffectiveFrom == null || p.EffectiveFrom.Value.Date <= day)).Select(p => p.IngredientId).ToHashSet();
            var active = dishes.Select(d => d.Id).ToHashSet();
            var recipeIds = locked.Where(x => active.Contains(x.Key)).Select(x => x.Value).ToHashSet();
            var noPrice = (await Db.RecipeLine.AsNoTracking().Where(l => !l.IsDeleted).Select(l => new { l.RecipeId, l.IngredientId }).ToListAsync())
                .Where(l => recipeIds.Contains(l.RecipeId) && !priced.Contains(l.IngredientId))
                .Select(l => ings.GetValueOrDefault(l.IngredientId)?.SourceIngredientId ?? l.IngredientId).Distinct().Where(id => !priced.Contains(id)).Select(IngName).Order(StringComparer.Ordinal).ToList();
            rows.Add(Row("INGREDIENT_PRICE", "Nguyên liệu trong công thức có giá NCC", "Thiếu 0", Has(3), () => (N(noPrice.Count), noPrice.Count == 0, noPrice)));

            // 4 – khách có điểm giao và hợp đồng
            var customers = (await Db.Customer.AsNoTracking().Where(c => !c.IsDeleted).Select(c => new { c.Id, c.Code, c.Name, c.Status }).ToListAsync()).Where(c => Active(c.Status)).ToList();
            var located = (await Db.CustomerDeliveryLocation.AsNoTracking().Where(l => !l.IsDeleted && (l.Status == null || l.Status == "Active")).Select(l => l.CustomerId).Distinct().ToListAsync()).ToHashSet();
            var contracted = (await Db.Contract.AsNoTracking().Where(c => !c.IsDeleted && c.Status == ContractStatus.Active && (c.EffectiveTo == null || c.EffectiveTo >= day))
                .Select(c => c.CustomerId).Distinct().ToListAsync()).ToHashSet();
            var notReady = customers.Where(c => !located.Contains(c.Id) || !contracted.Contains(c.Id)).OrderBy(c => c.Code, StringComparer.Ordinal)
                .Select(c => $"{c.Code} · {c.Name}: thiếu {(located.Contains(c.Id) ? "hợp đồng còn hiệu lực" : contracted.Contains(c.Id) ? "điểm giao" : "điểm giao và hợp đồng còn hiệu lực")}").ToList();
            rows.Add(Row("CUSTOMER_READY", "Khách có điểm giao và hợp đồng", "Thiếu 0", Has(3), () => (N(notReady.Count), notReady.Count == 0, notReady)));

            // 5 – hàng cần sơ chế đã có mã sơ chế
            var hasPrepped = ings.Values.Where(i => i.ProcessState == IngredientService.ProcessStates.Prepped && i.SourceIngredientId != null).Select(i => i.SourceIngredientId!.Value).ToHashSet();
            var noForm = ings.Values.Where(i => Active(i.Status) && i.RequiresPrep && (i.ProcessState is null or IngredientService.ProcessStates.Raw) && !hasPrepped.Contains(i.Id))
                .Select(i => $"{i.Code} · {i.Name}").Order(StringComparer.Ordinal).ToList();
            rows.Add(Row("PREPPED_CODE", "Hàng cần sơ chế đã có mã sơ chế", "Thiếu 0", Has(2), () => (N(noForm.Count), noForm.Count == 0, noForm)));

            // 6 – đơn vị mua (ở nguyên liệu và ở bảng giá) quy đổi được về đơn vị kho
            var units = await Db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Code ?? u.Name);
            var pairs = prices.Where(p => Active(p.Status) && p.PurchaseUomId != null).Select(p => (p.IngredientId, From: p.PurchaseUomId!.Value))
                .Concat(ings.Values.Where(i => Active(i.Status) && i.PurchaseUomId != null).Select(i => (IngredientId: i.Id, From: i.PurchaseUomId!.Value))).Distinct().ToList();
            var known = new Dictionary<(Guid, Guid), bool>();
            var noConvert = new List<string>();
            foreach (var (ingredientId, from) in Has(2) ? pairs : [])
            {
                if (!ings.TryGetValue(ingredientId, out var i) || i.BaseUnitId is not { } to) continue;
                if (!known.TryGetValue((from, to), out bool ok)) known[(from, to)] = ok = await uom.ConvertAsync(1m, from, to, day) != null;
                if (!ok) noConvert.Add($"{i.Code} · {i.Name}: mua {units.GetValueOrDefault(from)}, kho {units.GetValueOrDefault(to)}");
            }
            rows.Add(Row("UNIT_CONVERT", "Đơn vị mua quy đổi được về đơn vị kho", "Thiếu 0", Has(2), () => (N(noConvert.Count), noConvert.Count == 0, noConvert.Order(StringComparer.Ordinal))));

            // 7 – giá trị tồn đầu kỳ so với số kế toán nhập tay
            var book = log.LastOrDefault(r => r.Action == BookValueAction);
            decimal? bookValue = book?.Number("amount");
            decimal opening = Has(4) ? Math.Round(await Db.InventoryTransaction.AsNoTracking().Where(t => !t.IsDeleted && t.ReferenceType == InventoryOpeningRules.ReferenceType)
                .SumAsync(t => (decimal?)(t.QuantityIn * (t.UnitCost ?? 0m))) ?? 0m, 0) : 0m;
            rows.Add(Row("OPENING_VALUE", "Giá trị tồn đầu kỳ bằng sổ kế toán", "Lệch 0 đ", Has(4) && bookValue != null, () => (N(opening - bookValue!.Value) + " đ", opening == bookValue,
                [$"Giá trị đã nạp: {N(opening)} đ", $"Sổ kế toán: {N(bookValue!.Value)} đ"])));

            // 8 – nhân viên dùng phần mềm đã có tài khoản
            var (needed, unread) = await SoftwareUsersAsync(loaded);
            var employees = await Db.Employee.AsNoTracking().Where(e => !e.IsDeleted).Select(e => new { Code = e.Code ?? e.EmployeeCode, e.FullName, e.Status, e.PersonId }).ToListAsync();
            var persons = (await Db.User.AsNoTracking().Where(u => !u.IsDeleted && u.IsActive && u.PersonId != null && (u.AccountType == null || u.AccountType == Identity.PersonLink.Internal))
                .Select(u => u.PersonId!.Value).ToListAsync()).ToHashSet();
            var users = employees.Where(e => needed.Contains(K(e.Code)) && EmployeeStatus.IsWorking(e.Status)).ToList();
            var noAccount = users.Where(e => e.PersonId == null || !persons.Contains(e.PersonId.Value)).OrderBy(e => e.Code, StringComparer.Ordinal).Select(e => $"{e.Code} · {e.FullName}").ToList();
            if (unread) noAccount.Insert(0, "Không đọc được tệp nhân viên đã nạp nên chưa đếm đủ.");
            rows.Add(Row("USER_ACCOUNT", "Nhân viên dùng phần mềm đã có tài khoản", "Đủ", loaded.Any(l => l.Tables().Any(t => t.Code == "03" && t.Rows > 0)),
                () => ($"{N(users.Count - noAccount.Count + (unread ? 1 : 0))} / {N(users.Count)}", noAccount.Count == 0, noAccount)));

            return Result<MasterImportReconcileModel>.Success(new MasterImportReconcileModel
            {
                ListRow = rows, FailedCount = rows.Count(r => r.Result == Fail), BookValue = bookValue, BookValueNote = book?.Text("note"),
            }, ConstantHelper.Message.GetAllSuccessfully);
        }

        /// <summary>
        /// Cột "Vai trên hệ thống" không có chỗ lưu (GAP-NAP-2) → đọc lại từ tệp đã nạp. Có vai = dùng phần mềm; tệp nạp sau ghi đè tệp trước theo mã nhân viên.
        /// </summary>
        private async Task<(HashSet<string> Codes, bool Unread)> SoftwareUsersAsync(List<LogRow> loaded)
        {
            var merged = new Dictionary<string, bool>(StringComparer.Ordinal);
            bool unread = false;
            foreach (var batch in loaded.Where(l => l.Tables().Any(t => t.Code == "03" && t.Rows > 0)))
            {
                if (!RoleCache.TryGetValue(batch.Id, out var roles))
                {
                    try
                    {
                        string? key = await Db.DocumentFile.AsNoTracking().Where(f => f.Id == batch.Id && !f.IsDeleted).Select(f => f.FileNameHas).FirstOrDefaultAsync();
                        string root = Path.GetFullPath(string.IsNullOrWhiteSpace(storage.Value.RootPath) ? "App_Data/DocumentFiles" : storage.Value.RootPath);
                        roles = key == null ? null : ReadRoles(DocumentStorageRules.FullPath(root, key));
                    }
                    catch (Exception ex)
                    {
                        Log.Warning(ex, "MasterImport: không đọc được tệp của lần nạp {BatchId}", batch.Id);
                    }
                    if (roles == null)
                    {
                        unread = true;
                        continue;
                    }
                    RoleCache[batch.Id] = roles;
                }
                foreach (var (code, has) in roles) merged[code] = has;
            }
            return ([.. merged.Where(x => x.Value).Select(x => x.Key)], unread);
        }

        /// <summary>Tiêu đề ở dòng 4, dòng 5 là ví dụ, dữ liệu từ dòng 6 (bộ mẫu 23 bảng).</summary>
        private static Dictionary<string, bool>? ReadRoles(string path)
        {
            using var stream = File.OpenRead(path);
            using var book = new XLWorkbook(stream);
            if (!book.TryGetWorksheet("03_NhanVien", out var sheet)) return null;
            int Column(string head) => sheet.Row(4).CellsUsed().FirstOrDefault(c => c.GetString().Trim().TrimEnd('*').Trim().Equals(head, StringComparison.OrdinalIgnoreCase))?.Address.ColumnNumber ?? 0;
            int code = Column("Mã nhân viên"), role = Column("Vai trên hệ thống");
            if (code == 0 || role == 0) return null;
            var result = new Dictionary<string, bool>(StringComparer.Ordinal);
            for (int r = 6, last = sheet.LastRowUsed()?.RowNumber() ?? 0; r <= last; r++)
            {
                string c = sheet.Cell(r, code).GetString();
                if (!string.IsNullOrWhiteSpace(c)) result[K(c)] = !string.IsNullOrWhiteSpace(sheet.Cell(r, role).GetString());
            }
            return result;
        }
    }
}
