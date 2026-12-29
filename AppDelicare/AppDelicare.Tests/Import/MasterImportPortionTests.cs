using AppDelicare.Model.Helper;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Import.MasterImportKit;
using static AppDelicare.Tests.Import.MasterImportLoadTests;

namespace AppDelicare.Tests.Import
{
    /// <summary>
    /// KHT-ALL U18 (DLM-4, D-230 g): bật công tắc định lượng 1 suất → Nhập dữ liệu gốc báo lỗi ngay ở bước Kiểm tra
    /// (không đợi tới lúc nạp): sheet 15 ghi định lượng khác số đang có, sheet 16 đổi công thức của món đã khai định lượng.
    /// </summary>
    public class MasterImportPortionTests
    {
        private const string Size = "Định lượng chín (g / suất)";

        [Fact]
        public async Task Check_step_blocks_portion_and_recipe_changes_of_declared_dishes_when_switch_is_on()
        {
            using var k = new MasterImportKit(true, ("BusinessRules:DishPortion:Enabled", "true"));
            using var it = await k.UserAsync("it", ["sys-import"]);
            using var coo = await k.UserAsync("coo", [], "sys-import");
            await SeedCompanyAsync(k);
            await LoadAsync(k, it, new MasterImportBook().Wave1(), 1);
            await LoadAsync(k, it, new MasterImportBook().Wave2(), 2);

            // Món mới kèm định lượng → lỗi ở bước Kiểm tra, cả hai dòng, không hiện thêm ở nhóm Sửa / Thêm.
            var first = await CheckAsync(it, new MasterImportBook().Wave3());
            var errors = (await RowsAsync(it, Id(first), "ERROR")).Where(e => e.GetProperty("rule").GetString() == "PORTION_BLOCK").ToList();
            errors.Select(e => (e.GetProperty("table").GetString(), e.GetProperty("column").GetString(), e.GetProperty("message").GetString()))
                .Should().Equal(("15", Size, ConstantHelper.Message.DishPortionInRecipe), ("15", Size, ConstantHelper.Message.DishPortionInRecipe));
            first.GetProperty("canLoad").GetBoolean().Should().BeFalse();

            // Bỏ trống định lượng → nạp được (định lượng khai ở tab Công thức).
            await MasterImportLinkedTests.ApproveAsync(k, it, coo, new MasterImportBook().Wave3().Set("15", 0, Size, null).Set("15", 1, Size, null));
            await k.Factory.SeedAsync(async db =>
            {
                var dish = await db.Dish.SingleAsync(d => d.Code == "MON001");
                (await db.Recipe.SingleAsync(r => r.DishId == dish.Id && r.IsActive)).PortionSize = 120m;
            });

            // MON001 đã khai: đổi một dòng công thức → lỗi sheet 16; MON031 chưa khai, công thức giữ nguyên → không lỗi; ghi định lượng cho MON031 → lỗi sheet 15.
            var file = new MasterImportBook().Wave3().Set("15", 0, Size, null).Set("15", 1, Size, 150).Set("16", 0, "Lượng tinh / 100 suất", 11);
            k.Factory.Clock.FixedNow = k.Factory.Clock.Now.AddMinutes(1);
            var second = await CheckAsync(it, file);
            var blocked = (await RowsAsync(it, Id(second), "ERROR")).Where(e => e.GetProperty("rule").GetString() == "PORTION_BLOCK")
                .Select(e => (e.GetProperty("table").GetString(), e.GetProperty("message").GetString())).ToList();
            blocked.Should().BeEquivalentTo([("15", ConstantHelper.Message.DishPortionInRecipe), ("16", string.Format(ConstantHelper.Message.DishPortionExcel, "MON001"))]);
            (await RowsAsync(it, Id(second), "EDIT", "16")).Should().BeEmpty("dòng bị chặn không hiện ở nhóm Sửa");
            second.GetProperty("canLoad").GetBoolean().Should().BeFalse();
        }
    }
}
