using AppDelicare.Model.Entity;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Import.MasterImportKit;
using static AppDelicare.Tests.Import.MasterImportLoadTests;

namespace AppDelicare.Tests.Import
{
    /// <summary>NAP-1.6 (AC 7, 8): đợt 3, 4 phải có người khác duyệt; tệp nhập không lọt ra API tệp chung.</summary>
    public class MasterImportApprovalTests
    {
        private static void Tick(MasterImportKit k) => k.Factory.Clock.FixedNow = k.Factory.Clock.Now.AddMinutes(1);

        /// <summary>Đã nạp đợt 1, 2; người nhập tải tệp đợt 3 không lỗi, không cảnh báo.</summary>
        private static async Task<Guid> Wave3Async(MasterImportKit k, HttpClient importer)
        {
            await SeedCompanyAsync(k);
            await LoadAsync(k, importer, new MasterImportBook().Wave1(), 1);
            await LoadAsync(k, importer, new MasterImportBook().Wave2(), 2);
            Tick(k);
            var b = await CheckAsync(importer, new MasterImportBook().Wave3());
            Int(b, "wave").Should().Be(3);
            foreach (var w in await RowsAsync(importer, Id(b), "WARN"))
            {
                (await importer.PostFormAsync("/api/MasterImport/Confirm", ("BatchId", Id(b)), ("Key", w.GetProperty("key").GetString()!), ("Reason", "[DEMO] đã hỏi bộ phận"))).Ok();
            }
            Tick(k);
            return Id(b);
        }

        private static Task<string> StatusAsync(HttpClient c, Guid id) => c.GetResultAsync($"/api/MasterImport/GetBatch?batchId={id}").ContinueWith(t => t.Result.Ok().GetProperty("status").GetString()!);

        [Fact]
        public async Task Wave_3_needs_another_person_and_return_reopens_it()
        {
            using var k = new MasterImportKit();
            using var it = await k.UserAsync("it", ["sys-import"], "sys-import"); // có cả quyền duyệt
            using var coo = await k.UserAsync("coo", [], "sys-import");
            using var admin = k.Admin();
            using var kho = await k.UserAsync("kho", ["scm-ingredient"]);
            var id = await Wave3Async(k, it);

            (await it.PostFormAsync("/api/MasterImport/Load", ("BatchId", id), ("BackedUp", true))).Fail("phải gửi duyệt");
            Forbidden(await PostAsync(kho, "Submit", id));
            var sent = (await it.PostFormAsync("/api/MasterImport/Submit", ("BatchId", id))).Ok();
            sent.GetProperty("status").GetString().Should().Be("PENDING");
            (await it.PostFormAsync("/api/MasterImport/Submit", ("BatchId", id))).Fail("đang chờ duyệt");

            // Người tải tệp có quyền duyệt cũng không tự duyệt, tự trả lại được.
            Forbidden(await PostAsync(it, "Approve", id));
            Forbidden(await PostAsync(kho, "Approve", id));
            (await coo.PostFormAsync("/api/MasterImport/Approve", ("BatchId", id))).Fail("sao lưu");

            // Hộp duyệt chung: thấy yêu cầu nhưng không duyệt được, kể cả quản trị viên.
            var inbox = (await coo.GetResultAsync("/api/ApprovalRequest/GetMyPending?type=sys-import")).ListData.EnumerateArray().Should().ContainSingle().Subject;
            var request = await k.Factory.QueryAsync(db => db.ApprovalRequest.SingleAsync(a => a.BusinessId == id));
            inbox.ToString().Should().Contain("Nạp dữ liệu gốc đợt 3").And.Contain("sys-import?batch=" + id);
            (await coo.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", request.Id), ("Approve", true))).Fail("Mở màn Nhập dữ liệu gốc");
            (await admin.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", request.Id), ("Approve", true))).Fail("Mở màn Nhập dữ liệu gốc");
            (await StatusAsync(coo, id)).Should().Be("PENDING");

            (await coo.PostFormAsync("/api/MasterImport/Return", ("BatchId", id), ("Reason", "xem"))).Fail("Lý do");
            Tick(k);
            var back = (await coo.PostFormAsync("/api/MasterImport/Return", ("BatchId", id), ("Reason", "Xem lại giá suất"))).Ok();
            (back.GetProperty("status").GetString(), back.GetProperty("returnReason").GetString(), back.GetProperty("decidedByName").GetString()).Should().Be(("RETURNED", "Xem lại giá suất", "coo"));
            (await k.Factory.QueryAsync(db => db.ApprovalRequest.SingleAsync(a => a.Id == request.Id))).RequestStatus.Should().Be("Rejected");
            (await coo.PostFormAsync("/api/MasterImport/Approve", ("BatchId", id), ("BackedUp", true))).Fail("chưa gửi duyệt hoặc đã trả lại");

            // Trả lại thì gửi lại được, trả lại ở hộp duyệt chung cũng được.
            Tick(k);
            (await it.PostFormAsync("/api/MasterImport/Submit", ("BatchId", id))).Ok();
            var second = await k.Factory.QueryAsync(db => db.ApprovalRequest.SingleAsync(a => a.BusinessId == id && a.RequestStatus == "Pending"));
            Tick(k);
            (await coo.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", second.Id), ("Approve", false), ("Note", "Thiếu giá món phụ"))).Ok();
            (await StatusAsync(it, id)).Should().Be("RETURNED");
            (await k.Factory.QueryAsync(db => db.Contract.CountAsync())).Should().Be(0, "chưa duyệt thì chưa ghi gì");
        }

        [Fact]
        public async Task Admin_who_uploaded_cannot_approve_own_file()
        {
            using var k = new MasterImportKit();
            using var admin = k.Admin();
            var id = await Wave3Async(k, admin);
            (await admin.PostFormAsync("/api/MasterImport/Submit", ("BatchId", id))).Ok();
            Forbidden(await PostAsync(admin, "Approve", id));
            (await StatusAsync(admin, id)).Should().Be("PENDING");
        }

        [Fact]
        public async Task Approval_that_fails_closes_request_and_asks_for_recheck()
        {
            using var k = new MasterImportKit();
            using var it = await k.UserAsync("it", ["sys-import"]);
            using var coo = await k.UserAsync("coo", [], "sys-import");
            var id = await Wave3Async(k, it);
            (await it.PostFormAsync("/api/MasterImport/Submit", ("BatchId", id))).Ok();
            // Dữ liệu hệ thống đổi sau khi gửi: một nguyên liệu tệp đang dùng bị xóa.
            await k.Factory.SeedAsync(async db =>
            {
                foreach (var i in await db.Ingredient.ToListAsync()) i.IsDeleted = true;
            });
            Tick(k);
            var r = await coo.PostFormAsync("/api/MasterImport/Approve", ("BatchId", id), ("BackedUp", true));
            r.Ok().GetProperty("loaded").GetBoolean().Should().BeFalse();
            r.Message.Should().Contain("Không dòng nào được ghi");
            (await StatusAsync(it, id)).Should().Be("RECHECK");
            (await k.Factory.QueryAsync(db => db.ApprovalRequest.SingleAsync(a => a.BusinessId == id))).RequestStatus.Should().Be("Rejected");
        }

        [Fact]
        public async Task Import_file_never_leaves_through_the_shared_file_api()
        {
            using var k = new MasterImportKit();
            using var admin = k.Admin();
            using var doc = await k.UserAsync("doc", ["adm-document"]);
            using var kho = await k.UserAsync("kho", ["scm-ingredient"]);
            await SeedCompanyAsync(k);
            var id = Id(await CheckAsync(admin, new MasterImportBook().Wave1()));
            foreach (var c in new[] { admin, doc })
            {
                (await c.GetResultAsync("/api/DocumentFile/GetList?page=1&pageSize=50")).ListData.GetArrayLength().Should().Be(0);
                Forbidden(await c.GetAsync($"/api/DocumentFile/Download?id={id}"));
            }
            Forbidden(await doc.GetAsync($"/api/MasterImport/Download?batchId={id}"));
            Forbidden(await kho.GetAsync($"/api/MasterImport/Download?batchId={id}"));
            (await admin.GetAsync($"/api/MasterImport/Download?batchId={id}")).EnsureSuccessStatusCode();
        }

        private static Task<HttpResponseMessage> PostAsync(HttpClient c, string action, Guid id)
            => c.PostAsync("/api/MasterImport/" + action, new MultipartFormDataContent { { new StringContent(id.ToString()), "BatchId" }, { new StringContent("true"), "BackedUp" } });
    }
}
