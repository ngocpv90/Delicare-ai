using System.Net;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Common;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// XNK-1.7 (D-218 i) – làn D: người làm trên phiếu xuất kho / phiếu nhận hàng ở chi tiết, bản in, danh sách (GetActorList).
    /// Lấy theo dữ liệu sẵn có (CreatedBy, bút toán, AuditChange, PrepOrder.PostedBy, 2 cột GAP-XNK-01); phiếu cũ không có dữ liệu → "–", không đoán.
    /// </summary>
    public class Xnk1DActorTests
    {
        private static readonly DateTime Today = new(2034, 12, 6);

        private sealed record People(Guid Clerk, Guid Wh, Guid WhHead, Guid Kit, Guid KitHead);

        /// <summary>5 người dùng có họ tên + nhóm: NV kho (nhóm chính), quản lý kho, NV bếp, bếp trưởng (2 nhóm, không có nhóm chính), người lập.</summary>
        private static async Task<People> PeopleAsync(InMemoryApiFactory f, string key)
        {
            var p = new People(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            Guid gWh = Guid.NewGuid(), gHead = Guid.NewGuid(), gKit = Guid.NewGuid(), gKitHead = Guid.NewGuid(), gPlan = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.UserGroup.AddRange(
                    new UserGroup { Id = gWh, Code = "WH" + key, Name = "Nhân viên kho " + key },
                    new UserGroup { Id = gHead, Code = "WHH" + key, Name = "Quản lý kho " + key },
                    new UserGroup { Id = gKit, Code = "KIT" + key, Name = "Nhân viên bếp " + key },
                    new UserGroup { Id = gKitHead, Code = "KITH" + key, Name = "Bếp trưởng " + key },
                    new UserGroup { Id = gPlan, Code = "PLAN" + key, Name = "Kế hoạch " + key });
                void Add(Guid id, string user, string name, Guid? primary, params Guid[] groups)
                {
                    Guid person = Guid.NewGuid();
                    db.Person.Add(new Person { Id = person, FullName = name });
                    db.User.Add(new User { Id = id, UserName = user, PersonId = person, PrimaryGroupId = primary, IsActive = true });
                    foreach (var g in groups)
                    {
                        db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = id, UserGroupId = g });
                    }
                }
                Add(p.Clerk, "xd.plan." + key, "[DEMO] Lập " + key, gPlan, gPlan);
                Add(p.Wh, "xd.wh." + key, "[DEMO] Kho " + key, gWh, gWh);
                Add(p.WhHead, "xd.whh." + key, "[DEMO] QL kho " + key, gHead, gHead);
                Add(p.Kit, "xd.kit." + key, "[DEMO] Bếp " + key, gKit, gKit);
                Add(p.KitHead, "xd.kith." + key, "[DEMO] Bếp trưởng " + key, null, gKit, gKitHead);
                return Task.CompletedTask;
            });
            return p;
        }

        private static async Task<(Guid Wh, Guid Ing, Guid Kg)> MasterAsync(InMemoryApiFactory f, string key)
        {
            Guid wh = Guid.NewGuid(), ing = Guid.NewGuid(), kg = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "KXD" + key, Name = "[DEMO] Kho XD " + key, WarehouseType = "RAW", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KGXD" + key, Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "NLXD" + key, Name = "[DEMO] Gà XD " + key, BaseUnitId = kg, ProcessState = "RAW", StorageType = "CHILLED", Status = "Active" });
                return Task.CompletedTask;
            });
            return (wh, ing, kg);
        }

        private static string Audit(Guid actor, string corr, string body) => $"- Actor: USER:{actor} | CorrelationId: {corr} <br>\n{body}";

        [Fact]
        public async Task Issue_detail_and_print_show_issuer_and_kitchen_receiver_with_role_and_time()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            string key = Guid.NewGuid().ToString("N")[..6];
            var p = await PeopleAsync(f, key);
            var (wh, ing, kg) = await MasterAsync(f, key);
            Guid issue = Guid.NewGuid(), line = Guid.NewGuid(), old = Guid.NewGuid(), oldLine = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.MaterialIssue.Add(new MaterialIssue { Id = issue, IssueNumber = "XD-PX-" + key, WarehouseId = wh, IssueDate = Today, Status = "Issued", IssueKind = "SHIFT", ShiftCode = "CA1",
                    CreatedBy = p.Clerk, CreatedDate = Today.AddHours(-4), KitchenReceivedBy = p.KitHead, KitchenReceivedDate = Today.AddHours(6).AddMinutes(30) });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = line, MaterialIssueId = issue, IngredientId = ing, UomId = kg, UnitId = kg, Quantity = 12m, ReceivedQuantity = 11.5m });
                db.InventoryTransaction.Add(new InventoryTransaction { Id = Guid.NewGuid(), TransactionType = "ISSUE", TransactionNumber = "XD-TX-" + key, WarehouseId = wh, IngredientId = ing, UomId = kg, UnitId = kg,
                    QuantityOut = 12m, Quantity = -12m, ReferenceType = "MaterialIssue", ReferenceId = issue, TransactionDate = Today, CreatedBy = p.Wh, CreatedDate = Today.AddHours(6).AddMinutes(10) });
                // Phiếu cũ (trước XNK-1): đã xuất, không có bút toán của người xuất trong dữ liệu thử, không có người bếp nhận.
                db.MaterialIssue.Add(new MaterialIssue { Id = old, IssueNumber = "XD-PXC-" + key, WarehouseId = wh, IssueDate = Today.AddDays(-3), Status = "Issued", IssueKind = "NORMAL", CreatedBy = p.Clerk, CreatedDate = Today.AddDays(-3) });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = oldLine, MaterialIssueId = old, IngredientId = ing, UomId = kg, UnitId = kg, Quantity = 4m });
                return Task.CompletedTask;
            });

            using var scope = f.Services.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<IMaterialIssueService>();
            var d = (await svc.GetDetail(issue)).Data!;
            d.ListActorStep.Select(s => s.Step).Should().Equal(XnkActorStep.Created, XnkActorStep.Issued, XnkActorStep.KitchenReceived);
            var issued = d.ListActorStep.Single(s => s.Step == XnkActorStep.Issued).Actor!;
            issued.FullName.Should().Be("[DEMO] Kho " + key);
            issued.RoleName.Should().Be("Nhân viên kho " + key);
            issued.Date.Should().Be(Today.AddHours(6).AddMinutes(10));
            var recv = d.ListActorStep.Single(s => s.Step == XnkActorStep.KitchenReceived).Actor!;
            recv.FullName.Should().Be("[DEMO] Bếp trưởng " + key);
            recv.RoleName.Should().Be($"Bếp trưởng {key}, Nhân viên bếp {key}", "không có nhóm chính → các nhóm của người dùng");
            d.ListActorStep[0].Actor!.RoleName.Should().Be("Kế hoạch " + key);
            d.ListLine.Single().KitchenReceivedQuantity.Should().Be(11.5m);

            var od = (await svc.GetDetail(old)).Data!;
            od.ListActorStep.Single(s => s.Step == XnkActorStep.Issued).Actor.Should().BeNull("không có bút toán → không đoán");
            od.ListActorStep.Single(s => s.Step == XnkActorStep.KitchenReceived).Actor.Should().BeNull("phiếu cũ chưa có người bếp nhận → –");
            od.ListLine.Single().KitchenReceivedQuantity.Should().BeNull();

            var print = scope.ServiceProvider.GetRequiredService<IPrintService>();
            var doc = (await print.Build("MATERIAL_ISSUE", issue)).Data!;
            doc.ListInfo.Should().Contain(i => i.Label == "Người xuất" && i.Value == $"[DEMO] Kho {key} – Nhân viên kho {key} – 06:10 06/12/2034");
            doc.ListInfo.Should().Contain(i => i.Label == "Bếp nhận" && i.Value!.StartsWith("[DEMO] Bếp trưởng " + key) && i.Value.EndsWith("06:30 06/12/2034"));
            doc.ListHeader.Should().Contain("Bếp nhận");
            doc.ListRow.Single().Should().Contain(["12", "11,5"]);
            var oldDoc = (await print.Build("MATERIAL_ISSUE", old)).Data!;
            oldDoc.ListInfo.Should().Contain(i => i.Label == "Bếp nhận" && i.Value == "–");
            oldDoc.ListRow.Single()[7].Should().Be("–");
        }

        [Fact]
        public async Task Cancelled_issue_shows_canceller_from_audit_log()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            string key = Guid.NewGuid().ToString("N")[..6];
            var p = await PeopleAsync(f, key);
            var (wh, ing, kg) = await MasterAsync(f, key);
            Guid issue = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.MaterialIssue.Add(new MaterialIssue { Id = issue, IssueNumber = "XD-PXH-" + key, WarehouseId = wh, IssueDate = Today, Status = "Cancelled", IssueKind = "OTHER", CreatedBy = p.Wh, CreatedDate = Today.AddHours(5) });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = issue, IngredientId = ing, UomId = kg, UnitId = kg, Quantity = 2m });
                db.AuditChange.Add(new AuditChange { Id = Guid.NewGuid(), IdChange = issue, EntityName = "MaterialIssue", Action = "Modified", CreatedBy = p.WhHead, CreatedDate = Today.AddHours(7),
                    Changes = Audit(p.WhHead, "c-cancel", "- Status: From 'Draft' to 'Cancelled' <br>") });
                return Task.CompletedTask;
            });
            using var scope = f.Services.CreateScope();
            var d = (await scope.ServiceProvider.GetRequiredService<IMaterialIssueService>().GetDetail(issue)).Data!;
            var c = d.ListActorStep.Single(s => s.Step == XnkActorStep.Cancelled).Actor!;
            c.FullName.Should().Be("[DEMO] QL kho " + key);
            c.Date.Should().Be(Today.AddHours(7));
            d.ListActorStep.Single(s => s.Step == XnkActorStep.Issued).Actor.Should().BeNull();
        }

        [Fact]
        public async Task Receipt_detail_and_print_show_receiver_editor_weigher_and_stocker()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            string key = Guid.NewGuid().ToString("N")[..6];
            var p = await PeopleAsync(f, key);
            var (wh, ing, kg) = await MasterAsync(f, key);
            Guid sup = Guid.NewGuid(), gr = Guid.NewGuid(), line = Guid.NewGuid(), prep = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Supplier.Add(new Supplier { Id = sup, Code = "NCCXD" + key, Name = "[DEMO] NCC XD " + key, Status = "Active" });
                db.GoodsReceipt.Add(new GoodsReceipt { Id = gr, ReceiptNumber = "XD-PN-" + key, SupplierId = sup, WarehouseId = wh, ReceiptDate = Today, Status = "Posted", CreatedBy = p.Wh, CreatedDate = Today.AddHours(5) });
                db.GoodsReceiptLine.Add(new GoodsReceiptLine { Id = line, GoodsReceiptId = gr, IngredientId = ing, UomId = kg, UnitId = kg, Quantity = 12, ReceivedQuantity = 11.5m, AcceptedQuantity = 11.5m, UnitCost = 50_000 });
                db.QcInspection.Add(new QcInspection { Id = Guid.NewGuid(), GoodsReceiptId = gr, InspectionDate = Today, Result = "DAT", InspectionNumber = "XD-QC-" + key });
                db.InventoryTransaction.Add(new InventoryTransaction { Id = Guid.NewGuid(), TransactionType = "RECEIPT", TransactionNumber = "XD-NK-" + key, WarehouseId = wh, IngredientId = ing, UomId = kg, UnitId = kg,
                    QuantityIn = 12m, Quantity = 12m, ReferenceType = "GoodsReceipt", ReferenceId = gr, TransactionDate = Today, CreatedBy = p.Wh, CreatedDate = Today.AddHours(5).AddMinutes(2) });
                // Nhật ký: tạo dòng (lượt c-new, không tính) → quản lý kho sửa 12 → 11,5 (lượt c-edit).
                db.AuditChange.Add(new AuditChange { Id = Guid.NewGuid(), IdChange = line, EntityName = "GoodsReceiptLine", Action = "Added", CreatedBy = p.Wh, CreatedDate = Today.AddHours(5),
                    Changes = Audit(p.Wh, "c-new", "- ReceivedQuantity: '12' <br>") });
                db.AuditChange.Add(new AuditChange { Id = Guid.NewGuid(), IdChange = line, EntityName = "GoodsReceiptLine", Action = "Modified", CreatedBy = p.Wh, CreatedDate = Today.AddHours(5),
                    Changes = Audit(p.Wh, "c-new", "- ReceivedQuantity: From '0' to '12' <br>") });
                db.AuditChange.Add(new AuditChange { Id = Guid.NewGuid(), IdChange = line, EntityName = "GoodsReceiptLine", Action = "Modified", CreatedBy = p.WhHead, CreatedDate = Today.AddHours(6),
                    Changes = Audit(p.WhHead, "c-edit", "- ReceivedQuantity: From '12.000' to '11.500' <br>") });
                // Sơ chế: NV bếp ghi số cân (c-weigh) → NV kho nhập kho (c-post, có số cân kiểm – không tính là người cân).
                db.PrepOrder.Add(new PrepOrder { Id = prep, PrepOrderNumber = "XD-SC-" + key, PrepDate = Today, IngredientId = ing, Status = "Posted", OutputQuantity = 10m, PostedBy = p.Wh, PostedAt = Today.AddHours(8) });
                db.PrepOrderLine.Add(new PrepOrderLine { Id = Guid.NewGuid(), PrepOrderId = prep, GoodsReceiptLineId = line, InputQuantity = 11.5m });
                db.AuditChange.Add(new AuditChange { Id = Guid.NewGuid(), IdChange = prep, EntityName = "PrepOrder", Action = "Modified", CreatedBy = p.Kit, CreatedDate = Today.AddHours(7).AddMinutes(30),
                    Changes = Audit(p.Kit, "c-weigh", "- OutputQuantity: From '' to '10.2' <br>") });
                db.AuditChange.Add(new AuditChange { Id = Guid.NewGuid(), IdChange = prep, EntityName = "PrepOrder", Action = "Modified", CreatedBy = p.Wh, CreatedDate = Today.AddHours(8),
                    Changes = Audit(p.Wh, "c-post", "- OutputQuantity: From '10.2' to '10' <br>\n- Status: From 'Draft' to 'Posted' <br>") });
                return Task.CompletedTask;
            });
            using var scope = f.Services.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<IGoodsReceiptService>();
            var d = (await svc.GetDetail(gr)).Data!;
            d.ListActorStep.Select(s => s.Step).Should().Equal(XnkActorStep.Received, XnkActorStep.QuantityEdited, XnkActorStep.Stocked, XnkActorStep.PrepWeighed, XnkActorStep.PrepStocked);
            d.ListActorStep[0].Actor!.FullName.Should().Be("[DEMO] Kho " + key);
            d.ListActorStep[1].Actor!.FullName.Should().Be("[DEMO] QL kho " + key);
            d.ListActorStep[1].Note.Should().Be("1 lần sửa", "lượt tạo dòng không tính là sửa số nhận");
            d.ListActorStep[3].Actor!.FullName.Should().Be("[DEMO] Bếp " + key, "người cân = lần ghi số cân ngoài lượt nhập kho");
            d.ListActorStep[4].Actor!.Date.Should().Be(Today.AddHours(8));
            var l = d.ListLine.Single();
            l.QuantityEditNote.Should().Be("12 → 11,5");
            l.QuantityEditedBy!.RoleName.Should().Be("Quản lý kho " + key);
            l.PrepWeighedBy!.Date.Should().Be(Today.AddHours(7).AddMinutes(30));

            var overview = (await svc.GetOverview(gr)).Data!;
            overview.Detail.ListActorStep.Should().HaveCount(5, "trang chi tiết dùng GetOverview");

            var doc = (await scope.ServiceProvider.GetRequiredService<IPrintService>().Build("GOODS_RECEIPT", gr)).Data!;
            doc.ListInfo.Should().Contain(i => i.Label == "Nhận hàng từ NCC" && i.Value!.StartsWith("[DEMO] Kho " + key + " – Nhân viên kho " + key));
            doc.ListInfo.Should().Contain(i => i.Label == "Sửa số nhận" && i.Value!.Contains("[DEMO] QL kho " + key));
            doc.ListInfo.Should().Contain(i => i.Label == "Cân sau sơ chế" && i.Value!.Contains("[DEMO] Bếp " + key));
            doc.ListNote.Should().Contain(n => n.Contains("12 → 11,5") && n.Contains("[DEMO] QL kho " + key));
        }

        [Fact]
        public async Task Receipt_without_edit_or_prep_has_only_receive_and_stock_steps()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            string key = Guid.NewGuid().ToString("N")[..6];
            var p = await PeopleAsync(f, key);
            var (wh, ing, kg) = await MasterAsync(f, key);
            Guid sup = Guid.NewGuid(), gr = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Supplier.Add(new Supplier { Id = sup, Code = "NCCXE" + key, Name = "[DEMO] NCC XE " + key, Status = "Active" });
                db.GoodsReceipt.Add(new GoodsReceipt { Id = gr, ReceiptNumber = "XD-PN2-" + key, SupplierId = sup, WarehouseId = wh, ReceiptDate = Today, Status = "QCPending", CreatedBy = p.Wh, CreatedDate = Today.AddHours(5) });
                db.GoodsReceiptLine.Add(new GoodsReceiptLine { Id = Guid.NewGuid(), GoodsReceiptId = gr, IngredientId = ing, UomId = kg, UnitId = kg, Quantity = 5, ReceivedQuantity = 5 });
                return Task.CompletedTask;
            });
            using var scope = f.Services.CreateScope();
            var d = (await scope.ServiceProvider.GetRequiredService<IGoodsReceiptService>().GetDetail(gr)).Data!;
            d.ListActorStep.Select(s => s.Step).Should().Equal(XnkActorStep.Received, XnkActorStep.Stocked);
            d.ListActorStep[1].Actor.Should().BeNull("chưa ghi sổ → –");
            XnkActorRules.Text(d.ListActorStep[1].Actor).Should().Be("–");
        }

        [Fact]
        public async Task Actor_lists_return_people_and_require_view_right()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            string key = Guid.NewGuid().ToString("N")[..6];
            var p = await PeopleAsync(f, key);
            var (wh, ing, kg) = await MasterAsync(f, key);
            Guid sup = Guid.NewGuid(), gr = Guid.NewGuid(), issue = Guid.NewGuid(), oldIssue = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Supplier.Add(new Supplier { Id = sup, Code = "NCCXF" + key, Name = "[DEMO] NCC XF " + key, Status = "Active" });
                db.GoodsReceipt.Add(new GoodsReceipt { Id = gr, ReceiptNumber = "XD-PN3-" + key, SupplierId = sup, WarehouseId = wh, ReceiptDate = Today, Status = "Posted", CreatedBy = p.WhHead, CreatedDate = Today.AddHours(5) });
                db.MaterialIssue.Add(new MaterialIssue { Id = issue, IssueNumber = "XD-PX3-" + key, WarehouseId = wh, IssueDate = Today, Status = "Issued", IssueKind = "SHIFT", CreatedBy = p.Clerk, CreatedDate = Today,
                    KitchenReceivedBy = p.Kit, KitchenReceivedDate = Today.AddHours(7) });
                db.InventoryTransaction.Add(new InventoryTransaction { Id = Guid.NewGuid(), TransactionType = "ISSUE", TransactionNumber = "XD-TX3-" + key, WarehouseId = wh, IngredientId = ing, UomId = kg, UnitId = kg,
                    QuantityOut = 3m, Quantity = -3m, ReferenceType = "MaterialIssue", ReferenceId = issue, TransactionDate = Today, CreatedBy = p.WhHead, CreatedDate = Today.AddHours(6) });
                db.MaterialIssue.Add(new MaterialIssue { Id = oldIssue, IssueNumber = "XD-PX4-" + key, WarehouseId = wh, IssueDate = Today.AddDays(-200), Status = "Issued", CreatedDate = Today.AddDays(-200) });
                return Task.CompletedTask;
            });
            Guid viewer = await CommonTestUsers.UserAsync(f, ("scm-issue", "V"), ("scm-gr", "V"));
            using var c = f.CreateAuthorizedClient(viewer);
            var issues = (await c.GetResultAsync("/api/MaterialIssue/GetActorList")).ListData.EnumerateArray().ToList();
            var row = issues.Single(x => x.GetProperty("id").GetGuid() == issue);
            var steps = row.GetProperty("listStep").EnumerateArray().ToList();
            steps.Select(s => s.GetProperty("step").GetString()).Should().Equal(XnkActorStep.Issued, XnkActorStep.KitchenReceived);
            steps[0].GetProperty("actor").GetProperty("fullName").GetString().Should().Be("[DEMO] QL kho " + key);
            steps[1].GetProperty("actor").GetProperty("roleName").GetString().Should().Be("Nhân viên bếp " + key);
            issues.Should().NotContain(x => x.GetProperty("id").GetGuid() == oldIssue, "ngoài 90 ngày mặc định");
            var receipts = (await c.GetResultAsync("/api/GoodsReceipt/GetActorList?fromDate=2034-12-01")).ListData.EnumerateArray().ToList();
            receipts.Single(x => x.GetProperty("id").GetGuid() == gr).GetProperty("listStep")[0].GetProperty("actor").GetProperty("fullName").GetString().Should().Be("[DEMO] QL kho " + key);

            Guid none = await CommonTestUsers.UserAsync(f, ("scm-po", "V"));
            using var n = f.CreateAuthorizedClient(none);
            (await n.GetAsync("/api/MaterialIssue/GetActorList")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await n.GetAsync("/api/GoodsReceipt/GetActorList")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }
}
