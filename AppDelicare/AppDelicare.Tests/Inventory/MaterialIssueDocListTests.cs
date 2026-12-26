using System.Net;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Common;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// PERF-1 đợt 3: Chứng từ kho › Xuất kho đọc MaterialIssue/GetDocList (phiếu trong kỳ + dòng + lệnh sản xuất tham chiếu) thay tải nguyên 3 bảng.
    /// Cùng điều kiện kỳ với GetActorList (ngày xuất hoặc ngày lập từ fromDate, mặc định 90 ngày); dòng đã xóa / phiếu đã xóa không trả; cần quyền Xem #/scm-issue.
    /// </summary>
    public class MaterialIssueDocListTests
    {
        private static readonly DateTime Today = new(2034, 12, 6);

        [Fact]
        public async Task Doc_list_returns_period_issues_with_lines_and_referenced_orders_only()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            string key = Guid.NewGuid().ToString("N")[..6];
            Guid wh = Guid.NewGuid(), ing = Guid.NewGuid(), po = Guid.NewGuid(), otherPo = Guid.NewGuid();
            Guid issue = Guid.NewGuid(), manual = Guid.NewGuid(), oldIssue = Guid.NewGuid(), deleted = Guid.NewGuid(), lateCreated = Guid.NewGuid();
            Guid line = Guid.NewGuid(), deletedLine = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.ProductionOrder.Add(new ProductionOrder { Id = po, ProductionOrderNumber = "LS-DL-" + key, Status = "Planned", RecipeSnapshotJson = "{\"big\":true}" });
                db.ProductionOrder.Add(new ProductionOrder { Id = otherPo, ProductionOrderNumber = "LS-DL2-" + key, Status = "Planned" });
                db.MaterialIssue.Add(new MaterialIssue { Id = issue, IssueNumber = "PX-DL1-" + key, WarehouseId = wh, ProductionOrderId = po, IssueDate = Today, Status = "Issued", IssueKind = "SHIFT", CreatedDate = Today });
                db.MaterialIssue.Add(new MaterialIssue { Id = manual, IssueNumber = "PX-DL2-" + key, WarehouseId = wh, IssueDate = Today.AddDays(-10), Status = "Draft", IssueKind = "OTHER", Note = "[DEMO] lý do", CreatedDate = Today.AddDays(-10) });
                // Ngày xuất cũ nhưng lập trong kỳ → vẫn trả (giao diện lọc lại theo ngày như trước).
                db.MaterialIssue.Add(new MaterialIssue { Id = lateCreated, IssueNumber = "PX-DL5-" + key, WarehouseId = wh, IssueDate = Today.AddDays(-200), Status = "Issued", CreatedDate = Today.AddDays(-1) });
                db.MaterialIssue.Add(new MaterialIssue { Id = oldIssue, IssueNumber = "PX-DL3-" + key, WarehouseId = wh, ProductionOrderId = otherPo, IssueDate = Today.AddDays(-200), Status = "Issued", CreatedDate = Today.AddDays(-200) });
                db.MaterialIssue.Add(new MaterialIssue { Id = deleted, IssueNumber = "PX-DL4-" + key, WarehouseId = wh, IssueDate = Today, Status = "Draft", CreatedDate = Today, IsDeleted = true });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = line, MaterialIssueId = issue, IngredientId = ing, Quantity = 3.5m, Note = "[DEMO]" });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = deletedLine, MaterialIssueId = issue, IngredientId = ing, Quantity = 9m, IsDeleted = true });
                return Task.CompletedTask;
            });
            Guid viewer = await CommonTestUsers.UserAsync(f, ("scm-issue", "V"));
            using var c = f.CreateAuthorizedClient(viewer);
            var data = (await c.GetResultAsync("/api/MaterialIssue/GetDocList")).Ok();

            var ids = data.GetProperty("listIssue").EnumerateArray().Select(x => x.GetProperty("id").GetGuid()).ToList();
            ids.Should().Contain([issue, manual, lateCreated]);
            ids.Should().NotContain(oldIssue, "ngoài 90 ngày mặc định").And.NotContain(deleted);
            var row = data.GetProperty("listIssue").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == issue);
            row.GetProperty("issueNumber").GetString().Should().Be("PX-DL1-" + key);
            row.GetProperty("productionOrderId").GetGuid().Should().Be(po);
            row.GetProperty("issueKind").GetString().Should().Be("SHIFT");

            var lines = data.GetProperty("listLine").EnumerateArray().ToList();
            lines.Select(x => x.GetProperty("id").GetGuid()).Should().Equal(line);
            lines[0].GetProperty("quantity").GetDecimal().Should().Be(3.5m);
            lines[0].TryGetProperty("note", out _).Should().BeFalse("chỉ các cột màn danh sách dùng");

            var orders = data.GetProperty("listProductionOrder").EnumerateArray().ToList();
            orders.Select(x => x.GetProperty("id").GetGuid()).Should().Equal(po);
            orders[0].GetProperty("productionOrderNumber").GetString().Should().Be("LS-DL-" + key);
            orders[0].TryGetProperty("recipeSnapshotJson", out _).Should().BeFalse();

            var wider = (await c.GetResultAsync("/api/MaterialIssue/GetDocList?fromDate=2034-01-01")).Ok();
            wider.GetProperty("listIssue").EnumerateArray().Select(x => x.GetProperty("id").GetGuid()).Should().Contain(oldIssue);

            Guid none = await CommonTestUsers.UserAsync(f, ("scm-po", "V"));
            using var n = f.CreateAuthorizedClient(none);
            (await n.GetAsync("/api/MaterialIssue/GetDocList")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }
}
