using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.MasterData
{
    /// <summary>
    /// SCB-1.2 (D-161 a, GAP-SCB-01/02): một nguyên liệu – 3 dạng. Mã con tự sinh (NL-, tên "… (sơ chế)" / "… (đã nấu)", kế thừa nhóm / ĐVT / bảo quản),
    /// tạo lại không trùng, chỉ tạo từ mã thô; Prep:Mode = OFF → lưu cờ Cần sơ chế không tự tạo mã (R11); bật → tự tạo; mã gốc còn mã con thì không xóa được;
    /// giờ giữ kho bảo quản 1…720.
    /// </summary>
    public class IngredientProcessFormTests
    {
        private static async Task<(Guid Cat, Guid Kg, string K)> SeedAsync(InMemoryApiFactory f)
        {
            Guid cat = Guid.NewGuid(), kg = Guid.NewGuid();
            string k = cat.ToString("N")[..5].ToUpperInvariant();
            await f.SeedAsync(db =>
            {
                db.IngredientCategory.Add(new IngredientCategory { Id = cat, Code = "PF" + k, Name = "Thịt " + k, Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "kg" + k, Name = "kg", Status = "Active" });
                return Task.CompletedTask;
            });
            return (cat, kg, k);
        }

        [Fact]
        public async Task Create_forms_inherit_root_and_are_idempotent()
        {
            using var f = new InMemoryApiFactory();
            var (cat, kg, k) = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/Ingredient/Insert", ("Name", "Sườn " + k), ("StorageType", "CHILLED"), ("IngredientCategoryId", cat), ("BaseUnitId", kg),
                ("RequiresPrep", true), ("KitchenHoldHours", 24), ("ExpiryControl", true), ("ShelfLifeDays", 3))).Ok();
            var root = await f.QueryAsync(db => db.Ingredient.AsNoTracking().SingleAsync(x => x.Name == "Sườn " + k));
            root.ProcessState.Should().Be("RAW");
            root.RequiresPrep.Should().BeTrue();
            root.KitchenHoldHours.Should().Be(24);
            (await f.QueryAsync(db => db.Ingredient.CountAsync(x => x.SourceIngredientId == root.Id))).Should().Be(0, "Prep:Mode mặc định OFF – không tự tạo mã sơ chế");

            var r1 = await c.PostFormAsync("/api/Ingredient/CreateForm", ("Id", root.Id), ("ProcessState", "prepped"));
            r1.Ok();
            var prepped = await f.QueryAsync(db => db.Ingredient.AsNoTracking().SingleAsync(x => x.SourceIngredientId == root.Id && x.ProcessState == "PREPPED"));
            prepped.Name.Should().Be("Sườn " + k + " (sơ chế)");
            prepped.Code.Should().StartWith("NL-");
            prepped.IngredientCategoryId.Should().Be(cat);
            prepped.BaseUnitId.Should().Be(kg);
            prepped.StorageType.Should().Be("CHILLED");
            prepped.LotControl.Should().BeTrue();
            prepped.RequiresPrep.Should().BeFalse();
            r1.Data.GetGuid().Should().Be(prepped.Id);

            // Tạo lại (kể cả gửi Id mã con) → trả mã đang có, không tạo trùng.
            var r2 = await c.PostFormAsync("/api/Ingredient/CreateForm", ("Id", prepped.Id), ("ProcessState", "PREPPED"));
            r2.Ok();
            r2.Data.GetGuid().Should().Be(prepped.Id);
            (await c.PostFormAsync("/api/Ingredient/CreateForm", ("Id", root.Id), ("ProcessState", "COOKED"))).Ok();
            (await f.QueryAsync(db => db.Ingredient.CountAsync(x => x.SourceIngredientId == root.Id))).Should().Be(2);
            (await c.PostFormAsync("/api/Ingredient/CreateForm", ("Id", root.Id), ("ProcessState", "RAW"))).Fail("Đã sơ chế");

            // Chuỗi dạng: mở từ mã con vẫn ra mã gốc + đủ 3 dạng.
            var forms = (await c.GetResultAsync($"/api/Ingredient/GetForms?id={prepped.Id}")).Ok();
            forms.GetProperty("rootId").GetGuid().Should().Be(root.Id);
            var list = forms.GetProperty("listForm").EnumerateArray().ToList();
            list.Select(x => x.GetProperty("processState").GetString()).Should().Equal("RAW", "PREPPED", "COOKED");
            list[1].GetProperty("processStateName").GetString().Should().Be("Đã sơ chế");
            list.All(x => x.GetProperty("id").ValueKind != System.Text.Json.JsonValueKind.Null).Should().BeTrue();

            // Mã gốc còn mã con → không xóa được (ReferenceMap.Migrations: Ingredient.SourceIngredientId).
            (await c.DeleteResultAsync($"/api/Ingredient/Delete?id={root.Id}")).Fail();
            (await f.QueryAsync(db => db.Ingredient.AsNoTracking().SingleAsync(x => x.Id == root.Id))).IsDeleted.Should().BeFalse();

            // Giờ giữ ngoài 1…720 → lỗi; ≤ 0 → bỏ (mặc định cấu hình).
            (await c.PutFormAsync("/api/Ingredient/Update", ("Id", prepped.Id), ("Name", prepped.Name), ("StorageType", "CHILLED"), ("IngredientCategoryId", cat), ("BaseUnitId", kg), ("KitchenHoldHours", 1000))).Fail("720");
            (await c.PutFormAsync("/api/Ingredient/Update", ("Id", prepped.Id), ("Name", prepped.Name), ("StorageType", "CHILLED"), ("IngredientCategoryId", cat), ("BaseUnitId", kg), ("KitchenHoldHours", 12), ("RequiresPrep", true))).Ok();
            var p2 = await f.QueryAsync(db => db.Ingredient.AsNoTracking().SingleAsync(x => x.Id == prepped.Id));
            p2.KitchenHoldHours.Should().Be(12);
            p2.RequiresPrep.Should().BeFalse("cờ Cần sơ chế chỉ có nghĩa ở mã thô");
            p2.ProcessState.Should().Be("PREPPED", "sửa không đổi dạng");
            (await c.PutFormAsync("/api/Ingredient/Update", ("Id", prepped.Id), ("Name", prepped.Name), ("StorageType", "CHILLED"), ("IngredientCategoryId", cat), ("BaseUnitId", kg), ("KitchenHoldHours", 0))).Ok();
            (await f.QueryAsync(db => db.Ingredient.AsNoTracking().SingleAsync(x => x.Id == prepped.Id))).KitchenHoldHours.Should().BeNull();

        }

        [Fact]
        public async Task Prep_on_auto_creates_prepped_and_bulk_is_rerunnable()
        {
            using var f = new InMemoryApiFactory();
            f.Settings["BusinessRules:Prep:Mode"] = "MEASURE";
            var (cat, kg, k) = await SeedAsync(f);
            Guid old1 = Guid.NewGuid(), old2 = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Ingredient.AddRange(
                    new Ingredient { Id = old1, Code = "NLX" + k + "1", Name = "Gà " + k, IngredientCategoryId = cat, BaseUnitId = kg, Status = "Active", RequiresPrep = true, ProcessState = "RAW" },
                    new Ingredient { Id = old2, Code = "NLX" + k + "2", Name = "Muối " + k, IngredientCategoryId = cat, BaseUnitId = kg, Status = "Active", RequiresPrep = false, ProcessState = "RAW" });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            var save = await c.PostFormAsync("/api/Ingredient/Insert", ("Name", "Cá " + k), ("StorageType", "FROZEN"), ("IngredientCategoryId", cat), ("BaseUnitId", kg), ("RequiresPrep", true));
            save.Ok();
            save.Message.Should().Contain("Cá " + k + " (sơ chế)");
            var fish = await f.QueryAsync(db => db.Ingredient.AsNoTracking().SingleAsync(x => x.Name == "Cá " + k));
            (await f.QueryAsync(db => db.Ingredient.CountAsync(x => x.SourceIngredientId == fish.Id && x.ProcessState == "PREPPED"))).Should().Be(1);

            var b1 = await c.PostFormAsync("/api/Ingredient/CreatePreppedForms");
            b1.Ok();
            b1.Data.GetInt32().Should().BeGreaterThanOrEqualTo(1);
            (await f.QueryAsync(db => db.Ingredient.CountAsync(x => x.SourceIngredientId == old1 && x.ProcessState == "PREPPED"))).Should().Be(1);
            (await f.QueryAsync(db => db.Ingredient.CountAsync(x => x.SourceIngredientId == old2))).Should().Be(0, "không cần sơ chế");
            (await c.PostFormAsync("/api/Ingredient/CreatePreppedForms")).Data.GetInt32().Should().Be(0, "chạy lại = 0 việc");
        }
    }
}
