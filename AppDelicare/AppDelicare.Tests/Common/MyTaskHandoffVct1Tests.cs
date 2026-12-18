using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Common
{
    /// <summary>
    /// VCT-1 (D-194 gói 5): Việc của tôi = nơi bàn giao. Dòng "Cần làm" theo QUYỀN bước tiếp theo (không theo tên nhóm), làm xong tự mất;
    /// "Chờ người khác" = yêu cầu mình gửi đang chờ duyệt; "Tin báo" = kết luận 24 giờ (lý do từ chối); trang đầu theo quyền Xem + Xuất Bảng điều hành.
    /// </summary>
    public class MyTaskHandoffVct1Tests
    {
        private static readonly DateTime Today = new(2034, 12, 13);

        private static List<JsonElement> Tasks(JsonElement board) => board.GetProperty("listTask").EnumerateArray().ToList();
        private static IEnumerable<string?> Kinds(JsonElement board) => Tasks(board).Select(t => t.GetProperty("kind").GetString());

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string name, params (string Screen, bool Edit, bool Export)[] rights)
        {
            Guid user = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = user, UserName = name, IsActive = true, AccountType = "INTERNAL", PrimaryGroupId = group });
                db.UserGroup.Add(new UserGroup { Id = group, Name = name, Code = name.ToUpperInvariant() });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                foreach (var (screen, edit, export) in rights)
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/" + screen);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = screen, MetaLink = "#/" + screen, LevelShow = 2, OrderShow = 1, IsActive = true };
                        db.ObjectMenu.Add(menu);
                        await db.SaveChangesAsync();
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowEdit = edit, AllowExport = export });
                }
            });
            return user;
        }

        [Fact]
        public async Task New_complaints_in_sla_come_before_long_overdue_ones()
        {
            // UF2-Y (CS2-E21-1): 6 phản ánh tháng trước đã quá hạn + 1 phản ánh vừa nhận → phản ánh vừa nhận có thẻ riêng, không bị gộp.
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            Guid cus = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Customer.Add(new Customer { Id = cus, Code = "KH-CS2", Name = "Công ty CS2", DisplayName = "Công ty CS2", CIF = "KH-CS2", CustomerType = "B2B", Status = "Active" });
                for (int i = 0; i < MyTaskService.ComplaintNewRows + 1; i++)
                {
                    db.CustomerComplaint.Add(new CustomerComplaint { Id = Guid.NewGuid(), ComplaintNo = "PA-CS2-OLD-" + i, CustomerId = cus, Description = "Cũ", ReceivedAt = Today.AddDays(-30 + i), SlaDueAt = Today.AddDays(-29 + i), ComplaintStatus = ComplaintStatus.Open });
                }
                db.CustomerComplaint.Add(new CustomerComplaint { Id = Guid.NewGuid(), ComplaintNo = "PA-CS2-NEW", CustomerId = cus, Description = "Vừa nhận", ReceivedAt = Today.AddHours(8), SlaDueAt = Today.AddDays(1), ComplaintStatus = ComplaintStatus.Open });
                return Task.CompletedTask;
            });
            Guid cs = await UserAsync(f, "cs2.cs", ("log-complaint", true, false), ("home", false, false));
            using var c = f.CreateAuthorizedClient(cs);
            var fresh = Tasks((await c.GetResultAsync("/api/MyTask/GetMine")).Ok()).Where(t => t.GetProperty("kind").GetString() == "COMPLAINT_NEW").Select(t => t.GetProperty("objectNo").GetString()).ToList();
            fresh.Should().HaveCount(MyTaskService.ComplaintNewRows);
            fresh.Should().Contain("PA-CS2-NEW", "phản ánh vừa nhận có thẻ Nhận xử lý riêng");
            fresh.Should().NotContain(["PA-CS2-OLD-0", "PA-CS2-OLD-1"], "quá hạn lâu nhất vào dòng gộp");
        }

        [Fact]
        public async Task Complaint_contract_and_dispatch_rows_follow_edit_rights_and_disappear_when_done()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            Guid cus = Guid.NewGuid(), complaint = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Customer.Add(new Customer { Id = cus, Code = "KH-VCT1", Name = "Công ty VCT1", DisplayName = "Công ty VCT1", CIF = "KH-VCT1", CustomerType = "B2B", Status = "Active" });
                db.CustomerComplaint.Add(new CustomerComplaint { Id = complaint, ComplaintNo = "PA-VCT1-1", CustomerId = cus, Description = "Thiếu 5 suất ca trưa", ReceivedAt = Today.AddHours(8), SlaDueAt = Today.AddDays(1), ComplaintStatus = ComplaintStatus.Open });
                db.Contract.Add(new Contract { Id = Guid.NewGuid(), CustomerId = cus, ContractNumber = "HD-VCT1-SOON", Status = ContractStatus.Active, EffectiveFrom = Today.AddYears(-1), EffectiveTo = Today.AddDays(10) });
                db.Contract.Add(new Contract { Id = Guid.NewGuid(), CustomerId = cus, ContractNumber = "HD-VCT1-LATER", Status = ContractStatus.Active, EffectiveFrom = Today.AddYears(-1), EffectiveTo = Today.AddDays(45) });
                db.DeliveryOrder.Add(new DeliveryOrder { Id = Guid.NewGuid(), OrderId = Guid.NewGuid(), CustomerId = cus, DeliveryNumber = "GH-VCT1", DeliveryDate = Today, PlannedDeliveryTime = Today.AddHours(10), Status = DeliveryOrderStatus.Planned });
                return Task.CompletedTask;
            });

            // Người được Sửa phản ánh / hợp đồng / điều phối thấy đủ 3 nhóm việc.
            Guid cs = await UserAsync(f, "vct1.cs", ("log-complaint", true, false), ("crm-contract", true, false), ("log-route", true, false), ("home", false, false));
            using var c = f.CreateAuthorizedClient(cs);
            var board = (await c.GetResultAsync("/api/MyTask/GetMine")).Ok();
            var take = Tasks(board).Single(t => t.GetProperty("kind").GetString() == "COMPLAINT_NEW");
            take.GetProperty("actionCode").GetString().Should().Be("TAKE");
            take.GetProperty("actionApi").GetString().Should().Be("CustomerComplaint/Assign");
            Tasks(board).Where(t => t.GetProperty("kind").GetString() == "CONTRACT_EXPIRING").Select(t => t.GetProperty("objectNo").GetString()).Should().Equal("HD-VCT1-SOON");
            Kinds(board).Should().Contain("DISPATCH_UNROUTED");
            board.GetProperty("listSource").EnumerateArray().Select(x => x.GetString()).Should().Contain([MyTaskService.SourceComplaint, MyTaskService.SourceContract, MyTaskService.SourceDispatch]);

            // Nhận xử lý tại chỗ → dòng phản ánh mới mất (hạn còn xa → chưa thành dòng "sắp hết hạn").
            (await c.PostFormAsync("/api/CustomerComplaint/Assign", ("Id", complaint))).Ok();
            Kinds((await c.GetResultAsync("/api/MyTask/GetMine")).Ok()).Should().NotContain(["COMPLAINT_NEW", "COMPLAINT_DUE"]);

            // Gần hạn (≤ 4 giờ) → phản ánh của mình thành dòng gấp.
            f.Clock.FixedNow = Today.AddHours(21);
            var due = Tasks((await c.GetResultAsync("/api/MyTask/GetMine")).Ok()).Single(t => t.GetProperty("kind").GetString() == "COMPLAINT_DUE");
            due.GetProperty("urgency").GetString().Should().Be(MyTaskUrgency.High);

            // Chỉ được Xem (không Sửa) → không có dòng nào của 3 nhóm này.
            Guid viewer = await UserAsync(f, "vct1.view", ("log-complaint", false, false), ("crm-contract", false, false), ("log-route", false, false), ("home", false, false));
            using var v = f.CreateAuthorizedClient(viewer);
            Kinds((await v.GetResultAsync("/api/MyTask/GetMine")).Ok()).Should().NotContain(k => k!.StartsWith("COMPLAINT") || k.StartsWith("CONTRACT") || k.StartsWith("DISPATCH"));
        }

        [Fact]
        public async Task Sent_request_waits_then_rejection_reason_arrives_as_news()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            f.Settings["BusinessRules:ApprovalBlockSelfApproval"] = "false"; // tài khoản test là admin – vừa đề xuất vừa duyệt
            f.Settings["BusinessRules:Alerts:CacheSeconds"] = "0";
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), ing = Guid.NewGuid(), lot = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "K-VCT1", Name = "Kho VCT1", WarehouseType = "COLD", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-VCT1", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "RAU-VCT1", Name = "Rau VCT1", BaseUnitId = kg, LotControl = true, Status = "Active" });
                db.MaterialLot.Add(new MaterialLot { Id = lot, IngredientId = ing, LotNumber = "LT-VCT1", LotNo = "LT-VCT1", ExpiryDate = Today.AddDays(2), ReceivedDate = Today, QcStatus = "DAT", QualityStatus = "DAT", Status = "Available", UnitCost = 20_000m });
                await new InventoryLedgerService(db).PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK-VCT1", WarehouseId = wh, IngredientId = ing, MaterialLotId = lot, UnitId = kg, QuantityIn = 10m, UnitCost = 20_000m });
            });
            using var c = f.CreateAuthorizedClient();
            var res = await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/StockDisposal/Propose", new { warehouseId = wh, ingredientId = ing, materialLotId = lot, quantity = 2m, reason = "Rau dập nát" }));
            Guid id = res.Ok().GetProperty("id").GetGuid();

            var board = (await c.GetResultAsync("/api/MyTask/GetMine")).Ok();
            board.GetProperty("listWait").EnumerateArray().Should().ContainSingle(w => w.GetProperty("id").GetGuid() == id);
            Tasks(board).Should().Contain(t => t.GetProperty("source").GetString() == MyTaskService.SourceApproval, "người duyệt thấy dòng Duyệt ngay ở Việc của tôi");

            (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", id), ("Approve", false), ("Note", "Còn dùng được"))).Ok();
            board = (await c.GetResultAsync("/api/MyTask/GetMine")).Ok();
            board.GetProperty("listWait").EnumerateArray().Should().BeEmpty();
            Tasks(board).Should().NotContain(t => t.GetProperty("source").GetString() == MyTaskService.SourceApproval);
            var news = board.GetProperty("listNews").EnumerateArray().Single();
            news.GetProperty("tone").GetString().Should().Be("bad");
            news.GetProperty("title").GetString().Should().Contain("bị từ chối");
            news.GetProperty("detail").GetString().Should().Contain("Còn dùng được");
            var alerts = (await c.GetResultAsync("/api/Common/GetAlerts")).ListData;
            var bell = alerts.EnumerateArray().Single(x => x.GetProperty("code").GetString() == CommonService.AlertCode.MyNews);
            bell.GetProperty("route").GetString().Should().Be("#/home?tab=news");
            bell.GetProperty("count").GetInt32().Should().Be(1);

            // Quá 24 giờ → hết tin.
            f.Clock.FixedNow = Today.AddDays(1).AddHours(10);
            (await c.GetResultAsync("/api/MyTask/GetMine")).Ok().GetProperty("listNews").EnumerateArray().Should().BeEmpty();
        }

        [Fact]
        public async Task Home_screen_is_trang_chu_for_every_user_HOME1()
        {
            using var f = new InMemoryApiFactory();
            Guid exec = await UserAsync(f, "vct1.exec", ("dash-exec", false, true), ("home", false, false));
            Guid acc = await UserAsync(f, "vct1.acc", ("dash-exec", false, false), ("home", false, false));
            Guid wh = await UserAsync(f, "vct1.wh", ("scm-today", true, false), ("home", false, false));
            foreach (var (u, home) in new[] { (exec, "home"), (acc, "home"), (wh, "home") }) // HOME-1 (D-200 a): Trang chủ là trang đầu của mọi tài khoản
            {
                using var c = f.CreateAuthorizedClient(u);
                (await c.GetResultAsync("/api/User/GetCurrent")).Ok().GetProperty("homeScreen").GetString().Should().Be(home);
            }
        }
    }
}
