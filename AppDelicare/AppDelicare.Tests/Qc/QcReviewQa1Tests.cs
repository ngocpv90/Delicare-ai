using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Qc
{
    /// <summary>
    /// QA-1.2 / 1.2b (D-190, D-194): QA hậu kiểm – bảng đọc từ dữ liệu vận hành (nhiệt độ: lượt ngoài ngưỡng riêng, lượt đạt gộp theo khu × ngày),
    /// Đạt / Hoàn tác (dấu ở AuditChange), người hậu kiểm ≠ người ghi, Không đạt bắt buộc lý do + hành động; sự cố NCC mới / quá hạn lên đầu;
    /// lô tạm giữ: Khả dụng = 0 ở trang lô.
    /// </summary>
    public class QcReviewQa1Tests : IClassFixture<InMemoryApiFactory>
    {
        private static readonly DateTime Day = new(2038, 2, 10);
        private readonly InMemoryApiFactory _factory;

        public QcReviewQa1Tests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = Day.AddHours(15);
        }

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body)
            => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        [Fact]
        public async Task Board_pass_undo_self_skip_and_fail_rules()
        {
            Guid wh = Guid.NewGuid(), zone = Guid.NewGuid(), outLog = Guid.NewGuid(), okSensor = Guid.NewGuid(), zone2 = Guid.NewGuid(), mine = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "WQA1", Name = "Kho QA1", WarehouseType = "MAIN" });
                db.StorageZone.Add(new StorageZone { Id = zone, WarehouseId = wh, Code = "TMQA1", Name = "Tủ mát QA1", TemperatureMax = 5 });
                db.StorageZone.Add(new StorageZone { Id = zone2, WarehouseId = wh, Code = "TMQA2", Name = "Tủ mát QA2", TemperatureMax = 5 });
                db.TemperatureLog.Add(new TemperatureLog { Id = outLog, StorageZoneId = zone, TemperatureC = 7.2m, MaxAllowedC = 5, IsWithinRange = false, MeasuredAt = Day.AddHours(8), CorrectiveAction = "Đóng cửa tủ, đo lại", MeasurementType = "STORAGE" });
                db.TemperatureLog.Add(new TemperatureLog { Id = okSensor, StorageZoneId = zone, TemperatureC = 4.1m, MaxAllowedC = 5, IsWithinRange = true, MeasuredAt = Day.AddHours(9), MeasurementType = "STORAGE" });
                db.TemperatureLog.Add(new TemperatureLog { Id = mine, StorageZoneId = zone2, TemperatureC = 3m, MaxAllowedC = 5, IsWithinRange = true, MeasuredAt = Day.AddHours(9), MeasurementType = "STORAGE", RecordedBy = InMemoryApiFactory.UserId });
                return Task.CompletedTask;
            });
            using var c = _factory.CreateAuthorizedClient();
            var board = (await c.GetResultAsync($"/api/QcReview/GetBoard?date={Day:yyyy-MM-dd}")).Ok();
            board.GetProperty("canReview").GetBoolean().Should().BeTrue();
            var rows = board.GetProperty("listRow").EnumerateArray().Where(r => r.GetProperty("kind").GetString() == "TEMP").ToList();
            var outRow = rows.Single(r => r.GetProperty("listId").EnumerateArray().Any(x => x.GetGuid() == outLog));
            (outRow.GetProperty("isFix").GetBoolean(), outRow.GetProperty("priority").GetString(), outRow.GetProperty("flowStatus").GetString()).Should().Be((true, "Ngoài ngưỡng", "Đo lại 4,1 °C"));
            outRow.GetProperty("by").GetString().Should().Be("Cảm biến");
            var okRow = rows.Single(r => r.GetProperty("listId").EnumerateArray().Any(x => x.GetGuid() == okSensor));
            var mineRow = rows.Single(r => r.GetProperty("listId").EnumerateArray().Any(x => x.GetGuid() == mine));
            mineRow.GetProperty("isMine").GetBoolean().Should().BeTrue();

            object Item(System.Text.Json.JsonElement r) => new { kind = "TEMP", listId = r.GetProperty("listId").EnumerateArray().Select(x => x.GetGuid()).ToList() };
            var pass = (await PostJson(c, "/api/QcReview/Pass", new { listItem = new[] { Item(okRow), Item(mineRow) } })).Ok();
            pass.GetProperty("done").GetInt32().Should().Be(1);
            pass.GetProperty("listSkip").GetArrayLength().Should().Be(1, "dòng do chính mình ghi – người khác hậu kiểm");
            (await _factory.QueryAsync(db => db.AuditChange.AsNoTracking().CountAsync(a => a.Action == "QaReview" && a.IdChange == okSensor))).Should().Be(1);

            var after = (await c.GetResultAsync($"/api/QcReview/GetBoard?date={Day:yyyy-MM-dd}")).Ok().GetProperty("listRow").EnumerateArray()
                .Single(r => r.GetProperty("listId").EnumerateArray().Any(x => x.GetGuid() == okSensor));
            (after.GetProperty("result").GetString(), after.GetProperty("canUndo").GetBoolean()).Should().Be(("PASS", true));
            (await PostJson(c, "/api/QcReview/Undo", new { listItem = new[] { Item(okRow) } })).Ok();
            (await c.GetResultAsync($"/api/QcReview/GetBoard?date={Day:yyyy-MM-dd}")).Ok().GetProperty("listRow").EnumerateArray()
                .Single(r => r.GetProperty("listId").EnumerateArray().Any(x => x.GetGuid() == okSensor)).GetProperty("result").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);

            (await PostJson(c, "/api/QcReview/Fail", new { item = Item(outRow), reason = "x" })).Fail();
            (await PostJson(c, "/api/QcReview/Fail", new { item = Item(outRow), reason = "Tủ mở cửa lâu", supplierIssue = true })).Fail();
            (await PostJson(c, "/api/QcReview/Fail", new { item = Item(outRow), reason = "Tủ mở cửa lâu, gioăng hở", emergencyHold = false, assigneeGroupId = (Guid?)null })).Fail("ít nhất một hành động");
        }

        [Fact]
        public async Task Supplier_issue_list_puts_open_and_overdue_first_newest_first()
        {
            Guid sup = Guid.NewGuid(), oldOpen = Guid.NewGuid(), newOpen = Guid.NewGuid(), doing = Guid.NewGuid(), closed = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.Supplier.Add(new Supplier { Id = sup, Code = "SQA1", Name = "NCC QA1", Status = "Active" });
                db.SupplierIssue.Add(new SupplierIssue { Id = closed, SupplierId = sup, IssueType = "LATE", Severity = "Low", Description = "đã xong", IssueStatus = "Resolved", ReportedAt = Day.AddHours(14), DueAt = Day.AddDays(2) });
                db.SupplierIssue.Add(new SupplierIssue { Id = doing, SupplierId = sup, IssueType = "LATE", Severity = "Low", Description = "đang xử lý", IssueStatus = "InProgress", ReportedAt = Day.AddHours(13), DueAt = Day.AddDays(2) });
                db.SupplierIssue.Add(new SupplierIssue { Id = oldOpen, SupplierId = sup, IssueType = "LATE", Severity = "Low", Description = "mới cũ", IssueStatus = "Open", ReportedAt = Day.AddDays(-5), DueAt = Day.AddDays(-3) });
                db.SupplierIssue.Add(new SupplierIssue { Id = newOpen, SupplierId = sup, IssueType = "LATE", Severity = "Low", Description = "mới hôm nay", IssueStatus = "Open", ReportedAt = Day.AddHours(11), DueAt = Day.AddDays(2) });
                return Task.CompletedTask;
            });
            using var c = _factory.CreateAuthorizedClient();
            var ids = (await c.GetResultAsync($"/api/SupplierIssue/GetList?SupplierId={sup}&Page=1&PageSize=50")).Ok().GetProperty("listItem").EnumerateArray()
                .Select(i => i.GetProperty("issue").GetProperty("id").GetGuid()).Where(x => x == oldOpen || x == newOpen || x == doing || x == closed).ToList();
            ids.Should().Equal(newOpen, oldOpen, doing, closed);
        }

        [Fact]
        public async Task Held_lot_has_zero_available_on_lot_page()
        {
            Guid ing = Guid.NewGuid(), lot = Guid.NewGuid(), wh = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "NLQA1", Name = "Quýt QA1" });
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "WQA1B", Name = "Kho QA1B", WarehouseType = "MAIN" });
                db.MaterialLot.Add(new MaterialLot { Id = lot, IngredientId = ing, LotNumber = "LO-QA1-01", LotNo = "LO-QA1-01", Status = "OnHold", ExpiryDate = Day.AddDays(5) });
                db.InventoryBalance.Add(new InventoryBalance { Id = Guid.NewGuid(), IngredientId = ing, WarehouseId = wh, MaterialLotId = lot, OnHandQuantity = 450, ReservedQuantity = 0, AvailableQuantity = 450 });
                return Task.CompletedTask;
            });
            using var c = _factory.CreateAuthorizedClient();
            var o = (await c.GetResultAsync($"/api/MaterialLot/GetOverview?id={lot}")).Ok();
            (o.GetProperty("onHandQuantity").GetDecimal(), o.GetProperty("availableQuantity").GetDecimal()).Should().Be((450m, 0m));
        }
    }
}
