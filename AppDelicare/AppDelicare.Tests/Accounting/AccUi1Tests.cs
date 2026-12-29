using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Jobs;
using AppDelicare.Tests.Integration;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Accounting
{
    /// <summary>
    /// ACC-UI-1 (D-204): Kế toán 3 màn –
    /// Chứng từ: Cần xử lý gộp theo nguyên nhân (1 nguyên nhân chặn n chứng từ = 1 dòng), tab theo bước + phân trang, lượt tải Excel → đánh dấu cả lượt đã lập, tab cũ vẫn chạy;
    /// Bảng kê: một trục Stage, "Tôi đã gửi tay" (MarkSent) → Chờ khách xác nhận, job nhắc sau N ngày, ghi nhận có kênh;
    /// Chốt sổ tháng: 6 điều kiện (⑥ đối chiếu AMIS = cảnh báo – khóa được khi ghi lý do), người chỉ có quyền Xem không khóa được.
    /// </summary>
    public class AccUi1Tests
    {
        private static readonly DateTime Day = new(2034, 3, 10);
        private const string Month = "2034-03";

        private static byte[] Catalog(string sheet, string[] head, params string[][] rows)
        {
            using var wb = new XLWorkbook();
            var ws = wb.AddWorksheet(sheet);
            for (int c = 0; c < head.Length; c++) ws.Cell(1, c + 1).Value = head[c];
            for (int r = 0; r < rows.Length; r++) for (int c = 0; c < rows[r].Length; c++) ws.Cell(r + 2, c + 1).Value = rows[r][c];
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }

        private static async Task ImportAsync(HttpClient c, byte[] file)
        {
            using var form = new MultipartFormDataContent { { new ByteArrayContent(file), "file", "amis.xlsx" } };
            (await LegacyResult.ReadAsync(await c.PostAsync("/api/AmisCatalog/ImportExcel", form))).Ok();
        }

        private static async Task<JsonElement> PageAsync(HttpClient c, string tab, string extra = "")
            => (await c.GetResultAsync($"/api/AccountingVoucher/GetMonth?month={Month}&tab={tab}&page=1{extra}")).Ok();

        private static List<JsonElement> Rows(LegacyResult r)
        {
            r.Code.Should().Be(200, r.Message);
            return [.. r.ListData.EnumerateArray()];
        }

        private static JsonElement Cause(JsonElement m, string code) => m.GetProperty("listCause").EnumerateArray().Single(x => x.GetProperty("code").GetString() == code);

        [Fact]
        public async Task Vouchers_group_by_cause_page_and_mark_a_whole_download_batch()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Day.AddDays(10);
            Guid unit = Guid.NewGuid(), ing = Guid.NewGuid(), sup = Guid.NewGuid(), wh = Guid.NewGuid(), shift = Guid.NewGuid(), po = Guid.NewGuid(), cus = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = unit, Code = "UKG", Name = "kg", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "UNL1", Name = "Thịt nạc", BaseUnitId = unit, Status = "Active" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "NCC-U1", Name = "NCC thịt", Status = "Active" });
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "UKHO", Name = "Kho U", Status = "Active" });
                db.Shift.Add(new Shift { Id = shift, Code = "TRUA", Name = "Trưa", Status = "Active" });
                db.ProductionOrder.Add(new ProductionOrder { Id = po, ProductionPlanId = Guid.NewGuid(), DishId = Guid.NewGuid(), RecipeId = Guid.NewGuid(), ShiftId = shift, PlannedQty = 100, Status = "Completed", PlannedStartDate = Day });
                for (int i = 1; i <= 3; i++)
                {
                    Guid gr = Guid.NewGuid(), mi = Guid.NewGuid();
                    db.GoodsReceipt.Add(new GoodsReceipt { Id = gr, ReceiptNumber = $"PH-U-00{i}", SupplierId = sup, WarehouseId = wh, ReceiptDate = Day.AddDays(i), Status = "Posted" });
                    db.GoodsReceiptLine.Add(new GoodsReceiptLine { Id = Guid.NewGuid(), GoodsReceiptId = gr, IngredientId = ing, Quantity = 10, UomId = unit, UnitId = unit, ReceivedQuantity = 10, AcceptedQuantity = 10, UnitCost = 100000 });
                    db.MaterialIssue.Add(new MaterialIssue { Id = mi, IssueNumber = $"PX-U-00{i}", ProductionOrderId = po, WarehouseId = wh, IssueDate = Day.AddDays(i), Status = "Posted" });
                    db.InventoryTransaction.Add(new InventoryTransaction
                    {
                        Id = Guid.NewGuid(), TransactionNumber = $"PX-U-00{i}", TransactionType = "ISSUE", WarehouseId = wh, IngredientId = ing, ReferenceType = "MaterialIssue", ReferenceId = mi,
                        Quantity = 5, QuantityOut = 5, UomId = unit, UnitId = unit, UnitCost = 100000, TransactionDate = Day.AddDays(i),
                    });
                }
                db.Customer.Add(new Customer { Id = cus, Code = "KHU1", CIF = "KHU1", Name = "Khách U", DisplayName = "Khách U", CustomerType = "BUSINESS", Status = "Active" });
                Guid o = Guid.NewGuid();
                db.Order.Add(new Order { Id = o, OrderNumber = "DH-U1", CustomerId = cus, OrderDate = Day, MealDate = Day, DeliveryDate = Day, Status = "Delivered", TotalAmount = 4000000 });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = o, MealType = "TRUA", Quantity = 100, UnitPrice = 40000, LineAmount = 4000000 });
                Guid o2 = Guid.NewGuid();
                db.Order.Add(new Order { Id = o2, OrderNumber = "DH-U2", CustomerId = cus, OrderDate = Day, MealDate = Day.AddDays(1), DeliveryDate = Day.AddDays(1), Status = "Reconciled", TotalAmount = 4000000 });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = o2, MealType = "TRUA", Quantity = 100, UnitPrice = 40000, LineAmount = 4000000 });
                db.OrderReconciliation.Add(new OrderReconciliation { Id = Guid.NewGuid(), OrderId = o2, Status = "Closed", ReconciliationDate = Day.AddDays(1), OrderedQuantity = 100, DeliveredQuantity = 100, AcceptedQuantity = 100,
                    VarianceQty = 0, FinalAmount = 4_000_000, Note = "{\"podAccepted\":100,\"billingBasis\":\"RECEIVED\",\"billingQuantity\":100}" });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();

            // Chưa nhận danh mục AMIS: mọi chứng từ lỗi cùng MỘT nguyên nhân → 1 dòng; đơn chưa đối soát là nguyên nhân của NV kinh doanh (Giao việc).
            var m = await PageAsync(c, "need", "&size=2");
            var noCat = Cause(m, "NO_CATALOG");
            noCat.GetProperty("self").GetBoolean().Should().BeTrue();
            noCat.GetProperty("link").GetString().Should().Be("#/sys-catalog?card=amis");
            int needs = m.GetProperty("stepCount").GetProperty("need").GetInt32();
            needs.Should().BeGreaterThan(5);
            m.GetProperty("listCause").EnumerateArray().Sum(x => x.GetProperty("count").GetInt32()).Should().Be(needs, "mỗi chứng từ Cần xử lý thuộc đúng một nguyên nhân");
            var recon = Cause(m, "RECON_PENDING");
            recon.GetProperty("assignRole").GetString().Should().Be("SAL-SALES");
            recon.GetProperty("self").GetBoolean().Should().BeFalse();
            m.GetProperty("listVoucher").GetArrayLength().Should().Be(2, "phân trang theo size");
            m.GetProperty("totalRows").GetInt32().Should().Be(needs);
            (await PageAsync(c, "need", "&cause=RECON_PENDING")).GetProperty("totalRows").GetInt32().Should().Be(recon.GetProperty("count").GetInt32(), "bấm số → chứng từ của nguyên nhân");
            (await PageAsync(c, "all", "&q=px-u-002")).GetProperty("totalRows").GetInt32().Should().Be(1, "tìm không dấu, không phân biệt hoa thường");
            (await PageAsync(c, "all", "&types=PURCHASE")).GetProperty("totalRows").GetInt32().Should().Be(3);
            m.GetProperty("stepCount").GetProperty("all").GetInt32().Should().Be(m.GetProperty("total").GetInt32(), "Bảng công không còn trong danh sách chứng từ");

            // Tab cũ (agent ACC, link cũ) vẫn chạy: không có page → toàn bộ danh sách.
            (await c.GetResultAsync($"/api/AccountingVoucher/GetMonth?month={Month}&tab=need")).Ok().GetProperty("listVoucher").GetArrayLength().Should().BeGreaterThan(2);

            // Danh mục thiếu thành phẩm → nguyên nhân "Mã chưa có trên AMIS" kèm mã thiếu.
            await ImportAsync(c, Catalog("Vật tư hàng hóa", ["Mã", "Tên", "Đơn vị tính"], ["UNL1", "Thịt nạc", "kg"]));
            await ImportAsync(c, Catalog("Nhà cung cấp", ["Mã nhà cung cấp", "Tên nhà cung cấp"], ["NCC-U1", "NCC thịt"]));
            m = await PageAsync(c, "need");
            m.GetProperty("listCause").EnumerateArray().Should().NotContain(x => x.GetProperty("code").GetString() == "NO_CATALOG");
            Cause(m, "AMIS_CODE_MISSING").GetProperty("listCode").EnumerateArray().Select(x => x.GetString()).Should().Contain(x => x!.Contains("TP0002"));

            await ImportAsync(c, Catalog("Vật tư hàng hóa", ["Mã", "Tên", "Đơn vị tính"], ["UNL1", "Thịt nạc", "kg"], ["TP0002", "Suất ăn trưa", "Suất"]));
            var ready = await PageAsync(c, "ready");
            var keys = ready.GetProperty("listReadyKey").EnumerateArray().Select(x => x.GetString()!).ToList();
            keys.Count.Should().Be(ready.GetProperty("stepCount").GetProperty("ready").GetInt32()).And.BeGreaterThan(3);

            // Tải Excel một lượt → Chờ lập; lượt tải hiện ở GetBatches; đánh dấu cả lượt bằng batchAt → Đã lập.
            (await c.PostAsJsonAsync("/api/AccountingVoucher/ExportExcel", new { month = Month, listKey = keys })).EnsureSuccessStatusCode();
            var batches = Rows(await c.GetResultAsync($"/api/AccountingVoucher/GetBatches?month={Month}"));
            var batch = batches.Single(b => b.GetProperty("action").GetString() == "Exported");
            batch.GetProperty("count").GetInt32().Should().Be(keys.Count);
            batch.GetProperty("waitingCount").GetInt32().Should().Be(keys.Count);
            (await PageAsync(c, "waiting")).GetProperty("stepCount").GetProperty("waiting").GetInt32().Should().Be(keys.Count);

            // Tải lại tệp của lượt (batchAt) không ghi thêm lượt tải mới.
            (await c.PostAsJsonAsync("/api/AccountingVoucher/ExportExcel", new { month = Month, batchAt = batch.GetProperty("at").GetDateTime() })).EnsureSuccessStatusCode();
            Rows(await c.GetResultAsync($"/api/AccountingVoucher/GetBatches?month={Month}")).Count(b => b.GetProperty("action").GetString() == "Exported").Should().Be(1);

            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/AccountingVoucher/MarkCreated", new { month = Month, batchAt = batch.GetProperty("at").GetDateTime() }))).Ok();
            var after = await PageAsync(c, "created");
            after.GetProperty("stepCount").GetProperty("created").GetInt32().Should().Be(keys.Count);
            after.GetProperty("stepCount").GetProperty("waiting").GetInt32().Should().Be(0);
        }

        [Fact]
        public async Task Billing_stage_mark_sent_by_hand_reminds_after_days_and_confirm_records_channel()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = new DateTime(2034, 7, 2, 9, 0, 0);
            Guid a = Guid.NewGuid(), b = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                foreach (var (id, code) in new[] { (a, "A"), (b, "B") })
                {
                    db.Customer.Add(new Customer { Id = id, Code = "UB" + code, Name = "Khách " + code, DisplayName = "Khách " + code, CIF = "UB" + code, CustomerType = "BUSINESS", Status = "Active" });
                    db.Contract.Add(new Contract { Id = Guid.NewGuid(), CustomerId = id, ContractNumber = "HD-UB" + code, Status = "Active", EffectiveFrom = new DateTime(2034, 1, 1) });
                }
                db.CustomerContact.Add(new CustomerContact { Id = Guid.NewGuid(), CustomerId = a, Name = "Chị Kế", Position = "Kế toán trưởng", Email = "ketoan@a.vn", IsDeleted = false });
                void Order(Guid customer, bool reconciled, DateTime day)
                {
                    Guid id = Guid.NewGuid();
                    db.Order.Add(new Order { Id = id, OrderNumber = "DH-UB-" + id.ToString("N")[..4], CustomerId = customer, OrderDate = day.AddDays(-1), MealDate = day, DeliveryDate = day, Status = reconciled ? "Reconciled" : "Delivered", TotalQuantity = 100, TotalAmount = 4_000_000 });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = id, MealType = "TRUA", Quantity = 100, UnitPrice = 40000, LineAmount = 4_000_000 });
                    if (reconciled)
                    {
                        db.OrderReconciliation.Add(new OrderReconciliation { Id = Guid.NewGuid(), OrderId = id, Status = "Closed", ReconciliationDate = day, OrderedQuantity = 100, DeliveredQuantity = 100, AcceptedQuantity = 100,
                            VarianceQty = 0, FinalAmount = 4_000_000, Note = "{\"podAccepted\":100,\"billingBasis\":\"RECEIVED\",\"billingQuantity\":100}" });
                    }
                }
                Order(a, true, new DateTime(2034, 6, 10));
                Order(b, false, new DateTime(2034, 6, 12)); // B còn chờ đối soát
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            async Task<JsonElement> Overview() => (await c.GetResultAsync("/api/BillingStatement/GetMonthOverview?Month=2034-06-01")).Ok();
            JsonElement Row(JsonElement o, Guid id) => o.GetProperty("listCustomer").EnumerateArray().Single(x => x.GetProperty("customerId").GetGuid() == id);

            var o = await Overview();
            Row(o, a).GetProperty("stage").GetString().Should().Be("ready");
            Row(o, a).GetProperty("accountingEmail").GetString().Should().Be("ketoan@a.vn", "người liên hệ có chức vụ Kế toán (GAP-BK-EMAIL)");
            Row(o, b).GetProperty("stage").GetString().Should().Be("pending");
            o.GetProperty("stageCount").GetProperty("ready").GetInt32().Should().Be(1);
            o.GetProperty("canEmail").GetBoolean().Should().BeFalse("chưa cấu hình hộp thư gửi – chỉ \"Tôi đã gửi tay\"");

            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/BillingStatement/MarkSent", new { month = "2034-06-01", listCustomerId = new[] { b } }))).Fail("Không có khách nào");
            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/BillingStatement/MarkSent", new { month = "2034-06-01", listCustomerId = new[] { a }, channel = "EMAIL", note = "gửi tay qua email" }))).Ok();
            var sent = Row(await Overview(), a);
            sent.GetProperty("stage").GetString().Should().Be("sent");
            sent.GetProperty("channel").GetString().Should().Be("EMAIL");
            sent.GetProperty("daysWaiting").GetInt32().Should().Be(0);

            // Sau 3 ngày chưa phản hồi → job ghi lần nhắc (1 lần / ngày), dòng hiện "đã nhắc".
            f.Clock.FixedNow = new DateTime(2034, 7, 5, 9, 0, 0);
            async Task<long> RunJob()
            {
                using var scope = f.Services.CreateScope();
                var job = scope.ServiceProvider.GetRequiredService<IEnumerable<IScheduledJob>>().OfType<BillingConfirmReminderJob>().Single();
                using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
                {
                    return (await job.RunAsync(f.Clock.FixedNow!.Value, CancellationToken.None)).RowsProcessed;
                }
            }
            (await RunJob()).Should().Be(1L);
            (await RunJob()).Should().Be(0L, "đã nhắc hôm nay");
            var waited = Row(await Overview(), a);
            waited.GetProperty("daysWaiting").GetInt32().Should().Be(3);
            waited.GetProperty("lastReminderAt").ValueKind.Should().NotBe(JsonValueKind.Null);
            (await f.QueryAsync(db => db.AuditChange.AsNoTracking().CountAsync(x => x.EntityName == "BillingStatement" && x.Action == "CustomerReminded" && x.CreatedBy == InMemoryApiFactory.UserId))).Should().Be(1, "nhật ký phải có người thực hiện – cột CreatedBy không cho trống trên SQL Server");

            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/BillingStatement/ConfirmCustomers", new { month = "2034-06-01", listCustomerId = new[] { a }, channel = "ZALO", note = "xác nhận qua Zalo" }))).Ok();
            var done = Row(await Overview(), a);
            done.GetProperty("stage").GetString().Should().Be("confirmed");
            done.GetProperty("channel").GetString().Should().Be("ZALO");
            var hist = Rows(await c.GetResultAsync($"/api/BillingStatement/GetExportHistory?Month=2034-06-01&CustomerId={a}"));
            hist.Select(h => h.GetProperty("action").GetString()).Should().Contain(["Đã gửi khách", "Nhắc khách xác nhận", "Khách đã xác nhận"]);
        }

        [Fact]
        public async Task Period_has_six_conditions_warn_needs_reason_and_view_only_cannot_lock()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = new DateTime(2034, 9, 6, 9, 0, 0);
            Guid wh = Guid.NewGuid(), viewer = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "UPKHO", Name = "Kho UP", Status = "Active" });
                db.StockCount.Add(new StockCount { Id = Guid.NewGuid(), CountNumber = "KK-UP-0831", WarehouseId = wh, CountDate = new DateTime(2034, 8, 31), Status = "Posted" });
                db.User.Add(new User { Id = viewer, UserName = "acc-view-" + viewer.ToString("N")[..6], IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "ACCV-" + group.ToString("N")[..6] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = viewer, UserGroupId = group });
                var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/acc-period");
                if (menu == null)
                {
                    menu = new ObjectMenu { Id = Guid.NewGuid(), Name = "Chốt sổ tháng", MetaLink = "#/acc-period", IsActive = true, LevelShow = 2 };
                    db.ObjectMenu.Add(menu);
                }
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true });
            });
            using var c = f.CreateAuthorizedClient();
            var o = (await c.GetResultAsync("/api/AccountingPeriod/GetOverview?month=2034-08&tab=cond")).Ok();
            var conds = o.GetProperty("listCondition").EnumerateArray().ToList();
            conds.Select(x => x.GetProperty("code").GetString()).Should().Equal("RECON", "BILLING", "STOCKCOUNT", "ERRORS", "SENT", "AMIS_RECON");
            conds.Select(x => x.GetProperty("no").GetInt32()).Should().Equal(1, 2, 3, 4, 5, 6);
            var amis = conds[5];
            amis.GetProperty("severity").GetString().Should().Be("warn");
            amis.GetProperty("ok").GetBoolean().Should().BeFalse("chưa nhập số AMIS");
            conds[0].GetProperty("owner").GetString().Should().Be("NV kinh doanh");
            o.GetProperty("canLock").GetBoolean().Should().BeTrue("cảnh báo không chặn khóa");
            o.GetProperty("warnCount").GetInt32().Should().Be(1);

            using var view = f.CreateAuthorizedClient(viewer);
            (await view.PostAsJsonAsync("/api/AccountingPeriod/Lock", new { month = "2034-08", reason = "x" })).StatusCode.Should().Be(HttpStatusCode.Forbidden, "chỉ quyền Sửa Chốt sổ tháng (Kế toán trưởng) khóa kỳ");
            (await view.GetAsync("/api/AccountingPeriod/GetOverview?month=2034-08")).StatusCode.Should().Be(HttpStatusCode.OK);

            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/AccountingPeriod/Lock", new { month = "2034-08" }))).Fail("lý do");
            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/AccountingPeriod/Lock", new { month = "2034-08", reason = "AMIS chưa xuất sổ, đã kiểm tay" }))).Ok();
            var lockLog = await f.QueryAsync(db => db.AuditChange.AsNoTracking().SingleAsync(x => x.EntityName == AppDelicare.Services.Implement.AccountingPeriodRules.Entity && x.Action == AppDelicare.Services.Implement.AccountingPeriodRules.ActionLock));
            lockLog.Changes.Should().Contain("AMIS");
        }
    }
}
