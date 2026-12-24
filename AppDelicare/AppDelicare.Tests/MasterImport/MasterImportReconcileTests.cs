using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace AppDelicare.Tests.MasterImport
{
    /// <summary>NAP-1.7: đếm lại từ DB theo khóa của tệp; 8 dòng đối chiếu; số kế toán; lịch sử nạp (AuditChange) và quyền xem.</summary>
    public class MasterImportReconcileTests
    {
        private static readonly DateTime Now = new(2026, 12, 27, 9, 0, 0);

        private static InMemoryApiFactory Factory()
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            return f;
        }

        internal static AuditChange Audit(Guid? batch, string action, object data, DateTime at, Guid? by = null) => new()
        {
            Id = Guid.NewGuid(), IdChange = batch, EntityName = "MasterImport", Action = action, Changes = JsonSerializer.Serialize(data), CreatedDate = at, CreatedBy = by ?? InMemoryApiFactory.UserId,
        };

        private static MasterImportRow R(params (string, object?)[] v) => new() { Row = 6, Values = v.ToDictionary(x => x.Item1, x => x.Item2, StringComparer.OrdinalIgnoreCase) };

        private static async Task<List<MasterImportCountModel>> CountAsync(InMemoryApiFactory f, Guid batch, params MasterImportTableRows[] rows)
        {
            using var scope = f.Services.CreateScope();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await scope.ServiceProvider.GetRequiredService<IMasterImportReconcileService>().CountAsync(new MasterImportContext
            {
                BatchId = batch, Wave = 3, Db = uow.DbContext, UnitOfWork = uow, GoLiveDate = Now.Date.AddDays(1), Now = Now, UploadedBy = InMemoryApiFactory.UserId,
            }, rows);
        }

        [Fact]
        public async Task Count_reads_db_and_detects_missing_deleted_and_duplicate_records()
        {
            using var f = Factory();
            Guid sup = Guid.NewGuid(), raw = Guid.NewGuid(), prepped = Guid.NewGuid(), dish = Guid.NewGuid(), oldRecipe = Guid.NewGuid(), recipe = Guid.NewGuid(), kg = Guid.NewGuid(), box = Guid.NewGuid(),
                cus = Guid.NewGuid(), contract = Guid.NewGuid(), batch = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Supplier.AddRange(new Supplier { Id = sup, Code = "NCC1", Name = "A" }, new Supplier { Id = Guid.NewGuid(), Code = "NCC2", Name = "Xóa", IsDeleted = true });
                db.UnitMeasure.AddRange(new UnitMeasure { Id = kg, Code = "KG", Name = "kg" }, new UnitMeasure { Id = box, Code = "THUNG-5", Name = "thùng" }, new UnitMeasure { Id = Guid.NewGuid(), Code = "BAO-9", Name = "bao" });
                db.UomConversion.Add(new UomConversion { Id = Guid.NewGuid(), FromUnitId = box, ToUnitId = kg, ConversionFactor = 5 });
                db.Ingredient.AddRange(new Ingredient { Id = raw, Code = "NL1", Name = "Cải", ProcessState = "RAW", RequiresPrep = true }, new Ingredient { Id = prepped, Code = "NL-00009", Name = "Cải (sơ chế)", ProcessState = "PREPPED", SourceIngredientId = raw });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = sup, IngredientId = raw, UnitPrice = 10, EffectiveFrom = new DateTime(2026, 12, 20) });
                db.Dish.Add(new Dish { Id = dish, Code = "M1", Name = "Cải xào" });
                db.Recipe.AddRange(new Recipe { Id = oldRecipe, DishId = dish, VersionNo = 1, Status = "Obsolete" }, new Recipe { Id = recipe, DishId = dish, VersionNo = 2, Status = "Locked" });
                db.RecipeLine.AddRange(new RecipeLine { Id = Guid.NewGuid(), RecipeId = oldRecipe, IngredientId = raw }, new RecipeLine { Id = Guid.NewGuid(), RecipeId = recipe, IngredientId = prepped });
                db.IngredientCategory.AddRange(new IngredientCategory { Id = Guid.NewGuid(), Name = "Rau" }, new IngredientCategory { Id = Guid.NewGuid(), Name = "rau " });
                db.Customer.Add(new Customer { Id = cus, Code = "KH1", CIF = "KH1", Name = "Khách", DisplayName = "Khách", CustomerType = "BUSINESS", Status = "Active" });
                db.CustomerContact.Add(new CustomerContact { Id = Guid.NewGuid(), CustomerId = cus, FullName = "Bình", Phone = "0900000003" });
                db.Contract.Add(new Contract { Id = contract, CustomerId = cus, Name = "HD-01", Status = "Active" });
                db.ContractMeal.Add(new ContractMeal { Id = Guid.NewGuid(), ContractId = contract, MealType = "TRUA" });
                db.InventoryTransaction.AddRange(new InventoryTransaction { Id = Guid.NewGuid(), TransactionType = "RECEIPT", ReferenceType = "OpeningStock", ReferenceId = batch }, new InventoryTransaction { Id = Guid.NewGuid(), TransactionType = "RECEIPT", ReferenceType = "OpeningStock", ReferenceId = Guid.NewGuid() });
                return Task.CompletedTask;
            });
            var from = new DateTime(2026, 12, 20);
            var got = await CountAsync(f, batch,
                new("11", "NCC", [R(("Mã NCC", "ncc1")), R(("Mã NCC", "NCC2"))]),
                new("06", "Quy cách", [R(("Mã quy cách", "THUNG-5")), R(("Mã quy cách", "BAO-9"))]),
                new("10", "Nhóm", [R(("Tên nhóm nguyên liệu", "Rau"))]),
                new("13", "Giá", [R(("Mã NCC", "NCC1"), ("Mã nguyên liệu", "NL1"), ("Áp dụng từ", from))]),
                new("16", "Công thức", [R(("Mã món", "M1"), ("Mã nguyên liệu", "NL1"))]),
                new("18", "Liên hệ", [R(("Mã khách", "KH1"), ("Họ tên", "Bình"), ("Điện thoại", "0900 000 003"))]),
                new("20", "Hợp đồng", [R(("Mã khách", "KH1"), ("Số hợp đồng giấy", "HD-01"))]),
                new("21", "Giá suất", [R(("Số hợp đồng giấy", "HD-01"), ("Bữa", "TRUA")), R(("Số hợp đồng giấy", "HD-01"), ("Bữa", "TOI"))]),
                new("22", "Tồn", [R(("Mã kho", "K"))]));
            got.Select(x => $"{x.Table}:{x.FileRows}/{x.DbRows}").Should().Equal("11:2/1", "06:2/1", "10:1/2", "13:1/1", "16:1/1", "18:1/1", "20:1/1", "21:2/1", "22:1/1");
            got.Where(x => !x.Match).Select(x => x.Table).Should().Equal("11", "06", "10", "21");
        }

        [Fact]
        public async Task Every_table_of_the_template_has_its_key_columns()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !Directory.Exists(Path.Combine(dir, "docs", "frontend-handoff"))) dir = Path.GetDirectoryName(dir)!;
            string? file = dir == null ? null : Path.Combine(dir, "docs", "frontend-handoff", "assets", "nhap-du-lieu-goc", "DELICARE_Mau_nhap_du_lieu_that.xlsx");
            // Bộ mẫu do anh giữ ngoài git: có trên máy thì so tiêu đề, không có thì chỉ kiểm đủ 23 bảng.
            string source = await File.ReadAllTextAsync(Path.Combine(dir!, "AppDelicare", "AppDelicare.Services", "Implement", "MasterImport", "MasterImportReconcileService.Count.cs"));
            for (int i = 1; i <= 23; i++) source.Should().Contain($"case \"{i:00}\":");
            if (file == null || !File.Exists(file)) return;
            using var book = new XLWorkbook(file);
            var heads = book.Worksheets.Where(s => char.IsDigit(s.Name[0])).ToDictionary(s => s.Name[..2], s => s.Row(4).CellsUsed().Select(c => c.GetString().Trim().TrimEnd('*').Trim()).ToHashSet());
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(source, "case \"(\\d\\d)\":(.*?)(?=case \"|default:)", System.Text.RegularExpressions.RegexOptions.Singleline))
            {
                foreach (System.Text.RegularExpressions.Match c in System.Text.RegularExpressions.Regex.Matches(m.Groups[2].Value, "\\bF\\(([^)]*)\\)|r\\.Text\\((\"[^\"]*\")\\)"))
                    foreach (string col in (c.Groups[1].Value + c.Groups[2].Value).Split(',').Select(x => x.Trim().Trim('"')).Where(x => x.Length > 0))
                        heads[m.Groups[1].Value].Should().Contain(col, "bảng " + m.Groups[1].Value);
            }
        }

        [Fact]
        public async Task Reconcile_waits_until_waves_are_loaded_then_fails_with_details_then_passes()
        {
            using var f = Factory();
            using var c = f.CreateAuthorizedClient();
            var m = (await c.GetResultAsync("/api/MasterImport/GetReconcile")).Ok();
            m.GetProperty("listRow").EnumerateArray().Select(r => r.GetProperty("code").GetString()).Should().Equal(
                "ROW_COUNT", "RECIPE_LOCKED", "INGREDIENT_PRICE", "CUSTOMER_READY", "PREPPED_CODE", "UNIT_CONVERT", "OPENING_VALUE", "USER_ACCOUNT");
            m.GetProperty("listRow").EnumerateArray().Should().OnlyContain(r => r.GetProperty("result").GetString() == "WAIT");
            m.GetProperty("failedCount").GetInt32().Should().Be(0);

            Guid kg = Guid.NewGuid(), box = Guid.NewGuid(), raw = Guid.NewGuid(), dry = Guid.NewGuid(), prepped = Guid.NewGuid(), dish = Guid.NewGuid(), recipe = Guid.NewGuid(), sup = Guid.NewGuid(), cus = Guid.NewGuid();
            Guid[] b = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
            await f.SeedAsync(db =>
            {
                for (int i = 0; i < 4; i++)
                {
                    db.AuditChange.Add(Audit(b[i], "Checked", new { wave = i + 1, goLive = "2026-12-28", total = 3, error = 0 }, Now.AddMinutes(i * 10)));
                    db.AuditChange.Add(Audit(b[i], "Loaded", new { wave = i + 1, tables = new[] { new { code = $"0{i + 5}", rows = 3, db = i == 0 ? 2 : 3 } } }, Now.AddMinutes(i * 10 + 5)));
                }
                db.UnitMeasure.AddRange(new UnitMeasure { Id = kg, Code = "KG", Name = "kg" }, new UnitMeasure { Id = box, Code = "THUNG", Name = "thùng" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "NCC1", Name = "A", Status = "Active" });
                db.Ingredient.AddRange(new Ingredient { Id = raw, Code = "NL1", Name = "Cải", ProcessState = "RAW", RequiresPrep = true, BaseUnitId = kg, Status = "Active" },
                    new Ingredient { Id = dry, Code = "NL2", Name = "Muối", ProcessState = "RAW", BaseUnitId = kg, PurchaseUomId = box, Status = "Active" });
                db.Dish.Add(new Dish { Id = dish, Code = "M1", Name = "Cải xào", Status = "Active" });
                db.Customer.Add(new Customer { Id = cus, Code = "KH1", CIF = "KH1", Name = "Khách A", DisplayName = "A", CustomerType = "BUSINESS", Status = "Active" });
                db.InventoryTransaction.Add(new InventoryTransaction { Id = Guid.NewGuid(), TransactionType = "RECEIPT", ReferenceType = "OpeningStock", ReferenceId = b[3], QuantityIn = 25, UnitCost = 21000 });
                return Task.CompletedTask;
            });
            (await c.PostFormAsync("/api/MasterImport/SaveBookValue", ("Amount", "525100"), ("Note", "Sổ 27/12"))).Ok();
            m = (await c.GetResultAsync("/api/MasterImport/GetReconcile")).Ok();
            string Line(string code) { var r = m.GetProperty("listRow").EnumerateArray().Single(x => x.GetProperty("code").GetString() == code); return $"{r.GetProperty("result").GetString()}|{r.GetProperty("current").GetString()}|{string.Join(";", r.GetProperty("listDetail").EnumerateArray().Select(d => d.GetString()))}"; }
            Line("ROW_COUNT").Should().Be("FAIL|1|Đợt 1 · bảng 05: tệp 3 dòng, hệ thống 2");
            Line("RECIPE_LOCKED").Should().Be("FAIL|0 / 1|M1 · Cải xào");
            Line("INGREDIENT_PRICE").Should().StartWith("PASS|0");
            Line("CUSTOMER_READY").Should().Be("FAIL|1|KH1 · Khách A: thiếu điểm giao và hợp đồng còn hiệu lực");
            Line("PREPPED_CODE").Should().Be("FAIL|1|NL1 · Cải");
            Line("UNIT_CONVERT").Should().Be("FAIL|1|NL2 · Muối: mua THUNG, kho KG");
            Line("OPENING_VALUE").Should().StartWith("FAIL|-100 đ|");
            Line("USER_ACCOUNT").Should().StartWith("WAIT");
            m.GetProperty("bookValueNote").GetString().Should().Be("Sổ 27/12");

            await f.SeedAsync(db =>
            {
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "NL-00001", Name = "Cải (sơ chế)", ProcessState = "PREPPED", SourceIngredientId = raw, BaseUnitId = kg, Status = "Active" });
                db.Recipe.Add(new Recipe { Id = recipe, DishId = dish, VersionNo = 1, Status = "Locked" });
                db.RecipeLine.Add(new RecipeLine { Id = Guid.NewGuid(), RecipeId = recipe, IngredientId = prepped });
                db.UomConversion.Add(new UomConversion { Id = Guid.NewGuid(), FromUnitId = box, ToUnitId = kg, ConversionFactor = 10 });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = Guid.NewGuid(), CustomerId = cus, Name = "Cổng A", Status = "Active" });
                db.Contract.Add(new Contract { Id = Guid.NewGuid(), CustomerId = cus, Name = "HD", Status = "Active", EffectiveFrom = Now.Date });
                return Task.CompletedTask;
            });
            m = (await c.GetResultAsync("/api/MasterImport/GetReconcile")).Ok();
            Line("INGREDIENT_PRICE").Should().Be("FAIL|1|NL1 · Cải", "mã sơ chế lấy giá của mã gốc");
            // Giá áp dụng từ đúng ngày chạy thật (mai) vẫn tính là đủ.
            await f.SeedAsync(db => { db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = sup, IngredientId = raw, UnitPrice = 18000, PurchaseUomId = kg, EffectiveFrom = new DateTime(2026, 12, 28), Status = "Active" }); return Task.CompletedTask; });
            (await c.PostFormAsync("/api/MasterImport/SaveBookValue", ("Amount", "525000"))).Ok();
            m = (await c.GetResultAsync("/api/MasterImport/GetReconcile")).Ok();
            foreach (string code in new[] { "RECIPE_LOCKED", "INGREDIENT_PRICE", "CUSTOMER_READY", "PREPPED_CODE", "UNIT_CONVERT", "OPENING_VALUE" }) Line(code).Should().StartWith("PASS|");
            Line("RECIPE_LOCKED").Should().StartWith("PASS|1 / 1");
            m.GetProperty("failedCount").GetInt32().Should().Be(1);
            (await c.PostFormAsync("/api/MasterImport/SaveBookValue", ("Amount", "-1"))).Code.Should().Be(400);
        }

        [Fact]
        public async Task Software_users_come_from_the_role_column_of_the_loaded_file()
        {
            using var f = Factory();
            string root = Path.Combine(Path.GetTempPath(), "nap17-" + Guid.NewGuid().ToString("N"));
            f.Settings["DocumentStorage:RootPath"] = root;
            Guid batch = Guid.NewGuid(), person = Guid.NewGuid();
            string key = DocumentStorageRules.BuildKey("MasterImport", batch, "other", new string('a', 64), ".xlsx");
            string path = DocumentStorageRules.FullPath(root, key);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            try
            {
                using (var book = new XLWorkbook())
                {
                    var s = book.AddWorksheet("03_NhanVien");
                    s.Cell(4, 1).Value = "Mã nhân viên *"; s.Cell(4, 12).Value = "Vai trên hệ thống";
                    (int, string, string)[] data = [(5, "NV-VD", "Nhân viên kho"), (6, "NV01", "Nhân viên kho"), (7, "NV02", "Bếp trưởng"), (8, "NV03", "")];
                    foreach (var (r, code, role) in data) { s.Cell(r, 1).Value = code; s.Cell(r, 12).Value = role; }
                    book.SaveAs(path);
                }
                using var c = f.CreateAuthorizedClient();
                await f.SeedAsync(db =>
                {
                    db.DocumentFile.Add(new DocumentFile { Id = batch, FileName = "mau", FileType = ".xlsx", FileNameHas = key });
                    db.AuditChange.AddRange(Audit(batch, "Checked", new { wave = 2, goLive = "2026-12-28" }, Now), Audit(batch, "Loaded", new { wave = 2, tables = new[] { new { code = "03", rows = 3, db = 3 } } }, Now.AddMinutes(1)));
                    db.Employee.AddRange(new Employee { Id = Guid.NewGuid(), Code = "NV01", FullName = "An", PersonId = person, Status = "Active" }, new Employee { Id = Guid.NewGuid(), Code = "NV02", FullName = "Bình", Status = "Active" }, new Employee { Id = Guid.NewGuid(), Code = "NV03", FullName = "Chi", Status = "Active" });
                    db.User.Add(new User { Id = Guid.NewGuid(), UserName = "an", IsActive = true, PersonId = person, AccountType = "INTERNAL" });
                    return Task.CompletedTask;
                });
                var row = (await c.GetResultAsync("/api/MasterImport/GetReconcile")).Ok().GetProperty("listRow").EnumerateArray().Last();
                row.GetProperty("current").GetString().Should().Be("1 / 2");
                row.GetProperty("result").GetString().Should().Be("FAIL");
                row.GetProperty("listDetail")[0].GetString().Should().Be("NV02 · Bình");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Fact]
        public async Task History_merges_log_by_batch_and_department_users_see_only_their_own()
        {
            using var f = Factory();
            using var admin = f.CreateAuthorizedClient();
            Guid kitchen = Guid.NewGuid(), viewer = Guid.NewGuid(), old = Guid.NewGuid(), cur = Guid.NewGuid(), done = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                Guid g = Guid.NewGuid(), menu = Guid.NewGuid();
                db.User.AddRange(new User { Id = kitchen, UserName = "bep", IsActive = true }, new User { Id = viewer, UserName = "xem", IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = g, Code = "BEP", Name = "Bếp" });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = kitchen, UserGroupId = g });
                db.ObjectMenu.Add(new ObjectMenu { Id = menu, Name = "Món", MetaLink = "#/men-dish", IsActive = true });
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = g, ObjectMenuId = menu, AllowAccess = true, AllowImport = true });
                db.DocumentFile.Add(new DocumentFile { Id = cur, FileName = "x" });
                db.AuditChange.AddRange(
                    Audit(done, "Checked", new { wave = 1, total = 103, error = 0 }, Now.AddHours(-3)), Audit(done, "Loaded", new { wave = 1, approvedBy = (string?)null }, Now.AddHours(-2)),
                    Audit(old, "Checked", new { wave = 3, total = 90, error = 6 }, Now.AddMinutes(-60), kitchen),
                    Audit(cur, "Checked", new { wave = 3, total = 95, error = 0 }, Now.AddMinutes(-40), kitchen), Audit(cur, "Submitted", new { wave = 3 }, Now.AddMinutes(-30), kitchen), Audit(cur, "Confirmed", new { key = "k", reason = "đúng" }, Now.AddMinutes(-20), kitchen));
                return Task.CompletedTask;
            });
            string Show(JsonElement x) => $"{x.GetProperty("wave").GetInt32()}|{x.GetProperty("status").GetString()}|{x.GetProperty("totalRows").GetInt32()}|{x.GetProperty("errorCount").GetInt32()}|{x.GetProperty("needsApproval").GetBoolean()}|{x.GetProperty("canDownload").GetBoolean()}";
            async Task<JsonDocument> Get(HttpClient c) => JsonDocument.Parse(await (await c.GetAsync("/api/MasterImport/GetHistory")).Content.ReadAsStringAsync());
            using (var all = await Get(admin))
                all.RootElement.GetProperty("listData").EnumerateArray().Select(Show).Should().Equal("3|PENDING|95|0|True|True", "3|REPLACED|90|6|True|False", "1|LOADED|103|0|False|False");
            using var bep = f.CreateAuthorizedClient(kitchen);
            using (var mine = await Get(bep)) mine.RootElement.GetProperty("listData").GetArrayLength().Should().Be(2);
            ((int)(await bep.GetAsync("/api/MasterImport/GetReconcile")).StatusCode).Should().Be(403);
            using var xem = f.CreateAuthorizedClient(viewer);
            ((int)(await xem.GetAsync("/api/MasterImport/GetHistory")).StatusCode).Should().Be(403);
        }
    }
}
