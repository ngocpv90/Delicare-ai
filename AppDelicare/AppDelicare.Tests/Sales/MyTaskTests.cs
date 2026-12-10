using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement.CustomerChannel;
using AppDelicare.Tests.Common;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Sales
{
    /// <summary>
    /// KD-1.0 (D-165 b, ③, k): nguồn việc MyTask/GetMine theo quyền + phạm vi (KD chỉ thấy khách mình phụ trách), cột Cần chú ý của Order/GetDay
    /// tính cùng hàm (nhãn "Hết hạn duyệt", "Bot đã từ chối"), Trưởng KD thấy việc duyệt sửa sau chốt + tiến độ đội, Mua hàng thấy đơn chờ gửi NCC.
    /// </summary>
    public class MyTaskTests
    {
        private static readonly DateTime Today = new(2026, 12, 8), Day = Today.AddDays(1);

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, params string[] links)
        {
            Guid userId = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = userId, UserName = "kd10-" + userId.ToString("N")[..6], PassWord = "!NO-LOGIN!", IsActive = true, AccountType = "INTERNAL" });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "KD10-" + group.ToString("N")[..6] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = userId, UserGroupId = group });
                foreach (string link in links)
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(m => m.MetaLink == link);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true, LevelShow = 2 };
                        db.ObjectMenu.Add(menu);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = true, AllowEdit = true });
                }
            });
            return userId;
        }

        private sealed record Cust(Guid Id, Guid LocA, Guid LocB, Guid Meal);

        private static async Task<Cust> CustomerAsync(InMemoryApiFactory f, string code, Guid owner)
        {
            Guid id = Guid.NewGuid(), a = Guid.NewGuid(), b = Guid.NewGuid(), contract = Guid.NewGuid(), meal = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                if (!await db.Shift.AnyAsync(x => x.Code == "TRUA") && !db.Shift.Local.Any(x => x.Code == "TRUA"))
                {
                    db.Shift.Add(new Shift { Id = Guid.NewGuid(), Code = "TRUA", Name = "Ca TRUA" });
                }
                db.Customer.Add(new Customer { Id = id, Code = code, Name = "Khách " + code, CIF = code, CustomerType = "BUSINESS", DisplayName = code, Status = "Active", UserAssignId = owner });
                db.CustomerDeliveryLocation.AddRange(
                    new CustomerDeliveryLocation { Id = a, CustomerId = id, Code = code + "-A", Name = "Xưởng A " + code },
                    new CustomerDeliveryLocation { Id = b, CustomerId = id, Code = code + "-B", Name = "Xưởng B " + code });
                db.Contract.Add(new Contract { Id = contract, CustomerId = id, ContractNumber = "HD-" + code, Status = "Active", EffectiveFrom = new DateTime(2026, 1, 1) });
                db.ContractMeal.Add(new ContractMeal { Id = meal, ContractId = contract, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 });
                Guid dish = Guid.NewGuid(), menu = Guid.NewGuid();
                db.Dish.Add(new Dish { Id = dish, Code = code + "-COM", Name = "Cơm " + code });
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "NU-" + code, Name = "Thực đơn " + code, VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = Day.AddDays(-1), EffectiveTo = Day.AddDays(5) });
                for (int d = 1; d <= 7; d++)
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish, MealType = "TRUA", SequenceNo = 1, DayOfWeek = d, SortOrder = 0, PortionQty = 1 });
                }
            });
            return new Cust(id, a, b, meal);
        }

        // DKT-1.4: thẻ tuần sau (WEEK_*) có test riêng ở ScheduledNotificationTests – các test ở đây kiểm việc trong ngày.
        private static List<JsonElement> Tasks(JsonElement board) => [.. board.GetProperty("listTask").EnumerateArray().Where(t => !(t.GetProperty("kind").GetString() ?? string.Empty).StartsWith("WEEK_"))];

        [Fact]
        public async Task Sales_sees_only_own_customers_and_attention_uses_the_same_function()
        {
            using var factory = new InMemoryApiFactory();
            factory.Clock.FixedNow = Today.AddHours(10);
            Guid kd1 = await UserAsync(factory, "#/hr-my", "#/crm-order"), kd2 = await UserAsync(factory, "#/hr-my", "#/crm-order");
            var c1 = await CustomerAsync(factory, "KD10A", kd1);
            var c2 = await CustomerAsync(factory, "KD10B", kd2);
            Guid order = Guid.NewGuid();
            await factory.SeedAsync(db =>
            {
                db.Order.Add(new Order { Id = order, CustomerId = c1.Id, DeliveryLocationId = c1.LocA, OrderNumber = "DH-KD10-1", OrderDate = Today, MealDate = Day, DeliveryDate = Day, Status = OrderStatus.Draft, TotalQuantity = 50 });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MealType = "TRUA", ContractMealId = c1.Meal, Quantity = 50 });
                db.ApprovalRequest.Add(new ApprovalRequest { Id = Guid.NewGuid(), RequestNo = "XN-KD10-1", BusinessType = OrderStatus.ChangeAfterCutoffBusinessType, BusinessId = order, RequestStatus = "Expired", RequestedAt = Today.AddDays(-1).AddHours(21), RequestedBy = kd1 });
                BotRefusalLog.Record(db, order, Today.AddHours(-3), "Đã quá thời gian thay đổi");
                return Task.CompletedTask;
            });

            // Cột Cần chú ý (Order/GetDay): 2 nhãn mới trên dòng đơn.
            using var admin = factory.CreateAuthorizedClient();
            var day = (await admin.GetResultAsync($"/api/Order/GetDay?MealDate={Day:yyyy-MM-dd}")).Ok();
            var row = day.GetProperty("listCustomer").EnumerateArray().Single(c => c.GetProperty("customerId").GetGuid() == c1.Id)
                .GetProperty("listRow").EnumerateArray().Single(r => r.GetProperty("orderId").ValueKind == JsonValueKind.String);
            var labels = row.GetProperty("listAttention").EnumerateArray().Select(a => a.GetProperty("label").GetString()).ToList();
            labels.Should().Contain(["Chưa xác nhận", "Hết hạn duyệt", "Bot đã từ chối"]);

            // KD1: chỉ việc của khách mình – cùng điều kiện với cột Cần chú ý.
            using var u1 = factory.CreateAuthorizedClient(kd1);
            var b1 = (await u1.GetResultAsync("/api/MyTask/GetMine")).Ok();
            b1.GetProperty("listSource").EnumerateArray().Select(x => x.GetString()).Should().Contain("SALES").And.NotContain("SALES_HEAD");
            var t1 = Tasks(b1);
            t1.Select(t => t.GetProperty("customerId").GetGuid()).Distinct().Should().Equal(c1.Id);
            t1.Select(t => t.GetProperty("kind").GetString()).Should().Contain(["ORDER_NO_NUMBER", "ORDER_UNCONFIRMED", "CHANGE_EXPIRED", "BOT_REFUSED"]);
            var confirm = t1.Single(t => t.GetProperty("kind").GetString() == "ORDER_UNCONFIRMED");
            confirm.GetProperty("actionApi").GetString().Should().Be("Order/Confirm");
            confirm.GetProperty("actionParams").GetProperty("Id").GetString().Should().Be(order.ToString());
            confirm.GetProperty("canAct").GetBoolean().Should().BeTrue();
            t1.Count(t => t.GetProperty("kind").GetString() == "ORDER_NO_NUMBER").Should().Be(1, "điểm B chưa có số");
            t1.First().GetProperty("urgency").GetString().Should().Be("HIGH", "xếp gấp trước");

            // KD2: chỉ khách của KD2 (2 điểm chưa có số).
            using var u2 = factory.CreateAuthorizedClient(kd2);
            var t2 = Tasks((await u2.GetResultAsync("/api/MyTask/GetMine")).Ok());
            t2.Should().HaveCount(2);
            t2.Should().OnlyContain(t => t.GetProperty("customerId").GetGuid() == c2.Id && t.GetProperty("kind").GetString() == "ORDER_NO_NUMBER");

            // Không có quyền duyệt → không xem được tiến độ đội.
            (await u1.GetResultAsync("/api/MyTask/GetTeamProgress")).Fail("không có quyền");

            // Sau giờ chốt: điểm chưa có số không còn là việc "Nhập số" (nhãn info "Không có đơn (đã chốt)").
            factory.Clock.FixedNow = Today.AddHours(20).AddMinutes(30);
            var after = Tasks((await u2.GetResultAsync("/api/MyTask/GetMine")).Ok());
            after.Should().BeEmpty();
        }

        [Fact]
        public async Task Sales_head_gets_after_cutoff_approval_and_team_progress()
        {
            using var factory = new InMemoryApiFactory();
            factory.Clock.FixedNow = Today.AddHours(21);
            Guid kd = await UserAsync(factory, "#/hr-my", "#/crm-order");
            Guid head = await UserAsync(factory, "#/hr-my", "#/wf-inbox?type=crm-order");
            var c = await CustomerAsync(factory, "KD10H", kd);
            using var u = factory.CreateAuthorizedClient(kd);
            // Sau 20:00: đơn phát sinh cho ngày mai → tự gửi duyệt (ORDER_CHANGE_AFTER_CUTOFF).
            var r = await LegacyResult.ReadAsync(await u.PostAsJsonAsync("/api/Order/CreateExtra", new
            {
                customerId = c.Id, deliveryLocationId = c.LocA, mealDate = Day, reason = "ADDON",
                listLine = new object[] { new { contractMealId = c.Meal, menuOptionNo = 1, quantity = 15 } },
            }));
            r.Ok();
            var request = await factory.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessType == OrderStatus.ChangeAfterCutoffBusinessType));

            var mine = Tasks((await u.GetResultAsync("/api/MyTask/GetMine")).Ok());
            var waiting = mine.Single(t => t.GetProperty("kind").GetString() == "CHANGE_PENDING");
            waiting.GetProperty("canAct").GetBoolean().Should().BeFalse("KD không tự duyệt");

            using var h = factory.CreateAuthorizedClient(head);
            var hb = (await h.GetResultAsync("/api/MyTask/GetMine")).Ok();
            hb.GetProperty("listSource").EnumerateArray().Select(x => x.GetString()).Should().Contain("SALES_HEAD").And.NotContain("SALES");
            var approve = Tasks(hb).Single(t => t.GetProperty("kind").GetString() == "APPROVE_ORDER_CHANGE");
            approve.GetProperty("actionApi").GetString().Should().Be("ApprovalRequest/Decide");
            approve.GetProperty("objectId").GetGuid().Should().Be(request.Id);
            approve.GetProperty("canAct").GetBoolean().Should().BeTrue();

            var team = (await h.GetResultAsync($"/api/MyTask/GetTeamProgress?mealDate={Day:yyyy-MM-dd}")).Ok();
            var m = team.GetProperty("listMember").EnumerateArray().Single(x => x.GetProperty("userId").ValueKind == JsonValueKind.String && x.GetProperty("userId").GetGuid() == kd);
            m.GetProperty("customerCount").GetInt32().Should().Be(1);
            m.GetProperty("pointCount").GetInt32().Should().Be(2);
            m.GetProperty("pointsWithOrder").GetInt32().Should().Be(1);
        }

        /// <summary>KD-1.3 (D-165 d): phiếu báo suất ngày mai – tin đúng số / món, khách không có số không vào loạt, ghi đã báo (người, giờ, kênh), thẻ việc biến mất.</summary>
        [Fact]
        public async Task Portion_notice_text_batch_copy_and_marks_sent()
        {
            using var factory = new InMemoryApiFactory();
            factory.Clock.FixedNow = Today.AddHours(10);
            Guid kd1 = await UserAsync(factory, "#/hr-my", "#/crm-order"), kd2 = await UserAsync(factory, "#/hr-my", "#/crm-order");
            var c1 = await CustomerAsync(factory, "KD13A", kd1);
            var c2 = await CustomerAsync(factory, "KD13B", kd1);
            var c3 = await CustomerAsync(factory, "KD13C", kd2);
            Guid menu = Guid.NewGuid(), o1 = Guid.NewGuid(), o2 = Guid.NewGuid(), o3 = Guid.NewGuid();
            await factory.SeedAsync(db =>
            {
                Guid ga = Guid.NewGuid(), canh = Guid.NewGuid();
                db.Dish.AddRange(new Dish { Id = ga, Code = "KD13-GA", Name = "Gà kho gừng" }, new Dish { Id = canh, Code = "KD13-CANH", Name = "Canh bí" });
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "NU-KD13", Name = "TĐ KD13", VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = Day.AddDays(-1), EffectiveTo = Day.AddDays(5) });
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = ga, MealType = "TRUA", SequenceNo = 1, DayOfWeek = 3, SortOrder = 1, PortionQty = 1 });
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = canh, MealType = "TRUA", SequenceNo = 1, DayOfWeek = 3, SortOrder = 2, PortionQty = 1 });
                db.Order.Add(new Order { Id = o1, CustomerId = c1.Id, DeliveryLocationId = c1.LocA, OrderNumber = "DH-KD13-1", OrderDate = Today, MealDate = Day, DeliveryDate = Day, Status = OrderStatus.Confirmed, TotalQuantity = 50 });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = o1, MealType = "TRUA", ContractMealId = c1.Meal, MenuId = menu, MenuOptionNo = 1, Quantity = 50 });
                db.Order.Add(new Order { Id = o2, CustomerId = c1.Id, DeliveryLocationId = c1.LocB, OrderNumber = "DH-KD13-2", OrderDate = Today, MealDate = Day, DeliveryDate = Day, Status = OrderStatus.Draft, TotalQuantity = 1230 });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = o2, MealType = "TRUA", ContractMealId = c1.Meal, ShiftId = db.Shift.Local.Concat(db.Shift).First(x => x.Code == "TRUA").Id, MenuId = menu, MenuOptionNo = 1, Quantity = 1230 });
                Guid o1b = Guid.NewGuid(); // đơn phát sinh cùng điểm A → gộp một dòng
                db.Order.Add(new Order { Id = o1b, CustomerId = c1.Id, DeliveryLocationId = c1.LocA, OrderNumber = "DH-KD13-1B", OrderDate = Today, MealDate = Day, DeliveryDate = Day, Status = OrderStatus.Confirmed, TotalQuantity = 10, Note = "[PHAT_SINH:EVENT]" });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = o1b, MealType = "TRUA", ContractMealId = c1.Meal, MenuId = menu, MenuOptionNo = 1, Quantity = 10 });
                db.Order.Add(new Order { Id = o3, CustomerId = c3.Id, DeliveryLocationId = c3.LocA, OrderNumber = "DH-KD13-3", OrderDate = Today, MealDate = Day, DeliveryDate = Day, Status = OrderStatus.Confirmed, TotalQuantity = 20 });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = o3, MealType = "TRUA", ContractMealId = c3.Meal, MenuId = menu, MenuOptionNo = 1, Quantity = 20 });
                return Task.CompletedTask;
            });

            using var u1 = factory.CreateAuthorizedClient(kd1);
            var card = Tasks((await u1.GetResultAsync("/api/MyTask/GetMine")).Ok()).Single(t => t.GetProperty("kind").GetString() == "PORTION_NOTICE");
            card.GetProperty("title").GetString().Should().Be("Báo suất ngày mai cho 1 khách", "KD13B chưa có số – không vào loạt; KD13C của KD khác");
            card.GetProperty("actionApi").GetString().Should().Be("Order/MarkNoticeSent");
            card.GetProperty("customerId").GetGuid().Should().Be(c1.Id);

            var notice = (await u1.GetResultAsync($"/api/Order/GetNotice?MealDate={Day:yyyy-MM-dd}&Mine=true")).Ok();
            var list = notice.GetProperty("listCustomer").EnumerateArray().ToList();
            list.Select(c => c.GetProperty("customerId").GetGuid()).Should().BeEquivalentTo([c1.Id, c2.Id], "chỉ khách mình phụ trách");
            var a = list.Single(c => c.GetProperty("customerId").GetGuid() == c1.Id);
            a.GetProperty("total").GetDecimal().Should().Be(1290);
            a.GetProperty("confirmed").GetBoolean().Should().BeFalse("còn đơn Nháp");
            string text = a.GetProperty("text").GetString()!;
            text.Should().Contain("DELI-CARE – Báo suất ăn Thứ Tư 09/12/2026").And.Contain("Khách: KD13A")
                .And.Contain("• Xưởng A KD13A – Trưa: 60 suất").And.Contain("• Xưởng B KD13A – Trưa: 1.230 suất").And.Contain("Tổng: 1.290 suất")
                .And.Contain("Thực đơn trưa: Gà kho gừng, Canh bí").And.Contain("báo lại trước 20:00 hôm nay");
            var b = list.Single(c => c.GetProperty("customerId").GetGuid() == c2.Id);
            b.GetProperty("hasNumber").GetBoolean().Should().BeFalse();
            b.GetProperty("text").ValueKind.Should().Be(JsonValueKind.Null);

            // Sao chép cả loạt → ghi đã báo; khách chưa có số bị bỏ qua; kênh sai bị chặn.
            (await LegacyResult.ReadAsync(await u1.PostAsJsonAsync("/api/Order/MarkNoticeSent", new { mealDate = Day, listCustomerId = new[] { c1.Id }, channel = "FAX" }))).Fail("Kênh báo khách không hợp lệ");
            var sent = (await LegacyResult.ReadAsync(await u1.PostAsJsonAsync("/api/Order/MarkNoticeSent", new { mealDate = Day, listCustomerId = new[] { c1.Id, c2.Id } }))).Ok();
            sent.GetProperty("customerCount").GetInt32().Should().Be(1);
            sent.GetProperty("orderCount").GetInt32().Should().Be(3);
            sent.GetProperty("listSkipped").EnumerateArray().Single().GetString().Should().Contain("KD13B");
            (await factory.QueryAsync(db => db.IntegrationLog.Where(l => l.OperationCode == "PORTION_NOTICE_SENT").Select(l => l.CreatedBy).ToListAsync())).Should().HaveCount(3).And.OnlyContain(x => x == kd1);

            factory.Clock.FixedNow = Today.AddHours(10).AddMinutes(5);
            var again = (await u1.GetResultAsync($"/api/Order/GetNotice?MealDate={Day:yyyy-MM-dd}&Mine=true")).Ok();
            again.GetProperty("sentCount").GetInt32().Should().Be(1);
            var a2 = again.GetProperty("listCustomer").EnumerateArray().Single(c => c.GetProperty("customerId").GetGuid() == c1.Id);
            a2.GetProperty("noticeAt").GetDateTime().Should().Be(Today.AddHours(10));
            a2.GetProperty("noticeChannelName").GetString().Should().Be("Zalo");
            a2.GetProperty("noticeByName").GetString().Should().NotBeNullOrEmpty();
            Tasks((await u1.GetResultAsync("/api/MyTask/GetMine")).Ok()).Should().NotContain(t => t.GetProperty("kind").GetString() == "PORTION_NOTICE", "đã báo hết");

            // KD-1.5: thanh tiến độ + mục Đã xong (báo suất, xác nhận đơn) – từ nhật ký sẵn có.
            var conf = await u1.PostAsync("/api/Order/Confirm", new FormUrlEncodedContent(new Dictionary<string, string> { ["Id"] = o2.ToString() }));
            (await LegacyResult.ReadAsync(conf)).Ok();
            var board = (await u1.GetResultAsync("/api/MyTask/GetMine")).Ok();
            var sales = board.GetProperty("sales");
            sales.GetProperty("customerCount").GetInt32().Should().Be(2);
            sales.GetProperty("pointCount").GetInt32().Should().Be(4);
            sales.GetProperty("pointsWithNumber").GetInt32().Should().Be(2);
            sales.GetProperty("noticedCount").GetInt32().Should().Be(1);
            sales.GetProperty("confirmedCount").GetInt32().Should().Be(1, "KD13A đã xác nhận hết đơn");
            sales.GetProperty("total").GetDecimal().Should().Be(1290);
            var doneTitles = board.GetProperty("listDone").EnumerateArray().Select(d => d.GetProperty("title").GetString()).ToList();
            doneTitles.Should().Contain("Báo suất cho KD13A").And.Contain(t => t!.StartsWith("Xác nhận đơn DH-KD13-2"));
            doneTitles.Count(t => t == "Báo suất cho KD13A").Should().Be(1, "3 đơn cùng khách cùng phút gộp một dòng");
            Guid head = await UserAsync(factory, "#/hr-my", "#/wf-inbox?type=crm-order");
            using var h = factory.CreateAuthorizedClient(head);
            var team = (await h.GetResultAsync($"/api/MyTask/GetTeamProgress?mealDate={Day:yyyy-MM-dd}")).Ok().GetProperty("listMember").EnumerateArray().ToList();
            team.Single(x => x.GetProperty("userId").ValueKind == JsonValueKind.String && x.GetProperty("userId").GetGuid() == kd1).GetProperty("noticedCount").GetInt32().Should().Be(1);
            team.Single(x => x.GetProperty("userId").ValueKind == JsonValueKind.String && x.GetProperty("userId").GetGuid() == kd2).GetProperty("noticedCount").GetInt32().Should().Be(0);

            // Sau giờ chốt không còn thẻ báo suất.
            factory.Clock.FixedNow = Today.AddHours(20).AddMinutes(1);
            using var u2 = factory.CreateAuthorizedClient(kd2);
            Tasks((await u2.GetResultAsync("/api/MyTask/GetMine")).Ok()).Should().NotContain(t => t.GetProperty("kind").GetString() == "PORTION_NOTICE");
        }

        [Fact]
        public async Task Purchase_sees_approved_po_to_send_and_others_do_not()
        {
            using var factory = new InMemoryApiFactory();
            factory.Clock.FixedNow = Today.AddHours(10);
            Guid buyer = await UserAsync(factory, "#/hr-my", "#/scm-purchase"), kd = await UserAsync(factory, "#/hr-my", "#/crm-order"); // PM-1 (D-180): Mua hàng = quyền Sửa màn Mua hàng
            Guid supplier = Guid.NewGuid(), po = Guid.NewGuid();
            await factory.SeedAsync(db =>
            {
                db.Supplier.Add(new Supplier { Id = supplier, Code = "NCC-KD10", Name = "NCC KD10" });
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, SupplierId = supplier, PurchaseOrderNumber = "PO-KD10-1", OrderDate = Today, ExpectedDeliveryDate = Day, Status = PurchaseOrderStatus.Approved });
                return Task.CompletedTask;
            });
            using var b = factory.CreateAuthorizedClient(buyer);
            var send = Tasks((await b.GetResultAsync("/api/MyTask/GetMine")).Ok()).Single(t => t.GetProperty("kind").GetString() == "PO_TO_SEND");
            send.GetProperty("objectNo").GetString().Should().Be("PO-KD10-1");
            send.GetProperty("title").GetString().Should().Contain("NCC KD10");
            using var k = factory.CreateAuthorizedClient(kd);
            Tasks((await k.GetResultAsync("/api/MyTask/GetMine")).Ok()).Should().NotContain(t => t.GetProperty("source").GetString() == "PURCHASE");
        }
    }
}
