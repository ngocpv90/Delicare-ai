using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Jobs;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Sales
{
    /// <summary>
    /// DKT-3.1 (D-211): danh sách tuần đăng ký suất (Order/GetWeeks) – 4 trạng thái (Chưa bắt đầu / Đang lập / Đã chốt / Đã qua), đếm bằng GetWeekOverview,
    /// lọc khách theo người phụ trách, tìm theo khách / "tuần nn"; tuần đã qua chặn mọi lệnh ghi.
    /// </summary>
    public class OrderWeekListTests
    {
        private static readonly DateTime Past = new(2026, 12, 7), Current = new(2026, 12, 14), Next = new(2026, 12, 21), Today = new(2026, 12, 16);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private static JsonElement Row(JsonElement list, DateTime monday)
            => list.GetProperty("listData").EnumerateArray().Single(r => r.GetProperty("weekStart").GetDateTime() == monday);

        [Fact]
        public async Task Week_list_states_counts_owner_filter_search_and_past_week_is_read_only()
        {
            using var f = new InMemoryApiFactory();
            // KHT-FINAL (D-231): test viết theo luồng khi công tắc TẮT (quay lui khẩn cấp) – đặt rõ, không dựa mặc định (nay là bật).
            f.Settings["BusinessRules:WeekPlan:Enabled"] = "false";
            Guid otherOwner = Guid.NewGuid();
            Guid a = Guid.NewGuid(), locA = Guid.NewGuid(), ctA = Guid.NewGuid(), truaA = Guid.NewGuid();
            Guid b = Guid.NewGuid(), locB = Guid.NewGuid(), ctB = Guid.NewGuid(), truaB = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                if (!await db.Shift.AnyAsync(x => x.Code == "TRUA"))
                {
                    db.Shift.Add(new Shift { Id = Guid.NewGuid(), Code = "TRUA", Name = "Ca TRUA" });
                }
                db.Customer.Add(new Customer { Id = a, Code = "DKT3A", Name = "Công ty Ánh Dương", CIF = "DKT3A", CustomerType = "BUSINESS", DisplayName = "Công ty Ánh Dương", Status = "Active", UserAssignId = InMemoryApiFactory.UserId });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = locA, CustomerId = a, Code = "DKT3A-1", Name = "Xưởng may 1" });
                db.Contract.Add(new Contract { Id = ctA, CustomerId = a, ContractNumber = "HD-DKT3A", Status = "Active", EffectiveFrom = new DateTime(2026, 1, 1) });
                db.ContractMeal.Add(new ContractMeal { Id = truaA, ContractId = ctA, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 });
                db.Customer.Add(new Customer { Id = b, Code = "DKT3B", Name = "Nhà máy Bình Minh", CIF = "DKT3B", CustomerType = "BUSINESS", DisplayName = "Nhà máy Bình Minh", Status = "Active", UserAssignId = otherOwner });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = locB, CustomerId = b, Code = "DKT3B-1", Name = "Cổng chính" });
                db.Contract.Add(new Contract { Id = ctB, CustomerId = b, ContractNumber = "HD-DKT3B", Status = "Active", EffectiveFrom = new DateTime(2026, 1, 1) });
                db.ContractMeal.Add(new ContractMeal { Id = truaB, ContractId = ctB, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 });
            });
            using var c = f.CreateAuthorizedClient();
            object Save(Guid customer, Guid loc, Guid meal, DateTime monday, decimal qty)
                => new { customerId = customer, deliveryLocationId = loc, weekStart = monday, confirm = true, listCell = new[] { new { mealDate = monday.AddDays(1), contractMealId = meal, quantity = qty } } };

            // Tuần 07/12 lập khi còn trước (01/12): A 100 suất, B 60 suất.
            f.Clock.FixedNow = new DateTime(2026, 12, 1, 9, 0, 0);
            (await PostJson(c, "/api/Order/SaveWeek", Save(a, locA, truaA, Past, 100))).Ok();
            (await PostJson(c, "/api/Order/SaveWeek", Save(b, locB, truaB, Past, 60))).Ok();

            // Hôm nay T4 16/12: tuần sau 21/12 – A 120 suất (Đang lập), B chưa có số.
            f.Clock.FixedNow = Today.AddHours(9);
            (await PostJson(c, "/api/Order/SaveWeek", Save(a, locA, truaA, Next, 120))).Ok();

            var list = (await c.GetResultAsync("/api/Order/GetWeeks")).Ok();
            list.GetProperty("nextWeek").GetDateTime().Should().Be(Next);
            list.GetProperty("listData").EnumerateArray().Select(r => r.GetProperty("weekStart").GetDateTime()).Should().Equal(Next, Past);
            list.GetProperty("countAll").GetInt32().Should().Be(2);
            list.GetProperty("countMaking").GetInt32().Should().Be(1);
            list.GetProperty("countPast").GetInt32().Should().Be(1);
            list.GetProperty("meIsOwner").GetBoolean().Should().BeTrue();
            list.GetProperty("listOwner").GetArrayLength().Should().Be(2);

            var next = Row(list, Next);
            next.GetProperty("weekState").GetString().Should().Be("MAKING");
            next.GetProperty("weekStateName").GetString().Should().Be("Đang lập");
            next.GetProperty("isNext").GetBoolean().Should().BeTrue();
            next.GetProperty("createdAt").ValueKind.Should().Be(JsonValueKind.String, "Lập = đơn tạo sớm nhất của tuần");
            next.GetProperty("editorCount").GetInt32().Should().Be(1);
            next.GetProperty("prevTotal").ValueKind.Should().Be(JsonValueKind.Null, "tuần 14/12 không có số");

            // Đếm khớp GetWeekOverview của cùng tuần.
            var ov = (await c.GetResultAsync($"/api/Order/GetWeekOverview?WeekStart={Next:yyyy-MM-dd}")).Ok();
            ov.GetProperty("weekState").GetString().Should().Be("MAKING");
            ov.GetProperty("editable").GetBoolean().Should().BeTrue();
            foreach (var k in new[] { "pointCount", "confirmedPoints", "waitPoints", "unsentPoints", "newPoints" })
            {
                next.GetProperty(k).GetInt32().Should().Be(ov.GetProperty(k).GetInt32(), k);
            }
            next.GetProperty("totalWeek").GetDecimal().Should().Be(ov.GetProperty("totalWeek").GetDecimal()).And.Be(120);
            next.GetProperty("pointCount").GetInt32().Should().Be(2);
            next.GetProperty("listPoint").GetArrayLength().Should().Be(2);

            var past = Row(list, Past);
            past.GetProperty("weekState").GetString().Should().Be("PAST");
            past.GetProperty("isPast").GetBoolean().Should().BeTrue();
            past.GetProperty("totalWeek").GetDecimal().Should().Be(160);
            var ovPast = (await c.GetResultAsync($"/api/Order/GetWeekOverview?WeekStart={Past:yyyy-MM-dd}")).Ok();
            ovPast.GetProperty("weekStateName").GetString().Should().Be("Đã qua");
            ovPast.GetProperty("editable").GetBoolean().Should().BeFalse();

            // Lọc người phụ trách: khách B (người khác) – tuần sau chưa có số → Chưa bắt đầu; tuần 07/12 chỉ tính 60 suất.
            var mine = (await c.GetResultAsync($"/api/Order/GetWeeks?OwnerId={otherOwner}")).Ok();
            var nextB = Row(mine, Next);
            nextB.GetProperty("weekState").GetString().Should().Be("NEW");
            nextB.GetProperty("weekStateName").GetString().Should().Be("Chưa bắt đầu");
            nextB.GetProperty("pointCount").GetInt32().Should().Be(1);
            nextB.GetProperty("totalWeek").GetDecimal().Should().Be(0);
            nextB.GetProperty("updatedAt").ValueKind.Should().Be(JsonValueKind.Null, "DKT-4: không lấy ngày cập nhật của khách người khác phụ trách");
            nextB.GetProperty("createdAt").ValueKind.Should().Be(JsonValueKind.Null);
            nextB.GetProperty("editorCount").GetInt32().Should().Be(0);
            Row(mine, Past).GetProperty("totalWeek").GetDecimal().Should().Be(60);
            (await c.GetResultAsync($"/api/Order/GetWeeks?OwnerId={otherOwner}&Tab=making")).Ok().GetProperty("listData").GetArrayLength().Should().Be(1, "tab Đang lập gồm cả Chưa bắt đầu");

            // PERF-1: Mine=true (người gọi phụ trách khách A) = lọc theo chính mình ngay lần gọi đầu – cùng số với OwnerId = mình; tuần 07/12 chỉ 100 suất của khách A.
            var meId = list.GetProperty("meId").GetGuid();
            var byMine = (await c.GetResultAsync("/api/Order/GetWeeks?Mine=true")).Ok();
            var byMe = (await c.GetResultAsync($"/api/Order/GetWeeks?OwnerId={meId}")).Ok();
            Row(byMine, Past).GetProperty("totalWeek").GetDecimal().Should().Be(100).And.Be(Row(byMe, Past).GetProperty("totalWeek").GetDecimal());
            Row(byMine, Next).GetProperty("totalWeek").GetDecimal().Should().Be(Row(byMe, Next).GetProperty("totalWeek").GetDecimal());
            // OwnerId gửi rõ thì Mine không đè; PageSize nhỏ (nhịp 1 của giao diện) vẫn trả số đếm tab của cả danh sách.
            Row((await c.GetResultAsync($"/api/Order/GetWeeks?Mine=true&OwnerId={otherOwner}")).Ok(), Past).GetProperty("totalWeek").GetDecimal().Should().Be(60);
            var first = (await c.GetResultAsync("/api/Order/GetWeeks?PageSize=1")).Ok();
            first.GetProperty("listData").GetArrayLength().Should().Be(1);
            first.GetProperty("totalRecords").GetInt32().Should().Be(2);
            first.GetProperty("countAll").GetInt32().Should().Be(2);
            first.GetProperty("countPast").GetInt32().Should().Be(1);

            // Tìm: theo tên khách không dấu, theo "tuần nn".
            var hit = (await c.GetResultAsync("/api/Order/GetWeeks?SearchText=binh minh")).Ok();
            hit.GetProperty("listData").EnumerateArray().Select(r => r.GetProperty("weekStart").GetDateTime()).Should().Equal(Next, Past);
            Row(hit, Past).GetProperty("matchText").GetString().Should().Contain("Nhà máy Bình Minh").And.Contain("1 điểm").And.Contain("60 suất");
            var byNo = (await c.GetResultAsync("/api/Order/GetWeeks?SearchText=tuần 50")).Ok();
            byNo.GetProperty("listData").EnumerateArray().Select(r => r.GetProperty("weekStart").GetDateTime()).Should().Equal(Past);
            (await c.GetResultAsync("/api/Order/GetWeeks?SearchText=khong-co-khach-nay")).Ok().GetProperty("countAll").GetInt32().Should().Be(0);

            // Tuần đã qua: mọi lệnh ghi bị chặn.
            const string past1 = "Tuần đã qua";
            (await PostJson(c, "/api/Order/SaveWeek", Save(a, locA, truaA, Past, 90))).Fail(past1);
            (await PostJson(c, "/api/Order/SendWeek", new { weekStart = Past, customerId = a, listDeliveryLocationId = new[] { locA } })).Fail(past1);
            (await PostJson(c, "/api/Order/SaveWeekTotals", new { customerId = a, deliveryLocationId = locA, weekStart = Past, listDay = new[] { new { mealDate = Past, quantity = 90 } } })).Fail(past1);
            (await PostJson(c, "/api/Order/SaveWeekSet", new { customerId = a, deliveryLocationId = locA, mealDate = Past.AddDays(1), contractMealId = truaA, menuOptionNo = 2, quantity = 90 })).Fail(past1);
            (await PostJson(c, "/api/Order/ConfirmWeekPoints", new { weekStart = Past, listDeliveryLocationId = new[] { locA } })).Fail(past1);
            (await c.GetResultAsync($"/api/Order/CopyPreviousWeek?CustomerId={a}&DeliveryLocationId={locA}&WeekStart={Past:yyyy-MM-dd}")).Fail(past1);
            using (var form = new MultipartFormDataContent
            {
                { new StringContent(a.ToString()), "CustomerId" },
                { new StringContent(locA.ToString()), "DeliveryLocationId" },
                { new StringContent(Past.ToString("yyyy-MM-dd")), "WeekStart" },
                { new ByteArrayContent([1, 2, 3]), "File", "phieu.xlsx" },
            })
            {
                (await LegacyResult.ReadAsync(await c.PostAsync("/api/Order/ImportWeekSlip", form))).Fail(past1);
            }
            using (var forms = new MultipartFormDataContent
            {
                { new StringContent(Past.ToString("yyyy-MM-dd")), "weekStart" },
                { new ByteArrayContent([1, 2, 3]), "files", "phieu.xlsx" },
            })
            {
                (await LegacyResult.ReadAsync(await c.PostAsync("/api/Order/ImportWeekSlips", forms))).Fail(past1);
            }
            (await f.QueryAsync(db => db.Order.Where(o => o.CustomerId == a && o.MealDate == Past.AddDays(1)).Select(o => o.TotalQuantity).SingleAsync())).Should().Be(100, "không ghi gì vào tuần đã qua");

            // Thứ 6 18/12 20:00 – job chốt tuần sau → Đã chốt (thời điểm chốt theo nhật ký job), vẫn sửa được (chốt tuần không khóa sửa).
            f.Clock.FixedNow = new DateTime(2026, 12, 18, 20, 0, 0);
            using (var scope = f.Services.CreateScope())
            {
                var job = scope.ServiceProvider.GetServices<IScheduledJob>().Single(j => j.Code == "OrderWeekClose");
                using (scope.ServiceProvider.GetRequiredService<AppDelicare.Data.Share.ICurrentActor>().BeginScope(AppDelicare.Data.Share.ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
                {
                    await job.RunAsync(f.Clock.FixedNow.Value, CancellationToken.None);
                }
            }
            f.Clock.FixedNow = new DateTime(2026, 12, 19, 9, 0, 0);
            list = (await c.GetResultAsync("/api/Order/GetWeeks")).Ok();
            next = Row(list, Next);
            next.GetProperty("weekState").GetString().Should().Be("CLOSED");
            next.GetProperty("weekStateName").GetString().Should().Be("Đã chốt");
            next.GetProperty("closedAt").GetDateTime().Should().Be(new DateTime(2026, 12, 18, 20, 0, 0));
            list.GetProperty("countClosed").GetInt32().Should().Be(1);
            (await c.GetResultAsync("/api/Order/GetWeeks?Tab=closed")).Ok().GetProperty("listData").GetArrayLength().Should().Be(1);
            (await PostJson(c, "/api/Order/SaveWeek", Save(a, locA, truaA, Next, 125))).Ok();
            var after = Row((await c.GetResultAsync("/api/Order/GetWeeks")).Ok(), Next);
            after.GetProperty("updatedAt").GetDateTime().Should().BeOnOrAfter(after.GetProperty("createdAt").GetDateTime());
            after.GetProperty("totalWeek").GetDecimal().Should().Be(125);
        }

        /// <summary>DKT-4 (D-211 p): cập nhật gần nhất trước → cùng giờ thì lập gần nhất trước; tuần sau chưa lưu số đứng đầu; phân trang theo đúng thứ tự đó.</summary>
        [Fact]
        public async Task Week_list_is_ordered_by_last_update_then_created()
        {
            using var f = new InMemoryApiFactory();
            // KHT-FINAL (D-231): test viết theo luồng khi công tắc TẮT (quay lui khẩn cấp) – đặt rõ, không dựa mặc định (nay là bật).
            f.Settings["BusinessRules:WeekPlan:Enabled"] = "false";
            f.Clock.FixedNow = Today.AddHours(9);
            Guid customer = Guid.NewGuid();
            DateTime w1 = new(2026, 11, 16), w2 = new(2026, 11, 23), w3 = new(2026, 11, 30), same = new(2026, 12, 10, 8, 0, 0);
            Order Row1(string no, DateTime meal, DateTime created) => new() { Id = Guid.NewGuid(), OrderNumber = no, CustomerId = customer, MealDate = meal, Status = "Confirmed", CreatedDate = created };
            Order o1 = Row1("DKT4-1", w1.AddDays(1), new DateTime(2026, 11, 10)), o1b = Row1("DKT4-1B", w1.AddDays(2), new DateTime(2026, 11, 9)),
                o2 = Row1("DKT4-2", w2, new DateTime(2026, 11, 17)), o3 = Row1("DKT4-3", w3, new DateTime(2026, 11, 24)), o4 = Row1("DKT4-4", Past, new DateTime(2026, 12, 1));
            await f.SeedAsync(async db =>
            {
                db.Customer.Add(new Customer { Id = customer, Code = "DKT4", Name = "Công ty Thứ Tự", CIF = "DKT4", CustomerType = "BUSINESS", DisplayName = "Công ty Thứ Tự", Status = "Active" });
                db.Order.AddRange(o1, o1b, o2, o3, o4);
                await Task.CompletedTask;
            });
            // Tuần cũ nhất vừa sửa hôm nay; hai tuần giữa sửa cùng giờ; tuần 07/12 chưa sửa lần nào (lấy ngày lập 01/12).
            await f.SeedAsync(async db =>
            {
                foreach (var o in await db.Order.Where(o => o.CustomerId == customer).ToListAsync())
                {
                    o.CreatedDate = new[] { o1, o1b, o2, o3, o4 }.Single(x => x.Id == o.Id).CreatedDate;
                    o.ModifiedDate = o.Id == o1.Id ? Today.AddHours(8) : o.Id == o2.Id || o.Id == o3.Id ? same : null;
                }
            });
            using var c = f.CreateAuthorizedClient();
            async Task<List<DateTime>> Weeks(string query) => (await c.GetResultAsync("/api/Order/GetWeeks" + query)).Ok().GetProperty("listData").EnumerateArray().Select(r => r.GetProperty("weekStart").GetDateTime()).ToList();
            (await Weeks("")).Should().Equal(Next, w1, w3, w2, Past);
            (await Weeks("?PageSize=2")).Should().Equal(Next, w1);
            (await Weeks("?PageSize=2&Page=2")).Should().Equal(w3, w2);
            (await Weeks("?Tab=past")).Should().Equal(w1, w3, w2, Past);
        }
    }
}
